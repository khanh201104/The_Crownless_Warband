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

        private sealed class RewardCardSlot
        {
            public GameObject Root;
            public UnityEngine.UI.Image BorderOutline;
            public UnityEngine.UI.Image BadgeBg;
            public TextMeshProUGUI BadgeText;
            public TextMeshProUGUI TitleText;
            public TextMeshProUGUI DescText;
            public UnityEngine.UI.Button SelectButton;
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
        private Canvas _policyCanvas;

        // 1. Reward Canvas controls
        private TextMeshProUGUI _rewardRelicsSubtitle;
        private GameObject _rewardCardsContainer;
        private readonly RewardCardSlot[] _rewardCards = new RewardCardSlot[MaxRewardCards];
        private GameObject _rewardEmptyFallback;
        private UnityEngine.UI.Button _rewardEmptyReturnButton;

        // 2. AI Policy Modal controls
        private TextMeshProUGUI _policyScopeText;
        private readonly PolicyTabSlot[] _policyTabs = new PolicyTabSlot[MaxPolicyTabs];
        private UnityEngine.UI.Image _policySummaryPortraitIcon;
        private TextMeshProUGUI _policyUnitSummaryText;
        private TextMeshProUGUI _behaviorValueText;
        private TextMeshProUGUI _behaviorDescText;
        private UnityEngine.UI.Button _behaviorNextButton;
        private TextMeshProUGUI _targetValueText;
        private TextMeshProUGUI _targetDescText;
        private UnityEngine.UI.Button _targetNextButton;
        private TextMeshProUGUI _conditionValueText;
        private TextMeshProUGUI _conditionDescText;
        private UnityEngine.UI.Button _conditionNextButton;
        private UnityEngine.UI.Button _policySaveCloseButton;

        private readonly List<UnitState> _policyUnitsBuffer = new List<UnitState>(8);
        private string _selectedPolicyUnitId;
        private bool _isPolicyOpen;

        // Dirty-tracking state to avoid per-frame allocations
        private bool _rewardDirty = true;
        private int _lastRewardCount = -1;
        private RunState _lastRewardRun;

        private static readonly Color OrbDamageColor = new Color(0.86f, 0.30f, 0.16f, 1f);
        private static readonly Color OrbStunColor = new Color(0.56f, 0.24f, 0.78f, 1f);
        private static readonly Color BtnActiveColor = new Color(0.16f, 0.50f, 0.68f, 1f);
        private static readonly Color BtnTabUnselectedColor = new Color(0.24f, 0.32f, 0.44f, 0.98f);
        private static readonly Color BtnGreenColor = new Color(0.14f, 0.48f, 0.32f, 1f);

        private void Awake()
        {
            EnsureReferences();
            BuildRewardCanvas();
            BuildPolicyModalCanvas();

            _rewardCanvas.gameObject.SetActive(false);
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
                    _rewardDirty = true;
                }
            }
            if (showReward)
            {
                RefreshRewardIfDirty();
            }

            bool showPolicy = hasController && !debugActive && mode != SandboxScreenMode.MainMenu && _isPolicyOpen;
            if (_policyCanvas.gameObject.activeSelf != showPolicy)
            {
                _policyCanvas.gameObject.SetActive(showPolicy);
            }
        }

        private void LateUpdate()
        {
            // Đóng AI Policy bằng Esc ở LateUpdate để MainMenuAndSettingsView.Update() không mở Settings đè lên cùng frame
            if (_isPolicyOpen && Input.GetKeyDown(KeyCode.Escape) &&
                (sandboxController == null || !sandboxController.IsSettingsOpen))
            {
                ClosePolicyModal();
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
            UnbindButton(_rewardEmptyReturnButton);

            for (int i = 0; i < _policyTabs.Length; i++)
            {
                if (_policyTabs[i] != null)
                {
                    UnbindButton(_policyTabs[i].Button);
                }
            }
            UnbindButton(_behaviorNextButton);
            UnbindButton(_targetNextButton);
            UnbindButton(_conditionNextButton);
            UnbindButton(_policySaveCloseButton);

            if (_rewardCanvas != null)
            {
                Destroy(_rewardCanvas.gameObject);
                _rewardCanvas = null;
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
            sandboxController.IsPolicyModalOpen = true;
            RefreshPolicyModalContents();
            if (_policyCanvas != null)
            {
                _policyCanvas.gameObject.SetActive(true);
            }
        }

        public void ClosePolicyModal()
        {
            _isPolicyOpen = false;
            if (sandboxController != null)
            {
                sandboxController.IsPolicyModalOpen = false;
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
                new Color(0f, 0f, 0f, 0.78f),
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
            cardRt.sizeDelta = new Vector2(1360f, 730f);
            cardRt.anchoredPosition = Vector2.zero;

            TextMeshProUGUI title = UguiThemeFactory.CreateTmpText(
                "RewardTitle",
                cardRt,
                "PHẦN THƯỞNG CHIẾN THẮNG — CHỌN 1 TRONG 3",
                33f,
                Color.white,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            UguiThemeFactory.ApplyTitleGradient(
                title,
                new Color(1.00f, 0.94f, 0.65f, 1f),
                new Color(0.92f, 0.54f, 0.04f, 1f));
            SetTopAnchored(title.rectTransform, 40f, 46f, 44f);

            _rewardRelicsSubtitle = UguiThemeFactory.CreateTmpText(
                "RelicsSubtitle",
                cardRt,
                string.Empty,
                17f,
                UguiThemeFactory.TextMuted,
                TextAnchor.MiddleCenter,
                FontStyle.Normal);
            _rewardRelicsSubtitle.enableAutoSizing = true;
            _rewardRelicsSubtitle.fontSizeMin = 13f;
            _rewardRelicsSubtitle.fontSizeMax = 17f;
            _rewardRelicsSubtitle.overflowMode = TextOverflowModes.Truncate;
            SetTopAnchored(_rewardRelicsSubtitle.rectTransform, 90f, 30f, 44f);

            RectTransform cardsRowRt = UguiThemeFactory.CreateRect("RewardCardsRow", cardRt);
            _rewardCardsContainer = cardsRowRt.gameObject;
            cardsRowRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardsRowRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardsRowRt.pivot = new Vector2(0.5f, 0.5f);
            cardsRowRt.sizeDelta = new Vector2(1236f, 476f);
            cardsRowRt.anchoredPosition = new Vector2(0f, -24f);

            UnityEngine.UI.HorizontalLayoutGroup rowLayout = cardsRowRt.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            rowLayout.spacing = 30f;
            rowLayout.childAlignment = TextAnchor.MiddleCenter;
            rowLayout.childControlWidth = false;
            rowLayout.childControlHeight = false;
            rowLayout.childForceExpandWidth = false;
            rowLayout.childForceExpandHeight = false;

            for (int i = 0; i < MaxRewardCards; i++)
            {
                int capturedIndex = i;
                RewardCardSlot slot = new RewardCardSlot();

                UnityEngine.UI.Image slotBg = UguiThemeFactory.CreateThemedPanel(
                    $"RewardCard_{i}",
                    cardsRowRt,
                    UguiThemeFactory.GetCharacterCardSprite(),
                    Color.white);
                RectTransform slotRt = slotBg.rectTransform;
                slotRt.sizeDelta = new Vector2(392f, 466f);

                slot.Root = slotBg.gameObject;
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
                badgeRt.sizeDelta = new Vector2(276f, 36f);
                badgeRt.anchoredPosition = new Vector2(0f, -30f);

                slot.BadgeText = UguiThemeFactory.CreateTmpText(
                    "BadgeLabel",
                    badgeRt,
                    string.Empty,
                    15f,
                    new Color(0.05f, 0.07f, 0.11f, 1f),
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                StretchFull(slot.BadgeText.rectTransform, 8f, 2f);

                slot.TitleText = UguiThemeFactory.CreateTmpText(
                    "CardTitle",
                    slotRt,
                    string.Empty,
                    22f,
                    UguiThemeFactory.TextPrimary,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                slot.TitleText.enableAutoSizing = true;
                slot.TitleText.fontSizeMin = 15f;
                slot.TitleText.fontSizeMax = 22f;
                slot.TitleText.overflowMode = TextOverflowModes.Truncate;
                RectTransform titleRt = slot.TitleText.rectTransform;
                titleRt.anchorMin = new Vector2(0f, 1f);
                titleRt.anchorMax = new Vector2(1f, 1f);
                titleRt.pivot = new Vector2(0.5f, 1f);
                titleRt.offsetMin = new Vector2(28f, -146f);
                titleRt.offsetMax = new Vector2(-28f, -78f);

                slot.DescText = UguiThemeFactory.CreateTmpText(
                    "CardDesc",
                    slotRt,
                    string.Empty,
                    17f,
                    UguiThemeFactory.TextMuted,
                    TextAnchor.UpperCenter,
                    FontStyle.Normal);
                slot.DescText.enableAutoSizing = true;
                slot.DescText.fontSizeMin = 13f;
                slot.DescText.fontSizeMax = 17f;
                slot.DescText.overflowMode = TextOverflowModes.Truncate;
                RectTransform descRt = slot.DescText.rectTransform;
                descRt.anchorMin = new Vector2(0f, 0f);
                descRt.anchorMax = new Vector2(1f, 1f);
                descRt.offsetMin = new Vector2(30f, 122f);
                descRt.offsetMax = new Vector2(-30f, -156f);

                slot.SelectButton = UguiThemeFactory.CreateThemedButton(
                    "SelectRewardButton",
                    slotRt,
                    "CHỌN NÂNG CẤP",
                    UguiThemeFactory.GetGoldButtonSprite(),
                    Color.white,
                    20f);
                RectTransform btnRt = slot.SelectButton.GetComponent<RectTransform>();
                btnRt.anchorMin = new Vector2(0f, 0f);
                btnRt.anchorMax = new Vector2(1f, 0f);
                btnRt.pivot = new Vector2(0.5f, 0f);
                btnRt.offsetMin = new Vector2(30f, 30f);
                btnRt.offsetMax = new Vector2(-30f, 104f);
                slot.SelectButton.onClick.AddListener(() => OnClickSelectReward(capturedIndex));

                _rewardCards[i] = slot;
            }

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

            if (!_rewardDirty && _lastRewardRun == run && _lastRewardCount == pendingCount)
            {
                return;
            }

            _rewardDirty = false;
            _lastRewardRun = run;
            _lastRewardCount = pendingCount;

            if (_rewardRelicsSubtitle != null)
            {
                _rewardRelicsSubtitle.text = BuildRelicsSummary(run);
            }

            bool hasRewards = pendingCount > 0;
            _rewardCardsContainer.SetActive(hasRewards);
            _rewardEmptyFallback.SetActive(!hasRewards);

            if (!hasRewards) return;

            for (int i = 0; i < MaxRewardCards; i++)
            {
                RewardCardSlot slot = _rewardCards[i];
                bool active = i < pendingCount;
                slot.Root.SetActive(active);
                if (!active) continue;

                RewardOption opt = run.PendingRewards[i];
                Color accent = GetRewardAccentColor(opt.RewardType);
                slot.BorderOutline.color = accent;
                slot.BadgeBg.color = accent;
                slot.BadgeText.text = GetRewardBadgeLabel(opt.RewardType);
                slot.TitleText.text = opt.Title ?? string.Empty;
                slot.DescText.text = opt.Description ?? string.Empty;
            }
        }

        private void OnClickSelectReward(int index)
        {
            PlayClickSfx();
            if (sandboxController == null) return;
            sandboxController.SelectRewardOption(index);
            _rewardDirty = true;
        }

        private void OnClickRewardEmptyReturn()
        {
            PlayClickSfx();
            if (sandboxController == null) return;
            sandboxController.ScreenMode = SandboxScreenMode.CampaignMap;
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
                "CẤU HÌNH CHIẾN THUẬT AI (UNIT AI POLICY)",
                29f,
                Color.white,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            UguiThemeFactory.ApplyTitleGradient(
                title,
                new Color(1.00f, 0.94f, 0.65f, 1f),
                new Color(0.92f, 0.54f, 0.04f, 1f));
            SetTopAnchored(title.rectTransform, 40f, 42f, 58f);

            _policyScopeText = UguiThemeFactory.CreateTmpText(
                "PolicyScopeNote",
                modalRt,
                string.Empty,
                15f,
                UguiThemeFactory.TextMuted,
                TextAnchor.MiddleCenter,
                FontStyle.Italic);
            SetTopAnchored(_policyScopeText.rectTransform, 86f, 26f, 58f);

            // Top row: 5 Unit Tabs (taller buttons)
            RectTransform tabsRowRt = UguiThemeFactory.CreateRect("UnitTabsRow", modalRt);
            SetTopAnchored(tabsRowRt, 120f, 62f, 58f);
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
                tab.Label.fontSizeMin = 12f;
                tab.Label.fontSizeMax = 16f;
                tab.Label.overflowMode = TextOverflowModes.Truncate;

                tabBtn.onClick.AddListener(() => OnClickSelectPolicyTab(capturedIndex));
                tab.Root.SetActive(false);
                _policyTabs[i] = tab;
            }

            RectTransform summaryRowRt = UguiThemeFactory.CreateRect("UnitSummaryRow", modalRt);
            SetTopAnchored(summaryRowRt, 192f, 36f, 58f);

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
            _policyUnitSummaryText.fontSizeMin = 12f;
            _policyUnitSummaryText.fontSizeMax = 16f;
            _policyUnitSummaryText.overflowMode = TextOverflowModes.Truncate;
            RectTransform sumTxtRt = _policyUnitSummaryText.rectTransform;
            sumTxtRt.anchorMin = Vector2.zero;
            sumTxtRt.anchorMax = Vector2.one;
            sumTxtRt.offsetMin = new Vector2(54f, 0f);
            sumTxtRt.offsetMax = new Vector2(-8f, 0f);

            // 3 Policy Setting Groups
            BuildPolicyRow(
                modalRt,
                236f,
                "1. BEHAVIOR PRESET (Phong cách hành vi)",
                out _behaviorValueText,
                out _behaviorDescText,
                out _behaviorNextButton);
            _behaviorNextButton.onClick.AddListener(OnClickCycleBehaviorPreset);

            BuildPolicyRow(
                modalRt,
                364f,
                "2. TARGET PRIORITY (Ưu tiên mục tiêu)",
                out _targetValueText,
                out _targetDescText,
                out _targetNextButton);
            _targetNextButton.onClick.AddListener(OnClickCycleTargetPriority);

            BuildPolicyRow(
                modalRt,
                492f,
                "3. SKILL CONDITION (Điều kiện dùng kỹ năng)",
                out _conditionValueText,
                out _conditionDescText,
                out _conditionNextButton);
            _conditionNextButton.onClick.AddListener(OnClickCycleSkillCondition);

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
            closeRt.sizeDelta = new Vector2(290f, 68f);
            closeRt.anchoredPosition = new Vector2(0f, 42f);
            _policySaveCloseButton.onClick.AddListener(OnClickClosePolicyModal);
        }

        private static void BuildPolicyRow(
            RectTransform parent,
            float topOffset,
            string sectionTitle,
            out TextMeshProUGUI valueText,
            out TextMeshProUGUI descText,
            out UnityEngine.UI.Button nextButton)
        {
            UnityEngine.UI.Image rowBg = UguiThemeFactory.CreateThemedPanel(
                "PolicyRow",
                parent,
                UguiThemeFactory.GetFooterBarSprite(),
                Color.white);
            RectTransform rowRt = rowBg.rectTransform;
            SetTopAnchored(rowRt, topOffset, 118f, 58f);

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
            valueText.fontSizeMin = 14f;
            valueText.fontSizeMax = 19f;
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
            descText.fontSizeMin = 12f;
            descText.fontSizeMax = 14f;
            descText.overflowMode = TextOverflowModes.Truncate;
            RectTransform descRt = descText.rectTransform;
            descRt.anchorMin = new Vector2(0f, 0.08f);
            descRt.anchorMax = new Vector2(0.66f, 0.42f);
            descRt.offsetMin = new Vector2(28f, 10f);
            descRt.offsetMax = Vector2.zero;

            nextButton = UguiThemeFactory.CreateTmpButton(
                "NextOptionButton",
                rowRt,
                "Đổi / Tiếp theo ->",
                new Color(0.22f, 0.40f, 0.58f, 1f),
                17f);
            RectTransform btnRt = nextButton.GetComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(1f, 0.5f);
            btnRt.anchorMax = new Vector2(1f, 0.5f);
            btnRt.pivot = new Vector2(1f, 0.5f);
            btnRt.sizeDelta = new Vector2(230f, 68f);
            btnRt.anchoredPosition = new Vector2(-28f, 0f);
        }

        private void RefreshPolicyModalContents()
        {
            _policyUnitsBuffer.Clear();
            bool inActiveBattle = sandboxController != null &&
                                  sandboxController.ScreenMode == SandboxScreenMode.ActiveBattle &&
                                  sandboxController.CurrentState != null;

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
                _policyScopeText.text = "Chỉnh trực tiếp AI Policy cho trận đấu hiện tại (lượt AI kế tiếp áp dụng ngay).";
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
                _policyScopeText.text = "Chỉnh AI Policy mặc định cho đội hình Campaign trước khi bước vào trận mới.";
            }
            else
            {
                _policyScopeText.text = "Chưa có dữ liệu đội hình.";
            }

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
                $"{selectedUnit.Name} [{selectedUnit.Role}]  •  HP: {selectedUnit.CurrentHP}/{selectedUnit.MaxHP}  •  ATK {selectedUnit.Attack} / DEF {selectedUnit.Defense} / SPD {selectedUnit.Speed}";

            _behaviorValueText.text = policy.BehaviorPreset.ToString();
            _behaviorDescText.text = GetBehaviorPresetDescription(policy.BehaviorPreset);

            _targetValueText.text = policy.PrimaryTargetRule.ToString();
            _targetDescText.text = GetTargetRuleDescription(policy.PrimaryTargetRule);

            _conditionValueText.text = policy.SpecialSkillCondition.ToString();
            _conditionDescText.text = GetSkillConditionDescription(policy.SpecialSkillCondition);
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

        private void OnClickCycleBehaviorPreset()
        {
            PlayClickSfx();
            UnitState unit = ResolveSelectedPolicyUnit();
            if (unit == null) return;
            if (unit.AIPolicy == null) unit.AIPolicy = new UnitAIPolicy();

            int next = ((int)unit.AIPolicy.BehaviorPreset + 1) % 5;
            unit.AIPolicy.BehaviorPreset = (UnitBehaviorPreset)next;
            RefreshPolicyModalContents();
        }

        private void OnClickCycleTargetPriority()
        {
            PlayClickSfx();
            UnitState unit = ResolveSelectedPolicyUnit();
            if (unit == null) return;
            if (unit.AIPolicy == null) unit.AIPolicy = new UnitAIPolicy();

            int next = ((int)unit.AIPolicy.PrimaryTargetRule + 1) % 6;
            unit.AIPolicy.PrimaryTargetRule = (TargetPriorityRule)next;
            RefreshPolicyModalContents();
        }

        private void OnClickCycleSkillCondition()
        {
            PlayClickSfx();
            UnitState unit = ResolveSelectedPolicyUnit();
            if (unit == null) return;
            if (unit.AIPolicy == null) unit.AIPolicy = new UnitAIPolicy();

            int next = ((int)unit.AIPolicy.SpecialSkillCondition + 1) % 6;
            unit.AIPolicy.SpecialSkillCondition = (SkillConditionType)next;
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
                text += run.CollectedRelics[i].ToString();
            }
            return text;
        }

        private static string GetRewardBadgeLabel(UpgradeRewardType rewardType)
        {
            switch (rewardType)
            {
                case UpgradeRewardType.GrantRelic: return "DI VẬT CHIẾN THUẬT";
                case UpgradeRewardType.TeamHeal30Percent: return "HỒI PHỤC ĐỘI HÌNH";
                case UpgradeRewardType.BoostGuardianDefense: return "PHÒNG THỦ GUARDIAN";
                case UpgradeRewardType.BoostRangerCritMark: return "SÁT THƯƠNG RANGER";
                case UpgradeRewardType.BoostMageAoE: return "CƯỜNG HÓA MAGE";
                default: return rewardType.ToString().ToUpperInvariant();
            }
        }

        private static Color GetRewardAccentColor(UpgradeRewardType rewardType)
        {
            switch (rewardType)
            {
                case UpgradeRewardType.GrantRelic: return UguiThemeFactory.AccentGold;
                case UpgradeRewardType.TeamHeal30Percent: return UguiThemeFactory.HpGreen;
                case UpgradeRewardType.BoostGuardianDefense: return UguiThemeFactory.ShieldBlue;
                case UpgradeRewardType.BoostRangerCritMark: return OrbDamageColor;
                case UpgradeRewardType.BoostMageAoE: return OrbStunColor;
                default: return UguiThemeFactory.AllyCyan;
            }
        }

        private static string GetBehaviorPresetDescription(UnitBehaviorPreset preset)
        {
            switch (preset)
            {
                case UnitBehaviorPreset.Aggressive: return "Ưu tiên tối đa kỹ năng gây sát thương và kết liễu kẻ địch.";
                case UnitBehaviorPreset.Defensive: return "Ưu tiên tạo khiên, bảo vệ đồng minh và giảm rủi ro phản công.";
                case UnitBehaviorPreset.Support: return "Ưu tiên hồi máu, buff lá chắn và giữ nhịp sống sót cho đồng đội.";
                case UnitBehaviorPreset.Tactical: return "Ưu tiên khống chế (Stun/Mark) và phối hợp hiệu ứng chiến thuật.";
                default: return "Cân bằng giữa tấn công, phòng ngự và hỗ trợ theo Utility AI.";
            }
        }

        private static string GetTargetRuleDescription(TargetPriorityRule rule)
        {
            switch (rule)
            {
                case TargetPriorityRule.MarkedFirst: return "Cộng điểm ưu tiên cao cho mục tiêu đang bị gắn dấu Marked.";
                case TargetPriorityRule.LowestHP: return "Tập trung dồn sát thương vào kẻ địch có phần trăm HP thấp nhất.";
                case TargetPriorityRule.HighestThreat: return "Nhắm vào đơn vị có chỉ số đe dọa (BaseThreat) lớn nhất.";
                case TargetPriorityRule.SupportFirst: return "Ưu tiên truy sát Medic và Mage hỗ trợ của đối phương.";
                case TargetPriorityRule.FrontlineFirst: return "Ưu tiên đánh phá hàng Frontline trước để mở đường.";
                default: return "Sử dụng công thức Utility chuẩn của AI để chấm điểm mục tiêu.";
            }
        }

        private static string GetSkillConditionDescription(SkillConditionType condition)
        {
            switch (condition)
            {
                case SkillConditionType.TargetHpBelow40: return "Chỉ ưu tiên tung kỹ năng đặc biệt khi mục tiêu dưới 40% HP.";
                case SkillConditionType.AllyHpBelow50: return "Kích hoạt kỹ năng khi có đồng minh xuống dưới 50% HP.";
                case SkillConditionType.EnemiesAliveAtLeast3: return "Ưu tiên tung kỹ năng khi phe địch còn ít nhất 3 tướng sống.";
                case SkillConditionType.TargetNotStunned: return "Chỉ dùng kỹ năng khi mục tiêu chưa bị Stun để tránh phí khống chế.";
                case SkillConditionType.TargetNotMarked: return "Ưu tiên dùng kỹ năng lên mục tiêu chưa mang trạng thái Marked.";
                default: return "Luôn cho phép sử dụng kỹ năng đặc biệt ngay khi đủ Energy & Hồi chiêu.";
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
