using UnityEngine;

namespace Domain.Enemy
{
    public class Vespa : EnemyBase
    {
        [Header("Behaviour selection")]
        [SerializeField, Min(0f)] private float idleWeight = 1f;
        [SerializeField, Min(0f)] private float walkWeight = 1f;
        [SerializeField, Min(0f)] private float wanderRadius = 3f;

        private void Update()
        {
            if (!CanAct) { resumeWithIdle = true; return; }
            // Pursuit and attacks take priority over random wandering.
            if (UpdateTargetAcquisition())
            {
                Movement.StopWandering();
                resumeWithIdle = true;
                if (InAttackRange)
                {
                    Movement.StopChasing();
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
                Movement.BeginIdle();
                return;
            }
            if (Time.time < Movement.ChooseAt) return;
            float walk = wanderRadius > 0f && MoveSpeed > 0f ? Mathf.Max(0f, walkWeight) : 0f;
            float idle = Mathf.Max(0f, idleWeight);
            float choice = Random.value * (idle + walk);
            if (walk > 0f && choice >= idle)
            {
                Movement.BeginWandering(Movement.WanderCenter + Random.insideUnitCircle * wanderRadius);
            }
            else Movement.BeginIdle();
        }

        private void FixedUpdate()
        {
            if (!CanAct || State != EnemyState.Chasing) return;
            if (!UpdateTargetAcquisition() || InAttackRange)
            {
                Movement.StopChasing();
                SetMoving(false);
                resumeWithIdle = true;
                return;
            }
            if (!Movement.IsChasing) Movement.BeginChaseStep();
        }

    }
}
