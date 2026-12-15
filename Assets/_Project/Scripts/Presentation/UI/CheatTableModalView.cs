using System;
using System.Collections.Generic;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Core.Meta;
using CrownlessWarband.Core.Roguelite;
using CrownlessWarband.Presentation.BattleView;
using TMPro;
using UnityEngine;

namespace CrownlessWarband.Presentation.UI
{
    /// <summary>
    /// Modal Menu Cheat Table phục vụ test game nhanh (Mở/Đóng: RightShift + C, hoặc nút X góc trên phải / ESC).
    /// Thiết kế đồng nhất với phong cách Modal uGUI của game: chữ to rõ ràng, chia 4 Tab đơn giản, quét động 100% Relic & Mảnh Chỉ Số.
    /// </summary>
    public class CheatTableModalView : MonoBehaviour
    {
        private sealed class RelicToggleUi
        {
            public RelicType Relic;
            public UnityEngine.UI.Button Button;
            public TextMeshProUGUI Label;
            public UnityEngine.UI.Image Outline;
        }

        [SerializeField] private BattleSandboxController sandboxController;

        private Canvas _canvas;
        private Canvas _godModeBadgeCanvas;
        private GameObject _godModeBadgeRoot;

        private UnityEngine.UI.Button _closeXButton;
        private readonly UnityEngine.UI.Button[] _tabButtons = new UnityEngine.UI.Button[4];
        private readonly GameObject[] _tabPanels = new GameObject[4];
        private TextMeshProUGUI _liveStatusText;
        private TextMeshProUGUI _feedbackText;

        // Tab 2 dynamic controls
        private RewardTier _selectedShardTier = RewardTier.Gold;
        private readonly UnityEngine.UI.Button[] _tierButtons = new UnityEngine.UI.Button[3];
        private readonly List<RelicToggleUi> _relicButtons = new List<RelicToggleUi>(24);

        // Tab 3 dynamic controls
        private UnityEngine.UI.Button _godModeButton;
        private TextMeshProUGUI _godModeButtonLabel;

        // Tab 4 dynamic controls
        private TextMeshProUGUI _mapProgressInfoText;

        private bool _isOpen;
        private int _activeTab;

        private static readonly Color TabActiveColor = new Color(0.72f, 0.50f, 0.16f, 1f);
        private static readonly Color TabIdleColor = new Color(0.24f, 0.20f, 0.17f, 0.96f);
        private static readonly Color BtnGoldActionColor = new Color(0.68f, 0.48f, 0.16f, 1f);
        private static readonly Color BtnGreenActionColor = new Color(0.20f, 0.54f, 0.36f, 1f);
        private static readonly Color BtnBlueActionColor = new Color(0.20f, 0.42f, 0.62f, 1f);
        private static readonly Color BtnDangerActionColor = new Color(0.64f, 0.20f, 0.20f, 1f);
        private static readonly Color BtnNeutralColor = new Color(0.28f, 0.24f, 0.21f, 0.98f);

        public bool IsOpen => _isOpen;

        private void Awake()
        {
#if !UNITY_EDITOR
            Destroy(gameObject);
            return;
#else
            EnsureReferences();
            BuildModalCanvas();
            BuildGodModeBadgeCanvas();
            _canvas.gameObject.SetActive(false);
            _godModeBadgeCanvas.gameObject.SetActive(false);
#endif
        }

        private void OnDestroy()
        {
            if (_canvas != null)
            {
                Destroy(_canvas.gameObject);
                _canvas = null;
            }
            if (_godModeBadgeCanvas != null)
            {
                Destroy(_godModeBadgeCanvas.gameObject);
                _godModeBadgeCanvas = null;
            }
        }

        private void Update()
        {
#if UNITY_EDITOR
            EnsureReferences();

            if (Input.GetKey(KeyCode.RightShift) && Input.GetKeyDown(KeyCode.C))
            {
                Toggle();
            }
            else if (_isOpen && Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
            }

            if (sandboxController != null)
            {
                sandboxController.IsCheatModalOpen = _isOpen;

                bool showGodBadge = sandboxController.CheatGodMode &&
                                    sandboxController.ScreenMode != SandboxScreenMode.MainMenu;
                if (_godModeBadgeCanvas != null && _godModeBadgeCanvas.gameObject.activeSelf != showGodBadge)
                {
                    _godModeBadgeCanvas.gameObject.SetActive(showGodBadge);
                }
            }

            if (_isOpen)
            {
                RefreshDynamicTexts();
            }
#endif
        }

        public void Toggle()
        {
#if UNITY_EDITOR
            if (_isOpen) Close();
            else Open();
#endif
        }

        public void Open()
        {
#if !UNITY_EDITOR
            return;
#else
            EnsureReferences();
            _isOpen = true;
            if (sandboxController != null)
            {
                sandboxController.IsCheatModalOpen = true;
                sandboxController.AudioManager?.PlayModalOpen();
            }
            if (_canvas != null)
            {
                _canvas.gameObject.SetActive(true);
            }
            SwitchTab(_activeTab);
            RefreshDynamicTexts();
#endif
        }

        public void Close()
        {
            _isOpen = false;
            if (sandboxController != null)
            {
                sandboxController.IsCheatModalOpen = false;
                sandboxController.AudioManager?.PlayModalClose();
            }
            if (_canvas != null)
            {
                _canvas.gameObject.SetActive(false);
            }
        }

        private void EnsureReferences()
        {
            if (sandboxController == null)
            {
                sandboxController = FindFirstObjectByType<BattleSandboxController>();
            }
        }

        private void BuildGodModeBadgeCanvas()
        {
            _godModeBadgeCanvas = UguiThemeFactory.CreateOverlayCanvas("CheatGodModeBadgeCanvas", 58);
            RectTransform root = _godModeBadgeCanvas.GetComponent<RectTransform>();
            UnityEngine.UI.GraphicRaycaster gr = _godModeBadgeCanvas.GetComponent<UnityEngine.UI.GraphicRaycaster>();
            if (gr != null) gr.enabled = false;

            UnityEngine.UI.Image pill = UguiThemeFactory.CreatePanel(
                "GodModePill",
                root,
                new Color(0.10f, 0.28f, 0.16f, 0.92f),
                true);
            pill.raycastTarget = false;
            _godModeBadgeRoot = pill.gameObject;
            RectTransform rt = pill.rectTransform;
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.sizeDelta = new Vector2(180f, 34f);
            rt.anchoredPosition = new Vector2(-18f, -14f);
            UguiThemeFactory.CreateOutlineFrame("Outline", rt, new Color(0.36f, 0.96f, 0.56f, 0.92f));

            TextMeshProUGUI lbl = UguiThemeFactory.CreateTmpText(
                "GodModeLabel",
                rt,
                "GOD MODE: BẬT",
                14f,
                new Color(0.45f, 1.00f, 0.62f, 1f),
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            lbl.raycastTarget = false;
            StretchFull(lbl.rectTransform, 6f, 2f);
        }

        private void BuildModalCanvas()
        {
            _canvas = UguiThemeFactory.CreateOverlayCanvas("CheatTableModalCanvas", 60);
            RectTransform root = _canvas.GetComponent<RectTransform>();

            UnityEngine.UI.Image dimmer = UguiThemeFactory.CreatePanel(
                "DimmerBackdrop",
                root,
                new Color(0f, 0f, 0f, 0.68f),
                false);
            dimmer.raycastTarget = true;
            StretchFull(dimmer.rectTransform, 0f, 0f);

            UnityEngine.UI.Image modal = UguiThemeFactory.CreateThemedPanel(
                "CheatModalCard",
                dimmer.rectTransform,
                UguiThemeFactory.GetModalFrameSprite(),
                Color.white,
                true);
            modal.raycastTarget = true;
            RectTransform modalRt = modal.rectTransform;
            modalRt.anchorMin = new Vector2(0.5f, 0.5f);
            modalRt.anchorMax = new Vector2(0.5f, 0.5f);
            modalRt.pivot = new Vector2(0.5f, 0.5f);
            modalRt.sizeDelta = new Vector2(1180f, 800f);
            modalRt.anchoredPosition = Vector2.zero;

            // Header Title
            TextMeshProUGUI title = UguiThemeFactory.CreateTmpText(
                "CheatTitle",
                modalRt,
                "BẢNG CHEAT TEST GAME  (RShift + C)",
                28f,
                Color.white,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            UguiThemeFactory.ApplyTitleGradient(
                title,
                new Color(1.00f, 0.94f, 0.65f, 1f),
                new Color(0.92f, 0.54f, 0.04f, 1f));
            SetTopAnchored(title.rectTransform, 26f, 42f, 90f);

            // Top-right Close 'X' Button
            _closeXButton = UguiThemeFactory.CreateThemedButton(
                "CloseCheatXButton",
                modalRt,
                "X",
                UguiThemeFactory.GetNeutralButtonSprite(),
                BtnDangerActionColor,
                22f);
            RectTransform xRt = _closeXButton.GetComponent<RectTransform>();
            xRt.anchorMin = new Vector2(1f, 1f);
            xRt.anchorMax = new Vector2(1f, 1f);
            xRt.pivot = new Vector2(1f, 1f);
            xRt.sizeDelta = new Vector2(52f, 52f);
            xRt.anchoredPosition = new Vector2(-26f, -22f);
            _closeXButton.onClick.AddListener(Close);

            // Live Status Bar
            UnityEngine.UI.Image statusBg = UguiThemeFactory.CreatePanel(
                "LiveStatusBar",
                modalRt,
                new Color(0.08f, 0.09f, 0.13f, 0.92f),
                true);
            statusBg.raycastTarget = false;
            SetTopAnchored(statusBg.rectTransform, 78f, 38f, 44f);
            UguiThemeFactory.CreateOutlineFrame("Outline", statusBg.rectTransform, new Color(0.92f, 0.72f, 0.24f, 0.45f));

            _liveStatusText = UguiThemeFactory.CreateTmpText(
                "LiveStatusText",
                statusBg.rectTransform,
                string.Empty,
                16.5f,
                UguiThemeFactory.TextPrimary,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            _liveStatusText.richText = true;
            StretchFull(_liveStatusText.rectTransform, 14f, 2f);

            // 4-Tab Bar
            RectTransform tabRow = UguiThemeFactory.CreateRect("TabBarRow", modalRt);
            SetTopAnchored(tabRow, 128f, 52f, 44f);
            string[] tabLabels =
            {
                "1. TÀI NGUYÊN & META",
                "2. DI VẬT & MẢNH",
                "3. CHIẾN ĐẤU & ĐỘI",
                "4. BẢN ĐỒ & TẦNG"
            };
            for (int i = 0; i < 4; i++)
            {
                int capturedTab = i;
                UnityEngine.UI.Button tabBtn = UguiThemeFactory.CreateTmpButton(
                    $"TabBtn_{i}",
                    tabRow,
                    tabLabels[i],
                    TabIdleColor,
                    16.5f);
                RectTransform tRt = tabBtn.GetComponent<RectTransform>();
                tRt.anchorMin = new Vector2(i / 4f, 0f);
                tRt.anchorMax = new Vector2((i + 1) / 4f, 1f);
                tRt.offsetMin = new Vector2(i == 0 ? 0f : 6f, 0f);
                tRt.offsetMax = new Vector2(i == 3 ? 0f : -6f, 0f);
                tabBtn.onClick.AddListener(() => SwitchTab(capturedTab));
                _tabButtons[i] = tabBtn;
            }

            // Body Content Area
            RectTransform bodyRt = UguiThemeFactory.CreateRect("CheatBodyArea", modalRt);
            bodyRt.anchorMin = Vector2.zero;
            bodyRt.anchorMax = Vector2.one;
            bodyRt.offsetMin = new Vector2(44f, 82f);
            bodyRt.offsetMax = new Vector2(-44f, -192f);

            _tabPanels[0] = BuildResourcesAndMetaTab(bodyRt);
            _tabPanels[1] = BuildRelicsAndShardsTab(bodyRt);
            _tabPanels[2] = BuildCombatAndTeamTab(bodyRt);
            _tabPanels[3] = BuildMapAndProgressTab(bodyRt);

            // Bottom Feedback Bar
            UnityEngine.UI.Image fbBg = UguiThemeFactory.CreatePanel(
                "FeedbackBar",
                modalRt,
                new Color(0.07f, 0.08f, 0.12f, 0.90f),
                true);
            fbBg.raycastTarget = false;
            RectTransform fbRt = fbBg.rectTransform;
            fbRt.anchorMin = new Vector2(0f, 0f);
            fbRt.anchorMax = new Vector2(1f, 0f);
            fbRt.pivot = new Vector2(0.5f, 0f);
            fbRt.offsetMin = new Vector2(44f, 24f);
            fbRt.offsetMax = new Vector2(-44f, 70f);

            _feedbackText = UguiThemeFactory.CreateTmpText(
                "FeedbackText",
                fbRt,
                "Sẵn sàng test! Nhấn nút X góc trên phải, ESC hoặc RightShift + C để đóng.",
                16f,
                UguiThemeFactory.AllyCyan,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            StretchFull(_feedbackText.rectTransform, 16f, 2f);

            SwitchTab(0);
        }

        private GameObject BuildResourcesAndMetaTab(RectTransform parent)
        {
            RectTransform panel = UguiThemeFactory.CreateRect("Tab_ResourcesMeta", parent);
            StretchFull(panel, 0f, 0f);

            // Section 1: Vàng trong Run
            CreateSectionTitle(panel, "VÀNG TRONG RUN HIỆN TẠI", 10f);
            RectTransform goldRow = CreateHorizontalRow(panel, 44f, 60f);
            AddActionButton(goldRow, "+100 Vàng", BtnGoldActionColor, 18f, () => ExecuteCheat(() => sandboxController.CheatAddGold(100)));
            AddActionButton(goldRow, "+500 Vàng", BtnGoldActionColor, 18f, () => ExecuteCheat(() => sandboxController.CheatAddGold(500)));
            AddActionButton(goldRow, "+2000 Vàng", BtnGoldActionColor, 18f, () => ExecuteCheat(() => sandboxController.CheatAddGold(2000)));
            AddActionButton(goldRow, "Đặt 0 Vàng", BtnNeutralColor, 17f, () => ExecuteCheat(() => sandboxController.CheatSetGold(0)));

            // Section 2: Crown Shards (Meta)
            CreateSectionTitle(panel, "CROWN SHARDS (NÂNG CÂY KỸ NĂNG)", 128f);
            RectTransform shardRow = CreateHorizontalRow(panel, 162f, 60f);
            AddActionButton(shardRow, "+100 Shards", BtnBlueActionColor, 18f, () => ExecuteCheat(() => sandboxController.CheatAddShards(100)));
            AddActionButton(shardRow, "+500 Shards", BtnBlueActionColor, 18f, () => ExecuteCheat(() => sandboxController.CheatAddShards(500)));
            AddActionButton(shardRow, "+2000 Shards", BtnBlueActionColor, 18f, () => ExecuteCheat(() => sandboxController.CheatAddShards(2000)));

            // Section 3: Cây Kỹ Năng Meta
            CreateSectionTitle(panel, "CÂY KỸ NĂNG META (5 CLASS)", 246f);
            RectTransform treeRow = CreateHorizontalRow(panel, 280f, 64f);
            AddActionButton(treeRow, "NÂNG MAX TOÀN BỘ CÂY KỸ NĂNG", BtnGreenActionColor, 18.5f, () => ExecuteCheat(() => sandboxController.CheatMaxAllMetaSkills()));
            AddActionButton(treeRow, "RESET CÂY KỸ NĂNG (HOÀN SHARDS)", BtnDangerActionColor, 18f, () => ExecuteCheat(() => sandboxController.CheatResetMetaSkills()));

            return panel.gameObject;
        }

        private GameObject BuildRelicsAndShardsTab(RectTransform parent)
        {
            RectTransform panel = UguiThemeFactory.CreateRect("Tab_RelicsShards", parent);
            StretchFull(panel, 0f, 0f);

            // Top quick buttons
            RectTransform quickRow = CreateHorizontalRow(panel, 4f, 48f);
            AddActionButton(quickRow, "+10% Toàn Đội", BtnGoldActionColor, 15.5f, () => ExecuteCheat(() => sandboxController.CheatApplyStatShard(UpgradeRewardType.BoostTeamAllStats, RewardTier.Diamond)));
            AddActionButton(quickRow, "Mở Shop Ngay", BtnBlueActionColor, 15.5f, () => ExecuteCheat(() => { sandboxController.CheatOpenShopNow(); Close(); }));
            AddActionButton(quickRow, "Mở Bảng Thưởng", BtnGreenActionColor, 15.5f, () => ExecuteCheat(() => { sandboxController.CheatOpenRewardNow(_selectedShardTier); Close(); }));
            AddActionButton(quickRow, "Thêm Hết Relic", BtnGoldActionColor, 15.5f, () => ExecuteCheat(() => sandboxController.CheatAddAllRelics()));
            AddActionButton(quickRow, "Xóa Sạch Relic", BtnDangerActionColor, 15.5f, () => ExecuteCheat(() => sandboxController.CheatClearAllRelics()));

            // ScrollView containing both Stat Shards and All Relics
            UnityEngine.UI.Image scrollBg = UguiThemeFactory.CreatePanel("RelicsScrollBg", panel, new Color(0.06f, 0.07f, 0.10f, 0.72f), true);
            RectTransform scrollRt = scrollBg.rectTransform;
            scrollRt.anchorMin = Vector2.zero;
            scrollRt.anchorMax = Vector2.one;
            scrollRt.offsetMin = new Vector2(0f, 0f);
            scrollRt.offsetMax = new Vector2(0f, -60f);

            UnityEngine.UI.ScrollRect sr = scrollBg.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 38f;

            RectTransform vp = UguiThemeFactory.CreateRect("Viewport", scrollRt);
            StretchFull(vp, 6f, 6f);
            vp.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            sr.viewport = vp;

            RectTransform content = UguiThemeFactory.CreateRect("Content", vp);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = new Vector2(0f, 0f);

            UnityEngine.UI.VerticalLayoutGroup vlg = content.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.padding = new RectOffset(8, 8, 8, 12);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            UnityEngine.UI.ContentSizeFitter csf = content.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            csf.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            sr.content = content;

            // --- Part A: Mảnh Chỉ Số theo bậc ---
            CreateFlowHeader(content, "MẢNH CHỈ SỐ (CHỌN BẬC BÊN DƯỚI RỒI BẤM ĐỂ CỘNG NGAY):");

            RectTransform tierRow = UguiThemeFactory.CreateRect("TierRow", content);
            UnityEngine.UI.LayoutElement tierLe = tierRow.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            tierLe.preferredHeight = 42f;
            UnityEngine.UI.HorizontalLayoutGroup tierHlg = tierRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            tierHlg.spacing = 10f;
            tierHlg.childControlWidth = true;
            tierHlg.childControlHeight = true;
            tierHlg.childForceExpandWidth = true;
            tierHlg.childForceExpandHeight = true;

            string[] tierNames = { "BẬC BẠC", "BẬC VÀNG", "BẬC KIM CƯƠNG" };
            for (int t = 0; t < 3; t++)
            {
                int capturedTier = t;
                UnityEngine.UI.Button tb = UguiThemeFactory.CreateTmpButton($"TierBtn_{t}", tierRow, tierNames[t], TabIdleColor, 15.5f);
                tb.onClick.AddListener(() =>
                {
                    _selectedShardTier = (RewardTier)capturedTier;
                    PlayClickSfx();
                    RefreshDynamicTexts();
                });
                _tierButtons[t] = tb;
            }

            RectTransform shardGridRt = UguiThemeFactory.CreateRect("StatShardGrid", content);
            UnityEngine.UI.GridLayoutGroup shardGrid = shardGridRt.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            shardGrid.cellSize = new Vector2(252f, 44f);
            shardGrid.spacing = new Vector2(8f, 8f);
            shardGrid.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
            shardGrid.constraintCount = 4;

            Array rewardTypes = Enum.GetValues(typeof(UpgradeRewardType));
            for (int i = 0; i < rewardTypes.Length; i++)
            {
                UpgradeRewardType rt = (UpgradeRewardType)rewardTypes.GetValue(i);
                if (rt == UpgradeRewardType.GrantRelic ||
                    rt == UpgradeRewardType.TeamHeal30Percent ||
                    rt == UpgradeRewardType.ReviveFallenHero ||
                    rt == UpgradeRewardType.BoostTeamAllStats)
                {
                    continue;
                }

                UpgradeRewardType capturedRt = rt;
                string shortLabel = GetFriendlyStatShardName(rt);
                UnityEngine.UI.Button sb = UguiThemeFactory.CreateTmpButton($"Shard_{rt}", shardGridRt, shortLabel, BtnNeutralColor, 14.5f);
                sb.onClick.AddListener(() => ExecuteCheat(() => sandboxController.CheatApplyStatShard(capturedRt, _selectedShardTier)));
            }

            // --- Part B: Tất cả Di vật (quét động từ RelicType) ---
            CreateFlowHeader(content, "DANH SÁCH DI VẬT (BẤM ĐỂ THÊM / GỠ TRỰC TIẾP):");

            RectTransform relicGridRt = UguiThemeFactory.CreateRect("RelicGrid", content);
            UnityEngine.UI.GridLayoutGroup relicGrid = relicGridRt.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            relicGrid.cellSize = new Vector2(338f, 48f);
            relicGrid.spacing = new Vector2(8f, 8f);
            relicGrid.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
            relicGrid.constraintCount = 3;

            _relicButtons.Clear();
            Array relicValues = Enum.GetValues(typeof(RelicType));
            for (int i = 0; i < relicValues.Length; i++)
            {
                RelicType relic = (RelicType)relicValues.GetValue(i);
                if (relic == RelicType.None) continue;

                RelicType capturedRelic = relic;
                UnityEngine.UI.Button rb = UguiThemeFactory.CreateTmpButton($"Relic_{relic}", relicGridRt, relic.ToString(), BtnNeutralColor, 15f);
                UnityEngine.UI.Image outline = UguiThemeFactory.CreateOutlineFrame("Outline", rb.GetComponent<RectTransform>(), BattleUiDescriptions.GetRewardTierColor(RelicTierCatalog.GetTier(relic)));
                outline.raycastTarget = false;
                TextMeshProUGUI lbl = rb.GetComponentInChildren<TextMeshProUGUI>();
                if (lbl != null)
                {
                    lbl.enableAutoSizing = true;
                    lbl.fontSizeMin = 12.5f;
                    lbl.fontSizeMax = 15.5f;
                }
                rb.onClick.AddListener(() => ExecuteCheat(() => sandboxController.CheatToggleRelic(capturedRelic)));

                _relicButtons.Add(new RelicToggleUi
                {
                    Relic = relic,
                    Button = rb,
                    Label = lbl,
                    Outline = outline
                });
            }

            return panel.gameObject;
        }

        private GameObject BuildCombatAndTeamTab(RectTransform parent)
        {
            RectTransform panel = UguiThemeFactory.CreateRect("Tab_CombatTeam", parent);
            StretchFull(panel, 0f, 0f);

            CreateSectionTitle(panel, "CHẾ ĐỘ BẤT TỬ (GOD MODE)", 10f);
            RectTransform godRow = CreateHorizontalRow(panel, 44f, 68f);
            _godModeButton = AddActionButton(godRow, "BẤT TỬ (GOD MODE): ĐANG TẮT", BtnNeutralColor, 20f, () =>
            {
                ExecuteCheat(() =>
                {
                    sandboxController.CheatGodMode = !sandboxController.CheatGodMode;
                    sandboxController.SyncCheatGodModeToActiveBattle();
                });
            });
            _godModeButtonLabel = _godModeButton.GetComponentInChildren<TextMeshProUGUI>();

            CreateSectionTitle(panel, "HỖ TRỢ ĐỘI HÌNH TỨC THÌ", 136f);
            RectTransform teamRow = CreateHorizontalRow(panel, 170f, 64f);
            AddActionButton(teamRow, "HỒI 100% HP & HỒI SINH CẢ ĐỘI", BtnGreenActionColor, 18f, () => ExecuteCheat(() => sandboxController.CheatHealAndReviveTeam()));
            AddActionButton(teamRow, "ĐẦY 100% ENERGY & RESET HỒI CHIÊU", BtnBlueActionColor, 18f, () => ExecuteCheat(() => sandboxController.CheatFullEnergyAndResetCooldowns()));

            CreateSectionTitle(panel, "KẾT THÚC NHANH TRẬN ĐẤU HIỆN TẠI", 260f);
            RectTransform battleRow = CreateHorizontalRow(panel, 294f, 64f);
            AddActionButton(battleRow, "THẮNG NGAY TRẬN HIỆN TẠI (1-HIT)", BtnGoldActionColor, 18.5f, () => ExecuteCheat(() => { sandboxController.CheatInstantWinBattle(); Close(); }));
            AddActionButton(battleRow, "THUA NHANH (TEST GAME OVER)", BtnDangerActionColor, 18.5f, () => ExecuteCheat(() => { sandboxController.CheatInstantDefeatBattle(); Close(); }));

            return panel.gameObject;
        }

        private GameObject BuildMapAndProgressTab(RectTransform parent)
        {
            RectTransform panel = UguiThemeFactory.CreateRect("Tab_MapProgress", parent);
            StretchFull(panel, 0f, 0f);

            _mapProgressInfoText = UguiThemeFactory.CreateTmpText(
                "MapProgressInfo",
                panel,
                string.Empty,
                18f,
                UguiThemeFactory.StatSandGold,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            SetTopAnchored(_mapProgressInfoText.rectTransform, 14f, 44f, 4f);

            CreateSectionTitle(panel, "ĐIỀU HƯỚNG NHANH BẢN ĐỒ & MAP (1 → 2 → 3 → 4 → ENDLESS)", 76f);
            RectTransform row1 = CreateHorizontalRow(panel, 114f, 68f);
            AddActionButton(row1, "NHẢY THẲNG TỚI BOSS MAP HIỆN TẠI", BtnGoldActionColor, 18.5f, () => ExecuteCheat(() => { sandboxController.CheatJumpToCurrentMapBoss(); Close(); }));
            AddActionButton(row1, "MỞ KHÓA & SANG MAP KẾ TIẾP", BtnGreenActionColor, 18.5f, () => ExecuteCheat(() => { sandboxController.CheatAdvanceToNextMap(); Close(); }));

            CreateSectionTitle(panel, "ĐIỀU HƯỚNG HỆ THỐNG", 210f);
            RectTransform row2 = CreateHorizontalRow(panel, 248f, 62f);
            AddActionButton(row2, "VỀ TRẠI CHIẾN ĐOÀN (WARBAND HUB)", BtnBlueActionColor, 18f, () => ExecuteCheat(() => { sandboxController.ReturnToWarbandHub(); Close(); }));

            return panel.gameObject;
        }

        private void SwitchTab(int tabIndex)
        {
            _activeTab = Mathf.Clamp(tabIndex, 0, 3);
            PlayClickSfx();

            for (int i = 0; i < 4; i++)
            {
                if (_tabPanels[i] != null)
                {
                    _tabPanels[i].SetActive(i == _activeTab);
                }
                if (_tabButtons[i] != null)
                {
                    SetButtonColor(_tabButtons[i], i == _activeTab ? TabActiveColor : TabIdleColor);
                }
            }

            RefreshDynamicTexts();
        }

        private void ExecuteCheat(Action action)
        {
            EnsureReferences();
            PlayClickSfx();
            if (sandboxController == null) return;

            action?.Invoke();
            if (_feedbackText != null && !string.IsNullOrEmpty(sandboxController.LastStatusMessage))
            {
                _feedbackText.text = sandboxController.LastStatusMessage;
                _feedbackText.color = UguiThemeFactory.HpGreen;
            }
            RefreshDynamicTexts();
        }

        private void RefreshDynamicTexts()
        {
            if (sandboxController == null) return;

            RunState run = sandboxController.CurrentRun;
            MetaProgressionState meta = sandboxController.MetaState;
            int gold = run != null ? run.Gold : 0;
            int shards = meta != null ? meta.CrownShards : 0;
            int skillLv = meta != null ? meta.GetTotalUpgradedLevels() : 0;
            int maxLv = MetaSkillCatalog.GetTotalMaxLevels();
            int mapIdx = run != null ? CampaignGenerator.ResolveMapPresetForRun(run, out int floor1) : 0;
            string runSummary = run != null ? $"Map {mapIdx} (Boss đã hạ: {run.BossesDefeated})" : "Chưa vào Run";
            string godTag = sandboxController.CheatGodMode ? "<color=#55FF88>BẬT</color>" : "<color=#AAAAAA>TẮT</color>";

            if (_liveStatusText != null)
            {
                _liveStatusText.text =
                    $"Vàng: <color=#FFD24D>{gold}</color>   •   Shards: <color=#62E0FF>{shards}</color>   •   Skill: <color=#E8DCC4>{skillLv}/{maxLv}</color>   •   {runSummary}   •   God Mode: {godTag}";
            }

            for (int t = 0; t < _tierButtons.Length; t++)
            {
                if (_tierButtons[t] != null)
                {
                    SetButtonColor(_tierButtons[t], (int)_selectedShardTier == t ? TabActiveColor : TabIdleColor);
                }
            }

            for (int i = 0; i < _relicButtons.Count; i++)
            {
                RelicToggleUi ui = _relicButtons[i];
                bool owned = run != null && run.HasRelic(ui.Relic);
                string tierTag = RelicTierCatalog.GetTier(ui.Relic) == RewardTier.Diamond
                    ? "[KC]"
                    : (RelicTierCatalog.GetTier(ui.Relic) == RewardTier.Gold ? "[V]" : "[B]");
                if (ui.Label != null)
                {
                    ui.Label.text = owned
                        ? $"{tierTag} {BattleUiDescriptions.GetRelicTitle(ui.Relic)}  [ĐANG CÓ]"
                        : $"{tierTag} {BattleUiDescriptions.GetRelicTitle(ui.Relic)}";
                }
                SetButtonColor(ui.Button, owned ? BtnGreenActionColor : BtnNeutralColor);
            }

            if (_godModeButton != null && _godModeButtonLabel != null)
            {
                bool on = sandboxController.CheatGodMode;
                _godModeButtonLabel.text = on ? "BẤT TỬ (GOD MODE): ĐANG BẬT ✓" : "BẤT TỬ (GOD MODE): ĐANG TẮT";
                SetButtonColor(_godModeButton, on ? BtnGreenActionColor : BtnNeutralColor);
            }

            if (_mapProgressInfoText != null)
            {
                if (run != null)
                {
                    int curMap = CampaignGenerator.ResolveMapPresetForRun(run, out int dispFloor);
                    _mapProgressInfoText.text = $"Vị trí hiện tại: Map {curMap} • Tầng {dispFloor} • Boss đã đánh bại: {run.BossesDefeated} • Relic đang có: {run.CollectedRelics.Count}";
                }
                else
                {
                    _mapProgressInfoText.text = "Chưa có Run đang hoạt động. Hãy vào Run từ Trại Chiến Đoàn để dùng cheat bản đồ.";
                }
            }
        }

        private static string GetFriendlyStatShardName(UpgradeRewardType rt)
        {
            switch (rt)
            {
                case UpgradeRewardType.BoostGuardianDefense: return "Arthur +DEF";
                case UpgradeRewardType.BoostGuardianMaxHp:   return "Arthur +Max HP";
                case UpgradeRewardType.BoostVanguardAttack:  return "Roy +ATK";
                case UpgradeRewardType.BoostVanguardMaxHp:   return "Roy +Max HP";
                case UpgradeRewardType.BoostMageAttack:      return "Kalvin +ATK";
                case UpgradeRewardType.BoostMageEnergy:      return "Kalvin +EN đầu trận";
                case UpgradeRewardType.BoostRangerAttack:    return "Celine +ATK";
                case UpgradeRewardType.BoostRangerSpeed:     return "Celine +Chí mạng";
                case UpgradeRewardType.BoostMedicHealPower:  return "Rumy +Hồi máu/Giáp";
                case UpgradeRewardType.BoostMedicMaxHp:      return "Rumy +Max HP";
                default: return rt.ToString();
            }
        }

        private static void CreateSectionTitle(RectTransform parent, string text, float topOffset)
        {
            TextMeshProUGUI lbl = UguiThemeFactory.CreateTmpText(
                $"Sec_{topOffset}",
                parent,
                text,
                16f,
                UguiThemeFactory.AllyCyan,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            SetTopAnchored(lbl.rectTransform, topOffset, 28f, 4f);
        }

        private static void CreateFlowHeader(RectTransform parent, string text)
        {
            TextMeshProUGUI lbl = UguiThemeFactory.CreateTmpText(
                "FlowHeader",
                parent,
                text,
                15.5f,
                UguiThemeFactory.AllyCyan,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            UnityEngine.UI.LayoutElement le = lbl.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            le.preferredHeight = 28f;
        }

        private static RectTransform CreateHorizontalRow(RectTransform parent, float topOffset, float height)
        {
            RectTransform row = UguiThemeFactory.CreateRect($"Row_{topOffset}", parent);
            SetTopAnchored(row, topOffset, height, 4f);
            UnityEngine.UI.HorizontalLayoutGroup hlg = row.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hlg.spacing = 12f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            return row;
        }

        private static UnityEngine.UI.Button AddActionButton(
            RectTransform parentRow,
            string label,
            Color color,
            float fontSize,
            Action onClick)
        {
            UnityEngine.UI.Button btn = UguiThemeFactory.CreateTmpButton($"Btn_{label}", parentRow, label, color, fontSize);
            if (onClick != null)
            {
                btn.onClick.AddListener(() => onClick());
            }
            return btn;
        }

        private void PlayClickSfx()
        {
            sandboxController?.AudioManager?.PlayUiClick();
        }

        private static void SetButtonColor(UnityEngine.UI.Button button, Color normalColor)
        {
            if (button == null) return;
            UnityEngine.UI.ColorBlock colors = button.colors;
            colors.normalColor = normalColor;
            colors.highlightedColor = Color.Lerp(normalColor, Color.white, 0.18f);
            colors.pressedColor = Color.Lerp(normalColor, Color.black, 0.22f);
            colors.selectedColor = normalColor;
            button.colors = colors;
        }

        private static void StretchFull(RectTransform rt, float padX, float padY)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        private static void SetTopAnchored(RectTransform rt, float topOffset, float height, float padX)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(padX, -(topOffset + height));
            rt.offsetMax = new Vector2(-padX, -topOffset);
        }
    }
}
