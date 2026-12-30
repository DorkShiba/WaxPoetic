using UnityEngine;

namespace Domain.Enemy
{
    public abstract partial class EnemyBase
    {
        private bool targetAcquired;

        internal bool InAttackRange => AttackController.SelectPattern(target, requireReady: false) != null;

        protected internal virtual bool UpdateTargetAcquisition()
        {
            Transform playerTarget = PlayerTarget;
            if (target != playerTarget)
            {
                Movement.StopChasing();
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

        // Predict FaceHorizontal without flipping the live hitbox during a range query.
        internal bool TryGetMeleeAim(EnemyAttackSettings pattern, Transform victim,
            out Vector2 destination, out bool aligned)
        {
            destination = transform.position;
            aligned = false;
            if (pattern.hitbox == null || !pattern.hitbox.isActiveAndEnabled ||
                pattern.hitbox.Shape is not BoxCollider2D box ||
                !victim.TryGetComponent<Collider2D>(out var body) || !body.enabled) return false;

            Matrix4x4 pose = box.transform.localToWorldMatrix;
            float dx = victim.position.x - transform.position.x;
            if (attackHitboxes != null && box.transform.IsChildOf(attackHitboxes) &&
                dx != 0f && (dx > 0f) != (attackHitboxes.localScale.x < 0f))
            {
                pose = attackHitboxes.localToWorldMatrix * Matrix4x4.Scale(new Vector3(-1f, 1f, 1f))
                    * attackHitboxes.worldToLocalMatrix * pose;
            }

            Vector2 center = body.transform.TransformPoint(body.offset);
            Vector2 offset = center - (Vector2)pose.MultiplyPoint3x4(box.offset);
            Vector2 local = pose.inverse.MultiplyVector(offset);
            // Leave some room for motion during the wind-up instead of grazing the edge.
            Vector2 inset = box.size * 0.4f;
            aligned = Mathf.Abs(local.x) <= inset.x && Mathf.Abs(local.y) <= inset.y;
            destination += offset;
            return true;
        }

        protected internal virtual Vector2 GetApproachDestination()
        {
            Vector2 position = transform.position;
            Vector2 targetPosition = target.position;
            float distance = Vector2.Distance(position, targetPosition);
            Vector2 best = position;
            float gap = float.PositiveInfinity;
            foreach (var pattern in AttackController.Attacks)
            {
                if (pattern == null || pattern.maxRange < pattern.minRange || pattern.maxRange < 0f) continue;
                float min = Mathf.Max(0f, pattern.minRange);
                Vector2 outward = distance > 0.001f ? (position - targetPosition) / distance : Vector2.right;
                Vector2 candidate;
                float candidateGap;
                if (pattern.aimWithHitbox)
                {
                    if (!TryGetMeleeAim(pattern, target, out candidate, out _)) continue;
                    Vector2 relative = candidate - targetPosition;
                    float radius = Mathf.Clamp(relative.magnitude, min, pattern.maxRange);
                    candidate = targetPosition + (relative.sqrMagnitude > 0f ? relative.normalized : outward) * radius;
                    candidateGap = Vector2.Distance(position, candidate);
                }
                else
                {
                    candidate = targetPosition + outward * ((min + pattern.maxRange) * 0.5f);
                    candidateGap = Mathf.Abs(distance - Mathf.Clamp(distance, min, pattern.maxRange));
                }
                if (candidateGap < gap) { gap = candidateGap; best = candidate; }
            }
            return best;
        }
    }
}
