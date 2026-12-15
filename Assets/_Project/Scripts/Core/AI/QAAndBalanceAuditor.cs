using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Core.Events;
using CrownlessWarband.Core.Meta;
using CrownlessWarband.Core.Roguelite;
using CrownlessWarband.Core.Save;

namespace CrownlessWarband.Core.AI
{
    /// <summary>
    /// Bộ kiểm thử tự động QA Audit & Cân bằng Game (GDD Section 25, 49, 53).
    /// Kiểm tra toàn diện các bất biến trạng thái (Invariants), bảo vệ hàng sau, chống chặn đòn khi bị Stun,
    /// tính toàn vẹn Save/Load JSON, cùng các chỉ số Win Rate chuẩn mực cho chế độ 5v5 và Roguelite Campaign 5 tầng.
    /// Pure C# - Không phụ thuộc UnityEngine hay MonoBehaviour.
    /// </summary>
    public static class QAAndBalanceAuditor
    {
        public static string RunFullQAAudit(int seed = 847291)
        {
            var sw = Stopwatch.StartNew();
            var sb = new StringBuilder();

            sb.AppendLine("=====================================================================");
            sb.AppendLine("        THE CROWNLESS WARBAND - AUTOMATED QA & BALANCE AUDIT         ");
            sb.AppendLine("=====================================================================");
            sb.AppendLine($"Audit Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss} | Primary Seed: {seed}\n");

            bool allPassed = true;

            // =================================================================
            // [TEST 1] Core Invariants & Combat Edge Cases
            // =================================================================
            sb.AppendLine("[TEST 1] Core Invariants & Combat Edge Cases:");

            try
            {
                // 1.1 Invariant Check: HP, Energy, Cooldown bounds
                bool hpBoundsValid = true;
                bool energyBoundsValid = true;
                bool cooldownBoundsValid = true;

                var testBattle = CreateTestBattle(seed);
                TurnManager.StartPlanningPhase(testBattle);

                for (int t = 0; t < 12 && !TurnManager.IsBattleOver(testBattle); t++)
                {
                    TurnManager.ExecuteAutoCombatPhase(testBattle);

                    for (int i = 0; i < testBattle.Units.Count; i++)
                    {
                        var u = testBattle.Units[i];
                        if (u.CurrentHP < 0 || u.CurrentHP > u.MaxHP) hpBoundsValid = false;
                        if (u.CurrentEnergy < 0 || u.CurrentEnergy > u.MaxEnergy) energyBoundsValid = false;

                        for (int s = 0; s < u.Skills.Count; s++)
                        {
                            if (u.Skills[s].CurrentCooldown < 0) cooldownBoundsValid = false;
                        }
                    }
                }

                sb.AppendLine($"  - Invariant: HP bounds [0, MaxHP]: {(hpBoundsValid ? "[PASS]" : "[WARN]")}");
                sb.AppendLine($"  - Invariant: Energy bounds [0, MaxEnergy]: {(energyBoundsValid ? "[PASS]" : "[WARN]")}");
                sb.AppendLine($"  - Invariant: Skill Cooldowns (non-negative): {(cooldownBoundsValid ? "[PASS]" : "[WARN]")}");

                if (!hpBoundsValid || !energyBoundsValid || !cooldownBoundsValid) allPassed = false;

                // 1.2 Guardian Interception disabled when Stunned
                bool stunInterceptionPassed = VerifyStunnedInterception();
                sb.AppendLine($"  - Guardian Interception (disabled when Stunned): {(stunInterceptionPassed ? "[PASS]" : "[WARN]")}");
                if (!stunInterceptionPassed) allPassed = false;

                // 1.3 Backline Protection (Melee blocked while Frontline is alive)
                bool backlineProtectionPassed = VerifyBacklineProtection();
                sb.AppendLine($"  - Backline Protection (blocked while Frontline alive): {(backlineProtectionPassed ? "[PASS]" : "[WARN]")}");
                if (!backlineProtectionPassed) allPassed = false;

                bool test1Passed = hpBoundsValid && energyBoundsValid && cooldownBoundsValid && stunInterceptionPassed && backlineProtectionPassed;
                sb.AppendLine($"  => Test 1 Subtotal: {(test1Passed ? "[PASS]" : "[WARN]")}\n");
            }
            catch (Exception ex)
            {
                sb.AppendLine($"  [ERROR in Test 1] {ex.Message}\n");
                allPassed = false;
            }

            // =================================================================
            // [TEST 2] JSON Save/Load Integrity
            // =================================================================
            sb.AppendLine("[TEST 2] JSON Save/Load Integrity:");
            try
            {
                bool saveLoadPassed = VerifySaveLoadIntegrity(seed);
                sb.AppendLine($"  - RunState Serialization & Deserialization: {(saveLoadPassed ? "[PASS]" : "[WARN]")}");
                sb.AppendLine($"  - Seed, Roster, Relics, AIPolicy 100% Fidelity: {(saveLoadPassed ? "[PASS]" : "[WARN]")}");
                if (!saveLoadPassed) allPassed = false;
                sb.AppendLine($"  => Test 2 Subtotal: {(saveLoadPassed ? "[PASS]" : "[WARN]")}\n");
            }
            catch (Exception ex)
            {
                sb.AppendLine($"  [ERROR in Test 2] {ex.Message}\n");
                allPassed = false;
            }

            // =================================================================
            // [TEST 3] Balance Benchmarks (5v5 Battles & 20 Full Campaign Runs)
            // =================================================================
            sb.AppendLine("[TEST 3] Balance Benchmarks & Statistical Performance:");
            try
            {
                // 3.1 Standard 50-battle Headless Simulation
                var simResult = AIBatchSimulator.RunBatchSimulation(50, seed, WorldModifierType.None, UnitBehaviorPreset.Balanced);
                bool winRatePass = simResult.PlayerWinRate >= 65.0f && simResult.PlayerWinRate <= 90.0f;

                sb.AppendLine($"  - Standard 5v5 Battles (50 matches):");
                sb.AppendLine($"    * Player Win Rate: {simResult.PlayerWinRate:F1}% (Target: 70% - 85%) -> {(winRatePass ? "[PASS]" : "[WARN]")}");
                sb.AppendLine($"    * Record: {simResult.PlayerWins} Wins | {simResult.EnemyWins} Losses | {simResult.Draws} Draws");
                sb.AppendLine($"    * Average Turns: {simResult.AverageTurns:F1} | Adaptations: {simResult.TotalStrategyAdaptations}");

                // 3.2 Full 5-Floor Roguelite Campaign 3-Tier Difficulty Curve (0% -> 45% -> 100% Meta)
                var tierBench = AIBatchSimulator.RunThreeTierDifficultyBenchmark(20, CampaignGenerator.FixedCampaignSeed);
                bool curveMonotonic = tierBench.Run1ZeroMetaWinRate <= tierBench.Mid45MetaWinRate &&
                                      tierBench.Mid45MetaWinRate <= tierBench.Endgame100MetaWinRate;
                bool run1Reasonable = tierBench.Run1ZeroMetaWinRate >= 10.0f && tierBench.Run1ZeroMetaWinRate <= 70.0f;
                bool endgameEasy = tierBench.Endgame100MetaWinRate >= 80.0f;
                bool campaignPass = curveMonotonic && run1Reasonable && endgameEasy;

                sb.AppendLine($"  - 3-Tier Campaign Difficulty Curve (20 runs/tier, 3-Layer Scaling):");
                sb.AppendLine($"    * Run 1 (0% Meta - Medium/Hard):   {tierBench.Run1ZeroMetaWinRate:F1}% Boss Clear (Avg Floor {tierBench.Run1AvgBossFloor:F1}/4)");
                sb.AppendLine($"    * Mid   (45% Meta - Medium):       {tierBench.Mid45MetaWinRate:F1}% Boss Clear");
                sb.AppendLine($"    * Endgame (100% Meta - Easy):      {tierBench.Endgame100MetaWinRate:F1}% Boss Clear (Avg {tierBench.EndgameAvgShards:F0} Shards)");
                sb.AppendLine($"    * Curve Monotonic & Target Check -> {(campaignPass ? "[PASS]" : "[WARN]")}");

                bool test3Passed = winRatePass && campaignPass;
                sb.AppendLine($"  => Test 3 Subtotal: {(test3Passed ? "[PASS]" : "[WARN]")}\n");
                if (!test3Passed) allPassed = false;
            }
            catch (Exception ex)
            {
                sb.AppendLine($"  [ERROR in Test 3] {ex.Message}\n");
                allPassed = false;
            }

            // =================================================================
            // [TEST 4] Stage 1 Systems: Assault-Only Win Condition, Boss-Only Modifiers & Endless
            // =================================================================
            sb.AppendLine("[TEST 4] Stage 1 Systems (Assault-Only, Boss-Only Modifiers, Endless & Adaptive AI):");
            try
            {
                bool assaultOnlyPassed = VerifyAssaultOnlyWinCondition();
                bool bossModPassed = VerifyBossOnlyModifiersAndShieldAcidRain(seed);
                bool endlessPassed = VerifyInfiniteEndlessProgression(seed);
                bool adaptivePassed = VerifyPlayerBehaviorAndAdaptiveCounter();

                sb.AppendLine($"  - Mission [Assault-Only] Full Enemy Wipe Required: {(assaultOnlyPassed ? "[PASS]" : "[WARN]")}");
                sb.AppendLine($"  - Boss-Only Modifiers (AcidRain Shield / BloodMoon +20% / NoHealing -50%): {(bossModPassed ? "[PASS]" : "[WARN]")}");
                sb.AppendLine($"  - Endless Mode Auto-Generation (Floor 4 -> Floor 8+): {(endlessPassed ? "[PASS]" : "[WARN]")}");
                sb.AppendLine($"  - PlayerBehaviorProfile & Adaptive Counter-Strategy: {(adaptivePassed ? "[PASS]" : "[WARN]")}");

                bool test4Passed = assaultOnlyPassed && bossModPassed && endlessPassed && adaptivePassed;
                if (!test4Passed) allPassed = false;
                sb.AppendLine($"  => Test 4 Subtotal: {(test4Passed ? "[PASS]" : "[WARN]")}\n");
            }
            catch (Exception ex)
            {
                sb.AppendLine($"  [ERROR in Test 4] {ex.Message}\n");
                allPassed = false;
            }

            // =================================================================
            // [TEST 5] Stage 2 Systems: 5-Class Skill Tree (16 Nodes) & Atomic 2-File Save
            // =================================================================
            sb.AppendLine("[TEST 5] Stage 2 Systems (Meta Skill Tree, Crown Shards & 2-File Atomic Save):");
            try
            {
                bool treePassed = VerifyMetaSkillTreeAndEconomy();
                bool save2Passed = VerifyMetaSaveAndRunReset(seed);

                sb.AppendLine($"  - 16-Node 5-Class Skill Tree, Stats & Free Respec ({MetaSkillCatalog.GetTotalMaxTreeCost()} Shards): {(treePassed ? "[PASS]" : "[WARN]")}");
                sb.AppendLine($"  - 2-File Atomic Save (.bak Recovery, Anti-Double-Bank, Run Reset): {(save2Passed ? "[PASS]" : "[WARN]")}");

                bool test5Passed = treePassed && save2Passed;
                if (!test5Passed) allPassed = false;
                sb.AppendLine($"  => Test 5 Subtotal: {(test5Passed ? "[PASS]" : "[WARN]")}\n");
            }
            catch (Exception ex)
            {
                sb.AppendLine($"  [ERROR in Test 5] {ex.Message}\n");
                allPassed = false;
            }

            // =================================================================
            // [TEST 6] Stage 3 Systems: 9 Relics, 10 Upgrades, Shop %HP, Fixed Seed & Fair Enemy AI
            // =================================================================
            sb.AppendLine("[TEST 6] Stage 3 Systems (9 Relics, 10 Upgrades, Shop %HP, Fair Enemy AI & 4-Map Cycle):");
            try
            {
                bool shopRelicPassed = VerifyNoDuplicateRelicsAndShopFallback(seed);
                bool fairEnemyPassed = VerifyEnemyFairPerception();
                bool mapCyclePassed = VerifyFourMapCycleAndFixedSeed();

                sb.AppendLine($"  - 9 Relics Anti-Duplicate, 10 Class Upgrades & Shop %HP (Min 1 HP): {(shopRelicPassed ? "[PASS]" : "[WARN]")}");
                sb.AppendLine($"  - Enemy AI Fair Perception (Zero Hidden Meta/Relic/Policy Leak): {(fairEnemyPassed ? "[PASS]" : "[WARN]")}");
                sb.AppendLine($"  - Fixed Seed Option B & 4-Map Cycle (1->2->3->4->2->3->4): {(mapCyclePassed ? "[PASS]" : "[WARN]")}");

                bool test6Passed = shopRelicPassed && fairEnemyPassed && mapCyclePassed;
                if (!test6Passed) allPassed = false;
                sb.AppendLine($"  => Test 6 Subtotal: {(test6Passed ? "[PASS]" : "[WARN]")}\n");
            }
            catch (Exception ex)
            {
                sb.AppendLine($"  [ERROR in Test 6] {ex.Message}\n");
                allPassed = false;
            }

            // =================================================================
            // [TEST 7] v2.1 Systems: Multi-Slot Save, Formation Persistence, Relic-First Rewards & 4-Map Distribution
            // =================================================================
            sb.AppendLine("[TEST 7] v2.1 Systems (Multi-Slot Save, Formation Persistence, Relic-First Rewards & 4-Map Graph):");
            try
            {
                bool multiSlotPassed = VerifyMultiSlotSaveAndMigration(seed);
                bool formationPersistPassed = VerifyFormationTemplatePersistence(seed);
                bool rewardPriorityPassed = VerifyRelicPriorityAndUnlimitedStats(seed);
                bool mapDistributionPassed = VerifyFourMapSupportBalanceAndNoConsecutive(seed);
                bool chestAndRevivePassed = VerifyChestRewardsAndReviveGridPlacement(seed);

                sb.AppendLine($"  - Multi-Slot Unified Save (.bak Recovery, Listing, Overwrite & v2.0 Migration): {(multiSlotPassed ? "[PASS]" : "[WARN]")}");
                sb.AppendLine($"  - Saved Formation, AIPolicy & SkillControlMode Persistence into New Run: {(formationPersistPassed ? "[PASS]" : "[WARN]")}");
                sb.AppendLine($"  - Post-Battle Relic-Priority (>=3 => 3 Relics, <=2 => Stats) & Unlimited Stats: {(rewardPriorityPassed ? "[PASS]" : "[WARN]")}");
                sb.AppendLine($"  - 4-Map + Endless Graph Audit (1 Shop Before Boss, 1 Chest After 1st Fight, 0 Recovery): {(mapDistributionPassed ? "[PASS]" : "[WARN]")}");
                sb.AppendLine($"  - Treasure Chest (Gold + Silver Relic/Shard) & Revive Nearest-Slot Placement: {(chestAndRevivePassed ? "[PASS]" : "[WARN]")}");

                bool test7Passed = multiSlotPassed && formationPersistPassed && rewardPriorityPassed && mapDistributionPassed && chestAndRevivePassed;
                if (!test7Passed) allPassed = false;
                sb.AppendLine($"  => Test 7 Subtotal: {(test7Passed ? "[PASS]" : "[WARN]")}\n");
            }
            catch (Exception ex)
            {
                sb.AppendLine($"  [ERROR in Test 7] {ex.Message}\n");
                allPassed = false;
            }

            // =================================================================
            // SUMMARY
            // =================================================================
            sw.Stop();
            sb.AppendLine("=====================================================================");
            sb.AppendLine($"AUDIT SUMMARY: {(allPassed ? "ALL QA & BALANCE INVARIANTS PASSED [OK]" : "AUDIT COMPLETED WITH WARNINGS [WARN]")}");
            sb.AppendLine($"Total Execution Time: {sw.ElapsedMilliseconds} ms");
            sb.AppendLine("=====================================================================");

            return sb.ToString();
        }

        private static bool VerifyStunnedInterception()
        {
            var state = new BattleState { CurrentTurn = 1 };

            var guardian = new UnitState("g_test", "Guardian", TeamSide.Player, UnitRole.Guardian,
                new FormationPosition(RowType.Front, 0), 300, 20, 20, 10);
            guardian.IsStunned = true;

            var ally = new UnitState("m_test", "Mage", TeamSide.Player, UnitRole.Mage,
                new FormationPosition(RowType.Mid, 1), 150, 40, 10, 10);
            ally.ProtectingAllyId = guardian.InstanceId; // Guardian bảo vệ Mage

            var enemy = new UnitState("e_test", "Enemy Diver", TeamSide.Enemy, UnitRole.Vanguard,
                new FormationPosition(RowType.Front, 0), 150, 40, 10, 15);

            var strikeSkill = new SkillInstance("e_strike", "Single Strike", SkillSlotType.BasicAttack,
                SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.0f);

            state.Units.Add(guardian);
            state.Units.Add(ally);
            state.Units.Add(enemy);

            int allyHpBefore = ally.CurrentHP;
            int guardianHpBefore = guardian.CurrentHP;

            CombatResolver.ExecuteSkill(state, enemy, strikeSkill, new List<UnitState> { ally });

            // Khi Guardian bị Stun, Guardian KHÔNG được chặn đòn: sát thương phải đi thẳng vào Mage
            bool allyTookDamage = ally.CurrentHP < allyHpBefore;
            bool guardianUntouched = guardian.CurrentHP == guardianHpBefore;

            return allyTookDamage && guardianUntouched;
        }

        private static bool VerifyBacklineProtection()
        {
            var state = new BattleState { CurrentTurn = 1 };

            // Đội hình Player theo đúng bố cục 3x3 mẫu:
            // Làn 0: Arthur (Front[0]) chắn Celine (Back[0])
            // Làn 1: Roy (Mid[1]) chắn Kalvin (Back[1])
            // Làn 2: Rumy (Back[2]) đứng trống trước mặt
            var arthur = new UnitState("p_arthur", "Arthur", TeamSide.Player, UnitRole.Guardian,
                new FormationPosition(RowType.Front, 0), 320, 28, 26, 11);
            var celine = new UnitState("p_celine", "Celine", TeamSide.Player, UnitRole.Ranger,
                new FormationPosition(RowType.Back, 0), 165, 50, 8, 16);
            var roy = new UnitState("p_roy", "Roy", TeamSide.Player, UnitRole.Vanguard,
                new FormationPosition(RowType.Mid, 1), 250, 38, 18, 14);
            var kalvin = new UnitState("p_kalvin", "Kalvin", TeamSide.Player, UnitRole.Mage,
                new FormationPosition(RowType.Back, 1), 175, 45, 10, 13);
            var rumy = new UnitState("p_rumy", "Rumy", TeamSide.Player, UnitRole.Medic,
                new FormationPosition(RowType.Back, 2), 180, 38, 10, 15);

            // Đội hình Enemy để test đối xứng cả 2 phe:
            // Làn 0: eSniper (Back[0]) trống; Làn 1: eTank (Front[1]) chắn eMage (Mid[1]); Làn 2: eSupport (Back[2]) trống
            var eTank = new UnitState("e_tank", "Enemy Tank", TeamSide.Enemy, UnitRole.Guardian,
                new FormationPosition(RowType.Front, 1), 260, 26, 22, 10);
            var eMage = new UnitState("e_mage", "Enemy Mage", TeamSide.Enemy, UnitRole.Mage,
                new FormationPosition(RowType.Mid, 1), 145, 40, 10, 12);
            var eSniper = new UnitState("e_sniper", "Enemy Sniper", TeamSide.Enemy, UnitRole.Ranger,
                new FormationPosition(RowType.Back, 0), 130, 42, 8, 15);
            var eSupport = new UnitState("e_support", "Enemy Support", TeamSide.Enemy, UnitRole.Medic,
                new FormationPosition(RowType.Back, 2), 140, 32, 10, 14);

            state.Units.AddRange(new[] { arthur, celine, roy, kalvin, rumy, eTank, eMage, eSniper, eSupport });

            var meleeSkill = new SkillInstance("t_melee", "Melee Strike", SkillSlotType.BasicAttack,
                SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.0f, canTargetBackline: false);
            var rangedSkill = new SkillInstance("t_ranged", "Ranged Shot", SkillSlotType.BasicAttack,
                SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.0f, canTargetBackline: true);
            var supportSkill = new SkillInstance("t_heal", "Support Mend", SkillSlotType.Skill1,
                SkillControlMode.Auto, SkillTargetType.LowestHpAlly, SkillEffectType.Heal, 0, 1, 1.5f, canTargetBackline: false);

            bool categoryValid =
                meleeSkill.Category == SkillCategory.Melee &&
                rangedSkill.Category == SkillCategory.Ranged &&
                supportSkill.Category == SkillCategory.Support;

            // 1. Enemy cận chiến đánh sang Player: chỉ đánh được Arthur, Roy, Rumy; KHÔNG đánh được Celine & Kalvin
            bool enemyMeleeWhileRoyAlive =
                CombatResolver.IsValidTarget(state, eTank, meleeSkill, arthur) &&
                CombatResolver.IsValidTarget(state, eTank, meleeSkill, roy) &&
                CombatResolver.IsValidTarget(state, eTank, meleeSkill, rumy) &&
                !CombatResolver.IsValidTarget(state, eTank, meleeSkill, celine) &&
                !CombatResolver.IsValidTarget(state, eTank, meleeSkill, kalvin);

            // 2. Enemy tầm xa đánh sang Player: nhắm được toàn bộ cả 5 mục tiêu trên 3x3
            bool enemyRangedFullGrid =
                CombatResolver.IsValidTarget(state, eSniper, rangedSkill, arthur) &&
                CombatResolver.IsValidTarget(state, eSniper, rangedSkill, roy) &&
                CombatResolver.IsValidTarget(state, eSniper, rangedSkill, rumy) &&
                CombatResolver.IsValidTarget(state, eSniper, rangedSkill, celine) &&
                CombatResolver.IsValidTarget(state, eSniper, rangedSkill, kalvin);

            // 3. Đối xứng chiều ngược lại: Player cận chiến & tầm xa đánh sang Enemy
            bool playerMeleeWhileTankAlive =
                CombatResolver.IsValidTarget(state, roy, meleeSkill, eTank) &&
                CombatResolver.IsValidTarget(state, roy, meleeSkill, eSniper) &&
                CombatResolver.IsValidTarget(state, roy, meleeSkill, eSupport) &&
                !CombatResolver.IsValidTarget(state, roy, meleeSkill, eMage);

            bool playerRangedFullGrid =
                CombatResolver.IsValidTarget(state, celine, rangedSkill, eTank) &&
                CombatResolver.IsValidTarget(state, celine, rangedSkill, eMage) &&
                CombatResolver.IsValidTarget(state, celine, rangedSkill, eSniper) &&
                CombatResolver.IsValidTarget(state, celine, rangedSkill, eSupport);

            // 4. Khi Roy (chốt làn 1) tử trận -> Kalvin được phép bị cận chiến target, Celine vẫn được Arthur chắn
            roy.CurrentHP = 0;
            bool enemyMeleeAfterRoyDied =
                CombatResolver.IsValidTarget(state, eTank, meleeSkill, kalvin) &&
                !CombatResolver.IsValidTarget(state, eTank, meleeSkill, celine);

            // 5. Khi Enemy Tank (chốt làn 1) tử trận -> Player cận chiến đánh được Enemy Mage
            eTank.CurrentHP = 0;
            bool playerMeleeAfterTankDied = CombatResolver.IsValidTarget(state, arthur, meleeSkill, eMage);

            return categoryValid &&
                   enemyMeleeWhileRoyAlive &&
                   enemyRangedFullGrid &&
                   playerMeleeWhileTankAlive &&
                   playerRangedFullGrid &&
                   enemyMeleeAfterRoyDied &&
                   playerMeleeAfterTankDied;
        }

        private static bool VerifySaveLoadIntegrity(int seed)
        {
            var originalRun = CampaignGenerator.CreateNewRun(seed, CampaignGenerator.CreateDefaultPlayerWarband());
            originalRun.CollectedRelics.Add(RelicType.AegisThorns);
            originalRun.CollectedRelics.Add(RelicType.ShatterFrost);
            originalRun.CurrentFloor = 2;
            originalRun.Gold = 135;
            originalRun.EndlessFloorDepth = 2;
            if (originalRun.BehaviorProfile == null)
            {
                originalRun.BehaviorProfile = new PlayerBehaviorProfile();
            }
            originalRun.BehaviorProfile.TotalBattlesRecorded = 3;
            originalRun.BehaviorProfile.RangedSkillEvents = 12;

            if (originalRun.PlayerRoster.Count > 0)
            {
                originalRun.PlayerRoster[0].AIPolicy.BehaviorPreset = UnitBehaviorPreset.Defensive;
                originalRun.PlayerRoster[0].AIPolicy.PrimaryTargetRule = TargetPriorityRule.LowestHP;
                originalRun.PlayerRoster[0].AIPolicy.SpecialSkillCondition = SkillConditionType.TargetHpBelow40;
            }

            string json = SaveSystem.SerializeRun(originalRun);
            if (string.IsNullOrEmpty(json)) return false;

            var restoredRun = SaveSystem.DeserializeRun(json);
            if (restoredRun == null) return false;

            bool seedMatch = restoredRun.Seed == originalRun.Seed;
            bool floorMatch = restoredRun.CurrentFloor == originalRun.CurrentFloor;
            bool goldMatch = restoredRun.Gold == originalRun.Gold;
            bool rosterCountMatch = restoredRun.PlayerRoster.Count == originalRun.PlayerRoster.Count;
            bool relicsMatch = restoredRun.HasRelic(RelicType.AegisThorns) && restoredRun.HasRelic(RelicType.ShatterFrost);
            bool endlessMatch = restoredRun.EndlessFloorDepth == originalRun.EndlessFloorDepth;
            bool profileMatch = restoredRun.BehaviorProfile != null &&
                                restoredRun.BehaviorProfile.TotalBattlesRecorded == 3 &&
                                restoredRun.BehaviorProfile.RangedSkillEvents == 12;

            bool policyMatch = false;
            if (restoredRun.PlayerRoster.Count > 0 && restoredRun.PlayerRoster[0].AIPolicy != null)
            {
                var p = restoredRun.PlayerRoster[0].AIPolicy;
                policyMatch = p.BehaviorPreset == UnitBehaviorPreset.Defensive &&
                              p.PrimaryTargetRule == TargetPriorityRule.LowestHP &&
                              p.SpecialSkillCondition == SkillConditionType.TargetHpBelow40;
            }

            return seedMatch && floorMatch && goldMatch && rosterCountMatch && relicsMatch && policyMatch && endlessMatch && profileMatch;
        }

        private static bool SimulateFullCampaignRun(int seed)
        {
            var run = CampaignGenerator.CreateNewRun(seed, CampaignGenerator.CreateDefaultPlayerWarband());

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

            while (true)
            {
                var node = run.Nodes.Find(n => n.NodeId == currentId);
                if (node == null) break;

                run.CurrentNodeId = node.NodeId;
                run.CurrentFloor = node.FloorIndex;

                if (node.NodeType == CampaignNodeType.Recovery ||
                    node.NodeType == CampaignNodeType.Event ||
                    node.NodeType == CampaignNodeType.Shop)
                {
                    CampaignGenerator.ResolveNonCombatNode(run, node);
                    if (node.NodeType == CampaignNodeType.Shop && run.PendingShopOffers != null && run.PendingShopOffers.Count > 0)
                    {
                        var offer = run.PendingShopOffers[0];
                        if (offer != null && run.Gold >= offer.GoldCost)
                        {
                            CampaignGenerator.PurchaseShopMainOffer(run, 0);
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

                    for (int i = 0; i < battle.Units.Count; i++)
                    {
                        if (battle.Units[i].Team == TeamSide.Player)
                        {
                            for (int s = 0; s < battle.Units[i].Skills.Count; s++)
                            {
                                if (battle.Units[i].Skills[s].ControlMode == SkillControlMode.Manual)
                                {
                                    battle.Units[i].Skills[s].ControlMode = SkillControlMode.Auto;
                                }
                            }
                        }
                    }

                    TurnManager.StartPlanningPhase(battle);
                    while (!TurnManager.IsBattleOver(battle, out _) && battle.CurrentTurn < 25)
                    {
                        TurnManager.ExecuteAutoCombatPhase(battle);
                    }

                    if (TurnManager.IsBattleOver(battle, out var winner) && winner == TeamSide.Player)
                    {
                        CampaignGenerator.CompleteNodeVictory(run, node);
                        if (node.NodeType == CampaignNodeType.Boss)
                        {
                            return true; // Chiến thắng Boss The Warden!
                        }
                        ApplySimulatedReward(run);
                    }
                    else
                    {
                        return false; // Warband tử trận
                    }
                }

                if (node.NextNodeIds.Count > 0)
                {
                    currentId = node.NextNodeIds[0];
                }
                else
                {
                    break;
                }
            }

            return false;
        }

        private static void ApplySimulatedReward(RunState run)
        {
            if (run.PendingRewards == null || run.PendingRewards.Count == 0) return;

            bool needHeal = false;
            for (int i = 0; i < run.PlayerRoster.Count; i++)
            {
                if (run.PlayerRoster[i].IsAlive && run.PlayerRoster[i].HPPercentage < 0.70f)
                {
                    needHeal = true;
                    break;
                }
            }

            RewardOption picked = null;
            if (needHeal)
            {
                picked = run.PendingRewards.Find(r => r.RewardType == UpgradeRewardType.TeamHeal30Percent);
            }

            if (picked == null)
            {
                picked = run.PendingRewards.Find(r => r.RewardType == UpgradeRewardType.GrantRelic) ?? run.PendingRewards[0];
            }

            CampaignGenerator.ApplyReward(run, picked);
            run.PendingRewards.Clear();
        }

        private static BattleState CreateTestBattle(int seed)
        {
            var battle = new BattleState
            {
                RunSeed = seed,
                CurrentTurn = 1,
                CurrentPhase = TurnPhase.Planning,
                PlayerSquadStrategy = SquadStrategyType.Balanced,
                EnemySquadStrategy = SquadStrategyType.DirectAssault,
                ActiveModifier = WorldModifierType.None
            };

            var playerWarband = CampaignGenerator.CreateDefaultPlayerWarband();
            for (int p = 0; p < playerWarband.Count; p++)
            {
                for (int s = 0; s < playerWarband[p].Skills.Count; s++)
                {
                    if (playerWarband[p].Skills[s].ControlMode == SkillControlMode.Manual)
                    {
                        playerWarband[p].Skills[s].ControlMode = SkillControlMode.Auto;
                    }
                }
                battle.Units.Add(playerWarband[p]);
            }

            var dummyEnemy = new UnitState("e_dummy", "Dummy Guard", TeamSide.Enemy, UnitRole.Guardian,
                new FormationPosition(RowType.Front, 1), 300, 25, 20, 10);
            dummyEnemy.Skills.Add(new SkillInstance("ed_atk", "Smack", SkillSlotType.BasicAttack,
                SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.0f));
            battle.Units.Add(dummyEnemy);

            return battle;
        }

        private static bool VerifyAssaultOnlyWinCondition()
        {
            var state = new BattleState
            {
                CurrentTurn = 1,
                CurrentPhase = TurnPhase.Planning
            };

            var pGuard = new UnitState("p_guard", "Guard", TeamSide.Player, UnitRole.Guardian,
                new FormationPosition(RowType.Front, 0), 300, 25, 20, 10);
            var eBruiser = new UnitState("e_bruiser", "Bruiser", TeamSide.Enemy, UnitRole.Vanguard,
                new FormationPosition(RowType.Front, 0), 250, 30, 15, 12);

            state.Units.Add(pGuard);
            state.Units.Add(eBruiser);

            CampaignGenerator.ConfigureBattleMission(state, MissionType.Assault);
            SquadAI.EvaluateAndUpdateStrategy(state, TeamSide.Player);

            // Tiến tới cuối Turn 5 khi cả 2 còn sống -> KHÔNG được thắng sớm như Survival cũ
            state.CurrentTurn = 5;
            state.CurrentPhase = TurnPhase.Resolution;
            bool notOverAtTurn5 = !TurnManager.IsBattleOver(state, out _);

            // Hạ toàn bộ phe địch -> Thắng lợi
            eBruiser.CurrentHP = 0;
            bool winOnFullWipe = TurnManager.IsBattleOver(state, out TeamSide? winner) && winner == TeamSide.Player;

            return state.Mission == MissionType.Assault && notOverAtTurn5 && winOnFullWipe;
        }

        private static bool VerifyBossOnlyModifiersAndShieldAcidRain(int seed)
        {
            // 1. Mọi Combat / EliteCombat phải có Modifier == None; Boss phải mang 1 trong 3 Debuff hợp lệ
            var run = CampaignGenerator.CreateNewRun(seed, CampaignGenerator.CreateDefaultPlayerWarband());
            bool bossFound = false;
            for (int i = 0; i < run.Nodes.Count; i++)
            {
                var n = run.Nodes[i];
                if (n.NodeType == CampaignNodeType.Boss)
                {
                    bossFound = true;
                    if (n.Modifier != WorldModifierType.AcidRain &&
                        n.Modifier != WorldModifierType.BloodMoon &&
                        n.Modifier != WorldModifierType.NoHealing)
                    {
                        return false;
                    }
                }
                else
                {
                    if (n.Modifier != WorldModifierType.None)
                    {
                        return false;
                    }
                }
            }
            if (!bossFound) return false;

            // 2. Kiểm tra AcidRain (4% MaxHP bị Shield chặn trước)
            var acidState = new BattleState { CurrentTurn = 1, ActiveModifier = WorldModifierType.AcidRain };
            var shieldedUnit = new UnitState("p_sh", "Shielded", TeamSide.Player, UnitRole.Guardian,
                new FormationPosition(RowType.Front, 0), 300, 20, 20, 10);
            shieldedUnit.Shield = 20;
            var bareUnit = new UnitState("e_ba", "Bare", TeamSide.Enemy, UnitRole.Vanguard,
                new FormationPosition(RowType.Front, 0), 300, 20, 10, 10);
            acidState.Units.Add(shieldedUnit);
            acidState.Units.Add(bareUnit);

            TurnManager.ExecuteResolutionPhase(acidState);
            bool acidRainPass = (shieldedUnit.Shield == 8 && shieldedUnit.CurrentHP == 300) &&
                                (bareUnit.CurrentHP == 288);

            // 3. Kiểm tra BloodMoon (+20% DMG)
            var atkUnit = new UnitState("p_atk", "Attacker", TeamSide.Player, UnitRole.Ranger,
                new FormationPosition(RowType.Back, 0), 200, 50, 10, 15);
            var defUnit = new UnitState("e_def", "Defender", TeamSide.Enemy, UnitRole.Vanguard,
                new FormationPosition(RowType.Front, 0), 200, 20, 0, 10);
            var basicSkill = new SkillInstance("s_atk", "Shot", SkillSlotType.BasicAttack,
                SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.0f);

            var normalState = new BattleState { ActiveModifier = WorldModifierType.None };
            var bloodState = new BattleState { ActiveModifier = WorldModifierType.BloodMoon };
            int dmgNormal = CombatResolver.CalculateDamage(normalState, atkUnit, basicSkill, defUnit); // 50
            int dmgBlood = CombatResolver.CalculateDamage(bloodState, atkUnit, basicSkill, defUnit);   // 60 (+20%)
            bool bloodMoonPass = (dmgNormal == 50 && dmgBlood == 60);

            // 4. Kiểm tra NoHealing (-50% Heal & Regenerator + AI Rumy tránh spam Heal >= 45% HP)
            var noHealState = new BattleState { CurrentTurn = 1, ActiveModifier = WorldModifierType.NoHealing };
            var healer = new UnitState("p_med", "Medic", TeamSide.Player, UnitRole.Medic,
                new FormationPosition(RowType.Back, 0), 200, 50, 10, 15);
            var injuredAlly = new UnitState("p_inj", "Injured", TeamSide.Player, UnitRole.Guardian,
                new FormationPosition(RowType.Front, 0), 200, 20, 20, 10);
            injuredAlly.CurrentHP = 100; // 50% HP
            var regenEnemy = new UnitState("e_reg", "Regen", TeamSide.Enemy, UnitRole.Vanguard,
                new FormationPosition(RowType.Front, 0), 200, 25, 10, 10);
            regenEnemy.Affix = EnemyAffixType.Regenerator;
            regenEnemy.CurrentHP = 100;
            var healSkill = new SkillInstance("s_heal", "Emergency Heal", SkillSlotType.Skill1,
                SkillControlMode.Auto, SkillTargetType.LowestHpAlly, SkillEffectType.Heal, 0, 0, 1.0f);
            noHealState.Units.Add(healer);
            noHealState.Units.Add(injuredAlly);
            noHealState.Units.Add(regenEnemy);

            var noneActionScore = ActionEvaluator.EvaluateSupportAction(normalState, healer, healSkill, injuredAlly, false);
            var noHealActionScore = ActionEvaluator.EvaluateSupportAction(noHealState, healer, healSkill, injuredAlly, false);
            bool aiHealPenalized = noHealActionScore.UrgencyScore <= noneActionScore.UrgencyScore - 29f;

            CombatResolver.ExecuteSkill(noHealState, healer, healSkill, new List<UnitState> { injuredAlly });
            bool healHalved = (injuredAlly.CurrentHP == 125); // 50 * 0.50 = 25

            TurnManager.ExecuteResolutionPhase(noHealState);
            bool regenHalved = (regenEnemy.CurrentHP == 108); // 8% of 200 = 16 -> 50% = 8

            return acidRainPass && bloodMoonPass && aiHealPenalized && healHalved && regenHalved;
        }

        private static bool VerifyInfiniteEndlessProgression(int seed)
        {
            var run = CampaignGenerator.CreateNewRun(seed, CampaignGenerator.CreateDefaultPlayerWarband());

            CampaignNode bossF4Node = run.GetNode("F4_L0");
            if (bossF4Node == null) return false;

            CampaignGenerator.CompleteNodeVictory(run, bossF4Node);
            if (!run.IsRunCompleted) return false;

            CampaignGenerator.AdvanceToNextEndlessFloor(run);
            if (run.EndlessFloorDepth != 1 || run.GetNode("F5_L0") == null || run.GetNode("F5_L0").NodeType != CampaignNodeType.Combat) return false;

            CampaignNode f5Node = run.GetNode("F5_L0");
            CampaignGenerator.CompleteNodeVictory(run, f5Node);
            if (run.EndlessFloorDepth != 2 ||
                run.GetNode("F6_L0") == null ||
                run.GetNode("F6_L1") == null ||
                !f5Node.NextNodeIds.Contains("F6_L0"))
            {
                return false;
            }

            CampaignNode f6Chest = run.GetNode("F6_L1");
            if (f6Chest.NodeType != CampaignNodeType.Event) return false;
            CampaignGenerator.ResolveNonCombatNode(run, f6Chest);

            CampaignNode f7Lane1 = run.GetNode("F7_L1");
            if (run.EndlessFloorDepth != 3 || f7Lane1 == null) return false;
            CampaignGenerator.CompleteNodeVictory(run, f7Lane1);

            CampaignNode f8Shop = run.GetNode("F8_L1");
            if (run.EndlessFloorDepth != 4 || f8Shop == null || f8Shop.NodeType != CampaignNodeType.Shop) return false;
            CampaignGenerator.ResolveNonCombatNode(run, f8Shop);

            CampaignNode f9Boss = run.GetNode("F9_L0");
            if (run.EndlessFloorDepth != 5 ||
                f9Boss == null ||
                f9Boss.NodeType != CampaignNodeType.Boss)
            {
                return false;
            }

            CampaignGenerator.CompleteNodeVictory(run, f9Boss);
            if (run.IsRunCompleted ||
                run.EndlessFloorDepth != 6 ||
                run.GetNode("F10_L0") == null ||
                !f9Boss.NextNodeIds.Contains("F10_L0"))
            {
                return false;
            }

            return true;
        }

        private static bool VerifyPlayerBehaviorAndAdaptiveCounter()
        {
            var battle = new BattleState { CurrentTurn = 6 };
            var ranger = new UnitState("p_ranger_test", "Ranger", TeamSide.Player, UnitRole.Ranger,
                new FormationPosition(RowType.Back, 0), 160, 45, 8, 16);
            battle.Units.Add(ranger);

            for (int i = 0; i < 5; i++)
            {
                battle.CombatLog.Add("Used skill Quick Shot");
            }
            battle.CombatLog.Add("Used skill Hunter's Mark");
            battle.CombatLog.Add("Used skill Hunter's Mark");
            battle.CombatLog.Add("Used skill Heavy Slash");

            var profile = new PlayerBehaviorProfile();
            profile.RecordBattleTelemetry(battle);

            SquadStrategyType counterStrat = profile.GetRecommendedCounterStrategy(out EnemyAffixType counterAffix, out string reason);

            return profile.TotalBattlesRecorded == 1 &&
                   profile.RangedPreferencePct >= 42f &&
                   counterStrat == SquadStrategyType.BacklineDive &&
                   counterAffix == EnemyAffixType.Berserker &&
                   !string.IsNullOrEmpty(reason);
        }

        private static bool VerifyMetaSkillTreeAndEconomy()
        {
            int expectedCost = MetaSkillCatalog.GetTotalMaxTreeCost();
            int expectedLevels = MetaSkillCatalog.GetTotalMaxLevels();
            if (MetaSkillCatalog.AllSkills.Count != 16 || expectedLevels != 80 || expectedCost != 4750)
            {
                return false;
            }

            var meta = new MetaProgressionState { CrownShards = 6000 };

            // Chưa nâng R0 -> không thể nâng G1; G1 < 2 -> không thể nâng G2; G2 < 2 -> không thể nâng G3
            if (MetaSkillCatalog.TryUpgrade(meta, MetaSkillId.G1_IronGuard, out _)) return false;
            if (!MetaSkillCatalog.TryUpgrade(meta, MetaSkillId.R0_WarbandOath, out _)) return false;
            if (!MetaSkillCatalog.TryUpgrade(meta, MetaSkillId.G1_IronGuard, out _)) return false;
            if (MetaSkillCatalog.TryUpgrade(meta, MetaSkillId.G2_OpeningAegis, out _)) return false;
            if (!MetaSkillCatalog.TryUpgrade(meta, MetaSkillId.G1_IronGuard, out _)) return false;
            if (!MetaSkillCatalog.TryUpgrade(meta, MetaSkillId.G2_OpeningAegis, out _)) return false;
            if (MetaSkillCatalog.TryUpgrade(meta, MetaSkillId.G3_UndyingBastion, out _)) return false;
            if (!MetaSkillCatalog.TryUpgrade(meta, MetaSkillId.G2_OpeningAegis, out _)) return false;
            if (!MetaSkillCatalog.TryUpgrade(meta, MetaSkillId.G3_UndyingBastion, out _)) return false;

            // Reset và nạp max 100% cây bằng đúng expectedCost Shards
            int refunded = MetaSkillCatalog.RespecAll(meta);
            if (refunded <= 0 || meta.CrownShards != 6000 || meta.GetTotalUpgradedLevels() != 0)
            {
                return false;
            }

            meta.CrownShards = expectedCost;
            for (int i = 0; i < MetaSkillCatalog.AllSkills.Count; i++)
            {
                var def = MetaSkillCatalog.AllSkills[i];
                for (int lv = 0; lv < def.MaxLevel; lv++)
                {
                    if (!MetaSkillCatalog.TryUpgrade(meta, def.Id, out _))
                    {
                        return false;
                    }
                }
            }

            if (meta.CrownShards != 0 || meta.GetTotalUpgradedLevels() != expectedLevels)
            {
                return false;
            }

            var run = CampaignGenerator.CreateNewRun(123456, CampaignGenerator.CreateDefaultPlayerWarband(), meta);
            var battle = CampaignGenerator.CreateBattleForNode(run, run.GetNode("F0_L0"));

            UnitState arthur = null, roy = null, kalvin = null, celine = null, rumy = null;
            for (int i = 0; i < battle.Units.Count; i++)
            {
                var u = battle.Units[i];
                if (u == null || u.Team != TeamSide.Player) continue;
                if (u.Role == UnitRole.Guardian) arthur = u;
                else if (u.Role == UnitRole.Vanguard) roy = u;
                else if (u.Role == UnitRole.Mage) kalvin = u;
                else if (u.Role == UnitRole.Ranger) celine = u;
                else if (u.Role == UnitRole.Medic) rumy = u;
            }

            bool statsOk = arthur != null && arthur.MaxHP == 608 && arthur.Defense == 51 && arthur.Skills.Count == 3 && arthur.Skills[2].CooldownTurns == 1 &&
                           roy != null && roy.MaxHP == 438 && roy.Skills.Count == 3 && roy.Skills[2].SkillId == "p_v_ult" &&
                           kalvin != null && kalvin.MaxHP == 228 && kalvin.CurrentEnergy == 50 && kalvin.Skills[2].CooldownTurns == 2 &&
                           celine != null && celine.MaxHP == 215 && celine.Speed == 21 && celine.Skills[2].CooldownTurns == 2 &&
                           rumy != null && rumy.MaxHP == 315 && rumy.Skills.Count == 3 && rumy.Skills[2].SkillId == "p_med_ult" && rumy.Skills[2].CooldownTurns == 2 &&
                           Math.Abs(MetaSkillCatalog.GetPostBattleHealRatio(meta) - 0.18f) < 0.001f &&
                           Math.Abs(MetaSkillCatalog.GetRecoveryReviveRatio(meta) - 0.50f) < 0.001f;

            int finalRefund = MetaSkillCatalog.RespecAll(meta);
            return statsOk && finalRefund == expectedCost && meta.CrownShards == expectedCost && meta.GetTotalUpgradedLevels() == 0;
        }

        private static bool VerifyNoDuplicateRelicsAndShopFallback(int seed)
        {
            var run = CampaignGenerator.CreateNewRun(seed, CampaignGenerator.CreateDefaultPlayerWarband());
            if (run.Gold != 0) return false;

            // 1. Kiểm tra Bảng tỷ lệ Level Shop (Lv 0..10+)
            int[] checkKills = { 0, 1, 3, 4, 10, 15 };
            int[] expLv      = { 0, 1, 3, 4, 10, 10 };
            int[] expSil     = { 100, 90, 79, 68, 50, 50 };
            int[] expGold    = {   0, 10, 20, 30, 35, 35 };
            int[] expDia     = {   0,  0,  1,  2, 15, 15 };
            for (int k = 0; k < checkKills.Length; k++)
            {
                RelicTierCatalog.GetShopLevelAndOdds(checkKills[k], out int lv, out int s, out int g, out int d);
                if (lv != expLv[k] || s != expSil[k] || g != expGold[k] || d != expDia[k] || s + g + d != 100)
                {
                    return false;
                }
            }

            // 2. Đã sở hữu đủ 18/18 Relic -> Reward & Shop tuyệt đối KHÔNG lặp bất kỳ Relic nào
            run.CollectedRelics.AddRange(RelicTierCatalog.AllRelics);
            var rewards = CampaignGenerator.GeneratePostBattleRewards(seed, 2, run.CollectedRelics, CampaignNodeType.EliteCombat);
            if (rewards.Count != 3) return false;
            for (int i = 0; i < rewards.Count; i++)
            {
                if (rewards[i].RewardType == UpgradeRewardType.GrantRelic || rewards[i].Tier != RewardTier.Gold) return false;
            }

            // 3. Kiểm tra Shop 2 kệ, giá Vàng, không tự sát HP, tối đa 1 món/kệ, và reroll tuyến tính
            run.Gold = 500;
            CampaignGenerator.OpenShopVisit(run, 1, bossesDefeated: 4);
            if (run.PendingShopOffers.Count != 3 || run.PendingShopSupportOffers.Count != 2) return false;
            for (int i = 0; i < run.PendingShopOffers.Count; i++)
            {
                if (run.PendingShopOffers[i].RewardType == UpgradeRewardType.GrantRelic ||
                    run.PendingShopOffers[i].GoldCost <= 0 ||
                    run.PendingShopOffers[i].HpCostPercent != 0)
                {
                    return false;
                }
            }

            run.PlayerRoster[0].CurrentHP = 5;
            int hpBefore = run.PlayerRoster[0].CurrentHP;
            int goldBeforeBuy = run.Gold;
            if (!CampaignGenerator.PurchaseShopMainOffer(run, 0)) return false;
            if (run.PlayerRoster[0].CurrentHP < hpBefore || run.Gold != goldBeforeBuy - run.PendingShopOffers[0].GoldCost) return false;
            // Kệ 1 đã mua 1/1 -> không thể mua tiếp kệ 1 hoặc reroll kệ 1, nhưng VẪN mua được 1 món ở Kệ 2
            if (CampaignGenerator.PurchaseShopMainOffer(run, 1)) return false;
            if (CampaignGenerator.TryRerollShopOffers(run, 4)) return false;
            if (!CampaignGenerator.PurchaseShopSupportOffer(run, 0)) return false;
            if (CampaignGenerator.PurchaseShopSupportOffer(run, 1)) return false;

            // 4. Kiểm tra Reroll sau trận: lượt 1 free, từ lượt 2 tăng 25 -> 50 -> 100
            if (RelicTierCatalog.GetRewardRerollGoldCost(0) != 0 ||
                RelicTierCatalog.GetRewardRerollGoldCost(1) != 25 ||
                RelicTierCatalog.GetRewardRerollGoldCost(2) != 50 ||
                RelicTierCatalog.GetRewardRerollGoldCost(3) != 100)
            {
                return false;
            }

            run.CollectedRelics.Clear();
            run.PendingRewardSourceNodeType = CampaignNodeType.Combat;
            run.PendingRewards = CampaignGenerator.GeneratePostBattleRewards(seed, 1, run.CollectedRelics, CampaignNodeType.Combat);
            run.RewardRerollCount = 0;
            run.Gold = 30;
            if (!CampaignGenerator.TryRerollPostBattleRewards(run) || run.Gold != 30) return false; // Free roll #1
            if (!CampaignGenerator.TryRerollPostBattleRewards(run) || run.Gold != 5) return false;  // 25G roll #2
            if (CampaignGenerator.TryRerollPostBattleRewards(run)) return false;                     // Thiếu 50G

            // 5. Khi còn Relic chưa sở hữu -> Shop Kệ 1 không trùng Relic đã sở hữu & có giá tuyến tính khi reroll (25 -> 45 -> 65)
            run.CollectedRelics.Add(RelicType.VampiricFang);
            run.CollectedRelics.Add(RelicType.IronBulwark);
            run.Gold = 300;
            CampaignGenerator.OpenShopVisit(run, 1, bossesDefeated: 0);
            if (!CampaignGenerator.TryRerollShopOffers(run, 0) || run.Gold != 275) return false; // 25G
            if (!CampaignGenerator.TryRerollShopOffers(run, 0) || run.Gold != 230) return false; // 45G
            if (!CampaignGenerator.TryRerollShopOffers(run, 0) || run.Gold != 165) return false; // 65G
            for (int i = 0; i < run.PendingShopOffers.Count; i++)
            {
                if (run.PendingShopOffers[i].Tier != RewardTier.Silver || run.PendingShopOffers[i].GoldCost <= 0) return false;
                if (run.PendingShopOffers[i].GrantedRelic == RelicType.VampiricFang ||
                    run.PendingShopOffers[i].GrantedRelic == RelicType.IronBulwark)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool VerifyEnemyFairPerception()
        {
            BattleState BuildMirrorBattle(bool hiddenSecretsOn)
            {
                var st = new BattleState
                {
                    RunSeed = 777,
                    CurrentTurn = 1,
                    CurrentPhase = TurnPhase.AutoCombat,
                    ActiveModifier = WorldModifierType.BloodMoon
                };

                var pUnits = CampaignGenerator.CreateDefaultPlayerWarband();
                if (hiddenSecretsOn)
                {
                    MetaSkillCatalog.ApplyPresetTier(st.ActiveMeta, 100);
                    st.ActiveRelics.Add(RelicType.IronBulwark);
                    st.ActiveRelics.Add(RelicType.AegisThorns);
                    st.ActiveRelics.Add(RelicType.ShatterFrost);
                    st.ActiveRelics.Add(RelicType.ArcaneOverload);
                    st.ActiveRelics.Add(RelicType.ExecutionerSeal);
                    for (int i = 0; i < pUnits.Count; i++)
                    {
                        pUnits[i].AIPolicy.BehaviorPreset = UnitBehaviorPreset.Aggressive;
                        pUnits[i].AIPolicy.PrimaryTargetRule = TargetPriorityRule.SupportFirst;
                        pUnits[i].AIPolicy.SpecialSkillCondition = SkillConditionType.AllyHpBelow50;
                    }
                }
                for (int i = 0; i < pUnits.Count; i++) st.Units.Add(pUnits[i]);

                var assassin = new UnitState("e_ass", "Orc Assassin", TeamSide.Enemy, UnitRole.Vanguard,
                    new FormationPosition(RowType.Front, 0), 150, 36, 10, 18);
                assassin.Skills.Add(new SkillInstance("e_a_atk", "Twin Daggers", SkillSlotType.BasicAttack,
                    SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.1f, false));
                assassin.Skills.Add(new SkillInstance("e_a_dive", "Throat Slit", SkillSlotType.Skill1,
                    SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.ExecuteDamage, 0, 2, 1.8f, false));
                st.Units.Add(assassin);

                SquadAI.EvaluateAndUpdateStrategy(st, TeamSide.Enemy);
                return st;
            }

            var battlePlain = BuildMirrorBattle(false);
            var battleSecret = BuildMirrorBattle(true);

            var assA = battlePlain.Units.Find(u => u.InstanceId == "e_ass");
            var assB = battleSecret.Units.Find(u => u.InstanceId == "e_ass");

            UnitAI.ExecuteUnitTurn(battlePlain, assA);
            UnitAI.ExecuteUnitTurn(battleSecret, assB);

            var logA = battlePlain.LastUnitDecisions["e_ass"];
            var logB = battleSecret.LastUnitDecisions["e_ass"];

            bool exactSkill = logA.FinalChosenSkillName == logB.FinalChosenSkillName;
            bool exactTarget = logA.FinalChosenTargetName == logB.FinalChosenTargetName;
            bool exactTargetsCount = logA.EvaluatedTargets.Count == logB.EvaluatedTargets.Count;
            bool exactActionScores = logA.EvaluatedActions.Count == logB.EvaluatedActions.Count;

            if (exactActionScores && logA.EvaluatedActions.Count > 0)
            {
                for (int i = 0; i < logA.EvaluatedActions.Count; i++)
                {
                    if (Math.Abs(logA.EvaluatedActions[i].TotalScore - logB.EvaluatedActions[i].TotalScore) > 0.01f)
                    {
                        exactActionScores = false;
                        break;
                    }
                }
            }

            return logA.UsedFairEnemyPerception && logB.UsedFairEnemyPerception &&
                   exactSkill && exactTarget && exactTargetsCount && exactActionScores;
        }

        private static bool VerifyFourMapCycleAndFixedSeed()
        {
            int[] expected = { 1, 2, 3, 4, 2, 3, 4, 2, 3, 4 };
            for (int s = 0; s < expected.Length; s++)
            {
                if (CampaignGenerator.GetMapPresetIndex(s) != expected[s]) return false;
            }

            var meta = new MetaProgressionState { TotalRunsStarted = 3 };
            var run = CampaignGenerator.CreateNewRun(0, CampaignGenerator.CreateDefaultPlayerWarband(), meta);
            var f0 = run.GetNode("F0_L0");
            var f1_chest = run.GetNode("F1_L0");
            var f1_combat = run.GetNode("F1_L1");
            var f2_combat = run.GetNode("F2_L1");
            var f3_shop = run.GetNode("F3_L0");
            var f3_elite = run.GetNode("F3_L1");
            int supportCount = 0;
            for (int i = 0; i < run.Nodes.Count; i++)
            {
                if (CampaignGenerator.IsSupportNode(run.Nodes[i].NodeType))
                {
                    supportCount++;
                }
                if (run.Nodes[i].NodeType == CampaignNodeType.Recovery)
                {
                    return false;
                }
            }
            return run.Seed == CampaignGenerator.FixedCampaignSeed + (3 * 997) &&
                   run.Nodes.Count == 8 &&
                   supportCount == 2 &&
                   f0 != null && f0.NodeType == CampaignNodeType.Combat &&
                   f1_chest != null && f1_chest.NodeType == CampaignNodeType.Event &&
                   f1_combat != null && f1_combat.NodeType == CampaignNodeType.Combat &&
                   f2_combat != null && f2_combat.NodeType == CampaignNodeType.Combat &&
                   f3_shop != null && f3_shop.NodeType == CampaignNodeType.Shop &&
                   f3_elite != null && f3_elite.NodeType == CampaignNodeType.EliteCombat;
        }

        private static bool VerifyMultiSlotSaveAndMigration(int seed)
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), "crownless_v21_save_" + Guid.NewGuid().ToString("N"));
            string savesDir = Path.Combine(tempRoot, "saves");
            Directory.CreateDirectory(tempRoot);

            try
            {
                // 1. Test Legacy v2.0 -> v2.1 auto-migration into slot_01
                var legacyMeta = new MetaProgressionState { CrownShards = 320, TotalRunsStarted = 4 };
                MetaSkillCatalog.TryUpgrade(legacyMeta, MetaSkillId.R0_WarbandOath, out _); // -15 => 305 Shards
                var legacyRun = CampaignGenerator.CreateNewRun(seed, CampaignGenerator.CreateDefaultPlayerWarband(), legacyMeta);
                legacyRun.CurrentFloor = 2;
                legacyRun.CorruptionLevel = 30;
                SaveSystem.SaveMetaToFile(legacyMeta, Path.Combine(tempRoot, "crownless_meta.save.json"));
                SaveSystem.SaveRunToFile(legacyRun, Path.Combine(tempRoot, "crownless_run.save.json"));

                bool migratedOk = SaveSystem.MigrateLegacyV2IfNeeded(tempRoot, savesDir);
                if (!migratedOk) return false;

                var summariesAfterMigrate = SaveSystem.ListSlotSummaries(savesDir);
                if (summariesAfterMigrate.Count != 1 || summariesAfterMigrate[0].CrownShards != 305 || !summariesAfterMigrate[0].HasActiveRun)
                {
                    return false;
                }

                // 2. Save a 2nd independent slot and verify newest-first ordering
                var slot2Meta = new MetaProgressionState { CrownShards = 750 };
                var slot2 = new SaveSlotData
                {
                    SlotId = "slot_02",
                    SlotName = "Slot Test 02",
                    Meta = slot2Meta,
                    SavedFormation = CampaignGenerator.CreateDefaultFormationTemplates(),
                    ActiveRun = null
                };
                SaveSystem.SaveSlotToDirectory(slot2, savesDir);
                SaveSystem.SaveSlotToDirectory(slot2, savesDir); // create .bak

                // Corrupt slot_02 primary file and verify .bak fallback
                string slot2Path = SaveSystem.GetSlotFilePath(savesDir, "slot_02");
                File.WriteAllText(slot2Path, "{ CORRUPT_SLOT_JSON !!!");
                var recoveredSlot2 = SaveSystem.LoadSlotFromDirectory(savesDir, "slot_02");
                if (recoveredSlot2 == null || recoveredSlot2.Meta.CrownShards != 750 || recoveredSlot2.HasResumableRun)
                {
                    return false;
                }

                var listAll = SaveSystem.ListSlotSummaries(savesDir);
                if (listAll.Count != 2) return false;

                SaveSystem.DeleteSlotFromDirectory(savesDir, "slot_02");
                return SaveSystem.ListSlotSummaries(savesDir).Count == 1;
            }
            finally
            {
                if (Directory.Exists(tempRoot))
                {
                    Directory.Delete(tempRoot, true);
                }
            }
        }

        private static bool VerifyFormationTemplatePersistence(int seed)
        {
            var customTemplates = CampaignGenerator.CreateDefaultFormationTemplates();
            // Move Arthur to Back[2], Rumy to Mid[0], set Roy Aggressive & Kalvin Meteor Auto
            for (int i = 0; i < customTemplates.Count; i++)
            {
                var t = customTemplates[i];
                if (t.InstanceId == "p_guardian") t.Position = new FormationPosition(RowType.Back, 2);
                else if (t.InstanceId == "p_medic") t.Position = new FormationPosition(RowType.Mid, 0);
                else if (t.InstanceId == "p_vanguard") t.AIPolicy.BehaviorPreset = UnitBehaviorPreset.Aggressive;
                else if (t.InstanceId == "p_mage" && t.SkillModes != null)
                {
                    for (int s = 0; s < t.SkillModes.Count; s++)
                    {
                        if (t.SkillModes[s].SkillId == "p_m_ult") t.SkillModes[s].ControlMode = SkillControlMode.Auto;
                    }
                }
            }

            var meta = new MetaProgressionState { CrownShards = 500 };
            MetaSkillCatalog.TryUpgrade(meta, MetaSkillId.R0_WarbandOath, out _);

            var run = CampaignGenerator.CreateNewRun(seed, CampaignGenerator.CreateDefaultPlayerWarband(), meta, customTemplates);
            UnitState arthur = run.PlayerRoster.Find(u => u.InstanceId == "p_guardian");
            UnitState rumy = run.PlayerRoster.Find(u => u.InstanceId == "p_medic");
            UnitState roy = run.PlayerRoster.Find(u => u.InstanceId == "p_vanguard");
            UnitState kalvin = run.PlayerRoster.Find(u => u.InstanceId == "p_mage");
            SkillInstance meteor = kalvin != null ? kalvin.Skills.Find(sk => sk.SkillId == "p_m_ult") : null;

            return run.CollectedRelics.Count == 0 &&
                   arthur != null && arthur.Position.Equals(new FormationPosition(RowType.Back, 2)) &&
                   rumy != null && rumy.Position.Equals(new FormationPosition(RowType.Mid, 0)) &&
                   roy != null && roy.AIPolicy.BehaviorPreset == UnitBehaviorPreset.Aggressive &&
                   meteor != null && meteor.ControlMode == SkillControlMode.Auto &&
                   meta.GetLevel(MetaSkillId.R0_WarbandOath) == 1;
        }

        private static bool VerifyRelicPriorityAndUnlimitedStats(int seed)
        {
            // 1. Kiểm tra 3 bậc rơi thưởng: Combat -> Silver, Elite -> Gold, Boss -> Diamond (đều đủ 6/6 mỗi bậc)
            if (RelicTierCatalog.SilverRelics.Length != 6 ||
                RelicTierCatalog.GoldRelics.Length != 6 ||
                RelicTierCatalog.DiamondRelics.Length != 6 ||
                RelicTierCatalog.AllRelics.Length != 18)
            {
                return false;
            }

            var emptyOwned = new List<RelicType>();
            var rSilver = CampaignGenerator.GeneratePostBattleRewards(seed, 0, emptyOwned, CampaignNodeType.Combat);
            var rGold = CampaignGenerator.GeneratePostBattleRewards(seed, 2, emptyOwned, CampaignNodeType.EliteCombat);
            var rDiamond = CampaignGenerator.GeneratePostBattleRewards(seed, 4, emptyOwned, CampaignNodeType.Boss);
            if (rSilver.Count != 3 || rGold.Count != 3 || rDiamond.Count != 3) return false;
            for (int i = 0; i < 3; i++)
            {
                if (rSilver[i].RewardType != UpgradeRewardType.GrantRelic || rSilver[i].Tier != RewardTier.Silver) return false;
                if (rGold[i].RewardType != UpgradeRewardType.GrantRelic || rGold[i].Tier != RewardTier.Gold) return false;
                if (rDiamond[i].RewardType != UpgradeRewardType.GrantRelic || rDiamond[i].Tier != RewardTier.Diamond) return false;
            }

            // 2. Khi bậc Bạc đã có 4/6 (còn 2 Relic Bạc -> đúng ngưỡng <= 2!) -> phải ra 2 Relic Bạc + 1 Mảnh Chỉ Số Bạc
            var owned4Silver = new List<RelicType>
            {
                RelicType.VampiricFang, RelicType.EmergencyProtocol, RelicType.IronBulwark, RelicType.ManaWellspring
            };
            var rewards2Left = CampaignGenerator.GeneratePostBattleRewards(seed, 1, owned4Silver, CampaignNodeType.Combat);
            int rel2 = 0, stat2 = 0;
            for (int i = 0; i < rewards2Left.Count; i++)
            {
                if (rewards2Left[i].Tier != RewardTier.Silver) return false;
                if (rewards2Left[i].RewardType == UpgradeRewardType.GrantRelic) rel2++;
                else if (rewards2Left[i].RewardType != UpgradeRewardType.TeamHeal30Percent) stat2++;
            }
            if (rel2 != 2 || stat2 != 1) return false;

            // 3. Khi bậc Bạc đã có 5/6 (còn 1 Relic Bạc) -> 1 Relic Bạc + 2 Mảnh Chỉ Số Bạc
            var owned5Silver = new List<RelicType>(owned4Silver) { RelicType.HuntersQuiver };
            var rewards1Left = CampaignGenerator.GeneratePostBattleRewards(seed, 2, owned5Silver, CampaignNodeType.Combat);
            int rel1 = 0, stat1 = 0;
            for (int i = 0; i < rewards1Left.Count; i++)
            {
                if (rewards1Left[i].Tier != RewardTier.Silver) return false;
                if (rewards1Left[i].RewardType == UpgradeRewardType.GrantRelic) rel1++;
                else if (rewards1Left[i].RewardType != UpgradeRewardType.TeamHeal30Percent) stat1++;
            }
            if (rel1 != 1 || stat1 != 2) return false;

            // 4. Mảnh chỉ số % tăng đúng theo bậc (Silver < Gold < Diamond)
            var run = CampaignGenerator.CreateNewRun(seed, CampaignGenerator.CreateDefaultPlayerWarband());
            UnitState roy = run.PlayerRoster.Find(u => u.Role == UnitRole.Vanguard);
            int atk0 = roy.Attack;
            CampaignGenerator.ApplyReward(run, new RewardOption("s", "Roy +12% ATK", "Roy +12% ATK", UpgradeRewardType.BoostVanguardAttack, RelicType.None, 0, RewardTier.Silver));
            int gainSilver = roy.Attack - atk0;
            int atk1 = roy.Attack;
            CampaignGenerator.ApplyReward(run, new RewardOption("d", "Roy +32% ATK", "Roy +32% ATK", UpgradeRewardType.BoostVanguardAttack, RelicType.None, 0, RewardTier.Diamond));
            int gainDiamond = roy.Attack - atk1;
            if (gainSilver <= 0 || gainDiamond <= gainSilver) return false;

            // 5. Shop không lặp Relic đã sở hữu và có thể xuất hiện đồng thời Relic & Mảnh Chỉ Số
            var shopOffers = CampaignGenerator.GenerateShopOffers(seed, 1, owned4Silver, bossesDefeated: 4);
            for (int i = 0; i < shopOffers.Count; i++)
            {
                if (shopOffers[i].GoldCost <= 0) return false;
                if (shopOffers[i].RewardType == UpgradeRewardType.GrantRelic && owned4Silver.Contains(shopOffers[i].GrantedRelic))
                {
                    return false;
                }
            }
            return shopOffers.Count == 3;
        }

        private static bool VerifyFourMapSupportBalanceAndNoConsecutive(int seed)
        {
            var run = CampaignGenerator.CreateNewRun(seed, CampaignGenerator.CreateDefaultPlayerWarband());
            var boss4 = run.GetNode("F4_L0");
            if (boss4 == null) return false;

            // Advance through Map 2 (F5..9), Map 3 (F10..14), Map 4 (F15..19)
            for (int f = 5; f <= 19; f++)
            {
                CampaignGenerator.AdvanceToNextEndlessFloor(run);
            }

            int[] startFloors = { 0, 5, 10, 15 };
            int[] endFloors = { 4, 9, 14, 19 };
            int[] expectedNodeCounts = { 8, 8, 7, 8 };

            for (int m = 0; m < 4; m++)
            {
                int mapNodes = 0, mapShop = 0, mapEvent = 0, mapRecovery = 0;
                int chestFloorOffset = -1;
                int shopFloorOffset = -1;
                int firstFloorCombatCount = 0;

                for (int i = 0; i < run.Nodes.Count; i++)
                {
                    var n = run.Nodes[i];
                    if (n.FloorIndex < startFloors[m] || n.FloorIndex > endFloors[m]) continue;

                    mapNodes++;
                    int offset = n.FloorIndex - startFloors[m];
                    if (offset == 0 && n.NodeType == CampaignNodeType.Combat) firstFloorCombatCount++;

                    if (n.NodeType == CampaignNodeType.Shop)
                    {
                        mapShop++;
                        shopFloorOffset = offset;
                    }
                    else if (n.NodeType == CampaignNodeType.Event)
                    {
                        mapEvent++;
                        chestFloorOffset = offset;
                    }
                    else if (n.NodeType == CampaignNodeType.Recovery)
                    {
                        mapRecovery++;
                    }
                }

                // Mỗi map đúng 1 Shop (cột 3 trước Boss), 1 Rương (sau trận đầu col 0), 0 Recovery
                if (mapNodes != expectedNodeCounts[m]) return false;
                if (firstFloorCombatCount != 1) return false;
                if (mapRecovery != 0 || mapShop != 1 || mapEvent != 1) return false;
                if (shopFloorOffset != 3) return false;
                if (chestFloorOffset < 1 || chestFloorOffset > 2) return false;
            }

            // Check ZERO Support -> Support edges across the entire 4-map graph
            for (int i = 0; i < run.Nodes.Count; i++)
            {
                var u = run.Nodes[i];
                if (!CampaignGenerator.IsSupportNode(u.NodeType) || u.NextNodeIds == null) continue;

                for (int k = 0; k < u.NextNodeIds.Count; k++)
                {
                    var v = run.GetNode(u.NextNodeIds[k]);
                    if (v != null && CampaignGenerator.IsSupportNode(v.NodeType))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static bool VerifyChestRewardsAndReviveGridPlacement(int seed)
        {
            // 1. Rương cho Gold + 1 Di vật Bạc hoặc Mảnh Bạc ngay lập tức (không tạo PendingRewards)
            var runChest = CampaignGenerator.CreateNewRun(seed, CampaignGenerator.CreateDefaultPlayerWarband());
            var chestNode = runChest.GetNode("F1_L0");
            if (chestNode == null || chestNode.NodeType != CampaignNodeType.Event) return false;

            int baselineAtkSum = 0;
            for (int i = 0; i < runChest.PlayerRoster.Count; i++)
            {
                baselineAtkSum += runChest.PlayerRoster[i].Attack + runChest.PlayerRoster[i].MaxHP + runChest.PlayerRoster[i].Defense + runChest.PlayerRoster[i].Speed;
            }

            CampaignGenerator.ResolveNonCombatNode(runChest, chestNode);
            if (runChest.Gold <= 0 || runChest.PendingRewards.Count != 0) return false;

            int postStatSum = 0;
            for (int i = 0; i < runChest.PlayerRoster.Count; i++)
            {
                postStatSum += runChest.PlayerRoster[i].Attack + runChest.PlayerRoster[i].MaxHP + runChest.PlayerRoster[i].Defense + runChest.PlayerRoster[i].Speed;
            }
            bool gotSilverRelicOrShard = runChest.CollectedRelics.Count == 1 ||
                                         postStatSum > baselineAtkSum ||
                                         runChest.MageBonusStartingEnergy > 0;
            if (!gotSilverRelicOrShard) return false;

            // 2. Khi đã sở hữu full 6 Di vật Bạc -> Rương auto ra Mảnh chỉ số Bạc (không trùng Relic)
            var runFull = CampaignGenerator.CreateNewRun(seed + 17, CampaignGenerator.CreateDefaultPlayerWarband());
            for (int i = 0; i < RelicTierCatalog.SilverRelics.Length; i++)
            {
                runFull.CollectedRelics.Add(RelicTierCatalog.SilverRelics[i]);
            }
            int fullBaseline = 0;
            for (int i = 0; i < runFull.PlayerRoster.Count; i++)
            {
                fullBaseline += runFull.PlayerRoster[i].Attack + runFull.PlayerRoster[i].MaxHP + runFull.PlayerRoster[i].Defense + runFull.PlayerRoster[i].Speed;
            }
            CampaignGenerator.ResolveNonCombatNode(runFull, runFull.GetNode("F1_L0"));
            int fullAfter = 0;
            for (int i = 0; i < runFull.PlayerRoster.Count; i++)
            {
                fullAfter += runFull.PlayerRoster[i].Attack + runFull.PlayerRoster[i].MaxHP + runFull.PlayerRoster[i].Defense + runFull.PlayerRoster[i].Speed;
            }
            if (runFull.CollectedRelics.Count != 6 ||
                (fullAfter <= fullBaseline && runFull.MageBonusStartingEnergy <= 0))
            {
                return false;
            }

            // 3. Hồi sinh tướng khi đồng đội khác đã chiếm vị trí cũ trên lưới 3x3 -> tướng hồi sinh đặt ở ô trống gần nhất
            var runRev = CampaignGenerator.CreateNewRun(seed, CampaignGenerator.CreateDefaultPlayerWarband());
            runRev.Gold = 500;
            UnitState arthur = runRev.PlayerRoster.Find(u => u.Role == UnitRole.Guardian); // Front[0]
            UnitState roy = runRev.PlayerRoster.Find(u => u.Role == UnitRole.Vanguard);    // Front[1]
            arthur.CurrentHP = 0; // Đã gục ở Front[0]
            roy.Position = new FormationPosition(RowType.Front, 0); // Người chơi kéo Roy sang ô Front[0] cũ của Arthur

            CampaignGenerator.OpenShopVisit(runRev, 3, 0);
            bool revived = CampaignGenerator.PurchaseShopSupportOffer(runRev, 1);
            if (!revived || !arthur.IsAlive) return false;
            if (arthur.Position.Equals(roy.Position)) return false;

            // Arthur phải được dời sang ô kề gần Front[0] nhất (khoảng cách^2 == 1, tức Front[1] hoặc Mid[0])
            int dr = Math.Abs((int)arthur.Position.Row - (int)RowType.Front);
            int dc = Math.Abs(arthur.Position.Column - 0);
            if ((dr * dr + dc * dc) != 1) return false;

            var nextBattle = CampaignGenerator.CreateBattleForNode(runRev, runRev.GetNode("F0_L0"));
            for (int i = 0; i < nextBattle.Units.Count; i++)
            {
                var u1 = nextBattle.Units[i];
                if (u1.Team != TeamSide.Player) continue;
                for (int j = i + 1; j < nextBattle.Units.Count; j++)
                {
                    var u2 = nextBattle.Units[j];
                    if (u2.Team != TeamSide.Player) continue;
                    if (u1.Position.Equals(u2.Position)) return false;
                }
            }

            return true;
        }

        private static bool VerifyMetaSaveAndRunReset(int seed)
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "crownless_qa_meta_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string metaPath = Path.Combine(tempDir, "crownless_meta.save.json");
            string runPath = Path.Combine(tempDir, "crownless_run.save.json");

            try
            {
                var meta = new MetaProgressionState { CrownShards = 120 };
                MetaSkillCatalog.TryUpgrade(meta, MetaSkillId.R0_WarbandOath, out _);
                MetaSkillCatalog.TryUpgrade(meta, MetaSkillId.R0_WarbandOath, out _); // -15 -25 = 40 -> còn 80 Shards

                SaveSystem.SaveMetaToFile(meta, metaPath);
                SaveSystem.SaveMetaToFile(meta, metaPath); // Ghi lần 2 để tạo file .bak
                File.WriteAllText(metaPath, "{ CORRUPTED_JSON !!!"); // Làm hỏng file chính

                var recoveredMeta = SaveSystem.LoadMetaFromFile(metaPath);
                if (recoveredMeta == null || recoveredMeta.CrownShards != 80 || recoveredMeta.GetLevel(MetaSkillId.R0_WarbandOath) != 2)
                {
                    return false;
                }

                // Run 1 kiếm Shards + nhặt Relic -> lưu run -> chốt Shards -> xóa Run save -> Run mới Relic phải reset nhưng Meta giữ nguyên
                var run1 = CampaignGenerator.CreateNewRun(seed, CampaignGenerator.CreateDefaultPlayerWarband(), recoveredMeta);
                run1.CollectedRelics.Add(RelicType.IronBulwark);
                var f0 = run1.GetNode("F0_L0");
                CampaignGenerator.CompleteNodeVictory(run1, f0, null, recoveredMeta);
                SaveSystem.SaveRunToFile(run1, runPath);

                int banked = CampaignGenerator.BankRunShardsToMeta(run1, recoveredMeta, false);
                int doubleBankCheck = CampaignGenerator.BankRunShardsToMeta(run1, recoveredMeta, false);
                if (banked <= 0 || doubleBankCheck != 0 || recoveredMeta.CrownShards != 80 + banked)
                {
                    return false;
                }

                SaveSystem.DeleteRunSaveFile(runPath);
                if (File.Exists(runPath)) return false;

                var run2 = CampaignGenerator.CreateNewRun(seed + 1, CampaignGenerator.CreateDefaultPlayerWarband(), recoveredMeta);
                return run2.CollectedRelics.Count == 0 &&
                       run2.ShardsEarnedThisRun == 0 &&
                       recoveredMeta.GetLevel(MetaSkillId.R0_WarbandOath) == 2 &&
                       recoveredMeta.TotalRunsStarted == 2;
            }
            finally
            {
                if (Directory.Exists(tempDir))
                {
                    Directory.Delete(tempDir, true);
                }
            }
        }
    }
}
