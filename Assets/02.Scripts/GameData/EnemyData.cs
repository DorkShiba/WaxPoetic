using UnityEngine;

namespace GameData
{
    [CreateAssetMenu(fileName = "New Enemy Data", menuName = "Data/Enemy")]
    public class EnemyData : EntityData
    {
        [SerializeField] private EnemyStat enemyStat;
        [SerializeField, Min(0)] private int expReward;

        public int ExpReward => expReward;
        public EnemyStat EnemyStat => enemyStat;
        public int Level => enemyStat.commonStat.level;
        public float MaxHP => enemyStat.commonStat.maxHP;
        public float AtkPower => enemyStat.commonStat.attackPower;
        public float DfsPower => enemyStat.commonStat.defensePower;
        public float CritRate => enemyStat.commonStat.critRate;
        public float CritDamage => enemyStat.commonStat.critDamage;
        public float HpRegen => enemyStat.commonStat.hpRegen;
        public float AtkSpd => enemyStat.commonStat.attackSpeed;
        public float Spd => enemyStat.commonStat.speed;
        public float DetectionRadius => enemyStat.detectionRadius;
        public float DisengageRadius => enemyStat.disengageRadius;
    }
}
