using System;
using System.Collections.Generic;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Core.Meta;
using CrownlessWarband.Core.Events;
using CrownlessWarband.Core.Roguelite;
using CrownlessWarband.Presentation.BattleView;
using TMPro;
using UnityEngine;

namespace CrownlessWarband.Presentation.UI
{
    public class BattleHudView : MonoBehaviour
    {
        private const int MaxAllyCards = 5;
        private const int MaxSkillOrbs = 4;
        private const int MaxTurnOrderSlots = 8;
        private const int MaxRelicTraySlots = 18;
        private const int MaxAllyStatusIcons = 3;
        private const int MaxEnemySkills = 3;

        private sealed class AllyCardSlot
        {
            public GameObject Root;
            public UnityEngine.UI.Button SelectButton;
            public UnityEngine.UI.Image Background;
            public UnityEngine.UI.Image BorderOutline;
            public UnityEngine.UI.Image PortraitBg;
            public UnityEngine.UI.Image PortraitIcon;
            public TextMeshProUGUI NameText;
            public TextMeshProUGUI RoleCodeText;
            public GameObject StatusBadgeRoot;
            public readonly UnityEngine.UI.Image[] StatusIcons = new UnityEngine.UI.Image[MaxAllyStatusIcons];
            public RectTransform HpFillRect;
            public RectTransform ShieldFillRect;
            public RectTransform EnergyFillRect;
            public TextMeshProUGUI EnergyValueText;
            public TextMeshProUGUI HpValueText;

            public string BoundUnitId;
            public int CachedHp = -1;
            public int CachedMaxHp = -1;
            public int CachedShield = -1;
            public int CachedEnergy = -1;
            public int CachedMaxEnergy = -1;
            public bool CachedAlive = true;
            public int CachedHighlightState = -1; // 0=normal, 1=focused, 2=acting, 3=dead
            public int CachedBadgeMask = -1;      // bitmask: 1=stun, 2=mark, 4=prot, 8=shield
            public UnitRole CachedRole = (UnitRole)(-1);
            public string CachedName;
            public bool PortraitApplied;
        }

        private sealed class RelicTraySlot
        {
            public GameObject Root;
            public UnityEngine.UI.Image SocketBg;
            public UnityEngine.UI.Image Outline;
            public UnityEngine.UI.Image IconImage;
            public UnityEngine.UI.Button Button;
            public RelicType BoundRelic;
        }

        private sealed class EnemySkillRowSlot
        {
            public GameObject Root;
            public UnityEngine.UI.Image IconImage;
            public TextMeshProUGUI TitleText;
            public TextMeshProUGUI DescText;
        }

        private sealed class TurnOrderSlot
        {
            public GameObject Root;
            public UnityEngine.UI.Image Background;
            public UnityEngine.UI.Image Outline;
            public UnityEngine.UI.Image PortraitIcon;
            public TextMeshProUGUI FallbackText;
            public TextMeshProUGUI OrderTagText;
        }

        private sealed class HeroRunCombatStat
        {
            public int DamageDealt;
            public int DamageTaken;
            public int HealingDone;
        }

        private sealed class FinalResultHeroSlot
        {
            public GameObject Root;
            public UnityEngine.UI.Image CardBg;
            public UnityEngine.UI.Image Outline;
            public UnityEngine.UI.Image PortraitIcon;
            public GameObject MvpBadgeRoot;
            public TextMeshProUGUI NameText;
            public GameObject KoBadgeRoot;
            public TextMeshProUGUI DmgValueText;
            public TextMeshProUGUI TakenValueText;
            public TextMeshProUGUI HealValueText;
        }

        private sealed class SkillOrbSlot
        {
            public GameObject Root;
            public GameObject ModePillRoot;
            public UnityEngine.UI.Button ModePillButton;
            public TextMeshProUGUI ModePillText;
            public UnityEngine.UI.Image ModePillIcon;
            public GameObject ManualReadyRing;
            public UnityEngine.UI.Image ManualReadyRingImage;
            public GameObject IconGlowRing;
            public UnityEngine.UI.Image IconGlowRingImage;
            public UnityEngine.UI.Button OrbButton;
            public UnityEngine.UI.Image OrbIconImage;
            public TextMeshProUGUI OrbCodeText;
            public TextMeshProUGUI OrbCostText;

            public string BoundUnitId;
            public SkillInstance BoundSkill;
            public string CachedSkillId;
            public SkillControlMode CachedMode = (SkillControlMode)(-1);
            public int CachedCost = -1;
            public int CachedCooldown = -1;
            public bool CachedReady = true;
            public bool CachedManualReady;
            public bool CachedQueued;
            public SkillSlotType CachedSlotType = (SkillSlotType)(-1);
            public SkillEffectType CachedEffectType = (SkillEffectType)(-1);
        }

        [SerializeField] private BattleSandboxController sandboxController;
        [SerializeField] private BattlefieldGridView gridView;
        [SerializeField] private CombatEventPresenter eventPresenter;
        [SerializeField] private MainMenuAndSettingsView mainMenuAndSettingsView;
        [SerializeField] private BattleModalsView modalsView;

        private Canvas _hudCanvas;
        private Canvas _finalGameOverCanvas;

        // Top-Left Status Badge, Crown Shard Pill & Relic Tray
        private TextMeshProUGUI _statusLine1Text;
        private TextMeshProUGUI _statusLine2Text;
        private TextMeshProUGUI _hudShardText;
        private TextMeshProUGUI _hudGoldText;
        private int _cachedHudRunShards = -1;
        private int _cachedHudBankedShards = -1;
        private int _cachedHudGold = -1;
        private bool _cachedHudShardsBanked;
        private GameObject _relicTrayRoot;
        private readonly RelicTraySlot[] _relicTraySlots = new RelicTraySlot[MaxRelicTraySlots];
        private int _cachedRelicTrayHash = -1;

        // Click-to-Inspect Combat Relic Stats Card (chỉ mở khi người chơi nhấn vào icon Relic)
        private GameObject _relicStatsCardRoot;
        private UnityEngine.UI.Image _relicStatsOutline;
        private UnityEngine.UI.Image _relicStatsSocketImg;
        private UnityEngine.UI.Image _relicStatsIconImg;
        private TextMeshProUGUI _relicStatsTitleText;
        private TextMeshProUGUI _relicStatsTierText;
        private TextMeshProUGUI _relicStatsDescText;
        private UnityEngine.UI.Image _relicStatsAccentBar;
        private TextMeshProUGUI _relicStatsBodyText;
        private RelicType _inspectedRelicType = RelicType.None;
        private string _lastCachedRelicStatSnap;

        // Top-Center Banner, Boss HP & Turn Order Strip
        private UnityEngine.UI.Image _turnBannerOutline;
        private TextMeshProUGUI _turnBannerText;
        private GameObject _bossBarRoot;
        private UnityEngine.UI.Image _bossPortraitIcon;
        private bool _bossPortraitApplied;
        private RectTransform _bossHpFillRect;
        private TextMeshProUGUI _bossHpText;
        private RectTransform _turnOrderRect;
        private GameObject _turnOrderRoot;
        private readonly TurnOrderSlot[] _turnOrderSlots = new TurnOrderSlot[MaxTurnOrderSlots];
        private readonly List<UnitState> _turnOrderBuffer = new List<UnitState>(12);
        private static readonly Comparison<UnitState> TurnOrderComparison = CompareTurnOrder;
        private readonly string[] _cachedTurnOrderIds = new string[MaxTurnOrderSlots];
        private readonly int[] _cachedTurnOrderSpeeds = new int[MaxTurnOrderSlots];
        private int _cachedTurnOrderCount = -1;
        private string _cachedTurnOrderActingId;
        private bool _cachedTurnOrderBossOffset;

        // Top-Right Controls
        private UnityEngine.UI.Button _speedButton;
        private TextMeshProUGUI _speedButtonText;
        private UnityEngine.UI.Button _pauseButton;
        private TextMeshProUGUI _pauseButtonText;
        private UnityEngine.UI.Button _stepButton;
        private TextMeshProUGUI _stepButtonText;
        private UnityEngine.UI.Button _skipButton;
        private TextMeshProUGUI _skipButtonText;
        private UnityEngine.UI.Button _settingsButton;

        // Bottom-Left Ally Cards
        private readonly AllyCardSlot[] _allyCards = new AllyCardSlot[MaxAllyCards];
        private readonly List<UnitState> _playerUnitsBuffer = new List<UnitState>(8);

        // Bottom-Right Skill Panel & Turn Action
        private UnityEngine.UI.Image _focusedHeroPortraitIcon;
        private TextMeshProUGUI _focusedAllyLabel;
        private UnityEngine.UI.Button _policyButton;
        private TextMeshProUGUI _orbStatusHintText;
        private readonly SkillOrbSlot[] _skillOrbs = new SkillOrbSlot[MaxSkillOrbs];
        private UnityEngine.UI.Button _runTurnButton;
        private TextMeshProUGUI _runTurnButtonText;
        private UnityEngine.UI.Image _runTurnIcon;
        private UnityEngine.UI.Image _runTurnOutline;

        // Enemy Mini-Inspector & Floating Battle Tooltip
        private GameObject _enemyInspectorRoot;
        private UnityEngine.UI.Image _enemyInspPortrait;
        private TextMeshProUGUI _enemyInspHeaderText;
        private TextMeshProUGUI _enemyInspStatsText;
        private readonly EnemySkillRowSlot[] _enemySkillRows = new EnemySkillRowSlot[MaxEnemySkills];
        private UnityEngine.UI.Button _enemyInspCloseButton;
        private string _inspectedEnemyId;
        private string _lastCachedEnemySnap;

        private GameObject _battleTooltipRoot;
        private RectTransform _battleTooltipRect;
        private UnityEngine.UI.Image _battleTooltipOutline;
        private UnityEngine.UI.Image _battleTooltipAccentBar;
        private GameObject _battleTooltipIconBox;
        private UnityEngine.UI.Image _battleTooltipIcon;
        private TextMeshProUGUI _battleTooltipTitleText;
        private TextMeshProUGUI _battleTooltipSubText;
        private RectTransform _battleTooltipDividerRect;
        private TextMeshProUGUI _battleTooltipBodyText;

        // Center Victory & Defeat Modals (separated)
        private GameObject _victoryModalRoot;
        private TextMeshProUGUI _victoryTitleText;
        private TextMeshProUGUI _victoryShardsText;
        private TextMeshProUGUI _victoryGoldText;
        private GameObject _victoryShardsRowRoot;
        private TextMeshProUGUI _victoryHealText;
        private GameObject _defeatModalRoot;
        private UnityEngine.UI.Button _victoryClaimButton;
        private TextMeshProUGUI _victoryClaimButtonText;
        private UnityEngine.UI.Button _endlessButton;
        private UnityEngine.UI.Button _defeatReturnButton;

        // Final Campaign Victory / Defeat Game Over Summary Modal
        private GameObject _finalGameOverModalRoot;
        private UnityEngine.UI.Image _finalGameOverCardOutline;
        private TextMeshProUGUI _finalGameOverTitleText;
        private readonly FinalResultHeroSlot[] _finalHeroSlots = new FinalResultHeroSlot[MaxAllyCards];
        private GameObject _finalRelicRowRoot;
        private readonly UnityEngine.UI.Image[] _finalRelicIcons = new UnityEngine.UI.Image[MaxRelicTraySlots];
        private TextMeshProUGUI _finalGameOverDescText;
        private TextMeshProUGUI _finalShardStripText;
        private UnityEngine.UI.Button _finalPlayAgainButton;
        private UnityEngine.UI.Button _finalSkillTreeButton;
        private UnityEngine.UI.Button _finalMainMenuButton;
        private BattleState _lastObservedBattleState;
        private RunState _lastStatsTrackedRun;
        private BattleState _lastStatsTrackedBattle;
        private readonly Dictionary<string, HeroRunCombatStat> _runHeroStats = new Dictionary<string, HeroRunCombatStat>(8);
        private readonly Dictionary<string, HeroRunCombatStat> _battleHeroStats = new Dictionary<string, HeroRunCombatStat>(8);
        private bool _subscribedToEventPresenter;
        private int _finalEndModalState; // 0 = Không mở, 1 = Modal Chiến Thắng Trò Chơi, 2 = Modal Thua Trò Chơi

        // Selection & Status state
        private string _focusedAllyId;
        private string _lastSeenGridSelectedId;
        private string _transientHint;
        private float _transientHintTimer;

        // Cached values for zero-GC Update()
        private bool _statusLine1Initialized;
        private bool _cachedIsBossBattle;
        private int _cachedFloor = -1;
        private BiomeType _cachedBiome = (BiomeType)(-1);
        private WorldModifierType _cachedModifier = (WorldModifierType)(-1);
        private int _cachedRelicCount = -1;
        private SquadStrategyType _cachedPlayerStrat = (SquadStrategyType)(-1);
        private SquadStrategyType _cachedEnemyStrat = (SquadStrategyType)(-1);

        private bool _bannerInitialized;
        private int _cachedBannerTurn = -1;
        private bool _cachedBannerShowOutcome;
        private bool _cachedBannerPaused;
        private bool _cachedBannerInitialPrep;
        private TeamSide? _cachedWinner;

        private bool _cachedBossVisible;
        private int _cachedBossHp = -1;
        private int _cachedBossMaxHp = -1;
        private int _cachedBossPhase = -1;
        private string _cachedBossName;

        private PlaybackSpeedMode _cachedSpeedMode = (PlaybackSpeedMode)(-1);
        private bool _cachedPaused;
        private bool _topControlsInitialized;
        private bool _cachedPauseInteractable = true;
        private bool _cachedStepInteractable;
        private bool _cachedSkipInteractable;
        private bool _actionBtnInitialized;
        private bool _cachedActionBtnPaused;
        private bool _cachedActionBtnInitialPrep;
        private bool _cachedRunTurnInteractable = true;
        private string _cachedFocusedStatsKey;

        private static readonly Color GuardianColor = new Color(0.145f, 0.388f, 0.922f, 1f);
        private static readonly Color VanguardColor = new Color(0.918f, 0.345f, 0.047f, 1f);
        private static readonly Color RangerColor = new Color(0.086f, 0.639f, 0.290f, 1f);
        private static readonly Color MageColor = new Color(0.576f, 0.200f, 0.918f, 1f);
        private static readonly Color MedicColor = new Color(0.051f, 0.580f, 0.533f, 1f);

        private static readonly Color OrbDamageColor = new Color(0.86f, 0.30f, 0.16f, 1f);
        private static readonly Color OrbHealColor = new Color(0.14f, 0.65f, 0.36f, 1f);
        private static readonly Color OrbShieldColor = new Color(0.18f, 0.48f, 0.85f, 1f);
        private static readonly Color OrbStunColor = new Color(0.56f, 0.24f, 0.78f, 1f);
        private static readonly Color OrbFrostColor = new Color(0.28f, 0.80f, 0.98f, 1f); // Xanh băng giá cho Disable Frost
        private static readonly Color OrbMarkColor = new Color(0.76f, 0.54f, 0.12f, 1f);

        private static readonly Color ActionNormalColor = new Color(0.11f, 0.46f, 0.58f, 1f);
        private static readonly Color PauseActiveColor = new Color(0.68f, 0.46f, 0.06f, 1f);

        private void Awake()
        {
            EnsureReferences();
            BuildHudCanvas();
            _hudCanvas.gameObject.SetActive(false);
            if (_finalGameOverCanvas != null)
            {
                _finalGameOverCanvas.gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            EnsureReferences();
            SyncTrackedRunAndBattleStats();

            bool shouldShow = sandboxController != null &&
                              sandboxController.ScreenMode == SandboxScreenMode.ActiveBattle &&
                              !sandboxController.IsDebugMode &&
                              sandboxController.CurrentState != null;

            if (_hudCanvas != null && _hudCanvas.gameObject.activeSelf != shouldShow)
            {
                _hudCanvas.gameObject.SetActive(shouldShow);
            }

            if (!shouldShow)
            {
                CloseRelicStatsCard();
                bool keepFinalModalOnMap = sandboxController != null &&
                                           sandboxController.ScreenMode == SandboxScreenMode.CampaignMap &&
                                           sandboxController.IsFinalGameOverModalOpen &&
                                           !sandboxController.IsDebugMode &&
                                           _finalEndModalState != 0;
                if (!keepFinalModalOnMap && _finalEndModalState != 0)
                {
                    _finalEndModalState = 0;
                    if (_finalGameOverModalRoot != null)
                    {
                        _finalGameOverModalRoot.SetActive(false);
                    }
                    if (_finalGameOverCanvas != null)
                    {
                        _finalGameOverCanvas.gameObject.SetActive(false);
                    }
                    if (sandboxController != null)
                    {
                        sandboxController.IsFinalGameOverModalOpen = false;
                    }
                }
                return;
            }

            if (_transientHintTimer > 0f)
            {
                _transientHintTimer -= Time.unscaledDeltaTime;
                if (_transientHintTimer <= 0f)
                {
                    _transientHint = null;
                    if (_orbStatusHintText != null)
                    {
                        _orbStatusHintText.text = string.Empty;
                        _orbStatusHintText.gameObject.SetActive(false);
                    }
                }
            }

            BattleState state = sandboxController.CurrentState;
            if (_relicCardOwnerState != state)
            {
                // Sang trận mới: tự tắt modal đóng góp Di vật của trận trước
                _relicCardOwnerState = state;
                CloseRelicStatsCard();
            }
            SyncTrackedRunAndBattleStats();
            SyncGridSelectionToHud(state);

            bool isBattleOver = TurnManager.IsBattleOver(state, out TeamSide? winner);
            bool isPlayingEvents = eventPresenter != null && eventPresenter.IsPlayingEvents;

            if (_lastObservedBattleState != state || !isBattleOver)
            {
                _lastObservedBattleState = state;
                if (_finalEndModalState != 0)
                {
                    _finalEndModalState = 0;
                    if (_finalGameOverModalRoot != null)
                    {
                        _finalGameOverModalRoot.SetActive(false);
                    }
                    if (_finalGameOverCanvas != null)
                    {
                        _finalGameOverCanvas.gameObject.SetActive(false);
                    }
                    sandboxController.IsFinalGameOverModalOpen = false;
                }
            }

            UpdateTopLeftStatus(state);
            UpdateRelicTray(state);
            UpdateInspectedRelicStatsCard(state);
            UpdateTopCenterBannerAndBoss(state, isBattleOver, winner, isPlayingEvents);
            UpdateTopRightControls(isBattleOver, isPlayingEvents);
            UpdateBottomLeftAllyCards(state, isPlayingEvents);
            UnitState focusedAlly = ResolveFocusedAlly(state);
            UpdateBottomRightSkillOrbs(state, focusedAlly, isBattleOver, isPlayingEvents);
            UpdateEnemyInspector(state, isBattleOver);
            UpdateEndBattleOverlay(isBattleOver, winner, isPlayingEvents);
        }

        private void OnDestroy()
        {
            UnbindButton(_speedButton);
            UnbindButton(_pauseButton);
            UnbindButton(_stepButton);
            UnbindButton(_skipButton);
            UnbindButton(_settingsButton);
            UnbindButton(_policyButton);
            UnbindButton(_runTurnButton);
            UnbindButton(_enemyInspCloseButton);
            UnbindButton(_victoryClaimButton);
            UnbindButton(_endlessButton);
            UnbindButton(_defeatReturnButton);
            UnbindButton(_finalPlayAgainButton);
            UnbindButton(_finalSkillTreeButton);
            UnbindButton(_finalMainMenuButton);

            for (int i = 0; i < _allyCards.Length; i++)
            {
                if (_allyCards[i] != null)
                {
                    UnbindButton(_allyCards[i].SelectButton);
                }
            }

            for (int i = 0; i < _skillOrbs.Length; i++)
            {
                if (_skillOrbs[i] != null)
                {
                    UnbindButton(_skillOrbs[i].ModePillButton);
                    UnbindButton(_skillOrbs[i].OrbButton);
                }
            }

            if (eventPresenter != null && _subscribedToEventPresenter)
            {
                eventPresenter.OnCombatEventPresented -= HandleCombatEventPresented;
                _subscribedToEventPresenter = false;
            }

            if (_hudCanvas != null)
            {
                Destroy(_hudCanvas.gameObject);
                _hudCanvas = null;
            }
            if (_finalGameOverCanvas != null)
            {
                Destroy(_finalGameOverCanvas.gameObject);
                _finalGameOverCanvas = null;
            }
        }

        private void EnsureReferences()
        {
            if (sandboxController == null)
            {
                sandboxController = FindFirstObjectByType<BattleSandboxController>();
            }
            if (gridView == null)
            {
                gridView = FindFirstObjectByType<BattlefieldGridView>();
            }
            if (eventPresenter == null)
            {
                eventPresenter = FindFirstObjectByType<CombatEventPresenter>();
            }
            if (eventPresenter != null && !_subscribedToEventPresenter)
            {
                eventPresenter.OnCombatEventPresented += HandleCombatEventPresented;
                _subscribedToEventPresenter = true;
            }
            if (mainMenuAndSettingsView == null)
            {
                mainMenuAndSettingsView = FindFirstObjectByType<MainMenuAndSettingsView>();
            }
            if (modalsView == null)
            {
                modalsView = FindFirstObjectByType<BattleModalsView>();
            }
        }

        private void SyncTrackedRunAndBattleStats()
        {
            if (sandboxController == null) return;

            RunState currentRun = sandboxController.CurrentRun;
            if (!ReferenceEquals(_lastStatsTrackedRun, currentRun))
            {
                _lastStatsTrackedRun = currentRun;
                _runHeroStats.Clear();
                _battleHeroStats.Clear();
                _lastStatsTrackedBattle = sandboxController.CurrentState;
            }

            BattleState currentBattle = sandboxController.CurrentState;
            if (currentBattle != null && !ReferenceEquals(_lastStatsTrackedBattle, currentBattle))
            {
                _lastStatsTrackedBattle = currentBattle;
                _battleHeroStats.Clear();
            }
        }

        public void GetHeroRewardModalStats(string unitId, out int dmgDealt, out int dmgTaken, out int healingDone, out bool isBattleScope)
        {
            SyncTrackedRunAndBattleStats();
            dmgDealt = 0;
            dmgTaken = 0;
            healingDone = 0;
            isBattleScope = _battleHeroStats.Count > 0;
            if (string.IsNullOrEmpty(unitId)) return;

            Dictionary<string, HeroRunCombatStat> source = isBattleScope ? _battleHeroStats : _runHeroStats;
            if (source.TryGetValue(unitId, out HeroRunCombatStat stat) && stat != null)
            {
                dmgDealt = stat.DamageDealt;
                dmgTaken = stat.DamageTaken;
                healingDone = stat.HealingDone;
            }
        }

        private void HandleCombatEventPresented(CombatEvent evt)
        {
            if (evt == null) return;
            SyncTrackedRunAndBattleStats();

            if (evt.EventType == CombatEventType.DamageDealt && evt.Value > 0)
            {
                if (!string.IsNullOrEmpty(evt.SourceUnitId))
                {
                    GetOrCreateHeroStat(_runHeroStats, evt.SourceUnitId).DamageDealt += evt.Value;
                    GetOrCreateHeroStat(_battleHeroStats, evt.SourceUnitId).DamageDealt += evt.Value;
                }
                if (!string.IsNullOrEmpty(evt.TargetUnitId))
                {
                    GetOrCreateHeroStat(_runHeroStats, evt.TargetUnitId).DamageTaken += evt.Value;
                    GetOrCreateHeroStat(_battleHeroStats, evt.TargetUnitId).DamageTaken += evt.Value;
                }
            }
            else if ((evt.EventType == CombatEventType.HealApplied || evt.EventType == CombatEventType.ShieldApplied) &&
                     evt.Value > 0 &&
                     !string.IsNullOrEmpty(evt.SourceUnitId))
            {
                GetOrCreateHeroStat(_runHeroStats, evt.SourceUnitId).HealingDone += evt.Value;
                GetOrCreateHeroStat(_battleHeroStats, evt.SourceUnitId).HealingDone += evt.Value;
            }
        }

        private static HeroRunCombatStat GetOrCreateHeroStat(Dictionary<string, HeroRunCombatStat> dict, string unitId)
        {
            if (!dict.TryGetValue(unitId, out HeroRunCombatStat stat))
            {
                stat = new HeroRunCombatStat();
                dict[unitId] = stat;
            }
            return stat;
        }

        private void SyncGridSelectionToHud(BattleState state)
        {
            if (gridView == null) return;

            string gridSelected = gridView.SelectedUnitId;
            if (gridSelected == _lastSeenGridSelectedId) return;

            _lastSeenGridSelectedId = gridSelected;
            HideBattleTooltip();
            if (string.IsNullOrEmpty(gridSelected))
            {
                _inspectedEnemyId = null;
                return;
            }

            for (int i = 0; i < state.Units.Count; i++)
            {
                UnitState u = state.Units[i];
                if (u != null && u.InstanceId == gridSelected)
                {
                    if (u.Team == TeamSide.Player && u.IsAlive)
                    {
                        _focusedAllyId = gridSelected;
                        _inspectedEnemyId = null;
                    }
                    else if (u.Team == TeamSide.Enemy)
                    {
                        _inspectedEnemyId = gridSelected;
                    }
                    break;
                }
            }
        }

        private void BuildHudCanvas()
        {
            _hudCanvas = UguiThemeFactory.CreateOverlayCanvas("BattleHudCanvas", 10);
            RectTransform root = _hudCanvas.GetComponent<RectTransform>();

            BuildTopLeftStatus(root);
            BuildTopCenterBanner(root);
            BuildTopRightControls(root);
            BuildBottomLeftAllyCards(root);
            BuildBottomRightSkillOrbs(root);
            BuildEnemyInspectorPanel(root);
            BuildBattleTooltip(root);
            BuildEndBattleOverlay(root);
        }

        private void BuildTopLeftStatus(RectTransform root)
        {
            UnityEngine.UI.Image badgeBg = UguiThemeFactory.CreateThemedPanel(
                "TopLeftStatusBadge",
                root,
                UguiThemeFactory.GetHeaderBarSprite(),
                Color.white);
            badgeBg.raycastTarget = true;

            RectTransform rt = badgeBg.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(610f, 98f);
            rt.anchoredPosition = new Vector2(18f, -12f);

            _statusLine1Text = UguiThemeFactory.CreateTmpText(
                "StatusLine1",
                rt,
                string.Empty,
                18f,
                UguiThemeFactory.TextPrimary,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            _statusLine1Text.enableAutoSizing = true;
            _statusLine1Text.fontSizeMin = 12f;
            _statusLine1Text.fontSizeMax = 18f;
            _statusLine1Text.overflowMode = TextOverflowModes.Truncate;
            RectTransform line1Rt = _statusLine1Text.rectTransform;
            line1Rt.anchorMin = new Vector2(0f, 0.5f);
            line1Rt.anchorMax = new Vector2(1f, 1f);
            line1Rt.offsetMin = new Vector2(76f, 0f);
            line1Rt.offsetMax = new Vector2(-76f, -12f);

            _statusLine2Text = UguiThemeFactory.CreateTmpText(
                "StatusLine2",
                rt,
                string.Empty,
                16f,
                UguiThemeFactory.TextMuted,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            _statusLine2Text.enableAutoSizing = true;
            _statusLine2Text.fontSizeMin = 13.5f;
            _statusLine2Text.fontSizeMax = 16.5f;
            _statusLine2Text.overflowMode = TextOverflowModes.Truncate;
            RectTransform line2Rt = _statusLine2Text.rectTransform;
            line2Rt.anchorMin = new Vector2(0f, 0f);
            line2Rt.anchorMax = new Vector2(1f, 0.5f);
            line2Rt.offsetMin = new Vector2(76f, 12f);
            line2Rt.offsetMax = new Vector2(-76f, 0f);

            // Compact Crown Shard HUD Pill directly under Top-Left Status Badge
            UnityEngine.UI.Image shardPill = UguiThemeFactory.CreatePanel(
                "BattleShardPill",
                root,
                new Color(0.06f, 0.09f, 0.14f, 0.92f),
                true);
            shardPill.raycastTarget = false;
            RectTransform spRt = shardPill.rectTransform;
            spRt.anchorMin = new Vector2(0f, 1f);
            spRt.anchorMax = new Vector2(0f, 1f);
            spRt.pivot = new Vector2(0f, 1f);
            spRt.sizeDelta = new Vector2(142f, 38f);
            spRt.anchoredPosition = new Vector2(18f, -116f);
            UguiThemeFactory.CreateOutlineFrame("Outline", spRt, UguiThemeFactory.AccentGold);

            Sprite hudShardSprite = UiIconCatalog.GetCrownShardIcon();
            UnityEngine.UI.Image hudShardImg = UguiThemeFactory.CreatePanel("ShardIcon", spRt, Color.white, false);
            hudShardImg.sprite = hudShardSprite;
            hudShardImg.preserveAspect = true;
            hudShardImg.raycastTarget = false;
            hudShardImg.gameObject.SetActive(hudShardSprite != null);
            RectTransform hsiRt = hudShardImg.rectTransform;
            hsiRt.anchorMin = new Vector2(0f, 0.5f);
            hsiRt.anchorMax = new Vector2(0f, 0.5f);
            hsiRt.pivot = new Vector2(0f, 0.5f);
            hsiRt.sizeDelta = new Vector2(24f, 24f);
            hsiRt.anchoredPosition = new Vector2(10f, 0f);

            _hudShardText = UguiThemeFactory.CreateTmpText(
                "BattleShardText",
                spRt,
                string.Empty,
                15f,
                UguiThemeFactory.EnergyGold,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            _hudShardText.richText = true;
            _hudShardText.enableAutoSizing = true;
            _hudShardText.fontSizeMin = 13.5f;
            _hudShardText.fontSizeMax = 15.5f;
            RectTransform hstRt = _hudShardText.rectTransform;
            hstRt.anchorMin = Vector2.zero;
            hstRt.anchorMax = Vector2.one;
            hstRt.offsetMin = new Vector2(hudShardSprite != null ? 40f : 10f, 2f);
            hstRt.offsetMax = new Vector2(-10f, -2f);

            // Compact Run Gold HUD Pill next to BattleShardPill
            UnityEngine.UI.Image battleGoldPill = UguiThemeFactory.CreatePanel(
                "BattleGoldPill",
                root,
                new Color(0.06f, 0.09f, 0.14f, 0.92f),
                true);
            battleGoldPill.raycastTarget = false;
            RectTransform bgpRt = battleGoldPill.rectTransform;
            bgpRt.anchorMin = new Vector2(0f, 1f);
            bgpRt.anchorMax = new Vector2(0f, 1f);
            bgpRt.pivot = new Vector2(0f, 1f);
            bgpRt.sizeDelta = new Vector2(142f, 38f);
            bgpRt.anchoredPosition = new Vector2(170f, -116f);
            UguiThemeFactory.CreateOutlineFrame("Outline", bgpRt, UguiThemeFactory.AccentGold);

            Sprite hudGoldSprite = UiIconCatalog.GetGoldCoinIcon();
            UnityEngine.UI.Image hudGoldImg = UguiThemeFactory.CreatePanel("GoldIcon", bgpRt, Color.white, false);
            hudGoldImg.sprite = hudGoldSprite;
            hudGoldImg.preserveAspect = true;
            hudGoldImg.raycastTarget = false;
            hudGoldImg.gameObject.SetActive(hudGoldSprite != null);
            RectTransform hgiRt = hudGoldImg.rectTransform;
            hgiRt.anchorMin = new Vector2(0f, 0.5f);
            hgiRt.anchorMax = new Vector2(0f, 0.5f);
            hgiRt.pivot = new Vector2(0f, 0.5f);
            hgiRt.sizeDelta = new Vector2(22f, 22f);
            hgiRt.anchoredPosition = new Vector2(10f, 0f);

            _hudGoldText = UguiThemeFactory.CreateTmpText(
                "BattleGoldText",
                bgpRt,
                string.Empty,
                15f,
                UguiThemeFactory.EnergyGold,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            _hudGoldText.richText = true;
            _hudGoldText.enableAutoSizing = true;
            _hudGoldText.fontSizeMin = 13f;
            _hudGoldText.fontSizeMax = 15.5f;
            RectTransform hgtRt = _hudGoldText.rectTransform;
            hgtRt.anchorMin = Vector2.zero;
            hgtRt.anchorMax = Vector2.one;
            hgtRt.offsetMin = new Vector2(hudGoldSprite != null ? 36f : 10f, 2f);
            hgtRt.offsetMax = new Vector2(-10f, -2f);

            // Interactive Relic Tray directly beneath BattleShardPill (hỗ trợ tối đa 18 Relic theo lưới 9x2)
            RectTransform relicRowRt = UguiThemeFactory.CreateRect("RelicTrayRow", root);
            _relicTrayRoot = relicRowRt.gameObject;
            relicRowRt.anchorMin = new Vector2(0f, 1f);
            relicRowRt.anchorMax = new Vector2(0f, 1f);
            relicRowRt.pivot = new Vector2(0f, 1f);
            relicRowRt.sizeDelta = new Vector2(450f, 94f);
            relicRowRt.anchoredPosition = new Vector2(18f, -158f);

            UnityEngine.UI.GridLayoutGroup rLayout = relicRowRt.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            rLayout.cellSize = new Vector2(44f, 44f);
            rLayout.spacing = new Vector2(5f, 5f);
            rLayout.startCorner = UnityEngine.UI.GridLayoutGroup.Corner.UpperLeft;
            rLayout.startAxis = UnityEngine.UI.GridLayoutGroup.Axis.Horizontal;
            rLayout.childAlignment = TextAnchor.UpperLeft;
            rLayout.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
            rLayout.constraintCount = 9;

            for (int i = 0; i < MaxRelicTraySlots; i++)
            {
                int capturedIdx = i;
                RelicTraySlot rSlot = new RelicTraySlot();
                UnityEngine.UI.Image sock = UguiThemeFactory.CreatePanel($"RelicSock_{i}", relicRowRt, Color.white, true);
                sock.raycastTarget = true;
                sock.rectTransform.sizeDelta = new Vector2(44f, 44f);
                rSlot.Root = sock.gameObject;
                rSlot.SocketBg = sock;
                rSlot.Outline = UguiThemeFactory.CreateOutlineFrame("Outline", sock.rectTransform, UguiThemeFactory.AccentGold);
                rSlot.Outline.gameObject.SetActive(false);

                rSlot.IconImage = UguiThemeFactory.CreatePanel("Icon", sock.rectTransform, Color.white, false);
                rSlot.IconImage.preserveAspect = true;
                rSlot.IconImage.raycastTarget = false;
                StretchFull(rSlot.IconImage.rectTransform, 6f, 6f);

                UnityEngine.UI.Button btn = sock.gameObject.AddComponent<UnityEngine.UI.Button>();
                btn.targetGraphic = sock;
                btn.onClick.AddListener(() => OnClickRelicTraySlot(capturedIdx));
                rSlot.Button = btn;

                UiHoverTrigger trig = sock.gameObject.AddComponent<UiHoverTrigger>();
                trig.OnEnter = () => ShowRelicTooltip(capturedIdx);
                trig.OnExit = HideBattleTooltip;

                rSlot.Root.SetActive(false);
                _relicTraySlots[i] = rSlot;
            }
            _relicTrayRoot.SetActive(false);

            BuildRelicStatsInspectorCard(root);
        }

        private void BuildRelicStatsInspectorCard(RectTransform root)
        {
            UnityEngine.UI.Image card = UguiThemeFactory.CreatePanel("RelicCombatStatsCard", root, UguiThemeFactory.PanelBg, true);
            card.raycastTarget = true;
            _relicStatsCardRoot = card.gameObject;
            RectTransform rt = card.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            // Cùng chiều rộng (510), cỡ chữ, màu chữ, màu nền với tooltip hover Di vật; chỉ cao hơn để chứa phần đóng góp.
            rt.sizeDelta = new Vector2(510f, 330f);
            rt.anchoredPosition = new Vector2(18f, -258f);
            _relicStatsOutline = UguiThemeFactory.CreateOutlineFrame("Outline", rt, UguiThemeFactory.AccentGold);

            _relicStatsAccentBar = UguiThemeFactory.CreatePanel("AccentBar", rt, UguiThemeFactory.AccentGold, false);
            _relicStatsAccentBar.raycastTarget = false;
            RectTransform abRt = _relicStatsAccentBar.rectTransform;
            abRt.anchorMin = new Vector2(0f, 0f);
            abRt.anchorMax = new Vector2(0f, 1f);
            abRt.pivot = new Vector2(0f, 0.5f);
            abRt.offsetMin = Vector2.zero;
            abRt.offsetMax = new Vector2(5f, 0f);

            _relicStatsSocketImg = UguiThemeFactory.CreatePanel("Socket", rt, Color.white, false);
            _relicStatsSocketImg.preserveAspect = true;
            _relicStatsSocketImg.raycastTarget = false;
            RectTransform sRt = _relicStatsSocketImg.rectTransform;
            sRt.anchorMin = new Vector2(0f, 1f);
            sRt.anchorMax = new Vector2(0f, 1f);
            sRt.pivot = new Vector2(0f, 1f);
            sRt.sizeDelta = new Vector2(50f, 50f);
            sRt.anchoredPosition = new Vector2(18f, -14f);

            _relicStatsIconImg = UguiThemeFactory.CreatePanel("Icon", sRt, Color.white, false);
            _relicStatsIconImg.preserveAspect = true;
            _relicStatsIconImg.raycastTarget = false;
            StretchFull(_relicStatsIconImg.rectTransform, 4f, 4f);

            _relicStatsTitleText = UguiThemeFactory.CreateTmpText("Title", rt, string.Empty, 21f, UguiThemeFactory.AccentGold, TextAnchor.MiddleLeft, FontStyle.Bold);
            _relicStatsTitleText.richText = true;
            _relicStatsTitleText.enableAutoSizing = true;
            _relicStatsTitleText.fontSizeMin = 17f;
            _relicStatsTitleText.fontSizeMax = 21.5f;
            RectTransform tRt = _relicStatsTitleText.rectTransform;
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f);
            tRt.offsetMin = new Vector2(78f, -42f);
            tRt.offsetMax = new Vector2(-50f, -12f);

            _relicStatsTierText = UguiThemeFactory.CreateTmpText("Tier", rt, string.Empty, 16f, UguiThemeFactory.EnergyGold, TextAnchor.MiddleLeft, FontStyle.Bold);
            _relicStatsTierText.richText = true;
            _relicStatsTierText.enableAutoSizing = true;
            _relicStatsTierText.fontSizeMin = 14.5f;
            _relicStatsTierText.fontSizeMax = 16.5f;
            RectTransform trRt = _relicStatsTierText.rectTransform;
            trRt.anchorMin = new Vector2(0f, 1f);
            trRt.anchorMax = new Vector2(1f, 1f);
            trRt.pivot = new Vector2(0.5f, 1f);
            trRt.offsetMin = new Vector2(78f, -66f);
            trRt.offsetMax = new Vector2(-50f, -42f);

            UnityEngine.UI.Button closeBtn = UguiThemeFactory.CreateTmpButton("CloseBtn", rt, "X", UguiThemeFactory.ButtonDangerTerracotta, 15f);
            RectTransform cRt = closeBtn.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(1f, 1f);
            cRt.sizeDelta = new Vector2(32f, 32f);
            cRt.anchoredPosition = new Vector2(-10f, -10f);
            closeBtn.onClick.AddListener(() =>
            {
                PlayClickSfx();
                _inspectedRelicType = RelicType.None;
                if (_relicStatsCardRoot != null) _relicStatsCardRoot.SetActive(false);
            });

            Color tipBodyCol = new Color(0.95f, 0.97f, 1.00f, 1f);

            UnityEngine.UI.Image div = UguiThemeFactory.CreatePanel("Div", rt, new Color(0.45f, 0.58f, 0.78f, 0.35f), false);
            div.raycastTarget = false;
            RectTransform dvRt = div.rectTransform;
            dvRt.anchorMin = new Vector2(0f, 1f);
            dvRt.anchorMax = new Vector2(1f, 1f);
            dvRt.pivot = new Vector2(0.5f, 1f);
            dvRt.offsetMin = new Vector2(18f, -74f);
            dvRt.offsetMax = new Vector2(-18f, -72.5f);

            _relicStatsDescText = UguiThemeFactory.CreateTmpText("Desc", rt, string.Empty, 18.5f, tipBodyCol, TextAnchor.UpperLeft, FontStyle.Normal);
            _relicStatsDescText.richText = true;
            _relicStatsDescText.lineSpacing = 4f;
            _relicStatsDescText.enableAutoSizing = true;
            _relicStatsDescText.fontSizeMin = 15.5f;
            _relicStatsDescText.fontSizeMax = 19f;
            RectTransform dRt = _relicStatsDescText.rectTransform;
            dRt.anchorMin = new Vector2(0f, 1f);
            dRt.anchorMax = new Vector2(1f, 1f);
            dRt.pivot = new Vector2(0.5f, 1f);
            dRt.offsetMin = new Vector2(20f, -170f);
            dRt.offsetMax = new Vector2(-18f, -82f);

            UnityEngine.UI.Image div2 = UguiThemeFactory.CreatePanel("Div2", rt, new Color(0.45f, 0.58f, 0.78f, 0.35f), false);
            div2.raycastTarget = false;
            RectTransform dv2Rt = div2.rectTransform;
            dv2Rt.anchorMin = new Vector2(0f, 1f);
            dv2Rt.anchorMax = new Vector2(1f, 1f);
            dv2Rt.pivot = new Vector2(0.5f, 1f);
            dv2Rt.offsetMin = new Vector2(18f, -176f);
            dv2Rt.offsetMax = new Vector2(-18f, -174.5f);

            _relicStatsBodyText = UguiThemeFactory.CreateTmpText("StatsBody", rt, string.Empty, 18.5f, tipBodyCol, TextAnchor.UpperLeft, FontStyle.Normal);
            _relicStatsBodyText.richText = true;
            _relicStatsBodyText.lineSpacing = 4f;
            _relicStatsBodyText.enableAutoSizing = true;
            _relicStatsBodyText.fontSizeMin = 15.5f;
            _relicStatsBodyText.fontSizeMax = 19f;
            RectTransform bRt = _relicStatsBodyText.rectTransform;
            bRt.anchorMin = new Vector2(0f, 0f);
            bRt.anchorMax = new Vector2(1f, 1f);
            bRt.offsetMin = new Vector2(20f, 14f);
            bRt.offsetMax = new Vector2(-18f, -184f);

            _relicStatsCardRoot.SetActive(false);
        }

        private void BuildTopCenterBanner(RectTransform root)
        {
            UnityEngine.UI.Image bannerBg = UguiThemeFactory.CreateThemedPanel(
                "TopCenterTurnBanner",
                root,
                UguiThemeFactory.GetHeaderBarSprite(),
                Color.white);
            bannerBg.raycastTarget = true;

            RectTransform bannerRt = bannerBg.rectTransform;
            bannerRt.anchorMin = new Vector2(0.5f, 1f);
            bannerRt.anchorMax = new Vector2(0.5f, 1f);
            bannerRt.pivot = new Vector2(0.5f, 1f);
            bannerRt.sizeDelta = new Vector2(560f, 62f);
            bannerRt.anchoredPosition = new Vector2(0f, -10f);

            _turnBannerOutline = UguiThemeFactory.CreateOutlineFrame("Outline", bannerRt, new Color(1f, 1f, 1f, 0f));
            _turnBannerOutline.gameObject.SetActive(false);

            _turnBannerText = UguiThemeFactory.CreateTmpText(
                "TurnBannerText",
                bannerRt,
                string.Empty,
                24f,
                UguiThemeFactory.TextPrimary,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            _turnBannerText.enableAutoSizing = true;
            _turnBannerText.fontSizeMin = 15f;
            _turnBannerText.fontSizeMax = 24f;
            _turnBannerText.overflowMode = TextOverflowModes.Truncate;
            StretchFull(_turnBannerText.rectTransform, 64f, 6f);

            // Boss HP Bar right below banner
            UnityEngine.UI.Image bossBg = UguiThemeFactory.CreateThemedPanel(
                "BossHpBar",
                root,
                UguiThemeFactory.GetFooterBarSprite(),
                Color.white);
            bossBg.raycastTarget = true;
            _bossBarRoot = bossBg.gameObject;

            RectTransform bossRt = bossBg.rectTransform;
            bossRt.anchorMin = new Vector2(0.5f, 1f);
            bossRt.anchorMax = new Vector2(0.5f, 1f);
            bossRt.pivot = new Vector2(0.5f, 1f);
            bossRt.sizeDelta = new Vector2(520f, 48f);
            bossRt.anchoredPosition = new Vector2(0f, -76f);

            UnityEngine.UI.Image bossPortFrame = UguiThemeFactory.CreatePanel(
                "BossPortraitFrame",
                bossRt,
                new Color(0.10f, 0.08f, 0.12f, 1f),
                true);
            bossPortFrame.raycastTarget = false;
            RectTransform bossPortRt = bossPortFrame.rectTransform;
            bossPortRt.anchorMin = new Vector2(0f, 0.5f);
            bossPortRt.anchorMax = new Vector2(0f, 0.5f);
            bossPortRt.pivot = new Vector2(0f, 0.5f);
            bossPortRt.sizeDelta = new Vector2(36f, 36f);
            bossPortRt.anchoredPosition = new Vector2(8f, 0f);
            UguiThemeFactory.CreateOutlineFrame("Outline", bossPortRt, UguiThemeFactory.AccentGold);

            UnityEngine.UI.Image bossPortImg = UguiThemeFactory.CreatePanel("BossPortrait", bossPortRt, Color.white, false);
            bossPortImg.raycastTarget = false;
            bossPortImg.preserveAspect = true;
            StretchFull(bossPortImg.rectTransform, 1f, 1f);
            _bossPortraitIcon = bossPortImg;
            _bossPortraitIcon.gameObject.SetActive(false);

            RectTransform trackRt = UguiThemeFactory.CreateRect("HpTrack", bossRt);
            trackRt.anchorMin = Vector2.zero;
            trackRt.anchorMax = Vector2.one;
            trackRt.offsetMin = new Vector2(50f, 8f);
            trackRt.offsetMax = new Vector2(-10f, -8f);

            UnityEngine.UI.Image fillImg = UguiThemeFactory.CreatePanel("HpFill", trackRt, UguiThemeFactory.EnemyCrimson, false);
            fillImg.raycastTarget = false;
            _bossHpFillRect = fillImg.rectTransform;
            _bossHpFillRect.anchorMin = Vector2.zero;
            _bossHpFillRect.anchorMax = Vector2.one;
            _bossHpFillRect.offsetMin = Vector2.zero;
            _bossHpFillRect.offsetMax = Vector2.zero;

            // Phase threshold tick lines at 65% & 35%
            CreateThresholdMarker(trackRt, "Threshold35", 0.35f);
            CreateThresholdMarker(trackRt, "Threshold65", 0.65f);

            _bossHpText = UguiThemeFactory.CreateTmpText(
                "BossHpLabel",
                trackRt,
                string.Empty,
                16f,
                UguiThemeFactory.TextPrimary,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            _bossHpText.enableAutoSizing = true;
            _bossHpText.fontSizeMin = 12f;
            _bossHpText.fontSizeMax = 16f;
            _bossHpText.overflowMode = TextOverflowModes.Truncate;
            StretchFull(_bossHpText.rectTransform, 8f, 2f);

            _bossBarRoot.SetActive(false);

            // Turn Order Strip (Larger crisp portrait chips below banner / boss bar)
            UnityEngine.UI.Image turnBg = UguiThemeFactory.CreateThemedPanel(
                "TurnOrderStrip",
                root,
                UguiThemeFactory.GetFooterBarSprite(),
                Color.white);
            turnBg.raycastTarget = false;
            _turnOrderRoot = turnBg.gameObject;
            _turnOrderRect = turnBg.rectTransform;
            _turnOrderRect.anchorMin = new Vector2(0.5f, 1f);
            _turnOrderRect.anchorMax = new Vector2(0.5f, 1f);
            _turnOrderRect.pivot = new Vector2(0.5f, 1f);
            _turnOrderRect.sizeDelta = new Vector2(560f, 70f);
            _turnOrderRect.anchoredPosition = new Vector2(0f, -76f);

            RectTransform slotsRow = UguiThemeFactory.CreateRect("TurnOrderRow", _turnOrderRect);
            StretchFull(slotsRow, 14f, 5f);
            UnityEngine.UI.HorizontalLayoutGroup rowLayout = slotsRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            rowLayout.spacing = 6f;
            rowLayout.childAlignment = TextAnchor.MiddleCenter;
            rowLayout.childControlWidth = false;
            rowLayout.childControlHeight = false;
            rowLayout.childForceExpandWidth = false;
            rowLayout.childForceExpandHeight = false;

            for (int i = 0; i < MaxTurnOrderSlots; i++)
            {
                TurnOrderSlot tSlot = new TurnOrderSlot();
                UnityEngine.UI.Image chipBg = UguiThemeFactory.CreatePanel(
                    $"TurnChip_{i}",
                    slotsRow,
                    UguiThemeFactory.PanelBgSoft,
                    false);
                chipBg.raycastTarget = false;
                RectTransform chipRt = chipBg.rectTransform;
                chipRt.sizeDelta = new Vector2(52f, 56f);

                tSlot.Root = chipBg.gameObject;
                tSlot.Background = chipBg;
                tSlot.Outline = UguiThemeFactory.CreateOutlineFrame("Outline", chipRt, UguiThemeFactory.AllyCyan);

                UnityEngine.UI.Image portImg = UguiThemeFactory.CreatePanel("Portrait", chipRt, Color.white, false);
                portImg.raycastTarget = false;
                portImg.preserveAspect = true;
                RectTransform pRt = portImg.rectTransform;
                pRt.anchorMin = new Vector2(0.5f, 1f);
                pRt.anchorMax = new Vector2(0.5f, 1f);
                pRt.pivot = new Vector2(0.5f, 1f);
                pRt.sizeDelta = new Vector2(38f, 38f);
                pRt.anchoredPosition = new Vector2(0f, -2f);
                tSlot.PortraitIcon = portImg;

                tSlot.FallbackText = UguiThemeFactory.CreateTmpText(
                    "Fallback",
                    pRt,
                    string.Empty,
                    11f,
                    UguiThemeFactory.TextPrimary,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                StretchFull(tSlot.FallbackText.rectTransform, 1f, 1f);

                tSlot.OrderTagText = UguiThemeFactory.CreateTmpText(
                    "OrderTag",
                    chipRt,
                    string.Empty,
                    11.5f,
                    UguiThemeFactory.TextPrimary,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                RectTransform tagRt = tSlot.OrderTagText.rectTransform;
                tagRt.anchorMin = new Vector2(0f, 0f);
                tagRt.anchorMax = new Vector2(1f, 0f);
                tagRt.pivot = new Vector2(0.5f, 0f);
                tagRt.offsetMin = new Vector2(1f, 1f);
                tagRt.offsetMax = new Vector2(-1f, 15f);

                tSlot.Root.SetActive(false);
                _turnOrderSlots[i] = tSlot;
            }

            _turnOrderRoot.SetActive(false);
        }

        private void BuildTopRightControls(RectTransform root)
        {
            RectTransform rowRt = UguiThemeFactory.CreateRect("TopRightControls", root);
            rowRt.anchorMin = new Vector2(1f, 1f);
            rowRt.anchorMax = new Vector2(1f, 1f);
            rowRt.pivot = new Vector2(1f, 1f);
            rowRt.sizeDelta = new Vector2(396f, 52f);
            rowRt.anchoredPosition = new Vector2(-18f, -14f);

            UnityEngine.UI.HorizontalLayoutGroup layout = rowRt.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            layout.spacing = 8f;
            layout.childAlignment = TextAnchor.MiddleRight;
            layout.childControlWidth = false;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;

            _speedButton = CreateControlButton("SpeedButton", rowRt, "1x", 92f, 17);
            _speedButtonText = _speedButton.GetComponentInChildren<TextMeshProUGUI>();
            AttachIconToTopButton(_speedButton, UiIconCatalog.GetHudButtonIcon("Speed"), 24f, false);
            _speedButton.onClick.AddListener(OnClickCycleSpeed);
            UiHoverTrigger speedTrig = _speedButton.gameObject.AddComponent<UiHoverTrigger>();
            speedTrig.OnEnter = () => ShowTopRightTooltip("Tốc Độ Diễn Hoạt", "Nhấp để chuyển đổi tốc độ trận đấu giữa 1x, 2x và 4x.");
            speedTrig.OnExit = HideBattleTooltip;

            _stepButton = CreateControlButton("StepButton", rowRt, "Bước", 110f, 16);
            _stepButtonText = _stepButton.GetComponentInChildren<TextMeshProUGUI>();
            AttachIconToTopButton(_stepButton, UiIconCatalog.GetHudButtonIcon("Step"), 24f, false);
            _stepButton.onClick.AddListener(OnClickStepEvent);
            UiHoverTrigger stepTrig = _stepButton.gameObject.AddComponent<UiHoverTrigger>();
            stepTrig.OnEnter = () => ShowTopRightTooltip("Chạy Từng Bước", "Khi đang tạm dừng, nhấp để xem từng đòn đánh & hiệu ứng kế tiếp.");
            stepTrig.OnExit = HideBattleTooltip;

            _skipButton = CreateControlButton("SkipButton", rowRt, "Skip", 106f, 16);
            _skipButtonText = _skipButton.GetComponentInChildren<TextMeshProUGUI>();
            AttachIconToTopButton(_skipButton, UiIconCatalog.GetHudButtonIcon("Skip"), 24f, false);
            _skipButton.onClick.AddListener(OnClickSkipBattle);
            _skipButton.interactable = false;
            UiHoverTrigger skipTrig = _skipButton.gameObject.AddComponent<UiHoverTrigger>();
            skipTrig.OnEnter = () => ShowTopRightTooltip("Bỏ Qua Trận Đấu", "Tự động giải quyết phần còn lại của trận đấu (mở khóa sau khi kết thúc Lượt 5).");
            skipTrig.OnExit = HideBattleTooltip;

            _settingsButton = CreateControlButton("SettingsButton", rowRt, string.Empty, 56f, 16);
            SetButtonColor(_settingsButton, new Color(0.42f, 0.56f, 0.74f, 1f));
            AttachIconToTopButton(_settingsButton, UiIconCatalog.GetHudButtonIcon("Settings"), 32f, true);
            _settingsButton.onClick.AddListener(OnClickOpenSettings);
            UiHoverTrigger setTrig = _settingsButton.gameObject.AddComponent<UiHoverTrigger>();
            setTrig.OnEnter = () => ShowTopRightTooltip("Cài Đặt Hệ Thống", "Mở cài đặt âm thanh, tốc độ mặc định & hiển thị [ESC].");
            setTrig.OnExit = HideBattleTooltip;
        }

        private void BuildBottomLeftAllyCards(RectTransform root)
        {
            RectTransform containerRt = UguiThemeFactory.CreateRect("BottomLeftAllyCards", root);
            containerRt.anchorMin = new Vector2(0f, 0f);
            containerRt.anchorMax = new Vector2(0f, 0f);
            containerRt.pivot = new Vector2(0f, 0f);
            containerRt.sizeDelta = new Vector2(MaxAllyCards * 116f + (MaxAllyCards - 1) * 10f, 164f);
            containerRt.anchoredPosition = new Vector2(16f, 10f);
            containerRt.localScale = new Vector3(1.14f, 1.14f, 1f); // Đã thu gọn 5% từ 1.20x xuống 1.14x

            for (int i = 0; i < MaxAllyCards; i++)
            {
                int capturedIndex = i;
                AllyCardSlot slot = new AllyCardSlot();

                UnityEngine.UI.Button btn = UguiThemeFactory.CreateThemedButton(
                    $"AllyCard_{i}",
                    containerRt,
                    string.Empty,
                    UguiThemeFactory.GetCharacterCardSprite(),
                    Color.white,
                    14f);
                RectTransform cardRt = btn.GetComponent<RectTransform>();
                cardRt.anchorMin = new Vector2(0f, 0f);
                cardRt.anchorMax = new Vector2(0f, 0f);
                cardRt.pivot = new Vector2(0f, 0f);
                cardRt.sizeDelta = new Vector2(116f, 164f);
                cardRt.anchoredPosition = new Vector2(i * 126f, 0f);

                slot.Root = btn.gameObject;
                slot.SelectButton = btn;
                slot.Background = btn.GetComponent<UnityEngine.UI.Image>();
                slot.BorderOutline = UguiThemeFactory.CreateOutlineFrame(
                    "BorderOutline",
                    cardRt,
                    new Color(1f, 1f, 1f, 0f));
                RectTransform outRt = slot.BorderOutline.rectTransform;
                outRt.offsetMin = new Vector2(5f, 5f);
                outRt.offsetMax = new Vector2(-5f, -5f);

                slot.NameText = UguiThemeFactory.CreateTmpText(
                    "UnitName",
                    cardRt,
                    string.Empty,
                    15f,
                    UguiThemeFactory.TextPrimary,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                slot.NameText.enableAutoSizing = true;
                slot.NameText.fontSizeMin = 11f;
                slot.NameText.fontSizeMax = 15f;
                slot.NameText.overflowMode = TextOverflowModes.Truncate;
                RectTransform nameRt = slot.NameText.rectTransform;
                nameRt.anchorMin = new Vector2(0f, 1f);
                nameRt.anchorMax = new Vector2(1f, 1f);
                nameRt.pivot = new Vector2(0.5f, 1f);
                nameRt.offsetMin = new Vector2(8f, -29f);
                nameRt.offsetMax = new Vector2(-8f, -7f);

                slot.PortraitBg = UguiThemeFactory.CreatePanel("PortraitBox", cardRt, UguiThemeFactory.CardBorderBronze, true);
                slot.PortraitBg.raycastTarget = false;
                RectTransform portRt = slot.PortraitBg.rectTransform;
                portRt.anchorMin = new Vector2(0.5f, 1f);
                portRt.anchorMax = new Vector2(0.5f, 1f);
                portRt.pivot = new Vector2(0.5f, 1f);
                portRt.sizeDelta = new Vector2(74f, 68f);
                portRt.anchoredPosition = new Vector2(0f, -31f);

                UnityEngine.UI.Image portIcon = UguiThemeFactory.CreatePanel("PortraitIcon", portRt, Color.white, false);
                portIcon.raycastTarget = false;
                portIcon.preserveAspect = true;
                StretchFull(portIcon.rectTransform, 2f, 2f);
                slot.PortraitIcon = portIcon;
                slot.PortraitIcon.gameObject.SetActive(false);

                slot.RoleCodeText = UguiThemeFactory.CreateTmpText(
                    "RoleCode",
                    portRt,
                    "GRD",
                    18f,
                    UguiThemeFactory.TextPrimary,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                StretchFull(slot.RoleCodeText.rectTransform, 2f, 2f);

                UnityEngine.UI.Image badgeBg = UguiThemeFactory.CreatePanel(
                    "StatusBadgeBar",
                    portRt,
                    new Color(0.06f, 0.05f, 0.04f, 0.56f),
                    true);
                badgeBg.raycastTarget = false;
                RectTransform badgeRt = badgeBg.rectTransform;
                badgeRt.anchorMin = new Vector2(0.5f, 1f);
                badgeRt.anchorMax = new Vector2(0.5f, 1f);
                badgeRt.pivot = new Vector2(0.5f, 1f);
                badgeRt.sizeDelta = new Vector2(24f, 22f);
                badgeRt.anchoredPosition = new Vector2(0f, 2f);
                slot.StatusBadgeRoot = badgeBg.gameObject;

                UnityEngine.UI.HorizontalLayoutGroup stLayout = badgeBg.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
                stLayout.spacing = 2f;
                stLayout.padding = new RectOffset(3, 3, 2, 2);
                stLayout.childAlignment = TextAnchor.MiddleCenter;
                stLayout.childControlWidth = false;
                stLayout.childControlHeight = false;
                stLayout.childForceExpandWidth = false;
                stLayout.childForceExpandHeight = false;

                UnityEngine.UI.ContentSizeFitter stFitter = badgeBg.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
                stFitter.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
                stFitter.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

                for (int si = 0; si < MaxAllyStatusIcons; si++)
                {
                    UnityEngine.UI.Image stIcon = UguiThemeFactory.CreatePanel($"StIcon_{si}", badgeRt, Color.white, false);
                    stIcon.preserveAspect = true;
                    stIcon.raycastTarget = false;
                    stIcon.rectTransform.sizeDelta = new Vector2(18f, 18f);
                    stIcon.gameObject.SetActive(false);
                    slot.StatusIcons[si] = stIcon;
                }
                slot.StatusBadgeRoot.SetActive(false);

                // HP Track + Fill + Shield Overlay
                UnityEngine.UI.Image hpTrack = UguiThemeFactory.CreatePanel(
                    "HpTrack",
                    cardRt,
                    new Color(0.06f, 0.08f, 0.12f, 1f),
                    false);
                hpTrack.raycastTarget = false;
                RectTransform hpTrackRt = hpTrack.rectTransform;
                hpTrackRt.anchorMin = new Vector2(0f, 0f);
                hpTrackRt.anchorMax = new Vector2(1f, 0f);
                hpTrackRt.pivot = new Vector2(0.5f, 0f);
                hpTrackRt.offsetMin = new Vector2(10f, 48f);
                hpTrackRt.offsetMax = new Vector2(-10f, 59f);

                UnityEngine.UI.Image hpFill = UguiThemeFactory.CreatePanel("HpFill", hpTrackRt, UguiThemeFactory.HpGreen, false);
                hpFill.raycastTarget = false;
                slot.HpFillRect = hpFill.rectTransform;
                slot.HpFillRect.anchorMin = Vector2.zero;
                slot.HpFillRect.anchorMax = Vector2.one;
                slot.HpFillRect.offsetMin = Vector2.zero;
                slot.HpFillRect.offsetMax = Vector2.zero;

                UnityEngine.UI.Image shieldFill = UguiThemeFactory.CreatePanel("ShieldFill", hpTrackRt, new Color(0.97f, 0.99f, 1.0f, 0.96f), false);
                shieldFill.raycastTarget = false;
                slot.ShieldFillRect = shieldFill.rectTransform;
                slot.ShieldFillRect.anchorMin = new Vector2(0f, 0f);
                slot.ShieldFillRect.anchorMax = new Vector2(0f, 1f);
                slot.ShieldFillRect.offsetMin = Vector2.zero;
                slot.ShieldFillRect.offsetMax = Vector2.zero;

                // Energy Track + Fill + Numeric Label
                UnityEngine.UI.Image energyTrack = UguiThemeFactory.CreatePanel(
                    "EnergyTrack",
                    cardRt,
                    new Color(0.06f, 0.08f, 0.12f, 1f),
                    false);
                energyTrack.raycastTarget = false;
                RectTransform energyTrackRt = energyTrack.rectTransform;
                energyTrackRt.anchorMin = new Vector2(0f, 0f);
                energyTrackRt.anchorMax = new Vector2(1f, 0f);
                energyTrackRt.pivot = new Vector2(0.5f, 0f);
                energyTrackRt.offsetMin = new Vector2(10f, 30f);
                energyTrackRt.offsetMax = new Vector2(-10f, 44f);

                UnityEngine.UI.Image energyFill = UguiThemeFactory.CreatePanel("EnergyFill", energyTrackRt, UguiThemeFactory.EnergyGold, false);
                energyFill.raycastTarget = false;
                slot.EnergyFillRect = energyFill.rectTransform;
                slot.EnergyFillRect.anchorMin = Vector2.zero;
                slot.EnergyFillRect.anchorMax = Vector2.one;
                slot.EnergyFillRect.offsetMin = Vector2.zero;
                slot.EnergyFillRect.offsetMax = Vector2.zero;

                slot.EnergyValueText = UguiThemeFactory.CreateTmpText(
                    "EnergyValueText",
                    energyTrackRt,
                    "E:0",
                    12.5f,
                    Color.white,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                slot.EnergyValueText.enableAutoSizing = true;
                slot.EnergyValueText.fontSizeMin = 10.5f;
                slot.EnergyValueText.fontSizeMax = 13f;
                StretchFull(slot.EnergyValueText.rectTransform, 2f, 0f);

                slot.HpValueText = UguiThemeFactory.CreateTmpText(
                    "HpValueText",
                    cardRt,
                    string.Empty,
                    15f,
                    UguiThemeFactory.TextPrimary,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                slot.HpValueText.enableAutoSizing = true;
                slot.HpValueText.fontSizeMin = 12f;
                slot.HpValueText.fontSizeMax = 15.5f;
                slot.HpValueText.overflowMode = TextOverflowModes.Truncate;
                RectTransform hpTxtRt = slot.HpValueText.rectTransform;
                hpTxtRt.anchorMin = new Vector2(0f, 0f);
                hpTxtRt.anchorMax = new Vector2(1f, 0f);
                hpTxtRt.pivot = new Vector2(0.5f, 0f);
                hpTxtRt.offsetMin = new Vector2(8f, 6f);
                hpTxtRt.offsetMax = new Vector2(-8f, 28f);

                btn.onClick.AddListener(() => OnClickAllyCard(capturedIndex));
                slot.Root.SetActive(false);
                _allyCards[i] = slot;
            }
        }

        private void BuildBottomRightSkillOrbs(RectTransform root)
        {
            // Framed Dark-Steel Skill & Command Panel (680 x 192)
            UnityEngine.UI.Image panelImg = UguiThemeFactory.CreateThemedPanel(
                "BottomRightSkillPanel",
                root,
                UguiThemeFactory.GetModalFrameSprite(),
                Color.white);
            panelImg.raycastTarget = true;
            RectTransform clusterRt = panelImg.rectTransform;
            clusterRt.anchorMin = new Vector2(1f, 0f);
            clusterRt.anchorMax = new Vector2(1f, 0f);
            clusterRt.pivot = new Vector2(1f, 0f);
            clusterRt.sizeDelta = new Vector2(680f, 192f);
            clusterRt.anchoredPosition = new Vector2(-14f, 10f);
            clusterRt.localScale = new Vector3(1.10f, 1.10f, 1f); // Phóng to thanh kỹ năng +10%, không che lưới 3x3

            // Focused Hero Info Strip at top of Skill Panel
            UnityEngine.UI.Image headerStrip = UguiThemeFactory.CreatePanel(
                "FocusedHeroHeader",
                clusterRt,
                UguiThemeFactory.CardBgWalnut,
                true);
            RectTransform hdrRt = headerStrip.rectTransform;
            hdrRt.anchorMin = new Vector2(0f, 1f);
            hdrRt.anchorMax = new Vector2(1f, 1f);
            hdrRt.pivot = new Vector2(0.5f, 1f);
            hdrRt.offsetMin = new Vector2(18f, -48f);
            hdrRt.offsetMax = new Vector2(-18f, -12f);
            UguiThemeFactory.CreateOutlineFrame("Outline", hdrRt, UguiThemeFactory.CardBorderBronze);

            _focusedHeroPortraitIcon = UguiThemeFactory.CreatePanel("HeroMiniPort", hdrRt, Color.white, false);
            _focusedHeroPortraitIcon.preserveAspect = true;
            _focusedHeroPortraitIcon.raycastTarget = false;
            RectTransform hPortRt = _focusedHeroPortraitIcon.rectTransform;
            hPortRt.anchorMin = new Vector2(0f, 0.5f);
            hPortRt.anchorMax = new Vector2(0f, 0.5f);
            hPortRt.pivot = new Vector2(0f, 0.5f);
            hPortRt.sizeDelta = new Vector2(28f, 28f);
            hPortRt.anchoredPosition = new Vector2(8f, 0f);

            _focusedAllyLabel = UguiThemeFactory.CreateTmpText(
                "FocusedAllyLabel",
                hdrRt,
                string.Empty,
                15f,
                UguiThemeFactory.TextPrimary,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            _focusedAllyLabel.richText = true;
            _focusedAllyLabel.enableAutoSizing = true;
            _focusedAllyLabel.fontSizeMin = 12f;
            _focusedAllyLabel.fontSizeMax = 15.5f;
            _focusedAllyLabel.overflowMode = TextOverflowModes.Truncate;
            RectTransform focusRt = _focusedAllyLabel.rectTransform;
            focusRt.anchorMin = new Vector2(0f, 0f);
            focusRt.anchorMax = new Vector2(1f, 1f);
            focusRt.offsetMin = new Vector2(42f, 2f);
            focusRt.offsetMax = new Vector2(-134f, -2f);

            _policyButton = UguiThemeFactory.CreateThemedButton(
                "PolicyButton",
                hdrRt,
                "Chiến thuật",
                UguiThemeFactory.GetNeutralButtonSprite(),
                new Color(0.18f, 0.36f, 0.56f, 1f),
                13.5f);
            RectTransform policyRt = _policyButton.GetComponent<RectTransform>();
            policyRt.anchorMin = new Vector2(1f, 0.5f);
            policyRt.anchorMax = new Vector2(1f, 0.5f);
            policyRt.pivot = new Vector2(1f, 0.5f);
            policyRt.sizeDelta = new Vector2(124f, 28f);
            policyRt.anchoredPosition = new Vector2(-6f, 0f);
            AttachIconToTopButton(_policyButton, UiIconCatalog.GetHudButtonIcon("Policy"), 18f, false);
            _policyButton.onClick.AddListener(OnClickOpenPolicy);

            _orbStatusHintText = UguiThemeFactory.CreateTmpText(
                "OrbHintText",
                clusterRt,
                string.Empty,
                14f,
                UguiThemeFactory.AccentGold,
                TextAnchor.MiddleRight,
                FontStyle.Bold);
            RectTransform hintRt = _orbStatusHintText.rectTransform;
            hintRt.anchorMin = new Vector2(0f, 1f);
            hintRt.anchorMax = new Vector2(1f, 1f);
            hintRt.pivot = new Vector2(1f, 0f);
            hintRt.offsetMin = new Vector2(20f, 4f);
            hintRt.offsetMax = new Vector2(-18f, 28f);
            _orbStatusHintText.gameObject.SetActive(false);

            // Up to 4 Framed Skill Cards with Imagen Icon + English Name + Mode Pill + Tooltip
            for (int i = 0; i < MaxSkillOrbs; i++)
            {
                int capturedIndex = i;
                SkillOrbSlot orbSlot = new SkillOrbSlot();

                RectTransform slotRt = UguiThemeFactory.CreateRect($"SkillOrbSlot_{i}", clusterRt);
                slotRt.anchorMin = new Vector2(0f, 0f);
                slotRt.anchorMax = new Vector2(0f, 0f);
                slotRt.pivot = new Vector2(0f, 0f);
                slotRt.sizeDelta = new Vector2(108f, 124f);
                slotRt.anchoredPosition = new Vector2(18f + i * 114f, 14f);
                orbSlot.Root = slotRt.gameObject;

                // Mode Pill above Skill Card (108 x 24)
                UnityEngine.UI.Button pillBtn = UguiThemeFactory.CreateTmpButton(
                    "ModePill",
                    slotRt,
                    "AUTO",
                    new Color(0.24f, 0.34f, 0.46f, 1f),
                    14f);
                RectTransform pillRt = pillBtn.GetComponent<RectTransform>();
                pillRt.anchorMin = new Vector2(0.5f, 1f);
                pillRt.anchorMax = new Vector2(0.5f, 1f);
                pillRt.pivot = new Vector2(0.5f, 1f);
                pillRt.sizeDelta = new Vector2(108f, 24f);
                pillRt.anchoredPosition = Vector2.zero;

                orbSlot.ModePillRoot = pillBtn.gameObject;
                orbSlot.ModePillButton = pillBtn;
                orbSlot.ModePillText = pillBtn.GetComponentInChildren<TextMeshProUGUI>();
                orbSlot.ModePillIcon = AttachIconToTopButton(pillBtn, UiIconCatalog.GetHudButtonIcon("Auto"), 18f, false);
                pillBtn.onClick.AddListener(() => OnClickSkillModePill(capturedIndex));

                UiHoverTrigger pillTrig = pillBtn.gameObject.AddComponent<UiHoverTrigger>();
                pillTrig.OnEnter = () => ShowSkillModeTooltip(capturedIndex);
                pillTrig.OnExit = HideBattleTooltip;

                // Gold Manual Ready Glow behind Skill Card (114 x 102)
                RectTransform readyRingRt = UguiThemeFactory.CreateRect("ManualReadyRing", slotRt);
                readyRingRt.anchorMin = new Vector2(0.5f, 0f);
                readyRingRt.anchorMax = new Vector2(0.5f, 0f);
                readyRingRt.pivot = new Vector2(0.5f, 0f);
                readyRingRt.sizeDelta = new Vector2(114f, 102f);
                readyRingRt.anchoredPosition = new Vector2(0f, -3f);
                UnityEngine.UI.Image readyRingImg = readyRingRt.gameObject.AddComponent<UnityEngine.UI.Image>();
                readyRingImg.sprite = UguiThemeFactory.GetRoundedPanelSprite();
                readyRingImg.color = UguiThemeFactory.AccentGold;
                readyRingImg.raycastTarget = false;
                orbSlot.ManualReadyRing = readyRingRt.gameObject;
                orbSlot.ManualReadyRingImage = readyRingImg;
                orbSlot.ManualReadyRing.SetActive(false);

                // Framed Skill Button (108 x 96)
                UnityEngine.UI.Button orbBtn = UguiThemeFactory.CreateThemedButton(
                    "SkillOrb",
                    slotRt,
                    string.Empty,
                    UguiThemeFactory.GetCharacterCardSprite(),
                    Color.white,
                    14f);
                RectTransform orbRt = orbBtn.GetComponent<RectTransform>();
                orbRt.anchorMin = new Vector2(0.5f, 0f);
                orbRt.anchorMax = new Vector2(0.5f, 0f);
                orbRt.pivot = new Vector2(0.5f, 0f);
                orbRt.sizeDelta = new Vector2(108f, 96f);
                orbRt.anchoredPosition = Vector2.zero;
                orbSlot.OrbButton = orbBtn;

                TextMeshProUGUI defaultLabel = orbBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (defaultLabel != null)
                {
                    defaultLabel.gameObject.SetActive(false);
                }

                // Luminous Circular Glow Ring directly around Skill Icon (62 x 62)
                RectTransform iconGlowRt = UguiThemeFactory.CreateRect("IconGlowRing", orbRt);
                iconGlowRt.anchorMin = new Vector2(0.5f, 1f);
                iconGlowRt.anchorMax = new Vector2(0.5f, 1f);
                iconGlowRt.pivot = new Vector2(0.5f, 1f);
                iconGlowRt.sizeDelta = new Vector2(62f, 62f);
                iconGlowRt.anchoredPosition = new Vector2(0f, 0f);
                UnityEngine.UI.Image iconGlowImg = iconGlowRt.gameObject.AddComponent<UnityEngine.UI.Image>();
                iconGlowImg.sprite = GetOrCreateSkillGlowRingSprite();
                iconGlowImg.color = UguiThemeFactory.AccentGold;
                iconGlowImg.raycastTarget = false;
                orbSlot.IconGlowRing = iconGlowRt.gameObject;
                orbSlot.IconGlowRingImage = iconGlowImg;
                orbSlot.IconGlowRing.SetActive(false);

                // Centered Skill Icon (50 x 50)
                orbSlot.OrbIconImage = UguiThemeFactory.CreatePanel("SkillIcon", orbRt, Color.white, false);
                orbSlot.OrbIconImage.preserveAspect = true;
                orbSlot.OrbIconImage.raycastTarget = false;
                RectTransform icRt = orbSlot.OrbIconImage.rectTransform;
                icRt.anchorMin = new Vector2(0.5f, 1f);
                icRt.anchorMax = new Vector2(0.5f, 1f);
                icRt.pivot = new Vector2(0.5f, 1f);
                icRt.sizeDelta = new Vector2(50f, 50f);
                icRt.anchoredPosition = new Vector2(0f, -6f);

                // Mini Top-Right Cost / CD Badge
                UnityEngine.UI.Image costPill = UguiThemeFactory.CreatePanel("CostPill", orbRt, new Color(0.05f, 0.08f, 0.13f, 0.92f), true);
                costPill.raycastTarget = false;
                RectTransform cpRt = costPill.rectTransform;
                cpRt.anchorMin = new Vector2(1f, 1f);
                cpRt.anchorMax = new Vector2(1f, 1f);
                cpRt.pivot = new Vector2(1f, 1f);
                cpRt.sizeDelta = new Vector2(46f, 20f);
                cpRt.anchoredPosition = new Vector2(-4f, -4f);

                orbSlot.OrbCostText = UguiThemeFactory.CreateTmpText(
                    "CostText",
                    cpRt,
                    "E:0",
                    13f,
                    UguiThemeFactory.EnergyGold,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                StretchFull(orbSlot.OrbCostText.rectTransform, 1f, 0f);

                // Bottom Skill Name Plate
                orbSlot.OrbCodeText = UguiThemeFactory.CreateTmpText(
                    "SkillNameText",
                    orbRt,
                    string.Empty,
                    13.5f,
                    UguiThemeFactory.TextPrimary,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                orbSlot.OrbCodeText.enableAutoSizing = true;
                orbSlot.OrbCodeText.fontSizeMin = 11f;
                orbSlot.OrbCodeText.fontSizeMax = 13.5f;
                orbSlot.OrbCodeText.overflowMode = TextOverflowModes.Truncate;
                RectTransform codeRt = orbSlot.OrbCodeText.rectTransform;
                codeRt.anchorMin = new Vector2(0f, 0f);
                codeRt.anchorMax = new Vector2(1f, 0f);
                codeRt.pivot = new Vector2(0.5f, 0f);
                codeRt.offsetMin = new Vector2(5f, 5f);
                codeRt.offsetMax = new Vector2(-5f, 36f);

                orbBtn.onClick.AddListener(() => OnClickSkillOrb(capturedIndex));
                UiHoverTrigger orbTrig = orbBtn.gameObject.AddComponent<UiHoverTrigger>();
                orbTrig.OnEnter = () => ShowPreviewTooltipForSkill(capturedIndex);
                orbTrig.OnExit = HideBattleTooltip;

                orbSlot.Root.SetActive(false);
                _skillOrbs[i] = orbSlot;
            }

            // Main Action Button on the far right inside panel (174 x 122): Start / Pause / Resume [SPACE]
            _runTurnButton = UguiThemeFactory.CreateThemedButton(
                "RunTurnButton",
                clusterRt,
                "TẠM DỪNG\n[SPACE]",
                UguiThemeFactory.GetGoldButtonSprite(),
                Color.white,
                18f);
            _runTurnOutline = UguiThemeFactory.CreateOutlineFrame("Outline", _runTurnButton.transform, new Color(1f, 1f, 1f, 0f));
            _runTurnButtonText = _runTurnButton.GetComponentInChildren<TextMeshProUGUI>();
            _runTurnIcon = AttachIconToTopButton(_runTurnButton, UiIconCatalog.GetHudButtonIcon("Play"), 24f, false, 20f);
            if (_runTurnButtonText != null)
            {
                _runTurnButtonText.enableAutoSizing = true;
                _runTurnButtonText.fontSizeMin = 14f;
                _runTurnButtonText.fontSizeMax = 18.5f;
            }
            RectTransform runRt = _runTurnButton.GetComponent<RectTransform>();
            runRt.anchorMin = new Vector2(1f, 0f);
            runRt.anchorMax = new Vector2(1f, 0f);
            runRt.pivot = new Vector2(1f, 0f);
            runRt.sizeDelta = new Vector2(174f, 122f);
            runRt.anchoredPosition = new Vector2(-16f, 14f);
            _runTurnButton.onClick.AddListener(OnClickRunTurn);
        }

        private void BuildEnemyInspectorPanel(RectTransform root)
        {
            UnityEngine.UI.Image panel = UguiThemeFactory.CreatePanel(
                "EnemyInspectorPanel",
                root,
                UguiThemeFactory.PanelBg,
                true);
            panel.raycastTarget = true;
            _enemyInspectorRoot = panel.gameObject;

            RectTransform rt = panel.rectTransform;
            rt.anchorMin = new Vector2(1f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.sizeDelta = new Vector2(510f, 454f);
            rt.anchoredPosition = new Vector2(-16f, 64f);
            UguiThemeFactory.CreateOutlineFrame("Outline", rt, new Color(0.88f, 0.30f, 0.32f, 0.85f));

            UnityEngine.UI.Image topBar = UguiThemeFactory.CreatePanel("AccentTop", rt, new Color(0.88f, 0.28f, 0.30f, 1f), false);
            topBar.raycastTarget = false;
            RectTransform tbRt = topBar.rectTransform;
            tbRt.anchorMin = new Vector2(0f, 1f);
            tbRt.anchorMax = new Vector2(1f, 1f);
            tbRt.pivot = new Vector2(0.5f, 1f);
            tbRt.offsetMin = new Vector2(0f, -4f);
            tbRt.offsetMax = Vector2.zero;

            UnityEngine.UI.Image portFrame = UguiThemeFactory.CreatePanel("PortBox", rt, UguiThemeFactory.PortraitFrameDark, true);
            RectTransform pfRt = portFrame.rectTransform;
            pfRt.anchorMin = new Vector2(0f, 1f);
            pfRt.anchorMax = new Vector2(0f, 1f);
            pfRt.pivot = new Vector2(0f, 1f);
            pfRt.sizeDelta = new Vector2(66f, 66f);
            pfRt.anchoredPosition = new Vector2(18f, -18f);
            UguiThemeFactory.CreateOutlineFrame("Outline", pfRt, UguiThemeFactory.EnemyCrimson);

            _enemyInspPortrait = UguiThemeFactory.CreatePanel("Portrait", pfRt, Color.white, false);
            _enemyInspPortrait.preserveAspect = true;
            _enemyInspPortrait.raycastTarget = false;
            StretchFull(_enemyInspPortrait.rectTransform, 3f, 3f);

            _enemyInspHeaderText = UguiThemeFactory.CreateTmpText("EnemyName", rt, string.Empty, 20f, UguiThemeFactory.TextPrimary, TextAnchor.UpperLeft, FontStyle.Bold);
            _enemyInspHeaderText.richText = true;
            _enemyInspHeaderText.enableAutoSizing = true;
            _enemyInspHeaderText.fontSizeMin = 16.5f;
            _enemyInspHeaderText.fontSizeMax = 20.5f;
            RectTransform ehRt = _enemyInspHeaderText.rectTransform;
            ehRt.anchorMin = new Vector2(0f, 1f);
            ehRt.anchorMax = new Vector2(1f, 1f);
            ehRt.pivot = new Vector2(0.5f, 1f);
            ehRt.offsetMin = new Vector2(96f, -92f);
            ehRt.offsetMax = new Vector2(-58f, -16f);

            _enemyInspCloseButton = UguiThemeFactory.CreateTmpButton("CloseBtn", rt, "×", new Color(0.54f, 0.20f, 0.24f, 1f), 22f);
            RectTransform cbRt = _enemyInspCloseButton.GetComponent<RectTransform>();
            cbRt.anchorMin = new Vector2(1f, 1f);
            cbRt.anchorMax = new Vector2(1f, 1f);
            cbRt.pivot = new Vector2(1f, 1f);
            cbRt.sizeDelta = new Vector2(34f, 34f);
            cbRt.anchoredPosition = new Vector2(-14f, -16f);
            _enemyInspCloseButton.onClick.AddListener(OnClickCloseEnemyInspector);

            UnityEngine.UI.Image statsPill = UguiThemeFactory.CreatePanel("StatsPill", rt, new Color(0.03f, 0.05f, 0.09f, 0.96f), true);
            statsPill.raycastTarget = false;
            RectTransform stpRt = statsPill.rectTransform;
            stpRt.anchorMin = new Vector2(0f, 1f);
            stpRt.anchorMax = new Vector2(1f, 1f);
            stpRt.pivot = new Vector2(0.5f, 1f);
            stpRt.offsetMin = new Vector2(18f, -134f);
            stpRt.offsetMax = new Vector2(-18f, -96f);
            UguiThemeFactory.CreateOutlineFrame("Outline", stpRt, new Color(0.32f, 0.42f, 0.58f, 0.45f));

            _enemyInspStatsText = UguiThemeFactory.CreateTmpText("EnemyStats", stpRt, string.Empty, 16.5f, UguiThemeFactory.EnergyGold, TextAnchor.MiddleLeft, FontStyle.Bold);
            _enemyInspStatsText.richText = true;
            _enemyInspStatsText.enableAutoSizing = true;
            _enemyInspStatsText.fontSizeMin = 14.5f;
            _enemyInspStatsText.fontSizeMax = 17f;
            StretchFull(_enemyInspStatsText.rectTransform, 12f, 2f);

            RectTransform skillsContainer = UguiThemeFactory.CreateRect("EnemySkillsList", rt);
            skillsContainer.anchorMin = Vector2.zero;
            skillsContainer.anchorMax = Vector2.one;
            skillsContainer.offsetMin = new Vector2(18f, 16f);
            skillsContainer.offsetMax = new Vector2(-18f, -144f);

            UnityEngine.UI.VerticalLayoutGroup vl = skillsContainer.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vl.spacing = 8f;
            vl.childControlWidth = true;
            vl.childControlHeight = false;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;

            for (int i = 0; i < MaxEnemySkills; i++)
            {
                EnemySkillRowSlot rowSlot = new EnemySkillRowSlot();
                UnityEngine.UI.Image rowBg = UguiThemeFactory.CreatePanel($"EnemySk_{i}", skillsContainer, new Color(0.07f, 0.11f, 0.17f, 0.95f), true);
                rowBg.rectTransform.sizeDelta = new Vector2(0f, 92f);
                UguiThemeFactory.CreateOutlineFrame("Outline", rowBg.rectTransform, new Color(0.28f, 0.40f, 0.58f, 0.42f));
                rowSlot.Root = rowBg.gameObject;

                UnityEngine.UI.Image icBox = UguiThemeFactory.CreatePanel("IcBox", rowBg.rectTransform, new Color(0.04f, 0.06f, 0.10f, 1f), true);
                RectTransform icbRt = icBox.rectTransform;
                icbRt.anchorMin = new Vector2(0f, 0.5f);
                icbRt.anchorMax = new Vector2(0f, 0.5f);
                icbRt.pivot = new Vector2(0f, 0.5f);
                icbRt.sizeDelta = new Vector2(56f, 56f);
                icbRt.anchoredPosition = new Vector2(10f, 0f);
                UguiThemeFactory.CreateOutlineFrame("Outline", icbRt, new Color(0.42f, 0.52f, 0.68f, 0.45f));

                rowSlot.IconImage = UguiThemeFactory.CreatePanel("Ic", icbRt, Color.white, false);
                rowSlot.IconImage.preserveAspect = true;
                rowSlot.IconImage.raycastTarget = false;
                StretchFull(rowSlot.IconImage.rectTransform, 4f, 4f);

                rowSlot.TitleText = UguiThemeFactory.CreateTmpText("Title", rowBg.rectTransform, string.Empty, 17.5f, UguiThemeFactory.TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);
                rowSlot.TitleText.richText = true;
                rowSlot.TitleText.enableAutoSizing = true;
                rowSlot.TitleText.fontSizeMin = 15f;
                rowSlot.TitleText.fontSizeMax = 18f;
                RectTransform tRt = rowSlot.TitleText.rectTransform;
                tRt.anchorMin = new Vector2(0f, 1f);
                tRt.anchorMax = new Vector2(1f, 1f);
                tRt.pivot = new Vector2(0.5f, 1f);
                tRt.offsetMin = new Vector2(76f, -34f);
                tRt.offsetMax = new Vector2(-10f, -6f);

                rowSlot.DescText = UguiThemeFactory.CreateTmpText("Desc", rowBg.rectTransform, string.Empty, 16f, new Color(0.90f, 0.94f, 1.00f, 1f), TextAnchor.UpperLeft, FontStyle.Normal);
                rowSlot.DescText.richText = true;
                rowSlot.DescText.enableAutoSizing = true;
                rowSlot.DescText.fontSizeMin = 14f;
                rowSlot.DescText.fontSizeMax = 16.5f;
                RectTransform dRt = rowSlot.DescText.rectTransform;
                dRt.anchorMin = Vector2.zero;
                dRt.anchorMax = Vector2.one;
                dRt.offsetMin = new Vector2(76f, 6f);
                dRt.offsetMax = new Vector2(-10f, -34f);

                rowSlot.Root.SetActive(false);
                _enemySkillRows[i] = rowSlot;
            }

            _enemyInspectorRoot.SetActive(false);
        }

        private void BuildBattleTooltip(RectTransform root)
        {
            UnityEngine.UI.Image tip = UguiThemeFactory.CreatePanel(
                "BattleFloatingTooltip",
                root,
                UguiThemeFactory.PanelBg,
                true);
            tip.raycastTarget = false;
            _battleTooltipRoot = tip.gameObject;
            _battleTooltipRect = tip.rectTransform;
            _battleTooltipRect.anchorMin = new Vector2(0f, 0f);
            _battleTooltipRect.anchorMax = new Vector2(0f, 0f);
            _battleTooltipRect.pivot = new Vector2(0f, 0f);
            _battleTooltipRect.sizeDelta = new Vector2(510f, 194f);
            _battleTooltipRect.anchoredPosition = new Vector2(1390f, 212f);

            _battleTooltipOutline = UguiThemeFactory.CreateOutlineFrame("Outline", _battleTooltipRect, UguiThemeFactory.AccentGold);

            _battleTooltipAccentBar = UguiThemeFactory.CreatePanel("AccentBar", _battleTooltipRect, UguiThemeFactory.AccentGold, false);
            _battleTooltipAccentBar.raycastTarget = false;
            RectTransform abRt = _battleTooltipAccentBar.rectTransform;
            abRt.anchorMin = new Vector2(0f, 0f);
            abRt.anchorMax = new Vector2(0f, 1f);
            abRt.pivot = new Vector2(0f, 0.5f);
            abRt.offsetMin = Vector2.zero;
            abRt.offsetMax = new Vector2(5f, 0f);

            UnityEngine.UI.Image iconBox = UguiThemeFactory.CreatePanel("TipIconBox", _battleTooltipRect, UguiThemeFactory.PortraitFrameDark, true);
            iconBox.raycastTarget = false;
            _battleTooltipIconBox = iconBox.gameObject;
            RectTransform ibRt = iconBox.rectTransform;
            ibRt.anchorMin = new Vector2(0f, 1f);
            ibRt.anchorMax = new Vector2(0f, 1f);
            ibRt.pivot = new Vector2(0f, 1f);
            ibRt.sizeDelta = new Vector2(50f, 50f);
            ibRt.anchoredPosition = new Vector2(18f, -14f);
            UguiThemeFactory.CreateOutlineFrame("Outline", ibRt, new Color(0.45f, 0.62f, 0.85f, 0.55f));

            _battleTooltipIcon = UguiThemeFactory.CreatePanel("TipIcon", ibRt, Color.white, false);
            _battleTooltipIcon.preserveAspect = true;
            _battleTooltipIcon.raycastTarget = false;
            StretchFull(_battleTooltipIcon.rectTransform, 4f, 4f);

            _battleTooltipTitleText = UguiThemeFactory.CreateTmpText(
                "TipTitle",
                _battleTooltipRect,
                string.Empty,
                21f,
                UguiThemeFactory.AccentGold,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            _battleTooltipTitleText.richText = true;
            _battleTooltipTitleText.enableAutoSizing = true;
            _battleTooltipTitleText.fontSizeMin = 17f;
            _battleTooltipTitleText.fontSizeMax = 21.5f;
            RectTransform ttRt = _battleTooltipTitleText.rectTransform;
            ttRt.anchorMin = new Vector2(0f, 1f);
            ttRt.anchorMax = new Vector2(1f, 1f);
            ttRt.pivot = new Vector2(0.5f, 1f);
            ttRt.offsetMin = new Vector2(78f, -42f);
            ttRt.offsetMax = new Vector2(-18f, -12f);

            _battleTooltipSubText = UguiThemeFactory.CreateTmpText(
                "TipSub",
                _battleTooltipRect,
                string.Empty,
                16f,
                UguiThemeFactory.EnergyGold,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            _battleTooltipSubText.richText = true;
            _battleTooltipSubText.enableAutoSizing = true;
            _battleTooltipSubText.fontSizeMin = 14.5f;
            _battleTooltipSubText.fontSizeMax = 16.5f;
            RectTransform tsRt = _battleTooltipSubText.rectTransform;
            tsRt.anchorMin = new Vector2(0f, 1f);
            tsRt.anchorMax = new Vector2(1f, 1f);
            tsRt.pivot = new Vector2(0.5f, 1f);
            tsRt.offsetMin = new Vector2(78f, -66f);
            tsRt.offsetMax = new Vector2(-18f, -42f);

            UnityEngine.UI.Image divider = UguiThemeFactory.CreatePanel("TipDivider", _battleTooltipRect, new Color(0.45f, 0.58f, 0.78f, 0.35f), false);
            divider.raycastTarget = false;
            _battleTooltipDividerRect = divider.rectTransform;
            _battleTooltipDividerRect.anchorMin = new Vector2(0f, 1f);
            _battleTooltipDividerRect.anchorMax = new Vector2(1f, 1f);
            _battleTooltipDividerRect.pivot = new Vector2(0.5f, 1f);
            _battleTooltipDividerRect.offsetMin = new Vector2(18f, -74f);
            _battleTooltipDividerRect.offsetMax = new Vector2(-18f, -72.5f);

            _battleTooltipBodyText = UguiThemeFactory.CreateTmpText(
                "TipBody",
                _battleTooltipRect,
                string.Empty,
                18.5f,
                new Color(0.95f, 0.97f, 1.00f, 1f),
                TextAnchor.UpperLeft,
                FontStyle.Normal);
            _battleTooltipBodyText.richText = true;
            _battleTooltipBodyText.lineSpacing = 4f;
            _battleTooltipBodyText.enableAutoSizing = true;
            _battleTooltipBodyText.fontSizeMin = 15.5f;
            _battleTooltipBodyText.fontSizeMax = 19f;
            RectTransform tbRt = _battleTooltipBodyText.rectTransform;
            tbRt.anchorMin = Vector2.zero;
            tbRt.anchorMax = Vector2.one;
            tbRt.offsetMin = new Vector2(20f, 14f);
            tbRt.offsetMax = new Vector2(-18f, -82f);

            _battleTooltipRoot.SetActive(false);
        }

        private void BuildEndBattleOverlay(RectTransform root)
        {
            // Khối 1: Victory Modal Overlay (680 x 204)
            UnityEngine.UI.Image victoryPanel = UguiThemeFactory.CreateThemedPanel(
                "VictoryModalOverlay",
                root,
                UguiThemeFactory.GetModalFrameSprite(),
                Color.white);
            victoryPanel.raycastTarget = true;
            _victoryModalRoot = victoryPanel.gameObject;

            RectTransform vRt = victoryPanel.rectTransform;
            vRt.anchorMin = new Vector2(0.5f, 1f);
            vRt.anchorMax = new Vector2(0.5f, 1f);
            vRt.pivot = new Vector2(0.5f, 1f);
            vRt.sizeDelta = new Vector2(700f, 250f);
            vRt.anchoredPosition = new Vector2(0f, -134f);

            _victoryTitleText = UguiThemeFactory.CreateTmpText(
                "VictoryTitle",
                vRt,
                "CHIẾN THẮNG TRẬN ĐẤU!",
                26f,
                Color.white,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            UguiThemeFactory.ApplyTitleGradient(
                _victoryTitleText,
                new Color(1.00f, 0.94f, 0.65f, 1f),
                new Color(0.92f, 0.54f, 0.04f, 1f));
            RectTransform vTitleRt = _victoryTitleText.rectTransform;
            vTitleRt.anchorMin = new Vector2(0f, 1f);
            vTitleRt.anchorMax = new Vector2(1f, 1f);
            vTitleRt.pivot = new Vector2(0.5f, 1f);
            vTitleRt.offsetMin = new Vector2(28f, -62f);
            vTitleRt.offsetMax = new Vector2(-28f, -20f);

            // Line 1: +XX [CrownShardIcon]   +XX [GoldIcon]
            RectTransform vShardRowRt = UguiThemeFactory.CreateRect("VictoryShardsRow", vRt);
            _victoryShardsRowRoot = vShardRowRt.gameObject;
            vShardRowRt.anchorMin = new Vector2(0.5f, 1f);
            vShardRowRt.anchorMax = new Vector2(0.5f, 1f);
            vShardRowRt.pivot = new Vector2(0.5f, 1f);
            vShardRowRt.sizeDelta = new Vector2(460f, 30f);
            vShardRowRt.anchoredPosition = new Vector2(0f, -66f);

            UnityEngine.UI.HorizontalLayoutGroup vsLayout = vShardRowRt.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            vsLayout.spacing = 6f;
            vsLayout.childAlignment = TextAnchor.MiddleCenter;
            vsLayout.childControlWidth = false;
            vsLayout.childControlHeight = false;
            vsLayout.childForceExpandWidth = false;
            vsLayout.childForceExpandHeight = false;

            _victoryShardsText = UguiThemeFactory.CreateTmpText(
                "VictoryShardsValue",
                vShardRowRt,
                "+0",
                20f,
                UguiThemeFactory.EnergyGold,
                TextAnchor.MiddleRight,
                FontStyle.Bold);
            _victoryShardsText.richText = true;
            _victoryShardsText.rectTransform.sizeDelta = new Vector2(68f, 28f);

            UnityEngine.UI.ContentSizeFitter vsTextFitter = _victoryShardsText.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            vsTextFitter.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            vsTextFitter.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained;

            Sprite vShardSprite = UiIconCatalog.GetCrownShardIcon();
            UnityEngine.UI.Image vShardIcon = UguiThemeFactory.CreatePanel("VictoryShardIcon", vShardRowRt, Color.white, false);
            vShardIcon.sprite = vShardSprite;
            vShardIcon.preserveAspect = true;
            vShardIcon.raycastTarget = false;
            vShardIcon.gameObject.SetActive(vShardSprite != null);
            vShardIcon.rectTransform.sizeDelta = new Vector2(24f, 24f);

            RectTransform vRewardSpacer = UguiThemeFactory.CreateRect("VictoryRewardSpacer", vShardRowRt);
            vRewardSpacer.sizeDelta = new Vector2(20f, 10f);

            _victoryGoldText = UguiThemeFactory.CreateTmpText(
                "VictoryGoldValue",
                vShardRowRt,
                "+0",
                20f,
                UguiThemeFactory.EnergyGold,
                TextAnchor.MiddleRight,
                FontStyle.Bold);
            _victoryGoldText.richText = true;
            _victoryGoldText.rectTransform.sizeDelta = new Vector2(68f, 28f);

            UnityEngine.UI.ContentSizeFitter vgTextFitter = _victoryGoldText.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            vgTextFitter.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            vgTextFitter.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained;

            Sprite vGoldSprite = UiIconCatalog.GetGoldCoinIcon();
            UnityEngine.UI.Image vGoldIcon = UguiThemeFactory.CreatePanel("VictoryGoldIcon", vShardRowRt, Color.white, false);
            vGoldIcon.sprite = vGoldSprite;
            vGoldIcon.preserveAspect = true;
            vGoldIcon.raycastTarget = false;
            vGoldIcon.gameObject.SetActive(vGoldSprite != null);
            vGoldIcon.rectTransform.sizeDelta = new Vector2(24f, 24f);

            // Line 2: Toàn đội hình hồi +XX% HP
            _victoryHealText = UguiThemeFactory.CreateTmpText(
                "VictoryHealSummary",
                vRt,
                string.Empty,
                16.5f,
                UguiThemeFactory.TextPrimary,
                TextAnchor.MiddleCenter,
                FontStyle.Normal);
            _victoryHealText.richText = true;
            _victoryHealText.enableAutoSizing = true;
            _victoryHealText.fontSizeMin = 14f;
            _victoryHealText.fontSizeMax = 17f;
            RectTransform vHealRt = _victoryHealText.rectTransform;
            vHealRt.anchorMin = new Vector2(0f, 1f);
            vHealRt.anchorMax = new Vector2(1f, 1f);
            vHealRt.pivot = new Vector2(0.5f, 1f);
            vHealRt.offsetMin = new Vector2(32f, -130f);
            vHealRt.offsetMax = new Vector2(-32f, -100f);

            RectTransform vBtnRow = UguiThemeFactory.CreateRect("ButtonRow", vRt);
            vBtnRow.anchorMin = new Vector2(0f, 0f);
            vBtnRow.anchorMax = new Vector2(1f, 0f);
            vBtnRow.pivot = new Vector2(0.5f, 0f);
            vBtnRow.offsetMin = new Vector2(34f, 28f);
            vBtnRow.offsetMax = new Vector2(-34f, 104f);

            UnityEngine.UI.HorizontalLayoutGroup vLayout = vBtnRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            vLayout.spacing = 14f;
            vLayout.childAlignment = TextAnchor.MiddleCenter;
            vLayout.childControlWidth = true;
            vLayout.childControlHeight = true;
            vLayout.childForceExpandWidth = true;
            vLayout.childForceExpandHeight = true;

            _victoryClaimButton = UguiThemeFactory.CreateThemedButton(
                "ClaimVictoryButton",
                vBtnRow,
                "CHIẾN THẮNG! NHẬN THƯỞNG ->",
                UguiThemeFactory.GetGoldButtonSprite(),
                Color.white,
                18f);
            _victoryClaimButtonText = _victoryClaimButton.GetComponentInChildren<TextMeshProUGUI>();
            _victoryClaimButton.onClick.AddListener(OnClickClaimVictory);

            _endlessButton = UguiThemeFactory.CreateTmpButton(
                "EnterEndlessButton",
                vBtnRow,
                "VÀO ENDLESS MODE (FLOOR 5+) ->",
                new Color(0.66f, 0.44f, 0.14f, 1f),
                17f);
            _endlessButton.onClick.AddListener(OnClickEnterEndless);
            _victoryModalRoot.SetActive(false);

            // Khối 2: Defeat Modal Overlay (600 x 204) — nút kết thúc trò chơi
            UnityEngine.UI.Image defeatPanel = UguiThemeFactory.CreateThemedPanel(
                "DefeatModalOverlay",
                root,
                UguiThemeFactory.GetModalFrameSprite(),
                Color.white);
            defeatPanel.raycastTarget = true;
            _defeatModalRoot = defeatPanel.gameObject;

            RectTransform dRt = defeatPanel.rectTransform;
            dRt.anchorMin = new Vector2(0.5f, 1f);
            dRt.anchorMax = new Vector2(0.5f, 1f);
            dRt.pivot = new Vector2(0.5f, 1f);
            dRt.sizeDelta = new Vector2(600f, 204f);
            dRt.anchoredPosition = new Vector2(0f, -134f);

            TextMeshProUGUI defeatTitle = UguiThemeFactory.CreateTmpText(
                "DefeatTitle",
                dRt,
                "THẤT BẠI — ĐỘI HÌNH GỤC NGÃ",
                24f,
                UguiThemeFactory.EnemyCrimson,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            RectTransform dTitleRt = defeatTitle.rectTransform;
            dTitleRt.anchorMin = new Vector2(0f, 1f);
            dTitleRt.anchorMax = new Vector2(1f, 1f);
            dTitleRt.pivot = new Vector2(0.5f, 1f);
            dTitleRt.offsetMin = new Vector2(28f, -66f);
            dTitleRt.offsetMax = new Vector2(-28f, -24f);

            RectTransform dBtnRow = UguiThemeFactory.CreateRect("ButtonRow", dRt);
            dBtnRow.anchorMin = new Vector2(0f, 0f);
            dBtnRow.anchorMax = new Vector2(1f, 0f);
            dBtnRow.pivot = new Vector2(0.5f, 0f);
            dBtnRow.offsetMin = new Vector2(38f, 28f);
            dBtnRow.offsetMax = new Vector2(-38f, 104f);

            UnityEngine.UI.HorizontalLayoutGroup dLayout = dBtnRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            dLayout.spacing = 12f;
            dLayout.childAlignment = TextAnchor.MiddleCenter;
            dLayout.childControlWidth = true;
            dLayout.childControlHeight = true;
            dLayout.childForceExpandWidth = true;
            dLayout.childForceExpandHeight = true;

            _defeatReturnButton = UguiThemeFactory.CreateTmpButton(
                "DefeatReturnButton",
                dBtnRow,
                "KẾT THÚC TRÒ CHƠI",
                new Color(0.62f, 0.20f, 0.22f, 1f),
                19f);
            _defeatReturnButton.onClick.AddListener(OnClickReturnOnDefeat);
            _defeatModalRoot.SetActive(false);

            // Khối 3: Final Campaign Victory / Defeat Game Over Summary Modal (trên Canvas riêng để hiển thị được cả từ Map lẫn Battle)
            _finalGameOverCanvas = UguiThemeFactory.CreateOverlayCanvas("FinalGameOverModalCanvas", 45);
            RectTransform finalCanvasRoot = _finalGameOverCanvas.GetComponent<RectTransform>();
            RectTransform finalOverlayRt = UguiThemeFactory.CreateRect("FinalGameOverModalOverlay", finalCanvasRoot);
            StretchFull(finalOverlayRt, 0f, 0f);
            _finalGameOverModalRoot = finalOverlayRt.gameObject;

            UnityEngine.UI.Image dimmer = UguiThemeFactory.CreatePanel(
                "DimmerBackdrop",
                finalOverlayRt,
                new Color(0f, 0f, 0f, 0.78f),
                false);
            dimmer.raycastTarget = true;
            StretchFull(dimmer.rectTransform, 0f, 0f);

            UnityEngine.UI.Image finalCard = UguiThemeFactory.CreateThemedPanel(
                "FinalSummaryCard",
                finalOverlayRt,
                UguiThemeFactory.GetModalFrameSprite(),
                Color.white);
            finalCard.raycastTarget = true;
            RectTransform fRt = finalCard.rectTransform;
            fRt.anchorMin = new Vector2(0.5f, 0.5f);
            fRt.anchorMax = new Vector2(0.5f, 0.5f);
            fRt.pivot = new Vector2(0.5f, 0.5f);
            fRt.sizeDelta = new Vector2(980f, 636f);
            fRt.anchoredPosition = Vector2.zero;
            _finalGameOverCardOutline = UguiThemeFactory.CreateOutlineFrame("Outline", fRt, new Color(1f, 1f, 1f, 0f));

            _finalGameOverTitleText = UguiThemeFactory.CreateTmpText(
                "FinalGameOverTitle",
                fRt,
                "CHIẾN THẮNG TRÒ CHƠI!",
                31f,
                Color.white,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            UguiThemeFactory.ApplyTitleGradient(
                _finalGameOverTitleText,
                new Color(1.00f, 0.94f, 0.65f, 1f),
                new Color(0.92f, 0.54f, 0.04f, 1f));
            RectTransform fTitleRt = _finalGameOverTitleText.rectTransform;
            fTitleRt.anchorMin = new Vector2(0f, 1f);
            fTitleRt.anchorMax = new Vector2(1f, 1f);
            fTitleRt.pivot = new Vector2(0.5f, 1f);
            fTitleRt.offsetMin = new Vector2(34f, -72f);
            fTitleRt.offsetMax = new Vector2(-34f, -24f);

            // Warband Combat Stats + MVP Crown Cards Row
            RectTransform fPortRow = UguiThemeFactory.CreateRect("FinalWarbandPortraits", fRt);
            fPortRow.anchorMin = new Vector2(0.5f, 1f);
            fPortRow.anchorMax = new Vector2(0.5f, 1f);
            fPortRow.pivot = new Vector2(0.5f, 1f);
            fPortRow.sizeDelta = new Vector2(900f, 198f);
            fPortRow.anchoredPosition = new Vector2(0f, -82f);
            UnityEngine.UI.HorizontalLayoutGroup fPortLayout = fPortRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            fPortLayout.spacing = 14f;
            fPortLayout.childAlignment = TextAnchor.MiddleCenter;
            fPortLayout.childControlWidth = false;
            fPortLayout.childControlHeight = false;
            fPortLayout.childForceExpandWidth = false;
            fPortLayout.childForceExpandHeight = false;

            Sprite dmgStatIcon = UiIconCatalog.GetSummaryStatIcon("Stat_Damage");
            Sprite takenStatIcon = UiIconCatalog.GetSummaryStatIcon("Stat_Taken");
            Sprite healStatIcon = UiIconCatalog.GetSummaryStatIcon("Stat_Heal");
            Sprite mvpCrownIcon = UiIconCatalog.GetSummaryStatIcon("Icon_MvpCrown");

            for (int i = 0; i < MaxAllyCards; i++)
            {
                FinalResultHeroSlot hSlot = new FinalResultHeroSlot();
                UnityEngine.UI.Image cardBg = UguiThemeFactory.CreatePanel($"ResultHero_{i}", fPortRow, new Color(0.07f, 0.11f, 0.18f, 0.96f), true);
                cardBg.raycastTarget = false;
                RectTransform slotRt = cardBg.rectTransform;
                slotRt.sizeDelta = new Vector2(168f, 196f);
                hSlot.Root = slotRt.gameObject;
                hSlot.CardBg = cardBg;
                hSlot.Outline = UguiThemeFactory.CreateOutlineFrame("Outline", slotRt, UguiThemeFactory.AllyCyan);

                UnityEngine.UI.Image frameBg = UguiThemeFactory.CreatePanel("Frame", slotRt, UguiThemeFactory.PanelBgSoft, true);
                frameBg.raycastTarget = false;
                RectTransform frameRt = frameBg.rectTransform;
                frameRt.anchorMin = new Vector2(0.5f, 1f);
                frameRt.anchorMax = new Vector2(0.5f, 1f);
                frameRt.pivot = new Vector2(0.5f, 1f);
                frameRt.sizeDelta = new Vector2(66f, 66f);
                frameRt.anchoredPosition = new Vector2(0f, -10f);
                UguiThemeFactory.CreateOutlineFrame("PortraitRim", frameRt, new Color(0.50f, 0.65f, 0.82f, 0.55f));

                UnityEngine.UI.Image portImg = UguiThemeFactory.CreatePanel("Portrait", frameRt, Color.white, false);
                portImg.raycastTarget = false;
                portImg.preserveAspect = true;
                StretchFull(portImg.rectTransform, 3f, 3f);
                hSlot.PortraitIcon = portImg;

                // MVP Crown + Label Badge at top-right corner of hero stat card
                UnityEngine.UI.Image mvpBg = UguiThemeFactory.CreatePanel("MvpBadge", slotRt, new Color(0.28f, 0.20f, 0.04f, 0.96f), true);
                mvpBg.raycastTarget = false;
                RectTransform mvpRt = mvpBg.rectTransform;
                mvpRt.anchorMin = new Vector2(1f, 1f);
                mvpRt.anchorMax = new Vector2(1f, 1f);
                mvpRt.pivot = new Vector2(1f, 1f);
                mvpRt.sizeDelta = new Vector2(68f, 24f);
                mvpRt.anchoredPosition = new Vector2(-6f, -6f);
                UguiThemeFactory.CreateOutlineFrame("Outline", mvpRt, UguiThemeFactory.AccentGold);
                if (mvpCrownIcon != null)
                {
                    UnityEngine.UI.Image crownImg = UguiThemeFactory.CreatePanel("CrownIcon", mvpRt, Color.white, false);
                    crownImg.sprite = mvpCrownIcon;
                    crownImg.preserveAspect = true;
                    crownImg.raycastTarget = false;
                    RectTransform crRt = crownImg.rectTransform;
                    crRt.anchorMin = new Vector2(0f, 0.5f);
                    crRt.anchorMax = new Vector2(0f, 0.5f);
                    crRt.pivot = new Vector2(0f, 0.5f);
                    crRt.sizeDelta = new Vector2(20f, 20f);
                    crRt.anchoredPosition = new Vector2(4f, 0f);
                }
                TextMeshProUGUI mvpTxt = UguiThemeFactory.CreateTmpText("MvpText", mvpRt, "MVP", 11.5f, UguiThemeFactory.EnergyGold, TextAnchor.MiddleRight, FontStyle.Bold);
                RectTransform mtRt = mvpTxt.rectTransform;
                mtRt.anchorMin = Vector2.zero;
                mtRt.anchorMax = Vector2.one;
                mtRt.offsetMin = new Vector2(24f, 0f);
                mtRt.offsetMax = new Vector2(-6f, 0f);
                hSlot.MvpBadgeRoot = mvpBg.gameObject;
                hSlot.MvpBadgeRoot.SetActive(false);

                UnityEngine.UI.Image koBg = UguiThemeFactory.CreatePanel("KoBadge", frameRt, new Color(0.55f, 0.12f, 0.14f, 0.92f), false);
                koBg.raycastTarget = false;
                RectTransform koRt = koBg.rectTransform;
                koRt.anchorMin = new Vector2(0f, 0f);
                koRt.anchorMax = new Vector2(1f, 0f);
                koRt.pivot = new Vector2(0.5f, 0f);
                koRt.offsetMin = new Vector2(2f, 2f);
                koRt.offsetMax = new Vector2(-2f, 18f);
                TextMeshProUGUI koTxt = UguiThemeFactory.CreateTmpText("KoText", koRt, "KO", 11f, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                StretchFull(koTxt.rectTransform, 1f, 0f);
                hSlot.KoBadgeRoot = koBg.gameObject;
                hSlot.KoBadgeRoot.SetActive(false);

                hSlot.NameText = UguiThemeFactory.CreateTmpText(
                    "HeroName",
                    slotRt,
                    string.Empty,
                    15f,
                    UguiThemeFactory.TextPrimary,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                hSlot.NameText.enableAutoSizing = true;
                hSlot.NameText.fontSizeMin = 12f;
                hSlot.NameText.fontSizeMax = 15.5f;
                hSlot.NameText.overflowMode = TextOverflowModes.Truncate;
                RectTransform hNameRt = hSlot.NameText.rectTransform;
                hNameRt.anchorMin = new Vector2(0f, 1f);
                hNameRt.anchorMax = new Vector2(1f, 1f);
                hNameRt.pivot = new Vector2(0.5f, 1f);
                hNameRt.offsetMin = new Vector2(6f, -104f);
                hNameRt.offsetMax = new Vector2(-6f, -80f);

                hSlot.DmgValueText = CreateSummaryStatRow(slotRt, "DmgRow", -108f, dmgStatIcon, "Sát thương:", new Color(1.00f, 0.56f, 0.44f, 1f));
                hSlot.TakenValueText = CreateSummaryStatRow(slotRt, "TakenRow", -136f, takenStatIcon, "Chịu đòn:", UguiThemeFactory.AllyCyan);
                hSlot.HealValueText = CreateSummaryStatRow(slotRt, "HealRow", -164f, healStatIcon, "Hồi/Giáp:", UguiThemeFactory.HpGreen);

                hSlot.Root.SetActive(false);
                _finalHeroSlots[i] = hSlot;
            }

            _finalGameOverDescText = UguiThemeFactory.CreateTmpText(
                "FinalGameOverDesc",
                fRt,
                string.Empty,
                17.5f,
                UguiThemeFactory.TextPrimary,
                TextAnchor.MiddleCenter,
                FontStyle.Normal);
            _finalGameOverDescText.richText = true;
            _finalGameOverDescText.enableAutoSizing = true;
            _finalGameOverDescText.fontSizeMin = 14f;
            _finalGameOverDescText.fontSizeMax = 17.5f;
            RectTransform fDescRt = _finalGameOverDescText.rectTransform;
            fDescRt.anchorMin = new Vector2(0f, 0f);
            fDescRt.anchorMax = new Vector2(1f, 1f);
            fDescRt.offsetMin = new Vector2(44f, 226f);
            fDescRt.offsetMax = new Vector2(-44f, -290f);

            // Collected Relics Mini-Row above Crown Shards strip
            RectTransform relRowRt = UguiThemeFactory.CreateRect("FinalRelicsRow", fRt);
            _finalRelicRowRoot = relRowRt.gameObject;
            relRowRt.anchorMin = new Vector2(0f, 0f);
            relRowRt.anchorMax = new Vector2(1f, 0f);
            relRowRt.pivot = new Vector2(0.5f, 0f);
            relRowRt.offsetMin = new Vector2(48f, 174f);
            relRowRt.offsetMax = new Vector2(-48f, 218f);

            UnityEngine.UI.HorizontalLayoutGroup relLayout = relRowRt.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            relLayout.spacing = 8f;
            relLayout.childAlignment = TextAnchor.MiddleCenter;
            relLayout.childControlWidth = false;
            relLayout.childControlHeight = false;
            relLayout.childForceExpandWidth = false;
            relLayout.childForceExpandHeight = false;

            TextMeshProUGUI relLbl = UguiThemeFactory.CreateTmpText("RelicsLbl", relRowRt, "Di vật Run:", 14f, UguiThemeFactory.TextMuted, TextAnchor.MiddleLeft, FontStyle.Bold);
            relLbl.rectTransform.sizeDelta = new Vector2(96f, 32f);
            for (int r = 0; r < MaxRelicTraySlots; r++)
            {
                UnityEngine.UI.Image rBg = UguiThemeFactory.CreatePanel($"FinalRelic_{r}", relRowRt, new Color(0.06f, 0.09f, 0.15f, 0.95f), true);
                rBg.rectTransform.sizeDelta = new Vector2(36f, 36f);
                UguiThemeFactory.CreateOutlineFrame("Outline", rBg.rectTransform, UguiThemeFactory.AccentGold);
                UnityEngine.UI.Image rIc = UguiThemeFactory.CreatePanel("Icon", rBg.rectTransform, Color.white, false);
                rIc.preserveAspect = true;
                rIc.raycastTarget = false;
                StretchFull(rIc.rectTransform, 4f, 4f);
                rBg.gameObject.SetActive(false);
                _finalRelicIcons[r] = rIc;
            }
            _finalRelicRowRoot.SetActive(false);

            // Highlighted Crown Shard Reward Strip above Button Row
            UnityEngine.UI.Image finalShardBox = UguiThemeFactory.CreatePanel(
                "FinalShardRewardStrip",
                fRt,
                new Color(0.06f, 0.09f, 0.15f, 0.96f),
                true);
            RectTransform fsbRt = finalShardBox.rectTransform;
            fsbRt.anchorMin = new Vector2(0f, 0f);
            fsbRt.anchorMax = new Vector2(1f, 0f);
            fsbRt.pivot = new Vector2(0.5f, 0f);
            fsbRt.offsetMin = new Vector2(48f, 114f);
            fsbRt.offsetMax = new Vector2(-48f, 164f);
            UguiThemeFactory.CreateOutlineFrame("Outline", fsbRt, UguiThemeFactory.AccentGold);

            Sprite finalShardSprite = UiIconCatalog.GetCrownShardIcon();
            UnityEngine.UI.Image finalShardImg = UguiThemeFactory.CreatePanel("ShardIcon", fsbRt, Color.white, false);
            finalShardImg.sprite = finalShardSprite;
            finalShardImg.preserveAspect = true;
            finalShardImg.raycastTarget = false;
            finalShardImg.gameObject.SetActive(finalShardSprite != null);
            RectTransform fsiRt = finalShardImg.rectTransform;
            fsiRt.anchorMin = new Vector2(0f, 0.5f);
            fsiRt.anchorMax = new Vector2(0f, 0.5f);
            fsiRt.pivot = new Vector2(0f, 0.5f);
            fsiRt.sizeDelta = new Vector2(32f, 32f);
            fsiRt.anchoredPosition = new Vector2(16f, 0f);

            _finalShardStripText = UguiThemeFactory.CreateTmpText(
                "FinalShardStripText",
                fsbRt,
                string.Empty,
                16.5f,
                UguiThemeFactory.EnergyGold,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            _finalShardStripText.richText = true;
            _finalShardStripText.enableAutoSizing = true;
            _finalShardStripText.fontSizeMin = 12f;
            _finalShardStripText.fontSizeMax = 16.5f;
            RectTransform fstRt = _finalShardStripText.rectTransform;
            fstRt.anchorMin = Vector2.zero;
            fstRt.anchorMax = Vector2.one;
            fstRt.offsetMin = new Vector2(finalShardSprite != null ? 56f : 12f, 2f);
            fstRt.offsetMax = new Vector2(-12f, -2f);

            RectTransform fBtnRow = UguiThemeFactory.CreateRect("ButtonRow", fRt);
            fBtnRow.anchorMin = new Vector2(0f, 0f);
            fBtnRow.anchorMax = new Vector2(1f, 0f);
            fBtnRow.pivot = new Vector2(0.5f, 0f);
            fBtnRow.offsetMin = new Vector2(48f, 36f);
            fBtnRow.offsetMax = new Vector2(-48f, 110f);

            UnityEngine.UI.HorizontalLayoutGroup fLayout = fBtnRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            fLayout.spacing = 18f;
            fLayout.childAlignment = TextAnchor.MiddleCenter;
            fLayout.childControlWidth = true;
            fLayout.childControlHeight = true;
            fLayout.childForceExpandWidth = true;
            fLayout.childForceExpandHeight = true;

            _finalPlayAgainButton = UguiThemeFactory.CreateThemedButton(
                "FinalPlayAgainButton",
                fBtnRow,
                "CHƠI LẠI",
                UguiThemeFactory.GetGoldButtonSprite(),
                Color.white,
                19f);
            _finalPlayAgainButton.onClick.AddListener(OnClickFinalPlayAgain);

            _finalSkillTreeButton = UguiThemeFactory.CreateThemedButton(
                "FinalSkillTreeButton",
                fBtnRow,
                "CÂY KỸ NĂNG",
                UguiThemeFactory.GetNeutralButtonSprite(),
                new Color(0.16f, 0.48f, 0.68f, 1f),
                18f);
            _finalSkillTreeButton.onClick.AddListener(OnClickFinalOpenSkillTree);

            _finalMainMenuButton = UguiThemeFactory.CreateTmpButton(
                "FinalMainMenuButton",
                fBtnRow,
                "VỀ TRẠI CHIẾN ĐOÀN",
                new Color(0.24f, 0.36f, 0.52f, 1f),
                18f);
            _finalMainMenuButton.onClick.AddListener(OnClickFinalReturnMainMenu);
            _finalGameOverModalRoot.SetActive(false);
        }

        private void UpdateTopLeftStatus(BattleState state)
        {
            RunState run = sandboxController.CurrentRun;
            int floor = run != null ? (run.CurrentFloor + 1) : (state.FloorIndex + 1);
            int relicCount = state.ActiveRelics != null ? state.ActiveRelics.Count : 0;

            bool isBossBattle = false;
            if (state.Units != null)
            {
                for (int i = 0; i < state.Units.Count; i++)
                {
                    var u = state.Units[i];
                    if (u != null && u.Team == TeamSide.Enemy && u.BossPhase > 0)
                    {
                        isBossBattle = true;
                        break;
                    }
                }
            }

            bool line1Dirty = !_statusLine1Initialized ||
                              _cachedIsBossBattle != isBossBattle ||
                              _cachedFloor != floor ||
                              _cachedBiome != state.ActiveBiome;

            if (line1Dirty && _statusLine1Text != null)
            {
                _statusLine1Initialized = true;
                _cachedIsBossBattle = isBossBattle;
                _cachedFloor = floor;
                _cachedBiome = state.ActiveBiome;

                string modeLabel = isBossBattle ? "BOSS" : "CHIẾN ĐẤU";
                _statusLine1Text.text = $"{modeLabel}  |  Tầng {floor}  •  {FormatBiomeLabel(state.ActiveBiome)}";
            }

            bool line2Dirty = _cachedModifier != state.ActiveModifier ||
                              _cachedRelicCount != relicCount ||
                              _cachedPlayerStrat != state.PlayerSquadStrategy ||
                              _cachedEnemyStrat != state.EnemySquadStrategy;

            if (line2Dirty && _statusLine2Text != null)
            {
                _cachedModifier = state.ActiveModifier;
                _cachedRelicCount = relicCount;
                _cachedPlayerStrat = state.PlayerSquadStrategy;
                _cachedEnemyStrat = state.EnemySquadStrategy;

                string modPrefix = state.ActiveModifier != WorldModifierType.None
                    ? $"Hiệu ứng: {FormatWorldModifierLabel(state.ActiveModifier)}  |  "
                    : string.Empty;
                _statusLine2Text.text =
                    $"{modPrefix}Di vật: {relicCount}  |  Chiến thuật: {FormatSquadStrategyLabel(state.PlayerSquadStrategy)} / {FormatSquadStrategyLabel(state.EnemySquadStrategy)}";
            }

            int runShards = run != null ? run.ShardsEarnedThisRun : 0;
            bool shardsBanked = run != null && run.ShardsBankedForRun;
            int bankedShards = (sandboxController.MetaState != null) ? sandboxController.MetaState.CrownShards : 0;
            if (_hudShardText != null &&
                (_cachedHudRunShards != runShards || _cachedHudBankedShards != bankedShards || _cachedHudShardsBanked != shardsBanked))
            {
                _cachedHudRunShards = runShards;
                _cachedHudBankedShards = bankedShards;
                _cachedHudShardsBanked = shardsBanked;
                int currentShards = bankedShards + (!shardsBanked ? runShards : 0);
                _hudShardText.text = $"<color=#FFD144>{currentShards}</color> Shards";
            }

            int runGold = run != null ? run.Gold : 0;
            if (_hudGoldText != null && _cachedHudGold != runGold)
            {
                _cachedHudGold = runGold;
                _hudGoldText.text = $"<color=#FFD144>{runGold}</color> Vàng";
            }
        }

        private void UpdateTopCenterBannerAndBoss(BattleState state, bool isBattleOver, TeamSide? winner, bool isPlayingEvents)
        {
            bool showFinalOutcome = isBattleOver && !isPlayingEvents;
            bool isPaused = eventPresenter != null && eventPresenter.IsPaused;
            bool isInitialPrep = !isBattleOver && !isPlayingEvents && isPaused &&
                                 state.CurrentTurn == 1 && state.CurrentPhase == TurnPhase.Planning;
            int displayTurn = (!isBattleOver && isPlayingEvents && state.CurrentTurn > 1)
                ? state.CurrentTurn - 1
                : state.CurrentTurn;

            bool bannerDirty = !_bannerInitialized ||
                               _cachedBannerTurn != displayTurn ||
                               _cachedBannerShowOutcome != showFinalOutcome ||
                               _cachedBannerPaused != isPaused ||
                               _cachedBannerInitialPrep != isInitialPrep ||
                               _cachedWinner != winner;

            if (bannerDirty && _turnBannerText != null)
            {
                _bannerInitialized = true;
                _cachedBannerTurn = displayTurn;
                _cachedBannerShowOutcome = showFinalOutcome;
                _cachedBannerPaused = isPaused;
                _cachedBannerInitialPrep = isInitialPrep;
                _cachedWinner = winner;

                if (showFinalOutcome)
                {
                    if (winner == TeamSide.Player)
                    {
                        _turnBannerText.text = "CHIẾN THẮNG!";
                        _turnBannerText.color = new Color(1.00f, 0.86f, 0.32f, 1f);
                        if (_turnBannerOutline != null) _turnBannerOutline.color = UguiThemeFactory.AccentGold;
                    }
                    else
                    {
                        _turnBannerText.text = "THẤT BẠI";
                        _turnBannerText.color = new Color(1.00f, 0.44f, 0.42f, 1f);
                        if (_turnBannerOutline != null) _turnBannerOutline.color = UguiThemeFactory.EnemyCrimson;
                    }
                }
                else
                {
                    _turnBannerText.text = isInitialPrep
                        ? "TURN 1 — XẾP ĐỘI HÌNH"
                        : (isPaused
                            ? $"TURN {displayTurn} — TẠM DỪNG"
                            : $"TURN {displayTurn} — ĐANG GIAO TRANH");
                    _turnBannerText.color = isInitialPrep ? UguiThemeFactory.AllyCyan : UguiThemeFactory.TextPrimary;
                    if (_turnBannerOutline != null)
                    {
                        _turnBannerOutline.color = isInitialPrep ? UguiThemeFactory.AllyCyan : UguiThemeFactory.AccentGold;
                    }
                }
            }

            // Boss Bar lookup
            UnitState boss = null;
            for (int i = 0; i < state.Units.Count; i++)
            {
                UnitState u = state.Units[i];
                if (u != null && u.Team == TeamSide.Enemy && u.BossPhase > 0)
                {
                    boss = u;
                    break;
                }
            }

            bool bossVisible = boss != null;
            if (_cachedBossVisible != bossVisible && _bossBarRoot != null)
            {
                _cachedBossVisible = bossVisible;
                _bossBarRoot.SetActive(bossVisible);
            }

            if (boss != null)
            {
                if (!_bossPortraitApplied && _bossPortraitIcon != null)
                {
                    _bossPortraitApplied = true;
                    if (UnitSpriteAnimationSet.TryGetPortrait(boss, out Sprite bossPortrait))
                    {
                        _bossPortraitIcon.sprite = bossPortrait;
                        _bossPortraitIcon.gameObject.SetActive(true);
                    }
                }

                ResolveVisualUnitValues(
                    boss,
                    isPlayingEvents,
                    out int bossHp,
                    out int bossMaxHp,
                    out _,
                    out _,
                    out _,
                    out int bossPhase,
                    out _,
                    out _,
                    out _,
                    out _);

                bool bossDirty = _cachedBossHp != bossHp ||
                                 _cachedBossMaxHp != bossMaxHp ||
                                 _cachedBossPhase != bossPhase ||
                                 _cachedBossName != boss.Name;
                if (bossDirty)
                {
                    _cachedBossHp = bossHp;
                    _cachedBossMaxHp = bossMaxHp;
                    _cachedBossPhase = bossPhase;
                    _cachedBossName = boss.Name;

                    float ratio = bossMaxHp > 0 ? Mathf.Clamp01((float)bossHp / bossMaxHp) : 0f;
                    if (_bossHpFillRect != null)
                    {
                        _bossHpFillRect.anchorMax = new Vector2(ratio, 1f);
                    }
                    if (_bossHpText != null)
                    {
                        _bossHpText.text = $"{boss.Name}  |  PHASE {bossPhase} ({bossHp}/{bossMaxHp})";
                    }
                }
            }

            UpdateTurnOrderStrip(state, isBattleOver, isPlayingEvents, bossVisible);
        }

        private void UpdateTurnOrderStrip(BattleState state, bool isBattleOver, bool isPlayingEvents, bool bossVisible)
        {
            if (_turnOrderRoot == null) return;

            bool shouldShow = !isBattleOver || isPlayingEvents;
            if (_turnOrderRoot.activeSelf != shouldShow)
            {
                _turnOrderRoot.SetActive(shouldShow);
            }
            if (!shouldShow) return;

            if (_turnOrderRect != null && (_cachedTurnOrderBossOffset != bossVisible || _cachedTurnOrderCount < 0))
            {
                _cachedTurnOrderBossOffset = bossVisible;
                _turnOrderRect.anchoredPosition = new Vector2(0f, bossVisible ? -130f : -76f);
            }

            _turnOrderBuffer.Clear();
            for (int i = 0; i < state.Units.Count; i++)
            {
                UnitState u = state.Units[i];
                if (u != null && IsUnitVisuallyAlive(u, isPlayingEvents))
                {
                    _turnOrderBuffer.Add(u);
                }
            }

            int count = Mathf.Min(_turnOrderBuffer.Count, MaxTurnOrderSlots);
            if (_turnOrderBuffer.Count > 1)
            {
                _turnOrderBuffer.Sort(TurnOrderComparison);
            }

            string actingId = eventPresenter != null ? eventPresenter.CurrentActingUnitId : null;
            bool dirty = _cachedTurnOrderCount != count || !string.Equals(_cachedTurnOrderActingId, actingId, StringComparison.Ordinal);
            if (!dirty)
            {
                for (int i = 0; i < count; i++)
                {
                    UnitState u = _turnOrderBuffer[i];
                    if (!string.Equals(_cachedTurnOrderIds[i], u.InstanceId, StringComparison.Ordinal) ||
                        _cachedTurnOrderSpeeds[i] != u.Speed)
                    {
                        dirty = true;
                        break;
                    }
                }
            }

            if (!dirty) return;

            _cachedTurnOrderCount = count;
            _cachedTurnOrderActingId = actingId;

            if (_turnOrderRect != null)
            {
                float stripWidth = Mathf.Max(210f, count * 52f + Mathf.Max(0, count - 1) * 6f + 30f);
                _turnOrderRect.sizeDelta = new Vector2(stripWidth, 70f);
            }

            for (int i = 0; i < MaxTurnOrderSlots; i++)
            {
                TurnOrderSlot slot = _turnOrderSlots[i];
                if (slot == null) continue;

                bool active = i < count;
                if (slot.Root.activeSelf != active)
                {
                    slot.Root.SetActive(active);
                }
                if (!active)
                {
                    _cachedTurnOrderIds[i] = null;
                    _cachedTurnOrderSpeeds[i] = -1;
                    continue;
                }

                UnitState u = _turnOrderBuffer[i];
                _cachedTurnOrderIds[i] = u.InstanceId;
                _cachedTurnOrderSpeeds[i] = u.Speed;

                bool isActing = !string.IsNullOrEmpty(actingId) && string.Equals(u.InstanceId, actingId, StringComparison.Ordinal);
                Color teamColor = u.Team == TeamSide.Player ? UguiThemeFactory.AllyCyan : UguiThemeFactory.EnemyCrimson;

                if (slot.Outline != null)
                {
                    slot.Outline.color = isActing ? UguiThemeFactory.AccentGold : teamColor;
                }
                if (slot.Background != null)
                {
                    slot.Background.color = isActing
                        ? new Color(0.24f, 0.20f, 0.08f, 0.96f)
                        : (u.Team == TeamSide.Player
                            ? new Color(0.08f, 0.14f, 0.22f, 0.94f)
                            : new Color(0.18f, 0.09f, 0.12f, 0.94f));
                }

                if (UnitSpriteAnimationSet.TryGetPortrait(u, out Sprite portrait))
                {
                    slot.PortraitIcon.sprite = portrait;
                    slot.PortraitIcon.color = u.IsStunned ? new Color(0.75f, 0.72f, 0.85f, 1f) : Color.white;
                    slot.PortraitIcon.gameObject.SetActive(true);
                    slot.FallbackText.gameObject.SetActive(false);
                }
                else
                {
                    slot.PortraitIcon.gameObject.SetActive(false);
                    slot.FallbackText.text = GetRoleCode(u.Role);
                    slot.FallbackText.gameObject.SetActive(true);
                }

                if (slot.OrderTagText != null)
                {
                    slot.OrderTagText.text = isActing ? "LƯỢT" : $"{u.Speed}";
                    slot.OrderTagText.color = isActing ? UguiThemeFactory.AccentGold : UguiThemeFactory.TextMuted;
                }
            }
        }

        private void UpdateTopRightControls(bool isBattleOver, bool isPlayingEvents)
        {
            PlaybackSpeedMode speed = eventPresenter != null ? eventPresenter.SpeedMode : PlaybackSpeedMode.Speed1x;
            if (_cachedSpeedMode != speed && _speedButtonText != null)
            {
                _cachedSpeedMode = speed;
                switch (speed)
                {
                    case PlaybackSpeedMode.Speed2x:
                        _speedButtonText.text = "2x";
                        break;
                    case PlaybackSpeedMode.Speed4x:
                        _speedButtonText.text = "4x";
                        break;
                    default:
                        _speedButtonText.text = "1x";
                        break;
                }
            }

            bool isPaused = eventPresenter != null && eventPresenter.IsPaused;
            bool battleSettled = isBattleOver && !isPlayingEvents;
            BattleState state = sandboxController != null ? sandboxController.CurrentState : null;
            int displayTurn = (state != null && !isBattleOver && isPlayingEvents && state.CurrentTurn > 1)
                ? state.CurrentTurn - 1
                : (state != null ? state.CurrentTurn : 1);
            bool pauseInteractable = !battleSettled;
            bool stepInteractable = isPlayingEvents && !battleSettled;
            bool skipInteractable = !battleSettled && displayTurn >= 6;

            if ((!_topControlsInitialized || _cachedPaused != isPaused) && _pauseButton != null && _pauseButtonText != null)
            {
                _cachedPaused = isPaused;
                _pauseButtonText.text = isPaused ? "PLAY" : "PAUSE";
                SetButtonColor(_pauseButton, isPaused ? PauseActiveColor : UguiThemeFactory.PanelBgSoft);
            }

            if ((!_topControlsInitialized || _cachedPauseInteractable != pauseInteractable) && _pauseButton != null)
            {
                _cachedPauseInteractable = pauseInteractable;
                _pauseButton.interactable = pauseInteractable;
            }

            if ((!_topControlsInitialized || _cachedStepInteractable != stepInteractable) && _stepButton != null)
            {
                _cachedStepInteractable = stepInteractable;
                _stepButton.interactable = stepInteractable;
            }

            if ((!_topControlsInitialized || _cachedSkipInteractable != skipInteractable) && _skipButton != null)
            {
                _cachedSkipInteractable = skipInteractable;
                _skipButton.interactable = skipInteractable;
            }

            _topControlsInitialized = true;
        }

        private bool IsUnitVisuallyAlive(UnitState unit, bool isPlayingEvents)
        {
            if (unit == null) return false;
            if (isPlayingEvents && gridView != null)
            {
                UnitVisualView v = gridView.GetUnitVisual(unit.InstanceId);
                if (v != null) return v.DisplayIsAlive;
            }
            return unit.IsAlive;
        }

        private void ResolveVisualUnitValues(
            UnitState unit,
            bool isPlayingEvents,
            out int hp,
            out int maxHp,
            out int shield,
            out int energy,
            out int maxEnergy,
            out int bossPhase,
            out bool isAlive,
            out bool isStunned,
            out bool isMarked,
            out bool isProtecting)
        {
            if (isPlayingEvents && gridView != null && unit != null)
            {
                UnitVisualView v = gridView.GetUnitVisual(unit.InstanceId);
                if (v != null)
                {
                    hp = v.DisplayHp;
                    maxHp = Mathf.Max(1, v.DisplayMaxHp);
                    shield = v.DisplayShield;
                    energy = v.DisplayEnergy;
                    maxEnergy = Mathf.Max(1, v.DisplayMaxEnergy);
                    bossPhase = v.DisplayBossPhase;
                    isAlive = v.DisplayIsAlive;
                    isStunned = v.DisplayIsStunned;
                    isMarked = v.DisplayIsMarked;
                    isProtecting = v.DisplayIsProtecting;
                    return;
                }
            }

            hp = unit != null ? unit.CurrentHP : 0;
            maxHp = unit != null ? Mathf.Max(1, unit.MaxHP) : 1;
            shield = unit != null ? unit.Shield : 0;
            energy = unit != null ? unit.CurrentEnergy : 0;
            maxEnergy = unit != null ? Mathf.Max(1, unit.MaxEnergy) : 100;
            bossPhase = unit != null ? unit.BossPhase : 0;
            isAlive = unit != null && unit.IsAlive;
            isStunned = unit != null && unit.IsStunned;
            isMarked = unit != null && unit.IsMarked;
            isProtecting = unit != null && !string.IsNullOrEmpty(unit.ProtectingAllyId);
        }

        private void UpdateBottomLeftAllyCards(BattleState state, bool isPlayingEvents)
        {
            _playerUnitsBuffer.Clear();
            for (int i = 0; i < state.Units.Count; i++)
            {
                UnitState u = state.Units[i];
                if (u != null && u.Team == TeamSide.Player)
                {
                    _playerUnitsBuffer.Add(u);
                }
            }

            string actingId = eventPresenter != null ? eventPresenter.CurrentActingUnitId : null;
            UnitState focused = ResolveFocusedAlly(state);
            string focusedId = focused != null ? focused.InstanceId : null;

            int count = Mathf.Min(_playerUnitsBuffer.Count, MaxAllyCards);
            for (int i = 0; i < MaxAllyCards; i++)
            {
                AllyCardSlot slot = _allyCards[i];
                bool active = i < count;
                if (slot.Root.activeSelf != active)
                {
                    slot.Root.SetActive(active);
                }
                if (!active)
                {
                    slot.BoundUnitId = null;
                    continue;
                }

                UnitState u = _playerUnitsBuffer[i];
                slot.BoundUnitId = u.InstanceId;

                ResolveVisualUnitValues(
                    u,
                    isPlayingEvents,
                    out int visHp,
                    out int visMaxHp,
                    out int visShield,
                    out int visEnergy,
                    out int visMaxEnergy,
                    out _,
                    out bool visAlive,
                    out bool visStunned,
                    out bool visMarked,
                    out bool visProtecting);

                if (slot.CachedName != u.Name)
                {
                    slot.CachedName = u.Name;
                    slot.NameText.text = u.Name ?? string.Empty;
                }

                if (!slot.PortraitApplied || slot.CachedRole != u.Role || slot.CachedAlive != visAlive)
                {
                    slot.CachedRole = u.Role;
                    slot.PortraitBg.color = visAlive
                        ? UguiThemeFactory.CardBorderBronze
                        : new Color(0.28f, 0.25f, 0.23f, 0.75f);

                    if (slot.PortraitIcon != null && UnitSpriteAnimationSet.TryGetPortrait(u, out Sprite portrait))
                    {
                        slot.PortraitIcon.sprite = portrait;
                        slot.PortraitIcon.color = visAlive
                            ? Color.white
                            : new Color(0.45f, 0.46f, 0.50f, 0.78f);
                        if (!slot.PortraitIcon.gameObject.activeSelf)
                        {
                            slot.PortraitIcon.gameObject.SetActive(true);
                        }
                        if (slot.RoleCodeText.gameObject.activeSelf)
                        {
                            slot.RoleCodeText.gameObject.SetActive(false);
                        }
                    }
                    else
                    {
                        if (slot.PortraitIcon != null && slot.PortraitIcon.gameObject.activeSelf)
                        {
                            slot.PortraitIcon.gameObject.SetActive(false);
                        }
                        slot.RoleCodeText.text = GetRoleCode(u.Role);
                        if (!slot.RoleCodeText.gameObject.activeSelf)
                        {
                            slot.RoleCodeText.gameObject.SetActive(true);
                        }
                    }
                    slot.PortraitApplied = true;
                }

                int badgeMask = 0;
                if (visAlive)
                {
                    if (visStunned) badgeMask |= 1;
                    if (visMarked) badgeMask |= 2;
                    if (visProtecting) badgeMask |= 4;
                    if (visShield > 0) badgeMask |= 8;
                }

                if (slot.CachedBadgeMask != badgeMask)
                {
                    slot.CachedBadgeMask = badgeMask;
                    if (badgeMask == 0)
                    {
                        slot.StatusBadgeRoot.SetActive(false);
                    }
                    else
                    {
                        slot.StatusBadgeRoot.SetActive(true);
                        int slotIconIdx = 0;
                        TryAssignStatusIcon(slot.StatusIcons, ref slotIconIdx, (badgeMask & 1) != 0, "Stun");
                        TryAssignStatusIcon(slot.StatusIcons, ref slotIconIdx, (badgeMask & 2) != 0, "Mark");
                        TryAssignStatusIcon(slot.StatusIcons, ref slotIconIdx, (badgeMask & 4) != 0, "Protect");
                        TryAssignStatusIcon(slot.StatusIcons, ref slotIconIdx, (badgeMask & 8) != 0, "Shield");
                        for (int k = slotIconIdx; k < MaxAllyStatusIcons; k++)
                        {
                            if (slot.StatusIcons[k] != null) slot.StatusIcons[k].gameObject.SetActive(false);
                        }
                    }
                }

                int highlightState;
                if (!visAlive)
                {
                    highlightState = 3;
                }
                else if (!string.IsNullOrEmpty(actingId) && u.InstanceId == actingId)
                {
                    highlightState = 2;
                }
                else if (!string.IsNullOrEmpty(focusedId) && u.InstanceId == focusedId)
                {
                    highlightState = 1;
                }
                else
                {
                    highlightState = 0;
                }

                if (slot.CachedHighlightState != highlightState || slot.CachedAlive != visAlive)
                {
                    slot.CachedHighlightState = highlightState;
                    slot.CachedAlive = visAlive;

                    switch (highlightState)
                    {
                        case 3:
                            slot.BorderOutline.color = new Color(0.35f, 0.30f, 0.26f, 0.55f);
                            SetButtonColor(slot.SelectButton, new Color(0.42f, 0.38f, 0.34f, 0.72f));
                            break;
                        case 2:
                            slot.BorderOutline.color = UguiThemeFactory.AccentGold;
                            SetButtonColor(slot.SelectButton, Color.white);
                            break;
                        case 1:
                            slot.BorderOutline.color = UguiThemeFactory.CardSelectedGold;
                            SetButtonColor(slot.SelectButton, Color.white);
                            break;
                        default:
                            slot.BorderOutline.color = UguiThemeFactory.CardBorderBronze;
                            SetButtonColor(slot.SelectButton, Color.white);
                            break;
                    }
                }

                bool barsDirty = slot.CachedHp != visHp ||
                                 slot.CachedMaxHp != visMaxHp ||
                                 slot.CachedShield != visShield;
                if (barsDirty)
                {
                    slot.CachedHp = visHp;
                    slot.CachedMaxHp = visMaxHp;
                    slot.CachedShield = visShield;

                    float hpRatio = visMaxHp > 0 ? Mathf.Clamp01((float)visHp / visMaxHp) : 0f;
                    float shieldRatio = (visMaxHp > 0 && visShield > 0) ? Mathf.Clamp01((float)visShield / visMaxHp) : 0f;

                    slot.HpFillRect.anchorMax = new Vector2(hpRatio, 1f);
                    if (shieldRatio > 0.001f)
                    {
                        float shieldStart = (hpRatio + shieldRatio <= 1f) ? hpRatio : Mathf.Max(0f, 1f - shieldRatio);
                        slot.ShieldFillRect.anchorMin = new Vector2(shieldStart, 0f);
                        slot.ShieldFillRect.anchorMax = new Vector2(Mathf.Min(1f, shieldStart + shieldRatio), 1f);
                    }
                    else
                    {
                        slot.ShieldFillRect.anchorMin = new Vector2(0f, 0f);
                        slot.ShieldFillRect.anchorMax = new Vector2(0f, 1f);
                    }
                    slot.HpValueText.text = visShield > 0
                        ? $"{visHp}/{visMaxHp} (+{visShield})"
                        : $"{visHp}/{visMaxHp}";
                }

                if (slot.CachedEnergy != visEnergy || slot.CachedMaxEnergy != visMaxEnergy)
                {
                    slot.CachedEnergy = visEnergy;
                    slot.CachedMaxEnergy = visMaxEnergy;
                    float energyRatio = visMaxEnergy > 0 ? Mathf.Clamp01((float)visEnergy / visMaxEnergy) : 0f;
                    slot.EnergyFillRect.anchorMax = new Vector2(energyRatio, 1f);
                    if (slot.EnergyValueText != null)
                    {
                        slot.EnergyValueText.text = $"E:{visEnergy}";
                        // Chữ nâu đen đậm khi nền thanh vàng đã phủ quá 45% để đảm bảo độ tương phản cao
                        slot.EnergyValueText.color = energyRatio >= 0.45f
                            ? new Color(0.08f, 0.05f, 0.02f, 1f)
                            : Color.white;
                    }
                }
            }
        }

        private UnitState ResolveFocusedAlly(BattleState state)
        {
            if (state == null || state.Units == null) return null;

            if (!string.IsNullOrEmpty(_focusedAllyId))
            {
                for (int i = 0; i < state.Units.Count; i++)
                {
                    UnitState u = state.Units[i];
                    if (u != null && u.InstanceId == _focusedAllyId && u.Team == TeamSide.Player && u.IsAlive)
                    {
                        return u;
                    }
                }
            }

            if (gridView != null && !string.IsNullOrEmpty(gridView.SelectedUnitId))
            {
                for (int i = 0; i < state.Units.Count; i++)
                {
                    UnitState u = state.Units[i];
                    if (u != null && u.InstanceId == gridView.SelectedUnitId && u.Team == TeamSide.Player && u.IsAlive)
                    {
                        _focusedAllyId = u.InstanceId;
                        return u;
                    }
                }
            }

            UnitState fallbackDead = null;
            for (int i = 0; i < state.Units.Count; i++)
            {
                UnitState u = state.Units[i];
                if (u != null && u.Team == TeamSide.Player)
                {
                    if (u.IsAlive)
                    {
                        _focusedAllyId = u.InstanceId;
                        return u;
                    }
                    if (fallbackDead == null)
                    {
                        fallbackDead = u;
                    }
                }
            }

            return fallbackDead;
        }

        private void UpdateBottomRightSkillOrbs(BattleState state, UnitState unit, bool isBattleOver, bool isPlayingEvents)
        {
            ResolveVisualUnitValues(
                unit,
                isPlayingEvents,
                out _,
                out _,
                out _,
                out int visEnergy,
                out int visMaxEnergy,
                out _,
                out bool visAlive,
                out bool visStunned,
                out _,
                out _);

            string focusedKey = unit != null
                ? $"{unit.InstanceId}|{unit.Attack}|{unit.Defense}|{unit.Speed}|{visEnergy}/{visMaxEnergy}"
                : "none";
            if (_cachedFocusedStatsKey != focusedKey && _focusedAllyLabel != null)
            {
                _cachedFocusedStatsKey = focusedKey;
                if (unit != null)
                {
                    _focusedAllyLabel.text =
                        $"<color=#55EEFF><b>{unit.Name}</b></color>   •   ATK {unit.Attack}  •  DEF {unit.Defense}  •  SPD {unit.Speed}  •  <color=#FFD144>E:{visEnergy}/{visMaxEnergy}</color>";
                    if (_focusedHeroPortraitIcon != null)
                    {
                        bool hasP = UnitSpriteAnimationSet.TryGetPortrait(unit, out Sprite port);
                        _focusedHeroPortraitIcon.sprite = port;
                        _focusedHeroPortraitIcon.gameObject.SetActive(hasP);
                    }
                }
                else
                {
                    _focusedAllyLabel.text = "Chưa chọn tướng";
                    if (_focusedHeroPortraitIcon != null) _focusedHeroPortraitIcon.gameObject.SetActive(false);
                }
            }

            int skillCount = (unit != null && unit.Skills != null) ? Mathf.Min(unit.Skills.Count, MaxSkillOrbs) : 0;
            for (int i = 0; i < MaxSkillOrbs; i++)
            {
                SkillOrbSlot orbSlot = _skillOrbs[i];
                bool active = i < skillCount;
                if (orbSlot.Root.activeSelf != active)
                {
                    orbSlot.Root.SetActive(active);
                }

                if (!active)
                {
                    orbSlot.BoundUnitId = null;
                    orbSlot.BoundSkill = null;
                    continue;
                }

                SkillInstance sk = unit.Skills[i];
                orbSlot.BoundUnitId = unit.InstanceId;
                orbSlot.BoundSkill = sk;

                bool showPill = sk.Slot != SkillSlotType.BasicAttack;
                if (orbSlot.ModePillRoot.activeSelf != showPill)
                {
                    orbSlot.ModePillRoot.SetActive(showPill);
                }

                if (showPill && orbSlot.CachedMode != sk.ControlMode)
                {
                    orbSlot.CachedMode = sk.ControlMode;
                    if (orbSlot.ModePillIcon != null)
                    {
                        string iconKey = sk.ControlMode == SkillControlMode.SemiAuto ? "Semi"
                            : sk.ControlMode == SkillControlMode.Manual ? "Manual" : "Auto";
                        orbSlot.ModePillIcon.sprite = UiIconCatalog.GetHudButtonIcon(iconKey);
                        orbSlot.ModePillIcon.enabled = orbSlot.ModePillIcon.sprite != null;
                    }
                    switch (sk.ControlMode)
                    {
                        case SkillControlMode.SemiAuto:
                            orbSlot.ModePillText.text = "SEMI";
                            SetButtonColor(orbSlot.ModePillButton, new Color(0.22f, 0.36f, 0.56f, 1f));
                            break;
                        case SkillControlMode.Manual:
                            orbSlot.ModePillText.text = "MAN";
                            SetButtonColor(orbSlot.ModePillButton, new Color(0.68f, 0.44f, 0.06f, 1f));
                            break;
                        default:
                            orbSlot.ModePillText.text = "AUTO";
                            SetButtonColor(orbSlot.ModePillButton, UguiThemeFactory.PanelBgSoft);
                            break;
                    }
                }

                if (!string.Equals(orbSlot.CachedSkillId, sk.SkillId, StringComparison.Ordinal) || orbSlot.CachedSlotType != sk.Slot)
                {
                    orbSlot.CachedSkillId = sk.SkillId;
                    orbSlot.CachedSlotType = sk.Slot;
                    orbSlot.OrbCodeText.text = sk.Name ?? GetSkillSlotCode(sk.Slot);
                    if (orbSlot.OrbIconImage != null)
                    {
                        Sprite ic = UiIconCatalog.GetCombatSkillIcon(sk);
                        orbSlot.OrbIconImage.sprite = ic;
                        orbSlot.OrbIconImage.gameObject.SetActive(ic != null);
                    }
                }

                bool ready = visAlive && !visStunned && sk.IsReady(visEnergy);
                bool isActiveSkill = sk.Slot != SkillSlotType.BasicAttack;
                bool isSkillReadyGlow = !isBattleOver && isActiveSkill && ready;
                bool isSkillQueued = isSkillReadyGlow &&
                                     (sk.ControlMode == SkillControlMode.Manual || sk.ControlMode == SkillControlMode.SemiAuto) &&
                                     !string.IsNullOrEmpty(unit.QueuedSkillId) &&
                                     string.Equals(unit.QueuedSkillId, sk.SkillId, StringComparison.Ordinal);

                if (orbSlot.CachedCooldown != sk.CurrentCooldown || orbSlot.CachedCost != sk.EnergyCost || orbSlot.CachedQueued != isSkillQueued)
                {
                    orbSlot.CachedCooldown = sk.CurrentCooldown;
                    orbSlot.CachedCost = sk.EnergyCost;
                    orbSlot.CachedQueued = isSkillQueued;
                    if (isSkillQueued)
                    {
                        orbSlot.OrbCostText.text = "CHỜ";
                        orbSlot.OrbCostText.color = new Color(0.32f, 0.96f, 1f, 1f);
                    }
                    else
                    {
                        orbSlot.OrbCostText.text = sk.CurrentCooldown > 0 ? $"CD:{sk.CurrentCooldown}" : $"E:{sk.EnergyCost}";
                        orbSlot.OrbCostText.color = sk.CurrentCooldown > 0
                            ? UguiThemeFactory.EnemyCrimson
                            : UguiThemeFactory.EnergyGold;
                    }
                }

                if (orbSlot.ManualReadyRing != null && orbSlot.CachedManualReady != isSkillReadyGlow)
                {
                    orbSlot.CachedManualReady = isSkillReadyGlow;
                    orbSlot.ManualReadyRing.SetActive(isSkillReadyGlow);
                    if (orbSlot.IconGlowRing != null)
                    {
                        orbSlot.IconGlowRing.SetActive(isSkillReadyGlow);
                    }
                }

                if (isSkillReadyGlow)
                {
                    float pulse = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * (isSkillQueued ? 6.5f : 3.6f));
                    Color glowCol = isSkillQueued
                        ? new Color(0.30f, 0.96f, 1f, pulse)
                        : new Color(1.00f, 0.84f, 0.28f, pulse);
                    if (orbSlot.IconGlowRingImage != null)
                    {
                        orbSlot.IconGlowRingImage.color = glowCol;
                    }
                    if (orbSlot.ManualReadyRingImage != null)
                    {
                        orbSlot.ManualReadyRingImage.color = new Color(glowCol.r, glowCol.g, glowCol.b, pulse * 0.78f);
                    }
                }

                if (orbSlot.CachedEffectType != sk.EffectType || orbSlot.CachedReady != ready)
                {
                    orbSlot.CachedEffectType = sk.EffectType;
                    orbSlot.CachedReady = ready;
                    Color baseColor = Color.Lerp(new Color(0.16f, 0.22f, 0.30f, 1f), GetOrbEffectColor(sk), 0.34f);
                    if (!ready)
                    {
                        baseColor = new Color(baseColor.r * 0.48f, baseColor.g * 0.48f, baseColor.b * 0.48f, 0.85f);
                    }
                    SetButtonColor(orbSlot.OrbButton, baseColor);
                    if (orbSlot.OrbIconImage != null)
                    {
                        orbSlot.OrbIconImage.color = ready ? Color.white : new Color(0.55f, 0.55f, 0.60f, 0.85f);
                    }
                }
            }

            bool isPaused = eventPresenter != null && eventPresenter.IsPaused;
            bool battleEndedAndSettled = isBattleOver && !isPlayingEvents;
            bool pauseInteractable = !battleEndedAndSettled;
            bool isInitialPrep = !isBattleOver && !isPlayingEvents && isPaused &&
                                 state.CurrentTurn == 1 && state.CurrentPhase == TurnPhase.Planning;

            if ((!_actionBtnInitialized || _cachedActionBtnPaused != isPaused || _cachedActionBtnInitialPrep != isInitialPrep) &&
                _runTurnButton != null && _runTurnButtonText != null)
            {
                _cachedActionBtnPaused = isPaused;
                _cachedActionBtnInitialPrep = isInitialPrep;
                if (_runTurnIcon != null)
                {
                    _runTurnIcon.sprite = UiIconCatalog.GetHudButtonIcon(isInitialPrep || isPaused ? "Play" : "Pause");
                    _runTurnIcon.enabled = _runTurnIcon.sprite != null;
                }
                _runTurnButtonText.text = isInitialPrep
                    ? "BẮT ĐẦU\n[SPACE]"
                    : (isPaused ? "TIẾP TỤC\n[SPACE]" : "TẠM DỪNG\n[SPACE]");
                SetButtonColor(_runTurnButton, isPaused ? Color.white : new Color(0.76f, 0.84f, 0.94f, 1f));
                if (_runTurnOutline != null)
                {
                    _runTurnOutline.color = new Color(1f, 1f, 1f, 0f);
                }
            }

            if ((!_actionBtnInitialized || _cachedRunTurnInteractable != pauseInteractable))
            {
                _cachedRunTurnInteractable = pauseInteractable;
                if (_runTurnButton != null)
                {
                    _runTurnButton.interactable = pauseInteractable;
                }
                if (_policyButton != null)
                {
                    _policyButton.interactable = pauseInteractable;
                }
            }

            _actionBtnInitialized = true;
        }

        private void UpdateEndBattleOverlay(bool isBattleOver, TeamSide? winner, bool isPlayingEvents)
        {
            if (_finalEndModalState != 0)
            {
                if (_victoryModalRoot != null && _victoryModalRoot.activeSelf)
                {
                    _victoryModalRoot.SetActive(false);
                }
                if (_defeatModalRoot != null && _defeatModalRoot.activeSelf)
                {
                    _defeatModalRoot.SetActive(false);
                }
                if (_finalGameOverCanvas != null && !_finalGameOverCanvas.gameObject.activeSelf)
                {
                    _finalGameOverCanvas.gameObject.SetActive(true);
                }
                if (_finalGameOverModalRoot != null && !_finalGameOverModalRoot.activeSelf)
                {
                    _finalGameOverModalRoot.SetActive(true);
                }
                return;
            }

            if (_finalGameOverModalRoot != null && _finalGameOverModalRoot.activeSelf)
            {
                _finalGameOverModalRoot.SetActive(false);
            }
            if (_finalGameOverCanvas != null && _finalGameOverCanvas.gameObject.activeSelf)
            {
                _finalGameOverCanvas.gameObject.SetActive(false);
            }

            bool showOverlay = isBattleOver && !isPlayingEvents;
            bool showVictory = showOverlay && winner == TeamSide.Player;
            bool showDefeat = showOverlay && winner != TeamSide.Player;

            if (_victoryModalRoot != null && _victoryModalRoot.activeSelf != showVictory)
            {
                _victoryModalRoot.SetActive(showVictory);
            }

            if (_defeatModalRoot != null && _defeatModalRoot.activeSelf != showDefeat)
            {
                _defeatModalRoot.SetActive(showDefeat);
            }

            if (showVictory)
            {
                bool canEndless = sandboxController != null && sandboxController.CanEnterEndlessMode();
                if (_endlessButton != null && _endlessButton.gameObject.activeSelf != canEndless)
                {
                    _endlessButton.gameObject.SetActive(canEndless);
                }
                if (_victoryTitleText != null)
                {
                    _victoryTitleText.text = canEndless
                        ? "ĐẠI THẮNG BOSS! CHỌN BƯỚC TIẾP THEO"
                        : "CHIẾN THẮNG TRẬN ĐẤU!";
                }
                RunState run = sandboxController != null ? sandboxController.CurrentRun : null;
                BattleState battleState = sandboxController != null ? sandboxController.CurrentState : null;
                CampaignNode activeNode = run != null ? run.GetCurrentNode() : null;
                int battleShards = (run != null && activeNode != null && battleState != null && !activeNode.IsCompleted)
                    ? CampaignGenerator.CalculateNodeVictoryShards(run, activeNode, battleState)
                    : (run != null ? run.ShardsEarnedThisRun : 0);
                int battleGold = (run != null && activeNode != null && !activeNode.IsCompleted)
                    ? CampaignGenerator.CalculateNodeVictoryGold(activeNode.NodeType, activeNode.FloorIndex)
                    : (run != null ? run.LastGoldEarned : 0);
                int healPct = Mathf.RoundToInt(MetaSkillCatalog.GetPostBattleHealRatio(run != null ? run.MetaSnapshot : null) * 100f);

                if (_victoryShardsText != null)
                {
                    _victoryShardsText.text = $"+{battleShards}";
                }
                if (_victoryGoldText != null)
                {
                    _victoryGoldText.text = $"+{battleGold}";
                }
                if (_victoryHealText != null)
                {
                    _victoryHealText.text = canEndless
                        ? $"Toàn đội hình hồi <color=#66EE88><b>+{healPct}% HP</b></color>  •  Giữ 100% Shards khi tiếp tục Endless"
                        : $"Toàn đội hình hồi <color=#66EE88><b>+{healPct}% HP</b></color>";
                }
                if (_victoryClaimButtonText != null)
                {
                    _victoryClaimButtonText.text = canEndless
                        ? "CHIẾN THẮNG, KẾT THÚC TRÒ CHƠI"
                        : "CHIẾN THẮNG! NHẬN THƯỞNG ->";
                }
            }
        }

        private void OnClickCycleSpeed()
        {
            PlayClickSfx();
            if (eventPresenter == null) return;

            int next = ((int)eventPresenter.SpeedMode + 1) % 3;
            eventPresenter.SpeedMode = (PlaybackSpeedMode)next;
        }

        private void OnClickTogglePause()
        {
            PlayClickSfx();
            EnsureReferences();
            if (sandboxController != null && sandboxController.CurrentState != null && !TurnManager.IsBattleOver(sandboxController.CurrentState))
            {
                sandboxController.ToggleBattlePause();
            }
            else if (eventPresenter != null)
            {
                eventPresenter.IsPaused = !eventPresenter.IsPaused;
            }
        }

        private void OnClickStepEvent()
        {
            PlayClickSfx();
            if (eventPresenter == null) return;
            eventPresenter.IsPaused = true;
            eventPresenter.StepSingleEvent();
        }

        private void OnClickSkipBattle()
        {
            PlayClickSfx();
            EnsureReferences();
            sandboxController?.SkipRemainingBattle();
        }

        private void OnClickOpenSettings()
        {
            EnsureReferences();
            mainMenuAndSettingsView?.OpenSettings();
        }

        private void OnClickOpenPolicy()
        {
            PlayClickSfx();
            EnsureReferences();
            if (modalsView == null)
            {
                modalsView = FindFirstObjectByType<BattleModalsView>();
            }
            modalsView?.OpenPolicyModal(_focusedAllyId);
        }

        private BattleState _relicCardOwnerState;
        private string _lastAllyClickUnitId;
        private float _lastAllyClickTime = -10f;

        private void CloseRelicStatsCard()
        {
            _inspectedRelicType = RelicType.None;
            _lastCachedRelicStatSnap = null;
            if (_relicStatsCardRoot != null && _relicStatsCardRoot.activeSelf) _relicStatsCardRoot.SetActive(false);
        }

        private void OnClickAllyCard(int index)
        {
            if (index < 0 || index >= MaxAllyCards) return;
            string unitId = _allyCards[index].BoundUnitId;
            if (string.IsNullOrEmpty(unitId)) return;

            PlayClickSfx();
            _focusedAllyId = unitId;
            gridView?.SelectUnitFromHud(unitId);

            // Giai đoạn chuẩn bị chiến đấu: DOUBLE CLICK thẻ tướng ở footer mới mở modal chi tiết nhân vật
            float now = Time.unscaledTime;
            bool isDoubleClick = _lastAllyClickUnitId == unitId && (now - _lastAllyClickTime) <= 0.40f;
            _lastAllyClickUnitId = unitId;
            _lastAllyClickTime = isDoubleClick ? -10f : now;
            if (isDoubleClick && sandboxController != null && sandboxController.IsBattlePreparationStage && !sandboxController.IsAnyModalOpen)
            {
                sandboxController.OpenHeroDetailModal(unitId, false, true);
            }
        }

        private void OnClickSkillModePill(int orbIndex)
        {
            if (orbIndex < 0 || orbIndex >= MaxSkillOrbs) return;
            SkillOrbSlot orbSlot = _skillOrbs[orbIndex];
            SkillInstance skill = orbSlot.BoundSkill;
            if (skill == null || skill.Slot == SkillSlotType.BasicAttack) return;

            PlayClickSfx();
            int next = ((int)skill.ControlMode + 1) % 3;
            skill.ControlMode = (SkillControlMode)next;
            if (skill.ControlMode == SkillControlMode.Auto &&
                sandboxController != null &&
                sandboxController.CurrentState != null)
            {
                UnitState caster = FindUnitById(sandboxController.CurrentState, orbSlot.BoundUnitId);
                if (caster != null && string.Equals(caster.QueuedSkillId, skill.SkillId, StringComparison.Ordinal))
                {
                    caster.QueuedSkillId = null;
                    caster.QueuedSkillTargetId = null;
                }
            }
            ShowOrbHint($"{skill.Name}: {skill.ControlMode}");
            if (_battleTooltipRoot != null && _battleTooltipRoot.activeSelf)
            {
                ShowSkillModeTooltip(orbIndex);
            }
        }

        private void OnClickSkillOrb(int orbIndex)
        {
            if (orbIndex < 0 || orbIndex >= MaxSkillOrbs || sandboxController == null || sandboxController.CurrentState == null) return;

            SkillOrbSlot orbSlot = _skillOrbs[orbIndex];
            SkillInstance skill = orbSlot.BoundSkill;
            if (skill == null) return;

            BattleState state = sandboxController.CurrentState;
            UnitState caster = FindUnitById(state, orbSlot.BoundUnitId);
            if (caster == null) return;

            bool isBattleOver = TurnManager.IsBattleOver(state);
            bool canQueueMode = skill.ControlMode == SkillControlMode.Manual || skill.ControlMode == SkillControlMode.SemiAuto;
            if (!isBattleOver &&
                caster.IsAlive &&
                !caster.IsStunned &&
                skill.Slot != SkillSlotType.BasicAttack &&
                canQueueMode &&
                skill.IsReady(caster.CurrentEnergy))
            {
                PlayClickSfx();
                if (sandboxController.QueuePlayerSkillForNextTurn(caster, skill, out bool isNowQueued))
                {
                    ShowOrbHint(isNowQueued
                        ? $"Đã chọn {skill.Name} — dùng ngay khi đến lượt {caster.Name}!"
                        : $"Đã hủy chờ dùng {skill.Name}");
                }
                else
                {
                    ShowOrbHint($"Chưa thể dùng {skill.Name} lúc này");
                }
            }
            else if (skill.Slot != SkillSlotType.BasicAttack)
            {
                PlayClickSfx();
                if (isBattleOver)
                {
                    ShowOrbHint("Trận đấu đã kết thúc");
                }
                else if (caster.IsStunned)
                {
                    ShowOrbHint($"{caster.Name} đang bị STUN!");
                }
                else if (!canQueueMode)
                {
                    ShowOrbHint($"{skill.Name} đang ở chế độ AUTO — chuyển sang SEMI hoặc MAN để bấm chuẩn bị");
                }
                else
                {
                    ShowOrbHint($"{skill.Name} — E:{skill.EnergyCost} | CD:{skill.CurrentCooldown}");
                }
            }
        }

        private void OnClickRunTurn()
        {
            PlayClickSfx();
            EnsureReferences();
            sandboxController?.ToggleBattlePause();
        }

        private void OnClickClaimVictory()
        {
            PlayClickSfx();
            bool canEndless = sandboxController != null && sandboxController.CanEnterEndlessMode();
            if (canEndless)
            {
                sandboxController.FinalizeCampaignVictoryGameOver();
                OpenFinalGameOverModal(true);
            }
            else
            {
                sandboxController?.ClaimBattleVictoryAndAdvance();
            }
        }

        private void OnClickEnterEndless()
        {
            PlayClickSfx();
            sandboxController?.EnterEndlessModeFromVictory();
        }

        private void OnClickReturnOnDefeat()
        {
            PlayClickSfx();
            sandboxController?.FinalizeDefeatGameOver();
            OpenFinalGameOverModal(false);
        }

        public void OpenFinalGameOverModal(bool isCampaignVictory, bool isSurrender = false)
        {
            _finalEndModalState = isCampaignVictory ? 1 : 2;
            if (sandboxController != null)
            {
                sandboxController.IsFinalGameOverModalOpen = true;
            }
            Color accentColor = isCampaignVictory ? UguiThemeFactory.AccentGold : UguiThemeFactory.EnemyCrimson;

            if (_finalGameOverCardOutline != null)
            {
                _finalGameOverCardOutline.color = accentColor;
            }

            if (_finalGameOverTitleText != null)
            {
                _finalGameOverTitleText.text = isCampaignVictory
                    ? "CHIẾN THẮNG TRÒ CHƠI!"
                    : "THẤT BẠI — TỔNG KẾT RUN";
                _finalGameOverTitleText.color = accentColor;
            }

            if (_finalGameOverDescText != null)
            {
                RunState run = sandboxController != null ? sandboxController.CurrentRun : null;
                int floor = run != null ? run.CurrentFloor + 1 : 1;
                int wins = run != null ? run.BattlesWon : 0;
                int relics = run != null && run.CollectedRelics != null ? run.CollectedRelics.Count : 0;
                int banked = sandboxController != null ? sandboxController.LastBankedShards : 0;
                int totalShards = (sandboxController != null && sandboxController.MetaState != null)
                    ? sandboxController.MetaState.CrownShards
                    : 0;
                int metaLv = (sandboxController != null && sandboxController.MetaState != null)
                    ? sandboxController.MetaState.GetTotalUpgradedLevels()
                    : 0;

                string headline = isCampaignVictory
                    ? "Đánh bại Boss The Warden — Hoàn thành chiến dịch!"
                    : (isSurrender
                        ? "Bạn đã đầu hàng — Crown Shards đã được giữ lại và tự động lưu."
                        : "Đội hình gục ngã — Crown Shards đã được giữ lại.");
                string floorLabel = isCampaignVictory ? "Tầng hoàn thành" : "Tầng đạt tới";
                string shardBonusTag = isCampaignVictory ? " (×1.25 Thưởng Chiến Thắng)" : " (Giữ 100% Shards)";

                _finalGameOverDescText.text =
                    $"{headline}\n\n" +
                    $"{floorLabel}: {floor}   |   Số trận thắng: {wins}   |   Di vật: {relics}/18   |   Cây Kỹ Năng: {metaLv}/{MetaSkillCatalog.TotalMaxLevels}";

                if (_finalShardStripText != null)
                {
                    _finalShardStripText.text =
                        $"<color=#FFD144>+{banked} Crown Shards{shardBonusTag}</color>   •   <color=#55EEFF>Tổng Shards: {totalShards}</color>";
                }
            }

            PopulateFinalResultHeroPortraits();

            if (_victoryModalRoot != null)
            {
                _victoryModalRoot.SetActive(false);
            }
            if (_defeatModalRoot != null)
            {
                _defeatModalRoot.SetActive(false);
            }
            if (_finalGameOverCanvas != null)
            {
                _finalGameOverCanvas.gameObject.SetActive(true);
            }
            if (_finalGameOverModalRoot != null)
            {
                _finalGameOverModalRoot.SetActive(true);
            }
        }

        private void OnClickFinalOpenSkillTree()
        {
            PlayClickSfx();
            MetaSkillTreeModalView skillTree = FindFirstObjectByType<MetaSkillTreeModalView>();
            skillTree?.Open();
        }

        private void OnClickFinalPlayAgain()
        {
            PlayClickSfx();
            _finalEndModalState = 0;
            if (_finalGameOverModalRoot != null)
            {
                _finalGameOverModalRoot.SetActive(false);
            }
            if (_finalGameOverCanvas != null)
            {
                _finalGameOverCanvas.gameObject.SetActive(false);
            }
            if (sandboxController != null)
            {
                sandboxController.IsFinalGameOverModalOpen = false;
                sandboxController.StartNewStageFromHub();
            }
        }

        private void OnClickFinalReturnMainMenu()
        {
            PlayClickSfx();
            _finalEndModalState = 0;
            if (_finalGameOverModalRoot != null)
            {
                _finalGameOverModalRoot.SetActive(false);
            }
            if (_finalGameOverCanvas != null)
            {
                _finalGameOverCanvas.gameObject.SetActive(false);
            }
            if (sandboxController != null)
            {
                sandboxController.IsFinalGameOverModalOpen = false;
                sandboxController.ReturnToWarbandHub();
            }
        }

        private void UpdateRelicTray(BattleState state)
        {
            if (_relicTrayRoot == null) return;
            List<RelicType> relics = state != null ? state.ActiveRelics : null;
            int count = relics != null ? Mathf.Min(relics.Count, MaxRelicTraySlots) : 0;

            int hash = count;
            for (int i = 0; i < count; i++)
            {
                hash = hash * 31 + (int)relics[i];
            }

            if (_cachedRelicTrayHash == hash) return;
            _cachedRelicTrayHash = hash;

            _relicTrayRoot.SetActive(count > 0);
            for (int i = 0; i < MaxRelicTraySlots; i++)
            {
                RelicTraySlot slot = _relicTraySlots[i];
                if (slot == null) continue;

                bool active = i < count;
                slot.Root.SetActive(active);
                if (!active)
                {
                    slot.BoundRelic = RelicType.None;
                    continue;
                }

                RelicType r = relics[i];
                slot.BoundRelic = r;
                RewardTier tier = RelicTierCatalog.GetTier(r);
                Sprite sp = UiIconCatalog.GetRelicIcon(r);
                slot.IconImage.sprite = sp;
                slot.IconImage.gameObject.SetActive(sp != null);

                Sprite tierSocket = UiIconCatalog.GetTierSocketSprite(tier);
                if (slot.SocketBg != null)
                {
                    if (tierSocket != null)
                    {
                        slot.SocketBg.sprite = tierSocket;
                        slot.SocketBg.type = UnityEngine.UI.Image.Type.Simple;
                        slot.SocketBg.preserveAspect = true;
                        slot.SocketBg.color = Color.white;
                        if (slot.Outline != null) slot.Outline.gameObject.SetActive(false);
                    }
                    else
                    {
                        slot.SocketBg.color = new Color(0.06f, 0.09f, 0.14f, 0.94f);
                        if (slot.Outline != null)
                        {
                            slot.Outline.color = BattleUiDescriptions.GetRewardTierColor(tier);
                            slot.Outline.gameObject.SetActive(true);
                        }
                    }
                }
            }
        }

        private void OnClickRelicTraySlot(int relicIdx)
        {
            if (relicIdx < 0 || relicIdx >= MaxRelicTraySlots || _relicTraySlots[relicIdx] == null) return;
            RelicType r = _relicTraySlots[relicIdx].BoundRelic;
            if (r == RelicType.None) return;

            PlayClickSfx();
            HideBattleTooltip();

            if (_inspectedRelicType == r)
            {
                _inspectedRelicType = RelicType.None;
                if (_relicStatsCardRoot != null) _relicStatsCardRoot.SetActive(false);
                return;
            }

            _inspectedRelicType = r;
            _lastCachedRelicStatSnap = null;
            if (sandboxController != null && sandboxController.CurrentState != null)
            {
                UpdateInspectedRelicStatsCard(sandboxController.CurrentState);
            }
        }

        private void UpdateInspectedRelicStatsCard(BattleState state)
        {
            if (_relicStatsCardRoot == null) return;
            if (_inspectedRelicType == RelicType.None || state == null || !state.HasRelic(_inspectedRelicType))
            {
                if (_relicStatsCardRoot.activeSelf) _relicStatsCardRoot.SetActive(false);
                _inspectedRelicType = RelicType.None;
                _lastCachedRelicStatSnap = null;
                return;
            }

            RelicCombatStat stat = state.GetRelicStat(_inspectedRelicType);
            string snap = stat != null
                ? $"{_inspectedRelicType}|{stat.TriggerCount}|{stat.DamageContribution}|{stat.HealContribution}|{stat.ShieldContribution}|{stat.EnergyContribution}"
                : $"{_inspectedRelicType}|0";

            if (!_relicStatsCardRoot.activeSelf) _relicStatsCardRoot.SetActive(true);
            if (_lastCachedRelicStatSnap == snap) return;
            _lastCachedRelicStatSnap = snap;

            RewardTier tier = RelicTierCatalog.GetTier(_inspectedRelicType);
            Color tierCol = BattleUiDescriptions.GetRewardTierColor(tier);
            if (_relicStatsOutline != null) _relicStatsOutline.color = tierCol;
            if (_relicStatsAccentBar != null) _relicStatsAccentBar.color = tierCol;
            if (_relicStatsSocketImg != null)
            {
                Sprite sock = UiIconCatalog.GetTierSocketSprite(tier);
                _relicStatsSocketImg.sprite = sock;
                _relicStatsSocketImg.color = sock != null ? Color.white : new Color(0.10f, 0.12f, 0.16f, 0.96f);
            }
            if (_relicStatsIconImg != null)
            {
                Sprite ic = UiIconCatalog.GetRelicIcon(_inspectedRelicType);
                _relicStatsIconImg.sprite = ic;
                _relicStatsIconImg.gameObject.SetActive(ic != null);
            }
            if (_relicStatsTitleText != null) _relicStatsTitleText.text = BattleUiDescriptions.GetRelicTitle(_inspectedRelicType);
            if (_relicStatsTierText != null)
            {
                _relicStatsTierText.text = $"Di vật {BattleUiDescriptions.GetRewardTierLabelVi(tier)}";
                _relicStatsTierText.color = tierCol;
            }
            if (_relicStatsDescText != null) _relicStatsDescText.text = BattleUiDescriptions.GetRelicDescriptionVi(_inspectedRelicType);
            if (_relicStatsBodyText != null) _relicStatsBodyText.text = BattleUiDescriptions.FormatRelicCombatStatVi(stat);
        }

        private void UpdateEnemyInspector(BattleState state, bool isBattleOver)
        {
            if (_enemyInspectorRoot == null) return;

            if (isBattleOver || string.IsNullOrEmpty(_inspectedEnemyId) || state == null)
            {
                if (_enemyInspectorRoot.activeSelf) _enemyInspectorRoot.SetActive(false);
                _lastCachedEnemySnap = null;
                return;
            }

            UnitState enemy = FindUnitById(state, _inspectedEnemyId);
            if (enemy == null || enemy.Team != TeamSide.Enemy)
            {
                if (_enemyInspectorRoot.activeSelf) _enemyInspectorRoot.SetActive(false);
                _lastCachedEnemySnap = null;
                return;
            }

            if (!_enemyInspectorRoot.activeSelf) _enemyInspectorRoot.SetActive(true);

            string snap = $"{enemy.InstanceId}|{enemy.CurrentHP}/{enemy.MaxHP}|{enemy.Shield}|{enemy.CurrentEnergy}|{enemy.IsStunned}|{enemy.IsMarked}|{enemy.Attack}|{enemy.Defense}|{enemy.Speed}";
            if (_lastCachedEnemySnap == snap) return;
            _lastCachedEnemySnap = snap;

            if (_enemyInspPortrait != null)
            {
                bool hasP = UnitSpriteAnimationSet.TryGetPortrait(enemy, out Sprite port);
                _enemyInspPortrait.sprite = port;
                _enemyInspPortrait.gameObject.SetActive(hasP);
            }

            string roleVi = BattleUiDescriptions.GetRoleLabelVi(enemy.Role);
            string affixText = enemy.Affix != EnemyAffixType.None
                ? $"\n<color=#F080FF>Biến thể: {BattleUiDescriptions.GetAffixLabelVi(enemy.Affix)}</color>"
                : string.Empty;
            string statusLine = string.Empty;
            if (enemy.IsStunned) statusLine += " <color=#FFCC44>[CHOÁNG]</color>";
            if (enemy.IsMarked) statusLine += " <color=#FF6B6B>[ĐÁNH DẤU]</color>";

            if (_enemyInspHeaderText != null)
            {
                _enemyInspHeaderText.text = $"<b>{enemy.Name}</b>{statusLine}\n<color=#A6B8D4>{roleVi}</color>{affixText}";
            }

            if (_enemyInspStatsText != null)
            {
                string shieldNote = enemy.Shield > 0 ? $" (+{enemy.Shield} Giáp)" : string.Empty;
                _enemyInspStatsText.text =
                    $"HP: <color=#FFFFFF>{enemy.CurrentHP}/{enemy.MaxHP}{shieldNote}</color>  •  ATK {enemy.Attack}  •  DEF {enemy.Defense}  •  SPD {enemy.Speed}";
            }

            int skCount = enemy.Skills != null ? Mathf.Min(enemy.Skills.Count, MaxEnemySkills) : 0;
            for (int i = 0; i < MaxEnemySkills; i++)
            {
                EnemySkillRowSlot row = _enemySkillRows[i];
                if (row == null) continue;
                bool active = i < skCount && enemy.Skills[i] != null;
                row.Root.SetActive(active);
                if (!active) continue;

                SkillInstance sk = enemy.Skills[i];
                Sprite skIc = UiIconCatalog.GetCombatSkillIcon(sk);
                row.IconImage.sprite = skIc;
                row.IconImage.gameObject.SetActive(skIc != null);
                string catBadge = BattleUiDescriptions.GetSkillCategoryRichBadgeVi(sk);
                row.TitleText.text = $"<b>{sk.Name}</b> {catBadge} <color=#FFD144>(E:{sk.EnergyCost} • CD:{sk.CooldownTurns})</color>";
                row.DescText.text = BattleUiDescriptions.GetSkillDescriptionVi(sk);
            }
        }

        private void OnClickCloseEnemyInspector()
        {
            PlayClickSfx();
            _inspectedEnemyId = null;
            if (gridView != null) gridView.ClearSelection();
            if (_enemyInspectorRoot != null) _enemyInspectorRoot.SetActive(false);
        }

        public void ShowPreviewTooltipForSkill(int skillIndex)
        {
            if (skillIndex < 0 || skillIndex >= MaxSkillOrbs || _skillOrbs[skillIndex] == null) return;
            SkillInstance sk = _skillOrbs[skillIndex].BoundSkill;
            if (sk == null) return;

            string slotTag = sk.Slot == SkillSlotType.BasicAttack
                ? "Đòn cơ bản"
                : (sk.Slot == SkillSlotType.Ultimate ? "Tuyệt kỹ" : "Kỹ năng");
            string catBadge = BattleUiDescriptions.GetSkillCategoryRichBadgeVi(sk);
            string costTag = sk.CurrentCooldown > 0
                ? $"<color=#FF7070>Đang hồi: {sk.CurrentCooldown} lượt</color>"
                : $"<color=#FFD144>Năng lượng: {sk.EnergyCost}   •   Hồi chiêu: {sk.CooldownTurns} lượt</color>";
            ShowBattleTooltip(
                $"{sk.Name}  <color=#88CCFF>[{slotTag}]</color> {catBadge}",
                costTag,
                BattleUiDescriptions.GetSkillDescriptionVi(sk),
                new Vector2(1902f, 212f),
                new Vector2(1f, 0f),
                UiIconCatalog.GetCombatSkillIcon(sk),
                GetOrbEffectColor(sk));
        }

        private void ShowSkillModeTooltip(int skillIndex)
        {
            if (skillIndex < 0 || skillIndex >= MaxSkillOrbs || _skillOrbs[skillIndex] == null) return;
            SkillInstance sk = _skillOrbs[skillIndex].BoundSkill;
            if (sk == null) return;

            ShowBattleTooltip(
                $"Chế độ: {sk.Name}",
                "<color=#88CCFF>Nhấp nhãn để đổi vòng (AUTO → SEMI → MAN)</color>",
                BattleUiDescriptions.GetSkillControlModeHintVi(sk.ControlMode),
                new Vector2(1902f, 212f),
                new Vector2(1f, 0f),
                UiIconCatalog.GetCombatSkillIcon(sk),
                UguiThemeFactory.AllyCyan);
        }

        private void ShowRelicTooltip(int relicIdx)
        {
            if (_relicStatsCardRoot != null && _relicStatsCardRoot.activeSelf) return;
            if (relicIdx < 0 || relicIdx >= MaxRelicTraySlots || _relicTraySlots[relicIdx] == null) return;
            RelicType r = _relicTraySlots[relicIdx].BoundRelic;
            if (r == RelicType.None) return;

            RewardTier tier = RelicTierCatalog.GetTier(r);
            string title = BattleUiDescriptions.GetRelicTitle(r);
            string tierHex = BattleUiDescriptions.GetRewardTierHex(tier);
            string sub = $"<color={tierHex}>Di vật {BattleUiDescriptions.GetRewardTierLabelVi(tier)}</color> • Nhấn để xem thống kê trận";
            Color accent = BattleUiDescriptions.GetRewardTierColor(tier);
            ShowBattleTooltip(
                title,
                sub,
                BattleUiDescriptions.GetRelicDescriptionVi(r),
                new Vector2(18f, 822f),
                new Vector2(0f, 1f),
                UiIconCatalog.GetRelicIcon(r),
                accent);
        }

        private void ShowTopRightTooltip(string title, string body)
        {
            ShowBattleTooltip(title, string.Empty, body, new Vector2(1902f, 998f), new Vector2(1f, 1f), null, UguiThemeFactory.AllyCyan);
        }

        private void ShowBattleTooltip(
            string title,
            string subtitle,
            string body,
            Vector2 anchoredPos,
            Vector2 pivot,
            Sprite icon = null,
            Color? accentColor = null)
        {
            if (_battleTooltipRoot == null || _battleTooltipRect == null) return;

            Color accent = accentColor ?? UguiThemeFactory.AccentGold;
            if (_battleTooltipOutline != null) _battleTooltipOutline.color = accent;
            if (_battleTooltipAccentBar != null) _battleTooltipAccentBar.color = accent;

            bool hasIcon = icon != null && _battleTooltipIconBox != null && _battleTooltipIcon != null;
            if (_battleTooltipIconBox != null)
            {
                _battleTooltipIconBox.SetActive(hasIcon);
            }
            if (hasIcon)
            {
                _battleTooltipIcon.sprite = icon;
            }

            float textLeft = hasIcon ? 78f : 20f;
            bool hasSub = !string.IsNullOrEmpty(subtitle);
            if (_battleTooltipTitleText != null)
            {
                _battleTooltipTitleText.text = title ?? string.Empty;
                RectTransform ttRt = _battleTooltipTitleText.rectTransform;
                ttRt.offsetMin = new Vector2(textLeft, hasSub ? -42f : -46f);
                ttRt.offsetMax = new Vector2(-18f, -12f);
            }
            if (_battleTooltipSubText != null)
            {
                _battleTooltipSubText.gameObject.SetActive(hasSub);
                _battleTooltipSubText.text = subtitle ?? string.Empty;
                RectTransform tsRt = _battleTooltipSubText.rectTransform;
                tsRt.offsetMin = new Vector2(textLeft, -66f);
                tsRt.offsetMax = new Vector2(-18f, -42f);
            }

            float dividerY = (hasSub || hasIcon) ? -74f : -54f;
            if (_battleTooltipDividerRect != null)
            {
                _battleTooltipDividerRect.offsetMin = new Vector2(18f, dividerY);
                _battleTooltipDividerRect.offsetMax = new Vector2(-18f, dividerY + 1.5f);
            }
            if (_battleTooltipBodyText != null)
            {
                _battleTooltipBodyText.text = body ?? string.Empty;
                RectTransform tbRt = _battleTooltipBodyText.rectTransform;
                tbRt.offsetMin = new Vector2(20f, 14f);
                tbRt.offsetMax = new Vector2(-18f, dividerY - 8f);
            }

            _battleTooltipRect.sizeDelta = new Vector2(510f, hasSub || hasIcon ? 194f : 148f);
            _battleTooltipRect.pivot = pivot;
            _battleTooltipRect.anchoredPosition = anchoredPos;
            _battleTooltipRoot.transform.SetAsLastSibling();
            _battleTooltipRoot.SetActive(true);
        }

        private void HideBattleTooltip()
        {
            if (_battleTooltipRoot != null)
            {
                _battleTooltipRoot.SetActive(false);
            }
        }

        private static void TryAssignStatusIcon(UnityEngine.UI.Image[] slots, ref int index, bool condition, string iconKey)
        {
            if (!condition || slots == null || index >= slots.Length) return;
            Sprite sp = UiIconCatalog.GetStatusIcon(iconKey);
            if (sp == null) return;
            UnityEngine.UI.Image img = slots[index++];
            if (img != null)
            {
                img.sprite = sp;
                img.gameObject.SetActive(true);
            }
        }

        private static UnityEngine.UI.Image AttachIconToTopButton(UnityEngine.UI.Button btn, Sprite iconSprite, float size, bool centerOnly, float leftInset = 8f)
        {
            if (btn == null || iconSprite == null) return null;
            RectTransform icRt = UguiThemeFactory.CreateRect("BtnIcon", btn.transform);
            UnityEngine.UI.Image icImg = icRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            icImg.sprite = iconSprite;
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;

            if (centerOnly)
            {
                icRt.anchorMin = new Vector2(0.5f, 0.5f);
                icRt.anchorMax = new Vector2(0.5f, 0.5f);
                icRt.pivot = new Vector2(0.5f, 0.5f);
                icRt.sizeDelta = new Vector2(size, size);
                icRt.anchoredPosition = Vector2.zero;
                return icImg;
            }

            icRt.anchorMin = new Vector2(0f, 0.5f);
            icRt.anchorMax = new Vector2(0f, 0.5f);
            icRt.pivot = new Vector2(0f, 0.5f);
            icRt.sizeDelta = new Vector2(size, size);
            icRt.anchoredPosition = new Vector2(leftInset, 0f);

            TextMeshProUGUI lbl = btn.GetComponentInChildren<TextMeshProUGUI>();
            if (lbl != null)
            {
                lbl.alignment = TextAlignmentOptions.Center;
                RectTransform lRt = lbl.rectTransform;
                lRt.offsetMin = new Vector2(leftInset + 22f, 2f);
                lRt.offsetMax = new Vector2(-6f, -2f);
            }
            return icImg;
        }

        private void ShowOrbHint(string message)
        {
            _transientHint = message;
            _transientHintTimer = 2.6f;
            if (_orbStatusHintText != null)
            {
                _orbStatusHintText.text = _transientHint;
                _orbStatusHintText.gameObject.SetActive(true);
            }
        }

        private void PlayClickSfx()
        {
            if (sandboxController != null && sandboxController.AudioManager != null)
            {
                sandboxController.AudioManager.PlayUiClick();
            }
        }

        private static UnitState FindUnitById(BattleState state, string id)
        {
            if (state == null || string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < state.Units.Count; i++)
            {
                UnitState u = state.Units[i];
                if (u != null && u.InstanceId == id)
                {
                    return u;
                }
            }
            return null;
        }

        private static UnityEngine.UI.Button CreateControlButton(string name, Transform parent, string label, float width, int fontSize)
        {
            UnityEngine.UI.Button btn = UguiThemeFactory.CreateTmpButton(name, parent, label, new Color(0.30f, 0.40f, 0.54f, 1f), fontSize);
            RectTransform rt = btn.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(width, 48f);
            return btn;
        }

        private static void CreateThresholdMarker(RectTransform parent, string name, float normalizedX)
        {
            UnityEngine.UI.Image line = UguiThemeFactory.CreatePanel(name, parent, UguiThemeFactory.AccentGold, false);
            line.raycastTarget = false;
            RectTransform rt = line.rectTransform;
            rt.anchorMin = new Vector2(normalizedX, 0f);
            rt.anchorMax = new Vector2(normalizedX, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(2f, 0f);
            rt.anchoredPosition = Vector2.zero;
        }

        private static int CompareTurnOrder(UnitState a, UnitState b)
        {
            int spd = b.Speed.CompareTo(a.Speed);
            if (spd != 0) return spd;
            int team = ((int)a.Team).CompareTo((int)b.Team);
            if (team != 0) return team;
            return string.Compare(a.InstanceId, b.InstanceId, StringComparison.Ordinal);
        }

        private static TextMeshProUGUI CreateSummaryStatRow(
            RectTransform parent,
            string rowName,
            float topY,
            Sprite icon,
            string labelText,
            Color valueColor)
        {
            RectTransform rRt = UguiThemeFactory.CreateRect(rowName, parent);
            rRt.anchorMin = new Vector2(0f, 1f);
            rRt.anchorMax = new Vector2(1f, 1f);
            rRt.pivot = new Vector2(0.5f, 1f);
            rRt.offsetMin = new Vector2(8f, topY - 24f);
            rRt.offsetMax = new Vector2(-8f, topY);

            if (icon != null)
            {
                UnityEngine.UI.Image icImg = UguiThemeFactory.CreatePanel("Icon", rRt, Color.white, false);
                icImg.sprite = icon;
                icImg.preserveAspect = true;
                icImg.raycastTarget = false;
                RectTransform icRt = icImg.rectTransform;
                icRt.anchorMin = new Vector2(0f, 0.5f);
                icRt.anchorMax = new Vector2(0f, 0.5f);
                icRt.pivot = new Vector2(0f, 0.5f);
                icRt.sizeDelta = new Vector2(18f, 18f);
                icRt.anchoredPosition = new Vector2(2f, 0f);
            }

            TextMeshProUGUI lbl = UguiThemeFactory.CreateTmpText("Lbl", rRt, labelText, 13f, UguiThemeFactory.TextMuted, TextAnchor.MiddleLeft, FontStyle.Normal);
            lbl.textWrappingMode = TextWrappingModes.NoWrap;
            lbl.overflowMode = TextOverflowModes.Truncate;
            RectTransform lRt = lbl.rectTransform;
            lRt.anchorMin = new Vector2(0f, 0f);
            lRt.anchorMax = new Vector2(0.70f, 1f);
            lRt.offsetMin = new Vector2(icon != null ? 24f : 2f, 0f);
            lRt.offsetMax = Vector2.zero;

            TextMeshProUGUI val = UguiThemeFactory.CreateTmpText("Val", rRt, "0", 15f, valueColor, TextAnchor.MiddleRight, FontStyle.Bold);
            val.textWrappingMode = TextWrappingModes.NoWrap;
            RectTransform vRt = val.rectTransform;
            vRt.anchorMin = new Vector2(0.68f, 0f);
            vRt.anchorMax = new Vector2(1f, 1f);
            vRt.offsetMin = Vector2.zero;
            vRt.offsetMax = new Vector2(-2f, 0f);
            return val;
        }

        private void PopulateFinalResultHeroPortraits()
        {
            SyncTrackedRunAndBattleStats();
            _playerUnitsBuffer.Clear();
            // Ưu tiên đọc toàn bộ đội hình Run (PlayerRoster) để luôn thống kê & tính MVP cả các thành viên đã hy sinh từ tầng trước
            if (sandboxController != null && sandboxController.CurrentRun != null && sandboxController.CurrentRun.PlayerRoster != null && sandboxController.CurrentRun.PlayerRoster.Count > 0)
            {
                List<UnitState> roster = sandboxController.CurrentRun.PlayerRoster;
                for (int i = 0; i < roster.Count; i++)
                {
                    if (roster[i] != null)
                    {
                        _playerUnitsBuffer.Add(roster[i]);
                    }
                }
            }
            else
            {
                BattleState state = sandboxController != null ? sandboxController.CurrentState : null;
                if (state != null && state.Units != null)
                {
                    for (int i = 0; i < state.Units.Count; i++)
                    {
                        UnitState u = state.Units[i];
                        if (u != null && u.Team == TeamSide.Player)
                        {
                            _playerUnitsBuffer.Add(u);
                        }
                    }
                }
            }

            int count = Mathf.Min(_playerUnitsBuffer.Count, MaxAllyCards);
            string mvpUnitId = null;
            float bestMvpScore = 0f;
            for (int i = 0; i < count; i++)
            {
                UnitState u = _playerUnitsBuffer[i];
                if (_runHeroStats.TryGetValue(u.InstanceId, out HeroRunCombatStat st))
                {
                    float score = st.DamageDealt + (st.DamageTaken * 0.65f) + (st.HealingDone * 1.15f);
                    if (score > bestMvpScore)
                    {
                        bestMvpScore = score;
                        mvpUnitId = u.InstanceId;
                    }
                }
            }

            for (int i = 0; i < MaxAllyCards; i++)
            {
                FinalResultHeroSlot hSlot = _finalHeroSlots[i];
                if (hSlot == null) continue;

                bool active = i < count;
                hSlot.Root.SetActive(active);
                if (!active) continue;

                UnitState u = _playerUnitsBuffer[i];
                bool isMvp = !string.IsNullOrEmpty(mvpUnitId) && u.InstanceId == mvpUnitId;
                hSlot.NameText.text = u.Name ?? u.Role.ToString();
                hSlot.NameText.color = isMvp
                    ? UguiThemeFactory.AccentGold
                    : (u.IsAlive ? UguiThemeFactory.TextPrimary : UguiThemeFactory.TextMuted);
                hSlot.Outline.color = isMvp
                    ? UguiThemeFactory.AccentGold
                    : (u.IsAlive ? GetRoleColor(u.Role) : UguiThemeFactory.EnemyCrimson);
                if (hSlot.CardBg != null)
                {
                    hSlot.CardBg.color = isMvp
                        ? new Color(0.14f, 0.12f, 0.06f, 0.98f)
                        : new Color(0.07f, 0.11f, 0.18f, 0.96f);
                }
                if (hSlot.MvpBadgeRoot != null)
                {
                    hSlot.MvpBadgeRoot.SetActive(isMvp);
                }
                hSlot.KoBadgeRoot.SetActive(!u.IsAlive);

                HeroRunCombatStat stat;
                _runHeroStats.TryGetValue(u.InstanceId, out stat);
                if (hSlot.DmgValueText != null) hSlot.DmgValueText.text = (stat != null ? stat.DamageDealt : 0).ToString();
                if (hSlot.TakenValueText != null) hSlot.TakenValueText.text = (stat != null ? stat.DamageTaken : 0).ToString();
                if (hSlot.HealValueText != null) hSlot.HealValueText.text = (stat != null ? stat.HealingDone : 0).ToString();

                if (UnitSpriteAnimationSet.TryGetPortrait(u, out Sprite portrait))
                {
                    hSlot.PortraitIcon.sprite = portrait;
                    hSlot.PortraitIcon.color = u.IsAlive ? Color.white : new Color(0.45f, 0.45f, 0.48f, 0.78f);
                    hSlot.PortraitIcon.gameObject.SetActive(true);
                }
                else
                {
                    hSlot.PortraitIcon.gameObject.SetActive(false);
                }
            }

            RunState run = sandboxController != null ? sandboxController.CurrentRun : null;
            List<RelicType> relics = run != null ? run.CollectedRelics : null;
            int relCount = relics != null ? Mathf.Min(relics.Count, MaxRelicTraySlots) : 0;
            if (_finalRelicRowRoot != null)
            {
                _finalRelicRowRoot.SetActive(relCount > 0);
            }
            for (int r = 0; r < MaxRelicTraySlots; r++)
            {
                if (_finalRelicIcons[r] == null) continue;
                GameObject bgObj = _finalRelicIcons[r].transform.parent.gameObject;
                bool relActive = r < relCount;
                bgObj.SetActive(relActive);
                if (relActive)
                {
                    _finalRelicIcons[r].sprite = UiIconCatalog.GetRelicIcon(relics[r]);
                }
            }
        }

        private static Color GetRoleColor(UnitRole role)
        {
            switch (role)
            {
                case UnitRole.Guardian: return GuardianColor;
                case UnitRole.Vanguard: return VanguardColor;
                case UnitRole.Ranger: return RangerColor;
                case UnitRole.Mage: return MageColor;
                case UnitRole.Medic: return MedicColor;
                default: return GuardianColor;
            }
        }

        private static string GetRoleCode(UnitRole role)
        {
            switch (role)
            {
                case UnitRole.Guardian: return "GRD";
                case UnitRole.Vanguard: return "VNG";
                case UnitRole.Ranger: return "RNG";
                case UnitRole.Mage: return "MAG";
                case UnitRole.Medic: return "MED";
                default: return "UNT";
            }
        }

        private static string FormatBiomeLabel(BiomeType biome)
        {
            return BattleUiDescriptions.GetBiomeLabelVi(biome);
        }

        private static string FormatSquadStrategyLabel(SquadStrategyType strategy)
        {
            switch (strategy)
            {
                case SquadStrategyType.Balanced: return "Cân Bằng";
                case SquadStrategyType.DirectAssault: return "Đánh Thẳng";
                case SquadStrategyType.BacklineDive: return "Đánh Hàng Sau";
                case SquadStrategyType.FocusFire: return "Dồn Sát Thương";
                case SquadStrategyType.ProtectBackline: return "Giữ Hàng Sau";
                case SquadStrategyType.AntiHeal: return "Cắt Hồi Máu";
                case SquadStrategyType.Attrition: return "Đánh Bào Mòn";
                case SquadStrategyType.Defensive: return "Phòng Thủ";
                default: return strategy.ToString();
            }
        }

        private static string FormatWorldModifierLabel(WorldModifierType modifier)
        {
            switch (modifier)
            {
                case WorldModifierType.AcidRain: return "Mưa Axit";
                case WorldModifierType.BloodMoon: return "Trăng Máu";
                case WorldModifierType.NoHealing: return "Cấm Hồi Máu";
                default: return modifier.ToString();
            }
        }

        private static string GetSkillSlotCode(SkillSlotType slot)
        {
            switch (slot)
            {
                case SkillSlotType.BasicAttack: return "ATK";
                case SkillSlotType.Skill1: return "S1";
                case SkillSlotType.Skill2: return "S2";
                case SkillSlotType.Ultimate: return "ULT";
                default: return "SKL";
            }
        }

        private static Color GetOrbEffectColor(SkillInstance skill)
        {
            if (skill != null &&
                (skill.SkillId == "p_m_s1" ||
                 (!string.IsNullOrEmpty(skill.Name) && skill.Name.IndexOf("Frost", StringComparison.OrdinalIgnoreCase) >= 0)))
            {
                return OrbFrostColor;
            }
            return GetOrbEffectColor(skill != null ? skill.EffectType : SkillEffectType.Damage);
        }

        private static Color GetOrbEffectColor(SkillEffectType effectType)
        {
            switch (effectType)
            {
                case SkillEffectType.Heal:
                    return OrbHealColor;
                case SkillEffectType.Shield:
                case SkillEffectType.ProtectAlly:
                    return OrbShieldColor;
                case SkillEffectType.Stun:
                    return OrbStunColor;
                case SkillEffectType.Mark:
                    return OrbMarkColor;
                default:
                    return OrbDamageColor;
            }
        }

        private static void SetButtonColor(UnityEngine.UI.Button button, Color normalColor)
        {
            if (button == null) return;
            UnityEngine.UI.ColorBlock colors = button.colors;
            colors.normalColor = normalColor;
            colors.highlightedColor = Color.Lerp(normalColor, Color.white, 0.18f);
            colors.pressedColor = Color.Lerp(normalColor, Color.black, 0.22f);
            colors.selectedColor = normalColor;
            colors.disabledColor = new Color(
                normalColor.r * 0.45f,
                normalColor.g * 0.45f,
                normalColor.b * 0.45f,
                normalColor.a * 0.6f);
            button.colors = colors;
        }

        private static void UnbindButton(UnityEngine.UI.Button button)
        {
            if (button != null)
            {
                button.onClick.RemoveAllListeners();
            }
        }

        private static Sprite _skillGlowRingSprite;

        private static Sprite GetOrCreateSkillGlowRingSprite()
        {
            if (_skillGlowRingSprite != null) return _skillGlowRingSprite;

            const int sz = 64;
            Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.name = "SkillIconGlowRingTex";
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color32[] pixels = new Color32[sz * sz];
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    // Crisp bright luminous ring peaking around r=0.84 (just outside the 50x50 icon) with soft outer halo
                    float ring = Mathf.Exp(-Mathf.Pow((r - 0.84f) / 0.13f, 2f));
                    float alpha = r > 1.0f ? 0f : Mathf.Clamp01(ring);
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * sz + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);

            _skillGlowRingSprite = Sprite.Create(tex, new Rect(0f, 0f, sz, sz), new Vector2(0.5f, 0.5f), 100f);
            _skillGlowRingSprite.name = "SkillIconGlowRingSprite";
            return _skillGlowRingSprite;
        }

        private static void StretchFull(RectTransform rt, float horizontalPadding, float verticalPadding)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(horizontalPadding, verticalPadding);
            rt.offsetMax = new Vector2(-horizontalPadding, -verticalPadding);
        }
    }
}
