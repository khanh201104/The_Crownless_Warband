using System;
using System.Collections.Generic;
using CrownlessWarband.Core.AI;
using CrownlessWarband.Core.Events;
using CrownlessWarband.Core.Roguelite;

namespace CrownlessWarband.Core.Battle
{
    /// <summary>
    /// Điều phối chu trình 3 giai đoạn của một lượt đấu (GDD Mục 10):
    /// Phase 1 (Planning) -> Phase 2 (AutoCombat) -> Phase 3 (Resolution).
    /// Pure C# - Không phụ thuộc UnityEngine hay MonoBehaviour.
    /// </summary>
    public static class TurnManager
    {
        /// <summary>
        /// Bắt đầu Phase 1: Planning (Lập kế hoạch).
        /// Cập nhật chiến lược Squad AI 2 phe để người chơi quan sát và điều chỉnh trước khi bấm Auto.
        /// </summary>
        public static void StartPlanningPhase(BattleState state)
        {
            if (state == null) return;

            state.CurrentPhase = TurnPhase.Planning;

            state.EnqueueEvent(new CombatEvent
            {
                EventType = CombatEventType.TurnStarted,
                TurnNumber = state.CurrentTurn,
                Description = $"Turn {state.CurrentTurn} planning phase begins."
            });

            state.EnqueueEvent(new CombatEvent
            {
                EventType = CombatEventType.PhaseChanged,
                TurnNumber = state.CurrentTurn,
                Description = $"Phase changed to {TurnPhase.Planning}."
            });

            // Giảm hồi chiêu Cooldown và tick debuff ở đầu lượt (từ Turn 2 trở đi) trước khi đánh giá chiến lược
            if (state.CurrentTurn > 1)
            {
                state.TickArcaneDefBreaks();
                for (int i = 0; i < state.Units.Count; i++)
                {
                    var u = state.Units[i];
                    if (u == null || !u.IsAlive) continue;

                    for (int s = 0; s < u.Skills.Count; s++)
                    {
                        if (u.Skills[s] != null && u.Skills[s].CurrentCooldown > 0)
                        {
                            u.Skills[s].CurrentCooldown--;
                        }
                    }
                }
            }

            // Endless Boss Mutation #2 (Huyết Nộ): Warden nhận +10 Energy đầu mỗi lượt (từ Turn 2+)
            if (state.EndlessBossMutation == 2 && state.CurrentTurn > 1)
            {
                for (int i = 0; i < state.Units.Count; i++)
                {
                    var u = state.Units[i];
                    if (u != null && u.IsAlive && u.BossPhase > 0)
                    {
                        u.CurrentEnergy = Math.Min(u.MaxEnergy, u.CurrentEnergy + 10);
                        state.EnqueueEvent(new CombatEvent
                        {
                            EventType = CombatEventType.StatusApplied,
                            TurnNumber = state.CurrentTurn,
                            TargetUnitId = u.InstanceId,
                            SkillName = "Mutation: Huyết Nộ",
                            Value = 10,
                            Description = $"[Endless Boss Mutation #2] {u.Name} gains +10 Energy!"
                        });
                    }
                }
            }

            // Đánh giá chiến lược đầu lượt cho cả 2 phe (GDD Mục 10, 20)
            SquadAI.EvaluateAndUpdateStrategy(state, TeamSide.Player);
            SquadAI.EvaluateAndUpdateStrategy(state, TeamSide.Enemy);
        }

        /// <summary>
        /// Kích hoạt kỹ năng thủ công (Manual Skill) do người chơi chọn trong Planning Phase (GDD Mục 11 & 13).
        /// </summary>
        public static bool TryExecuteManualSkill(BattleState state, string unitId, string skillId, string targetId)
        {
            if (state == null || state.CurrentPhase != TurnPhase.Planning)
            {
                return false;
            }

            UnitState unit = null;
            for (int i = 0; i < state.Units.Count; i++)
            {
                var u = state.Units[i];
                if (u != null && u.InstanceId == unitId && u.IsAlive && u.Team == TeamSide.Player)
                {
                    unit = u;
                    break;
                }
            }

            if (unit == null || unit.IsStunned) return false;

            SkillInstance skill = null;
            for (int i = 0; i < unit.Skills.Count; i++)
            {
                if (unit.Skills[i].SkillId == skillId)
                {
                    skill = unit.Skills[i];
                    break;
                }
            }

            if (skill == null || !skill.IsReady(unit.CurrentEnergy)) return false;

            var targets = new List<UnitState>();

            if (skill.TargetType == SkillTargetType.Self)
            {
                targets.Add(unit);
            }
            else if (skill.TargetType == SkillTargetType.AllEnemies)
            {
                for (int i = 0; i < state.Units.Count; i++)
                {
                    var enemy = state.Units[i];
                    if (enemy != null && enemy.IsAlive && enemy.Team == TeamSide.Enemy)
                    {
                        targets.Add(enemy);
                    }
                }
            }
            else
            {
                UnitState target = null;
                for (int i = 0; i < state.Units.Count; i++)
                {
                    var u = state.Units[i];
                    if (u != null && u.InstanceId == targetId && u.IsAlive)
                    {
                        target = u;
                        break;
                    }
                }

                if (target == null) return false;

                if (!CombatResolver.IsValidTarget(state, unit, skill, target))
                {
                    return false;
                }

                if (skill.TargetType == SkillTargetType.EnemyRow)
                {
                    for (int i = 0; i < state.Units.Count; i++)
                    {
                        var enemy = state.Units[i];
                        if (enemy != null && enemy.IsAlive && enemy.Team == target.Team && enemy.Position.Row == target.Position.Row)
                        {
                            targets.Add(enemy);
                        }
                    }
                }
                else
                {
                    targets.Add(target);
                }
            }

            CombatResolver.ExecuteSkill(state, unit, skill, targets, "Manual Skill Execution by Player");
            return true;
        }

        /// <summary>
        /// Bắt đầu Phase 2: Auto Combat (Thực thi theo thứ tự Speed Queue).
        /// Mỗi lượt đi của Unit đều chạy chu trình Observe -> AI -> Action.
        /// Kết thúc Phase 2 sẽ tự động chuyển sang Phase 3: Resolution.
        /// </summary>
        public static void ExecuteAutoCombatPhase(BattleState state)
        {
            if (state == null) return;

            state.CurrentPhase = TurnPhase.AutoCombat;

            state.EnqueueEvent(new CombatEvent
            {
                EventType = CombatEventType.PhaseChanged,
                TurnNumber = state.CurrentTurn,
                Description = $"Phase changed to {TurnPhase.AutoCombat}."
            });

            // Iron Bulwark (Bạc): Khi bắt đầu vào trận chiến (sau khi xếp xong đội hình), toàn bộ đồng minh đứng ở Hàng Trước nhận Giáp 15% Max HP
            if (state.CurrentTurn == 1 && !state.IronBulwarkApplied && state.HasRelic(RelicType.IronBulwark))
            {
                state.IronBulwarkApplied = true;
                for (int i = 0; i < state.Units.Count; i++)
                {
                    UnitState ally = state.Units[i];
                    if (ally == null || !ally.IsAlive || ally.Team != TeamSide.Player) continue;
                    if (ally.Position.Row != RowType.Front) continue;

                    int startShield = Math.Max(1, (int)Math.Round(ally.MaxHP * 0.15, MidpointRounding.AwayFromZero));
                    ally.Shield += startShield;
                    state.TrackShieldPeak(ally.InstanceId, ally.Shield);
                    state.RecordRelicImpact(RelicType.IronBulwark, shield: startShield, triggers: 1);
                    state.EnqueueEvent(new CombatEvent
                    {
                        EventType = CombatEventType.ShieldApplied,
                        TurnNumber = state.CurrentTurn,
                        SourceUnitId = "RELIC_IRON_BULWARK",
                        TargetUnitId = ally.InstanceId,
                        SkillName = "Iron Bulwark",
                        Value = startShield,
                        Description = $"[Iron Bulwark] {ally.Name} gains {startShield} starting Shield (Frontline)."
                    });
                }
            }

            List<UnitState> turnQueue = state.GetTurnOrderQueue();
            // Warband Ascendancy (Kim Cương): Lượt 1 toàn đội +4 SPD khi sắp xếp thứ tự hành động
            if (state.CurrentTurn == 1 && state.HasRelic(RelicType.WarbandAscendancy))
            {
                turnQueue.Sort((a, b) =>
                {
                    int spdA = a.Speed + (a.Team == TeamSide.Player ? 4 : 0);
                    int spdB = b.Speed + (b.Team == TeamSide.Player ? 4 : 0);
                    int cmp = spdB.CompareTo(spdA);
                    if (cmp != 0) return cmp;
                    return string.CompareOrdinal(a.InstanceId, b.InstanceId);
                });
                state.RecordRelicImpact(RelicType.WarbandAscendancy, triggers: 1);
            }

            for (int i = 0; i < turnQueue.Count; i++)
            {
                var unit = turnQueue[i];

                // Kiểm tra điều kiện thắng/thua giữa lượt (nếu một phe đã chết sạch)
                if (IsBattleOver(state, out _))
                {
                    break;
                }

                if (!unit.IsAlive) continue;

                // Thích nghi chiến thuật ngay giữa trận trước khi Unit ra đòn (GDD Mục 23)
                SquadAI.EvaluateAndUpdateStrategy(state, unit.Team);

                // Hết hạn đỡ đòn (Interception): Xóa hiệu ứng bảo vệ từ lượt trước của Guardian
                for (int a = 0; a < state.Units.Count; a++)
                {
                    if (state.Units[a].ProtectingAllyId == unit.InstanceId)
                    {
                        state.Units[a].ProtectingAllyId = null;
                    }
                }

                // Xử lý hiệu ứng Stun: Bị choáng sẽ mất lượt và hết choáng
                if (unit.IsStunned)
                {
                    unit.IsStunned = false;
                    state.EnqueueEvent(new CombatEvent
                    {
                        EventType = CombatEventType.StatusApplied,
                        TurnNumber = state.CurrentTurn,
                        SourceUnitId = unit.InstanceId,
                        Description = $"{unit.Name} is Stunned and skips their turn!"
                    });
                    continue;
                }

                state.EnqueueEvent(new CombatEvent
                {
                    EventType = CombatEventType.UnitTurnStarted,
                    TurnNumber = state.CurrentTurn,
                    SourceUnitId = unit.InstanceId,
                    Description = $"{unit.Name}'s turn begins."
                });

                // Thực thi Utility AI
                UnitAI.ExecuteUnitTurn(state, unit);
            }

            // Tự động chuyển tiếp sang Resolution Phase
            ExecuteResolutionPhase(state);
        }

        /// <summary>
        /// Bắt đầu Phase 3: Battle Resolution (Giải quyết cuối vòng).
        /// Giảm Cooldown kỹ năng, kiểm tra Thắng/Thua. Nếu tiếp tục sẽ tăng Turn và quay lại Planning.
        /// </summary>
        public static void ExecuteResolutionPhase(BattleState state)
        {
            if (state == null) return;

            state.CurrentPhase = TurnPhase.Resolution;

            state.EnqueueEvent(new CombatEvent
            {
                EventType = CombatEventType.PhaseChanged,
                TurnNumber = state.CurrentTurn,
                Description = $"Phase changed to {TurnPhase.Resolution}."
            });

            // 1. Boss Debuff: Acid Rain (cuối mỗi turn gây 4% MaxHP, Shield chặn trước, giữ min 1 HP)
            if (state.ActiveModifier == WorldModifierType.AcidRain)
            {
                for (int i = 0; i < state.Units.Count; i++)
                {
                    var u = state.Units[i];
                    if (u != null && u.IsAlive)
                    {
                        if (state.IsCheatGodModeEnabled && u.Team == TeamSide.Player) continue;
                        int dmg = Math.Max(1, (int)Math.Round(u.MaxHP * 0.04, MidpointRounding.AwayFromZero));
                        if (u.Shield > 0)
                        {
                            int absorbed = Math.Min(u.Shield, dmg);
                            u.Shield -= absorbed;
                            dmg -= absorbed;
                        }
                        if (dmg > 0)
                        {
                            u.CurrentHP = Math.Max(1, u.CurrentHP - dmg);
                        }
                    }
                }

                state.EnqueueEvent(new CombatEvent
                {
                    EventType = CombatEventType.DamageDealt,
                    TurnNumber = state.CurrentTurn,
                    Description = "[Boss Debuff: Acid Rain] Acid rain deals 4% MaxHP damage to all units (absorbed by Shield first)!"
                });
            }

            // 2. Enemy Affix: Regenerator (hồi 8% MaxHP cuối mỗi turn; giảm 50% nếu gặp NoHealing)
            for (int i = 0; i < state.Units.Count; i++)
            {
                var u = state.Units[i];
                if (u != null && u.IsAlive && u.Affix == EnemyAffixType.Regenerator && u.CurrentHP < u.MaxHP)
                {
                    int regenAmount = Math.Max(1, (int)Math.Round(u.MaxHP * 0.08, MidpointRounding.AwayFromZero));
                    if (state.ActiveModifier == WorldModifierType.NoHealing)
                    {
                        regenAmount = Math.Max(1, (int)Math.Round(regenAmount * 0.50, MidpointRounding.AwayFromZero));
                    }
                    u.CurrentHP = Math.Min(u.MaxHP, u.CurrentHP + regenAmount);
                    state.EnqueueEvent(new CombatEvent
                    {
                        EventType = CombatEventType.HealApplied,
                        TurnNumber = state.CurrentTurn,
                        SourceUnitId = u.InstanceId,
                        TargetUnitId = u.InstanceId,
                        Value = regenAmount,
                        Description = $"[Enemy Affix: Regenerator] {u.Name} regenerated {regenAmount} HP."
                    });
                }
            }

            // 2.5 Endless Boss Mutation #3 (Tái Tạo Bóng Tối): hồi 6% MaxHP cuối mỗi lượt ở Phase 2-3 (NoHealing giảm 50%)
            if (state.EndlessBossMutation == 3)
            {
                for (int i = 0; i < state.Units.Count; i++)
                {
                    var u = state.Units[i];
                    if (u != null && u.IsAlive && u.BossPhase >= 2 && u.CurrentHP < u.MaxHP)
                    {
                        int mutRegen = Math.Max(1, (int)Math.Round(u.MaxHP * 0.06, MidpointRounding.AwayFromZero));
                        if (state.ActiveModifier == WorldModifierType.NoHealing)
                        {
                            mutRegen = Math.Max(1, (int)Math.Round(mutRegen * 0.50, MidpointRounding.AwayFromZero));
                        }
                        int oldHp = u.CurrentHP;
                        u.CurrentHP = Math.Min(u.MaxHP, u.CurrentHP + mutRegen);
                        int actualMutRegen = u.CurrentHP - oldHp;
                        if (actualMutRegen > 0)
                        {
                            state.EnqueueEvent(new CombatEvent
                            {
                                EventType = CombatEventType.HealApplied,
                                TurnNumber = state.CurrentTurn,
                                SourceUnitId = u.InstanceId,
                                TargetUnitId = u.InstanceId,
                                SkillName = "Mutation: Tái Tạo",
                                Value = actualMutRegen,
                                Description = $"[Endless Boss Mutation #3] {u.Name} regenerates {actualMutRegen} HP!"
                            });
                        }
                    }
                }
            }

            // 2.6 Battlefield Rhythm (Bạc): Cuối mỗi lượt (từ Lượt 2), đồng đội thấp %HP nhất hồi 6% Max HP & +5 EN
            if (state.CurrentTurn >= 2 && state.HasRelic(RelicType.BattlefieldRhythm))
            {
                UnitState lowestAlly = null;
                float minPct = float.MaxValue;
                for (int i = 0; i < state.Units.Count; i++)
                {
                    var u = state.Units[i];
                    if (u != null && u.Team == TeamSide.Player && u.IsAlive && u.HPPercentage < minPct)
                    {
                        minPct = u.HPPercentage;
                        lowestAlly = u;
                    }
                }
                if (lowestAlly != null)
                {
                    int rhythmHeal = Math.Max(1, (int)Math.Round(lowestAlly.MaxHP * 0.06, MidpointRounding.AwayFromZero));
                    if (state.ActiveModifier == WorldModifierType.NoHealing)
                    {
                        rhythmHeal = Math.Max(1, (int)Math.Round(rhythmHeal * 0.50, MidpointRounding.AwayFromZero));
                    }
                    int oldHp = lowestAlly.CurrentHP;
                    lowestAlly.CurrentHP = Math.Min(lowestAlly.MaxHP, lowestAlly.CurrentHP + rhythmHeal);
                    int actualHeal = lowestAlly.CurrentHP - oldHp;
                    lowestAlly.CurrentEnergy = Math.Min(lowestAlly.MaxEnergy, lowestAlly.CurrentEnergy + 5);
                    state.RecordRelicImpact(RelicType.BattlefieldRhythm, heal: actualHeal, energy: 5, triggers: 1);

                    if (actualHeal > 0)
                    {
                        state.EnqueueEvent(new CombatEvent
                        {
                            EventType = CombatEventType.HealApplied,
                            TurnNumber = state.CurrentTurn,
                            SourceUnitId = lowestAlly.InstanceId,
                            TargetUnitId = lowestAlly.InstanceId,
                            SkillName = "Battlefield Rhythm",
                            Value = actualHeal,
                            Description = $"[Battlefield Rhythm] {lowestAlly.Name} recovers {actualHeal} HP & +5 EN!"
                        });
                    }
                }
            }

            // 3. Cơ chế Sudden Death / Attrition sau lượt 15 để chống giằng co vô tận (Anti-Stall)
            if (state.CurrentTurn >= 15)
            {
                int fatigue = (state.CurrentTurn - 14) * 6;
                for (int i = 0; i < state.Units.Count; i++)
                {
                    var u = state.Units[i];
                    if (u != null && u.IsAlive)
                    {
                        if (state.IsCheatGodModeEnabled && u.Team == TeamSide.Player) continue;
                        u.CurrentHP = Math.Max(0, u.CurrentHP - fatigue);
                        if (u.CurrentHP == 0)
                        {
                            u.Shield = 0;
                            u.CurrentEnergy = 0;
                            u.IsMarked = false;
                            u.IsStunned = false;
                            u.ProtectingAllyId = null;

                            for (int a = 0; a < state.Units.Count; a++)
                            {
                                if (state.Units[a].ProtectingAllyId == u.InstanceId)
                                {
                                    state.Units[a].ProtectingAllyId = null;
                                }
                            }
                            state.EnqueueEvent(new CombatEvent
                            {
                                EventType = CombatEventType.UnitDied,
                                TurnNumber = state.CurrentTurn,
                                TargetUnitId = u.InstanceId,
                                Description = $"{u.Name} succumbed to battlefield exhaustion (Turn {state.CurrentTurn} Fatigue)!"
                            });
                        }
                    }
                }
            }

            // Kiểm tra điều kiện kết thúc trận đấu (Win / Loss)
            if (IsBattleOver(state, out TeamSide? winner))
            {
                string endMsg;
                if (!winner.HasValue)
                {
                    endMsg = "Battle ended in a Draw!";
                }
                else
                {
                    endMsg = $"Battle ended! Winner: {winner.Value}.";
                }

                state.EnqueueEvent(new CombatEvent
                {
                    EventType = CombatEventType.BattleEnded,
                    TurnNumber = state.CurrentTurn,
                    Description = endMsg
                });
            }
            else
            {
                state.CurrentTurn++;
                StartPlanningPhase(state);
            }
        }

        /// <summary>
        /// Kiểm tra xem trận đấu đã ngã ngũ chưa (GDD Mục 10 & 25).
        /// </summary>
        public static bool IsBattleOver(BattleState state, out TeamSide? winner)
        {
            winner = null;
            if (state == null) return false;

            bool playerAlive = false;
            bool enemyAlive = false;

            for (int i = 0; i < state.Units.Count; i++)
            {
                var u = state.Units[i];
                if (u != null && u.IsAlive)
                {
                    if (u.Team == TeamSide.Player)
                    {
                        playerAlive = true;
                    }
                    else if (u.Team == TeamSide.Enemy)
                    {
                        enemyAlive = true;
                    }
                }
            }

            if (!playerAlive && !enemyAlive)
            {
                winner = null; // Hòa
                return true;
            }

            if (!playerAlive)
            {
                winner = TeamSide.Enemy;
                return true;
            }

            if (!enemyAlive)
            {
                winner = TeamSide.Player;
                return true;
            }

            // Giới hạn tối đa 25 lượt: Phân định kết quả theo số lượng sống và % HP để tránh giằng co
            if (state.CurrentTurn >= 25)
            {
                int playerLivingCount = 0;
                int enemyLivingCount = 0;
                float playerTotalHpPct = 0f;
                float enemyTotalHpPct = 0f;

                for (int i = 0; i < state.Units.Count; i++)
                {
                    var u = state.Units[i];
                    if (u != null && u.IsAlive)
                    {
                        if (u.Team == TeamSide.Player)
                        {
                            playerLivingCount++;
                            playerTotalHpPct += u.HPPercentage;
                        }
                        else
                        {
                            enemyLivingCount++;
                            enemyTotalHpPct += u.HPPercentage;
                        }
                    }
                }

                if (playerLivingCount > enemyLivingCount)
                {
                    winner = TeamSide.Player;
                    return true;
                }
                else if (enemyLivingCount > playerLivingCount)
                {
                    winner = TeamSide.Enemy;
                    return true;
                }
                else
                {
                    winner = playerTotalHpPct >= enemyTotalHpPct ? TeamSide.Player : TeamSide.Enemy;
                    return true;
                }
            }

            return false;
        }

        public static bool IsBattleOver(BattleState state)
        {
            return IsBattleOver(state, out _);
        }
    }
}
