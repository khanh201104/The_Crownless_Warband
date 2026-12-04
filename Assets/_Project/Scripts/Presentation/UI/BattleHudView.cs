using System;
using System.Collections.Generic;
using CrownlessWarband.Core.Battle;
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
            public TextMeshProUGUI StatusBadgeText;
            public GameObject StatusBadgeRoot;
            public RectTransform HpFillRect;
            public RectTransform ShieldFillRect;
            public RectTransform EnergyFillRect;
            public TextMeshProUGUI HpValueText;

            public string BoundUnitId;
            public int CachedHp = -1;
            public int CachedMaxHp = -1;
            public int CachedShield = -1;
            public int CachedEnergy = -1;
            public int CachedMaxEnergy = -1;
            public bool CachedAlive = true;
            public int CachedHighlightState = -1; // 0=normal, 1=focused, 2=acting, 3=dead
            public int CachedBadgeState = -1;     // 0=none, 1=stun, 2=prot
            public UnitRole CachedRole = (UnitRole)(-1);
            public string CachedName;
            public bool PortraitApplied;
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

        private sealed class FinalResultHeroSlot
        {
            public GameObject Root;
            public UnityEngine.UI.Image Outline;
            public UnityEngine.UI.Image PortraitIcon;
            public TextMeshProUGUI NameText;
            public GameObject KoBadgeRoot;
        }

        private sealed class SkillOrbSlot
        {
            public GameObject Root;
            public GameObject ModePillRoot;
            public UnityEngine.UI.Button ModePillButton;
            public TextMeshProUGUI ModePillText;
            public GameObject ManualReadyRing;
            public UnityEngine.UI.Button OrbButton;
            public TextMeshProUGUI OrbCodeText;
            public TextMeshProUGUI OrbCostText;

            public string BoundUnitId;
            public SkillInstance BoundSkill;
            public SkillControlMode CachedMode = (SkillControlMode)(-1);
            public int CachedCost = -1;
            public int CachedCooldown = -1;
            public bool CachedReady = true;
            public bool CachedManualReady;
            public SkillSlotType CachedSlotType = (SkillSlotType)(-1);
            public SkillEffectType CachedEffectType = (SkillEffectType)(-1);
        }

        [SerializeField] private BattleSandboxController sandboxController;
        [SerializeField] private BattlefieldGridView gridView;
        [SerializeField] private CombatEventPresenter eventPresenter;
        [SerializeField] private MainMenuAndSettingsView mainMenuAndSettingsView;
        [SerializeField] private BattleModalsView modalsView;

        private Canvas _hudCanvas;

        // Top-Left Status Badge
        private TextMeshProUGUI _statusLine1Text;
        private TextMeshProUGUI _statusLine2Text;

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
        private UnityEngine.UI.Button _settingsButton;

        // Bottom-Left Ally Cards
        private readonly AllyCardSlot[] _allyCards = new AllyCardSlot[MaxAllyCards];
        private readonly List<UnitState> _playerUnitsBuffer = new List<UnitState>(8);

        // Bottom-Right Skill Orbs & Turn Action
        private TextMeshProUGUI _focusedAllyLabel;
        private UnityEngine.UI.Button _policyButton;
        private TextMeshProUGUI _orbStatusHintText;
        private readonly SkillOrbSlot[] _skillOrbs = new SkillOrbSlot[MaxSkillOrbs];
        private UnityEngine.UI.Button _runTurnButton;
        private TextMeshProUGUI _runTurnButtonText;
        private UnityEngine.UI.Image _runTurnOutline;

        // Center Victory & Defeat Modals (separated)
        private GameObject _victoryModalRoot;
        private TextMeshProUGUI _victoryTitleText;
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
        private TextMeshProUGUI _finalGameOverDescText;
        private UnityEngine.UI.Button _finalPlayAgainButton;
        private UnityEngine.UI.Button _finalMainMenuButton;
        private BattleState _lastObservedBattleState;
        private int _finalEndModalState; // 0 = Không mở, 1 = Modal Chiến Thắng Trò Chơi, 2 = Modal Thua Trò Chơi

        // Selection & Status state
        private string _focusedAllyId;
        private string _lastSeenGridSelectedId;
        private string _transientHint;
        private float _transientHintTimer;

        // Cached values for zero-GC Update()
        private MissionType _cachedMission = (MissionType)(-1);
        private int _cachedStatusTurn = -1;
        private int _cachedSurvivalTarget = -1;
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
        private bool _actionBtnInitialized;
        private bool _cachedActionBtnPaused;
        private bool _cachedActionBtnInitialPrep;
        private bool _cachedRunTurnInteractable = true;
        private string _cachedFocusedLabelName;

        private static readonly Color GuardianColor = new Color(0.145f, 0.388f, 0.922f, 1f);
        private static readonly Color VanguardColor = new Color(0.918f, 0.345f, 0.047f, 1f);
        private static readonly Color RangerColor = new Color(0.086f, 0.639f, 0.290f, 1f);
        private static readonly Color MageColor = new Color(0.576f, 0.200f, 0.918f, 1f);
        private static readonly Color MedicColor = new Color(0.051f, 0.580f, 0.533f, 1f);

        private static readonly Color OrbDamageColor = new Color(0.86f, 0.30f, 0.16f, 1f);
        private static readonly Color OrbHealColor = new Color(0.14f, 0.65f, 0.36f, 1f);
        private static readonly Color OrbShieldColor = new Color(0.18f, 0.48f, 0.85f, 1f);
        private static readonly Color OrbStunColor = new Color(0.56f, 0.24f, 0.78f, 1f);
        private static readonly Color OrbMarkColor = new Color(0.76f, 0.54f, 0.12f, 1f);

        private static readonly Color ActionNormalColor = new Color(0.11f, 0.46f, 0.58f, 1f);
        private static readonly Color PauseActiveColor = new Color(0.68f, 0.46f, 0.06f, 1f);

        private void Awake()
        {
            EnsureReferences();
            BuildHudCanvas();
            _hudCanvas.gameObject.SetActive(false);
        }

        private void Update()
        {
            EnsureReferences();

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
                if (_finalEndModalState != 0)
                {
                    _finalEndModalState = 0;
                    if (_finalGameOverModalRoot != null)
                    {
                        _finalGameOverModalRoot.SetActive(false);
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
                    sandboxController.IsFinalGameOverModalOpen = false;
                }
            }

            UpdateTopLeftStatus(state);
            UpdateTopCenterBannerAndBoss(state, isBattleOver, winner, isPlayingEvents);
            UpdateTopRightControls(isBattleOver, isPlayingEvents);
            UpdateBottomLeftAllyCards(state);
            UnitState focusedAlly = ResolveFocusedAlly(state);
            UpdateBottomRightSkillOrbs(state, focusedAlly, isBattleOver, isPlayingEvents);
            UpdateEndBattleOverlay(isBattleOver, winner, isPlayingEvents);
        }

        private void OnDestroy()
        {
            UnbindButton(_speedButton);
            UnbindButton(_pauseButton);
            UnbindButton(_stepButton);
            UnbindButton(_settingsButton);
            UnbindButton(_policyButton);
            UnbindButton(_runTurnButton);
            UnbindButton(_victoryClaimButton);
            UnbindButton(_endlessButton);
            UnbindButton(_defeatReturnButton);
            UnbindButton(_finalPlayAgainButton);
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

            if (_hudCanvas != null)
            {
                Destroy(_hudCanvas.gameObject);
                _hudCanvas = null;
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
            if (mainMenuAndSettingsView == null)
            {
                mainMenuAndSettingsView = FindFirstObjectByType<MainMenuAndSettingsView>();
            }
            if (modalsView == null)
            {
                modalsView = FindFirstObjectByType<BattleModalsView>();
            }
        }

        private void SyncGridSelectionToHud(BattleState state)
        {
            if (gridView == null) return;

            string gridSelected = gridView.SelectedUnitId;
            if (gridSelected == _lastSeenGridSelectedId) return;

            _lastSeenGridSelectedId = gridSelected;
            if (string.IsNullOrEmpty(gridSelected)) return;

            for (int i = 0; i < state.Units.Count; i++)
            {
                UnitState u = state.Units[i];
                if (u != null && u.InstanceId == gridSelected && u.Team == TeamSide.Player && u.IsAlive)
                {
                    _focusedAllyId = gridSelected;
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
                15f,
                UguiThemeFactory.TextMuted,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            _statusLine2Text.enableAutoSizing = true;
            _statusLine2Text.fontSizeMin = 11f;
            _statusLine2Text.fontSizeMax = 15f;
            _statusLine2Text.overflowMode = TextOverflowModes.Truncate;
            RectTransform line2Rt = _statusLine2Text.rectTransform;
            line2Rt.anchorMin = new Vector2(0f, 0f);
            line2Rt.anchorMax = new Vector2(1f, 0.5f);
            line2Rt.offsetMin = new Vector2(76f, 12f);
            line2Rt.offsetMax = new Vector2(-76f, 0f);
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

            // Turn Order Strip (Portrait chips below banner / boss bar)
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
            _turnOrderRect.sizeDelta = new Vector2(490f, 60f);
            _turnOrderRect.anchoredPosition = new Vector2(0f, -76f);

            RectTransform slotsRow = UguiThemeFactory.CreateRect("TurnOrderRow", _turnOrderRect);
            StretchFull(slotsRow, 12f, 5f);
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
                chipRt.sizeDelta = new Vector2(44f, 48f);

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
                pRt.sizeDelta = new Vector2(32f, 32f);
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
                    11f,
                    UguiThemeFactory.TextPrimary,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                RectTransform tagRt = tSlot.OrderTagText.rectTransform;
                tagRt.anchorMin = new Vector2(0f, 0f);
                tagRt.anchorMax = new Vector2(1f, 0f);
                tagRt.pivot = new Vector2(0.5f, 0f);
                tagRt.offsetMin = new Vector2(1f, 1f);
                tagRt.offsetMax = new Vector2(-1f, 14f);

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
            rowRt.sizeDelta = new Vector2(352f, 52f);
            rowRt.anchoredPosition = new Vector2(-18f, -14f);

            UnityEngine.UI.HorizontalLayoutGroup layout = rowRt.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            layout.spacing = 8f;
            layout.childAlignment = TextAnchor.MiddleRight;
            layout.childControlWidth = false;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;

            _speedButton = CreateControlButton("SpeedButton", rowRt, "1x", 74f, 17);
            _speedButtonText = _speedButton.GetComponentInChildren<TextMeshProUGUI>();
            _speedButton.onClick.AddListener(OnClickCycleSpeed);

            _pauseButton = CreateControlButton("PauseButton", rowRt, "PAUSE", 92f, 16);
            _pauseButtonText = _pauseButton.GetComponentInChildren<TextMeshProUGUI>();
            _pauseButton.onClick.AddListener(OnClickTogglePause);

            _stepButton = CreateControlButton("StepButton", rowRt, "STEP", 78f, 16);
            _stepButton.onClick.AddListener(OnClickStepEvent);

            _settingsButton = CreateControlButton("SettingsButton", rowRt, "SET", 74f, 16);
            _settingsButton.onClick.AddListener(OnClickOpenSettings);
        }

        private void BuildBottomLeftAllyCards(RectTransform root)
        {
            RectTransform containerRt = UguiThemeFactory.CreateRect("BottomLeftAllyCards", root);
            containerRt.anchorMin = new Vector2(0f, 0f);
            containerRt.anchorMax = new Vector2(0f, 0f);
            containerRt.pivot = new Vector2(0f, 0f);
            containerRt.sizeDelta = new Vector2(MaxAllyCards * 116f + (MaxAllyCards - 1) * 10f, 164f);
            containerRt.anchoredPosition = new Vector2(18f, 14f);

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

                slot.PortraitBg = UguiThemeFactory.CreatePanel("PortraitBox", cardRt, GuardianColor, true);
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
                    "StatusBadge",
                    portRt,
                    new Color(0.05f, 0.08f, 0.12f, 0.9f),
                    true);
                badgeBg.raycastTarget = false;
                RectTransform badgeRt = badgeBg.rectTransform;
                badgeRt.anchorMin = new Vector2(0f, 1f);
                badgeRt.anchorMax = new Vector2(1f, 1f);
                badgeRt.pivot = new Vector2(0.5f, 1f);
                badgeRt.sizeDelta = new Vector2(0f, 18f);
                badgeRt.anchoredPosition = new Vector2(0f, 1f);
                slot.StatusBadgeRoot = badgeBg.gameObject;

                slot.StatusBadgeText = UguiThemeFactory.CreateTmpText(
                    "BadgeText",
                    badgeRt,
                    string.Empty,
                    11f,
                    UguiThemeFactory.AccentGold,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                StretchFull(slot.StatusBadgeText.rectTransform, 2f, 0f);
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
                hpTrackRt.offsetMin = new Vector2(12f, 44f);
                hpTrackRt.offsetMax = new Vector2(-12f, 54f);

                UnityEngine.UI.Image hpFill = UguiThemeFactory.CreatePanel("HpFill", hpTrackRt, UguiThemeFactory.HpGreen, false);
                hpFill.raycastTarget = false;
                slot.HpFillRect = hpFill.rectTransform;
                slot.HpFillRect.anchorMin = Vector2.zero;
                slot.HpFillRect.anchorMax = Vector2.one;
                slot.HpFillRect.offsetMin = Vector2.zero;
                slot.HpFillRect.offsetMax = Vector2.zero;

                UnityEngine.UI.Image shieldFill = UguiThemeFactory.CreatePanel("ShieldFill", hpTrackRt, UguiThemeFactory.ShieldBlue, false);
                shieldFill.raycastTarget = false;
                slot.ShieldFillRect = shieldFill.rectTransform;
                slot.ShieldFillRect.anchorMin = new Vector2(0f, 0f);
                slot.ShieldFillRect.anchorMax = new Vector2(0f, 0.45f);
                slot.ShieldFillRect.offsetMin = Vector2.zero;
                slot.ShieldFillRect.offsetMax = Vector2.zero;

                // Energy Track + Fill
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
                energyTrackRt.offsetMin = new Vector2(12f, 32f);
                energyTrackRt.offsetMax = new Vector2(-12f, 38f);

                UnityEngine.UI.Image energyFill = UguiThemeFactory.CreatePanel("EnergyFill", energyTrackRt, UguiThemeFactory.EnergyGold, false);
                energyFill.raycastTarget = false;
                slot.EnergyFillRect = energyFill.rectTransform;
                slot.EnergyFillRect.anchorMin = Vector2.zero;
                slot.EnergyFillRect.anchorMax = Vector2.one;
                slot.EnergyFillRect.offsetMin = Vector2.zero;
                slot.EnergyFillRect.offsetMax = Vector2.zero;

                slot.HpValueText = UguiThemeFactory.CreateTmpText(
                    "HpValueText",
                    cardRt,
                    string.Empty,
                    14f,
                    UguiThemeFactory.TextPrimary,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                slot.HpValueText.enableAutoSizing = true;
                slot.HpValueText.fontSizeMin = 10f;
                slot.HpValueText.fontSizeMax = 14f;
                slot.HpValueText.overflowMode = TextOverflowModes.Truncate;
                RectTransform hpTxtRt = slot.HpValueText.rectTransform;
                hpTxtRt.anchorMin = new Vector2(0f, 0f);
                hpTxtRt.anchorMax = new Vector2(1f, 0f);
                hpTxtRt.pivot = new Vector2(0.5f, 0f);
                hpTxtRt.offsetMin = new Vector2(8f, 7f);
                hpTxtRt.offsetMax = new Vector2(-8f, 29f);

                btn.onClick.AddListener(() => OnClickAllyCard(capturedIndex));
                slot.Root.SetActive(false);
                _allyCards[i] = slot;
            }
        }

        private void BuildBottomRightSkillOrbs(RectTransform root)
        {
            RectTransform clusterRt = UguiThemeFactory.CreateRect("BottomRightSkillCluster", root);
            clusterRt.anchorMin = new Vector2(1f, 0f);
            clusterRt.anchorMax = new Vector2(1f, 0f);
            clusterRt.pivot = new Vector2(1f, 0f);
            clusterRt.sizeDelta = new Vector2(582f, 162f);
            clusterRt.anchoredPosition = new Vector2(-18f, 14f);

            _focusedAllyLabel = UguiThemeFactory.CreateTmpText(
                "FocusedAllyLabel",
                clusterRt,
                string.Empty,
                18f,
                UguiThemeFactory.AllyCyan,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            _focusedAllyLabel.enableAutoSizing = true;
            _focusedAllyLabel.fontSizeMin = 12f;
            _focusedAllyLabel.fontSizeMax = 18f;
            _focusedAllyLabel.overflowMode = TextOverflowModes.Truncate;
            RectTransform focusRt = _focusedAllyLabel.rectTransform;
            focusRt.anchorMin = new Vector2(0f, 1f);
            focusRt.anchorMax = new Vector2(0f, 1f);
            focusRt.pivot = new Vector2(0f, 1f);
            focusRt.sizeDelta = new Vector2(228f, 28f);
            focusRt.anchoredPosition = new Vector2(6f, 0f);

            _policyButton = UguiThemeFactory.CreateTmpButton(
                "PolicyButton",
                clusterRt,
                "POLICY",
                new Color(0.24f, 0.38f, 0.54f, 1f),
                14f);
            RectTransform policyRt = _policyButton.GetComponent<RectTransform>();
            policyRt.anchorMin = new Vector2(0f, 1f);
            policyRt.anchorMax = new Vector2(0f, 1f);
            policyRt.pivot = new Vector2(0f, 1f);
            policyRt.sizeDelta = new Vector2(104f, 30f);
            policyRt.anchoredPosition = new Vector2(240f, 0f);
            _policyButton.onClick.AddListener(OnClickOpenPolicy);

            _orbStatusHintText = UguiThemeFactory.CreateTmpText(
                "OrbHintText",
                clusterRt,
                string.Empty,
                14f,
                UguiThemeFactory.AccentGold,
                TextAnchor.MiddleRight,
                FontStyle.Normal);
            RectTransform hintRt = _orbStatusHintText.rectTransform;
            hintRt.anchorMin = new Vector2(0f, 1f);
            hintRt.anchorMax = new Vector2(1f, 1f);
            hintRt.pivot = new Vector2(1f, 0f);
            hintRt.offsetMin = new Vector2(0f, 4f);
            hintRt.offsetMax = new Vector2(-4f, 30f);
            _orbStatusHintText.gameObject.SetActive(false);

            // 4 Skill Orbs on the left side of Bottom-Right cluster
            for (int i = 0; i < MaxSkillOrbs; i++)
            {
                int capturedIndex = i;
                SkillOrbSlot orbSlot = new SkillOrbSlot();

                RectTransform slotRt = UguiThemeFactory.CreateRect($"SkillOrbSlot_{i}", clusterRt);
                slotRt.anchorMin = new Vector2(0f, 0f);
                slotRt.anchorMax = new Vector2(0f, 0f);
                slotRt.pivot = new Vector2(0f, 0f);
                slotRt.sizeDelta = new Vector2(84f, 118f);
                slotRt.anchoredPosition = new Vector2(i * 94f, 0f);
                orbSlot.Root = slotRt.gameObject;

                // Mode Pill above Orb (84 x 26)
                UnityEngine.UI.Button pillBtn = UguiThemeFactory.CreateTmpButton(
                    "ModePill",
                    slotRt,
                    "AUTO",
                    new Color(0.24f, 0.34f, 0.46f, 1f),
                    13f);
                RectTransform pillRt = pillBtn.GetComponent<RectTransform>();
                pillRt.anchorMin = new Vector2(0.5f, 1f);
                pillRt.anchorMax = new Vector2(0.5f, 1f);
                pillRt.pivot = new Vector2(0.5f, 1f);
                pillRt.sizeDelta = new Vector2(84f, 26f);
                pillRt.anchoredPosition = Vector2.zero;

                orbSlot.ModePillRoot = pillBtn.gameObject;
                orbSlot.ModePillButton = pillBtn;
                orbSlot.ModePillText = pillBtn.GetComponentInChildren<TextMeshProUGUI>();
                pillBtn.onClick.AddListener(() => OnClickSkillModePill(capturedIndex));

                // Circular Manual Ready Glow Ring behind Orb (92 x 92)
                RectTransform readyRingRt = UguiThemeFactory.CreateRect("ManualReadyRing", slotRt);
                readyRingRt.anchorMin = new Vector2(0.5f, 0f);
                readyRingRt.anchorMax = new Vector2(0.5f, 0f);
                readyRingRt.pivot = new Vector2(0.5f, 0f);
                readyRingRt.sizeDelta = new Vector2(92f, 92f);
                readyRingRt.anchoredPosition = new Vector2(0f, -4f);
                UnityEngine.UI.Image readyRingImg = readyRingRt.gameObject.AddComponent<UnityEngine.UI.Image>();
                readyRingImg.sprite = UguiThemeFactory.GetCircleSprite();
                readyRingImg.color = UguiThemeFactory.AccentGold;
                readyRingImg.raycastTarget = false;
                orbSlot.ManualReadyRing = readyRingRt.gameObject;
                orbSlot.ManualReadyRing.SetActive(false);

                // Circular Orb Button (84 x 84)
                UnityEngine.UI.Button orbBtn = UguiThemeFactory.CreateTmpButton(
                    "SkillOrb",
                    slotRt,
                    string.Empty,
                    OrbDamageColor,
                    18f,
                    true);
                RectTransform orbRt = orbBtn.GetComponent<RectTransform>();
                orbRt.anchorMin = new Vector2(0.5f, 0f);
                orbRt.anchorMax = new Vector2(0.5f, 0f);
                orbRt.pivot = new Vector2(0.5f, 0f);
                orbRt.sizeDelta = new Vector2(84f, 84f);
                orbRt.anchoredPosition = Vector2.zero;

                orbSlot.OrbButton = orbBtn;

                // Two crisp texts inside Orb (skill code & cost/CD)
                TextMeshProUGUI defaultLabel = orbBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (defaultLabel != null)
                {
                    defaultLabel.gameObject.SetActive(false);
                }

                orbSlot.OrbCodeText = UguiThemeFactory.CreateTmpText(
                    "CodeText",
                    orbRt,
                    "ATK",
                    18f,
                    UguiThemeFactory.TextPrimary,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                RectTransform codeRt = orbSlot.OrbCodeText.rectTransform;
                codeRt.anchorMin = new Vector2(0f, 0.42f);
                codeRt.anchorMax = new Vector2(1f, 0.90f);
                codeRt.offsetMin = Vector2.zero;
                codeRt.offsetMax = Vector2.zero;

                orbSlot.OrbCostText = UguiThemeFactory.CreateTmpText(
                    "CostText",
                    orbRt,
                    "E:0",
                    13f,
                    UguiThemeFactory.EnergyGold,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                RectTransform costRt = orbSlot.OrbCostText.rectTransform;
                costRt.anchorMin = new Vector2(0f, 0.12f);
                costRt.anchorMax = new Vector2(1f, 0.46f);
                costRt.offsetMin = Vector2.zero;
                costRt.offsetMax = Vector2.zero;

                orbBtn.onClick.AddListener(() => OnClickSkillOrb(capturedIndex));
                orbSlot.Root.SetActive(false);
                _skillOrbs[i] = orbSlot;
            }

            // Main Action Button on the far right (164 x 88): Start / Pause / Resume [SPACE]
            _runTurnButton = UguiThemeFactory.CreateThemedButton(
                "RunTurnButton",
                clusterRt,
                "TẠM DỪNG\n[SPACE]",
                UguiThemeFactory.GetGoldButtonSprite(),
                Color.white,
                18f);
            _runTurnOutline = UguiThemeFactory.CreateOutlineFrame("Outline", _runTurnButton.transform, new Color(1f, 1f, 1f, 0f));
            _runTurnButtonText = _runTurnButton.GetComponentInChildren<TextMeshProUGUI>();
            RectTransform runRt = _runTurnButton.GetComponent<RectTransform>();
            runRt.anchorMin = new Vector2(1f, 0f);
            runRt.anchorMax = new Vector2(1f, 0f);
            runRt.pivot = new Vector2(1f, 0f);
            runRt.sizeDelta = new Vector2(164f, 88f);
            runRt.anchoredPosition = Vector2.zero;
            _runTurnButton.onClick.AddListener(OnClickRunTurn);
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
            vRt.sizeDelta = new Vector2(680f, 204f);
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
            vTitleRt.offsetMin = new Vector2(28f, -66f);
            vTitleRt.offsetMax = new Vector2(-28f, -24f);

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

            // Khối 3: Final Campaign Victory / Defeat Game Over Summary Modal (800 x 486)
            RectTransform finalOverlayRt = UguiThemeFactory.CreateRect("FinalGameOverModalOverlay", root);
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
            fRt.sizeDelta = new Vector2(800f, 486f);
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
            fTitleRt.offsetMin = new Vector2(34f, -80f);
            fTitleRt.offsetMax = new Vector2(-34f, -28f);

            // Warband Portraits Row on Final Result Card
            RectTransform fPortRow = UguiThemeFactory.CreateRect("FinalWarbandPortraits", fRt);
            fPortRow.anchorMin = new Vector2(0.5f, 1f);
            fPortRow.anchorMax = new Vector2(0.5f, 1f);
            fPortRow.pivot = new Vector2(0.5f, 1f);
            fPortRow.sizeDelta = new Vector2(560f, 92f);
            fPortRow.anchoredPosition = new Vector2(0f, -92f);
            UnityEngine.UI.HorizontalLayoutGroup fPortLayout = fPortRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            fPortLayout.spacing = 18f;
            fPortLayout.childAlignment = TextAnchor.MiddleCenter;
            fPortLayout.childControlWidth = false;
            fPortLayout.childControlHeight = false;
            fPortLayout.childForceExpandWidth = false;
            fPortLayout.childForceExpandHeight = false;

            for (int i = 0; i < MaxAllyCards; i++)
            {
                FinalResultHeroSlot hSlot = new FinalResultHeroSlot();
                RectTransform slotRt = UguiThemeFactory.CreateRect($"ResultHero_{i}", fPortRow);
                slotRt.sizeDelta = new Vector2(76f, 90f);
                hSlot.Root = slotRt.gameObject;

                UnityEngine.UI.Image frameBg = UguiThemeFactory.CreatePanel("Frame", slotRt, UguiThemeFactory.PanelBgSoft, true);
                frameBg.raycastTarget = false;
                RectTransform frameRt = frameBg.rectTransform;
                frameRt.anchorMin = new Vector2(0.5f, 1f);
                frameRt.anchorMax = new Vector2(0.5f, 1f);
                frameRt.pivot = new Vector2(0.5f, 1f);
                frameRt.sizeDelta = new Vector2(64f, 64f);
                frameRt.anchoredPosition = Vector2.zero;
                hSlot.Outline = UguiThemeFactory.CreateOutlineFrame("Outline", frameRt, UguiThemeFactory.AllyCyan);

                UnityEngine.UI.Image portImg = UguiThemeFactory.CreatePanel("Portrait", frameRt, Color.white, false);
                portImg.raycastTarget = false;
                portImg.preserveAspect = true;
                StretchFull(portImg.rectTransform, 2f, 2f);
                hSlot.PortraitIcon = portImg;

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
                    14f,
                    UguiThemeFactory.TextPrimary,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                hSlot.NameText.enableAutoSizing = true;
                hSlot.NameText.fontSizeMin = 10f;
                hSlot.NameText.fontSizeMax = 14f;
                hSlot.NameText.overflowMode = TextOverflowModes.Truncate;
                RectTransform hNameRt = hSlot.NameText.rectTransform;
                hNameRt.anchorMin = new Vector2(0f, 0f);
                hNameRt.anchorMax = new Vector2(1f, 0f);
                hNameRt.pivot = new Vector2(0.5f, 0f);
                hNameRt.offsetMin = new Vector2(0f, 0f);
                hNameRt.offsetMax = new Vector2(0f, 24f);

                hSlot.Root.SetActive(false);
                _finalHeroSlots[i] = hSlot;
            }

            _finalGameOverDescText = UguiThemeFactory.CreateTmpText(
                "FinalGameOverDesc",
                fRt,
                string.Empty,
                18f,
                UguiThemeFactory.TextPrimary,
                TextAnchor.MiddleCenter,
                FontStyle.Normal);
            RectTransform fDescRt = _finalGameOverDescText.rectTransform;
            fDescRt.anchorMin = new Vector2(0f, 0f);
            fDescRt.anchorMax = new Vector2(1f, 1f);
            fDescRt.offsetMin = new Vector2(44f, 126f);
            fDescRt.offsetMax = new Vector2(-44f, -196f);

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
                20f);
            _finalPlayAgainButton.onClick.AddListener(OnClickFinalPlayAgain);

            _finalMainMenuButton = UguiThemeFactory.CreateTmpButton(
                "FinalMainMenuButton",
                fBtnRow,
                "VỀ MAIN MENU",
                new Color(0.24f, 0.36f, 0.52f, 1f),
                19f);
            _finalMainMenuButton.onClick.AddListener(OnClickFinalReturnMainMenu);
            _finalGameOverModalRoot.SetActive(false);
        }

        private void UpdateTopLeftStatus(BattleState state)
        {
            RunState run = sandboxController.CurrentRun;
            int floor = run != null ? run.CurrentFloor : 1;
            int relicCount = state.ActiveRelics != null ? state.ActiveRelics.Count : 0;

            bool line1Dirty = _cachedMission != state.Mission ||
                              _cachedFloor != floor ||
                              _cachedBiome != state.ActiveBiome ||
                              (state.Mission == MissionType.Survival &&
                               (_cachedStatusTurn != state.CurrentTurn || _cachedSurvivalTarget != state.SurvivalTargetTurns));

            if (line1Dirty && _statusLine1Text != null)
            {
                _cachedMission = state.Mission;
                _cachedFloor = floor;
                _cachedBiome = state.ActiveBiome;
                _cachedStatusTurn = state.CurrentTurn;
                _cachedSurvivalTarget = state.SurvivalTargetTurns;

                string missionLabel;
                switch (state.Mission)
                {
                    case MissionType.Survival:
                        missionLabel = $"SURVIVAL {state.CurrentTurn}/{state.SurvivalTargetTurns}";
                        break;
                    case MissionType.Elimination:
                        missionLabel = "ELIMINATION VIP";
                        break;
                    default:
                        missionLabel = "ASSAULT";
                        break;
                }

                _statusLine1Text.text = $"{missionLabel}  |  Floor {floor}  •  {state.ActiveBiome}";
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
                    ? $"Mod: {state.ActiveModifier}  |  "
                    : string.Empty;
                _statusLine2Text.text = $"{modPrefix}Relics: {relicCount}  |  AI: {state.PlayerSquadStrategy} / {state.EnemySquadStrategy}";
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
                        _turnBannerText.text = "VICTORY!";
                        _turnBannerText.color = UguiThemeFactory.HpGreen;
                        if (_turnBannerOutline != null) _turnBannerOutline.color = UguiThemeFactory.HpGreen;
                    }
                    else
                    {
                        _turnBannerText.text = "DEFEAT";
                        _turnBannerText.color = UguiThemeFactory.EnemyCrimson;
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

                bool bossDirty = _cachedBossHp != boss.CurrentHP ||
                                 _cachedBossMaxHp != boss.MaxHP ||
                                 _cachedBossPhase != boss.BossPhase ||
                                 _cachedBossName != boss.Name;
                if (bossDirty)
                {
                    _cachedBossHp = boss.CurrentHP;
                    _cachedBossMaxHp = boss.MaxHP;
                    _cachedBossPhase = boss.BossPhase;
                    _cachedBossName = boss.Name;

                    float ratio = boss.MaxHP > 0 ? Mathf.Clamp01((float)boss.CurrentHP / boss.MaxHP) : 0f;
                    if (_bossHpFillRect != null)
                    {
                        _bossHpFillRect.anchorMax = new Vector2(ratio, 1f);
                    }
                    if (_bossHpText != null)
                    {
                        _bossHpText.text = $"{boss.Name}  |  PHASE {boss.BossPhase} ({boss.CurrentHP}/{boss.MaxHP})";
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
                if (u != null && u.IsAlive)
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
                float stripWidth = Mathf.Max(180f, count * 44f + Mathf.Max(0, count - 1) * 6f + 26f);
                _turnOrderRect.sizeDelta = new Vector2(stripWidth, 60f);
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
                    slot.OrderTagText.text = isActing ? "ACT" : $"{u.Speed}";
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
            bool pauseInteractable = !battleSettled;
            bool stepInteractable = isPlayingEvents && !battleSettled;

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

            _topControlsInitialized = true;
        }

        private void UpdateBottomLeftAllyCards(BattleState state)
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

                if (slot.CachedName != u.Name)
                {
                    slot.CachedName = u.Name;
                    slot.NameText.text = u.Name ?? string.Empty;
                }

                if (!slot.PortraitApplied || slot.CachedRole != u.Role || slot.CachedAlive != u.IsAlive)
                {
                    slot.CachedRole = u.Role;
                    slot.PortraitBg.color = u.IsAlive
                        ? GetRoleColor(u.Role)
                        : new Color(0.28f, 0.30f, 0.34f, 0.7f);

                    if (slot.PortraitIcon != null && UnitSpriteAnimationSet.TryGetPortrait(u, out Sprite portrait))
                    {
                        slot.PortraitIcon.sprite = portrait;
                        slot.PortraitIcon.color = u.IsAlive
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

                int badgeState = u.IsStunned ? 1 : (!string.IsNullOrEmpty(u.ProtectingAllyId) ? 2 : 0);
                if (slot.CachedBadgeState != badgeState)
                {
                    slot.CachedBadgeState = badgeState;
                    if (badgeState == 1)
                    {
                        slot.StatusBadgeRoot.SetActive(true);
                        slot.StatusBadgeText.text = "[STUN]";
                        slot.StatusBadgeText.color = UguiThemeFactory.EnemyCrimson;
                    }
                    else if (badgeState == 2)
                    {
                        slot.StatusBadgeRoot.SetActive(true);
                        slot.StatusBadgeText.text = "[PROT]";
                        slot.StatusBadgeText.color = UguiThemeFactory.AllyCyan;
                    }
                    else
                    {
                        slot.StatusBadgeRoot.SetActive(false);
                    }
                }

                int highlightState;
                if (!u.IsAlive)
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

                if (slot.CachedHighlightState != highlightState || slot.CachedAlive != u.IsAlive)
                {
                    slot.CachedHighlightState = highlightState;
                    slot.CachedAlive = u.IsAlive;

                    switch (highlightState)
                    {
                        case 3:
                            slot.BorderOutline.color = new Color(0.35f, 0.38f, 0.42f, 0.55f);
                            SetButtonColor(slot.SelectButton, new Color(0.42f, 0.44f, 0.48f, 0.72f));
                            break;
                        case 2:
                            slot.BorderOutline.color = UguiThemeFactory.AccentGold;
                            SetButtonColor(slot.SelectButton, Color.white);
                            break;
                        case 1:
                            slot.BorderOutline.color = UguiThemeFactory.AllyCyan;
                            SetButtonColor(slot.SelectButton, Color.white);
                            break;
                        default:
                            slot.BorderOutline.color = new Color(1f, 1f, 1f, 0f);
                            SetButtonColor(slot.SelectButton, Color.white);
                            break;
                    }
                }

                bool barsDirty = slot.CachedHp != u.CurrentHP ||
                                 slot.CachedMaxHp != u.MaxHP ||
                                 slot.CachedShield != u.Shield;
                if (barsDirty)
                {
                    slot.CachedHp = u.CurrentHP;
                    slot.CachedMaxHp = u.MaxHP;
                    slot.CachedShield = u.Shield;

                    float hpRatio = u.MaxHP > 0 ? Mathf.Clamp01((float)u.CurrentHP / u.MaxHP) : 0f;
                    float shieldRatio = (u.MaxHP > 0 && u.Shield > 0) ? Mathf.Clamp01((float)u.Shield / u.MaxHP) : 0f;

                    slot.HpFillRect.anchorMax = new Vector2(hpRatio, 1f);
                    slot.ShieldFillRect.anchorMax = new Vector2(shieldRatio, 0.45f);
                    slot.HpValueText.text = u.Shield > 0
                        ? $"{u.CurrentHP}/{u.MaxHP} (+{u.Shield})"
                        : $"{u.CurrentHP}/{u.MaxHP}";
                }

                if (slot.CachedEnergy != u.CurrentEnergy || slot.CachedMaxEnergy != u.MaxEnergy)
                {
                    slot.CachedEnergy = u.CurrentEnergy;
                    slot.CachedMaxEnergy = u.MaxEnergy;
                    float energyRatio = u.MaxEnergy > 0 ? Mathf.Clamp01((float)u.CurrentEnergy / u.MaxEnergy) : 0f;
                    slot.EnergyFillRect.anchorMax = new Vector2(energyRatio, 1f);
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
            string unitName = unit != null ? unit.Name : "Không có";
            if (_cachedFocusedLabelName != unitName && _focusedAllyLabel != null)
            {
                _cachedFocusedLabelName = unitName;
                _focusedAllyLabel.text = $"Đang xem: {unitName}";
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

                if (orbSlot.CachedSlotType != sk.Slot)
                {
                    orbSlot.CachedSlotType = sk.Slot;
                    orbSlot.OrbCodeText.text = GetSkillSlotCode(sk.Slot);
                }

                if (orbSlot.CachedCooldown != sk.CurrentCooldown || orbSlot.CachedCost != sk.EnergyCost)
                {
                    orbSlot.CachedCooldown = sk.CurrentCooldown;
                    orbSlot.CachedCost = sk.EnergyCost;
                    orbSlot.OrbCostText.text = sk.CurrentCooldown > 0 ? $"CD:{sk.CurrentCooldown}" : $"E:{sk.EnergyCost}";
                    orbSlot.OrbCostText.color = sk.CurrentCooldown > 0
                        ? UguiThemeFactory.EnemyCrimson
                        : UguiThemeFactory.EnergyGold;
                }

                bool ready = unit.IsAlive && !unit.IsStunned && sk.IsReady(unit.CurrentEnergy);
                bool isManualReady = !isBattleOver &&
                                     !isPlayingEvents &&
                                     state.CurrentPhase == TurnPhase.Planning &&
                                     sk.ControlMode == SkillControlMode.Manual &&
                                     ready;

                if (orbSlot.ManualReadyRing != null && orbSlot.CachedManualReady != isManualReady)
                {
                    orbSlot.CachedManualReady = isManualReady;
                    orbSlot.ManualReadyRing.SetActive(isManualReady);
                }

                if (orbSlot.CachedEffectType != sk.EffectType || orbSlot.CachedReady != ready)
                {
                    orbSlot.CachedEffectType = sk.EffectType;
                    orbSlot.CachedReady = ready;
                    Color baseColor = GetOrbEffectColor(sk.EffectType);
                    if (!ready)
                    {
                        baseColor = new Color(baseColor.r * 0.42f, baseColor.g * 0.42f, baseColor.b * 0.42f, 0.85f);
                    }
                    SetButtonColor(orbSlot.OrbButton, baseColor);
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

        private void OnClickAllyCard(int index)
        {
            if (index < 0 || index >= MaxAllyCards) return;
            string unitId = _allyCards[index].BoundUnitId;
            if (string.IsNullOrEmpty(unitId)) return;

            PlayClickSfx();
            _focusedAllyId = unitId;
            gridView?.SelectUnitFromHud(unitId);
        }

        private void OnClickSkillModePill(int orbIndex)
        {
            if (orbIndex < 0 || orbIndex >= MaxSkillOrbs) return;
            SkillInstance skill = _skillOrbs[orbIndex].BoundSkill;
            if (skill == null || skill.Slot == SkillSlotType.BasicAttack) return;

            PlayClickSfx();
            int next = ((int)skill.ControlMode + 1) % 3;
            skill.ControlMode = (SkillControlMode)next;
            ShowOrbHint($"{skill.Name}: {skill.ControlMode}");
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

            bool isPlaying = eventPresenter != null && eventPresenter.IsPlayingEvents;
            bool isBattleOver = TurnManager.IsBattleOver(state);
            if (!isBattleOver &&
                caster.IsAlive &&
                !caster.IsStunned &&
                skill.ControlMode == SkillControlMode.Manual &&
                state.CurrentPhase == TurnPhase.Planning &&
                skill.IsReady(caster.CurrentEnergy) &&
                !isPlaying)
            {
                PlayClickSfx();
                if (sandboxController.ExecutePlayerManualSkill(caster, skill))
                {
                    ShowOrbHint($"Đã dùng {skill.Name}!");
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
                else if (skill.ControlMode != SkillControlMode.Manual)
                {
                    ShowOrbHint($"{skill.Name} (E:{skill.EnergyCost}) — Chuyển sang MAN để dùng tay");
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
            OpenFinalGameOverModal(false);
        }

        private void OpenFinalGameOverModal(bool isCampaignVictory)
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
                    : "THẤT BẠI — TRÒ CHƠI KẾT THÚC";
                _finalGameOverTitleText.color = accentColor;
            }

            if (_finalGameOverDescText != null)
            {
                RunState run = sandboxController != null ? sandboxController.CurrentRun : null;
                int seed = run != null ? run.Seed : 0;
                int floor = run != null ? run.CurrentFloor + 1 : 1;
                int wins = run != null ? run.BattlesWon : 0;
                int relics = run != null && run.CollectedRelics != null ? run.CollectedRelics.Count : 0;

                string headline = isCampaignVictory
                    ? "Chúc mừng! Bạn đã đánh bại Trùm cuối The Warden và hoàn thành chiến dịch."
                    : "Đội hình đã gục ngã trên chiến trường. Chiến dịch lần này đã khép lại.";
                string floorLabel = isCampaignVictory ? "Tầng hoàn thành" : "Tầng đạt tới";

                _finalGameOverDescText.text =
                    $"{headline}\n\n" +
                    $"Seed: #{seed}   |   {floorLabel}: {floor}\n" +
                    $"Số trận thắng: {wins}   |   Di vật thu thập: {relics}";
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
            if (_finalGameOverModalRoot != null)
            {
                _finalGameOverModalRoot.SetActive(true);
            }
        }

        private void OnClickFinalPlayAgain()
        {
            PlayClickSfx();
            _finalEndModalState = 0;
            if (_finalGameOverModalRoot != null)
            {
                _finalGameOverModalRoot.SetActive(false);
            }
            if (sandboxController != null)
            {
                sandboxController.IsFinalGameOverModalOpen = false;
                sandboxController.StartNewRun();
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
            if (sandboxController != null)
            {
                sandboxController.IsFinalGameOverModalOpen = false;
                sandboxController.ReturnToMainMenu();
            }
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

        private void PopulateFinalResultHeroPortraits()
        {
            _playerUnitsBuffer.Clear();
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
            else if (sandboxController != null && sandboxController.CurrentRun != null && sandboxController.CurrentRun.PlayerRoster != null)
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

            int count = Mathf.Min(_playerUnitsBuffer.Count, MaxAllyCards);
            for (int i = 0; i < MaxAllyCards; i++)
            {
                FinalResultHeroSlot hSlot = _finalHeroSlots[i];
                if (hSlot == null) continue;

                bool active = i < count;
                hSlot.Root.SetActive(active);
                if (!active) continue;

                UnitState u = _playerUnitsBuffer[i];
                hSlot.NameText.text = u.Name ?? u.Role.ToString();
                hSlot.NameText.color = u.IsAlive ? UguiThemeFactory.TextPrimary : UguiThemeFactory.TextMuted;
                hSlot.Outline.color = u.IsAlive ? GetRoleColor(u.Role) : UguiThemeFactory.EnemyCrimson;
                hSlot.KoBadgeRoot.SetActive(!u.IsAlive);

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

        private static void StretchFull(RectTransform rt, float horizontalPadding, float verticalPadding)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(horizontalPadding, verticalPadding);
            rt.offsetMax = new Vector2(-horizontalPadding, -verticalPadding);
        }
    }
}
