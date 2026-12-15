using System;
using System.Collections.Generic;
using CrownlessWarband.Core.AI;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Core.Meta;
using CrownlessWarband.Core.Roguelite;

namespace CrownlessWarband.Core.Save
{
    [Serializable]
    public class UnitSkillModeSaveEntry
    {
        public string SkillId;
        public SkillControlMode ControlMode = SkillControlMode.Auto;

        public UnitSkillModeSaveEntry() { }

        public UnitSkillModeSaveEntry(string skillId, SkillControlMode controlMode)
        {
            SkillId = skillId;
            ControlMode = controlMode;
        }
    }

    [Serializable]
    public class UnitTemplateSaveEntry
    {
        public string InstanceId;
        public UnitRole Role;
        public FormationPosition Position;
        public UnitAIPolicy AIPolicy = new UnitAIPolicy();
        public List<UnitSkillModeSaveEntry> SkillModes = new List<UnitSkillModeSaveEntry>();

        public UnitTemplateSaveEntry Clone()
        {
            var copy = new UnitTemplateSaveEntry
            {
                InstanceId = InstanceId,
                Role = Role,
                Position = Position,
                AIPolicy = AIPolicy != null
                    ? new UnitAIPolicy
                    {
                        BehaviorPreset = AIPolicy.BehaviorPreset,
                        PrimaryTargetRule = AIPolicy.PrimaryTargetRule,
                        SpecialSkillCondition = AIPolicy.SpecialSkillCondition
                    }
                    : new UnitAIPolicy(),
                SkillModes = new List<UnitSkillModeSaveEntry>()
            };

            if (SkillModes != null)
            {
                for (int i = 0; i < SkillModes.Count; i++)
                {
                    var sm = SkillModes[i];
                    if (sm != null && !string.IsNullOrEmpty(sm.SkillId))
                    {
                        copy.SkillModes.Add(new UnitSkillModeSaveEntry(sm.SkillId, sm.ControlMode));
                    }
                }
            }

            return copy;
        }

        public static List<UnitTemplateSaveEntry> CloneList(List<UnitTemplateSaveEntry> source)
        {
            var result = new List<UnitTemplateSaveEntry>();
            if (source == null) return result;
            for (int i = 0; i < source.Count; i++)
            {
                if (source[i] != null)
                {
                    result.Add(source[i].Clone());
                }
            }
            return result;
        }

        public static List<UnitTemplateSaveEntry> CaptureFromRoster(List<UnitState> roster)
        {
            var result = new List<UnitTemplateSaveEntry>();
            if (roster == null) return result;

            for (int i = 0; i < roster.Count; i++)
            {
                var u = roster[i];
                if (u == null) continue;

                var entry = new UnitTemplateSaveEntry
                {
                    InstanceId = u.InstanceId,
                    Role = u.Role,
                    Position = u.Position,
                    AIPolicy = u.AIPolicy != null
                        ? new UnitAIPolicy
                        {
                            BehaviorPreset = u.AIPolicy.BehaviorPreset,
                            PrimaryTargetRule = u.AIPolicy.PrimaryTargetRule,
                            SpecialSkillCondition = u.AIPolicy.SpecialSkillCondition
                        }
                        : new UnitAIPolicy(),
                    SkillModes = new List<UnitSkillModeSaveEntry>()
                };

                if (u.Skills != null)
                {
                    for (int s = 0; s < u.Skills.Count; s++)
                    {
                        var sk = u.Skills[s];
                        if (sk != null && !string.IsNullOrEmpty(sk.SkillId))
                        {
                            entry.SkillModes.Add(new UnitSkillModeSaveEntry(sk.SkillId, sk.ControlMode));
                        }
                    }
                }

                result.Add(entry);
            }

            return result;
        }

        public static void ApplyToRoster(List<UnitTemplateSaveEntry> templates, List<UnitState> roster)
        {
            if (templates == null || templates.Count == 0 || roster == null || roster.Count == 0)
            {
                return;
            }

            var claimedPositions = new List<FormationPosition>(roster.Count);

            for (int i = 0; i < roster.Count; i++)
            {
                var unit = roster[i];
                if (unit == null) continue;

                UnitTemplateSaveEntry matched = FindTemplateForUnit(templates, unit);
                if (matched == null) continue;

                if (matched.AIPolicy != null)
                {
                    unit.AIPolicy = new UnitAIPolicy
                    {
                        BehaviorPreset = matched.AIPolicy.BehaviorPreset,
                        PrimaryTargetRule = matched.AIPolicy.PrimaryTargetRule,
                        SpecialSkillCondition = matched.AIPolicy.SpecialSkillCondition
                    };
                }

                if (matched.SkillModes != null && unit.Skills != null)
                {
                    for (int s = 0; s < unit.Skills.Count; s++)
                    {
                        var sk = unit.Skills[s];
                        if (sk == null) continue;

                        for (int m = 0; m < matched.SkillModes.Count; m++)
                        {
                            var savedSkill = matched.SkillModes[m];
                            if (savedSkill != null && savedSkill.SkillId == sk.SkillId)
                            {
                                sk.ControlMode = savedSkill.ControlMode;
                                break;
                            }
                        }
                    }
                }

                bool validCol = matched.Position.Column >= 0 && matched.Position.Column <= 2;
                bool duplicatePos = ContainsPosition(claimedPositions, matched.Position);
                if (validCol && !duplicatePos)
                {
                    unit.Position = matched.Position;
                    claimedPositions.Add(matched.Position);
                }
                else
                {
                    // Ensure no collision with already claimed positions using nearest empty 3x3 slot
                    FormationPosition resolved = unit.Position;
                    if (ContainsPosition(claimedPositions, resolved))
                    {
                        resolved = FindNearestFreePosition(claimedPositions, resolved);
                    }
                    unit.Position = resolved;
                    claimedPositions.Add(resolved);
                }
            }
        }

        private static UnitTemplateSaveEntry FindTemplateForUnit(List<UnitTemplateSaveEntry> templates, UnitState unit)
        {
            for (int i = 0; i < templates.Count; i++)
            {
                var t = templates[i];
                if (t != null && !string.IsNullOrEmpty(t.InstanceId) && t.InstanceId == unit.InstanceId)
                {
                    return t;
                }
            }

            for (int i = 0; i < templates.Count; i++)
            {
                var t = templates[i];
                if (t != null && t.Role == unit.Role)
                {
                    return t;
                }
            }

            return null;
        }

        public static bool ContainsPosition(List<FormationPosition> positions, FormationPosition target)
        {
            if (positions == null) return false;
            for (int i = 0; i < positions.Count; i++)
            {
                if (positions[i].Equals(target))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Tìm ô trống gần vị trí cũ nhất trên lưới 3x3 phe Player (ưu tiên khoảng cách Euclidean nhỏ nhất, rồi cùng Hàng).
        /// </summary>
        public static FormationPosition FindNearestFreePosition(List<FormationPosition> occupied, FormationPosition preferredPos)
        {
            int prefRow = (int)preferredPos.Row;
            int prefCol = Math.Max(0, Math.Min(2, preferredPos.Column));

            var candidateZero = new FormationPosition(preferredPos.Row, prefCol);
            if (!ContainsPosition(occupied, candidateZero))
            {
                return candidateZero;
            }

            FormationPosition bestPos = new FormationPosition(RowType.Front, 0);
            int bestDistSq = int.MaxValue;
            int bestRowDelta = int.MaxValue;
            int bestColDelta = int.MaxValue;
            bool found = false;

            var rows = new[] { RowType.Front, RowType.Mid, RowType.Back };
            for (int r = 0; r < rows.Length; r++)
            {
                for (int c = 0; c < 3; c++)
                {
                    var candidate = new FormationPosition(rows[r], c);
                    if (ContainsPosition(occupied, candidate)) continue;

                    int dr = Math.Abs(r - prefRow);
                    int dc = Math.Abs(c - prefCol);
                    int distSq = (dr * dr) + (dc * dc);

                    if (!found ||
                        distSq < bestDistSq ||
                        (distSq == bestDistSq && (dr < bestRowDelta || (dr == bestRowDelta && dc < bestColDelta))))
                    {
                        found = true;
                        bestPos = candidate;
                        bestDistSq = distSq;
                        bestRowDelta = dr;
                        bestColDelta = dc;
                    }
                }
            }

            return bestPos;
        }
    }

    public enum AutoSaveFrequencyMode
    {
        EveryBattleAndEvent = 0,
        BossAndHubOnly = 1,
        Periodic3Min = 2
    }

    [Serializable]
    public class SaveSlotData
    {
        public const int CurrentSchemaVersion = 3;

        public int SchemaVersion = CurrentSchemaVersion;
        public string SlotId;
        public string SlotName;
        public string LastSavedUtc;
        public bool IsAutoSave;
        public string AutoSaveContext;
        public MetaProgressionState Meta = new MetaProgressionState();
        public List<UnitTemplateSaveEntry> SavedFormation = new List<UnitTemplateSaveEntry>();
        public RunState ActiveRun;

        public bool HasResumableRun =>
            ActiveRun != null &&
            !ActiveRun.IsRunFailed &&
            !ActiveRun.IsRunCompleted;
    }

    [Serializable]
    public class SaveSlotSummary
    {
        public string SlotId;
        public string SlotName;
        public string LastSavedUtc;
        public bool IsAutoSave;
        public string AutoSaveContext;
        public int CrownShards;
        public int UpgradedSkillLevels;
        public int TotalRunsStarted;
        public bool HasActiveRun;
        public int MapPresetIndex;
        public int DisplayFloor;
        public int CorruptionLevel;
        public int RelicsCount;
        public string FilePath;
    }
}
