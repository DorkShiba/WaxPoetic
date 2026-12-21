using System;
using UnityEngine;
using Interfaces;
using Domain.Combat;
using GameData;

namespace Domain.Enemy
{
    /// <summary>
    /// Shared health and hit reactions for enemies implementing ICombatant.
    /// Visual feedback (flash, knockback, death fade) is delegated to HitReactionController.
    /// Subclasses define what happens when health is depleted.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    [RequireComponent(typeof(HitReactionController))]
    public abstract partial class EnemyBase : Systems.Poolable, ICombatant
    {
        [SerializeField] private EnemyData enemyData;
        [SerializeField] protected float currentHealth;
        [SerializeField] protected HitReactionController hitReaction;

        /// <summary>
        /// Reports the incoming damage and the remaining health after subtraction, before death handling.
        /// </summary>
        public event Action<DamageInfo, float> DamageTaken;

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
            if (animator == null) animator = GetComponent<Animator>();
            if (hitReaction == null) hitReaction = GetComponent<HitReactionController>();
        }

        protected virtual void Start()
        {
            currentHealth = MaxHealth;
        }

        public virtual void TakeDamage(DamageInfo damageInfo)
        {
            if (!isActiveAndEnabled || State == EnemyState.Dead) return;
            bool allowKnockback = currentAttack == null || currentAttack.allowKnockback;
            bool interrupt = State != EnemyState.Attacking || currentAttack == null || currentAttack.interruptible;
            if (interrupt) EnterHitState();
            currentHealth -= damageInfo.damage;
            DamageTaken?.Invoke(damageInfo, currentHealth);
            Debug.Log($"[{GetType().Name}] Took {damageInfo.damage} dmg at point {damageInfo.hitPoint} from {damageInfo.attacker?.name}. HP remaining: {currentHealth}/{MaxHealth}");

            // Suppress knockback if the enemy is mid-attack and knockback is disabled for that pattern.
            var info = damageInfo;
            if (!allowKnockback) info.knockbackForce = 0f;
            hitReaction?.OnHit(info);

            if (currentHealth <= 0f)
            {
                CancelAttack();
                StopHitRoutine();
                State = EnemyState.Dead;
                hitReaction?.OnDie();
                Die();
            }
        }

        protected virtual void OnDisable()
        {
            CancelAttack();
            StopHitRoutine();
            if (State != EnemyState.Dead) State = EnemyState.Idle;
        }

        protected abstract void Die();
    }
}
