using System;
using System.Collections.Generic;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Core.Events;
using CrownlessWarband.Core.Roguelite;

namespace CrownlessWarband.Core.AI
{
    /// <summary>
    /// Tầng 1: Squad AI (Rule-Based Strategy & Coordination).
    /// Đánh giá tình hình toàn đội và chỉ đạo chiến lược đội hình (GDD Mục 20-23, 53).
    /// Pure C# - Không phụ thuộc UnityEngine hay MonoBehaviour.
    /// </summary>
    public static class SquadAI
    {
        /// <summary>
        /// Đánh giá và cập nhật chiến lược đội hình (SquadStrategyType) dựa trên trạng thái chiến trường.
        /// Được gọi ở đầu Phase 1 (Planning) và trước mỗi lượt đi cá nhân (Mid-battle Adaptation).
        /// </summary>
        public static void EvaluateAndUpdateStrategy(BattleState state, TeamSide team)
        {
            if (state == null) return;

            var aliveAllies = new List<UnitState>();
            var aliveEnemies = new List<UnitState>();

            for (int i = 0; i < state.Units.Count; i++)
            {
                var u = state.Units[i];
                if (u != null && u.IsAlive)
                {
                    if (u.Team == team)
                    {
                        aliveAllies.Add(u);
                    }
                    else
                    {
                        aliveEnemies.Add(u);
                    }
                }
            }

            if (aliveAllies.Count == 0 || aliveEnemies.Count == 0) return;

            // 1. Phân tích chỉ số phe ta (Allies - được phép biết bộ kỹ năng của chính phe mình)
            float totalAllyHpPct = 0f;
            bool hasAliveGuardian = false;
            bool allyBacklineInDanger = false;
            bool allyHasExposedBackline = false;
            bool teamHasRangedReach = false;

            // Đồng thời kiểm tra đối thủ có Boss Phase 2-3 công khai để phe Player thủ chủ động hơn
            bool bossInPhase2Or3 = false;
            for (int i = 0; i < aliveEnemies.Count; i++)
            {
                if (aliveEnemies[i].BossPhase >= 2)
                {
                    bossInPhase2Or3 = true;
                    break;
                }
            }

            float dangerHpThreshold = (team == TeamSide.Player && bossInPhase2Or3) ? 0.55f : 0.45f;

            for (int i = 0; i < aliveAllies.Count; i++)
            {
                var ally = aliveAllies[i];
                totalAllyHpPct += ally.HPPercentage;

                if (ally.Role == UnitRole.Guardian)
                {
                    hasAliveGuardian = true;
                }

                bool isPriorityBacklineAlly = ally.Position.Row == RowType.Back ||
                                              ally.Role == UnitRole.Ranger ||
                                              ally.Role == UnitRole.Medic ||
                                              ally.Role == UnitRole.Mage;
                if (isPriorityBacklineAlly && !state.IsBlockedByFrontAlly(ally))
                {
                    allyHasExposedBackline = true;
                }
                if (isPriorityBacklineAlly && ally.HPPercentage < dangerHpThreshold)
                {
                    allyBacklineInDanger = true;
                }

                for (int s = 0; s < ally.Skills.Count; s++)
                {
                    if (ally.Skills[s] != null && ally.Skills[s].IsRangedSkill && ally.BaseThreat >= 35f)
                    {
                        teamHasRangedReach = true;
                        break;
                    }
                }
            }

            float avgAllyHpPct = totalAllyHpPct / aliveAllies.Count;

            // 2. Phân tích phe đối diện CHỈ qua thông tin công khai (Role / Vị trí 3x3 / Hành vi đã lộ - Fair Perception)
            bool enemyHasBacklineThreat = false;
            bool anyEnemyLowHp = false;
            bool enemyHasAliveBackline = false;
            bool enemyHasExposedBackline = false;
            bool enemyHasMeleeAttacker = false;

            for (int i = 0; i < aliveEnemies.Count; i++)
            {
                var enemy = aliveEnemies[i];

                if (enemy.HPPercentage < 0.35f)
                {
                    anyEnemyLowHp = true;
                }

                bool isEnemyBackliner = enemy.Position.Row == RowType.Back ||
                                        enemy.Role == UnitRole.Ranger ||
                                        enemy.Role == UnitRole.Medic ||
                                        enemy.Role == UnitRole.Mage;
                if (isEnemyBackliner)
                {
                    enemyHasAliveBackline = true;
                    if (!state.IsBlockedByFrontAlly(enemy))
                    {
                        enemyHasExposedBackline = true;
                    }
                }

                if (enemy.Role == UnitRole.Guardian || enemy.Role == UnitRole.Vanguard)
                {
                    enemyHasMeleeAttacker = true;
                }

                if (enemy.Role == UnitRole.Ranger ||
                    enemy.Role == UnitRole.Mage ||
                    enemy.EffectiveCritChance >= 20 ||
                    state.HasObservedBacklineAttacker(enemy.InstanceId))
                {
                    enemyHasBacklineThreat = true;
                }
            }

            if (allyHasExposedBackline && enemyHasMeleeAttacker)
            {
                // Khi tuyến sau đứng ở làn trống không có người che và địch còn unit cận chiến, tuyến sau bị uy hiếp
                allyBacklineInDanger = true;
                enemyHasBacklineThreat = true;
            }

            // 3. Logic thích nghi chiến thuật (Mid-Battle AI Adaptation - GDD Mục 23 & 53)
            int lastChangeTurn = team == TeamSide.Player ? state.LastPlayerStrategyChangeTurn : state.LastEnemyStrategyChangeTurn;
            SquadStrategyType oldStrategy = team == TeamSide.Player ? state.PlayerSquadStrategy : state.EnemySquadStrategy;

            // Chống dao động chiến thuật (Thrashing): Chỉ đổi tối đa 1 lần mỗi turn, trừ khi unit chủ chốt tử trận
            if (lastChangeTurn == state.CurrentTurn)
            {
                bool keyUnitDied = (oldStrategy == SquadStrategyType.ProtectBackline && !hasAliveGuardian) ||
                                   (oldStrategy == SquadStrategyType.BacklineDive && !teamHasRangedReach && !enemyHasExposedBackline);
                if (!keyUnitDied)
                {
                    return;
                }
            }

            SquadStrategyType newStrategy = oldStrategy;

            // Ưu tiên 1: Đội hình nguy kịch (< 40% HP trung bình) -> Chuyển sang phòng thủ
            if (avgAllyHpPct < 0.40f)
            {
                newStrategy = SquadStrategyType.Defensive;
            }
            // Ưu tiên 2: Có kẻ địch sắp chết (< 35% HP) -> Tập trung dồn sát thương kết liễu
            else if (anyEnemyLowHp)
            {
                newStrategy = SquadStrategyType.FocusFire;
            }
            // Ưu tiên 3: Logic chiến lược riêng theo từng phe
            else if (team == TeamSide.Enemy)
            {
                // Phe địch chọn BacklineDive khi có unit tầm xa vươn tới 3x3 hoặc phát hiện tuyến sau đối phương đang hở làn
                if ((teamHasRangedReach || enemyHasExposedBackline) && enemyHasAliveBackline)
                {
                    newStrategy = SquadStrategyType.BacklineDive;
                }
                else if (oldStrategy == SquadStrategyType.AntiHeal && state.ActiveModifier == WorldModifierType.NoHealing)
                {
                    newStrategy = SquadStrategyType.FocusFire;
                }
                else
                {
                    // Khi không còn tầm xa hoặc tuyến sau đối phương đã được che kín -> chuyển sang DirectAssault
                    newStrategy = SquadStrategyType.DirectAssault;
                }
            }
            else // TeamSide.Player
            {
                float protectAvgThreshold = bossInPhase2Or3 ? 0.55f : 0.45f;
                if (hasAliveGuardian && (allyBacklineInDanger || enemyHasBacklineThreat || avgAllyHpPct < protectAvgThreshold))
                {
                    newStrategy = SquadStrategyType.ProtectBackline;
                }
                else
                {
                    if (oldStrategy == SquadStrategyType.ProtectBackline || oldStrategy == SquadStrategyType.Defensive)
                    {
                        newStrategy = SquadStrategyType.Balanced;
                    }
                }
            }

            // 4. Nếu chiến lược thay đổi, cập nhật BattleState và phát CombatEvent (đã gỡ bỏ TacticalCore)
            if (newStrategy != oldStrategy)
            {
                if (team == TeamSide.Player)
                {
                    state.PlayerSquadStrategy = newStrategy;
                    state.LastPlayerStrategyChangeTurn = state.CurrentTurn;
                }
                else
                {
                    state.EnemySquadStrategy = newStrategy;
                    state.LastEnemyStrategyChangeTurn = state.CurrentTurn;
                }

                state.EnqueueEvent(new CombatEvent
                {
                    EventType = CombatEventType.SquadStrategyChanged,
                    TurnNumber = state.CurrentTurn,
                    Description = $"{team} Squad AI adapted strategy: {oldStrategy} -> {newStrategy}."
                });
            }
        }

        /// <summary>
        /// Tính điểm cộng chỉ đạo của Squad AI (SquadDirectiveBonus) cho một mục tiêu candidateTarget (GDD Mục 22).
        /// Đồng thời xử lý nhận thức làn 3x3 cho cả đơn vị cận chiến và đánh xa.
        /// </summary>
        public static float GetSquadTargetBonus(BattleState state, UnitState actor, UnitState candidateTarget)
        {
            if (state == null || actor == null || candidateTarget == null) return 0f;

            SquadStrategyType strategy = actor.Team == TeamSide.Player ? state.PlayerSquadStrategy : state.EnemySquadStrategy;
            float bonus = 0f;

            switch (strategy)
            {
                case SquadStrategyType.BacklineDive:
                    if (candidateTarget.Position.Row == RowType.Back ||
                        candidateTarget.Role == UnitRole.Medic ||
                        candidateTarget.Role == UnitRole.Ranger ||
                        candidateTarget.Role == UnitRole.Mage)
                    {
                        bonus += 35f;
                    }
                    else if (actor.IsMeleeUnit && state.CountProtectedTeammatesBehind(candidateTarget, out bool guardsPri) > 0)
                    {
                        // Unit cận chiến phá chốt che chắn trước mặt để mở đường vào hàng sau
                        bonus += guardsPri ? 22f : 18f;
                    }
                    break;

                case SquadStrategyType.FocusFire:
                    if (candidateTarget.IsMarked || candidateTarget.HPPercentage < 0.4f)
                    {
                        bonus += 30f;
                    }
                    break;

                case SquadStrategyType.AntiHeal:
                    if (candidateTarget.Role == UnitRole.Medic)
                    {
                        bonus += 35f;
                    }
                    break;

                case SquadStrategyType.DirectAssault:
                    if (candidateTarget.Position.Row == RowType.Front)
                    {
                        bonus += 20f;
                    }
                    else if (candidateTarget.Position.Row == RowType.Mid && !state.IsBlockedByFrontAlly(candidateTarget))
                    {
                        // Công nhận đơn vị hàng Mid đứng đầu làn không bị che chắn (tuyến tiền phương mở)
                        bonus += 15f;
                    }
                    break;

                case SquadStrategyType.ProtectBackline:
                    // Fair Perception: ưu tiên đánh kẻ địch đánh xa / đã lộ tầm xa
                    if (candidateTarget.Role == UnitRole.Ranger ||
                        candidateTarget.Role == UnitRole.Mage ||
                        state.HasObservedBacklineAttacker(candidateTarget.InstanceId))
                    {
                        bonus += 25f;
                    }
                    else if ((candidateTarget.Role == UnitRole.Guardian || candidateTarget.Role == UnitRole.Vanguard) &&
                             HasExposedBacklineAlly(state, actor.Team))
                    {
                        // Nếu phe mình có tuyến sau đứng làn trống, ưu tiên khống chế/hạ đơn vị cận chiến địch
                        bonus += 15f;
                    }
                    break;
            }

            return bonus;
        }

        private static bool HasExposedBacklineAlly(BattleState state, TeamSide team)
        {
            if (state == null || state.Units == null) return false;
            for (int i = 0; i < state.Units.Count; i++)
            {
                var u = state.Units[i];
                if (u != null && u.IsAlive && u.Team == team)
                {
                    bool isBack = u.Position.Row == RowType.Back ||
                                  u.Role == UnitRole.Medic ||
                                  u.Role == UnitRole.Ranger ||
                                  u.Role == UnitRole.Mage;
                    if (isBack && !state.IsBlockedByFrontAlly(u))
                    {
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
