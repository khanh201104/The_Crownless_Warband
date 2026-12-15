using System;
using System.Collections.Generic;
using CrownlessWarband.Core.Battle;

namespace CrownlessWarband.Core.AI
{
    /// <summary>
    /// 4 bản lưu Chiến thuật tổng thể gợi ý cho toàn đội 5 nhân vật.
    /// Khi người chơi chọn 1 bản lưu, hệ thống tự áp bộ cấu hình cá nhân tương ứng cho cả 5 tướng.
    /// </summary>
    public enum TeamTacticPreset
    {
        Default = 0, // Mặc Định
        Attack = 1,  // Tấn Công
        Defense = 2, // Phòng Thủ
        Support = 3  // Hỗ Trợ
    }

    public enum UnitBehaviorPreset
    {
        Balanced,
        Aggressive,
        Defensive,
        Support,
        Tactical
    }

    public enum TargetPriorityRule
    {
        DefaultUtility,
        MarkedFirst,
        LowestHP,
        HighestThreat,
        SupportFirst,
        FrontlineFirst
    }

    public enum SkillConditionType
    {
        Always,
        TargetHpBelow40,
        AllyHpBelow50,
        EnemiesAliveAtLeast3,
        TargetNotStunned,
        TargetNotMarked
    }

    /// <summary>
    /// Player-Configurable AI Policy (GDD Section 13, 18, 19).
    /// Cho phép người chơi cấu hình ưu tiên mục tiêu, phong cách hành vi và điều kiện thi triển kỹ năng cho từng unit.
    /// Pure C# - Không phụ thuộc UnityEngine hay MonoBehaviour.
    /// </summary>
    [Serializable]
    public class UnitAIPolicy
    {
        public UnitBehaviorPreset BehaviorPreset = UnitBehaviorPreset.Balanced;
        public TargetPriorityRule PrimaryTargetRule = TargetPriorityRule.DefaultUtility;
        public SkillConditionType SpecialSkillCondition = SkillConditionType.Always;

        public float GetTargetRuleBonus(UnitState actor, UnitState target)
        {
            if (target == null) return 0f;

            switch (PrimaryTargetRule)
            {
                case TargetPriorityRule.MarkedFirst:
                    return target.IsMarked ? 45f : 0f;

                case TargetPriorityRule.LowestHP:
                    return (1f - target.HPPercentage) * 40f;

                case TargetPriorityRule.HighestThreat:
                    return target.BaseThreat * 0.6f;

                case TargetPriorityRule.SupportFirst:
                    return (target.Role == UnitRole.Medic || target.Role == UnitRole.Mage) ? 40f : 0f;

                case TargetPriorityRule.FrontlineFirst:
                    return (target.Position.Row == RowType.Front) ? 30f : 0f;

                case TargetPriorityRule.DefaultUtility:
                default:
                    return 0f;
            }
        }

        public float GetActionPresetBonus(SkillInstance skill)
        {
            if (skill == null) return 0f;

            switch (BehaviorPreset)
            {
                case UnitBehaviorPreset.Aggressive:
                    return (skill.EffectType == SkillEffectType.Damage || skill.EffectType == SkillEffectType.ExecuteDamage) ? 20f : 0f;

                case UnitBehaviorPreset.Defensive:
                    return (skill.EffectType == SkillEffectType.Shield || skill.EffectType == SkillEffectType.ProtectAlly) ? 25f : 0f;

                case UnitBehaviorPreset.Support:
                    return (skill.EffectType == SkillEffectType.Heal || skill.EffectType == SkillEffectType.ProtectAlly) ? 25f : 0f;

                case UnitBehaviorPreset.Tactical:
                    return (skill.EffectType == SkillEffectType.Stun || skill.EffectType == SkillEffectType.Mark) ? 25f : 0f;

                case UnitBehaviorPreset.Balanced:
                default:
                    return 0f;
            }
        }

        public bool IsSkillConditionMet(BattleState state, UnitState actor, SkillInstance skill, UnitState candidateTarget, int aliveEnemyCount)
        {
            if (skill == null || skill.Slot == SkillSlotType.BasicAttack)
            {
                return true;
            }

            // AUTO: AI toàn quyền quyết định theo Utility AI, không bị ràng buộc điều kiện phụ.
            // Chỉ SEMI mới kiểm tra SpecialSkillCondition do người chơi cấu hình trong AI Policy.
            if (skill.ControlMode == SkillControlMode.Auto)
            {
                return true;
            }

            switch (SpecialSkillCondition)
            {
                case SkillConditionType.TargetHpBelow40:
                    return candidateTarget != null && candidateTarget.HPPercentage < 0.40f;

                case SkillConditionType.AllyHpBelow50:
                    return candidateTarget != null && candidateTarget.HPPercentage < 0.50f;

                case SkillConditionType.EnemiesAliveAtLeast3:
                    return aliveEnemyCount >= 3;

                case SkillConditionType.TargetNotStunned:
                    return candidateTarget != null && !candidateTarget.IsStunned;

                case SkillConditionType.TargetNotMarked:
                    return candidateTarget != null && !candidateTarget.IsMarked;

                case SkillConditionType.Always:
                default:
                    return true;
            }
        }

        /// <summary>
        /// Tạo bộ cấu hình chiến thuật cá nhân cho từng vai trò tương ứng với 1 trong 4 bản lưu Chiến thuật tổng thể.
        /// </summary>
        public static UnitAIPolicy CreateRolePolicyForTeamPreset(TeamTacticPreset preset, UnitRole role)
        {
            switch (preset)
            {
                case TeamTacticPreset.Attack:
                    switch (role)
                    {
                        case UnitRole.Guardian:
                            return new UnitAIPolicy
                            {
                                BehaviorPreset = UnitBehaviorPreset.Aggressive,
                                PrimaryTargetRule = TargetPriorityRule.FrontlineFirst,
                                SpecialSkillCondition = SkillConditionType.Always
                            };
                        case UnitRole.Vanguard:
                            return new UnitAIPolicy
                            {
                                BehaviorPreset = UnitBehaviorPreset.Aggressive,
                                PrimaryTargetRule = TargetPriorityRule.LowestHP,
                                SpecialSkillCondition = SkillConditionType.Always
                            };
                        case UnitRole.Mage:
                            return new UnitAIPolicy
                            {
                                BehaviorPreset = UnitBehaviorPreset.Aggressive,
                                PrimaryTargetRule = TargetPriorityRule.HighestThreat,
                                SpecialSkillCondition = SkillConditionType.Always
                            };
                        case UnitRole.Ranger:
                            return new UnitAIPolicy
                            {
                                BehaviorPreset = UnitBehaviorPreset.Aggressive,
                                PrimaryTargetRule = TargetPriorityRule.MarkedFirst,
                                SpecialSkillCondition = SkillConditionType.Always
                            };
                        case UnitRole.Medic:
                            return new UnitAIPolicy
                            {
                                BehaviorPreset = UnitBehaviorPreset.Aggressive,
                                PrimaryTargetRule = TargetPriorityRule.LowestHP,
                                SpecialSkillCondition = SkillConditionType.AllyHpBelow50
                            };
                    }
                    break;

                case TeamTacticPreset.Defense:
                    switch (role)
                    {
                        case UnitRole.Guardian:
                            return new UnitAIPolicy
                            {
                                BehaviorPreset = UnitBehaviorPreset.Defensive,
                                PrimaryTargetRule = TargetPriorityRule.HighestThreat,
                                SpecialSkillCondition = SkillConditionType.Always
                            };
                        case UnitRole.Vanguard:
                            return new UnitAIPolicy
                            {
                                BehaviorPreset = UnitBehaviorPreset.Tactical,
                                PrimaryTargetRule = TargetPriorityRule.HighestThreat,
                                SpecialSkillCondition = SkillConditionType.TargetNotStunned
                            };
                        case UnitRole.Mage:
                            return new UnitAIPolicy
                            {
                                BehaviorPreset = UnitBehaviorPreset.Tactical,
                                PrimaryTargetRule = TargetPriorityRule.HighestThreat,
                                SpecialSkillCondition = SkillConditionType.TargetNotStunned
                            };
                        case UnitRole.Ranger:
                            return new UnitAIPolicy
                            {
                                BehaviorPreset = UnitBehaviorPreset.Balanced,
                                PrimaryTargetRule = TargetPriorityRule.HighestThreat,
                                SpecialSkillCondition = SkillConditionType.Always
                            };
                        case UnitRole.Medic:
                            return new UnitAIPolicy
                            {
                                BehaviorPreset = UnitBehaviorPreset.Support,
                                PrimaryTargetRule = TargetPriorityRule.LowestHP,
                                SpecialSkillCondition = SkillConditionType.Always
                            };
                    }
                    break;

                case TeamTacticPreset.Support:
                    switch (role)
                    {
                        case UnitRole.Guardian:
                            return new UnitAIPolicy
                            {
                                BehaviorPreset = UnitBehaviorPreset.Support,
                                PrimaryTargetRule = TargetPriorityRule.FrontlineFirst,
                                SpecialSkillCondition = SkillConditionType.Always
                            };
                        case UnitRole.Vanguard:
                            return new UnitAIPolicy
                            {
                                BehaviorPreset = UnitBehaviorPreset.Tactical,
                                PrimaryTargetRule = TargetPriorityRule.SupportFirst,
                                SpecialSkillCondition = SkillConditionType.TargetNotStunned
                            };
                        case UnitRole.Mage:
                            return new UnitAIPolicy
                            {
                                BehaviorPreset = UnitBehaviorPreset.Tactical,
                                PrimaryTargetRule = TargetPriorityRule.SupportFirst,
                                SpecialSkillCondition = SkillConditionType.Always
                            };
                        case UnitRole.Ranger:
                            return new UnitAIPolicy
                            {
                                BehaviorPreset = UnitBehaviorPreset.Tactical,
                                PrimaryTargetRule = TargetPriorityRule.SupportFirst,
                                SpecialSkillCondition = SkillConditionType.TargetNotMarked
                            };
                        case UnitRole.Medic:
                            return new UnitAIPolicy
                            {
                                BehaviorPreset = UnitBehaviorPreset.Support,
                                PrimaryTargetRule = TargetPriorityRule.SupportFirst,
                                SpecialSkillCondition = SkillConditionType.Always
                            };
                    }
                    break;
            }

            // TeamTacticPreset.Default (Mặc Định)
            return new UnitAIPolicy
            {
                BehaviorPreset = UnitBehaviorPreset.Balanced,
                PrimaryTargetRule = TargetPriorityRule.DefaultUtility,
                SpecialSkillCondition = SkillConditionType.Always
            };
        }

        /// <summary>
        /// Áp dụng đồng bộ 1 bản lưu Chiến thuật tổng thể cho toàn bộ các tướng phe Player trong danh sách.
        /// </summary>
        public static void ApplyTeamPreset(List<UnitState> units, TeamTacticPreset preset)
        {
            if (units == null) return;
            for (int i = 0; i < units.Count; i++)
            {
                UnitState u = units[i];
                if (u == null || u.Team != TeamSide.Player) continue;
                u.AIPolicy = CreateRolePolicyForTeamPreset(preset, u.Role);
            }
        }

        /// <summary>
        /// Kiểm tra đội hình hiện tại có khớp hoàn toàn với 1 trong 4 bản lưu Chiến thuật tổng thể không.
        /// Trả về 0..3 tương ứng TeamTacticPreset, hoặc -1 nếu người chơi đã tùy chỉnh lẻ.
        /// </summary>
        public static int DetectMatchingTeamPreset(List<UnitState> units)
        {
            if (units == null || units.Count == 0) return (int)TeamTacticPreset.Default;

            for (int p = 0; p < 4; p++)
            {
                TeamTacticPreset candidate = (TeamTacticPreset)p;
                bool allMatch = true;
                bool anyPlayer = false;

                for (int i = 0; i < units.Count; i++)
                {
                    UnitState u = units[i];
                    if (u == null || u.Team != TeamSide.Player) continue;
                    anyPlayer = true;

                    UnitAIPolicy expected = CreateRolePolicyForTeamPreset(candidate, u.Role);
                    UnitAIPolicy actual = u.AIPolicy ?? new UnitAIPolicy();
                    if (actual.BehaviorPreset != expected.BehaviorPreset ||
                        actual.PrimaryTargetRule != expected.PrimaryTargetRule ||
                        actual.SpecialSkillCondition != expected.SpecialSkillCondition)
                    {
                        allMatch = false;
                        break;
                    }
                }

                if (anyPlayer && allMatch)
                {
                    return p;
                }
            }

            return -1;
        }
    }
}

