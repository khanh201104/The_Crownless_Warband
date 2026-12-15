using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Core.Meta;
using CrownlessWarband.Core.Roguelite;
using CrownlessWarband.Core.Save;

namespace CrownlessWarband.Core.AI
{
    /// <summary>
    /// Snapshot kết quả của từng Run bên trong một vòng lặp kiểm thử tiến trình vượt 4 Map đầu tiên.
    /// </summary>
    [Serializable]
    public class ProgressionRunSnapshot
    {
        public int RunNumber;
        public int RunSeed;
        public int MetaLevelsStart;
        public int MetaLevelsEnd;
        public int HighestFloorCleared;
        public int BossesDefeated;
        public bool ClearedFourMaps;
        public int ShardsBanked;
        public int GoldSpent;
        public int RelicsFromCombat;
        public int RelicsFromShop;
        public int StatShardsFromCombat;
        public int StatShardsFromShop;
        public int TeamAllStatsBought;
        public int HealsOrRevivesBought;
        public int SilverItemsCount;
        public int GoldItemsCount;
        public int DiamondItemsCount;
        public List<RelicType> CollectedRelics = new List<RelicType>();
        public string StopReason;
    }

    /// <summary>
    /// Kết quả 1 vòng lặp kiểm thử hoàn chỉnh (từ 0% Meta / 0 Shards cho tới khi vượt qua cả 4 Map đầu tiên).
    /// </summary>
    [Serializable]
    public class ProgressionTrialResult
    {
        public int TrialIndex;
        public int BaseSeed;
        public bool ClearedFourMaps;
        public int RunsRequired;
        public int FinalMetaLevels;
        public float FinalMetaPercent;
        public int TotalShardsEarned;
        public int TotalGoldSpent;
        public int WinningRunRelicsCount;
        public int WinningRunStatShardsCount;
        public int WinningRunTeamShardsCount;
        public List<RelicType> WinningRunRelics = new List<RelicType>();
        public int TotalRelicsPickedAllRuns;
        public int TotalStatShardsPickedAllRuns;
        public int TotalShopPurchasesAllRuns;
        public List<ProgressionRunSnapshot> RunHistory = new List<ProgressionRunSnapshot>();
    }

    /// <summary>
    /// Thống kê tổng hợp theo từng Di vật (Relic) qua toàn bộ các vòng lặp test.
    /// </summary>
    [Serializable]
    public class RelicAggregateStat
    {
        public RelicType Relic;
        public RewardTier Tier;
        public bool InTierPool;
        public int TimesPickedCombat;
        public int TimesBoughtShop;
        public int PresentInWinningRuns;
        public int TotalTriggers;
        public long TotalDamage;
        public long TotalHeal;
        public long TotalShield;
        public long TotalEnergy;

        public int TotalAcquisitions => TimesPickedCombat + TimesBoughtShop;
    }

    /// <summary>
    /// Thống kê tổng hợp theo từng Mảnh Chỉ Số (Stat Shard) qua toàn bộ các vòng lặp test.
    /// </summary>
    [Serializable]
    public class StatShardAggregateStat
    {
        public UpgradeRewardType RewardType;
        public int TimesPickedCombat;
        public int TimesBoughtShop;
        public int SilverCount;
        public int GoldCount;
        public int DiamondCount;

        public int TotalAcquisitions => TimesPickedCombat + TimesBoughtShop;
    }

    /// <summary>
    /// Báo cáo tổng hợp sau khi chạy 10 vòng lặp kiểm thử tiến trình vượt 4 Map đầu tiên.
    /// </summary>
    [Serializable]
    public class FourMapProgressionAuditResult
    {
        public int TrialCount;
        public int MaxRunsPerTrial;
        public int BaseSeed;
        public UnitBehaviorPreset TeamPreset;
        public float ElapsedMilliseconds;

        public int TrialsClearedCount;
        public float ClearRatePercent => TrialCount > 0 ? (float)TrialsClearedCount / TrialCount * 100f : 0f;
        public float AvgRunsToClear;
        public int MinRunsToClear;
        public int MaxRunsToClear;
        public float MedianRunsToClear;
        public float AvgFinalMetaLevels;
        public float AvgFinalMetaPercent;
        public float AvgWinningRunRelics;
        public float AvgWinningRunStatShards;
        public float AvgWinningRunTeamShards;

        public List<ProgressionTrialResult> Trials = new List<ProgressionTrialResult>();
        public List<RelicAggregateStat> RelicStats = new List<RelicAggregateStat>();
        public List<StatShardAggregateStat> StatShardStats = new List<StatShardAggregateStat>();
        public List<string> CompatibilityWarnings = new List<string>();

        public string SummaryReport;
        public string CsvReport;

        public override string ToString() => SummaryReport;
    }

    /// <summary>
    /// Hệ thống kiểm thử cân bằng tiến trình thực tế (Pure C#, không phụ thuộc UnityEngine):
    /// - Tự động quét động toàn bộ RelicType, UpgradeRewardType, RelicTierCatalog và MetaSkillCatalog để tương thích cao
    ///   khi thêm/bớt/sửa Relic, Mảnh Chỉ Số, Cây Kỹ Năng, giá Vàng Shop hoặc giá Shards.
    /// - Chạy 10 vòng lặp (Trials) độc lập từ tài khoản trắng (0% Meta, 0 Shards), tự nâng Skill Tree theo Hiệu quả/Shards
    ///   và mua vật phẩm Shop theo Hiệu quả/Vàng, kết thúc khi vượt qua cả 4 Map đầu tiên (4 Boss / 20 tầng).
    /// </summary>
    public static class FourMapProgressionAuditor
    {
        public const int DefaultTrialCount = 10;
        public const int TargetBossesForFourMaps = 4;
        public const int DefaultMaxRunsPerTrial = 50;

        public static FourMapProgressionAuditResult RunFourMapProgressionAudit(
            int trialCount = DefaultTrialCount,
            int baseSeed = CampaignGenerator.FixedCampaignSeed,
            int maxRunsPerTrial = DefaultMaxRunsPerTrial,
            UnitBehaviorPreset teamPreset = UnitBehaviorPreset.Balanced,
            List<UnitTemplateSaveEntry> savedFormation = null)
        {
            var sw = Stopwatch.StartNew();
            trialCount = Math.Max(1, trialCount);
            maxRunsPerTrial = Math.Max(1, maxRunsPerTrial);

            // 1. Quét động toàn bộ Relic từ Enum + kiểm tra sự hiện diện trong các Pool bậc
            var pooledRelics = BuildRegisteredRelicPoolSet();
            var relicMap = new Dictionary<RelicType, RelicAggregateStat>();
            Array relicValues = Enum.GetValues(typeof(RelicType));
            for (int i = 0; i < relicValues.Length; i++)
            {
                RelicType r = (RelicType)relicValues.GetValue(i);
                if (r == RelicType.None) continue;
                if (!relicMap.ContainsKey(r))
                {
                    relicMap[r] = new RelicAggregateStat
                    {
                        Relic = r,
                        Tier = RelicTierCatalog.GetTier(r),
                        InTierPool = pooledRelics.Contains(r)
                    };
                }
            }

            // 2. Quét động toàn bộ Mảnh Chỉ Số từ UpgradeRewardType Enum (bỏ qua GrantRelic/Heal/Revive)
            var shardMap = new Dictionary<UpgradeRewardType, StatShardAggregateStat>();
            Array rewardValues = Enum.GetValues(typeof(UpgradeRewardType));
            for (int i = 0; i < rewardValues.Length; i++)
            {
                UpgradeRewardType rt = (UpgradeRewardType)rewardValues.GetValue(i);
                if (!IsTrackedStatShard(rt)) continue;
                if (!shardMap.ContainsKey(rt))
                {
                    shardMap[rt] = new StatShardAggregateStat { RewardType = rt };
                }
            }

            // 3. Quét động toàn bộ Node Cây Kỹ Năng để theo dõi số lần nâng cấp
            var skillUpgradeCounts = new Dictionary<MetaSkillId, int>();
            IReadOnlyList<MetaSkillDefinition> allMetaSkills = MetaSkillCatalog.AllSkills;
            for (int i = 0; i < allMetaSkills.Count; i++)
            {
                MetaSkillDefinition def = allMetaSkills[i];
                if (def != null && !skillUpgradeCounts.ContainsKey(def.Id))
                {
                    skillUpgradeCounts[def.Id] = 0;
                }
            }

            var trials = new List<ProgressionTrialResult>(trialCount);

            for (int t = 0; t < trialCount; t++)
            {
                int trialBaseSeed = baseSeed + (t * 10007) + 17;
                ProgressionTrialResult trialResult = RunSingleTrial(
                    t + 1,
                    trialBaseSeed,
                    maxRunsPerTrial,
                    teamPreset,
                    savedFormation,
                    relicMap,
                    shardMap,
                    skillUpgradeCounts);
                trials.Add(trialResult);
            }

            sw.Stop();

            return AggregateAuditResult(
                trialCount,
                maxRunsPerTrial,
                baseSeed,
                teamPreset,
                (float)sw.Elapsed.TotalMilliseconds,
                trials,
                relicMap,
                shardMap,
                skillUpgradeCounts);
        }

        private static HashSet<RelicType> BuildRegisteredRelicPoolSet()
        {
            var set = new HashSet<RelicType>();
            RewardTier[] tiers = { RewardTier.Silver, RewardTier.Gold, RewardTier.Diamond };
            for (int t = 0; t < tiers.Length; t++)
            {
                RelicType[] pool = RelicTierCatalog.GetPoolForTier(tiers[t]);
                if (pool == null) continue;
                for (int i = 0; i < pool.Length; i++)
                {
                    if (pool[i] != RelicType.None)
                    {
                        set.Add(pool[i]);
                    }
                }
            }
            return set;
        }

        private static bool IsTrackedStatShard(UpgradeRewardType rewardType)
        {
            return rewardType != UpgradeRewardType.GrantRelic &&
                   rewardType != UpgradeRewardType.TeamHeal30Percent &&
                   rewardType != UpgradeRewardType.ReviveFallenHero;
        }

        private static ProgressionTrialResult RunSingleTrial(
            int trialIndex,
            int trialBaseSeed,
            int maxRunsPerTrial,
            UnitBehaviorPreset teamPreset,
            List<UnitTemplateSaveEntry> savedFormation,
            Dictionary<RelicType, RelicAggregateStat> relicMap,
            Dictionary<UpgradeRewardType, StatShardAggregateStat> shardMap,
            Dictionary<MetaSkillId, int> skillUpgradeCounts)
        {
            var meta = new MetaProgressionState();
            var runHistory = new List<ProgressionRunSnapshot>();

            bool clearedFourMaps = false;
            int runsRequired = maxRunsPerTrial;
            int totalGoldSpent = 0;
            int totalRelicsAllRuns = 0;
            int totalStatShardsAllRuns = 0;
            int totalShopPurchasesAllRuns = 0;
            ProgressionRunSnapshot winningRun = null;

            for (int runIdx = 1; runIdx <= maxRunsPerTrial; runIdx++)
            {
                int runSeed = trialBaseSeed + ((runIdx - 1) * 997);
                int metaLvStart = meta.GetTotalUpgradedLevels();

                ProgressionRunSnapshot snap = SimulateSingleRunTowardFourMaps(
                    runIdx,
                    runSeed,
                    meta,
                    teamPreset,
                    savedFormation,
                    relicMap,
                    shardMap);

                int metaLvEnd = metaLvStart;
                if (!snap.ClearedFourMaps)
                {
                    SpendShardsValuePerShard(meta, skillUpgradeCounts);
                    metaLvEnd = meta.GetTotalUpgradedLevels();
                }
                else
                {
                    metaLvEnd = meta.GetTotalUpgradedLevels();
                }

                snap.MetaLevelsStart = metaLvStart;
                snap.MetaLevelsEnd = metaLvEnd;
                runHistory.Add(snap);

                totalGoldSpent += snap.GoldSpent;
                totalRelicsAllRuns += snap.RelicsFromCombat + snap.RelicsFromShop;
                totalStatShardsAllRuns += snap.StatShardsFromCombat + snap.StatShardsFromShop + snap.TeamAllStatsBought;
                totalShopPurchasesAllRuns += snap.RelicsFromShop + snap.StatShardsFromShop + snap.TeamAllStatsBought + snap.HealsOrRevivesBought;

                if (snap.ClearedFourMaps)
                {
                    clearedFourMaps = true;
                    runsRequired = runIdx;
                    winningRun = snap;

                    for (int r = 0; r < snap.CollectedRelics.Count; r++)
                    {
                        RelicAggregateStat agg = GetOrCreateRelicStat(relicMap, snap.CollectedRelics[r]);
                        if (agg != null) agg.PresentInWinningRuns++;
                    }
                    break;
                }
            }

            int finalMetaLevels = meta.GetTotalUpgradedLevels();
            int totalMaxLevels = Math.Max(1, MetaSkillCatalog.GetTotalMaxLevels());

            var trialResult = new ProgressionTrialResult
            {
                TrialIndex = trialIndex,
                BaseSeed = trialBaseSeed,
                ClearedFourMaps = clearedFourMaps,
                RunsRequired = runsRequired,
                FinalMetaLevels = finalMetaLevels,
                FinalMetaPercent = (float)finalMetaLevels / totalMaxLevels * 100f,
                TotalShardsEarned = meta.TotalShardsEarned,
                TotalGoldSpent = totalGoldSpent,
                WinningRunRelicsCount = winningRun != null ? winningRun.CollectedRelics.Count : 0,
                WinningRunStatShardsCount = winningRun != null ? (winningRun.StatShardsFromCombat + winningRun.StatShardsFromShop) : 0,
                WinningRunTeamShardsCount = winningRun != null ? winningRun.TeamAllStatsBought : 0,
                TotalRelicsPickedAllRuns = totalRelicsAllRuns,
                TotalStatShardsPickedAllRuns = totalStatShardsAllRuns,
                TotalShopPurchasesAllRuns = totalShopPurchasesAllRuns,
                RunHistory = runHistory
            };

            if (winningRun != null)
            {
                for (int i = 0; i < winningRun.CollectedRelics.Count; i++)
                {
                    trialResult.WinningRunRelics.Add(winningRun.CollectedRelics[i]);
                }
            }

            return trialResult;
        }

        private static ProgressionRunSnapshot SimulateSingleRunTowardFourMaps(
            int runNumber,
            int runSeed,
            MetaProgressionState meta,
            UnitBehaviorPreset teamPreset,
            List<UnitTemplateSaveEntry> savedFormation,
            Dictionary<RelicType, RelicAggregateStat> relicMap,
            Dictionary<UpgradeRewardType, StatShardAggregateStat> shardMap)
        {
            meta.TotalRunsStarted++;

            List<UnitState> roster = CampaignGenerator.CreateDefaultPlayerWarband();
            PrepareRosterForHeadless(roster, teamPreset);

            RunState run = CampaignGenerator.CreateNewRun(runSeed, roster, meta, savedFormation);
            PrepareRosterForHeadless(run.PlayerRoster, teamPreset);

            var snap = new ProgressionRunSnapshot
            {
                RunNumber = runNumber,
                RunSeed = runSeed,
                HighestFloorCleared = 0,
                StopReason = string.Empty
            };

            string currentId = "F0_L0";
            int safetySteps = 0;

            while (!string.IsNullOrEmpty(currentId) && safetySteps < 64)
            {
                safetySteps++;
                CampaignNode node = run.GetNode(currentId);
                if (node == null) break;

                run.CurrentNodeId = node.NodeId;
                run.CurrentFloor = node.FloorIndex;

                if (node.NodeType == CampaignNodeType.Shop)
                {
                    CampaignGenerator.ResolveNonCombatNode(run, node);
                    ProcessDynamicShopVisit(run, snap, relicMap, shardMap);
                    snap.HighestFloorCleared = Math.Max(snap.HighestFloorCleared, node.FloorIndex + 1);
                }
                else if (node.NodeType == CampaignNodeType.Event)
                {
                    CampaignGenerator.ResolveNonCombatNode(run, node);
                    PickAndRecordPostBattleReward(run, snap, relicMap, shardMap);
                    snap.HighestFloorCleared = Math.Max(snap.HighestFloorCleared, node.FloorIndex + 1);
                }
                else
                {
                    BattleState battle = CampaignGenerator.CreateBattleForNode(run, node);
                    TurnManager.StartPlanningPhase(battle);
                    while (!TurnManager.IsBattleOver(battle, out _) && battle.CurrentTurn < 30)
                    {
                        TurnManager.ExecuteAutoCombatPhase(battle);
                    }

                    AccumulateRelicCombatStats(battle, relicMap);

                    if (TurnManager.IsBattleOver(battle, out TeamSide? winner) && winner == TeamSide.Player)
                    {
                        bool wasCampaignFinalBoss = (node.NodeType == CampaignNodeType.Boss && node.FloorIndex == 4 && run.EndlessFloorDepth == 0);
                        CampaignGenerator.CompleteNodeVictory(run, node, battle, meta);
                        snap.HighestFloorCleared = Math.Max(snap.HighestFloorCleared, node.FloorIndex + 1);
                        snap.BossesDefeated = run.BossesDefeated;

                        if (run.BossesDefeated >= TargetBossesForFourMaps)
                        {
                            snap.ClearedFourMaps = true;
                            snap.StopReason = $"Vượt 4 Map (Tầng {node.FloorIndex + 1})";
                            break;
                        }

                        if (wasCampaignFinalBoss)
                        {
                            CampaignGenerator.AdvanceToNextEndlessFloor(run);
                            run.PendingRewards = CampaignGenerator.GeneratePostBattleRewards(
                                run.Seed,
                                run.CurrentFloor,
                                run.CollectedRelics,
                                CampaignNodeType.Boss);
                        }

                        PickAndRecordPostBattleReward(run, snap, relicMap, shardMap);
                    }
                    else
                    {
                        int mapNum = CampaignGenerator.ResolveMapPresetForRun(run, out _);
                        snap.StopReason = $"Gục tại Map {mapNum} - Tầng {node.FloorIndex + 1} ({node.Title})";
                        break;
                    }
                }

                currentId = SelectNextProgressionNodeId(run, node);
            }

            if (run.CollectedRelics != null)
            {
                for (int i = 0; i < run.CollectedRelics.Count; i++)
                {
                    snap.CollectedRelics.Add(run.CollectedRelics[i]);
                }
            }

            snap.BossesDefeated = run.BossesDefeated;
            snap.ShardsBanked = CampaignGenerator.BankRunShardsToMeta(run, meta, applyCampaignVictoryBonus: run.BossesDefeated >= 1);
            return snap;
        }

        private static void PrepareRosterForHeadless(List<UnitState> roster, UnitBehaviorPreset teamPreset)
        {
            if (roster == null) return;
            for (int i = 0; i < roster.Count; i++)
            {
                UnitState u = roster[i];
                if (u == null) continue;
                u.AIPolicy.BehaviorPreset = teamPreset;
                if (u.Skills == null) continue;
                for (int s = 0; s < u.Skills.Count; s++)
                {
                    if (u.Skills[s] != null && u.Skills[s].ControlMode == SkillControlMode.Manual)
                    {
                        u.Skills[s].ControlMode = SkillControlMode.Auto;
                    }
                }
            }
        }

        /// <summary>
        /// Mua sắm tại Shop hoàn toàn theo giá thực tế từ RelicTierCatalog (Value-per-Gold, không dùng ngưỡng số cứng).
        /// </summary>
        private static void ProcessDynamicShopVisit(
            RunState run,
            ProgressionRunSnapshot snap,
            Dictionary<RelicType, RelicAggregateStat> relicMap,
            Dictionary<UpgradeRewardType, StatShardAggregateStat> shardMap)
        {
            if (run == null) return;

            // 1. Kệ 2 (khẩn cấp): Hồi sinh tướng ngã xuống hoặc Hồi máu khi trung bình HP < 65%
            if (!run.ShopBoughtSupportShelf && run.PendingShopSupportOffers != null)
            {
                bool hasFallen = HasFallenHero(run);
                float avgHpRatio = GetAliveAverageHpRatio(run);

                for (int i = 0; i < run.PendingShopSupportOffers.Count; i++)
                {
                    RewardOption sup = run.PendingShopSupportOffers[i];
                    if (sup == null || run.Gold < sup.GoldCost) continue;

                    bool urgentRevive = hasFallen && sup.RewardType == UpgradeRewardType.ReviveFallenHero;
                    bool urgentHeal = !hasFallen && avgHpRatio < 0.65f && sup.RewardType == UpgradeRewardType.TeamHeal30Percent;
                    if ((urgentRevive || urgentHeal) && CampaignGenerator.CanPurchaseShopSupportOffer(run, sup))
                    {
                        int cost = sup.GoldCost;
                        if (CampaignGenerator.PurchaseShopSupportOffer(run, i))
                        {
                            snap.GoldSpent += cost;
                            snap.HealsOrRevivesBought++;
                            break;
                        }
                    }
                }
            }

            // 2. Kệ 1: Đánh giá theo Value-per-Gold (tự thích ứng nếu giá Vàng Shop thay đổi)
            if (!run.ShopBoughtMainShelf && run.PendingShopOffers != null && run.PendingShopOffers.Count > 0)
            {
                int bestIdx = FindBestValuePerGoldOfferIndex(run, run.PendingShopOffers, out float bestRawScore);

                // Tính ngưỡng Reroll động dựa trên giá Relic Bạc thực tế từ RelicTierCatalog
                int rerollCost = RelicTierCatalog.GetShopRerollGoldCost(run.ShopRerollCount);
                int silverRelicPrice = Math.Max(1, RelicTierCatalog.GetShopRelicGoldPrice(RewardTier.Silver));
                bool hasStrongOffer = bestIdx >= 0 && bestRawScore >= 115f;

                if (!hasStrongOffer && run.Gold >= rerollCost + silverRelicPrice)
                {
                    if (CampaignGenerator.TryRerollShopOffers(run, run.BossesDefeated))
                    {
                        snap.GoldSpent += rerollCost;
                        bestIdx = FindBestValuePerGoldOfferIndex(run, run.PendingShopOffers, out bestRawScore);
                    }
                }

                if (bestIdx >= 0 && bestIdx < run.PendingShopOffers.Count)
                {
                    RewardOption chosen = run.PendingShopOffers[bestIdx];
                    int cost = chosen.GoldCost;
                    if (CampaignGenerator.PurchaseShopMainOffer(run, bestIdx))
                    {
                        snap.GoldSpent += cost;
                        RecordAcquiredOption(chosen, fromShop: true, snap, relicMap, shardMap);
                    }
                }
            }

            // 3. Kệ 2 (nếu chưa mua): Mua Mảnh Cường Hóa Chiến Đoàn nếu đủ Vàng
            if (!run.ShopBoughtSupportShelf && run.PendingShopSupportOffers != null)
            {
                for (int i = 0; i < run.PendingShopSupportOffers.Count; i++)
                {
                    RewardOption sup = run.PendingShopSupportOffers[i];
                    if (sup == null || sup.RewardType != UpgradeRewardType.BoostTeamAllStats) continue;
                    if (run.Gold >= sup.GoldCost && CampaignGenerator.CanPurchaseShopSupportOffer(run, sup))
                    {
                        int cost = sup.GoldCost;
                        if (CampaignGenerator.PurchaseShopSupportOffer(run, i))
                        {
                            snap.GoldSpent += cost;
                            snap.TeamAllStatsBought++;
                            RecordAcquiredOption(sup, fromShop: true, snap, relicMap, shardMap);
                            break;
                        }
                    }
                }
            }

            run.PendingShopOffers?.Clear();
            run.PendingShopSupportOffers?.Clear();
        }

        private static void PickAndRecordPostBattleReward(
            RunState run,
            ProgressionRunSnapshot snap,
            Dictionary<RelicType, RelicAggregateStat> relicMap,
            Dictionary<UpgradeRewardType, StatShardAggregateStat> shardMap)
        {
            if (run == null || run.PendingRewards == null || run.PendingRewards.Count == 0) return;

            int bestIdx = -1;
            float bestScore = float.MinValue;
            for (int i = 0; i < run.PendingRewards.Count; i++)
            {
                RewardOption opt = run.PendingRewards[i];
                if (opt == null) continue;
                float score = EvaluateRewardOption(run, opt);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestIdx = i;
                }
            }

            if (bestIdx >= 0)
            {
                RewardOption chosen = run.PendingRewards[bestIdx];
                CampaignGenerator.ApplyReward(run, chosen);
                RecordAcquiredOption(chosen, fromShop: false, snap, relicMap, shardMap);
            }

            run.PendingRewards.Clear();
        }

        private static int FindBestValuePerGoldOfferIndex(RunState run, List<RewardOption> offers, out float bestRawScore)
        {
            bestRawScore = float.MinValue;
            int bestIdx = -1;
            float bestCombinedScore = float.MinValue;
            if (offers == null) return -1;

            int baselinePrice = Math.Max(1, RelicTierCatalog.GetShopRelicGoldPrice(RewardTier.Silver));

            for (int i = 0; i < offers.Count; i++)
            {
                RewardOption opt = offers[i];
                if (opt == null || opt.GoldCost > run.Gold) continue;

                float rawPower = EvaluateRewardOption(run, opt);
                if (rawPower <= 0f) continue;

                float costRatio = Math.Max(0.25f, (float)Math.Max(1, opt.GoldCost) / baselinePrice);
                // Kết hợp sức mạnh thực tế (65%) + hiệu quả theo giá Vàng (35%) để tự thích ứng khi đổi giá Shop
                float combined = (rawPower * 0.65f) + ((rawPower / costRatio) * 0.35f);

                if (combined > bestCombinedScore)
                {
                    bestCombinedScore = combined;
                    bestRawScore = rawPower;
                    bestIdx = i;
                }
            }

            return bestIdx;
        }

        /// <summary>
        /// Đánh giá phần thưởng tổng quát theo loại & bậc độ hiếm — không hardcode danh sách cụ thể của từng Mảnh Chỉ Số
        /// nên khi thêm/bớt UpgradeRewardType hay RelicType mới vẫn hoạt động trơn tru.
        /// </summary>
        private static float EvaluateRewardOption(RunState run, RewardOption opt)
        {
            if (opt == null) return -9999f;

            float tierBonus = opt.Tier == RewardTier.Diamond ? 75f : (opt.Tier == RewardTier.Gold ? 38f : 0f);

            if (opt.RewardType == UpgradeRewardType.GrantRelic && opt.GrantedRelic != RelicType.None)
            {
                if (run.HasRelic(opt.GrantedRelic)) return -500f;
                return 120f + tierBonus;
            }

            if (opt.RewardType == UpgradeRewardType.BoostTeamAllStats)
            {
                return 135f;
            }

            if (opt.RewardType == UpgradeRewardType.TeamHeal30Percent)
            {
                float avgHp = GetAliveAverageHpRatio(run);
                return avgHp < 0.60f ? 115f : 25f;
            }

            if (opt.RewardType == UpgradeRewardType.ReviveFallenHero)
            {
                return HasFallenHero(run) ? 160f : -500f;
            }

            // Mọi Mảnh Chỉ Số (cũ hoặc mới thêm vào enum UpgradeRewardType) đều được chấm động theo bậc
            return 75f + tierBonus;
        }

        private static RelicAggregateStat GetOrCreateRelicStat(Dictionary<RelicType, RelicAggregateStat> relicMap, RelicType relic)
        {
            if (relic == RelicType.None) return null;
            if (!relicMap.TryGetValue(relic, out RelicAggregateStat agg))
            {
                agg = new RelicAggregateStat
                {
                    Relic = relic,
                    Tier = RelicTierCatalog.GetTier(relic),
                    InTierPool = false
                };
                relicMap[relic] = agg;
            }
            return agg;
        }

        private static StatShardAggregateStat GetOrCreateShardStat(Dictionary<UpgradeRewardType, StatShardAggregateStat> shardMap, UpgradeRewardType rewardType)
        {
            if (!IsTrackedStatShard(rewardType)) return null;
            if (!shardMap.TryGetValue(rewardType, out StatShardAggregateStat agg))
            {
                agg = new StatShardAggregateStat { RewardType = rewardType };
                shardMap[rewardType] = agg;
            }
            return agg;
        }

        private static void RecordAcquiredOption(
            RewardOption opt,
            bool fromShop,
            ProgressionRunSnapshot snap,
            Dictionary<RelicType, RelicAggregateStat> relicMap,
            Dictionary<UpgradeRewardType, StatShardAggregateStat> shardMap)
        {
            if (opt == null) return;

            if (opt.Tier == RewardTier.Diamond) snap.DiamondItemsCount++;
            else if (opt.Tier == RewardTier.Gold) snap.GoldItemsCount++;
            else snap.SilverItemsCount++;

            if (opt.RewardType == UpgradeRewardType.GrantRelic && opt.GrantedRelic != RelicType.None)
            {
                if (fromShop) snap.RelicsFromShop++;
                else snap.RelicsFromCombat++;

                RelicAggregateStat agg = GetOrCreateRelicStat(relicMap, opt.GrantedRelic);
                if (agg != null)
                {
                    if (fromShop) agg.TimesBoughtShop++;
                    else agg.TimesPickedCombat++;
                }
                return;
            }

            if (IsTrackedStatShard(opt.RewardType))
            {
                if (opt.RewardType != UpgradeRewardType.BoostTeamAllStats)
                {
                    if (fromShop) snap.StatShardsFromShop++;
                    else snap.StatShardsFromCombat++;
                }

                StatShardAggregateStat sAgg = GetOrCreateShardStat(shardMap, opt.RewardType);
                if (sAgg != null)
                {
                    if (fromShop) sAgg.TimesBoughtShop++;
                    else sAgg.TimesPickedCombat++;

                    if (opt.Tier == RewardTier.Diamond) sAgg.DiamondCount++;
                    else if (opt.Tier == RewardTier.Gold) sAgg.GoldCount++;
                    else sAgg.SilverCount++;
                }
            }
        }

        private static void AccumulateRelicCombatStats(BattleState battle, Dictionary<RelicType, RelicAggregateStat> relicMap)
        {
            if (battle == null || battle.RelicStats == null) return;

            foreach (KeyValuePair<RelicType, RelicCombatStat> kv in battle.RelicStats)
            {
                if (kv.Value == null) continue;
                RelicAggregateStat agg = GetOrCreateRelicStat(relicMap, kv.Key);
                if (agg != null)
                {
                    agg.TotalTriggers += kv.Value.TriggerCount;
                    agg.TotalDamage += kv.Value.DamageContribution;
                    agg.TotalHeal += kv.Value.HealContribution;
                    agg.TotalShield += kv.Value.ShieldContribution;
                    agg.TotalEnergy += kv.Value.EnergyContribution;
                }
            }
        }

        /// <summary>
        /// Chiến lược nâng Cây Kỹ Năng Meta động theo Hiệu quả/Shards (Value-per-Shard):
        /// - Tự nhận nút gốc qua !PrerequisiteId.HasValue (không hardcode R0_WarbandOath).
        /// - Tự điều chỉnh giới hạn vòng lặp theo MetaSkillCatalog.GetTotalMaxLevels().
        /// - Tự thích ứng hoàn toàn khi bạn thay đổi giá Shards, số cấp tối đa hoặc thêm/bớt nhánh mới.
        /// </summary>
        private static void SpendShardsValuePerShard(MetaProgressionState meta, Dictionary<MetaSkillId, int> skillUpgradeCounts)
        {
            if (meta == null) return;

            IReadOnlyList<MetaSkillDefinition> allSkills = MetaSkillCatalog.AllSkills;
            int maxIterations = Math.Max(64, MetaSkillCatalog.GetTotalMaxLevels() + 16);
            int safety = 0;

            while (safety < maxIterations)
            {
                safety++;
                MetaSkillId bestId = default;
                bool found = false;
                float bestScore = float.MinValue;

                for (int i = 0; i < allSkills.Count; i++)
                {
                    MetaSkillDefinition def = allSkills[i];
                    if (def == null) continue;
                    if (!MetaSkillCatalog.CanUpgrade(meta, def.Id, out int cost, out _)) continue;

                    int curLv = meta.GetLevel(def.Id);
                    bool isRootUnlock = !def.PrerequisiteId.HasValue && curLv == 0;
                    if (isRootUnlock)
                    {
                        bestId = def.Id;
                        found = true;
                        break;
                    }

                    // Hiệu quả/Shards: nút bậc cao có trọng số cao hơn, cân bằng độ đồng đều cấp độ giữa các nhánh
                    float tierValue = 1.0f + (def.Tier * 0.35f);
                    float parityBonus = Math.Max(0.45f, 1.0f - (curLv * 0.10f));
                    float score = (tierValue * parityBonus * 100f) / Math.Max(1f, cost);

                    if (!found || score > bestScore)
                    {
                        found = true;
                        bestScore = score;
                        bestId = def.Id;
                    }
                }

                if (!found) break;
                if (!MetaSkillCatalog.TryUpgrade(meta, bestId, out _)) break;

                if (skillUpgradeCounts != null)
                {
                    skillUpgradeCounts[bestId] = skillUpgradeCounts.TryGetValue(bestId, out int cnt) ? cnt + 1 : 1;
                }
            }
        }

        private static string SelectNextProgressionNodeId(RunState run, CampaignNode currentNode)
        {
            if (run == null || currentNode == null || currentNode.NextNodeIds == null || currentNode.NextNodeIds.Count == 0)
            {
                return null;
            }
            if (currentNode.NextNodeIds.Count == 1)
            {
                return currentNode.NextNodeIds[0];
            }

            float avgHp = GetAliveAverageHpRatio(run);
            bool hasFallen = HasFallenHero(run);
            int shopWorthGold = Math.Min(
                RelicTierCatalog.GetShopRelicGoldPrice(RewardTier.Silver),
                RelicTierCatalog.GetShopStatShardGoldPrice(RewardTier.Silver));

            string bestId = currentNode.NextNodeIds[0];
            int bestScore = int.MinValue;

            for (int i = 0; i < currentNode.NextNodeIds.Count; i++)
            {
                string candId = currentNode.NextNodeIds[i];
                CampaignNode cand = run.GetNode(candId);
                if (cand == null) continue;

                int score = 0;
                switch (cand.NodeType)
                {
                    case CampaignNodeType.Shop:
                        score = (run.Gold >= shopWorthGold || hasFallen || avgHp < 0.70f) ? 105 : 65;
                        break;
                    case CampaignNodeType.Event:
                        score = 80;
                        break;
                    case CampaignNodeType.EliteCombat:
                        score = (!hasFallen && avgHp >= 0.72f) ? 95 : 40;
                        break;
                    case CampaignNodeType.Combat:
                        score = 72;
                        break;
                    case CampaignNodeType.Boss:
                        score = 120;
                        break;
                    default:
                        score = 50;
                        break;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestId = candId;
                }
            }

            return bestId;
        }

        private static bool HasFallenHero(RunState run)
        {
            if (run == null || run.PlayerRoster == null) return false;
            for (int i = 0; i < run.PlayerRoster.Count; i++)
            {
                if (run.PlayerRoster[i] != null && !run.PlayerRoster[i].IsAlive) return true;
            }
            return false;
        }

        private static float GetAliveAverageHpRatio(RunState run)
        {
            if (run == null || run.PlayerRoster == null || run.PlayerRoster.Count == 0) return 1f;
            float sum = 0f;
            int alive = 0;
            for (int i = 0; i < run.PlayerRoster.Count; i++)
            {
                UnitState u = run.PlayerRoster[i];
                if (u != null && u.IsAlive && u.MaxHP > 0)
                {
                    sum += (float)u.CurrentHP / u.MaxHP;
                    alive++;
                }
            }
            return alive > 0 ? sum / alive : 0f;
        }

        private static FourMapProgressionAuditResult AggregateAuditResult(
            int trialCount,
            int maxRunsPerTrial,
            int baseSeed,
            UnitBehaviorPreset teamPreset,
            float elapsedMs,
            List<ProgressionTrialResult> trials,
            Dictionary<RelicType, RelicAggregateStat> relicMap,
            Dictionary<UpgradeRewardType, StatShardAggregateStat> shardMap,
            Dictionary<MetaSkillId, int> skillUpgradeCounts)
        {
            int clearedCount = 0;
            int minRuns = int.MaxValue;
            int maxRuns = 0;
            int sumRunsCleared = 0;
            float sumMetaLv = 0f;
            float sumMetaPct = 0f;
            int sumWinRelics = 0;
            int sumWinStatShards = 0;
            int sumWinTeamShards = 0;

            var clearedRunCounts = new List<int>(trialCount);

            for (int i = 0; i < trials.Count; i++)
            {
                ProgressionTrialResult tr = trials[i];
                sumMetaLv += tr.FinalMetaLevels;
                sumMetaPct += tr.FinalMetaPercent;

                if (tr.ClearedFourMaps)
                {
                    clearedCount++;
                    sumRunsCleared += tr.RunsRequired;
                    if (tr.RunsRequired < minRuns) minRuns = tr.RunsRequired;
                    if (tr.RunsRequired > maxRuns) maxRuns = tr.RunsRequired;
                    clearedRunCounts.Add(tr.RunsRequired);

                    sumWinRelics += tr.WinningRunRelicsCount;
                    sumWinStatShards += tr.WinningRunStatShardsCount;
                    sumWinTeamShards += tr.WinningRunTeamShardsCount;
                }
            }

            if (clearedCount == 0)
            {
                minRuns = 0;
                maxRuns = 0;
            }

            clearedRunCounts.Sort();
            float medianRuns = 0f;
            if (clearedRunCounts.Count > 0)
            {
                int mid = clearedRunCounts.Count / 2;
                medianRuns = (clearedRunCounts.Count % 2 == 1)
                    ? clearedRunCounts[mid]
                    : (clearedRunCounts[mid - 1] + clearedRunCounts[mid]) * 0.5f;
            }

            var relicList = new List<RelicAggregateStat>(relicMap.Values);
            relicList.Sort((a, b) =>
            {
                int cmp = b.PresentInWinningRuns.CompareTo(a.PresentInWinningRuns);
                if (cmp != 0) return cmp;
                cmp = b.TotalAcquisitions.CompareTo(a.TotalAcquisitions);
                if (cmp != 0) return cmp;
                return ((int)a.Relic).CompareTo((int)b.Relic);
            });

            var shardList = new List<StatShardAggregateStat>(shardMap.Values);
            shardList.Sort((a, b) => b.TotalAcquisitions.CompareTo(a.TotalAcquisitions));

            var warnings = BuildCompatibilityWarnings(relicList, shardList, skillUpgradeCounts);

            var result = new FourMapProgressionAuditResult
            {
                TrialCount = trialCount,
                MaxRunsPerTrial = maxRunsPerTrial,
                BaseSeed = baseSeed,
                TeamPreset = teamPreset,
                ElapsedMilliseconds = elapsedMs,
                TrialsClearedCount = clearedCount,
                AvgRunsToClear = clearedCount > 0 ? (float)sumRunsCleared / clearedCount : 0f,
                MinRunsToClear = minRuns,
                MaxRunsToClear = maxRuns,
                MedianRunsToClear = medianRuns,
                AvgFinalMetaLevels = trials.Count > 0 ? sumMetaLv / trials.Count : 0f,
                AvgFinalMetaPercent = trials.Count > 0 ? sumMetaPct / trials.Count : 0f,
                AvgWinningRunRelics = clearedCount > 0 ? (float)sumWinRelics / clearedCount : 0f,
                AvgWinningRunStatShards = clearedCount > 0 ? (float)sumWinStatShards / clearedCount : 0f,
                AvgWinningRunTeamShards = clearedCount > 0 ? (float)sumWinTeamShards / clearedCount : 0f,
                Trials = trials,
                RelicStats = relicList,
                StatShardStats = shardList,
                CompatibilityWarnings = warnings
            };

            result.SummaryReport = BuildTextReport(result);
            result.CsvReport = BuildCsvReport(result);
            return result;
        }

        private static List<string> BuildCompatibilityWarnings(
            List<RelicAggregateStat> relicList,
            List<StatShardAggregateStat> shardList,
            Dictionary<MetaSkillId, int> skillUpgradeCounts)
        {
            var warnings = new List<string>();

            for (int i = 0; i < relicList.Count; i++)
            {
                RelicAggregateStat rs = relicList[i];
                if (!rs.InTierPool)
                {
                    warnings.Add($"[MISSING-POOL] Relic '{rs.Relic}' có trong enum nhưng chưa nằm trong RelicTierCatalog Pool.");
                }
                else if (rs.TotalAcquisitions == 0)
                {
                    warnings.Add($"[UNUSED] Relic '{rs.Relic}' ({rs.Tier}) không được nhặt/mua lần nào qua toàn bộ vòng lặp.");
                }
                else if (rs.TotalTriggers == 0)
                {
                    warnings.Add($"[NO-TRIGGER] Relic '{rs.Relic}' ({rs.Tier}) đã sở hữu {rs.TotalAcquisitions} lần nhưng 0 lần ghi nhận Trigger trong chiến đấu.");
                }
            }

            for (int i = 0; i < shardList.Count; i++)
            {
                StatShardAggregateStat ss = shardList[i];
                if (ss.TotalAcquisitions == 0)
                {
                    warnings.Add($"[UNUSED] Mảnh Chỉ Số '{ss.RewardType}' không được nhặt/mua lần nào qua toàn bộ vòng lặp.");
                }
            }

            IReadOnlyList<MetaSkillDefinition> allSkills = MetaSkillCatalog.AllSkills;
            for (int i = 0; i < allSkills.Count; i++)
            {
                MetaSkillDefinition def = allSkills[i];
                if (def == null) continue;
                int cnt = skillUpgradeCounts.TryGetValue(def.Id, out int c) ? c : 0;
                if (cnt == 0)
                {
                    warnings.Add($"[UNUSED] Skill Tree Node '{def.Code} ({def.Id})' chưa được nâng lần nào trong quá trình leo 4 Map.");
                }
            }

            return warnings;
        }

        private static string BuildTextReport(FourMapProgressionAuditResult r)
        {
            int totalMaxMetaLv = MetaSkillCatalog.GetTotalMaxLevels();
            int totalMaxTreeCost = MetaSkillCatalog.GetTotalMaxTreeCost();
            int silverPoolCount = RelicTierCatalog.GetPoolForTier(RewardTier.Silver)?.Length ?? 0;
            int goldPoolCount = RelicTierCatalog.GetPoolForTier(RewardTier.Gold)?.Length ?? 0;
            int diamondPoolCount = RelicTierCatalog.GetPoolForTier(RewardTier.Diamond)?.Length ?? 0;

            var sb = new StringBuilder(5120);
            sb.AppendLine("=========================================================================");
            sb.AppendLine("   KIỂM THỬ TIẾN TRÌNH VƯỢT 4 MAP ĐẦU (RELIC + MẢNH CHỈ SỐ + SKILL TREE)  ");
            sb.AppendLine("=========================================================================");
            sb.AppendLine($"Số vòng lặp (Trials): {r.TrialCount} | Trần an toàn: {r.MaxRunsPerTrial} Run/Trial | Preset: [{r.TeamPreset}]");
            sb.AppendLine($"Seed gốc: {r.BaseSeed} | Thời gian chạy: {r.ElapsedMilliseconds:F1} ms");
            sb.AppendLine();
            sb.AppendLine("[0] SNAPSHOT KINH TẾ & CATALOG HIỆN HÀNH (ĐỌC ĐỘNG TỪ GAME):");
            sb.AppendLine($"  • Di vật (Relic)  : {r.RelicStats.Count} loại (Pool: {silverPoolCount} Bạc / {goldPoolCount} Vàng / {diamondPoolCount} Kim Cương)");
            sb.AppendLine($"  • Mảnh Chỉ Số     : {r.StatShardStats.Count} loại (đơn tướng + toàn đội)");
            sb.AppendLine($"  • Giá Shop Relic  : Bạc {RelicTierCatalog.GetShopRelicGoldPrice(RewardTier.Silver)}G | Vàng {RelicTierCatalog.GetShopRelicGoldPrice(RewardTier.Gold)}G | KC {RelicTierCatalog.GetShopRelicGoldPrice(RewardTier.Diamond)}G");
            sb.AppendLine($"  • Giá Shop Mảnh   : Bạc {RelicTierCatalog.GetShopStatShardGoldPrice(RewardTier.Silver)}G | Vàng {RelicTierCatalog.GetShopStatShardGoldPrice(RewardTier.Gold)}G | KC {RelicTierCatalog.GetShopStatShardGoldPrice(RewardTier.Diamond)}G | Toàn đội {RelicTierCatalog.GetShopTeamAllStatsGoldPrice(0)}G+");
            sb.AppendLine($"  • Giá Hỗ trợ/Roll : Hồi máu {RelicTierCatalog.GetShopTeamHealGoldPrice()}G | Hồi sinh {RelicTierCatalog.GetShopReviveHeroGoldPrice()}G | Reroll {RelicTierCatalog.GetShopRerollGoldCost(0)}G+");
            sb.AppendLine($"  • Cây Kỹ Năng     : {MetaSkillCatalog.AllSkills.Count} Node | Tổng {totalMaxMetaLv} cấp | Tổng chi phí Max: {totalMaxTreeCost} Shards");
            sb.AppendLine();
            sb.AppendLine("[1] TỔNG KẾT SỐ RUN CẦN ĐỂ VƯỢT 4 MAP ĐẦU TIÊN (20 TẦNG / 4 BOSS):");
            sb.AppendLine($"  • Tỷ lệ vượt 4 Map thành công : {r.TrialsClearedCount}/{r.TrialCount} ({r.ClearRatePercent:F1}%)");
            if (r.TrialsClearedCount > 0)
            {
                sb.AppendLine($"  • Số Run TRUNG BÌNH cần thiết : {r.AvgRunsToClear:F2} Run (Trung vị: {r.MedianRunsToClear:F1})");
                sb.AppendLine($"  • Số Run ÍT NHẤT / NHIỀU NHẤT : {r.MinRunsToClear} Run  /  {r.MaxRunsToClear} Run");
                sb.AppendLine($"  • Cây Kỹ Năng lúc thắng (TB)  : Lv.{r.AvgFinalMetaLevels:F1}/{totalMaxMetaLv} ({r.AvgFinalMetaPercent:F1}%)");
                sb.AppendLine($"  • Trang bị Run thắng (TB)     : {r.AvgWinningRunRelics:F1} Relic | {r.AvgWinningRunStatShards:F1} Mảnh đơn | {r.AvgWinningRunTeamShards:F1} Mảnh Toàn Đội");
            }
            else
            {
                sb.AppendLine("  • [CẢNH BÁO CÂN BẰNG] Không có vòng lặp nào vượt được 4 Map trong giới hạn Run!");
            }

            sb.AppendLine();
            sb.AppendLine($"[2] CHI TIẾT {r.Trials.Count} VÒNG LẶP TEST:");
            for (int i = 0; i < r.Trials.Count; i++)
            {
                ProgressionTrialResult tr = r.Trials[i];
                string status = tr.ClearedFourMaps ? $"QUA 4 MAP ({tr.RunsRequired,2} Run)" : $"CHẠM TRẦN ({tr.RunsRequired,2} Run)";
                sb.AppendLine(
                    $"  • Trial #{tr.TrialIndex:00}: {status} | Meta Lv.{tr.FinalMetaLevels:00} ({tr.FinalMetaPercent:F0}%) | " +
                    $"Shards: {tr.TotalShardsEarned} | Gold tiêu: {tr.TotalGoldSpent} | " +
                    $"Run thắng: {tr.WinningRunRelicsCount} Relic, {tr.WinningRunStatShardsCount} Mảnh, {tr.WinningRunTeamShardsCount} Mảnh Đội");
            }

            sb.AppendLine();
            sb.AppendLine($"[3] THỐNG KÊ {r.RelicStats.Count} DI VẬT (RELIC) TRONG QUÁ TRÌNH TEST:");
            for (int i = 0; i < r.RelicStats.Count; i++)
            {
                RelicAggregateStat rs = r.RelicStats[i];
                string poolFlag = rs.InTierPool ? string.Empty : " [MISSING-POOL]";
                sb.AppendLine(
                    $"  • [{rs.Tier,-7}] {rs.Relic,-20}: Nhặt={rs.TimesPickedCombat,2} | Shop={rs.TimesBoughtShop,2} | " +
                    $"WinRun={rs.PresentInWinningRuns,2} | Trig={rs.TotalTriggers,5} | " +
                    $"DMG={rs.TotalDamage,6} HEAL={rs.TotalHeal,5} SHD={rs.TotalShield,5} EN={rs.TotalEnergy,4}{poolFlag}");
            }

            sb.AppendLine();
            sb.AppendLine($"[4] THỐNG KÊ {r.StatShardStats.Count} MẢNH CHỈ SỐ (STAT SHARDS & MẢNH TOÀN ĐỘI):");
            for (int i = 0; i < r.StatShardStats.Count; i++)
            {
                StatShardAggregateStat ss = r.StatShardStats[i];
                sb.AppendLine(
                    $"  • {ss.RewardType,-24}: Tổng={ss.TotalAcquisitions,3} (Combat={ss.TimesPickedCombat,3}, Shop={ss.TimesBoughtShop,2}) | " +
                    $"Bạc={ss.SilverCount,2} Vàng={ss.GoldCount,2} KC={ss.DiamondCount,2}");
            }

            sb.AppendLine();
            sb.AppendLine($"[5] CẢNH BÁO TƯƠNG THÍCH & CẤU HÌNH ({r.CompatibilityWarnings.Count}):");
            if (r.CompatibilityWarnings.Count == 0)
            {
                sb.AppendLine("  • [OK] Toàn bộ Relic, Mảnh Chỉ Số và Skill Tree đều hoạt động & được sử dụng hợp lệ.");
            }
            else
            {
                for (int i = 0; i < r.CompatibilityWarnings.Count; i++)
                {
                    sb.AppendLine($"  • {r.CompatibilityWarnings[i]}");
                }
            }

            sb.AppendLine("=========================================================================");
            return sb.ToString();
        }

        private static string BuildCsvReport(FourMapProgressionAuditResult r)
        {
            var sb = new StringBuilder(4096);
            sb.AppendLine("Section,IndexOrName,Tier,ClearedOrWinRuns,RunsRequired,MetaLevels,MetaPercent,ShardsOrCombat,GoldOrShop,RelicsOrTriggers,StatShardsOrDamage,TeamShardsOrHeal,ExtraShield,ExtraEnergy");

            for (int i = 0; i < r.Trials.Count; i++)
            {
                ProgressionTrialResult tr = r.Trials[i];
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "TRIAL,Trial_{0:00},-,{1},{2},{3},{4:F1},{5},{6},{7},{8},{9},0,0",
                    tr.TrialIndex,
                    tr.ClearedFourMaps ? 1 : 0,
                    tr.RunsRequired,
                    tr.FinalMetaLevels,
                    tr.FinalMetaPercent,
                    tr.TotalShardsEarned,
                    tr.TotalGoldSpent,
                    tr.WinningRunRelicsCount,
                    tr.WinningRunStatShardsCount,
                    tr.WinningRunTeamShardsCount));
            }

            for (int i = 0; i < r.RelicStats.Count; i++)
            {
                RelicAggregateStat rs = r.RelicStats[i];
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "RELIC,{0},{1},{2},0,0,0,{3},{4},{5},{6},{7},{8},{9}",
                    rs.Relic,
                    rs.Tier,
                    rs.PresentInWinningRuns,
                    rs.TimesPickedCombat,
                    rs.TimesBoughtShop,
                    rs.TotalTriggers,
                    rs.TotalDamage,
                    rs.TotalHeal,
                    rs.TotalShield,
                    rs.TotalEnergy));
            }

            for (int i = 0; i < r.StatShardStats.Count; i++)
            {
                StatShardAggregateStat ss = r.StatShardStats[i];
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "STAT_SHARD,{0},ALL,0,0,0,0,{1},{2},{3},{4},{5},0,0",
                    ss.RewardType,
                    ss.TimesPickedCombat,
                    ss.TimesBoughtShop,
                    ss.SilverCount,
                    ss.GoldCount,
                    ss.DiamondCount));
            }

            for (int i = 0; i < r.CompatibilityWarnings.Count; i++)
            {
                string safeMsg = r.CompatibilityWarnings[i].Replace(",", ";");
                sb.AppendLine($"WARNING,\"{safeMsg}\",-,0,0,0,0,0,0,0,0,0,0,0");
            }

            return sb.ToString();
        }
    }
}
