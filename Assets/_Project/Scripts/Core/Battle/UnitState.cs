using System;
using System.Collections.Generic;
using CrownlessWarband.Core.AI;

namespace CrownlessWarband.Core.Battle
{
    [Serializable]
    public struct FormationPosition : IEquatable<FormationPosition>
    {
        public RowType Row;
        public int Column; // 0, 1, 2 (Tối đa 3 slot mỗi hàng)

        public FormationPosition(RowType row, int column)
        {
            Row = row;
            Column = column;
        }

        public bool Equals(FormationPosition other) => Row == other.Row && Column == other.Column;
        public override string ToString() => $"{Row}[{Column}]";
    }

    [Serializable]
    public class UnitState
    {
        public string InstanceId;
        public string CharacterDataId;
        public string Name;
        public TeamSide Team;
        public UnitRole Role;
        public FormationPosition Position;

        // Base & Current Stats
        public int MaxHP;
        public int CurrentHP;
        public int MaxEnergy;
        public int CurrentEnergy;
        public int Attack;
        public int Defense;
        public int Speed;
        public int Shield;
        public int CritChance = 1; // Tỉ lệ chí mạng (%) — mặc định 1%, riêng Xạ Thủ (Ranger) 10%
        public int HealAndShieldPowerPercent = 0; // % cộng thêm cho hiệu quả Hồi máu & Tạo lá chắn (0 = 100% gốc)

        public int EffectiveCritChance => Math.Min(100, Math.Max(0, CritChance > 0 ? CritChance : GetDefaultCritChance(Role)));
        public float HealAndShieldMultiplier => Math.Max(0.1f, 1.0f + (HealAndShieldPowerPercent / 100.0f));

        public static int GetDefaultCritChance(UnitRole role)
        {
            return role == UnitRole.Ranger ? 10 : 1;
        }

        // AI & Threat Metrics (Phục vụ F3 AI Debug Mode)
        public float BaseThreat;
        public bool IsMarked;
        public bool IsStunned;
        public string ProtectingAllyId; // ID đồng minh mà Guardian đang bảo vệ (Interception)
        public UnitAIPolicy AIPolicy = new UnitAIPolicy();
        public EnemyAffixType Affix = EnemyAffixType.None;
        public int BossPhase = 0; // 0 for normal units; 1, 2, 3 for Boss phases (GDD Section 38)

        // Skills
        public List<SkillInstance> Skills = new List<SkillInstance>();

        // Hàng đợi kỹ năng người chơi nhấn kích hoạt (dùng ngay khi đến lượt unit trong chế độ Manual & SemiAuto)
        public string QueuedSkillId;
        public string QueuedSkillTargetId;

        public bool IsAlive => CurrentHP > 0;
        public float HPPercentage => MaxHP > 0 ? (float)CurrentHP / MaxHP : 0f;

        /// <summary>
        /// Kiểm tra unit có thiên hướng đánh xa hay không (dựa trên đòn đánh cơ bản hoặc vai trò).
        /// </summary>
        public bool IsRangedUnit
        {
            get
            {
                SkillInstance basic = GetBasicAttack();
                if (basic != null)
                {
                    return basic.IsRangedSkill;
                }
                return Role == UnitRole.Ranger || Role == UnitRole.Mage || Role == UnitRole.Medic;
            }
        }

        /// <summary>
        /// Kiểm tra unit là cận chiến (bị chi phối bởi quy tắc che chắn theo làn trên lưới 3x3).
        /// </summary>
        public bool IsMeleeUnit => !IsRangedUnit;

        public SkillInstance GetBasicAttack()
        {
            for (int i = 0; i < Skills.Count; i++)
            {
                if (Skills[i].Slot == SkillSlotType.BasicAttack)
                {
                    return Skills[i];
                }
            }
            return null;
        }

        public IEnumerable<SkillInstance> GetReadySkills()
        {
            for (int i = 0; i < Skills.Count; i++)
            {
                if (Skills[i].IsReady(CurrentEnergy))
                {
                    yield return Skills[i];
                }
            }
        }

        public UnitState() { }

        public UnitState(string instanceId, string name, TeamSide team, UnitRole role, FormationPosition pos,
                         int maxHp, int atk, int def, int spd)
        {
            InstanceId = instanceId;
            Name = name;
            Team = team;
            Role = role;
            Position = pos;
            MaxHP = maxHp;
            CurrentHP = maxHp;
            MaxEnergy = 100;
            CurrentEnergy = 0;
            Attack = atk;
            Defense = def;
            Speed = spd;
            CritChance = GetDefaultCritChance(role);
            HealAndShieldPowerPercent = 0;
        }
    }
}