using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Domain.Enemy
{
    [DisallowMultipleComponent]
    public class EnemyAttackController : MonoBehaviour
    {
        [SerializeField] private EnemyAttackSettings[] attacks = { new EnemyAttackSettings() };

        private readonly Dictionary<EnemyAttackSettings, float> readyAt = new();
        private EnemyBase owner;
        private Animator animator;
        private EnemyAttackSettings currentAttack;
        private Coroutine attackRoutine;
        private bool hitWindowOpen;

        public IReadOnlyList<EnemyAttackSettings> Attacks => attacks;
        public bool AllowsKnockback => currentAttack == null || currentAttack.allowKnockback;
        public bool CanInterrupt => currentAttack == null || currentAttack.interruptible;

        internal void Initialize(EnemyBase enemy, Animator animationController)
        {
            owner = enemy;
            animator = animationController;
        }

        protected virtual void OnDisable() => CancelAttack();

        internal void ResetCooldowns() => readyAt.Clear();

        public bool IsReady(EnemyAttackSettings pattern) =>
            isActiveAndEnabled && pattern != null &&
            (!readyAt.TryGetValue(pattern, out float time) || Time.time >= time);

        // Pursuit checks range even while the matching patterns are on cooldown.
        public virtual EnemyAttackSettings SelectPattern(Transform target, bool requireReady = true)
        {
            if (owner == null || !owner.CanAct || target == null || !target.gameObject.activeInHierarchy)
                return null;

            float distance = Vector2.Distance(transform.position, target.position);
            EnemyAttackSettings selected = null;
            foreach (var pattern in attacks)
            {
                if (pattern == null || (requireReady && !IsReady(pattern))) continue;
                if (distance < pattern.minRange || distance > pattern.maxRange) continue;
                if (pattern.aimWithHitbox &&
                    (!owner.TryGetMeleeAim(pattern, target, out _, out bool aligned) || !aligned)) continue;
                if (selected == null || pattern.priority > selected.priority) selected = pattern;
            }
            return selected;
        }

        public bool TryAttack(Transform target) => TryStartAttack(SelectPattern(target));

        public bool TryStartAttack(EnemyAttackSettings pattern)
        {
            if (owner == null || !owner.CanAct || !IsReady(pattern) || animator == null || !animator.isActiveAndEnabled) return false;
            if (!animator.HasState(0, Animator.StringToHash(pattern.animatorState)))
            {
                Debug.LogError($"[{GetType().Name}] Missing attack state: {pattern.animatorState}", this);
                return false;
            }
            owner.BeginAttack();
            currentAttack = pattern;
            readyAt[pattern] = Time.time + Mathf.Max(0f, pattern.cooldown);
            animator.SetBool("IsMoving", false);
            attackRoutine = StartCoroutine(RunAttack(pattern.animatorState));
            return true;
        }

        private IEnumerator RunAttack(string stateName)
        {
            // Ensure the handle is assigned before a routine can complete synchronously.
            yield return null;
            yield return TriggerAttackMotion(stateName);
            EndAttackHit();
            currentAttack = null;
            attackRoutine = null;
            owner.EndAttack();
        }

        private IEnumerator TriggerAttackMotion(string stateName)
        {
            int hash = Animator.StringToHash(stateName);
            animator.ResetTrigger("Attack");
            animator.SetTrigger("Attack");
            float deadline = Time.time + 3f;
            // A Trigger is a request, not proof that the Animator has entered ATTACK.
            while (animator != null && animator.isActiveAndEnabled &&
                   animator.GetCurrentAnimatorStateInfo(0).fullPathHash != hash)
            {
                if (Time.time >= deadline)
                {
                    animator.ResetTrigger("Attack");
                    Debug.LogWarning($"[{GetType().Name}] Attack transition did not enter {stateName}. Check Controller conditions.", this);
                    yield break;
                }
                yield return null;
            }
            while (animator != null && animator.isActiveAndEnabled &&
                   animator.GetCurrentAnimatorStateInfo(0).fullPathHash == hash)
            {
                // Recover if an attack clip has finished but its return transition is missing.
                if (!animator.IsInTransition(0) && animator.GetCurrentAnimatorStateInfo(0).normalizedTime >= 1f)
                {
                    EndAttackHit();
                    animator.Play("Base Layer.IDLE", 0, 0f);
                    yield return null;
                    break;
                }
                yield return null;
            }
            // Keep the action locked until the outgoing blend has also finished.
            while (animator != null && animator.isActiveAndEnabled && animator.IsInTransition(0))
                yield return null;
            if (animator != null) animator.ResetTrigger("Attack");
        }

        public void BeginAttackHit()
        {
            if (owner == null || owner.State != EnemyState.Attacking || currentAttack == null || hitWindowOpen) return;
            hitWindowOpen = true;
            if (currentAttack.hitbox != null) currentAttack.hitbox.BeginHit(currentAttack.damage, gameObject);
        }
        public void EndAttackHit()
        {
            if (currentAttack != null && currentAttack.hitbox != null) currentAttack.hitbox.EndHit();
            hitWindowOpen = false;
        }
        public void CancelAttack()
        {
            if (currentAttack == null) return;
            if (attackRoutine != null) StopCoroutine(attackRoutine);
            attackRoutine = null;
            EndAttackHit();
            currentAttack = null;
            if (animator != null) animator.ResetTrigger("Attack");
            if (owner != null && owner.State == EnemyState.Attacking)
            {
                owner.EndAttack();
                if (animator != null && animator.isActiveAndEnabled) animator.Play("Base Layer.IDLE", 0, 0f);
            }
        }
    }
}
