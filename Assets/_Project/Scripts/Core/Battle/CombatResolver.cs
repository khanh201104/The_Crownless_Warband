using System;
using System.Collections.Generic;
using CrownlessWarband.Core.Events;
using CrownlessWarband.Core.Meta;
using CrownlessWarband.Core.Roguelite;

namespace CrownlessWarband.Core.Battle
{
    /// <summary>
    /// Stateless helper class that executes a skill from attacker onto target(s),
    /// mutates BattleState, and pushes CombatEvents to EventQueue.
    /// Pure C# - no UnityEngine or MonoBehaviour dependencies.
    /// </summary>
    public static class CombatResolver
    {
        public const float CritDamageMultiplier = 1.5f;

        public static void ExecuteSkill(BattleState state, UnitState attacker, SkillInstance skill, UnitState target, string aiDebugSummary = null)
        {
            var targets = target != null ? new List<UnitState> { target } : new List<UnitState>();
            ExecuteSkill(state, attacker, skill, targets, aiDebugSummary);
        }

        public static void ExecuteSkill(BattleState state, UnitState attacker, SkillInstance skill, List<UnitState> targets, string aiDebugSummary = null)
        {
            if (state == null || attacker == null || skill == null) return;
            if (attacker.IsStunned || !attacker.IsAlive) return;
            // 1. Deduct Energy & set Cooldown
            int effectiveEnergyCost = skill.EnergyCost;
            // Warband Ascendancy (Kim Cương): Kỹ năng đầu tiên (không phải Basic) của mỗi tướng giảm -10 EN
            if (attacker.Team == TeamSide.Player &&
                skill.Slot != SkillSlotType.BasicAttack &&
                effectiveEnergyCost > 0 &&
                state.HasRelic(RelicType.WarbandAscendancy) &&
                !state.AscendancyDiscountUsedUnitIds.Contains(attacker.InstanceId))
            {
                int savedEn = Math.Min(10, effectiveEnergyCost);
                effectiveEnergyCost -= savedEn;
                state.AscendancyDiscountUsedUnitIds.Add(attacker.InstanceId);
                state.RecordRelicImpact(RelicType.WarbandAscendancy, energy: savedEn, triggers: 1);
            }

            attacker.CurrentEnergy = Math.Max(0, attacker.CurrentEnergy - effectiveEnergyCost);
            skill.CurrentCooldown = skill.CooldownTurns;

            // Chrono Echo (Kim Cương): Ultimate đầu tiên mỗi trận của mỗi tướng không tốn Hồi chiêu & hoàn trả 50% EN
            if (attacker.Team == TeamSide.Player &&
                skill.Slot == SkillSlotType.Ultimate &&
                state.HasRelic(RelicType.ChronoEcho) &&
                !state.ChronoEchoUsedUnitIds.Contains(attacker.InstanceId))
            {
                state.ChronoEchoUsedUnitIds.Add(attacker.InstanceId);
                skill.CurrentCooldown = 0;
                int refundEn = Math.Max(0, effectiveEnergyCost / 2);
                if (refundEn > 0)
                {
                    attacker.CurrentEnergy = Math.Min(attacker.MaxEnergy, attacker.CurrentEnergy + refundEn);
                }
                state.RecordRelicImpact(RelicType.ChronoEcho, energy: refundEn, triggers: 1);
            }

            // Warband Ascendancy (Kim Cương): Cứ mỗi 3 kỹ năng (không phải Basic) cả đội dùng, toàn đội +10% ATK & DEF cộng dồn
            if (attacker.Team == TeamSide.Player &&
                skill.Slot != SkillSlotType.BasicAttack &&
                state.HasRelic(RelicType.WarbandAscendancy))
            {
                state.AscendancySkillCounter++;
                if (state.AscendancySkillCounter >= 3)
                {
                    state.AscendancySkillCounter = 0;
                    state.AscendancyStacks++;
                    state.RecordRelicImpact(RelicType.WarbandAscendancy, triggers: 1);
                }
            }

            // BasicAttack grants +20 Energy (+5 EN thêm nếu có Mana Wellspring)
            if (skill.Slot == SkillSlotType.BasicAttack)
            {
                int baseGain = 20;
                if (attacker.Team == TeamSide.Player && state.HasRelic(RelicType.ManaWellspring))
                {
                    baseGain += 5;
                    state.RecordRelicImpact(RelicType.ManaWellspring, energy: 5, triggers: 1);
                }
                attacker.CurrentEnergy = Math.Min(attacker.MaxEnergy, attacker.CurrentEnergy + baseGain);
            }

            // Ghi nhận quan sát công khai: unit đã bộc lộ đòn/kỹ năng tầm xa (Fair Perception)
            if (skill.IsRangedSkill)
            {
                bool revealedRanged = skill.Slot != SkillSlotType.BasicAttack;
                if (!revealedRanged && targets != null)
                {
                    for (int i = 0; i < targets.Count; i++)
                    {
                        var tgt = targets[i];
                        if (tgt != null && (tgt.Position.Row == RowType.Back || state.IsBlockedByFrontAlly(tgt)))
                        {
                            revealedRanged = true;
                            break;
                        }
                    }
                }

                if (revealedRanged)
                {
                    state.RecordObservedBacklineAttacker(attacker.InstanceId);
                }
            }

            // 2. Enqueue SkillUsed event
            string primaryTargetId = (targets != null && targets.Count > 0) ? targets[0]?.InstanceId : null;
            state.EnqueueEvent(new CombatEvent
            {
                EventType = CombatEventType.SkillUsed,
                TurnNumber = state.CurrentTurn,
                SourceUnitId = attacker.InstanceId,
                TargetUnitId = primaryTargetId,
                SkillName = skill.Name,
                Value = skill.EnergyCost,
                Description = $"{attacker.Name} uses {skill.Name}.",
                AIDebugSummary = aiDebugSummary
            });

            if (targets == null || targets.Count == 0) return;

            // 3. Process targets
            for (int i = 0; i < targets.Count; i++)
            {
                var target = targets[i];
                if (target == null || !target.IsAlive) continue;

                bool wasIntercepted = false;

                // Check Interception for single-target enemy attacks (GDD Section 26 & 53)
                if (skill.TargetType == SkillTargetType.SingleEnemy && target.Team != attacker.Team && !string.IsNullOrEmpty(target.ProtectingAllyId))
                {
                    UnitState guardian = FindAliveUnitById(state, target.ProtectingAllyId);
                    if (guardian != null && guardian.IsAlive && !guardian.IsStunned)
                    {
                        state.EnqueueEvent(new CombatEvent
                        {
                            EventType = CombatEventType.InterceptionTriggered,
                            TurnNumber = state.CurrentTurn,
                            SourceUnitId = guardian.InstanceId,
                            TargetUnitId = target.InstanceId,
                            SkillName = skill.Name,
                            Description = $"{guardian.Name} intercepts attack aimed at {target.Name}!",
                            AIDebugSummary = aiDebugSummary
                        });
                        target = guardian;
                        wasIntercepted = true;
                    }
                }

                ApplySkillEffect(state, attacker, skill, target, aiDebugSummary, wasIntercepted);
            }
        }
        /// <summary>
        /// Kiểm tra tính hợp lệ của mục tiêu theo quy tắc lưới 3x3 cho CẢ HAI PHE:
        /// - Hỗ trợ (Support): nhắm bản thân hoặc đồng đội cùng phe.
        /// - Tầm xa (Ranged / AllEnemies): nhắm mọi mục tiêu địch trên toàn bộ 3x3.
        /// - Cận chiến (Melee): chỉ nhắm mục tiêu địch KHÔNG bị đồng đội còn sống che chắn phía trước trong cùng Column.
        /// </summary>
        public static bool IsValidTarget(BattleState state, UnitState attacker, SkillInstance skill, UnitState target)
        {
            if (state == null || attacker == null || skill == null || target == null || !target.IsAlive)
                return false;

            if (skill.TargetType == SkillTargetType.Self)
            {
                return target.InstanceId == attacker.InstanceId;
            }

            // Chiêu hỗ trợ/buff đồng minh
            if (skill.IsSupportSkill)
            {
                return target.Team == attacker.Team;
            }

            // Chiêu tấn công kẻ địch
            if (target.Team == attacker.Team)
                return false;

            // Tầm xa hoặc AoE toàn sân: được phép target mọi kẻ địch trên lưới 3x3
            if (skill.IsRangedSkill || skill.TargetType == SkillTargetType.AllEnemies)
            {
                return true;
            }

            // Kỹ năng quét hàng đầu tiên còn kẻ địch (Front -> Mid -> Back)
            if (skill.TargetType == SkillTargetType.EnemyRow)
            {
                return state.TryGetFrontmostOccupiedRow(target.Team, out RowType frontRow) &&
                       target.Position.Row == frontRow;
            }

            // Cận chiến: chỉ target được mục tiêu mà phía trước trong cùng Column không có đồng đội còn sống che chắn
            return !state.IsBlockedByFrontAlly(target);
        }
        private static void ApplySkillEffect(BattleState state, UnitState attacker, SkillInstance skill, UnitState target, string aiDebugSummary, bool wasIntercepted)
        {
            switch (skill.EffectType)
            {
                case SkillEffectType.Damage:
                case SkillEffectType.ExecuteDamage:
                case SkillEffectType.LifestealDamage:
                    ResolveDamage(state, attacker, skill, target, aiDebugSummary, wasIntercepted);
                    break;

                case SkillEffectType.Heal:
                    ResolveHeal(state, attacker, skill, target, aiDebugSummary);
                    break;

                case SkillEffectType.Shield:
                    ResolveShield(state, attacker, skill, target, aiDebugSummary);
                    break;

                case SkillEffectType.Stun:
                    ResolveStun(state, attacker, skill, target, aiDebugSummary, wasIntercepted);
                    break;

                case SkillEffectType.Mark:
                    ResolveMark(state, attacker, skill, target, aiDebugSummary, wasIntercepted);
                    break;

                case SkillEffectType.ProtectAlly:
                    ResolveProtectAlly(state, attacker, skill, target, aiDebugSummary);
                    break;
            }
        }

        public static int CalculateDamage(UnitState attacker, SkillInstance skill, UnitState target)
        {
            return CalculateDamage(null, attacker, skill, target, false);
        }

        public static int CalculateDamage(BattleState state, UnitState attacker, SkillInstance skill, UnitState target, bool fairEnemyEstimate = false)
        {
            if (attacker == null || skill == null || target == null) return 0;

            bool allowPlayerHiddenInfo = !fairEnemyEstimate && state != null && attacker.Team == TeamSide.Player;

            double effectiveAttack = attacker.Attack;
            if (allowPlayerHiddenInfo)
            {
                int execStacks = state.GetExecutionerStack(attacker.InstanceId);
                if (execStacks > 0)
                {
                    effectiveAttack *= (1.0 + 0.12 * execStacks);
                }
                int chainStacks = state.GetChainRelayAtkStack(attacker.InstanceId);
                if (chainStacks > 0)
                {
                    effectiveAttack *= (1.0 + 0.15 * chainStacks);
                }
                if (state.AscendancyStacks > 0)
                {
                    effectiveAttack *= (1.0 + 0.10 * state.AscendancyStacks);
                }
            }

            double effectiveDefense = target.Defense;
            if (state != null)
            {
                if (target.Team == TeamSide.Player && state.AscendancyStacks > 0)
                {
                    effectiveDefense *= (1.0 + 0.10 * state.AscendancyStacks);
                }
                if (state.HasArcaneDefBreak(target.InstanceId))
                {
                    effectiveDefense *= 0.90;
                }
                if (allowPlayerHiddenInfo &&
                    state.HasRelic(RelicType.CrownbreakersEdge) &&
                    (target.HPPercentage > 0.70f || target.HPPercentage < 0.35f))
                {
                    effectiveDefense *= 0.60; // Xuyên 40% DEF
                }
            }

            int baseDamage = Math.Max(1, (int)(effectiveAttack * skill.PowerMultiplier) - (int)(effectiveDefense * 0.5));
            float multiplier = 1.0f;

            if (target.IsMarked)
            {
                multiplier += 0.25f;
                if (allowPlayerHiddenInfo)
                {
                    int r2 = state.GetMetaSkillLevel(MetaSkillId.R2_FatedPrey);
                    if (r2 > 0) multiplier += r2 * 0.10f; // +10%/cấp (tối đa +50% ở Lv.5)
                }
            }

            float executeThreshold = 0.40f;
            if (allowPlayerHiddenInfo && attacker.Role == UnitRole.Ranger)
            {
                int r3 = state.GetMetaSkillLevel(MetaSkillId.R3_ExecutionShot);
                if (r3 > 0) executeThreshold += r3 * 0.04f; // 40% -> 60% ở Lv.5
            }
            if (skill.EffectType == SkillEffectType.ExecuteDamage && target.HPPercentage < executeThreshold)
            {
                multiplier += 0.50f;
            }

            if (allowPlayerHiddenInfo)
            {
                if (skill.SkillId == "p_v_s1")
                {
                    multiplier += state.GetMetaSkillLevel(MetaSkillId.V2_ShatterImpact) * 0.16f;
                }
                else if (skill.SkillId == "p_v_ult")
                {
                    multiplier += state.GetMetaSkillLevel(MetaSkillId.V3_FrenzyVanguard) * 0.12f;
                }
                else if (skill.SkillId == "p_m_s1")
                {
                    multiplier += state.GetMetaSkillLevel(MetaSkillId.M2_NumbedFrost) * 0.18f;
                }
                else if (skill.SkillId == "p_m_ult")
                {
                    multiplier += state.GetMetaSkillLevel(MetaSkillId.M3_CataclysmMeteor) * 0.13f;
                }

                // Hunter's Quiver (Bạc): Tầm xa đơn mục tiêu +15% DMG lên Hàng Giữa/Sau
                if (skill.IsRangedSkill &&
                    skill.TargetType == SkillTargetType.SingleEnemy &&
                    target.Position.Row != RowType.Front &&
                    state.HasRelic(RelicType.HuntersQuiver))
                {
                    multiplier += 0.15f;
                }

                // Shatter Frost (Vàng): +40% DMG lên mục tiêu đang bị Choáng
                if (target.IsStunned && state.HasRelic(RelicType.ShatterFrost))
                {
                    multiplier += 0.40f;
                }

                // Arcane Overload (Vàng): +25% DMG với kỹ năng tốn >= 20 Energy
                if (skill.EnergyCost >= 20 && state.HasRelic(RelicType.ArcaneOverload))
                {
                    multiplier += 0.25f;
                }

                // Frostbite Nexus (Kim Cương): +50% Chí Mạng lên mục tiêu vừa bị Choáng vừa bị Đánh Dấu
                if (target.IsStunned && target.IsMarked && state.HasRelic(RelicType.FrostbiteNexus))
                {
                    multiplier += 0.50f;
                }

                // Crownbreaker's Edge (Kim Cương): +25% DMG lên địch >70% HP hoặc <35% HP
                if ((target.HPPercentage > 0.70f || target.HPPercentage < 0.35f) && state.HasRelic(RelicType.CrownbreakersEdge))
                {
                    multiplier += 0.25f;
                }
            }

            // Boss Debuff công khai: Blood Moon (+20% damage cho cả 2 phe)
            if (state != null && state.ActiveModifier == WorldModifierType.BloodMoon)
            {
                multiplier += 0.20f;
            }

            // Enemy Affix công khai: Berserker (+30% DMG khi HP < 50%)
            if (attacker.Affix == EnemyAffixType.Berserker && attacker.HPPercentage < 0.50f)
            {
                multiplier += 0.30f;
            }

            // Boss Multi-Phase công khai: Phase 3 Enrage (+20% DMG cân chỉnh)
            if (attacker.BossPhase >= 3)
            {
                multiplier += 0.20f;
            }

            return Math.Max(1, (int)(baseDamage * multiplier));
        }

        private static void ResolveDamage(BattleState state, UnitState attacker, SkillInstance skill, UnitState target, string aiDebugSummary, bool wasIntercepted = false)
        {
            int finalDamage = CalculateDamage(state, attacker, skill, target, false);
            bool isCrit = state.NextCombatRollPercent() < attacker.EffectiveCritChance;
            if (isCrit)
            {
                finalDamage = Math.Max(1, (int)Math.Round(finalDamage * CritDamageMultiplier, MidpointRounding.AwayFromZero));
            }

            // Ghi nhận đóng góp sát thương của các Di vật khuếch đại sát thương (chỉ lưu thống kê để xem khi bấm vào icon Relic)
            if (attacker.Team == TeamSide.Player && target.Team != attacker.Team)
            {
                if (skill.IsRangedSkill && skill.TargetType == SkillTargetType.SingleEnemy && target.Position.Row != RowType.Front && state.HasRelic(RelicType.HuntersQuiver))
                {
                    state.RecordRelicImpact(RelicType.HuntersQuiver, damage: Math.Max(1, (int)Math.Round(finalDamage * 0.13)), triggers: 1);
                }
                if (target.IsStunned && state.HasRelic(RelicType.ShatterFrost))
                {
                    state.RecordRelicImpact(RelicType.ShatterFrost, damage: Math.Max(1, (int)Math.Round(finalDamage * 0.28)), triggers: 1);
                }
                if (skill.EnergyCost >= 20 && state.HasRelic(RelicType.ArcaneOverload))
                {
                    state.RecordRelicImpact(RelicType.ArcaneOverload, damage: Math.Max(1, (int)Math.Round(finalDamage * 0.20)), triggers: 1);
                    state.ApplyArcaneDefBreak(target.InstanceId, 2);
                }
                if (target.IsStunned && target.IsMarked && state.HasRelic(RelicType.FrostbiteNexus))
                {
                    state.RecordRelicImpact(RelicType.FrostbiteNexus, damage: Math.Max(1, (int)Math.Round(finalDamage * 0.33)), triggers: 1);
                }
                if ((target.HPPercentage > 0.70f || target.HPPercentage < 0.35f) && state.HasRelic(RelicType.CrownbreakersEdge))
                {
                    state.RecordRelicImpact(RelicType.CrownbreakersEdge, damage: Math.Max(1, (int)Math.Round(finalDamage * 0.24)), triggers: 1);
                }
                int execStk = state.GetExecutionerStack(attacker.InstanceId);
                if (execStk > 0 && state.HasRelic(RelicType.ExecutionerSeal))
                {
                    double bonusFrac = (0.12 * execStk) / (1.0 + 0.12 * execStk);
                    state.RecordRelicImpact(RelicType.ExecutionerSeal, damage: Math.Max(1, (int)Math.Round(finalDamage * bonusFrac)), triggers: 0);
                }
                int chainStk = state.GetChainRelayAtkStack(attacker.InstanceId);
                if (chainStk > 0 && state.HasRelic(RelicType.ChainRelay))
                {
                    double bonusFrac = (0.15 * chainStk) / (1.0 + 0.15 * chainStk);
                    state.RecordRelicImpact(RelicType.ChainRelay, damage: Math.Max(1, (int)Math.Round(finalDamage * bonusFrac)), triggers: 0);
                }
                if (state.AscendancyStacks > 0 && state.HasRelic(RelicType.WarbandAscendancy))
                {
                    double bonusFrac = (0.10 * state.AscendancyStacks) / (1.0 + 0.10 * state.AscendancyStacks);
                    state.RecordRelicImpact(RelicType.WarbandAscendancy, damage: Math.Max(1, (int)Math.Round(finalDamage * bonusFrac)), triggers: 0);
                }
            }

            // Arthur G2: Khi dùng Protect Ally đỡ đòn cho đồng minh, giảm 8%/cấp (tối đa 40%) & hồi +4 EN/cấp (tối đa +20)
            if (wasIntercepted &&
                target.Team == TeamSide.Player &&
                target.Role == UnitRole.Guardian)
            {
                int g2 = state.GetMetaSkillLevel(MetaSkillId.G2_OpeningAegis);
                if (g2 > 0)
                {
                    double dmgMult = Math.Max(0.20, 1.0 - (0.08 * g2));
                    finalDamage = Math.Max(1, (int)Math.Round(finalDamage * dmgMult, MidpointRounding.AwayFromZero));
                    target.CurrentEnergy = Math.Min(target.MaxEnergy, target.CurrentEnergy + (4 * g2));
                }
            }

            // Cheat God Mode (Test Mode): đồng minh phe Player không nhận sát thương
            if (state != null && state.IsCheatGodModeEnabled && target.Team == TeamSide.Player)
            {
                finalDamage = 0;
            }

            int shieldBeforeHit = target.Shield;
            bool hadShieldBeforeHit = shieldBeforeHit > 0;
            if (hadShieldBeforeHit && target.Team == TeamSide.Player)
            {
                state.TrackShieldPeak(target.InstanceId, shieldBeforeHit);
            }

            // Deduct Shield first, then HP
            int remainingDamage = finalDamage;
            if (target.Shield > 0)
            {
                if (target.Shield >= remainingDamage)
                {
                    target.Shield -= remainingDamage;
                    remainingDamage = 0;
                }
                else
                {
                    remainingDamage -= target.Shield;
                    target.Shield = 0;
                }
            }

            target.CurrentHP = Math.Max(0, target.CurrentHP - remainingDamage);

            // Phoenix Standard (Kim Cương): 1 lần/trận chặn đòn kết liễu đồng minh đầu tiên sắp gục
            if (target.CurrentHP <= 0 &&
                target.Team == TeamSide.Player &&
                !state.PhoenixStandardUsed &&
                state.HasRelic(RelicType.PhoenixStandard))
            {
                state.PhoenixStandardUsed = true;
                int reviveHp = Math.Max(1, (int)Math.Round(target.MaxHP * 0.40, MidpointRounding.AwayFromZero));
                int reviveShield = Math.Max(1, (int)Math.Round(target.MaxHP * 0.25, MidpointRounding.AwayFromZero));
                target.CurrentHP = reviveHp;
                target.Shield += reviveShield;
                state.TrackShieldPeak(target.InstanceId, target.Shield);
                target.CurrentEnergy = Math.Min(target.MaxEnergy, target.CurrentEnergy + 30);
                state.RecordRelicImpact(RelicType.PhoenixStandard, heal: reviveHp, shield: reviveShield, energy: 30, triggers: 1);

                state.EnqueueEvent(new CombatEvent
                {
                    EventType = CombatEventType.HealApplied,
                    TurnNumber = state.CurrentTurn,
                    SourceUnitId = target.InstanceId,
                    TargetUnitId = target.InstanceId,
                    SkillName = "Phoenix Standard",
                    Value = reviveHp,
                    Description = $"[Phoenix Standard] {target.Name} survives fatal blow with {reviveHp} HP & {reviveShield} Shield!",
                    AIDebugSummary = aiDebugSummary
                });
                state.EnqueueEvent(new CombatEvent
                {
                    EventType = CombatEventType.ShieldApplied,
                    TurnNumber = state.CurrentTurn,
                    SourceUnitId = target.InstanceId,
                    TargetUnitId = target.InstanceId,
                    SkillName = "Phoenix Standard",
                    Value = reviveShield,
                    Description = $"[Phoenix Standard] {target.Name} gains {reviveShield} Shield!",
                    AIDebugSummary = aiDebugSummary
                });
            }

            // Target gains +10 Energy when taking damage (only if still alive)
            if (target.CurrentHP > 0)
            {
                target.CurrentEnergy = Math.Min(target.MaxEnergy, target.CurrentEnergy + 10);
            }

            state.EnqueueEvent(new CombatEvent
            {
                EventType = CombatEventType.DamageDealt,
                TurnNumber = state.CurrentTurn,
                SourceUnitId = attacker.InstanceId,
                TargetUnitId = target.InstanceId,
                SkillName = skill.Name,
                Value = finalDamage,
                IsCritical = isCrit,
                Description = isCrit
                    ? $"{target.Name} takes {finalDamage} damage from {attacker.Name}'s {skill.Name} [CRIT!]."
                    : $"{target.Name} takes {finalDamage} damage from {attacker.Name}'s {skill.Name}.",
                AIDebugSummary = aiDebugSummary
            });

            // Hút máu từ kỹ năng LifestealDamage (Crimson Cleave) & di vật VampiricFang
            if (attacker.IsAlive)
            {
                float lifestealRatio = 0f;
                if (skill.EffectType == SkillEffectType.LifestealDamage)
                {
                    lifestealRatio += 0.35f;
                    if (attacker.Team == TeamSide.Player &&
                        attacker.Role == UnitRole.Vanguard &&
                        skill.SkillId == "p_v_ult")
                    {
                        int v3 = state.GetMetaSkillLevel(MetaSkillId.V3_FrenzyVanguard);
                        if (v3 > 0)
                        {
                            lifestealRatio += 0.04f * v3; // +4%/cấp -> tối đa 55% hút máu ở Lv.5
                        }
                    }
                }
                bool usedVampRelic = attacker.Team == TeamSide.Player && skill.IsMeleeSkill && state.HasRelic(RelicType.VampiricFang);
                if (usedVampRelic)
                {
                    lifestealRatio += 0.15f;
                }

                if (lifestealRatio > 0f && attacker.CurrentHP < attacker.MaxHP)
                {
                    int drain = Math.Max(1, (int)Math.Round(finalDamage * lifestealRatio, MidpointRounding.AwayFromZero));
                    if (state.ActiveModifier == WorldModifierType.NoHealing)
                    {
                        drain = Math.Max(1, (int)Math.Round(drain * 0.50, MidpointRounding.AwayFromZero));
                    }
                    int oldAttHp = attacker.CurrentHP;
                    attacker.CurrentHP = Math.Min(attacker.MaxHP, attacker.CurrentHP + drain);
                    int actualDrain = attacker.CurrentHP - oldAttHp;
                    if (actualDrain > 0)
                    {
                        if (usedVampRelic)
                        {
                            int vampShare = Math.Max(1, (int)Math.Round(actualDrain * (0.15f / lifestealRatio), MidpointRounding.AwayFromZero));
                            state.RecordRelicImpact(RelicType.VampiricFang, heal: vampShare, triggers: 1);
                        }
                        state.EnqueueEvent(new CombatEvent
                        {
                            EventType = CombatEventType.HealApplied,
                            TurnNumber = state.CurrentTurn,
                            SourceUnitId = attacker.InstanceId,
                            TargetUnitId = attacker.InstanceId,
                            SkillName = skill.Name,
                            Value = actualDrain,
                            Description = $"{attacker.Name} drains {actualDrain} HP from combat!",
                            AIDebugSummary = aiDebugSummary
                        });
                    }
                }
            }

            // Aegis Detonation (Kim Cương): Khi Giáp trên đồng đội bị đánh vỡ về 0, nổ 80% Giáp đỉnh vừa vỡ lên toàn bộ hàng đầu địch
            if (target.Team == TeamSide.Player &&
                hadShieldBeforeHit &&
                target.Shield <= 0 &&
                state.HasRelic(RelicType.AegisDetonation))
            {
                int brokenPeak = Math.Max(shieldBeforeHit, state.ConsumeShieldPeak(target.InstanceId));
                int novaDmg = Math.Max(1, (int)Math.Round(brokenPeak * 0.80, MidpointRounding.AwayFromZero));
                List<UnitState> frontEnemies = state.GetFrontmostEnemyRowTargets(TeamSide.Player);
                int totalNovaDealt = 0;
                for (int fe = 0; fe < frontEnemies.Count; fe++)
                {
                    UnitState enemyTarget = frontEnemies[fe];
                    if (enemyTarget == null || !enemyTarget.IsAlive) continue;

                    int rem = novaDmg;
                    if (enemyTarget.Shield > 0)
                    {
                        int abs = Math.Min(enemyTarget.Shield, rem);
                        enemyTarget.Shield -= abs;
                        rem -= abs;
                    }
                    if (rem > 0)
                    {
                        enemyTarget.CurrentHP = Math.Max(0, enemyTarget.CurrentHP - rem);
                    }
                    totalNovaDealt += novaDmg;

                    state.EnqueueEvent(new CombatEvent
                    {
                        EventType = CombatEventType.DamageDealt,
                        TurnNumber = state.CurrentTurn,
                        SourceUnitId = target.InstanceId,
                        TargetUnitId = enemyTarget.InstanceId,
                        SkillName = "Aegis Detonation",
                        Value = novaDmg,
                        Description = $"[Aegis Detonation] {target.Name}'s shattered shield blasts {enemyTarget.Name} for {novaDmg} damage!",
                        AIDebugSummary = aiDebugSummary
                    });

                    if (enemyTarget.CurrentHP <= 0)
                    {
                        HandleUnitDefeated(state, target, enemyTarget, "Aegis Detonation", aiDebugSummary);
                    }
                }

                if (totalNovaDealt > 0)
                {
                    state.RecordRelicImpact(RelicType.AegisDetonation, damage: totalNovaDealt, triggers: 1);
                }
            }
            else if (target.Team == TeamSide.Player && hadShieldBeforeHit && target.Shield <= 0)
            {
                state.ConsumeShieldPeak(target.InstanceId);
            }

            // Relic AegisThorns (Vàng): Phản 60% DEF + 15% Giáp hiện tại lên kẻ tấn công khi có Shield hoặc đang đỡ đòn
            if (target.Team == TeamSide.Player &&
                attacker.IsAlive &&
                attacker.Team != target.Team &&
                (hadShieldBeforeHit || wasIntercepted) &&
                state.HasRelic(RelicType.AegisThorns))
            {
                int rawThorns = Math.Max(1, (int)Math.Round(target.Defense * 0.60 + shieldBeforeHit * 0.15, MidpointRounding.AwayFromZero));
                int thornsDmg = rawThorns;
                if (attacker.Shield > 0)
                {
                    int absorbed = Math.Min(attacker.Shield, thornsDmg);
                    attacker.Shield -= absorbed;
                    thornsDmg -= absorbed;
                }
                if (thornsDmg > 0)
                {
                    attacker.CurrentHP = Math.Max(0, attacker.CurrentHP - thornsDmg);
                }

                state.RecordObservedThorns(target.InstanceId);
                state.RecordRelicImpact(RelicType.AegisThorns, damage: rawThorns, triggers: 1);

                state.EnqueueEvent(new CombatEvent
                {
                    EventType = CombatEventType.DamageDealt,
                    TurnNumber = state.CurrentTurn,
                    SourceUnitId = target.InstanceId,
                    TargetUnitId = attacker.InstanceId,
                    SkillName = "Aegis Thorns",
                    Value = rawThorns,
                    Description = $"[Aegis Thorns] {target.Name} reflects {rawThorns} damage back to {attacker.Name}!",
                    AIDebugSummary = aiDebugSummary
                });

                if (attacker.CurrentHP <= 0)
                {
                    HandleUnitDefeated(state, target, attacker, "Aegis Thorns", aiDebugSummary);
                }
            }

            // Chuyển giai đoạn Boss (Multi-Phase Boss Transitions)
            if (target.IsAlive && target.BossPhase > 0)
            {
                if (target.BossPhase == 1 && target.HPPercentage <= 0.65f)
                {
                    target.BossPhase = 2;
                    double mutShieldMult = state.EndlessBossMutation == 1 ? 1.40 : 1.0;
                    int p2Shield = Math.Max(1, (int)Math.Round(50.0 * Math.Max(1.0f, state.FloorHpScale) * mutShieldMult, MidpointRounding.AwayFromZero));
                    target.Shield += p2Shield;
                    target.CurrentEnergy = target.MaxEnergy;
                    state.EnqueueEvent(new CombatEvent
                    {
                        EventType = CombatEventType.StatusApplied,
                        TurnNumber = state.CurrentTurn,
                        SourceUnitId = target.InstanceId,
                        TargetUnitId = target.InstanceId,
                        SkillName = "Phase Transition",
                        Description = $"[BOSS PHASE 2] The Warden enters Phase 2! Gains +{p2Shield} Shield & full Energy!",
                        AIDebugSummary = aiDebugSummary
                    });
                }
                else if (target.BossPhase == 2 && target.HPPercentage <= 0.35f)
                {
                    target.BossPhase = 3;
                    int atkGain = Math.Max(1, (int)Math.Round(target.Attack * 0.15, MidpointRounding.AwayFromZero));
                    target.Attack += atkGain;
                    target.Speed += 3;
                    state.EnemySquadStrategy = SquadStrategyType.FocusFire;
                    state.EnqueueEvent(new CombatEvent
                    {
                        EventType = CombatEventType.StatusApplied,
                        TurnNumber = state.CurrentTurn,
                        SourceUnitId = target.InstanceId,
                        TargetUnitId = target.InstanceId,
                        SkillName = "Phase Transition",
                        Description = $"[BOSS PHASE 3] The Warden enters Phase 3! Attack +{atkGain}, Speed +3, +20% DMG, Strategy -> FocusFire!",
                        AIDebugSummary = aiDebugSummary
                    });
                }
            }

            // Check death
            if (target.CurrentHP <= 0)
            {
                HandleUnitDefeated(state, attacker, target, skill.Name, aiDebugSummary);
            }
        }

        private static void HandleUnitDefeated(BattleState state, UnitState killer, UnitState defeated, string skillName, string aiDebugSummary)
        {
            bool wasMarkedBeforeDeath = defeated.IsMarked;

            defeated.CurrentHP = 0;
            defeated.Shield = 0;
            defeated.CurrentEnergy = 0;
            defeated.IsMarked = false;
            defeated.IsStunned = false;
            defeated.ProtectingAllyId = null;

            for (int i = 0; i < state.Units.Count; i++)
            {
                if (state.Units[i].ProtectingAllyId == defeated.InstanceId)
                {
                    state.Units[i].ProtectingAllyId = null;
                }
            }

            state.EnqueueEvent(new CombatEvent
            {
                EventType = CombatEventType.UnitDied,
                TurnNumber = state.CurrentTurn,
                SourceUnitId = killer != null ? killer.InstanceId : null,
                TargetUnitId = defeated.InstanceId,
                SkillName = skillName,
                Description = $"{defeated.Name} has fallen!",
                AIDebugSummary = aiDebugSummary
            });

            if (defeated.Team != TeamSide.Enemy) return;

            // Chain Relay (Vàng): truyền Mark sang địch khác, cả đội +15 EN & Celine +15% ATK hết trận
            if (wasMarkedBeforeDeath && state.HasRelic(RelicType.ChainRelay))
            {
                UnitState nextEnemy = null;
                for (int i = 0; i < state.Units.Count; i++)
                {
                    var u = state.Units[i];
                    if (u != null && u.Team == TeamSide.Enemy && u.IsAlive && u.InstanceId != defeated.InstanceId)
                    {
                        nextEnemy = u;
                        break;
                    }
                }

                if (nextEnemy != null)
                {
                    nextEnemy.IsMarked = true;
                    state.EnqueueEvent(new CombatEvent
                    {
                        EventType = CombatEventType.StatusApplied,
                        TurnNumber = state.CurrentTurn,
                        SourceUnitId = killer != null ? killer.InstanceId : null,
                        TargetUnitId = nextEnemy.InstanceId,
                        SkillName = "Chain Relay",
                        Description = $"[Chain Relay] Mark transferred to {nextEnemy.Name}!",
                        AIDebugSummary = aiDebugSummary
                    });
                }

                int totalTeamEn = 0;
                for (int i = 0; i < state.Units.Count; i++)
                {
                    var u = state.Units[i];
                    if (u != null && u.Team == TeamSide.Player && u.IsAlive)
                    {
                        u.CurrentEnergy = Math.Min(u.MaxEnergy, u.CurrentEnergy + 15);
                        totalTeamEn += 15;
                        if (u.Role == UnitRole.Ranger)
                        {
                            state.AddChainRelayAtkStack(u.InstanceId);
                        }
                    }
                }
                state.RecordRelicImpact(RelicType.ChainRelay, energy: totalTeamEn, triggers: 1);
            }

            // Executioner Seal (Vàng): toàn đội +12 Energy, người kết liễu +12% ATK cộng dồn
            if (state.HasRelic(RelicType.ExecutionerSeal))
            {
                int totalTeamEn = 0;
                for (int i = 0; i < state.Units.Count; i++)
                {
                    var u = state.Units[i];
                    if (u != null && u.Team == TeamSide.Player && u.IsAlive)
                    {
                        u.CurrentEnergy = Math.Min(u.MaxEnergy, u.CurrentEnergy + 12);
                        totalTeamEn += 12;
                    }
                }

                if (killer != null && killer.Team == TeamSide.Player)
                {
                    state.AddExecutionerStack(killer.InstanceId);
                }
                state.RecordRelicImpact(RelicType.ExecutionerSeal, energy: totalTeamEn, triggers: 1);
            }
        }

        private static void ResolveHeal(BattleState state, UnitState attacker, SkillInstance skill, UnitState target, string aiDebugSummary)
        {
            if (target == null || !target.IsAlive) return;

            double healMult = attacker.HealAndShieldMultiplier;

            // Rumy H2: Emergency Heal +14%/cấp; H3: Sanctuary Wave +13%/cấp (H1 đã cộng vào UnitState.HealAndShieldPowerPercent)
            if (attacker.Team == TeamSide.Player && attacker.Role == UnitRole.Medic && state != null)
            {
                if (skill.SkillId == "p_med_s1")
                {
                    int h2 = state.GetMetaSkillLevel(MetaSkillId.H2_FieldLogistics);
                    if (h2 > 0)
                    {
                        healMult += 0.14 * h2;
                    }
                }
                else if (skill.SkillId == "p_med_ult")
                {
                    int h3 = state.GetMetaSkillLevel(MetaSkillId.H3_RadiantOverheal);
                    if (h3 > 0)
                    {
                        healMult += 0.13 * h3;
                    }
                }
            }

            int rawHealAmount = Math.Max(1, (int)Math.Round(attacker.Attack * skill.PowerMultiplier * healMult, MidpointRounding.AwayFromZero));
            int healAmount = rawHealAmount;

            // Arcane Overload (Vàng): Chiêu hồi máu tốn >= 20 EN tăng +25% hiệu quả
            if (attacker.Team == TeamSide.Player && state != null && skill.EnergyCost >= 20 && state.HasRelic(RelicType.ArcaneOverload))
            {
                int bonusArcHeal = Math.Max(1, (int)Math.Round(healAmount * 0.25, MidpointRounding.AwayFromZero));
                healAmount += bonusArcHeal;
                state.RecordRelicImpact(RelicType.ArcaneOverload, heal: bonusArcHeal, triggers: 1);
            }

            // Emergency Protocol (Bạc): +45% lượng hồi máu nếu mục tiêu < 45% HP
            if (attacker.Team == TeamSide.Player && state != null && state.HasRelic(RelicType.EmergencyProtocol) && target.HPPercentage < 0.45f)
            {
                int bonusEmHeal = Math.Max(1, (int)Math.Round(healAmount * 0.45, MidpointRounding.AwayFromZero));
                healAmount += bonusEmHeal;
                state.RecordRelicImpact(RelicType.EmergencyProtocol, heal: bonusEmHeal, triggers: 1);
            }

            // Boss Debuff: No Healing (Giảm 50% hiệu quả hồi máu)
            if (state != null && state.ActiveModifier == WorldModifierType.NoHealing)
            {
                healAmount = Math.Max(1, (int)Math.Round(healAmount * 0.50, MidpointRounding.AwayFromZero));
            }

            int oldHP = target.CurrentHP;
            int missing = Math.Max(0, target.MaxHP - oldHP);
            int actualHealed = Math.Min(missing, healAmount);
            int overheal = Math.Max(0, healAmount - actualHealed);
            target.CurrentHP = oldHP + actualHealed;

            state.EnqueueEvent(new CombatEvent
            {
                EventType = CombatEventType.HealApplied,
                TurnNumber = state.CurrentTurn,
                SourceUnitId = attacker.InstanceId,
                TargetUnitId = target.InstanceId,
                SkillName = skill.Name,
                Value = actualHealed,
                Description = $"{target.Name} is healed for {actualHealed} HP by {attacker.Name}.",
                AIDebugSummary = aiDebugSummary
            });

            // Radiant Sanctuary (Vàng): Lượng hồi máu vượt Max HP (Overheal) chuyển 100% thành Giáp (tối đa 35% Max HP)
            if (attacker.Team == TeamSide.Player &&
                overheal > 0 &&
                target.IsAlive &&
                state != null &&
                state.HasRelic(RelicType.RadiantSanctuary))
            {
                int shieldCap = Math.Max(1, (int)Math.Round(target.MaxHP * 0.35, MidpointRounding.AwayFromZero));
                int allowedAdd = Math.Max(0, shieldCap - target.Shield);
                int overhealShield = Math.Min(overheal, allowedAdd);
                if (overhealShield > 0)
                {
                    target.Shield += overhealShield;
                    state.TrackShieldPeak(target.InstanceId, target.Shield);
                    state.RecordRelicImpact(RelicType.RadiantSanctuary, shield: overhealShield, triggers: 1);
                    state.EnqueueEvent(new CombatEvent
                    {
                        EventType = CombatEventType.ShieldApplied,
                        TurnNumber = state.CurrentTurn,
                        SourceUnitId = attacker.InstanceId,
                        TargetUnitId = target.InstanceId,
                        SkillName = "Radiant Sanctuary",
                        Value = overhealShield,
                        Description = $"[Radiant Sanctuary] {target.Name} converts {overhealShield} overheal into Shield!",
                        AIDebugSummary = aiDebugSummary
                    });
                }
            }

            // Rumy Ultimate (Sanctuary Wave): vừa hồi máu (110% ATK) vừa tạo khiên (55% ATK = 50% lượng hồi gốc) cho toàn đội
            if (skill.SkillId == "p_med_ult" && target.IsAlive)
            {
                int bonusShield = Math.Max(1, (int)Math.Round(rawHealAmount * 0.50, MidpointRounding.AwayFromZero));
                target.Shield += bonusShield;
                state.TrackShieldPeak(target.InstanceId, target.Shield);
                state.EnqueueEvent(new CombatEvent
                {
                    EventType = CombatEventType.ShieldApplied,
                    TurnNumber = state.CurrentTurn,
                    SourceUnitId = attacker.InstanceId,
                    TargetUnitId = target.InstanceId,
                    SkillName = skill.Name,
                    Value = bonusShield,
                    Description = $"{target.Name} receives {bonusShield} Shield from {attacker.Name}'s {skill.Name}.",
                    AIDebugSummary = aiDebugSummary
                });
            }
        }

        private static void ResolveShield(BattleState state, UnitState attacker, SkillInstance skill, UnitState target, string aiDebugSummary)
        {
            if (target == null || !target.IsAlive) return;

            bool isArthurBastion =
                attacker.Team == TeamSide.Player &&
                attacker.Role == UnitRole.Guardian &&
                skill.SkillId == "p_g_s2";

            float baseStat = isArthurBastion ? attacker.Defense : attacker.Attack;
            int shieldAmount = Math.Max(1, (int)Math.Round(baseStat * skill.PowerMultiplier * attacker.HealAndShieldMultiplier, MidpointRounding.AwayFromZero));

            // Arthur G3: Bastion Shield tăng +18% lượng giáp tạo ra mỗi cấp (tối đa +90% ở Lv.5)
            if (isArthurBastion && state != null)
            {
                int g3 = state.GetMetaSkillLevel(MetaSkillId.G3_UndyingBastion);
                if (g3 > 0)
                {
                    shieldAmount = Math.Max(1, (int)Math.Round(shieldAmount * (1.0 + 0.18 * g3), MidpointRounding.AwayFromZero));
                }
            }

            target.Shield += shieldAmount;
            if (target.Team == TeamSide.Player)
            {
                state?.TrackShieldPeak(target.InstanceId, target.Shield);
            }

            state.EnqueueEvent(new CombatEvent
            {
                EventType = CombatEventType.ShieldApplied,
                TurnNumber = state.CurrentTurn,
                SourceUnitId = attacker.InstanceId,
                TargetUnitId = target.InstanceId,
                SkillName = skill.Name,
                Value = shieldAmount,
                Description = $"{target.Name} receives {shieldAmount} Shield from {attacker.Name}.",
                AIDebugSummary = aiDebugSummary
            });
        }

        private static void ResolveStun(BattleState state, UnitState attacker, SkillInstance skill, UnitState target, string aiDebugSummary, bool wasIntercepted)
        {
            if (target == null || !target.IsAlive) return;

            if (skill.PowerMultiplier > 0f)
            {
                ResolveDamage(state, attacker, skill, target, aiDebugSummary, wasIntercepted);
            }

            if (!target.IsAlive) return;
            target.IsStunned = true;

            // Shatter Frost (Vàng): đồng minh gây Choáng nhận thêm +10 EN
            if (attacker.Team == TeamSide.Player && attacker.IsAlive && state.HasRelic(RelicType.ShatterFrost))
            {
                attacker.CurrentEnergy = Math.Min(attacker.MaxEnergy, attacker.CurrentEnergy + 10);
                state.RecordRelicImpact(RelicType.ShatterFrost, energy: 10, triggers: 1);
            }

            // Frostbite Nexus (Kim Cương): địch dính Choáng tự động bị Đánh Dấu
            if (attacker.Team == TeamSide.Player && target.Team == TeamSide.Enemy && state.HasRelic(RelicType.FrostbiteNexus))
            {
                target.IsMarked = true;
                state.RecordRelicImpact(RelicType.FrostbiteNexus, triggers: 1);
            }

            state.EnqueueEvent(new CombatEvent
            {
                EventType = CombatEventType.StatusApplied,
                TurnNumber = state.CurrentTurn,
                SourceUnitId = attacker.InstanceId,
                TargetUnitId = target.InstanceId,
                SkillName = skill.Name,
                Description = $"{target.Name} is Stunned by {attacker.Name}!",
                AIDebugSummary = aiDebugSummary
            });
        }

        private static void ResolveMark(BattleState state, UnitState attacker, SkillInstance skill, UnitState target, string aiDebugSummary, bool wasIntercepted)
        {
            if (target == null || !target.IsAlive) return;

            if (skill.PowerMultiplier > 0f)
            {
                ResolveDamage(state, attacker, skill, target, aiDebugSummary, wasIntercepted);
            }

            if (!target.IsAlive) return;
            target.IsMarked = true;

            state.EnqueueEvent(new CombatEvent
            {
                EventType = CombatEventType.StatusApplied,
                TurnNumber = state.CurrentTurn,
                SourceUnitId = attacker.InstanceId,
                TargetUnitId = target.InstanceId,
                SkillName = skill.Name,
                Description = $"{target.Name} is Marked by {attacker.Name}!",
                AIDebugSummary = aiDebugSummary
            });
        }

        private static void ResolveProtectAlly(BattleState state, UnitState attacker, SkillInstance skill, UnitState target, string aiDebugSummary)
        {
            if (target == null || !target.IsAlive) return;

            target.ProtectingAllyId = attacker.InstanceId;

            state.EnqueueEvent(new CombatEvent
            {
                EventType = CombatEventType.StatusApplied,
                TurnNumber = state.CurrentTurn,
                SourceUnitId = attacker.InstanceId,
                TargetUnitId = target.InstanceId,
                SkillName = skill.Name,
                Description = $"{attacker.Name} is now protecting {target.Name}!",
                AIDebugSummary = aiDebugSummary
            });
        }

        private static UnitState FindAliveUnitById(BattleState state, string unitId)
        {
            if (string.IsNullOrEmpty(unitId) || state == null || state.Units == null) return null;

            for (int i = 0; i < state.Units.Count; i++)
            {
                var u = state.Units[i];
                if (u.InstanceId == unitId && u.IsAlive)
                {
                    return u;
                }
            }

            return null;
        }
    }
}
