using System.Collections;
using UnityEngine;

namespace Domain.Enemy
{
    public enum EnemyState { Idle, Moving, Attacking, Hit, Dead, Chasing }

    public abstract partial class EnemyBase
    {
        [SerializeField] protected Animator animator;
        private Coroutine hitRoutine;
        public EnemyState State { get; protected set; } = EnemyState.Idle;
        public bool CanAct => isActiveAndEnabled && (State == EnemyState.Idle || State == EnemyState.Moving || State == EnemyState.Chasing);

        public virtual void Attack()
        {
            if (AttackController.TryAttack(target))
                FaceHorizontal(target.position.x - transform.position.x);
        }

        protected internal virtual void FaceHorizontal(float horizontal)
        {
            if (horizontal == 0f) return;

            bool faceRight = horizontal > 0f;
            if (spriteRenderer != null) spriteRenderer.flipX = faceRight;
            if (attackHitboxes != null)
            {
                Vector3 scale = attackHitboxes.localScale;
                float width = Mathf.Abs(scale.x);
                scale.x = faceRight ? -width : width;
                attackHitboxes.localScale = scale;
            }
        }

        internal void BeginAttack()
        {
            hitReaction?.CancelKnockback();
            State = EnemyState.Attacking;
        }

        internal void EndAttack()
        {
            if (State == EnemyState.Attacking) State = EnemyState.Idle;
        }

        public void SetMoving(bool moving)
        {
            if (!CanAct) return;
            State = moving ? EnemyState.Moving : EnemyState.Idle;
            if (animator != null) animator.SetBool("IsMoving", moving);
        }

        private IEnumerator PlayHitState(string stateName)
        {
            int hash = Animator.StringToHash(stateName);
            animator.ResetTrigger("Attack");
            animator.Play(hash, 0, 0f);
            yield return null;
            while (animator != null && animator.isActiveAndEnabled)
            {
                var state = animator.GetCurrentAnimatorStateInfo(0);
                if (state.fullPathHash != hash) break;
                if (!animator.IsInTransition(0) && state.normalizedTime >= 1f)
                {
                    animator.Play("Base Layer.IDLE", 0, 0f);
                    yield return null;
                    break;
                }
                yield return null;
            }
        }

        // Animation Events on the monster's Animator, separate from player events.
        private void EnterHitState()
        {
            AttackController.CancelAttack();
            StopHitRoutine();
            State = EnemyState.Hit;
            if (animator != null) animator.SetBool("IsMoving", false);
            hitRoutine = StartCoroutine(PlayHitMotion());
        }
        private IEnumerator PlayHitMotion()
        {
            yield return null;
            int hash = Animator.StringToHash("Base Layer.HIT");
            if (animator != null && animator.isActiveAndEnabled && animator.HasState(0, hash))
            {
                // Direct restart makes repeated hits deterministic and avoids queued triggers.
                animator.ResetTrigger("HIt");
                yield return PlayHitState("Base Layer.HIT");
            }
            else yield return new WaitForSeconds(0.2f);
            hitRoutine = null;
            if (State == EnemyState.Hit) State = EnemyState.Idle;
        }
        private void StopHitRoutine()
        {
            if (hitRoutine != null) StopCoroutine(hitRoutine);
            hitRoutine = null;
        }

    }
}
