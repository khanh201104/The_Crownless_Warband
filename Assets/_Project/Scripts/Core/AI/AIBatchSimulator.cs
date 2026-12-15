using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Core.Events;
using CrownlessWarband.Core.Meta;
using CrownlessWarband.Core.Roguelite;
using CrownlessWarband.Core.Save;

namespace CrownlessWarband.Core.AI
{
    /// <summary>
    /// Kết quả thống kê sau khi chạy giả lập hàng loạt trận đấu tự động không đồ họa (Headless Simulation).
    /// </summary>
    [Serializable]
    public class BatchSimulationResult
    {
        public int TotalBattles;
        public int PlayerWins;
        public int EnemyWins;
        public int Draws;
        public float PlayerWinRate => TotalBattles > 0 ? (float)PlayerWins / TotalBattles * 100f : 0f;
        public float AverageTurns;
        public int TotalStrategyAdaptations;
        public float ElapsedMilliseconds;
        public string SummaryReport;

        public override string ToString() => SummaryReport;
    }

    [Serializable]
    public class ThreeTierBenchmarkResult
    {
        public int RunsPerTier;
        public float Run1ZeroMetaWinRate;
        public float Mid45MetaWinRate;
        public float Endgame100MetaWinRate;
        public float Run1AvgBossFloor;
        public float EndgameAvgShards;
        public float ElapsedMilliseconds;
        public string SummaryReport;
    }

    /// <summary>
    /// Kết quả chi tiết của một chuyến đi (Run) khi giả lập leo tầng Endless Mode.
    /// </summary>
    [Serializable]
    public class EndlessRunRecord
    {
        public int RunIndex;
        public int Seed;
        public int HighestFloorReached;
        public int HighestFloorCleared;
        public int EndlessDepthReached;
        public int EndlessBossesDefeated;
        public int BattlesWon;
        public int RelicsCollected;
        public int ShardsEarned;
        public bool EnteredEndless;
        public bool HitFloorCap;
        public string StopReason;
    }

    /// <summary>
    /// Kết quả thống kê kiểm thử giới hạn tầng Endless Mode qua nhiều Run giả lập Headless.
    /// </summary>
    [Serializable]
    public class EndlessBenchmarkResult
    {
        public int RunCount;
        public int MaxFloorCap;
        public int MetaTierPercent;
        public string MetaProfileLabel;
        public UnitBehaviorPreset TeamPreset;
        public int RunsEnteredEndless;
        public int RunsHitCap;
        public float EndlessEntryRate => RunCount > 0 ? (float)RunsEnteredEndless / RunCount * 100f : 0f;
        public int MaxFloorReached;
        public int MaxFloorCleared;
        public int MinFloorReached;
        public int MaxEndlessDepth;
        public float AverageFloorReached;
        public float AverageFloorCleared;
        public float AverageEndlessDepth;
        public float AverageEndlessBossesDefeated;
        public float AverageShardsEarned;
        public float ElapsedMilliseconds;
        public List<EndlessRunRecord> RunRecords = new List<EndlessRunRecord>();
        public string SummaryReport;

        public override string ToString() => SummaryReport;
    }

    /// <summary>
    /// Bộ giả lập AI Headless chạy hàng loạt trận đấu trong Pure C# với tốc độ mili-giây (GDD Section 25 & 49).
    /// Phục vụ phân tích cân bằng game, kiểm thử hồi quy và đánh giá học thuật.
    /// Pure C# - Không phụ thuộc UnityEngine hay MonoBehaviour.
    /// </summary>
    public static class AIBatchSimulator
    {
        /// <summary>
        /// Chạy mô phỏng hàng loạt matchCount trận đấu tự động giữa 2 phe.
        /// </summary>
        public static BatchSimulationResult RunBatchSimulation(
            int matchCount,
            int baseSeed,
            WorldModifierType modifier = WorldModifierType.None,
            UnitBehaviorPreset teamPresetOverride = UnitBehaviorPreset.Balanced)
        {
            var stopwatch = Stopwatch.StartNew();

            int playerWins = 0;
            int enemyWins = 0;
            int draws = 0;
            int totalTurns = 0;
            int totalAdaptations = 0;

            for (int match = 0; match < matchCount; match++)
            {
                int matchSeed = baseSeed + (match * 79) + 13;

                // 1. Tạo đội hình người chơi với Preset chỉ định
                // Trong AIBatchSimulator.cs (thay thế đoạn tạo playerUnits ở đầu vòng lặp for):
                var playerUnits = CampaignGenerator.CreateDefaultPlayerWarband();
                for (int p = 0; p < playerUnits.Count; p++)
                {
                    playerUnits[p].AIPolicy.BehaviorPreset = teamPresetOverride;

                    // Cho phép các kỹ năng Manual (như Ultimate Meteor Storm của Mage) tự động kích hoạt khi chạy giả lập Headless
                    for (int s = 0; s < playerUnits[p].Skills.Count; s++)
                    {
                        if (playerUnits[p].Skills[s].ControlMode == SkillControlMode.Manual)
                        {
                            playerUnits[p].Skills[s].ControlMode = SkillControlMode.Auto;
                        }
                    }
                }

                // 2. Tạo trạng thái trận đấu
                var state = new BattleState
                {
                    RunSeed = matchSeed,
                    CurrentTurn = 1,
                    CurrentPhase = TurnPhase.Planning,
                    PlayerSquadStrategy = SquadStrategyType.Balanced,
                    EnemySquadStrategy = SquadStrategyType.DirectAssault,
                    ActiveModifier = modifier
                };

                for (int p = 0; p < playerUnits.Count; p++)
                {
                    state.Units.Add(playerUnits[p]);
                }

                // 3. Sinh kẻ địch (5v5 chuẩn GDD 53)
                SpawnSimulatorEnemyTeam(state, matchSeed);

                // 4. Chạy vòng lặp trận đấu (Turn loop) cho đến khi có kết quả hoặc chạm trần 30 lượt
                TurnManager.StartPlanningPhase(state);

                while (!TurnManager.IsBattleOver(state, out var winner) && state.CurrentTurn < 30)
                {
                    TurnManager.ExecuteAutoCombatPhase(state);
                }

                totalTurns += state.CurrentTurn;

                // 5. Đếm số lần Squad AI thích nghi chiến thuật
                for (int e = 0; e < state.CombatLog.Count; e++)
                {
                    if (state.CombatLog[e].Contains("Squad AI adapted strategy"))
                    {
                        totalAdaptations++;
                    }
                }

                // 6. Ghi nhận kết quả
                if (TurnManager.IsBattleOver(state, out var finalWinner))
                {
                    if (finalWinner == TeamSide.Player)
                    {
                        playerWins++;
                    }
                    else if (finalWinner == TeamSide.Enemy)
                    {
                        enemyWins++;
                    }
                    else
                    {
                        draws++;
                    }
                }
                else
                {
                    draws++;
                }
            }

            stopwatch.Stop();

            float avgTurns = matchCount > 0 ? (float)totalTurns / matchCount : 0f;
            float elapsedMs = (float)stopwatch.Elapsed.TotalMilliseconds;

            var sb = new StringBuilder();
            sb.AppendLine("================ HEADLESS AI BATCH SIMULATION REPORT ================");
            sb.AppendLine($"Matches Simulated: {matchCount} | Base Seed: {baseSeed} | Modifier: {modifier}");
            sb.AppendLine($"Team Behavior Preset: [{teamPresetOverride}]");
            sb.AppendLine($"Player Wins: {playerWins} ({(matchCount > 0 ? (float)playerWins / matchCount * 100f : 0f):F1}%) | Enemy Wins: {enemyWins} | Draws: {draws}");
            sb.AppendLine($"Average Turns per Battle: {avgTurns:F1}");
            sb.AppendLine($"Total Squad Strategy Adaptations: {totalAdaptations} ({(matchCount > 0 ? (float)totalAdaptations / matchCount : 0f):F1} / match)");
            sb.AppendLine($"Execution Time: {elapsedMs:F1} ms ({(matchCount > 0 ? elapsedMs / matchCount : 0f):F2} ms/match)");
            sb.AppendLine("=====================================================================");

            return new BatchSimulationResult
            {
                TotalBattles = matchCount,
                PlayerWins = playerWins,
                EnemyWins = enemyWins,
                Draws = draws,
                AverageTurns = avgTurns,
                TotalStrategyAdaptations = totalAdaptations,
                ElapsedMilliseconds = elapsedMs,
                SummaryReport = sb.ToString()
            };
        }

        /// <summary>
        /// Kiểm chứng đường cong độ khó qua 3 mốc Meta: 0% (Run 1: Trung bình–Khó) -> 45% (Midgame) -> 100% (Endgame: Khá dễ).
        /// </summary>
        public static ThreeTierBenchmarkResult RunThreeTierDifficultyBenchmark(int runsPerTier = 20, int baseSeed = CampaignGenerator.FixedCampaignSeed)
        {
            var sw = Stopwatch.StartNew();

            float RunTier(int presetPct, out float avgHighestFloor, out float avgShards)
            {
                int wins = 0;
                int floorSum = 0;
                int shardSum = 0;

                for (int r = 0; r < runsPerTier; r++)
                {
                    var meta = new MetaProgressionState();
                    MetaSkillCatalog.ApplyPresetTier(meta, presetPct);

                    int runSeed = baseSeed + (r * 997);
                    var run = CampaignGenerator.CreateNewRun(runSeed, CampaignGenerator.CreateDefaultPlayerWarband(), meta);

                    // Mở Ultimate tự động khi giả lập
                    for (int p = 0; p < run.PlayerRoster.Count; p++)
                    {
                        for (int s = 0; s < run.PlayerRoster[p].Skills.Count; s++)
                        {
                            if (run.PlayerRoster[p].Skills[s].ControlMode == SkillControlMode.Manual)
                            {
                                run.PlayerRoster[p].Skills[s].ControlMode = SkillControlMode.Auto;
                            }
                        }
                    }

                    string currentId = "F0_L0";
                    int maxFloor = 0;

                    while (!string.IsNullOrEmpty(currentId))
                    {
                        var node = run.GetNode(currentId);
                        if (node == null) break;

                        run.CurrentNodeId = node.NodeId;
                        run.CurrentFloor = node.FloorIndex;
                        maxFloor = Math.Max(maxFloor, node.FloorIndex);

                        if (node.NodeType == CampaignNodeType.Event ||
                            node.NodeType == CampaignNodeType.Shop)
                        {
                            CampaignGenerator.ResolveNonCombatNode(run, node);

                            if (node.NodeType == CampaignNodeType.Shop && run.PendingShopOffers.Count > 0)
                            {
                                RewardOption best = PickBestOption(run, run.PendingShopOffers);
                                if (best != null && run.Gold >= best.GoldCost)
                                {
                                    CampaignGenerator.PurchaseShopOffer(run, best);
                                }
                                run.PendingShopOffers.Clear();
                                if (run.PendingShopSupportOffers != null) run.PendingShopSupportOffers.Clear();
                            }
                            else
                            {
                                ApplySimulatedReward(run);
                            }
                        }
                        else
                        {
                            var battle = CampaignGenerator.CreateBattleForNode(run, node);
                            TurnManager.StartPlanningPhase(battle);
                            while (!TurnManager.IsBattleOver(battle, out _) && battle.CurrentTurn < 25)
                            {
                                TurnManager.ExecuteAutoCombatPhase(battle);
                            }

                            if (TurnManager.IsBattleOver(battle, out var winner) && winner == TeamSide.Player)
                            {
                                CampaignGenerator.CompleteNodeVictory(run, node, battle, meta);
                                if (node.NodeType == CampaignNodeType.Boss)
                                {
                                    wins++;
                                    break;
                                }
                                ApplySimulatedReward(run);
                            }
                            else
                            {
                                break;
                            }
                        }

                        if (node.NextNodeIds.Count == 0)
                        {
                            currentId = null;
                        }
                        else if (node.NextNodeIds.Count == 1)
                        {
                            currentId = node.NextNodeIds[0];
                        }
                        else
                        {
                            currentId = SelectNextEndlessNodeId(run, node);
                        }
                    }

                    floorSum += maxFloor;
                    shardSum += run.ShardsEarnedThisRun;
                }

                avgHighestFloor = runsPerTier > 0 ? (float)floorSum / runsPerTier : 0f;
                avgShards = runsPerTier > 0 ? (float)shardSum / runsPerTier : 0f;
                return runsPerTier > 0 ? (float)wins / runsPerTier * 100f : 0f;
            }

            float run1Rate = RunTier(0, out float run1Floor, out float _);
            float midRate = RunTier(45, out float _, out float _);
            float endRate = RunTier(100, out float _, out float endShards);
            sw.Stop();

            return new ThreeTierBenchmarkResult
            {
                RunsPerTier = runsPerTier,
                Run1ZeroMetaWinRate = run1Rate,
                Mid45MetaWinRate = midRate,
                Endgame100MetaWinRate = endRate,
                Run1AvgBossFloor = run1Floor,
                EndgameAvgShards = endShards,
                ElapsedMilliseconds = (float)sw.Elapsed.TotalMilliseconds,
                SummaryReport = $"Run1(0%): {run1Rate:F1}% | Mid(45%): {midRate:F1}% | Endgame(100%): {endRate:F1}%"
            };
        }

        /// <summary>
        /// Chạy giả lập leo tầng từ Tầng 1 vào Endless Mode cho tới khi toàn đội gục ngã hoặc chạm trần kiểm thử (maxFloorCap).
        /// Phục vụ đo tầng tối đa đội hình có thể đạt được và phát hiện điểm nghẽn cân bằng trong Endless Mode.
        /// </summary>
        public static EndlessBenchmarkResult RunEndlessDepthBenchmark(
            int runCount = 10,
            int baseSeed = CampaignGenerator.FixedCampaignSeed,
            int metaTierPercent = 100,
            UnitBehaviorPreset teamPresetOverride = UnitBehaviorPreset.Balanced,
            int maxFloorCap = 40,
            MetaProgressionState customMetaOverride = null,
            List<UnitTemplateSaveEntry> savedFormation = null)
        {
            var sw = Stopwatch.StartNew();
            runCount = Math.Max(1, runCount);
            maxFloorCap = Math.Max(6, maxFloorCap);

            var records = new List<EndlessRunRecord>(runCount);
            var stopFloorCounts = new Dictionary<int, int>();

            int runsEnteredEndless = 0;
            int runsHitCap = 0;
            int maxFloorReached0 = 0;
            int maxFloorCleared0 = -1;
            int minFloorReached0 = int.MaxValue;
            int maxEndlessDepth = 0;

            long floorReachedSum1 = 0;
            long floorClearedSum1 = 0;
            long endlessDepthSum = 0;
            long endlessBossSum = 0;
            long shardsSum = 0;

            string profileLabel = customMetaOverride != null
                ? $"Đội hiện tại ({customMetaOverride.GetTotalUpgradedLevels()}/{MetaSkillCatalog.TotalMaxLevels} Lv)"
                : $"{metaTierPercent}% Meta";

            for (int r = 0; r < runCount; r++)
            {
                MetaProgressionState meta = customMetaOverride != null
                    ? customMetaOverride.Clone()
                    : new MetaProgressionState();
                if (customMetaOverride == null)
                {
                    MetaSkillCatalog.ApplyPresetTier(meta, metaTierPercent);
                }

                int runSeed = baseSeed + (r * 997);
                var run = CampaignGenerator.CreateNewRun(runSeed, CampaignGenerator.CreateDefaultPlayerWarband(), meta, savedFormation);

                for (int p = 0; p < run.PlayerRoster.Count; p++)
                {
                    var unit = run.PlayerRoster[p];
                    if (unit == null) continue;
                    if (unit.AIPolicy != null)
                    {
                        unit.AIPolicy.BehaviorPreset = teamPresetOverride;
                    }
                    for (int s = 0; s < unit.Skills.Count; s++)
                    {
                        if (unit.Skills[s] != null && unit.Skills[s].ControlMode == SkillControlMode.Manual)
                        {
                            unit.Skills[s].ControlMode = SkillControlMode.Auto;
                        }
                    }
                }

                string currentId = "F0_L0";
                int runMaxReached = 0;
                int runMaxCleared = -1;
                int endlessBossesDefeated = 0;
                bool enteredEndless = false;
                bool hitCap = false;
                string stopReason = "Hoàn thành toàn bộ nhánh";
                int safetySteps = 0;

                while (!string.IsNullOrEmpty(currentId) && safetySteps < maxFloorCap * 3 + 10)
                {
                    safetySteps++;
                    var node = run.GetNode(currentId);
                    if (node == null) break;

                    if (node.FloorIndex >= maxFloorCap)
                    {
                        hitCap = true;
                        stopReason = $"Chạm trần kiểm thử Tầng {maxFloorCap} (Endless +{maxFloorCap - 4})";
                        break;
                    }

                    run.CurrentNodeId = node.NodeId;
                    run.CurrentFloor = node.FloorIndex;
                    if (node.FloorIndex > runMaxReached) runMaxReached = node.FloorIndex;

                    if (node.NodeType == CampaignNodeType.Event ||
                        node.NodeType == CampaignNodeType.Shop)
                    {
                        CampaignGenerator.ResolveNonCombatNode(run, node);

                        if (node.NodeType == CampaignNodeType.Shop && run.PendingShopOffers.Count > 0)
                        {
                            RewardOption best = PickBestOption(run, run.PendingShopOffers);
                            if (best != null && run.Gold >= best.GoldCost)
                            {
                                CampaignGenerator.PurchaseShopOffer(run, best);
                            }
                            run.PendingShopOffers.Clear();
                            if (run.PendingShopSupportOffers != null) run.PendingShopSupportOffers.Clear();
                        }
                        else
                        {
                            ApplySimulatedReward(run);
                        }

                        if (node.FloorIndex > runMaxCleared) runMaxCleared = node.FloorIndex;
                    }
                    else
                    {
                        var battle = CampaignGenerator.CreateBattleForNode(run, node);
                        TurnManager.StartPlanningPhase(battle);
                        while (!TurnManager.IsBattleOver(battle, out _) && battle.CurrentTurn < 30)
                        {
                            TurnManager.ExecuteAutoCombatPhase(battle);
                        }

                        if (TurnManager.IsBattleOver(battle, out var winner) && winner == TeamSide.Player)
                        {
                            bool wasCampaignFinalBoss = (node.NodeType == CampaignNodeType.Boss && node.FloorIndex == 4 && run.EndlessFloorDepth == 0);
                            bool wasEndlessBoss = (node.NodeType == CampaignNodeType.Boss && node.FloorIndex >= 5);

                            CampaignGenerator.CompleteNodeVictory(run, node, battle, meta);
                            if (node.FloorIndex > runMaxCleared) runMaxCleared = node.FloorIndex;
                            if (wasEndlessBoss) endlessBossesDefeated++;

                            if (wasCampaignFinalBoss)
                            {
                                enteredEndless = true;
                                // Mở khóa Endless đúng 1 lần khi qua Boss Tầng 4 lần đầu (tầng 5+ tự sinh trong CompleteNodeVictory/ResolveNonCombatNode)
                                CampaignGenerator.AdvanceToNextEndlessFloor(run);
                                run.PendingRewards = CampaignGenerator.GeneratePostBattleRewards(
                                    run.Seed,
                                    run.CurrentFloor,
                                    run.CollectedRelics,
                                    CampaignNodeType.Boss);
                            }

                            ApplySimulatedReward(run);
                        }
                        else
                        {
                            string endlessTag = node.FloorIndex >= 5 ? $" (Endless +{node.FloorIndex - 4})" : string.Empty;
                            string modTag = (node.NodeType == CampaignNodeType.Boss && node.Modifier != WorldModifierType.None)
                                ? $" [{node.Modifier}]"
                                : string.Empty;
                            stopReason = $"Gục tại Tầng {node.FloorIndex + 1}{endlessTag} • {node.Title}{modTag}";
                            break;
                        }
                    }

                    currentId = SelectNextEndlessNodeId(run, node);
                    if (!string.IsNullOrEmpty(currentId))
                    {
                        var nextNode = run.GetNode(currentId);
                        if (nextNode != null && nextNode.FloorIndex >= maxFloorCap)
                        {
                            hitCap = true;
                            stopReason = $"Chạm trần kiểm thử Tầng {maxFloorCap} (Endless +{maxFloorCap - 4})";
                            break;
                        }
                    }
                }

                int endlessDepthReached = Math.Max(0, runMaxReached - 4);
                int reached1Based = runMaxReached + 1;
                int cleared1Based = runMaxCleared >= 0 ? (runMaxCleared + 1) : 0;

                if (enteredEndless || endlessDepthReached > 0)
                {
                    enteredEndless = true;
                    runsEnteredEndless++;
                }
                if (hitCap) runsHitCap++;

                if (runMaxReached > maxFloorReached0) maxFloorReached0 = runMaxReached;
                if (runMaxCleared > maxFloorCleared0) maxFloorCleared0 = runMaxCleared;
                if (runMaxReached < minFloorReached0) minFloorReached0 = runMaxReached;
                if (endlessDepthReached > maxEndlessDepth) maxEndlessDepth = endlessDepthReached;

                floorReachedSum1 += reached1Based;
                floorClearedSum1 += cleared1Based;
                endlessDepthSum += endlessDepthReached;
                endlessBossSum += endlessBossesDefeated;
                shardsSum += run.ShardsEarnedThisRun;

                if (!hitCap)
                {
                    stopFloorCounts[reached1Based] = stopFloorCounts.TryGetValue(reached1Based, out int cnt) ? cnt + 1 : 1;
                }

                records.Add(new EndlessRunRecord
                {
                    RunIndex = r + 1,
                    Seed = runSeed,
                    HighestFloorReached = runMaxReached,
                    HighestFloorCleared = runMaxCleared,
                    EndlessDepthReached = endlessDepthReached,
                    EndlessBossesDefeated = endlessBossesDefeated,
                    BattlesWon = run.BattlesWon,
                    RelicsCollected = run.CollectedRelics != null ? run.CollectedRelics.Count : 0,
                    ShardsEarned = run.ShardsEarnedThisRun,
                    EnteredEndless = enteredEndless,
                    HitFloorCap = hitCap,
                    StopReason = stopReason
                });
            }

            sw.Stop();

            int maxFloorReached1 = maxFloorReached0 + 1;
            int maxFloorCleared1 = maxFloorCleared0 >= 0 ? (maxFloorCleared0 + 1) : 0;
            int minFloorReached1 = minFloorReached0 == int.MaxValue ? 1 : (minFloorReached0 + 1);
            float avgFloorReached1 = (float)floorReachedSum1 / runCount;
            float avgFloorCleared1 = (float)floorClearedSum1 / runCount;
            float avgEndlessDepth = (float)endlessDepthSum / runCount;
            float avgEndlessBoss = (float)endlessBossSum / runCount;
            float avgShards = (float)shardsSum / runCount;
            float elapsedMs = (float)sw.Elapsed.TotalMilliseconds;

            var sb = new StringBuilder();
            sb.AppendLine("============== BÁO CÁO GIẢ LẬP GIỚI HẠN ENDLESS MODE ==============");
            sb.AppendLine($"Cấu hình: {profileLabel} | Phong cách: [{teamPresetOverride}] | Số Run: {runCount} | Trần kiểm thử: Tầng {maxFloorCap}");
            sb.AppendLine($"Tầng cao nhất đạt tới: Tầng {maxFloorReached1} (Endless +{maxEndlessDepth}) | Vượt sạch cao nhất: Tầng {maxFloorCleared1}");
            sb.AppendLine($"Trung bình đạt: Tầng {avgFloorReached1:F1} (Vượt sạch TB: Tầng {avgFloorCleared1:F1} | Sâu Endless TB: +{avgEndlessDepth:F1})");
            sb.AppendLine($"Thấp nhất: Tầng {minFloorReached1} | Tỉ lệ vào Endless (>T5): {(float)runsEnteredEndless / runCount * 100f:F1}% ({runsEnteredEndless}/{runCount}) | Chạm trần: {runsHitCap}/{runCount}");
            sb.AppendLine($"Boss Endless hạ TB: {avgEndlessBoss:F1} | Mảnh Vương Miện TB: +{avgShards:F0} | Thời gian: {elapsedMs:F1} ms");

            if (stopFloorCounts.Count > 0)
            {
                var floorPairs = new List<KeyValuePair<int, int>>(stopFloorCounts.Count);
                foreach (var kv in stopFloorCounts)
                {
                    floorPairs.Add(kv);
                }
                floorPairs.Sort((a, b) =>
                {
                    int cmp = b.Value.CompareTo(a.Value);
                    return cmp != 0 ? cmp : a.Key.CompareTo(b.Key);
                });

                sb.Append("Điểm nghẽn phổ biến nhất: ");
                int showCount = Math.Min(3, floorPairs.Count);
                for (int i = 0; i < showCount; i++)
                {
                    if (i > 0) sb.Append(" • ");
                    int f1 = floorPairs[i].Key;
                    string tag = f1 >= 6 ? $" (Endless +{f1 - 5})" : string.Empty;
                    sb.Append($"Tầng {f1}{tag}: {floorPairs[i].Value} lần");
                }
                sb.AppendLine();
            }

            sb.AppendLine("---------------------------------------------------------------------");
            for (int i = 0; i < records.Count; i++)
            {
                var rec = records[i];
                sb.AppendLine($"Run #{rec.RunIndex:D2} [Seed:{rec.Seed}] -> Đạt Tầng {rec.HighestFloorReached + 1} (Qua sạch T{(rec.HighestFloorCleared >= 0 ? rec.HighestFloorCleared + 1 : 0)}, Boss Endless: {rec.EndlessBossesDefeated}, Di vật: {rec.RelicsCollected}) | {rec.StopReason}");
            }
            sb.AppendLine("=====================================================================");

            return new EndlessBenchmarkResult
            {
                RunCount = runCount,
                MaxFloorCap = maxFloorCap,
                MetaTierPercent = customMetaOverride != null ? -1 : metaTierPercent,
                MetaProfileLabel = profileLabel,
                TeamPreset = teamPresetOverride,
                RunsEnteredEndless = runsEnteredEndless,
                RunsHitCap = runsHitCap,
                MaxFloorReached = maxFloorReached1,
                MaxFloorCleared = maxFloorCleared1,
                MinFloorReached = minFloorReached1,
                MaxEndlessDepth = maxEndlessDepth,
                AverageFloorReached = avgFloorReached1,
                AverageFloorCleared = avgFloorCleared1,
                AverageEndlessDepth = avgEndlessDepth,
                AverageEndlessBossesDefeated = avgEndlessBoss,
                AverageShardsEarned = avgShards,
                ElapsedMilliseconds = elapsedMs,
                RunRecords = records,
                SummaryReport = sb.ToString()
            };
        }

        /// <summary>
        /// So sánh tầng tối đa Endless Mode mà đội hình đạt được qua 3 mốc Meta: 0% -> 45% -> 100%.
        /// </summary>
        public static EndlessBenchmarkResult RunEndlessThreeTierComparison(
            int runsPerTier = 10,
            int baseSeed = CampaignGenerator.FixedCampaignSeed,
            UnitBehaviorPreset preset = UnitBehaviorPreset.Balanced,
            int maxFloorCap = 40)
        {
            var r0 = RunEndlessDepthBenchmark(runsPerTier, baseSeed, 0, preset, maxFloorCap);
            var r45 = RunEndlessDepthBenchmark(runsPerTier, baseSeed, 45, preset, maxFloorCap);
            var r100 = RunEndlessDepthBenchmark(runsPerTier, baseSeed, 100, preset, maxFloorCap);

            float totalMs = r0.ElapsedMilliseconds + r45.ElapsedMilliseconds + r100.ElapsedMilliseconds;
            var sb = new StringBuilder();
            sb.AppendLine("=========== SO SÁNH GIỚI HẠN ENDLESS QUA 3 MỐC KỸ NĂNG GỐC ===========");
            sb.AppendLine($"Phong cách đội: [{preset}] | Số Run mỗi mốc: {runsPerTier} | Trần kiểm thử: Tầng {maxFloorCap} | Tổng thời gian: {totalMs:F1} ms");
            sb.AppendLine($"• Mốc 0% (Chưa mở): Tầng cao nhất {r0.MaxFloorReached} (TB {r0.AverageFloorReached:F1}) | Vào Endless: {r0.EndlessEntryRate:F0}% | Boss Endless TB: {r0.AverageEndlessBossesDefeated:F1}");
            sb.AppendLine($"• Mốc 45% (Giữa game): Tầng cao nhất {r45.MaxFloorReached} (TB {r45.AverageFloorReached:F1}) | Vào Endless: {r45.EndlessEntryRate:F0}% | Boss Endless TB: {r45.AverageEndlessBossesDefeated:F1}");
            sb.AppendLine($"• Mốc 100% (Tối đa): Tầng cao nhất {r100.MaxFloorReached} (TB {r100.AverageFloorReached:F1}) | Vào Endless: {r100.EndlessEntryRate:F0}% | Boss Endless TB: {r100.AverageEndlessBossesDefeated:F1}");
            sb.AppendLine();
            sb.Append(r100.SummaryReport);

            r100.ElapsedMilliseconds = totalMs;
            r100.MetaProfileLabel = "So sánh 0% / 45% / 100%";
            r100.SummaryReport = sb.ToString();
            return r100;
        }

        /// <summary>
        /// Kiểm thử đường cong 9 mốc Cây Kỹ Năng (0%, 20%, 40%, 50%, 60%, 70%, 80%, 90%, 100%)
        /// so với mục tiêu F5 -> F7 -> F9 -> F10 -> F12 -> F14 -> F16 -> F18 -> F20, trả về EndlessBenchmarkResult cho Debug F8.
        /// </summary>
        public static EndlessBenchmarkResult RunEndlessNineMilestoneBenchmark(
            int runsPerTier = 8,
            int baseSeed = CampaignGenerator.FixedCampaignSeed,
            UnitBehaviorPreset preset = UnitBehaviorPreset.Balanced,
            int maxFloorCap = 25)
        {
            int[] tiers = { 0, 20, 40, 50, 60, 70, 80, 90, 100 };
            int[] targets = { 5, 7, 9, 10, 12, 14, 16, 18, 20 };

            var sb = new StringBuilder();
            sb.AppendLine("========= KIỂM THỬ 9 MỐC CÂY KỸ NĂNG ENDLESS MODE (0% -> 100%) =========");
            sb.AppendLine($"Phong cách đội: [{preset}] | Số Run mỗi mốc: {runsPerTier} | Trần kiểm thử: Tầng {maxFloorCap}");
            sb.AppendLine("-------------------------------------------------------------------------");

            float totalMs = 0f;
            EndlessBenchmarkResult lastResult = null;
            for (int i = 0; i < tiers.Length; i++)
            {
                var res = RunEndlessDepthBenchmark(runsPerTier, baseSeed, tiers[i], preset, maxFloorCap);
                totalMs += res.ElapsedMilliseconds;
                lastResult = res;
                sb.AppendLine($"• Mốc {tiers[i],3}% (Mục tiêu T{targets[i],2}): TB Tầng {res.AverageFloorReached,4:F1} | Cao nhất T{res.MaxFloorReached,2} | Vượt sạch TB T{res.AverageFloorCleared,4:F1} | Vào Endless: {res.EndlessEntryRate,3:F0}%");
            }
            sb.AppendLine("-------------------------------------------------------------------------");
            sb.AppendLine($"Tổng thời gian chạy 9 mốc ({runsPerTier * tiers.Length} Run): {totalMs:F1} ms");
            sb.AppendLine();

            if (lastResult != null)
            {
                sb.Append(lastResult.SummaryReport);
                lastResult.ElapsedMilliseconds = totalMs;
                lastResult.MetaProfileLabel = "9 Mốc Endless (0% -> 100%)";
                lastResult.SummaryReport = sb.ToString();
            }

            return lastResult;
        }

        public static string RunEndlessNineMilestoneCurve(
            int runsPerTier = 8,
            int baseSeed = CampaignGenerator.FixedCampaignSeed,
            UnitBehaviorPreset preset = UnitBehaviorPreset.Balanced,
            int maxFloorCap = 25)
        {
            var res = RunEndlessNineMilestoneBenchmark(runsPerTier, baseSeed, preset, maxFloorCap);
            return res != null ? res.SummaryReport : string.Empty;
        }

        private static string SelectNextEndlessNodeId(RunState run, CampaignNode currentNode)
        {
            if (currentNode == null || currentNode.NextNodeIds == null || currentNode.NextNodeIds.Count == 0)
            {
                return null;
            }
            if (currentNode.NextNodeIds.Count == 1)
            {
                return currentNode.NextNodeIds[0];
            }

            float avgHp = GetAverageAliveHpPct(run.PlayerRoster);
            int relicCount = run.CollectedRelics != null ? run.CollectedRelics.Count : 0;

            string bestId = currentNode.NextNodeIds[0];
            int bestPriority = int.MinValue;

            for (int i = 0; i < currentNode.NextNodeIds.Count; i++)
            {
                string candId = currentNode.NextNodeIds[i];
                var candNode = run.GetNode(candId);
                if (candNode == null) continue;

                int pri;
                if (avgHp < 0.72f)
                {
                    switch (candNode.NodeType)
                    {
                        case CampaignNodeType.Shop:        pri = run.Gold >= 50 ? 100 : 75; break;
                        case CampaignNodeType.Event:       pri = 85; break;
                        case CampaignNodeType.Combat:      pri = 45; break;
                        case CampaignNodeType.EliteCombat: pri = 20; break;
                        default:                           pri = 50; break;
                    }
                }
                else
                {
                    switch (candNode.NodeType)
                    {
                        case CampaignNodeType.Event:       pri = 92; break;
                        case CampaignNodeType.Shop:        pri = run.Gold >= 95 ? 86 : 55; break;
                        case CampaignNodeType.EliteCombat: pri = 80; break;
                        case CampaignNodeType.Combat:      pri = 60; break;
                        default:                           pri = 50; break;
                    }
                }

                if (pri > bestPriority)
                {
                    bestPriority = pri;
                    bestId = candId;
                }
            }

            return bestId;
        }

        private static float GetAverageAliveHpPct(List<UnitState> roster)
        {
            if (roster == null || roster.Count == 0) return 0f;
            float sum = 0f;
            int alive = 0;
            for (int i = 0; i < roster.Count; i++)
            {
                if (roster[i] != null && roster[i].IsAlive)
                {
                    sum += roster[i].HPPercentage;
                    alive++;
                }
            }
            return alive > 0 ? sum / alive : 0f;
        }

        private static RewardOption PickBestOption(RunState run, List<RewardOption> options)
        {
            if (options == null || options.Count == 0) return null;

            float avgHp = GetAverageAliveHpPct(run.PlayerRoster);
            if (avgHp < 0.65f)
            {
                for (int i = 0; i < options.Count; i++)
                {
                    if (options[i].RewardType == UpgradeRewardType.TeamHeal30Percent) return options[i];
                }
            }

            for (int i = 0; i < options.Count; i++)
            {
                if (options[i].RewardType == UpgradeRewardType.GrantRelic)
                {
                    return options[i];
                }
            }

            return options[0];
        }

        private static void ApplySimulatedReward(RunState run)
        {
            if (run == null || run.PendingRewards == null || run.PendingRewards.Count == 0) return;
            RewardOption picked = PickBestOption(run, run.PendingRewards);
            if (picked != null) CampaignGenerator.ApplyReward(run, picked);
            run.PendingRewards.Clear();
        }

        private static void SpawnSimulatorEnemyTeam(BattleState state, int seed)
        {
            var rng = new System.Random(seed);
            int Vary(int baseVal, int pct)
            {
                int delta = (baseVal * pct) / 100;
                return Math.Max(1, baseVal + rng.Next(-delta, delta + 1));
            }

            int VarySpeed(int baseSpeed)
            {
                return Math.Max(1, baseSpeed + rng.Next(-2, 3));
            }

            // Enemy Tank (Front[1])
            int tankHp = Vary(315, 10);
            var eTank = new UnitState("e_tank", "Enemy Tank", TeamSide.Enemy, UnitRole.Guardian,
                new FormationPosition(RowType.Front, 1), tankHp, Vary(32, 10), 22, VarySpeed(10));
            eTank.BaseThreat = 15f;
            eTank.Skills.Add(new SkillInstance("e_t_basic", "Mace Smash", SkillSlotType.BasicAttack, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.0f));
            eTank.Skills.Add(new SkillInstance("e_t_s1", "Iron Guard", SkillSlotType.Skill1, SkillControlMode.Auto, SkillTargetType.Self, SkillEffectType.Shield, 20, 2, 1.8f));
            eTank.Skills.Add(new SkillInstance("e_t_stun", "Shield Bash", SkillSlotType.Skill2, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Stun, 20, 3, 1.0f));

            // Enemy Assassin (Front[0]) - Cận chiến áp sát theo làn 3x3
            int assHp = Vary(166, 10);
            var eAssassin = new UnitState("e_assassin", "Enemy Assassin", TeamSide.Enemy, UnitRole.Vanguard,
                new FormationPosition(RowType.Front, 0), assHp, Vary(53, 10), 8, VarySpeed(18));
            eAssassin.BaseThreat = 45f;
            eAssassin.Skills.Add(new SkillInstance("e_a_basic", "Shadow Stab", SkillSlotType.BasicAttack, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.1f, false));
            eAssassin.Skills.Add(new SkillInstance("e_a_s1", "Vicious Ambush", SkillSlotType.Skill1, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.ExecuteDamage, 0, 2, 1.7f, false));

            // Enemy Sniper (Back[0])
            int snipHp = Vary(156, 10);
            var eSniper = new UnitState("e_sniper", "Enemy Sniper", TeamSide.Enemy, UnitRole.Ranger,
                new FormationPosition(RowType.Back, 0), snipHp, Vary(49, 10), 8, VarySpeed(16));
            eSniper.BaseThreat = 35f;
            eSniper.Skills.Add(new SkillInstance("e_s_basic", "Piercing Shot", SkillSlotType.BasicAttack, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.0f, true));

            // Enemy Mage (Mid[1])
            int mageHp = Vary(166, 10);
            var eMage = new UnitState("e_mage", "Enemy Mage", TeamSide.Enemy, UnitRole.Mage,
                new FormationPosition(RowType.Mid, 1), mageHp, Vary(47, 10), 10, VarySpeed(13));
            eMage.BaseThreat = 35f;
            eMage.Skills.Add(new SkillInstance("e_m_basic", "Dark Bolt", SkillSlotType.BasicAttack, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.0f, true));
            eMage.Skills.Add(new SkillInstance("e_m_s1", "Shockwave", SkillSlotType.Skill1, SkillControlMode.Auto, SkillTargetType.AllEnemies, SkillEffectType.Damage, 20, 2, 1.35f, true));

            // Enemy Support (Back[2])
            int supHp = Vary(162, 10);
            var eSupport = new UnitState("e_support", "Enemy Support", TeamSide.Enemy, UnitRole.Medic,
                new FormationPosition(RowType.Back, 2), supHp, Vary(39, 10), 10, VarySpeed(15));
            eSupport.BaseThreat = 35f;
            eSupport.Skills.Add(new SkillInstance("e_sup_basic", "Zap", SkillSlotType.BasicAttack, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 0.8f, true));
            eSupport.Skills.Add(new SkillInstance("e_sup_s1", "Dark Mend", SkillSlotType.Skill1, SkillControlMode.Auto, SkillTargetType.LowestHpAlly, SkillEffectType.Heal, 0, 1, 1.7f));

            var enemies = new List<UnitState> { eTank, eAssassin, eSniper, eMage, eSupport };

            // Gán ngẫu nhiên 1 Affix cho 1 unit địch trong mỗi trận
            var affixTypes = new[] { EnemyAffixType.Armored, EnemyAffixType.Berserker, EnemyAffixType.Regenerator };
            int targetIdx = rng.Next(enemies.Count);

            void ApplyAffix(UnitState u, EnemyAffixType affix)
            {
                u.Affix = affix;
                if (affix == EnemyAffixType.Armored)
                {
                    u.Defense += 8;
                    u.Shield = 40;
                    u.Name = "[Armored] " + u.Name;
                }
                else if (affix == EnemyAffixType.Berserker)
                {
                    u.Name = "[Berserker] " + u.Name;
                }
                else if (affix == EnemyAffixType.Regenerator)
                {
                    u.Name = "[Regenerator] " + u.Name;
                }
            }

            ApplyAffix(enemies[targetIdx], affixTypes[rng.Next(affixTypes.Length)]);

            for (int i = 0; i < enemies.Count; i++)
            {
                state.Units.Add(enemies[i]);
            }
        }
    }
}

