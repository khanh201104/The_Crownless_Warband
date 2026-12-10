using System;
using System.Collections.Generic;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Core.Meta;
using CrownlessWarband.Core.Roguelite;

namespace CrownlessWarband.Core.AI
{
    /// <summary>
    /// Bước B: Chấm điểm chọn Hành động / Kỹ năng (Action Selection - GDD Mục 17 & 44).
    /// Tuân thủ Fair Perception cho phe Enemy và xuất ReasonTags cho F3 Debug UI.
    /// Pure C# - Không phụ thuộc UnityEngine hay MonoBehaviour.
    /// </summary>
    public static class ActionEvaluator
    {
        public static ActionScoreBreakdown EvaluateOffensiveAction(
            BattleState state,
            UnitState actor,
            SkillInstance skill,
            UnitState target,
            TargetScoreBreakdown targetScore,
            int aliveEnemyCount)
        {
            if (skill == null || target == null || targetScore == null)
            {
                return new ActionScoreBreakdown();
            }

            bool isPlayer = actor != null && actor.Team == TeamSide.Player;
            var reasonTags = new List<string>();

            // 1. BaseUtilityScore: Sát thương cơ bản và diện rộng (AoE / Quét hàng)
            float baseUtilityScore = skill.PowerMultiplier * 25f;
            if (skill.TargetType == SkillTargetType.AllEnemies && aliveEnemyCount >= 3)
            {
                baseUtilityScore += 20f;
            }
            else if (skill.TargetType == SkillTargetType.EnemyRow && state != null && actor != null)
            {
                var rowTargets = state.GetFrontmostEnemyRowTargets(actor.Team);
                if (rowTargets.Count >= 2)
                {
                    baseUtilityScore += 16f * (rowTargets.Count - 1);
                    reasonTags.Add($"RowCleave({rowTargets.Count})");
                }
            }

            // 2. TacticalFitScore: Độ phù hợp chiến thuật với mục tiêu
            float tacticalFitScore = targetScore.TotalScore * 0.5f;

            if (skill.EffectType == SkillEffectType.Stun && !target.IsStunned)
            {
                tacticalFitScore += 25f;

                if (isPlayer && state != null && (state.HasRelic(RelicType.ShatterFrost) || state.HasRelic(RelicType.FrostbiteNexus)))
                {
                    tacticalFitScore += 15f;
                    reasonTags.Add("+15 StunRelic");
                }
                else if (!isPlayer && state != null && target.Role == UnitRole.Guardian)
                {
                    // Enemy Boss/Raider ưu tiên Stun Guardian đang kích hoạt ProtectAlly (thông tin công khai)
                    for (int i = 0; i < state.Units.Count; i++)
                    {
                        var u = state.Units[i];
                        if (u != null && u.IsAlive && u.Team == target.Team && u.ProtectingAllyId == target.InstanceId)
                        {
                            tacticalFitScore += 20f;
                            reasonTags.Add("+20 Break Protect");
                            break;
                        }
                    }
                }
            }

            if (skill.EffectType == SkillEffectType.Mark)
            {
                int r2 = (isPlayer && state != null) ? state.GetMetaSkillLevel(MetaSkillId.R2_FatedPrey) : 0;
                if (!target.IsMarked)
                {
                    if (r2 > 0)
                    {
                        tacticalFitScore += 35f;
                        reasonTags.Add($"+35 Mark[R2 Lv{r2}]");
                    }
                    else
                    {
                        tacticalFitScore += 25f;
                    }
                }
            }

            int r3Lv = (isPlayer && state != null && actor.Role == UnitRole.Ranger) ? state.GetMetaSkillLevel(MetaSkillId.R3_ExecutionShot) : 0;
            float executeThreshold = 0.40f + (r3Lv * 0.04f);
            if (skill.EffectType == SkillEffectType.ExecuteDamage && target.HPPercentage < executeThreshold)
            {
                tacticalFitScore += 35f;
                if (r3Lv > 0)
                {
                    reasonTags.Add($"+35 Execute<{(int)(executeThreshold * 100f)}%[R3 Lv{r3Lv}]");
                }
            }

            // Kỹ năng hút máu (Crimson Cleave): ưu tiên khi bản thân bị mất máu để tự hồi phục
            if (skill.EffectType == SkillEffectType.LifestealDamage && actor != null && actor.HPPercentage < 0.78f)
            {
                float healNeed = (1f - actor.HPPercentage) * 28f;
                tacticalFitScore += healNeed;
                reasonTags.Add($"+{healNeed:F0} Lifesteal");
            }

            // Đòn tầm xa bắn xuyên qua mục tiêu đang được che chắn ở làn 3x3
            if (skill.IsRangedSkill && state != null && state.IsBlockedByFrontAlly(target))
            {
                tacticalFitScore += 10f;
                reasonTags.Add("BypassBlock");
            }

            // Đòn cận chiến có thể hạ gục ngay chốt che chắn để mở làn tấn công mục tiêu phía sau
            if (skill.IsMeleeSkill && state != null && state.CountProtectedTeammatesBehind(target, out _) > 0)
            {
                int estDmg = CombatResolver.CalculateDamage(state, actor, skill, target, fairEnemyEstimate: !isPlayer);
                if (estDmg >= (target.CurrentHP + target.Shield))
                {
                    tacticalFitScore += 15f;
                    reasonTags.Add("OpenLaneKill");
                }
            }

            // VampiricFang: tăng ưu tiên đòn cận chiến khi máu < 60% để hút máu hồi phục
            if (isPlayer && state != null && skill.IsMeleeSkill && actor.HPPercentage < 0.60f &&
                state.HasRelic(RelicType.VampiricFang))
            {
                tacticalFitScore += 12f;
                reasonTags.Add("+12 Melee Lifesteal");
            }

            // Điểm cộng từ Tỉ lệ Chí mạng cao khi dùng chiêu sát thương mạnh
            if (actor != null && actor.EffectiveCritChance >= 20 && skill.PowerMultiplier >= 1.1f)
            {
                float critBonus = Math.Min(15f, (actor.EffectiveCritChance - 10) * 0.25f * skill.PowerMultiplier);
                tacticalFitScore += critBonus;
                reasonTags.Add($"+{critBonus:F0} Crit({actor.EffectiveCritChance}%)");
            }

            // Điểm cộng từ Khuynh hướng hành vi (BehaviorPreset) của Player AI Policy (chỉ áp cho phe Player)
            if (isPlayer && actor.AIPolicy != null)
            {
                tacticalFitScore += actor.AIPolicy.GetActionPresetBonus(skill);
            }

            // 3. UrgencyScore: Điểm ưu tiên kỹ năng Ultimate
            float urgencyScore = (skill.Slot == SkillSlotType.Ultimate) ? 20f : 0f;

            return new ActionScoreBreakdown
            {
                SkillId = skill.SkillId,
                SkillName = skill.Name,
                ChosenTargetId = target.InstanceId,
                ChosenTargetName = target.Name,
                BaseUtilityScore = baseUtilityScore,
                TacticalFitScore = tacticalFitScore,
                UrgencyScore = urgencyScore,
                ReasonTags = reasonTags
            };
        }

        public static ActionScoreBreakdown EvaluateSupportAction(
            BattleState state,
            UnitState actor,
            SkillInstance skill,
            UnitState targetAlly,
            bool allAlliesHighHp)
        {
            if (state == null || actor == null || skill == null || targetAlly == null)
            {
                return new ActionScoreBreakdown();
            }

            bool isPlayer = actor.Team == TeamSide.Player;
            var reasonTags = new List<string>();

            // 1. BaseUtilityScore
            float baseUtilityScore = skill.PowerMultiplier * 25f;
            if (skill.EffectType == SkillEffectType.Heal || skill.EffectType == SkillEffectType.Shield)
            {
                baseUtilityScore *= Math.Min(1.6f, actor.HealAndShieldMultiplier);
                if (actor.HealAndShieldPowerPercent > 0)
                {
                    reasonTags.Add($"HealShield+{actor.HealAndShieldPowerPercent}%");
                }
            }

            // 2. TacticalFitScore
            float tacticalFitScore = 10f;
            if (isPlayer && actor.AIPolicy != null)
            {
                tacticalFitScore += actor.AIPolicy.GetActionPresetBonus(skill);
            }

            // 3. UrgencyScore: Tính theo mức độ cấp bách của đồng minh
            float urgencyScore = (skill.Slot == SkillSlotType.Ultimate) ? 20f : 0f;

            if (skill.EffectType == SkillEffectType.Heal)
            {
                if (skill.TargetType == SkillTargetType.AllAllies)
                {
                    int injuredCount = 0;
                    float totalMissingRatio = 0f;
                    for (int i = 0; i < state.Units.Count; i++)
                    {
                        var u = state.Units[i];
                        if (u != null && u.IsAlive && u.Team == actor.Team && u.HPPercentage < 0.85f)
                        {
                            injuredCount++;
                            totalMissingRatio += (1f - u.HPPercentage);
                        }
                    }

                    if (injuredCount >= 2)
                    {
                        float teamHealBonus = 30f + (totalMissingRatio * 45f);
                        urgencyScore += teamHealBonus;
                        reasonTags.Add($"TeamHeal({injuredCount})");
                    }
                    else if (targetAlly.HPPercentage < 0.55f)
                    {
                        urgencyScore += (1f - targetAlly.HPPercentage) * 75f;
                        reasonTags.Add("EmergencyTeamHeal");
                    }
                    else if (allAlliesHighHp)
                    {
                        urgencyScore -= 60f;
                    }
                }
                else
                {
                    if (targetAlly.CurrentHP >= targetAlly.MaxHP)
                    {
                        urgencyScore -= 150f;
                        reasonTags.Add("FullHP");
                    }
                    else if (targetAlly.HPPercentage < 0.65f)
                    {
                        urgencyScore += (1f - targetAlly.HPPercentage) * 90f;
                    }
                    else if (allAlliesHighHp)
                    {
                        urgencyScore -= 50f;
                    }
                }

                if (isPlayer && state.HasRelic(RelicType.EmergencyProtocol) && targetAlly.HPPercentage < 0.45f)
                {
                    urgencyScore += 20f;
                    reasonTags.Add("+20 Emergency<45%");
                }

                // Boss Debuff NoHealing (-50% Heal): không lãng phí Heal nếu đồng minh >= 45% HP (áp công bằng cả 2 phe)
                if (state.ActiveModifier == WorldModifierType.NoHealing && targetAlly.HPPercentage >= 0.45f)
                {
                    urgencyScore -= 30f;
                    reasonTags.Add("-30 NoHealing");
                }
            }
            else if (skill.EffectType == SkillEffectType.ProtectAlly)
            {
                SquadStrategyType squadStrategy = isPlayer ? state.PlayerSquadStrategy : state.EnemySquadStrategy;
                bool isBacklineAlly = targetAlly.Position.Row == RowType.Back ||
                                      targetAlly.Role == UnitRole.Ranger ||
                                      targetAlly.Role == UnitRole.Medic;

                if (squadStrategy == SquadStrategyType.ProtectBackline || targetAlly.HPPercentage < 0.60f)
                {
                    urgencyScore += isBacklineAlly ? 65f : 40f;
                }
                else
                {
                    urgencyScore += isBacklineAlly ? 30f : 10f;
                }

                // Ưu tiên khẩn cấp che chắn cho đồng đội tuyến sau đứng ở làn trống không có người đứng trước
                if (isBacklineAlly && !state.IsBlockedByFrontAlly(targetAlly))
                {
                    urgencyScore += 20f;
                    reasonTags.Add("CoverExposedAlly");
                }

                if (isPlayer && (state.HasRelic(RelicType.AegisThorns) || state.GetMetaSkillLevel(MetaSkillId.G2_OpeningAegis) >= 1))
                {
                    tacticalFitScore += 18f;
                    reasonTags.Add("+18 G2/Thorns Protect");
                }
            }
            else if (skill.EffectType == SkillEffectType.Shield)
            {
                if (targetAlly.HPPercentage < 0.70f)
                {
                    urgencyScore += (1f - targetAlly.HPPercentage) * 50f;
                }
                else
                {
                    urgencyScore += 15f;
                }

                if (state.ActiveModifier == WorldModifierType.AcidRain && targetAlly.Shield < 25)
                {
                    urgencyScore += 22f;
                    reasonTags.Add("+22 AcidRain Shield");
                }

                if (isPlayer && state.HasRelic(RelicType.AegisThorns) && targetAlly.Shield < 25)
                {
                    urgencyScore += 22f;
                    reasonTags.Add("+22 AegisThorns Shield");
                }

                if (!isPlayer && state.EndlessBossMutation == 3 && actor.BossPhase >= 2 && actor.HPPercentage < 0.45f)
                {
                    urgencyScore += 15f;
                    reasonTags.Add("+15 Mut#3 Shield");
                }
            }

            return new ActionScoreBreakdown
            {
                SkillId = skill.SkillId,
                SkillName = skill.Name,
                ChosenTargetId = targetAlly.InstanceId,
                ChosenTargetName = targetAlly.Name,
                BaseUtilityScore = baseUtilityScore,
                TacticalFitScore = tacticalFitScore,
                UrgencyScore = urgencyScore,
                ReasonTags = reasonTags
            };
        }
    }
}

