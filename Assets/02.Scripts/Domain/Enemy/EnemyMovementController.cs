using DG.Tweening;
using UnityEngine;

namespace Domain.Enemy
{
    [DisallowMultipleComponent]
    public class EnemyMovementController : MonoBehaviour
    {
        [SerializeField] private Vector2 idleDuration = new Vector2(1f, 3f);
        [SerializeField] private Vector2 walkDuration = new Vector2(1f, 3f);
        [SerializeField, Min(0.01f)] private float arrivalDistance = 0.1f;
        [Tooltip("Solid obstacle layers only; exclude Player, Enemy and Item.")]
        [SerializeField] private LayerMask obstacleLayers;
        [SerializeField, Min(0f)] private float obstacleRadius = 0.15f;

        private Tween wanderTween;
        private Tween chaseTween;
        private const float ChaseStepDuration = 0.1f;
        private EnemyBase owner;
        private readonly RaycastHit2D[] obstacleHits = new RaycastHit2D[1];

        public float MoveSpeed => owner != null ? owner.MoveSpeed : 0f;
        public Vector2 WanderCenter { get; private set; }
        public float ChooseAt { get; private set; }
        public bool IsChasing => chaseTween != null;

        internal void Initialize(EnemyBase enemy) => owner = enemy;

        protected virtual void OnDisable() => StopMovement();

        public void StopMovement()
        {
            StopWandering();
            StopChasing();
        }

        internal void ResetMovement()
        {
            WanderCenter = transform.position;
            if (owner.CanAct) BeginIdle();
            else StopMovement();
        }

        private static float Duration(Vector2 range)
        {
            float min = Mathf.Max(0.1f, Mathf.Min(range.x, range.y));
            return Random.Range(min, Mathf.Max(min, Mathf.Max(range.x, range.y)));
        }

        public virtual void BeginIdle()
        {
            StopMovement();
            if (owner == null || !owner.CanAct) return;
            owner.SetMoving(false);
            ChooseAt = Time.time + Duration(idleDuration);
        }

        public virtual void BeginChaseStep()
        {
            float speed = MoveSpeed;
            if (!isActiveAndEnabled || chaseTween != null || speed <= 0f || !owner.CanAct ||
                owner.State != EnemyState.Chasing) return;

            Vector2 position = transform.position;
            Vector2 endpoint = Vector2.MoveTowards(position, owner.GetApproachDestination(), speed * ChaseStepDuration);
            float distance = Vector2.Distance(position, endpoint);
            if (distance <= 0f) return;

            Vector2 next = position;
            chaseTween = DOTween.To(() => next, value => next = value, endpoint, distance / speed)
                .SetEase(Ease.Linear)
                .SetUpdate(UpdateType.Fixed)
                .OnUpdate(() =>
                {
                    // DOTween can update before this component's FixedUpdate.
                    if (!owner.CanAct || owner.State != EnemyState.Chasing || !owner.UpdateTargetAcquisition() || chaseTween == null ||
                        owner.InAttackRange || !TryMoveTo(next))
                    {
                        StopChasing();
                    }
                })
                .OnComplete(() => chaseTween = null);
        }

        public void StopChasing()
        {
            Tween tween = chaseTween;
            chaseTween = null;
            tween?.Kill();
        }

        public virtual void BeginWandering(Vector2 goal)
        {
            if (!isActiveAndEnabled || owner == null || !owner.CanAct) return;
            StopMovement();
            Vector2 position = transform.position;
            float travelDistance = Vector2.Distance(position, goal) - arrivalDistance;
            if (MoveSpeed <= 0f || travelDistance <= 0f)
            {
                BeginIdle();
                return;
            }

            Vector2 next = position;
            Vector2 endpoint = Vector2.MoveTowards(position, goal, travelDistance);
            owner.SetMoving(true);
            ChooseAt = Time.time + Duration(walkDuration);
            wanderTween = DOTween.To(() => next, value => next = value, endpoint, travelDistance / MoveSpeed)
                .SetEase(Ease.Linear)
                .SetUpdate(UpdateType.Fixed)
                .OnUpdate(() =>
                {
                    if (owner.State != EnemyState.Moving || !owner.CanAct || owner.UpdateTargetAcquisition())
                    {
                        StopWandering();
                        owner.SetMoving(false);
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

        public void StopWandering()
        {
            Tween tween = wanderTween;
            wanderTween = null;
            tween?.Kill();
        }

        protected virtual bool TryMoveTo(Vector2 next)
        {
            Vector2 position = transform.position;
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(obstacleLayers);
            Vector2 delta = next - position;
            if (delta.sqrMagnitude > 0f && Physics2D.CircleCast(position, obstacleRadius, delta.normalized,
                filter, obstacleHits, delta.magnitude) > 0)
            {
                return false;
            }
            transform.position = new Vector3(next.x, next.y, transform.position.z);
            owner.FaceHorizontal(delta.x);
            return true;
        }
    }
}
