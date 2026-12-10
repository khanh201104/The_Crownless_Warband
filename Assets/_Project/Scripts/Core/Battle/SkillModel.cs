using System;

namespace CrownlessWarband.Core.Battle
{
    public enum SkillSlotType
    {
        BasicAttack,
        Skill1,
        Skill2,
        Ultimate
    }

    public enum SkillTargetType
    {
        SingleEnemy,
        AllEnemies,
        EnemyRow,
        SingleAlly,
        Self,
        LowestHpAlly,
        AllAllies
    }

    public enum SkillEffectType
    {
        Damage,
        Heal,
        Shield,
        Stun,
        Mark,
        ProtectAlly,
        ExecuteDamage,
        LifestealDamage
    }

    /// <summary>
    /// Phân loại tầm đánh và vai trò của kỹ năng trong lưới chiến đấu 3x3.
    /// </summary>
    public enum SkillCategory
    {
        /// <summary>Kỹ năng cận chiến: chỉ đánh mục tiêu không bị che chắn phía trước trong cùng làn.</summary>
        Melee = 0,

        /// <summary>Kỹ năng tầm xa: có thể nhắm mọi mục tiêu địch trên toàn bộ lưới 3x3.</summary>
        Ranged = 1,

        /// <summary>Kỹ năng hỗ trợ: hồi máu, tạo giáp, che chắn cho đồng đội hoặc bản thân.</summary>
        Support = 2
    }

    [Serializable]
    public class SkillInstance
    {
        public string SkillId;
        public string Name;
        public SkillSlotType Slot;
        public SkillControlMode ControlMode;
        public SkillTargetType TargetType;
        public SkillEffectType EffectType;
        public int EnergyCost;
        public int CooldownTurns;
        public int CurrentCooldown;
        public float PowerMultiplier;
        public bool CanTargetBackline;

        public SkillInstance() { }

        public SkillInstance(
            string skillId,
            string name,
            SkillSlotType slot,
            SkillControlMode controlMode,
            SkillTargetType targetType,
            SkillEffectType effectType,
            int energyCost,
            int cooldownTurns,
            float powerMultiplier,
            bool canTargetBackline = false)
        {
            SkillId = skillId;
            Name = name;
            Slot = slot;
            ControlMode = controlMode;
            TargetType = targetType;
            EffectType = effectType;
            EnergyCost = energyCost;
            CooldownTurns = cooldownTurns;
            CurrentCooldown = 0;
            PowerMultiplier = powerMultiplier;
            CanTargetBackline = canTargetBackline;
        }

        public bool IsReady(int currentUnitEnergy)
        {
            return CurrentCooldown <= 0 && currentUnitEnergy >= EnergyCost;
        }

        /// <summary>
        /// Kỹ năng thuộc nhóm Hỗ trợ (buff/heal/shield/bảo vệ đồng đội hoặc bản thân).
        /// </summary>
        public bool IsSupportSkill =>
            TargetType == SkillTargetType.Self ||
            TargetType == SkillTargetType.SingleAlly ||
            TargetType == SkillTargetType.LowestHpAlly ||
            TargetType == SkillTargetType.AllAllies ||
            EffectType == SkillEffectType.Heal ||
            EffectType == SkillEffectType.Shield ||
            EffectType == SkillEffectType.ProtectAlly;

        /// <summary>
        /// Phân loại kỹ năng (Cận chiến / Tầm xa / Hỗ trợ) suy xuất từ TargetType, EffectType và CanTargetBackline.
        /// Dùng thuộc tính tính toán để giữ tương thích 100% với dữ liệu save JSON cũ.
        /// </summary>
        public SkillCategory Category =>
            IsSupportSkill
                ? SkillCategory.Support
                : ((CanTargetBackline || TargetType == SkillTargetType.AllEnemies)
                    ? SkillCategory.Ranged
                    : SkillCategory.Melee);

        /// <summary>Kỹ năng đánh gần: bị chặn nếu phía trước mục tiêu cùng làn có đồng đội còn sống.</summary>
        public bool IsMeleeSkill => Category == SkillCategory.Melee;

        /// <summary>Kỹ năng đánh xa: được phép nhắm mọi mục tiêu địch trên lưới 3x3.</summary>
        public bool IsRangedSkill => Category == SkillCategory.Ranged;
    }
}
