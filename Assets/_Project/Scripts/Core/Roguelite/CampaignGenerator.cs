using System;
using System.Collections.Generic;
using CrownlessWarband.Core.AI;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Core.Meta;
using CrownlessWarband.Core.Save;

namespace CrownlessWarband.Core.Roguelite
{
    /// <summary>
    /// Bộ sinh chiến dịch Fixed Seed Kiểu B + 9 Relic chống trùng + 10 gói đơn chỉ số + Shop %HP + Scale 3 lớp.
    /// Pure C# - Không phụ thuộc UnityEngine hay MonoBehaviour.
    /// </summary>
    public static class CampaignGenerator
    {
        public const int FixedCampaignSeed = 123456;
        public const int MainCampaignFloors = 5;
        public const int EndlessFloorsPerMap = 5;

        public static int GetRunVarietySeed(MetaProgressionState meta)
        {
            int runCount = meta != null ? meta.TotalRunsStarted : 0;
            return FixedCampaignSeed + (runCount * 997);
        }

        /// <summary>
        /// Chu kỳ 4 bản đồ thủ công: sector 0 -> Map 1; sector >= 1 -> 2, 3, 4, 2, 3, 4...
        /// </summary>
        public static int GetMapPresetIndex(int sectorIndex)
        {
            if (sectorIndex <= 0) return 1;
            return 2 + ((sectorIndex - 1) % 3);
        }

        public static bool IsSupportNode(CampaignNodeType nodeType)
        {
            return nodeType == CampaignNodeType.Shop ||
                   nodeType == CampaignNodeType.Event;
        }

        public static bool IsHighRiskRelic(RelicType relic)
        {
            return false; // Đã loại bỏ toàn bộ Di vật bị nguyền trong hệ thống 18 Relic 3 bậc
        }

        public static int ResolveMapPresetForRun(RunState run, out int displayFloor)
        {
            displayFloor = 1;
            if (run == null) return 1;

            int maxFloor = 0;
            if (run.Nodes != null)
            {
                for (int i = 0; i < run.Nodes.Count; i++)
                {
                    if (run.Nodes[i] != null && run.Nodes[i].FloorIndex > maxFloor)
                    {
                        maxFloor = run.Nodes[i].FloorIndex;
                    }
                }
            }

            CampaignNode currentNode = run.GetCurrentNode();
            displayFloor = (currentNode != null ? currentNode.FloorIndex : run.CurrentFloor) + 1;

            if (run.EndlessFloorDepth <= 0 || maxFloor <= 4)
            {
                return 1;
            }

            int activeEndlessFloor = -1;
            if (currentNode != null && currentNode.IsCompleted)
            {
                if (currentNode.NextNodeIds != null)
                {
                    for (int i = 0; i < currentNode.NextNodeIds.Count; i++)
                    {
                        CampaignNode nextNode = run.GetNode(currentNode.NextNodeIds[i]);
                        if (nextNode != null &&
                            nextNode.FloorIndex >= 5 &&
                            (activeEndlessFloor < 0 || nextNode.FloorIndex < activeEndlessFloor))
                        {
                            activeEndlessFloor = nextNode.FloorIndex;
                        }
                    }
                }

                if (activeEndlessFloor < 0 && currentNode.FloorIndex >= 5)
                {
                    activeEndlessFloor = currentNode.FloorIndex;
                }
            }
            else if (currentNode != null && !currentNode.IsCompleted && currentNode.FloorIndex >= 5)
            {
                activeEndlessFloor = currentNode.FloorIndex;
            }

            if (activeEndlessFloor < 0)
            {
                int highestCompleted = 4;
                if (run.Nodes != null)
                {
                    for (int i = 0; i < run.Nodes.Count; i++)
                    {
                        var n = run.Nodes[i];
                        if (n != null && n.IsCompleted && n.FloorIndex > highestCompleted)
                        {
                            highestCompleted = n.FloorIndex;
                        }
                    }
                }
                activeEndlessFloor = Math.Max(5, Math.Min(maxFloor, highestCompleted + 1));
            }

            int sectorIndex = 1 + ((activeEndlessFloor - 5) / EndlessFloorsPerMap);
            return GetMapPresetIndex(sectorIndex);
        }

        public static List<UnitTemplateSaveEntry> CreateDefaultFormationTemplates()
        {
            return UnitTemplateSaveEntry.CaptureFromRoster(CreateDefaultPlayerWarband());
        }

        public static RunState CreateNewRun(int seed, List<UnitState> initialRoster)
        {
            return CreateNewRun(seed, initialRoster, null, null);
        }

        public static RunState CreateNewRun(int seed, List<UnitState> initialRoster, MetaProgressionState meta)
        {
            return CreateNewRun(seed, initialRoster, meta, null);
        }

        /// <summary>
        /// Khởi tạo một RunState mới với bố cục 5 tầng cố định (Kiểu B), áp dụng chỉ số Meta và Formation/AIPolicy đã lưu.
        /// </summary>
        public static RunState CreateNewRun(
            int seed,
            List<UnitState> initialRoster,
            MetaProgressionState meta,
            List<UnitTemplateSaveEntry> savedFormation)
        {
            int effectiveSeed = seed > 0 ? seed : GetRunVarietySeed(meta);
            var rng = new System.Random(effectiveSeed);

            var run = new RunState
            {
                SchemaVersion = RunState.CurrentSchemaVersion,
                Seed = effectiveSeed,
                CurrentFloor = 0,
                CorruptionLevel = 0,
                BattlesWon = 0,
                BossesDefeated = 0,
                IsRunCompleted = false,
                IsRunFailed = false,
                CurrentNodeId = "F0_L0",
                ShardsEarnedThisRun = 0,
                ShardsBankedForRun = false,
                Gold = 0,
                LastGoldEarned = 0,
                RewardRerollCount = 0,
                PendingRewardSourceNodeType = CampaignNodeType.Combat,
                ShopRerollCount = 0,
                ShopBoughtMainShelf = false,
                ShopBoughtSupportShelf = false,
                ShopTeamStatShardBuyCount = 0,
                MageBonusStartingEnergy = 0,
                MetaSnapshot = meta != null ? meta.Clone() : new MetaProgressionState()
            };

            // Copy đội hình người chơi vào RunState
            if (initialRoster != null)
            {
                for (int i = 0; i < initialRoster.Count; i++)
                {
                    run.PlayerRoster.Add(initialRoster[i]);
                }
            }

            if (savedFormation != null && savedFormation.Count > 0)
            {
                UnitTemplateSaveEntry.ApplyToRoster(savedFormation, run.PlayerRoster);
            }

            // Áp dụng các nâng cấp Meta Cây Kỹ Năng 5 Class lên đội hình đầu Run
            if (meta != null)
            {
                MetaSkillCatalog.ApplyMetaStatBonusesToRoster(run.PlayerRoster, meta);
                meta.TotalRunsStarted++;
            }

            // Bố cục Campaign 5 tầng cố định theo Kiểu B (Map 1: 1-2-2-2-1 = 8 nodes; 1 Rương F1_L0 sau trận đầu & 1 Shop F3_L0 trước Boss)
            // Floor 0: 1 node Combat (RuinedCity)
            var f0_l0 = new CampaignNode(0, 0, "F0_L0", CampaignNodeType.Combat, "Frontier Skirmish", 10);
            f0_l0.Biome = BiomeType.RuinedCity;
            f0_l0.Mission = MissionType.Assault;
            f0_l0.NextNodeIds.Add("F1_L0");
            f0_l0.NextNodeIds.Add("F1_L1");
            run.Nodes.Add(f0_l0);

            // Floor 1 (Ngay sau trận đầu): 2 nodes (L0 Event/Rương Kho Báu, L1 Combat) - RuinedCity
            var f1_l0 = new CampaignNode(1, 0, "F1_L0", CampaignNodeType.Event, "Deserted Cache", 15);
            f1_l0.Biome = BiomeType.RuinedCity;
            f1_l0.Mission = MissionType.Assault;
            f1_l0.NextNodeIds.Add("F2_L0");
            f1_l0.NextNodeIds.Add("F2_L1");
            run.Nodes.Add(f1_l0);

            var f1_l1 = new CampaignNode(1, 1, "F1_L1", CampaignNodeType.Combat, "Outpost Ambush", 25);
            f1_l1.Biome = BiomeType.RuinedCity;
            f1_l1.Mission = MissionType.Assault;
            f1_l1.Modifier = WorldModifierType.None;
            f1_l1.NextNodeIds.Add("F2_L0");
            f1_l1.NextNodeIds.Add("F2_L1");
            run.Nodes.Add(f1_l1);

            // Floor 2: 2 nodes chiến đấu (L0 EliteCombat, L1 Combat — tránh tuyệt đối 2 hỗ trợ liên tiếp với F1/F3) - IndustrialZone
            var f2_l0 = new CampaignNode(2, 0, "F2_L0", CampaignNodeType.EliteCombat, "Heavy Guard Patrol", 50);
            f2_l0.Biome = BiomeType.IndustrialZone;
            f2_l0.Mission = MissionType.Assault;
            f2_l0.Modifier = WorldModifierType.None;
            f2_l0.NextNodeIds.Add("F3_L0");
            f2_l0.NextNodeIds.Add("F3_L1");
            run.Nodes.Add(f2_l0);

            var f2_l1 = new CampaignNode(2, 1, "F2_L1", CampaignNodeType.Combat, "Industrial Ambush", 35);
            f2_l1.Biome = BiomeType.IndustrialZone;
            f2_l1.Mission = MissionType.Assault;
            f2_l1.Modifier = WorldModifierType.None;
            f2_l1.NextNodeIds.Add("F3_L0");
            f2_l1.NextNodeIds.Add("F3_L1");
            run.Nodes.Add(f2_l1);

            // Floor 3 (Gần cuối, ngay trước Boss): 2 nodes (L0 Shop, L1 EliteCombat) - LabComplex
            var f3_l0 = new CampaignNode(3, 0, "F3_L0", CampaignNodeType.Shop, "Black Market Armory", 20);
            f3_l0.Biome = BiomeType.LabComplex;
            f3_l0.Mission = MissionType.Assault;
            f3_l0.NextNodeIds.Add("F4_L0");
            run.Nodes.Add(f3_l0);

            var f3_l1 = new CampaignNode(3, 1, "F3_L1", CampaignNodeType.EliteCombat, "Lab Elite Guard", 65);
            f3_l1.Biome = BiomeType.LabComplex;
            f3_l1.Mission = MissionType.Assault;
            f3_l1.Modifier = WorldModifierType.None;
            f3_l1.NextNodeIds.Add("F4_L0");
            run.Nodes.Add(f3_l1);

            // Floor 4: 1 Boss node ("The Warden") - Duy nhất màn Boss mang Boss Debuff
            var f4_l0 = new CampaignNode(4, 0, "F4_L0", CampaignNodeType.Boss, "The Warden's Stronghold", 100);
            f4_l0.Biome = BiomeType.LabComplex;
            f4_l0.Mission = MissionType.Assault;
            f4_l0.Modifier = GetRandomBossModifier(rng);
            run.Nodes.Add(f4_l0);

            return run;
        }

        private static WorldModifierType GetRandomBossModifier(System.Random rng)
        {
            var modifiers = new[]
            {
                WorldModifierType.AcidRain,
                WorldModifierType.BloodMoon,
                WorldModifierType.NoHealing
            };
            return modifiers[rng.Next(modifiers.Length)];
        }

        private static bool HasOwnedRelic(List<RelicType> ownedRelics, RelicType relic)
        {
            if (ownedRelics == null) return false;
            for (int i = 0; i < ownedRelics.Count; i++)
            {
                if (ownedRelics[i] == relic) return true;
            }
            return false;
        }

        private static RewardOption CreateRelicOption(RelicType relic, bool isShop)
        {
            RewardTier tier = RelicTierCatalog.GetTier(relic);
            int goldCost = isShop ? RelicTierCatalog.GetShopRelicGoldPrice(tier) : 0;
            switch (relic)
            {
                // BẠC (6)
                case RelicType.VampiricFang:
                    return new RewardOption("relic_vampiric", "Vampiric Fang", "Đòn cận chiến hồi máu bằng 15% sát thương gây ra.", UpgradeRewardType.GrantRelic, relic, 0, tier, goldCost);
                case RelicType.EmergencyProtocol:
                    return new RewardOption("relic_emergency", "Emergency Protocol", "Tăng +45% lượng hồi máu cho đồng đội dưới 45% HP.", UpgradeRewardType.GrantRelic, relic, 0, tier, goldCost);
                case RelicType.IronBulwark:
                    return new RewardOption("relic_bulwark", "Iron Bulwark", "Đầu trận, toàn bộ Hàng Trước nhận Giáp bằng 15% Max HP.", UpgradeRewardType.GrantRelic, relic, 0, tier, goldCost);
                case RelicType.ManaWellspring:
                    return new RewardOption("relic_wellspring", "Mana Wellspring", "Đầu trận cả đội +15 EN; đòn đánh cơ bản hồi thêm +5 EN.", UpgradeRewardType.GrantRelic, relic, 0, tier, goldCost);
                case RelicType.HuntersQuiver:
                    return new RewardOption("relic_quiver", "Hunter's Quiver", "Đòn tầm xa đơn mục tiêu gây thêm +15% sát thương lên Hàng Giữa/Sau.", UpgradeRewardType.GrantRelic, relic, 0, tier, goldCost);
                case RelicType.BattlefieldRhythm:
                    return new RewardOption("relic_rhythm", "Battlefield Rhythm", "Cuối mỗi lượt (từ Lượt 2), đồng đội thấp %HP nhất hồi 6% Max HP & +5 EN.", UpgradeRewardType.GrantRelic, relic, 0, tier, goldCost);

                // VÀNG (6)
                case RelicType.AegisThorns:
                    return new RewardOption("relic_thorns", "Aegis Thorns", "Khi có Giáp (hoặc được Arthur chắn đòn), phản 60% DEF + 15% Giáp hiện tại.", UpgradeRewardType.GrantRelic, relic, 0, tier, goldCost);
                case RelicType.ShatterFrost:
                    return new RewardOption("relic_shatter", "Shatter Frost", "Địch đang Choáng nhận +40% sát thương; gây Choáng hồi +10 EN.", UpgradeRewardType.GrantRelic, relic, 0, tier, goldCost);
                case RelicType.ChainRelay:
                    return new RewardOption("relic_chain", "Chain Relay", "Địch bị Đánh Dấu gục: truyền dấu, cả đội +15 EN & Celine +15% ATK hết trận.", UpgradeRewardType.GrantRelic, relic, 0, tier, goldCost);
                case RelicType.ArcaneOverload:
                    return new RewardOption("relic_arcane", "Arcane Overload", "Chiêu tốn >=20 EN tăng +25% sát thương/hồi máu & giảm 10% DEF địch 2 lượt.", UpgradeRewardType.GrantRelic, relic, 0, tier, goldCost);
                case RelicType.ExecutionerSeal:
                    return new RewardOption("relic_exec", "Executioner Seal", "Hạ 1 địch: cả đội +12 EN & người hạ +12% ATK cộng dồn hết trận.", UpgradeRewardType.GrantRelic, relic, 0, tier, goldCost);
                case RelicType.RadiantSanctuary:
                    return new RewardOption("relic_radiant", "Radiant Sanctuary", "Lượng hồi máu vượt Max HP chuyển 100% thành Giáp (tối đa 35% Max HP).", UpgradeRewardType.GrantRelic, relic, 0, tier, goldCost);

                // KIM CƯƠNG (6)
                case RelicType.AegisDetonation:
                    return new RewardOption("relic_detonation", "Aegis Detonation", "Khi Giáp bị đánh vỡ, phát nổ gây 80% Giáp vừa vỡ lên toàn bộ hàng đầu địch.", UpgradeRewardType.GrantRelic, relic, 0, tier, goldCost);
                case RelicType.FrostbiteNexus:
                    return new RewardOption("relic_nexus", "Frostbite Nexus", "Địch dính Choáng tự động bị Đánh Dấu; đánh mục tiêu vừa Choáng vừa Dấu gây +50% sát thương.", UpgradeRewardType.GrantRelic, relic, 0, tier, goldCost);
                case RelicType.ChronoEcho:
                    return new RewardOption("relic_chrono", "Chrono Echo", "Ultimate đầu tiên mỗi trận của mỗi tướng không tốn Hồi chiêu & hoàn 50% EN.", UpgradeRewardType.GrantRelic, relic, 0, tier, goldCost);
                case RelicType.PhoenixStandard:
                    return new RewardOption("relic_phoenix", "Phoenix Standard", "1 lần/trận: chặn đòn kết liễu đầu tiên, hồi 40% Max HP, +25% Giáp & +30 EN.", UpgradeRewardType.GrantRelic, relic, 0, tier, goldCost);
                case RelicType.CrownbreakersEdge:
                    return new RewardOption("relic_crownbreaker", "Crownbreaker's Edge", "Đánh địch >70% HP hoặc <35% HP xuyên 40% DEF và gây thêm +25% sát thương.", UpgradeRewardType.GrantRelic, relic, 0, tier, goldCost);
                case RelicType.WarbandAscendancy:
                    return new RewardOption("relic_ascendancy", "Warband Ascendancy", "Lượt 1 cả đội +4 SPD & chiêu đầu -10 EN; mỗi 3 chiêu cả đội +10% ATK & DEF hết trận.", UpgradeRewardType.GrantRelic, relic, 0, tier, goldCost);

                default:
                    return null;
            }
        }

        public static int GetStatShardPercent(RewardTier tier, UpgradeRewardType rewardType)
        {
            switch (rewardType)
            {
                case UpgradeRewardType.BoostVanguardAttack:
                case UpgradeRewardType.BoostMageAttack:
                case UpgradeRewardType.BoostRangerAttack:
                    return tier == RewardTier.Diamond ? 32 : (tier == RewardTier.Gold ? 20 : 12);

                case UpgradeRewardType.BoostGuardianMaxHp:
                case UpgradeRewardType.BoostVanguardMaxHp:
                case UpgradeRewardType.BoostMedicMaxHp:
                    return tier == RewardTier.Diamond ? 40 : (tier == RewardTier.Gold ? 25 : 15);

                case UpgradeRewardType.BoostMedicHealPower:
                    return tier == RewardTier.Diamond ? 32 : (tier == RewardTier.Gold ? 20 : 12);

                case UpgradeRewardType.BoostGuardianDefense:
                    return tier == RewardTier.Diamond ? 18 : (tier == RewardTier.Gold ? 11 : 6);

                case UpgradeRewardType.BoostRangerSpeed:
                    return tier == RewardTier.Diamond ? 22 : (tier == RewardTier.Gold ? 14 : 8);

                case UpgradeRewardType.BoostMageEnergy:
                    return tier == RewardTier.Diamond ? 40 : (tier == RewardTier.Gold ? 25 : 15);

                default:
                    return 0;
            }
        }

        private static List<RewardOption> CreateAllClassUpgradeOptions(RewardTier tier, bool isShop)
        {
            int goldCost = isShop ? RelicTierCatalog.GetShopStatShardGoldPrice(tier) : 0;
            string tierSuffix = tier == RewardTier.Diamond ? "dia" : (tier == RewardTier.Gold ? "gold" : "sil");
            int atkPct = GetStatShardPercent(tier, UpgradeRewardType.BoostMageAttack);
            int hpPct = GetStatShardPercent(tier, UpgradeRewardType.BoostGuardianMaxHp);
            int defFlat = GetStatShardPercent(tier, UpgradeRewardType.BoostGuardianDefense);
            int critPct = GetStatShardPercent(tier, UpgradeRewardType.BoostRangerSpeed);
            int enFlat = GetStatShardPercent(tier, UpgradeRewardType.BoostMageEnergy);
            int healPct = GetStatShardPercent(tier, UpgradeRewardType.BoostMedicHealPower);

            return new List<RewardOption>
            {
                new RewardOption($"upg_g_def_{tierSuffix}", $"Arthur +{defFlat} DEF", $"Arthur +{defFlat} DEF", UpgradeRewardType.BoostGuardianDefense, RelicType.None, 0, tier, goldCost),
                new RewardOption($"upg_g_hp_{tierSuffix}",  $"Arthur +{hpPct}% Max HP", $"Arthur +{hpPct}% Max HP", UpgradeRewardType.BoostGuardianMaxHp, RelicType.None, 0, tier, goldCost),
                new RewardOption($"upg_v_atk_{tierSuffix}", $"Roy +{atkPct}% ATK", $"Roy +{atkPct}% ATK", UpgradeRewardType.BoostVanguardAttack, RelicType.None, 0, tier, goldCost),
                new RewardOption($"upg_v_hp_{tierSuffix}",  $"Roy +{hpPct}% Max HP", $"Roy +{hpPct}% Max HP", UpgradeRewardType.BoostVanguardMaxHp, RelicType.None, 0, tier, goldCost),
                new RewardOption($"upg_m_atk_{tierSuffix}", $"Kalvin +{atkPct}% ATK", $"Kalvin +{atkPct}% ATK", UpgradeRewardType.BoostMageAttack, RelicType.None, 0, tier, goldCost),
                new RewardOption($"upg_m_en_{tierSuffix}",  $"Kalvin +{enFlat} EN đầu trận", $"Kalvin +{enFlat} EN đầu trận", UpgradeRewardType.BoostMageEnergy, RelicType.None, 0, tier, goldCost),
                new RewardOption($"upg_r_atk_{tierSuffix}", $"Celine +{atkPct}% ATK", $"Celine +{atkPct}% ATK", UpgradeRewardType.BoostRangerAttack, RelicType.None, 0, tier, goldCost),
                new RewardOption($"upg_r_spd_{tierSuffix}", $"Celine +{critPct}% Chí mạng", $"Celine +{critPct}% Chí mạng", UpgradeRewardType.BoostRangerSpeed, RelicType.None, 0, tier, goldCost),
                new RewardOption($"upg_h_atk_{tierSuffix}", $"Rumy +{healPct}% Hồi máu & Lá chắn", $"Rumy +{healPct}% Hồi máu & Lá chắn", UpgradeRewardType.BoostMedicHealPower, RelicType.None, 0, tier, goldCost),
                new RewardOption($"upg_h_hp_{tierSuffix}",  $"Rumy +{hpPct}% Max HP", $"Rumy +{hpPct}% Max HP", UpgradeRewardType.BoostMedicMaxHp, RelicType.None, 0, tier, goldCost)
            };
        }

        /// <summary>
        /// Tạo danh sách 3 phần thưởng sau trận đấu / Event theo đúng bậc (Bạc / Vàng / Kim Cương):
        /// - Quái Thường -> Bạc; Tinh Anh -> Vàng; Boss -> Kim Cương.
        /// - Ưu tiên 100% Relic chưa sở hữu của bậc tương ứng.
        /// - Chỉ khi số Relic chưa sở hữu của bậc đó <= 2 thì mới đưa Mảnh Chỉ Số cùng bậc vào các ô trống còn lại.
        /// </summary>
        public static List<RewardOption> GeneratePostBattleRewards(
            int seed,
            int floor,
            List<RelicType> ownedRelics,
            CampaignNodeType nodeType = CampaignNodeType.Combat,
            int rerollSalt = 0)
        {
            var rng = new System.Random(seed + (floor * 101) + ((int)nodeType * 31) + (rerollSalt * 977) + 17);
            var results = new List<RewardOption>();

            RewardTier tier = RelicTierCatalog.GetTierForNodeType(nodeType, floor);
            RelicType[] tierPool = RelicTierCatalog.GetPoolForTier(tier);

            var unownedRelics = new List<RelicType>(6);
            for (int i = 0; i < tierPool.Length; i++)
            {
                if (!HasOwnedRelic(ownedRelics, tierPool[i]))
                {
                    unownedRelics.Add(tierPool[i]);
                }
            }

            int relicCount = Math.Min(3, unownedRelics.Count);
            for (int i = 0; i < relicCount; i++)
            {
                int idx = rng.Next(unownedRelics.Count);
                var relicOpt = CreateRelicOption(unownedRelics[idx], isShop: false);
                if (relicOpt != null) results.Add(relicOpt);
                unownedRelics.RemoveAt(idx);
            }

            // Chỉ khi kho Relic bậc tương ứng gần hết (<= 2) thì mới đưa Mảnh Chỉ Số cùng bậc vào bảng chọn
            if (results.Count < 3)
            {
                var upgradePool = CreateAllClassUpgradeOptions(tier, isShop: false);
                while (results.Count < 3 && upgradePool.Count > 0)
                {
                    int idx = rng.Next(upgradePool.Count);
                    results.Add(upgradePool[idx]);
                    upgradePool.RemoveAt(idx);
                }
            }

            return results;
        }

        public static bool TryRerollPostBattleRewards(RunState run)
        {
            if (run == null || run.PendingRewards == null || run.PendingRewards.Count == 0) return false;

            int cost = RelicTierCatalog.GetRewardRerollGoldCost(run.RewardRerollCount);
            if (run.Gold < cost) return false;

            var prevIds = new HashSet<string>();
            for (int i = 0; i < run.PendingRewards.Count; i++)
            {
                if (run.PendingRewards[i] != null && !string.IsNullOrEmpty(run.PendingRewards[i].RewardId))
                {
                    prevIds.Add(run.PendingRewards[i].RewardId);
                }
            }

            run.Gold -= cost;
            run.RewardRerollCount++;

            List<RewardOption> rolled = null;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                var candidate = GeneratePostBattleRewards(
                    run.Seed,
                    run.CurrentFloor,
                    run.CollectedRelics,
                    run.PendingRewardSourceNodeType,
                    (run.RewardRerollCount * 7) + attempt);
                rolled = candidate;

                bool allSame = candidate.Count == prevIds.Count;
                if (allSame)
                {
                    for (int i = 0; i < candidate.Count; i++)
                    {
                        if (candidate[i] == null || !prevIds.Contains(candidate[i].RewardId))
                        {
                            allSame = false;
                            break;
                        }
                    }
                }
                if (!allSame) break;
            }

            run.PendingRewards = rolled ?? new List<RewardOption>();
            return true;
        }

        /// <summary>
        /// Tạo 3 vật phẩm cho Kệ 1 trong Shop dựa trên cấp độ Shop (số Boss The Warden đã hạ):
        /// có thể xuất hiện đồng thời Relic chưa sở hữu và Mảnh Chỉ Số theo đúng tỷ lệ Bạc / Vàng / Kim Cương.
        /// </summary>
        public static List<RewardOption> GenerateShopOffers(
            int seed,
            int floor,
            List<RelicType> ownedRelics,
            int bossesDefeated = 0,
            int rerollCount = 0)
        {
            var rng = new System.Random(seed + (floor * 131) + (rerollCount * 541) + 41);
            var offers = new List<RewardOption>(3);

            RelicTierCatalog.GetShopLevelAndOdds(bossesDefeated, out _, out _, out int goldPct, out int diamondPct);

            var pickedRelics = new HashSet<RelicType>();
            var pickedShardIds = new HashSet<string>();

            for (int slot = 0; slot < 3; slot++)
            {
                int roll = rng.Next(100);
                RewardTier rolledTier = roll < diamondPct
                    ? RewardTier.Diamond
                    : (roll < diamondPct + goldPct ? RewardTier.Gold : RewardTier.Silver);

                RewardOption picked = RollShopItemForTier(rolledTier, ownedRelics, pickedRelics, pickedShardIds, rng);
                if (picked == null)
                {
                    // Fallback về Silver nếu bậc vừa roll hết cả Relic lẫn Stat Shard (gần như chỉ xảy ra nếu cạn kiệt pool)
                    picked = RollShopItemForTier(RewardTier.Silver, ownedRelics, pickedRelics, pickedShardIds, rng);
                }

                if (picked != null)
                {
                    offers.Add(picked);
                }
            }

            return offers;
        }

        private static RewardOption RollShopItemForTier(
            RewardTier tier,
            List<RelicType> ownedRelics,
            HashSet<RelicType> pickedRelics,
            HashSet<string> pickedShardIds,
            System.Random rng)
        {
            RelicType[] pool = RelicTierCatalog.GetPoolForTier(tier);
            var availableRelics = new List<RelicType>(6);
            for (int i = 0; i < pool.Length; i++)
            {
                RelicType r = pool[i];
                if (!HasOwnedRelic(ownedRelics, r) && !pickedRelics.Contains(r))
                {
                    availableRelics.Add(r);
                }
            }

            var allShards = CreateAllClassUpgradeOptions(tier, isShop: true);
            var availableShards = new List<RewardOption>(10);
            for (int i = 0; i < allShards.Count; i++)
            {
                if (!pickedShardIds.Contains(allShards[i].RewardId))
                {
                    availableShards.Add(allShards[i]);
                }
            }

            bool pickRelic = availableRelics.Count > 0 && (availableShards.Count == 0 || rng.Next(100) < 55);
            if (pickRelic)
            {
                RelicType chosen = availableRelics[rng.Next(availableRelics.Count)];
                pickedRelics.Add(chosen);
                return CreateRelicOption(chosen, isShop: true);
            }

            if (availableShards.Count > 0)
            {
                RewardOption shard = availableShards[rng.Next(availableShards.Count)];
                pickedShardIds.Add(shard.RewardId);
                return shard;
            }

            return null;
        }

        public static List<RewardOption> GenerateShopSupportOffers(int teamStatShardBuyCount = 0)
        {
            int pct = RelicTierCatalog.ShopTeamAllStatsPercent;
            return new List<RewardOption>(3)
            {
                new RewardOption(
                    "shop_heal_team",
                    "Thuốc Hồi Phục Chiến Đoàn",
                    "Hồi +35% Max HP cho toàn đội còn sống.",
                    UpgradeRewardType.TeamHeal30Percent,
                    RelicType.None,
                    0,
                    RewardTier.Silver,
                    RelicTierCatalog.GetShopTeamHealGoldPrice()),
                new RewardOption(
                    "shop_revive_hero",
                    "Chén Hồi Sinh Phượng Hoàng",
                    "Hồi sinh 1 đồng minh đã gục với 50% Max HP.",
                    UpgradeRewardType.ReviveFallenHero,
                    RelicType.None,
                    0,
                    RewardTier.Gold,
                    RelicTierCatalog.GetShopReviveHeroGoldPrice()),
                new RewardOption(
                    "shop_team_all_stats",
                    "Mảnh Cường Hóa Chiến Đoàn",
                    $"Tăng +{pct}% ATK, DEF & Max HP cho toàn đội (Giá ×2 sau mỗi lần mua).",
                    UpgradeRewardType.BoostTeamAllStats,
                    RelicType.None,
                    0,
                    RewardTier.Diamond,
                    RelicTierCatalog.GetShopTeamAllStatsGoldPrice(teamStatShardBuyCount))
            };
        }

        public static void OpenShopVisit(RunState run, int floorIndex, int bossesDefeated)
        {
            if (run == null) return;
            run.ShopRerollCount = 0;
            run.ShopBoughtMainShelf = false;
            run.ShopBoughtSupportShelf = false;
            run.PendingShopOffers = GenerateShopOffers(run.Seed + 33, floorIndex, run.CollectedRelics, bossesDefeated, 0);
            run.PendingShopSupportOffers = GenerateShopSupportOffers(run.ShopTeamStatShardBuyCount);
            if (run.PendingRewards != null) run.PendingRewards.Clear();
        }

        public static bool CanPurchaseShopSupportOffer(RunState run, RewardOption offer)
        {
            if (run == null || offer == null || run.PlayerRoster == null) return false;
            if (offer.RewardType == UpgradeRewardType.TeamHeal30Percent)
            {
                for (int i = 0; i < run.PlayerRoster.Count; i++)
                {
                    var u = run.PlayerRoster[i];
                    if (u != null && u.IsAlive && u.CurrentHP < u.MaxHP) return true;
                }
                return false;
            }
            if (offer.RewardType == UpgradeRewardType.ReviveFallenHero)
            {
                for (int i = 0; i < run.PlayerRoster.Count; i++)
                {
                    var u = run.PlayerRoster[i];
                    if (u != null && !u.IsAlive) return true;
                }
                return false;
            }
            return true;
        }

        public static bool PurchaseShopMainOffer(RunState run, int offerIndex)
        {
            if (run == null || run.ShopBoughtMainShelf || run.PendingShopOffers == null) return false;
            if (offerIndex < 0 || offerIndex >= run.PendingShopOffers.Count) return false;

            var offer = run.PendingShopOffers[offerIndex];
            if (offer == null || run.Gold < offer.GoldCost) return false;

            run.Gold -= offer.GoldCost;
            ApplyReward(run, offer);
            run.ShopBoughtMainShelf = true;
            return true;
        }

        public static bool PurchaseShopSupportOffer(RunState run, int supportIndex)
        {
            if (run == null || run.ShopBoughtSupportShelf || run.PendingShopSupportOffers == null) return false;
            if (supportIndex < 0 || supportIndex >= run.PendingShopSupportOffers.Count) return false;

            var offer = run.PendingShopSupportOffers[supportIndex];
            if (offer == null || run.Gold < offer.GoldCost || !CanPurchaseShopSupportOffer(run, offer)) return false;

            run.Gold -= offer.GoldCost;
            ApplyReward(run, offer);
            if (offer.RewardType == UpgradeRewardType.BoostTeamAllStats)
            {
                run.ShopTeamStatShardBuyCount++;
            }
            run.ShopBoughtSupportShelf = true;
            return true;
        }

        public static bool TryRerollShopOffers(RunState run, int bossesDefeated)
        {
            if (run == null || run.ShopBoughtMainShelf) return false;

            int cost = RelicTierCatalog.GetShopRerollGoldCost(run.ShopRerollCount);
            if (run.Gold < cost) return false;

            run.Gold -= cost;
            run.ShopRerollCount++;
            run.PendingShopOffers = GenerateShopOffers(run.Seed + 33, run.CurrentFloor, run.CollectedRelics, bossesDefeated, run.ShopRerollCount);
            return true;
        }

        /// <summary>
        /// Mua một vật phẩm Shop bằng Vàng của Run hiện tại.
        /// </summary>
        public static bool PurchaseShopOffer(RunState run, RewardOption offer)
        {
            if (run == null || offer == null) return false;
            if (offer.GoldCost > 0 && run.Gold < offer.GoldCost) return false;

            if (offer.GoldCost > 0)
            {
                run.Gold -= offer.GoldCost;
            }

            ApplyReward(run, offer);
            if (run.PendingShopOffers != null)
            {
                int idx = run.PendingShopOffers.IndexOf(offer);
                if (idx >= 0) run.ShopBoughtMainShelf = true;
            }
            if (run.PendingShopSupportOffers != null)
            {
                int sIdx = run.PendingShopSupportOffers.IndexOf(offer);
                if (sIdx >= 0)
                {
                    if (offer.RewardType == UpgradeRewardType.BoostTeamAllStats)
                    {
                        run.ShopTeamStatShardBuyCount++;
                    }
                    run.ShopBoughtSupportShelf = true;
                }
            }
            return true;
        }

        /// <summary>
        /// Áp dụng phần thưởng đã chọn vào RunState (reset hoàn toàn khi bắt đầu Run mới).
        /// </summary>
        public static void ApplyReward(RunState run, RewardOption reward)
        {
            if (run == null || reward == null) return;

            switch (reward.RewardType)
            {
                case UpgradeRewardType.GrantRelic:
                    if (reward.GrantedRelic != RelicType.None && !run.HasRelic(reward.GrantedRelic))
                    {
                        run.CollectedRelics.Add(reward.GrantedRelic);
                    }
                    break;

                case UpgradeRewardType.TeamHeal30Percent:
                    double healRatio = string.Equals(reward.RewardId, "shop_heal_team", StringComparison.Ordinal) ? 0.35 : 0.30;
                    for (int i = 0; i < run.PlayerRoster.Count; i++)
                    {
                        var unit = run.PlayerRoster[i];
                        if (unit.IsAlive)
                        {
                            int heal = Math.Max(1, (int)Math.Round(unit.MaxHP * healRatio, MidpointRounding.AwayFromZero));
                            unit.CurrentHP = Math.Min(unit.MaxHP, unit.CurrentHP + heal);
                        }
                    }
                    break;

                case UpgradeRewardType.ReviveFallenHero:
                    for (int i = 0; i < run.PlayerRoster.Count; i++)
                    {
                        var unit = run.PlayerRoster[i];
                        if (unit != null && !unit.IsAlive)
                        {
                            unit.CurrentHP = Math.Max(1, (int)Math.Round(unit.MaxHP * 0.50, MidpointRounding.AwayFromZero));
                            unit.Shield = 0;
                            unit.CurrentEnergy = 0;
                            unit.IsStunned = false;
                            unit.IsMarked = false;
                            EnsureUniqueAlivePosition(run.PlayerRoster, unit);
                            break;
                        }
                    }
                    break;

                case UpgradeRewardType.BoostGuardianDefense:
                    AddRoleStat(run, UnitRole.Guardian, 0, GetStatShardPercent(reward.Tier, reward.RewardType), 0, 0);
                    break;

                case UpgradeRewardType.BoostGuardianMaxHp:
                    AddRoleStatPercent(run, UnitRole.Guardian, atkPct: 0, hpPct: GetStatShardPercent(reward.Tier, reward.RewardType));
                    break;

                case UpgradeRewardType.BoostVanguardAttack:
                    AddRoleStatPercent(run, UnitRole.Vanguard, atkPct: GetStatShardPercent(reward.Tier, reward.RewardType), hpPct: 0);
                    break;

                case UpgradeRewardType.BoostVanguardMaxHp:
                    AddRoleStatPercent(run, UnitRole.Vanguard, atkPct: 0, hpPct: GetStatShardPercent(reward.Tier, reward.RewardType));
                    break;

                case UpgradeRewardType.BoostMageAttack:
                    AddRoleStatPercent(run, UnitRole.Mage, atkPct: GetStatShardPercent(reward.Tier, reward.RewardType), hpPct: 0);
                    break;

                case UpgradeRewardType.BoostMageEnergy:
                    run.MageBonusStartingEnergy += GetStatShardPercent(reward.Tier, reward.RewardType);
                    break;

                case UpgradeRewardType.BoostRangerAttack:
                    AddRoleStatPercent(run, UnitRole.Ranger, atkPct: GetStatShardPercent(reward.Tier, reward.RewardType), hpPct: 0);
                    break;

                case UpgradeRewardType.BoostRangerSpeed:
                    AddRoleCritChance(run, UnitRole.Ranger, GetStatShardPercent(reward.Tier, reward.RewardType));
                    break;

                case UpgradeRewardType.BoostMedicHealPower:
                    AddRoleHealAndShieldPower(run, UnitRole.Medic, GetStatShardPercent(reward.Tier, reward.RewardType));
                    break;

                case UpgradeRewardType.BoostMedicMaxHp:
                    AddRoleStatPercent(run, UnitRole.Medic, atkPct: 0, hpPct: GetStatShardPercent(reward.Tier, reward.RewardType));
                    break;

                case UpgradeRewardType.BoostTeamAllStats:
                    AddTeamAllStatsPercent(run, RelicTierCatalog.ShopTeamAllStatsPercent);
                    break;
            }
        }

        /// <summary>
        /// Nếu tướng vừa hồi sinh (hoặc vào trận) có vị trí trùng với đồng đội còn sống khác trên lưới 3x3,
        /// tự động dời sang ô trống gần vị trí cũ nhất để tránh đứng đè lên nhau.
        /// </summary>
        public static void EnsureUniqueAlivePosition(List<UnitState> roster, UnitState targetUnit)
        {
            if (roster == null || targetUnit == null || !targetUnit.IsAlive) return;

            var occupied = new List<FormationPosition>(roster.Count);
            for (int i = 0; i < roster.Count; i++)
            {
                var other = roster[i];
                if (other == null || ReferenceEquals(other, targetUnit) || other.Team != targetUnit.Team || !other.IsAlive)
                {
                    continue;
                }
                occupied.Add(other.Position);
            }

            bool outOfBounds = targetUnit.Position.Column < 0 || targetUnit.Position.Column > 2;
            if (outOfBounds || UnitTemplateSaveEntry.ContainsPosition(occupied, targetUnit.Position))
            {
                targetUnit.Position = UnitTemplateSaveEntry.FindNearestFreePosition(occupied, targetUnit.Position);
            }
        }

        private static void AddRoleCritChance(RunState run, UnitRole role, int critDelta)
        {
            if (run == null || run.PlayerRoster == null || critDelta <= 0) return;
            for (int i = 0; i < run.PlayerRoster.Count; i++)
            {
                var unit = run.PlayerRoster[i];
                if (unit != null && unit.Role == role)
                {
                    unit.CritChance = Math.Min(100, unit.EffectiveCritChance + critDelta);
                }
            }
        }

        private static void AddRoleHealAndShieldPower(RunState run, UnitRole role, int pctDelta)
        {
            if (run == null || run.PlayerRoster == null || pctDelta <= 0) return;
            for (int i = 0; i < run.PlayerRoster.Count; i++)
            {
                var unit = run.PlayerRoster[i];
                if (unit != null && unit.Role == role)
                {
                    unit.HealAndShieldPowerPercent += pctDelta;
                }
            }
        }

        private static void AddTeamAllStatsPercent(RunState run, int pct)
        {
            if (run == null || run.PlayerRoster == null || pct <= 0) return;
            double ratio = pct / 100.0;
            for (int i = 0; i < run.PlayerRoster.Count; i++)
            {
                var unit = run.PlayerRoster[i];
                if (unit == null) continue;

                int atkDelta = Math.Max(1, (int)Math.Round(unit.Attack * ratio, MidpointRounding.AwayFromZero));
                int defDelta = Math.Max(2, (int)Math.Round(unit.Defense * ratio, MidpointRounding.AwayFromZero));
                int hpDelta = Math.Max(1, (int)Math.Round(unit.MaxHP * ratio, MidpointRounding.AwayFromZero));

                unit.Attack += atkDelta;
                unit.Defense += defDelta;
                unit.MaxHP += hpDelta;
                if (unit.IsAlive)
                {
                    unit.CurrentHP = Math.Min(unit.MaxHP, unit.CurrentHP + hpDelta);
                }
            }
        }

        private static void AddRoleStatPercent(RunState run, UnitRole role, int atkPct, int hpPct)
        {
            if (run == null || run.PlayerRoster == null) return;
            for (int i = 0; i < run.PlayerRoster.Count; i++)
            {
                var unit = run.PlayerRoster[i];
                if (unit != null && unit.Role == role)
                {
                    if (atkPct > 0)
                    {
                        int atkDelta = Math.Max(1, (int)Math.Round(unit.Attack * (atkPct / 100.0), MidpointRounding.AwayFromZero));
                        unit.Attack += atkDelta;
                    }
                    if (hpPct > 0)
                    {
                        int hpDelta = Math.Max(1, (int)Math.Round(unit.MaxHP * (hpPct / 100.0), MidpointRounding.AwayFromZero));
                        unit.MaxHP += hpDelta;
                        if (unit.IsAlive)
                        {
                            unit.CurrentHP = Math.Min(unit.MaxHP, unit.CurrentHP + hpDelta);
                        }
                    }
                }
            }
        }

        private static void AddRoleStat(RunState run, UnitRole role, int atkDelta, int defDelta, int hpDelta, int spdDelta)
        {
            if (run == null || run.PlayerRoster == null) return;
            for (int i = 0; i < run.PlayerRoster.Count; i++)
            {
                var unit = run.PlayerRoster[i];
                if (unit != null && unit.Role == role)
                {
                    unit.Attack += atkDelta;
                    unit.Defense += defDelta;
                    unit.Speed += spdDelta;
                    if (hpDelta > 0)
                    {
                        unit.MaxHP += hpDelta;
                        if (unit.IsAlive)
                        {
                            unit.CurrentHP = Math.Min(unit.MaxHP, unit.CurrentHP + hpDelta);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Khởi tạo một trận đấu (BattleState) cho một Node cụ thể, nạp đội hình người chơi và sinh kẻ địch theo cấp độ Node.
        /// </summary>
        public static BattleState CreateBattleForNode(RunState run, CampaignNode node)
        {
            if (run == null || node == null) return null;

            ComputeDifficultyScales(node.FloorIndex, run.CorruptionLevel, node.NodeType, false,
                out double _, out double _, out int _, out double floorHpOnly);

            var battle = new BattleState
            {
                RunSeed = run.Seed + (node.FloorIndex * 1000) + (node.LaneIndex * 10),
                CurrentTurn = 1,
                CurrentPhase = TurnPhase.Planning,
                PlayerSquadStrategy = SquadStrategyType.Balanced,
                EnemySquadStrategy = (node.NodeType == CampaignNodeType.Boss) ? SquadStrategyType.DirectAssault : SquadStrategyType.Balanced,
                ActiveModifier = (node.NodeType == CampaignNodeType.Boss) ? node.Modifier : WorldModifierType.None,
                ActiveBiome = node.Biome,
                FloorIndex = node.FloorIndex,
                FloorHpScale = (float)floorHpOnly,
                EndlessBossMutation = (node.NodeType == CampaignNodeType.Boss && run.EndlessFloorDepth >= EndlessFloorsPerMap)
                    ? (1 + (((run.EndlessFloorDepth / EndlessFloorsPerMap) - 1) % 3))
                    : 0,
                ActiveMeta = run.MetaSnapshot != null ? run.MetaSnapshot.Clone() : new MetaProgressionState()
            };

            // Kiểm tra xem có đồng minh nào còn sống không
            bool anyAlive = false;
            for (int i = 0; i < run.PlayerRoster.Count; i++)
            {
                if (run.PlayerRoster[i].IsAlive)
                {
                    anyAlive = true;
                    break;
                }
            }

            // Cơ chế an toàn (Safety fallback): Nếu toàn đội tử trận, hồi sinh Guardian với 50% HP
            if (!anyAlive && run.PlayerRoster.Count > 0)
            {
                var fallbackUnit = run.PlayerRoster[0];
                fallbackUnit.CurrentHP = Math.Max(1, (int)(fallbackUnit.MaxHP * 0.50f));
            }

            // Nạp các unit còn sống và reset các trạng thái tạm thời giữa các trận
            bool hasManaWellspring = run.HasRelic(RelicType.ManaWellspring);
            bool hasIronBulwark = run.HasRelic(RelicType.IronBulwark);
            int wellspringEnergy = hasManaWellspring ? 15 : 0;

            for (int i = 0; i < run.PlayerRoster.Count; i++)
            {
                var unit = run.PlayerRoster[i];
                if (!unit.IsAlive) continue;

                EnsureUniqueAlivePosition(battle.Units, unit);

                unit.Shield = 0;
                if (unit.Role == UnitRole.Mage)
                {
                    int m1 = battle.GetMetaSkillLevel(MetaSkillId.M1_ArcaneFlow);
                    unit.CurrentEnergy = Math.Min(unit.MaxEnergy, 20 + m1 * 6 + run.MageBonusStartingEnergy + wellspringEnergy);
                }
                else
                {
                    unit.CurrentEnergy = Math.Min(unit.MaxEnergy, wellspringEnergy);
                }

                if (hasManaWellspring)
                {
                    battle.RecordRelicImpact(RelicType.ManaWellspring, energy: 15, triggers: 1);
                }

                // Iron Bulwark (Bạc): Đầu trận, toàn bộ Hàng Trước nhận Giáp 15% Max HP
                if (hasIronBulwark && unit.Position.Row == RowType.Front)
                {
                    int startShield = Math.Max(1, (int)Math.Round(unit.MaxHP * 0.15, MidpointRounding.AwayFromZero));
                    unit.Shield += startShield;
                    battle.TrackShieldPeak(unit.InstanceId, unit.Shield);
                    battle.RecordRelicImpact(RelicType.IronBulwark, shield: startShield, triggers: 1);
                }

                unit.IsStunned = false;
                unit.IsMarked = false;
                unit.ProtectingAllyId = null;

                for (int s = 0; s < unit.Skills.Count; s++)
                {
                    unit.Skills[s].CurrentCooldown = 0;
                }

                battle.Units.Add(unit);
            }

            // Nạp các di vật đã thu thập
            for (int i = 0; i < run.CollectedRelics.Count; i++)
            {
                battle.ActiveRelics.Add(run.CollectedRelics[i]);
            }

            // Sinh kẻ địch theo Scale độ khó 3 lớp (Layer 1: Floor/Endless, Layer 2: Corruption, Layer 3: Tier)
            if (node.NodeType == CampaignNodeType.Boss)
            {
                SpawnBossWardenEncounter(battle, node.FloorIndex, run.CorruptionLevel, false);
            }
            else if (node.NodeType == CampaignNodeType.EliteCombat)
            {
                SpawnEliteEncounter(battle, node.FloorIndex, run.CorruptionLevel, false);
            }
            else
            {
                SpawnStandardCombatEncounter(battle, node.FloorIndex, run.CorruptionLevel, false);
            }

            ConfigureBattleMission(battle, MissionType.Assault);

            // Áp dụng độ khó thích ứng theo hồ sơ hành vi người chơi (Adaptive Difficulty - GDD Section 42)
            if (run.BehaviorProfile != null && run.BehaviorProfile.TotalBattlesRecorded > 0)
            {
                SquadStrategyType counterStrat = run.BehaviorProfile.GetRecommendedCounterStrategy(out EnemyAffixType counterAffix, out string reason);
                if (node.NodeType != CampaignNodeType.Boss)
                {
                    battle.EnemySquadStrategy = counterStrat;
                }

                if (counterAffix != EnemyAffixType.None)
                {
                    for (int i = 0; i < battle.Units.Count; i++)
                    {
                        var u = battle.Units[i];
                        if (u != null && u.Team == TeamSide.Enemy && u.IsAlive && u.Affix == EnemyAffixType.None && u.BossPhase == 0)
                        {
                            u.Affix = counterAffix;
                            if (counterAffix == EnemyAffixType.Armored)
                            {
                                u.Defense += 6;
                                u.Shield += 30;
                            }
                            u.Name = $"[{counterAffix}] " + u.Name;
                            break;
                        }
                    }
                }

                battle.AppendLog($"[Adaptive Difficulty] {reason}");
            }

            return battle;
        }

        public static void ConfigureBattleMission(BattleState battle, MissionType mission)
        {
            if (battle == null) return;

            battle.Mission = MissionType.Assault;
        }

        /// <summary>
        /// Tạo đội hình khởi đầu chuẩn 5 nhân vật theo GDD Section 53.
        /// </summary>
        public static List<UnitState> CreateDefaultPlayerWarband()
        {
            var roster = new List<UnitState>();

            // Guardian — Arthur (Front[0])
            var guardian = new UnitState("p_guardian", "Arthur", TeamSide.Player, UnitRole.Guardian,
                new FormationPosition(RowType.Front, 0), 320, 28, 26, 11);
            guardian.BaseThreat = 20f;
            guardian.Skills.Add(new SkillInstance("p_g_basic", "Shield Strike", SkillSlotType.BasicAttack, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.0f));
            guardian.Skills.Add(new SkillInstance("p_g_s1", "Protect Ally", SkillSlotType.Skill1, SkillControlMode.Auto, SkillTargetType.SingleAlly, SkillEffectType.ProtectAlly, 0, 2, 1.0f));
            guardian.Skills.Add(new SkillInstance("p_g_s2", "Bastion Shield", SkillSlotType.Skill2, SkillControlMode.Auto, SkillTargetType.Self, SkillEffectType.Shield, 20, 2, 2.0f));
            roster.Add(guardian);

            // Vanguard — Roy (Front[1])
            var vanguard = new UnitState("p_vanguard", "Roy", TeamSide.Player, UnitRole.Vanguard,
                new FormationPosition(RowType.Front, 1), 250, 38, 18, 14);
            vanguard.BaseThreat = 25f;
            vanguard.Skills.Add(new SkillInstance("p_v_basic", "Heavy Slash", SkillSlotType.BasicAttack, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.0f));
            vanguard.Skills.Add(new SkillInstance("p_v_s1", "Stunning Blow", SkillSlotType.Skill1, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Stun, 20, 2, 1.2f));
            vanguard.Skills.Add(new SkillInstance("p_v_ult", "Crimson Cleave", SkillSlotType.Ultimate, SkillControlMode.Auto, SkillTargetType.EnemyRow, SkillEffectType.LifestealDamage, 30, 3, 1.5f, false));
            roster.Add(vanguard);

            // Mage — Kalvin (Mid[1])
            var mage = new UnitState("p_mage", "Kalvin", TeamSide.Player, UnitRole.Mage,
                new FormationPosition(RowType.Mid, 1), 175, 45, 10, 13);
            mage.BaseThreat = 35f;
            mage.CurrentEnergy = 20;
            mage.Skills.Add(new SkillInstance("p_m_basic", "Arcane Bolt", SkillSlotType.BasicAttack, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.0f, true));
            mage.Skills.Add(new SkillInstance("p_m_s1", "Disable Frost", SkillSlotType.Skill1, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Stun, 20, 2, 1.3f, true));
            mage.Skills.Add(new SkillInstance("p_m_ult", "Meteor Storm", SkillSlotType.Ultimate, SkillControlMode.Auto, SkillTargetType.AllEnemies, SkillEffectType.Damage, 30, 3, 1.8f, true));
            roster.Add(mage);

            // Ranger — Celine (Back[0])
            var ranger = new UnitState("p_ranger", "Celine", TeamSide.Player, UnitRole.Ranger,
                new FormationPosition(RowType.Back, 0), 165, 50, 8, 16);
            ranger.BaseThreat = 40f;
            ranger.Skills.Add(new SkillInstance("p_r_basic", "Quick Shot", SkillSlotType.BasicAttack, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.0f, true));
            ranger.Skills.Add(new SkillInstance("p_r_s1", "Hunter's Mark", SkillSlotType.Skill1, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Mark, 0, 2, 1.1f, true));
            ranger.Skills.Add(new SkillInstance("p_r_ult", "Snipe Execute", SkillSlotType.Ultimate, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.ExecuteDamage, 30, 3, 2.2f, true));
            roster.Add(ranger);

            // Medic — Rumy (Back[2])
            var medic = new UnitState("p_medic", "Rumy", TeamSide.Player, UnitRole.Medic,
                new FormationPosition(RowType.Back, 2), 180, 38, 10, 15);
            medic.BaseThreat = 35f;
            medic.Skills.Add(new SkillInstance("p_med_basic", "Light Bolt", SkillSlotType.BasicAttack, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 0.9f, true));
            medic.Skills.Add(new SkillInstance("p_med_s1", "Emergency Heal", SkillSlotType.Skill1, SkillControlMode.Auto, SkillTargetType.LowestHpAlly, SkillEffectType.Heal, 0, 1, 2.1f));
            medic.Skills.Add(new SkillInstance("p_med_ult", "Sanctuary Wave", SkillSlotType.Ultimate, SkillControlMode.Auto, SkillTargetType.AllAllies, SkillEffectType.Heal, 30, 3, 1.10f));
            roster.Add(medic);

            return roster;
        }

        /// <summary>
        /// Xử lý các node phi giao chiến (Event Rương Kho Báu, Shop) trong Roguelite Run.
        /// </summary>
        public static string ResolveNonCombatNode(RunState run, CampaignNode node)
        {
            if (run == null || node == null) return string.Empty;

            string outcome = string.Empty;

            if (node.NodeType == CampaignNodeType.Event)
            {
                int chestGold = CalculateChestGold(node.FloorIndex);
                run.Gold += chestGold;
                run.LastGoldEarned = chestGold;
                run.RewardRerollCount = 0;

                var rng = new System.Random(run.Seed + (node.FloorIndex * 193) + (node.LaneIndex * 37) + (run.BattlesWon * 17) + 91);

                var unownedSilver = new List<RelicType>(6);
                for (int i = 0; i < RelicTierCatalog.SilverRelics.Length; i++)
                {
                    RelicType r = RelicTierCatalog.SilverRelics[i];
                    if (!HasOwnedRelic(run.CollectedRelics, r))
                    {
                        unownedSilver.Add(r);
                    }
                }

                RewardOption bonusItem = null;
                if (unownedSilver.Count > 0 && rng.Next(2) == 0)
                {
                    RelicType chosenRelic = unownedSilver[rng.Next(unownedSilver.Count)];
                    bonusItem = CreateRelicOption(chosenRelic, isShop: false);
                }
                else
                {
                    var silverShards = CreateAllClassUpgradeOptions(RewardTier.Silver, isShop: false);
                    if (silverShards.Count > 0)
                    {
                        bonusItem = silverShards[rng.Next(silverShards.Count)];
                    }
                }

                if (bonusItem != null)
                {
                    ApplyReward(run, bonusItem);
                }

                if (run.PendingRewards != null) run.PendingRewards.Clear();
                if (run.PendingShopOffers != null) run.PendingShopOffers.Clear();
                if (run.PendingShopSupportOffers != null) run.PendingShopSupportOffers.Clear();
                node.IsCompleted = true;

                string itemText = bonusItem != null
                    ? (bonusItem.GrantedRelic != RelicType.None
                        ? $"Di vật Bạc [{bonusItem.Title}]"
                        : $"Mảnh Bạc [{bonusItem.Title}]")
                    : "Vật phẩm Bạc";
                outcome = $"Rương Kho Báu: +{chestGold} Vàng & {itemText}";
            }
            else if (node.NodeType == CampaignNodeType.Shop)
            {
                int bossKills = Math.Max(0, run.BossesDefeated);
                OpenShopVisit(run, node.FloorIndex, bossKills);
                node.IsCompleted = true;
                RelicTierCatalog.GetShopLevelAndOdds(bossKills, out int shopLv, out _, out _, out _);
                outcome = $"Đã vào Cửa Hàng (Lv.{shopLv}): Dùng Vàng mua Di vật, Mảnh chỉ số hoặc tiếp tế y tế.";
            }
            else if (node.NodeType == CampaignNodeType.Recovery)
            {
                // Fallback tương thích save cũ nếu còn node Recovery từ phiên bản trước
                node.NodeType = CampaignNodeType.Event;
                return ResolveNonCombatNode(run, node);
            }

            // Nếu đang ở chế độ Endless và node vừa hoàn thành chưa có tầng tiếp theo -> tự động sinh tầng Endless mới
            if (node.IsCompleted && run.EndlessFloorDepth > 0 && node.NextNodeIds.Count == 0)
            {
                AdvanceToNextEndlessFloor(run);
            }

            return outcome;
        }

        public static int CalculateNodeVictoryGold(CampaignNodeType nodeType, int floorIndex)
        {
            switch (nodeType)
            {
                case CampaignNodeType.Boss:        return 150 + (Math.Max(0, floorIndex) * 10);
                case CampaignNodeType.EliteCombat: return 95 + (Math.Max(0, floorIndex) * 8);
                default:                           return 60 + (Math.Max(0, floorIndex) * 6);
            }
        }

        public static int CalculateChestGold(int floorIndex)
        {
            return 45 + (Math.Max(0, floorIndex) * 5);
        }

        /// <summary>
        /// Ghi nhận chiến thắng một Node chiến đấu, tích lũy Crown Shards, Vàng trong Run, hồi máu theo Rumy H2 và tạo phần thưởng.
        /// </summary>
        public static void CompleteNodeVictory(RunState run, CampaignNode node, BattleState completedBattle = null, MetaProgressionState meta = null)
        {
            if (run == null || node == null) return;

            node.IsCompleted = true;
            run.BattlesWon++;

            int goldGained = CalculateNodeVictoryGold(node.NodeType, node.FloorIndex);
            run.Gold += goldGained;
            run.LastGoldEarned = goldGained;

            if (completedBattle != null)
            {
                if (run.BehaviorProfile == null)
                {
                    run.BehaviorProfile = new PlayerBehaviorProfile();
                }
                run.BehaviorProfile.RecordBattleTelemetry(completedBattle);
            }

            // Tự động hồi phục sau trận thắng: 10% gốc (+8%/+16% từ Rumy H2)
            float postBattleHealRatio = MetaSkillCatalog.GetPostBattleHealRatio(run.MetaSnapshot);
            for (int i = 0; i < run.PlayerRoster.Count; i++)
            {
                var unit = run.PlayerRoster[i];
                if (unit.IsAlive)
                {
                    int heal = Math.Max(1, (int)Math.Round(unit.MaxHP * postBattleHealRatio, MidpointRounding.AwayFromZero));
                    unit.CurrentHP = Math.Min(unit.MaxHP, unit.CurrentHP + heal);
                }
            }

            // Cộng dồn Crown Shards tích lũy được sau trận thắng
            int shardsGained = CalculateNodeVictoryShards(run, node, completedBattle);
            run.ShardsEarnedThisRun += shardsGained;

            if (meta != null)
            {
                meta.HighestFloorReached = Math.Max(meta.HighestFloorReached, node.FloorIndex);
                if (node.NodeType == CampaignNodeType.Boss)
                {
                    meta.TotalBossKills++;
                }
            }
            if (node.NodeType == CampaignNodeType.Boss)
            {
                run.BossesDefeated++;
                if (run.MetaSnapshot != null && !ReferenceEquals(run.MetaSnapshot, meta))
                {
                    run.MetaSnapshot.TotalBossKills = Math.Max(
                        run.MetaSnapshot.TotalBossKills + 1,
                        meta != null ? meta.TotalBossKills : 0);
                }
            }

            if (node.NodeType == CampaignNodeType.Boss && node.FloorIndex == 4 && run.EndlessFloorDepth == 0)
            {
                // Đánh bại Boss Tầng 4 lần đầu tiên: hoàn thành chiến dịch chính, chờ người chơi bấm vào Endless Mode
                run.IsRunCompleted = true;
            }
            else
            {
                // Mọi trận thắng khác (bao gồm cả các tầng Endless 5+ và Boss Endless ở tầng 7, 10, 13...) đều nhận phần thưởng
                run.RewardRerollCount = 0;
                run.PendingRewardSourceNodeType = node.NodeType;
                run.PendingRewards = GeneratePostBattleRewards(run.Seed, node.FloorIndex, run.CollectedRelics, node.NodeType);

                // Nếu đang ở Endless Mode và vừa hoàn thành tầng cao nhất hiện tại -> tự động sinh ngay tầng Endless kế tiếp!
                if (run.EndlessFloorDepth > 0 && node.NextNodeIds.Count == 0)
                {
                    AdvanceToNextEndlessFloor(run);
                }
            }
        }

        public static int CalculateNodeVictoryShards(RunState run, CampaignNode node, BattleState completedBattle)
        {
            if (run == null || node == null) return 0;

            int killShards = 0;
            if (completedBattle != null && completedBattle.Units != null)
            {
                int minionShard = (node.NodeType == CampaignNodeType.EliteCombat) ? 12 : 5;
                for (int i = 0; i < completedBattle.Units.Count; i++)
                {
                    var u = completedBattle.Units[i];
                    if (u != null && u.Team == TeamSide.Enemy && !u.IsAlive)
                    {
                        if (u.BossPhase > 0)
                        {
                            int endlessMutationBonus = run.EndlessFloorDepth >= EndlessFloorsPerMap ? (15 * (run.EndlessFloorDepth / EndlessFloorsPerMap)) : 0;
                            killShards += 45 + endlessMutationBonus;
                        }
                        else
                        {
                            killShards += minionShard;
                        }
                    }
                }
            }

            if (killShards == 0)
            {
                if (node.NodeType == CampaignNodeType.Boss)
                {
                    int endlessMutationBonus = run.EndlessFloorDepth >= EndlessFloorsPerMap ? (15 * (run.EndlessFloorDepth / EndlessFloorsPerMap)) : 0;
                    killShards = 45 + 10 + endlessMutationBonus;
                }
                else if (node.NodeType == CampaignNodeType.EliteCombat)
                {
                    killShards = 48;
                }
                else
                {
                    killShards = 15;
                }
            }

            int floorBonus = node.FloorIndex >= 5 ? 20 : 15;
            float mult = MetaSkillCatalog.GetCrownShardMultiplier(
                run.MetaSnapshot,
                node.FloorIndex,
                false);
            return Math.Max(1, (int)Math.Round((killShards + floorBonus) * mult, MidpointRounding.AwayFromZero));
        }

        /// <summary>
        /// Chốt Crown Shards từ Run vào Meta Save (chỉ cộng 1 lần duy nhất mỗi Run nhờ cờ ShardsBankedForRun).
        /// </summary>
        public static int BankRunShardsToMeta(RunState run, MetaProgressionState meta, bool applyCampaignVictoryBonus = false)
        {
            if (run == null || meta == null || run.ShardsBankedForRun)
            {
                return 0;
            }

            int total = Math.Max(0, run.ShardsEarnedThisRun);
            if (applyCampaignVictoryBonus && total > 0)
            {
                total = (int)Math.Round(total * 1.25, MidpointRounding.AwayFromZero);
            }

            meta.CrownShards += total;
            meta.TotalShardsEarned += total;
            run.ShardsBankedForRun = true;
            return total;
        }

        /// <summary>
        /// Mở rộng bản đồ sang tầng Endless tiếp theo sau khi đánh bại Boss Tầng 4 (GDD Section 40).
        /// Mỗi bản đồ Endless (Map 2 -> 3 -> 4) gồm 5 tầng (col 0..4) giống nhịp độ Map 1 nhưng bố cục rẽ nhánh khác biệt:
        /// mỗi map đúng 1 Rương Kho Báu (sau trận đầu col 0) và 1 Cửa Hàng (col 3 trước Boss col 4), 0 Giếng hồi phục, 0 Support->Support.
        /// </summary>
        public static CampaignNode AdvanceToNextEndlessFloor(RunState run)
        {
            if (run == null) return null;

            int currentMaxFloor = 4;
            for (int i = 0; i < run.Nodes.Count; i++)
            {
                if (run.Nodes[i].FloorIndex > currentMaxFloor)
                {
                    currentMaxFloor = run.Nodes[i].FloorIndex;
                }
            }

            int nextFloor = currentMaxFloor + 1;
            run.EndlessFloorDepth = nextFloor - 4;
            run.IsRunCompleted = false;

            var rng = new System.Random(run.Seed + (nextFloor * 7919));
            int sectorIndex = 1 + ((nextFloor - 5) / EndlessFloorsPerMap);
            int presetIndex = GetMapPresetIndex(sectorIndex);
            int localCol = (nextFloor - 5) % EndlessFloorsPerMap;
            BiomeType floorBiome = presetIndex == 2
                ? BiomeType.RuinedCity
                : (presetIndex == 3 ? BiomeType.IndustrialZone : BiomeType.LabComplex);
            int baseThreat = 100 + (run.EndlessFloorDepth * 25);

            // Cột 0 (Vào map: luôn là 1 trận Chiến Đấu đầu map) hoặc Cột 4 (Boss cuối map)
            if (localCol == 0)
            {
                string entryId = $"F{nextFloor}_L0";
                string entryTitle = presetIndex == 2
                    ? $"West Bank Skirmish {nextFloor}"
                    : (presetIndex == 3 ? $"Peninsula Landing {nextFloor}" : $"Outer Citadel Gate {nextFloor}");
                var entryNode = new CampaignNode(nextFloor, 0, entryId, CampaignNodeType.Combat, entryTitle, baseThreat)
                {
                    Biome = floorBiome,
                    Mission = MissionType.Assault,
                    Modifier = WorldModifierType.None
                };
                LinkPreviousFloorToNode(run, nextFloor - 1, entryId);
                run.Nodes.Add(entryNode);
                return entryNode;
            }

            if (localCol == 4)
            {
                int mutationIdx = 1 + ((nextFloor - 5) / EndlessFloorsPerMap);
                string bossId = $"F{nextFloor}_L0";
                var bossNode = new CampaignNode(nextFloor, 0, bossId, CampaignNodeType.Boss, $"Endless Warden Mutation #{mutationIdx}", baseThreat + 30)
                {
                    Biome = floorBiome,
                    Mission = MissionType.Assault,
                    Modifier = GetRandomBossModifier(rng)
                };
                LinkPreviousFloorToNode(run, nextFloor - 1, bossId);
                run.Nodes.Add(bossNode);
                return bossNode;
            }

            // Map 3 cột 2 (eo thắt bán đảo): chỉ có đúng 1 node EliteCombat ở giữa (7 node: 1-2-1-2-1)
            if (presetIndex == 3 && localCol == 2)
            {
                string midId = $"F{nextFloor}_L0";
                var midNode = new CampaignNode(nextFloor, 0, midId, CampaignNodeType.EliteCombat, $"Sunken Gate Sentinel {nextFloor}", baseThreat + 20)
                {
                    Biome = floorBiome,
                    Mission = MissionType.Assault,
                    Modifier = WorldModifierType.None
                };
                LinkPreviousFloorToNode(run, nextFloor - 1, midId);
                run.Nodes.Add(midNode);
                return midNode;
            }

            // Các cột 2 nhánh (col 1, 2, 3) tùy theo Preset 2 / 3 / 4
            string l0Id = $"F{nextFloor}_L0";
            string l1Id = $"F{nextFloor}_L1";

            CampaignNodeType l0Type;
            CampaignNodeType l1Type;
            string l0Title;
            string l1Title;
            int l0Threat = baseThreat;
            int l1Threat = baseThreat;

            if (presetIndex == 2) // Map 2 (Hào Thành Cổ): 1-2-2-2-1, Rương ở F+1 L1 (dưới), 2 cầu song song qua sông, Shop ở F+3 L1 (dưới)
            {
                if (localCol == 1)
                {
                    l0Type = CampaignNodeType.Combat;
                    l0Title = $"Riverbank Patrol {nextFloor}";
                    l1Type = CampaignNodeType.Event;
                    l1Title = "Deserted Cache";
                    l1Threat = baseThreat - 15;
                }
                else if (localCol == 2)
                {
                    l0Type = CampaignNodeType.EliteCombat;
                    l0Title = $"North Bridge Guard {nextFloor}";
                    l0Threat = baseThreat + 18;
                    l1Type = CampaignNodeType.Combat;
                    l1Title = $"South Causeway {nextFloor}";
                }
                else // localCol == 3
                {
                    l0Type = CampaignNodeType.EliteCombat;
                    l0Title = $"East Bank Vanguard {nextFloor}";
                    l0Threat = baseThreat + 20;
                    l1Type = CampaignNodeType.Shop;
                    l1Title = "Black Market Armory";
                    l1Threat = baseThreat - 25;
                }
            }
            else if (presetIndex == 3) // Map 3 (Bán Đảo Tàn Tích): 1-2-1-2-1, Rương ở F+1 L0 (trên), 1 Tinh Anh eo giữa F+2, Shop ở F+3 L0 (trên)
            {
                if (localCol == 1)
                {
                    l0Type = CampaignNodeType.Event;
                    l0Title = "Deserted Cache";
                    l0Threat = baseThreat - 15;
                    l1Type = CampaignNodeType.Combat;
                    l1Title = $"Reef Perimeter {nextFloor}";
                }
                else // localCol == 3
                {
                    l0Type = CampaignNodeType.Shop;
                    l0Title = "Black Market Armory";
                    l0Threat = baseThreat - 25;
                    l1Type = CampaignNodeType.EliteCombat;
                    l1Title = $"Ruin Bastion {nextFloor}";
                    l1Threat = baseThreat + 20;
                }
            }
            else // Map 4 (Pháo Đài Cổ Ngữ): 1-2-2-2-1, chiến đấu F+1 -> Rương ở F+2 L0 (giữa map trên) -> Elite/Shop ở F+3
            {
                if (localCol == 1)
                {
                    l0Type = CampaignNodeType.Combat;
                    l0Title = $"Outer Rampart {nextFloor}";
                    l1Type = CampaignNodeType.EliteCombat;
                    l1Title = $"Bastion Wardens {nextFloor}";
                    l1Threat = baseThreat + 15;
                }
                else if (localCol == 2)
                {
                    l0Type = CampaignNodeType.Event;
                    l0Title = "Deserted Cache";
                    l0Threat = baseThreat - 15;
                    l1Type = CampaignNodeType.Combat;
                    l1Title = $"Citadel Courtyard {nextFloor}";
                }
                else // localCol == 3
                {
                    l0Type = CampaignNodeType.EliteCombat;
                    l0Title = $"Runefort Phalanx {nextFloor}";
                    l0Threat = baseThreat + 22;
                    l1Type = CampaignNodeType.Shop;
                    l1Title = "Black Market Armory";
                    l1Threat = baseThreat - 25;
                }
            }

            var nodeL0 = new CampaignNode(nextFloor, 0, l0Id, l0Type, l0Title, l0Threat)
            {
                Biome = floorBiome,
                Mission = MissionType.Assault,
                Modifier = WorldModifierType.None
            };

            var nodeL1 = new CampaignNode(nextFloor, 1, l1Id, l1Type, l1Title, l1Threat)
            {
                Biome = floorBiome,
                Mission = MissionType.Assault,
                Modifier = WorldModifierType.None
            };

            if (presetIndex == 2 && localCol == 2)
            {
                // Hai cầu gỗ song song bắc ngang sông (F+1 L0 -> F+2 L0, F+1 L1 -> F+2 L1)
                LinkSpecificPreviousLaneToNode(run, nextFloor - 1, 0, l0Id);
                LinkSpecificPreviousLaneToNode(run, nextFloor - 1, 1, l1Id);
            }
            else if (presetIndex == 4 && localCol == 3)
            {
                // Map 4: Hai làn thành trì song song qua Hào Thành (Rương F+2 L0 -> Tinh Anh F+3 L0; Chiến Đấu F+2 L1 -> Cửa Hàng F+3 L1)
                LinkSpecificPreviousLaneToNode(run, nextFloor - 1, 0, l0Id);
                LinkSpecificPreviousLaneToNode(run, nextFloor - 1, 1, l1Id);
            }
            else
            {
                LinkPreviousFloorToNode(run, nextFloor - 1, l0Id);
                LinkPreviousFloorToNode(run, nextFloor - 1, l1Id);
            }

            run.Nodes.Add(nodeL0);
            run.Nodes.Add(nodeL1);
            return nodeL0;
        }

        private static void LinkSpecificPreviousLaneToNode(RunState run, int prevFloor, int prevLane, string targetNodeId)
        {
            for (int i = 0; i < run.Nodes.Count; i++)
            {
                var n = run.Nodes[i];
                if (n.FloorIndex == prevFloor && n.LaneIndex == prevLane && !n.NextNodeIds.Contains(targetNodeId))
                {
                    n.NextNodeIds.Add(targetNodeId);
                }
            }
        }

        private static void LinkPreviousFloorToNode(RunState run, int prevFloor, string targetNodeId)
        {
            for (int i = 0; i < run.Nodes.Count; i++)
            {
                var n = run.Nodes[i];
                if (n.FloorIndex == prevFloor && !n.NextNodeIds.Contains(targetNodeId))
                {
                    n.NextNodeIds.Add(targetNodeId);
                }
            }
        }

        public static void ComputeDifficultyScales(
            int floorIndex,
            int corruptionLevel,
            CampaignNodeType nodeType,
            bool hasCursedCrown,
            out double hpScale,
            out double atkScale,
            out int defBonus,
            out double floorHpOnly)
        {
            // Layer 1: Floor / Endless
            double floorAtkOnly;
            int floorDef;
            if (floorIndex <= 4)
            {
                int f = Math.Max(0, floorIndex);
                floorHpOnly = 1.00 + (f * 0.19);
                floorAtkOnly = 1.00 + (f * 0.11);
                floorDef = f;
            }
            else
            {
                int d = floorIndex - 4;
                floorHpOnly = 2.38 + (0.120 * d) + (0.0025 * d * d);
                floorAtkOnly = 1.84 + (0.028 * d) + (0.0007 * d * d);
                floorDef = Math.Min(16, 7 + (d / 2));
            }

            // Layer 2: Floor Progression Scale (bảo toàn đúng đường cong độ khó sau khi loại bỏ chỉ số Tha Hóa)
            int eqProgress = Math.Min(100, Math.Max(0, floorIndex) * 15);
            double corrHp = 1.00 + (eqProgress * 0.0015);
            double corrAtk = 1.00 + (eqProgress * 0.0010);

            // Layer 3: Tier (Combat / Elite / Boss F4 / Endless Boss)
            double tierHp = 1.00;
            double tierAtk = 1.00;
            int tierDef = 0;
            if (nodeType == CampaignNodeType.EliteCombat)
            {
                // Giảm nhẹ một chút sức mạnh nhóm Tinh Anh để cân bằng hơn khi không còn Giếng hồi phục
                tierHp = 1.10;
                tierAtk = 1.04;
                tierDef = 1;
            }
            else if (nodeType == CampaignNodeType.Boss)
            {
                bool isEndlessBoss = floorIndex >= 5;
                tierHp = isEndlessBoss ? 1.38 : 1.18;
                tierAtk = isEndlessBoss ? 1.16 : 1.10;
            }

            hpScale = floorHpOnly * corrHp * tierHp * (hasCursedCrown ? 1.15 : 1.0);
            atkScale = floorAtkOnly * corrAtk * tierAtk;
            defBonus = floorDef + tierDef;
        }

        private static int ScaleStat(int baseVal, double mult)
        {
            return Math.Max(1, (int)Math.Round(baseVal * mult, MidpointRounding.AwayFromZero));
        }

        private static void ApplyEnemyAffix(UnitState unit, EnemyAffixType affix)
        {
            if (unit == null || affix == EnemyAffixType.None) return;
            unit.Affix = affix;
            if (affix == EnemyAffixType.Armored)
            {
                unit.Defense += 8;
                unit.Shield += 40;
                unit.Name = "[Armored] " + unit.Name;
            }
            else if (affix == EnemyAffixType.Berserker)
            {
                unit.Name = "[Berserker] " + unit.Name;
            }
            else if (affix == EnemyAffixType.Regenerator)
            {
                unit.Name = "[Regenerator] " + unit.Name;
            }
        }

        private static void SpawnStandardCombatEncounter(BattleState state, int floorIndex, int corruptionLevel, bool hasCursedCrown)
        {
            ComputeDifficultyScales(floorIndex, corruptionLevel, CampaignNodeType.Combat, hasCursedCrown,
                out double hpScale, out double atkScale, out int defBonus, out _);

            // 1. Enemy Vanguard — Orc Raider (Front[1])
            var vanguard = new UnitState("e_van", "Orc Raider", TeamSide.Enemy, UnitRole.Vanguard,
                new FormationPosition(RowType.Front, 1),
                ScaleStat(170, hpScale), ScaleStat(28, atkScale), 14 + defBonus, 12);
            vanguard.BaseThreat = 25f;
            vanguard.Skills.Add(new SkillInstance("e_v_atk", "Heavy Cleave", SkillSlotType.BasicAttack, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.0f));
            vanguard.Skills.Add(new SkillInstance("e_v_stun", "Concussive Strike", SkillSlotType.Skill1, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Stun, 20, 2, 1.2f));
            state.Units.Add(vanguard);

            // 2. Enemy Scout Ranger — Goblin Crossbow (Back[0])
            var scout = new UnitState("e_scout", "Goblin Crossbow", TeamSide.Enemy, UnitRole.Ranger,
                new FormationPosition(RowType.Back, 0),
                ScaleStat(120, hpScale), ScaleStat(34, atkScale), 8 + defBonus, 15);
            scout.BaseThreat = 35f;
            scout.Skills.Add(new SkillInstance("e_s_atk", "Quick Arrow", SkillSlotType.BasicAttack, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.0f, true));
            scout.Skills.Add(new SkillInstance("e_s_mark", "Target Sighting", SkillSlotType.Skill1, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Mark, 0, 2, 1.1f, true));
            state.Units.Add(scout);

            // 3. Enemy Cultist Medic — Goblin Shaman (Back[2])
            var cultist = new UnitState("e_cult", "Goblin Shaman", TeamSide.Enemy, UnitRole.Medic,
                new FormationPosition(RowType.Back, 2),
                ScaleStat(130, hpScale), ScaleStat(26, atkScale), 10 + defBonus, 13);
            cultist.BaseThreat = 30f;
            cultist.Skills.Add(new SkillInstance("e_c_atk", "Shadow Blast", SkillSlotType.BasicAttack, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 0.9f, true));
            cultist.Skills.Add(new SkillInstance("e_c_heal", "Dark Mend", SkillSlotType.Skill1, SkillControlMode.Auto, SkillTargetType.LowestHpAlly, SkillEffectType.Heal, 0, 1, 1.6f));
            state.Units.Add(cultist);

            // Quy tắc Affix theo Floor: Floor 0 = 0 Affix; Floor 1..4 = 1 Affix; Floor 5+ (Endless) = 2 Affix
            if (floorIndex >= 1)
            {
                var affixes = new[] { EnemyAffixType.Armored, EnemyAffixType.Berserker, EnemyAffixType.Regenerator };
                int idx = Math.Max(0, floorIndex) % 3;
                ApplyEnemyAffix(vanguard, affixes[idx]);

                if (floorIndex >= 5)
                {
                    ApplyEnemyAffix(scout, affixes[(idx + 1) % 3]);
                }
            }
        }

        private static void SpawnEliteEncounter(BattleState state, int floorIndex, int corruptionLevel, bool hasCursedCrown)
        {
            ComputeDifficultyScales(floorIndex, corruptionLevel, CampaignNodeType.EliteCombat, hasCursedCrown,
                out double hpScale, out double atkScale, out int defBonus, out _);

            int endlessStartEnergy = floorIndex >= 5 ? 15 : 0;

            // 1. Elite Guardian — Ogre Bastion (Front[1]) - Armored
            var tank = new UnitState("e_elite_tank", "[Armored] Ogre Bastion", TeamSide.Enemy, UnitRole.Guardian,
                new FormationPosition(RowType.Front, 1),
                ScaleStat(270, hpScale), ScaleStat(28, atkScale), 24 + 8 + defBonus, 11);
            tank.BaseThreat = 20f;
            tank.Affix = EnemyAffixType.Armored;
            tank.Shield = 40;
            tank.CurrentEnergy = endlessStartEnergy;
            tank.Skills.Add(new SkillInstance("e_et_atk", "Warhammer Bash", SkillSlotType.BasicAttack, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.0f));
            tank.Skills.Add(new SkillInstance("e_et_shield", "Bulwark Fortify", SkillSlotType.Skill1, SkillControlMode.Auto, SkillTargetType.Self, SkillEffectType.Shield, 20, 2, 2.0f));
            state.Units.Add(tank);

            // 2. Elite Assassin — Orc Raider (Front[0]) - Berserker cận chiến áp sát theo làn 3x3
            var assassin = new UnitState("e_elite_assassin", "[Berserker] Orc Raider", TeamSide.Enemy, UnitRole.Vanguard,
                new FormationPosition(RowType.Front, 0),
                ScaleStat(150, hpScale), ScaleStat(36, atkScale), 10 + defBonus, 18);
            assassin.BaseThreat = 50f;
            assassin.Affix = EnemyAffixType.Berserker;
            assassin.CurrentEnergy = endlessStartEnergy;
            assassin.Skills.Add(new SkillInstance("e_ea_atk", "Twin Daggers", SkillSlotType.BasicAttack, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.1f, false));
            assassin.Skills.Add(new SkillInstance("e_ea_dive", "Throat Slit", SkillSlotType.Skill1, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.ExecuteDamage, 0, 2, 1.8f, false));
            state.Units.Add(assassin);

            // 3. Elite Sniper — Goblin Crossbow (Back[0])
            var sniper = new UnitState("e_elite_sniper", "Goblin Crossbow", TeamSide.Enemy, UnitRole.Ranger,
                new FormationPosition(RowType.Back, 0),
                ScaleStat(140, hpScale), ScaleStat(36, atkScale), 8 + defBonus, 16);
            sniper.BaseThreat = 40f;
            sniper.CurrentEnergy = endlessStartEnergy;
            sniper.Skills.Add(new SkillInstance("e_es_atk", "Heavy Bolt", SkillSlotType.BasicAttack, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.0f, true));
            sniper.Skills.Add(new SkillInstance("e_es_crit", "Armor Piercer", SkillSlotType.Skill1, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.ExecuteDamage, 20, 2, 1.9f, true));
            state.Units.Add(sniper);

            // 4. Elite Mage — Blight Lich (Mid[1]) - Regenerator
            var mage = new UnitState("e_elite_mage", "[Regenerator] Blight Lich", TeamSide.Enemy, UnitRole.Mage,
                new FormationPosition(RowType.Mid, 1),
                ScaleStat(150, hpScale), ScaleStat(34, atkScale), 12 + defBonus, 13);
            mage.BaseThreat = 40f;
            mage.Affix = EnemyAffixType.Regenerator;
            mage.CurrentEnergy = endlessStartEnergy;
            mage.Skills.Add(new SkillInstance("e_em_atk", "Void Ray", SkillSlotType.BasicAttack, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.0f, true));
            mage.Skills.Add(new SkillInstance("e_em_aoe", "Abyssal Shockwave", SkillSlotType.Skill1, SkillControlMode.Auto, SkillTargetType.AllEnemies, SkillEffectType.Damage, 20, 2, 1.25f, true));
            state.Units.Add(mage);
        }

        private static void SpawnBossWardenEncounter(BattleState state, int floorIndex, int corruptionLevel, bool hasCursedCrown)
        {
            ComputeDifficultyScales(floorIndex, corruptionLevel, CampaignNodeType.Boss, hasCursedCrown,
                out double bossHpScale, out double bossAtkScale, out int bossDefBonus, out double floorHpOnly);

            ComputeDifficultyScales(floorIndex, corruptionLevel, CampaignNodeType.Combat, hasCursedCrown,
                out double minionHpScale, out double minionAtkScale, out int minionDefBonus, out _);

            int p1Shield = Math.Max(1, (int)Math.Round(40.0 * floorHpOnly * (state.EndlessBossMutation == 1 ? 1.40 : 1.0), MidpointRounding.AwayFromZero));

            // Boss: "The Warden"
            var warden = new UnitState("boss_warden", "The Warden", TeamSide.Enemy, UnitRole.Guardian,
                new FormationPosition(RowType.Front, 1),
                ScaleStat(340, bossHpScale), ScaleStat(30, bossAtkScale), 20 + bossDefBonus, 12);
            warden.BaseThreat = 100f;
            warden.Shield = p1Shield;
            warden.BossPhase = 1;
            warden.Skills.Add(new SkillInstance("bw_basic", "Crushing Greathammer", SkillSlotType.BasicAttack, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.2f));
            warden.Skills.Add(new SkillInstance("bw_shield", "Fortress Barrier", SkillSlotType.Skill1, SkillControlMode.Auto, SkillTargetType.Self, SkillEffectType.Shield, 20, 2, 2.0f));
            warden.Skills.Add(new SkillInstance("bw_sweep", "Earthshatter Sweep", SkillSlotType.Ultimate, SkillControlMode.Auto, SkillTargetType.AllEnemies, SkillEffectType.Damage, 30, 3, 1.20f, true));
            warden.Skills.Add(new SkillInstance("bw_stun", "Oppressive Aura", SkillSlotType.Skill2, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Stun, 20, 2, 1.0f));
            state.Units.Add(warden);

            // Boss Minion 1 (1.00x Combat Tier): Orc Raider (Front[2] — đứng làn dưới tránh bị thân/sừng Boss che khuất)
            var minion1 = new UnitState("boss_m_enforcer", "Orc Raider", TeamSide.Enemy, UnitRole.Vanguard,
                new FormationPosition(RowType.Front, 2),
                ScaleStat(165, minionHpScale), ScaleStat(26, minionAtkScale), 16 + minionDefBonus, 13);
            minion1.BaseThreat = 30f;
            minion1.Skills.Add(new SkillInstance("be_atk", "Heavy Mace", SkillSlotType.BasicAttack, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.0f));
            minion1.Skills.Add(new SkillInstance("be_stun", "Shield Bash", SkillSlotType.Skill1, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Stun, 20, 2, 1.2f));
            state.Units.Add(minion1);

            // Boss Minion 2 (1.00x Combat Tier): Blight Lich (Back[1])
            var minion2 = new UnitState("boss_m_arcanist", "Blight Lich", TeamSide.Enemy, UnitRole.Mage,
                new FormationPosition(RowType.Back, 1),
                ScaleStat(140, minionHpScale), ScaleStat(26, minionAtkScale), 12 + minionDefBonus, 14);
            minion2.BaseThreat = 35f;
            minion2.Skills.Add(new SkillInstance("ba_atk", "Force Bolt", SkillSlotType.BasicAttack, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.0f, true));
            minion2.Skills.Add(new SkillInstance("ba_aoe", "Shatter Nova", SkillSlotType.Skill1, SkillControlMode.Auto, SkillTargetType.AllEnemies, SkillEffectType.Damage, 20, 2, 1.05f, true));
            state.Units.Add(minion2);
        }
    }
}

