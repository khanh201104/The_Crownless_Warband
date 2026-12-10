using System;
using System.Collections.Generic;
using CrownlessWarband.Core.Battle;

namespace CrownlessWarband.Core.Meta
{
    public sealed class MetaSkillDefinition
    {
        public MetaSkillId Id { get; }
        public string Code { get; }
        public string Title { get; }
        public string Description { get; }
        public UnitRole? TargetRole { get; }
        public int Tier { get; }
        public int MaxLevel { get; }
        public int[] Costs { get; }
        public MetaSkillId? PrerequisiteId { get; }
        public int PrerequisiteMinLevel { get; }

        public MetaSkillDefinition(
            MetaSkillId id,
            string code,
            string title,
            string description,
            UnitRole? targetRole,
            int tier,
            int maxLevel,
            int[] costs,
            MetaSkillId? prerequisiteId,
            int prerequisiteMinLevel)
        {
            Id = id;
            Code = code;
            Title = title;
            Description = description;
            TargetRole = targetRole;
            Tier = tier;
            MaxLevel = maxLevel;
            Costs = costs;
            PrerequisiteId = prerequisiteId;
            PrerequisiteMinLevel = prerequisiteMinLevel;
        }
    }

    /// <summary>
    /// Danh mục 16 Node Cây Kỹ Năng Meta theo 5 Class (Arthur, Roy, Kalvin, Celine, Rumy).
    /// Pure C# - Không phụ thuộc UnityEngine hay MonoBehaviour.
    /// </summary>
    public static class MetaSkillCatalog
    {
        public const int MaxLevelPerNode = 5;
        public const int TotalMaxLevels = 16 * MaxLevelPerNode; // 80 cấp

        private static readonly int[] RootCosts = { 15, 25, 35, 50, 75 };
        private static readonly int[] Tier1Costs = { 15, 25, 35, 50, 75 };
        private static readonly int[] Tier2Costs = { 25, 40, 55, 75, 105 };
        private static readonly int[] Tier3Costs = { 35, 55, 75, 105, 140 };

        private static readonly List<MetaSkillDefinition> Definitions = new List<MetaSkillDefinition>
        {
            // Nút gốc (0) — 5 cấp
            new MetaSkillDefinition(
                MetaSkillId.R0_WarbandOath, "R0", "Lời Thề Chiến Đoàn",
                "Toàn đội +6% HP, +6% ATK, +6% Shards / cấp.",
                null, 0, MaxLevelPerNode, RootCosts, null, 0),

            // 1. Guardian — Arthur (mỗi node 5 cấp)
            new MetaSkillDefinition(
                MetaSkillId.G1_IronGuard, "G1", "Giáp Thiết Vệ",
                "Arthur +12% HP, +5 DEF / cấp.",
                UnitRole.Guardian, 1, MaxLevelPerNode, Tier1Costs, MetaSkillId.R0_WarbandOath, 1),
            new MetaSkillDefinition(
                MetaSkillId.G2_OpeningAegis, "G2", "Khiên Hộ Mệnh",
                "Protect Ally: -8% ST đỡ hộ, +4 EN / cấp.",
                UnitRole.Guardian, 2, MaxLevelPerNode, Tier2Costs, MetaSkillId.G1_IronGuard, 2),
            new MetaSkillDefinition(
                MetaSkillId.G3_UndyingBastion, "G3", "Pháo Đài Bất Diệt",
                "Bastion Shield: +18% Giáp / cấp (Lv.5: -1 hồi).",
                UnitRole.Guardian, 3, MaxLevelPerNode, Tier3Costs, MetaSkillId.G2_OpeningAegis, 2),

            // 2. Vanguard — Roy (mỗi node 5 cấp)
            new MetaSkillDefinition(
                MetaSkillId.V1_VanguardBlade, "V1", "Lưỡi Kiếm Xung Kích",
                "Roy +11% ATK, +9% HP / cấp.",
                UnitRole.Vanguard, 1, MaxLevelPerNode, Tier1Costs, MetaSkillId.R0_WarbandOath, 1),
            new MetaSkillDefinition(
                MetaSkillId.V2_ShatterImpact, "V2", "Chấn Động Phá Giáp",
                "Stunning Blow: +16% sát thương / cấp.",
                UnitRole.Vanguard, 2, MaxLevelPerNode, Tier2Costs, MetaSkillId.V1_VanguardBlade, 2),
            new MetaSkillDefinition(
                MetaSkillId.V3_FrenzyVanguard, "V3", "Huyết Trảm Cuồng Chiến",
                "Crimson Cleave: +12% ST, +4% hút máu / cấp.",
                UnitRole.Vanguard, 3, MaxLevelPerNode, Tier3Costs, MetaSkillId.V2_ShatterImpact, 2),

            // 3. Mage — Kalvin (mỗi node 5 cấp)
            new MetaSkillDefinition(
                MetaSkillId.M1_ArcaneFlow, "M1", "Dòng Chảy Ma Pháp",
                "Kalvin +11% ATK, +6 EN đầu trận / cấp.",
                UnitRole.Mage, 1, MaxLevelPerNode, Tier1Costs, MetaSkillId.R0_WarbandOath, 1),
            new MetaSkillDefinition(
                MetaSkillId.M2_NumbedFrost, "M2", "Băng Giá Tê Liệt",
                "Disable Frost: +18% sát thương / cấp.",
                UnitRole.Mage, 2, MaxLevelPerNode, Tier2Costs, MetaSkillId.M1_ArcaneFlow, 2),
            new MetaSkillDefinition(
                MetaSkillId.M3_CataclysmMeteor, "M3", "Mưa Thiên Thạch Hủy Diệt",
                "Meteor Storm: +13% ST / cấp (Lv.5: -1 hồi).",
                UnitRole.Mage, 3, MaxLevelPerNode, Tier3Costs, MetaSkillId.M2_NumbedFrost, 2),

            // 4. Ranger — Celine (mỗi node 5 cấp)
            new MetaSkillDefinition(
                MetaSkillId.R1_HawkEye, "R1", "Mắt Ưng Chí Mạng",
                "Celine +10% ATK, +4% Chí mạng / cấp.",
                UnitRole.Ranger, 1, MaxLevelPerNode, Tier1Costs, MetaSkillId.R0_WarbandOath, 1),
            new MetaSkillDefinition(
                MetaSkillId.R2_FatedPrey, "R2", "Con Mồi Định Mệnh",
                "Hunter's Mark: Địch bị dấu nhận +10% ST / cấp.",
                UnitRole.Ranger, 2, MaxLevelPerNode, Tier2Costs, MetaSkillId.R1_HawkEye, 2),
            new MetaSkillDefinition(
                MetaSkillId.R3_ExecutionShot, "R3", "Phát Bắn Kết Liễu",
                "Snipe Execute: +4% ngưỡng kết liễu / cấp (Lv.5: -1 hồi).",
                UnitRole.Ranger, 3, MaxLevelPerNode, Tier3Costs, MetaSkillId.R2_FatedPrey, 2),

            // 5. Medic — Rumy (mỗi node 5 cấp)
            new MetaSkillDefinition(
                MetaSkillId.H1_RevivalBlessing, "H1", "Chúc Phúc Hồi Sinh",
                "Rumy +12% hồi máu & lá chắn, +9% HP / cấp.",
                UnitRole.Medic, 1, MaxLevelPerNode, Tier1Costs, MetaSkillId.R0_WarbandOath, 1),
            new MetaSkillDefinition(
                MetaSkillId.H2_FieldLogistics, "H2", "Cứu Thương Khẩn Cấp",
                "Emergency Heal: +14% hồi máu / cấp.",
                UnitRole.Medic, 2, MaxLevelPerNode, Tier2Costs, MetaSkillId.H1_RevivalBlessing, 2),
            new MetaSkillDefinition(
                MetaSkillId.H3_RadiantOverheal, "H3", "Sóng Thánh Quang",
                "Sanctuary Wave: +13% hồi máu & lá chắn / cấp (Lv.5: -1 hồi).",
                UnitRole.Medic, 3, MaxLevelPerNode, Tier3Costs, MetaSkillId.H2_FieldLogistics, 2)
        };

        public static int GetTotalMaxLevels()
        {
            int total = 0;
            for (int i = 0; i < Definitions.Count; i++)
            {
                total += Definitions[i].MaxLevel;
            }
            return total;
        }

        public static IReadOnlyList<MetaSkillDefinition> AllSkills => Definitions;

        public static MetaSkillDefinition Get(MetaSkillId id)
        {
            for (int i = 0; i < Definitions.Count; i++)
            {
                if (Definitions[i].Id == id)
                {
                    return Definitions[i];
                }
            }
            return null;
        }

        public static int GetTotalMaxTreeCost()
        {
            int sum = 0;
            for (int i = 0; i < Definitions.Count; i++)
            {
                var costs = Definitions[i].Costs;
                for (int c = 0; c < costs.Length; c++)
                {
                    sum += costs[c];
                }
            }
            return sum;
        }

        public static int GetInvestedCost(MetaSkillId id, int currentLevel)
        {
            var def = Get(id);
            if (def == null || currentLevel <= 0) return 0;

            int capped = Math.Min(currentLevel, def.MaxLevel);
            int total = 0;
            for (int i = 0; i < capped; i++)
            {
                total += def.Costs[i];
            }
            return total;
        }

        public static bool CanUpgrade(MetaProgressionState meta, MetaSkillId id, out int nextCost, out string reason)
        {
            nextCost = 0;
            reason = string.Empty;

            if (meta == null)
            {
                reason = "Meta state missing.";
                return false;
            }

            var def = Get(id);
            if (def == null)
            {
                reason = "Unknown meta skill.";
                return false;
            }

            int level = meta.GetLevel(id);
            if (level >= def.MaxLevel)
            {
                reason = "Đã đạt cấp tối đa.";
                return false;
            }

            if (def.PrerequisiteId.HasValue)
            {
                int prereqLevel = meta.GetLevel(def.PrerequisiteId.Value);
                if (prereqLevel < def.PrerequisiteMinLevel)
                {
                    var prereqDef = Get(def.PrerequisiteId.Value);
                    string prereqName = prereqDef != null ? prereqDef.Code : def.PrerequisiteId.Value.ToString();
                    reason = $"Cần {prereqName} >= Lv.{def.PrerequisiteMinLevel}";
                    return false;
                }
            }

            nextCost = def.Costs[level];
            if (meta.CrownShards < nextCost)
            {
                reason = $"Thiếu Crown Shards ({meta.CrownShards}/{nextCost})";
                return false;
            }

            return true;
        }

        public static bool TryUpgrade(MetaProgressionState meta, MetaSkillId id, out string message)
        {
            if (!CanUpgrade(meta, id, out int cost, out string reason))
            {
                message = reason;
                return false;
            }

            meta.CrownShards -= cost;
            int nextLv = meta.GetLevel(id) + 1;
            meta.SetLevel(id, nextLv);

            var def = Get(id);
            message = $"Đã nâng {def.Code} lên Lv.{nextLv}/{def.MaxLevel} (-{cost} Shards).";
            return true;
        }

        public static int RespecAll(MetaProgressionState meta)
        {
            if (meta == null) return 0;

            int refunded = meta.GetTotalInvestedShards();
            meta.CrownShards += refunded;
            if (meta.SkillLevels != null)
            {
                meta.SkillLevels.Clear();
            }
            return refunded;
        }

        /// <summary>
        /// Cài đặt nhanh cây kỹ năng theo tỷ lệ % bất kỳ (0..100%) cho Sandbox / QA / Endless Benchmark.
        /// Phân bổ mượt số cấp (0..33) theo đúng thứ tự điều kiện tiên quyết từ Bậc 0 -> 1 -> 2 -> 3.
        /// </summary>
        public static void ApplyPresetTier(MetaProgressionState meta, int presetPercent)
        {
            if (meta == null) return;
            if (meta.SkillLevels == null)
            {
                meta.SkillLevels = new List<MetaSkillLevelEntry>();
            }
            meta.SkillLevels.Clear();

            if (presetPercent <= 0)
            {
                return;
            }

            if (presetPercent >= 100)
            {
                for (int i = 0; i < Definitions.Count; i++)
                {
                    meta.SetLevel(Definitions[i].Id, Definitions[i].MaxLevel);
                }
                return;
            }

            int totalMaxLevels = GetTotalMaxLevels();
            int targetLevels = Math.Max(1, Math.Min(totalMaxLevels,
                (int)Math.Round(totalMaxLevels * (presetPercent / 100.0), MidpointRounding.AwayFromZero)));

            // Phân bổ đều 5 vòng nâng (mỗi vòng tối đa +1 cấp cho các node đủ điều kiện: R0 -> Bậc 1 -> Bậc 2 -> Bậc 3)
            // Giúp đường cong sức mạnh từ 0% -> 100% (80 cấp) tăng tuyến tính, không bị khựng ở giữa.
            MetaSkillId[] tier1 =
            {
                MetaSkillId.G1_IronGuard, MetaSkillId.V1_VanguardBlade,
                MetaSkillId.M1_ArcaneFlow, MetaSkillId.R1_HawkEye, MetaSkillId.H1_RevivalBlessing
            };
            MetaSkillId[] tier2 =
            {
                MetaSkillId.G2_OpeningAegis, MetaSkillId.V2_ShatterImpact,
                MetaSkillId.M2_NumbedFrost, MetaSkillId.R2_FatedPrey, MetaSkillId.H2_FieldLogistics
            };
            MetaSkillId[] tier3 =
            {
                MetaSkillId.G3_UndyingBastion, MetaSkillId.V3_FrenzyVanguard,
                MetaSkillId.M3_CataclysmMeteor, MetaSkillId.R3_ExecutionShot, MetaSkillId.H3_RadiantOverheal
            };

            int applied = 0;
            void TryBump(MetaSkillId id)
            {
                if (applied >= targetLevels) return;
                var def = Get(id);
                if (def == null) return;
                int cur = meta.GetLevel(id);
                if (cur >= def.MaxLevel) return;
                if (def.PrerequisiteId.HasValue && meta.GetLevel(def.PrerequisiteId.Value) < def.PrerequisiteMinLevel) return;
                meta.SetLevel(id, cur + 1);
                applied++;
            }

            for (int wave = 0; wave < MaxLevelPerNode + 2 && applied < targetLevels; wave++)
            {
                TryBump(MetaSkillId.R0_WarbandOath);
                for (int i = 0; i < tier1.Length; i++) TryBump(tier1[i]);
                for (int i = 0; i < tier2.Length; i++) TryBump(tier2[i]);
                for (int i = 0; i < tier3.Length; i++) TryBump(tier3[i]);
            }
        }

        /// <summary>
        /// Áp dụng chỉ số Meta cố định đầu Run lên 5 tướng phe Player (không dùng LINQ).
        /// </summary>
        public static void ApplyMetaStatBonusesToRoster(List<UnitState> roster, MetaProgressionState meta)
        {
            if (roster == null || meta == null) return;

            int r0 = meta.GetLevel(MetaSkillId.R0_WarbandOath);
            int g1 = meta.GetLevel(MetaSkillId.G1_IronGuard);
            int g3 = meta.GetLevel(MetaSkillId.G3_UndyingBastion);
            int v1 = meta.GetLevel(MetaSkillId.V1_VanguardBlade);
            int m1 = meta.GetLevel(MetaSkillId.M1_ArcaneFlow);
            int m3 = meta.GetLevel(MetaSkillId.M3_CataclysmMeteor);
            int r1 = meta.GetLevel(MetaSkillId.R1_HawkEye);
            int r3 = meta.GetLevel(MetaSkillId.R3_ExecutionShot);
            int h1 = meta.GetLevel(MetaSkillId.H1_RevivalBlessing);
            int h3 = meta.GetLevel(MetaSkillId.H3_RadiantOverheal);

            double teamHpMult = 1.0 + (r0 * 0.06);
            double teamAtkMult = 1.0 + (r0 * 0.06);

            for (int i = 0; i < roster.Count; i++)
            {
                var unit = roster[i];
                if (unit == null) continue;

                double hpMult = teamHpMult;
                double atkMult = teamAtkMult;

                switch (unit.Role)
                {
                    case UnitRole.Guardian:
                        hpMult += g1 * 0.12;
                        unit.Defense += g1 * 5;
                        if (g3 >= MaxLevelPerNode)
                        {
                            ReduceSkillCooldown(unit, "p_g_s2");
                        }
                        break;

                    case UnitRole.Vanguard:
                        hpMult += v1 * 0.09;
                        atkMult += v1 * 0.11;
                        break;

                    case UnitRole.Mage:
                        atkMult += m1 * 0.11;
                        unit.CurrentEnergy = Math.Min(unit.MaxEnergy, 20 + m1 * 6);
                        if (m3 >= MaxLevelPerNode)
                        {
                            ReduceSkillCooldown(unit, "p_m_ult");
                        }
                        break;

                    case UnitRole.Ranger:
                        atkMult += r1 * 0.10;
                        unit.CritChance = Math.Min(100, unit.EffectiveCritChance + (r1 * 4));
                        if (r3 >= MaxLevelPerNode)
                        {
                            ReduceSkillCooldown(unit, "p_r_ult");
                        }
                        break;

                    case UnitRole.Medic:
                        hpMult += h1 * 0.09;
                        unit.HealAndShieldPowerPercent += h1 * 12;
                        if (h3 >= MaxLevelPerNode)
                        {
                            ReduceSkillCooldown(unit, "p_med_ult");
                        }
                        break;
                }

                unit.MaxHP = Math.Max(1, (int)Math.Round(unit.MaxHP * hpMult, MidpointRounding.AwayFromZero));
                unit.CurrentHP = unit.MaxHP;
                unit.Attack = Math.Max(1, (int)Math.Round(unit.Attack * atkMult, MidpointRounding.AwayFromZero));
            }
        }

        private static void ReduceSkillCooldown(UnitState unit, string skillId)
        {
            if (unit == null || unit.Skills == null) return;
            for (int s = 0; s < unit.Skills.Count; s++)
            {
                var sk = unit.Skills[s];
                if (sk != null && sk.SkillId == skillId)
                {
                    sk.CooldownTurns = Math.Max(1, sk.CooldownTurns - 1);
                }
            }
        }

        public static float GetCrownShardMultiplier(MetaProgressionState meta, int floorIndex = 0, bool hasCursedCrown = false)
        {
            int r0 = meta != null ? meta.GetLevel(MetaSkillId.R0_WarbandOath) : 0;
            float mult = 1.0f + (r0 * 0.06f);
            if (floorIndex >= 4)
            {
                mult += 0.20f;
            }
            if (hasCursedCrown)
            {
                mult += 0.50f;
            }
            return mult;
        }

        public static float GetPostBattleHealRatio(MetaProgressionState meta)
        {
            int r0 = meta != null ? meta.GetLevel(MetaSkillId.R0_WarbandOath) : 0;
            return 0.12f + (r0 * 0.012f);
        }

        public static float GetRecoveryReviveRatio(MetaProgressionState meta)
        {
            return 0.50f;
        }
    }
}
