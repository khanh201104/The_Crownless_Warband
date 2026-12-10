using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Core.Meta;
using CrownlessWarband.Core.Roguelite;
using Newtonsoft.Json;

namespace CrownlessWarband.Core.Save
{
    /// <summary>
    /// Hệ thống lưu trữ và nạp dữ liệu trận đấu và chiến dịch dưới dạng JSON (GDD Section 25 & 46).
    /// Pure C# - Không phụ thuộc UnityEngine hay MonoBehaviour.
    /// </summary>
    public static class SaveSystem
    {
        private static readonly JsonSerializerSettings SerializerSettings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            NullValueHandling = NullValueHandling.Ignore,
            ReferenceLoopHandling = ReferenceLoopHandling.Ignore
        };

        /// <summary>
        /// Chuyển đổi trạng thái Campaign RunState sang chuỗi JSON.
        /// </summary>
        public static string SerializeRun(RunState run)
        {
            if (run == null) return string.Empty;
            return JsonConvert.SerializeObject(run, SerializerSettings);
        }

        /// <summary>
        /// Khôi phục RunState từ chuỗi JSON (tự động chuẩn hóa dữ liệu save v1 cũ).
        /// </summary>
        public static RunState DeserializeRun(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            var run = JsonConvert.DeserializeObject<RunState>(json, SerializerSettings);
            NormalizeLoadedRun(run);
            return run;
        }

        private static void NormalizeLoadedRun(RunState run)
        {
            if (run == null) return;

            run.SchemaVersion = RunState.CurrentSchemaVersion;
            if (run.MetaSnapshot == null)
            {
                run.MetaSnapshot = new MetaProgressionState();
            }

            run.Gold = Math.Max(0, run.Gold);
            run.LastGoldEarned = Math.Max(0, run.LastGoldEarned);
            run.RewardRerollCount = Math.Max(0, run.RewardRerollCount);
            run.ShopRerollCount = Math.Max(0, run.ShopRerollCount);
            run.BossesDefeated = Math.Max(Math.Max(0, run.BossesDefeated), run.CountCompletedBossNodes());

            if (run.PendingShopOffers == null)
            {
                run.PendingShopOffers = new System.Collections.Generic.List<RewardOption>();
            }
            if (run.PendingShopSupportOffers == null)
            {
                run.PendingShopSupportOffers = new System.Collections.Generic.List<RewardOption>();
            }

            // Loại bỏ các Relic không còn tồn tại trong bản save cũ (VD: TacticalCore)
            if (run.CollectedRelics != null)
            {
                for (int i = run.CollectedRelics.Count - 1; i >= 0; i--)
                {
                    RelicType r = run.CollectedRelics[i];
                    if (r == RelicType.None || !Enum.IsDefined(typeof(RelicType), r))
                    {
                        run.CollectedRelics.RemoveAt(i);
                    }
                }
            }

            if (run.Nodes == null) return;

            for (int i = 0; i < run.Nodes.Count; i++)
            {
                var node = run.Nodes[i];
                if (node == null) continue;

                node.Mission = MissionType.Assault;
                if (node.NodeType == CampaignNodeType.Recovery)
                {
                    node.NodeType = CampaignNodeType.Event;
                    node.Title = "Deserted Cache";
                }
                if (node.NodeType != CampaignNodeType.Boss)
                {
                    node.Modifier = WorldModifierType.None;
                }
                else if (!Enum.IsDefined(typeof(WorldModifierType), node.Modifier))
                {
                    // Bản save v1 cũ từng dùng index 4 cho NoHealing khi còn Overcharge
                    node.Modifier = WorldModifierType.NoHealing;
                }
            }
        }

        /// <summary>
        /// Ghi file an toàn theo mô hình Atomic (.tmp -> .bak -> target) tránh hỏng save nếu mất điện.
        /// </summary>
        private static void WriteTextAtomic(string filePath, string content)
        {
            string directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string tmpPath = filePath + ".tmp";
            string bakPath = filePath + ".bak";

            File.WriteAllText(tmpPath, content);
            if (File.Exists(filePath))
            {
                File.Copy(filePath, bakPath, true);
            }

            File.Copy(tmpPath, filePath, true);
            if (File.Exists(tmpPath))
            {
                File.Delete(tmpPath);
            }
        }

        /// <summary>
        /// Lưu trạng thái RunState vào file JSON tại đường dẫn filePath.
        /// </summary>
        public static void SaveRunToFile(RunState run, string filePath)
        {
            if (run == null || string.IsNullOrWhiteSpace(filePath)) return;

            run.SchemaVersion = RunState.CurrentSchemaVersion;
            string json = SerializeRun(run);
            WriteTextAtomic(filePath, json);
        }

        /// <summary>
        /// Đọc và khôi phục RunState từ file JSON tại filePath (tự fallback sang .bak nếu file chính lỗi).
        /// </summary>
        public static RunState LoadRunFromFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath)) return null;

            string[] candidates = { filePath, filePath + ".bak" };
            for (int i = 0; i < candidates.Length; i++)
            {
                string candidate = candidates[i];
                if (!File.Exists(candidate)) continue;

                try
                {
                    string json = File.ReadAllText(candidate);
                    var run = DeserializeRun(json);
                    if (run != null) return run;
                }
                catch
                {
                    // Bỏ qua file lỗi và thử bản .bak kế tiếp
                }
            }

            return null;
        }

        /// <summary>
        /// Xóa sạch Run Save (cả .bak/.tmp) khi Run kết thúc hoặc bắt đầu Run mới.
        /// </summary>
        public static void DeleteRunSaveFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath)) return;

            string[] files = { filePath, filePath + ".bak", filePath + ".tmp" };
            for (int i = 0; i < files.Length; i++)
            {
                if (File.Exists(files[i]))
                {
                    File.Delete(files[i]);
                }
            }
        }

        public static string SerializeMeta(MetaProgressionState meta)
        {
            if (meta == null) return string.Empty;
            meta.SchemaVersion = MetaProgressionState.CurrentSchemaVersion;
            return JsonConvert.SerializeObject(meta, SerializerSettings);
        }

        public static MetaProgressionState DeserializeMeta(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            var meta = JsonConvert.DeserializeObject<MetaProgressionState>(json, SerializerSettings);
            if (meta != null)
            {
                meta.SchemaVersion = MetaProgressionState.CurrentSchemaVersion;
                if (meta.SkillLevels == null)
                {
                    meta.SkillLevels = new System.Collections.Generic.List<MetaSkillLevelEntry>();
                }
            }
            return meta;
        }

        public static void SaveMetaToFile(MetaProgressionState meta, string filePath)
        {
            if (meta == null || string.IsNullOrWhiteSpace(filePath)) return;
            string json = SerializeMeta(meta);
            WriteTextAtomic(filePath, json);
        }

        public static MetaProgressionState LoadMetaFromFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                return new MetaProgressionState();
            }

            string[] candidates = { filePath, filePath + ".bak" };
            for (int i = 0; i < candidates.Length; i++)
            {
                string candidate = candidates[i];
                if (!File.Exists(candidate)) continue;

                try
                {
                    string json = File.ReadAllText(candidate);
                    var meta = DeserializeMeta(json);
                    if (meta != null) return meta;
                }
                catch
                {
                    // Thử khôi phục từ file .bak
                }
            }

            return new MetaProgressionState();
        }

        public static void DeleteMetaSaveFile(string filePath)
        {
            DeleteRunSaveFile(filePath);
        }

        /// <summary>
        /// Chuyển đổi trạng thái BattleState sang chuỗi JSON.
        /// </summary>
        public static string SerializeBattle(BattleState battle)
        {
            if (battle == null) return string.Empty;
            return JsonConvert.SerializeObject(battle, SerializerSettings);
        }

        /// <summary>
        /// Khôi phục BattleState từ chuỗi JSON.
        /// </summary>
        public static BattleState DeserializeBattle(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            return JsonConvert.DeserializeObject<BattleState>(json, SerializerSettings);
        }

        /// <summary>
        /// Lưu trạng thái BattleState vào file JSON tại đường dẫn filePath.
        /// </summary>
        public static void SaveBattleToFile(BattleState battle, string filePath)
        {
            if (battle == null || string.IsNullOrWhiteSpace(filePath)) return;

            string directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string json = SerializeBattle(battle);
            File.WriteAllText(filePath, json);
        }

        /// <summary>
        /// Đọc và khôi phục BattleState từ file JSON tại filePath.
        /// </summary>
        public static BattleState LoadBattleFromFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return null;
            string json = File.ReadAllText(filePath);
            return DeserializeBattle(json);
        }

        // =====================================================================
        // v2.1 UNIFIED MULTI-SLOT SAVE SYSTEM (Meta + Formation + ActiveRun)
        // =====================================================================

        public static string SerializeSlot(SaveSlotData slot)
        {
            if (slot == null) return string.Empty;
            NormalizeSlotData(slot);
            return JsonConvert.SerializeObject(slot, SerializerSettings);
        }

        public static SaveSlotData DeserializeSlot(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            var slot = JsonConvert.DeserializeObject<SaveSlotData>(json, SerializerSettings);
            NormalizeSlotData(slot);
            return slot;
        }

        private static void NormalizeSlotData(SaveSlotData slot)
        {
            if (slot == null) return;

            slot.SchemaVersion = SaveSlotData.CurrentSchemaVersion;
            if (slot.Meta == null)
            {
                slot.Meta = new MetaProgressionState();
            }
            slot.Meta.SchemaVersion = MetaProgressionState.CurrentSchemaVersion;
            if (slot.Meta.SkillLevels == null)
            {
                slot.Meta.SkillLevels = new List<MetaSkillLevelEntry>();
            }

            if (slot.SavedFormation == null || slot.SavedFormation.Count == 0)
            {
                slot.SavedFormation = CampaignGenerator.CreateDefaultFormationTemplates();
            }

            if (slot.ActiveRun != null)
            {
                NormalizeLoadedRun(slot.ActiveRun);
                if (slot.ActiveRun.IsRunFailed || slot.ActiveRun.IsRunCompleted)
                {
                    slot.ActiveRun = null;
                }
            }
        }

        public static string SanitizeSlotId(string rawSlotId)
        {
            if (string.IsNullOrWhiteSpace(rawSlotId)) return "slot_01";
            char[] buffer = new char[rawSlotId.Length];
            int len = 0;
            for (int i = 0; i < rawSlotId.Length; i++)
            {
                char ch = rawSlotId[i];
                if (char.IsLetterOrDigit(ch) || ch == '_' || ch == '-')
                {
                    buffer[len++] = char.ToLowerInvariant(ch);
                }
            }
            return len > 0 ? new string(buffer, 0, len) : "slot_01";
        }

        public static string GetSlotFilePath(string savesDir, string slotId)
        {
            string cleanId = SanitizeSlotId(slotId);
            string fileName = cleanId.StartsWith("slot_", StringComparison.Ordinal)
                ? $"{cleanId}.save.json"
                : $"slot_{cleanId}.save.json";
            return Path.Combine(savesDir ?? string.Empty, fileName);
        }

        public static void SaveSlotToDirectory(SaveSlotData slot, string savesDir)
        {
            if (slot == null || string.IsNullOrWhiteSpace(savesDir)) return;

            if (string.IsNullOrWhiteSpace(slot.SlotId))
            {
                slot.SlotId = GenerateNextSlotId(savesDir, out string defaultName);
                if (string.IsNullOrWhiteSpace(slot.SlotName))
                {
                    slot.SlotName = defaultName;
                }
            }
            else
            {
                slot.SlotId = SanitizeSlotId(slot.SlotId);
                if (string.IsNullOrWhiteSpace(slot.SlotName))
                {
                    slot.SlotName = slot.SlotId;
                }
            }

            slot.LastSavedUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
            string filePath = GetSlotFilePath(savesDir, slot.SlotId);
            string json = SerializeSlot(slot);
            WriteTextAtomic(filePath, json);
        }

        public static SaveSlotData LoadSlotFromDirectory(string savesDir, string slotId)
        {
            if (string.IsNullOrWhiteSpace(savesDir) || string.IsNullOrWhiteSpace(slotId)) return null;
            string filePath = GetSlotFilePath(savesDir, slotId);
            return LoadSlotFromFile(filePath);
        }

        public static SaveSlotData LoadSlotFromFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath)) return null;

            string[] candidates = { filePath, filePath + ".bak" };
            for (int i = 0; i < candidates.Length; i++)
            {
                string candidate = candidates[i];
                if (!File.Exists(candidate)) continue;

                try
                {
                    string json = File.ReadAllText(candidate);
                    var slot = DeserializeSlot(json);
                    if (slot != null) return slot;
                }
                catch
                {
                    // Fallback to .bak if primary save file is corrupted
                }
            }

            return null;
        }

        public static void DeleteSlotFromDirectory(string savesDir, string slotId)
        {
            if (string.IsNullOrWhiteSpace(savesDir) || string.IsNullOrWhiteSpace(slotId)) return;
            string filePath = GetSlotFilePath(savesDir, slotId);
            DeleteRunSaveFile(filePath);
        }

        public static void DeleteAllSlots(string savesDir)
        {
            if (string.IsNullOrWhiteSpace(savesDir) || !Directory.Exists(savesDir)) return;

            string[] files = Directory.GetFiles(savesDir, "slot_*.save.json*");
            for (int i = 0; i < files.Length; i++)
            {
                if (File.Exists(files[i]))
                {
                    File.Delete(files[i]);
                }
            }
        }

        public static string GenerateNextSlotId(string savesDir, out string defaultName)
        {
            int idx = 1;
            while (idx < 9999)
            {
                string candidateId = $"slot_{idx:00}";
                string path = GetSlotFilePath(savesDir, candidateId);
                if (!File.Exists(path) && !File.Exists(path + ".bak"))
                {
                    defaultName = $"Chiến Đoàn #{idx:00}";
                    return candidateId;
                }
                idx++;
            }

            defaultName = "Chiến Đoàn Mới";
            return $"slot_{DateTime.UtcNow.Ticks}";
        }

        public static List<SaveSlotSummary> ListSlotSummaries(string savesDir)
        {
            var results = new List<SaveSlotSummary>();
            if (string.IsNullOrWhiteSpace(savesDir) || !Directory.Exists(savesDir))
            {
                return results;
            }

            string[] files = Directory.GetFiles(savesDir, "slot_*.save.json");
            for (int i = 0; i < files.Length; i++)
            {
                string path = files[i];
                var slot = LoadSlotFromFile(path);
                if (slot == null) continue;

                int shards = slot.Meta != null ? slot.Meta.CrownShards : 0;
                int skillLv = slot.Meta != null ? slot.Meta.GetTotalUpgradedLevels() : 0;
                int runs = slot.Meta != null ? slot.Meta.TotalRunsStarted : 0;
                bool hasRun = slot.HasResumableRun;

                int mapPreset = 1;
                int displayFloor = 1;
                int corruption = 0;
                int relics = 0;

                if (hasRun && slot.ActiveRun != null)
                {
                    mapPreset = CampaignGenerator.ResolveMapPresetForRun(slot.ActiveRun, out displayFloor);
                    corruption = slot.ActiveRun.CorruptionLevel;
                    relics = slot.ActiveRun.CollectedRelics != null ? slot.ActiveRun.CollectedRelics.Count : 0;
                }

                results.Add(new SaveSlotSummary
                {
                    SlotId = string.IsNullOrWhiteSpace(slot.SlotId)
                        ? Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(path))
                        : slot.SlotId,
                    SlotName = string.IsNullOrWhiteSpace(slot.SlotName) ? slot.SlotId : slot.SlotName,
                    LastSavedUtc = slot.LastSavedUtc ?? string.Empty,
                    CrownShards = shards,
                    UpgradedSkillLevels = skillLv,
                    TotalRunsStarted = runs,
                    HasActiveRun = hasRun,
                    MapPresetIndex = mapPreset,
                    DisplayFloor = displayFloor,
                    CorruptionLevel = corruption,
                    RelicsCount = relics,
                    FilePath = path
                });
            }

            results.Sort(CompareSlotSummariesNewestFirst);
            return results;
        }

        private static int CompareSlotSummariesNewestFirst(SaveSlotSummary a, SaveSlotSummary b)
        {
            if (a == null && b == null) return 0;
            if (a == null) return 1;
            if (b == null) return -1;

            int cmp = string.Compare(b.LastSavedUtc ?? string.Empty, a.LastSavedUtc ?? string.Empty, StringComparison.Ordinal);
            if (cmp != 0) return cmp;
            return string.Compare(a.SlotId ?? string.Empty, b.SlotId ?? string.Empty, StringComparison.Ordinal);
        }

        /// <summary>
        /// Tự động chuyển đổi file save v2.0 (crownless_meta.save.json + crownless_run.save.json) thành slot_01.save.json nếu thư mục saves/ chưa có dữ liệu.
        /// </summary>
        public static bool MigrateLegacyV2IfNeeded(string persistentRootDir, string savesDir)
        {
            if (string.IsNullOrWhiteSpace(persistentRootDir) || string.IsNullOrWhiteSpace(savesDir))
            {
                return false;
            }

            List<SaveSlotSummary> existing = ListSlotSummaries(savesDir);
            if (existing.Count > 0)
            {
                return false;
            }

            string legacyMetaPath = Path.Combine(persistentRootDir, "crownless_meta.save.json");
            string legacyRunPath = Path.Combine(persistentRootDir, "crownless_run.save.json");
            bool hasLegacyMeta = File.Exists(legacyMetaPath) || File.Exists(legacyMetaPath + ".bak");
            bool hasLegacyRun = File.Exists(legacyRunPath) || File.Exists(legacyRunPath + ".bak");
            if (!hasLegacyMeta && !hasLegacyRun)
            {
                return false;
            }

            MetaProgressionState legacyMeta = hasLegacyMeta
                ? LoadMetaFromFile(legacyMetaPath)
                : new MetaProgressionState();
            RunState legacyRun = hasLegacyRun ? LoadRunFromFile(legacyRunPath) : null;
            if (legacyRun != null && (legacyRun.IsRunFailed || legacyRun.IsRunCompleted))
            {
                legacyRun = null;
            }

            var migrated = new SaveSlotData
            {
                SchemaVersion = SaveSlotData.CurrentSchemaVersion,
                SlotId = "slot_01",
                SlotName = "Chiến Đoàn #01 (v2.0)",
                Meta = legacyMeta ?? new MetaProgressionState(),
                SavedFormation = legacyRun != null && legacyRun.PlayerRoster != null && legacyRun.PlayerRoster.Count > 0
                    ? UnitTemplateSaveEntry.CaptureFromRoster(legacyRun.PlayerRoster)
                    : CampaignGenerator.CreateDefaultFormationTemplates(),
                ActiveRun = legacyRun
            };

            SaveSlotToDirectory(migrated, savesDir);
            return true;
        }
    }
}

