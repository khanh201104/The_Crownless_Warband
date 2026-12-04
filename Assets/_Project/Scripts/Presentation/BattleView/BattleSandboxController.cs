using System;
using System.Collections.Generic;
using System.IO;
using CrownlessWarband.Core.AI;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Core.Events;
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
        CampaignMap,
        ActiveBattle,
        PostBattleReward,
        BatchSimulator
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
        public RunState CurrentRun { get; private set; }
        public SandboxScreenMode ScreenMode = SandboxScreenMode.MainMenu;
        public bool IsDebugMode { get; private set; }
        public bool IsSettingsOpen { get; set; }
        public bool IsPolicyModalOpen { get; set; }
        public bool IsFinalGameOverModalOpen { get; set; }
        public bool IsAnyModalOpen => IsSettingsOpen || IsPolicyModalOpen || IsFinalGameOverModalOpen;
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
        private WorldModifierType _simModifier = WorldModifierType.None;
        private UnitBehaviorPreset _simPreset = UnitBehaviorPreset.Balanced;
        private string _qaAuditReport;
        private int _simViewTab = 0; // 0 = 50/100 Matches, 1 = QA Audit Report, 2 = Combined

        private string _saveStatusMsg = "Save System Ready";
        private string SaveFilePath => Path.Combine(Application.persistentDataPath, "crownless_run.save.json");

        private GUIStyle _boxStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _subHeaderStyle;
        private GUIStyle _unitCardStyle;
        private GUIStyle _logStyle;
        private GUIStyle _nodeStyle;
        private GUIStyle _rewardCardStyle;
        private GUIStyle _turnPillStyle;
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

            CampaignWorldMapView worldMapView = FindFirstObjectByType<CampaignWorldMapView>();
            if (worldMapView == null)
            {
                GameObject worldMapObj = new GameObject("CampaignWorldMapUI");
                worldMapView = worldMapObj.AddComponent<CampaignWorldMapView>();
            }

            if (contentDatabase == null)
            {
                contentDatabase = ContentDatabaseSO.CreateRuntimeDefaultDatabase();
            }

            if (CurrentRun == null)
            {
                CurrentRun = CampaignGenerator.CreateNewRun(847291, CampaignGenerator.CreateDefaultPlayerWarband());
            }

            if (startInMainMenu)
            {
                ScreenMode = SandboxScreenMode.MainMenu;
                IsDebugMode = false;
                AIDebugOverlayUI aiDebug = FindFirstObjectByType<AIDebugOverlayUI>();
                if (aiDebug != null) aiDebug.SetVisible(false);
            }
            else
            {
                ScreenMode = SandboxScreenMode.ActiveBattle;
                IsDebugMode = true;
                ResetScenario();
                ApplyBiomeCameraTint();
            }
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F8))
            {
                ToggleDebugMode();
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
            eAssassin.Skills.Add(new SkillInstance("e_a_basic", "Shadow Stab", SkillSlotType.BasicAttack, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.Damage, 0, 0, 1.1f, true));
            eAssassin.Skills.Add(new SkillInstance("e_a_s1", "Backline Ambush", SkillSlotType.Skill1, SkillControlMode.Auto, SkillTargetType.SingleEnemy, SkillEffectType.ExecuteDamage, 0, 2, 1.7f, true));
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

        private void InitStyles()
        {
            if (_stylesInitialized) return;

            _boxStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(10, 10, 10, 10)
            };

            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.yellow }
            };

            _subHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.cyan }
            };

            _unitCardStyle = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 11,
                padding = new RectOffset(6, 6, 6, 6)
            };

            _logStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                wordWrap = true,
                normal = { textColor = new Color(0.85f, 0.85f, 0.85f) }
            };

            _nodeStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold
            };

            _rewardCardStyle = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 12,
                padding = new RectOffset(10, 10, 10, 10)
            };

            _turnPillStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(5, 5, 2, 2),
                normal = { textColor = Color.white }
            };

            _stylesInitialized = true;
        }

        private void OnGUI()
        {
            if (!IsDebugMode) return;

            InitStyles();

            float panelWidth = (ScreenMode == SandboxScreenMode.ActiveBattle && _compactBattleHud)
                ? Mathf.Min(430f, Screen.width * 0.28f)
                : Mathf.Min(740f, Screen.width * 0.58f);
            GUILayout.BeginArea(new Rect(10, 10, panelWidth, Screen.height - 20), _boxStyle);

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

                case SandboxScreenMode.BatchSimulator:
                    DrawBatchSimulatorScreen(panelWidth);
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

            float barWidth = Mathf.Min(540f, Screen.width * 0.40f);
            Rect barRect = new Rect((Screen.width - barWidth) * 0.5f, 10f, barWidth, 42f);
            string actingId = _eventPresenter != null ? _eventPresenter.CurrentActingUnitId : null;

            GUI.backgroundColor = new Color(0.08f, 0.10f, 0.14f, 0.90f);
            GUILayout.BeginArea(barRect, GUI.skin.box);
            GUILayout.BeginHorizontal();

            GUI.color = new Color(0.85f, 0.95f, 1f);
            GUILayout.Label("<b>SPEED QUEUE:</b>", _logStyle, GUILayout.Width(86f));
            GUI.color = Color.white;

            for (int i = 0; i < _turnOrderBuffer.Count; i++)
            {
                var u = _turnOrderBuffer[i];
                bool isActing = !string.IsNullOrEmpty(actingId) && u.InstanceId == actingId;

                if (isActing)
                {
                    GUI.backgroundColor = Color.yellow;
                }
                else if (u.Team == TeamSide.Player)
                {
                    GUI.backgroundColor = new Color(0.20f, 0.72f, 0.95f, 0.92f);
                }
                else
                {
                    GUI.backgroundColor = new Color(0.92f, 0.28f, 0.28f, 0.92f);
                }

                GUILayout.Box($"{i + 1}.{u.Name}({u.Speed})", _turnPillStyle, GUILayout.Height(24f));
            }

            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawTopGlobalBar()
        {
            GUILayout.BeginVertical(GUI.skin.box);

            // Dòng 1: Thông tin Run, Relics & Modifier
            GUILayout.BeginHorizontal();
            string relicsText = (CurrentRun != null && CurrentRun.CollectedRelics.Count > 0)
                ? string.Join(", ", CurrentRun.CollectedRelics)
                : "None";

            int totalFloorsDisplay = 4 + (CurrentRun != null ? CurrentRun.EndlessFloorDepth : 0);
            string endlessTag = (CurrentRun != null && CurrentRun.EndlessFloorDepth > 0) ? " [ENDLESS]" : "";
            GUI.color = Color.yellow;
            GUILayout.Label($"<b>SEED:</b> {CurrentRun?.Seed} | <b>Floor:</b> {CurrentRun?.CurrentFloor}/{totalFloorsDisplay}{endlessTag} | <b>Corruption:</b> {CurrentRun?.CorruptionLevel}% | <b>Wins:</b> {CurrentRun?.BattlesWon} | <b>Modifier:</b> [{CurrentState?.ActiveModifier}]");
            GUI.color = Color.white;
            GUILayout.EndHorizontal();

            bool isCompact = (ScreenMode == SandboxScreenMode.ActiveBattle && _compactBattleHud);

            if (isCompact)
            {
                GUI.color = new Color(0.4f, 1f, 0.4f);
                GUILayout.Label($"<b>Relics:</b> [{relicsText}]", _logStyle);
                GUI.color = Color.gray;
                GUILayout.Label($"<i>{_saveStatusMsg}</i>", _logStyle);
                GUI.color = Color.white;

                GUILayout.Space(2);
                GUILayout.BeginHorizontal();
                GUI.backgroundColor = ScreenMode == SandboxScreenMode.CampaignMap ? Color.cyan : Color.white;
                if (GUILayout.Button("[1] Map", GUILayout.Height(24))) ScreenMode = SandboxScreenMode.CampaignMap;

                GUI.backgroundColor = ScreenMode == SandboxScreenMode.ActiveBattle ? Color.green : Color.white;
                if (GUILayout.Button("[2] Battle", GUILayout.Height(24))) ScreenMode = SandboxScreenMode.ActiveBattle;

                GUI.backgroundColor = ScreenMode == SandboxScreenMode.BatchSimulator ? new Color(1f, 0.4f, 1f) : Color.white;
                if (GUILayout.Button("[3] Batch Sim", GUILayout.Height(24))) ScreenMode = SandboxScreenMode.BatchSimulator;

                GUI.backgroundColor = Color.white;
                if (GUILayout.Button("Save", GUILayout.Height(24), GUILayout.Width(48))) SaveRunToJson();
                if (GUILayout.Button("Load", GUILayout.Height(24), GUILayout.Width(48))) LoadRunFromJson();
                GUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.BeginHorizontal();
                GUI.color = new Color(0.4f, 1f, 0.4f);
                GUILayout.Label($"<b>Relics Active:</b> [{relicsText}]");
                GUI.color = Color.gray;
                GUILayout.Label($"<i>{_saveStatusMsg}</i>", GUILayout.Width(280));
                GUI.color = Color.white;
                GUILayout.EndHorizontal();

                GUILayout.Space(2);

                // Dòng 2: Nút chuyển màn hình & Lưu/Nạp JSON
                GUILayout.BeginHorizontal();

                GUI.backgroundColor = ScreenMode == SandboxScreenMode.CampaignMap ? Color.cyan : Color.white;
                if (GUILayout.Button("[1] Map & AI", GUILayout.Height(26)))
                {
                    ScreenMode = SandboxScreenMode.CampaignMap;
                }

                GUI.backgroundColor = ScreenMode == SandboxScreenMode.ActiveBattle ? Color.green : Color.white;
                if (GUILayout.Button("[2] 5v5 Battle", GUILayout.Height(26)))
                {
                    ScreenMode = SandboxScreenMode.ActiveBattle;
                }

                GUI.backgroundColor = ScreenMode == SandboxScreenMode.BatchSimulator ? new Color(1f, 0.4f, 1f) : Color.white;
                if (GUILayout.Button("[3] AI Batch Simulator", GUILayout.Height(26)))
                {
                    ScreenMode = SandboxScreenMode.BatchSimulator;
                }

                GUI.backgroundColor = Color.white;
                if (GUILayout.Button("[Save JSON]", GUILayout.Height(26)))
                {
                    SaveRunToJson();
                }

                if (GUILayout.Button("[Load JSON]", GUILayout.Height(26)))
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
            GUILayout.Label("=== PROCEDURAL CAMPAIGN MAP (5-FLOORS) ===", _headerStyle);
            if (GUILayout.Button("[New Run (847291)]", GUILayout.Width(130)))
            {
                CurrentRun = CampaignGenerator.CreateNewRun(847291, CampaignGenerator.CreateDefaultPlayerWarband());
                _saveStatusMsg = "New Run Initialized (Seed: 847291)";
            }
            if (GUILayout.Button("[Random Seed]", GUILayout.Width(100)))
            {
                int rSeed = UnityEngine.Random.Range(100000, 999999);
                CurrentRun = CampaignGenerator.CreateNewRun(rSeed, CampaignGenerator.CreateDefaultPlayerWarband());
                _saveStatusMsg = $"New Run Initialized (Seed: {rSeed})";
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(4);

            var currentNode = CurrentRun?.GetCurrentNode();
            if (CurrentRun != null && (CurrentRun.IsRunCompleted || (currentNode != null && currentNode.IsCompleted && currentNode.NextNodeIds.Count == 0)))
            {
                GUI.backgroundColor = new Color(1f, 0.72f, 0.20f);
                if (GUILayout.Button("<b>[Unlock Next Endless Floor ->]</b>", GUILayout.Height(30)))
                {
                    UnlockNextEndlessFloor();
                }
                GUI.backgroundColor = Color.white;
                GUILayout.Space(4);
            }

            _mapScrollPos = GUILayout.BeginScrollView(_mapScrollPos, GUILayout.Height(210));

            // Hiển thị danh sách các tầng (bao gồm các tầng Endless 5+ nếu đã mở khóa)
            int maxFloor = 4 + (CurrentRun != null ? CurrentRun.EndlessFloorDepth : 0);
            for (int f = 0; f <= maxFloor; f++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"<b>Floor {f}:</b>", GUILayout.Width(65));

                for (int i = 0; i < CurrentRun.Nodes.Count; i++)
                {
                    var node = CurrentRun.Nodes[i];
                    if (node.FloorIndex != f) continue;

                    bool isCurrent = node.NodeId == CurrentRun.CurrentNodeId;
                    bool isNextAvailable = currentNode != null && currentNode.IsCompleted && currentNode.NextNodeIds.Contains(node.NodeId);
                    bool isStartSelectable = (f == 0 && !node.IsCompleted);

                    string modText = node.Modifier != WorldModifierType.None ? $" | {node.Modifier}" : "";
                    bool isCombatNode = node.NodeType == CampaignNodeType.Combat ||
                                        node.NodeType == CampaignNodeType.EliteCombat ||
                                        node.NodeType == CampaignNodeType.Boss;
                    string nodeMeta = isCombatNode
                        ? $"[{node.NodeType} | {node.Biome} | {node.Mission}{modText}]"
                        : $"[{node.NodeType} | {node.Biome}]";
                    string nodeLabel = $"{node.NodeId}: {node.Title}\n{nodeMeta}";
                    if (node.IsCompleted) nodeLabel += " (DONE)";

                    if (isCurrent)
                    {
                        GUI.backgroundColor = Color.yellow;
                    }
                    else if (isNextAvailable || isStartSelectable)
                    {
                        GUI.backgroundColor = Color.green;
                    }
                    else if (node.IsCompleted)
                    {
                        GUI.backgroundColor = new Color(0.4f, 0.4f, 0.4f);
                    }
                    else
                    {
                        GUI.backgroundColor = Color.white;
                    }

                    GUI.enabled = (isCurrent && !node.IsCompleted) || isNextAvailable || isStartSelectable;
                    if (GUILayout.Button(nodeLabel, _nodeStyle, GUILayout.Width(240), GUILayout.Height(36)))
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

            // Hồ sơ hành vi người chơi & dự báo chiến thuật thích ứng (GDD Sections 41 & 42)
            if (CurrentRun != null && CurrentRun.BehaviorProfile != null)
            {
                var profile = CurrentRun.BehaviorProfile;
                SquadStrategyType nextCounterStrat = profile.GetRecommendedCounterStrategy(out EnemyAffixType nextCounterAffix, out string adaptReason);
                GUILayout.BeginVertical(GUI.skin.box);
                GUI.color = new Color(0.55f, 0.92f, 1f);
                GUILayout.Label($"<b>[PLAYER BEHAVIOR PROFILE]</b> {profile.GetProfileSummary()}", _logStyle);
                GUI.color = new Color(1f, 0.78f, 0.35f);
                GUILayout.Label($"<b>[ADAPTIVE AI FORECAST]</b> {adaptReason} (Strategy: {nextCounterStrat}, Affix: {nextCounterAffix})", _logStyle);
                GUI.color = Color.white;
                GUILayout.EndVertical();
                GUILayout.Space(4);
            }

            // Bảng cấu hình Player AI Policy (GDD Section 19)
            GUILayout.Label("=== PLAYER-CONFIGURABLE AI POLICY EDITOR (GDD Section 19) ===", _headerStyle);
            GUILayout.Label("<i>Click buttons below to cycle Behavior Presets, Target Rules, or Skill Activation Conditions per unit:</i>", _logStyle);

            _policyScrollPos = GUILayout.BeginScrollView(_policyScrollPos, GUILayout.Height(190));

            for (int i = 0; i < CurrentRun.PlayerRoster.Count; i++)
            {
                var unit = CurrentRun.PlayerRoster[i];
                var policy = unit.AIPolicy ?? (unit.AIPolicy = new UnitAIPolicy());

                GUILayout.BeginVertical(_unitCardStyle);
                GUILayout.BeginHorizontal();

                GUI.color = Color.cyan;
                GUILayout.Label($"<b>{unit.Name}</b> ({unit.Role})", GUILayout.Width(140));
                GUI.color = Color.white;

                // 1. Behavior Preset Button (Click to cycle)
                string behaviorTxt = $"Behavior: [{policy.BehaviorPreset}]";
                if (GUILayout.Button(behaviorTxt, GUILayout.Width(150)))
                {
                    policy.BehaviorPreset = (UnitBehaviorPreset)(((int)policy.BehaviorPreset + 1) % 5);
                }

                // 2. Target Priority Rule Button (Click to cycle)
                string targetRuleTxt = $"Target: [{policy.PrimaryTargetRule}]";
                if (GUILayout.Button(targetRuleTxt, GUILayout.Width(180)))
                {
                    policy.PrimaryTargetRule = (TargetPriorityRule)(((int)policy.PrimaryTargetRule + 1) % 6);
                }

                // 3. Skill Activation Condition Button (Click to cycle)
                string skillCondTxt = $"Skill: [{policy.SpecialSkillCondition}]";
                if (GUILayout.Button(skillCondTxt, GUILayout.Width(190)))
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
                string outcome = CampaignGenerator.ResolveNonCombatNode(CurrentRun, node);
                _saveStatusMsg = outcome;

                if (CurrentRun != null && CurrentRun.EndlessFloorDepth > 0)
                {
                    _mapScrollPos = new Vector2(0f, 99999f);
                }

                if (CurrentRun.PendingRewards != null && CurrentRun.PendingRewards.Count > 0)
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
                _saveStatusMsg = $"Entered {node.Title} ({node.NodeType})";
            }
        }

        private void DrawActiveBattleScreen(float panelWidth)
        {
            // Header: Thông tin Turn, Phase, Squad Strategies & Nút chuyển chế độ HUD
            GUILayout.BeginHorizontal();
            GUILayout.Label($"TURN {CurrentState.CurrentTurn} | Phase: {CurrentState.CurrentPhase}", _headerStyle);
            if (TurnManager.IsBattleOver(CurrentState, out var winner))
            {
                if (winner == TeamSide.Player)
                {
                    GUI.color = Color.green;
                    GUILayout.Label($"VICTORY!", _headerStyle);
                }
                else
                {
                    GUI.color = Color.red;
                    GUILayout.Label($"DEFEAT!", _headerStyle);
                }
                GUI.color = Color.white;
            }
            if (GUILayout.Button(_compactBattleHud ? "[Expand List]" : "[Compact 2D]", GUILayout.Width(95)))
            {
                _compactBattleHud = !_compactBattleHud;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(2);
            GUILayout.BeginHorizontal();
            GUI.color = Color.cyan;
            GUILayout.Label($"Player: [{CurrentState.PlayerSquadStrategy}]");
            GUI.color = new Color(1f, 0.5f, 0.5f);
            GUILayout.Label($"Enemy: [{CurrentState.EnemySquadStrategy}]");
            GUI.color = new Color(1f, 0.8f, 0.3f);
            GUILayout.Label($"Mod: [{CurrentState.ActiveModifier}]");
            GUI.color = Color.white;

            if (CurrentState.CurrentPhase == TurnPhase.Planning && !TurnManager.IsBattleOver(CurrentState))
            {
                if (GUILayout.Button($"[Cycle Mod]", GUILayout.Width(86)))
                {
                    CurrentState.ActiveModifier = (WorldModifierType)(((int)CurrentState.ActiveModifier + 1) % 5);
                }
            }
            GUILayout.EndHorizontal();

            // Hàng hiển thị Biome & Mục tiêu Nhiệm vụ (GDD Sections 32 & 37)
            GUILayout.Space(2);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<b>Biome:</b> <color=#88FFCC>[{CurrentState.ActiveBiome}]</color> | <b>Goal:</b> <color=yellow>{CurrentState.GetObjectiveSummary()}</color>", _logStyle);
            if (CurrentState.CurrentPhase == TurnPhase.Planning && !TurnManager.IsBattleOver(CurrentState))
            {
                if (GUILayout.Button("[Mission]", GUILayout.Width(68)))
                {
                    MissionType nextMission = (MissionType)(((int)CurrentState.Mission + 1) % 3);
                    CampaignGenerator.ConfigureBattleMission(CurrentState, nextMission, 5);
                    CurrentState.LastPlayerStrategyChangeTurn = -1;
                    CurrentState.LastEnemyStrategyChangeTurn = -1;
                    SquadAI.EvaluateAndUpdateStrategy(CurrentState, TeamSide.Player);
                    SquadAI.EvaluateAndUpdateStrategy(CurrentState, TeamSide.Enemy);
                }

                if (GUILayout.Button("[Biome]", GUILayout.Width(62)))
                {
                    CurrentState.ActiveBiome = (BiomeType)(((int)CurrentState.ActiveBiome + 1) % 3);
                    ApplyBiomeCameraTint();
                }
            }
            GUILayout.EndHorizontal();

            if (CurrentState.CurrentPhase == TurnPhase.Planning && CurrentState.CurrentTurn == 1)
            {
                GUILayout.Space(2);
                GUI.color = Color.cyan;
                GUILayout.Label("<b>[Turn 1 Planning]</b> Click any Player unit on the 2D Grid to swap Formation slots or inspect AI [F3]!", _logStyle);
                GUI.color = Color.white;
            }

            GUILayout.Space(6);

            // Nút bấm tương tác chiến đấu
            if (_compactBattleHud)
            {
                GUILayout.BeginHorizontal();
                GUI.enabled = (CurrentState.CurrentPhase == TurnPhase.Planning && !TurnManager.IsBattleOver(CurrentState));
                if (GUILayout.Button("[SPACE] Auto-Combat", GUILayout.Height(28)))
                {
                    RunAutoCombat();
                }

                if (GUILayout.Button("[Manual: Meteor]", GUILayout.Height(28)))
                {
                    TriggerManualMageMeteor();
                }
                GUI.enabled = true;
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                if (GUILayout.Button("[Test Boss Warden]", GUILayout.Height(26)))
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
                    _saveStatusMsg = "Spawned Boss: The Warden (Multi-Phase Test - Full Warband Restored)";
                }

                if (GUILayout.Button("[Kill Assassin]", GUILayout.Height(26)))
                {
                    KillEnemyAssassinForAdaptationTest();
                }

                if (GUILayout.Button("[R] Reset", GUILayout.Height(26), GUILayout.Width(68)))
                {
                    ResetScenario();
                }
                GUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.BeginHorizontal();
                GUI.enabled = (CurrentState.CurrentPhase == TurnPhase.Planning && !TurnManager.IsBattleOver(CurrentState));
                if (GUILayout.Button("[SPACE] Run Auto-Combat Turn", GUILayout.Height(30)))
                {
                    RunAutoCombat();
                }

                if (GUILayout.Button("[Manual Ult: Mage Meteor]", GUILayout.Height(30)))
                {
                    TriggerManualMageMeteor();
                }
                GUI.enabled = true;

                if (GUILayout.Button("[Test Boss Warden]", GUILayout.Height(30), GUILayout.Width(135)))
                {
                    // Hồi phục 100% Max HP cho toàn bộ warband trước khi test Boss để đảm bảo tính công bằng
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
                    _saveStatusMsg = "Spawned Boss: The Warden (Multi-Phase Test - Full Warband Restored)";
                }

                if (GUILayout.Button("[Kill Assassin]", GUILayout.Height(30), GUILayout.Width(100)))
                {
                    KillEnemyAssassinForAdaptationTest();
                }

                if (GUILayout.Button("[R] Reset", GUILayout.Height(30), GUILayout.Width(65)))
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
                GUILayout.BeginVertical(GUI.skin.box);

                // Row 1: Speed & Step Controls
                GUILayout.BeginHorizontal();

                GUI.backgroundColor = _eventPresenter.SpeedMode == PlaybackSpeedMode.Speed1x ? Color.yellow : Color.white;
                if (GUILayout.Button("[1x]", GUILayout.Height(22))) _eventPresenter.SpeedMode = PlaybackSpeedMode.Speed1x;

                GUI.backgroundColor = _eventPresenter.SpeedMode == PlaybackSpeedMode.Speed2x ? Color.yellow : Color.white;
                if (GUILayout.Button("[2x]", GUILayout.Height(22))) _eventPresenter.SpeedMode = PlaybackSpeedMode.Speed2x;

                GUI.backgroundColor = _eventPresenter.SpeedMode == PlaybackSpeedMode.Speed4x ? Color.yellow : Color.white;
                if (GUILayout.Button("[4x]", GUILayout.Height(22))) _eventPresenter.SpeedMode = PlaybackSpeedMode.Speed4x;

                GUI.backgroundColor = _eventPresenter.IsPaused ? new Color(1f, 0.65f, 0.2f) : Color.white;
                if (GUILayout.Button(_eventPresenter.IsPaused ? "[Resume]" : "[Pause]", GUILayout.Height(22)))
                {
                    _eventPresenter.IsPaused = !_eventPresenter.IsPaused;
                }

                GUI.backgroundColor = Color.white;
                GUI.enabled = CurrentState.EventQueue.Count > 0;
                if (GUILayout.Button("[Step]", GUILayout.Height(22)))
                {
                    _eventPresenter.IsPaused = true;
                    _eventPresenter.StepSingleEvent();
                }

                GUI.enabled = _eventPresenter.IsPlayingEvents;
                if (GUILayout.Button("[Skip]", GUILayout.Height(22)))
                {
                    _eventPresenter.SkipAllPendingEvents();
                }

                GUI.enabled = true;

                if (_audioManager == null)
                {
                    _audioManager = FindFirstObjectByType<BattleAudioManager>();
                }

                if (_audioManager != null)
                {
                    GUI.backgroundColor = _audioManager.IsMuted ? Color.gray : new Color(0.3f, 0.9f, 0.5f);
                    if (GUILayout.Button(_audioManager.IsMuted ? "[SFX: OFF]" : "[SFX: ON]", GUILayout.Height(22)))
                    {
                        _audioManager.IsMuted = !_audioManager.IsMuted;
                        if (!_audioManager.IsMuted) _audioManager.PlayUiClick();
                    }
                    GUI.backgroundColor = Color.white;
                }

                GUILayout.EndHorizontal();

                // Row 2: Live Event Status
                GUILayout.Label($"<color=#88CCFF><b>Queue:</b> {CurrentState.EventQueue.Count}</color> | <i>{_eventPresenter.LastPresentedEventSummary}</i>", _logStyle);

                GUILayout.EndVertical();
            }

            // Nếu trận đấu kết thúc thắng lợi: Hiện nút Claim Rewards & Endless Mode
            if (TurnManager.IsBattleOver(CurrentState, out var battleWinner))
            {
                GUILayout.Space(4);
                if (battleWinner == TeamSide.Player)
                {
                    GUI.backgroundColor = Color.green;
                    if (GUILayout.Button("<b>VICTORY! Claim Rewards & Advance Campaign -></b>", GUILayout.Height(34)))
                    {
                        ClaimBattleVictoryAndAdvance();
                    }
                    GUI.backgroundColor = Color.white;

                    if (CanEnterEndlessMode())
                    {
                        GUILayout.Space(4);
                        GUI.backgroundColor = new Color(1f, 0.72f, 0.20f);
                        if (GUILayout.Button("<b>[BOSS DEFEATED! Enter Endless Mode (Floor 5+) ->]</b>", GUILayout.Height(34)))
                        {
                            EnterEndlessModeFromVictory();
                        }
                        GUI.backgroundColor = Color.white;
                    }
                }
                else
                {
                    GUI.backgroundColor = new Color(0.8f, 0.3f, 0.3f);
                    if (GUILayout.Button("<b>Warband Fallen. Return to Campaign Map</b>", GUILayout.Height(34)))
                    {
                        ReturnToMapOnDefeat();
                    }
                    GUI.backgroundColor = Color.white;
                }
            }

            GUILayout.Space(6);

            // Danh sách 2 phe (nằm trong ScrollView gọn gàng khi ở chế độ Compact 2D)
            if (_compactBattleHud)
            {
                _teamListScrollPos = GUILayout.BeginScrollView(_teamListScrollPos, GUI.skin.box, GUILayout.Height(230f));

                GUI.color = Color.cyan;
                GUILayout.Label("--- PLAYER WARBAND ---", _headerStyle);
                GUI.color = Color.white;
                DrawTeamList(TeamSide.Player);

                GUILayout.Space(6);

                GUI.color = new Color(1f, 0.5f, 0.5f);
                GUILayout.Label("--- ENEMY FORCES ---", _headerStyle);
                GUI.color = Color.white;
                DrawTeamList(TeamSide.Enemy);

                GUILayout.EndScrollView();
            }
            else
            {
                _teamListScrollPos = GUILayout.BeginScrollView(_teamListScrollPos);
                GUILayout.BeginHorizontal();

                // Phe Người chơi
                GUILayout.BeginVertical(GUILayout.Width((panelWidth - 40) * 0.5f));
                GUI.color = Color.cyan;
                GUILayout.Label("--- PLAYER WARBAND ---", _headerStyle);
                GUI.color = Color.white;
                DrawTeamList(TeamSide.Player);
                GUILayout.EndVertical();

                GUILayout.Space(10);

                // Phe Địch
                GUILayout.BeginVertical(GUILayout.Width((panelWidth - 40) * 0.5f));
                GUI.color = new Color(1f, 0.5f, 0.5f);
                GUILayout.Label("--- ENEMY FORCES ---", _headerStyle);
                GUI.color = Color.white;
                DrawTeamList(TeamSide.Enemy);
                GUILayout.EndVertical();

                GUILayout.EndHorizontal();
                GUILayout.EndScrollView();
            }

            GUILayout.Space(6);

            // Nhật ký chiến đấu (Combat Log)
            GUILayout.Label("=== RECENT COMBAT EVENTS ===", _headerStyle);
            _combatLogScrollPos = GUILayout.BeginScrollView(_combatLogScrollPos, GUILayout.Height(130));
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
            GUILayout.Label("=== POST-BATTLE REWARDS (Choose 1 of 3) ===", _headerStyle);
            GUILayout.Label("<i>Select one upgrade or tactical relic to bolster your warband for subsequent floors:</i>", _logStyle);

            GUILayout.Space(10);

            if (CurrentRun.PendingRewards == null || CurrentRun.PendingRewards.Count == 0)
            {
                GUILayout.Label("No pending rewards found.");
                if (GUILayout.Button("Return to Campaign Map", GUILayout.Height(30)))
                {
                    ScreenMode = SandboxScreenMode.CampaignMap;
                }
                return;
            }

            for (int i = 0; i < CurrentRun.PendingRewards.Count; i++)
            {
                var opt = CurrentRun.PendingRewards[i];

                GUILayout.BeginVertical(_rewardCardStyle);
                GUI.color = Color.yellow;
                GUILayout.Label($"<b>{opt.Title}</b>  <color=cyan>[{opt.RewardType}]</color>", _headerStyle);
                GUI.color = Color.white;
                GUILayout.Label(opt.Description, _logStyle);

                GUILayout.Space(6);
                GUI.backgroundColor = Color.green;
                if (GUILayout.Button($"Select {opt.Title}", GUILayout.Height(30)))
                {
                    SelectRewardOption(i);
                    GUILayout.EndVertical();
                    break;
                }
                GUI.backgroundColor = Color.white;

                GUILayout.EndVertical();
                GUILayout.Space(8);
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
                    GUI.backgroundColor = new Color(0.3f, 0.3f, 0.3f, 0.5f);
                }
                else
                {
                    GUI.backgroundColor = (team == TeamSide.Player)
                        ? new Color(0.1f, 0.25f, 0.35f, 0.9f)
                        : new Color(0.35f, 0.15f, 0.15f, 0.9f);
                }

                GUILayout.BeginVertical(_unitCardStyle);

                string statusText = "";
                if (u.IsPriorityObjective) statusText += " <color=#FFD700>[VIP]</color>";
                if (u.IsStunned) statusText += " <color=yellow>[STUN]</color>";
                if (u.IsMarked) statusText += " <color=red>[MARK]</color>";
                if (u.BossPhase > 0) statusText += $" <color=orange>[BOSS PHASE {u.BossPhase}]</color>";
                if (u.Affix != EnemyAffixType.None && !u.Name.Contains(u.Affix.ToString())) statusText += $" <color=magenta>[{u.Affix}]</color>";
                if (!string.IsNullOrEmpty(u.ProtectingAllyId)) statusText += $" <color=green>[PROT by {u.ProtectingAllyId}]</color>";

                string stateStatus = u.IsAlive ? $"HP: {u.CurrentHP}/{u.MaxHP}" : "<color=gray>[DEAD]</color>";
                if (u.Shield > 0) stateStatus += $" (+{u.Shield} Shd)";

                GUILayout.Label($"<b>{u.Name}</b> ({u.Role} | {u.Position.Row}[{u.Position.Column}]) {statusText}");
                GUILayout.Label($"{stateStatus} | Năng lượng: {u.CurrentEnergy}/{u.MaxEnergy} | Tốc: {u.Speed}");

                // Hiển thị và cho phép chỉnh nhanh Policy & Chế độ kỹ năng (Auto/SemiAuto/Manual) trong Planning Phase
                if (team == TeamSide.Player && u.IsAlive && CurrentState.CurrentPhase == TurnPhase.Planning)
                {
                    if (u.AIPolicy != null)
                    {
                        GUILayout.BeginHorizontal();
                        if (GUILayout.Button($"P:[{u.AIPolicy.BehaviorPreset}]", GUILayout.Height(18)))
                        {
                            u.AIPolicy.BehaviorPreset = (UnitBehaviorPreset)(((int)u.AIPolicy.BehaviorPreset + 1) % 5);
                        }
                        if (GUILayout.Button($"T:[{u.AIPolicy.PrimaryTargetRule}]", GUILayout.Height(18)))
                        {
                            u.AIPolicy.PrimaryTargetRule = (TargetPriorityRule)(((int)u.AIPolicy.PrimaryTargetRule + 1) % 6);
                        }
                        GUILayout.EndHorizontal();
                    }

                    bool hasSpecialSkill = false;
                    for (int s = 0; s < u.Skills.Count; s++)
                    {
                        if (u.Skills[s].Slot != SkillSlotType.BasicAttack)
                        {
                            hasSpecialSkill = true;
                            break;
                        }
                    }

                    if (hasSpecialSkill)
                    {
                        GUILayout.BeginHorizontal();
                        for (int s = 0; s < u.Skills.Count; s++)
                        {
                            var sk = u.Skills[s];
                            if (sk.Slot == SkillSlotType.BasicAttack) continue;

                            if (GUILayout.Button($"{sk.Name}:{sk.ControlMode}", GUILayout.Height(20)))
                            {
                                sk.ControlMode = (SkillControlMode)(((int)sk.ControlMode + 1) % 3);
                            }

                            if (sk.ControlMode == SkillControlMode.Manual && sk.IsReady(u.CurrentEnergy))
                            {
                                GUI.backgroundColor = Color.green;
                                if (GUILayout.Button("[CAST]", GUILayout.Width(52), GUILayout.Height(20)))
                                {
                                    ExecutePlayerManualSkill(u, sk);
                                }
                                GUI.backgroundColor = Color.white;
                            }
                        }
                        GUILayout.EndHorizontal();
                    }
                }

                // Liệt kê Cooldown kỹ năng
                string skillsCd = "Chiêu: ";
                for (int s = 0; s < u.Skills.Count; s++)
                {
                    var sk = u.Skills[s];
                    string cdStr = sk.CurrentCooldown > 0 ? $"[CD:{sk.CurrentCooldown}]" : "[Ready]";
                    skillsCd += $"{sk.Name}{cdStr} ";
                }
                GUILayout.Label(skillsCd);

                GUILayout.EndVertical();
                GUI.backgroundColor = Color.white;
                GUILayout.Space(2);
            }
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

                        if (bestEnemy == null ||
                            (candidate.IsPriorityObjective && !bestEnemy.IsPriorityObjective) ||
                            (candidate.IsPriorityObjective == bestEnemy.IsPriorityObjective && candidate.CurrentHP < bestEnemy.CurrentHP))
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
            GUILayout.Label("=== HEADLESS AI BATCH SIMULATOR (GDD Section 25 & 49) ===", _headerStyle);
            GUILayout.Label("<i>Runs headless automated batch simulations of N full battles instantaneously in pure C# with randomized seed variance to evaluate AI performance and win rates.</i>", _logStyle);

            GUILayout.Space(8);

            // Hàng tùy chỉnh tham số giả lập
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.BeginHorizontal();

            GUI.color = Color.yellow;
            GUILayout.Label("<b>Simulation Parameters:</b>", GUILayout.Width(170));
            GUI.color = Color.white;

            if (GUILayout.Button($"World Modifier: [{_simModifier}]", GUILayout.Height(28)))
            {
                _simModifier = (WorldModifierType)(((int)_simModifier + 1) % 5);
            }

            if (GUILayout.Button($"Team AI Preset: [{_simPreset}]", GUILayout.Height(28)))
            {
                _simPreset = (UnitBehaviorPreset)(((int)_simPreset + 1) % 5);
            }

            GUILayout.EndHorizontal();

            GUILayout.Space(6);

            // Nút bấm thực thi giả lập
            GUILayout.BeginHorizontal();
            GUI.backgroundColor = Color.green;
            if (GUILayout.Button("[Run 50 Matches (Fast)]", GUILayout.Height(34)))
            {
                int baseSeed = CurrentRun != null ? CurrentRun.Seed : 12345;
                _lastSimResult = AIBatchSimulator.RunBatchSimulation(50, baseSeed, _simModifier, _simPreset);
                _simViewTab = 0;
                _saveStatusMsg = $"Batch Sim Completed: 50 matches ({_lastSimResult.ElapsedMilliseconds:F1}ms)";
            }

            GUI.backgroundColor = new Color(0.3f, 0.8f, 1f);
            if (GUILayout.Button("[Run 100 Matches (Academic Benchmark)]", GUILayout.Height(34)))
            {
                int baseSeed = CurrentRun != null ? CurrentRun.Seed : 12345;
                _lastSimResult = AIBatchSimulator.RunBatchSimulation(100, baseSeed, _simModifier, _simPreset);
                _simViewTab = 0;
                _saveStatusMsg = $"Batch Sim Completed: 100 matches ({_lastSimResult.ElapsedMilliseconds:F1}ms)";
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.Space(6);

            // Nút bấm kiểm thử QA toàn diện tự động
            GUI.backgroundColor = new Color(1f, 0.85f, 0.2f);
            if (GUILayout.Button("<b>[Run Full QA & Balance Audit (Auto-Test All Systems)]</b>", GUILayout.Height(36)))
            {
                int baseSeed = CurrentRun != null ? CurrentRun.Seed : 847291;
                try
                {
                    _qaAuditReport = CrownlessWarband.Core.AI.QAAndBalanceAuditor.RunFullQAAudit(baseSeed);
                    _simViewTab = 1;
                    _saveStatusMsg = "QA & Balance Audit Completed successfully!";
                }
                catch (System.Exception ex)
                {
                    _qaAuditReport = $"[FATAL AUDIT ERROR]: {ex.Message}\n{ex.StackTrace}";
                    _simViewTab = 1;
                    _saveStatusMsg = "QA & Balance Audit encountered an error!";
                }
            }
            GUI.backgroundColor = Color.white;

            GUILayout.EndVertical();

            GUILayout.Space(8);

            // Hàng thanh điều hướng Sub-Tabs (Cho phép chuyển đổi linh hoạt giữa 50/100 matches và QA Audit)
            GUILayout.BeginHorizontal();

            GUI.backgroundColor = _simViewTab == 0 ? Color.cyan : Color.white;
            string matchTabTitle = _lastSimResult != null ? $"[1. Match Sim ({_lastSimResult.TotalBattles} matches)]" : "[1. Match Sim Results]";
            if (GUILayout.Button(matchTabTitle, GUILayout.Height(28)))
            {
                _simViewTab = 0;
            }

            GUI.backgroundColor = _simViewTab == 1 ? new Color(1f, 0.85f, 0.2f) : Color.white;
            string qaTabTitle = !string.IsNullOrEmpty(_qaAuditReport) ? "[2. QA & Balance Audit (Available)]" : "[2. QA & Balance Audit]";
            if (GUILayout.Button(qaTabTitle, GUILayout.Height(28)))
            {
                _simViewTab = 1;
            }

            GUI.backgroundColor = _simViewTab == 2 ? Color.green : Color.white;
            if (GUILayout.Button("[3. View Both Stacked (Dual Monitor)]", GUILayout.Height(28)))
            {
                _simViewTab = 2;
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
            else
            {
                DrawMatchSimulationSection(panelWidth, isCompact: true);
                GUILayout.Space(6);
                DrawQAAuditSection(isCompact: true);
            }
        }

        private void DrawMatchSimulationSection(float panelWidth, bool isCompact)
        {
            if (_lastSimResult != null)
            {
                GUILayout.Label("=== SIMULATION METRICS BREAKDOWN ===", _subHeaderStyle);

                GUILayout.BeginHorizontal();

                // Thẻ Win Rate
                GUILayout.BeginVertical(GUI.skin.box, GUILayout.Width(panelWidth * 0.28f));
                GUI.color = _lastSimResult.PlayerWinRate >= 50f ? Color.green : Color.yellow;
                GUILayout.Label($"<b>Win Rate: {_lastSimResult.PlayerWinRate:F1}%</b>", _headerStyle);
                GUI.color = Color.white;
                GUILayout.Label($"Wins: {_lastSimResult.PlayerWins} | Losses: {_lastSimResult.EnemyWins} | Draws: {_lastSimResult.Draws}");
                GUILayout.EndVertical();

                // Thẻ Avg Turns & Strategy Adaptations
                GUILayout.BeginVertical(GUI.skin.box, GUILayout.Width(panelWidth * 0.36f));
                GUI.color = Color.cyan;
                GUILayout.Label($"<b>Avg Turns: {_lastSimResult.AverageTurns:F1}</b>", _headerStyle);
                GUI.color = Color.white;
                GUILayout.Label($"Adaptations: {_lastSimResult.TotalStrategyAdaptations} ({(float)_lastSimResult.TotalStrategyAdaptations / _lastSimResult.TotalBattles:F1}/match)");
                GUILayout.EndVertical();

                // Thẻ Hiệu năng Thời gian
                GUILayout.BeginVertical(GUI.skin.box);
                GUI.color = Color.magenta;
                GUILayout.Label($"<b>Speed: {_lastSimResult.ElapsedMilliseconds:F1} ms</b>", _headerStyle);
                GUI.color = Color.white;
                GUILayout.Label($"Avg: {_lastSimResult.ElapsedMilliseconds / _lastSimResult.TotalBattles:F2} ms/match");
                GUILayout.EndVertical();

                GUILayout.EndHorizontal();

                GUILayout.Space(4);

                // Hộp hiển thị chi tiết báo cáo dạng text
                GUILayout.Label("=== FULL SIMULATION REPORT (Academic Output) ===", _subHeaderStyle);
                float scrollHeight = isCompact ? 100 : 160;
                _simReportScrollPos = GUILayout.BeginScrollView(_simReportScrollPos, GUI.skin.box, GUILayout.Height(scrollHeight));
                GUILayout.TextArea(_lastSimResult.SummaryReport, _logStyle);
                GUILayout.EndScrollView();
            }
            else
            {
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label("No match simulation has been run yet. Click [Run 50 Matches] or [Run 100 Matches] above to execute headless matches instantaneously.", _logStyle);
                GUILayout.EndVertical();
            }
        }

        private void DrawQAAuditSection(bool isCompact)
        {
            if (!string.IsNullOrEmpty(_qaAuditReport))
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("=== AUTOMATED QA & BALANCE AUDIT REPORT ===", _headerStyle);
                if (GUILayout.Button("[Clear Audit Report]", GUILayout.Width(130), GUILayout.Height(22)))
                {
                    _qaAuditReport = null;
                }
                GUILayout.EndHorizontal();

                float scrollHeight = isCompact ? 140 : 250;
                _qaAuditScrollPos = GUILayout.BeginScrollView(_qaAuditScrollPos, GUI.skin.box, GUILayout.Height(scrollHeight));
                GUILayout.TextArea(_qaAuditReport, _logStyle);
                GUILayout.EndScrollView();
            }
            else
            {
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label("No QA & Balance Audit has been run yet. Click [Run Full QA & Balance Audit] above to verify invariants, serialization and AI stability.", _logStyle);
                GUILayout.EndVertical();
            }
        }

        public bool HasSaveFile()
        {
            return File.Exists(SaveFilePath);
        }

        public void StartNewRun(int seed = 0)
        {
            FloatingTextView ftv = FindFirstObjectByType<FloatingTextView>();
            ftv?.ClearAll();

            int actualSeed = seed != 0 ? seed : UnityEngine.Random.Range(100000, 999999);
            CurrentRun = CampaignGenerator.CreateNewRun(actualSeed, CampaignGenerator.CreateDefaultPlayerWarband());
            CurrentState = null;
            IsDebugMode = false;
            IsFinalGameOverModalOpen = false;
            AIDebugOverlayUI aiDebug = FindFirstObjectByType<AIDebugOverlayUI>();
            aiDebug?.SetVisible(false);
            ScreenMode = SandboxScreenMode.CampaignMap;
            _saveStatusMsg = $"Started New Run (Seed: {CurrentRun.Seed})";
        }

        public bool ContinueSavedRun()
        {
            if (!HasSaveFile())
            {
                _saveStatusMsg = "File not found or invalid JSON.";
                return false;
            }

            RunState previousRun = CurrentRun;
            CurrentRun = null;
            LoadRunFromJson();
            if (CurrentRun != null)
            {
                FloatingTextView ftv = FindFirstObjectByType<FloatingTextView>();
                ftv?.ClearAll();

                CurrentState = null;
                IsDebugMode = false;
                IsFinalGameOverModalOpen = false;
                AIDebugOverlayUI aiDebug = FindFirstObjectByType<AIDebugOverlayUI>();
                aiDebug?.SetVisible(false);
                bool hasPendingRewards = CurrentRun.PendingRewards != null && CurrentRun.PendingRewards.Count > 0;
                ScreenMode = hasPendingRewards ? SandboxScreenMode.PostBattleReward : SandboxScreenMode.CampaignMap;
                return true;
            }

            CurrentRun = previousRun;
            return false;
        }

        public void OpenDebugSandbox()
        {
            IsDebugMode = true;
            IsFinalGameOverModalOpen = false;
            if (CurrentRun == null)
            {
                CurrentRun = CampaignGenerator.CreateNewRun(847291, CampaignGenerator.CreateDefaultPlayerWarband());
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
            IsDebugMode = !IsDebugMode;
            IsFinalGameOverModalOpen = false;
            if (IsDebugMode && ScreenMode == SandboxScreenMode.MainMenu)
            {
                ScreenMode = SandboxScreenMode.ActiveBattle;
                if (CurrentState == null)
                {
                    ResetScenario();
                }
                ApplyBiomeCameraTint();
            }
        }

        public bool SelectRewardOption(int optionIndex)
        {
            if (CurrentRun == null || CurrentRun.PendingRewards == null) return false;
            if (optionIndex < 0 || optionIndex >= CurrentRun.PendingRewards.Count) return false;

            var opt = CurrentRun.PendingRewards[optionIndex];
            CampaignGenerator.ApplyReward(CurrentRun, opt);
            CurrentRun.PendingRewards.Clear();
            ScreenMode = SandboxScreenMode.CampaignMap;
            _saveStatusMsg = $"Applied Reward: {opt.Title}";
            return true;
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
                CampaignGenerator.CompleteNodeVictory(CurrentRun, node, CurrentState);
            }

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
                CampaignGenerator.CompleteNodeVictory(CurrentRun, activeNode, CurrentState);
            }

            CampaignGenerator.AdvanceToNextEndlessFloor(CurrentRun);
            CurrentRun.PendingRewards = CampaignGenerator.GeneratePostBattleRewards(
                CurrentRun.Seed,
                CurrentRun.CurrentFloor,
                CurrentRun.CollectedRelics);
            _mapScrollPos = new Vector2(0f, 99999f);
            ScreenMode = SandboxScreenMode.PostBattleReward;
            _saveStatusMsg = $"Entered Endless Mode! Floor {4 + CurrentRun.EndlessFloorDepth} unlocked!";
        }

        public void ReturnToMapOnDefeat()
        {
            FloatingTextView ftv = FindFirstObjectByType<FloatingTextView>();
            ftv?.ClearAll();

            ScreenMode = SandboxScreenMode.CampaignMap;
        }

        public void FinalizeCampaignVictoryGameOver()
        {
            if (CurrentRun == null || CurrentState == null) return;

            FloatingTextView ftv = FindFirstObjectByType<FloatingTextView>();
            ftv?.ClearAll();

            CampaignNode node = CurrentRun.GetCurrentNode();
            if (node != null && !node.IsCompleted)
            {
                CampaignGenerator.CompleteNodeVictory(CurrentRun, node, CurrentState);
            }

            if (CurrentRun.PendingRewards != null)
            {
                CurrentRun.PendingRewards.Clear();
            }

            CurrentRun.IsRunCompleted = true;
            _saveStatusMsg = "Campaign Completed! Victory over The Warden!";
        }

        public void UnlockNextEndlessFloor()
        {
            if (CurrentRun == null) return;

            CampaignNode currentNode = CurrentRun.GetCurrentNode();
            if (CurrentRun.IsRunCompleted ||
                (currentNode != null && currentNode.IsCompleted && currentNode.NextNodeIds.Count == 0))
            {
                CampaignGenerator.AdvanceToNextEndlessFloor(CurrentRun);
                _mapScrollPos = new Vector2(0f, 99999f);
                _saveStatusMsg = $"Unlocked Endless Floor {4 + CurrentRun.EndlessFloorDepth}!";
            }
        }

        public void SaveRunToJson()
        {
            if (CurrentRun == null) return;
            try
            {
                SaveSystem.SaveRunToFile(CurrentRun, SaveFilePath);
                _saveStatusMsg = $"Saved Run to: {SaveFilePath}";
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
                var loaded = SaveSystem.LoadRunFromFile(SaveFilePath);
                if (loaded != null)
                {
                    CurrentRun = loaded;
                    _saveStatusMsg = $"Loaded Run (Seed: {loaded.Seed}, Floor: {loaded.CurrentFloor})";
                }
                else
                {
                    _saveStatusMsg = "File not found or invalid JSON.";
                }
            }
            catch (Exception ex)
            {
                _saveStatusMsg = $"Load Failed: {ex.Message}";
            }
        }
    }
}
