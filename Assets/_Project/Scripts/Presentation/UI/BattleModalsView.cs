using System;
using System.Collections.Generic;
using CrownlessWarband.Core.AI;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Core.Roguelite;
using CrownlessWarband.Presentation.BattleView;
using TMPro;
using UnityEngine;

namespace CrownlessWarband.Presentation.UI
{
    public class BattleModalsView : MonoBehaviour
    {
        private const int MaxRewardCards = 3;
        private const int MaxPolicyTabs = 5;
        private const int MaxShopPreviewHeroes = 5;

        private sealed class ShopHeroHpSlot
        {
            public GameObject Root;
            public UnityEngine.UI.Image Outline;
            public UnityEngine.UI.Image PortraitIcon;
            public TextMeshProUGUI NameText;
            public RectTransform HpFillRect;
            public RectTransform HpLossPreviewRect;
            public TextMeshProUGUI HpDeltaText;
        }

        private sealed class RewardCardSlot
        {
            public GameObject Root;
            public UnityEngine.UI.Image CardBg;
            public UnityEngine.UI.Image BorderOutline;
            public UnityEngine.UI.Image BadgeBg;
            public TextMeshProUGUI BadgeText;
            public UnityEngine.UI.Image IconFrame;
            public UnityEngine.UI.Image IconOutline;
            public UnityEngine.UI.Image IconImage;
            public TextMeshProUGUI TitleText;
            public TextMeshProUGUI DescText;
            public UnityEngine.UI.Button SelectButton;
            public TextMeshProUGUI SelectButtonLabel;
        }

        private sealed class RewardMiniRelicSlot
        {
            public GameObject Root;
            public UnityEngine.UI.Button Button;
            public UnityEngine.UI.Image SocketImage;
            public UnityEngine.UI.Image IconImage;
            public UnityEngine.UI.Image SelectedRing;
            public RelicType BoundRelic;
        }

        private sealed class RewardHeroStatSlot
        {
            public GameObject Root;
            public UnityEngine.UI.Button Button;
            public UnityEngine.UI.Image Outline;
            public UnityEngine.UI.Image PortraitIcon;
            public GameObject KoBadge;
            public TextMeshProUGUI NameText;
            public TextMeshProUGUI DmgText;
            public TextMeshProUGUI TakenText;
            public RectTransform DmgBarFill;
            public RectTransform TakenBarFill;
            public string BoundUnitId;
        }

        private sealed class PolicyTabSlot
        {
            public GameObject Root;
            public UnityEngine.UI.Button Button;
            public UnityEngine.UI.Image PortraitIcon;
            public TextMeshProUGUI Label;
            public string BoundUnitId;
        }

        [SerializeField] private BattleSandboxController sandboxController;

        private Canvas _rewardCanvas;
        private Canvas _shopCanvas;
        private Canvas _policyCanvas;

        // 1. Reward Canvas controls
        private const int MaxRewardMiniRelics = 18;
        private TextMeshProUGUI _rewardGoldText;
        private GameObject _rewardCardsContainer;
        private readonly RewardCardSlot[] _rewardCards = new RewardCardSlot[MaxRewardCards];
        private GameObject _rewardOwnedStripRoot;
        private TextMeshProUGUI _rewardOwnedEmptyText;
        private readonly RewardMiniRelicSlot[] _rewardMiniRelics = new RewardMiniRelicSlot[MaxRewardMiniRelics];
        private GameObject _rewardHeroStatsStripRoot;
        private TextMeshProUGUI _rewardHeroStatsTitleText;
        private readonly RewardHeroStatSlot[] _rewardHeroStatSlots = new RewardHeroStatSlot[MaxShopPreviewHeroes];
        private string _lastRewardHeroClickId;
        private float _lastRewardHeroClickTime;
        private BattleHudView _cachedBattleHudView;
        private GameObject _rewardRelicInfoRoot;
        private UnityEngine.UI.Image _rewardRelicInfoOutline;
        private UnityEngine.UI.Image _rewardRelicInfoSocket;
        private UnityEngine.UI.Image _rewardRelicInfoIcon;
        private TextMeshProUGUI _rewardRelicInfoTitleText;
        private TextMeshProUGUI _rewardRelicInfoTierText;
        private TextMeshProUGUI _rewardRelicInfoDescText;
        private RelicType _inspectedRewardRelic = RelicType.None;
        private UnityEngine.UI.Button _rewardRerollButton;
        private TextMeshProUGUI _rewardRerollButtonLabel;
        private GameObject _rewardEmptyFallback;
        private UnityEngine.UI.Button _rewardEmptyReturnButton;

        // 1B. Dedicated Gold-Miner-Style Warband Shop Canvas controls
        private const int MaxSupportCards = 3;
        private TextMeshProUGUI _shopGoldText;
        private TextMeshProUGUI _shopLevelTitleText;
        private TextMeshProUGUI _shopLevelOddsText;
        private TextMeshProUGUI _shopMainShelfStatusText;
        private TextMeshProUGUI _shopSupportShelfStatusText;
        private TextMeshProUGUI _shopSpeechText;
        private string _shopCustomSpeechOverride;
        private UnityEngine.UI.Button _shopRerollButton;
        private TextMeshProUGUI _shopRerollButtonLabel;
        private GameObject _shopCardsContainer;
        private readonly RewardCardSlot[] _shopCards = new RewardCardSlot[MaxRewardCards];
        private readonly RewardCardSlot[] _shopSupportCards = new RewardCardSlot[MaxSupportCards];
        private readonly ShopHeroHpSlot[] _shopHeroPreviewSlots = new ShopHeroHpSlot[MaxShopPreviewHeroes];
        private UnityEngine.UI.Button _shopLeaveButton;

        // 2. Policy Modal controls
        private const int TeamPresetOptionCount = 4;
        private UnityEngine.UI.Button _teamPresetSelectButton;
        private TextMeshProUGUI _teamPresetValueText;
        private TextMeshProUGUI _teamPresetArrowText;
        private GameObject _teamPresetDropdownRoot;
        private UnityEngine.UI.Button _teamPresetDismissButton;
        private readonly UnityEngine.UI.Button[] _teamPresetOptionButtons = new UnityEngine.UI.Button[TeamPresetOptionCount];
        private readonly UnityEngine.UI.Image[] _teamPresetOptionBgs = new UnityEngine.UI.Image[TeamPresetOptionCount];
        private readonly TextMeshProUGUI[] _teamPresetOptionLabels = new TextMeshProUGUI[TeamPresetOptionCount];
        private bool _isTeamPresetDropdownOpen;
        private readonly PolicyTabSlot[] _policyTabs = new PolicyTabSlot[MaxPolicyTabs];
        private UnityEngine.UI.Image _policySummaryPortraitIcon;
        private TextMeshProUGUI _policyUnitSummaryText;
        private TextMeshProUGUI _behaviorValueText;
        private TextMeshProUGUI _behaviorDescText;
        private UnityEngine.UI.Button _behaviorPrevButton;
        private UnityEngine.UI.Button _behaviorNextButton;
        private TextMeshProUGUI _targetValueText;
        private TextMeshProUGUI _targetDescText;
        private UnityEngine.UI.Button _targetPrevButton;
        private UnityEngine.UI.Button _targetNextButton;
        private TextMeshProUGUI _conditionValueText;
        private TextMeshProUGUI _conditionDescText;
        private UnityEngine.UI.Button _conditionPrevButton;
        private UnityEngine.UI.Button _conditionNextButton;
        private UnityEngine.UI.Button _policySaveCloseButton;

        private readonly List<UnitState> _policyUnitsBuffer = new List<UnitState>(8);
        private string _selectedPolicyUnitId;
        private bool _isPolicyOpen;

        // Dirty-tracking state to avoid per-frame allocations
        private bool _rewardDirty = true;
        private int _lastRewardCount = -1;
        private int _lastRewardOwnedCount = -1;
        private int _lastRewardRerollCount = -1;
        private int _lastRewardGold = -1;
        private RunState _lastRewardRun;
        private bool _shopDirty = true;
        private int _lastShopCount = -1;
        private int _lastShopGold = -1;
        private int _lastShopRerollCount = -1;
        private bool _lastShopBoughtMain;
        private bool _lastShopBoughtSupport;
        private int _lastShopBossKills = -1;
        private RunState _lastShopRun;

        private static readonly Color OrbDamageColor = new Color(0.86f, 0.30f, 0.16f, 1f);
        private static readonly Color OrbStunColor = new Color(0.56f, 0.24f, 0.78f, 1f);
        private static readonly Color BtnActiveColor = new Color(0.16f, 0.50f, 0.68f, 1f);
        private static readonly Color BtnTabUnselectedColor = new Color(0.24f, 0.32f, 0.44f, 0.98f);
        private static readonly Color BtnGreenColor = new Color(0.14f, 0.48f, 0.32f, 1f);

        private void Awake()
        {
            EnsureReferences();
            BuildRewardCanvas();
            BuildShopCanvas();
            BuildPolicyModalCanvas();

            _rewardCanvas.gameObject.SetActive(false);
            _shopCanvas.gameObject.SetActive(false);
            _policyCanvas.gameObject.SetActive(false);
        }

        private void Update()
        {
            EnsureReferences();

            bool hasController = sandboxController != null;
            bool debugActive = hasController && sandboxController.IsDebugMode;
            SandboxScreenMode mode = hasController ? sandboxController.ScreenMode : SandboxScreenMode.MainMenu;

            if (debugActive || mode == SandboxScreenMode.MainMenu)
            {
                if (_isPolicyOpen)
                {
                    ClosePolicyModal();
                }
            }

            if (hasController)
            {
                sandboxController.IsPolicyModalOpen = _isPolicyOpen;
            }

            bool showReward = hasController && !debugActive && mode == SandboxScreenMode.PostBattleReward;
            if (_rewardCanvas.gameObject.activeSelf != showReward)
            {
                _rewardCanvas.gameObject.SetActive(showReward);
                if (showReward)
                {
                    _inspectedRewardRelic = RelicType.None;
                    _rewardDirty = true;
                }
                else
                {
                    _inspectedRewardRelic = RelicType.None;
                }
            }
            if (showReward)
            {
                RefreshRewardIfDirty();
                if (_inspectedRewardRelic != RelicType.None &&
                    (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)) &&
                    !IsPointerOverAnyRewardMiniRelic(Input.mousePosition))
                {
                    CloseRewardRelicInfo(false);
                }
            }

            bool showShop = hasController && !debugActive && mode == SandboxScreenMode.Shop;
            if (_shopCanvas.gameObject.activeSelf != showShop)
            {
                _shopCanvas.gameObject.SetActive(showShop);
                if (showShop)
                {
                    _shopCustomSpeechOverride = null;
                    _shopDirty = true;
                }
                else
                {
                    _shopCustomSpeechOverride = null;
                }
            }
            if (showShop)
            {
                RefreshShopIfDirty();
            }

            bool policyAllowedMode = mode == SandboxScreenMode.ActiveBattle ||
                                     mode == SandboxScreenMode.CampaignMap ||
                                     mode == SandboxScreenMode.FormationPrep ||
                                     mode == SandboxScreenMode.WarbandHub;
            if (!policyAllowedMode && _isPolicyOpen)
            {
                ClosePolicyModal();
            }

            bool showPolicy = hasController && !debugActive && policyAllowedMode && _isPolicyOpen;
            if (_policyCanvas.gameObject.activeSelf != showPolicy)
            {
                _policyCanvas.gameObject.SetActive(showPolicy);
            }
        }

        private void LateUpdate()
        {
            // Đóng modal Chiến thuật bằng Esc ở LateUpdate để MainMenuAndSettingsView.Update() không mở Settings đè lên cùng frame
            if (_isPolicyOpen && Input.GetKeyDown(KeyCode.Escape) &&
                (sandboxController == null || !sandboxController.IsSettingsOpen))
            {
                if (_isTeamPresetDropdownOpen)
                {
                    SetTeamPresetDropdownOpen(false);
                }
                else
                {
                    ClosePolicyModal();
                }
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _rewardCards.Length; i++)
            {
                if (_rewardCards[i] != null)
                {
                    UnbindButton(_rewardCards[i].SelectButton);
                }
            }
            for (int i = 0; i < _rewardMiniRelics.Length; i++)
            {
                if (_rewardMiniRelics[i] != null)
                {
                    UnbindButton(_rewardMiniRelics[i].Button);
                }
            }
            for (int i = 0; i < _rewardHeroStatSlots.Length; i++)
            {
                if (_rewardHeroStatSlots[i] != null)
                {
                    UnbindButton(_rewardHeroStatSlots[i].Button);
                }
            }
            UnbindButton(_rewardRerollButton);
            UnbindButton(_rewardEmptyReturnButton);

            for (int i = 0; i < _shopCards.Length; i++)
            {
                if (_shopCards[i] != null)
                {
                    UnbindButton(_shopCards[i].SelectButton);
                }
            }
            for (int i = 0; i < _shopSupportCards.Length; i++)
            {
                if (_shopSupportCards[i] != null)
                {
                    UnbindButton(_shopSupportCards[i].SelectButton);
                }
            }
            UnbindButton(_shopRerollButton);
            UnbindButton(_shopLeaveButton);

            UnbindButton(_teamPresetSelectButton);
            UnbindButton(_teamPresetDismissButton);
            for (int i = 0; i < _teamPresetOptionButtons.Length; i++)
            {
                UnbindButton(_teamPresetOptionButtons[i]);
            }
            for (int i = 0; i < _policyTabs.Length; i++)
            {
                if (_policyTabs[i] != null)
                {
                    UnbindButton(_policyTabs[i].Button);
                }
            }
            UnbindButton(_behaviorPrevButton);
            UnbindButton(_behaviorNextButton);
            UnbindButton(_targetPrevButton);
            UnbindButton(_targetNextButton);
            UnbindButton(_conditionPrevButton);
            UnbindButton(_conditionNextButton);
            UnbindButton(_policySaveCloseButton);

            if (_rewardCanvas != null)
            {
                Destroy(_rewardCanvas.gameObject);
                _rewardCanvas = null;
            }
            if (_shopCanvas != null)
            {
                Destroy(_shopCanvas.gameObject);
                _shopCanvas = null;
            }
            if (_policyCanvas != null)
            {
                Destroy(_policyCanvas.gameObject);
                _policyCanvas = null;
            }
        }

        public void OpenPolicyModal(string preferredUnitId = null)
        {
            EnsureReferences();
            if (sandboxController == null) return;

            _selectedPolicyUnitId = preferredUnitId;
            _isPolicyOpen = true;
            SetTeamPresetDropdownOpen(false);
            sandboxController.IsPolicyModalOpen = true;
            RefreshPolicyModalContents();
            if (_policyCanvas != null)
            {
                _policyCanvas.gameObject.SetActive(true);
            }
        }

        public void ClosePolicyModal()
        {
            SetTeamPresetDropdownOpen(false);
            _isPolicyOpen = false;
            if (sandboxController != null)
            {
                sandboxController.IsPolicyModalOpen = false;
                sandboxController.BumpProfileRevision();
            }
            if (_policyCanvas != null)
            {
                _policyCanvas.gameObject.SetActive(false);
            }
        }

        private void EnsureReferences()
        {
            if (sandboxController == null)
            {
                sandboxController = FindFirstObjectByType<BattleSandboxController>();
            }
        }

        // =========================================================================
        // 1. POST-BATTLE REWARD CANVAS (sortingOrder = 30)
        // =========================================================================

        private void BuildRewardCanvas()
        {
            _rewardCanvas = UguiThemeFactory.CreateOverlayCanvas("PostBattleRewardCanvas", 30);
            RectTransform root = _rewardCanvas.GetComponent<RectTransform>();

            UnityEngine.UI.Image dimmer = UguiThemeFactory.CreatePanel(
                "DimmerBackdrop",
                root,
                new Color(0f, 0f, 0f, 0.58f),
                false);
            dimmer.raycastTarget = true;
            StretchFull(dimmer.rectTransform, 0f, 0f);

            UnityEngine.UI.Image card = UguiThemeFactory.CreateThemedPanel(
                "RewardModalCard",
                dimmer.rectTransform,
                UguiThemeFactory.GetModalFrameSprite(),
                Color.white);
            RectTransform cardRt = card.rectTransform;
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(1360f, 952f);
            cardRt.anchoredPosition = Vector2.zero;

            TextMeshProUGUI title = UguiThemeFactory.CreateTmpText(
                "RewardTitle",
                cardRt,
                "CHỌN PHẦN THƯỞNG",
                33f,
                Color.white,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            UguiThemeFactory.ApplyTitleGradient(
                title,
                new Color(1.00f, 0.94f, 0.65f, 1f),
                new Color(0.92f, 0.54f, 0.04f, 1f));
            SetTopAnchored(title.rectTransform, 24f, 44f, 44f);

            RectTransform cardsRowRt = UguiThemeFactory.CreateRect("RewardCardsRow", cardRt);
            _rewardCardsContainer = cardsRowRt.gameObject;
            cardsRowRt.anchorMin = new Vector2(0.5f, 1f);
            cardsRowRt.anchorMax = new Vector2(0.5f, 1f);
            cardsRowRt.pivot = new Vector2(0.5f, 1f);
            cardsRowRt.sizeDelta = new Vector2(1236f, 446f);
            cardsRowRt.anchoredPosition = new Vector2(0f, -78f);

            UnityEngine.UI.HorizontalLayoutGroup rowLayout = cardsRowRt.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            rowLayout.spacing = 30f;
            rowLayout.childAlignment = TextAnchor.MiddleCenter;
            rowLayout.childControlWidth = false;
            rowLayout.childControlHeight = false;
            rowLayout.childForceExpandWidth = false;
            rowLayout.childForceExpandHeight = false;

            // Top-right Gold pill inside Reward modal
            UnityEngine.UI.Image rewGoldPill = UguiThemeFactory.CreatePanel("RewardGoldPill", cardRt, new Color(0.08f, 0.06f, 0.05f, 0.94f), true);
            rewGoldPill.raycastTarget = false;
            RectTransform rgpRt = rewGoldPill.rectTransform;
            rgpRt.anchorMin = new Vector2(1f, 1f);
            rgpRt.anchorMax = new Vector2(1f, 1f);
            rgpRt.pivot = new Vector2(1f, 1f);
            rgpRt.sizeDelta = new Vector2(186f, 42f);
            rgpRt.anchoredPosition = new Vector2(-36f, -38f);
            UguiThemeFactory.CreateOutlineFrame("Outline", rgpRt, UguiThemeFactory.AccentGold);

            Sprite rewGoldSprite = UiIconCatalog.GetGoldCoinIcon();
            UnityEngine.UI.Image rewGoldIcon = UguiThemeFactory.CreatePanel("GoldIcon", rgpRt, Color.white, false);
            rewGoldIcon.sprite = rewGoldSprite;
            rewGoldIcon.preserveAspect = true;
            rewGoldIcon.raycastTarget = false;
            rewGoldIcon.gameObject.SetActive(rewGoldSprite != null);
            RectTransform rgiRt = rewGoldIcon.rectTransform;
            rgiRt.anchorMin = new Vector2(0f, 0.5f);
            rgiRt.anchorMax = new Vector2(0f, 0.5f);
            rgiRt.pivot = new Vector2(0f, 0.5f);
            rgiRt.sizeDelta = new Vector2(24f, 24f);
            rgiRt.anchoredPosition = new Vector2(10f, 0f);

            _rewardGoldText = UguiThemeFactory.CreateTmpText(
                "RewardGoldText",
                rgpRt,
                string.Empty,
                16f,
                UguiThemeFactory.EnergyGold,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            _rewardGoldText.richText = true;
            RectTransform rgtRt = _rewardGoldText.rectTransform;
            rgtRt.anchorMin = Vector2.zero;
            rgtRt.anchorMax = Vector2.one;
            rgtRt.offsetMin = new Vector2(rewGoldSprite != null ? 38f : 10f, 2f);
            rgtRt.offsetMax = new Vector2(-10f, -2f);

            for (int i = 0; i < MaxRewardCards; i++)
            {
                int capturedIndex = i;
                RewardCardSlot slot = new RewardCardSlot();

                UnityEngine.UI.Image slotBg = UguiThemeFactory.CreateThemedPanel(
                    $"RewardCard_{i}",
                    cardsRowRt,
                    UguiThemeFactory.GetTierCardSprite(RewardTier.Silver),
                    Color.white);
                RectTransform slotRt = slotBg.rectTransform;
                slotRt.sizeDelta = new Vector2(392f, 450f);

                slot.Root = slotBg.gameObject;
                slot.CardBg = slotBg;
                slot.BorderOutline = UguiThemeFactory.CreateOutlineFrame("Outline", slotRt, new Color(1f, 1f, 1f, 0.25f));
                RectTransform outRt = slot.BorderOutline.rectTransform;
                outRt.offsetMin = new Vector2(12f, 12f);
                outRt.offsetMax = new Vector2(-12f, -12f);
                slot.BorderOutline.gameObject.SetActive(false);

                slot.BadgeBg = UguiThemeFactory.CreatePanel("TypeBadge", slotRt, UguiThemeFactory.AccentGold, true);
                slot.BadgeBg.raycastTarget = false;
                RectTransform badgeRt = slot.BadgeBg.rectTransform;
                badgeRt.anchorMin = new Vector2(0.5f, 1f);
                badgeRt.anchorMax = new Vector2(0.5f, 1f);
                badgeRt.pivot = new Vector2(0.5f, 1f);
                badgeRt.sizeDelta = new Vector2(280f, 34f);
                badgeRt.anchoredPosition = new Vector2(0f, -26f);

                slot.BadgeText = UguiThemeFactory.CreateTmpText(
                    "BadgeLabel",
                    badgeRt,
                    string.Empty,
                    14.5f,
                    Color.white,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                StretchFull(slot.BadgeText.rectTransform, 8f, 2f);

                slot.TitleText = UguiThemeFactory.CreateTmpText(
                    "CardTitle",
                    slotRt,
                    string.Empty,
                    21f,
                    UguiThemeFactory.TextPrimary,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                slot.TitleText.enableAutoSizing = true;
                slot.TitleText.fontSizeMin = 17f;
                slot.TitleText.fontSizeMax = 27f;
                slot.TitleText.overflowMode = TextOverflowModes.Truncate;
                RectTransform titleRt = slot.TitleText.rectTransform;
                titleRt.anchorMin = new Vector2(0f, 1f);
                titleRt.anchorMax = new Vector2(1f, 1f);
                titleRt.pivot = new Vector2(0.5f, 1f);
                titleRt.offsetMin = new Vector2(26f, -112f);
                titleRt.offsetMax = new Vector2(-26f, -66f);

                // Ornate Imagen Icon Socket
                slot.IconFrame = UguiThemeFactory.CreatePanel("IconSocket", slotRt, Color.white, true);
                slot.IconFrame.raycastTarget = false;
                RectTransform ifRt = slot.IconFrame.rectTransform;
                ifRt.anchorMin = new Vector2(0.5f, 1f);
                ifRt.anchorMax = new Vector2(0.5f, 1f);
                ifRt.pivot = new Vector2(0.5f, 1f);
                ifRt.sizeDelta = new Vector2(122f, 122f);
                ifRt.anchoredPosition = new Vector2(0f, -118f);
                slot.IconOutline = UguiThemeFactory.CreateOutlineFrame("Outline", ifRt, UguiThemeFactory.AccentGold);

                slot.IconImage = UguiThemeFactory.CreatePanel("RewardIcon", ifRt, Color.white, false);
                slot.IconImage.raycastTarget = false;
                slot.IconImage.preserveAspect = true;
                StretchFull(slot.IconImage.rectTransform, 14f, 14f);

                slot.DescText = UguiThemeFactory.CreateTmpText(
                    "CardDesc",
                    slotRt,
                    string.Empty,
                    16f,
                    UguiThemeFactory.TextMuted,
                    TextAnchor.UpperCenter,
                    FontStyle.Normal);
                slot.DescText.richText = true;
                slot.DescText.enableAutoSizing = true;
                slot.DescText.fontSizeMin = 15f;
                slot.DescText.fontSizeMax = 20.5f;
                slot.DescText.overflowMode = TextOverflowModes.Truncate;
                RectTransform descRt = slot.DescText.rectTransform;
                descRt.anchorMin = new Vector2(0f, 0f);
                descRt.anchorMax = new Vector2(1f, 1f);
                descRt.offsetMin = new Vector2(26f, 114f);
                descRt.offsetMax = new Vector2(-26f, -248f);

                slot.SelectButton = UguiThemeFactory.CreateThemedButton(
                    "SelectRewardButton",
                    slotRt,
                    "CHỌN NÂNG CẤP",
                    UguiThemeFactory.GetGoldButtonSprite(),
                    Color.white,
                    20f);
                slot.SelectButtonLabel = slot.SelectButton.GetComponentInChildren<TextMeshProUGUI>();
                RectTransform btnRt = slot.SelectButton.GetComponent<RectTransform>();
                btnRt.anchorMin = new Vector2(0f, 0f);
                btnRt.anchorMax = new Vector2(1f, 0f);
                btnRt.pivot = new Vector2(0.5f, 0f);
                btnRt.offsetMin = new Vector2(30f, 28f);
                btnRt.offsetMax = new Vector2(-30f, 102f);
                slot.SelectButton.onClick.AddListener(() => OnClickSelectReward(capturedIndex));

                _rewardCards[i] = slot;
            }

            // Horizontal Hero Combat Stats Strip (Damage Dealt & Damage Taken, double-click hero to inspect details)
            UnityEngine.UI.Image statsStripBg = UguiThemeFactory.CreatePanel(
                "RewardHeroStatsStrip",
                cardRt,
                new Color(0.09f, 0.08f, 0.07f, 0.90f),
                true);
            _rewardHeroStatsStripRoot = statsStripBg.gameObject;
            statsStripBg.raycastTarget = false;
            RectTransform hsRt = statsStripBg.rectTransform;
            hsRt.anchorMin = new Vector2(0f, 0f);
            hsRt.anchorMax = new Vector2(0f, 0f);
            hsRt.pivot = new Vector2(0f, 0f);
            hsRt.sizeDelta = new Vector2(1236f, 126f);
            hsRt.anchoredPosition = new Vector2(62f, 240f);
            UguiThemeFactory.CreateOutlineFrame("Outline", hsRt, UguiThemeFactory.CardBorderBronze);

            _rewardHeroStatsTitleText = UguiThemeFactory.CreateTmpText(
                "RewardHeroStatsTitle",
                hsRt,
                "THỐNG KÊ TRẬN ĐẤU  •  GÂY SÁT THƯƠNG & CHỊU ĐÒN",
                14.5f,
                UguiThemeFactory.StatSandGold,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            RectTransform hstRt = _rewardHeroStatsTitleText.rectTransform;
            hstRt.anchorMin = new Vector2(0f, 1f);
            hstRt.anchorMax = new Vector2(0.65f, 1f);
            hstRt.pivot = new Vector2(0f, 1f);
            hstRt.offsetMin = new Vector2(16f, -28f);
            hstRt.offsetMax = new Vector2(0f, -6f);

            TextMeshProUGUI dblClickHint = UguiThemeFactory.CreateTmpText(
                "RewardHeroStatsHint",
                hsRt,
                "Nhấn đúp vào tướng để xem chi tiết",
                13.5f,
                UguiThemeFactory.TextMuted,
                TextAnchor.MiddleRight,
                FontStyle.Italic);
            RectTransform dchRt = dblClickHint.rectTransform;
            dchRt.anchorMin = new Vector2(0.65f, 1f);
            dchRt.anchorMax = new Vector2(1f, 1f);
            dchRt.pivot = new Vector2(1f, 1f);
            dchRt.offsetMin = new Vector2(0f, -28f);
            dchRt.offsetMax = new Vector2(-16f, -6f);

            RectTransform heroStatsRowRt = UguiThemeFactory.CreateRect("RewardHeroStatsRow", hsRt);
            heroStatsRowRt.anchorMin = new Vector2(0f, 0f);
            heroStatsRowRt.anchorMax = new Vector2(1f, 1f);
            heroStatsRowRt.offsetMin = new Vector2(12f, 8f);
            heroStatsRowRt.offsetMax = new Vector2(-12f, -30f);

            UnityEngine.UI.HorizontalLayoutGroup heroStatsLayout = heroStatsRowRt.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            heroStatsLayout.spacing = 10f;
            heroStatsLayout.childAlignment = TextAnchor.MiddleCenter;
            heroStatsLayout.childControlWidth = true;
            heroStatsLayout.childControlHeight = true;
            heroStatsLayout.childForceExpandWidth = true;
            heroStatsLayout.childForceExpandHeight = true;

            for (int h = 0; h < MaxShopPreviewHeroes; h++)
            {
                int capturedHeroIdx = h;
                RewardHeroStatSlot hSlot = new RewardHeroStatSlot();

                UnityEngine.UI.Image hCard = UguiThemeFactory.CreatePanel(
                    $"RewardHeroStatCard_{h}",
                    heroStatsRowRt,
                    new Color(0.13f, 0.11f, 0.09f, 0.96f),
                    true);
                hCard.raycastTarget = true;

                UnityEngine.UI.Button hBtn = hCard.gameObject.AddComponent<UnityEngine.UI.Button>();
                UnityEngine.UI.Navigation noNav = hBtn.navigation;
                noNav.mode = UnityEngine.UI.Navigation.Mode.None;
                hBtn.navigation = noNav;
                hBtn.onClick.AddListener(() => OnClickRewardHeroStatCard(capturedHeroIdx));

                UnityEngine.UI.Image hOutline = UguiThemeFactory.CreateOutlineFrame("Outline", hCard.rectTransform, new Color(0.42f, 0.50f, 0.62f, 0.72f));
                hOutline.raycastTarget = false;

                UnityEngine.UI.Image pBox = UguiThemeFactory.CreatePanel("PortraitBox", hCard.rectTransform, new Color(0.06f, 0.08f, 0.12f, 0.96f), true);
                pBox.raycastTarget = false;
                RectTransform pbRt = pBox.rectTransform;
                pbRt.anchorMin = new Vector2(0f, 0.5f);
                pbRt.anchorMax = new Vector2(0f, 0.5f);
                pbRt.pivot = new Vector2(0f, 0.5f);
                pbRt.sizeDelta = new Vector2(56f, 56f);
                pbRt.anchoredPosition = new Vector2(10f, 0f);

                UnityEngine.UI.Image pIcon = UguiThemeFactory.CreatePanel("PortraitIcon", pbRt, Color.white, false);
                pIcon.preserveAspect = true;
                pIcon.raycastTarget = false;
                StretchFull(pIcon.rectTransform, 3f, 3f);

                UnityEngine.UI.Image koBg = UguiThemeFactory.CreatePanel("KoBadge", pbRt, new Color(0.75f, 0.16f, 0.18f, 0.92f), true);
                koBg.raycastTarget = false;
                RectTransform koRt = koBg.rectTransform;
                koRt.anchorMin = new Vector2(0f, 0f);
                koRt.anchorMax = new Vector2(1f, 0f);
                koRt.pivot = new Vector2(0.5f, 0f);
                koRt.sizeDelta = new Vector2(0f, 18f);
                koRt.anchoredPosition = Vector2.zero;
                TextMeshProUGUI koTxt = UguiThemeFactory.CreateTmpText("KoTxt", koRt, "KO", 11f, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                koTxt.raycastTarget = false;
                StretchFull(koTxt.rectTransform, 0f, 0f);
                koBg.gameObject.SetActive(false);

                TextMeshProUGUI hName = UguiThemeFactory.CreateTmpText("HeroName", hCard.rectTransform, string.Empty, 14.5f, UguiThemeFactory.TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);
                hName.raycastTarget = false;
                RectTransform hnRt = hName.rectTransform;
                hnRt.anchorMin = new Vector2(0f, 1f);
                hnRt.anchorMax = new Vector2(1f, 1f);
                hnRt.pivot = new Vector2(0f, 1f);
                hnRt.offsetMin = new Vector2(74f, -26f);
                hnRt.offsetMax = new Vector2(-8f, -6f);

                // Row 1: Gây ST + bar
                TextMeshProUGUI dmgTxt = UguiThemeFactory.CreateTmpText("DmgText", hCard.rectTransform, "ST: 0", 12.5f, new Color(1.00f, 0.72f, 0.28f, 1f), TextAnchor.MiddleLeft, FontStyle.Bold);
                dmgTxt.raycastTarget = false;
                RectTransform dtRt = dmgTxt.rectTransform;
                dtRt.anchorMin = new Vector2(0f, 1f);
                dtRt.anchorMax = new Vector2(1f, 1f);
                dtRt.pivot = new Vector2(0f, 1f);
                dtRt.offsetMin = new Vector2(74f, -44f);
                dtRt.offsetMax = new Vector2(-8f, -26f);

                UnityEngine.UI.Image dmgTrack = UguiThemeFactory.CreatePanel("DmgTrack", hCard.rectTransform, new Color(0.06f, 0.07f, 0.10f, 0.90f), false);
                dmgTrack.raycastTarget = false;
                RectTransform dtrRt = dmgTrack.rectTransform;
                dtrRt.anchorMin = new Vector2(0f, 1f);
                dtrRt.anchorMax = new Vector2(1f, 1f);
                dtrRt.pivot = new Vector2(0f, 1f);
                dtrRt.offsetMin = new Vector2(74f, -51f);
                dtrRt.offsetMax = new Vector2(-10f, -45f);

                UnityEngine.UI.Image dmgFill = UguiThemeFactory.CreatePanel("DmgFill", dtrRt, new Color(0.96f, 0.56f, 0.16f, 1f), false);
                dmgFill.raycastTarget = false;
                RectTransform dfRt = dmgFill.rectTransform;
                dfRt.anchorMin = new Vector2(0f, 0f);
                dfRt.anchorMax = new Vector2(0f, 1f);
                dfRt.offsetMin = Vector2.zero;
                dfRt.offsetMax = Vector2.zero;

                // Row 2: Chịu Đòn + bar
                TextMeshProUGUI takenTxt = UguiThemeFactory.CreateTmpText("TakenText", hCard.rectTransform, "Chịu: 0", 12.5f, new Color(0.55f, 0.86f, 1.00f, 1f), TextAnchor.MiddleLeft, FontStyle.Bold);
                takenTxt.raycastTarget = false;
                RectTransform ttRt = takenTxt.rectTransform;
                ttRt.anchorMin = new Vector2(0f, 1f);
                ttRt.anchorMax = new Vector2(1f, 1f);
                ttRt.pivot = new Vector2(0f, 1f);
                ttRt.offsetMin = new Vector2(74f, -71f);
                ttRt.offsetMax = new Vector2(-8f, -53f);

                UnityEngine.UI.Image takenTrack = UguiThemeFactory.CreatePanel("TakenTrack", hCard.rectTransform, new Color(0.06f, 0.07f, 0.10f, 0.90f), false);
                takenTrack.raycastTarget = false;
                RectTransform ttrRt = takenTrack.rectTransform;
                ttrRt.anchorMin = new Vector2(0f, 1f);
                ttrRt.anchorMax = new Vector2(1f, 1f);
                ttrRt.pivot = new Vector2(0f, 1f);
                ttrRt.offsetMin = new Vector2(74f, -78f);
                ttrRt.offsetMax = new Vector2(-10f, -72f);

                UnityEngine.UI.Image takenFill = UguiThemeFactory.CreatePanel("TakenFill", ttrRt, new Color(0.32f, 0.74f, 0.98f, 1f), false);
                takenFill.raycastTarget = false;
                RectTransform tfRt = takenFill.rectTransform;
                tfRt.anchorMin = new Vector2(0f, 0f);
                tfRt.anchorMax = new Vector2(0f, 1f);
                tfRt.offsetMin = Vector2.zero;
                tfRt.offsetMax = Vector2.zero;

                hSlot.Root = hCard.gameObject;
                hSlot.Button = hBtn;
                hSlot.Outline = hOutline;
                hSlot.PortraitIcon = pIcon;
                hSlot.KoBadge = koBg.gameObject;
                hSlot.NameText = hName;
                hSlot.DmgText = dmgTxt;
                hSlot.TakenText = takenTxt;
                hSlot.DmgBarFill = dfRt;
                hSlot.TakenBarFill = tfRt;
                hSlot.Root.SetActive(false);
                _rewardHeroStatSlots[h] = hSlot;
            }

            // Bottom Owned Relics Strip (left-aligned to Card 0 edge, 2 rows of mini icons + click-to-inspect box)
            UnityEngine.UI.Image ownedStripBg = UguiThemeFactory.CreatePanel(
                "RewardOwnedRelicsStrip",
                cardRt,
                new Color(0.10f, 0.08f, 0.06f, 0.88f),
                true);
            _rewardOwnedStripRoot = ownedStripBg.gameObject;
            ownedStripBg.raycastTarget = false;
            RectTransform osRt = ownedStripBg.rectTransform;
            osRt.anchorMin = new Vector2(0f, 0f);
            osRt.anchorMax = new Vector2(0f, 0f);
            osRt.pivot = new Vector2(0f, 0f);
            osRt.sizeDelta = new Vector2(1236f, 130f);
            osRt.anchoredPosition = new Vector2(62f, 98f);
            UguiThemeFactory.CreateOutlineFrame("Outline", osRt, UguiThemeFactory.CardBorderBronze);

            TextMeshProUGUI ownedTitle = UguiThemeFactory.CreateTmpText(
                "OwnedRelicsLabel",
                osRt,
                "Di vật hiện có:",
                16.5f,
                UguiThemeFactory.StatSandGold,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            RectTransform otRt = ownedTitle.rectTransform;
            otRt.anchorMin = new Vector2(0f, 1f);
            otRt.anchorMax = new Vector2(0f, 1f);
            otRt.pivot = new Vector2(0f, 1f);
            otRt.sizeDelta = new Vector2(142f, 34f);
            otRt.anchoredPosition = new Vector2(16f, -14f);

            _rewardOwnedEmptyText = UguiThemeFactory.CreateTmpText(
                "OwnedRelicsEmptyText",
                osRt,
                "Chưa thu thập",
                15.5f,
                UguiThemeFactory.TextMuted,
                TextAnchor.MiddleLeft,
                FontStyle.Italic);
            RectTransform oeRt = _rewardOwnedEmptyText.rectTransform;
            oeRt.anchorMin = new Vector2(0f, 1f);
            oeRt.anchorMax = new Vector2(0f, 1f);
            oeRt.pivot = new Vector2(0f, 1f);
            oeRt.sizeDelta = new Vector2(200f, 34f);
            oeRt.anchoredPosition = new Vector2(164f, -14f);

            // 2-row grid (9 columns × 2 rows) immediately after "Di vật hiện có:"
            RectTransform miniGridRt = UguiThemeFactory.CreateRect("OwnedMiniRelicsGrid", osRt);
            miniGridRt.anchorMin = new Vector2(0f, 0.5f);
            miniGridRt.anchorMax = new Vector2(0f, 0.5f);
            miniGridRt.pivot = new Vector2(0f, 0.5f);
            miniGridRt.sizeDelta = new Vector2(408f, 94f);
            miniGridRt.anchoredPosition = new Vector2(164f, 0f);

            UnityEngine.UI.GridLayoutGroup miniGrid = miniGridRt.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            miniGrid.cellSize = new Vector2(40f, 40f);
            miniGrid.spacing = new Vector2(5f, 6f);
            miniGrid.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
            miniGrid.constraintCount = 9;
            miniGrid.childAlignment = TextAnchor.UpperLeft;

            for (int r = 0; r < MaxRewardMiniRelics; r++)
            {
                int capturedMiniIdx = r;
                RewardMiniRelicSlot mSlot = new RewardMiniRelicSlot();
                UnityEngine.UI.Image sockImg = UguiThemeFactory.CreatePanel($"MiniRelic_{r}", miniGridRt, Color.white, true);
                sockImg.preserveAspect = true;
                sockImg.raycastTarget = true;

                UnityEngine.UI.Button btn = sockImg.gameObject.AddComponent<UnityEngine.UI.Button>();
                UnityEngine.UI.Navigation noNav = btn.navigation;
                noNav.mode = UnityEngine.UI.Navigation.Mode.None;
                btn.navigation = noNav;
                btn.onClick.AddListener(() => OnClickRewardMiniRelic(capturedMiniIdx));

                UnityEngine.UI.Image iconImg = UguiThemeFactory.CreatePanel("Icon", sockImg.rectTransform, Color.white, false);
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
                StretchFull(iconImg.rectTransform, 6f, 6f);

                UnityEngine.UI.Image ring = UguiThemeFactory.CreateOutlineFrame("SelectedRing", sockImg.rectTransform, UguiThemeFactory.AccentGold);
                StretchFull(ring.rectTransform, -2f, -2f);
                ring.gameObject.SetActive(false);

                mSlot.Root = sockImg.gameObject;
                mSlot.Button = btn;
                mSlot.SocketImage = sockImg;
                mSlot.IconImage = iconImg;
                mSlot.SelectedRing = ring;
                mSlot.Root.SetActive(false);
                _rewardMiniRelics[r] = mSlot;
            }

            // Inline Click-to-Inspect Relic Info Box inside right half of OwnedRelicsStrip
            UnityEngine.UI.Image infoCard = UguiThemeFactory.CreatePanel(
                "RewardRelicInfoBox",
                osRt,
                new Color(0.06f, 0.05f, 0.04f, 0.96f),
                true);
            _rewardRelicInfoRoot = infoCard.gameObject;
            infoCard.raycastTarget = true;
            RectTransform riRt = infoCard.rectTransform;
            riRt.anchorMin = new Vector2(0f, 0.5f);
            riRt.anchorMax = new Vector2(0f, 0.5f);
            riRt.pivot = new Vector2(0f, 0.5f);
            riRt.sizeDelta = new Vector2(634f, 110f);
            riRt.anchoredPosition = new Vector2(586f, 0f);
            _rewardRelicInfoOutline = UguiThemeFactory.CreateOutlineFrame("Outline", riRt, UguiThemeFactory.AccentGold);

            _rewardRelicInfoSocket = UguiThemeFactory.CreatePanel("InfoSocket", riRt, Color.white, true);
            _rewardRelicInfoSocket.preserveAspect = true;
            _rewardRelicInfoSocket.raycastTarget = false;
            RectTransform risRt = _rewardRelicInfoSocket.rectTransform;
            risRt.anchorMin = new Vector2(0f, 0.5f);
            risRt.anchorMax = new Vector2(0f, 0.5f);
            risRt.pivot = new Vector2(0f, 0.5f);
            risRt.sizeDelta = new Vector2(64f, 64f);
            risRt.anchoredPosition = new Vector2(14f, 0f);

            _rewardRelicInfoIcon = UguiThemeFactory.CreatePanel("InfoIcon", risRt, Color.white, false);
            _rewardRelicInfoIcon.preserveAspect = true;
            _rewardRelicInfoIcon.raycastTarget = false;
            StretchFull(_rewardRelicInfoIcon.rectTransform, 10f, 10f);

            _rewardRelicInfoTitleText = UguiThemeFactory.CreateTmpText(
                "InfoTitle",
                riRt,
                string.Empty,
                16.5f,
                UguiThemeFactory.TextPrimary,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            _rewardRelicInfoTitleText.enableAutoSizing = true;
            _rewardRelicInfoTitleText.fontSizeMin = 13.5f;
            _rewardRelicInfoTitleText.fontSizeMax = 17f;
            RectTransform ritRt = _rewardRelicInfoTitleText.rectTransform;
            ritRt.anchorMin = new Vector2(0f, 1f);
            ritRt.anchorMax = new Vector2(1f, 1f);
            ritRt.pivot = new Vector2(0.5f, 1f);
            ritRt.offsetMin = new Vector2(90f, -34f);
            ritRt.offsetMax = new Vector2(-190f, -8f);

            _rewardRelicInfoTierText = UguiThemeFactory.CreateTmpText(
                "InfoTier",
                riRt,
                string.Empty,
                13.5f,
                UguiThemeFactory.AccentGold,
                TextAnchor.MiddleRight,
                FontStyle.Bold);
            _rewardRelicInfoTierText.richText = true;
            RectTransform ritrRt = _rewardRelicInfoTierText.rectTransform;
            ritrRt.anchorMin = new Vector2(1f, 1f);
            ritrRt.anchorMax = new Vector2(1f, 1f);
            ritrRt.pivot = new Vector2(1f, 1f);
            ritrRt.sizeDelta = new Vector2(142f, 26f);
            ritrRt.anchoredPosition = new Vector2(-42f, -8f);

            UnityEngine.UI.Button closeInfoBtn = UguiThemeFactory.CreateTmpButton(
                "CloseRewardRelicInfo",
                riRt,
                "×",
                new Color(0.28f, 0.22f, 0.18f, 1f),
                15f);
            RectTransform ciRt = closeInfoBtn.GetComponent<RectTransform>();
            ciRt.anchorMin = new Vector2(1f, 1f);
            ciRt.anchorMax = new Vector2(1f, 1f);
            ciRt.pivot = new Vector2(1f, 1f);
            ciRt.sizeDelta = new Vector2(26f, 24f);
            ciRt.anchoredPosition = new Vector2(-10f, -8f);
            closeInfoBtn.onClick.AddListener(() => CloseRewardRelicInfo(true));

            _rewardRelicInfoDescText = UguiThemeFactory.CreateTmpText(
                "InfoDesc",
                riRt,
                string.Empty,
                14f,
                UguiThemeFactory.TextMuted,
                TextAnchor.UpperLeft,
                FontStyle.Normal);
            _rewardRelicInfoDescText.richText = true;
            _rewardRelicInfoDescText.enableAutoSizing = true;
            _rewardRelicInfoDescText.fontSizeMin = 12f;
            _rewardRelicInfoDescText.fontSizeMax = 14.5f;
            RectTransform ridRt = _rewardRelicInfoDescText.rectTransform;
            ridRt.anchorMin = new Vector2(0f, 0f);
            ridRt.anchorMax = new Vector2(1f, 1f);
            ridRt.offsetMin = new Vector2(90f, 10f);
            ridRt.offsetMax = new Vector2(-16f, -38f);

            _rewardRelicInfoRoot.SetActive(false);

            _rewardRerollButton = UguiThemeFactory.CreateThemedButton(
                "RewardRerollButton",
                cardRt,
                "ĐỔI THƯỞNG (MIỄN PHÍ 1/1)",
                UguiThemeFactory.GetGoldButtonSprite(),
                Color.white,
                17.5f);
            _rewardRerollButtonLabel = _rewardRerollButton.GetComponentInChildren<TextMeshProUGUI>();
            if (_rewardRerollButtonLabel != null)
            {
                _rewardRerollButtonLabel.rectTransform.offsetMin = new Vector2(36f, 4f);
                _rewardRerollButtonLabel.rectTransform.offsetMax = new Vector2(-36f, -4f);
            }
            RectTransform rrBtnRt = _rewardRerollButton.GetComponent<RectTransform>();
            rrBtnRt.anchorMin = new Vector2(0.5f, 0f);
            rrBtnRt.anchorMax = new Vector2(0.5f, 0f);
            rrBtnRt.pivot = new Vector2(0.5f, 0f);
            rrBtnRt.sizeDelta = new Vector2(360f, 54f);
            rrBtnRt.anchoredPosition = new Vector2(0f, 28f);
            _rewardRerollButton.onClick.AddListener(OnClickRerollRewards);

            // Fallback container when PendingRewards is empty
            RectTransform emptyRt = UguiThemeFactory.CreateRect("RewardEmptyFallback", cardRt);
            _rewardEmptyFallback = emptyRt.gameObject;
            emptyRt.anchorMin = new Vector2(0.5f, 0.5f);
            emptyRt.anchorMax = new Vector2(0.5f, 0.5f);
            emptyRt.sizeDelta = new Vector2(440f, 180f);
            emptyRt.anchoredPosition = new Vector2(0f, -20f);

            TextMeshProUGUI emptyMsg = UguiThemeFactory.CreateTmpText(
                "EmptyMsg",
                emptyRt,
                "Không có phần thưởng chờ lựa chọn.",
                18f,
                UguiThemeFactory.TextMuted,
                TextAnchor.MiddleCenter,
                FontStyle.Normal);
            SetTopAnchored(emptyMsg.rectTransform, 10f, 38f, 10f);

            _rewardEmptyReturnButton = UguiThemeFactory.CreateTmpButton(
                "ReturnToMapButton",
                emptyRt,
                "Quay về Bản đồ",
                BtnActiveColor,
                18f);
            RectTransform retRt = _rewardEmptyReturnButton.GetComponent<RectTransform>();
            retRt.anchorMin = new Vector2(0.5f, 0f);
            retRt.anchorMax = new Vector2(0.5f, 0f);
            retRt.pivot = new Vector2(0.5f, 0f);
            retRt.sizeDelta = new Vector2(270f, 68f);
            retRt.anchoredPosition = new Vector2(0f, 18f);
            _rewardEmptyReturnButton.onClick.AddListener(OnClickRewardEmptyReturn);
            _rewardEmptyFallback.SetActive(false);
        }

        private void RefreshRewardIfDirty()
        {
            RunState run = sandboxController.CurrentRun;
            int pendingCount = (run != null && run.PendingRewards != null) ? run.PendingRewards.Count : 0;
            int ownedCount = (run != null && run.CollectedRelics != null) ? run.CollectedRelics.Count : 0;
            int rerollCount = run != null ? run.RewardRerollCount : 0;
            int gold = run != null ? run.Gold : 0;

            if (!_rewardDirty &&
                _lastRewardRun == run &&
                _lastRewardCount == pendingCount &&
                _lastRewardOwnedCount == ownedCount &&
                _lastRewardRerollCount == rerollCount &&
                _lastRewardGold == gold)
            {
                return;
            }

            _rewardDirty = false;
            _lastRewardRun = run;
            _lastRewardCount = pendingCount;
            _lastRewardOwnedCount = ownedCount;
            _lastRewardRerollCount = rerollCount;
            _lastRewardGold = gold;

            if (_rewardGoldText != null)
            {
                _rewardGoldText.text = $"Vàng: <color=#FFFFFF>{gold}</color>";
            }

            bool hasRewards = pendingCount > 0;
            _rewardCardsContainer.SetActive(hasRewards);
            if (_rewardHeroStatsStripRoot != null) _rewardHeroStatsStripRoot.SetActive(hasRewards);
            if (_rewardOwnedStripRoot != null) _rewardOwnedStripRoot.SetActive(hasRewards);
            if (_rewardRerollButton != null) _rewardRerollButton.gameObject.SetActive(hasRewards);
            _rewardEmptyFallback.SetActive(!hasRewards);

            if (!hasRewards)
            {
                _inspectedRewardRelic = RelicType.None;
                if (_rewardRelicInfoRoot != null) _rewardRelicInfoRoot.SetActive(false);
                return;
            }

            RefreshRewardHeroStatsStrip(run);
            RefreshRewardOwnedRelicsStrip(run);

            for (int i = 0; i < MaxRewardCards; i++)
            {
                RewardCardSlot slot = _rewardCards[i];
                bool active = i < pendingCount;
                slot.Root.SetActive(active);
                if (!active) continue;

                RewardOption opt = run.PendingRewards[i];
                bool isRelic = opt.GrantedRelic != RelicType.None;
                Color accent = BattleUiDescriptions.GetRewardTierColor(opt.Tier);
                if (slot.CardBg != null)
                {
                    slot.CardBg.sprite = UguiThemeFactory.GetTierCardSprite(opt.Tier);
                    slot.CardBg.type = UnityEngine.UI.Image.Type.Sliced;
                    slot.CardBg.pixelsPerUnitMultiplier = 1f;
                    slot.CardBg.color = Color.white;
                }
                slot.BorderOutline.gameObject.SetActive(false);
                slot.BadgeBg.color = new Color(accent.r * 0.45f, accent.g * 0.45f, accent.b * 0.45f, 0.96f);

                string tierUpper = opt.Tier == RewardTier.Diamond
                    ? "KIM CƯƠNG"
                    : (opt.Tier == RewardTier.Gold ? "VÀNG" : "BẠC");
                slot.BadgeText.text = isRelic ? $"DI VẬT {tierUpper}" : $"MẢNH CHỈ SỐ {tierUpper}";

                Sprite iconSprite = UiIconCatalog.GetUpgradeRewardIcon(opt);
                Sprite socketSprite = UiIconCatalog.GetTierSocketSprite(opt.Tier);
                if (slot.IconImage != null)
                {
                    slot.IconImage.sprite = iconSprite;
                    slot.IconImage.gameObject.SetActive(iconSprite != null);
                }
                if (slot.IconFrame != null)
                {
                    slot.IconFrame.gameObject.SetActive(iconSprite != null);
                    if (socketSprite != null)
                    {
                        slot.IconFrame.sprite = socketSprite;
                        slot.IconFrame.type = socketSprite.border != Vector4.zero
                            ? UnityEngine.UI.Image.Type.Sliced
                            : UnityEngine.UI.Image.Type.Simple;
                        slot.IconFrame.pixelsPerUnitMultiplier = 1.4f;
                        slot.IconFrame.preserveAspect = true;
                        slot.IconFrame.color = Color.white;
                        if (slot.IconOutline != null) slot.IconOutline.gameObject.SetActive(false);
                    }
                    else
                    {
                        slot.IconFrame.color = new Color(0.14f, 0.18f, 0.26f, 0.96f);
                        if (slot.IconOutline != null)
                        {
                            slot.IconOutline.color = accent;
                            slot.IconOutline.gameObject.SetActive(true);
                        }
                    }
                }

                string viDesc = BattleUiDescriptions.GetRewardDescriptionVi(opt);
                slot.TitleText.text = opt.Title ?? string.Empty;
                slot.DescText.text = isRelic
                    ? viDesc
                    : $"{viDesc}\n<color=#B8A992>Hiệu lực suốt Run này ({BattleUiDescriptions.GetRewardTierLabelVi(opt.Tier)}).</color>";

                if (slot.SelectButtonLabel != null)
                {
                    slot.SelectButtonLabel.text = isRelic ? "NHẬN DI VẬT" : "NHẬN MẢNH CHỈ SỐ";
                }
            }

            if (_rewardRerollButton != null && _rewardRerollButtonLabel != null)
            {
                int rerollCost = RelicTierCatalog.GetRewardRerollGoldCost(rerollCount);
                bool canReroll = rerollCost == 0 || gold >= rerollCost;
                _rewardRerollButton.interactable = canReroll;
                _rewardRerollButtonLabel.text = rerollCost == 0
                    ? "ĐỔI THƯỞNG (MIỄN PHÍ 1/1)"
                    : (canReroll
                        ? $"ĐỔI THƯỞNG ({rerollCost} Vàng)"
                        : $"ĐỔI THƯỞNG ({rerollCost} Vàng - Thiếu Vàng)");
                UnityEngine.UI.Image btnImg = _rewardRerollButton.GetComponent<UnityEngine.UI.Image>();
                if (btnImg != null)
                {
                    btnImg.sprite = rerollCost == 0
                        ? UguiThemeFactory.GetGoldButtonSprite()
                        : (canReroll ? UguiThemeFactory.GetRivetedTealButtonSprite() : UguiThemeFactory.GetRivetedMutedButtonSprite());
                    btnImg.color = Color.white;
                }
            }
        }

        private void RefreshRewardHeroStatsStrip(RunState run)
        {
            if (_rewardHeroStatsStripRoot == null || run == null || run.PlayerRoster == null) return;

            if (_cachedBattleHudView == null)
            {
                _cachedBattleHudView = FindFirstObjectByType<BattleHudView>();
            }

            List<UnitState> roster = run.PlayerRoster;
            int count = Mathf.Min(roster.Count, MaxShopPreviewHeroes);
            int maxDmg = 1;
            int maxTaken = 1;
            bool isBattleScope = true;

            int[] dmgs = new int[MaxShopPreviewHeroes];
            int[] takens = new int[MaxShopPreviewHeroes];

            for (int i = 0; i < count; i++)
            {
                UnitState u = roster[i];
                if (u == null) continue;
                int d = 0;
                int t = 0;
                if (_cachedBattleHudView != null)
                {
                    _cachedBattleHudView.GetHeroRewardModalStats(u.InstanceId, out d, out t, out _, out bool battleScope);
                    if (i == 0) isBattleScope = battleScope;
                }
                dmgs[i] = d;
                takens[i] = t;
                if (d > maxDmg) maxDmg = d;
                if (t > maxTaken) maxTaken = t;
            }

            if (_rewardHeroStatsTitleText != null)
            {
                _rewardHeroStatsTitleText.text = isBattleScope
                    ? "THỐNG KÊ TRẬN ĐẤU  •  GÂY SÁT THƯƠNG & CHỊU ĐÒN"
                    : "THỐNG KÊ CHIẾN DỊCH  •  GÂY SÁT THƯƠNG & CHỊU ĐÒN";
            }

            for (int i = 0; i < MaxShopPreviewHeroes; i++)
            {
                RewardHeroStatSlot slot = _rewardHeroStatSlots[i];
                if (slot == null) continue;

                bool active = i < count && roster[i] != null;
                slot.Root.SetActive(active);
                if (!active)
                {
                    slot.BoundUnitId = null;
                    continue;
                }

                UnitState u = roster[i];
                slot.BoundUnitId = u.InstanceId;
                slot.NameText.text = u.Name ?? u.Role.ToString();
                slot.NameText.color = u.IsAlive ? UguiThemeFactory.TextPrimary : UguiThemeFactory.TextMuted;
                slot.Outline.color = u.IsAlive ? GetRewardHeroRoleColor(u.Role) : UguiThemeFactory.EnemyCrimson;

                slot.DmgText.text = $"Gây ST: {dmgs[i]}";
                slot.TakenText.text = $"Chịu đòn: {takens[i]}";

                float dmgRatio = dmgs[i] > 0 ? Mathf.Clamp01((float)dmgs[i] / maxDmg) : 0f;
                float takenRatio = takens[i] > 0 ? Mathf.Clamp01((float)takens[i] / maxTaken) : 0f;
                slot.DmgBarFill.anchorMax = new Vector2(dmgRatio, 1f);
                slot.TakenBarFill.anchorMax = new Vector2(takenRatio, 1f);

                if (slot.KoBadge != null)
                {
                    slot.KoBadge.SetActive(!u.IsAlive);
                }

                if (UnitSpriteAnimationSet.TryGetPortrait(u, out Sprite portrait))
                {
                    slot.PortraitIcon.sprite = portrait;
                    slot.PortraitIcon.color = u.IsAlive ? Color.white : new Color(0.45f, 0.45f, 0.48f, 0.78f);
                    slot.PortraitIcon.gameObject.SetActive(true);
                }
                else
                {
                    slot.PortraitIcon.gameObject.SetActive(false);
                }
            }
        }

        private static Color GetRewardHeroRoleColor(UnitRole role)
        {
            switch (role)
            {
                case UnitRole.Guardian: return new Color(0.24f, 0.56f, 0.96f, 1f);
                case UnitRole.Vanguard: return new Color(0.94f, 0.42f, 0.16f, 1f);
                case UnitRole.Ranger:   return new Color(0.20f, 0.76f, 0.42f, 1f);
                case UnitRole.Mage:     return new Color(0.68f, 0.36f, 0.96f, 1f);
                case UnitRole.Medic:    return new Color(0.18f, 0.78f, 0.72f, 1f);
                default:                return UguiThemeFactory.CardBorderBronze;
            }
        }

        private void OnClickRewardHeroStatCard(int index)
        {
            if (index < 0 || index >= _rewardHeroStatSlots.Length) return;
            RewardHeroStatSlot slot = _rewardHeroStatSlots[index];
            if (slot == null || string.IsNullOrEmpty(slot.BoundUnitId)) return;

            PlayClickSfx();
            float now = Time.unscaledTime;
            bool isDoubleClick = string.Equals(_lastRewardHeroClickId, slot.BoundUnitId, StringComparison.Ordinal) &&
                                 (now - _lastRewardHeroClickTime) <= 0.42f;
            _lastRewardHeroClickId = slot.BoundUnitId;
            _lastRewardHeroClickTime = now;

            if (!isDoubleClick) return;

            _lastRewardHeroClickId = null;
            HeroDetailModalView heroModal = FindFirstObjectByType<HeroDetailModalView>();
            if (heroModal != null)
            {
                heroModal.OpenForHero(slot.BoundUnitId, fromCampaignMap: true, fromBattlePrep: false);
            }
        }

        private void RefreshRewardOwnedRelicsStrip(RunState run)
        {
            List<RelicType> owned = run != null ? run.CollectedRelics : null;
            int count = owned != null ? Math.Min(owned.Count, MaxRewardMiniRelics) : 0;

            if (_rewardOwnedEmptyText != null)
            {
                _rewardOwnedEmptyText.gameObject.SetActive(count == 0);
            }

            bool inspectedStillValid = false;
            for (int i = 0; i < MaxRewardMiniRelics; i++)
            {
                RewardMiniRelicSlot mSlot = _rewardMiniRelics[i];
                if (mSlot == null) continue;
                bool active = i < count && owned[i] != RelicType.None;
                mSlot.Root.SetActive(active);
                if (!active)
                {
                    mSlot.BoundRelic = RelicType.None;
                    continue;
                }

                RelicType r = owned[i];
                mSlot.BoundRelic = r;
                if (r == _inspectedRewardRelic) inspectedStillValid = true;

                RewardTier tier = RelicTierCatalog.GetTier(r);
                Sprite sockSprite = UiIconCatalog.GetTierSocketSprite(tier);
                if (mSlot.SocketImage != null)
                {
                    mSlot.SocketImage.sprite = sockSprite;
                    mSlot.SocketImage.color = Color.white;
                }
                if (mSlot.IconImage != null)
                {
                    mSlot.IconImage.sprite = UiIconCatalog.GetRelicIcon(r);
                    mSlot.IconImage.color = Color.white;
                }
                if (mSlot.SelectedRing != null)
                {
                    mSlot.SelectedRing.gameObject.SetActive(r == _inspectedRewardRelic);
                }
            }

            if (!inspectedStillValid)
            {
                _inspectedRewardRelic = RelicType.None;
            }
            RefreshRewardRelicInfoBox();
        }

        private void OnClickRewardMiniRelic(int index)
        {
            PlayClickSfx();
            if (index < 0 || index >= _rewardMiniRelics.Length || _rewardMiniRelics[index] == null) return;
            RelicType r = _rewardMiniRelics[index].BoundRelic;
            if (r == RelicType.None) return;

            _inspectedRewardRelic = (_inspectedRewardRelic == r) ? RelicType.None : r;
            for (int i = 0; i < _rewardMiniRelics.Length; i++)
            {
                if (_rewardMiniRelics[i] != null && _rewardMiniRelics[i].SelectedRing != null && _rewardMiniRelics[i].Root.activeSelf)
                {
                    _rewardMiniRelic_SetSelected(_rewardMiniRelics[i], _rewardMiniRelics[i].BoundRelic == _inspectedRewardRelic);
                }
            }
            RefreshRewardRelicInfoBox();
        }

        private static void _rewardMiniRelic_SetSelected(RewardMiniRelicSlot mSlot, bool sel)
        {
            mSlot.SelectedRing.gameObject.SetActive(sel);
        }

        private void CloseRewardRelicInfo()
        {
            CloseRewardRelicInfo(true);
        }

        private void CloseRewardRelicInfo(bool playSfx)
        {
            if (playSfx) PlayClickSfx();
            _inspectedRewardRelic = RelicType.None;
            for (int i = 0; i < _rewardMiniRelics.Length; i++)
            {
                if (_rewardMiniRelics[i] != null && _rewardMiniRelics[i].SelectedRing != null)
                {
                    _rewardMiniRelics[i].SelectedRing.gameObject.SetActive(false);
                }
            }
            RefreshRewardRelicInfoBox();
        }

        private bool IsPointerOverAnyRewardMiniRelic(Vector2 screenPos)
        {
            Camera uiCam = (_rewardCanvas != null && _rewardCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                ? _rewardCanvas.worldCamera
                : null;
            for (int i = 0; i < _rewardMiniRelics.Length; i++)
            {
                RewardMiniRelicSlot mSlot = _rewardMiniRelics[i];
                if (mSlot == null || mSlot.Root == null || !mSlot.Root.activeInHierarchy || mSlot.SocketImage == null)
                {
                    continue;
                }
                if (RectTransformUtility.RectangleContainsScreenPoint(mSlot.SocketImage.rectTransform, screenPos, uiCam))
                {
                    return true;
                }
            }
            return false;
        }

        private void RefreshRewardRelicInfoBox()
        {
            if (_rewardRelicInfoRoot == null) return;
            if (_inspectedRewardRelic == RelicType.None)
            {
                _rewardRelicInfoRoot.SetActive(false);
                return;
            }

            _rewardRelicInfoRoot.SetActive(true);
            RewardTier tier = RelicTierCatalog.GetTier(_inspectedRewardRelic);
            Color tierCol = BattleUiDescriptions.GetRewardTierColor(tier);
            if (_rewardRelicInfoOutline != null) _rewardRelicInfoOutline.color = tierCol;
            if (_rewardRelicInfoSocket != null)
            {
                _rewardRelicInfoSocket.sprite = UiIconCatalog.GetTierSocketSprite(tier);
                _rewardRelicInfoSocket.color = Color.white;
            }
            if (_rewardRelicInfoIcon != null)
            {
                _rewardRelicInfoIcon.sprite = UiIconCatalog.GetRelicIcon(_inspectedRewardRelic);
            }
            if (_rewardRelicInfoTitleText != null)
            {
                _rewardRelicInfoTitleText.text = BattleUiDescriptions.GetRelicTitle(_inspectedRewardRelic);
            }
            if (_rewardRelicInfoTierText != null)
            {
                string hex = BattleUiDescriptions.GetRewardTierHex(tier);
                _rewardRelicInfoTierText.text = $"<color={hex}>{BattleUiDescriptions.GetRewardTierLabelVi(tier)}</color>";
            }
            if (_rewardRelicInfoDescText != null)
            {
                _rewardRelicInfoDescText.text = BattleUiDescriptions.GetRelicDescriptionVi(_inspectedRewardRelic);
            }
        }

        private void OnClickSelectReward(int index)
        {
            PlayClickSfx();
            if (sandboxController == null) return;
            sandboxController.SelectRewardOption(index);
            _rewardDirty = true;
        }

        private void OnClickRerollRewards()
        {
            PlayClickSfx();
            if (sandboxController == null) return;
            if (sandboxController.RerollPostBattleRewards())
            {
                _rewardDirty = true;
            }
        }

        private void OnClickRewardEmptyReturn()
        {
            PlayClickSfx();
            if (sandboxController == null) return;
            sandboxController.ScreenMode = SandboxScreenMode.CampaignMap;
        }

        // =========================================================================
        // 1B. DEDICATED GOLD-MINER-STYLE WARBAND SHOP CANVAS (sortingOrder = 32)
        // =========================================================================

        private void BuildShopCanvas()
        {
            _shopCanvas = UguiThemeFactory.CreateOverlayCanvas("WarbandShopCanvas", 32);
            RectTransform root = _shopCanvas.GetComponent<RectTransform>();

            UnityEngine.UI.Image dimmer = UguiThemeFactory.CreatePanel(
                "DimmerBackdrop",
                root,
                new Color(0f, 0f, 0f, 0.84f),
                false);
            dimmer.raycastTarget = true;
            StretchFull(dimmer.rectTransform, 0f, 0f);

            UnityEngine.UI.Image card = UguiThemeFactory.CreateThemedPanel(
                "ShopModalCard",
                dimmer.rectTransform,
                UguiThemeFactory.GetShopBackdropSprite(),
                Color.white,
                sliced: false);
            card.preserveAspect = false;
            RectTransform cardRt = card.rectTransform;
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(1560f, 896f);
            cardRt.anchoredPosition = Vector2.zero;
            UguiThemeFactory.CreateOutlineFrame("OuterBronzeBorder", cardRt, UguiThemeFactory.BorderBronze);

            // Soft top header scrim for legible HUD metrics
            UnityEngine.UI.Image topScrim = UguiThemeFactory.CreatePanel(
                "TopHeaderScrim",
                cardRt,
                new Color(0.06f, 0.04f, 0.03f, 0.72f),
                false);
            topScrim.raycastTarget = false;
            RectTransform tsRt = topScrim.rectTransform;
            tsRt.anchorMin = new Vector2(0f, 1f);
            tsRt.anchorMax = new Vector2(1f, 1f);
            tsRt.pivot = new Vector2(0.5f, 1f);
            tsRt.offsetMin = new Vector2(8f, -108f);
            tsRt.offsetMax = new Vector2(-8f, -8f);

            // Top-Left: Run Gold Pill + Shop Level & Odds Panel
            UnityEngine.UI.Image shopGoldPill = UguiThemeFactory.CreatePanel(
                "ShopGoldPill",
                cardRt,
                new Color(0.11f, 0.08f, 0.06f, 0.94f),
                true);
            shopGoldPill.raycastTarget = false;
            RectTransform sgpRt = shopGoldPill.rectTransform;
            sgpRt.anchorMin = new Vector2(0f, 1f);
            sgpRt.anchorMax = new Vector2(0f, 1f);
            sgpRt.pivot = new Vector2(0f, 1f);
            sgpRt.sizeDelta = new Vector2(190f, 56f);
            sgpRt.anchoredPosition = new Vector2(30f, -26f);
            UguiThemeFactory.CreateOutlineFrame("Outline", sgpRt, UguiThemeFactory.AccentGold);

            Sprite coinSprite = UiIconCatalog.GetGoldCoinIcon();
            UnityEngine.UI.Image goldCoinImg = UguiThemeFactory.CreatePanel("GoldCoinIcon", sgpRt, Color.white, false);
            goldCoinImg.sprite = coinSprite;
            goldCoinImg.preserveAspect = true;
            goldCoinImg.raycastTarget = false;
            goldCoinImg.gameObject.SetActive(coinSprite != null);
            RectTransform gciRt = goldCoinImg.rectTransform;
            gciRt.anchorMin = new Vector2(0f, 0.5f);
            gciRt.anchorMax = new Vector2(0f, 0.5f);
            gciRt.pivot = new Vector2(0f, 0.5f);
            gciRt.sizeDelta = new Vector2(32f, 32f);
            gciRt.anchoredPosition = new Vector2(10f, 0f);

            _shopGoldText = UguiThemeFactory.CreateTmpText(
                "ShopGoldText",
                sgpRt,
                string.Empty,
                19f,
                UguiThemeFactory.EnergyGold,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            _shopGoldText.richText = true;
            RectTransform sgtRt = _shopGoldText.rectTransform;
            sgtRt.anchorMin = Vector2.zero;
            sgtRt.anchorMax = Vector2.one;
            sgtRt.offsetMin = new Vector2(coinSprite != null ? 48f : 12f, 2f);
            sgtRt.offsetMax = new Vector2(-10f, -2f);

            // Shop Level & Drop Rate Odds mini box
            UnityEngine.UI.Image shopLvBox = UguiThemeFactory.CreatePanel(
                "ShopLevelOddsBox",
                cardRt,
                new Color(0.11f, 0.08f, 0.06f, 0.94f),
                true);
            shopLvBox.raycastTarget = false;
            RectTransform slbRt = shopLvBox.rectTransform;
            slbRt.anchorMin = new Vector2(0f, 1f);
            slbRt.anchorMax = new Vector2(0f, 1f);
            slbRt.pivot = new Vector2(0f, 1f);
            slbRt.sizeDelta = new Vector2(408f, 64f);
            slbRt.anchoredPosition = new Vector2(232f, -22f);
            UguiThemeFactory.CreateOutlineFrame("Outline", slbRt, UguiThemeFactory.BorderBronze);

            _shopLevelTitleText = UguiThemeFactory.CreateTmpText(
                "ShopLevelTitle",
                slbRt,
                string.Empty,
                14.5f,
                UguiThemeFactory.TextPrimary,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            _shopLevelTitleText.richText = true;
            RectTransform sltRt = _shopLevelTitleText.rectTransform;
            sltRt.anchorMin = new Vector2(0f, 0.5f);
            sltRt.anchorMax = new Vector2(1f, 1f);
            sltRt.offsetMin = new Vector2(14f, 0f);
            sltRt.offsetMax = new Vector2(-12f, -4f);

            _shopLevelOddsText = UguiThemeFactory.CreateTmpText(
                "ShopLevelOdds",
                slbRt,
                string.Empty,
                14f,
                UguiThemeFactory.TextMuted,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            _shopLevelOddsText.richText = true;
            _shopLevelOddsText.enableAutoSizing = true;
            _shopLevelOddsText.fontSizeMin = 12f;
            _shopLevelOddsText.fontSizeMax = 14.5f;
            RectTransform sloRt = _shopLevelOddsText.rectTransform;
            sloRt.anchorMin = new Vector2(0f, 0f);
            sloRt.anchorMax = new Vector2(1f, 0.52f);
            sloRt.offsetMin = new Vector2(14f, 5f);
            sloRt.offsetMax = new Vector2(-12f, 0f);

            // Top-Center Title
            TextMeshProUGUI title = UguiThemeFactory.CreateTmpText(
                "ShopTitle",
                cardRt,
                "CỬA HÀNG",
                33f,
                Color.white,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            UguiThemeFactory.ApplyTitleGradient(
                title,
                new Color(1.00f, 0.94f, 0.62f, 1f),
                new Color(0.92f, 0.54f, 0.06f, 1f));
            RectTransform titleRt = title.rectTransform;
            titleRt.anchorMin = new Vector2(0.5f, 1f);
            titleRt.anchorMax = new Vector2(0.5f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.sizeDelta = new Vector2(460f, 48f);
            titleRt.anchoredPosition = new Vector2(130f, -28f);

            // Top-Right "TIẾP TỤC" CTA button (classic Gold Miner continue action)
            _shopLeaveButton = UguiThemeFactory.CreateThemedButton(
                "ContinueShopButton",
                cardRt,
                "TIẾP TỤC",
                UguiThemeFactory.GetGoldButtonSprite(),
                Color.white,
                19f);
            RectTransform leaveRt = _shopLeaveButton.GetComponent<RectTransform>();
            leaveRt.anchorMin = new Vector2(1f, 1f);
            leaveRt.anchorMax = new Vector2(1f, 1f);
            leaveRt.pivot = new Vector2(1f, 1f);
            leaveRt.sizeDelta = new Vector2(216f, 54f);
            leaveRt.anchoredPosition = new Vector2(-30f, -26f);
            _shopLeaveButton.onClick.AddListener(OnClickLeaveShop);

            // -----------------------------------------------------------------
            // RIGHT COLUMN (~324px): Gold Miner Merchant + Speech Bubble + 5-Hero HP
            // -----------------------------------------------------------------
            RectTransform rightColRt = UguiThemeFactory.CreateRect("ShopMerchantColumn", cardRt);
            rightColRt.anchorMin = new Vector2(1f, 0f);
            rightColRt.anchorMax = new Vector2(1f, 1f);
            rightColRt.pivot = new Vector2(1f, 0.5f);
            rightColRt.offsetMin = new Vector2(-354f, 24f);
            rightColRt.offsetMax = new Vector2(-26f, -120f);

            UnityEngine.UI.Image bubbleBg = UguiThemeFactory.CreatePanel(
                "MerchantSpeechBubble",
                rightColRt,
                new Color(0.96f, 0.92f, 0.83f, 0.98f),
                true);
            bubbleBg.raycastTarget = false;
            RectTransform bbRt = bubbleBg.rectTransform;
            bbRt.anchorMin = new Vector2(0.5f, 1f);
            bbRt.anchorMax = new Vector2(0.5f, 1f);
            bbRt.pivot = new Vector2(0.5f, 1f);
            bbRt.sizeDelta = new Vector2(316f, 146f);
            bbRt.anchoredPosition = new Vector2(0f, -4f);
            UguiThemeFactory.CreateOutlineFrame("BubbleOutline", bbRt, new Color(0.32f, 0.22f, 0.14f, 0.96f));

            _shopSpeechText = UguiThemeFactory.CreateTmpText(
                "MerchantSpeechText",
                bbRt,
                "Chào lữ khách! Chọn món rồi nhấn TIẾP TỤC khi đã sẵn sàng.",
                16f,
                new Color(0.16f, 0.11f, 0.08f, 1f),
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            _shopSpeechText.richText = true;
            _shopSpeechText.enableAutoSizing = true;
            _shopSpeechText.fontSizeMin = 13.5f;
            _shopSpeechText.fontSizeMax = 17.5f;
            StretchFull(_shopSpeechText.rectTransform, 14f, 10f);

            Sprite merchantSprite = UiIconCatalog.GetShopMerchantPortrait();
            UnityEngine.UI.Image merchantImg = UguiThemeFactory.CreatePanel("MerchantPortrait", rightColRt, Color.white, false);
            merchantImg.sprite = merchantSprite;
            merchantImg.preserveAspect = true;
            merchantImg.raycastTarget = false;
            merchantImg.gameObject.SetActive(merchantSprite != null);
            RectTransform merchRt = merchantImg.rectTransform;
            merchRt.anchorMin = new Vector2(0.5f, 1f);
            merchRt.anchorMax = new Vector2(0.5f, 1f);
            merchRt.pivot = new Vector2(0.5f, 1f);
            merchRt.sizeDelta = new Vector2(256f, 256f);
            merchRt.anchoredPosition = new Vector2(0f, -158f);

            // Compact 5-Hero Roster Status Panel (bottom-right)
            UnityEngine.UI.Image rosterBox = UguiThemeFactory.CreatePanel(
                "ShopRosterStatusBox",
                rightColRt,
                new Color(0.10f, 0.07f, 0.05f, 0.93f),
                true);
            rosterBox.raycastTarget = false;
            RectTransform rbRt = rosterBox.rectTransform;
            rbRt.anchorMin = new Vector2(0f, 0f);
            rbRt.anchorMax = new Vector2(1f, 0f);
            rbRt.pivot = new Vector2(0.5f, 0f);
            rbRt.sizeDelta = new Vector2(0f, 306f);
            rbRt.anchoredPosition = Vector2.zero;
            UguiThemeFactory.CreateOutlineFrame("Outline", rbRt, UguiThemeFactory.BorderBronze);

            TextMeshProUGUI rosterHeader = UguiThemeFactory.CreateTmpText(
                "RosterStatusHeader",
                rbRt,
                "TÌNH TRẠNG ĐỘI HÌNH",
                13.5f,
                UguiThemeFactory.AccentGold,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            SetTopAnchored(rosterHeader.rectTransform, 8f, 22f, 10f);

            RectTransform rosterListRt = UguiThemeFactory.CreateRect("HeroRows", rbRt);
            rosterListRt.anchorMin = Vector2.zero;
            rosterListRt.anchorMax = Vector2.one;
            rosterListRt.offsetMin = new Vector2(10f, 8f);
            rosterListRt.offsetMax = new Vector2(-10f, -34f);

            UnityEngine.UI.VerticalLayoutGroup vList = rosterListRt.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vList.spacing = 6f;
            vList.childAlignment = TextAnchor.UpperCenter;
            vList.childControlWidth = true;
            vList.childControlHeight = false;
            vList.childForceExpandWidth = true;
            vList.childForceExpandHeight = false;

            for (int h = 0; h < MaxShopPreviewHeroes; h++)
            {
                ShopHeroHpSlot hs = new ShopHeroHpSlot();
                UnityEngine.UI.Image hCard = UguiThemeFactory.CreatePanel($"ShopHeroHp_{h}", rosterListRt, new Color(0.16f, 0.12f, 0.09f, 0.96f), true);
                hCard.raycastTarget = false;
                hCard.rectTransform.sizeDelta = new Vector2(0f, 46f);
                hs.Root = hCard.gameObject;
                hs.Outline = UguiThemeFactory.CreateOutlineFrame("Outline", hCard.rectTransform, UguiThemeFactory.CardBorderBronze);

                UnityEngine.UI.Image port = UguiThemeFactory.CreatePanel("Portrait", hCard.rectTransform, Color.white, false);
                port.preserveAspect = true;
                port.raycastTarget = false;
                RectTransform pRt = port.rectTransform;
                pRt.anchorMin = new Vector2(0f, 0.5f);
                pRt.anchorMax = new Vector2(0f, 0.5f);
                pRt.pivot = new Vector2(0f, 0.5f);
                pRt.sizeDelta = new Vector2(36f, 36f);
                pRt.anchoredPosition = new Vector2(6f, 0f);
                hs.PortraitIcon = port;

                hs.NameText = UguiThemeFactory.CreateTmpText(
                    "Name",
                    hCard.rectTransform,
                    string.Empty,
                    13.5f,
                    UguiThemeFactory.TextPrimary,
                    TextAnchor.MiddleLeft,
                    FontStyle.Bold);
                RectTransform nRt = hs.NameText.rectTransform;
                nRt.anchorMin = new Vector2(0f, 0.5f);
                nRt.anchorMax = new Vector2(1f, 1f);
                nRt.offsetMin = new Vector2(48f, 0f);
                nRt.offsetMax = new Vector2(-8f, -2f);

                UnityEngine.UI.Image track = UguiThemeFactory.CreatePanel("HpTrack", hCard.rectTransform, new Color(0.06f, 0.04f, 0.03f, 1f), false);
                track.raycastTarget = false;
                RectTransform tRt = track.rectTransform;
                tRt.anchorMin = new Vector2(0f, 0f);
                tRt.anchorMax = new Vector2(1f, 0.48f);
                tRt.offsetMin = new Vector2(48f, 5f);
                tRt.offsetMax = new Vector2(-8f, -2f);

                UnityEngine.UI.Image fill = UguiThemeFactory.CreatePanel("HpFill", tRt, UguiThemeFactory.HpGreen, false);
                fill.raycastTarget = false;
                hs.HpFillRect = fill.rectTransform;
                StretchFull(hs.HpFillRect, 0f, 0f);

                hs.HpDeltaText = UguiThemeFactory.CreateTmpText(
                    "HpDelta",
                    tRt,
                    string.Empty,
                    12f,
                    Color.white,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                hs.HpDeltaText.richText = true;
                hs.HpDeltaText.enableAutoSizing = true;
                hs.HpDeltaText.fontSizeMin = 10f;
                hs.HpDeltaText.fontSizeMax = 12.5f;
                StretchFull(hs.HpDeltaText.rectTransform, 2f, 0f);

                hs.Root.SetActive(false);
                _shopHeroPreviewSlots[h] = hs;
            }

            // -----------------------------------------------------------------
            // LEFT-CENTER AREA (~1158px wide): Two Shelves (1 Buy Per Shelf)
            // -----------------------------------------------------------------
            RectTransform shelvesRt = UguiThemeFactory.CreateRect("ShopShelvesArea", cardRt);
            shelvesRt.anchorMin = new Vector2(0f, 0f);
            shelvesRt.anchorMax = new Vector2(1f, 1f);
            shelvesRt.offsetMin = new Vector2(30f, 24f);
            shelvesRt.offsetMax = new Vector2(-372f, -118f);

            // SHELF 1 HEADER (width 966px left-aligned so the Reroll button sits cleanly in open counter bay left of Merchant)
            UnityEngine.UI.Image shelf1Hdr = UguiThemeFactory.CreatePanel(
                "Shelf1HeaderBg",
                shelvesRt,
                new Color(0.10f, 0.07f, 0.05f, 0.88f),
                true);
            shelf1Hdr.raycastTarget = false;
            RectTransform s1hRt = shelf1Hdr.rectTransform;
            s1hRt.anchorMin = new Vector2(0f, 1f);
            s1hRt.anchorMax = new Vector2(0f, 1f);
            s1hRt.pivot = new Vector2(0f, 1f);
            s1hRt.sizeDelta = new Vector2(966f, 44f);
            s1hRt.anchoredPosition = new Vector2(0f, 0f);
            UguiThemeFactory.CreateOutlineFrame("Outline", s1hRt, UguiThemeFactory.BorderBronze);

            _shopMainShelfStatusText = UguiThemeFactory.CreateTmpText(
                "Shelf1HeaderText",
                s1hRt,
                string.Empty,
                16f,
                UguiThemeFactory.TextPrimary,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            _shopMainShelfStatusText.richText = true;
            RectTransform s1tRt = _shopMainShelfStatusText.rectTransform;
            s1tRt.anchorMin = new Vector2(0f, 0f);
            s1tRt.anchorMax = new Vector2(1f, 1f);
            s1tRt.offsetMin = new Vector2(16f, 2f);
            s1tRt.offsetMax = new Vector2(-16f, -2f);

            // Prominent Emerald-Teal Riveted Reroll Button positioned right to the left of the Merchant's open hand!
            _shopRerollButton = UguiThemeFactory.CreateThemedButton(
                "ShopRerollButton",
                shelvesRt,
                "ĐỔI HÀNG\n25 VÀNG",
                UguiThemeFactory.GetRivetedTealButtonSprite(),
                Color.white,
                18.5f);
            _shopRerollButtonLabel = _shopRerollButton.GetComponentInChildren<TextMeshProUGUI>();
            if (_shopRerollButtonLabel != null)
            {
                _shopRerollButtonLabel.richText = true;
                _shopRerollButtonLabel.enableAutoSizing = true;
                _shopRerollButtonLabel.fontSizeMin = 14.5f;
                _shopRerollButtonLabel.fontSizeMax = 20f;
                _shopRerollButtonLabel.rectTransform.offsetMin = new Vector2(24f, 6f);
                _shopRerollButtonLabel.rectTransform.offsetMax = new Vector2(-24f, -6f);
            }
            RectTransform srBtnRt = _shopRerollButton.GetComponent<RectTransform>();
            srBtnRt.anchorMin = new Vector2(1f, 1f);
            srBtnRt.anchorMax = new Vector2(1f, 1f);
            srBtnRt.pivot = new Vector2(1f, 1f);
            srBtnRt.sizeDelta = new Vector2(180f, 102f);
            srBtnRt.anchoredPosition = new Vector2(0f, -182f);
            _shopRerollButton.onClick.AddListener(OnClickRerollShop);

            // SHELF 1 CARDS ROW (3 items left-aligned, 312x402px each = 966px)
            RectTransform cardsRowRt = UguiThemeFactory.CreateRect("ShopShelf1Row", shelvesRt);
            _shopCardsContainer = cardsRowRt.gameObject;
            cardsRowRt.anchorMin = new Vector2(0f, 1f);
            cardsRowRt.anchorMax = new Vector2(0f, 1f);
            cardsRowRt.pivot = new Vector2(0f, 1f);
            cardsRowRt.sizeDelta = new Vector2(966f, 408f);
            cardsRowRt.anchoredPosition = new Vector2(0f, -52f);

            UnityEngine.UI.HorizontalLayoutGroup rowLayout = cardsRowRt.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            rowLayout.spacing = 15f;
            rowLayout.childAlignment = TextAnchor.MiddleLeft;
            rowLayout.childControlWidth = false;
            rowLayout.childControlHeight = false;
            rowLayout.childForceExpandWidth = false;
            rowLayout.childForceExpandHeight = false;

            for (int i = 0; i < MaxRewardCards; i++)
            {
                int capturedIndex = i;
                RewardCardSlot slot = new RewardCardSlot();

                UnityEngine.UI.Image slotBg = UguiThemeFactory.CreateThemedPanel(
                    $"ShopCard_{i}",
                    cardsRowRt,
                    UguiThemeFactory.GetTierCardSprite(RewardTier.Silver),
                    Color.white);
                slotBg.raycastTarget = true;
                RectTransform slotRt = slotBg.rectTransform;
                slotRt.sizeDelta = new Vector2(312f, 402f);

                slot.Root = slotBg.gameObject;
                slot.CardBg = slotBg;
                UiHoverTrigger cardHover = slotBg.gameObject.AddComponent<UiHoverTrigger>();
                cardHover.OnEnter = () => OnHoverShopMainOffer(capturedIndex);

                slot.BorderOutline = UguiThemeFactory.CreateOutlineFrame("Outline", slotRt, Color.white);
                slot.BorderOutline.gameObject.SetActive(false);

                slot.BadgeBg = UguiThemeFactory.CreatePanel("TierBadge", slotRt, UguiThemeFactory.AccentGold, true);
                slot.BadgeBg.raycastTarget = false;
                RectTransform badgeRt = slot.BadgeBg.rectTransform;
                badgeRt.anchorMin = new Vector2(0.5f, 1f);
                badgeRt.anchorMax = new Vector2(0.5f, 1f);
                badgeRt.pivot = new Vector2(0.5f, 1f);
                badgeRt.sizeDelta = new Vector2(260f, 28f);
                badgeRt.anchoredPosition = new Vector2(0f, -20f);

                slot.BadgeText = UguiThemeFactory.CreateTmpText(
                    "BadgeLabel",
                    badgeRt,
                    string.Empty,
                    13.5f,
                    Color.white,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                StretchFull(slot.BadgeText.rectTransform, 6f, 2f);

                slot.TitleText = UguiThemeFactory.CreateTmpText(
                    "CardTitle",
                    slotRt,
                    string.Empty,
                    20f,
                    UguiThemeFactory.TextPrimary,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                slot.TitleText.enableAutoSizing = true;
                slot.TitleText.fontSizeMin = 16f;
                slot.TitleText.fontSizeMax = 23f;
                slot.TitleText.overflowMode = TextOverflowModes.Truncate;
                RectTransform cardTitleRt = slot.TitleText.rectTransform;
                cardTitleRt.anchorMin = new Vector2(0f, 1f);
                cardTitleRt.anchorMax = new Vector2(1f, 1f);
                cardTitleRt.pivot = new Vector2(0.5f, 1f);
                cardTitleRt.offsetMin = new Vector2(22f, -90f);
                cardTitleRt.offsetMax = new Vector2(-22f, -52f);

                slot.IconFrame = UguiThemeFactory.CreatePanel("IconSocket", slotRt, Color.white, true);
                slot.IconFrame.raycastTarget = false;
                RectTransform ifRt = slot.IconFrame.rectTransform;
                ifRt.anchorMin = new Vector2(0.5f, 1f);
                ifRt.anchorMax = new Vector2(0.5f, 1f);
                ifRt.pivot = new Vector2(0.5f, 1f);
                ifRt.sizeDelta = new Vector2(96f, 96f);
                ifRt.anchoredPosition = new Vector2(0f, -94f);
                slot.IconOutline = UguiThemeFactory.CreateOutlineFrame("Outline", ifRt, UguiThemeFactory.AccentGold);

                slot.IconImage = UguiThemeFactory.CreatePanel("ShopIcon", ifRt, Color.white, false);
                slot.IconImage.raycastTarget = false;
                slot.IconImage.preserveAspect = true;
                StretchFull(slot.IconImage.rectTransform, 11f, 11f);

                slot.DescText = UguiThemeFactory.CreateTmpText(
                    "CardDesc",
                    slotRt,
                    string.Empty,
                    15f,
                    UguiThemeFactory.TextMuted,
                    TextAnchor.UpperCenter,
                    FontStyle.Normal);
                slot.DescText.richText = true;
                slot.DescText.enableAutoSizing = true;
                slot.DescText.fontSizeMin = 13.5f;
                slot.DescText.fontSizeMax = 18f;
                slot.DescText.overflowMode = TextOverflowModes.Truncate;
                RectTransform descRt = slot.DescText.rectTransform;
                descRt.anchorMin = new Vector2(0f, 0f);
                descRt.anchorMax = new Vector2(1f, 1f);
                descRt.offsetMin = new Vector2(22f, 84f);
                descRt.offsetMax = new Vector2(-22f, -198f);

                slot.SelectButton = UguiThemeFactory.CreateThemedButton(
                    "BuyShopButton",
                    slotRt,
                    "MUA • 95 VÀNG",
                    UguiThemeFactory.GetGoldButtonSprite(),
                    Color.white,
                    17f);
                slot.SelectButtonLabel = slot.SelectButton.GetComponentInChildren<TextMeshProUGUI>();
                if (slot.SelectButtonLabel != null)
                {
                    slot.SelectButtonLabel.enableAutoSizing = true;
                    slot.SelectButtonLabel.fontSizeMin = 13.5f;
                    slot.SelectButtonLabel.fontSizeMax = 17.5f;
                    slot.SelectButtonLabel.overflowMode = TextOverflowModes.Truncate;
                }
                RectTransform btnRt = slot.SelectButton.GetComponent<RectTransform>();
                btnRt.anchorMin = new Vector2(0f, 0f);
                btnRt.anchorMax = new Vector2(1f, 0f);
                btnRt.pivot = new Vector2(0.5f, 0f);
                btnRt.offsetMin = new Vector2(26f, 20f);
                btnRt.offsetMax = new Vector2(-26f, 76f);
                slot.SelectButton.onClick.AddListener(() => OnClickBuyShopOffer(capturedIndex));

                _shopCards[i] = slot;
            }

            // Wooden Plank Divider Trim beneath Shelf 1
            UnityEngine.UI.Image plankBar = UguiThemeFactory.CreatePanel(
                "Shelf1OakPlank",
                shelvesRt,
                new Color(0.45f, 0.29f, 0.16f, 0.92f),
                false);
            plankBar.raycastTarget = false;
            RectTransform pbRt = plankBar.rectTransform;
            pbRt.anchorMin = new Vector2(0f, 1f);
            pbRt.anchorMax = new Vector2(0f, 1f);
            pbRt.pivot = new Vector2(0f, 1f);
            pbRt.sizeDelta = new Vector2(966f, 6f);
            pbRt.anchoredPosition = new Vector2(0f, -464f);

            // SHELF 2 HEADER (Fixed Medical Supplies)
            UnityEngine.UI.Image shelf2Hdr = UguiThemeFactory.CreatePanel(
                "Shelf2HeaderBg",
                shelvesRt,
                new Color(0.10f, 0.07f, 0.05f, 0.88f),
                true);
            shelf2Hdr.raycastTarget = false;
            RectTransform s2hRt = shelf2Hdr.rectTransform;
            s2hRt.anchorMin = new Vector2(0f, 1f);
            s2hRt.anchorMax = new Vector2(1f, 1f);
            s2hRt.pivot = new Vector2(0.5f, 1f);
            s2hRt.sizeDelta = new Vector2(0f, 38f);
            s2hRt.anchoredPosition = new Vector2(0f, -482f);
            UguiThemeFactory.CreateOutlineFrame("Outline", s2hRt, UguiThemeFactory.BorderBronze);

            _shopSupportShelfStatusText = UguiThemeFactory.CreateTmpText(
                "Shelf2HeaderText",
                s2hRt,
                string.Empty,
                15f,
                UguiThemeFactory.TextPrimary,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            _shopSupportShelfStatusText.richText = true;
            StretchFull(_shopSupportShelfStatusText.rectTransform, 16f, 2f);

            // SHELF 2 ROW (3 fixed cards side-by-side: Team Heal, Revive Hero & Team All-Stat Shard)
            RectTransform supportRowRt = UguiThemeFactory.CreateRect("ShopShelf2Row", shelvesRt);
            supportRowRt.anchorMin = new Vector2(0f, 1f);
            supportRowRt.anchorMax = new Vector2(1f, 1f);
            supportRowRt.pivot = new Vector2(0.5f, 1f);
            supportRowRt.sizeDelta = new Vector2(0f, 206f);
            supportRowRt.anchoredPosition = new Vector2(0f, -528f);

            UnityEngine.UI.HorizontalLayoutGroup supLayout = supportRowRt.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            supLayout.spacing = 14f;
            supLayout.childAlignment = TextAnchor.MiddleCenter;
            supLayout.childControlWidth = false;
            supLayout.childControlHeight = false;
            supLayout.childForceExpandWidth = false;
            supLayout.childForceExpandHeight = false;

            for (int i = 0; i < MaxSupportCards; i++)
            {
                int capturedIdx = i;
                RewardCardSlot slot = new RewardCardSlot();

                UnityEngine.UI.Image slotBg = UguiThemeFactory.CreateThemedPanel(
                    $"ShopSupportCard_{i}",
                    supportRowRt,
                    UguiThemeFactory.GetSupplyCardSprite(),
                    Color.white);
                slotBg.raycastTarget = true;
                RectTransform slotRt = slotBg.rectTransform;
                slotRt.sizeDelta = new Vector2(376f, 196f);

                slot.Root = slotBg.gameObject;
                slot.CardBg = slotBg;
                UiHoverTrigger cardHover = slotBg.gameObject.AddComponent<UiHoverTrigger>();
                cardHover.OnEnter = () => OnHoverShopSupportOffer(capturedIdx);

                slot.BadgeBg = UguiThemeFactory.CreatePanel("SupportBadge", slotRt, new Color(0.42f, 0.16f, 0.56f, 0.96f), true);
                slot.BadgeBg.raycastTarget = false;
                RectTransform badgeRt = slot.BadgeBg.rectTransform;
                badgeRt.anchorMin = new Vector2(0f, 1f);
                badgeRt.anchorMax = new Vector2(0f, 1f);
                badgeRt.pivot = new Vector2(0f, 1f);
                badgeRt.sizeDelta = new Vector2(156f, 22f);
                badgeRt.anchoredPosition = new Vector2(16f, -15f);

                slot.BadgeText = UguiThemeFactory.CreateTmpText(
                    "BadgeLabel",
                    badgeRt,
                    "KỆ TIẾP TẾ CỐ ĐỊNH",
                    11f,
                    Color.white,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                StretchFull(slot.BadgeText.rectTransform, 6f, 2f);

                slot.IconFrame = UguiThemeFactory.CreatePanel("IconSocket", slotRt, Color.white, true);
                slot.IconFrame.raycastTarget = false;
                RectTransform ifRt = slot.IconFrame.rectTransform;
                ifRt.anchorMin = new Vector2(0f, 0.5f);
                ifRt.anchorMax = new Vector2(0f, 0.5f);
                ifRt.pivot = new Vector2(0f, 0.5f);
                ifRt.sizeDelta = new Vector2(78f, 78f);
                ifRt.anchoredPosition = new Vector2(16f, -12f);
                slot.IconOutline = UguiThemeFactory.CreateOutlineFrame("Outline", ifRt, UguiThemeFactory.AccentGold);

                slot.IconImage = UguiThemeFactory.CreatePanel("SupportIcon", ifRt, Color.white, false);
                slot.IconImage.raycastTarget = false;
                slot.IconImage.preserveAspect = true;
                StretchFull(slot.IconImage.rectTransform, 9f, 9f);

                slot.TitleText = UguiThemeFactory.CreateTmpText(
                    "SupportTitle",
                    slotRt,
                    string.Empty,
                    17.5f,
                    UguiThemeFactory.TextPrimary,
                    TextAnchor.MiddleLeft,
                    FontStyle.Bold);
                slot.TitleText.enableAutoSizing = true;
                slot.TitleText.fontSizeMin = 13.5f;
                slot.TitleText.fontSizeMax = 18f;
                slot.TitleText.overflowMode = TextOverflowModes.Truncate;
                RectTransform stRt = slot.TitleText.rectTransform;
                stRt.anchorMin = new Vector2(0f, 1f);
                stRt.anchorMax = new Vector2(1f, 1f);
                stRt.offsetMin = new Vector2(104f, -76f);
                stRt.offsetMax = new Vector2(-14f, -42f);

                slot.DescText = UguiThemeFactory.CreateTmpText(
                    "SupportDesc",
                    slotRt,
                    string.Empty,
                    14f,
                    UguiThemeFactory.TextMuted,
                    TextAnchor.UpperLeft,
                    FontStyle.Normal);
                slot.DescText.richText = true;
                slot.DescText.enableAutoSizing = true;
                slot.DescText.fontSizeMin = 11.5f;
                slot.DescText.fontSizeMax = 14.5f;
                RectTransform sdRt = slot.DescText.rectTransform;
                sdRt.anchorMin = new Vector2(0f, 0f);
                sdRt.anchorMax = new Vector2(1f, 1f);
                sdRt.offsetMin = new Vector2(104f, 64f);
                sdRt.offsetMax = new Vector2(-14f, -78f);

                slot.SelectButton = UguiThemeFactory.CreateThemedButton(
                    "BuySupportButton",
                    slotRt,
                    "MUA • 50 VÀNG",
                    UguiThemeFactory.GetGoldButtonSprite(),
                    Color.white,
                    15f);
                slot.SelectButtonLabel = slot.SelectButton.GetComponentInChildren<TextMeshProUGUI>();
                if (slot.SelectButtonLabel != null)
                {
                    slot.SelectButtonLabel.enableAutoSizing = true;
                    slot.SelectButtonLabel.fontSizeMin = 11.5f;
                    slot.SelectButtonLabel.fontSizeMax = 15.5f;
                    slot.SelectButtonLabel.overflowMode = TextOverflowModes.Truncate;
                }
                RectTransform sbRt = slot.SelectButton.GetComponent<RectTransform>();
                sbRt.anchorMin = new Vector2(0f, 0f);
                sbRt.anchorMax = new Vector2(1f, 0f);
                sbRt.pivot = new Vector2(0.5f, 0f);
                sbRt.offsetMin = new Vector2(104f, 14f);
                sbRt.offsetMax = new Vector2(-14f, 58f);
                slot.SelectButton.onClick.AddListener(() => OnClickBuyShopSupportOffer(capturedIdx));

                _shopSupportCards[i] = slot;
            }
        }

        private void RefreshShopIfDirty()
        {
            RunState run = sandboxController != null ? sandboxController.CurrentRun : null;
            int offerCount = (run != null && run.PendingShopOffers != null) ? run.PendingShopOffers.Count : 0;
            int supportCount = (run != null && run.PendingShopSupportOffers != null) ? run.PendingShopSupportOffers.Count : 0;
            int gold = run != null ? run.Gold : 0;
            int rerollCount = run != null ? run.ShopRerollCount : 0;
            bool boughtMain = run != null && run.ShopBoughtMainShelf;
            bool boughtSupport = run != null && run.ShopBoughtSupportShelf;
            int bossKills = sandboxController != null ? sandboxController.GetEffectiveBossKills() : 0;

            if (!_shopDirty &&
                _lastShopRun == run &&
                _lastShopCount == offerCount &&
                _lastShopGold == gold &&
                _lastShopRerollCount == rerollCount &&
                _lastShopBoughtMain == boughtMain &&
                _lastShopBoughtSupport == boughtSupport &&
                _lastShopBossKills == bossKills)
            {
                return;
            }

            _shopDirty = false;
            _lastShopRun = run;
            _lastShopCount = offerCount;
            _lastShopGold = gold;
            _lastShopRerollCount = rerollCount;
            _lastShopBoughtMain = boughtMain;
            _lastShopBoughtSupport = boughtSupport;
            _lastShopBossKills = bossKills;

            if (_shopGoldText != null)
            {
                _shopGoldText.text = $"<color=#FFD144>{gold}</color> Vàng";
            }

            RelicTierCatalog.GetShopLevelAndOdds(bossKills, out int shopLv, out int sPct, out int gPct, out int dPct);
            if (_shopLevelTitleText != null)
            {
                _shopLevelTitleText.text = $"Cấp Shop: <color=#FFD144>Lv.{shopLv}</color>  •  Boss đã hạ: {bossKills}" +
                                           (shopLv >= 10 ? " <color=#6BEBFF>(Tối đa)</color>" : string.Empty);
            }
            if (_shopLevelOddsText != null)
            {
                _shopLevelOddsText.text =
                    $"Tỉ lệ ra đồ:  <color=#C8D6E6>Bạc {sPct}%</color>  •  <color=#FFD144>Vàng {gPct}%</color>  •  <color=#6BEBFF>Kim Cương {dPct}%</color>";
            }

            if (_shopMainShelfStatusText != null)
            {
                string statusTag = boughtMain
                    ? "<color=#8E96A4>[Đã mua 1/1]</color>"
                    : "<color=#66EE88>[Còn 1 lượt mua]</color>";
                _shopMainShelfStatusText.text = $"KỆ 1 • DI VẬT & MẢNH CHỈ SỐ  {statusTag}";
            }

            if (_shopSupportShelfStatusText != null)
            {
                string statusTag = boughtSupport
                    ? "<color=#8E96A4>[Đã mua 1/1]</color>"
                    : "<color=#66EE88>[Còn 1 lượt mua]</color>";
                _shopSupportShelfStatusText.text = $"KỆ 2 • TIẾP TẾ & CƯỜNG HÓA CỐ ĐỊNH  {statusTag}  <color=#B8A992>• Không đổi khi Roll</color>";
            }

            if (_shopSpeechText != null)
            {
                if (!string.IsNullOrEmpty(_shopCustomSpeechOverride))
                {
                    _shopSpeechText.text = _shopCustomSpeechOverride;
                }
                else
                {
                    _shopSpeechText.text = "Chào chiến hữu! Bấm vào món muốn mua rồi bấm \"Tiếp tục\" khi sẵn sàng.";
                }
            }

            if (_shopRerollButton != null && _shopRerollButtonLabel != null)
            {
                int rerollCost = RelicTierCatalog.GetShopRerollGoldCost(rerollCount);
                bool canReroll = !boughtMain && gold >= rerollCost;
                _shopRerollButton.interactable = canReroll;
                _shopRerollButtonLabel.color = canReroll
                    ? new Color(0.05f, 0.10f, 0.09f, 1f)
                    : new Color(0.92f, 0.94f, 0.96f, 1f);
                _shopRerollButtonLabel.text = boughtMain
                    ? "<color=#D6DCE4>ĐÃ MUA</color>\n<color=#AEB8C4>KỆ 1 (1/1)</color>"
                    : (gold >= rerollCost
                        ? $"<color=#071310><b>ĐỔI HÀNG</b></color>\n<color=#1D1306><b>{rerollCost} VÀNG</b></color>"
                        : $"<color=#FFFFFF><b>ĐỔI HÀNG</b></color>\n<color=#FF9988><b>Thiếu {rerollCost}V</b></color>");
                UnityEngine.UI.Image rImg = _shopRerollButton.GetComponent<UnityEngine.UI.Image>();
                if (rImg != null)
                {
                    rImg.sprite = canReroll
                        ? UguiThemeFactory.GetRivetedTealButtonSprite()
                        : UguiThemeFactory.GetRivetedMutedButtonSprite();
                    rImg.type = UnityEngine.UI.Image.Type.Sliced;
                    rImg.pixelsPerUnitMultiplier = 1f;
                    rImg.color = Color.white;
                }
            }

            // Refresh Shelf 1 cards
            for (int i = 0; i < MaxRewardCards; i++)
            {
                RewardCardSlot slot = _shopCards[i];
                bool active = i < offerCount;
                slot.Root.SetActive(active);
                if (!active) continue;

                RewardOption opt = run.PendingShopOffers[i];
                bool isRelic = opt.GrantedRelic != RelicType.None;
                Color tierCol = BattleUiDescriptions.GetRewardTierColor(opt.Tier);
                string tierUpper = opt.Tier == RewardTier.Diamond
                    ? "KIM CƯƠNG"
                    : (opt.Tier == RewardTier.Gold ? "VÀNG" : "BẠC");

                if (slot.CardBg != null)
                {
                    slot.CardBg.sprite = UguiThemeFactory.GetTierCardSprite(opt.Tier);
                    slot.CardBg.type = UnityEngine.UI.Image.Type.Sliced;
                    slot.CardBg.pixelsPerUnitMultiplier = 1f;
                    slot.CardBg.color = boughtMain ? new Color(0.62f, 0.60f, 0.58f, 1f) : Color.white;
                }
                slot.BadgeBg.color = new Color(tierCol.r * 0.45f, tierCol.g * 0.45f, tierCol.b * 0.45f, 0.96f);
                slot.BadgeText.text = isRelic ? $"DI VẬT {tierUpper}" : $"MẢNH {tierUpper}";

                Sprite iconSprite = UiIconCatalog.GetUpgradeRewardIcon(opt);
                Sprite socketSprite = UiIconCatalog.GetTierSocketSprite(opt.Tier);
                if (slot.IconImage != null)
                {
                    slot.IconImage.sprite = iconSprite;
                    slot.IconImage.gameObject.SetActive(iconSprite != null);
                }
                if (slot.IconFrame != null)
                {
                    slot.IconFrame.gameObject.SetActive(iconSprite != null);
                    if (socketSprite != null)
                    {
                        slot.IconFrame.sprite = socketSprite;
                        slot.IconFrame.type = socketSprite.border != Vector4.zero
                            ? UnityEngine.UI.Image.Type.Sliced
                            : UnityEngine.UI.Image.Type.Simple;
                        slot.IconFrame.pixelsPerUnitMultiplier = 1.75f;
                        slot.IconFrame.preserveAspect = true;
                        slot.IconFrame.color = Color.white;
                        if (slot.IconOutline != null) slot.IconOutline.gameObject.SetActive(false);
                    }
                }

                slot.TitleText.text = opt.Title ?? string.Empty;
                slot.DescText.text = isRelic
                    ? BattleUiDescriptions.GetRewardDescriptionVi(opt)
                    : $"{BattleUiDescriptions.GetRewardDescriptionVi(opt)}\n<color=#B8A992>Hiệu lực suốt Run ({BattleUiDescriptions.GetRewardTierLabelVi(opt.Tier)}).</color>";

                bool canBuy = !boughtMain && gold >= opt.GoldCost;
                if (slot.SelectButton != null)
                {
                    slot.SelectButton.interactable = canBuy;
                    UnityEngine.UI.Image btnImg = slot.SelectButton.GetComponent<UnityEngine.UI.Image>();
                    if (btnImg != null)
                    {
                        btnImg.sprite = canBuy ? UguiThemeFactory.GetGoldButtonSprite() : UguiThemeFactory.GetRivetedMutedButtonSprite();
                        btnImg.color = Color.white;
                    }
                }
                if (slot.SelectButtonLabel != null)
                {
                    slot.SelectButtonLabel.text = boughtMain
                        ? "ĐÃ MUA KỆ NÀY"
                        : (gold >= opt.GoldCost ? $"MUA • {opt.GoldCost} VÀNG" : $"THIẾU ({opt.GoldCost} VÀNG)");
                }
            }

            // Refresh Shelf 2 fixed cards
            for (int i = 0; i < MaxSupportCards; i++)
            {
                RewardCardSlot slot = _shopSupportCards[i];
                bool active = i < supportCount;
                slot.Root.SetActive(active);
                if (!active) continue;

                RewardOption opt = run.PendingShopSupportOffers[i];
                bool isValidTarget = CampaignGenerator.CanPurchaseShopSupportOffer(run, opt);
                bool canBuy = !boughtSupport && isValidTarget && gold >= opt.GoldCost;

                if (slot.CardBg != null)
                {
                    slot.CardBg.sprite = UguiThemeFactory.GetSupplyCardSprite();
                    slot.CardBg.type = UnityEngine.UI.Image.Type.Sliced;
                    slot.CardBg.pixelsPerUnitMultiplier = 1f;
                    slot.CardBg.color = boughtSupport ? new Color(0.62f, 0.60f, 0.58f, 1f) : Color.white;
                }

                Sprite iconSprite = UiIconCatalog.GetUpgradeRewardIcon(opt);
                Sprite socketSprite = UiIconCatalog.GetSupplySocketSprite();
                if (slot.IconImage != null)
                {
                    slot.IconImage.sprite = iconSprite;
                    slot.IconImage.gameObject.SetActive(iconSprite != null);
                }
                if (slot.IconFrame != null && socketSprite != null)
                {
                    slot.IconFrame.sprite = socketSprite;
                    slot.IconFrame.type = socketSprite.border != Vector4.zero
                        ? UnityEngine.UI.Image.Type.Sliced
                        : UnityEngine.UI.Image.Type.Simple;
                    slot.IconFrame.pixelsPerUnitMultiplier = 1.8f;
                    slot.IconFrame.preserveAspect = true;
                    slot.IconFrame.color = Color.white;
                    if (slot.IconOutline != null) slot.IconOutline.gameObject.SetActive(false);
                }

                slot.TitleText.text = opt.Title ?? string.Empty;
                string hintLine = string.Empty;
                if (!isValidTarget && !boughtSupport)
                {
                    hintLine = opt.RewardType == UpgradeRewardType.TeamHeal30Percent
                        ? "\n<color=#A8B2C0>(Toàn đội đã đầy máu)</color>"
                        : "\n<color=#A8B2C0>(Không có tướng nào bị gục)</color>";
                }
                slot.DescText.text = BattleUiDescriptions.GetRewardDescriptionVi(opt) + hintLine;

                if (slot.SelectButton != null)
                {
                    slot.SelectButton.interactable = canBuy;
                    UnityEngine.UI.Image btnImg = slot.SelectButton.GetComponent<UnityEngine.UI.Image>();
                    if (btnImg != null)
                    {
                        btnImg.sprite = canBuy ? UguiThemeFactory.GetGoldButtonSprite() : UguiThemeFactory.GetRivetedMutedButtonSprite();
                        btnImg.color = Color.white;
                    }
                }
                if (slot.SelectButtonLabel != null)
                {
                    if (boughtSupport) slot.SelectButtonLabel.text = "ĐÃ MUA KỆ NÀY";
                    else if (!isValidTarget) slot.SelectButtonLabel.text = $"CHƯA CẦN DÙNG • {opt.GoldCost}V";
                    else if (gold < opt.GoldCost) slot.SelectButtonLabel.text = $"THIẾU ({opt.GoldCost} VÀNG)";
                    else slot.SelectButtonLabel.text = $"MUA • {opt.GoldCost} VÀNG";
                }
            }

            RefreshShopRosterStrip(run);
        }

        private void RefreshShopRosterStrip(RunState run)
        {
            int heroCount = (run != null && run.PlayerRoster != null)
                ? Mathf.Min(run.PlayerRoster.Count, MaxShopPreviewHeroes)
                : 0;
            for (int i = 0; i < MaxShopPreviewHeroes; i++)
            {
                ShopHeroHpSlot hs = _shopHeroPreviewSlots[i];
                if (hs == null) continue;
                bool active = i < heroCount && run.PlayerRoster[i] != null;
                hs.Root.SetActive(active);
                if (!active) continue;

                UnitState u = run.PlayerRoster[i];
                hs.NameText.text = u.Name;
                if (hs.PortraitIcon != null && UnitSpriteAnimationSet.TryGetPortrait(u, out Sprite p))
                {
                    hs.PortraitIcon.sprite = p;
                    hs.PortraitIcon.color = u.IsAlive ? Color.white : new Color(0.45f, 0.45f, 0.48f, 0.78f);
                }

                float currRatio = u.MaxHP > 0 ? Mathf.Clamp01((float)u.CurrentHP / u.MaxHP) : 0f;
                if (!u.IsAlive)
                {
                    hs.Outline.color = UguiThemeFactory.EnemyCrimson;
                    hs.HpFillRect.anchorMax = new Vector2(0f, 1f);
                    hs.HpDeltaText.text = "<color=#FF7070>ĐÃ GỤC (KO)</color>";
                }
                else
                {
                    hs.Outline.color = currRatio < 0.45f ? UguiThemeFactory.AccentGold : UguiThemeFactory.CardBorderBronze;
                    hs.HpFillRect.anchorMax = new Vector2(currRatio, 1f);
                    hs.HpDeltaText.text = $"{u.CurrentHP}/{u.MaxHP} HP";
                }
            }
        }

        private void OnHoverShopMainOffer(int index)
        {
            RunState run = sandboxController != null ? sandboxController.CurrentRun : null;
            if (run == null || run.PendingShopOffers == null || index < 0 || index >= run.PendingShopOffers.Count) return;
            RewardOption opt = run.PendingShopOffers[index];
            if (opt == null || _shopSpeechText == null) return;
            _shopSpeechText.text = $"<b>{opt.Title}</b>\nGiá <color=#995500>{opt.GoldCost} Vàng</color> — Hàng tuyển đó!";
        }

        private void OnHoverShopSupportOffer(int index)
        {
            RunState run = sandboxController != null ? sandboxController.CurrentRun : null;
            if (run == null || run.PendingShopSupportOffers == null || index < 0 || index >= run.PendingShopSupportOffers.Count) return;
            RewardOption opt = run.PendingShopSupportOffers[index];
            if (opt == null || _shopSpeechText == null) return;
            _shopSpeechText.text = $"<b>{opt.Title}</b>\nGiá <color=#995500>{opt.GoldCost} Vàng</color> — Dùng ngay tại chỗ!";
        }

        private void OnClickBuyShopOffer(int index)
        {
            PlayClickSfx();
            if (sandboxController == null) return;
            if (sandboxController.SelectShopOffer(index))
            {
                _shopCustomSpeechOverride = "Cảm ơn! Kệ 1 đã khóa 1/1 — bạn vẫn có thể ghé Kệ 2 hoặc bấm Tiếp tục.";
                _shopDirty = true;
            }
        }

        private void OnClickBuyShopSupportOffer(int index)
        {
            PlayClickSfx();
            if (sandboxController == null) return;
            RunState run = sandboxController.CurrentRun;
            RewardOption picked = (run != null && run.PendingShopSupportOffers != null && index >= 0 && index < run.PendingShopSupportOffers.Count)
                ? run.PendingShopSupportOffers[index]
                : null;
            if (sandboxController.SelectShopSupportOffer(index))
            {
                if (picked != null && picked.RewardType == UpgradeRewardType.BoostTeamAllStats && run != null)
                {
                    int nextPrice = RelicTierCatalog.GetShopTeamAllStatsGoldPrice(run.ShopTeamStatShardBuyCount);
                    _shopCustomSpeechOverride = $"Toàn đội đã mạnh lên rõ rệt! Lần ghé Shop sau mảnh này sẽ có giá <color=#995500>{nextPrice} Vàng</color>.";
                }
                else
                {
                    _shopCustomSpeechOverride = "Đội hình phục hồi sung mãn rồi! Bạn vẫn có thể xem Kệ 1 hoặc Tiếp tục.";
                }
                _shopDirty = true;
            }
        }

        private void OnClickRerollShop()
        {
            PlayClickSfx();
            if (sandboxController == null) return;
            if (sandboxController.RerollShopOffers())
            {
                _shopCustomSpeechOverride = "Vừa khui lô hàng mới lên Kệ 1 rồi đấy!";
                _shopDirty = true;
            }
        }

        private void OnClickLeaveShop()
        {
            PlayClickSfx();
            if (sandboxController == null) return;
            _shopCustomSpeechOverride = null;
            sandboxController.LeaveShopWithoutBuying();
            _shopDirty = true;
        }

        // =========================================================================
        // 2. AI POLICY MODAL CANVAS (sortingOrder = 40)
        // =========================================================================

        private void BuildPolicyModalCanvas()
        {
            _policyCanvas = UguiThemeFactory.CreateOverlayCanvas("AiPolicyModalCanvas", 40);
            RectTransform root = _policyCanvas.GetComponent<RectTransform>();

            UnityEngine.UI.Image dimmer = UguiThemeFactory.CreatePanel(
                "DimmerBackdrop",
                root,
                new Color(0f, 0f, 0f, 0.72f),
                false);
            dimmer.raycastTarget = true;
            StretchFull(dimmer.rectTransform, 0f, 0f);

            UnityEngine.UI.Image modal = UguiThemeFactory.CreateThemedPanel(
                "AiPolicyModal",
                dimmer.rectTransform,
                UguiThemeFactory.GetModalFrameSprite(),
                Color.white);
            RectTransform modalRt = modal.rectTransform;
            modalRt.anchorMin = new Vector2(0.5f, 0.5f);
            modalRt.anchorMax = new Vector2(0.5f, 0.5f);
            modalRt.pivot = new Vector2(0.5f, 0.5f);
            modalRt.sizeDelta = new Vector2(1060f, 776f);
            modalRt.anchoredPosition = Vector2.zero;

            TextMeshProUGUI title = UguiThemeFactory.CreateTmpText(
                "PolicyTitle",
                modalRt,
                "CHIẾN THUẬT",
                29f,
                Color.white,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            UguiThemeFactory.ApplyTitleGradient(
                title,
                new Color(1.00f, 0.94f, 0.65f, 1f),
                new Color(0.92f, 0.54f, 0.04f, 1f));
            SetTopAnchored(title.rectTransform, 32f, 40f, 58f);

            // Thanh chọn Phong cách tổng (Dropdown Select nằm ngay dưới tiêu đề CHIẾN THUẬT)
            RectTransform presetBarRt = UguiThemeFactory.CreateRect("TeamPresetBar", modalRt);
            SetTopAnchored(presetBarRt, 80f, 44f, 58f);

            RectTransform presetGroupRt = UguiThemeFactory.CreateRect("TeamPresetGroup", presetBarRt);
            presetGroupRt.anchorMin = new Vector2(0.5f, 0.5f);
            presetGroupRt.anchorMax = new Vector2(0.5f, 0.5f);
            presetGroupRt.pivot = new Vector2(0.5f, 0.5f);
            presetGroupRt.sizeDelta = new Vector2(540f, 42f);
            presetGroupRt.anchoredPosition = Vector2.zero;

            TextMeshProUGUI presetLabel = UguiThemeFactory.CreateTmpText(
                "TeamPresetLabel",
                presetGroupRt,
                "Phong cách tổng:",
                17.5f,
                UguiThemeFactory.TextPrimary,
                TextAnchor.MiddleRight,
                FontStyle.Bold);
            RectTransform pLblRt = presetLabel.rectTransform;
            pLblRt.anchorMin = new Vector2(0f, 0f);
            pLblRt.anchorMax = new Vector2(0f, 1f);
            pLblRt.pivot = new Vector2(0f, 0.5f);
            pLblRt.sizeDelta = new Vector2(168f, 0f);
            pLblRt.anchoredPosition = Vector2.zero;

            UnityEngine.UI.Image selectBg = UguiThemeFactory.CreatePanel(
                "TeamPresetSelectBox",
                presetGroupRt,
                new Color(0.165f, 0.138f, 0.118f, 0.98f),
                true);
            RectTransform selRt = selectBg.rectTransform;
            selRt.anchorMin = new Vector2(0f, 0.5f);
            selRt.anchorMax = new Vector2(0f, 0.5f);
            selRt.pivot = new Vector2(0f, 0.5f);
            selRt.sizeDelta = new Vector2(356f, 40f);
            selRt.anchoredPosition = new Vector2(180f, 0f);
            UguiThemeFactory.CreateOutlineFrame("Outline", selRt, UguiThemeFactory.BorderBronze);

            _teamPresetSelectButton = selectBg.gameObject.AddComponent<UnityEngine.UI.Button>();
            _teamPresetSelectButton.targetGraphic = selectBg;
            UnityEngine.UI.ColorBlock selColors = _teamPresetSelectButton.colors;
            selColors.normalColor = Color.white;
            selColors.highlightedColor = new Color(1.16f, 1.12f, 1.06f, 1f);
            selColors.pressedColor = new Color(0.90f, 0.86f, 0.82f, 1f);
            _teamPresetSelectButton.colors = selColors;
            _teamPresetSelectButton.onClick.AddListener(OnClickToggleTeamPresetDropdown);

            _teamPresetValueText = UguiThemeFactory.CreateTmpText(
                "SelectedLabel",
                selRt,
                "Mặc Định",
                17.5f,
                UguiThemeFactory.AccentGold,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            RectTransform svRt = _teamPresetValueText.rectTransform;
            svRt.anchorMin = Vector2.zero;
            svRt.anchorMax = Vector2.one;
            svRt.offsetMin = new Vector2(16f, 2f);
            svRt.offsetMax = new Vector2(-42f, -2f);

            _teamPresetArrowText = UguiThemeFactory.CreateTmpText(
                "Arrow",
                selRt,
                "▼",
                14f,
                UguiThemeFactory.TextMuted,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            RectTransform arRt = _teamPresetArrowText.rectTransform;
            arRt.anchorMin = new Vector2(1f, 0f);
            arRt.anchorMax = new Vector2(1f, 1f);
            arRt.pivot = new Vector2(1f, 0.5f);
            arRt.sizeDelta = new Vector2(36f, 0f);
            arRt.anchoredPosition = new Vector2(-4f, 0f);

            // Top row: 5 Unit Tabs (taller buttons)
            RectTransform tabsRowRt = UguiThemeFactory.CreateRect("UnitTabsRow", modalRt);
            SetTopAnchored(tabsRowRt, 136f, 60f, 58f);
            UnityEngine.UI.HorizontalLayoutGroup tabsLayout = tabsRowRt.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            tabsLayout.spacing = 12f;
            tabsLayout.childAlignment = TextAnchor.MiddleCenter;
            tabsLayout.childControlWidth = true;
            tabsLayout.childControlHeight = true;
            tabsLayout.childForceExpandWidth = true;
            tabsLayout.childForceExpandHeight = true;

            for (int i = 0; i < MaxPolicyTabs; i++)
            {
                int capturedIndex = i;
                PolicyTabSlot tab = new PolicyTabSlot();
                UnityEngine.UI.Button tabBtn = UguiThemeFactory.CreateTmpButton(
                    $"PolicyTab_{i}",
                    tabsRowRt,
                    string.Empty,
                    BtnTabUnselectedColor,
                    16f);
                RectTransform tabRt = tabBtn.GetComponent<RectTransform>();
                tab.Root = tabBtn.gameObject;
                tab.Button = tabBtn;

                UnityEngine.UI.Image tabPort = UguiThemeFactory.CreatePanel("Portrait", tabRt, Color.white, false);
                tabPort.raycastTarget = false;
                tabPort.preserveAspect = true;
                RectTransform tpRt = tabPort.rectTransform;
                tpRt.anchorMin = new Vector2(0f, 0.5f);
                tpRt.anchorMax = new Vector2(0f, 0.5f);
                tpRt.pivot = new Vector2(0f, 0.5f);
                tpRt.sizeDelta = new Vector2(38f, 38f);
                tpRt.anchoredPosition = new Vector2(10f, 0f);
                tab.PortraitIcon = tabPort;
                tab.PortraitIcon.gameObject.SetActive(false);

                tab.Label = tabBtn.GetComponentInChildren<TextMeshProUGUI>();
                RectTransform lblRt = tab.Label.rectTransform;
                lblRt.anchorMin = Vector2.zero;
                lblRt.anchorMax = Vector2.one;
                lblRt.offsetMin = new Vector2(52f, 2f);
                lblRt.offsetMax = new Vector2(-10f, -2f);
                tab.Label.alignment = TextAlignmentOptions.MidlineLeft;
                tab.Label.enableAutoSizing = true;
                tab.Label.fontSizeMin = 15f;
                tab.Label.fontSizeMax = 21f;
                tab.Label.overflowMode = TextOverflowModes.Truncate;

                tabBtn.onClick.AddListener(() => OnClickSelectPolicyTab(capturedIndex));
                tab.Root.SetActive(false);
                _policyTabs[i] = tab;
            }

            RectTransform summaryRowRt = UguiThemeFactory.CreateRect("UnitSummaryRow", modalRt);
            SetTopAnchored(summaryRowRt, 206f, 34f, 58f);

            UnityEngine.UI.Image sumPort = UguiThemeFactory.CreatePanel("SummaryPortrait", summaryRowRt, Color.white, false);
            sumPort.raycastTarget = false;
            sumPort.preserveAspect = true;
            RectTransform spRt = sumPort.rectTransform;
            spRt.anchorMin = new Vector2(0f, 0.5f);
            spRt.anchorMax = new Vector2(0f, 0.5f);
            spRt.pivot = new Vector2(0f, 0.5f);
            spRt.sizeDelta = new Vector2(32f, 32f);
            spRt.anchoredPosition = new Vector2(12f, 0f);
            UguiThemeFactory.CreateOutlineFrame("Outline", spRt, UguiThemeFactory.AllyCyan);
            _policySummaryPortraitIcon = sumPort;
            _policySummaryPortraitIcon.gameObject.SetActive(false);

            _policyUnitSummaryText = UguiThemeFactory.CreateTmpText(
                "UnitSummary",
                summaryRowRt,
                string.Empty,
                16f,
                UguiThemeFactory.AllyCyan,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            _policyUnitSummaryText.enableAutoSizing = true;
            _policyUnitSummaryText.fontSizeMin = 15f;
            _policyUnitSummaryText.fontSizeMax = 21f;
            _policyUnitSummaryText.overflowMode = TextOverflowModes.Truncate;
            RectTransform sumTxtRt = _policyUnitSummaryText.rectTransform;
            sumTxtRt.anchorMin = Vector2.zero;
            sumTxtRt.anchorMax = Vector2.one;
            sumTxtRt.offsetMin = new Vector2(54f, 0f);
            sumTxtRt.offsetMax = new Vector2(-8f, 0f);

            // 3 Policy Setting Groups
            BuildPolicyRow(
                modalRt,
                248f,
                "1. PHONG CÁCH",
                out _behaviorValueText,
                out _behaviorDescText,
                out _behaviorPrevButton,
                out _behaviorNextButton);
            _behaviorPrevButton.onClick.AddListener(() => CycleBehaviorPreset(-1));
            _behaviorNextButton.onClick.AddListener(() => CycleBehaviorPreset(1));

            BuildPolicyRow(
                modalRt,
                372f,
                "2. MỤC TIÊU",
                out _targetValueText,
                out _targetDescText,
                out _targetPrevButton,
                out _targetNextButton);
            _targetPrevButton.onClick.AddListener(() => CycleTargetPriority(-1));
            _targetNextButton.onClick.AddListener(() => CycleTargetPriority(1));

            BuildPolicyRow(
                modalRt,
                496f,
                "3. ĐIỀU KIỆN CHIÊU",
                out _conditionValueText,
                out _conditionDescText,
                out _conditionPrevButton,
                out _conditionNextButton);
            _conditionPrevButton.onClick.AddListener(() => CycleSkillCondition(-1));
            _conditionNextButton.onClick.AddListener(() => CycleSkillCondition(1));

            _policySaveCloseButton = UguiThemeFactory.CreateThemedButton(
                "SaveClosePolicyButton",
                modalRt,
                "Lưu & Đóng",
                UguiThemeFactory.GetGoldButtonSprite(),
                Color.white,
                20f);
            RectTransform closeRt = _policySaveCloseButton.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(0.5f, 0f);
            closeRt.anchorMax = new Vector2(0.5f, 0f);
            closeRt.pivot = new Vector2(0.5f, 0f);
            closeRt.sizeDelta = new Vector2(290f, 66f);
            closeRt.anchoredPosition = new Vector2(0f, 40f);
            _policySaveCloseButton.onClick.AddListener(OnClickClosePolicyModal);

            // Dropdown Popup List (đặt cuối cùng trong modalRt để luôn nổi lên trên các tab & dòng bên dưới)
            BuildTeamPresetDropdownList(modalRt);
        }

        private void BuildTeamPresetDropdownList(RectTransform modalRt)
        {
            RectTransform dropRoot = UguiThemeFactory.CreateRect("TeamPresetDropdownRoot", modalRt);
            StretchFull(dropRoot, 0f, 0f);
            _teamPresetDropdownRoot = dropRoot.gameObject;

            // Lớp bắt click toàn modal để bấm ra ngoài là đóng dropdown
            UnityEngine.UI.Image dismissOverlay = UguiThemeFactory.CreatePanel(
                "DropdownDismissOverlay",
                dropRoot,
                new Color(0f, 0f, 0f, 0.01f),
                false);
            StretchFull(dismissOverlay.rectTransform, 0f, 0f);
            _teamPresetDismissButton = dismissOverlay.gameObject.AddComponent<UnityEngine.UI.Button>();
            _teamPresetDismissButton.transition = UnityEngine.UI.Selectable.Transition.None;
            _teamPresetDismissButton.onClick.AddListener(() => SetTeamPresetDropdownOpen(false));

            // Khung danh sách 4 lựa chọn đặt ngay dưới ô select (center X = +88f, top = -124f)
            UnityEngine.UI.Image listPanel = UguiThemeFactory.CreatePanel(
                "DropdownListPanel",
                dropRoot,
                new Color(0.135f, 0.112f, 0.095f, 0.995f),
                true);
            listPanel.raycastTarget = true;
            RectTransform lpRt = listPanel.rectTransform;
            lpRt.anchorMin = new Vector2(0.5f, 1f);
            lpRt.anchorMax = new Vector2(0.5f, 1f);
            lpRt.pivot = new Vector2(0.5f, 1f);
            lpRt.sizeDelta = new Vector2(356f, 192f);
            lpRt.anchoredPosition = new Vector2(88f, -124f);
            UguiThemeFactory.CreateOutlineFrame("Outline", lpRt, UguiThemeFactory.AccentGold);

            const float optHeight = 44f;
            const float padY = 8f;
            for (int i = 0; i < TeamPresetOptionCount; i++)
            {
                TeamTacticPreset capturedPreset = (TeamTacticPreset)i;
                UnityEngine.UI.Image optBg = UguiThemeFactory.CreatePanel(
                    $"PresetOption_{i}",
                    lpRt,
                    new Color(0.18f, 0.15f, 0.125f, 0.95f),
                    true);
                RectTransform oRt = optBg.rectTransform;
                oRt.anchorMin = new Vector2(0f, 1f);
                oRt.anchorMax = new Vector2(1f, 1f);
                oRt.pivot = new Vector2(0.5f, 1f);
                oRt.offsetMin = new Vector2(8f, -(padY + (i + 1) * optHeight));
                oRt.offsetMax = new Vector2(-8f, -(padY + i * optHeight + 2f));

                UnityEngine.UI.Button optBtn = optBg.gameObject.AddComponent<UnityEngine.UI.Button>();
                optBtn.targetGraphic = optBg;
                UnityEngine.UI.ColorBlock cb = optBtn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1.22f, 1.16f, 1.08f, 1f);
                cb.pressedColor = new Color(0.88f, 0.84f, 0.78f, 1f);
                optBtn.colors = cb;
                optBtn.onClick.AddListener(() => SelectTeamTacticPreset(capturedPreset));

                TextMeshProUGUI optTxt = UguiThemeFactory.CreateTmpText(
                    "Label",
                    oRt,
                    BattleUiDescriptions.GetTeamTacticPresetLabelVi(capturedPreset),
                    17f,
                    UguiThemeFactory.TextPrimary,
                    TextAnchor.MiddleLeft,
                    FontStyle.Bold);
                RectTransform otRt = optTxt.rectTransform;
                otRt.anchorMin = Vector2.zero;
                otRt.anchorMax = Vector2.one;
                otRt.offsetMin = new Vector2(16f, 2f);
                otRt.offsetMax = new Vector2(-12f, -2f);

                _teamPresetOptionButtons[i] = optBtn;
                _teamPresetOptionBgs[i] = optBg;
                _teamPresetOptionLabels[i] = optTxt;
            }

            _teamPresetDropdownRoot.SetActive(false);
            _isTeamPresetDropdownOpen = false;
        }

        private void OnClickToggleTeamPresetDropdown()
        {
            PlayClickSfx();
            SetTeamPresetDropdownOpen(!_isTeamPresetDropdownOpen);
        }

        public void SetTeamPresetDropdownOpen(bool open)
        {
            _isTeamPresetDropdownOpen = open;
            if (_teamPresetDropdownRoot != null)
            {
                _teamPresetDropdownRoot.SetActive(open);
                if (open)
                {
                    _teamPresetDropdownRoot.transform.SetAsLastSibling();
                }
            }
            if (_teamPresetArrowText != null)
            {
                _teamPresetArrowText.text = open ? "▲" : "▼";
            }
        }

        public void SelectTeamTacticPreset(TeamTacticPreset preset)
        {
            PlayClickSfx();
            if (_policyUnitsBuffer.Count == 0)
            {
                RefreshPolicyModalContents();
            }

            UnitAIPolicy.ApplyTeamPreset(_policyUnitsBuffer, preset);
            sandboxController?.BumpProfileRevision();
            SetTeamPresetDropdownOpen(false);
            RefreshPolicyModalContents();
        }

        private static void BuildPolicyRow(
            RectTransform parent,
            float topOffset,
            string sectionTitle,
            out TextMeshProUGUI valueText,
            out TextMeshProUGUI descText,
            out UnityEngine.UI.Button prevButton,
            out UnityEngine.UI.Button nextButton)
        {
            UnityEngine.UI.Image rowBg = UguiThemeFactory.CreateThemedPanel(
                "PolicyRow",
                parent,
                UguiThemeFactory.GetFooterBarSprite(),
                Color.white);
            RectTransform rowRt = rowBg.rectTransform;
            SetTopAnchored(rowRt, topOffset, 114f, 58f);

            TextMeshProUGUI label = UguiThemeFactory.CreateTmpText(
                "GroupTitle",
                rowRt,
                sectionTitle,
                15f,
                UguiThemeFactory.TextMuted,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            RectTransform lblRt = label.rectTransform;
            lblRt.anchorMin = new Vector2(0f, 1f);
            lblRt.anchorMax = new Vector2(0.66f, 1f);
            lblRt.pivot = new Vector2(0f, 1f);
            lblRt.offsetMin = new Vector2(28f, -34f);
            lblRt.offsetMax = new Vector2(0f, -12f);

            valueText = UguiThemeFactory.CreateTmpText(
                "CurrentValue",
                rowRt,
                string.Empty,
                19f,
                UguiThemeFactory.AccentGold,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            valueText.enableAutoSizing = true;
            valueText.fontSizeMin = 17f;
            valueText.fontSizeMax = 24f;
            valueText.overflowMode = TextOverflowModes.Truncate;
            RectTransform valRt = valueText.rectTransform;
            valRt.anchorMin = new Vector2(0f, 0.42f);
            valRt.anchorMax = new Vector2(0.66f, 0.72f);
            valRt.offsetMin = new Vector2(28f, 0f);
            valRt.offsetMax = Vector2.zero;

            descText = UguiThemeFactory.CreateTmpText(
                "PresetDesc",
                rowRt,
                string.Empty,
                14f,
                UguiThemeFactory.TextPrimary,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            descText.enableAutoSizing = true;
            descText.fontSizeMin = 14.5f;
            descText.fontSizeMax = 18f;
            descText.overflowMode = TextOverflowModes.Truncate;
            RectTransform descRt = descText.rectTransform;
            descRt.anchorMin = new Vector2(0f, 0.08f);
            descRt.anchorMax = new Vector2(0.66f, 0.42f);
            descRt.offsetMin = new Vector2(28f, 10f);
            descRt.offsetMax = Vector2.zero;

            prevButton = UguiThemeFactory.CreateTmpButton(
                "PrevOptionButton",
                rowRt,
                "< Trước",
                new Color(0.20f, 0.32f, 0.48f, 1f),
                17f);
            RectTransform prevRt = prevButton.GetComponent<RectTransform>();
            prevRt.anchorMin = new Vector2(1f, 0.5f);
            prevRt.anchorMax = new Vector2(1f, 0.5f);
            prevRt.pivot = new Vector2(1f, 0.5f);
            prevRt.sizeDelta = new Vector2(118f, 64f);
            prevRt.anchoredPosition = new Vector2(-156f, 0f);

            nextButton = UguiThemeFactory.CreateTmpButton(
                "NextOptionButton",
                rowRt,
                "Tiếp >",
                new Color(0.22f, 0.42f, 0.62f, 1f),
                17f);
            RectTransform btnRt = nextButton.GetComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(1f, 0.5f);
            btnRt.anchorMax = new Vector2(1f, 0.5f);
            btnRt.pivot = new Vector2(1f, 0.5f);
            btnRt.sizeDelta = new Vector2(118f, 64f);
            btnRt.anchoredPosition = new Vector2(-28f, 0f);
        }

        private void RefreshPolicyModalContents()
        {
            _policyUnitsBuffer.Clear();
            bool inActiveBattle = sandboxController != null &&
                                  sandboxController.ScreenMode == SandboxScreenMode.ActiveBattle &&
                                  sandboxController.CurrentState != null;
            bool inFormationPrep = sandboxController != null &&
                                   sandboxController.ScreenMode == SandboxScreenMode.FormationPrep &&
                                   sandboxController.FormationPrepState != null;

            if (inActiveBattle)
            {
                List<UnitState> battleUnits = sandboxController.CurrentState.Units;
                for (int i = 0; i < battleUnits.Count; i++)
                {
                    UnitState u = battleUnits[i];
                    if (u != null && u.Team == TeamSide.Player)
                    {
                        _policyUnitsBuffer.Add(u);
                    }
                }
            }
            else if (inFormationPrep)
            {
                List<UnitState> prepUnits = sandboxController.FormationPrepState.Units;
                for (int i = 0; i < prepUnits.Count; i++)
                {
                    UnitState u = prepUnits[i];
                    if (u != null && u.Team == TeamSide.Player)
                    {
                        _policyUnitsBuffer.Add(u);
                    }
                }
            }
            else if (sandboxController != null &&
                     sandboxController.CurrentRun != null &&
                     sandboxController.CurrentRun.PlayerRoster != null)
            {
                List<UnitState> roster = sandboxController.CurrentRun.PlayerRoster;
                for (int i = 0; i < roster.Count; i++)
                {
                    if (roster[i] != null)
                    {
                        _policyUnitsBuffer.Add(roster[i]);
                    }
                }
            }

            RefreshTeamPresetDropdownDisplay();

            UnitState selectedUnit = ResolveSelectedPolicyUnit();
            int tabCount = Mathf.Min(_policyUnitsBuffer.Count, MaxPolicyTabs);
            for (int i = 0; i < MaxPolicyTabs; i++)
            {
                PolicyTabSlot tab = _policyTabs[i];
                bool active = i < tabCount;
                tab.Root.SetActive(active);
                if (!active)
                {
                    tab.BoundUnitId = null;
                    continue;
                }

                UnitState u = _policyUnitsBuffer[i];
                tab.BoundUnitId = u.InstanceId;
                string unitName = u.Name ?? u.Role.ToString();
                tab.Label.text = u.IsAlive ? unitName : $"{unitName} (KO)";
                tab.Label.color = u.IsAlive ? UguiThemeFactory.TextPrimary : UguiThemeFactory.TextMuted;
                bool isSelected = selectedUnit != null && u.InstanceId == selectedUnit.InstanceId;
                Color tabBg = isSelected ? BtnActiveColor : (u.IsAlive ? BtnTabUnselectedColor : new Color(0.18f, 0.22f, 0.28f, 0.75f));
                SetButtonColor(tab.Button, tabBg);

                if (tab.PortraitIcon != null && UnitSpriteAnimationSet.TryGetPortrait(u, out Sprite tabSprite))
                {
                    tab.PortraitIcon.sprite = tabSprite;
                    tab.PortraitIcon.color = u.IsAlive ? Color.white : new Color(0.45f, 0.45f, 0.48f, 0.78f);
                    tab.PortraitIcon.gameObject.SetActive(true);
                }
                else if (tab.PortraitIcon != null)
                {
                    tab.PortraitIcon.gameObject.SetActive(false);
                }
            }

            if (selectedUnit == null)
            {
                if (_policySummaryPortraitIcon != null) _policySummaryPortraitIcon.gameObject.SetActive(false);
                _policyUnitSummaryText.text = "Không có tướng khả dụng";
                _behaviorValueText.text = "-";
                _behaviorDescText.text = string.Empty;
                _targetValueText.text = "-";
                _targetDescText.text = string.Empty;
                _conditionValueText.text = "-";
                _conditionDescText.text = string.Empty;
                return;
            }

            if (selectedUnit.AIPolicy == null)
            {
                selectedUnit.AIPolicy = new UnitAIPolicy();
            }

            UnitAIPolicy policy = selectedUnit.AIPolicy;
            if (_policySummaryPortraitIcon != null)
            {
                if (UnitSpriteAnimationSet.TryGetPortrait(selectedUnit, out Sprite summarySprite))
                {
                    _policySummaryPortraitIcon.sprite = summarySprite;
                    _policySummaryPortraitIcon.color = selectedUnit.IsAlive ? Color.white : new Color(0.45f, 0.45f, 0.48f, 0.78f);
                    _policySummaryPortraitIcon.gameObject.SetActive(true);
                }
                else
                {
                    _policySummaryPortraitIcon.gameObject.SetActive(false);
                }
            }
            _policyUnitSummaryText.text =
                $"{selectedUnit.Name} ({BattleUiDescriptions.GetRoleLabelVi(selectedUnit.Role)})  •  HP: {selectedUnit.CurrentHP}/{selectedUnit.MaxHP}  •  ATK {selectedUnit.Attack} / DEF {selectedUnit.Defense} / SPD {selectedUnit.Speed}";

            _behaviorValueText.text = BattleUiDescriptions.GetBehaviorPresetVi(policy.BehaviorPreset);
            _behaviorDescText.text = GetBehaviorPresetDescription(policy.BehaviorPreset);

            _targetValueText.text = BattleUiDescriptions.GetTargetPriorityVi(policy.PrimaryTargetRule);
            _targetDescText.text = GetTargetRuleDescription(policy.PrimaryTargetRule);

            _conditionValueText.text = BattleUiDescriptions.GetSkillConditionVi(policy.SpecialSkillCondition);
            _conditionDescText.text = GetSkillConditionDescription(policy.SpecialSkillCondition);
        }

        private void RefreshTeamPresetDropdownDisplay()
        {
            int matched = UnitAIPolicy.DetectMatchingTeamPreset(_policyUnitsBuffer);
            if (_teamPresetValueText != null)
            {
                _teamPresetValueText.text = matched >= 0
                    ? BattleUiDescriptions.GetTeamTacticPresetLabelVi((TeamTacticPreset)matched)
                    : "Tùy Chỉnh";
                _teamPresetValueText.color = matched >= 0
                    ? UguiThemeFactory.AccentGold
                    : UguiThemeFactory.AllyCyan;
            }

            for (int i = 0; i < TeamPresetOptionCount; i++)
            {
                bool isSelected = i == matched;
                if (_teamPresetOptionBgs[i] != null)
                {
                    _teamPresetOptionBgs[i].color = isSelected
                        ? new Color(0.18f, 0.42f, 0.62f, 0.96f)
                        : new Color(0.18f, 0.15f, 0.125f, 0.94f);
                }
                if (_teamPresetOptionLabels[i] != null)
                {
                    _teamPresetOptionLabels[i].color = isSelected
                        ? Color.white
                        : UguiThemeFactory.TextPrimary;
                }
            }
        }

        private UnitState ResolveSelectedPolicyUnit()
        {
            if (_policyUnitsBuffer.Count == 0) return null;

            if (!string.IsNullOrEmpty(_selectedPolicyUnitId))
            {
                for (int i = 0; i < _policyUnitsBuffer.Count; i++)
                {
                    if (_policyUnitsBuffer[i].InstanceId == _selectedPolicyUnitId)
                    {
                        return _policyUnitsBuffer[i];
                    }
                }
            }

            _selectedPolicyUnitId = _policyUnitsBuffer[0].InstanceId;
            return _policyUnitsBuffer[0];
        }

        private void OnClickSelectPolicyTab(int index)
        {
            if (index < 0 || index >= MaxPolicyTabs) return;
            string unitId = _policyTabs[index].BoundUnitId;
            if (string.IsNullOrEmpty(unitId)) return;

            PlayClickSfx();
            _selectedPolicyUnitId = unitId;
            RefreshPolicyModalContents();
        }

        private void CycleBehaviorPreset(int delta)
        {
            PlayClickSfx();
            UnitState unit = ResolveSelectedPolicyUnit();
            if (unit == null) return;
            if (unit.AIPolicy == null) unit.AIPolicy = new UnitAIPolicy();

            int next = (((int)unit.AIPolicy.BehaviorPreset + delta) % 5 + 5) % 5;
            unit.AIPolicy.BehaviorPreset = (UnitBehaviorPreset)next;
            sandboxController?.BumpProfileRevision();
            RefreshPolicyModalContents();
        }

        private void CycleTargetPriority(int delta)
        {
            PlayClickSfx();
            UnitState unit = ResolveSelectedPolicyUnit();
            if (unit == null) return;
            if (unit.AIPolicy == null) unit.AIPolicy = new UnitAIPolicy();

            int next = (((int)unit.AIPolicy.PrimaryTargetRule + delta) % 6 + 6) % 6;
            unit.AIPolicy.PrimaryTargetRule = (TargetPriorityRule)next;
            sandboxController?.BumpProfileRevision();
            RefreshPolicyModalContents();
        }

        private void CycleSkillCondition(int delta)
        {
            PlayClickSfx();
            UnitState unit = ResolveSelectedPolicyUnit();
            if (unit == null) return;
            if (unit.AIPolicy == null) unit.AIPolicy = new UnitAIPolicy();

            int next = (((int)unit.AIPolicy.SpecialSkillCondition + delta) % 6 + 6) % 6;
            unit.AIPolicy.SpecialSkillCondition = (SkillConditionType)next;
            sandboxController?.BumpProfileRevision();
            RefreshPolicyModalContents();
        }

        private void OnClickClosePolicyModal()
        {
            PlayClickSfx();
            ClosePolicyModal();
        }

        // =========================================================================
        // HELPERS
        // =========================================================================

        private string BuildRelicsSummary(RunState run)
        {
            if (run == null || run.CollectedRelics == null || run.CollectedRelics.Count == 0)
            {
                return "Di vật hiện có: Chưa thu thập";
            }

            string text = "Di vật hiện có: ";
            for (int i = 0; i < run.CollectedRelics.Count; i++)
            {
                if (i > 0) text += ", ";
                text += BattleUiDescriptions.GetRelicTitle(run.CollectedRelics[i]);
            }
            return text;
        }

        private static string GetRewardBadgeLabel(UpgradeRewardType rewardType)
        {
            switch (rewardType)
            {
                case UpgradeRewardType.GrantRelic: return "DI VẬT";
                case UpgradeRewardType.TeamHeal30Percent: return "HỒI MÁU ĐỘI";
                case UpgradeRewardType.BoostGuardianDefense: return "GUARDIAN +DEF";
                case UpgradeRewardType.BoostGuardianMaxHp: return "GUARDIAN +HP";
                case UpgradeRewardType.BoostVanguardAttack: return "VANGUARD +ATK";
                case UpgradeRewardType.BoostVanguardMaxHp: return "VANGUARD +HP";
                case UpgradeRewardType.BoostMageAttack: return "MAGE +ATK";
                case UpgradeRewardType.BoostMageEnergy: return "MAGE +ENERGY";
                case UpgradeRewardType.BoostRangerAttack: return "RANGER +ATK";
                case UpgradeRewardType.BoostRangerSpeed: return "RANGER +CRIT";
                case UpgradeRewardType.BoostMedicHealPower: return "MEDIC +HEAL/SHIELD";
                case UpgradeRewardType.BoostMedicMaxHp: return "MEDIC +HP";
                case UpgradeRewardType.BoostTeamAllStats: return "TOÀN ĐỘI +CHỈ SỐ";
                default: return rewardType.ToString().ToUpperInvariant();
            }
        }

        private static Color GetRewardAccentColor(UpgradeRewardType rewardType)
        {
            switch (rewardType)
            {
                case UpgradeRewardType.GrantRelic: return UguiThemeFactory.AccentGold;
                case UpgradeRewardType.TeamHeal30Percent: return UguiThemeFactory.HpGreen;
                case UpgradeRewardType.BoostGuardianDefense:
                case UpgradeRewardType.BoostGuardianMaxHp: return UguiThemeFactory.ShieldBlue;
                case UpgradeRewardType.BoostVanguardAttack:
                case UpgradeRewardType.BoostVanguardMaxHp:
                case UpgradeRewardType.BoostRangerAttack:
                case UpgradeRewardType.BoostRangerSpeed: return OrbDamageColor;
                case UpgradeRewardType.BoostMageAttack:
                case UpgradeRewardType.BoostMageEnergy: return OrbStunColor;
                case UpgradeRewardType.BoostMedicHealPower:
                case UpgradeRewardType.BoostMedicMaxHp: return UguiThemeFactory.HpGreen;
                default: return UguiThemeFactory.AllyCyan;
            }
        }

        private static string GetBehaviorPresetDescription(UnitBehaviorPreset preset)
        {
            switch (preset)
            {
                case UnitBehaviorPreset.Aggressive: return "Ưu tiên dồn sát thương và kết liễu địch.";
                case UnitBehaviorPreset.Defensive: return "Ưu tiên tạo Giáp và che chắn đồng đội.";
                case UnitBehaviorPreset.Support: return "Ưu tiên hồi máu và giữ an toàn cho đội hình.";
                case UnitBehaviorPreset.Tactical: return "Ưu tiên gây Choáng / Đánh Dấu.";
                default: return "Cân bằng công, thủ và hỗ trợ theo tình huống.";
            }
        }

        private static string GetTargetRuleDescription(TargetPriorityRule rule)
        {
            switch (rule)
            {
                case TargetPriorityRule.MarkedFirst: return "Nhắm vào mục tiêu đang bị Đánh Dấu.";
                case TargetPriorityRule.LowestHP: return "Nhắm vào kẻ địch còn ít % HP nhất.";
                case TargetPriorityRule.HighestThreat: return "Nhắm vào kẻ địch nguy hiểm nhất.";
                case TargetPriorityRule.SupportFirst: return "Ưu tiên hạ Hỗ Trợ & Pháp Sư địch.";
                case TargetPriorityRule.FrontlineFirst: return "Ưu tiên đánh hàng Trước của địch.";
                default: return "Tự chọn mục tiêu tối ưu theo Utility AI.";
            }
        }

        private static string GetSkillConditionDescription(SkillConditionType condition)
        {
            switch (condition)
            {
                case SkillConditionType.TargetHpBelow40: return "Dùng chiêu khi mục tiêu dưới 40% HP.";
                case SkillConditionType.AllyHpBelow50: return "Dùng chiêu khi đồng đội dưới 50% HP.";
                case SkillConditionType.EnemiesAliveAtLeast3: return "Dùng chiêu khi phe địch còn từ 3 tên trở lên.";
                case SkillConditionType.TargetNotStunned: return "Chỉ dùng khi mục tiêu chưa bị Choáng.";
                case SkillConditionType.TargetNotMarked: return "Ưu tiên dùng lên mục tiêu chưa Đánh Dấu.";
                default: return "Luôn dùng chiêu ngay khi đủ Energy & hồi chiêu.";
            }
        }

        private void PlayClickSfx()
        {
            if (sandboxController != null && sandboxController.AudioManager != null)
            {
                sandboxController.AudioManager.PlayUiClick();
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

        private static void SetTopAnchored(RectTransform rt, float topOffset, float height, float horizontalPadding)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(horizontalPadding, -(topOffset + height));
            rt.offsetMax = new Vector2(-horizontalPadding, -topOffset);
        }
    }
}
