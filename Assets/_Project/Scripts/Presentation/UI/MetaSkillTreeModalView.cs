using System;
using System.Collections.Generic;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Core.Meta;
using CrownlessWarband.Presentation.BattleView;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CrownlessWarband.Presentation.UI
{
    /// <summary>
    /// Modal Cây Kỹ Năng Meta — Bố cục 5 Cột Song Song (Phương án 1: Gỗ Óc Chó & Đồng Cổ).
    /// - Nút gốc R0 nằm ngang ở trên cùng, nối thẳng xuống 5 cột tướng song song (Arthur, Roy, Kalvin, Celine, Rumy).
    /// - Mỗi cột hiển thị 3 ô kỹ năng thẳng hàng (Chỉ số -> Kỹ năng phụ -> Ultimate), chỉ hiện Icon + Cấp/5 + 5 vạch tiến độ.
    /// - Không cần Zoom/Pan, loại bỏ chữ thừa trên cây, giữ 1 khung Chi Tiết gọn bên phải và Footer tối giản.
    /// </summary>
    public class MetaSkillTreeModalView : MonoBehaviour
    {
        private sealed class SkillNodeUi
        {
            public MetaSkillId SkillId;
            public bool IsRoot;
            public RectTransform Rect;
            public Button Button;
            public Image CardBg;
            public Image CardOutline;
            public Image IconImage;
            public Image PulseRing;
            public TextMeshProUGUI LevelText;
            public TextMeshProUGUI RootBonusText;
            public Image[] Pips;
            public float PulseTimer;
        }

        private sealed class HeroColumnUi
        {
            public UnitRole Role;
            public Image PortraitImage;
            public TextMeshProUGUI PointsText;
            public Image TrunkDropLine;
            public Image Link1To2;
            public Image Link2To3;
        }

        private readonly struct HeroColumnSpec
        {
            public readonly UnitRole Role;
            public readonly string HeroName;
            public readonly string RoleLabelVi;
            public readonly MetaSkillId Tier1Id;
            public readonly MetaSkillId Tier2Id;
            public readonly MetaSkillId Tier3Id;

            public HeroColumnSpec(UnitRole role, string heroName, string roleLabelVi, MetaSkillId t1, MetaSkillId t2, MetaSkillId t3)
            {
                Role = role;
                HeroName = heroName;
                RoleLabelVi = roleLabelVi;
                Tier1Id = t1;
                Tier2Id = t2;
                Tier3Id = t3;
            }
        }

        private static readonly HeroColumnSpec[] ColumnSpecs =
        {
            new HeroColumnSpec(UnitRole.Guardian, "Arthur", "Hộ Vệ",  MetaSkillId.G1_IronGuard,      MetaSkillId.G2_OpeningAegis,   MetaSkillId.G3_UndyingBastion),
            new HeroColumnSpec(UnitRole.Vanguard, "Roy",    "Đấu Sĩ", MetaSkillId.V1_VanguardBlade,  MetaSkillId.V2_ShatterImpact,  MetaSkillId.V3_FrenzyVanguard),
            new HeroColumnSpec(UnitRole.Mage,     "Kalvin", "Pháp Sư",MetaSkillId.M1_ArcaneFlow,     MetaSkillId.M2_NumbedFrost,    MetaSkillId.M3_CataclysmMeteor),
            new HeroColumnSpec(UnitRole.Ranger,   "Celine", "Xạ Thủ", MetaSkillId.R1_HawkEye,        MetaSkillId.R2_FatedPrey,      MetaSkillId.R3_ExecutionShot),
            new HeroColumnSpec(UnitRole.Medic,    "Rumy",   "Hỗ Trợ", MetaSkillId.H1_RevivalBlessing,MetaSkillId.H2_FieldLogistics, MetaSkillId.H3_RadiantOverheal),
        };

        private static readonly string[] TierTagLabels = { "CHỈ SỐ", "KỸ NĂNG PHỤ", "ULTIMATE" };

        // Bảng màu Phương án A — Gỗ Óc Chó & Đồng Cổ
        private static readonly Color BoardBgColor        = new Color(0.114f, 0.094f, 0.082f, 0.98f); // #1D1815
        private static readonly Color ColumnBgColor       = new Color(0.145f, 0.118f, 0.102f, 0.96f); // #251E1A
        private static readonly Color NodeLockedBg        = new Color(0.125f, 0.102f, 0.088f, 0.96f); // #201A16
        private static readonly Color NodeUnlockedBg      = new Color(0.188f, 0.153f, 0.125f, 0.98f); // #302720
        private static readonly Color NodeInvestedBg      = new Color(0.245f, 0.192f, 0.132f, 0.98f); // #3F3122
        private static readonly Color NodeBorderLocked    = new Color(0.285f, 0.230f, 0.188f, 0.85f); // #493B30
        private static readonly Color NodeBorderReady     = new Color(0.740f, 0.610f, 0.400f, 0.96f); // #BD9C66
        private static readonly Color NodeBorderInvested  = new Color(0.847f, 0.631f, 0.282f, 1.00f); // #D8A148
        private static readonly Color NodeBorderSelected  = new Color(0.950f, 0.800f, 0.490f, 1.00f); // #F2CC7D
        private static readonly Color PipEmptyColor       = new Color(0.265f, 0.215f, 0.175f, 0.95f); // #44372D
        private static readonly Color ConnectorLitColor   = new Color(0.831f, 0.639f, 0.349f, 0.92f); // #D4A359
        private static readonly Color ConnectorDimColor   = new Color(0.300f, 0.240f, 0.195f, 0.65f); // #4D3D32

        [SerializeField] private BattleSandboxController sandboxController;

        private Canvas _canvas;
        private RectTransform _modalCardRt;
        private RectTransform _boardRt;

        // Header
        private TextMeshProUGUI _headerShardText;
        private TextMeshProUGUI _headerLevelText;

        // Trunk connectors
        private Image _rootTrunkVertical;
        private Image _rootTrunkHorizontal;

        // Right Inspector
        private Image _inspIconBg;
        private Image _inspIconOutline;
        private Image _inspIconImage;
        private TextMeshProUGUI _inspTitleText;
        private TextMeshProUGUI _inspSubtitleText;
        private TextMeshProUGUI _inspLevelText;
        private Image _inspProgressFill;
        private TextMeshProUGUI _inspDescText;
        private TextMeshProUGUI _inspCostLadderText;
        private TextMeshProUGUI _inspPrereqText;
        private GameObject _inspShardCostRow;
        private TextMeshProUGUI _inspShardCostText;
        private Button _inspUpgradeButton;
        private TextMeshProUGUI _inspUpgradeLabel;

        // Footer
        private TextMeshProUGUI _statusText;
        private Button _respecButton;
        private TextMeshProUGUI _respecButtonLabel;
        private Button _closeButton;

        // Respec Confirmation Overlay
        private GameObject _respecConfirmRoot;
        private TextMeshProUGUI _respecConfirmBodyText;
        private Button _respecConfirmYesBtn;
        private Button _respecConfirmCancelBtn;

        // Hover Tooltip
        private RectTransform _tooltipRt;
        private TextMeshProUGUI _tooltipTitleText;
        private TextMeshProUGUI _tooltipDescText;
        private TextMeshProUGUI _tooltipCostText;

        private readonly Dictionary<MetaSkillId, SkillNodeUi> _nodeMap = new Dictionary<MetaSkillId, SkillNodeUi>(16);
        private readonly List<SkillNodeUi> _nodeList = new List<SkillNodeUi>(16);
        private readonly List<HeroColumnUi> _columns = new List<HeroColumnUi>(5);

        private MetaSkillId _selectedSkillId = MetaSkillId.R0_WarbandOath;
        private MetaSkillId? _hoveredSkillId;
        private MetaSkillId _lastClickedSkillId;
        private float _lastClickTime = -10f;
        private bool _isOpen;

        public bool IsOpen => _isOpen;
        public MetaSkillId SelectedSkillId => _selectedSkillId;

        private void Awake()
        {
            EnsureReferences();
            BuildModalCanvas();
            _canvas.gameObject.SetActive(false);
        }

        private void Update()
        {
            EnsureReferences();

            if (sandboxController != null && sandboxController.IsDebugMode && _isOpen)
            {
                Close();
            }

            if (sandboxController != null)
            {
                sandboxController.IsSkillTreeModalOpen = _isOpen;
            }

            if (!_isOpen) return;

            UpdateUpgradePulse();
        }

        private void LateUpdate()
        {
            if (_isOpen && Input.GetKeyDown(KeyCode.Escape) &&
                (sandboxController == null || !sandboxController.IsSettingsOpen))
            {
                if (_respecConfirmRoot != null && _respecConfirmRoot.activeSelf)
                {
                    _respecConfirmRoot.SetActive(false);
                }
                else
                {
                    Close();
                }
            }
        }

        private void OnDestroy()
        {
            if (_inspUpgradeButton != null) _inspUpgradeButton.onClick.RemoveAllListeners();
            if (_respecButton != null) _respecButton.onClick.RemoveAllListeners();
            if (_closeButton != null) _closeButton.onClick.RemoveAllListeners();
            if (_respecConfirmYesBtn != null) _respecConfirmYesBtn.onClick.RemoveAllListeners();
            if (_respecConfirmCancelBtn != null) _respecConfirmCancelBtn.onClick.RemoveAllListeners();

            if (_canvas != null)
            {
                Destroy(_canvas.gameObject);
                _canvas = null;
            }
        }

        public void Open()
        {
            EnsureReferences();
            if (_canvas == null)
            {
                BuildModalCanvas();
                _canvas.gameObject.SetActive(false);
            }
            if (sandboxController != null && sandboxController.AudioManager != null)
            {
                sandboxController.AudioManager.PlayModalOpen();
            }

            _isOpen = true;
            _hoveredSkillId = null;
            if (sandboxController != null)
            {
                sandboxController.IsSkillTreeModalOpen = true;
            }
            if (_statusText != null)
            {
                _statusText.text = "Chọn ô kỹ năng để xem chi tiết bên phải • Nhấp đúp để nâng cấp nhanh.";
                _statusText.color = UguiThemeFactory.TextMuted;
            }

            HideHoverTooltip();
            if (_respecConfirmRoot != null) _respecConfirmRoot.SetActive(false);
            RefreshContents();
            if (_canvas != null)
            {
                _canvas.gameObject.SetActive(true);
            }
        }

        public void Close()
        {
            EnsureReferences();
            if (sandboxController != null && sandboxController.AudioManager != null)
            {
                sandboxController.AudioManager.PlayModalClose();
            }
            _isOpen = false;
            _hoveredSkillId = null;
            HideHoverTooltip();
            if (sandboxController != null)
            {
                sandboxController.IsSkillTreeModalOpen = false;
            }
            if (_canvas != null)
            {
                _canvas.gameObject.SetActive(false);
            }
            MainMenuAndSettingsView menu = FindFirstObjectByType<MainMenuAndSettingsView>();
            menu?.RefreshMainMenuState();
        }

        public void Toggle()
        {
            if (_isOpen) Close();
            else Open();
        }

        public void SelectNode(MetaSkillId id)
        {
            _selectedSkillId = id;
            RefreshContents();
        }

        public void ShowHoverTooltipForNode(MetaSkillId id)
        {
            _hoveredSkillId = id;
            RefreshHoverTooltip(id);
        }

        public void HideHoverTooltip()
        {
            _hoveredSkillId = null;
            if (_tooltipRt != null && _tooltipRt.gameObject.activeSelf)
            {
                _tooltipRt.gameObject.SetActive(false);
            }
        }

        public void RefreshContents()
        {
            EnsureReferences();
            MetaProgressionState meta = GetMetaState();

            if (_headerShardText != null)
            {
                _headerShardText.text = meta.CrownShards.ToString();
            }
            if (_headerLevelText != null)
            {
                _headerLevelText.text = $"ĐÃ NÂNG: {meta.GetTotalUpgradedLevels()}/{MetaSkillCatalog.TotalMaxLevels}";
            }

            bool r0Unlocked = meta.GetLevel(MetaSkillId.R0_WarbandOath) >= 1;
            Color trunkCol = r0Unlocked ? ConnectorLitColor : ConnectorDimColor;
            if (_rootTrunkVertical != null) _rootTrunkVertical.color = trunkCol;
            if (_rootTrunkHorizontal != null) _rootTrunkHorizontal.color = trunkCol;

            for (int i = 0; i < _columns.Count; i++)
            {
                RefreshHeroColumn(_columns[i], ColumnSpecs[i], meta, r0Unlocked);
            }

            for (int i = 0; i < _nodeList.Count; i++)
            {
                RefreshNodeVisual(_nodeList[i], meta);
            }

            RefreshInspector(meta);

            if (_hoveredSkillId.HasValue)
            {
                RefreshHoverTooltip(_hoveredSkillId.Value);
            }

            int invested = meta.GetTotalInvestedShards();
            if (_respecButton != null && _respecButtonLabel != null)
            {
                _respecButton.interactable = invested > 0;
                _respecButtonLabel.text = invested > 0
                    ? $"TẨY ĐIỂM (+{invested})"
                    : "TẨY ĐIỂM (MIỄN PHÍ)";
            }
        }

        // =====================================================================
        // BUILD UI (5-COLUMN VERTICAL TREE — PHƯƠNG ÁN 1)
        // =====================================================================

        private void BuildModalCanvas()
        {
            _canvas = UguiThemeFactory.CreateOverlayCanvas("MetaSkillTreeModalCanvas", 68);
            RectTransform root = _canvas.GetComponent<RectTransform>();

            Image dimmer = UguiThemeFactory.CreatePanel("ModalDimmer", root, new Color(0.03f, 0.024f, 0.020f, 0.88f), false);
            dimmer.raycastTarget = true;
            StretchFull(dimmer.rectTransform, 0f, 0f);

            Image modalCard = UguiThemeFactory.CreateThemedPanel(
                "SkillTreeModalCard",
                dimmer.rectTransform,
                UguiThemeFactory.GetModalFrameSprite(),
                Color.white);
            modalCard.raycastTarget = true;
            _modalCardRt = modalCard.rectTransform;
            _modalCardRt.anchorMin = new Vector2(0.5f, 0.5f);
            _modalCardRt.anchorMax = new Vector2(0.5f, 0.5f);
            _modalCardRt.pivot = new Vector2(0.5f, 0.5f);
            _modalCardRt.sizeDelta = new Vector2(1820f, 996f);

            BuildHeader(_modalCardRt);
            BuildBody(_modalCardRt);
            BuildFooter(_modalCardRt);
            BuildHoverTooltip(_modalCardRt);
            BuildRespecConfirmOverlay(_modalCardRt);
        }

        private void BuildRespecConfirmOverlay(RectTransform cardRt)
        {
            Image dim = UguiThemeFactory.CreatePanel("RespecConfirmOverlay", cardRt, new Color(0.02f, 0.015f, 0.012f, 0.76f), false);
            dim.raycastTarget = true;
            StretchFull(dim.rectTransform, 0f, 0f);
            _respecConfirmRoot = dim.gameObject;

            Image box = UguiThemeFactory.CreateThemedPanel("RespecConfirmBox", dim.rectTransform, UguiThemeFactory.GetModalFrameSprite(), Color.white);
            box.raycastTarget = true;
            RectTransform bRt = box.rectTransform;
            bRt.anchorMin = new Vector2(0.5f, 0.5f);
            bRt.anchorMax = new Vector2(0.5f, 0.5f);
            bRt.pivot = new Vector2(0.5f, 0.5f);
            bRt.sizeDelta = new Vector2(560f, 250f);
            bRt.anchoredPosition = Vector2.zero;

            TextMeshProUGUI ttl = UguiThemeFactory.CreateTmpText(
                "Title",
                bRt,
                "XÁC NHẬN TẨY ĐIỂM?",
                22f,
                UguiThemeFactory.AccentGold,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            SetTopAnchored(ttl.rectTransform, 24f, 34f, 28f);

            _respecConfirmBodyText = UguiThemeFactory.CreateTmpText(
                "Body",
                bRt,
                string.Empty,
                16.5f,
                UguiThemeFactory.TextPrimary,
                TextAnchor.MiddleCenter,
                FontStyle.Normal);
            _respecConfirmBodyText.richText = true;
            RectTransform bdRt = _respecConfirmBodyText.rectTransform;
            bdRt.anchorMin = new Vector2(0f, 0f);
            bdRt.anchorMax = new Vector2(1f, 1f);
            bdRt.offsetMin = new Vector2(30f, 92f);
            bdRt.offsetMax = new Vector2(-30f, -68f);

            RectTransform btnRow = UguiThemeFactory.CreateRect("ConfirmBtnRow", bRt);
            btnRow.anchorMin = new Vector2(0f, 0f);
            btnRow.anchorMax = new Vector2(1f, 0f);
            btnRow.pivot = new Vector2(0.5f, 0f);
            btnRow.offsetMin = new Vector2(34f, 26f);
            btnRow.offsetMax = new Vector2(-34f, 80f);

            HorizontalLayoutGroup hl = btnRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 16f;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = true;
            hl.childForceExpandHeight = true;

            _respecConfirmCancelBtn = UguiThemeFactory.CreateThemedButton(
                "CancelRespecBtn",
                btnRow,
                "HỦY",
                UguiThemeFactory.GetNeutralButtonSprite(),
                Color.white,
                17f);
            _respecConfirmCancelBtn.onClick.AddListener(() =>
            {
                PlayClickSfx();
                if (_respecConfirmRoot != null) _respecConfirmRoot.SetActive(false);
            });

            _respecConfirmYesBtn = UguiThemeFactory.CreateThemedButton(
                "ConfirmRespecBtn",
                btnRow,
                "XÁC NHẬN TẨY ĐIỂM",
                UguiThemeFactory.GetGoldButtonSprite(),
                Color.white,
                17f);
            _respecConfirmYesBtn.onClick.AddListener(ExecuteConfirmedRespec);

            _respecConfirmRoot.SetActive(false);
        }

        private void BuildHeader(RectTransform cardRt)
        {
            RectTransform hdrRt = UguiThemeFactory.CreateRect("HeaderBar", cardRt);
            hdrRt.anchorMin = new Vector2(0f, 1f);
            hdrRt.anchorMax = new Vector2(1f, 1f);
            hdrRt.pivot = new Vector2(0.5f, 1f);
            hdrRt.offsetMin = new Vector2(32f, -84f);
            hdrRt.offsetMax = new Vector2(-32f, -20f);

            TextMeshProUGUI title = UguiThemeFactory.CreateTmpText(
                "SkillTreeTitle",
                hdrRt,
                "CÂY KỸ NĂNG",
                28f,
                Color.white,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            UguiThemeFactory.ApplyTitleGradient(
                title,
                new Color(1.00f, 0.94f, 0.65f, 1f),
                new Color(0.90f, 0.58f, 0.14f, 1f));
            RectTransform tRt = title.rectTransform;
            tRt.anchorMin = new Vector2(0f, 0f);
            tRt.anchorMax = new Vector2(0.5f, 1f);
            tRt.offsetMin = new Vector2(6f, 0f);
            tRt.offsetMax = Vector2.zero;

            // Right Pills (Shards + Total Levels)
            RectTransform pillsRow = UguiThemeFactory.CreateRect("HeaderPills", hdrRt);
            pillsRow.anchorMin = new Vector2(1f, 0.5f);
            pillsRow.anchorMax = new Vector2(1f, 0.5f);
            pillsRow.pivot = new Vector2(1f, 0.5f);
            pillsRow.sizeDelta = new Vector2(440f, 46f);
            pillsRow.anchoredPosition = Vector2.zero;

            HorizontalLayoutGroup hLayout = pillsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hLayout.spacing = 12f;
            hLayout.childAlignment = TextAnchor.MiddleRight;
            hLayout.childControlWidth = false;
            hLayout.childControlHeight = false;
            hLayout.childForceExpandWidth = false;
            hLayout.childForceExpandHeight = false;

            // Shards Pill
            Image shardPill = UguiThemeFactory.CreatePanel("ShardsPill", pillsRow, UguiThemeFactory.CardBgWalnut, true);
            shardPill.rectTransform.sizeDelta = new Vector2(216f, 46f);
            LayoutElement shardLe = shardPill.gameObject.AddComponent<LayoutElement>();
            shardLe.minWidth = 216f;
            shardLe.preferredWidth = 216f;
            shardLe.minHeight = 46f;
            shardLe.preferredHeight = 46f;
            UguiThemeFactory.CreateOutlineFrame("Outline", shardPill.rectTransform, UguiThemeFactory.CardSelectedGold);

            Sprite shardIcon = UiIconCatalog.GetCrownShardIcon();
            Image shardImg = UguiThemeFactory.CreatePanel("ShardIcon", shardPill.rectTransform, Color.white, false);
            shardImg.sprite = shardIcon;
            shardImg.preserveAspect = true;
            shardImg.raycastTarget = false;
            shardImg.gameObject.SetActive(shardIcon != null);
            RectTransform siRt = shardImg.rectTransform;
            siRt.anchorMin = new Vector2(0f, 0.5f);
            siRt.anchorMax = new Vector2(0f, 0.5f);
            siRt.pivot = new Vector2(0f, 0.5f);
            siRt.sizeDelta = new Vector2(26f, 26f);
            siRt.anchoredPosition = new Vector2(12f, 0f);

            TextMeshProUGUI shardLbl = UguiThemeFactory.CreateTmpText("ShardLbl", shardPill.rectTransform, "SHARDS", 12.5f, UguiThemeFactory.TextMuted, TextAnchor.MiddleLeft, FontStyle.Bold);
            RectTransform slRt = shardLbl.rectTransform;
            slRt.anchorMin = new Vector2(0f, 0f);
            slRt.anchorMax = new Vector2(0.54f, 1f);
            slRt.offsetMin = new Vector2(shardIcon != null ? 44f : 14f, 0f);
            slRt.offsetMax = Vector2.zero;

            _headerShardText = UguiThemeFactory.CreateTmpText("ShardVal", shardPill.rectTransform, "0", 20f, UguiThemeFactory.StatSandGold, TextAnchor.MiddleRight, FontStyle.Bold);
            RectTransform svRt = _headerShardText.rectTransform;
            svRt.anchorMin = new Vector2(0.45f, 0f);
            svRt.anchorMax = new Vector2(1f, 1f);
            svRt.offsetMin = Vector2.zero;
            svRt.offsetMax = new Vector2(-14f, 0f);

            // Total Levels Pill
            Image lvlPill = UguiThemeFactory.CreatePanel("LevelsPill", pillsRow, UguiThemeFactory.CardBgWalnut, true);
            lvlPill.rectTransform.sizeDelta = new Vector2(204f, 46f);
            LayoutElement lvlLe = lvlPill.gameObject.AddComponent<LayoutElement>();
            lvlLe.minWidth = 204f;
            lvlLe.preferredWidth = 204f;
            lvlLe.minHeight = 46f;
            lvlLe.preferredHeight = 46f;
            UguiThemeFactory.CreateOutlineFrame("Outline", lvlPill.rectTransform, UguiThemeFactory.CardBorderBronze);
            _headerLevelText = UguiThemeFactory.CreateTmpText(
                "LevelsVal",
                lvlPill.rectTransform,
                $"ĐÃ NÂNG: 0/{MetaSkillCatalog.TotalMaxLevels}",
                16f,
                UguiThemeFactory.TextPrimary,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            StretchFull(_headerLevelText.rectTransform, 8f, 0f);

            Image div = UguiThemeFactory.CreatePanel("HeaderDivider", cardRt, new Color(0.831f, 0.639f, 0.349f, 0.36f), false);
            div.raycastTarget = false;
            SetTopAnchored(div.rectTransform, 90f, 2f, 32f);
        }

        private void BuildBody(RectTransform cardRt)
        {
            RectTransform bodyRt = UguiThemeFactory.CreateRect("BodyArea", cardRt);
            bodyRt.anchorMin = Vector2.zero;
            bodyRt.anchorMax = Vector2.one;
            bodyRt.offsetMin = new Vector2(32f, 92f);
            bodyRt.offsetMax = new Vector2(-32f, -102f);

            // LEFT BOARD: R0 + 5 Parallel Vertical Hero Columns (width: 1296px)
            Image boardImg = UguiThemeFactory.CreatePanel("TreeColumnsBoard", bodyRt, BoardBgColor, true);
            _boardRt = boardImg.rectTransform;
            _boardRt.anchorMin = new Vector2(0f, 0f);
            _boardRt.anchorMax = new Vector2(1f, 1f);
            _boardRt.offsetMin = Vector2.zero;
            _boardRt.offsetMax = new Vector2(-462f, 0f);
            UguiThemeFactory.CreateOutlineFrame("Outline", _boardRt, UguiThemeFactory.CardBorderBronze);

            BuildRootNodeBanner(_boardRt);
            BuildFiveHeroColumns(_boardRt);

            // RIGHT PANEL: Single Clean Inspector (width: 444px)
            BuildInspectorPanel(bodyRt);
        }

        private void BuildRootNodeBanner(RectTransform boardRt)
        {
            // Centered horizontal R0 banner at top of tree board
            Button btn = UguiThemeFactory.CreateThemedButton(
                "Node_R0",
                boardRt,
                string.Empty,
                UguiThemeFactory.GetRoundedPanelSprite(),
                Color.white,
                14f);
            // Giữ màu nền tự quản lý bằng CardBg / CardOutline
            btn.transition = Selectable.Transition.None;

            RectTransform rt = btn.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(640f, 88f);
            rt.anchoredPosition = new Vector2(0f, -16f);

            Image bg = btn.GetComponent<Image>();
            bg.color = NodeInvestedBg;
            bg.raycastTarget = true;
            bg.fillCenter = true;
            Image outline = UguiThemeFactory.CreateOutlineFrame("Outline", rt, NodeBorderInvested);
            outline.raycastTarget = false;

            Image pulseRing = UguiThemeFactory.CreateOutlineFrame("PulseRing", rt, new Color(1f, 0.85f, 0.35f, 0f));
            pulseRing.raycastTarget = false;

            // R0 Icon Box
            Image iconFrame = UguiThemeFactory.CreatePanel("IconFrame", rt, UguiThemeFactory.PortraitFrameDark, true);
            iconFrame.raycastTarget = false;
            RectTransform ifRt = iconFrame.rectTransform;
            ifRt.anchorMin = new Vector2(0f, 0.5f);
            ifRt.anchorMax = new Vector2(0f, 0.5f);
            ifRt.pivot = new Vector2(0f, 0.5f);
            ifRt.sizeDelta = new Vector2(62f, 62f);
            ifRt.anchoredPosition = new Vector2(14f, 0f);
            UguiThemeFactory.CreateOutlineFrame("Outline", ifRt, UguiThemeFactory.CardSelectedGold);

            Image iconImg = UguiThemeFactory.CreatePanel("Icon", ifRt, Color.white, false);
            iconImg.sprite = UiIconCatalog.GetSkillIcon(MetaSkillId.R0_WarbandOath);
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            StretchFull(iconImg.rectTransform, 4f, 4f);

            TextMeshProUGUI nameTxt = UguiThemeFactory.CreateTmpText(
                "RootTitle",
                rt,
                "Lời Thề Chiến Đoàn",
                20f,
                UguiThemeFactory.TextPrimary,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            RectTransform ntRt = nameTxt.rectTransform;
            ntRt.anchorMin = new Vector2(0f, 0.5f);
            ntRt.anchorMax = new Vector2(0.72f, 1f);
            ntRt.offsetMin = new Vector2(90f, 0f);
            ntRt.offsetMax = new Vector2(0f, -8f);

            TextMeshProUGUI bonusTxt = UguiThemeFactory.CreateTmpText(
                "RootBonus",
                rt,
                "Toàn đội +6% HP, +6% ATK, +6% Shards / cấp",
                14.5f,
                UguiThemeFactory.StatSandGold,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            RectTransform btRt = bonusTxt.rectTransform;
            btRt.anchorMin = new Vector2(0f, 0f);
            btRt.anchorMax = new Vector2(0.76f, 0.5f);
            btRt.offsetMin = new Vector2(90f, 10f);
            btRt.offsetMax = Vector2.zero;

            TextMeshProUGUI lvTxt = UguiThemeFactory.CreateTmpText(
                "RootLevel",
                rt,
                "Lv. 0/5",
                17f,
                UguiThemeFactory.StatSandGold,
                TextAnchor.MiddleRight,
                FontStyle.Bold);
            RectTransform ltRt = lvTxt.rectTransform;
            ltRt.anchorMin = new Vector2(0.74f, 0.48f);
            ltRt.anchorMax = new Vector2(1f, 1f);
            ltRt.offsetMin = Vector2.zero;
            ltRt.offsetMax = new Vector2(-18f, -8f);

            Image[] pips = CreatePipRow(rt, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 16f), 20f, 6f, 5f);

            SkillNodeUi ui = new SkillNodeUi
            {
                SkillId = MetaSkillId.R0_WarbandOath,
                IsRoot = true,
                Rect = rt,
                Button = btn,
                CardBg = bg,
                CardOutline = outline,
                IconImage = iconImg,
                PulseRing = pulseRing,
                LevelText = lvTxt,
                RootBonusText = bonusTxt,
                Pips = pips
            };

            BindNodeInteraction(ui);
            _nodeMap[MetaSkillId.R0_WarbandOath] = ui;
            _nodeList.Add(ui);

            // Trunk lines from R0 down to horizontal distributor
            _rootTrunkVertical = UguiThemeFactory.CreatePanel("TrunkV", boardRt, ConnectorDimColor, false);
            _rootTrunkVertical.raycastTarget = false;
            RectTransform tvRt = _rootTrunkVertical.rectTransform;
            tvRt.anchorMin = new Vector2(0.5f, 1f);
            tvRt.anchorMax = new Vector2(0.5f, 1f);
            tvRt.pivot = new Vector2(0.5f, 1f);
            tvRt.sizeDelta = new Vector2(4f, 20f);
            tvRt.anchoredPosition = new Vector2(0f, -104f);

            // Horizontal bar connecting center of col 0 (10%) to col 4 (90%)
            _rootTrunkHorizontal = UguiThemeFactory.CreatePanel("TrunkH", boardRt, ConnectorDimColor, false);
            _rootTrunkHorizontal.raycastTarget = false;
            RectTransform thRt = _rootTrunkHorizontal.rectTransform;
            thRt.anchorMin = new Vector2(0.10f, 1f);
            thRt.anchorMax = new Vector2(0.90f, 1f);
            thRt.pivot = new Vector2(0.5f, 1f);
            thRt.sizeDelta = new Vector2(0f, 4f);
            thRt.anchoredPosition = new Vector2(0f, -124f);
        }

        private void BuildFiveHeroColumns(RectTransform boardRt)
        {
            RectTransform colsRoot = UguiThemeFactory.CreateRect("HeroColumnsContainer", boardRt);
            colsRoot.anchorMin = new Vector2(0f, 0f);
            colsRoot.anchorMax = new Vector2(1f, 1f);
            colsRoot.offsetMin = new Vector2(18f, 16f);
            colsRoot.offsetMax = new Vector2(-18f, -142f);

            for (int c = 0; c < ColumnSpecs.Length; c++)
            {
                HeroColumnSpec spec = ColumnSpecs[c];
                float minX = c * 0.20f;
                float maxX = (c + 1) * 0.20f;

                // Vertical drop connector from horizontal trunk to column top
                Image dropLine = UguiThemeFactory.CreatePanel($"TrunkDrop_{c}", boardRt, ConnectorDimColor, false);
                dropLine.raycastTarget = false;
                RectTransform dlRt = dropLine.rectTransform;
                float colCenterNorm = (minX + maxX) * 0.5f;
                dlRt.anchorMin = new Vector2(colCenterNorm, 1f);
                dlRt.anchorMax = new Vector2(colCenterNorm, 1f);
                dlRt.pivot = new Vector2(0.5f, 1f);
                dlRt.sizeDelta = new Vector2(4f, 18f);
                dlRt.anchoredPosition = new Vector2(0f, -124f);

                // Column Frame
                Image colBg = UguiThemeFactory.CreatePanel($"Col_{spec.HeroName}", colsRoot, ColumnBgColor, true);
                RectTransform colRt = colBg.rectTransform;
                colRt.anchorMin = new Vector2(minX, 0f);
                colRt.anchorMax = new Vector2(maxX, 1f);
                colRt.offsetMin = new Vector2(7f, 0f);
                colRt.offsetMax = new Vector2(-7f, 0f);
                UguiThemeFactory.CreateOutlineFrame("Outline", colRt, UguiThemeFactory.CardBorderBronze);

                // Hero Header Strip inside Column
                Image hdrBg = UguiThemeFactory.CreatePanel("HeroHdr", colRt, UguiThemeFactory.CardBgWalnut, true);
                RectTransform hRt = hdrBg.rectTransform;
                hRt.anchorMin = new Vector2(0f, 1f);
                hRt.anchorMax = new Vector2(1f, 1f);
                hRt.pivot = new Vector2(0.5f, 1f);
                hRt.offsetMin = new Vector2(10f, -80f);
                hRt.offsetMax = new Vector2(-10f, -10f);
                UguiThemeFactory.CreateOutlineFrame("Outline", hRt, UguiThemeFactory.CardBorderBronze);

                Image portFrame = UguiThemeFactory.CreatePanel("PortFrame", hRt, UguiThemeFactory.PortraitFrameDark, true);
                portFrame.raycastTarget = false;
                RectTransform pfRt = portFrame.rectTransform;
                pfRt.anchorMin = new Vector2(0f, 0.5f);
                pfRt.anchorMax = new Vector2(0f, 0.5f);
                pfRt.pivot = new Vector2(0f, 0.5f);
                pfRt.sizeDelta = new Vector2(50f, 50f);
                pfRt.anchoredPosition = new Vector2(10f, 0f);
                UguiThemeFactory.CreateOutlineFrame("Outline", pfRt, UguiThemeFactory.CardSelectedGold);

                Image portImg = UguiThemeFactory.CreatePanel("Portrait", pfRt, Color.white, false);
                portImg.preserveAspect = true;
                portImg.raycastTarget = false;
                StretchFull(portImg.rectTransform, 2f, 2f);

                TextMeshProUGUI heroNameTxt = UguiThemeFactory.CreateTmpText("HeroName", hRt, spec.HeroName, 18.5f, UguiThemeFactory.TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);
                RectTransform hnRt = heroNameTxt.rectTransform;
                hnRt.anchorMin = new Vector2(0f, 0.48f);
                hnRt.anchorMax = new Vector2(1f, 1f);
                hnRt.offsetMin = new Vector2(68f, 0f);
                hnRt.offsetMax = new Vector2(-8f, -6f);

                TextMeshProUGUI rolePtsTxt = UguiThemeFactory.CreateTmpText("RolePts", hRt, $"{spec.RoleLabelVi} • 0/15", 13.5f, UguiThemeFactory.StatSandGold, TextAnchor.MiddleLeft, FontStyle.Normal);
                RectTransform rpRt = rolePtsTxt.rectTransform;
                rpRt.anchorMin = new Vector2(0f, 0f);
                rpRt.anchorMax = new Vector2(1f, 0.50f);
                rpRt.offsetMin = new Vector2(68f, 6f);
                rpRt.offsetMax = new Vector2(-8f, 0f);

                // 3 Vertical Nodes (Tier 1, Tier 2, Tier 3) — Centered cleanly in column
                // Column height ~642px; header takes top 80px -> remaining 562px for 3 nodes (150px each) + 2 gaps (38px each)
                const float nodeW = 166f;
                const float nodeH = 148f;
                const float startTopY = -102f;
                const float stepY = 184f;

                MetaSkillId[] tierIds = { spec.Tier1Id, spec.Tier2Id, spec.Tier3Id };
                Image link12 = null;
                Image link23 = null;

                for (int t = 0; t < 3; t++)
                {
                    float topY = startTopY - (t * stepY);

                    if (t > 0)
                    {
                        Image link = UguiThemeFactory.CreatePanel($"Link_{t}", colRt, ConnectorDimColor, false);
                        link.raycastTarget = false;
                        RectTransform lRt = link.rectTransform;
                        lRt.anchorMin = new Vector2(0.5f, 1f);
                        lRt.anchorMax = new Vector2(0.5f, 1f);
                        lRt.pivot = new Vector2(0.5f, 1f);
                        lRt.sizeDelta = new Vector2(4f, stepY - nodeH);
                        lRt.anchoredPosition = new Vector2(0f, topY + (stepY - nodeH));
                        if (t == 1) link12 = link;
                        else link23 = link;
                    }

                    BuildColumnNodeTile(colRt, tierIds[t], TierTagLabels[t], new Vector2(0f, topY), new Vector2(nodeW, nodeH));
                }

                _columns.Add(new HeroColumnUi
                {
                    Role = spec.Role,
                    PortraitImage = portImg,
                    PointsText = rolePtsTxt,
                    TrunkDropLine = dropLine,
                    Link1To2 = link12,
                    Link2To3 = link23
                });
            }
        }

        private void BuildColumnNodeTile(RectTransform colRt, MetaSkillId skillId, string tierTag, Vector2 topCenterPos, Vector2 size)
        {
            Button btn = UguiThemeFactory.CreateThemedButton(
                $"Node_{skillId}",
                colRt,
                string.Empty,
                UguiThemeFactory.GetRoundedPanelSprite(),
                Color.white,
                14f);
            btn.transition = Selectable.Transition.None;

            RectTransform rt = btn.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = size;
            rt.anchoredPosition = topCenterPos;

            Image bg = btn.GetComponent<Image>();
            bg.color = NodeLockedBg;
            Image outline = UguiThemeFactory.CreateOutlineFrame("Outline", rt, NodeBorderLocked);

            Image pulseRing = UguiThemeFactory.CreateOutlineFrame("PulseRing", rt, new Color(1f, 0.85f, 0.35f, 0f));
            pulseRing.raycastTarget = false;

            // Subtle compact tier tag at top
            TextMeshProUGUI tagTxt = UguiThemeFactory.CreateTmpText(
                "TierTag",
                rt,
                tierTag,
                11.5f,
                UguiThemeFactory.TextMuted,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            SetTopAnchored(tagTxt.rectTransform, 6f, 18f, 6f);

            // Big Crisp Skill Icon (no text clutter under icon!)
            Image iconFrame = UguiThemeFactory.CreatePanel("IconFrame", rt, UguiThemeFactory.PortraitFrameDark, true);
            iconFrame.raycastTarget = false;
            RectTransform ifRt = iconFrame.rectTransform;
            ifRt.anchorMin = new Vector2(0.5f, 1f);
            ifRt.anchorMax = new Vector2(0.5f, 1f);
            ifRt.pivot = new Vector2(0.5f, 1f);
            ifRt.sizeDelta = new Vector2(70f, 70f);
            ifRt.anchoredPosition = new Vector2(0f, -27f);

            Image iconImg = UguiThemeFactory.CreatePanel("Icon", ifRt, Color.white, false);
            iconImg.sprite = UiIconCatalog.GetSkillIcon(skillId);
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            StretchFull(iconImg.rectTransform, 4f, 4f);

            // Clean Level Label (0/5 or MAX)
            TextMeshProUGUI lvTxt = UguiThemeFactory.CreateTmpText(
                "LevelBadge",
                rt,
                "0/5",
                15f,
                UguiThemeFactory.StatSandGold,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            RectTransform ltRt = lvTxt.rectTransform;
            ltRt.anchorMin = new Vector2(0f, 0f);
            ltRt.anchorMax = new Vector2(1f, 0f);
            ltRt.pivot = new Vector2(0.5f, 0f);
            ltRt.sizeDelta = new Vector2(0f, 22f);
            ltRt.anchoredPosition = new Vector2(0f, 20f);

            // 5 Progress Pips at bottom of node
            Image[] pips = CreatePipRow(rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), 22f, 5f, 5f);

            SkillNodeUi ui = new SkillNodeUi
            {
                SkillId = skillId,
                IsRoot = false,
                Rect = rt,
                Button = btn,
                CardBg = bg,
                CardOutline = outline,
                IconImage = iconImg,
                PulseRing = pulseRing,
                LevelText = lvTxt,
                Pips = pips
            };

            BindNodeInteraction(ui);
            _nodeMap[skillId] = ui;
            _nodeList.Add(ui);
        }

        private void BuildInspectorPanel(RectTransform bodyRt)
        {
            Image inspBg = UguiThemeFactory.CreatePanel("SkillInspectorCard", bodyRt, UguiThemeFactory.CardBgWalnut, true);
            RectTransform ipRt = inspBg.rectTransform;
            ipRt.anchorMin = new Vector2(1f, 0f);
            ipRt.anchorMax = new Vector2(1f, 1f);
            ipRt.pivot = new Vector2(1f, 0.5f);
            ipRt.sizeDelta = new Vector2(444f, 0f);
            ipRt.anchoredPosition = Vector2.zero;
            UguiThemeFactory.CreateOutlineFrame("Outline", ipRt, UguiThemeFactory.CardSelectedGold);

            TextMeshProUGUI hdr = UguiThemeFactory.CreateTmpText(
                "InspectorHeader",
                ipRt,
                "CHI TIẾT KỸ NĂNG",
                14.5f,
                UguiThemeFactory.AccentGold,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            SetTopAnchored(hdr.rectTransform, 18f, 24f, 22f);

            // Selected Node Icon + Title
            _inspIconBg = UguiThemeFactory.CreatePanel("InspIconBg", ipRt, UguiThemeFactory.PortraitFrameDark, true);
            RectTransform ibRt = _inspIconBg.rectTransform;
            ibRt.anchorMin = new Vector2(0f, 1f);
            ibRt.anchorMax = new Vector2(0f, 1f);
            ibRt.pivot = new Vector2(0f, 1f);
            ibRt.sizeDelta = new Vector2(78f, 78f);
            ibRt.anchoredPosition = new Vector2(22f, -54f);
            _inspIconOutline = UguiThemeFactory.CreateOutlineFrame("Outline", ibRt, UguiThemeFactory.CardSelectedGold);

            _inspIconImage = UguiThemeFactory.CreatePanel("InspIcon", ibRt, Color.white, false);
            _inspIconImage.preserveAspect = true;
            _inspIconImage.raycastTarget = false;
            StretchFull(_inspIconImage.rectTransform, 5f, 5f);

            _inspTitleText = UguiThemeFactory.CreateTmpText("InspTitle", ipRt, string.Empty, 21f, UguiThemeFactory.TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);
            _inspTitleText.enableAutoSizing = true;
            _inspTitleText.fontSizeMin = 17f;
            _inspTitleText.fontSizeMax = 22f;
            RectTransform ttRt = _inspTitleText.rectTransform;
            ttRt.anchorMin = new Vector2(0f, 1f);
            ttRt.anchorMax = new Vector2(1f, 1f);
            ttRt.pivot = new Vector2(0.5f, 1f);
            ttRt.offsetMin = new Vector2(114f, -96f);
            ttRt.offsetMax = new Vector2(-20f, -54f);

            _inspSubtitleText = UguiThemeFactory.CreateTmpText("InspSubtitle", ipRt, string.Empty, 14.5f, UguiThemeFactory.TextMuted, TextAnchor.MiddleLeft, FontStyle.Normal);
            RectTransform stRt = _inspSubtitleText.rectTransform;
            stRt.anchorMin = new Vector2(0f, 1f);
            stRt.anchorMax = new Vector2(1f, 1f);
            stRt.pivot = new Vector2(0.5f, 1f);
            stRt.offsetMin = new Vector2(114f, -126f);
            stRt.offsetMax = new Vector2(-20f, -96f);

            // Level & Progress Bar
            _inspLevelText = UguiThemeFactory.CreateTmpText("InspLevel", ipRt, "Cấp hiện tại: 0 / 5", 16f, UguiThemeFactory.StatSandGold, TextAnchor.MiddleLeft, FontStyle.Bold);
            SetTopAnchored(_inspLevelText.rectTransform, 150f, 26f, 22f);

            Image progTrack = UguiThemeFactory.CreatePanel("ProgressTrack", ipRt, BoardBgColor, true);
            SetTopAnchored(progTrack.rectTransform, 182f, 14f, 22f);
            UguiThemeFactory.CreateOutlineFrame("Outline", progTrack.rectTransform, UguiThemeFactory.CardBorderBronze);

            _inspProgressFill = UguiThemeFactory.CreatePanel("ProgressFill", progTrack.rectTransform, UguiThemeFactory.CardSelectedGold, false);
            _inspProgressFill.raycastTarget = false;
            _inspProgressFill.rectTransform.anchorMin = Vector2.zero;
            _inspProgressFill.rectTransform.anchorMax = new Vector2(0f, 1f);
            _inspProgressFill.rectTransform.offsetMin = Vector2.zero;
            _inspProgressFill.rectTransform.offsetMax = Vector2.zero;

            // Effect Box
            Image descBox = UguiThemeFactory.CreatePanel("DescBox", ipRt, BoardBgColor, true);
            SetTopAnchored(descBox.rectTransform, 214f, 152f, 22f);
            UguiThemeFactory.CreateOutlineFrame("Outline", descBox.rectTransform, UguiThemeFactory.CardBorderBronze);

            _inspDescText = UguiThemeFactory.CreateTmpText("InspDesc", descBox.rectTransform, string.Empty, 18.5f, UguiThemeFactory.TextPrimary, TextAnchor.UpperLeft, FontStyle.Normal);
            _inspDescText.richText = true;
            _inspDescText.enableAutoSizing = true;
            _inspDescText.fontSizeMin = 15.5f;
            _inspDescText.fontSizeMax = 19.5f;
            StretchFull(_inspDescText.rectTransform, 16f, 14f);

            // Cost Ladder & Prerequisite
            _inspCostLadderText = UguiThemeFactory.CreateTmpText("CostLadder", ipRt, string.Empty, 14.5f, UguiThemeFactory.TextMuted, TextAnchor.MiddleLeft, FontStyle.Normal);
            _inspCostLadderText.richText = true;
            SetTopAnchored(_inspCostLadderText.rectTransform, 384f, 34f, 22f);

            _inspPrereqText = UguiThemeFactory.CreateTmpText("PrereqText", ipRt, string.Empty, 14.5f, UguiThemeFactory.TextMuted, TextAnchor.MiddleLeft, FontStyle.Normal);
            _inspPrereqText.richText = true;
            SetTopAnchored(_inspPrereqText.rectTransform, 424f, 38f, 22f);

            // Bottom Upgrade Action Block inside Inspector
            Image costBox = UguiThemeFactory.CreatePanel("CostPill", ipRt, BoardBgColor, true);
            RectTransform cbRt = costBox.rectTransform;
            cbRt.anchorMin = new Vector2(0f, 0f);
            cbRt.anchorMax = new Vector2(1f, 0f);
            cbRt.pivot = new Vector2(0.5f, 0f);
            cbRt.offsetMin = new Vector2(22f, 134f);
            cbRt.offsetMax = new Vector2(-22f, 180f);
            UguiThemeFactory.CreateOutlineFrame("Outline", cbRt, UguiThemeFactory.CardBorderBronze);
            _inspShardCostRow = costBox.gameObject;

            Sprite shardIcon = UiIconCatalog.GetCrownShardIcon();
            Image costIcon = UguiThemeFactory.CreatePanel("CostIcon", cbRt, Color.white, false);
            costIcon.sprite = shardIcon;
            costIcon.preserveAspect = true;
            costIcon.raycastTarget = false;
            costIcon.gameObject.SetActive(shardIcon != null);
            RectTransform ciRt = costIcon.rectTransform;
            ciRt.anchorMin = new Vector2(0f, 0.5f);
            ciRt.anchorMax = new Vector2(0f, 0.5f);
            ciRt.pivot = new Vector2(0f, 0.5f);
            ciRt.sizeDelta = new Vector2(24f, 24f);
            ciRt.anchoredPosition = new Vector2(12f, 0f);

            _inspShardCostText = UguiThemeFactory.CreateTmpText("CostVal", cbRt, string.Empty, 16f, UguiThemeFactory.StatSandGold, TextAnchor.MiddleLeft, FontStyle.Bold);
            RectTransform cstRt = _inspShardCostText.rectTransform;
            cstRt.anchorMin = Vector2.zero;
            cstRt.anchorMax = Vector2.one;
            cstRt.offsetMin = new Vector2(shardIcon != null ? 44f : 14f, 0f);
            cstRt.offsetMax = new Vector2(-12f, 0f);

            _inspUpgradeButton = UguiThemeFactory.CreateThemedButton(
                "InspectorUpgradeButton",
                ipRt,
                "NÂNG CẤP",
                UguiThemeFactory.GetNeutralButtonSprite(),
                UguiThemeFactory.ButtonPrimaryGold,
                19f);
            _inspUpgradeLabel = _inspUpgradeButton.GetComponentInChildren<TextMeshProUGUI>();
            RectTransform ubRt = _inspUpgradeButton.GetComponent<RectTransform>();
            ubRt.anchorMin = new Vector2(0f, 0f);
            ubRt.anchorMax = new Vector2(1f, 0f);
            ubRt.pivot = new Vector2(0.5f, 0f);
            ubRt.offsetMin = new Vector2(22f, 56f);
            ubRt.offsetMax = new Vector2(-22f, 120f);
            _inspUpgradeButton.onClick.AddListener(OnClickUpgradeSelected);

            TextMeshProUGUI tipTxt = UguiThemeFactory.CreateTmpText(
                "QuickTip",
                ipRt,
                "Mẹo: Nhấp đúp vào ô kỹ năng để nâng cấp nhanh.",
                13f,
                UguiThemeFactory.TextMuted,
                TextAnchor.MiddleCenter,
                FontStyle.Italic);
            RectTransform tipRt = tipTxt.rectTransform;
            tipRt.anchorMin = new Vector2(0f, 0f);
            tipRt.anchorMax = new Vector2(1f, 0f);
            tipRt.pivot = new Vector2(0.5f, 0f);
            tipRt.offsetMin = new Vector2(18f, 18f);
            tipRt.offsetMax = new Vector2(-18f, 44f);
        }

        private void BuildFooter(RectTransform cardRt)
        {
            Image footerBar = UguiThemeFactory.CreatePanel("FooterBar", cardRt, UguiThemeFactory.PanelBg, true);
            RectTransform fRt = footerBar.rectTransform;
            fRt.anchorMin = new Vector2(0f, 0f);
            fRt.anchorMax = new Vector2(1f, 0f);
            fRt.pivot = new Vector2(0.5f, 0f);
            fRt.offsetMin = new Vector2(32f, 20f);
            fRt.offsetMax = new Vector2(-32f, 80f);
            UguiThemeFactory.CreateOutlineFrame("Outline", fRt, UguiThemeFactory.CardBorderBronze);

            _respecButton = UguiThemeFactory.CreateThemedButton(
                "RespecBtn",
                fRt,
                "TẨY ĐIỂM (MIỄN PHÍ)",
                UguiThemeFactory.GetNeutralButtonSprite(),
                UguiThemeFactory.ButtonSecondaryWalnut,
                16f);
            _respecButtonLabel = _respecButton.GetComponentInChildren<TextMeshProUGUI>();
            RectTransform rbRt = _respecButton.GetComponent<RectTransform>();
            rbRt.anchorMin = new Vector2(0f, 0.5f);
            rbRt.anchorMax = new Vector2(0f, 0.5f);
            rbRt.pivot = new Vector2(0f, 0.5f);
            rbRt.sizeDelta = new Vector2(256f, 44f);
            rbRt.anchoredPosition = new Vector2(12f, 0f);
            _respecButton.onClick.AddListener(OnClickRespecAll);

            _statusText = UguiThemeFactory.CreateTmpText(
                "StatusToast",
                fRt,
                string.Empty,
                15f,
                UguiThemeFactory.TextMuted,
                TextAnchor.MiddleCenter,
                FontStyle.Normal);
            _statusText.enableAutoSizing = true;
            _statusText.fontSizeMin = 13f;
            _statusText.fontSizeMax = 16f;
            RectTransform sRt = _statusText.rectTransform;
            sRt.anchorMin = Vector2.zero;
            sRt.anchorMax = Vector2.one;
            sRt.offsetMin = new Vector2(284f, 4f);
            sRt.offsetMax = new Vector2(-210f, -4f);

            _closeButton = UguiThemeFactory.CreateThemedButton(
                "CloseBtn",
                fRt,
                "ĐÓNG",
                UguiThemeFactory.GetGoldButtonSprite(),
                Color.white,
                17f);
            RectTransform cbRt = _closeButton.GetComponent<RectTransform>();
            cbRt.anchorMin = new Vector2(1f, 0.5f);
            cbRt.anchorMax = new Vector2(1f, 0.5f);
            cbRt.pivot = new Vector2(1f, 0.5f);
            cbRt.sizeDelta = new Vector2(180f, 44f);
            cbRt.anchoredPosition = new Vector2(-12f, 0f);
            _closeButton.onClick.AddListener(Close);
        }

        private void BuildHoverTooltip(RectTransform cardRt)
        {
            Image tipBg = UguiThemeFactory.CreatePanel("HoverTooltip", cardRt, new Color(0.11f, 0.09f, 0.078f, 0.98f), true);
            tipBg.raycastTarget = false;
            _tooltipRt = tipBg.rectTransform;
            _tooltipRt.anchorMin = new Vector2(0.5f, 0.5f);
            _tooltipRt.anchorMax = new Vector2(0.5f, 0.5f);
            _tooltipRt.pivot = new Vector2(0.5f, 0f);
            _tooltipRt.sizeDelta = new Vector2(360f, 118f);
            UguiThemeFactory.CreateOutlineFrame("Outline", _tooltipRt, UguiThemeFactory.CardSelectedGold);

            _tooltipTitleText = UguiThemeFactory.CreateTmpText("TipTitle", _tooltipRt, string.Empty, 16f, UguiThemeFactory.AccentGold, TextAnchor.MiddleLeft, FontStyle.Bold);
            SetTopAnchored(_tooltipTitleText.rectTransform, 10f, 24f, 14f);

            _tooltipDescText = UguiThemeFactory.CreateTmpText("TipDesc", _tooltipRt, string.Empty, 14.5f, UguiThemeFactory.TextPrimary, TextAnchor.UpperLeft, FontStyle.Normal);
            RectTransform dRt = _tooltipDescText.rectTransform;
            dRt.anchorMin = new Vector2(0f, 0f);
            dRt.anchorMax = new Vector2(1f, 1f);
            dRt.offsetMin = new Vector2(14f, 34f);
            dRt.offsetMax = new Vector2(-14f, -38f);

            _tooltipCostText = UguiThemeFactory.CreateTmpText("TipCost", _tooltipRt, string.Empty, 13.5f, UguiThemeFactory.StatSandGold, TextAnchor.MiddleLeft, FontStyle.Bold);
            RectTransform cRt = _tooltipCostText.rectTransform;
            cRt.anchorMin = new Vector2(0f, 0f);
            cRt.anchorMax = new Vector2(1f, 0f);
            cRt.pivot = new Vector2(0.5f, 0f);
            cRt.sizeDelta = new Vector2(0f, 24f);
            cRt.anchoredPosition = new Vector2(0f, 8f);
            cRt.offsetMin = new Vector2(14f, 8f);
            cRt.offsetMax = new Vector2(-14f, 32f);

            _tooltipRt.gameObject.SetActive(false);
        }

        // =====================================================================
        // REFRESH VISUALS
        // =====================================================================

        private void RefreshHeroColumn(HeroColumnUi colUi, HeroColumnSpec spec, MetaProgressionState meta, bool r0Unlocked)
        {
            if (colUi == null) return;

            int pts = GetClassPoints(meta, spec.Role, out int maxPts);
            if (colUi.PointsText != null)
            {
                colUi.PointsText.text = $"{spec.RoleLabelVi} • {pts}/{maxPts}";
            }

            if (colUi.PortraitImage != null && colUi.PortraitImage.sprite == null)
            {
                if (UnitSpriteAnimationSet.TryGetPortrait(TeamSide.Player, spec.Role, false, out Sprite portrait))
                {
                    colUi.PortraitImage.sprite = portrait;
                }
            }

            int lv1 = meta.GetLevel(spec.Tier1Id);
            int lv2 = meta.GetLevel(spec.Tier2Id);
            if (colUi.TrunkDropLine != null) colUi.TrunkDropLine.color = r0Unlocked ? ConnectorLitColor : ConnectorDimColor;
            if (colUi.Link1To2 != null) colUi.Link1To2.color = lv1 >= 2 ? ConnectorLitColor : ConnectorDimColor;
            if (colUi.Link2To3 != null) colUi.Link2To3.color = lv2 >= 2 ? ConnectorLitColor : ConnectorDimColor;
        }

        private void RefreshNodeVisual(SkillNodeUi ui, MetaProgressionState meta)
        {
            if (ui == null) return;
            MetaSkillDefinition def = MetaSkillCatalog.Get(ui.SkillId);
            if (def == null) return;

            int lv = meta.GetLevel(ui.SkillId);
            bool maxed = lv >= def.MaxLevel;
            bool canUp = MetaSkillCatalog.CanUpgrade(meta, ui.SkillId, out _, out _);
            bool prereqMet = !def.PrerequisiteId.HasValue || meta.GetLevel(def.PrerequisiteId.Value) >= def.PrerequisiteMinLevel;
            bool selected = _selectedSkillId == ui.SkillId;

            if (ui.CardBg != null)
            {
                ui.CardBg.color = (lv > 0) ? NodeInvestedBg : (prereqMet ? NodeUnlockedBg : NodeLockedBg);
            }

            if (ui.CardOutline != null)
            {
                if (selected) ui.CardOutline.color = NodeBorderSelected;
                else if (lv > 0) ui.CardOutline.color = NodeBorderInvested;
                else if (canUp) ui.CardOutline.color = NodeBorderReady;
                else ui.CardOutline.color = NodeBorderLocked;
            }

            if (ui.IconImage != null)
            {
                ui.IconImage.color = (lv > 0 || prereqMet)
                    ? Color.white
                    : new Color(0.50f, 0.46f, 0.42f, 0.72f);
            }

            if (ui.LevelText != null)
            {
                ui.LevelText.text = ui.IsRoot
                    ? (maxed ? "MAX (5/5)" : $"Lv. {lv}/{def.MaxLevel}")
                    : (maxed ? "MAX" : $"{lv}/{def.MaxLevel}");
                ui.LevelText.color = (lv > 0) ? UguiThemeFactory.StatSandGold : UguiThemeFactory.TextMuted;
            }

            if (ui.RootBonusText != null && ui.IsRoot)
            {
                ui.RootBonusText.text = lv > 0
                    ? $"Đang cộng: +{lv * 6}% HP, +{lv * 6}% ATK, +{lv * 6}% Shards toàn đội"
                    : "Toàn đội +6% HP, +6% ATK, +6% Shards / cấp";
            }

            if (ui.Pips != null)
            {
                for (int p = 0; p < ui.Pips.Length; p++)
                {
                    if (ui.Pips[p] != null)
                    {
                        ui.Pips[p].color = p < lv ? UguiThemeFactory.CardSelectedGold : PipEmptyColor;
                    }
                }
            }
        }

        private void RefreshInspector(MetaProgressionState meta)
        {
            MetaSkillDefinition def = MetaSkillCatalog.Get(_selectedSkillId);
            if (def == null) return;

            int lv = meta.GetLevel(def.Id);
            bool maxed = lv >= def.MaxLevel;
            bool canUp = MetaSkillCatalog.CanUpgrade(meta, def.Id, out int nextCost, out string blockReason);

            if (_inspIconImage != null)
            {
                _inspIconImage.sprite = UiIconCatalog.GetSkillIcon(def.Id);
            }
            if (_inspIconOutline != null)
            {
                _inspIconOutline.color = lv > 0 ? UguiThemeFactory.CardSelectedGold : UguiThemeFactory.CardBorderBronze;
            }
            if (_inspTitleText != null)
            {
                _inspTitleText.text = $"[{def.Code}] {def.Title}";
            }
            if (_inspSubtitleText != null)
            {
                string owner = def.TargetRole.HasValue ? GetHeroDisplayName(def.TargetRole.Value) : "Toàn Đội Hình";
                string tierTxt = def.Tier == 0 ? "Nút Gốc" : TierTagLabels[Mathf.Clamp(def.Tier - 1, 0, 2)];
                _inspSubtitleText.text = $"{owner} • {tierTxt}";
            }
            if (_inspLevelText != null)
            {
                _inspLevelText.text = maxed
                    ? $"Cấp hiện tại: {lv} / {def.MaxLevel} (Tối đa)"
                    : $"Cấp hiện tại: {lv} / {def.MaxLevel}";
            }
            if (_inspProgressFill != null)
            {
                float ratio = def.MaxLevel > 0 ? Mathf.Clamp01((float)lv / def.MaxLevel) : 0f;
                _inspProgressFill.rectTransform.anchorMax = new Vector2(ratio, 1f);
            }
            if (_inspDescText != null)
            {
                _inspDescText.text = def.Description;
            }
            if (_inspCostLadderText != null)
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder("Chi phí: ");
                for (int i = 0; i < def.Costs.Length; i++)
                {
                    if (i > 0) sb.Append(" • ");
                    if (i < lv) sb.Append($"<color=#8C7D6B>{def.Costs[i]}</color>");
                    else if (i == lv) sb.Append($"<color=#F0CA7E><b>{def.Costs[i]}</b></color>");
                    else sb.Append($"{def.Costs[i]}");
                }
                _inspCostLadderText.text = sb.ToString();
            }
            if (_inspPrereqText != null)
            {
                if (!def.PrerequisiteId.HasValue)
                {
                    _inspPrereqText.text = "<color=#CEBFA9>Điều kiện: Nút gốc (không yêu cầu)</color>";
                }
                else
                {
                    MetaSkillDefinition pre = MetaSkillCatalog.Get(def.PrerequisiteId.Value);
                    int preLv = meta.GetLevel(def.PrerequisiteId.Value);
                    bool met = preLv >= def.PrerequisiteMinLevel;
                    string preLabel = pre != null ? $"[{pre.Code}] {pre.Title}" : def.PrerequisiteId.Value.ToString();
                    _inspPrereqText.text = met
                        ? $"<color=#DFC07A>[Đạt]</color> {preLabel} ≥ Lv.{def.PrerequisiteMinLevel}"
                        : $"<color=#E57368>[Chưa đạt]</color> Cần {preLabel} ≥ Lv.{def.PrerequisiteMinLevel} (hiện {preLv})";
                }
            }

            if (_inspShardCostRow != null && _inspShardCostText != null)
            {
                if (maxed)
                {
                    _inspShardCostRow.SetActive(false);
                }
                else
                {
                    _inspShardCostRow.SetActive(true);
                    int displayCost = lv < def.Costs.Length ? def.Costs[lv] : nextCost;
                    _inspShardCostText.text = $"Chi phí: {displayCost} Shards  •  Kho: {meta.CrownShards}";
                    _inspShardCostText.color = meta.CrownShards >= displayCost
                        ? UguiThemeFactory.StatSandGold
                        : new Color(0.92f, 0.45f, 0.42f, 1f);
                }
            }

            if (_inspUpgradeButton != null && _inspUpgradeLabel != null)
            {
                if (maxed)
                {
                    _inspUpgradeButton.interactable = false;
                    _inspUpgradeLabel.text = "ĐÃ ĐẠT CẤP TỐI ĐA";
                    SetButtonColor(_inspUpgradeButton, UguiThemeFactory.ButtonMutedWalnut);
                }
                else if (canUp)
                {
                    _inspUpgradeButton.interactable = true;
                    _inspUpgradeLabel.text = $"NÂNG CẤP (-{nextCost} SHARDS)";
                    SetButtonColor(_inspUpgradeButton, UguiThemeFactory.ButtonPrimaryGold);
                }
                else
                {
                    _inspUpgradeButton.interactable = false;
                    _inspUpgradeLabel.text = string.IsNullOrEmpty(blockReason) ? "CHƯA ĐỦ ĐIỀU KIỆN" : blockReason.ToUpperInvariant();
                    SetButtonColor(_inspUpgradeButton, UguiThemeFactory.ButtonMutedWalnut);
                }
            }
        }

        private void RefreshHoverTooltip(MetaSkillId id)
        {
            if (_tooltipRt == null || !_nodeMap.TryGetValue(id, out SkillNodeUi ui)) return;
            MetaSkillDefinition def = MetaSkillCatalog.Get(id);
            if (def == null) return;

            MetaProgressionState meta = GetMetaState();
            int lv = meta.GetLevel(id);
            bool maxed = lv >= def.MaxLevel;
            bool canUp = MetaSkillCatalog.CanUpgrade(meta, id, out int nextCost, out string reason);

            _tooltipTitleText.text = $"[{def.Code}] {def.Title}  (Lv.{lv}/{def.MaxLevel})";
            _tooltipDescText.text = def.Description;
            _tooltipCostText.text = maxed
                ? "Đã đạt cấp tối đa"
                : (canUp ? $"Nâng cấp: {nextCost} Shards (Nhấp đúp để nâng)" : reason);

            // Position right above hovered node (or below if R0 at top)
            Vector3 worldTop = ui.Rect.TransformPoint(new Vector3(0f, ui.IsRoot ? -ui.Rect.rect.height - 12f : 10f, 0f));
            Vector2 localInCard = _modalCardRt.InverseTransformPoint(worldTop);
            _tooltipRt.pivot = ui.IsRoot ? new Vector2(0.5f, 1f) : new Vector2(0.5f, 0f);
            float halfW = _modalCardRt.rect.width * 0.5f - 200f;
            localInCard.x = Mathf.Clamp(localInCard.x, -halfW, halfW);
            _tooltipRt.anchoredPosition = localInCard;
            _tooltipRt.SetAsLastSibling();
            _tooltipRt.gameObject.SetActive(true);
        }

        // =====================================================================
        // INTERACTION & HELPERS
        // =====================================================================

        private void BindNodeInteraction(SkillNodeUi ui)
        {
            MetaSkillId id = ui.SkillId;
            ui.Button.onClick.AddListener(() => OnClickNode(id));

            AddEventTrigger(ui.Button.gameObject, EventTriggerType.PointerEnter, _ => ShowHoverTooltipForNode(id));
            AddEventTrigger(ui.Button.gameObject, EventTriggerType.PointerExit, _ =>
            {
                if (_hoveredSkillId.HasValue && _hoveredSkillId.Value == id)
                {
                    HideHoverTooltip();
                }
            });
        }

        private void OnClickNode(MetaSkillId id)
        {
            float now = Time.unscaledTime;
            bool isDoubleClick = (_lastClickedSkillId == id) && ((now - _lastClickTime) <= 0.38f);
            _lastClickedSkillId = id;
            _lastClickTime = now;

            _selectedSkillId = id;
            if (isDoubleClick)
            {
                TryUpgradeSkill(id);
            }
            else
            {
                PlayClickSfx();
                RefreshContents();
            }
        }

        private void OnClickUpgradeSelected()
        {
            TryUpgradeSkill(_selectedSkillId);
        }

        private void TryUpgradeSkill(MetaSkillId id)
        {
            EnsureReferences();
            bool upgraded;
            string msg;
            if (sandboxController != null)
            {
                upgraded = sandboxController.TryUpgradeMetaSkill(id, out msg);
            }
            else
            {
                upgraded = MetaSkillCatalog.TryUpgrade(GetMetaState(), id, out msg);
            }

            if (upgraded)
            {
                if (sandboxController != null && sandboxController.AudioManager != null)
                {
                    sandboxController.AudioManager.PlaySkillUpgrade();
                }
                if (_nodeMap.TryGetValue(id, out SkillNodeUi ui))
                {
                    ui.PulseTimer = 0.45f;
                }
                SetStatus(msg, UguiThemeFactory.StatSandGold);
            }
            else
            {
                if (sandboxController != null && sandboxController.AudioManager != null)
                {
                    sandboxController.AudioManager.PlayErrorDeny();
                }
                SetStatus(msg, new Color(0.92f, 0.45f, 0.42f, 1f));
            }

            RefreshContents();
        }

        private void OnClickRespecAll()
        {
            EnsureReferences();
            MetaProgressionState meta = GetMetaState();
            int invested = meta != null ? meta.GetTotalInvestedShards() : 0;
            if (invested <= 0)
            {
                PlayClickSfx();
                SetStatus("Chưa có điểm nào để tẩy.", UguiThemeFactory.TextMuted);
                return;
            }

            PlayClickSfx();
            if (_respecConfirmBodyText != null)
            {
                _respecConfirmBodyText.text =
                    $"Hoàn trả <color=#FFD144><b>100% (+{invested} Crown Shards)</b></color> và đặt lại toàn bộ điểm kỹ năng về <b>0/{MetaSkillCatalog.TotalMaxLevels}</b>?";
            }
            if (_respecConfirmRoot != null)
            {
                _respecConfirmRoot.SetActive(true);
            }
        }

        private void ExecuteConfirmedRespec()
        {
            if (_respecConfirmRoot != null) _respecConfirmRoot.SetActive(false);

            EnsureReferences();
            int refunded = sandboxController != null
                ? sandboxController.RespecMetaSkills()
                : MetaSkillCatalog.RespecAll(GetMetaState());

            if (refunded > 0)
            {
                if (sandboxController != null && sandboxController.AudioManager != null)
                {
                    sandboxController.AudioManager.PlaySkillRespec();
                }
                SetStatus($"Đã tẩy điểm miễn phí — hoàn trả +{refunded} Shards.", UguiThemeFactory.StatSandGold);
            }
            else
            {
                PlayClickSfx();
                SetStatus("Chưa có điểm nào để tẩy.", UguiThemeFactory.TextMuted);
            }

            RefreshContents();
        }

        private void UpdateUpgradePulse()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < _nodeList.Count; i++)
            {
                SkillNodeUi ui = _nodeList[i];
                if (ui.PulseTimer <= 0f) continue;

                ui.PulseTimer = Mathf.Max(0f, ui.PulseTimer - dt);
                float t = ui.PulseTimer / 0.45f;
                if (ui.PulseRing != null)
                {
                    ui.PulseRing.color = new Color(1f, 0.85f, 0.38f, t * 0.90f);
                }
            }
        }

        private void SetStatus(string msg, Color color)
        {
            if (_statusText == null) return;
            _statusText.text = msg ?? string.Empty;
            _statusText.color = color;
        }

        private MetaProgressionState GetMetaState()
        {
            if (sandboxController != null && sandboxController.MetaState != null)
            {
                return sandboxController.MetaState;
            }
            return new MetaProgressionState();
        }

        private void EnsureReferences()
        {
            if (sandboxController == null)
            {
                sandboxController = FindFirstObjectByType<BattleSandboxController>();
            }
        }

        private void PlayClickSfx()
        {
            if (sandboxController != null && sandboxController.AudioManager != null)
            {
                sandboxController.AudioManager.PlayUiClick();
            }
        }

        private static int GetClassPoints(MetaProgressionState meta, UnitRole role, out int maxPoints)
        {
            int pts = 0;
            maxPoints = 0;
            IReadOnlyList<MetaSkillDefinition> all = MetaSkillCatalog.AllSkills;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].TargetRole == role)
                {
                    pts += meta.GetLevel(all[i].Id);
                    maxPoints += all[i].MaxLevel;
                }
            }
            return pts;
        }

        private static string GetHeroDisplayName(UnitRole role)
        {
            switch (role)
            {
                case UnitRole.Guardian: return "Arthur (Hộ Vệ)";
                case UnitRole.Vanguard: return "Roy (Đấu Sĩ)";
                case UnitRole.Mage:     return "Kalvin (Pháp Sư)";
                case UnitRole.Ranger:   return "Celine (Xạ Thủ)";
                case UnitRole.Medic:    return "Rumy (Hỗ Trợ)";
                default:                return role.ToString();
            }
        }

        private static Image[] CreatePipRow(
            RectTransform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            float pipW,
            float pipH,
            float spacing)
        {
            int count = MetaSkillCatalog.MaxLevelPerNode;
            float totalW = (count * pipW) + ((count - 1) * spacing);
            RectTransform row = UguiThemeFactory.CreateRect("PipRow", parent);
            row.anchorMin = anchorMin;
            row.anchorMax = anchorMax;
            row.pivot = pivot;
            row.sizeDelta = new Vector2(totalW, pipH);
            row.anchoredPosition = anchoredPos;

            Image[] pips = new Image[count];
            for (int i = 0; i < count; i++)
            {
                Image pip = UguiThemeFactory.CreatePanel($"Pip_{i}", row, PipEmptyColor, false);
                pip.raycastTarget = false;
                RectTransform pRt = pip.rectTransform;
                pRt.anchorMin = new Vector2(0f, 0.5f);
                pRt.anchorMax = new Vector2(0f, 0.5f);
                pRt.pivot = new Vector2(0f, 0.5f);
                pRt.sizeDelta = new Vector2(pipW, pipH);
                pRt.anchoredPosition = new Vector2(i * (pipW + spacing), 0f);
                pips[i] = pip;
            }
            return pips;
        }

        private static void SetButtonColor(Button button, Color normalColor)
        {
            if (button == null) return;
            ColorBlock colors = button.colors;
            colors.normalColor = normalColor;
            colors.highlightedColor = Color.Lerp(normalColor, Color.white, 0.16f);
            colors.pressedColor = Color.Lerp(normalColor, Color.black, 0.22f);
            colors.selectedColor = normalColor;
            colors.disabledColor = new Color(
                normalColor.r * 0.72f,
                normalColor.g * 0.72f,
                normalColor.b * 0.72f,
                Mathf.Max(0.72f, normalColor.a));
            button.colors = colors;
        }

        private static void SetTopAnchored(RectTransform rt, float topOffset, float height, float padX)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(padX, -(topOffset + height));
            rt.offsetMax = new Vector2(-padX, -topOffset);
        }

        private static void StretchFull(RectTransform rt, float padX, float padY)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        private static void AddEventTrigger(
            GameObject target,
            EventTriggerType eventType,
            UnityEngine.Events.UnityAction<BaseEventData> callback)
        {
            if (target == null || callback == null) return;
            EventTrigger trigger = target.GetComponent<EventTrigger>();
            if (trigger == null)
            {
                trigger = target.AddComponent<EventTrigger>();
            }
            if (trigger.triggers == null)
            {
                trigger.triggers = new List<EventTrigger.Entry>();
            }
            var entry = new EventTrigger.Entry { eventID = eventType };
            entry.callback.AddListener(callback);
            trigger.triggers.Add(entry);
        }
    }
}
