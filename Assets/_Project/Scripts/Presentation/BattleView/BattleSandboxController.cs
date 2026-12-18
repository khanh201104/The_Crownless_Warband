using System;
using System.Collections.Generic;
using System.IO;
using CrownlessWarband.Core.AI;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Core.Events;
using CrownlessWarband.Core.Meta;
using CrownlessWarband.Core.Roguelite;
using CrownlessWarband.Core.Save;
using CrownlessWarband.Data;
using CrownlessWarband.Presentation.UI;
using UnityEngine;

namespace CrownlessWarband.Presentation.BattleView
{
    public enum SandboxScreenMode
    {
        MainMenu,
        WarbandHub,
        FormationPrep,
        CampaignMap,
        ActiveBattle,
        PostBattleReward,
        Shop,
        BatchSimulator,
        MetaTools
    }

    /// <summary>
    /// Sandbox điều khiển kịch bản trận đấu và vòng lặp Roguelite Campaign (GDD Section 5, 19, 50, 53).
    /// Cung cấp giao diện OnGUI & phím tắt để kiểm thử toàn diện chu trình 3 pha,
    /// Player AI Policy Editor, Campaign Map Navigation, 3-Choice Post-Battle Rewards và JSON Save/Load.
    /// </summary>
    public class BattleSandboxController : MonoBehaviour
    {
        [Header("Data-Driven Content (GDD Section 34 & 47)")]
        [SerializeField] private ContentDatabaseSO contentDatabase = null;

        [Header("Game Flow Settings")]
        [SerializeField] private bool startInMainMenu = true;

        public BattleState CurrentState { get; private set; }
        public BattleState FormationPrepState { get; private set; }
        public RunState CurrentRun { get; private set; }
        public MetaProgressionState MetaState { get; private set; } = new MetaProgressionState();
        public List<UnitTemplateSaveEntry> SavedFormation { get; private set; } = new List<UnitTemplateSaveEntry>();
        public string ActiveSlotId { get; private set; }
        public string ActiveSlotName { get; private set; } = "Chiến Đoàn Mới (Chưa Lưu)";
        public bool HasAssignedSaveSlot => !string.IsNullOrEmpty(ActiveSlotId);
        public bool AutoSaveEnabled { get; set; } = true;
        public AutoSaveFrequencyMode AutoSaveFrequency { get; set; } = AutoSaveFrequencyMode.EveryBattleAndEvent;
        public const float PeriodicAutoSaveIntervalSeconds = 180f;
        private float _periodicAutoSaveTimer = 0f;
        public event Action<string> OnAutoSaveTriggered;
        public int ProfileRevision { get; private set; }
        public SandboxScreenMode ScreenMode = SandboxScreenMode.MainMenu;
        public bool IsDebugMode { get; private set; }
        private SandboxScreenMode _screenModeBeforeDebug = SandboxScreenMode.MainMenu;
        public bool IsSettingsOpen { get; set; }
        public bool IsPolicyModalOpen { get; set; }
        public bool IsFinalGameOverModalOpen { get; set; }
        public bool IsSkillTreeModalOpen { get; set; }
        public bool IsSaveSlotModalOpen { get; set; }
        public bool IsHeroDetailModalOpen { get; set; }
        public bool IsCheatModalOpen { get; set; }
        public bool CheatGodMode { get; set; }
        /// <summary>Giai đoạn chuẩn bị chiến đấu: đang ở màn trận, lượt 1, pha Planning, chưa bấm bắt đầu.</summary>
        public bool IsBattlePreparationStage =>
            ScreenMode == SandboxScreenMode.ActiveBattle &&
            CurrentState != null &&
            CurrentState.CurrentPhase == TurnPhase.Planning &&
            CurrentState.CurrentTurn == 1 &&
            !TurnManager.IsBattleOver(CurrentState) &&
            (_eventPresenter == null || !_eventPresenter.IsPlayingEvents);

        public bool IsAnyModalOpen => IsSettingsOpen || IsPolicyModalOpen || IsFinalGameOverModalOpen || IsSkillTreeModalOpen || IsSaveSlotModalOpen || IsHeroDetailModalOpen || IsCheatModalOpen;
        public int LastBankedShards { get; private set; }
        public BattleAudioManager AudioManager => _audioManager;
        public CombatEventPresenter EventPresenter => _eventPresenter;
        public string LastStatusMessage => _saveStatusMsg;

        private Vector2 _combatLogScrollPos = Vector2.zero;
        private Vector2 _mapScrollPos = Vector2.zero;
        private Vector2 _policyScrollPos = Vector2.zero;
        private Vector2 _simReportScrollPos = Vector2.zero;
        private Vector2 _qaAuditScrollPos = Vector2.zero;
        private Vector2 _teamListScrollPos = Vector2.zero;
        private bool _compactBattleHud = true;
        private CombatEventPresenter _eventPresenter;
        private BattleAudioManager _audioManager;
        private float _autoTurnDelayTimer = 0f;
        private const float AutoTurnTransitionDelay = 0.25f;
        private readonly List<UnitState> _turnOrderBuffer = new List<UnitState>(12);
        private static readonly Comparison<UnitState> TurnOrderComparison = CompareTurnOrder;

        // Trạng thái cho Headless AI Batch Simulator
        private BatchSimulationResult _lastSimResult;
        private EndlessBenchmarkResult _lastEndlessResult;
        private FourMapProgressionAuditResult _lastFourMapAudit;
        private WorldModifierType _simModifier = WorldModifierType.None;
        private UnitBehaviorPreset _simPreset = UnitBehaviorPreset.Balanced;
        private string _qaAuditReport;
        private int _simViewTab = 0; // 0 = 5v5, 1 = QA Audit, 2 = Giới Hạn Endless, 3 = 5v5 + QA, 4 = Test 4 Map (10 Lần)
        private int _simMetaTierPercent = 100; // 0, 45, 100 hoặc -1 (Đội hiện tại)
        private int _endlessFloorCap = 40;
        private Vector2 _endlessReportScrollPos = Vector2.zero;
        private Vector2 _fourMapReportScrollPos = Vector2.zero;
        private string _lastExportedReportPath = string.Empty;
        private Vector2 _metaTreeScrollPos = Vector2.zero;
        private int _debugUpgradeCycleIndex = 0;
        private int _debugRelicCycleIndex = 0;

        private string _saveStatusMsg = "Hệ thống Lưu/Tải đã sẵn sàng";
        private bool _hasResumableRunSave = false;
        private string SaveFilePath => Path.Combine(Application.persistentDataPath, "crownless_run.save.json");
        private string MetaSaveFilePath => Path.Combine(Application.persistentDataPath, "crownless_meta.save.json");
        public string SavesDirectoryPath => Path.Combine(Application.persistentDataPath, "saves");

        private GUIStyle _boxStyle;
        private GUIStyle _cardSectionStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _subHeaderStyle;
        private GUIStyle _unitCardStyle;
        private GUIStyle _logStyle;
        private GUIStyle _nodeStyle;
        private GUIStyle _rewardCardStyle;
        private GUIStyle _turnPillStyle;
        private GUIStyle _btnStyle;
        private Texture2D _dbgWindowTex;
        private Texture2D _dbgCardTex;
        private Texture2D _dbgUnitCardTex;
        private Texture2D _dbgBtnTex;
        private Texture2D _dbgPillTex;
        private bool _stylesInitialized;

        private void Start()
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.orthographicSize = 5.4f;
                cam.backgroundColor = new Color(0.09f, 0.11f, 0.15f, 1f);
            }

            BattlefieldGridView gridView = FindFirstObjectByType<BattlefieldGridView>();
            if (gridView == null)
            {
                GameObject gridObj = new GameObject("BattlefieldVisualizer");
                gridView = gridObj.AddComponent<BattlefieldGridView>();
            }

            _eventPresenter = FindFirstObjectByType<CombatEventPresenter>();
            if (_eventPresenter == null)
            {
                _eventPresenter = gridView.gameObject.AddComponent<CombatEventPresenter>();
            }

            _audioManager = FindFirstObjectByType<BattleAudioManager>();
            if (_audioManager == null)
            {
                _audioManager = gridView.gameObject.AddComponent<BattleAudioManager>();
            }

            MainMenuAndSettingsView menuAndSettings = FindFirstObjectByType<MainMenuAndSettingsView>();
            if (menuAndSettings == null)
            {
                GameObject uiShellObj = new GameObject("MainMenuAndSettingsUI");
                menuAndSettings = uiShellObj.AddComponent<MainMenuAndSettingsView>();
            }

            BattleHudView battleHud = FindFirstObjectByType<BattleHudView>();
            if (battleHud == null)
            {
                GameObject battleHudObj = new GameObject("BattleHudUI");
                battleHud = battleHudObj.AddComponent<BattleHudView>();
            }

            BattleModalsView battleModals = FindFirstObjectByType<BattleModalsView>();
            if (battleModals == null)
            {
                GameObject modalsObj = new GameObject("BattleModalsUI");
                battleModals = modalsObj.AddComponent<BattleModalsView>();
            }

            MetaSkillTreeModalView skillTreeModal = FindFirstObjectByType<MetaSkillTreeModalView>();
            if (skillTreeModal == null)
            {
                GameObject skillTreeObj = new GameObject("MetaSkillTreeUI");
                skillTreeModal = skillTreeObj.AddComponent<MetaSkillTreeModalView>();
            }

            CampaignWorldMapView worldMapView = FindFirstObjectByType<CampaignWorldMapView>();
            if (worldMapView == null)
            {
                GameObject worldMapObj = new GameObject("CampaignWorldMapUI");
                worldMapView = worldMapObj.AddComponent<CampaignWorldMapView>();
            }

            SaveSlotModalView saveSlotModal = FindFirstObjectByType<SaveSlotModalView>();
            if (saveSlotModal == null)
            {
                GameObject saveModalObj = new GameObject("SaveSlotModalUI");
                saveSlotModal = saveModalObj.AddComponent<SaveSlotModalView>();
            }

            HeroDetailModalView heroDetailModal = FindFirstObjectByType<HeroDetailModalView>();
            if (heroDetailModal == null)
            {
                GameObject heroDetailObj = new GameObject("HeroDetailModalUI");
                heroDetailModal = heroDetailObj.AddComponent<HeroDetailModalView>();
            }

#if UNITY_EDITOR
            CheatTableModalView cheatModal = FindFirstObjectByType<CheatTableModalView>();
            if (cheatModal == null)
            {
                GameObject cheatModalObj = new GameObject("CheatTableModalUI");
                cheatModal = cheatModalObj.AddComponent<CheatTableModalView>();
            }
#endif

            if (contentDatabase == null)
            {
                contentDatabase = ContentDatabaseSO.CreateRuntimeDefaultDatabase();
            }

            SavedFormation = CampaignGenerator.CreateDefaultFormationTemplates();
            SaveSystem.MigrateLegacyV2IfNeeded(Application.persistentDataPath, SavesDirectoryPath);
            RefreshHasResumableRunSave();

            if (startInMainMenu)
            {
                MetaState = new MetaProgressionState();
                CurrentRun = null;
                ScreenMode = SandboxScreenMode.MainMenu;
                IsDebugMode = false;
                AIDebugOverlayUI aiDebug = FindFirstObjectByType<AIDebugOverlayUI>();
                if (aiDebug != null) aiDebug.SetVisible(false);
            }
            else
            {
                MetaState = SaveSystem.LoadMetaFromFile(MetaSaveFilePath);
                if (CurrentRun == null)
                {
                    CurrentRun = CampaignGenerator.CreateNewRun(
                        CampaignGenerator.FixedCampaignSeed,
                        CampaignGenerator.CreateDefaultPlayerWarband(),
                        MetaState,
                        SavedFormation);
                }
                ScreenMode = SandboxScreenMode.ActiveBattle;
                IsDebugMode = true;
                ResetScenario();
                ApplyBiomeCameraTint();
            }
        }

        private void Update()
        {
            if (_audioManager != null)
            {
                bool isCombatBgm = ScreenMode == SandboxScreenMode.ActiveBattle &&
                                   CurrentState != null &&
                                   !IsFinalGameOverModalOpen;
                _audioManager.SetBgmMode(isCombatBgm);
            }

            if (Input.GetKeyDown(KeyCode.F8))
            {
                ToggleDebugMode();
            }

            SyncCheatGodModeToActiveBattle();

            if (AutoSaveEnabled &&
                AutoSaveFrequency == AutoSaveFrequencyMode.Periodic3Min &&
                ScreenMode != SandboxScreenMode.MainMenu &&
                !IsDebugMode)
            {
                _periodicAutoSaveTimer += Time.unscaledDeltaTime;
                if (_periodicAutoSaveTimer >= PeriodicAutoSaveIntervalSeconds)
                {
                    _periodicAutoSaveTimer = 0f;
                    TryTriggerAutoSave("Định kỳ", isMajorMilestone: true, forcePeriodicTrigger: true);
                }
            }
            else
            {
                _periodicAutoSaveTimer = 0f;
            }

            if (ScreenMode == SandboxScreenMode.ActiveBattle && CurrentState != null && !IsAnyModalOpen)
            {
                // Phím SPACE: Tạm dừng / Tiếp tục trận đấu
                if (Input.GetKeyDown(KeyCode.Space))
                {
                    ToggleBattlePause();
                }

                // Phím R: Reset lại trận đấu về đầu Turn 1 (chỉ bật ở Debug Mode để tránh xóa nhầm trận Campaign)
                if (IsDebugMode && Input.GetKeyDown(KeyCode.R))
                {
                    ResetScenario();
                }

                // Tự động chạy nối tiếp các lượt cho tới khi trận kết thúc
                if (_eventPresenter == null)
                {
                    _eventPresenter = FindFirstObjectByType<CombatEventPresenter>();
                }
                if (_eventPresenter != null && _eventPresenter.SpeedMode == PlaybackSpeedMode.Instant)
                {
                    _eventPresenter.SpeedMode = PlaybackSpeedMode.Speed4x;
                }

                bool isPlayingEvents = _eventPresenter != null && _eventPresenter.IsPlayingEvents;
                bool isPaused = _eventPresenter != null && _eventPresenter.IsPaused;

                if (!TurnManager.IsBattleOver(CurrentState) &&
                    CurrentState.CurrentPhase == TurnPhase.Planning &&
                    !isPlayingEvents &&
                    !isPaused)
                {
                    float requiredDelay = AutoTurnTransitionDelay;
                    _autoTurnDelayTimer += Time.deltaTime;
                    if (_autoTurnDelayTimer >= requiredDelay)
                    {
                        _autoTurnDelayTimer = 0f;
                        RunAutoCombat();
                    }
                }
                else
                {
                    _autoTurnDelayTimer = 0f;
                }
            }
        }

        public void ToggleBattlePause()
        {
            if (CurrentState == null || TurnManager.IsBattleOver(CurrentState)) return;
            if (_eventPresenter == null)
            {
                _eventPresenter = FindFirstObjectByType<CombatEventPresenter>();
            }
            if (_eventPresenter != null)
            {
                bool wasPaused = _eventPresenter.IsPaused;
                _eventPresenter.IsPaused = !wasPaused;

                // Nếu vừa bấm Space để Bắt đầu / Tiếp tục khi đang chờ ở pha Planning -> kích hoạt đánh ngay lập tức
                if (wasPaused &&
                    !_eventPresenter.IsPaused &&
                    CurrentState.CurrentPhase == TurnPhase.Planning &&
                    !_eventPresenter.IsPlayingEvents)
                {
                    _autoTurnDelayTimer = AutoTurnTransitionDelay;
                }
            }
        }

        public void ResetScenario()
        {
            IsFinalGameOverModalOpen = false;
            _autoTurnDelayTimer = AutoTurnTransitionDelay;
            if (_eventPresenter == null)
            {
                _eventPresenter = FindFirstObjectByType<CombatEventPresenter>();
            }
            if (_eventPresenter != null)
            {
                _eventPresenter.IsPaused = true;
            }

            SetupGDDSection53Scenario();
            TurnManager.StartPlanningPhase(CurrentState);
            ApplyBiomeCameraTint();
        }

        private void ApplyBiomeCameraTint()
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            BiomeType biome = CurrentState != null ? CurrentState.ActiveBiome : BiomeType.RuinedCity;
            switch (biome)
            {
                case BiomeType.IndustrialZone:
                    cam.backgroundColor = new Color(0.14f, 0.10f, 0.08f, 1f);
                    break;
                case BiomeType.LabComplex:
                    cam.backgroundColor = new Color(0.08f, 0.13f, 0.12f, 1f);
                    break;
                default:
                    cam.backgroundColor = new Color(0.09f, 0.11f, 0.15f, 1f);
                    break;
            }
        }

        public void RunAutoCombat()
        {
            if (CurrentState == null) return;

            if (_eventPresenter == null)
            {
                _eventPresenter = FindFirstObjectByType<CombatEventPresenter>();
            }

            if (_eventPresenter != null && _eventPresenter.IsPlayingEvents)
            {
                _eventPresenter.SkipAllPendingEvents();
                return;
            }

            if (TurnManager.IsBattleOver(CurrentState)) return;

            if (CurrentState.CurrentPhase == TurnPhase.Planning)
            {
                if (_eventPresenter != null)
                {
                    _eventPresenter.CapturePreTurnSnapshot(CurrentState);
                }
                TurnManager.ExecuteAutoCombatPhase(CurrentState);
            }
        }

        public void SkipRemainingBattle()
        {
            if (CurrentState == null) return;

            if (_eventPresenter == null)
            {
                _eventPresenter = FindFirstObjectByType<CombatEventPresenter>();
            }

            bool isBattleOver = TurnManager.IsBattleOver(CurrentState);
            bool isPlayingEvents = _eventPresenter != null && _eventPresenter.IsPlayingEvents;
            int displayTurn = (!isBattleOver && isPlayingEvents && CurrentState.CurrentTurn > 1)
                ? CurrentState.CurrentTurn - 1
                : CurrentState.CurrentTurn;
            if (displayTurn < 6) return;

            PlaybackSpeedMode prevSpeed = PlaybackSpeedMode.Speed1x;
            if (_eventPresenter != null)
            {
                prevSpeed = _eventPresenter.SpeedMode;
                _eventPresenter.IsPaused = false;
                _eventPresenter.SpeedMode = PlaybackSpeedMode.Instant;
                if (_eventPresenter.IsPlayingEvents)
                {
                    _eventPresenter.SkipAllPendingEvents();
                }
            }

            int guard = 0;
            while (!TurnManager.IsBattleOver(CurrentState) && guard++ < 30)
            {
                TurnManager.ExecuteAutoCombatPhase(CurrentState);
                if (_eventPresenter != null)
                {
                    _eventPresenter.SkipAllPendingEvents();
                }
            }

            if (_eventPresenter != null)
            {
                _eventPresenter.SpeedMode = prevSpeed;
            }

            FindFirstObjectByType<BattlefieldGridView>()?.RefreshBattlefield(CurrentState);
        }

        public void TriggerManualMageMeteor()
        {
            if (CurrentState == null || CurrentState.CurrentPhase != TurnPhase.Planning) return;

            UnitState mage = null;
            for (int i = 0; i < CurrentState.Units.Count; i++)
            {
                if (CurrentState.Units[i].InstanceId == "p_mage" && CurrentState.Units[i].IsAlive)
                {
                    mage = CurrentState.Units[i];
                    break;
                }
            }

            if (mage != null)
            {
                // Cung cấp đủ 40 Energy để test kích hoạt chiêu cuối thủ công
                if (mage.CurrentEnergy < 40)
                {
                    mage.CurrentEnergy = 40;
                }

                if (_eventPresenter == null) _eventPresenter = FindFirstObjectByType<CombatEventPresenter>();
                if (_eventPresenter != null)
                {
                    _eventPresenter.IsPaused = false;
                    _eventPresenter.CapturePreTurnSnapshot(CurrentState);
                }

                TurnManager.TryExecuteManualSkill(CurrentState, "p_mage", "p_m_ult", null);
            }
        }

        public void KillEnemyAssassinForAdaptationTest()
        {
            if (CurrentState == null) return;

            for (int i = 0; i < CurrentState.Units.Count; i++)
            {
                var u = CurrentState.Units[i];
                if (u.InstanceId == "e_assassin" && u.IsAlive)
                {
                    u.CurrentHP = 0;
                    u.Shield = 0;
                    CurrentState.EnqueueEvent(new CombatEvent
                    {
                        EventType = CombatEventType.UnitDied,
                        TurnNumber = CurrentState.CurrentTurn,
                        SourceUnitId = "SANDBOX_DEBUG",
                        TargetUnitId = u.InstanceId,
                        SkillName = "Insta-Kill Debug",
                        Description = $"{u.Name} was eliminated by Sandbox Debug Command! Testing AI Adaptation..."
                    });

                    // Kích hoạt đánh giá lại chiến lược phe địch ngay lập tức
                    SquadAI.EvaluateAndUpdateStrategy(CurrentState, TeamSide.Enemy);
                    break;
                }
            }
        }

        /// <summary>
        /// Khởi tạo kịch bản trận đấu chuẩn GDD Mục 53 (5v5).
        /// </summary>
        public void SetupGDDSection53Scenario()
        {
            CurrentState = new BattleState
            {
                RunSeed = CurrentRun != null ? CurrentRun.Seed : 12345,
                CurrentTurn = 1,
                CurrentPhase = TurnPhase.Planning,
                PlayerSquadStrategy = SquadStrategyType.Balanced,
                EnemySquadStrategy = SquadStrategyType.DirectAssault
            };

            // 1. PHE NGƯỜI CHƠI (Player Team)
            if (CurrentRun != null && CurrentRun.PlayerRoster != null && CurrentRun.PlayerRoster.Count > 0)
            {
                for (int i = 0; i < CurrentRun.PlayerRoster.Count; i++)
                {
                    var u = CurrentRun.PlayerRoster[i];
                    u.CurrentHP = u.MaxHP;
                    u.Shield = 0;
                    u.IsStunned = false;
                    u.IsMarked = false;
                    u.ProtectingAllyId = null;
                    CurrentState.Units.Add(u);
                }
                for (int i = 0; i < CurrentRun.CollectedRelics.Count; i++)
                {
                    CurrentState.ActiveRelics.Add(CurrentRun.CollectedRelics[i]);
                }
            }
            else
            {
                var defaultUnits = CampaignGenerator.CreateDefaultPlayerWarband();
                for (int i = 0; i < defaultUnits.Count; i++)
                {
                    CurrentState.Units.Add(defaultUnits[i]);
                }
            }

            // 2. PHE ĐỊCH (6 chủng tộc Quái vật / Boss chuẩn đồng bộ Roster & Portraits)
            var eTank = new UnitState("e_tank", "Ogre Bastion", TeamSide.Enemy, UnitRole.Guardian,
                new FormationPosition(RowType.Front, 1), 260, 26, 22, 10);
            eTank.BaseThreat = 15f;
            eTank.Skills.Add(new SkillInstance("e_t_basic", "Mace Smash", SkillSlotType.BasicAttack, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.0f));
            eTank.Skills.Add(new SkillInstance("e_t_s1", "Iron Guard", SkillSlotType.Skill1, SkillControlMode.Auto, SkillTargetType.Self, SkillEffectType.Shield, 20, 2, 1.8f));
            CurrentState.Units.Add(eTank);

            var eAssassin = new UnitState("e_assassin", "Orc Raider", TeamSide.Enemy, UnitRole.Vanguard,
                new FormationPosition(RowType.Front, 0), 135, 48, 8, 18);
            eAssassin.BaseThreat = 45f;
            eAssassin.Skills.Add(new SkillInstance("e_a_basic", "Shadow Stab", SkillSlotType.BasicAttack, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.1f, false));
            eAssassin.Skills.Add(new SkillInstance("e_a_s1", "Vicious Ambush", SkillSlotType.Skill1, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.ExecuteDamage, 0, 2, 1.7f, false));
            CurrentState.Units.Add(eAssassin);

            var eSniper = new UnitState("e_sniper", "Goblin Crossbow", TeamSide.Enemy, UnitRole.Ranger,
                new FormationPosition(RowType.Back, 0), 130, 42, 8, 15);
            eSniper.BaseThreat = 35f;
            eSniper.Skills.Add(new SkillInstance("e_s_basic", "Piercing Shot", SkillSlotType.BasicAttack, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.0f, true));
            CurrentState.Units.Add(eSniper);

            var eMage = new UnitState("e_mage", "Blight Lich", TeamSide.Enemy, UnitRole.Mage,
                new FormationPosition(RowType.Mid, 1), 145, 40, 10, 12);
            eMage.BaseThreat = 35f;
            eMage.Skills.Add(new SkillInstance("e_m_basic", "Dark Bolt", SkillSlotType.BasicAttack, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.0f, true));
            eMage.Skills.Add(new SkillInstance("e_m_s1", "Shockwave", SkillSlotType.Skill1, SkillControlMode.Auto, SkillTargetType.AllEnemies, SkillEffectType.Damage, 20, 2, 1.3f, true));
            CurrentState.Units.Add(eMage);

            var eSupport = new UnitState("e_support", "Goblin Shaman", TeamSide.Enemy, UnitRole.Medic,
                new FormationPosition(RowType.Back, 2), 140, 32, 10, 14);
            eSupport.BaseThreat = 35f;
            eSupport.Skills.Add(new SkillInstance("e_sup_basic", "Zap", SkillSlotType.BasicAttack, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 0.8f, true));
            eSupport.Skills.Add(new SkillInstance("e_sup_s1", "Dark Mend", SkillSlotType.Skill1, SkillControlMode.Auto, SkillTargetType.LowestHpAlly, SkillEffectType.Heal, 0, 1, 1.6f));
            CurrentState.Units.Add(eSupport);
        }

        private static Texture2D CreateDebugBorderedTex(Color fill, Color border)
        {
            const int sz = 16;
            Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Point
            };
            Color[] pixels = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    bool isBorder = (x == 0 || y == 0 || x == sz - 1 || y == sz - 1);
                    pixels[y * sz + x] = isBorder ? border : fill;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static void SetDebugStyleBg(GUIStyle style, Texture2D tex)
        {
            style.normal.background = tex;
            style.hover.background = tex;
            style.active.background = tex;
            style.focused.background = tex;
        }

        private void OnDestroy()
        {
            if (_dbgWindowTex != null) { Destroy(_dbgWindowTex); _dbgWindowTex = null; }
            if (_dbgCardTex != null) { Destroy(_dbgCardTex); _dbgCardTex = null; }
            if (_dbgUnitCardTex != null) { Destroy(_dbgUnitCardTex); _dbgUnitCardTex = null; }
            if (_dbgBtnTex != null) { Destroy(_dbgBtnTex); _dbgBtnTex = null; }
            if (_dbgPillTex != null) { Destroy(_dbgPillTex); _dbgPillTex = null; }
        }

        private void InitStyles()
        {
            if (_stylesInitialized) return;

            // Palette C Warm Walnut & Antique Bronze theme cho F8 Debug Mode
            _dbgWindowTex = CreateDebugBorderedTex(new Color(0.13f, 0.11f, 0.095f, 0.96f), new Color(0.55f, 0.435f, 0.30f, 0.95f));
            _dbgCardTex = CreateDebugBorderedTex(new Color(0.185f, 0.155f, 0.13f, 0.96f), new Color(0.42f, 0.335f, 0.24f, 0.85f));
            _dbgUnitCardTex = CreateDebugBorderedTex(new Color(0.22f, 0.185f, 0.15f, 0.96f), new Color(0.48f, 0.38f, 0.27f, 0.88f));
            _dbgBtnTex = CreateDebugBorderedTex(new Color(0.25f, 0.21f, 0.175f, 0.98f), new Color(0.62f, 0.49f, 0.34f, 0.95f));
            _dbgPillTex = CreateDebugBorderedTex(new Color(0.22f, 0.18f, 0.15f, 0.96f), new Color(0.55f, 0.44f, 0.30f, 0.90f));

            _boxStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(12, 12, 10, 10),
                border = new RectOffset(2, 2, 2, 2)
            };
            SetDebugStyleBg(_boxStyle, _dbgWindowTex);

            _cardSectionStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(10, 10, 8, 8),
                margin = new RectOffset(0, 0, 3, 4),
                border = new RectOffset(2, 2, 2, 2)
            };
            SetDebugStyleBg(_cardSectionStyle, _dbgCardTex);

            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                richText = true,
                normal = { textColor = new Color(0.95f, 0.82f, 0.52f) }
            };

            _subHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                richText = true,
                normal = { textColor = new Color(0.92f, 0.78f, 0.48f) }
            };

            _unitCardStyle = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 12,
                padding = new RectOffset(8, 8, 7, 7),
                border = new RectOffset(2, 2, 2, 2)
            };
            SetDebugStyleBg(_unitCardStyle, _dbgUnitCardTex);

            _logStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                wordWrap = true,
                richText = true,
                normal = { textColor = new Color(0.94f, 0.90f, 0.83f) }
            };

            _nodeStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(6, 6, 4, 4),
                border = new RectOffset(2, 2, 2, 2),
                normal = { textColor = new Color(0.96f, 0.92f, 0.85f) },
                hover = { textColor = Color.white }
            };
            SetDebugStyleBg(_nodeStyle, _dbgBtnTex);

            _rewardCardStyle = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 12,
                padding = new RectOffset(10, 10, 10, 10),
                border = new RectOffset(2, 2, 2, 2)
            };
            SetDebugStyleBg(_rewardCardStyle, _dbgCardTex);

            _btnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(6, 6, 3, 3),
                border = new RectOffset(2, 2, 2, 2),
                normal = { textColor = new Color(0.96f, 0.92f, 0.86f) },
                hover = { textColor = Color.white },
                active = { textColor = Color.white }
            };
            SetDebugStyleBg(_btnStyle, _dbgBtnTex);

            _turnPillStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(6, 6, 2, 2),
                border = new RectOffset(2, 2, 2, 2),
                normal = { textColor = Color.white }
            };
            SetDebugStyleBg(_turnPillStyle, _dbgPillTex);

            _headerStyle.font = _subHeaderStyle.font = UguiThemeFactory.GetTitleFont();
            _boxStyle.font = _cardSectionStyle.font = _unitCardStyle.font = _logStyle.font = UguiThemeFactory.GetDefaultFont();
            _nodeStyle.font = _rewardCardStyle.font = _btnStyle.font = _turnPillStyle.font = UguiThemeFactory.GetButtonFont();
            _stylesInitialized = true;
        }

        private void OnGUI()
        {
            if (!IsDebugMode) return;

            InitStyles();

            float panelWidth = (ScreenMode == SandboxScreenMode.ActiveBattle && _compactBattleHud)
                ? Mathf.Clamp(Screen.width * 0.31f, 410f, 455f)
                : Mathf.Clamp(Screen.width * 0.60f, 680f, 770f);
            GUILayout.BeginArea(new Rect(12, 12, panelWidth, Screen.height - 24), _boxStyle);

            // 1. Top Global Bar (Thông tin chung và Chuyển đổi màn hình)
            DrawTopGlobalBar();

            GUILayout.Space(6);

            // 2. Chuyển đổi nội dung theo ScreenMode
            switch (ScreenMode)
            {
                case SandboxScreenMode.CampaignMap:
                    DrawCampaignMapScreen(panelWidth);
                    break;

                case SandboxScreenMode.ActiveBattle:
                    DrawActiveBattleScreen(panelWidth);
                    break;

                case SandboxScreenMode.PostBattleReward:
                    DrawPostBattleRewardScreen();
                    break;

                case SandboxScreenMode.Shop:
                    DrawShopDebugScreen();
                    break;

                case SandboxScreenMode.BatchSimulator:
                    DrawBatchSimulatorScreen(panelWidth);
                    break;

                case SandboxScreenMode.MetaTools:
                    DrawMetaToolsScreen();
                    break;

                default:
                    GUILayout.BeginVertical(_cardSectionStyle);
                    GUILayout.Label("CHẾ ĐỘ DEBUG [F8]", _headerStyle);
                    GUILayout.Label($"Đang tạm mở bảng Debug từ màn hình: <b>{ScreenMode}</b>. Chọn một tab ở trên hoặc bấm Đóng [F8] để quay lại giao diện game.", _logStyle);
                    GUILayout.EndVertical();
                    break;
            }

            GUILayout.EndArea();

            if (ScreenMode == SandboxScreenMode.ActiveBattle && CurrentState != null)
            {
                DrawTurnOrderOverlayBar();
            }
        }

        private static int CompareTurnOrder(UnitState a, UnitState b)
        {
            int speedCmp = b.Speed.CompareTo(a.Speed);
            if (speedCmp != 0) return speedCmp;
            return a.Team.CompareTo(b.Team);
        }

        private void DrawTurnOrderOverlayBar()
        {
            _turnOrderBuffer.Clear();
            for (int i = 0; i < CurrentState.Units.Count; i++)
            {
                var u = CurrentState.Units[i];
                if (u != null && u.IsAlive)
                {
                    _turnOrderBuffer.Add(u);
                }
            }

            if (_turnOrderBuffer.Count == 0) return;

            _turnOrderBuffer.Sort(TurnOrderComparison);

            float barWidth = Mathf.Clamp(Screen.width * 0.30f, 340f, 440f);
            Rect barRect = new Rect((Screen.width - barWidth) * 0.5f, 12f, barWidth, 82f);
            string actingId = _eventPresenter != null ? _eventPresenter.CurrentActingUnitId : null;

            GUI.backgroundColor = Color.white;
            GUILayout.BeginArea(barRect, _cardSectionStyle);
            GUILayout.Label("<color=#F2CE68><b>THỨ TỰ LƯỢT ĐẤU (THEO TỐC ĐỘ)</b></color>", _logStyle);

            int perRow = Mathf.CeilToInt(_turnOrderBuffer.Count * 0.5f);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < _turnOrderBuffer.Count; i++)
            {
                if (i == perRow && perRow > 0)
                {
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                }

                var u = _turnOrderBuffer[i];
                bool isActing = !string.IsNullOrEmpty(actingId) && u.InstanceId == actingId;

                if (isActing)
                {
                    GUI.backgroundColor = new Color(0.88f, 0.70f, 0.28f, 0.98f);
                }
                else if (u.Team == TeamSide.Player)
                {
                    GUI.backgroundColor = new Color(0.28f, 0.54f, 0.72f, 0.95f);
                }
                else
                {
                    GUI.backgroundColor = new Color(0.68f, 0.30f, 0.28f, 0.95f);
                }

                GUILayout.Box($"{i + 1}.{u.Name} ({u.Speed})", _turnPillStyle, GUILayout.Height(21f));
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private static string FormatDebugRelicsVi(List<RelicType> relics)
        {
            if (relics == null || relics.Count == 0) return "Chưa có";
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < relics.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(BattleUiDescriptions.GetRelicTitle(relics[i]));
            }
            return sb.ToString();
        }

        private void DrawTopGlobalBar()
        {
            GUILayout.BeginVertical(_cardSectionStyle);

            // Tiêu đề & nút đóng F8
            GUILayout.BeginHorizontal();
            GUILayout.Label("BẢNG CÔNG CỤ DEBUG [F8]", _headerStyle);
            GUILayout.FlexibleSpace();
            GUI.backgroundColor = new Color(0.72f, 0.36f, 0.32f);
            if (GUILayout.Button("Đóng [F8]", _btnStyle, GUILayout.Width(82f), GUILayout.Height(22f)))
            {
                CloseDebugMode();
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            // Dòng 1: Thông tin Chuyến đi, Tầng, Tha Hóa, Mảnh & Di vật
            string relicsText = CurrentRun != null ? FormatDebugRelicsVi(CurrentRun.CollectedRelics) : "Chưa có";
            int currentFloorDisplay = (CurrentRun != null ? CurrentRun.CurrentFloor : 0) + 1;
            int totalFloorsDisplay = 5 + (CurrentRun != null ? CurrentRun.EndlessFloorDepth : 0);
            string endlessTag = (CurrentRun != null && CurrentRun.EndlessFloorDepth > 0) ? " [VÔ TẬN]" : string.Empty;
            int runShards = CurrentRun != null ? CurrentRun.ShardsEarnedThisRun : 0;
            int bankShards = MetaState != null ? MetaState.CrownShards : 0;
            int metaLv = MetaState != null ? MetaState.GetTotalUpgradedLevels() : 0;
            int runsCount = MetaState != null ? MetaState.TotalRunsStarted : 0;
            CampaignWorldMapView mapView = FindFirstObjectByType<CampaignWorldMapView>();
            int mapPreset = mapView != null ? mapView.ActiveMapPresetIndex : 1;
            string modVi = CurrentState != null ? BattleUiDescriptions.GetWorldModifierVi(CurrentState.ActiveModifier) : "Không";

            GUILayout.Label(
                $"<color=#F2CE68><b>Chuyến đi #{runsCount}</b></color> • <b>Bản đồ {mapPreset}</b> • <b>Tầng {currentFloorDisplay}/{totalFloorsDisplay}{endlessTag}</b> • Mảnh: <color=#F2CE68>+{runShards}</color> (Kho: {bankShards}) • Kỹ năng gốc: {metaLv}/{MetaSkillCatalog.TotalMaxLevels} • Hiệu ứng: {modVi}",
                _logStyle);

            bool isCompact = (ScreenMode == SandboxScreenMode.ActiveBattle && _compactBattleHud);

            if (isCompact)
            {
                GUILayout.Label($"<color=#7EE09B><b>Di vật:</b></color> {relicsText}", _logStyle);
                GUILayout.Label($"<color=#BCAE98><i>{_saveStatusMsg}</i></color>", _logStyle);

                GUILayout.Space(3);
                GUILayout.BeginHorizontal();
                GUI.backgroundColor = ScreenMode == SandboxScreenMode.CampaignMap ? new Color(0.32f, 0.62f, 0.74f) : Color.white;
                if (GUILayout.Button("[1] Map", _btnStyle, GUILayout.Height(24))) SwitchDebugTab(SandboxScreenMode.CampaignMap);

                GUI.backgroundColor = ScreenMode == SandboxScreenMode.ActiveBattle ? new Color(0.34f, 0.68f, 0.44f) : Color.white;
                if (GUILayout.Button("[2] Trận", _btnStyle, GUILayout.Height(24))) SwitchDebugTab(SandboxScreenMode.ActiveBattle);

                GUI.backgroundColor = ScreenMode == SandboxScreenMode.BatchSimulator ? new Color(0.64f, 0.42f, 0.76f) : Color.white;
                if (GUILayout.Button("[3] Giả lập", _btnStyle, GUILayout.Height(24))) SwitchDebugTab(SandboxScreenMode.BatchSimulator);

                GUI.backgroundColor = ScreenMode == SandboxScreenMode.MetaTools ? new Color(0.84f, 0.66f, 0.28f) : Color.white;
                if (GUILayout.Button("[4] Kỹ năng", _btnStyle, GUILayout.Height(24))) SwitchDebugTab(SandboxScreenMode.MetaTools);

                GUI.backgroundColor = Color.white;
                if (GUILayout.Button("Lưu", _btnStyle, GUILayout.Height(24), GUILayout.Width(38))) SaveRunToJson();
                if (GUILayout.Button("Nạp", _btnStyle, GUILayout.Height(24), GUILayout.Width(38))) LoadRunFromJson();
                GUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"<color=#7EE09B><b>Di vật đang có:</b></color> {relicsText}", _logStyle);
                GUILayout.Label($"<color=#BCAE98><i>{_saveStatusMsg}</i></color>", _logStyle, GUILayout.Width(285));
                GUILayout.EndHorizontal();

                GUILayout.Space(3);

                GUILayout.BeginHorizontal();
                GUI.backgroundColor = ScreenMode == SandboxScreenMode.CampaignMap ? new Color(0.32f, 0.62f, 0.74f) : Color.white;
                if (GUILayout.Button("[1] Bản Đồ & AI", _btnStyle, GUILayout.Height(26)))
                {
                    SwitchDebugTab(SandboxScreenMode.CampaignMap);
                }

                GUI.backgroundColor = ScreenMode == SandboxScreenMode.ActiveBattle ? new Color(0.34f, 0.68f, 0.44f) : Color.white;
                if (GUILayout.Button("[2] Trận Đấu 5v5", _btnStyle, GUILayout.Height(26)))
                {
                    SwitchDebugTab(SandboxScreenMode.ActiveBattle);
                }

                GUI.backgroundColor = ScreenMode == SandboxScreenMode.BatchSimulator ? new Color(0.64f, 0.42f, 0.76f) : Color.white;
                if (GUILayout.Button("[3] Giả Lập AI", _btnStyle, GUILayout.Height(26)))
                {
                    SwitchDebugTab(SandboxScreenMode.BatchSimulator);
                }

                GUI.backgroundColor = ScreenMode == SandboxScreenMode.MetaTools ? new Color(0.84f, 0.66f, 0.28f) : Color.white;
                if (GUILayout.Button("[4] Kỹ Năng Gốc", _btnStyle, GUILayout.Height(26)))
                {
                    SwitchDebugTab(SandboxScreenMode.MetaTools);
                }

                GUI.backgroundColor = Color.white;
                if (GUILayout.Button("Lưu", _btnStyle, GUILayout.Height(26), GUILayout.Width(54)))
                {
                    SaveRunToJson();
                }

                if (GUILayout.Button("Nạp", _btnStyle, GUILayout.Height(26), GUILayout.Width(54)))
                {
                    LoadRunFromJson();
                }

                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();
        }

        private void DrawCampaignMapScreen(float panelWidth)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("CHIẾN DỊCH CỐ ĐỊNH (5 TẦNG CHÍNH + VÔ TẬN)", _headerStyle);
            if (GUILayout.Button("Tạo Run Mới", _btnStyle, GUILayout.Width(110), GUILayout.Height(24)))
            {
                CurrentRun = CampaignGenerator.CreateNewRun(0, CampaignGenerator.CreateDefaultPlayerWarband(), MetaState);
                SaveMetaToJson();
                SaveRunToJson();
                _saveStatusMsg = $"Đã tạo chuyến đi mới (Seed: {CurrentRun.Seed})";
            }
            if (GUILayout.Button("Mở Cửa Hàng", _btnStyle, GUILayout.Width(114), GUILayout.Height(24)))
            {
                OpenQuickShopPreview(false);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(3);
            GUILayout.BeginHorizontal();
            GUILayout.Label("<b>Xem nhanh 4 bản đồ:</b>", _logStyle, GUILayout.Width(138));
            for (int m = 0; m < 4; m++)
            {
                int sectorTarget = m;
                if (GUILayout.Button($"Bản đồ {m + 1}", _btnStyle, GUILayout.Width(76), GUILayout.Height(22)))
                {
                    PreviewMapSector(sectorTarget);
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(4);

            var currentNode = CurrentRun?.GetCurrentNode();
            if (CurrentRun != null && (CurrentRun.IsRunCompleted || (currentNode != null && currentNode.IsCompleted && currentNode.NextNodeIds.Count == 0)))
            {
                GUI.backgroundColor = new Color(0.84f, 0.64f, 0.24f);
                if (GUILayout.Button("Mở khóa Tầng Vô Tận tiếp theo →", _btnStyle, GUILayout.Height(28)))
                {
                    UnlockNextEndlessFloor();
                }
                GUI.backgroundColor = Color.white;
                GUILayout.Space(4);
            }

            _mapScrollPos = GUILayout.BeginScrollView(_mapScrollPos, _cardSectionStyle, GUILayout.Height(205));

            int maxFloor = 4 + (CurrentRun != null ? CurrentRun.EndlessFloorDepth : 0);
            for (int f = 0; f <= maxFloor; f++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"<b>Tầng {f + 1}:</b>", _logStyle, GUILayout.Width(62));

                for (int i = 0; i < CurrentRun.Nodes.Count; i++)
                {
                    var node = CurrentRun.Nodes[i];
                    if (node.FloorIndex != f) continue;

                    bool isCurrent = node.NodeId == CurrentRun.CurrentNodeId;
                    bool isNextAvailable = currentNode != null && currentNode.IsCompleted && currentNode.NextNodeIds.Contains(node.NodeId);
                    bool isStartSelectable = (f == 0 && !node.IsCompleted);

                    string titleVi = BattleUiDescriptions.GetMapNodeTitleVi(node.Title, node.NodeType);
                    string typeVi = BattleUiDescriptions.GetNodeTypeLabelVi(node.NodeType);
                    string biomeVi = BattleUiDescriptions.GetBiomeLabelVi(node.Biome);
                    string modVi = node.Modifier != WorldModifierType.None ? $" • {BattleUiDescriptions.GetWorldModifierVi(node.Modifier)}" : string.Empty;
                    bool isCombatNode = node.NodeType == CampaignNodeType.Combat ||
                                        node.NodeType == CampaignNodeType.EliteCombat ||
                                        node.NodeType == CampaignNodeType.Boss;
                    string nodeMeta = isCombatNode ? $"{typeVi} • {biomeVi}{modVi}" : $"{typeVi} • {biomeVi}";
                    string nodeLabel = $"{node.NodeId}: {titleVi}\n{nodeMeta}";
                    if (node.IsCompleted) nodeLabel += " (Đã xong)";

                    if (isCurrent) GUI.backgroundColor = new Color(0.88f, 0.70f, 0.28f);
                    else if (isNextAvailable || isStartSelectable) GUI.backgroundColor = new Color(0.32f, 0.66f, 0.42f);
                    else if (node.IsCompleted) GUI.backgroundColor = new Color(0.42f, 0.39f, 0.36f);
                    else GUI.backgroundColor = Color.white;

                    GUI.enabled = (isCurrent && !node.IsCompleted) || isNextAvailable || isStartSelectable;
                    if (GUILayout.Button(nodeLabel, _nodeStyle, GUILayout.Width(250), GUILayout.Height(38)))
                    {
                        SelectCampaignNode(node);
                    }
                    GUI.enabled = true;
                    GUI.backgroundColor = Color.white;
                    GUILayout.Space(6);
                }

                GUILayout.EndHorizontal();
                GUILayout.Space(3);
            }

            GUILayout.EndScrollView();

            GUILayout.Space(6);

            if (CurrentRun != null && CurrentRun.BehaviorProfile != null)
            {
                var profile = CurrentRun.BehaviorProfile;
                SquadStrategyType nextCounterStrat = profile.GetRecommendedCounterStrategy(out EnemyAffixType nextCounterAffix, out _);
                string stratVi = BattleUiDescriptions.GetSquadStrategyVi(nextCounterStrat);
                string affixVi = BattleUiDescriptions.GetAffixShortVi(nextCounterAffix);
                string forecastVi = profile.TotalBattlesRecorded <= 0
                    ? "Chạm trán chuẩn (Chưa có dữ liệu trận đấu trước đó)"
                    : $"Địch điều chỉnh khắc chế (Tầm xa {profile.RangedPreferencePct:F0}%, Diện rộng {profile.AoEPreferencePct:F0}%, Hỗ trợ {profile.SupportPreferencePct:F0}%)";
                GUILayout.BeginVertical(_cardSectionStyle);
                GUILayout.Label($"<color=#7CE0F4><b>[HỒ SƠ LỐI CHƠI]</b></color> Số trận: {profile.TotalBattlesRecorded} (TB {profile.AverageCombatTurns:F1} lượt) • Tầm xa: {profile.RangedPreferencePct:F0}% • Diện rộng: {profile.AoEPreferencePct:F0}% • Hỗ trợ: {profile.SupportPreferencePct:F0}% • Dùng tay: {profile.ManualInterventions}", _logStyle);
                GUILayout.Label($"<color=#F2CE68><b>[DỰ BÁO AI ĐỊCH THÍCH ỨNG]</b></color> {forecastVi} → Chiến thuật: <b>{stratVi}</b>, Biến thể: <b>{affixVi}</b>", _logStyle);
                GUILayout.EndVertical();
                GUILayout.Space(4);
            }

            GUILayout.Label("CẤU HÌNH NHANH AI POLICY TỪNG TƯỚNG", _headerStyle);
            GUILayout.Label("<color=#BCAE98><i>Bấm vào từng nút để đổi Phong cách đánh, Mục tiêu ưu tiên và Điều kiện dùng chiêu:</i></color>", _logStyle);

            _policyScrollPos = GUILayout.BeginScrollView(_policyScrollPos, GUILayout.Height(185));

            for (int i = 0; i < CurrentRun.PlayerRoster.Count; i++)
            {
                var unit = CurrentRun.PlayerRoster[i];
                var policy = unit.AIPolicy ?? (unit.AIPolicy = new UnitAIPolicy());

                GUILayout.BeginVertical(_unitCardStyle);
                GUILayout.BeginHorizontal();

                string roleVi = BattleUiDescriptions.GetRoleLabelVi(unit.Role);
                GUILayout.Label($"<color=#7CE0F4><b>{unit.Name}</b></color> ({roleVi})", _logStyle, GUILayout.Width(138));

                string behaviorTxt = $"Phong cách: {BattleUiDescriptions.GetBehaviorPresetVi(policy.BehaviorPreset)}";
                if (GUILayout.Button(behaviorTxt, _btnStyle, GUILayout.Width(164), GUILayout.Height(24)))
                {
                    policy.BehaviorPreset = (UnitBehaviorPreset)(((int)policy.BehaviorPreset + 1) % 5);
                }

                string targetRuleTxt = $"Mục tiêu: {BattleUiDescriptions.GetTargetPriorityVi(policy.PrimaryTargetRule)}";
                if (GUILayout.Button(targetRuleTxt, _btnStyle, GUILayout.Width(182), GUILayout.Height(24)))
                {
                    policy.PrimaryTargetRule = (TargetPriorityRule)(((int)policy.PrimaryTargetRule + 1) % 6);
                }

                string skillCondTxt = $"Điều kiện: {BattleUiDescriptions.GetSkillConditionVi(policy.SpecialSkillCondition)}";
                if (GUILayout.Button(skillCondTxt, _btnStyle, GUILayout.Width(190), GUILayout.Height(24)))
                {
                    policy.SpecialSkillCondition = (SkillConditionType)(((int)policy.SpecialSkillCondition + 1) % 6);
                }

                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
                GUILayout.Space(2);
            }

            GUILayout.EndScrollView();
        }

        public void SelectCampaignNode(CampaignNode node)
        {
            if (node == null || CurrentRun == null) return;

            CurrentRun.CurrentNodeId = node.NodeId;
            CurrentRun.CurrentFloor = node.FloorIndex;

            if (node.NodeType == CampaignNodeType.Recovery ||
                node.NodeType == CampaignNodeType.Event ||
                node.NodeType == CampaignNodeType.Shop)
            {
                int relicsBefore = CurrentRun.CollectedRelics != null ? CurrentRun.CollectedRelics.Count : 0;
                string outcome = CampaignGenerator.ResolveNonCombatNode(CurrentRun, node);
                if (node.NodeType == CampaignNodeType.Event)
                {
                    int relicsAfter = CurrentRun.CollectedRelics != null ? CurrentRun.CollectedRelics.Count : 0;
                    if (relicsAfter > relicsBefore)
                    {
                        _audioManager?.PlayRelicAcquire();
                    }
                    else
                    {
                        _audioManager?.PlayStatUpgrade();
                    }
                }
                SaveRunToJson();
                _saveStatusMsg = outcome;

                if (CurrentRun != null && CurrentRun.EndlessFloorDepth > 0)
                {
                    _mapScrollPos = new Vector2(0f, 99999f);
                }

                if (node.NodeType == CampaignNodeType.Shop &&
                    CurrentRun.PendingShopOffers != null &&
                    CurrentRun.PendingShopOffers.Count > 0)
                {
                    if (CurrentRun.PendingRewards != null) CurrentRun.PendingRewards.Clear();
                    ScreenMode = SandboxScreenMode.Shop;
                }
                else if (CurrentRun.PendingRewards != null && CurrentRun.PendingRewards.Count > 0)
                {
                    ScreenMode = SandboxScreenMode.PostBattleReward;
                }
            }
            else
            {
                // Combat, EliteCombat, hoặc Boss
                IsFinalGameOverModalOpen = false;
                if (_eventPresenter != null && _eventPresenter.IsPlayingEvents)
                {
                    _eventPresenter.SkipAllPendingEvents();
                }
                FloatingTextView ftv = FindFirstObjectByType<FloatingTextView>();
                ftv?.ClearAll();

                _autoTurnDelayTimer = AutoTurnTransitionDelay;
                if (_eventPresenter == null)
                {
                    _eventPresenter = FindFirstObjectByType<CombatEventPresenter>();
                }
                if (_eventPresenter != null)
                {
                    _eventPresenter.IsPaused = true;
                }

                CurrentState = CampaignGenerator.CreateBattleForNode(CurrentRun, node);
                TurnManager.StartPlanningPhase(CurrentState);
                ApplyBiomeCameraTint();
                ScreenMode = SandboxScreenMode.ActiveBattle;
                if (node.NodeType == CampaignNodeType.Boss)
                {
                    _audioManager?.PlayBossPhaseRoar();
                }
                string titleVi = BattleUiDescriptions.GetMapNodeTitleVi(node.Title, node.NodeType);
                _saveStatusMsg = $"Đã vào ô: {titleVi}";
            }
        }

        private void DrawActiveBattleScreen(float panelWidth)
        {
            GUILayout.BeginHorizontal();
            string phaseVi = BattleUiDescriptions.GetTurnPhaseVi(CurrentState.CurrentPhase);
            GUILayout.Label($"LƯỢT {CurrentState.CurrentTurn}  •  Pha: {phaseVi}", _headerStyle);
            if (TurnManager.IsBattleOver(CurrentState, out var winner))
            {
                if (winner == TeamSide.Player)
                {
                    GUILayout.Label("<color=#7EE09B>CHIẾN THẮNG!</color>", _headerStyle);
                }
                else
                {
                    GUILayout.Label("<color=#F27870>THẤT BẠI!</color>", _headerStyle);
                }
            }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(_compactBattleHud ? "Mở rộng" : "Thu gọn 2D", _btnStyle, GUILayout.Width(84)))
            {
                _compactBattleHud = !_compactBattleHud;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(2);
            GUILayout.BeginVertical(_cardSectionStyle);
            string pStratVi = BattleUiDescriptions.GetSquadStrategyVi(CurrentState.PlayerSquadStrategy);
            string eStratVi = BattleUiDescriptions.GetSquadStrategyVi(CurrentState.EnemySquadStrategy);
            string modVi = BattleUiDescriptions.GetWorldModifierVi(CurrentState.ActiveModifier);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<color=#7CE0F4>Ta: {pStratVi}</color> • <color=#F28C7E>Địch: {eStratVi}</color> • <color=#F2CE68>{modVi}</color>", _logStyle);
            if (CurrentState.CurrentPhase == TurnPhase.Planning && !TurnManager.IsBattleOver(CurrentState))
            {
                if (GUILayout.Button("Đổi Hiệu Ứng", _btnStyle, GUILayout.Width(94), GUILayout.Height(21)))
                {
                    CurrentState.ActiveModifier = (WorldModifierType)(((int)CurrentState.ActiveModifier + 1) % 4);
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(2);
            GUILayout.BeginHorizontal();
            string biomeVi = BattleUiDescriptions.GetBiomeLabelVi(CurrentState.ActiveBiome);
            GUILayout.Label($"<b>Địa hình:</b> <color=#88E8C8>{biomeVi}</color> • <b>Mục tiêu:</b> <color=#F2CE68>Hạ toàn địch</color>", _logStyle);
            if (CurrentState.CurrentPhase == TurnPhase.Planning && !TurnManager.IsBattleOver(CurrentState))
            {
                if (GUILayout.Button("Đổi Địa Hình", _btnStyle, GUILayout.Width(94), GUILayout.Height(21)))
                {
                    CurrentState.ActiveBiome = (BiomeType)(((int)CurrentState.ActiveBiome + 1) % 3);
                    ApplyBiomeCameraTint();
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(2);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Boss Đột biến #1", _btnStyle, GUILayout.Height(21))) SpawnEndlessBossMutationForDebug(1);
            if (GUILayout.Button("#2", _btnStyle, GUILayout.Width(34), GUILayout.Height(21))) SpawnEndlessBossMutationForDebug(2);
            if (GUILayout.Button("#3", _btnStyle, GUILayout.Width(34), GUILayout.Height(21))) SpawnEndlessBossMutationForDebug(3);
            if (GUILayout.Button("+1 Di vật", _btnStyle, GUILayout.Height(21))) InjectNextDebugRelic();
            if (GUILayout.Button("Đủ 18 Di vật", _btnStyle, GUILayout.Height(21))) GrantAllNineDebugRelics();
            if (GUILayout.Button("+Chỉ số", _btnStyle, GUILayout.Height(21))) InjectNextClassPackageDebug();
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            if (CurrentState.CurrentPhase == TurnPhase.Planning && CurrentState.CurrentTurn == 1)
            {
                GUILayout.Label("<color=#7CE0F4><b>Mẹo:</b> Kéo thả tướng để xếp đội hình, bấm vào icon chiêu đang sáng để hẹn dùng, hoặc nhấn <b>[F3]</b> xem phân tích AI.</color>", _logStyle);
            }

            GUILayout.Space(4);

            // Nút bấm tương tác chiến đấu
            if (_compactBattleHud)
            {
                GUILayout.BeginHorizontal();
                GUI.enabled = (CurrentState.CurrentPhase == TurnPhase.Planning && !TurnManager.IsBattleOver(CurrentState));
                if (GUILayout.Button("[SPACE] Chạy 1 Lượt", _btnStyle, GUILayout.Height(28)))
                {
                    RunAutoCombat();
                }

                if (GUILayout.Button("Dùng Meteor (Kalvin)", _btnStyle, GUILayout.Height(28)))
                {
                    TriggerManualMageMeteor();
                }
                GUI.enabled = true;
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Test Boss Warden", _btnStyle, GUILayout.Height(26)))
                {
                    if (CurrentRun != null)
                    {
                        for (int i = 0; i < CurrentRun.PlayerRoster.Count; i++)
                        {
                            var u = CurrentRun.PlayerRoster[i];
                            u.CurrentHP = u.MaxHP;
                        }
                    }

                    var bossNode = CurrentRun != null ? CurrentRun.Nodes.Find(n => n.NodeType == CampaignNodeType.Boss) : null;
                    if (bossNode == null) bossNode = new CampaignNode(4, 0, "F4_L0", CampaignNodeType.Boss, "The Warden's Stronghold", 100);
                    CurrentState = CampaignGenerator.CreateBattleForNode(CurrentRun, bossNode);
                    TurnManager.StartPlanningPhase(CurrentState);
                    ApplyBiomeCameraTint();
                    _saveStatusMsg = "Đã gọi Boss: The Warden (Hồi đầy HP toàn đội)";
                }

                if (GUILayout.Button("Hạ Sát Thủ Địch", _btnStyle, GUILayout.Height(26)))
                {
                    KillEnemyAssassinForAdaptationTest();
                }

                if (GUILayout.Button("[R] Làm Lại", _btnStyle, GUILayout.Height(26), GUILayout.Width(82)))
                {
                    ResetScenario();
                }
                GUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.BeginHorizontal();
                GUI.enabled = (CurrentState.CurrentPhase == TurnPhase.Planning && !TurnManager.IsBattleOver(CurrentState));
                if (GUILayout.Button("[SPACE] Chạy 1 Lượt Auto", _btnStyle, GUILayout.Height(28)))
                {
                    RunAutoCombat();
                }

                if (GUILayout.Button("Dùng Meteor (Kalvin)", _btnStyle, GUILayout.Height(28)))
                {
                    TriggerManualMageMeteor();
                }
                GUI.enabled = true;

                if (GUILayout.Button("Test Boss Warden", _btnStyle, GUILayout.Height(28), GUILayout.Width(130)))
                {
                    if (CurrentRun != null)
                    {
                        for (int i = 0; i < CurrentRun.PlayerRoster.Count; i++)
                        {
                            var u = CurrentRun.PlayerRoster[i];
                            u.CurrentHP = u.MaxHP;
                        }
                    }

                    var bossNode = CurrentRun != null ? CurrentRun.Nodes.Find(n => n.NodeType == CampaignNodeType.Boss) : null;
                    if (bossNode == null) bossNode = new CampaignNode(4, 0, "F4_L0", CampaignNodeType.Boss, "The Warden's Stronghold", 100);
                    CurrentState = CampaignGenerator.CreateBattleForNode(CurrentRun, bossNode);
                    TurnManager.StartPlanningPhase(CurrentState);
                    ApplyBiomeCameraTint();
                    _saveStatusMsg = "Đã gọi Boss: The Warden (Hồi đầy HP toàn đội)";
                }

                if (GUILayout.Button("Hạ Sát Thủ Địch", _btnStyle, GUILayout.Height(28), GUILayout.Width(116)))
                {
                    KillEnemyAssassinForAdaptationTest();
                }

                if (GUILayout.Button("[R] Làm Lại", _btnStyle, GUILayout.Height(28), GUILayout.Width(82)))
                {
                    ResetScenario();
                }
                GUILayout.EndHorizontal();
            }

            if (_eventPresenter == null)
            {
                _eventPresenter = FindFirstObjectByType<CombatEventPresenter>();
            }

            if (_eventPresenter != null)
            {
                GUILayout.Space(4);
                GUILayout.BeginVertical(_cardSectionStyle);

                GUILayout.BeginHorizontal();

                GUI.backgroundColor = _eventPresenter.SpeedMode == PlaybackSpeedMode.Speed1x ? new Color(0.88f, 0.70f, 0.28f) : Color.white;
                if (GUILayout.Button("1x", _btnStyle, GUILayout.Width(34), GUILayout.Height(22))) _eventPresenter.SpeedMode = PlaybackSpeedMode.Speed1x;

                GUI.backgroundColor = _eventPresenter.SpeedMode == PlaybackSpeedMode.Speed2x ? new Color(0.88f, 0.70f, 0.28f) : Color.white;
                if (GUILayout.Button("2x", _btnStyle, GUILayout.Width(34), GUILayout.Height(22))) _eventPresenter.SpeedMode = PlaybackSpeedMode.Speed2x;

                GUI.backgroundColor = _eventPresenter.SpeedMode == PlaybackSpeedMode.Speed4x ? new Color(0.88f, 0.70f, 0.28f) : Color.white;
                if (GUILayout.Button("4x", _btnStyle, GUILayout.Width(34), GUILayout.Height(22))) _eventPresenter.SpeedMode = PlaybackSpeedMode.Speed4x;

                GUI.backgroundColor = _eventPresenter.IsPaused ? new Color(0.86f, 0.56f, 0.22f) : Color.white;
                if (GUILayout.Button(_eventPresenter.IsPaused ? "Tiếp Tục" : "Tạm Dừng", _btnStyle, GUILayout.Height(22)))
                {
                    _eventPresenter.IsPaused = !_eventPresenter.IsPaused;
                }

                GUI.backgroundColor = Color.white;
                GUI.enabled = CurrentState.EventQueue.Count > 0;
                if (GUILayout.Button("Bước", _btnStyle, GUILayout.Width(52), GUILayout.Height(22)))
                {
                    _eventPresenter.IsPaused = true;
                    _eventPresenter.StepSingleEvent();
                }

                GUI.enabled = _eventPresenter.IsPlayingEvents;
                if (GUILayout.Button("Bỏ Qua", _btnStyle, GUILayout.Width(60), GUILayout.Height(22)))
                {
                    _eventPresenter.SkipAllPendingEvents();
                }

                GUI.enabled = true;
                GUILayout.EndHorizontal();

                GUILayout.Space(2);
                GUILayout.BeginHorizontal();
                if (_audioManager == null)
                {
                    _audioManager = FindFirstObjectByType<BattleAudioManager>();
                }

                if (_audioManager != null)
                {
                    GUI.backgroundColor = _audioManager.IsMuted ? new Color(0.45f, 0.42f, 0.39f) : new Color(0.32f, 0.68f, 0.44f);
                    if (GUILayout.Button(_audioManager.IsMuted ? "SFX: TẮT" : "SFX: BẬT", _btnStyle, GUILayout.Width(76), GUILayout.Height(21)))
                    {
                        _audioManager.IsMuted = !_audioManager.IsMuted;
                        if (!_audioManager.IsMuted) _audioManager.PlayUiClick();
                    }
                    GUI.backgroundColor = _audioManager.IsBgmMuted ? new Color(0.45f, 0.42f, 0.39f) : new Color(0.32f, 0.58f, 0.74f);
                    if (GUILayout.Button(_audioManager.IsBgmMuted ? "BGM: TẮT" : "BGM: BẬT", _btnStyle, GUILayout.Width(78), GUILayout.Height(21)))
                    {
                        _audioManager.IsBgmMuted = !_audioManager.IsBgmMuted;
                        _audioManager.ApplyBgmSettings();
                    }
                    GUI.backgroundColor = Color.white;
                }
                GUILayout.Label($"<color=#7CE0F4><b>Hàng đợi:</b> {CurrentState.EventQueue.Count}</color>", _logStyle);
                GUILayout.EndHorizontal();

                GUILayout.EndVertical();
            }

            if (TurnManager.IsBattleOver(CurrentState, out var battleWinner))
            {
                GUILayout.Space(4);
                if (battleWinner == TeamSide.Player)
                {
                    GUI.backgroundColor = new Color(0.30f, 0.68f, 0.42f);
                    if (GUILayout.Button("CHIẾN THẮNG! Nhận Thưởng & Đi Tiếp →", _btnStyle, GUILayout.Height(32)))
                    {
                        ClaimBattleVictoryAndAdvance();
                    }
                    GUI.backgroundColor = Color.white;

                    if (CanEnterEndlessMode())
                    {
                        GUILayout.Space(4);
                        GUI.backgroundColor = new Color(0.86f, 0.66f, 0.24f);
                        if (GUILayout.Button("ĐÃ HẠ BOSS! Vào Chế Độ Vô Tận (Tầng 6+) →", _btnStyle, GUILayout.Height(32)))
                        {
                            EnterEndlessModeFromVictory();
                        }
                        GUI.backgroundColor = Color.white;
                    }
                }
                else
                {
                    GUI.backgroundColor = new Color(0.74f, 0.32f, 0.28f);
                    if (GUILayout.Button("Đội hình đã gục — Quay về Trại Chiến Đoàn", _btnStyle, GUILayout.Height(32)))
                    {
                        ReturnToMapOnDefeat();
                    }
                    GUI.backgroundColor = Color.white;
                }
            }

            GUILayout.Space(6);

            if (_compactBattleHud)
            {
                _teamListScrollPos = GUILayout.BeginScrollView(_teamListScrollPos, _cardSectionStyle, GUILayout.Height(215f));

                GUILayout.Label("<color=#7CE0F4><b>--- ĐỘI HÌNH QUÂN TA ---</b></color>", _subHeaderStyle);
                DrawTeamList(TeamSide.Player);

                GUILayout.Space(6);

                GUILayout.Label("<color=#F28C7E><b>--- LỰC LƯỢNG QUÂN ĐỊCH ---</b></color>", _subHeaderStyle);
                DrawTeamList(TeamSide.Enemy);

                GUILayout.EndScrollView();
            }
            else
            {
                _teamListScrollPos = GUILayout.BeginScrollView(_teamListScrollPos);
                GUILayout.BeginHorizontal();

                GUILayout.BeginVertical(GUILayout.Width((panelWidth - 44) * 0.5f));
                GUILayout.Label("<color=#7CE0F4><b>--- ĐỘI HÌNH QUÂN TA ---</b></color>", _subHeaderStyle);
                DrawTeamList(TeamSide.Player);
                GUILayout.EndVertical();

                GUILayout.Space(10);

                GUILayout.BeginVertical(GUILayout.Width((panelWidth - 44) * 0.5f));
                GUILayout.Label("<color=#F28C7E><b>--- LỰC LƯỢNG QUÂN ĐỊCH ---</b></color>", _subHeaderStyle);
                DrawTeamList(TeamSide.Enemy);
                GUILayout.EndVertical();

                GUILayout.EndHorizontal();
                GUILayout.EndScrollView();
            }

            GUILayout.Space(6);

            GUILayout.Label("NHẬT KÝ SỰ KIỆN GẦN ĐÂY", _headerStyle);
            _combatLogScrollPos = GUILayout.BeginScrollView(_combatLogScrollPos, _cardSectionStyle, GUILayout.Height(115));
            int logCount = CurrentState.CombatLog.Count;
            int startIdx = Mathf.Max(0, logCount - 15);
            for (int i = startIdx; i < logCount; i++)
            {
                GUILayout.Label(CurrentState.CombatLog[i], _logStyle);
            }
            GUILayout.EndScrollView();
        }

        private void DrawPostBattleRewardScreen()
        {
            GUILayout.Label("PHẦN THƯỞNG SAU TRẬN (CHỌN 1 TRONG 3)", _headerStyle);
            GUILayout.Label("<color=#BCAE98><i>Chọn một nâng cấp chỉ số hoặc Di vật để tăng sức mạnh cho chiến đoàn:</i></color>", _logStyle);

            GUILayout.Space(8);

            if (CurrentRun.PendingRewards == null || CurrentRun.PendingRewards.Count == 0)
            {
                GUILayout.Label("Hiện chưa có phần thưởng nào đang chờ.", _logStyle);
                if (GUILayout.Button("Quay lại Bản Đồ Chiến Dịch", _btnStyle, GUILayout.Height(30)))
                {
                    ScreenMode = SandboxScreenMode.CampaignMap;
                }
                return;
            }

            for (int i = 0; i < CurrentRun.PendingRewards.Count; i++)
            {
                var opt = CurrentRun.PendingRewards[i];

                GUILayout.BeginVertical(_rewardCardStyle);
                GUILayout.Label($"<color=#F2CE68><b>{opt.Title}</b></color>", _headerStyle);
                GUILayout.Label(BattleUiDescriptions.GetRewardDescriptionVi(opt), _logStyle);

                GUILayout.Space(6);
                GUI.backgroundColor = new Color(0.32f, 0.66f, 0.42f);
                if (GUILayout.Button($"Chọn {opt.Title}", _btnStyle, GUILayout.Height(28)))
                {
                    SelectRewardOption(i);
                    GUILayout.EndVertical();
                    break;
                }
                GUI.backgroundColor = Color.white;

                GUILayout.EndVertical();
                GUILayout.Space(6);
            }
        }

        private void DrawTeamList(TeamSide team)
        {
            for (int i = 0; i < CurrentState.Units.Count; i++)
            {
                var u = CurrentState.Units[i];
                if (u.Team != team) continue;

                if (!u.IsAlive)
                {
                    GUI.backgroundColor = new Color(0.45f, 0.42f, 0.39f, 0.65f);
                }
                else
                {
                    GUI.backgroundColor = (team == TeamSide.Player)
                        ? new Color(0.75f, 0.90f, 1.00f, 1.0f)
                        : new Color(1.00f, 0.78f, 0.75f, 1.0f);
                }

                GUILayout.BeginVertical(_unitCardStyle);

                string statusText = string.Empty;
                if (u.IsStunned) statusText += " <color=#F2CE68>[CHOÁNG]</color>";
                if (u.IsMarked) statusText += " <color=#F27870>[ĐÁNH DẤU]</color>";
                if (u.BossPhase > 0) statusText += $" <color=#F4A46A>[TRÙM PHA {u.BossPhase}]</color>";
                if (u.Affix != EnemyAffixType.None) statusText += $" <color=#D8A4F4>[{BattleUiDescriptions.GetAffixShortVi(u.Affix)}]</color>";
                if (!string.IsNullOrEmpty(u.ProtectingAllyId)) statusText += $" <color=#7EE09B>[ĐƯỢC BẢO VỆ]</color>";

                string stateStatus = u.IsAlive ? $"HP: <b>{u.CurrentHP}/{u.MaxHP}</b>" : "<color=#A89E90>[ĐÃ GỤC]</color>";
                if (u.Shield > 0) stateStatus += $" <color=#7CE0F4>(+{u.Shield} Giáp)</color>";

                string roleVi = BattleUiDescriptions.GetRoleLabelVi(u.Role);
                string rowVi = BattleUiDescriptions.GetRowLabelVi(u.Position.Row);
                GUILayout.Label($"<b>{u.Name}</b> <color=#D2C5AE>({roleVi} • {rowVi})</color>{statusText}", _logStyle);
                GUILayout.Label($"{stateStatus}  •  Năng lượng: <color=#F2CE68>{u.CurrentEnergy}/{u.MaxEnergy}</color>  •  Tốc: {u.Speed}", _logStyle);

                if (team == TeamSide.Player && u.IsAlive)
                {
                    if (u.AIPolicy != null && CurrentState.CurrentPhase == TurnPhase.Planning)
                    {
                        GUILayout.BeginHorizontal();
                        if (GUILayout.Button($"Phong cách: {BattleUiDescriptions.GetBehaviorPresetVi(u.AIPolicy.BehaviorPreset)}", _btnStyle, GUILayout.Height(20)))
                        {
                            u.AIPolicy.BehaviorPreset = (UnitBehaviorPreset)(((int)u.AIPolicy.BehaviorPreset + 1) % 5);
                        }
                        if (GUILayout.Button($"Mục tiêu: {BattleUiDescriptions.GetTargetPriorityVi(u.AIPolicy.PrimaryTargetRule)}", _btnStyle, GUILayout.Height(20)))
                        {
                            u.AIPolicy.PrimaryTargetRule = (TargetPriorityRule)(((int)u.AIPolicy.PrimaryTargetRule + 1) % 6);
                        }
                        GUILayout.EndHorizontal();
                    }

                    for (int s = 0; s < u.Skills.Count; s++)
                    {
                        var sk = u.Skills[s];
                        if (sk.Slot == SkillSlotType.BasicAttack) continue;

                        GUILayout.BeginHorizontal();
                        string modeVi = BattleUiDescriptions.GetSkillControlModeShortVi(sk.ControlMode);
                        if (GUILayout.Button($"{sk.Name}: {modeVi}", _btnStyle, GUILayout.Height(21)))
                        {
                            sk.ControlMode = (SkillControlMode)(((int)sk.ControlMode + 1) % 3);
                            if (sk.ControlMode == SkillControlMode.Auto &&
                                string.Equals(u.QueuedSkillId, sk.SkillId, StringComparison.Ordinal))
                            {
                                u.QueuedSkillId = null;
                                u.QueuedSkillTargetId = null;
                            }
                        }

                        if ((sk.ControlMode == SkillControlMode.Manual || sk.ControlMode == SkillControlMode.SemiAuto) && sk.IsReady(u.CurrentEnergy))
                        {
                            bool isQueued = string.Equals(u.QueuedSkillId, sk.SkillId, StringComparison.Ordinal);
                            GUI.backgroundColor = isQueued ? new Color(0.24f, 0.78f, 0.88f) : new Color(0.34f, 0.68f, 0.42f);
                            if (GUILayout.Button(isQueued ? "Hủy Chờ" : "Hẹn Dùng", _btnStyle, GUILayout.Width(76), GUILayout.Height(21)))
                            {
                                QueuePlayerSkillForNextTurn(u, sk, out _);
                            }
                            GUI.backgroundColor = Color.white;
                        }
                        GUILayout.EndHorizontal();
                    }
                }

                string skillsCd = "<color=#BCAE98>Kỹ năng:</color> ";
                for (int s = 0; s < u.Skills.Count; s++)
                {
                    var sk = u.Skills[s];
                    bool isQueued = team == TeamSide.Player && string.Equals(u.QueuedSkillId, sk.SkillId, StringComparison.Ordinal);
                    string cdStr = isQueued
                        ? "<color=#4EF4FF>[Đang chờ]</color>"
                        : (sk.CurrentCooldown > 0
                            ? $"<color=#F27870>[Hồi: {sk.CurrentCooldown}]</color>"
                            : (sk.IsReady(u.CurrentEnergy) ? "<color=#7EE09B>[Sẵn sàng]</color>" : $"<color=#D2C5AE>[Thiếu E:{sk.EnergyCost}]</color>"));
                    skillsCd += $"{sk.Name} {cdStr}  ";
                }
                GUILayout.Label(skillsCd, _logStyle);

                GUILayout.EndVertical();
                GUI.backgroundColor = Color.white;
                GUILayout.Space(2);
            }
        }

        public bool QueuePlayerSkillForNextTurn(UnitState caster, SkillInstance skill, out bool isNowQueued)
        {
            isNowQueued = false;
            if (CurrentState == null || caster == null || skill == null) return false;
            if (!caster.IsAlive || caster.IsStunned || TurnManager.IsBattleOver(CurrentState)) return false;
            if (caster.Team != TeamSide.Player || skill.Slot == SkillSlotType.BasicAttack) return false;
            if (skill.ControlMode != SkillControlMode.Manual && skill.ControlMode != SkillControlMode.SemiAuto) return false;
            if (!skill.IsReady(caster.CurrentEnergy)) return false;

            if (string.Equals(caster.QueuedSkillId, skill.SkillId, StringComparison.Ordinal))
            {
                caster.QueuedSkillId = null;
                caster.QueuedSkillTargetId = null;
                isNowQueued = false;
                return true;
            }

            BattlefieldGridView grid = FindFirstObjectByType<BattlefieldGridView>();
            string gridSelectedId = grid != null ? grid.SelectedUnitId : null;
            caster.QueuedSkillId = skill.SkillId;
            caster.QueuedSkillTargetId = gridSelectedId;
            isNowQueued = true;
            return true;
        }

        public bool ExecutePlayerManualSkill(UnitState caster, SkillInstance skill)
        {
            if (CurrentState == null || caster == null || skill == null) return false;
            if (!caster.IsAlive || caster.IsStunned || TurnManager.IsBattleOver(CurrentState)) return false;
            if (CurrentState.CurrentPhase != TurnPhase.Planning) return false;
            if (!skill.IsReady(caster.CurrentEnergy)) return false;

            string targetId = null;
            BattlefieldGridView grid = FindFirstObjectByType<BattlefieldGridView>();
            string gridSelectedId = grid != null ? grid.SelectedUnitId : null;

            if (skill.TargetType == SkillTargetType.SingleEnemy || skill.TargetType == SkillTargetType.EnemyRow)
            {
                if (!string.IsNullOrEmpty(gridSelectedId))
                {
                    for (int i = 0; i < CurrentState.Units.Count; i++)
                    {
                        var selected = CurrentState.Units[i];
                        if (selected != null && selected.InstanceId == gridSelectedId && selected.IsAlive &&
                            selected.Team == TeamSide.Enemy && CombatResolver.IsValidTarget(CurrentState, caster, skill, selected))
                        {
                            targetId = selected.InstanceId;
                            break;
                        }
                    }
                }

                if (string.IsNullOrEmpty(targetId))
                {
                    UnitState bestEnemy = null;
                    for (int i = 0; i < CurrentState.Units.Count; i++)
                    {
                        var candidate = CurrentState.Units[i];
                        if (candidate == null || !candidate.IsAlive || candidate.Team != TeamSide.Enemy) continue;
                        if (!CombatResolver.IsValidTarget(CurrentState, caster, skill, candidate)) continue;

                        if (bestEnemy == null || candidate.CurrentHP < bestEnemy.CurrentHP)
                        {
                            bestEnemy = candidate;
                        }
                    }

                    if (bestEnemy != null)
                    {
                        targetId = bestEnemy.InstanceId;
                    }
                }
            }
            else if (skill.TargetType == SkillTargetType.SingleAlly || skill.TargetType == SkillTargetType.LowestHpAlly)
            {
                UnitState lowestAlly = null;
                for (int i = 0; i < CurrentState.Units.Count; i++)
                {
                    var ally = CurrentState.Units[i];
                    if (ally == null || !ally.IsAlive || ally.Team != TeamSide.Player) continue;
                    if (skill.EffectType == SkillEffectType.ProtectAlly && ally.InstanceId == caster.InstanceId) continue;

                    if (lowestAlly == null || ally.HPPercentage < lowestAlly.HPPercentage ||
                        (Mathf.Approximately(ally.HPPercentage, lowestAlly.HPPercentage) && ally.CurrentHP < lowestAlly.CurrentHP))
                    {
                        lowestAlly = ally;
                    }
                }

                if (lowestAlly == null && skill.TargetType == SkillTargetType.SingleAlly)
                {
                    lowestAlly = caster;
                }

                if (lowestAlly != null)
                {
                    targetId = lowestAlly.InstanceId;
                }
            }

            if (_eventPresenter == null) _eventPresenter = FindFirstObjectByType<CombatEventPresenter>();
            if (_eventPresenter != null)
            {
                _eventPresenter.IsPaused = false;
                _eventPresenter.CapturePreTurnSnapshot(CurrentState);
            }

            if (TurnManager.TryExecuteManualSkill(CurrentState, caster.InstanceId, skill.SkillId, targetId))
            {
                _saveStatusMsg = $"Manual Cast: {caster.Name} used {skill.Name}!";
                return true;
            }
            return false;
        }

        private void DrawBatchSimulatorScreen(float panelWidth)
        {
            GUILayout.Label("GIẢ LẬP CHIẾN ĐẤU TỰ ĐỘNG (BATCH SIMULATOR)", _headerStyle);
            GUILayout.Label("<color=#BCAE98><i>Chạy hàng loạt trận đấu mô phỏng không giao diện để đo tỉ lệ thắng, cân bằng tướng và độ ổn định của AI.</i></color>", _logStyle);

            GUILayout.Space(6);

            GUILayout.BeginVertical(_cardSectionStyle);
            GUILayout.BeginHorizontal();

            GUILayout.Label("<color=#F2CE68><b>Tham số mô phỏng:</b></color>", _logStyle, GUILayout.Width(135));

            if (GUILayout.Button($"Hiệu ứng: {BattleUiDescriptions.GetWorldModifierVi(_simModifier)}", _btnStyle, GUILayout.Height(28)))
            {
                _simModifier = (WorldModifierType)(((int)_simModifier + 1) % 4);
            }

            if (GUILayout.Button($"Phong cách đội: {BattleUiDescriptions.GetBehaviorPresetVi(_simPreset)}", _btnStyle, GUILayout.Height(28)))
            {
                _simPreset = (UnitBehaviorPreset)(((int)_simPreset + 1) % 5);
            }

            string metaTierLabel = _simMetaTierPercent < 0 ? "Đội hiện tại" : $"{_simMetaTierPercent}%";
            if (GUILayout.Button($"Kỹ năng gốc: {metaTierLabel}", _btnStyle, GUILayout.Height(28)))
            {
                _simMetaTierPercent = _simMetaTierPercent == 0 ? 45 : (_simMetaTierPercent == 45 ? 100 : (_simMetaTierPercent == 100 ? -1 : 0));
            }

            GUILayout.EndHorizontal();

            GUILayout.Space(6);

            GUILayout.BeginHorizontal();
            GUI.backgroundColor = new Color(0.32f, 0.68f, 0.44f);
            if (GUILayout.Button("Chạy 50 Trận (Nhanh)", _btnStyle, GUILayout.Height(30)))
            {
                int baseSeed = CurrentRun != null ? CurrentRun.Seed : CampaignGenerator.FixedCampaignSeed;
                _lastSimResult = AIBatchSimulator.RunBatchSimulation(50, baseSeed, _simModifier, _simPreset);
                _simViewTab = 0;
                _saveStatusMsg = $"Hoàn tất giả lập 50 trận ({_lastSimResult.ElapsedMilliseconds:F1}ms)";
            }

            GUI.backgroundColor = new Color(0.32f, 0.62f, 0.78f);
            if (GUILayout.Button("Chạy 100 Trận (Đo Chuẩn)", _btnStyle, GUILayout.Height(30)))
            {
                int baseSeed = CurrentRun != null ? CurrentRun.Seed : CampaignGenerator.FixedCampaignSeed;
                _lastSimResult = AIBatchSimulator.RunBatchSimulation(100, baseSeed, _simModifier, _simPreset);
                _simViewTab = 0;
                _saveStatusMsg = $"Hoàn tất giả lập 100 trận ({_lastSimResult.ElapsedMilliseconds:F1}ms)";
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.Space(4);

            GUILayout.BeginHorizontal();
            GUI.backgroundColor = new Color(0.84f, 0.66f, 0.26f);
            if (GUILayout.Button("Kiểm Tra Cân Bằng & QA (7 Bộ Test)", _btnStyle, GUILayout.Height(30)))
            {
                int baseSeed = CampaignGenerator.FixedCampaignSeed;
                try
                {
                    _qaAuditReport = QAAndBalanceAuditor.RunFullQAAudit(baseSeed);
                    _simViewTab = 1;
                    _saveStatusMsg = "Hoàn tất kiểm tra QA & cân bằng!";
                }
                catch (System.Exception ex)
                {
                    _qaAuditReport = $"[LỖI KIỂM TRA]: {ex.Message}\n{ex.StackTrace}";
                    _simViewTab = 1;
                    _saveStatusMsg = "Kiểm tra QA gặp lỗi!";
                }
            }

            GUI.backgroundColor = new Color(0.30f, 0.70f, 0.60f);
            if (GUILayout.Button("Đo Đường Cong Độ Khó 3 Mốc (0/45/100%)", _btnStyle, GUILayout.Height(30)))
            {
                ThreeTierBenchmarkResult curve = AIBatchSimulator.RunThreeTierDifficultyBenchmark(20, CampaignGenerator.FixedCampaignSeed);
                _qaAuditReport = !string.IsNullOrEmpty(curve.SummaryReport)
                    ? curve.SummaryReport
                    : $"=== ĐƯỜNG CONG ĐỘ KHÓ 3 MỐC ===\nMốc đầu (0%): {curve.Run1ZeroMetaWinRate:F1}%\nGiữa game (45%): {curve.Mid45MetaWinRate:F1}%\nCuối game (100%): {curve.Endgame100MetaWinRate:F1}%";
                _simViewTab = 1;
                _saveStatusMsg = $"Đo 3 mốc hoàn tất: {curve.Run1ZeroMetaWinRate:F0}% → {curve.Mid45MetaWinRate:F0}% → {curve.Endgame100MetaWinRate:F0}%";
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.Space(4);

            // Hàng kiểm thử giới hạn tầng Endless Mode
            GUILayout.BeginHorizontal();
            GUI.backgroundColor = new Color(0.60f, 0.42f, 0.80f);
            if (GUILayout.Button("Đo Tầng Tối Đa Endless (10 Run)", _btnStyle, GUILayout.Height(30)))
            {
                RunEndlessSimulationFromUi(compareNineTiers: false);
            }

            GUI.backgroundColor = new Color(0.46f, 0.50f, 0.82f);
            if (GUILayout.Button("Kiểm Thử 9 Mốc Endless (0% -> 100%)", _btnStyle, GUILayout.Height(30)))
            {
                RunEndlessSimulationFromUi(compareNineTiers: true);
            }

            GUI.backgroundColor = new Color(0.36f, 0.31f, 0.25f);
            if (GUILayout.Button($"Trần: {_endlessFloorCap}T", _btnStyle, GUILayout.Height(30), GUILayout.Width(82)))
            {
                _endlessFloorCap = _endlessFloorCap == 25 ? 40 : (_endlessFloorCap == 40 ? 60 : 25);
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.Space(4);

            // Hàng kiểm thử tiến trình 10 vòng lặp vượt 4 Map đầu (tính đủ Relic + Mảnh Chỉ Số + Shop + Skill Tree)
            GUILayout.BeginHorizontal();
            GUI.backgroundColor = new Color(0.86f, 0.52f, 0.22f);
            if (GUILayout.Button("Test 10 Vòng Lặp Vượt 4 Map (Relic + Mảnh + Skill Tree)", _btnStyle, GUILayout.Height(32)))
            {
                RunFourMapProgressionAuditFromUi();
            }

            GUI.backgroundColor = _lastFourMapAudit != null ? new Color(0.28f, 0.62f, 0.50f) : new Color(0.32f, 0.34f, 0.38f);
            if (GUILayout.Button("Xuất .TXT + .CSV", _btnStyle, GUILayout.Height(32), GUILayout.Width(130)))
            {
                ExportFourMapAuditReportToDisk();
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();

            GUILayout.Space(6);

            GUILayout.BeginHorizontal();

            GUI.backgroundColor = _simViewTab == 0 ? new Color(0.32f, 0.62f, 0.78f) : Color.white;
            string matchTabTitle = _lastSimResult != null ? $"1. 5v5 ({_lastSimResult.TotalBattles} trận)" : "1. 5v5";
            if (GUILayout.Button(matchTabTitle, _btnStyle, GUILayout.Height(26)))
            {
                _simViewTab = 0;
            }

            GUI.backgroundColor = _simViewTab == 1 ? new Color(0.84f, 0.66f, 0.26f) : Color.white;
            string qaTabTitle = !string.IsNullOrEmpty(_qaAuditReport) ? "2. QA Audit (Đã có)" : "2. QA Audit";
            if (GUILayout.Button(qaTabTitle, _btnStyle, GUILayout.Height(26)))
            {
                _simViewTab = 1;
            }

            GUI.backgroundColor = _simViewTab == 2 ? new Color(0.60f, 0.42f, 0.80f) : Color.white;
            string endlessTabTitle = _lastEndlessResult != null ? $"3. Giới Hạn Endless (T{_lastEndlessResult.MaxFloorReached})" : "3. Giới Hạn Endless";
            if (GUILayout.Button(endlessTabTitle, _btnStyle, GUILayout.Height(26)))
            {
                _simViewTab = 2;
            }

            GUI.backgroundColor = _simViewTab == 3 ? new Color(0.32f, 0.68f, 0.44f) : Color.white;
            if (GUILayout.Button("4. 5v5 + QA", _btnStyle, GUILayout.Height(26)))
            {
                _simViewTab = 3;
            }

            GUI.backgroundColor = _simViewTab == 4 ? new Color(0.86f, 0.52f, 0.22f) : Color.white;
            string fourMapTabTitle = _lastFourMapAudit != null
                ? $"5. 4 Map ({_lastFourMapAudit.AvgRunsToClear:F1}R)"
                : "5. Test 4 Map";
            if (GUILayout.Button(fourMapTabTitle, _btnStyle, GUILayout.Height(26)))
            {
                _simViewTab = 4;
            }

            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.Space(6);

            if (_simViewTab == 0)
            {
                DrawMatchSimulationSection(panelWidth, isCompact: false);
            }
            else if (_simViewTab == 1)
            {
                DrawQAAuditSection(isCompact: false);
            }
            else if (_simViewTab == 2)
            {
                DrawEndlessBenchmarkSection(panelWidth);
            }
            else if (_simViewTab == 4)
            {
                DrawFourMapProgressionSection(panelWidth);
            }
            else
            {
                DrawMatchSimulationSection(panelWidth, isCompact: true);
                GUILayout.Space(6);
                DrawQAAuditSection(isCompact: true);
            }
        }

        public void RunFourMapProgressionAuditFromUi()
        {
            int baseSeed = CurrentRun != null ? CurrentRun.Seed : CampaignGenerator.FixedCampaignSeed;
            try
            {
                _lastFourMapAudit = FourMapProgressionAuditor.RunFourMapProgressionAudit(
                    FourMapProgressionAuditor.DefaultTrialCount,
                    baseSeed,
                    FourMapProgressionAuditor.DefaultMaxRunsPerTrial,
                    _simPreset,
                    SavedFormation);
                _simViewTab = 4;
                _fourMapReportScrollPos = Vector2.zero;
                _saveStatusMsg = _lastFourMapAudit.TrialsClearedCount > 0
                    ? $"Hoàn tất 10 vòng lặp 4 Map: TB {_lastFourMapAudit.AvgRunsToClear:F2} Run (Min {_lastFourMapAudit.MinRunsToClear} / Max {_lastFourMapAudit.MaxRunsToClear}) trong {_lastFourMapAudit.ElapsedMilliseconds:F0}ms"
                    : $"Hoàn tất 10 vòng lặp 4 Map: 0/10 vượt được trong trần {FourMapProgressionAuditor.DefaultMaxRunsPerTrial} Run!";
            }
            catch (Exception ex)
            {
                _saveStatusMsg = $"Test 4 Map gặp lỗi: {ex.Message}";
            }
        }

        public void ExportFourMapAuditReportToDisk()
        {
            if (_lastFourMapAudit == null)
            {
                _saveStatusMsg = "Hãy chạy 'Test 10 Vòng Lặp Vượt 4 Map' trước khi xuất báo cáo.";
                return;
            }

            try
            {
                string reportsDir = Path.Combine(Application.persistentDataPath, "BalanceReports");
                if (!Directory.Exists(reportsDir))
                {
                    Directory.CreateDirectory(reportsDir);
                }

                string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                string txtPath = Path.Combine(reportsDir, $"four_map_balance_{stamp}.txt");
                string csvPath = Path.Combine(reportsDir, $"four_map_balance_{stamp}.csv");

                File.WriteAllText(txtPath, _lastFourMapAudit.SummaryReport ?? string.Empty);
                File.WriteAllText(csvPath, _lastFourMapAudit.CsvReport ?? string.Empty);

                _lastExportedReportPath = txtPath;
                _saveStatusMsg = $"Đã xuất báo cáo .TXT & .CSV vào: {reportsDir}";
            }
            catch (Exception ex)
            {
                _saveStatusMsg = $"Xuất báo cáo thất bại: {ex.Message}";
            }
        }

        private void DrawFourMapProgressionSection(float panelWidth)
        {
            if (_lastFourMapAudit == null)
            {
                GUILayout.Label("Chưa có dữ liệu Test 10 Vòng Lặp Vượt 4 Map.\nBấm nút 'Test 10 Vòng Lặp Vượt 4 Map (Relic + Mảnh + Skill Tree)' ở trên để bắt đầu.", _logStyle);
                return;
            }

            GUILayout.Label("KẾT QUẢ KIỂM THỬ 10 VÒNG LẶP VƯỢT 4 MAP ĐẦU (RELIC + MẢNH CHỈ SỐ + SKILL TREE)", _subHeaderStyle);

            GUILayout.BeginHorizontal();

            GUILayout.BeginVertical(_cardSectionStyle, GUILayout.Width(panelWidth * 0.34f));
            string avgRunsText = _lastFourMapAudit.TrialsClearedCount > 0
                ? $"TB: {_lastFourMapAudit.AvgRunsToClear:F2} Run"
                : "Chưa vượt được";
            GUILayout.Label($"<color=#F2CE68><b>{avgRunsText}</b></color>", _headerStyle);
            GUILayout.Label($"Min: {_lastFourMapAudit.MinRunsToClear} • Max: {_lastFourMapAudit.MaxRunsToClear} • Trung vị: {_lastFourMapAudit.MedianRunsToClear:F1}", _logStyle);
            GUILayout.EndVertical();

            GUILayout.BeginVertical(_cardSectionStyle, GUILayout.Width(panelWidth * 0.34f));
            GUILayout.Label($"<color=#7CE0F4><b>Qua 4 Map: {_lastFourMapAudit.TrialsClearedCount}/{_lastFourMapAudit.TrialCount} ({_lastFourMapAudit.ClearRatePercent:F0}%)</b></color>", _headerStyle);
            GUILayout.Label($"Meta lúc thắng TB: Lv.{_lastFourMapAudit.AvgFinalMetaLevels:F1}/{MetaSkillCatalog.TotalMaxLevels} ({_lastFourMapAudit.AvgFinalMetaPercent:F0}%)", _logStyle);
            GUILayout.EndVertical();

            GUILayout.BeginVertical(_cardSectionStyle);
            GUILayout.Label($"<color=#9AE8A4><b>Run Thắng TB: {_lastFourMapAudit.AvgWinningRunRelics:F1} Relic</b></color>", _headerStyle);
            GUILayout.Label($"{_lastFourMapAudit.AvgWinningRunStatShards:F1} Mảnh đơn • {_lastFourMapAudit.AvgWinningRunTeamShards:F1} Mảnh Đội • {_lastFourMapAudit.ElapsedMilliseconds:F0}ms", _logStyle);
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(_lastExportedReportPath))
            {
                GUILayout.Label($"<color=#9AE8A4>File báo cáo gần nhất: {_lastExportedReportPath}</color>", _logStyle);
            }

            GUILayout.Space(4);

            _fourMapReportScrollPos = GUILayout.BeginScrollView(_fourMapReportScrollPos, _cardSectionStyle, GUILayout.ExpandHeight(true));
            GUILayout.Label(_lastFourMapAudit.SummaryReport ?? string.Empty, _logStyle);
            GUILayout.EndScrollView();
        }

        public void RunEndlessSimulationFromUi(bool compareNineTiers)
        {
            int baseSeed = CurrentRun != null ? CurrentRun.Seed : CampaignGenerator.FixedCampaignSeed;
            if (compareNineTiers)
            {
                _lastEndlessResult = AIBatchSimulator.RunEndlessNineMilestoneBenchmark(8, baseSeed, _simPreset, _endlessFloorCap);
                _simViewTab = 2;
                _saveStatusMsg = $"Kiểm thử 9 mốc Endless hoàn tất ({_lastEndlessResult.ElapsedMilliseconds:F0}ms)";
            }
            else
            {
                MetaProgressionState customMeta = _simMetaTierPercent < 0 ? MetaState : null;
                List<UnitTemplateSaveEntry> formation = _simMetaTierPercent < 0 ? SavedFormation : null;
                int metaTier = _simMetaTierPercent < 0 ? 100 : _simMetaTierPercent;
                _lastEndlessResult = AIBatchSimulator.RunEndlessDepthBenchmark(
                    10,
                    baseSeed,
                    metaTier,
                    _simPreset,
                    _endlessFloorCap,
                    customMeta,
                    formation);
                _simViewTab = 2;
                _saveStatusMsg = $"Endless đạt cao nhất Tầng {_lastEndlessResult.MaxFloorReached} (TB {_lastEndlessResult.AverageFloorReached:F1}) trong {_lastEndlessResult.ElapsedMilliseconds:F0}ms";
            }
        }

        private void DrawEndlessBenchmarkSection(float panelWidth)
        {
            if (_lastEndlessResult != null)
            {
                GUILayout.Label("KẾT QUẢ KIỂM THỬ TẦNG TỐI ĐA ENDLESS MODE", _subHeaderStyle);

                GUILayout.BeginHorizontal();

                GUILayout.BeginVertical(_cardSectionStyle, GUILayout.Width(panelWidth * 0.34f));
                GUILayout.Label($"<color=#F2CE68><b>Cao Nhất: Tầng {_lastEndlessResult.MaxFloorReached}</b></color>", _headerStyle);
                GUILayout.Label($"Endless +{_lastEndlessResult.MaxEndlessDepth} • Qua sạch: Tầng {_lastEndlessResult.MaxFloorCleared}", _logStyle);
                GUILayout.EndVertical();

                GUILayout.BeginVertical(_cardSectionStyle, GUILayout.Width(panelWidth * 0.36f));
                GUILayout.Label($"<color=#7CE0F4><b>Trung Bình: Tầng {_lastEndlessResult.AverageFloorReached:F1}</b></color>", _headerStyle);
                GUILayout.Label($"Vào Endless: {_lastEndlessResult.EndlessEntryRate:F0}% • Boss Endless TB: {_lastEndlessResult.AverageEndlessBossesDefeated:F1}", _logStyle);
                GUILayout.EndVertical();

                GUILayout.BeginVertical(_cardSectionStyle);
                GUILayout.Label($"<color=#D8A4F4><b>Tốc Độ: {_lastEndlessResult.ElapsedMilliseconds:F0} ms</b></color>", _headerStyle);
                GUILayout.Label($"Mảnh TB: +{_lastEndlessResult.AverageShardsEarned:F0} • Chạm trần: {_lastEndlessResult.RunsHitCap}/{_lastEndlessResult.RunCount}", _logStyle);
                GUILayout.EndVertical();

                GUILayout.EndHorizontal();

                GUILayout.Space(4);

                GUILayout.BeginHorizontal();
                GUILayout.Label("CHI TIẾT TỪNG RUN & ĐIỂM NGHẼN ENDLESS", _subHeaderStyle);
                if (GUILayout.Button("Xóa Báo Cáo", _btnStyle, GUILayout.Width(110), GUILayout.Height(22)))
                {
                    _lastEndlessResult = null;
                    GUILayout.EndHorizontal();
                    return;
                }
                GUILayout.EndHorizontal();

                _endlessReportScrollPos = GUILayout.BeginScrollView(_endlessReportScrollPos, _cardSectionStyle, GUILayout.Height(200));
                GUILayout.TextArea(_lastEndlessResult.SummaryReport, _logStyle);
                GUILayout.EndScrollView();
            }
            else
            {
                GUILayout.BeginVertical(_cardSectionStyle);
                GUILayout.Label("Chưa có dữ liệu kiểm thử Endless. Chọn mốc <b>Kỹ năng gốc</b> (0% / 45% / 100% / Đội hiện tại) và <b>Trần</b>, rồi bấm <b>Đo Tầng Tối Đa Endless (10 Run)</b> hoặc <b>Kiểm Thử 9 Mốc Endless</b>.", _logStyle);
                GUILayout.EndVertical();
            }
        }

        private void DrawMatchSimulationSection(float panelWidth, bool isCompact)
        {
            if (_lastSimResult != null)
            {
                GUILayout.Label("CHỈ SỐ THỐNG KÊ MÔ PHỎNG", _subHeaderStyle);

                GUILayout.BeginHorizontal();

                GUILayout.BeginVertical(_cardSectionStyle, GUILayout.Width(panelWidth * 0.28f));
                string winColor = _lastSimResult.PlayerWinRate >= 50f ? "#7EE09B" : "#F2CE68";
                GUILayout.Label($"<color={winColor}><b>Tỉ Lệ Thắng: {_lastSimResult.PlayerWinRate:F1}%</b></color>", _headerStyle);
                GUILayout.Label($"Thắng: {_lastSimResult.PlayerWins} • Thua: {_lastSimResult.EnemyWins} • Hòa: {_lastSimResult.Draws}", _logStyle);
                GUILayout.EndVertical();

                GUILayout.BeginVertical(_cardSectionStyle, GUILayout.Width(panelWidth * 0.36f));
                GUILayout.Label($"<color=#7CE0F4><b>Số Lượt TB: {_lastSimResult.AverageTurns:F1}</b></color>", _headerStyle);
                GUILayout.Label($"Đổi chiến thuật: {_lastSimResult.TotalStrategyAdaptations} ({(float)_lastSimResult.TotalStrategyAdaptations / _lastSimResult.TotalBattles:F1}/trận)", _logStyle);
                GUILayout.EndVertical();

                GUILayout.BeginVertical(_cardSectionStyle);
                GUILayout.Label($"<color=#D8A4F4><b>Tốc Độ: {_lastSimResult.ElapsedMilliseconds:F1} ms</b></color>", _headerStyle);
                GUILayout.Label($"Trung bình: {_lastSimResult.ElapsedMilliseconds / _lastSimResult.TotalBattles:F2} ms/trận", _logStyle);
                GUILayout.EndVertical();

                GUILayout.EndHorizontal();

                GUILayout.Space(4);

                GUILayout.Label("CHI TIẾT BÁO CÁO MÔ PHỎNG", _subHeaderStyle);
                float scrollHeight = isCompact ? 105 : 165;
                _simReportScrollPos = GUILayout.BeginScrollView(_simReportScrollPos, _cardSectionStyle, GUILayout.Height(scrollHeight));
                GUILayout.TextArea(_lastSimResult.SummaryReport, _logStyle);
                GUILayout.EndScrollView();
            }
            else
            {
                GUILayout.BeginVertical(_cardSectionStyle);
                GUILayout.Label("Chưa có dữ liệu giả lập. Nhấn <b>Chạy 50 Trận</b> hoặc <b>Chạy 100 Trận</b> ở trên để chạy mô phỏng ngay.", _logStyle);
                GUILayout.EndVertical();
            }
        }

        private void DrawQAAuditSection(bool isCompact)
        {
            if (!string.IsNullOrEmpty(_qaAuditReport))
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("BÁO CÁO KIỂM TRA QA & CÂN BẰNG TỰ ĐỘNG", _headerStyle);
                if (GUILayout.Button("Xóa Báo Cáo", _btnStyle, GUILayout.Width(110), GUILayout.Height(22)))
                {
                    _qaAuditReport = null;
                }
                GUILayout.EndHorizontal();

                float scrollHeight = isCompact ? 140 : 240;
                _qaAuditScrollPos = GUILayout.BeginScrollView(_qaAuditScrollPos, _cardSectionStyle, GUILayout.Height(scrollHeight));
                GUILayout.TextArea(_qaAuditReport, _logStyle);
                GUILayout.EndScrollView();
            }
            else
            {
                GUILayout.BeginVertical(_cardSectionStyle);
                GUILayout.Label("Chưa chạy kiểm tra QA. Nhấn <b>Chạy Kiểm Tra Cân Bằng & QA</b> ở trên để rà soát toàn bộ logic và chỉ số.", _logStyle);
                GUILayout.EndVertical();
            }
        }

        public bool HasSaveFile()
        {
            return HasAnySaveSlots();
        }

        public bool HasAnySaveSlots()
        {
            List<SaveSlotSummary> slots = SaveSystem.ListSlotSummaries(SavesDirectoryPath);
            _hasResumableRunSave = slots.Count > 0;
            return _hasResumableRunSave;
        }

        public List<SaveSlotSummary> GetSaveSlotSummaries()
        {
            return SaveSystem.ListSlotSummaries(SavesDirectoryPath);
        }

        public bool HasActiveRunInCurrentSlot()
        {
            return CurrentRun != null && !CurrentRun.IsRunFailed && !CurrentRun.IsRunCompleted;
        }

        public void BumpProfileRevision()
        {
            ProfileRevision++;
        }

        public void StartNewProfileToHub()
        {
            FloatingTextView ftv = FindFirstObjectByType<FloatingTextView>();
            ftv?.ClearAll();

            ActiveSlotId = null;
            ActiveSlotName = "Chiến Đoàn Mới (Chưa Lưu)";
            MetaState = new MetaProgressionState();
            SavedFormation = CampaignGenerator.CreateDefaultFormationTemplates();
            CurrentRun = null;
            CurrentState = null;
            FormationPrepState = null;
            IsDebugMode = false;
            IsFinalGameOverModalOpen = false;
            IsSkillTreeModalOpen = false;
            IsSaveSlotModalOpen = false;
            IsPolicyModalOpen = false;
            AIDebugOverlayUI aiDebug = FindFirstObjectByType<AIDebugOverlayUI>();
            aiDebug?.SetVisible(false);

            ScreenMode = SandboxScreenMode.WarbandHub;
            TryTriggerAutoSave("Trại Chiến Đoàn", isMajorMilestone: true);
            BumpProfileRevision();
            _saveStatusMsg = "Khởi tạo Chiến Đoàn mới tại Trại (chưa ghi file Save).";
        }

        public bool LoadSaveSlot(string slotId)
        {
            if (string.IsNullOrEmpty(slotId)) return false;
            SaveSlotData slot = SaveSystem.LoadSlotFromDirectory(SavesDirectoryPath, slotId);
            if (slot == null)
            {
                _saveStatusMsg = $"Không thể đọc File Save '{slotId}'.";
                return false;
            }

            FloatingTextView ftv = FindFirstObjectByType<FloatingTextView>();
            ftv?.ClearAll();

            ActiveSlotId = slot.SlotId;
            ActiveSlotName = string.IsNullOrWhiteSpace(slot.SlotName) ? slot.SlotId : slot.SlotName;
            MetaState = slot.Meta ?? new MetaProgressionState();
            SavedFormation = (slot.SavedFormation != null && slot.SavedFormation.Count > 0)
                ? UnitTemplateSaveEntry.CloneList(slot.SavedFormation)
                : CampaignGenerator.CreateDefaultFormationTemplates();
            CurrentRun = slot.HasResumableRun ? slot.ActiveRun : null;
            CurrentState = null;
            FormationPrepState = null;
            IsDebugMode = false;
            IsFinalGameOverModalOpen = false;
            IsSkillTreeModalOpen = false;
            IsSaveSlotModalOpen = false;
            IsPolicyModalOpen = false;
            AIDebugOverlayUI aiDebug = FindFirstObjectByType<AIDebugOverlayUI>();
            aiDebug?.SetVisible(false);

            if (HasActiveRunInCurrentSlot())
            {
                if (CurrentRun.PendingRewards != null && CurrentRun.PendingRewards.Count > 0)
                {
                    ScreenMode = SandboxScreenMode.PostBattleReward;
                }
                else if (CurrentRun.PendingShopOffers != null && CurrentRun.PendingShopOffers.Count > 0)
                {
                    ScreenMode = SandboxScreenMode.Shop;
                }
                else
                {
                    ScreenMode = SandboxScreenMode.CampaignMap;
                }
                ApplyBiomeCameraTint();
                BumpProfileRevision();
                _saveStatusMsg = $"Đã nạp File Save '{ActiveSlotName}' — tiếp tục tại Tầng {CurrentRun.CurrentFloor + 1}.";
            }
            else
            {
                ScreenMode = SandboxScreenMode.WarbandHub;
                BumpProfileRevision();
                _saveStatusMsg = $"Đã nạp File Save '{ActiveSlotName}' ({MetaState.CrownShards} Shards).";
            }
            return true;
        }

        public string SaveToNewSlot(string customName = null)
        {
            try
            {
                string slotId = SaveSystem.GenerateNextSlotId(SavesDirectoryPath, out string defaultName);
                string cleanCustom = SaveSystem.NormalizeCustomSlotName(customName, 40);
                string resolvedName = string.IsNullOrEmpty(cleanCustom) ? defaultName : cleanCustom;
                SaveSlotData slot = BuildCurrentSlotDataSnapshot(slotId, resolvedName);
                slot.IsAutoSave = false;
                SaveSystem.SaveSlotToDirectory(slot, SavesDirectoryPath);
                ActiveSlotId = slot.SlotId;
                ActiveSlotName = slot.SlotName;
                RefreshHasResumableRunSave();
                BumpProfileRevision();
                _audioManager?.PlayShardBank();
                _saveStatusMsg = $"Đã lưu vào File Save mới: {ActiveSlotName}";
                return slot.SlotId;
            }
            catch (Exception ex)
            {
                _saveStatusMsg = $"Lưu thất bại: {ex.Message}";
                return null;
            }
        }

        public bool RenameSaveSlot(string slotId, string newName)
        {
            if (string.IsNullOrEmpty(slotId)) return false;
            string cleanName = SaveSystem.NormalizeCustomSlotName(newName, 40);
            if (string.IsNullOrEmpty(cleanName))
            {
                _saveStatusMsg = "Tên bản lưu không được để trống.";
                return false;
            }

            try
            {
                if (!SaveSystem.RenameSlotInDirectory(SavesDirectoryPath, slotId, cleanName))
                {
                    _saveStatusMsg = "Không thể đổi tên bản lưu.";
                    return false;
                }

                if (ActiveSlotId == slotId)
                {
                    ActiveSlotName = cleanName;
                }
                BumpProfileRevision();
                _saveStatusMsg = $"Đã đổi tên bản lưu thành '{cleanName}'.";
                return true;
            }
            catch (Exception ex)
            {
                _saveStatusMsg = $"Đổi tên thất bại: {ex.Message}";
                return false;
            }
        }

        public bool OverwriteSaveSlot(string slotId)
        {
            if (string.IsNullOrEmpty(slotId)) return false;
            if (SaveSystem.IsAutoSaveSlotId(slotId))
            {
                _saveStatusMsg = "Không thể ghi đè tay lên ô Auto-Save. Hãy lưu vào Ô Mới hoặc bản lưu tay.";
                return false;
            }
            try
            {
                SaveSlotData existing = SaveSystem.LoadSlotFromDirectory(SavesDirectoryPath, slotId);
                if (existing != null && existing.IsAutoSave)
                {
                    _saveStatusMsg = "Không thể ghi đè tay lên ô Auto-Save. Hãy lưu vào Ô Mới hoặc bản lưu tay.";
                    return false;
                }
                string slotName = (existing != null && !string.IsNullOrWhiteSpace(existing.SlotName))
                    ? existing.SlotName
                    : $"Chiến Đoàn ({slotId})";

                SaveSlotData slot = BuildCurrentSlotDataSnapshot(slotId, slotName);
                slot.IsAutoSave = false;
                SaveSystem.SaveSlotToDirectory(slot, SavesDirectoryPath);
                ActiveSlotId = slot.SlotId;
                ActiveSlotName = slot.SlotName;
                RefreshHasResumableRunSave();
                BumpProfileRevision();
                _audioManager?.PlayShardBank();
                _saveStatusMsg = $"Đã ghi đè File Save: {ActiveSlotName}";
                return true;
            }
            catch (Exception ex)
            {
                _saveStatusMsg = $"Ghi đè thất bại: {ex.Message}";
                return false;
            }
        }

        public void DeleteSaveSlot(string slotId)
        {
            if (string.IsNullOrEmpty(slotId)) return;
            SaveSystem.DeleteSlotFromDirectory(SavesDirectoryPath, slotId);
            if (ActiveSlotId == slotId)
            {
                ActiveSlotId = null;
                ActiveSlotName = "Chiến Đoàn Mới (Chưa Lưu)";
            }
            RefreshHasResumableRunSave();
            BumpProfileRevision();
            _saveStatusMsg = $"Đã xóa File Save {slotId}.";
        }

        public void WipeAllSaveSlots()
        {
            SaveSystem.DeleteAllSlots(SavesDirectoryPath);
            SaveSystem.DeleteMetaSaveFile(MetaSaveFilePath);
            SaveSystem.DeleteRunSaveFile(SaveFilePath);
            ActiveSlotId = null;
            ActiveSlotName = "Chiến Đoàn Mới (Chưa Lưu)";
            MetaState = new MetaProgressionState();
            SavedFormation = CampaignGenerator.CreateDefaultFormationTemplates();
            CurrentRun = null;
            CurrentState = null;
            FormationPrepState = null;
            _hasResumableRunSave = false;
            BumpProfileRevision();
            _saveStatusMsg = "Đã xóa sạch toàn bộ File Save.";
        }

        private SaveSlotData BuildCurrentSlotDataSnapshot(string slotId, string slotName)
        {
            if (ScreenMode == SandboxScreenMode.FormationPrep &&
                FormationPrepState != null &&
                FormationPrepState.Units != null &&
                FormationPrepState.Units.Count > 0)
            {
                SavedFormation = UnitTemplateSaveEntry.CaptureFromRoster(FormationPrepState.Units);
                if (HasActiveRunInCurrentSlot() && CurrentRun.PlayerRoster != null)
                {
                    UnitTemplateSaveEntry.ApplyToRoster(SavedFormation, CurrentRun.PlayerRoster);
                }
            }

            if (SavedFormation == null || SavedFormation.Count == 0)
            {
                SavedFormation = CampaignGenerator.CreateDefaultFormationTemplates();
            }

            return new SaveSlotData
            {
                SchemaVersion = SaveSlotData.CurrentSchemaVersion,
                SlotId = slotId,
                SlotName = slotName,
                Meta = MetaState != null ? MetaState.Clone() : new MetaProgressionState(),
                SavedFormation = UnitTemplateSaveEntry.CloneList(SavedFormation),
                ActiveRun = HasActiveRunInCurrentSlot() ? CurrentRun : null
            };
        }

        private void TryTriggerAutoSave(string contextLabel, bool isMajorMilestone, bool forcePeriodicTrigger = false)
        {
            if (!AutoSaveEnabled || IsDebugMode || ScreenMode == SandboxScreenMode.MainMenu)
            {
                return;
            }

            if (AutoSaveFrequency == AutoSaveFrequencyMode.BossAndHubOnly && !isMajorMilestone)
            {
                return;
            }

            if (AutoSaveFrequency == AutoSaveFrequencyMode.Periodic3Min && !forcePeriodicTrigger && !isMajorMilestone)
            {
                return;
            }

            try
            {
                SaveSlotData snapshot = BuildCurrentSlotDataSnapshot(string.Empty, string.Empty);
                SaveSlotData saved = SaveSystem.SaveAutoSaveSlot(snapshot, SavesDirectoryPath, contextLabel, SaveSystem.MaxAutoSaveSlots);
                if (saved != null)
                {
                    _periodicAutoSaveTimer = 0f;
                    RefreshHasResumableRunSave();
                    BumpProfileRevision();
                    string toastMsg = string.IsNullOrWhiteSpace(contextLabel)
                        ? "Đã tự động lưu"
                        : $"Đã tự động lưu • {contextLabel}";
                    OnAutoSaveTriggered?.Invoke(toastMsg);
                }
            }
            catch (Exception ex)
            {
                _saveStatusMsg = $"Auto-Save thất bại: {ex.Message}";
            }
        }

        public List<UnitState> BuildPreviewWarbandForHub()
        {
            var units = CampaignGenerator.CreateDefaultPlayerWarband();
            if (SavedFormation != null && SavedFormation.Count > 0)
            {
                UnitTemplateSaveEntry.ApplyToRoster(SavedFormation, units);
            }
            if (MetaState != null)
            {
                MetaSkillCatalog.ApplyMetaStatBonusesToRoster(units, MetaState);
            }
            return units;
        }

        public void StartNewStageFromHub(int seed = 0)
        {
            StartNewRun(seed);
        }

        public bool ContinueStageFromHub()
        {
            if (!HasActiveRunInCurrentSlot())
            {
                _saveStatusMsg = "Chưa có màn chơi dở trong hồ sơ này.";
                return false;
            }

            FloatingTextView ftv = FindFirstObjectByType<FloatingTextView>();
            ftv?.ClearAll();

            CurrentState = null;
            FormationPrepState = null;
            IsDebugMode = false;
            IsFinalGameOverModalOpen = false;
            IsSkillTreeModalOpen = false;
            IsSaveSlotModalOpen = false;
            AIDebugOverlayUI aiDebug = FindFirstObjectByType<AIDebugOverlayUI>();
            aiDebug?.SetVisible(false);

            bool hasShopOffers = CurrentRun.PendingShopOffers != null && CurrentRun.PendingShopOffers.Count > 0;
            bool hasPendingRewards = CurrentRun.PendingRewards != null && CurrentRun.PendingRewards.Count > 0;
            ScreenMode = hasShopOffers
                ? SandboxScreenMode.Shop
                : (hasPendingRewards ? SandboxScreenMode.PostBattleReward : SandboxScreenMode.CampaignMap);
            BumpProfileRevision();
            return true;
        }

        public void EnterFormationPrep()
        {
            FloatingTextView ftv = FindFirstObjectByType<FloatingTextView>();
            ftv?.ClearAll();

            var prepUnits = BuildPreviewWarbandForHub();
            FormationPrepState = new BattleState
            {
                RunSeed = CampaignGenerator.FixedCampaignSeed,
                CurrentTurn = 1,
                CurrentPhase = TurnPhase.Planning,
                PlayerSquadStrategy = SquadStrategyType.Balanced,
                EnemySquadStrategy = SquadStrategyType.Balanced,
                ActiveBiome = BiomeType.RuinedCity,
                ActiveModifier = WorldModifierType.None,
                ActiveMeta = MetaState != null ? MetaState.Clone() : new MetaProgressionState()
            };

            for (int i = 0; i < prepUnits.Count; i++)
            {
                FormationPrepState.Units.Add(prepUnits[i]);
            }

            IsDebugMode = false;
            IsFinalGameOverModalOpen = false;
            IsSkillTreeModalOpen = false;
            IsSaveSlotModalOpen = false;
            ScreenMode = SandboxScreenMode.FormationPrep;
            ApplyBiomeCameraTint();
            BumpProfileRevision();
            _saveStatusMsg = "Kéo & thả tướng sang bất kỳ ô 3×3 nào để sắp xếp đội hình.";
        }

        public void SaveFormationPrep()
        {
            if (FormationPrepState != null && FormationPrepState.Units != null && FormationPrepState.Units.Count > 0)
            {
                SavedFormation = UnitTemplateSaveEntry.CaptureFromRoster(FormationPrepState.Units);
            }

            if (HasActiveRunInCurrentSlot() && CurrentRun.PlayerRoster != null)
            {
                UnitTemplateSaveEntry.ApplyToRoster(SavedFormation, CurrentRun.PlayerRoster);
            }

            TryTriggerAutoSave("Đội hình", isMajorMilestone: false);
            BumpProfileRevision();
            _saveStatusMsg = AutoSaveEnabled
                ? "Đã lưu Đội Hình & Chiến Thuật (Auto-Save đang bật)."
                : "Đã lưu Đội Hình & Chiến Thuật tạm thời (Bấm 'Lưu Tiến Trình' ở Trại để tạo File Save).";
        }

        public void ResetFormationPrepToDefault()
        {
            SavedFormation = CampaignGenerator.CreateDefaultFormationTemplates();
            if (ScreenMode == SandboxScreenMode.FormationPrep)
            {
                EnterFormationPrep();
            }
            else
            {
                BumpProfileRevision();
            }
            _saveStatusMsg = "Đã khôi phục Đội Hình & AI Policy mặc định.";
        }

        public void ReturnToWarbandHub()
        {
            FloatingTextView ftv = FindFirstObjectByType<FloatingTextView>();
            ftv?.ClearAll();

            FormationPrepState = null;
            IsDebugMode = false;
            IsFinalGameOverModalOpen = false;
            IsSkillTreeModalOpen = false;
            IsSaveSlotModalOpen = false;
            IsPolicyModalOpen = false;
            AIDebugOverlayUI aiDebug = FindFirstObjectByType<AIDebugOverlayUI>();
            aiDebug?.SetVisible(false);
            ScreenMode = SandboxScreenMode.WarbandHub;
            TryTriggerAutoSave("Trại Chiến Đoàn", isMajorMilestone: true);
            BumpProfileRevision();
        }

        private void RefreshHasResumableRunSave()
        {
            _hasResumableRunSave = SaveSystem.ListSlotSummaries(SavesDirectoryPath).Count > 0;
        }

        public void StartNewRun(int seed = 0)
        {
            FloatingTextView ftv = FindFirstObjectByType<FloatingTextView>();
            ftv?.ClearAll();

            if (SavedFormation == null || SavedFormation.Count == 0)
            {
                SavedFormation = CampaignGenerator.CreateDefaultFormationTemplates();
            }

            CurrentRun = CampaignGenerator.CreateNewRun(seed, CampaignGenerator.CreateDefaultPlayerWarband(), MetaState, SavedFormation);
            CurrentState = null;
            FormationPrepState = null;
            IsDebugMode = false;
            IsFinalGameOverModalOpen = false;
            IsSkillTreeModalOpen = false;
            IsSaveSlotModalOpen = false;
            AIDebugOverlayUI aiDebug = FindFirstObjectByType<AIDebugOverlayUI>();
            aiDebug?.SetVisible(false);
            ScreenMode = SandboxScreenMode.CampaignMap;
            TryTriggerAutoSave("Bắt đầu Run", isMajorMilestone: false);
            BumpProfileRevision();
            _saveStatusMsg = $"Started New Stage (Seed: {CurrentRun.Seed} | Meta: {MetaState.GetTotalUpgradedLevels()}/{MetaSkillCatalog.TotalMaxLevels})";
        }

        public bool ContinueSavedRun()
        {
            if (HasActiveRunInCurrentSlot())
            {
                return ContinueStageFromHub();
            }

            List<SaveSlotSummary> slots = GetSaveSlotSummaries();
            if (slots.Count == 0)
            {
                _saveStatusMsg = "Chưa có file save nào.";
                return false;
            }

            return LoadSaveSlot(slots[0].SlotId);
        }

        public void OpenHeroDetailModal(string unitInstanceId, bool fromCampaignMap, bool fromBattlePrep = false)
        {
            HeroDetailModalView modal = FindFirstObjectByType<HeroDetailModalView>(FindObjectsInactive.Include);
            if (modal == null)
            {
                GameObject obj = new GameObject("HeroDetailModalUI");
                modal = obj.AddComponent<HeroDetailModalView>();
            }
            modal.OpenForHero(unitInstanceId, fromCampaignMap, fromBattlePrep);
        }

        public void OpenDebugSandbox()
        {
            if (IsRenderableNormalScreen(ScreenMode))
            {
                _screenModeBeforeDebug = ScreenMode;
            }
            IsDebugMode = true;
            IsFinalGameOverModalOpen = false;
            if (CurrentRun == null)
            {
                CurrentRun = CampaignGenerator.CreateNewRun(CampaignGenerator.FixedCampaignSeed, CampaignGenerator.CreateDefaultPlayerWarband(), MetaState);
            }

            if (CurrentState == null)
            {
                ResetScenario();
            }

            ScreenMode = SandboxScreenMode.ActiveBattle;
            ApplyBiomeCameraTint();
        }

        public void ReturnToMainMenu()
        {
            FloatingTextView ftv = FindFirstObjectByType<FloatingTextView>();
            ftv?.ClearAll();

            ScreenMode = SandboxScreenMode.MainMenu;
            IsDebugMode = false;
            IsFinalGameOverModalOpen = false;
            AIDebugOverlayUI aiDebug = FindFirstObjectByType<AIDebugOverlayUI>();
            aiDebug?.SetVisible(false);
        }

        public void ToggleDebugMode()
        {
            if (IsDebugMode)
            {
                CloseDebugMode();
            }
            else
            {
                OpenDebugMode();
            }
        }

        public void OpenDebugMode()
        {
            if (IsRenderableNormalScreen(ScreenMode))
            {
                _screenModeBeforeDebug = ScreenMode;
            }

            IsDebugMode = true;
            IsFinalGameOverModalOpen = false;

            if (ScreenMode == SandboxScreenMode.MainMenu)
            {
                if (CurrentRun == null)
                {
                    CurrentRun = CampaignGenerator.CreateNewRun(CampaignGenerator.FixedCampaignSeed, CampaignGenerator.CreateDefaultPlayerWarband(), MetaState);
                }
                if (CurrentState == null)
                {
                    ResetScenario();
                }
                ScreenMode = SandboxScreenMode.ActiveBattle;
                ApplyBiomeCameraTint();
            }
            else if (ScreenMode == SandboxScreenMode.WarbandHub || ScreenMode == SandboxScreenMode.FormationPrep)
            {
                if (CurrentRun == null)
                {
                    CurrentRun = CampaignGenerator.CreateNewRun(CampaignGenerator.FixedCampaignSeed, CampaignGenerator.CreateDefaultPlayerWarband(), MetaState);
                }
                ScreenMode = SandboxScreenMode.CampaignMap;
            }
        }

        public void CloseDebugMode()
        {
            IsDebugMode = false;
            IsFinalGameOverModalOpen = false;

            if (!IsRenderableNormalScreen(ScreenMode))
            {
                if (IsRenderableNormalScreen(_screenModeBeforeDebug))
                {
                    ScreenMode = _screenModeBeforeDebug;
                }
                else if (CurrentState != null)
                {
                    ScreenMode = SandboxScreenMode.ActiveBattle;
                }
                else if (CurrentRun != null)
                {
                    ScreenMode = SandboxScreenMode.CampaignMap;
                }
                else
                {
                    ScreenMode = SandboxScreenMode.MainMenu;
                }
            }

            ApplyBiomeCameraTint();
        }

        private void SwitchDebugTab(SandboxScreenMode targetTab)
        {
            if (targetTab == SandboxScreenMode.CampaignMap && CurrentRun == null)
            {
                CurrentRun = CampaignGenerator.CreateNewRun(CampaignGenerator.FixedCampaignSeed, CampaignGenerator.CreateDefaultPlayerWarband(), MetaState);
            }
            else if (targetTab == SandboxScreenMode.ActiveBattle && CurrentState == null)
            {
                ResetScenario();
            }

            ScreenMode = targetTab;
            ApplyBiomeCameraTint();
        }

        private bool IsRenderableNormalScreen(SandboxScreenMode mode)
        {
            switch (mode)
            {
                case SandboxScreenMode.MainMenu:
                case SandboxScreenMode.WarbandHub:
                    return true;
                case SandboxScreenMode.CampaignMap:
                    return CurrentRun != null;
                case SandboxScreenMode.FormationPrep:
                    return FormationPrepState != null && CurrentRun != null;
                case SandboxScreenMode.ActiveBattle:
                    return CurrentState != null;
                case SandboxScreenMode.PostBattleReward:
                    return CurrentRun != null && CurrentRun.PendingRewards != null && CurrentRun.PendingRewards.Count > 0;
                case SandboxScreenMode.Shop:
                    return CurrentRun != null &&
                           ((CurrentRun.PendingShopOffers != null && CurrentRun.PendingShopOffers.Count > 0) ||
                            (CurrentRun.PendingShopSupportOffers != null && CurrentRun.PendingShopSupportOffers.Count > 0));
                default:
                    // BatchSimulator và MetaTools chỉ tồn tại trong giao diện Debug F8
                    return false;
            }
        }

        public int GetEffectiveBossKills()
        {
            return CurrentRun != null ? Math.Max(0, CurrentRun.BossesDefeated) : 0;
        }

        public bool RerollPostBattleRewards()
        {
            if (CurrentRun == null) return false;
            if (!CampaignGenerator.TryRerollPostBattleRewards(CurrentRun)) return false;

            _audioManager?.PlayStatUpgrade();
            SaveRunToJson();
            int nextCost = RelicTierCatalog.GetRewardRerollGoldCost(CurrentRun.RewardRerollCount);
            _saveStatusMsg = $"Đã đổi bảng phần thưởng (Lần kế: {nextCost} Vàng).";
            return true;
        }

        public bool SelectRewardOption(int optionIndex)
        {
            if (CurrentRun == null || CurrentRun.PendingRewards == null) return false;
            if (optionIndex < 0 || optionIndex >= CurrentRun.PendingRewards.Count) return false;

            var opt = CurrentRun.PendingRewards[optionIndex];
            CampaignGenerator.ApplyReward(CurrentRun, opt);
            if (opt.RewardType == UpgradeRewardType.GrantRelic || opt.GrantedRelic != RelicType.None)
            {
                _audioManager?.PlayRelicAcquire();
            }
            else
            {
                _audioManager?.PlayStatUpgrade();
            }
            _saveStatusMsg = $"Đã nhận: {opt.Title}";
            CurrentRun.PendingRewards.Clear();
            CurrentRun.RewardRerollCount = 0;
            SaveRunToJson();
            ScreenMode = SandboxScreenMode.CampaignMap;
            return true;
        }

        public bool SelectShopOffer(int optionIndex)
        {
            if (CurrentRun == null || CurrentRun.PendingShopOffers == null) return false;
            if (optionIndex < 0 || optionIndex >= CurrentRun.PendingShopOffers.Count) return false;

            var opt = CurrentRun.PendingShopOffers[optionIndex];
            if (!CampaignGenerator.PurchaseShopMainOffer(CurrentRun, optionIndex)) return false;

            if (opt.GrantedRelic != RelicType.None)
            {
                _audioManager?.PlayRelicAcquire();
            }
            else
            {
                _audioManager?.PlayStatUpgrade();
            }
            SaveRunToJson();
            _saveStatusMsg = $"Đã mua {opt.Title} (-{opt.GoldCost} Vàng)";
            return true;
        }

        public bool SelectShopSupportOffer(int supportIndex)
        {
            if (CurrentRun == null || CurrentRun.PendingShopSupportOffers == null) return false;
            if (supportIndex < 0 || supportIndex >= CurrentRun.PendingShopSupportOffers.Count) return false;

            var opt = CurrentRun.PendingShopSupportOffers[supportIndex];
            if (!CampaignGenerator.PurchaseShopSupportOffer(CurrentRun, supportIndex)) return false;

            if (opt.RewardType == UpgradeRewardType.BoostTeamAllStats)
            {
                _audioManager?.PlayStatUpgrade();
            }
            else
            {
                _audioManager?.PlaySanctuaryHeal();
            }
            SaveRunToJson();
            _saveStatusMsg = $"Đã mua {opt.Title} (-{opt.GoldCost} Vàng)";
            return true;
        }

        public bool RerollShopOffers()
        {
            if (CurrentRun == null) return false;
            if (!CampaignGenerator.TryRerollShopOffers(CurrentRun, GetEffectiveBossKills())) return false;

            _audioManager?.PlayStatUpgrade();
            SaveRunToJson();
            int nextCost = RelicTierCatalog.GetShopRerollGoldCost(CurrentRun.ShopRerollCount);
            _saveStatusMsg = $"Đã làm mới Kệ 1 (Lần kế: {nextCost} Vàng).";
            return true;
        }

        public void LeaveShopWithoutBuying()
        {
            if (CurrentRun != null)
            {
                if (CurrentRun.PendingShopOffers != null) CurrentRun.PendingShopOffers.Clear();
                if (CurrentRun.PendingShopSupportOffers != null) CurrentRun.PendingShopSupportOffers.Clear();
                SaveRunToJson();
            }
            _saveStatusMsg = "Đã rời Cửa Hàng";
            ScreenMode = SandboxScreenMode.CampaignMap;
        }

        public void PreviewMapSector(int targetSectorIndex)
        {
            CurrentRun = CampaignGenerator.CreateNewRun(CampaignGenerator.FixedCampaignSeed, CampaignGenerator.CreateDefaultPlayerWarband(), MetaState);
            if (targetSectorIndex >= 1)
            {
                var f4 = CurrentRun.GetNode("F4_L0");
                if (f4 != null) f4.IsCompleted = true;
                CurrentRun.BossesDefeated = Math.Max(0, targetSectorIndex);
                CurrentRun.CurrentNodeId = "F4_L0";
                CurrentRun.CurrentFloor = 4;
                CampaignGenerator.AdvanceToNextEndlessFloor(CurrentRun);

                int targetStartFloor = 5 + (targetSectorIndex - 1) * CampaignGenerator.EndlessFloorsPerMap;
                while (CurrentRun.EndlessFloorDepth + 4 < targetStartFloor)
                {
                    string prevBossId = $"F{4 + CurrentRun.EndlessFloorDepth}_L0";
                    var pb = CurrentRun.GetNode(prevBossId);
                    if (pb != null) pb.IsCompleted = true;
                    CurrentRun.CurrentNodeId = prevBossId;
                    CurrentRun.CurrentFloor = 4 + CurrentRun.EndlessFloorDepth;
                    CampaignGenerator.AdvanceToNextEndlessFloor(CurrentRun);
                }
            }
            CurrentState = null;
            IsDebugMode = false;
            ScreenMode = SandboxScreenMode.CampaignMap;
            _saveStatusMsg = $"Previewing Map Preset {CampaignGenerator.GetMapPresetIndex(targetSectorIndex)} (Sector {targetSectorIndex})";
        }

        public void OpenQuickShopPreview(bool keepDebugMode = false)
        {
            if (CurrentRun == null)
            {
                CurrentRun = CampaignGenerator.CreateNewRun(CampaignGenerator.FixedCampaignSeed, CampaignGenerator.CreateDefaultPlayerWarband(), MetaState);
            }
            if (CurrentRun.Gold < 250)
            {
                CurrentRun.Gold = 250;
            }
            CampaignGenerator.OpenShopVisit(CurrentRun, CurrentRun.CurrentFloor, GetEffectiveBossKills());
            IsDebugMode = keepDebugMode;
            ScreenMode = SandboxScreenMode.Shop;
            _saveStatusMsg = "Opened Warband Shop Preview";
        }

        private void SpawnEndlessBossMutationForDebug(int mutationNumber)
        {
            if (CurrentRun == null)
            {
                CurrentRun = CampaignGenerator.CreateNewRun(CampaignGenerator.FixedCampaignSeed, CampaignGenerator.CreateDefaultPlayerWarband(), MetaState);
            }
            int bossFloor = 4 + (mutationNumber * CampaignGenerator.EndlessFloorsPerMap);
            CurrentRun.EndlessFloorDepth = mutationNumber * CampaignGenerator.EndlessFloorsPerMap;
            var mutNode = new CampaignNode(bossFloor, 0, $"F{bossFloor}_L0", CampaignNodeType.Boss, $"Endless Warden Mutation #{mutationNumber}", 160)
            {
                Biome = BiomeType.LabComplex,
                Mission = MissionType.Assault,
                Modifier = CurrentState != null && CurrentState.ActiveModifier != WorldModifierType.None
                    ? CurrentState.ActiveModifier
                    : WorldModifierType.BloodMoon
            };
            CurrentState = CampaignGenerator.CreateBattleForNode(CurrentRun, mutNode);
            TurnManager.StartPlanningPhase(CurrentState);
            ApplyBiomeCameraTint();
            _saveStatusMsg = $"Spawned Boss Endless Mutation #{mutationNumber} (Mod: {CurrentState.ActiveModifier})";
        }

        private void InjectNextDebugRelic()
        {
            if (CurrentRun == null) return;
            var pool = (RelicType[])Enum.GetValues(typeof(RelicType));
            int totalRelics = RelicTierCatalog.AllRelics.Length;
            for (int step = 0; step < pool.Length; step++)
            {
                int idx = (_debugRelicCycleIndex + step) % pool.Length;
                RelicType r = pool[idx];
                if (r == RelicType.None || CurrentRun.HasRelic(r)) continue;
                CurrentRun.CollectedRelics.Add(r);
                _debugRelicCycleIndex = (idx + 1) % pool.Length;
                if (CurrentState != null && !CurrentState.ActiveRelics.Contains(r)) CurrentState.ActiveRelics.Add(r);
                _saveStatusMsg = $"Injected Relic: {r} ({CurrentRun.CollectedRelics.Count}/{totalRelics})";
                return;
            }
            _saveStatusMsg = $"All {totalRelics} Relics already owned!";
        }

        private void GrantAllNineDebugRelics()
        {
            if (CurrentRun == null) return;
            var pool = (RelicType[])Enum.GetValues(typeof(RelicType));
            int totalRelics = RelicTierCatalog.AllRelics.Length;
            for (int i = 0; i < pool.Length; i++)
            {
                RelicType r = pool[i];
                if (r == RelicType.None) continue;
                if (!CurrentRun.HasRelic(r)) CurrentRun.CollectedRelics.Add(r);
                if (CurrentState != null && !CurrentState.ActiveRelics.Contains(r)) CurrentState.ActiveRelics.Add(r);
            }
            _saveStatusMsg = $"Granted all {CurrentRun.CollectedRelics.Count}/{totalRelics} Relics (Shop will fallback to 3 Stat Shards)";
        }

        private void InjectNextClassPackageDebug()
        {
            if (CurrentRun == null) return;
            var pkgs = new[]
            {
                UpgradeRewardType.BoostGuardianDefense,
                UpgradeRewardType.BoostGuardianMaxHp,
                UpgradeRewardType.BoostVanguardAttack,
                UpgradeRewardType.BoostVanguardMaxHp,
                UpgradeRewardType.BoostMageAttack,
                UpgradeRewardType.BoostMageEnergy,
                UpgradeRewardType.BoostRangerAttack,
                UpgradeRewardType.BoostRangerSpeed,
                UpgradeRewardType.BoostMedicHealPower,
                UpgradeRewardType.BoostMedicMaxHp
            };
            UpgradeRewardType chosen = pkgs[_debugUpgradeCycleIndex % pkgs.Length];
            _debugUpgradeCycleIndex = (_debugUpgradeCycleIndex + 1) % pkgs.Length;
            var opt = new RewardOption("dbg_pkg", chosen.ToString(), "Debug injected class package", chosen);
            CampaignGenerator.ApplyReward(CurrentRun, opt);
            _saveStatusMsg = $"Applied Class Package: {chosen}";
        }

        private void DrawShopDebugScreen()
        {
            int gold = CurrentRun != null ? CurrentRun.Gold : 0;
            GUILayout.Label($"CỬA HÀNG CHIẾN ĐOÀN (Vàng: {gold})", _headerStyle);
            if (CurrentRun == null || CurrentRun.PendingShopOffers == null || CurrentRun.PendingShopOffers.Count == 0)
            {
                GUILayout.Label("Hiện chưa có vật phẩm nào trong Cửa Hàng.", _logStyle);
                if (GUILayout.Button("Quay lại Bản Đồ Chiến Dịch", _btnStyle, GUILayout.Height(30))) ScreenMode = SandboxScreenMode.CampaignMap;
                return;
            }

            for (int i = 0; i < CurrentRun.PendingShopOffers.Count; i++)
            {
                var opt = CurrentRun.PendingShopOffers[i];
                GUILayout.BeginVertical(_rewardCardStyle);
                GUILayout.Label($"<color=#F2CE68><b>{opt.Title}</b></color>  <color=#FFD144>[{opt.GoldCost} Vàng]</color>", _headerStyle);
                GUILayout.Label(BattleUiDescriptions.GetRewardDescriptionVi(opt), _logStyle);
                if (GUILayout.Button($"Mua ({opt.GoldCost} Vàng)", _btnStyle, GUILayout.Height(28)))
                {
                    SelectShopOffer(i);
                    GUILayout.EndVertical();
                    return;
                }
                GUILayout.EndVertical();
                GUILayout.Space(6);
            }

            GUI.backgroundColor = new Color(0.45f, 0.56f, 0.68f);
            if (GUILayout.Button("Rời Cửa Hàng", _btnStyle, GUILayout.Height(30)))
            {
                LeaveShopWithoutBuying();
            }
            GUI.backgroundColor = Color.white;
        }

        private void DrawMetaToolsScreen()
        {
            if (MetaState == null) MetaState = new MetaProgressionState();

            GUILayout.Label("CÂY KỸ NĂNG GỐC & CÔNG CỤ DỮ LIỆU (META)", _headerStyle);
            GUILayout.Label(
                $"<b>Mảnh Vương Miện:</b> <color=#F2CE68>{MetaState.CrownShards}</color>  •  <b>Tổng đã kiếm:</b> {MetaState.TotalShardsEarned}  •  <b>Đã đầu tư:</b> {MetaState.GetTotalInvestedShards()}  •  <b>Số chuyến đi:</b> {MetaState.TotalRunsStarted}  •  <b>Tầng cao nhất:</b> {MetaState.HighestFloorReached + 1}  •  <b>Số Boss hạ:</b> {MetaState.TotalBossKills}",
                _logStyle);

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+500 Mảnh", _btnStyle, GUILayout.Height(26))) { MetaState.CrownShards += 500; SaveMetaToJson(); }
            if (GUILayout.Button("Mốc 0%", _btnStyle, GUILayout.Height(26))) { MetaSkillCatalog.ApplyPresetTier(MetaState, 0); SaveMetaToJson(); }
            if (GUILayout.Button("Mốc 45%", _btnStyle, GUILayout.Height(26))) { MetaSkillCatalog.ApplyPresetTier(MetaState, 45); SaveMetaToJson(); }
            if (GUILayout.Button("Mốc 100%", _btnStyle, GUILayout.Height(26))) { MetaSkillCatalog.ApplyPresetTier(MetaState, 100); SaveMetaToJson(); }
            if (GUILayout.Button("Tẩy Điểm (Free)", _btnStyle, GUILayout.Height(26))) { RespecMetaSkills(); }
            if (GUILayout.Button("Lưu Meta", _btnStyle, GUILayout.Height(26))) { SaveMetaToJson(); }
            if (GUILayout.Button("Tải Meta", _btnStyle, GUILayout.Height(26))) { LoadMetaFromJson(); }
            GUI.backgroundColor = new Color(0.76f, 0.30f, 0.28f);
            if (GUILayout.Button("Xóa Save", _btnStyle, GUILayout.Height(26))) { ResetMetaSave(); }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            GUILayout.Label($"<b>Cây Kỹ Năng 16 Nút • 5 Lớp Nhân Vật ({MetaState.GetTotalUpgradedLevels()}/{MetaSkillCatalog.TotalMaxLevels} Cấp):</b>", _subHeaderStyle);

            _metaTreeScrollPos = GUILayout.BeginScrollView(_metaTreeScrollPos, _cardSectionStyle, GUILayout.Height(390));
            IReadOnlyList<MetaSkillDefinition> skills = MetaSkillCatalog.AllSkills;
            for (int i = 0; i < skills.Count; i++)
            {
                MetaSkillDefinition def = skills[i];
                int lv = MetaState.GetLevel(def.Id);
                bool canUp = MetaSkillCatalog.CanUpgrade(MetaState, def.Id, out int cost, out string reason);

                GUILayout.BeginHorizontal(_unitCardStyle);
                string roleStr = def.TargetRole.HasValue ? BattleUiDescriptions.GetRoleLabelVi(def.TargetRole.Value) : "Toàn đội";
                GUILayout.Label($"<color=#F2CE68><b>[{def.Code}]</b></color> ({roleStr}) <b>{def.Title}</b>  <color=#7CE0F4>Cấp {lv}/{def.MaxLevel}</color>\n<color=#BCAE98><i>{def.Description}</i></color>", _logStyle);
                GUI.enabled = canUp;
                string btnLabel = lv >= def.MaxLevel ? "Tối Đa" : (canUp ? $"Nâng (-{cost})" : reason);
                if (GUILayout.Button(btnLabel, _btnStyle, GUILayout.Width(120), GUILayout.Height(34)))
                {
                    TryUpgradeMetaSkill(def.Id, out _);
                }
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
        }

        public void ClaimBattleVictoryAndAdvance()
        {
            if (CurrentRun == null || CurrentState == null) return;

            FloatingTextView ftv = FindFirstObjectByType<FloatingTextView>();
            ftv?.ClearAll();

            CampaignNode node = CurrentRun.GetCurrentNode()
                ?? (CurrentRun.Nodes != null && CurrentRun.Nodes.Count > 0 ? CurrentRun.Nodes[0] : null);
            if (node != null)
            {
                CampaignGenerator.CompleteNodeVictory(CurrentRun, node, CurrentState, MetaState);
            }

            SaveMetaToJson();
            SaveRunToJson();

            if (CurrentRun.EndlessFloorDepth > 0)
            {
                _mapScrollPos = new Vector2(0f, 99999f);
            }

            if (CurrentRun.PendingRewards != null && CurrentRun.PendingRewards.Count > 0)
            {
                ScreenMode = SandboxScreenMode.PostBattleReward;
            }
            else
            {
                ScreenMode = SandboxScreenMode.CampaignMap;
            }
        }

        public bool CanEnterEndlessMode()
        {
            if (CurrentState == null || CurrentRun == null) return false;
            if (CurrentRun.EndlessFloorDepth > 0) return false;
            if (!TurnManager.IsBattleOver(CurrentState, out TeamSide? winner) || winner != TeamSide.Player)
            {
                return false;
            }

            CampaignNode activeNode = CurrentRun.GetCurrentNode();
            bool hasBossInBattle = false;
            for (int i = 0; i < CurrentState.Units.Count; i++)
            {
                UnitState unit = CurrentState.Units[i];
                if (unit != null && unit.Team == TeamSide.Enemy && unit.BossPhase > 0)
                {
                    hasBossInBattle = true;
                    break;
                }
            }

            return (activeNode != null &&
                    activeNode.NodeType == CampaignNodeType.Boss &&
                    activeNode.FloorIndex == 4) ||
                   hasBossInBattle;
        }

        public void EnterEndlessModeFromVictory()
        {
            if (CurrentRun == null || CurrentState == null) return;

            FloatingTextView ftv = FindFirstObjectByType<FloatingTextView>();
            ftv?.ClearAll();

            CampaignNode activeNode = CurrentRun.GetCurrentNode();
            if (activeNode != null && !activeNode.IsCompleted)
            {
                CampaignGenerator.CompleteNodeVictory(CurrentRun, activeNode, CurrentState, MetaState);
            }

            CampaignGenerator.AdvanceToNextEndlessFloor(CurrentRun);
            CurrentRun.RewardRerollCount = 0;
            CurrentRun.PendingRewardSourceNodeType = CampaignNodeType.Boss;
            CurrentRun.PendingRewards = CampaignGenerator.GeneratePostBattleRewards(
                CurrentRun.Seed,
                CurrentRun.CurrentFloor,
                CurrentRun.CollectedRelics,
                CampaignNodeType.Boss);
            SaveMetaToJson();
            SaveRunToJson();
            _mapScrollPos = new Vector2(0f, 99999f);
            ScreenMode = SandboxScreenMode.PostBattleReward;
            _saveStatusMsg = $"Entered Endless Mode! Floor {4 + CurrentRun.EndlessFloorDepth} unlocked!";
        }

        public void FinalizeDefeatGameOver()
        {
            FloatingTextView ftv = FindFirstObjectByType<FloatingTextView>();
            ftv?.ClearAll();

            if (CurrentRun != null)
            {
                CurrentRun.IsRunFailed = true;
                LastBankedShards = CampaignGenerator.BankRunShardsToMeta(CurrentRun, MetaState, applyCampaignVictoryBonus: false);
                TryTriggerAutoSave("Kết thúc Run", isMajorMilestone: true);
                BumpProfileRevision();
                if (LastBankedShards > 0) _audioManager?.PlayShardBank();
                _saveStatusMsg = $"Run Failed — Banked +{LastBankedShards} Crown Shards (Total: {MetaState.CrownShards})";
            }
        }

        public void SurrenderCurrentRun()
        {
            if (CurrentRun == null) return;
            FinalizeDefeatGameOver();
            _saveStatusMsg = HasAssignedSaveSlot
                ? $"Đã đầu hàng — Tự động lưu vào '{ActiveSlotName}' (+{LastBankedShards} Shards)."
                : $"Đã đầu hàng — Đã giữ lại +{LastBankedShards} Crown Shards.";
        }

        public void ReturnToMapOnDefeat()
        {
            FinalizeDefeatGameOver();
            ScreenMode = SandboxScreenMode.WarbandHub;
        }

        public void FinalizeCampaignVictoryGameOver()
        {
            if (CurrentRun == null || CurrentState == null) return;

            FloatingTextView ftv = FindFirstObjectByType<FloatingTextView>();
            ftv?.ClearAll();

            CampaignNode node = CurrentRun.GetCurrentNode();
            if (node != null && !node.IsCompleted)
            {
                CampaignGenerator.CompleteNodeVictory(CurrentRun, node, CurrentState, MetaState);
            }

            if (CurrentRun.PendingRewards != null)
            {
                CurrentRun.PendingRewards.Clear();
            }

            CurrentRun.IsRunCompleted = true;
            LastBankedShards = CampaignGenerator.BankRunShardsToMeta(CurrentRun, MetaState, applyCampaignVictoryBonus: true);
            TryTriggerAutoSave("Hạ Boss Chiến Dịch", isMajorMilestone: true);
            BumpProfileRevision();
            if (LastBankedShards > 0) _audioManager?.PlayShardBank();
            _saveStatusMsg = $"Campaign Victory! Banked +{LastBankedShards} Crown Shards (×1.25 Bonus, Total: {MetaState.CrownShards})";
        }

        public void UnlockNextEndlessFloor()
        {
            if (CurrentRun == null) return;

            CampaignNode currentNode = CurrentRun.GetCurrentNode();
            if (CurrentRun.IsRunCompleted ||
                (currentNode != null && currentNode.IsCompleted && currentNode.NextNodeIds.Count == 0))
            {
                CampaignGenerator.AdvanceToNextEndlessFloor(CurrentRun);
                SaveRunToJson();
                _mapScrollPos = new Vector2(0f, 99999f);
                _saveStatusMsg = $"Unlocked Endless Floor {4 + CurrentRun.EndlessFloorDepth}!";
            }
        }

        public void SaveRunToJson()
        {
            if (CurrentRun == null && !HasAssignedSaveSlot) return;
            try
            {
                CampaignNode node = CurrentRun != null ? CurrentRun.GetCurrentNode() : null;
                bool isBoss = node != null && node.NodeType == CampaignNodeType.Boss;
                string ctx = CurrentRun != null
                    ? (isBoss ? $"Hạ Boss Tầng {CurrentRun.CurrentFloor + 1}" : $"Tầng {CurrentRun.CurrentFloor + 1}")
                    : "Tiến trình";
                TryTriggerAutoSave(ctx, isMajorMilestone: isBoss);
                BumpProfileRevision();
                _saveStatusMsg = AutoSaveEnabled
                    ? $"Đã cập nhật tiến trình ({ctx})"
                    : "Tiến trình tạm đang giữ trong bộ nhớ (Bấm 'Lưu Run' để chọn Slot).";
            }
            catch (Exception ex)
            {
                _saveStatusMsg = $"Save Failed: {ex.Message}";
            }
        }

        public void LoadRunFromJson()
        {
            try
            {
                List<SaveSlotSummary> slots = GetSaveSlotSummaries();
                if (slots.Count > 0 && LoadSaveSlot(slots[0].SlotId))
                {
                    return;
                }
                _hasResumableRunSave = false;
                _saveStatusMsg = "No active Save Slot found.";
            }
            catch (Exception ex)
            {
                _saveStatusMsg = $"Load Failed: {ex.Message}";
            }
        }

        public void SaveMetaToJson()
        {
            if (MetaState == null) MetaState = new MetaProgressionState();
            try
            {
                TryTriggerAutoSave("Cây Kỹ Năng", isMajorMilestone: true);
                BumpProfileRevision();
                _saveStatusMsg = $"Saved Meta ({MetaState.CrownShards} Shards, {MetaState.GetTotalUpgradedLevels()}/{MetaSkillCatalog.TotalMaxLevels} Lv)";
            }
            catch (Exception ex)
            {
                _saveStatusMsg = $"Meta Save Failed: {ex.Message}";
            }
        }

        public void LoadMetaFromJson()
        {
            try
            {
                if (HasAssignedSaveSlot)
                {
                    LoadSaveSlot(ActiveSlotId);
                }
                else
                {
                    _saveStatusMsg = $"Meta ({MetaState.CrownShards} Shards, {MetaState.GetTotalUpgradedLevels()}/{MetaSkillCatalog.TotalMaxLevels} Lv)";
                }
            }
            catch (Exception ex)
            {
                _saveStatusMsg = $"Meta Load Failed: {ex.Message}";
            }
        }

        public bool TryUpgradeMetaSkill(MetaSkillId id, out string message)
        {
            if (MetaState == null) MetaState = new MetaProgressionState();
            bool ok = MetaSkillCatalog.TryUpgrade(MetaState, id, out message);
            if (ok)
            {
                SaveMetaToJson();
            }
            return ok;
        }

        public int RespecMetaSkills()
        {
            if (MetaState == null) MetaState = new MetaProgressionState();
            int refunded = MetaSkillCatalog.RespecAll(MetaState);
            SaveMetaToJson();
            _saveStatusMsg = $"Respec complete: refunded +{refunded} Crown Shards (Total: {MetaState.CrownShards}).";
            return refunded;
        }

        public void ResetMetaSave()
        {
            WipeAllSaveSlots();
        }

        // =====================================================================
        // CHEAT TABLE ACTIONS (RShift + C)
        // =====================================================================

        public void SyncCheatGodModeToActiveBattle()
        {
            if (CurrentState != null)
            {
                CurrentState.IsCheatGodModeEnabled = CheatGodMode;
            }
        }

        public void CheatAddGold(int delta)
        {
            if (CurrentRun == null)
            {
                _saveStatusMsg = "Cần vào một Run trước khi cộng Vàng.";
                return;
            }
            CurrentRun.Gold = Math.Max(0, CurrentRun.Gold + delta);
            BumpProfileRevision();
            _saveStatusMsg = $"[CHEAT] Vàng hiện tại: {CurrentRun.Gold} (+{delta}).";
        }

        public void CheatSetGold(int amount)
        {
            if (CurrentRun == null)
            {
                _saveStatusMsg = "Cần vào một Run trước khi đặt Vàng.";
                return;
            }
            CurrentRun.Gold = Math.Max(0, amount);
            BumpProfileRevision();
            _saveStatusMsg = $"[CHEAT] Đã đặt Vàng = {CurrentRun.Gold}.";
        }

        public void CheatAddShards(int delta)
        {
            if (MetaState == null) MetaState = new MetaProgressionState();
            MetaState.CrownShards = Math.Max(0, MetaState.CrownShards + delta);
            if (delta > 0) MetaState.TotalShardsEarned += delta;
            BumpProfileRevision();
            _saveStatusMsg = $"[CHEAT] Crown Shards: {MetaState.CrownShards} (+{delta}).";
        }

        public void CheatMaxAllMetaSkills()
        {
            if (MetaState == null) MetaState = new MetaProgressionState();
            IReadOnlyList<MetaSkillDefinition> all = MetaSkillCatalog.AllSkills;
            for (int i = 0; i < all.Count; i++)
            {
                MetaState.SetLevel(all[i].Id, all[i].MaxLevel);
            }
            BumpProfileRevision();
            _saveStatusMsg = $"[CHEAT] Đã nâng MAX toàn bộ Cây Kỹ Năng ({MetaState.GetTotalUpgradedLevels()}/{MetaSkillCatalog.GetTotalMaxLevels()} Lv).";
        }

        public void CheatResetMetaSkills()
        {
            if (MetaState == null) MetaState = new MetaProgressionState();
            int refunded = MetaSkillCatalog.RespecAll(MetaState);
            BumpProfileRevision();
            _saveStatusMsg = $"[CHEAT] Đã Reset Cây Kỹ Năng (+{refunded} Shards hoàn lại).";
        }

        public void CheatToggleRelic(RelicType relic)
        {
            if (CurrentRun == null || relic == RelicType.None)
            {
                _saveStatusMsg = "Cần vào một Run trước khi thêm/gỡ Di vật.";
                return;
            }

            bool removed = false;
            if (CurrentRun.HasRelic(relic))
            {
                CurrentRun.CollectedRelics.Remove(relic);
                if (CurrentState != null && CurrentState.ActiveRelics != null)
                {
                    CurrentState.ActiveRelics.Remove(relic);
                }
                removed = true;
            }
            else
            {
                CurrentRun.CollectedRelics.Add(relic);
                if (CurrentState != null && CurrentState.ActiveRelics != null && !CurrentState.ActiveRelics.Contains(relic))
                {
                    CurrentState.ActiveRelics.Add(relic);
                }
            }

            BumpProfileRevision();
            _saveStatusMsg = removed
                ? $"[CHEAT] Đã gỡ Di vật: {BattleUiDescriptions.GetRelicTitle(relic)}."
                : $"[CHEAT] Đã thêm Di vật: {BattleUiDescriptions.GetRelicTitle(relic)}.";
        }

        public void CheatAddAllRelics()
        {
            if (CurrentRun == null)
            {
                _saveStatusMsg = "Cần vào một Run trước khi thêm Di vật.";
                return;
            }

            Array all = Enum.GetValues(typeof(RelicType));
            int added = 0;
            for (int i = 0; i < all.Length; i++)
            {
                RelicType r = (RelicType)all.GetValue(i);
                if (r == RelicType.None || CurrentRun.HasRelic(r)) continue;
                CurrentRun.CollectedRelics.Add(r);
                if (CurrentState != null && CurrentState.ActiveRelics != null && !CurrentState.ActiveRelics.Contains(r))
                {
                    CurrentState.ActiveRelics.Add(r);
                }
                added++;
            }
            BumpProfileRevision();
            _saveStatusMsg = $"[CHEAT] Đã thêm {added} Di vật (Tổng: {CurrentRun.CollectedRelics.Count}).";
        }

        public void CheatClearAllRelics()
        {
            if (CurrentRun == null)
            {
                _saveStatusMsg = "Cần vào một Run trước khi xóa Di vật.";
                return;
            }
            CurrentRun.CollectedRelics.Clear();
            if (CurrentState != null && CurrentState.ActiveRelics != null)
            {
                CurrentState.ActiveRelics.Clear();
            }
            BumpProfileRevision();
            _saveStatusMsg = "[CHEAT] Đã xóa sạch toàn bộ Di vật trong Run.";
        }

        public void CheatApplyStatShard(UpgradeRewardType rewardType, RewardTier tier)
        {
            if (CurrentRun == null)
            {
                _saveStatusMsg = "Cần vào một Run trước khi cộng Mảnh Chỉ Số.";
                return;
            }
            var opt = new RewardOption($"cheat_{rewardType}_{tier}", rewardType.ToString(), string.Empty, rewardType, RelicType.None, 0, tier, 0);
            CampaignGenerator.ApplyReward(CurrentRun, opt);
            BumpProfileRevision();
            _saveStatusMsg = $"[CHEAT] Đã áp dụng {rewardType} ({tier}).";
        }

        public void CheatOpenShopNow()
        {
            if (CurrentRun == null)
            {
                _saveStatusMsg = "Cần vào một Run trước khi mở Shop.";
                return;
            }
            CampaignGenerator.OpenShopVisit(CurrentRun, CurrentRun.CurrentFloor, CurrentRun.BossesDefeated);
            ScreenMode = SandboxScreenMode.Shop;
            BumpProfileRevision();
            _saveStatusMsg = "[CHEAT] Đã mở Cửa Hàng ngay lập tức.";
        }

        public void CheatOpenRewardNow(RewardTier tier)
        {
            if (CurrentRun == null)
            {
                _saveStatusMsg = "Cần vào một Run trước khi mở Bảng Thưởng.";
                return;
            }
            CampaignNodeType srcType = tier == RewardTier.Diamond
                ? CampaignNodeType.Boss
                : (tier == RewardTier.Gold ? CampaignNodeType.EliteCombat : CampaignNodeType.Combat);
            CurrentRun.RewardRerollCount = 0;
            CurrentRun.PendingRewardSourceNodeType = srcType;
            CurrentRun.PendingRewards = CampaignGenerator.GeneratePostBattleRewards(
                CurrentRun.Seed + UnityEngine.Random.Range(1, 9999),
                CurrentRun.CurrentFloor,
                CurrentRun.CollectedRelics,
                srcType);
            ScreenMode = SandboxScreenMode.PostBattleReward;
            BumpProfileRevision();
            _saveStatusMsg = $"[CHEAT] Đã mở Bảng Phần Thưởng (Bậc {tier}).";
        }

        public void CheatHealAndReviveTeam()
        {
            int count = 0;
            if (CurrentRun != null && CurrentRun.PlayerRoster != null)
            {
                for (int i = 0; i < CurrentRun.PlayerRoster.Count; i++)
                {
                    UnitState u = CurrentRun.PlayerRoster[i];
                    if (u == null) continue;
                    u.CurrentHP = u.MaxHP;
                    u.IsStunned = false;
                    u.IsMarked = false;
                    count++;
                }
            }
            if (CurrentState != null && CurrentState.Units != null)
            {
                for (int i = 0; i < CurrentState.Units.Count; i++)
                {
                    UnitState u = CurrentState.Units[i];
                    if (u == null || u.Team != TeamSide.Player) continue;
                    u.CurrentHP = u.MaxHP;
                    u.IsStunned = false;
                    u.IsMarked = false;
                }
                BattlefieldGridView grid = FindFirstObjectByType<BattlefieldGridView>();
                grid?.RefreshBattlefield(CurrentState);
            }
            BumpProfileRevision();
            _saveStatusMsg = $"[CHEAT] Đã hồi đầy 100% HP & hồi sinh {count} tướng.";
        }

        public void CheatFullEnergyAndResetCooldowns()
        {
            if (CurrentState == null || CurrentState.Units == null)
            {
                _saveStatusMsg = "Chỉ dùng được khi đang ở trong trận đấu.";
                return;
            }
            for (int i = 0; i < CurrentState.Units.Count; i++)
            {
                UnitState u = CurrentState.Units[i];
                if (u == null || u.Team != TeamSide.Player || !u.IsAlive) continue;
                u.CurrentEnergy = u.MaxEnergy;
                if (u.Skills != null)
                {
                    for (int s = 0; s < u.Skills.Count; s++)
                    {
                        if (u.Skills[s] != null) u.Skills[s].CurrentCooldown = 0;
                    }
                }
            }
            BattlefieldGridView grid = FindFirstObjectByType<BattlefieldGridView>();
            grid?.RefreshBattlefield(CurrentState);
            _saveStatusMsg = "[CHEAT] Đã nạp 100% Energy & Reset toàn bộ hồi chiêu đội hình.";
        }

        public void CheatInstantWinBattle()
        {
            if (ScreenMode != SandboxScreenMode.ActiveBattle || CurrentState == null || CurrentState.Units == null)
            {
                _saveStatusMsg = "Chỉ dùng được khi đang ở trong trận đấu.";
                return;
            }
            for (int i = 0; i < CurrentState.Units.Count; i++)
            {
                UnitState u = CurrentState.Units[i];
                if (u != null && u.Team == TeamSide.Enemy && u.IsAlive)
                {
                    u.Shield = 0;
                    u.CurrentHP = 0;
                }
            }
            CurrentState.EventQueue.Clear();
            BattlefieldGridView grid = FindFirstObjectByType<BattlefieldGridView>();
            grid?.RefreshBattlefield(CurrentState);
            _saveStatusMsg = "[CHEAT] Đã tiêu diệt toàn bộ kẻ địch (Thắng ngay lập tức).";
        }

        public void CheatInstantDefeatBattle()
        {
            if (CurrentRun == null)
            {
                _saveStatusMsg = "Cần vào một Run trước khi test thua nhanh.";
                return;
            }
            if (ScreenMode == SandboxScreenMode.ActiveBattle && CurrentState != null && CurrentState.Units != null)
            {
                CheatGodMode = false;
                CurrentState.IsCheatGodModeEnabled = false;
                for (int i = 0; i < CurrentState.Units.Count; i++)
                {
                    UnitState u = CurrentState.Units[i];
                    if (u != null && u.Team == TeamSide.Player && u.IsAlive)
                    {
                        u.Shield = 0;
                        u.CurrentHP = 0;
                    }
                }
                CurrentState.EventQueue.Clear();
                BattlefieldGridView grid = FindFirstObjectByType<BattlefieldGridView>();
                grid?.RefreshBattlefield(CurrentState);
                _saveStatusMsg = "[CHEAT] Đã cho toàn đội gục ngã để test Game Over.";
            }
            else
            {
                SurrenderCurrentRun();
            }
        }

        public void CheatJumpToCurrentMapBoss()
        {
            if (CurrentRun == null || CurrentRun.Nodes == null)
            {
                _saveStatusMsg = "Cần vào một Run trước khi nhảy tới Boss.";
                return;
            }

            CampaignNode targetBoss = null;
            int highestFloor = -1;
            for (int i = 0; i < CurrentRun.Nodes.Count; i++)
            {
                CampaignNode n = CurrentRun.Nodes[i];
                if (n != null && n.NodeType == CampaignNodeType.Boss && !n.IsCompleted && n.FloorIndex >= highestFloor)
                {
                    highestFloor = n.FloorIndex;
                    targetBoss = n;
                }
            }

            if (targetBoss == null)
            {
                // Ở các Map Endless (Map 2/3/4+), các tầng được sinh dần — tự mở tiếp tới node Boss của Map hiện tại
                for (int step = 0; step < 6 && targetBoss == null; step++)
                {
                    for (int i = 0; i < CurrentRun.Nodes.Count; i++)
                    {
                        if (CurrentRun.Nodes[i] != null) CurrentRun.Nodes[i].IsCompleted = true;
                    }
                    CampaignNode generated = CampaignGenerator.AdvanceToNextEndlessFloor(CurrentRun);
                    if (generated == null) break;
                    if (generated.NodeType == CampaignNodeType.Boss)
                    {
                        targetBoss = generated;
                        break;
                    }
                    for (int i = 0; i < CurrentRun.Nodes.Count; i++)
                    {
                        CampaignNode n = CurrentRun.Nodes[i];
                        if (n != null && n.NodeType == CampaignNodeType.Boss && !n.IsCompleted)
                        {
                            targetBoss = n;
                            break;
                        }
                    }
                }
            }

            if (targetBoss == null)
            {
                _saveStatusMsg = "Không tìm thấy Boss chưa hạ ở Map hiện tại. Hãy dùng 'Sang Map Kế Tiếp'.";
                return;
            }

            CurrentRun.CurrentNodeId = targetBoss.NodeId;
            CurrentRun.CurrentFloor = targetBoss.FloorIndex;
            CurrentState = CampaignGenerator.CreateBattleForNode(CurrentRun, targetBoss);
            SyncCheatGodModeToActiveBattle();
            TurnManager.StartPlanningPhase(CurrentState);
            ScreenMode = SandboxScreenMode.ActiveBattle;
            BumpProfileRevision();
            _saveStatusMsg = $"[CHEAT] Đã nhảy thẳng vào trận Boss: {targetBoss.Title} (Tầng {targetBoss.FloorIndex + 1}).";
        }

        public void CheatAdvanceToNextMap()
        {
            if (CurrentRun == null)
            {
                _saveStatusMsg = "Cần vào một Run trước khi sang Map kế tiếp.";
                return;
            }

            // Đánh dấu hoàn thành các node hiện có và sinh toàn bộ 5 tầng của Map kế tiếp (Endless sector)
            if (CurrentRun.Nodes != null)
            {
                for (int i = 0; i < CurrentRun.Nodes.Count; i++)
                {
                    if (CurrentRun.Nodes[i] != null)
                    {
                        CurrentRun.Nodes[i].IsCompleted = true;
                    }
                }
            }

            CurrentRun.IsRunCompleted = false;
            CurrentRun.BossesDefeated++;
            CampaignNode entryNode = CampaignGenerator.AdvanceToNextEndlessFloor(CurrentRun);
            if (entryNode != null)
            {
                CurrentRun.CurrentNodeId = entryNode.NodeId;
                CurrentRun.CurrentFloor = entryNode.FloorIndex;
            }
            CurrentState = null;
            ScreenMode = SandboxScreenMode.CampaignMap;
            BumpProfileRevision();
            int nextMap = CampaignGenerator.ResolveMapPresetForRun(CurrentRun, out int dispFloor);
            _saveStatusMsg = $"[CHEAT] Đã mở khóa & chuyển sang Map {nextMap} (Tầng {dispFloor}).";
        }
    }
}
