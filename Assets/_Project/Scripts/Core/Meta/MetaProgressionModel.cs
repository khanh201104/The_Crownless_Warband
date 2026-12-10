using System;
using System.Collections.Generic;

namespace CrownlessWarband.Core.Meta
{
    /// <summary>
    /// 16 Node Cây Kỹ Năng Meta: 1 Nút Gốc (R0) + 5 Nhánh chuyên biệt 3 bậc theo 5 Class.
    /// </summary>
    public enum MetaSkillId
    {
        R0_WarbandOath = 0,

        // 1. Guardian — Arthur
        G1_IronGuard = 1,
        G2_OpeningAegis = 2,
        G3_UndyingBastion = 3,

        // 2. Vanguard — Roy
        V1_VanguardBlade = 4,
        V2_ShatterImpact = 5,
        V3_FrenzyVanguard = 6,

        // 3. Mage — Kalvin
        M1_ArcaneFlow = 7,
        M2_NumbedFrost = 8,
        M3_CataclysmMeteor = 9,

        // 4. Ranger — Celine
        R1_HawkEye = 10,
        R2_FatedPrey = 11,
        R3_ExecutionShot = 12,

        // 5. Medic — Rumy
        H1_RevivalBlessing = 13,
        H2_FieldLogistics = 14,
        H3_RadiantOverheal = 15
    }

    [Serializable]
    public class MetaSkillLevelEntry
    {
        public MetaSkillId SkillId;
        public int Level;

        public MetaSkillLevelEntry() { }

        public MetaSkillLevelEntry(MetaSkillId skillId, int level)
        {
            SkillId = skillId;
            Level = level;
        }
    }

    /// <summary>
    /// Dữ liệu Meta-Progression lưu vĩnh viễn qua mọi Run vào crownless_meta.save.json.
    /// Pure C# - Không phụ thuộc UnityEngine hay MonoBehaviour.
    /// </summary>
    [Serializable]
    public class MetaProgressionState
    {
        public const int CurrentSchemaVersion = 2;

        public int SchemaVersion = CurrentSchemaVersion;
        public int CrownShards = 0;
        public int TotalShardsEarned = 0;
        public int TotalRunsStarted = 0;
        public int HighestFloorReached = 0;
        public int TotalBossKills = 0;
        public List<MetaSkillLevelEntry> SkillLevels = new List<MetaSkillLevelEntry>();

        public int GetLevel(MetaSkillId id)
        {
            if (SkillLevels == null) return 0;
            for (int i = 0; i < SkillLevels.Count; i++)
            {
                if (SkillLevels[i] != null && SkillLevels[i].SkillId == id)
                {
                    return Math.Max(0, SkillLevels[i].Level);
                }
            }
            return 0;
        }

        public void SetLevel(MetaSkillId id, int level)
        {
            if (SkillLevels == null)
            {
                SkillLevels = new List<MetaSkillLevelEntry>();
            }

            int clampedLevel = Math.Max(0, level);
            for (int i = 0; i < SkillLevels.Count; i++)
            {
                if (SkillLevels[i] != null && SkillLevels[i].SkillId == id)
                {
                    SkillLevels[i].Level = clampedLevel;
                    return;
                }
            }

            if (clampedLevel > 0)
            {
                SkillLevels.Add(new MetaSkillLevelEntry(id, clampedLevel));
            }
        }

        public int GetTotalUpgradedLevels()
        {
            if (SkillLevels == null) return 0;
            int total = 0;
            for (int i = 0; i < SkillLevels.Count; i++)
            {
                if (SkillLevels[i] != null && SkillLevels[i].Level > 0)
                {
                    total += SkillLevels[i].Level;
                }
            }
            return total;
        }

        public int GetTotalInvestedShards()
        {
            if (SkillLevels == null) return 0;
            int total = 0;
            for (int i = 0; i < SkillLevels.Count; i++)
            {
                var entry = SkillLevels[i];
                if (entry != null && entry.Level > 0)
                {
                    total += MetaSkillCatalog.GetInvestedCost(entry.SkillId, entry.Level);
                }
            }
            return total;
        }

        public MetaProgressionState Clone()
        {
            var copy = new MetaProgressionState
            {
                SchemaVersion = SchemaVersion,
                CrownShards = CrownShards,
                TotalShardsEarned = TotalShardsEarned,
                TotalRunsStarted = TotalRunsStarted,
                HighestFloorReached = HighestFloorReached,
                TotalBossKills = TotalBossKills,
                SkillLevels = new List<MetaSkillLevelEntry>()
            };

            if (SkillLevels != null)
            {
                for (int i = 0; i < SkillLevels.Count; i++)
                {
                    var e = SkillLevels[i];
                    if (e != null && e.Level > 0)
                    {
                        copy.SkillLevels.Add(new MetaSkillLevelEntry(e.SkillId, e.Level));
                    }
                }
            }

            return copy;
        }
    }
}
