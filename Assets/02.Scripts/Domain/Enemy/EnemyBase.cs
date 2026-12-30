using System;
using System.Collections;
using UnityEngine;
using Interfaces;
using Domain.Combat;
using GameData;

namespace Domain.Enemy
{
    /// <summary>
    /// Shared health and hit reactions for enemies implementing ICombatant.
    /// Visual feedback (flash, knockback, death fade) is delegated to HitReactionController.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    [RequireComponent(typeof(HitReactionController))]
    [RequireComponent(typeof(EnemyAttackController))]
    [RequireComponent(typeof(EnemyMovementController))]
    public abstract partial class EnemyBase : Systems.Poolable, ICombatant
    {
        protected Transform target;
        protected bool resumeWithIdle;
        protected EnemyMovementController Movement { get; private set; }
        internal float MoveSpeed => Data != null ? Data.Spd : 1f;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Transform attackHitboxes;
        [SerializeField] private EnemyData enemyData;
        [SerializeField] protected float currentHealth;
        [SerializeField] protected HitReactionController hitReaction;
        private Collider2D body;
        private bool restoreBody;

        /// <summary>
        /// Reports the incoming damage and the remaining health after subtraction, before death handling.
        /// </summary>
        public event Action<DamageInfo, float> DamageTaken;

        protected EnemyAttackController AttackController { get; private set; }
        protected EnemyData Data => enemyData;
        protected float MaxHealth => Data != null ? Data.MaxHP : 1000f;
        protected Transform PlayerTarget
        {
            get
            {
                var player = Systems.Managers.ActivePlayer;
                return player != null ? player.transform : null;
            }
        }

        protected virtual void Awake()
        {
            body = GetComponent<Collider2D>();
            currentHealth = MaxHealth;
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (animator == null) animator = GetComponent<Animator>();
            if (hitReaction == null) hitReaction = GetComponent<HitReactionController>();
            AttackController = GetComponent<EnemyAttackController>();
            AttackController.Initialize(this, animator);
            Movement = GetComponent<EnemyMovementController>();
            Movement.Initialize(this);
        }

        protected virtual void OnEnable()
        {
            if (State != EnemyState.Dead) return;
            currentHealth = MaxHealth;
            State = EnemyState.Idle;
            if (restoreBody) body.enabled = true;
            if (animator != null && animator.isActiveAndEnabled)
            {
                animator.Rebind();
                animator.Update(0f);
            }
            AttackController.ResetCooldowns();
            ResetBehaviour();
        }

        protected virtual void Start()
        {
            ResetBehaviour();
        }

        // Call after placement when reusing a pooled monster.
        public virtual void ResetBehaviour()
        {
            targetAcquired = false;
            resumeWithIdle = false;
            Movement.ResetMovement();
        }

        public virtual void TakeDamage(DamageInfo damageInfo)
        {
            if (!isActiveAndEnabled || State == EnemyState.Dead) return;
            Movement.StopMovement();
            currentHealth = Mathf.Max(0f, currentHealth - damageInfo.damage);
            if (currentHealth <= 0f)
            {
                State = EnemyState.Dead;
                GiveReward();
                AttackController.CancelAttack();
                StopHitRoutine();
                restoreBody = body.enabled;
                body.enabled = false;
                DamageTaken?.Invoke(damageInfo, 0f);
                if (isActiveAndEnabled) Die();
                return;
            }
            bool allowKnockback = AttackController.AllowsKnockback;
            bool interrupt = State != EnemyState.Attacking || AttackController.CanInterrupt;
            if (interrupt) EnterHitState();
            DamageTaken?.Invoke(damageInfo, currentHealth);
            Debug.Log($"[{GetType().Name}] Took {damageInfo.damage} dmg at point {damageInfo.hitPoint} from {damageInfo.attacker?.name}. HP remaining: {currentHealth}/{MaxHealth}");

            // Suppress knockback if the enemy is mid-attack and knockback is disabled for that pattern.
            var info = damageInfo;
            if (!allowKnockback) info.knockbackForce = 0f;
            hitReaction?.OnHit(info);
        }

        protected virtual void OnDisable()
        {
            Movement.StopMovement();
            AttackController.CancelAttack();
            StopHitRoutine();
            if (State != EnemyState.Dead) State = EnemyState.Idle;
        }

        protected virtual void GiveReward()
        {
            var player = Systems.Managers.ActivePlayer;
            if (player == null || Data == null) return;

            player.AddExp(Data.ExpReward);
        }

        protected virtual void Die() => StartCoroutine(DeathRoutine());

        private IEnumerator DeathRoutine()
        {
            if (animator != null && animator.isActiveAndEnabled)
                animator.SetBool("IsMoving", false);
            yield return hitReaction.PlayDeath("Base Layer.DIE");
            if (State != EnemyState.Dead || !gameObject.activeSelf) yield break;
            // Pool.CreateObject may have bound the prefab's separate Poolable component.
            var pool = Owner ?? GetComponent<Systems.Poolable>().Owner;
            if (pool != null) pool.Release(gameObject);
            else gameObject.SetActive(false);
        }
    }
}
