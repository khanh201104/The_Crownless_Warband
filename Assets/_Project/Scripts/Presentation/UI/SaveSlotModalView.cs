using System;
using System.Collections.Generic;
using System.Globalization;
using CrownlessWarband.Core.Meta;
using CrownlessWarband.Core.Save;
using CrownlessWarband.Presentation.BattleView;
using TMPro;
using UnityEngine;

namespace CrownlessWarband.Presentation.UI
{
    /// <summary>
    /// Modal quản lý File Save thống nhất (v2.1):
    /// - Chế độ Load: Hiển thị danh sách File Save dạng thanh ngang xếp dọc từ trên xuống để nạp vào Trại Chiến Đoàn (Warband Hub) hoặc xóa.
    /// - Chế độ Save: Cho phép Lưu vào Ô Mới hoặc bấm vào thanh Save cũ xác nhận Ghi Đè.
    /// </summary>
    public class SaveSlotModalView : MonoBehaviour
    {
        private enum ModalMode
        {
            Load = 0,
            Save = 1
        }

        private sealed class SaveBarSlotUi
        {
            public GameObject Root;
            public UnityEngine.UI.Image CardBg;
            public UnityEngine.UI.Image Outline;
            public TextMeshProUGUI TitleText;
            public TextMeshProUGUI TimestampText;
            public TextMeshProUGUI MetaStatsText;
            public TextMeshProUGUI RunStatusText;
            public UnityEngine.UI.Button PrimaryButton;
            public TextMeshProUGUI PrimaryLabel;
            public UnityEngine.UI.Button DeleteButton;
            public TextMeshProUGUI DeleteLabel;
            public string BoundSlotId;
        }

        [SerializeField] private BattleSandboxController sandboxController;

        private Canvas _canvas;
        private TextMeshProUGUI _titleText;
        private TextMeshProUGUI _subtitleText;
        private UnityEngine.UI.Button _saveNewSlotButton;
        private TextMeshProUGUI _statusFeedbackText;
        private RectTransform _listContentRt;
        private UnityEngine.UI.ScrollRect _scrollRect;
        private GameObject _emptyStateTextObj;
        private UnityEngine.UI.Button _closeButton;

        private readonly List<SaveBarSlotUi> _barPool = new List<SaveBarSlotUi>(12);
        private readonly List<SaveSlotSummary> _cachedSummaries = new List<SaveSlotSummary>(12);

        private ModalMode _mode = ModalMode.Load;
        private bool _isOpen;
        private string _pendingConfirmSlotId;

        private static readonly Color BarNormalColor = new Color(0.18f, 0.149f, 0.129f, 0.96f);
        private static readonly Color BarActiveSlotColor = new Color(0.25f, 0.20f, 0.15f, 0.98f);
        private static readonly Color BtnLoadColor = new Color(0.22f, 0.54f, 0.38f, 1f);
        private static readonly Color BtnOverwriteColor = new Color(0.72f, 0.48f, 0.16f, 1f);
        private static readonly Color BtnConfirmDangerColor = new Color(0.78f, 0.24f, 0.22f, 1f);
        private static readonly Color BtnDeleteColor = new Color(0.58f, 0.24f, 0.22f, 1f);

        public bool IsOpen => _isOpen;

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
                sandboxController.IsSaveSlotModalOpen = _isOpen;
            }
        }

        private void LateUpdate()
        {
            if (_isOpen && Input.GetKeyDown(KeyCode.Escape) &&
                (sandboxController == null || !sandboxController.IsSettingsOpen))
            {
                Close();
            }
        }

        private void OnDestroy()
        {
            if (_saveNewSlotButton != null) _saveNewSlotButton.onClick.RemoveAllListeners();
            if (_closeButton != null) _closeButton.onClick.RemoveAllListeners();
            for (int i = 0; i < _barPool.Count; i++)
            {
                if (_barPool[i] != null)
                {
                    if (_barPool[i].PrimaryButton != null) _barPool[i].PrimaryButton.onClick.RemoveAllListeners();
                    if (_barPool[i].DeleteButton != null) _barPool[i].DeleteButton.onClick.RemoveAllListeners();
                }
            }

            if (_canvas != null)
            {
                Destroy(_canvas.gameObject);
                _canvas = null;
            }
        }

        public void OpenLoadMode()
        {
            OpenInternal(ModalMode.Load);
        }

        public void OpenSaveMode()
        {
            OpenInternal(ModalMode.Save);
        }

        public void Close()
        {
            EnsureReferences();
            if (sandboxController != null && sandboxController.AudioManager != null)
            {
                sandboxController.AudioManager.PlayModalClose();
            }
            _isOpen = false;
            _pendingConfirmSlotId = null;
            if (sandboxController != null)
            {
                sandboxController.IsSaveSlotModalOpen = false;
            }
            if (_canvas != null)
            {
                _canvas.gameObject.SetActive(false);
            }

            MainMenuAndSettingsView menu = FindFirstObjectByType<MainMenuAndSettingsView>();
            menu?.RefreshMainMenuState();
        }

        private void OpenInternal(ModalMode mode)
        {
            EnsureReferences();
            if (sandboxController != null && sandboxController.AudioManager != null)
            {
                sandboxController.AudioManager.PlayModalOpen();
            }
            _mode = mode;
            _pendingConfirmSlotId = null;
            _isOpen = true;
            if (sandboxController != null)
            {
                sandboxController.IsSaveSlotModalOpen = true;
            }
            if (_statusFeedbackText != null)
            {
                _statusFeedbackText.text = mode == ModalMode.Load
                    ? "Chọn một thanh File Save bên trên để nạp vào Trại Chiến Đoàn."
                    : "Lưu vào Ô Mới hoặc chọn File Save có sẵn để ghi đè (bao gồm Cây Kỹ Năng, Shards, Đội hình & Run).";
                _statusFeedbackText.color = UguiThemeFactory.TextMuted;
            }
            RefreshContents();
            if (_canvas != null)
            {
                _canvas.gameObject.SetActive(true);
            }
            if (_scrollRect != null)
            {
                _scrollRect.verticalNormalizedPosition = 1f;
            }
        }

        public void RefreshContents()
        {
            EnsureReferences();
            if (_titleText == null || _subtitleText == null) return;

            bool isSaveMode = _mode == ModalMode.Save;
            _titleText.text = isSaveMode
                ? "LƯU TIẾN TRÌNH CHIẾN ĐOÀN (MULTI-SLOT SAVE)"
                : "CHỌN FILE SAVE ĐỂ TIẾP TỤC CHIẾN DỊCH";

            if (isSaveMode && sandboxController != null)
            {
                int shards = sandboxController.MetaState != null ? sandboxController.MetaState.CrownShards : 0;
                int lv = sandboxController.MetaState != null ? sandboxController.MetaState.GetTotalUpgradedLevels() : 0;
                string runInfo = sandboxController.HasActiveRunInCurrentSlot()
                    ? $"Đang trong Run (Tầng {sandboxController.CurrentRun.CurrentFloor + 1})"
                    : "Đang ở Trại Chiến Đoàn (Chưa vào màn)";
                _subtitleText.text = $"Dữ liệu sắp lưu: {shards} Shards  •  Kỹ năng: {lv}/{MetaSkillCatalog.TotalMaxLevels}  •  {runInfo}";
            }
            else
            {
                _subtitleText.text = "Mỗi File Save lưu độc lập Cây Kỹ Năng 5 Class, Crown Shards, Đội hình 3×3 & Màn chơi đang dở.";
            }

            if (_saveNewSlotButton != null)
            {
                _saveNewSlotButton.gameObject.SetActive(isSaveMode);
            }

            // Adjust ScrollView top inset depending on Save New button visibility
            if (_scrollRect != null)
            {
                RectTransform scrollRt = _scrollRect.GetComponent<RectTransform>();
                scrollRt.offsetMax = new Vector2(-46f, isSaveMode ? -194f : -124f);
            }

            _cachedSummaries.Clear();
            if (sandboxController != null)
            {
                List<SaveSlotSummary> fetched = sandboxController.GetSaveSlotSummaries();
                for (int i = 0; i < fetched.Count; i++)
                {
                    _cachedSummaries.Add(fetched[i]);
                }
            }

            while (_barPool.Count < _cachedSummaries.Count)
            {
                _barPool.Add(CreateSaveBarItem(_barPool.Count));
            }

            string activeId = sandboxController != null ? sandboxController.ActiveSlotId : null;
            for (int i = 0; i < _barPool.Count; i++)
            {
                SaveBarSlotUi bar = _barPool[i];
                bool active = i < _cachedSummaries.Count;
                bar.Root.SetActive(active);
                if (!active)
                {
                    bar.BoundSlotId = null;
                    continue;
                }

                SaveSlotSummary sum = _cachedSummaries[i];
                bar.BoundSlotId = sum.SlotId;

                bool isCurrentActive = !string.IsNullOrEmpty(activeId) && sum.SlotId == activeId;
                bool isPendingConfirm = _pendingConfirmSlotId == sum.SlotId;

                bar.CardBg.color = isCurrentActive ? BarActiveSlotColor : BarNormalColor;
                bar.Outline.color = isPendingConfirm
                    ? UguiThemeFactory.EnemyCrimson
                    : (isCurrentActive ? UguiThemeFactory.AccentGold : new Color(0.38f, 0.50f, 0.68f, 0.65f));

                string activeTag = isCurrentActive ? " <color=#FFCC44>[ĐANG MỞ]</color>" : string.Empty;
                bar.TitleText.text = $"{sum.SlotName}{activeTag}";
                bar.TimestampText.text = FormatDisplayTimestamp(sum.LastSavedUtc);
                bar.MetaStatsText.text =
                    $"<color=#DFC07A>{sum.CrownShards} Shards</color>   •   <color=#CEBFA9>Kỹ năng {sum.UpgradedSkillLevels}/{MetaSkillCatalog.TotalMaxLevels}</color>   •   Lượt chơi: #{sum.TotalRunsStarted}";

                if (sum.HasActiveRun)
                {
                    bar.RunStatusText.text = $"ĐANG DỞ: Map {sum.MapPresetIndex} • Tầng {sum.DisplayFloor} • {sum.RelicsCount}/18 Di vật";
                    bar.RunStatusText.color = UguiThemeFactory.HpGreen;
                }
                else
                {
                    bar.RunStatusText.text = "TRẠI NGHỈ: Sẵn sàng Bắt đầu màn mới";
                    bar.RunStatusText.color = UguiThemeFactory.AllyCyan;
                }

                RectTransform primaryRect = bar.PrimaryButton.GetComponent<RectTransform>();
                if (isSaveMode)
                {
                    if (primaryRect != null) primaryRect.anchoredPosition = new Vector2(-14f, 0f);
                    bar.DeleteButton.gameObject.SetActive(false);
                    bar.PrimaryLabel.text = isPendingConfirm ? "XÁC NHẬN GHI ĐÈ!" : "GHI ĐÈ";
                    SetButtonColor(bar.PrimaryButton, isPendingConfirm ? BtnConfirmDangerColor : BtnOverwriteColor);
                }
                else
                {
                    if (primaryRect != null) primaryRect.anchoredPosition = new Vector2(-128f, 0f);
                    bar.PrimaryLabel.text = isCurrentActive ? "TIẾP TỤC" : "NẠP FILE";
                    SetButtonColor(bar.PrimaryButton, BtnLoadColor);

                    bar.DeleteButton.gameObject.SetActive(true);
                    bar.DeleteLabel.text = isPendingConfirm ? "XÓA THẬT?" : "XÓA";
                    SetButtonColor(bar.DeleteButton, isPendingConfirm ? BtnConfirmDangerColor : BtnDeleteColor);
                }
            }

            if (_emptyStateTextObj != null)
            {
                _emptyStateTextObj.SetActive(_cachedSummaries.Count == 0);
            }
        }

        private void EnsureReferences()
        {
            if (sandboxController == null)
            {
                sandboxController = FindFirstObjectByType<BattleSandboxController>();
            }
        }

        private void BuildModalCanvas()
        {
            _canvas = UguiThemeFactory.CreateOverlayCanvas("SaveSlotModalCanvas", 42);
            RectTransform root = _canvas.GetComponent<RectTransform>();

            UnityEngine.UI.Image dimmer = UguiThemeFactory.CreatePanel(
                "DimmerBackdrop",
                root,
                new Color(0f, 0f, 0f, 0.78f),
                false);
            dimmer.raycastTarget = true;
            StretchFull(dimmer.rectTransform, 0f, 0f);

            UnityEngine.UI.Image modal = UguiThemeFactory.CreateThemedPanel(
                "SaveSlotModalCard",
                dimmer.rectTransform,
                UguiThemeFactory.GetModalFrameSprite(),
                Color.white);
            modal.raycastTarget = true;
            RectTransform modalRt = modal.rectTransform;
            modalRt.anchorMin = new Vector2(0.5f, 0.5f);
            modalRt.anchorMax = new Vector2(0.5f, 0.5f);
            modalRt.pivot = new Vector2(0.5f, 0.5f);
            modalRt.sizeDelta = new Vector2(1240f, 800f);
            modalRt.anchoredPosition = Vector2.zero;

            _titleText = UguiThemeFactory.CreateTmpText(
                "ModalTitle",
                modalRt,
                string.Empty,
                28f,
                Color.white,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            UguiThemeFactory.ApplyTitleGradient(
                _titleText,
                new Color(1.00f, 0.94f, 0.65f, 1f),
                new Color(0.92f, 0.54f, 0.04f, 1f));
            SetTopAnchored(_titleText.rectTransform, 34f, 40f, 46f);

            _subtitleText = UguiThemeFactory.CreateTmpText(
                "ModalSubtitle",
                modalRt,
                string.Empty,
                15f,
                UguiThemeFactory.TextMuted,
                TextAnchor.MiddleCenter,
                FontStyle.Normal);
            _subtitleText.enableAutoSizing = true;
            _subtitleText.fontSizeMin = 15f;
            _subtitleText.fontSizeMax = 19.5f;
            SetTopAnchored(_subtitleText.rectTransform, 76f, 28f, 46f);

            UnityEngine.UI.Image div = UguiThemeFactory.CreatePanel("HeaderDivider", modalRt, new Color(0.98f, 0.78f, 0.18f, 0.36f), false);
            div.raycastTarget = false;
            SetTopAnchored(div.rectTransform, 110f, 2f, 46f);

            // Prominent top button for Save Mode: "+ LƯU VÀO Ô MỚI"
            _saveNewSlotButton = UguiThemeFactory.CreateThemedButton(
                "SaveNewSlotButton",
                modalRt,
                "+ LƯU VÀO Ô MỚI (TẠO FILE SAVE ĐỘC LẬP)",
                UguiThemeFactory.GetGoldButtonSprite(),
                Color.white,
                19f);
            SetTopAnchored(_saveNewSlotButton.GetComponent<RectTransform>(), 122f, 58f, 46f);
            _saveNewSlotButton.onClick.AddListener(OnClickSaveToNewSlot);

            // ScrollView container for Save Bars
            UnityEngine.UI.Image scrollBg = UguiThemeFactory.CreatePanel("SaveListScrollArea", modalRt, new Color(0.05f, 0.07f, 0.11f, 0.72f), true);
            RectTransform scrollRt = scrollBg.rectTransform;
            scrollRt.anchorMin = Vector2.zero;
            scrollRt.anchorMax = Vector2.one;
            scrollRt.offsetMin = new Vector2(46f, 108f);
            scrollRt.offsetMax = new Vector2(-46f, -124f);

            _scrollRect = scrollBg.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
            _scrollRect.horizontal = false;
            _scrollRect.vertical = true;
            _scrollRect.scrollSensitivity = 36f;

            RectTransform viewportRt = UguiThemeFactory.CreateRect("Viewport", scrollRt);
            StretchFull(viewportRt, 6f, 6f);
            viewportRt.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            _scrollRect.viewport = viewportRt;

            _listContentRt = UguiThemeFactory.CreateRect("Content", viewportRt);
            _listContentRt.anchorMin = new Vector2(0f, 1f);
            _listContentRt.anchorMax = new Vector2(1f, 1f);
            _listContentRt.pivot = new Vector2(0.5f, 1f);
            _listContentRt.sizeDelta = new Vector2(0f, 0f);

            UnityEngine.UI.VerticalLayoutGroup vLayout = _listContentRt.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vLayout.spacing = 12f;
            vLayout.padding = new RectOffset(8, 8, 8, 8);
            vLayout.childAlignment = TextAnchor.UpperCenter;
            vLayout.childControlWidth = true;
            vLayout.childControlHeight = false;
            vLayout.childForceExpandWidth = true;
            vLayout.childForceExpandHeight = false;

            UnityEngine.UI.ContentSizeFitter fitter = _listContentRt.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            fitter.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            _scrollRect.content = _listContentRt;

            TextMeshProUGUI emptyTxt = UguiThemeFactory.CreateTmpText(
                "EmptySaveNotice",
                viewportRt,
                "Chưa có File Save nào trên máy.\nHãy bấm CHƠI MỚI hoặc + LƯU VÀO Ô MỚI.",
                18f,
                UguiThemeFactory.TextMuted,
                TextAnchor.MiddleCenter,
                FontStyle.Normal);
            StretchFull(emptyTxt.rectTransform, 24f, 24f);
            _emptyStateTextObj = emptyTxt.gameObject;
            _emptyStateTextObj.SetActive(false);

            // Footer
            UnityEngine.UI.Image footerBar = UguiThemeFactory.CreatePanel("FooterBar", modalRt, new Color(0.06f, 0.08f, 0.13f, 0.85f), true);
            RectTransform footerRt = footerBar.rectTransform;
            footerRt.anchorMin = new Vector2(0f, 0f);
            footerRt.anchorMax = new Vector2(1f, 0f);
            footerRt.pivot = new Vector2(0.5f, 0f);
            footerRt.offsetMin = new Vector2(46f, 28f);
            footerRt.offsetMax = new Vector2(-46f, 94f);

            _statusFeedbackText = UguiThemeFactory.CreateTmpText(
                "StatusFeedback",
                footerRt,
                string.Empty,
                15f,
                UguiThemeFactory.TextMuted,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            _statusFeedbackText.enableAutoSizing = true;
            _statusFeedbackText.fontSizeMin = 15f;
            _statusFeedbackText.fontSizeMax = 19.5f;
            RectTransform stRt = _statusFeedbackText.rectTransform;
            stRt.anchorMin = Vector2.zero;
            stRt.anchorMax = Vector2.one;
            stRt.offsetMin = new Vector2(18f, 4f);
            stRt.offsetMax = new Vector2(-230f, -4f);

            _closeButton = UguiThemeFactory.CreateThemedButton(
                "CloseSaveModalButton",
                footerRt,
                "ĐÓNG / QUAY LẠI",
                UguiThemeFactory.GetNeutralButtonSprite(),
                new Color(0.24f, 0.34f, 0.48f, 1f),
                17f);
            RectTransform clsRt = _closeButton.GetComponent<RectTransform>();
            clsRt.anchorMin = new Vector2(1f, 0.5f);
            clsRt.anchorMax = new Vector2(1f, 0.5f);
            clsRt.pivot = new Vector2(1f, 0.5f);
            clsRt.sizeDelta = new Vector2(204f, 48f);
            clsRt.anchoredPosition = new Vector2(-12f, 0f);
            _closeButton.onClick.AddListener(Close);
        }

        private SaveBarSlotUi CreateSaveBarItem(int poolIdx)
        {
            SaveBarSlotUi ui = new SaveBarSlotUi();
            UnityEngine.UI.Image cardBg = UguiThemeFactory.CreatePanel($"SaveBar_{poolIdx}", _listContentRt, BarNormalColor, true);
            cardBg.raycastTarget = true;
            RectTransform rt = cardBg.rectTransform;
            rt.sizeDelta = new Vector2(0f, 102f);

            ui.Root = cardBg.gameObject;
            ui.CardBg = cardBg;
            ui.Outline = UguiThemeFactory.CreateOutlineFrame("Outline", rt, new Color(0.38f, 0.50f, 0.68f, 0.65f));

            // Small Shard Icon badge on Left
            Sprite shardSprite = UiIconCatalog.GetCrownShardIcon();
            if (shardSprite != null)
            {
                UnityEngine.UI.Image iconBox = UguiThemeFactory.CreatePanel("ShardBadge", rt, new Color(0.07f, 0.09f, 0.14f, 0.96f), true);
                iconBox.raycastTarget = false;
                RectTransform ibRt = iconBox.rectTransform;
                ibRt.anchorMin = new Vector2(0f, 0.5f);
                ibRt.anchorMax = new Vector2(0f, 0.5f);
                ibRt.pivot = new Vector2(0f, 0.5f);
                ibRt.sizeDelta = new Vector2(64f, 64f);
                ibRt.anchoredPosition = new Vector2(16f, 0f);
                UguiThemeFactory.CreateOutlineFrame("Outline", ibRt, new Color(0.96f, 0.62f, 0.04f, 0.55f));

                UnityEngine.UI.Image shardImg = UguiThemeFactory.CreatePanel("Icon", ibRt, Color.white, false);
                shardImg.sprite = shardSprite;
                shardImg.preserveAspect = true;
                shardImg.raycastTarget = false;
                StretchFull(shardImg.rectTransform, 6f, 6f);
            }

            float leftTextX = shardSprite != null ? 96f : 18f;

            // Column Left: Slot Name + Timestamp
            ui.TitleText = UguiThemeFactory.CreateTmpText("SlotTitle", rt, string.Empty, 19f, UguiThemeFactory.TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);
            ui.TitleText.richText = true;
            ui.TitleText.enableAutoSizing = true;
            ui.TitleText.fontSizeMin = 17.5f;
            ui.TitleText.fontSizeMax = 24.5f;
            ui.TitleText.overflowMode = TextOverflowModes.Truncate;
            RectTransform tRt = ui.TitleText.rectTransform;
            tRt.anchorMin = new Vector2(0f, 0.5f);
            tRt.anchorMax = new Vector2(0.36f, 1f);
            tRt.offsetMin = new Vector2(leftTextX, 0f);
            tRt.offsetMax = new Vector2(-8f, -10f);

            ui.TimestampText = UguiThemeFactory.CreateTmpText("Timestamp", rt, string.Empty, 17f, UguiThemeFactory.TextMuted, TextAnchor.MiddleLeft, FontStyle.Normal);
            RectTransform tsRt = ui.TimestampText.rectTransform;
            tsRt.anchorMin = new Vector2(0f, 0f);
            tsRt.anchorMax = new Vector2(0.36f, 0.5f);
            tsRt.offsetMin = new Vector2(leftTextX, 10f);
            tsRt.offsetMax = new Vector2(-8f, 0f);

            // Column Center: Shards, Skill Levels, Active Run Status
            ui.MetaStatsText = UguiThemeFactory.CreateTmpText("MetaStats", rt, string.Empty, 16f, UguiThemeFactory.TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);
            ui.MetaStatsText.richText = true;
            ui.MetaStatsText.enableAutoSizing = true;
            ui.MetaStatsText.fontSizeMin = 15f;
            ui.MetaStatsText.fontSizeMax = 21f;
            RectTransform mRt = ui.MetaStatsText.rectTransform;
            mRt.anchorMin = new Vector2(0.36f, 0.5f);
            mRt.anchorMax = new Vector2(0.72f, 1f);
            mRt.offsetMin = new Vector2(8f, 0f);
            mRt.offsetMax = new Vector2(-8f, -10f);

            ui.RunStatusText = UguiThemeFactory.CreateTmpText("RunStatus", rt, string.Empty, 14f, UguiThemeFactory.HpGreen, TextAnchor.MiddleLeft, FontStyle.Bold);
            ui.RunStatusText.enableAutoSizing = true;
            ui.RunStatusText.fontSizeMin = 14.5f;
            ui.RunStatusText.fontSizeMax = 18.5f;
            ui.RunStatusText.overflowMode = TextOverflowModes.Truncate;
            RectTransform rsRt = ui.RunStatusText.rectTransform;
            rsRt.anchorMin = new Vector2(0.36f, 0f);
            rsRt.anchorMax = new Vector2(0.72f, 0.5f);
            rsRt.offsetMin = new Vector2(8f, 10f);
            rsRt.offsetMax = new Vector2(-8f, 0f);

            // Column Right: Action Buttons
            ui.PrimaryButton = UguiThemeFactory.CreateThemedButton("PrimaryActionBtn", rt, "NẠP FILE", UguiThemeFactory.GetNeutralButtonSprite(), BtnLoadColor, 19.5f);
            ui.PrimaryLabel = ui.PrimaryButton.GetComponentInChildren<TextMeshProUGUI>();
            ui.PrimaryLabel.enableAutoSizing = true;
            ui.PrimaryLabel.fontSizeMin = 14f;
            ui.PrimaryLabel.fontSizeMax = 19.5f;
            RectTransform pRt = ui.PrimaryButton.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(1f, 0.5f);
            pRt.anchorMax = new Vector2(1f, 0.5f);
            pRt.pivot = new Vector2(1f, 0.5f);
            pRt.sizeDelta = new Vector2(158f, 54f);
            pRt.anchoredPosition = new Vector2(-128f, 0f);

            ui.DeleteButton = UguiThemeFactory.CreateThemedButton("DeleteActionBtn", rt, "XÓA", UguiThemeFactory.GetNeutralButtonSprite(), BtnDeleteColor, 18f);
            ui.DeleteLabel = ui.DeleteButton.GetComponentInChildren<TextMeshProUGUI>();
            ui.DeleteLabel.enableAutoSizing = true;
            ui.DeleteLabel.fontSizeMin = 14f;
            ui.DeleteLabel.fontSizeMax = 18f;
            RectTransform dRt = ui.DeleteButton.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(1f, 0.5f);
            dRt.anchorMax = new Vector2(1f, 0.5f);
            dRt.pivot = new Vector2(1f, 0.5f);
            dRt.sizeDelta = new Vector2(86f, 54f);
            dRt.anchoredPosition = new Vector2(-14f, 0f);

            int capturedIdx = poolIdx;
            ui.PrimaryButton.onClick.AddListener(() => OnClickPrimaryBar(capturedIdx));
            ui.DeleteButton.onClick.AddListener(() => OnClickDeleteBar(capturedIdx));

            return ui;
        }

        private void OnClickSaveToNewSlot()
        {
            EnsureReferences();
            PlayClickSfx();
            if (sandboxController == null) return;

            string createdId = sandboxController.SaveToNewSlot();
            if (!string.IsNullOrEmpty(createdId))
            {
                _pendingConfirmSlotId = null;
                if (_statusFeedbackText != null)
                {
                    _statusFeedbackText.text = $"Đã tạo và lưu vào '{sandboxController.ActiveSlotName}'!";
                    _statusFeedbackText.color = UguiThemeFactory.HpGreen;
                }
                RefreshContents();
            }
        }

        private void OnClickPrimaryBar(int poolIdx)
        {
            EnsureReferences();
            PlayClickSfx();
            if (sandboxController == null || poolIdx < 0 || poolIdx >= _barPool.Count) return;
            string slotId = _barPool[poolIdx].BoundSlotId;
            if (string.IsNullOrEmpty(slotId)) return;

            if (_mode == ModalMode.Load)
            {
                if (sandboxController.LoadSaveSlot(slotId))
                {
                    Close();
                }
                else if (_statusFeedbackText != null)
                {
                    _statusFeedbackText.text = sandboxController.LastStatusMessage;
                    _statusFeedbackText.color = UguiThemeFactory.EnemyCrimson;
                }
            }
            else
            {
                // Save Mode: 2-click confirm to overwrite existing slot
                if (_pendingConfirmSlotId != slotId)
                {
                    _pendingConfirmSlotId = slotId;
                    if (_statusFeedbackText != null)
                    {
                        _statusFeedbackText.text = $"Bấm 'XÁC NHẬN GHI ĐÈ!' lần nữa để ghi đè lên '{slotId}'.";
                        _statusFeedbackText.color = UguiThemeFactory.EnergyGold;
                    }
                    RefreshContents();
                    return;
                }

                _pendingConfirmSlotId = null;
                if (sandboxController.OverwriteSaveSlot(slotId))
                {
                    if (_statusFeedbackText != null)
                    {
                        _statusFeedbackText.text = $"Đã ghi đè File Save '{sandboxController.ActiveSlotName}'!";
                        _statusFeedbackText.color = UguiThemeFactory.HpGreen;
                    }
                    RefreshContents();
                }
            }
        }

        private void OnClickDeleteBar(int poolIdx)
        {
            EnsureReferences();
            PlayClickSfx();
            if (sandboxController == null || poolIdx < 0 || poolIdx >= _barPool.Count) return;
            string slotId = _barPool[poolIdx].BoundSlotId;
            if (string.IsNullOrEmpty(slotId)) return;

            if (_pendingConfirmSlotId != slotId)
            {
                _pendingConfirmSlotId = slotId;
                if (_statusFeedbackText != null)
                {
                    _statusFeedbackText.text = $"Bấm 'XÓA THẬT?' lần nữa để xóa vĩnh viễn '{slotId}'.";
                    _statusFeedbackText.color = UguiThemeFactory.EnemyCrimson;
                }
                RefreshContents();
                return;
            }

            _pendingConfirmSlotId = null;
            sandboxController.DeleteSaveSlot(slotId);
            if (_statusFeedbackText != null)
            {
                _statusFeedbackText.text = $"Đã xóa File Save '{slotId}'.";
                _statusFeedbackText.color = UguiThemeFactory.AllyCyan;
            }
            RefreshContents();
        }

        private static string FormatDisplayTimestamp(string isoUtc)
        {
            if (string.IsNullOrWhiteSpace(isoUtc)) return "Chưa rõ thời gian";
            DateTime dt;
            if (DateTime.TryParse(isoUtc, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out dt))
            {
                return $"Lưu lúc: {dt.ToLocalTime():yyyy-MM-dd HH:mm}";
            }
            return $"Lưu lúc: {isoUtc}";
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
            colors.disabledColor = new Color(normalColor.r * 0.45f, normalColor.g * 0.45f, normalColor.b * 0.45f, 0.6f);
            button.colors = colors;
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
