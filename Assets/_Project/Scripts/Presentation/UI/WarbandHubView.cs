using System.Collections.Generic;
using CrownlessWarband.Core.AI;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Core.Meta;
using CrownlessWarband.Core.Roguelite;
using CrownlessWarband.Presentation.BattleView;
using TMPro;
using UnityEngine;

namespace CrownlessWarband.Presentation.UI
{
    /// <summary>
    /// Màn hình Trại Chiến Đoàn (Warband Hub - v2.1) sau khi chọn File Save hoặc bấm Chơi Mới:
    /// Chứa Cây Kỹ Năng, Sắp Xếp Đội Hình 3x3, Bắt Đầu Màn Mới, Tiếp Tục Màn Chơi, Lưu Tiến Trình và Về Main Menu.
    /// </summary>
    public class WarbandHubView : MonoBehaviour
    {
        private sealed class HubHeroCardUi
        {
            public GameObject Root;
            public string BoundUnitId;
            public UnityEngine.UI.Button CardButton;
            public UnityEngine.UI.Image Outline;
            public UnityEngine.UI.Image PortraitIcon;
            public TextMeshProUGUI NameAndRoleText;
            public TextMeshProUGUI PositionBadgeText;
            public TextMeshProUGUI StatsText;
            public TextMeshProUGUI PolicyText;
        }

        private sealed class MiniGridCellUi
        {
            public UnityEngine.UI.Image Bg;
            public UnityEngine.UI.Image Outline;
            public UnityEngine.UI.Image PortraitIcon;
            public TextMeshProUGUI LabelText;
        }

        [SerializeField] private BattleSandboxController sandboxController;

        private Canvas _canvas;
        private TextMeshProUGUI _slotHeaderText;
        private TextMeshProUGUI _slotMetaText;
        private TextMeshProUGUI _statusToastText;

        private UnityEngine.UI.Button _startNewStageBtn;
        private TextMeshProUGUI _startNewStageLabel;
        private UnityEngine.UI.Button _continueStageBtn;
        private TextMeshProUGUI _continueStageLabel;
        private UnityEngine.UI.Button _formationPrepBtn;
        private UnityEngine.UI.Button _skillTreeBtn;
        private TextMeshProUGUI _skillTreeLabel;
        private UnityEngine.UI.Button _saveSlotBtn;
        private UnityEngine.UI.Button _backMenuBtn;

        private TextMeshProUGUI _overviewSummaryText;
        private readonly HubHeroCardUi[] _heroCards = new HubHeroCardUi[5];
        private readonly MiniGridCellUi[,] _miniGrid = new MiniGridCellUi[3, 3]; // [row 0..2, col 0..2]

        // Confirmation overlay when starting new stage while an unfinished run exists
        private GameObject _confirmNewStageModal;
        private TextMeshProUGUI _confirmNewStageBodyText;
        private UnityEngine.UI.Button _confirmOverwriteRunBtn;
        private UnityEngine.UI.Button _cancelOverwriteRunBtn;

        private int _lastSeenRevision = -1;
        private bool _wasActive;

        private static readonly Color BtnGoldTint = Color.white;
        private static readonly Color BtnContinueTint = UguiThemeFactory.ButtonSecondaryWalnut;
        private static readonly Color BtnFormationTint = UguiThemeFactory.ButtonSecondaryWalnut;
        private static readonly Color BtnSkillTreeTint = UguiThemeFactory.ButtonSecondaryWalnut;
        private static readonly Color BtnSaveTint = UguiThemeFactory.ButtonSecondaryWalnut;
        private static readonly Color BtnReturnTint = UguiThemeFactory.ButtonMutedWalnut;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInstanceOnSceneLoad()
        {
            if (FindFirstObjectByType<WarbandHubView>() == null &&
                FindFirstObjectByType<BattleSandboxController>() != null)
            {
                GameObject go = new GameObject("WarbandHubUI");
                go.AddComponent<WarbandHubView>();
            }
        }

        private void Awake()
        {
            EnsureReferences();
            BuildHubCanvas();
            _canvas.gameObject.SetActive(false);
        }

        private void Update()
        {
            EnsureReferences();
            bool shouldShow = sandboxController != null &&
                              sandboxController.ScreenMode == SandboxScreenMode.WarbandHub &&
                              !sandboxController.IsDebugMode;

            if (_canvas != null && _canvas.gameObject.activeSelf != shouldShow)
            {
                _canvas.gameObject.SetActive(shouldShow);
                if (!shouldShow && _confirmNewStageModal != null)
                {
                    _confirmNewStageModal.SetActive(false);
                }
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
            UnbindButton(_startNewStageBtn);
            UnbindButton(_continueStageBtn);
            UnbindButton(_formationPrepBtn);
            UnbindButton(_skillTreeBtn);
            UnbindButton(_saveSlotBtn);
            UnbindButton(_backMenuBtn);
            UnbindButton(_confirmOverwriteRunBtn);
            UnbindButton(_cancelOverwriteRunBtn);

            if (_canvas != null)
            {
                Destroy(_canvas.gameObject);
                _canvas = null;
            }
        }

        public void RefreshContents()
        {
            EnsureReferences();
            if (sandboxController == null) return;

            MetaProgressionState meta = sandboxController.MetaState ?? new MetaProgressionState();
            bool hasRun = sandboxController.HasActiveRunInCurrentSlot();
            bool hasSlot = sandboxController.HasAssignedSaveSlot;

            if (_slotHeaderText != null)
            {
                _slotHeaderText.text = hasSlot
                    ? sandboxController.ActiveSlotName.ToUpperInvariant()
                    : "CHIẾN ĐOÀN MỚI (CHƯA LƯU SLOT)";
            }

            if (_slotMetaText != null)
            {
                _slotMetaText.text =
                    $"<color=#DFC07A>{meta.CrownShards} CROWN SHARDS</color>   •   <color=#CEBFA9>KỸ NĂNG: {meta.GetTotalUpgradedLevels()}/{MetaSkillCatalog.TotalMaxLevels}</color>";
            }

            if (_continueStageBtn != null && _continueStageLabel != null && _startNewStageBtn != null)
            {
                const float hubPadX = 44f;
                Sprite goldBtn = UguiThemeFactory.GetGoldButtonSprite();
                Sprite walnutBtn = UguiThemeFactory.GetRivetedWalnutButtonSprite();
                Sprite mutedBtn = UguiThemeFactory.GetRivetedMutedButtonSprite();

                _continueStageBtn.interactable = hasRun;
                if (hasRun && sandboxController.CurrentRun != null)
                {
                    int mapIdx = CampaignGenerator.ResolveMapPresetForRun(sandboxController.CurrentRun, out int floor);
                    _continueStageLabel.text = $"TIẾP TỤC MÀN CHƠI (MAP {mapIdx} • TẦNG {floor})";

                    // Đặt "TIẾP TỤC MÀN CHƠI" làm CTA vàng chính #1 khi đang có Run dở
                    SetTopAnchored(_continueStageBtn.GetComponent<RectTransform>(), 162f, 74f, hubPadX);
                    ApplyButtonStyle(_continueStageBtn, goldBtn, Color.white);

                    SetTopAnchored(_startNewStageBtn.GetComponent<RectTransform>(), 248f, 74f, hubPadX);
                    ApplyButtonStyle(_startNewStageBtn, walnutBtn, Color.white);
                }
                else
                {
                    _continueStageLabel.text = "TIẾP TỤC MÀN CHƠI (Chưa có màn dở)";

                    SetTopAnchored(_startNewStageBtn.GetComponent<RectTransform>(), 162f, 74f, hubPadX);
                    ApplyButtonStyle(_startNewStageBtn, goldBtn, Color.white);

                    SetTopAnchored(_continueStageBtn.GetComponent<RectTransform>(), 248f, 74f, hubPadX);
                    ApplyButtonStyle(_continueStageBtn, mutedBtn, Color.white);
                }
            }

            if (_skillTreeLabel != null)
            {
                _skillTreeLabel.text = "CÂY KỸ NĂNG";
            }

            if (_statusToastText != null)
            {
                _statusToastText.text = sandboxController.LastStatusMessage ?? string.Empty;
            }

            // Overview panel
            if (_overviewSummaryText != null)
            {
                string runLine;
                if (hasRun && sandboxController.CurrentRun != null)
                {
                    RunState r = sandboxController.CurrentRun;
                    int mapIdx = CampaignGenerator.ResolveMapPresetForRun(r, out int floor);
                    int relicCnt = r.CollectedRelics != null ? r.CollectedRelics.Count : 0;
                    runLine = $"<color=#E3AD5B>Đang ở:</color> Map {mapIdx} • Tầng {floor} • Thắng {r.BattlesWon} • {relicCnt}/18 Di vật";
                }
                else
                {
                    runLine = "<color=#E3AD5B>Trạng thái:</color> Sẵn sàng xuất phát từ Tầng 1.";
                }

                _overviewSummaryText.text =
                    $"{runLine}\n<color=#CEBFA9>Hồ sơ: Lượt chơi #{meta.TotalRunsStarted}  •  Tầng cao nhất: {meta.HighestFloorReached + 1}  •  Hạ Boss: {meta.TotalBossKills}</color>";
            }

            // Populate 5 Heroes & Mini 3x3 Formation Grid
            List<UnitState> previewUnits = sandboxController.BuildPreviewWarbandForHub();
            for (int r = 0; r < 3; r++)
            {
                for (int c = 0; c < 3; c++)
                {
                    MiniGridCellUi cell = _miniGrid[r, c];
                    if (cell == null) continue;
                    cell.PortraitIcon.gameObject.SetActive(false);
                    cell.Outline.color = new Color(0.32f, 0.26f, 0.20f, 0.60f);
                    cell.Bg.color = new Color(0.118f, 0.098f, 0.082f, 0.94f);
                    RowType mappedRow = r == 0 ? RowType.Back : (r == 1 ? RowType.Mid : RowType.Front);
                    cell.LabelText.text = $"{GetRowShortLabel(mappedRow)} {c + 1}";
                    cell.LabelText.color = UguiThemeFactory.TextMuted;
                }
            }

            for (int i = 0; i < _heroCards.Length; i++)
            {
                HubHeroCardUi hc = _heroCards[i];
                bool active = i < previewUnits.Count && previewUnits[i] != null;
                hc.Root.SetActive(active);
                if (!active) continue;

                UnitState u = previewUnits[i];
                hc.BoundUnitId = u.InstanceId;
                hc.Outline.color = UguiThemeFactory.CardBorderBronze;

                if (UnitSpriteAnimationSet.TryGetPortrait(u, out Sprite portrait))
                {
                    hc.PortraitIcon.sprite = portrait;
                    hc.PortraitIcon.gameObject.SetActive(true);
                }
                else
                {
                    hc.PortraitIcon.gameObject.SetActive(false);
                }

                hc.NameAndRoleText.text = $"{u.Name}  <color=#B8A992>({BattleUiDescriptions.GetRoleLabelVi(u.Role)})</color>";
                hc.PositionBadgeText.text = FormatVietnamesePosition(u.Position);
                hc.StatsText.text = $"HP {u.MaxHP}  •  ATK {u.Attack}  •  DEF {u.Defense}  •  SPD {u.Speed}";

                UnitAIPolicy pol = u.AIPolicy ?? new UnitAIPolicy();
                hc.PolicyText.text = BattleUiDescriptions.GetCompactPolicySummaryVi(pol);

                // Place into mini 3x3 grid (row mapping: 0=Back, 1=Mid, 2=Front visually from left->right)
                int colIdx = Mathf.Clamp(u.Position.Column, 0, 2);
                int rowIdx = u.Position.Row == RowType.Back ? 0 : (u.Position.Row == RowType.Mid ? 1 : 2);
                MiniGridCellUi cell = _miniGrid[rowIdx, colIdx];
                if (cell != null)
                {
                    cell.Bg.color = UguiThemeFactory.CardBgWalnut;
                    cell.Outline.color = UguiThemeFactory.CardSelectedGold;
                    cell.LabelText.text = u.Name;
                    cell.LabelText.color = UguiThemeFactory.TextPrimary;
                    if (portrait != null)
                    {
                        cell.PortraitIcon.sprite = portrait;
                        cell.PortraitIcon.gameObject.SetActive(true);
                    }
                }
            }
        }

        private void EnsureReferences()
        {
            if (sandboxController == null)
            {
                sandboxController = FindFirstObjectByType<BattleSandboxController>();
            }
        }

        private void BuildHubCanvas()
        {
            _canvas = UguiThemeFactory.CreateOverlayCanvas("WarbandHubCanvas", 22);
            RectTransform root = _canvas.GetComponent<RectTransform>();

            // Reuse atmospheric Ruined City key art backdrop
            UnityEngine.UI.Image backdrop = UguiThemeFactory.CreatePanel("Backdrop", root, new Color(0.05f, 0.07f, 0.11f, 1f), false);
            StretchFull(backdrop.rectTransform, 0f, 0f);
            Texture2D bgTex = Resources.Load<Texture2D>("UI/MainMenu/Menu_KeyArt_Backdrop");
            if (bgTex != null)
            {
                backdrop.sprite = Sprite.Create(bgTex, new Rect(0f, 0f, bgTex.width, bgTex.height), new Vector2(0.5f, 0.5f), 100f);
                backdrop.color = new Color(0.78f, 0.80f, 0.86f, 1f);
            }

            UnityEngine.UI.Image darkScrim = UguiThemeFactory.CreatePanel("DarkScrim", backdrop.rectTransform, new Color(0.03f, 0.05f, 0.09f, 0.58f), false);
            darkScrim.raycastTarget = false;
            StretchFull(darkScrim.rectTransform, 0f, 0f);

            // LEFT CARD: Hub Navigation (580px wide)
            UnityEngine.UI.Image leftCard = UguiThemeFactory.CreateThemedPanel("HubNavCard", backdrop.rectTransform, UguiThemeFactory.GetModalFrameSprite(), Color.white);
            leftCard.raycastTarget = true;
            RectTransform lcRt = leftCard.rectTransform;
            lcRt.anchorMin = new Vector2(0f, 0f);
            lcRt.anchorMax = new Vector2(0f, 1f);
            lcRt.pivot = new Vector2(0f, 0.5f);
            lcRt.offsetMin = new Vector2(40f, 64f);
            lcRt.offsetMax = new Vector2(620f, -24f);

            const float padX = 46f;

            TextMeshProUGUI title = UguiThemeFactory.CreateTmpText("HubTitle", lcRt, "TRẠI CHIẾN ĐOÀN", 32f, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UguiThemeFactory.ApplyTitleGradient(title, new Color(1.00f, 0.94f, 0.65f, 1f), new Color(0.92f, 0.54f, 0.04f, 1f));
            SetTopAnchored(title.rectTransform, 32f, 44f, padX);

            _slotHeaderText = UguiThemeFactory.CreateTmpText("SlotName", lcRt, string.Empty, 17f, UguiThemeFactory.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            _slotHeaderText.enableAutoSizing = true;
            _slotHeaderText.fontSizeMin = 15f;
            _slotHeaderText.fontSizeMax = 22f;
            SetTopAnchored(_slotHeaderText.rectTransform, 80f, 26f, padX);

            UnityEngine.UI.Image shardMetaPill = UguiThemeFactory.CreatePanel("ShardMetaPill", lcRt, UguiThemeFactory.CardBgWalnut, true);
            SetTopAnchored(shardMetaPill.rectTransform, 108f, 30f, padX);
            UguiThemeFactory.CreateOutlineFrame("Outline", shardMetaPill.rectTransform, UguiThemeFactory.CardBorderBronze);

            Sprite hubShardIcon = UiIconCatalog.GetCrownShardIcon();
            UnityEngine.UI.Image hubShardImg = UguiThemeFactory.CreatePanel("ShardIcon", shardMetaPill.rectTransform, Color.white, false);
            hubShardImg.sprite = hubShardIcon;
            hubShardImg.preserveAspect = true;
            hubShardImg.raycastTarget = false;
            hubShardImg.gameObject.SetActive(hubShardIcon != null);
            RectTransform hsiRt = hubShardImg.rectTransform;
            hsiRt.anchorMin = new Vector2(0f, 0.5f);
            hsiRt.anchorMax = new Vector2(0f, 0.5f);
            hsiRt.pivot = new Vector2(0f, 0.5f);
            hsiRt.sizeDelta = new Vector2(22f, 22f);
            hsiRt.anchoredPosition = new Vector2(12f, 0f);

            _slotMetaText = UguiThemeFactory.CreateTmpText("SlotMeta", shardMetaPill.rectTransform, string.Empty, 14.5f, UguiThemeFactory.EnergyGold, TextAnchor.MiddleCenter, FontStyle.Bold);
            _slotMetaText.richText = true;
            _slotMetaText.enableAutoSizing = true;
            _slotMetaText.fontSizeMin = 14.5f;
            _slotMetaText.fontSizeMax = 19f;
            RectTransform smRt = _slotMetaText.rectTransform;
            smRt.anchorMin = Vector2.zero;
            smRt.anchorMax = Vector2.one;
            smRt.offsetMin = new Vector2(hubShardIcon != null ? 38f : 10f, 1f);
            smRt.offsetMax = new Vector2(-10f, -1f);

            UnityEngine.UI.Image div = UguiThemeFactory.CreatePanel("Divider", lcRt, new Color(0.98f, 0.78f, 0.18f, 0.40f), false);
            div.raycastTarget = false;
            SetTopAnchored(div.rectTransform, 145f, 2f, padX);

            Sprite goldBtn = UguiThemeFactory.GetGoldButtonSprite();
            Sprite walnutBtn = UguiThemeFactory.GetRivetedWalnutButtonSprite();
            Sprite mutedBtn = UguiThemeFactory.GetRivetedMutedButtonSprite();

            // 1. BẮT ĐẦU MÀN MỚI
            _startNewStageBtn = UguiThemeFactory.CreateThemedButton("StartNewStageBtn", lcRt, "BẮT ĐẦU MÀN MỚI (TẦNG 1)", goldBtn, Color.white, 21f);
            _startNewStageLabel = _startNewStageBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (_startNewStageLabel != null)
            {
                _startNewStageLabel.enableAutoSizing = true;
                _startNewStageLabel.fontSizeMin = 16.5f;
                _startNewStageLabel.fontSizeMax = 21f;
                _startNewStageLabel.rectTransform.offsetMin = new Vector2(42f, 4f);
                _startNewStageLabel.rectTransform.offsetMax = new Vector2(-42f, -4f);
            }
            SetTopAnchored(_startNewStageBtn.GetComponent<RectTransform>(), 162f, 74f, padX);
            _startNewStageBtn.onClick.AddListener(OnClickStartNewStage);

            // 2. TIẾP TỤC MÀN CHƠI
            _continueStageBtn = UguiThemeFactory.CreateThemedButton("ContinueStageBtn", lcRt, "TIẾP TỤC MÀN CHƠI", walnutBtn, Color.white, 21f);
            _continueStageLabel = _continueStageBtn.GetComponentInChildren<TextMeshProUGUI>();
            _continueStageLabel.enableAutoSizing = true;
            _continueStageLabel.fontSizeMin = 16.5f;
            _continueStageLabel.fontSizeMax = 21f;
            _continueStageLabel.rectTransform.offsetMin = new Vector2(42f, 4f);
            _continueStageLabel.rectTransform.offsetMax = new Vector2(-42f, -4f);
            SetTopAnchored(_continueStageBtn.GetComponent<RectTransform>(), 248f, 74f, padX);
            _continueStageBtn.onClick.AddListener(OnClickContinueStage);

            // 3. SẮP XẾP ĐỘI HÌNH
            _formationPrepBtn = UguiThemeFactory.CreateThemedButton("FormationPrepBtn", lcRt, "ĐỘI HÌNH & CHIẾN THUẬT", walnutBtn, Color.white, 21f);
            AttachButtonIcon(_formationPrepBtn, UiIconCatalog.GetFormationIcon(), 38f);
            SetTopAnchored(_formationPrepBtn.GetComponent<RectTransform>(), 334f, 74f, padX);
            _formationPrepBtn.onClick.AddListener(OnClickOpenFormationPrep);

            // 4. CÂY KỸ NĂNG CHIẾN ĐOÀN
            _skillTreeBtn = UguiThemeFactory.CreateThemedButton("SkillTreeBtn", lcRt, "CÂY KỸ NĂNG", walnutBtn, Color.white, 21f);
            _skillTreeLabel = _skillTreeBtn.GetComponentInChildren<TextMeshProUGUI>();
            AttachButtonIcon(_skillTreeBtn, UiIconCatalog.GetSkillIcon(MetaSkillId.R0_WarbandOath), 36f);
            SetTopAnchored(_skillTreeBtn.GetComponent<RectTransform>(), 420f, 74f, padX);
            _skillTreeBtn.onClick.AddListener(OnClickOpenSkillTree);

            // 5. LƯU TIẾN TRÌNH
            _saveSlotBtn = UguiThemeFactory.CreateThemedButton("SaveProgressBtn", lcRt, "LƯU GAME", walnutBtn, Color.white, 21f);
            TextMeshProUGUI saveLbl = _saveSlotBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (saveLbl != null)
            {
                saveLbl.rectTransform.offsetMin = new Vector2(42f, 4f);
                saveLbl.rectTransform.offsetMax = new Vector2(-42f, -4f);
            }
            SetTopAnchored(_saveSlotBtn.GetComponent<RectTransform>(), 506f, 74f, padX);
            _saveSlotBtn.onClick.AddListener(OnClickOpenSaveModal);

            // 6. MENU CHÍNH
            _backMenuBtn = UguiThemeFactory.CreateThemedButton("BackMainMenuBtn", lcRt, "MENU CHÍNH", mutedBtn, Color.white, 21f);
            TextMeshProUGUI backLbl = _backMenuBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (backLbl != null)
            {
                backLbl.rectTransform.offsetMin = new Vector2(42f, 4f);
                backLbl.rectTransform.offsetMax = new Vector2(-42f, -4f);
            }
            SetTopAnchored(_backMenuBtn.GetComponent<RectTransform>(), 592f, 74f, padX);
            _backMenuBtn.onClick.AddListener(OnClickBackToMainMenu);

            _statusToastText = UguiThemeFactory.CreateTmpText("HubStatusToast", lcRt, string.Empty, 13f, UguiThemeFactory.TextMuted, TextAnchor.MiddleCenter, FontStyle.Italic);
            _statusToastText.enableAutoSizing = true;
            _statusToastText.fontSizeMin = 13.5f;
            _statusToastText.fontSizeMax = 17f;
            RectTransform stRt = _statusToastText.rectTransform;
            stRt.anchorMin = new Vector2(0f, 0f);
            stRt.anchorMax = new Vector2(1f, 0f);
            stRt.pivot = new Vector2(0.5f, 0f);
            stRt.offsetMin = new Vector2(padX, 32f);
            stRt.offsetMax = new Vector2(-padX, 76f);

            // RIGHT PANEL: Warband Overview & Mini 3x3 Grid
            UnityEngine.UI.Image rightPanel = UguiThemeFactory.CreateThemedPanel("WarbandOverviewPanel", backdrop.rectTransform, UguiThemeFactory.GetModalFrameSprite(), Color.white);
            rightPanel.raycastTarget = true;
            RectTransform rpRt = rightPanel.rectTransform;
            rpRt.anchorMin = new Vector2(0f, 0f);
            rpRt.anchorMax = new Vector2(1f, 1f);
            rpRt.offsetMin = new Vector2(644f, 64f);
            rpRt.offsetMax = new Vector2(-40f, -24f);

            TextMeshProUGUI ovTitle = UguiThemeFactory.CreateTmpText("OverviewTitle", rpRt, "ĐỘI HÌNH RA TRẬN", 22f, UguiThemeFactory.AccentGold, TextAnchor.MiddleLeft, FontStyle.Bold);
            SetTopAnchored(ovTitle.rectTransform, 34f, 32f, 44f);

            UnityEngine.UI.Image ovBanner = UguiThemeFactory.CreatePanel("OverviewBanner", rpRt, UguiThemeFactory.CardBgWalnut, true);
            SetTopAnchored(ovBanner.rectTransform, 74f, 66f, 44f);
            UguiThemeFactory.CreateOutlineFrame("Outline", ovBanner.rectTransform, UguiThemeFactory.CardBorderBronze);
            _overviewSummaryText = UguiThemeFactory.CreateTmpText("OverviewSummary", ovBanner.rectTransform, string.Empty, 14f, UguiThemeFactory.TextPrimary, TextAnchor.MiddleLeft, FontStyle.Normal);
            _overviewSummaryText.richText = true;
            _overviewSummaryText.enableAutoSizing = true;
            _overviewSummaryText.fontSizeMin = 14.5f;
            _overviewSummaryText.fontSizeMax = 19f;
            StretchFull(_overviewSummaryText.rectTransform, 18f, 6f);

            // 5 Hero Cards Stack
            RectTransform stackRt = UguiThemeFactory.CreateRect("HeroesStack", rpRt);
            stackRt.anchorMin = new Vector2(0f, 0f);
            stackRt.anchorMax = new Vector2(1f, 1f);
            stackRt.offsetMin = new Vector2(44f, 256f);
            stackRt.offsetMax = new Vector2(-44f, -152f);

            UnityEngine.UI.VerticalLayoutGroup stackLayout = stackRt.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            stackLayout.spacing = 8f;
            stackLayout.childAlignment = TextAnchor.UpperCenter;
            stackLayout.childControlWidth = true;
            stackLayout.childControlHeight = false;
            stackLayout.childForceExpandWidth = true;
            stackLayout.childForceExpandHeight = false;

            for (int i = 0; i < 5; i++)
            {
                _heroCards[i] = CreateHeroCard(stackRt, i);
            }

            // Bottom Mini 3x3 Grid Preview (Back | Mid | Front columns)
            UnityEngine.UI.Image gridBox = UguiThemeFactory.CreatePanel("MiniFormationGridBox", rpRt, new Color(0.106f, 0.086f, 0.075f, 0.96f), true);
            RectTransform gbRt = gridBox.rectTransform;
            gbRt.anchorMin = new Vector2(0f, 0f);
            gbRt.anchorMax = new Vector2(1f, 0f);
            gbRt.pivot = new Vector2(0.5f, 0f);
            gbRt.offsetMin = new Vector2(44f, 34f);
            gbRt.offsetMax = new Vector2(-44f, 244f);
            UguiThemeFactory.CreateOutlineFrame("Outline", gbRt, UguiThemeFactory.CardBorderBronze);

            TextMeshProUGUI gridHeader = UguiThemeFactory.CreateTmpText(
                "MiniGridHeader",
                gbRt,
                "ĐỘI HÌNH 3×3 (SAU  →  GIỮA  →  TRƯỚC)",
                15.5f,
                UguiThemeFactory.AccentGold,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            SetTopAnchored(gridHeader.rectTransform, 6f, 24f, 16f);

            RectTransform cellsArea = UguiThemeFactory.CreateRect("GridCells", gbRt);
            cellsArea.anchorMin = Vector2.zero;
            cellsArea.anchorMax = Vector2.one;
            cellsArea.offsetMin = new Vector2(18f, 10f);
            cellsArea.offsetMax = new Vector2(-18f, -34f);

            // 3 columns (Back=0, Mid=1, Front=2), 3 rows (Col 0..2)
            for (int row = 0; row < 3; row++)
            {
                for (int col = 0; col < 3; col++)
                {
                    float minX = row / 3f;
                    float maxX = (row + 1) / 3f;
                    float minY = 1f - (col + 1) / 3f;
                    float maxY = 1f - col / 3f;

                    UnityEngine.UI.Image cellBg = UguiThemeFactory.CreatePanel($"Cell_{row}_{col}", cellsArea, new Color(0.08f, 0.11f, 0.16f, 0.9f), true);
                    RectTransform cRt = cellBg.rectTransform;
                    cRt.anchorMin = new Vector2(minX, minY);
                    cRt.anchorMax = new Vector2(maxX, maxY);
                    cRt.offsetMin = new Vector2(5f, 3f);
                    cRt.offsetMax = new Vector2(-5f, -3f);

                    MiniGridCellUi cell = new MiniGridCellUi
                    {
                        Bg = cellBg,
                        Outline = UguiThemeFactory.CreateOutlineFrame("Outline", cRt, new Color(0.32f, 0.42f, 0.56f, 0.45f))
                    };

                    UnityEngine.UI.Image portImg = UguiThemeFactory.CreatePanel("Portrait", cRt, Color.white, false);
                    portImg.preserveAspect = true;
                    portImg.raycastTarget = false;
                    RectTransform pRt = portImg.rectTransform;
                    pRt.anchorMin = new Vector2(0f, 0.5f);
                    pRt.anchorMax = new Vector2(0f, 0.5f);
                    pRt.pivot = new Vector2(0f, 0.5f);
                    pRt.sizeDelta = new Vector2(36f, 36f);
                    pRt.anchoredPosition = new Vector2(8f, 0f);
                    cell.PortraitIcon = portImg;
                    cell.PortraitIcon.gameObject.SetActive(false);

                    cell.LabelText = UguiThemeFactory.CreateTmpText("Lbl", cRt, string.Empty, 15f, UguiThemeFactory.TextMuted, TextAnchor.MiddleLeft, FontStyle.Bold);
                    RectTransform lRt = cell.LabelText.rectTransform;
                    lRt.anchorMin = Vector2.zero;
                    lRt.anchorMax = Vector2.one;
                    lRt.offsetMin = new Vector2(50f, 2f);
                    lRt.offsetMax = new Vector2(-8f, -2f);

                    _miniGrid[row, col] = cell;
                }
            }

            // Bottom Footer Bar
            UnityEngine.UI.Image footerBar = UguiThemeFactory.CreateThemedPanel("HubFooter", backdrop.rectTransform, UguiThemeFactory.GetFooterBarSprite(), Color.white);
            footerBar.raycastTarget = false;
            RectTransform fRt = footerBar.rectTransform;
            fRt.anchorMin = new Vector2(0f, 0f);
            fRt.anchorMax = new Vector2(1f, 0f);
            fRt.pivot = new Vector2(0.5f, 0f);
            fRt.sizeDelta = new Vector2(0f, 48f);
            fRt.anchoredPosition = Vector2.zero;

            TextMeshProUGUI fTxt = UguiThemeFactory.CreateTmpText(
                "FooterNote",
                fRt,
                "TRẠI CHIẾN ĐOÀN  •  Bấm vào thẻ tướng để xem chi tiết  •  [ESC] Cài Đặt",
                15f,
                UguiThemeFactory.EnergyGold,
                TextAnchor.MiddleCenter,
                FontStyle.Normal);
            StretchFull(fTxt.rectTransform, 24f, 2f);

            BuildConfirmNewStageModal(root);
        }

        private HubHeroCardUi CreateHeroCard(RectTransform parent, int index)
        {
            int capturedIndex = index;
            UnityEngine.UI.Image card = UguiThemeFactory.CreatePanel($"HubHero_{index}", parent, UguiThemeFactory.CardBgWalnut, true);
            card.raycastTarget = true;
            RectTransform rt = card.rectTransform;
            rt.sizeDelta = new Vector2(0f, 94f);

            UnityEngine.UI.Button cardBtn = card.gameObject.AddComponent<UnityEngine.UI.Button>();
            cardBtn.targetGraphic = card;
            UnityEngine.UI.ColorBlock cb = cardBtn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.18f, 1.13f, 1.05f, 1f);
            cb.pressedColor = new Color(0.92f, 0.88f, 0.82f, 1f);
            cardBtn.colors = cb;
            cardBtn.onClick.AddListener(() => OnClickHeroCard(capturedIndex));

            HubHeroCardUi hc = new HubHeroCardUi
            {
                Root = card.gameObject,
                CardButton = cardBtn,
                Outline = UguiThemeFactory.CreateOutlineFrame("Outline", rt, UguiThemeFactory.CardBorderBronze)
            };

            UnityEngine.UI.Image portBg = UguiThemeFactory.CreatePanel("PortFrame", rt, UguiThemeFactory.PortraitFrameDark, true);
            RectTransform pRt = portBg.rectTransform;
            pRt.anchorMin = new Vector2(0f, 0.5f);
            pRt.anchorMax = new Vector2(0f, 0.5f);
            pRt.pivot = new Vector2(0f, 0.5f);
            pRt.sizeDelta = new Vector2(68f, 68f);
            pRt.anchoredPosition = new Vector2(14f, 0f);
            UguiThemeFactory.CreateOutlineFrame("Outline", pRt, UguiThemeFactory.PillBronzeBorder);

            hc.PortraitIcon = UguiThemeFactory.CreatePanel("Portrait", pRt, Color.white, false);
            hc.PortraitIcon.preserveAspect = true;
            hc.PortraitIcon.raycastTarget = false;
            StretchFull(hc.PortraitIcon.rectTransform, 3f, 3f);

            hc.NameAndRoleText = UguiThemeFactory.CreateTmpText("NameRole", rt, string.Empty, 17f, UguiThemeFactory.TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);
            hc.NameAndRoleText.richText = true;
            RectTransform nrRt = hc.NameAndRoleText.rectTransform;
            nrRt.anchorMin = new Vector2(0f, 0.5f);
            nrRt.anchorMax = new Vector2(0.45f, 1f);
            nrRt.offsetMin = new Vector2(96f, 0f);
            nrRt.offsetMax = new Vector2(-8f, -10f);

            hc.StatsText = UguiThemeFactory.CreateTmpText("Stats", rt, string.Empty, 16.5f, UguiThemeFactory.StatSandGold, TextAnchor.MiddleLeft, FontStyle.Normal);
            RectTransform stRt = hc.StatsText.rectTransform;
            stRt.anchorMin = new Vector2(0f, 0f);
            stRt.anchorMax = new Vector2(0.58f, 0.5f);
            stRt.offsetMin = new Vector2(96f, 10f);
            stRt.offsetMax = new Vector2(-8f, 0f);

            UnityEngine.UI.Image posBg = UguiThemeFactory.CreatePanel("PosBadge", rt, UguiThemeFactory.PillWalnutBg, true);
            RectTransform pbRt = posBg.rectTransform;
            pbRt.anchorMin = new Vector2(1f, 1f);
            pbRt.anchorMax = new Vector2(1f, 1f);
            pbRt.pivot = new Vector2(1f, 1f);
            pbRt.sizeDelta = new Vector2(140f, 30f);
            pbRt.anchoredPosition = new Vector2(-14f, -12f);
            UguiThemeFactory.CreateOutlineFrame("Outline", pbRt, UguiThemeFactory.PillBronzeBorder);

            hc.PositionBadgeText = UguiThemeFactory.CreateTmpText("PosLbl", pbRt, string.Empty, 15.5f, UguiThemeFactory.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            StretchFull(hc.PositionBadgeText.rectTransform, 4f, 2f);

            hc.PolicyText = UguiThemeFactory.CreateTmpText("PolicyInfo", rt, string.Empty, 15.5f, UguiThemeFactory.TextMuted, TextAnchor.MiddleRight, FontStyle.Normal);
            hc.PolicyText.enableAutoSizing = true;
            hc.PolicyText.fontSizeMin = 14f;
            hc.PolicyText.fontSizeMax = 17.5f;
            RectTransform polRt = hc.PolicyText.rectTransform;
            polRt.anchorMin = new Vector2(0.50f, 0f);
            polRt.anchorMax = new Vector2(1f, 0.5f);
            polRt.offsetMin = new Vector2(8f, 10f);
            polRt.offsetMax = new Vector2(-14f, 0f);

            return hc;
        }

        private void BuildConfirmNewStageModal(RectTransform root)
        {
            UnityEngine.UI.Image dimmer = UguiThemeFactory.CreatePanel("ConfirmNewStageDimmer", root, new Color(0f, 0f, 0f, 0.78f), false);
            dimmer.raycastTarget = true;
            StretchFull(dimmer.rectTransform, 0f, 0f);
            _confirmNewStageModal = dimmer.gameObject;

            UnityEngine.UI.Image modal = UguiThemeFactory.CreateThemedPanel("ConfirmCard", dimmer.rectTransform, UguiThemeFactory.GetModalFrameSprite(), Color.white);
            RectTransform mRt = modal.rectTransform;
            mRt.anchorMin = new Vector2(0.5f, 0.5f);
            mRt.anchorMax = new Vector2(0.5f, 0.5f);
            mRt.pivot = new Vector2(0.5f, 0.5f);
            mRt.sizeDelta = new Vector2(720f, 360f);

            TextMeshProUGUI title = UguiThemeFactory.CreateTmpText("Title", mRt, "BẮT ĐẦU MÀN MỚI TỪ TẦNG 1?", 24f, UguiThemeFactory.AccentGold, TextAnchor.MiddleCenter, FontStyle.Bold);
            SetTopAnchored(title.rectTransform, 32f, 38f, 36f);

            _confirmNewStageBodyText = UguiThemeFactory.CreateTmpText("Body", mRt, string.Empty, 16f, UguiThemeFactory.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Normal);
            RectTransform bRt = _confirmNewStageBodyText.rectTransform;
            bRt.anchorMin = Vector2.zero;
            bRt.anchorMax = Vector2.one;
            bRt.offsetMin = new Vector2(44f, 114f);
            bRt.offsetMax = new Vector2(-44f, -84f);

            RectTransform row = UguiThemeFactory.CreateRect("Btns", mRt);
            row.anchorMin = new Vector2(0f, 0f);
            row.anchorMax = new Vector2(1f, 0f);
            row.pivot = new Vector2(0.5f, 0f);
            row.offsetMin = new Vector2(48f, 34f);
            row.offsetMax = new Vector2(-48f, 94f);

            UnityEngine.UI.HorizontalLayoutGroup hLayout = row.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hLayout.spacing = 20f;
            hLayout.childControlWidth = true;
            hLayout.childControlHeight = true;
            hLayout.childForceExpandWidth = true;
            hLayout.childForceExpandHeight = true;

            _cancelOverwriteRunBtn = UguiThemeFactory.CreateThemedButton("CancelBtn", row, "HỦY BỎ", UguiThemeFactory.GetNeutralButtonSprite(), BtnReturnTint, 17f);
            _cancelOverwriteRunBtn.onClick.AddListener(OnClickCancelNewStageConfirm);

            _confirmOverwriteRunBtn = UguiThemeFactory.CreateThemedButton("ConfirmBtn", row, "XÁC NHẬN ĐÁNH LẠI TỪ ĐẦU", UguiThemeFactory.GetGoldButtonSprite(), Color.white, 17f);
            _confirmOverwriteRunBtn.onClick.AddListener(OnClickConfirmStartNewStage);

            _confirmNewStageModal.SetActive(false);
        }

        private void OnClickHeroCard(int index)
        {
            if (index < 0 || index >= _heroCards.Length || _heroCards[index] == null) return;
            string unitId = _heroCards[index].BoundUnitId;
            if (string.IsNullOrEmpty(unitId) || sandboxController == null) return;
            PlayClickSfx();
            sandboxController.OpenHeroDetailModal(unitId, false);
        }

        private void OnClickStartNewStage()
        {
            PlayClickSfx();
            EnsureReferences();
            if (sandboxController == null) return;

            if (sandboxController.HasActiveRunInCurrentSlot() && sandboxController.CurrentRun != null && _confirmNewStageModal != null)
            {
                int mapIdx = CampaignGenerator.ResolveMapPresetForRun(sandboxController.CurrentRun, out int floor);
                _confirmNewStageBodyText.text =
                    $"File Save này đang có màn chơi dở tại Map {mapIdx} - Tầng {floor}.\n" +
                    "Bắt đầu màn mới sẽ đặt lại màn chơi về Tầng 1, nhưng vẫn GIỮ NGUYÊN toàn bộ Cây Kỹ Năng, Crown Shards & Đội Hình đã lưu.";
                _confirmNewStageModal.SetActive(true);
                return;
            }

            sandboxController.StartNewStageFromHub(0);
        }

        private void OnClickConfirmStartNewStage()
        {
            PlayClickSfx();
            if (_confirmNewStageModal != null) _confirmNewStageModal.SetActive(false);
            sandboxController?.StartNewStageFromHub(0);
        }

        private void OnClickCancelNewStageConfirm()
        {
            PlayClickSfx();
            if (_confirmNewStageModal != null) _confirmNewStageModal.SetActive(false);
        }

        private void OnClickContinueStage()
        {
            PlayClickSfx();
            sandboxController?.ContinueStageFromHub();
        }

        private void OnClickOpenFormationPrep()
        {
            PlayClickSfx();
            sandboxController?.EnterFormationPrep();
        }

        private void OnClickOpenSkillTree()
        {
            PlayClickSfx();
            MetaSkillTreeModalView tree = FindFirstObjectByType<MetaSkillTreeModalView>();
            tree?.Open();
        }

        private void OnClickOpenSaveModal()
        {
            PlayClickSfx();
            SaveSlotModalView saveModal = FindFirstObjectByType<SaveSlotModalView>();
            saveModal?.OpenSaveMode();
        }

        private void OnClickBackToMainMenu()
        {
            PlayClickSfx();
            sandboxController?.ReturnToMainMenu();
        }

        private static void AttachButtonIcon(UnityEngine.UI.Button btn, Sprite iconSprite, float size)
        {
            if (btn == null || iconSprite == null) return;
            RectTransform iconRt = UguiThemeFactory.CreateRect("ButtonIcon", btn.transform);
            UnityEngine.UI.Image img = iconRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            img.sprite = iconSprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            iconRt.anchorMin = new Vector2(0f, 0.5f);
            iconRt.anchorMax = new Vector2(0f, 0.5f);
            iconRt.pivot = new Vector2(0f, 0.5f);
            iconRt.sizeDelta = new Vector2(size, size);
            iconRt.anchoredPosition = new Vector2(46f, 0f);

            TextMeshProUGUI lbl = btn.GetComponentInChildren<TextMeshProUGUI>();
            if (lbl != null)
            {
                lbl.alignment = TextAlignmentOptions.Center;
                RectTransform lRt = lbl.rectTransform;
                lRt.offsetMin = new Vector2(88f, 4f);
                lRt.offsetMax = new Vector2(-88f, -4f);
            }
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
            return $"{rowName} {pos.Column + 1}";
        }

        private static void ApplyButtonStyle(UnityEngine.UI.Button button, Sprite sprite, Color tint)
        {
            if (button == null) return;
            if (button.image != null && sprite != null)
            {
                button.image.sprite = sprite;
                button.image.type = sprite.border == Vector4.zero
                    ? UnityEngine.UI.Image.Type.Simple
                    : UnityEngine.UI.Image.Type.Sliced;
            }
            UnityEngine.UI.ColorBlock colors = button.colors;
            colors.normalColor = tint;
            colors.highlightedColor = Color.Lerp(tint, Color.white, 0.16f);
            colors.pressedColor = Color.Lerp(tint, Color.black, 0.20f);
            colors.selectedColor = tint;
            colors.disabledColor = new Color(tint.r * 0.55f, tint.g * 0.55f, tint.b * 0.55f, 0.72f);
            button.colors = colors;
        }

        private static Color GetRoleColor(UnitRole role)
        {
            switch (role)
            {
                case UnitRole.Guardian: return new Color32(0x33, 0xBF, 0xFF, 255);
                case UnitRole.Vanguard: return new Color32(0xF0, 0x7A, 0x35, 255);
                case UnitRole.Mage:     return new Color32(0x99, 0x66, 0xF2, 255);
                case UnitRole.Ranger:   return new Color32(0x6E, 0xE6, 0x52, 255);
                case UnitRole.Medic:    return new Color32(0x45, 0xF2, 0xB8, 255);
                default:                return UguiThemeFactory.AllyCyan;
            }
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
