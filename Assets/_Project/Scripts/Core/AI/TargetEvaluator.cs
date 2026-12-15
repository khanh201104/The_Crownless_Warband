using System;
using System.Collections.Generic;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Core.Meta;
using CrownlessWarband.Core.Roguelite;

namespace CrownlessWarband.Core.AI
{
    /// <summary>
    /// Bước A: Chấm điểm chọn Mục tiêu (Target Selection - GDD Mục 16).
    /// Tuân thủ Fair Perception cho phe Enemy (chỉ đọc thông tin công khai trên sân).
    /// Pure C# - Không phụ thuộc UnityEngine hay MonoBehaviour.
    /// </summary>
    public static class TargetEvaluator
    {
        public static TargetScoreBreakdown EvaluateEnemyTarget(BattleState state, UnitState actor, SkillInstance skill, UnitState target)
        {
            if (state == null || actor == null || skill == null || target == null)
            {
                return new TargetScoreBreakdown();
            }

            bool isPlayer = actor.Team == TeamSide.Player;
            var reasonTags = new List<string>();

            // 1. ThreatScore: Mức độ đe dọa công khai từ mục tiêu (bao gồm Tỉ lệ Chí mạng & Hồi/Khiên)
            float threatScore = target.BaseThreat +
                                (target.Attack * 0.8f) +
                                (target.EffectiveCritChance * 0.35f) +
                                (target.HealAndShieldPowerPercent * 0.15f);

            // 2. StrategicValueScore: Giá trị chiến lược theo Role công khai & vai trò chốt che chắn làn 3x3
            float strategicValueScore = (target.Role == UnitRole.Medic || target.Role == UnitRole.Mage || target.Role == UnitRole.Ranger) ? 25f : 10f;

            // Với kỹ năng cận chiến: đơn vị đang che chắn phía trước cho đồng đội tuyến sau (ví dụ Roy che Kalvin) có giá trị phá chốt cao
            if (skill.IsMeleeSkill && state.CountProtectedTeammatesBehind(target, out bool guardsPriority) > 0)
            {
                float blockerBonus = guardsPriority ? 20f : 12f;
                strategicValueScore += blockerBonus;
                reasonTags.Add("LaneBlocker");
            }

            // Boss Phase 3 FocusFire: ưu tiên mục tiêu không có Protect đang suy yếu
            if (!isPlayer && actor.BossPhase >= 3 && string.IsNullOrEmpty(target.ProtectingAllyId) && target.HPPercentage < 0.65f)
            {
                strategicValueScore += 15f;
                reasonTags.Add("+15 BossP3 Target");
            }

            // 3. KillProbabilityScore: Enemy chỉ được ước lượng dựa trên công thức công khai (fairEnemyEstimate: !isPlayer)
            int estimatedDamage = CombatResolver.CalculateDamage(state, actor, skill, target, fairEnemyEstimate: !isPlayer);
            float critEvMult = 1f + (actor.EffectiveCritChance / 100f) * (CombatResolver.CritDamageMultiplier - 1f);
            int expectedDamage = (int)Math.Round(estimatedDamage * critEvMult, MidpointRounding.AwayFromZero);
            int effectiveHp = target.CurrentHP + target.Shield;
            float killProbabilityScore;
            if (expectedDamage >= effectiveHp)
            {
                killProbabilityScore = 50f;
                if (estimatedDamage < effectiveHp && actor.EffectiveCritChance >= 20)
                {
                    reasonTags.Add($"+CritEV({actor.EffectiveCritChance}%)");
                }
                if (isPlayer)
                {
                    if (state.HasRelic(RelicType.ExecutionerSeal))
                    {
                        killProbabilityScore += 15f;
                        reasonTags.Add("+15 ExecSeal Kill");
                    }
                    if (target.IsMarked && state.HasRelic(RelicType.ChainRelay))
                    {
                        killProbabilityScore += 20f;
                        reasonTags.Add("+20 ChainRelay Kill");
                    }
                }
                else if (state.ActiveModifier == WorldModifierType.BloodMoon)
                {
                    killProbabilityScore += 10f;
                    reasonTags.Add("+10 BloodMoon Kill");
                }
            }
            else
            {
                killProbabilityScore = Math.Min(40f, ((float)expectedDamage / Math.Max(1, effectiveHp)) * 40f);
                if (actor.EffectiveCritChance >= 20 && expectedDamage > estimatedDamage)
                {
                    reasonTags.Add($"+CritEV({actor.EffectiveCritChance}%)");
                }
            }

            // 4. VulnerabilityScore: Tình trạng suy yếu công khai (HP, Mark, Stun, Lộ tuyến không chắn)
            float vulnerabilityScore = (1f - target.HPPercentage) * 30f +
                                       (target.IsMarked ? 20f : 0f) +
                                       (target.IsStunned ? 10f : 0f);

            bool targetIsBlocked = state.IsBlockedByFrontAlly(target);
            bool isBackOrSquishy = target.Position.Row == RowType.Back ||
                                   target.Role == UnitRole.Medic ||
                                   target.Role == UnitRole.Ranger ||
                                   target.Role == UnitRole.Mage;

            // Cận chiến đánh mục tiêu tuyến sau/hỗ trợ đang lộ tuyến (như Rumy không có người chắn trước mặt) -> thưởng điểm hở sườn
            if (skill.IsMeleeSkill && isBackOrSquishy && !targetIsBlocked)
            {
                vulnerabilityScore += 18f;
                reasonTags.Add("ExposedLane");
            }

            if (isPlayer)
            {
                if (target.IsMarked)
                {
                    int r2 = state.GetMetaSkillLevel(MetaSkillId.R2_FatedPrey);
                    if (r2 > 0)
                    {
                        float r2Bonus = r2 == 1 ? 10f : 18f; // +30f ở Lv1, +38f ở Lv2
                        vulnerabilityScore += r2Bonus;
                        reasonTags.Add($"+{r2Bonus:F0} Mark[R2 Lv{r2}]");
                    }
                }

                if (target.IsStunned && state.HasRelic(RelicType.ShatterFrost))
                {
                    vulnerabilityScore += 28f;
                    reasonTags.Add("+28 ShatterFrost");
                }
            }

            // 5. RolePriorityScore: Ưu tiên mục tiêu theo vai trò của actor & quy tắc tầm đánh 3x3
            float rolePriorityScore = 0f;
            switch (actor.Role)
            {
                case UnitRole.Ranger:
                    if (target.Role == UnitRole.Medic || target.Role == UnitRole.Mage || target.BaseThreat >= 30f)
                    {
                        rolePriorityScore += 20f;
                    }
                    break;

                case UnitRole.Vanguard:
                    if (!targetIsBlocked && (target.Position.Row == RowType.Front || target.Position.Row == RowType.Mid))
                    {
                        rolePriorityScore += 15f;
                    }
                    break;

                case UnitRole.Guardian:
                    if (!targetIsBlocked && (target.Position.Row == RowType.Front || target.Position.Row == RowType.Mid))
                    {
                        rolePriorityScore += 10f;
                    }
                    break;

                case UnitRole.Mage:
                    if (target.Position.Row == RowType.Front || target.Role == UnitRole.Guardian)
                    {
                        rolePriorityScore += 10f;
                    }
                    break;
            }

            // Kỹ năng tầm xa tận dụng ưu thế bắn xuyên chốt chắn vào tuyến sau mà đồng đội cận chiến chưa chạm tới
            if (skill.IsRangedSkill && targetIsBlocked && isBackOrSquishy)
            {
                rolePriorityScore += 15f;
                reasonTags.Add("RangedBacklineSnipe");
            }

            if (isPlayer && actor.AIPolicy != null)
            {
                rolePriorityScore += actor.AIPolicy.GetTargetRuleBonus(actor, target);
            }

            // 6. SquadDirectiveBonus
            float squadDirectiveBonus = SquadAI.GetSquadTargetBonus(state, actor, target);

            // 7. CounterRiskPenalty: Rủi ro công khai
            float counterRiskPenalty = (target.Shield > expectedDamage) ? 15f : 0f;

            if (!isPlayer)
            {
                // Enemy AI nhận biết ProtectAlly công khai khi dùng đòn đơn
                if (skill.TargetType == SkillTargetType.SingleEnemy && !string.IsNullOrEmpty(target.ProtectingAllyId))
                {
                    for (int i = 0; i < state.Units.Count; i++)
                    {
                        var prot = state.Units[i];
                        if (prot != null && prot.InstanceId == target.ProtectingAllyId && prot.IsAlive && !prot.IsStunned)
                        {
                            counterRiskPenalty += 22f;
                            reasonTags.Add($"-22 ProtectedBy({prot.Name})");
                            break;
                        }
                    }
                }

                // Enemy AI CHỈ né Thorns sau khi đã thực sự ăn sát thương phản đòn trong trận (Fair Perception!)
                if (skill.IsMeleeSkill && state.HasObservedThorns(target.InstanceId))
                {
                    counterRiskPenalty += 12f;
                    reasonTags.Add("-12 ObservedThorns");
                }
            }

            return new TargetScoreBreakdown
            {
                TargetUnitId = target.InstanceId,
                TargetName = target.Name,
                ThreatScore = threatScore,
                StrategicValueScore = strategicValueScore,
                KillProbabilityScore = killProbabilityScore,
                VulnerabilityScore = vulnerabilityScore,
                RolePriorityScore = rolePriorityScore,
                SquadDirectiveBonus = squadDirectiveBonus,
                CounterRiskPenalty = counterRiskPenalty,
                ReasonTags = reasonTags
            };
        }
    }
}

