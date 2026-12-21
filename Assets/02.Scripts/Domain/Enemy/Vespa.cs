using System.Collections;
using DG.Tweening;
using Domain.Combat;
using UnityEngine;

namespace Domain.Enemy
{
    public class Vespa : EnemyBase
    {
        private Transform target;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Transform attackHitboxes;
        [SerializeField] private EnemyAttackSettings[] attacks = { new EnemyAttackSettings() };
        private float[] readyAt;
        private bool targetAcquired;
        [Header("Behaviour selection")]
        [SerializeField] private Vector2 idleDuration = new Vector2(1f, 3f);
        [SerializeField] private Vector2 walkDuration = new Vector2(1f, 3f);
        [SerializeField, Min(0f)] private float idleWeight = 1f;
        [SerializeField, Min(0f)] private float walkWeight = 1f;
        [SerializeField, Min(0f)] private float wanderRadius = 3f;
        [SerializeField, Min(0.01f)] private float arrivalDistance = 0.1f;
        [Tooltip("Solid obstacle layers only; exclude Player, Enemy and Item.")]
        [SerializeField] private LayerMask obstacleLayers;
        private Vector2 wanderCenter;
        private Tween wanderTween;
        private Tween chaseTween;
        private const float ChaseStepDuration = 0.1f;
        private float chooseAt;
        private bool resumeWithIdle;

        private float MoveSpeed => Data != null ? Data.Spd : 1f;

        protected override void Start()
        {
            base.Start();
            ResetBehaviour();
        }

        // Call after placement when reusing a pooled monster.
        public void ResetBehaviour()
        {
            StopWandering();
            StopChasing();
            wanderCenter = transform.position;
            targetAcquired = false;
            resumeWithIdle = false;
            if (CanAct) BeginIdle();
        }

        private static float Duration(Vector2 range)
        {
            float min = Mathf.Max(0.1f, Mathf.Min(range.x, range.y));
            return Random.Range(min, Mathf.Max(min, Mathf.Max(range.x, range.y)));
        }

        private void BeginIdle()
        {
            StopWandering();
            StopChasing();
            SetMoving(false);
            chooseAt = Time.time + Duration(idleDuration);
        }

        private void Update()
        {
            if (!CanAct) { resumeWithIdle = true; return; }
            // Pursuit and attacks take priority over random wandering.
            if (UpdateTargetAcquisition())
            {
                StopWandering();
                resumeWithIdle = true;
                if (SelectPattern(requireReady: false) >= 0)
                {
                    StopChasing();
                    SetMoving(false);
                    Attack();
                }
                else
                {
                    SetMoving(true);
                    State = EnemyState.Chasing;
                }
                return;
            }
            if (resumeWithIdle)
            {
                resumeWithIdle = false;
                BeginIdle();
                return;
            }
            if (Time.time < chooseAt) return;
            float walk = wanderRadius > 0f && MoveSpeed > 0f ? Mathf.Max(0f, walkWeight) : 0f;
            float idle = Mathf.Max(0f, idleWeight);
            float choice = Random.value * (idle + walk);
            if (walk > 0f && choice >= idle)
            {
                BeginWandering(wanderCenter + Random.insideUnitCircle * wanderRadius);
            }
            else BeginIdle();
        }

        private void FixedUpdate()
        {
            if (!CanAct || State != EnemyState.Chasing) return;
            if (!UpdateTargetAcquisition() || SelectPattern(requireReady: false) >= 0)
            {
                StopChasing();
                SetMoving(false);
                resumeWithIdle = true;
                return;
            }
            if (chaseTween == null) BeginChaseStep();
        }

        private void BeginChaseStep()
        {
            float speed = MoveSpeed;
            if (speed <= 0f) return;

            Vector2 position = transform.position;
            Vector2 endpoint = Vector2.MoveTowards(position, GetApproachDestination(), speed * ChaseStepDuration);
            float distance = Vector2.Distance(position, endpoint);
            if (distance <= 0f) return;

            Vector2 next = position;
            chaseTween = DOTween.To(() => next, value => next = value, endpoint, distance / speed)
                .SetEase(Ease.Linear)
                .SetUpdate(UpdateType.Fixed)
                .OnUpdate(() =>
                {
                    // DOTween can update before this component's FixedUpdate.
                    if (!CanAct || State != EnemyState.Chasing || !UpdateTargetAcquisition() || chaseTween == null ||
                        SelectPattern(requireReady: false) >= 0 || !TryMoveTo(next))
                    {
                        StopChasing();
                    }
                })
                .OnComplete(() => chaseTween = null);
        }

        private void StopChasing()
        {
            Tween tween = chaseTween;
            chaseTween = null;
            tween?.Kill();
        }

        private void BeginWandering(Vector2 goal)
        {
            StopWandering();
            Vector2 position = transform.position;
            float travelDistance = Vector2.Distance(position, goal) - arrivalDistance;
            if (travelDistance <= 0f)
            {
                BeginIdle();
                return;
            }

            Vector2 next = position;
            Vector2 endpoint = Vector2.MoveTowards(position, goal, travelDistance);
            SetMoving(true);
            chooseAt = Time.time + Duration(walkDuration);
            wanderTween = DOTween.To(() => next, value => next = value, endpoint, travelDistance / MoveSpeed)
                .SetEase(Ease.Linear)
                .SetUpdate(UpdateType.Fixed)
                .OnUpdate(() =>
                {
                    if (State != EnemyState.Moving || !CanAct || UpdateTargetAcquisition())
                    {
                        StopWandering();
                        SetMoving(false);
                    }
                    else if (!TryMoveTo(next)) BeginIdle();
                })
                .OnComplete(() =>
                {
                    if (wanderTween == null) return;
                    wanderTween = null;
                    BeginIdle();
                });
        }

        private void StopWandering()
        {
            Tween tween = wanderTween;
            wanderTween = null;
            tween?.Kill();
        }

        protected override void OnDisable()
        {
            StopWandering();
            StopChasing();
            base.OnDisable();
        }

        public override void TakeDamage(DamageInfo damageInfo)
        {
            StopWandering();
            StopChasing();
            base.TakeDamage(damageInfo);
        }

        private bool TryMoveTo(Vector2 next)
        {
            Vector2 position = transform.position;
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(obstacleLayers);
            Vector2 delta = next - position;
            if (delta.sqrMagnitude > 0f && Physics2D.CircleCast(position, 0.15f, delta.normalized,
                filter, obstacleHits, delta.magnitude) > 0)
            {
                return false;
            }
            transform.position = new Vector3(next.x, next.y, transform.position.z);
            FaceHorizontal(delta.x);
            return true;
        }
        private readonly RaycastHit2D[] obstacleHits = new RaycastHit2D[1];

        private void FaceHorizontal(float horizontal)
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

        private bool UpdateTargetAcquisition()
        {
            Transform playerTarget = PlayerTarget;
            if (target != playerTarget)
            {
                StopChasing();
                target = playerTarget;
                targetAcquired = false;
            }

            if (target == null || !target.gameObject.activeInHierarchy)
                return targetAcquired = false;
            float distance = Vector2.Distance(transform.position, target.position);
            float detectionRadius = Data != null ? Data.DetectionRadius : 3f;
            float disengageRadius = Data != null ? Data.DisengageRadius : 5f;
            float radius = targetAcquired ? Mathf.Max(detectionRadius, disengageRadius) : detectionRadius;
            return targetAcquired = distance <= radius;
        }

        private Vector2 GetApproachDestination()
        {
            Vector2 position = transform.position;
            Vector2 targetPosition = target.position;
            float distance = Vector2.Distance(position, targetPosition);
            EnemyAttackSettings nearest = null;
            float gap = float.PositiveInfinity;
            foreach (var pattern in attacks)
            {
                if (pattern == null || pattern.maxRange < pattern.minRange || pattern.maxRange < 0f) continue;
                float candidateGap = Mathf.Abs(distance - Mathf.Clamp(distance, Mathf.Max(0f, pattern.minRange), pattern.maxRange));
                if (candidateGap < gap) { gap = candidateGap; nearest = pattern; }
            }
            if (nearest == null) return position;
            // Aim slightly inside a valid range, rather than overshooting into the player.
            float range = (Mathf.Max(0f, nearest.minRange) + nearest.maxRange) * 0.5f;
            Vector2 outward = distance > 0.001f ? (position - targetPosition) / distance : Vector2.right;
            return targetPosition + outward * range;
        }

        protected override void Awake()
        {
            base.Awake();
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            readyAt = new float[attacks.Length];
        }

        private int SelectPattern(bool requireReady = true)
        {
            if (!CanAct || target == null || !target.gameObject.activeInHierarchy) return -1;
            float distance = Vector2.Distance(transform.position, target.position);
            int selected = -1;
            for (int i = 0; i < attacks.Length; i++)
            {
                var pattern = attacks[i];
                if (pattern == null || (requireReady && Time.time < readyAt[i])) continue;
                if (distance < pattern.minRange || distance > pattern.maxRange) continue;
                if (selected < 0 || pattern.priority > attacks[selected].priority) selected = i;
            }
            return selected;
        }

        public override void Attack()
        {
            int selected = SelectPattern();
            if (selected < 0) return;
            var chosen = attacks[selected];
            if (TryStartAttack(chosen, ExecutePattern(selected, chosen)))
            {
                FaceHorizontal(target.position.x - transform.position.x);
                readyAt[selected] = Time.time + Mathf.Max(0f, chosen.cooldown);
            }
        }
        // Add pattern-specific routines here when movement/projectile rules are defined.
        protected virtual IEnumerator ExecutePattern(int index, EnemyAttackSettings pattern)
        {
            yield return TriggerAttackMotion(pattern.animatorState);
        }

        protected override void Die()
        {
            Debug.Log("[Vespa] Health depleted. Resetting health.");
            currentHealth = MaxHealth;
            State = EnemyState.Idle;
        }
    }
}
