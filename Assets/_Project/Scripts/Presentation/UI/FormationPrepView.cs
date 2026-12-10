using System.Collections.Generic;
using CrownlessWarband.Core.AI;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Presentation.BattleView;
using TMPro;
using UnityEngine;

namespace CrownlessWarband.Presentation.UI
{
    /// <summary>
    /// Giao diện Sắp Xếp Đội Hình 3x3 (v2.1):
    /// Hiển thị sàn chiến đấu bên trái chỉ gồm 5 tướng phe Player (KHÔNG CÓ KẺ THÙ),
    /// hỗ trợ Kéo-Thả trực tiếp (Drag-and-Drop) và Click-to-Swap, chỉnh AI Policy, Skill Mode &amp; Lưu chiến thuật.
    /// </summary>
    public class FormationPrepView : MonoBehaviour
    {
        private sealed class PrepHeroTabUi
        {
            public UnityEngine.UI.Button Button;
            public UnityEngine.UI.Image PortraitIcon;
            public TextMeshProUGUI Label;
            public string BoundUnitId;
        }

        private sealed class PrepSkillModeSlotUi
        {
            public GameObject Root;
            public UnityEngine.UI.Image IconImage;
            public TextMeshProUGUI SkillNameText;
            public TextMeshProUGUI SkillDescText;
            public UnityEngine.UI.Button ModeButton;
            public TextMeshProUGUI ModeLabel;
            public SkillInstance BoundSkill;
        }

        [SerializeField] private BattleSandboxController sandboxController;
        [SerializeField] private BattlefieldGridView gridView;
        [SerializeField] private BattleModalsView modalsView;

        private Canvas _canvas;
        private TextMeshProUGUI _tacticalWarningText;
        private readonly PrepHeroTabUi[] _heroTabs = new PrepHeroTabUi[5];
        private UnityEngine.UI.Image _selectedPortrait;
        private TextMeshProUGUI _selectedHeroHeaderText;
        private TextMeshProUGUI _selectedHeroPolicyText;
        private readonly PrepSkillModeSlotUi[] _skillSlots = new PrepSkillModeSlotUi[3];
        private TextMeshProUGUI _statusFeedbackText;

        private UnityEngine.UI.Button _openPolicyButton;
        private UnityEngine.UI.Button _resetDefaultButton;
        private UnityEngine.UI.Button _saveFormationButton;
        private UnityEngine.UI.Button _returnHubButton;

        private string _selectedUnitId;
        private string _lastTabClickUnitId;
        private float _lastTabClickTime = -10f;
        private int _lastSeenRevision = -1;
        private bool _wasActive;
        private bool _gridSubscribed;

        private static readonly Color TabSelectedColor = new Color(0.54f, 0.38f, 0.20f, 1f);
        private static readonly Color TabNormalColor = new Color(0.22f, 0.184f, 0.161f, 0.96f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInstanceOnSceneLoad()
        {
            if (FindFirstObjectByType<FormationPrepView>() == null &&
                FindFirstObjectByType<BattleSandboxController>() != null)
            {
                GameObject go = new GameObject("FormationPrepUI");
                go.AddComponent<FormationPrepView>();
            }
        }

        private void Awake()
        {
            EnsureReferences();
            BuildCanvas();
            _canvas.gameObject.SetActive(false);
        }

        private void Update()
        {
            EnsureReferences();
            bool shouldShow = sandboxController != null &&
                              sandboxController.ScreenMode == SandboxScreenMode.FormationPrep &&
                              !sandboxController.IsDebugMode;

            if (_canvas != null && _canvas.gameObject.activeSelf != shouldShow)
            {
                _canvas.gameObject.SetActive(shouldShow);
            }

            if (!shouldShow)
            {
                _wasActive = false;
                return;
            }

            int rev = sandboxController.ProfileRevision;
            if (!_wasActive || _lastSeenRevision != rev)
            {
                _wasActive = true;
                _lastSeenRevision = rev;
                RefreshContents();
            }
        }

        private void OnDestroy()
        {
            if (gridView != null)
            {
                gridView.OnUnitSelected -= HandleGridUnitSelected;
                gridView.OnFormationChanged -= HandleGridFormationChanged;
            }
            for (int i = 0; i < _heroTabs.Length; i++)
            {
                UnbindButton(_heroTabs[i]?.Button);
            }
            for (int i = 0; i < _skillSlots.Length; i++)
            {
                UnbindButton(_skillSlots[i]?.ModeButton);
            }
            UnbindButton(_openPolicyButton);
            UnbindButton(_resetDefaultButton);
            UnbindButton(_saveFormationButton);
            UnbindButton(_returnHubButton);

            if (_canvas != null)
            {
                Destroy(_canvas.gameObject);
                _canvas = null;
            }
        }

        private void HandleGridUnitSelected(string unitId)
        {
            if (sandboxController != null && sandboxController.ScreenMode == SandboxScreenMode.FormationPrep)
            {
                if (string.IsNullOrEmpty(unitId)) return;
                _selectedUnitId = unitId;
                RefreshContents();
            }
        }

        private void HandleGridFormationChanged()
        {
            if (sandboxController != null && sandboxController.ScreenMode == SandboxScreenMode.FormationPrep)
            {
                RefreshContents();
            }
        }

        public void RefreshContents()
        {
            EnsureReferences();
            if (sandboxController == null || sandboxController.FormationPrepState == null) return;

            List<UnitState> units = sandboxController.FormationPrepState.Units;
            bool hasFrontliner = false;
            bool medicOnFront = false;

            for (int i = 0; i < units.Count; i++)
            {
                UnitState u = units[i];
                if (u == null || u.Team != TeamSide.Player) continue;
                if (u.Position.Row == RowType.Front)
                {
                    hasFrontliner = true;
                    if (u.Role == UnitRole.Medic) medicOnFront = true;
                }
            }

            if (_tacticalWarningText != null)
            {
                if (!hasFrontliner)
                {
                    _tacticalWarningText.text = "Cảnh báo: Hàng Trước đang trống — Hàng Sau dễ bị áp sát!";
                    _tacticalWarningText.color = UguiThemeFactory.EnergyGold;
                }
                else if (medicOnFront)
                {
                    _tacticalWarningText.text = "Chú ý: Rumy đang đứng hàng Trước — Nên kéo về Giữa hoặc Sau.";
                    _tacticalWarningText.color = UguiThemeFactory.EnergyGold;
                }
                else
                {
                    _tacticalWarningText.text = "Kéo & thả tướng sang ô trống hoặc đồng đội để sắp xếp đội hình.";
                    _tacticalWarningText.color = UguiThemeFactory.HpGreen;
                }
            }

            UnitState selected = ResolveSelectedUnit(units);
            for (int i = 0; i < _heroTabs.Length; i++)
            {
                PrepHeroTabUi tab = _heroTabs[i];
                bool active = i < units.Count && units[i] != null;
                tab.Button.gameObject.SetActive(active);
                if (!active)
                {
                    tab.BoundUnitId = null;
                    continue;
                }

                UnitState u = units[i];
                tab.BoundUnitId = u.InstanceId;
                tab.Label.text = $"{u.Name}\n{GetRowShortLabel(u.Position.Row)} {u.Position.Column + 1}";
                bool isSel = selected != null && selected.InstanceId == u.InstanceId;
                SetButtonColor(tab.Button, isSel ? TabSelectedColor : TabNormalColor);

                if (UnitSpriteAnimationSet.TryGetPortrait(u, out Sprite portrait))
                {
                    tab.PortraitIcon.sprite = portrait;
                    tab.PortraitIcon.gameObject.SetActive(true);
                }
                else
                {
                    tab.PortraitIcon.gameObject.SetActive(false);
                }
            }

            if (selected != null)
            {
                if (UnitSpriteAnimationSet.TryGetPortrait(selected, out Sprite selPort))
                {
                    _selectedPortrait.sprite = selPort;
                    _selectedPortrait.gameObject.SetActive(true);
                }
                else
                {
                    _selectedPortrait.gameObject.SetActive(false);
                }

                _selectedHeroHeaderText.text =
                    $"<b>{selected.Name}</b>  <color=#55EEFF>({BattleUiDescriptions.GetRoleLabelVi(selected.Role)})</color>   •   Vị trí: <color=#FFD144>{FormatVietnamesePosition(selected.Position)}</color>\n" +
                    $"HP: {selected.MaxHP}  •  ATK: {selected.Attack}  •  DEF: {selected.Defense}  •  SPD: {selected.Speed}";

                UnitAIPolicy pol = selected.AIPolicy ?? new UnitAIPolicy();
                _selectedHeroPolicyText.text =
                    $"Hành vi: <color=#FFD144>{BattleUiDescriptions.GetBehaviorPresetVi(pol.BehaviorPreset)}</color>  |  Mục tiêu: <color=#55EEFF>{BattleUiDescriptions.GetTargetPriorityVi(pol.PrimaryTargetRule)}</color>\n" +
                    $"Điều kiện chiêu: <color=#A6E640>{BattleUiDescriptions.GetSkillConditionVi(pol.SpecialSkillCondition)}</color>";

                int nonBasicIdx = 0;
                if (selected.Skills != null)
                {
                    for (int s = 0; s < selected.Skills.Count && nonBasicIdx < _skillSlots.Length; s++)
                    {
                        SkillInstance sk = selected.Skills[s];
                        if (sk == null || sk.Slot == SkillSlotType.BasicAttack) continue;

                        PrepSkillModeSlotUi slotUi = _skillSlots[nonBasicIdx++];
                        slotUi.Root.SetActive(true);
                        slotUi.BoundSkill = sk;
                        if (slotUi.IconImage != null)
                        {
                            Sprite skSprite = UiIconCatalog.GetCombatSkillIcon(sk);
                            slotUi.IconImage.sprite = skSprite;
                            slotUi.IconImage.gameObject.SetActive(skSprite != null);
                        }
                        string catBadge = BattleUiDescriptions.GetSkillCategoryRichBadgeVi(sk);
                        slotUi.SkillNameText.text = $"<b>{sk.Name}</b> {catBadge} <color=#FFD144>(EN:{sk.EnergyCost} • CD:{sk.CooldownTurns})</color>";
                        if (slotUi.SkillDescText != null)
                        {
                            slotUi.SkillDescText.text = BattleUiDescriptions.GetSkillDescriptionBodyVi(sk);
                        }
                        slotUi.ModeLabel.text = sk.ControlMode == SkillControlMode.Manual
                            ? "MAN"
                            : (sk.ControlMode == SkillControlMode.SemiAuto ? "SEMI" : "AUTO");
                        SetButtonColor(
                            slotUi.ModeButton,
                            sk.ControlMode == SkillControlMode.Manual
                                ? new Color(0.68f, 0.44f, 0.08f, 1f)
                                : (sk.ControlMode == SkillControlMode.SemiAuto ? new Color(0.20f, 0.38f, 0.58f, 1f) : TabNormalColor));
                    }
                }
                for (int k = nonBasicIdx; k < _skillSlots.Length; k++)
                {
                    _skillSlots[k].Root.SetActive(false);
                    _skillSlots[k].BoundSkill = null;
                }
            }

            if (_statusFeedbackText != null)
            {
                _statusFeedbackText.text = sandboxController.LastStatusMessage ?? string.Empty;
            }
        }

        private UnitState ResolveSelectedUnit(List<UnitState> units)
        {
            if (units == null || units.Count == 0) return null;
            if (!string.IsNullOrEmpty(_selectedUnitId))
            {
                for (int i = 0; i < units.Count; i++)
                {
                    if (units[i] != null && units[i].InstanceId == _selectedUnitId) return units[i];
                }
            }
            _selectedUnitId = units[0].InstanceId;
            return units[0];
        }

        private void EnsureReferences()
        {
            if (sandboxController == null) sandboxController = FindFirstObjectByType<BattleSandboxController>();
            if (gridView == null) gridView = FindFirstObjectByType<BattlefieldGridView>();
            if (modalsView == null) modalsView = FindFirstObjectByType<BattleModalsView>();
            if (gridView != null && !_gridSubscribed)
            {
                gridView.OnUnitSelected += HandleGridUnitSelected;
                gridView.OnFormationChanged += HandleGridFormationChanged;
                _gridSubscribed = true;
            }
        }

        private void BuildCanvas()
        {
            _canvas = UguiThemeFactory.CreateOverlayCanvas("FormationPrepCanvas", 12);
            RectTransform root = _canvas.GetComponent<RectTransform>();

            // Slim Top Bar ONLY (leaves entire left 3x3 world-space grid completely open for Drag-and-Drop!)
            UnityEngine.UI.Image topBar = UguiThemeFactory.CreateThemedPanel("PrepTopBar", root, UguiThemeFactory.GetHeaderBarSprite(), Color.white);
            topBar.raycastTarget = true;
            RectTransform tbRt = topBar.rectTransform;
            tbRt.anchorMin = new Vector2(0f, 1f);
            tbRt.anchorMax = new Vector2(1f, 1f);
            tbRt.pivot = new Vector2(0.5f, 1f);
            tbRt.offsetMin = new Vector2(14f, -94f);
            tbRt.offsetMax = new Vector2(-14f, -6f);

            TextMeshProUGUI titleTxt = UguiThemeFactory.CreateTmpText(
                "PrepTitle",
                tbRt,
                "CHUẨN BỊ & SẮP XẾP ĐỘI HÌNH 3×3",
                22f,
                UguiThemeFactory.AccentGold,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            RectTransform tRt = titleTxt.rectTransform;
            tRt.anchorMin = new Vector2(0f, 0.5f);
            tRt.anchorMax = new Vector2(0.52f, 1f);
            tRt.offsetMin = new Vector2(54f, 0f);
            tRt.offsetMax = new Vector2(-8f, -6f);

            _tacticalWarningText = UguiThemeFactory.CreateTmpText(
                "TacticalWarning",
                tbRt,
                string.Empty,
                14f,
                UguiThemeFactory.HpGreen,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            _tacticalWarningText.enableAutoSizing = true;
            _tacticalWarningText.fontSizeMin = 14f;
            _tacticalWarningText.fontSizeMax = 18.5f;
            RectTransform wRt = _tacticalWarningText.rectTransform;
            wRt.anchorMin = new Vector2(0f, 0f);
            wRt.anchorMax = new Vector2(0.96f, 0.5f);
            wRt.offsetMin = new Vector2(54f, 8f);
            wRt.offsetMax = new Vector2(-54f, 0f);

            // Right Side Panel (x: 1124..1892, leaving 0..1124 completely open over Player 3x3 Grid!)
            UnityEngine.UI.Image sidePanel = UguiThemeFactory.CreateThemedPanel("PrepSidePanel", root, UguiThemeFactory.GetModalFrameSprite(), Color.white);
            sidePanel.raycastTarget = true;
            RectTransform spRt = sidePanel.rectTransform;
            spRt.anchorMin = new Vector2(1f, 0f);
            spRt.anchorMax = new Vector2(1f, 1f);
            spRt.pivot = new Vector2(1f, 0.5f);
            spRt.sizeDelta = new Vector2(760f, 0f);
            spRt.offsetMin = new Vector2(-784f, 22f);
            spRt.offsetMax = new Vector2(-24f, -104f);

            const float padX = 38f;

            TextMeshProUGUI guideTxt = UguiThemeFactory.CreateTmpText(
                "DragDropGuide",
                spRt,
                "HƯỚNG DẪN: Kéo & thả tướng để xếp đội hình  •  Nhấp đúp tướng xem chi tiết",
                14f,
                UguiThemeFactory.AccentGold,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            SetTopAnchored(guideTxt.rectTransform, 28f, 26f, padX);

            // 5 Hero Selector Tabs Row
            RectTransform tabsRow = UguiThemeFactory.CreateRect("HeroTabsRow", spRt);
            SetTopAnchored(tabsRow, 60f, 84f, padX);
            UnityEngine.UI.HorizontalLayoutGroup hLayout = tabsRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hLayout.spacing = 8f;
            hLayout.childControlWidth = true;
            hLayout.childControlHeight = true;
            hLayout.childForceExpandWidth = true;
            hLayout.childForceExpandHeight = true;

            for (int i = 0; i < _heroTabs.Length; i++)
            {
                int capturedIdx = i;
                PrepHeroTabUi ui = new PrepHeroTabUi();
                UnityEngine.UI.Button btn = UguiThemeFactory.CreateTmpButton($"PrepTab_{i}", tabsRow, string.Empty, TabNormalColor, 13f);
                ui.Button = btn;

                UnityEngine.UI.Image port = UguiThemeFactory.CreatePanel("Port", btn.transform, Color.white, false);
                port.preserveAspect = true;
                port.raycastTarget = false;
                RectTransform pRt = port.rectTransform;
                pRt.anchorMin = new Vector2(0.5f, 1f);
                pRt.anchorMax = new Vector2(0.5f, 1f);
                pRt.pivot = new Vector2(0.5f, 1f);
                pRt.sizeDelta = new Vector2(38f, 38f);
                pRt.anchoredPosition = new Vector2(0f, -6f);
                ui.PortraitIcon = port;

                ui.Label = btn.GetComponentInChildren<TextMeshProUGUI>();
                ui.Label.alignment = TextAlignmentOptions.Bottom;
                ui.Label.enableAutoSizing = true;
                ui.Label.fontSizeMin = 13f;
                ui.Label.fontSizeMax = 16.5f;
                RectTransform lRt = ui.Label.rectTransform;
                lRt.offsetMin = new Vector2(4f, 4f);
                lRt.offsetMax = new Vector2(-4f, -44f);

                btn.onClick.AddListener(() => OnClickHeroTab(capturedIdx));
                _heroTabs[i] = ui;
            }

            // Selected Hero Card
            UnityEngine.UI.Image heroBox = UguiThemeFactory.CreatePanel("SelectedHeroBox", spRt, UguiThemeFactory.PanelBgSoft, true);
            SetTopAnchored(heroBox.rectTransform, 158f, 168f, padX);
            UguiThemeFactory.CreateOutlineFrame("Outline", heroBox.rectTransform, UguiThemeFactory.BorderBronze);

            UnityEngine.UI.Image portBox = UguiThemeFactory.CreatePanel("SelectedPortFrame", heroBox.rectTransform, UguiThemeFactory.PortraitFrameDark, true);
            RectTransform pbRt = portBox.rectTransform;
            pbRt.anchorMin = new Vector2(0f, 1f);
            pbRt.anchorMax = new Vector2(0f, 1f);
            pbRt.pivot = new Vector2(0f, 1f);
            pbRt.sizeDelta = new Vector2(80f, 80f);
            pbRt.anchoredPosition = new Vector2(14f, -14f);
            _selectedPortrait = UguiThemeFactory.CreatePanel("Port", pbRt, Color.white, false);
            _selectedPortrait.preserveAspect = true;
            _selectedPortrait.raycastTarget = false;
            StretchFull(_selectedPortrait.rectTransform, 4f, 4f);

            _selectedHeroHeaderText = UguiThemeFactory.CreateTmpText("HeroStats", heroBox.rectTransform, string.Empty, 15.5f, UguiThemeFactory.TextPrimary, TextAnchor.UpperLeft, FontStyle.Normal);
            _selectedHeroHeaderText.richText = true;
            RectTransform shRt = _selectedHeroHeaderText.rectTransform;
            shRt.anchorMin = new Vector2(0f, 1f);
            shRt.anchorMax = new Vector2(1f, 1f);
            shRt.pivot = new Vector2(0.5f, 1f);
            shRt.offsetMin = new Vector2(106f, -94f);
            shRt.offsetMax = new Vector2(-14f, -14f);

            _selectedHeroPolicyText = UguiThemeFactory.CreateTmpText("HeroPolicySummary", heroBox.rectTransform, string.Empty, 14f, UguiThemeFactory.TextMuted, TextAnchor.MiddleLeft, FontStyle.Normal);
            _selectedHeroPolicyText.richText = true;
            RectTransform spPolRt = _selectedHeroPolicyText.rectTransform;
            spPolRt.anchorMin = new Vector2(0f, 0f);
            spPolRt.anchorMax = new Vector2(1f, 0f);
            spPolRt.pivot = new Vector2(0.5f, 0f);
            spPolRt.offsetMin = new Vector2(16f, 12f);
            spPolRt.offsetMax = new Vector2(-16f, 64f);

            // Skill Mode Controls Section (rich Imagen Icon + Title + Vietnamese Desc + Mode Toggle)
            TextMeshProUGUI skHeader = UguiThemeFactory.CreateTmpText("SkillModeTitle", spRt, "KỸ NĂNG & CHẾ ĐỘ KÍCH HOẠT", 16f, UguiThemeFactory.EnergyGold, TextAnchor.MiddleLeft, FontStyle.Bold);
            SetTopAnchored(skHeader.rectTransform, 338f, 24f, padX);

            RectTransform skStack = UguiThemeFactory.CreateRect("SkillModeStack", spRt);
            SetTopAnchored(skStack, 366f, 206f, padX);
            UnityEngine.UI.VerticalLayoutGroup vSk = skStack.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vSk.spacing = 10f;
            vSk.childControlWidth = true;
            vSk.childControlHeight = false;
            vSk.childForceExpandWidth = true;
            vSk.childForceExpandHeight = false;

            for (int i = 0; i < _skillSlots.Length; i++)
            {
                int capturedSlot = i;
                PrepSkillModeSlotUi sUi = new PrepSkillModeSlotUi();
                UnityEngine.UI.Image rowBg = UguiThemeFactory.CreatePanel($"SkillRow_{i}", skStack, new Color(0.08f, 0.11f, 0.17f, 0.94f), true);
                rowBg.rectTransform.sizeDelta = new Vector2(0f, 94f);
                UguiThemeFactory.CreateOutlineFrame("Outline", rowBg.rectTransform, new Color(0.32f, 0.46f, 0.64f, 0.50f));
                sUi.Root = rowBg.gameObject;

                UnityEngine.UI.Image iconFrame = UguiThemeFactory.CreatePanel("SkillIconBox", rowBg.rectTransform, new Color(0.05f, 0.07f, 0.12f, 1f), true);
                RectTransform icfRt = iconFrame.rectTransform;
                icfRt.anchorMin = new Vector2(0f, 0.5f);
                icfRt.anchorMax = new Vector2(0f, 0.5f);
                icfRt.pivot = new Vector2(0f, 0.5f);
                icfRt.sizeDelta = new Vector2(68f, 68f);
                icfRt.anchoredPosition = new Vector2(12f, 0f);
                UguiThemeFactory.CreateOutlineFrame("Outline", icfRt, new Color(0.96f, 0.72f, 0.24f, 0.60f));

                sUi.IconImage = UguiThemeFactory.CreatePanel("Icon", icfRt, Color.white, false);
                sUi.IconImage.preserveAspect = true;
                sUi.IconImage.raycastTarget = false;
                StretchFull(sUi.IconImage.rectTransform, 4f, 4f);

                sUi.SkillNameText = UguiThemeFactory.CreateTmpText("Name", rowBg.rectTransform, string.Empty, 18f, UguiThemeFactory.TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);
                sUi.SkillNameText.richText = true;
                sUi.SkillNameText.enableAutoSizing = true;
                sUi.SkillNameText.fontSizeMin = 15.5f;
                sUi.SkillNameText.fontSizeMax = 18.5f;
                RectTransform snRt = sUi.SkillNameText.rectTransform;
                snRt.anchorMin = new Vector2(0f, 1f);
                snRt.anchorMax = new Vector2(1f, 1f);
                snRt.pivot = new Vector2(0.5f, 1f);
                snRt.offsetMin = new Vector2(92f, -34f);
                snRt.offsetMax = new Vector2(-114f, -6f);

                sUi.SkillDescText = UguiThemeFactory.CreateTmpText("Desc", rowBg.rectTransform, string.Empty, 16f, new Color(0.88f, 0.93f, 0.99f, 1f), TextAnchor.UpperLeft, FontStyle.Normal);
                sUi.SkillDescText.richText = true;
                sUi.SkillDescText.enableAutoSizing = true;
                sUi.SkillDescText.fontSizeMin = 14f;
                sUi.SkillDescText.fontSizeMax = 16.5f;
                RectTransform sdRt = sUi.SkillDescText.rectTransform;
                sdRt.anchorMin = new Vector2(0f, 0f);
                sdRt.anchorMax = new Vector2(1f, 1f);
                sdRt.offsetMin = new Vector2(92f, 6f);
                sdRt.offsetMax = new Vector2(-114f, -34f);

                sUi.ModeButton = UguiThemeFactory.CreateThemedButton("ModeBtn", rowBg.rectTransform, "AUTO", UguiThemeFactory.GetNeutralButtonSprite(), TabNormalColor, 14f);
                sUi.ModeLabel = sUi.ModeButton.GetComponentInChildren<TextMeshProUGUI>();
                RectTransform mbRt = sUi.ModeButton.GetComponent<RectTransform>();
                mbRt.anchorMin = new Vector2(1f, 0.5f);
                mbRt.anchorMax = new Vector2(1f, 0.5f);
                mbRt.pivot = new Vector2(1f, 0.5f);
                mbRt.sizeDelta = new Vector2(94f, 40f);
                mbRt.anchoredPosition = new Vector2(-10f, 0f);
                sUi.ModeButton.onClick.AddListener(() => OnClickToggleSkillMode(capturedSlot));

                _skillSlots[i] = sUi;
            }

            // Compact Explanation Box for AUTO / SEMI / MAN + 3-Row Tactical Rule
            UnityEngine.UI.Image guideBox = UguiThemeFactory.CreatePanel("SkillModeGuideBox", spRt, new Color(0.06f, 0.09f, 0.14f, 0.90f), true);
            SetTopAnchored(guideBox.rectTransform, 578f, 114f, padX);
            UguiThemeFactory.CreateOutlineFrame("Outline", guideBox.rectTransform, new Color(0.32f, 0.48f, 0.70f, 0.40f));

            TextMeshProUGUI modeGuideText = UguiThemeFactory.CreateTmpText(
                "ModeGuideText",
                guideBox.rectTransform,
                "<color=#62E0FF><b>AUTO:</b></color> Tự dùng chiêu • <color=#FFD144><b>SEMI:</b></color> Canh thời cơ • <color=#FF9944><b>MAN:</b></color> Giữ Năng Lượng (EN), chỉ dùng khi bấm tay.\n" +
                "<color=#A6E640><b>Luật 3 hàng:</b></color> Hàng <b>TRƯỚC</b> chắn cận chiến cho <b>GIỮA/SAU</b>; cột nào trống hàng trước sẽ <b>lộ tuyến</b> (dễ bị áp sát).",
                15f,
                new Color(0.86f, 0.90f, 0.96f, 1f),
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            modeGuideText.richText = true;
            modeGuideText.enableAutoSizing = true;
            modeGuideText.fontSizeMin = 13f;
            modeGuideText.fontSizeMax = 15.5f;
            StretchFull(modeGuideText.rectTransform, 14f, 6f);

            // AI Policy & Reset Row
            RectTransform toolsRow = UguiThemeFactory.CreateRect("PolicyResetRow", spRt);
            toolsRow.anchorMin = new Vector2(0f, 0f);
            toolsRow.anchorMax = new Vector2(1f, 0f);
            toolsRow.pivot = new Vector2(0.5f, 0f);
            toolsRow.offsetMin = new Vector2(padX, 188f);
            toolsRow.offsetMax = new Vector2(-padX, 264f);

            UnityEngine.UI.HorizontalLayoutGroup trLayout = toolsRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            trLayout.spacing = 14f;
            trLayout.childControlWidth = true;
            trLayout.childControlHeight = true;
            trLayout.childForceExpandWidth = true;
            trLayout.childForceExpandHeight = true;

            _openPolicyButton = UguiThemeFactory.CreateThemedButton("OpenAiPolicyBtn", toolsRow, "CHIẾN THUẬT", UguiThemeFactory.GetGoldButtonSprite(), Color.white, 17f);
            PadRivetedLabel(_openPolicyButton);
            _openPolicyButton.onClick.AddListener(OnClickOpenAiPolicy);

            _resetDefaultButton = UguiThemeFactory.CreateThemedButton("ResetDefaultBtn", toolsRow, "MẶC ĐỊNH", UguiThemeFactory.GetRivetedDangerButtonSprite(), Color.white, 17f);
            PadRivetedLabel(_resetDefaultButton);
            _resetDefaultButton.onClick.AddListener(OnClickResetDefault);

            // Save & Return Row
            RectTransform saveRow = UguiThemeFactory.CreateRect("SaveReturnRow", spRt);
            saveRow.anchorMin = new Vector2(0f, 0f);
            saveRow.anchorMax = new Vector2(1f, 0f);
            saveRow.pivot = new Vector2(0.5f, 0f);
            saveRow.offsetMin = new Vector2(padX, 98f);
            saveRow.offsetMax = new Vector2(-padX, 174f);

            UnityEngine.UI.HorizontalLayoutGroup srLayout = saveRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            srLayout.spacing = 14f;
            srLayout.childControlWidth = true;
            srLayout.childControlHeight = true;
            srLayout.childForceExpandWidth = true;
            srLayout.childForceExpandHeight = true;

            _saveFormationButton = UguiThemeFactory.CreateThemedButton("SaveFormationBtn", saveRow, "LƯU ĐỘI HÌNH", UguiThemeFactory.GetGoldButtonSprite(), Color.white, 17f);
            PadRivetedLabel(_saveFormationButton);
            _saveFormationButton.onClick.AddListener(OnClickSaveFormation);

            _returnHubButton = UguiThemeFactory.CreateThemedButton("ReturnHubBtn", saveRow, "VỀ TRẠI", UguiThemeFactory.GetRivetedWalnutButtonSprite(), Color.white, 17f);
            PadRivetedLabel(_returnHubButton);
            _returnHubButton.onClick.AddListener(OnClickReturnHub);

            _statusFeedbackText = UguiThemeFactory.CreateTmpText("PrepStatusFeedback", spRt, string.Empty, 14f, UguiThemeFactory.AllyCyan, TextAnchor.MiddleCenter, FontStyle.Normal);
            _statusFeedbackText.enableAutoSizing = true;
            _statusFeedbackText.fontSizeMin = 14f;
            _statusFeedbackText.fontSizeMax = 18.5f;
            RectTransform fbRt = _statusFeedbackText.rectTransform;
            fbRt.anchorMin = new Vector2(0f, 0f);
            fbRt.anchorMax = new Vector2(1f, 0f);
            fbRt.pivot = new Vector2(0.5f, 0f);
            fbRt.offsetMin = new Vector2(padX, 34f);
            fbRt.offsetMax = new Vector2(-padX, 78f);
        }

        private static void PadRivetedLabel(UnityEngine.UI.Button btn)
        {
            if (btn == null) return;
            TextMeshProUGUI lbl = btn.GetComponentInChildren<TextMeshProUGUI>();
            if (lbl != null)
            {
                lbl.enableAutoSizing = true;
                lbl.fontSizeMin = 13.5f;
                lbl.fontSizeMax = 17f;
                RectTransform lRt = lbl.rectTransform;
                lRt.offsetMin = new Vector2(36f, 4f);
                lRt.offsetMax = new Vector2(-36f, -4f);
            }
        }

        private void OnClickHeroTab(int idx)
        {
            PlayClickSfx();
            if (idx < 0 || idx >= _heroTabs.Length) return;
            string unitId = _heroTabs[idx].BoundUnitId;
            if (string.IsNullOrEmpty(unitId)) return;

            float now = Time.unscaledTime;
            bool isDoubleClick = _lastTabClickUnitId == unitId && (now - _lastTabClickTime) <= 0.38f;
            _lastTabClickUnitId = unitId;
            _lastTabClickTime = now;

            _selectedUnitId = unitId;
            gridView?.SelectUnitFromHud(unitId);
            RefreshContents();

            if (isDoubleClick)
            {
                _lastTabClickTime = -10f;
                sandboxController?.OpenHeroDetailModal(unitId, false);
            }
        }

        private void OnClickToggleSkillMode(int slotIdx)
        {
            PlayClickSfx();
            if (slotIdx < 0 || slotIdx >= _skillSlots.Length) return;
            SkillInstance sk = _skillSlots[slotIdx].BoundSkill;
            if (sk == null || sk.Slot == SkillSlotType.BasicAttack) return;

            sk.ControlMode = (SkillControlMode)(((int)sk.ControlMode + 1) % 3);
            sandboxController?.BumpProfileRevision();
            RefreshContents();
        }

        private void OnClickOpenAiPolicy()
        {
            PlayClickSfx();
            EnsureReferences();
            modalsView?.OpenPolicyModal(_selectedUnitId);
        }

        private void OnClickResetDefault()
        {
            PlayClickSfx();
            sandboxController?.ResetFormationPrepToDefault();
            RefreshContents();
        }

        private void OnClickSaveFormation()
        {
            PlayClickSfx();
            sandboxController?.SaveFormationPrep();
            RefreshContents();
        }

        private void OnClickReturnHub()
        {
            PlayClickSfx();
            sandboxController?.ReturnToWarbandHub();
        }

        private void PlayClickSfx()
        {
            if (sandboxController != null && sandboxController.AudioManager != null)
            {
                sandboxController.AudioManager.PlayUiClick();
            }
        }

        private static string GetRowShortLabel(RowType row)
        {
            switch (row)
            {
                case RowType.Front: return "Trước";
                case RowType.Mid: return "Giữa";
                default: return "Sau";
            }
        }

        private static string FormatVietnamesePosition(FormationPosition pos)
        {
            string rowName = pos.Row == RowType.Front
                ? "Trước"
                : (pos.Row == RowType.Mid ? "Giữa" : "Sau");
            return $"{rowName} • Ô {pos.Column + 1}";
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

        private static void UnbindButton(UnityEngine.UI.Button b)
        {
            if (b != null) b.onClick.RemoveAllListeners();
        }

        private static void StretchFull(RectTransform rt, float hPad, float vPad)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(hPad, vPad);
            rt.offsetMax = new Vector2(-hPad, -vPad);
        }

        private static void SetTopAnchored(RectTransform rt, float topOffset, float height, float hPad)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(hPad, -(topOffset + height));
            rt.offsetMax = new Vector2(-hPad, -topOffset);
        }
    }
}
