using System;
using System.Collections.Generic;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Core.Meta;

namespace CrownlessWarband.Core.AI
{
    /// <summary>
    /// Tầng 2: Unit AI (Utility Scoring System & Execution).
    /// Chấm điểm chọn mục tiêu và kỹ năng tối ưu, đồng thời lưu trữ AIDecisionRecord cho F3 Debug (GDD Mục 14, 17, 19).
    /// Pure C# - Không phụ thuộc UnityEngine hay MonoBehaviour.
    /// </summary>
    public static class UnitAI
    {
        /// <summary>
        /// Thực thi trọn vẹn lượt hành động của một Unit theo Utility AI:
        /// Observe -> Evaluate Targets & Actions -> Choose Best Action -> Execute Skill.
        /// </summary>
        public static void ExecuteUnitTurn(BattleState state, UnitState actor)
        {
            if (state == null || actor == null || !actor.IsAlive || actor.IsStunned)
            {
                return;
            }

            SquadStrategyType activeSquadStrategy = actor.Team == TeamSide.Player
                ? state.PlayerSquadStrategy
                : state.EnemySquadStrategy;

            var decisionLog = new UnitAIDecisionLog
            {
                TurnNumber = state.CurrentTurn,
                UnitId = actor.InstanceId,
                UnitName = actor.Name,
                ActiveSquadStrategy = activeSquadStrategy,
                UsedFairEnemyPerception = (actor.Team == TeamSide.Enemy),
                PerceptionSummary = BuildPerceptionSummary(state, actor)
            };

            // 1. Phân loại quân số còn sống của cả 2 phe (Không dùng LINQ)
            var aliveAllies = new List<UnitState>();
            var aliveEnemies = new List<UnitState>();

            for (int i = 0; i < state.Units.Count; i++)
            {
                var u = state.Units[i];
                if (u != null && u.IsAlive)
                {
                    if (u.Team == actor.Team)
                    {
                        aliveAllies.Add(u);
                    }
                    else
                    {
                        aliveEnemies.Add(u);
                    }
                }
            }

            bool allAlliesHighHp = true;
            for (int i = 0; i < aliveAllies.Count; i++)
            {
                if (aliveAllies[i].HPPercentage <= 0.85f)
                {
                    allAlliesHighHp = false;
                    break;
                }
            }

            // 1b. Ưu tiên kỹ năng người chơi đã bấm chờ kích hoạt (chế độ Manual hoặc SemiAuto)
            if (actor.Team == TeamSide.Player && !string.IsNullOrEmpty(actor.QueuedSkillId))
            {
                string queuedId = actor.QueuedSkillId;
                string queuedTargetId = actor.QueuedSkillTargetId;
                actor.QueuedSkillId = null;
                actor.QueuedSkillTargetId = null;

                SkillInstance queuedSkill = null;
                for (int s = 0; s < actor.Skills.Count; s++)
                {
                    if (actor.Skills[s] != null && actor.Skills[s].SkillId == queuedId)
                    {
                        queuedSkill = actor.Skills[s];
                        break;
                    }
                }

                if (queuedSkill != null &&
                    (queuedSkill.ControlMode == SkillControlMode.Manual || queuedSkill.ControlMode == SkillControlMode.SemiAuto) &&
                    queuedSkill.IsReady(actor.CurrentEnergy))
                {
                    var queuedTargets = ResolveQueuedSkillTargets(state, actor, queuedSkill, queuedTargetId, aliveAllies, aliveEnemies, decisionLog);
                    if (queuedTargets.Count > 0)
                    {
                        var queuedBreakdown = new ActionScoreBreakdown
                        {
                            SkillId = queuedSkill.SkillId,
                            SkillName = queuedSkill.Name,
                            ChosenTargetId = queuedTargets[0].InstanceId,
                            ChosenTargetName = queuedTargets[0].Name,
                            BaseUtilityScore = 999f
                        };
                        queuedBreakdown.ReasonTags.Add("PlayerQueued");
                        decisionLog.EvaluatedActions.Add(queuedBreakdown);
                        decisionLog.FinalChosenSkillName = queuedSkill.Name;
                        decisionLog.FinalChosenTargetName = queuedTargets[0].Name;
                        decisionLog.FinalTargetHpAtDecision = $"{queuedTargets[0].CurrentHP}/{queuedTargets[0].MaxHP} ({(int)Math.Round(queuedTargets[0].HPPercentage * 100f)}%)";
                        state.LastUnitDecisions[actor.InstanceId] = decisionLog;

                        CombatResolver.ExecuteSkill(state, actor, queuedSkill, queuedTargets, decisionLog.FormatForDebugUI());
                        return;
                    }
                }
            }

            // 2. Duyệt qua toàn bộ các kỹ năng đã sẵn sàng (Ready Skills)
            SkillInstance chosenSkill = null;
            var chosenTargets = new List<UnitState>();
            float bestActionScore = float.NegativeInfinity;

            foreach (var skill in actor.GetReadySkills())
            {
                if (skill == null) continue;

                // Bỏ qua kỹ năng ở chế độ Manual (chỉ người chơi được bấm kích hoạt ở Phase Planning)
                if (skill.ControlMode == SkillControlMode.Manual) continue;

                // Phân tách rõ nhánh Tấn công (Cận chiến / Tầm xa) và nhánh Hỗ trợ theo SkillCategory
                bool isOffensive = !skill.IsSupportSkill;

                if (isOffensive)
                {
                    // Lọc kẻ địch hợp lệ theo luật tầm đánh và hàng Front/Back
                    var validEnemies = new List<UnitState>();
                    for (int i = 0; i < aliveEnemies.Count; i++)
                    {
                        if (CombatResolver.IsValidTarget(state, actor, skill, aliveEnemies[i]))
                        {
                            validEnemies.Add(aliveEnemies[i]);
                        }
                    }

                    if (validEnemies.Count == 0) continue;

                    UnitState bestTargetForSkill = null;
                    TargetScoreBreakdown bestTargetScore = null;
                    float bestTargetTotal = float.NegativeInfinity;

                    for (int i = 0; i < validEnemies.Count; i++)
                    {
                        var enemy = validEnemies[i];
                        var tb = TargetEvaluator.EvaluateEnemyTarget(state, actor, skill, enemy);
                        AddOrUpdateEvaluatedTarget(decisionLog.EvaluatedTargets, tb);

                        if (tb.TotalScore > bestTargetTotal)
                        {
                            bestTargetTotal = tb.TotalScore;
                            bestTargetForSkill = enemy;
                            bestTargetScore = tb;
                        }
                    }

                    if (bestTargetForSkill != null)
                    {
                        // Kiểm tra điều kiện thi triển kỹ năng do người chơi cấu hình (Player-Configurable AI)
                        if (skill.Slot != SkillSlotType.BasicAttack && actor.AIPolicy != null &&
                            !actor.AIPolicy.IsSkillConditionMet(state, actor, skill, bestTargetForSkill, aliveEnemies.Count))
                        {
                            continue;
                        }

                        var actionScore = ActionEvaluator.EvaluateOffensiveAction(
                            state, actor, skill, bestTargetForSkill, bestTargetScore, aliveEnemies.Count);
                        decisionLog.EvaluatedActions.Add(actionScore);

                        if (actionScore.TotalScore > bestActionScore)
                        {
                            bestActionScore = actionScore.TotalScore;
                            chosenSkill = skill;
                            chosenTargets.Clear();

                            if (skill.TargetType == SkillTargetType.SingleEnemy)
                            {
                                chosenTargets.Add(bestTargetForSkill);
                            }
                            else if (skill.TargetType == SkillTargetType.AllEnemies)
                            {
                                for (int i = 0; i < aliveEnemies.Count; i++)
                                {
                                    chosenTargets.Add(aliveEnemies[i]);
                                }
                            }
                            else if (skill.TargetType == SkillTargetType.EnemyRow)
                            {
                                var rowTargets = state.GetFrontmostEnemyRowTargets(actor.Team);
                                for (int i = 0; i < rowTargets.Count; i++)
                                {
                                    chosenTargets.Add(rowTargets[i]);
                                }
                            }
                        }
                    }
                }
                else
                {
                    // Kỹ năng hỗ trợ (Heal, Shield, ProtectAlly, Self Buff)
                    UnitState targetAlly = null;

                    if (skill.TargetType == SkillTargetType.Self)
                    {
                        targetAlly = actor;
                    }
                    else if (skill.EffectType == SkillEffectType.ProtectAlly)
                    {
                        // Guardian chọn bảo vệ đồng minh yếu hoặc hàng sau (không tự bảo vệ mình)
                        UnitState bestProtected = null;
                        float lowestProtectScore = float.MaxValue;
                        for (int i = 0; i < aliveAllies.Count; i++)
                        {
                            var ally = aliveAllies[i];
                            if (ally.InstanceId == actor.InstanceId) continue;

                            bool isBack = ally.Position.Row == RowType.Back ||
                                          ally.Role == UnitRole.Ranger ||
                                          ally.Role == UnitRole.Medic ||
                                          ally.Role == UnitRole.Mage;

                            // Hàng sau được ưu tiên hơn hàng trước; đồng đội lộ tuyến không người chắn được ưu tiên cao hơn nữa
                            float laneExposureBonus = (isBack && !state.IsBlockedByFrontAlly(ally)) ? -0.35f : 0f;
                            float priority = ally.HPPercentage + (isBack ? 0f : 1.0f) + laneExposureBonus;
                            if (priority < lowestProtectScore)
                            {
                                lowestProtectScore = priority;
                                bestProtected = ally;
                            }
                        }
                        targetAlly = bestProtected;
                    }
                    else
                    {
                        // LowestHpAlly, SingleAlly hoặc AllAllies: Tìm đồng minh có % HP thấp nhất tại thời điểm hành động
                        // Nếu bằng % HP thì ưu tiên người đang mất nhiều máu thực tế hơn
                        UnitState lowestHpAlly = null;
                        float minHpPct = float.MaxValue;
                        int maxMissingHp = -1;
                        for (int i = 0; i < aliveAllies.Count; i++)
                        {
                            var ally = aliveAllies[i];
                            float pct = ally.HPPercentage;
                            int missingHp = Math.Max(0, ally.MaxHP - ally.CurrentHP);
                            if (pct < minHpPct - 0.0001f ||
                                (Math.Abs(pct - minHpPct) <= 0.0001f && missingHp > maxMissingHp))
                            {
                                minHpPct = pct;
                                maxMissingHp = missingHp;
                                lowestHpAlly = ally;
                            }
                        }

                        targetAlly = lowestHpAlly ?? actor;
                    }

                    if (targetAlly != null)
                    {
                        // Kiểm tra điều kiện thi triển kỹ năng do người chơi cấu hình (Player-Configurable AI)
                        if (skill.Slot != SkillSlotType.BasicAttack && actor.AIPolicy != null &&
                            !actor.AIPolicy.IsSkillConditionMet(state, actor, skill, targetAlly, aliveEnemies.Count))
                        {
                            continue;
                        }

                        var actionScore = ActionEvaluator.EvaluateSupportAction(
                            state, actor, skill, targetAlly, allAlliesHighHp);
                        decisionLog.EvaluatedActions.Add(actionScore);

                        if (actionScore.TotalScore > bestActionScore)
                        {
                            bestActionScore = actionScore.TotalScore;
                            chosenSkill = skill;
                            chosenTargets.Clear();
                            if (skill.TargetType == SkillTargetType.AllAllies)
                            {
                                for (int i = 0; i < aliveAllies.Count; i++)
                                {
                                    chosenTargets.Add(aliveAllies[i]);
                                }
                            }
                            else
                            {
                                chosenTargets.Add(targetAlly);
                            }
                        }
                    }
                }
            }

            // 3. Fallback: Nếu không chọn được kỹ năng nào (hoặc không đủ năng lượng/cooldown), dùng đòn đánh cơ bản
            if (chosenSkill == null || chosenTargets.Count == 0)
            {
                SkillInstance basicAttack = actor.GetBasicAttack();
                if (basicAttack != null)
                {
                    var validEnemies = new List<UnitState>();
                    for (int i = 0; i < aliveEnemies.Count; i++)
                    {
                        if (CombatResolver.IsValidTarget(state, actor, basicAttack, aliveEnemies[i]))
                        {
                            validEnemies.Add(aliveEnemies[i]);
                        }
                    }

                    UnitState bestEnemy = null;
                    TargetScoreBreakdown bestTargetScore = null;
                    float bestScoreVal = float.NegativeInfinity;

                    for (int i = 0; i < validEnemies.Count; i++)
                    {
                        var enemy = validEnemies[i];
                        var tb = TargetEvaluator.EvaluateEnemyTarget(state, actor, basicAttack, enemy);
                        AddOrUpdateEvaluatedTarget(decisionLog.EvaluatedTargets, tb);

                        if (tb.TotalScore > bestScoreVal)
                        {
                            bestScoreVal = tb.TotalScore;
                            bestEnemy = enemy;
                            bestTargetScore = tb;
                        }
                    }

                    if (bestEnemy != null)
                    {
                        chosenSkill = basicAttack;
                        chosenTargets.Clear();
                        chosenTargets.Add(bestEnemy);

                        var basicAction = ActionEvaluator.EvaluateOffensiveAction(
                            state, actor, basicAttack, bestEnemy, bestTargetScore, aliveEnemies.Count);
                        decisionLog.EvaluatedActions.Add(basicAction);
                    }
                }
            }

            // 4. Lưu vết tư duy vào Decision Log để phục vụ F3 Explainable AI (kèm snapshot HP mục tiêu ngay lúc chọn)
            decisionLog.FinalChosenSkillName = chosenSkill != null ? chosenSkill.Name : "None";
            UnitState primaryTarget = (chosenTargets.Count > 0 && chosenTargets[0] != null) ? chosenTargets[0] : null;
            decisionLog.FinalChosenTargetName = primaryTarget != null ? primaryTarget.Name : "None";
            decisionLog.FinalTargetHpAtDecision = primaryTarget != null
                ? $"{primaryTarget.CurrentHP}/{primaryTarget.MaxHP} ({(int)Math.Round(primaryTarget.HPPercentage * 100f)}%)"
                : string.Empty;
            state.LastUnitDecisions[actor.InstanceId] = decisionLog;

            // 5. Thực thi kỹ năng qua CombatResolver
            if (chosenSkill != null && chosenTargets.Count > 0)
            {
                CombatResolver.ExecuteSkill(state, actor, chosenSkill, chosenTargets, decisionLog.FormatForDebugUI());
            }
        }

        private static List<UnitState> ResolveQueuedSkillTargets(
            BattleState state,
            UnitState actor,
            SkillInstance skill,
            string preferredTargetId,
            List<UnitState> aliveAllies,
            List<UnitState> aliveEnemies,
            UnitAIDecisionLog decisionLog)
        {
            var targets = new List<UnitState>();
            if (skill.TargetType == SkillTargetType.Self)
            {
                targets.Add(actor);
                return targets;
            }
            if (skill.TargetType == SkillTargetType.AllEnemies)
            {
                for (int i = 0; i < aliveEnemies.Count; i++) targets.Add(aliveEnemies[i]);
                return targets;
            }
            if (skill.TargetType == SkillTargetType.AllAllies)
            {
                for (int i = 0; i < aliveAllies.Count; i++) targets.Add(aliveAllies[i]);
                return targets;
            }
            if (skill.TargetType == SkillTargetType.EnemyRow)
            {
                return state.GetFrontmostEnemyRowTargets(actor.Team);
            }
            if (skill.TargetType != SkillTargetType.SingleEnemy && skill.TargetType != SkillTargetType.EnemyRow)
            {
                UnitState bestAlly = null;
                if (!string.IsNullOrEmpty(preferredTargetId))
                {
                    for (int i = 0; i < aliveAllies.Count; i++)
                    {
                        if (aliveAllies[i].InstanceId == preferredTargetId)
                        {
                            bestAlly = aliveAllies[i];
                            break;
                        }
                    }
                }
                if (bestAlly == null)
                {
                    float lowestPct = float.MaxValue;
                    for (int i = 0; i < aliveAllies.Count; i++)
                    {
                        if (aliveAllies[i].HPPercentage < lowestPct)
                        {
                            lowestPct = aliveAllies[i].HPPercentage;
                            bestAlly = aliveAllies[i];
                        }
                    }
                }
                if (bestAlly != null) targets.Add(bestAlly);
                return targets;
            }

            // SingleEnemy or EnemyRow
            UnitState primaryEnemy = null;
            if (!string.IsNullOrEmpty(preferredTargetId))
            {
                for (int i = 0; i < aliveEnemies.Count; i++)
                {
                    if (aliveEnemies[i].InstanceId == preferredTargetId &&
                        CombatResolver.IsValidTarget(state, actor, skill, aliveEnemies[i]))
                    {
                        primaryEnemy = aliveEnemies[i];
                        break;
                    }
                }
            }
            if (primaryEnemy == null)
            {
                float bestScore = float.NegativeInfinity;
                for (int i = 0; i < aliveEnemies.Count; i++)
                {
                    var e = aliveEnemies[i];
                    if (!CombatResolver.IsValidTarget(state, actor, skill, e)) continue;
                    var tb = TargetEvaluator.EvaluateEnemyTarget(state, actor, skill, e);
                    AddOrUpdateEvaluatedTarget(decisionLog.EvaluatedTargets, tb);
                    if (tb.TotalScore > bestScore)
                    {
                        bestScore = tb.TotalScore;
                        primaryEnemy = e;
                    }
                }
            }

            if (primaryEnemy != null)
            {
                if (skill.TargetType == SkillTargetType.EnemyRow)
                {
                    for (int i = 0; i < aliveEnemies.Count; i++)
                    {
                        if (aliveEnemies[i].Position.Row == primaryEnemy.Position.Row)
                        {
                            targets.Add(aliveEnemies[i]);
                        }
                    }
                }
                else
                {
                    targets.Add(primaryEnemy);
                }
            }

            return targets;
        }

        private static void AddOrUpdateEvaluatedTarget(List<TargetScoreBreakdown> list, TargetScoreBreakdown tb)
        {
            if (list == null || tb == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].TargetUnitId == tb.TargetUnitId)
                {
                    if (tb.TotalScore > list[i].TotalScore)
                    {
                        list[i] = tb;
                    }
                    return;
                }
            }
            list.Add(tb);
        }

        private static string BuildPerceptionSummary(BattleState state, UnitState actor)
        {
            if (state == null || actor == null) return string.Empty;

            if (actor.Team == TeamSide.Enemy)
            {
                int thornsCount = state.ObservedThornsUnitIds != null ? state.ObservedThornsUnitIds.Count : 0;
                int backlineObs = state.ObservedBacklineAttackerIds != null ? state.ObservedBacklineAttackerIds.Count : 0;
                return $"Public[Mod={state.ActiveModifier}, ObsThorns={thornsCount}, ObsBackline={backlineObs}] (No Player Relics/Meta/Policy)";
            }

            int relicCount = state.ActiveRelics != null ? state.ActiveRelics.Count : 0;
            int metaLv = state.ActiveMeta != null ? state.ActiveMeta.GetTotalUpgradedLevels() : 0;
            return $"Player[Mod={state.ActiveModifier}, Relics={relicCount}, Meta={metaLv}/{MetaSkillCatalog.TotalMaxLevels}]";
        }
    }
}
