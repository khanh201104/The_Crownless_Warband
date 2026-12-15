using System;
using System.Collections.Generic;
using CrownlessWarband.Core.Save;
using CrownlessWarband.Presentation.BattleView;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace CrownlessWarband.Presentation.UI
{
    public class MainMenuAndSettingsView : MonoBehaviour
    {
        private const string PrefSfxMuted = "CW_SfxMuted";
        private const string PrefSfxVolume = "CW_SfxVolume";
        private const string PrefBgmMuted = "CW_BgmMuted";
        private const string PrefBgmVolume = "CW_BgmVolume";
        private const string PrefDefaultSpeed = "CW_DefaultSpeed";
        private const string PrefFullscreen = "CW_Fullscreen";
        private const string PrefResIndex = "CW_ResIndex";
        private const string PrefAutoSaveEnabled = "CW_AutoSaveEnabled";
        private const string PrefAutoSaveMode = "CW_AutoSaveMode";

        [SerializeField] private BattleSandboxController sandboxController;

        [Header("Optional Main Menu Art Overrides (Auto-loaded from Resources/UI/MainMenu if null)")]
        [SerializeField] private Sprite backdropKeyArtSprite = null;
        [SerializeField] private Sprite brokenCrownCrestSprite = null;
        [SerializeField] private Sprite tacticalDividerSprite = null;
        [SerializeField] private Sprite cardFrameSprite = null;
        [SerializeField] private Sprite buttonFrameSprite = null;
        [SerializeField] private Sprite iconNewRunSprite = null;
        [SerializeField] private Sprite iconContinueSprite = null;
        [SerializeField] private Sprite iconSettingsSprite = null;
        [SerializeField] private Sprite iconQuitSprite = null;

        private static Sprite _cachedBackdropSprite;
        private static Sprite _cachedCrestSprite;
        private static Sprite _cachedDividerSprite;
        private static Sprite _cachedIconNewRunSprite;
        private static Sprite _cachedIconContinueSprite;
        private static Sprite _cachedIconSettingsSprite;
        private static Sprite _cachedIconQuitSprite;
        private static Sprite _cachedHorizontalGradientSprite;
        private static TMP_FontAsset _cachedPixelTitleFont;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCaches()
        {
            _cachedBackdropSprite = null;
            _cachedCrestSprite = null;
            _cachedDividerSprite = null;
            _cachedIconNewRunSprite = null;
            _cachedIconContinueSprite = null;
            _cachedIconSettingsSprite = null;
            _cachedIconQuitSprite = null;
            _cachedHorizontalGradientSprite = null;
            _cachedPixelTitleFont = null;
        }

        private struct AmbientEmber
        {
            public RectTransform Rt;
            public UnityEngine.UI.Image Img;
            public float BaseX;
            public float Y;
            public float SpeedY;
            public float SwayAmp;
            public float SwayFreq;
            public float Phase;
            public Color BaseColor;
        }

        private readonly AmbientEmber[] _embers = new AmbientEmber[22];
        private RectTransform _crestRect;
        private float _crestBaseY;
        private UnityEngine.UI.Image _continueIconImage;

        private Canvas _mainMenuCanvas;
        private Canvas _settingsCanvas;

        // Main Menu controls
        private UnityEngine.UI.Button _newRunButton;
        private UnityEngine.UI.Button _continueButton;
        private TextMeshProUGUI _continueLabel;
        private UnityEngine.UI.Button _openSettingsButton;
        private UnityEngine.UI.Button _quitButton;
        private TextMeshProUGUI _menuErrorText;

        // Settings controls
        private UnityEngine.UI.Button _sfxToggleButton;
        private TextMeshProUGUI _sfxToggleLabel;
        private UnityEngine.UI.Slider _sfxVolumeSlider;
        private TextMeshProUGUI _sfxVolumeValueText;
        private UnityEngine.UI.Button _bgmToggleButton;
        private TextMeshProUGUI _bgmToggleLabel;
        private UnityEngine.UI.Slider _bgmVolumeSlider;
        private TextMeshProUGUI _bgmVolumeValueText;
        private readonly UnityEngine.UI.Button[] _speedButtons = new UnityEngine.UI.Button[3];
        private UnityEngine.UI.Button _fullscreenToggleButton;
        private TextMeshProUGUI _fullscreenToggleLabel;
        private UnityEngine.UI.Button _res1080Button;
        private UnityEngine.UI.Button _res720Button;
        private UnityEngine.UI.Button _resetMetaButton;
        private TextMeshProUGUI _resetMetaLabel;
        private bool _resetMetaConfirmPending;
        private UnityEngine.UI.Button _autoSaveToggleButton;
        private TextMeshProUGUI _autoSaveToggleLabel;
        private readonly UnityEngine.UI.Button[] _autoSaveModeButtons = new UnityEngine.UI.Button[3];
        private UnityEngine.UI.Button _returnMainMenuButton;
        private UnityEngine.UI.Button _saveCloseButton;

        // Auto-save toast
        private Canvas _autoSaveToastCanvas;
        private CanvasGroup _autoSaveToastGroup;
        private TextMeshProUGUI _autoSaveToastText;
        private float _autoSaveToastTimer;
        private bool _autoSaveEventBound;

        // Cached state & settings
        private bool _isMuted;
        private float _sfxVolume = 0.50f;
        private bool _isBgmMuted;
        private float _bgmVolume = 0.30f;
        private PlaybackSpeedMode _defaultSpeed = PlaybackSpeedMode.Speed1x;
        private bool _isFullscreen = true;
        private int _resIndex;
        private bool _autoSaveEnabled = true;
        private AutoSaveFrequencyMode _autoSaveMode = AutoSaveFrequencyMode.EveryBattleAndEvent;

        private bool _isSettingsOpen;
        private bool _hasObservedScreenMode;
        private SandboxScreenMode _lastScreenMode;
        private bool _audioSynced;
        private bool _presenterSynced;
        private bool _autoSaveSynced;

        private static readonly Color BtnNewRunColor = Color.white;
        private static readonly Color BtnContinueColor = new Color(0.22f, 0.52f, 0.38f, 1f);
        private static readonly Color BtnSettingsColor = new Color(0.20f, 0.33f, 0.47f, 1f);
        private static readonly Color BtnQuitColor = new Color(0.60f, 0.24f, 0.22f, 1f);
        private static readonly Color BtnActiveColor = new Color(0.66f, 0.46f, 0.20f, 1f);
        private static readonly Color BtnUnselectedColor = new Color(0.32f, 0.26f, 0.22f, 0.98f);
        private static readonly Color BtnPositiveColor = new Color(0.24f, 0.54f, 0.38f, 1f);
        private static readonly Color BtnMutedColor = new Color(0.58f, 0.24f, 0.22f, 1f);
        private static readonly Color ErrorTextColor = new Color(1.00f, 0.48f, 0.36f, 1f);

        private void Awake()
        {
            EnsureSandboxController();
            LoadPreferences();
            BuildMainMenuCanvas();
            BuildSettingsCanvas();
            BuildAutoSaveToastCanvas();
            SyncSettingsModalControls();
        }

        private void Start()
        {
            EnsureSandboxController();
            ApplyPreferencesToServices();
            SyncScreenVisibility(true);
            SetSettingsOpen(false);
        }

        private void Update()
        {
            EnsureSandboxController();
            ApplyPreferencesToServices();

            if (sandboxController != null && sandboxController.IsDebugMode && _isSettingsOpen)
            {
                SetSettingsOpen(false);
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (_isSettingsOpen)
                {
                    CloseSettings();
                }
                else if (sandboxController != null &&
                         !sandboxController.IsDebugMode &&
                         !sandboxController.IsPolicyModalOpen &&
                         !sandboxController.IsFinalGameOverModalOpen &&
                         !sandboxController.IsSkillTreeModalOpen &&
                         !sandboxController.IsSaveSlotModalOpen &&
                         sandboxController.ScreenMode != SandboxScreenMode.MainMenu)
                {
                    OpenSettings();
                }
            }

            if (sandboxController != null)
            {
                sandboxController.IsSettingsOpen = _isSettingsOpen;
            }

            SyncScreenVisibility(false);

            if (_mainMenuCanvas != null && _mainMenuCanvas.gameObject.activeSelf)
            {
                UpdateMenuAmbience();
            }

            UpdateAutoSaveToast();
        }

        private void OnDestroy()
        {
            UnbindButton(_newRunButton);
            UnbindButton(_continueButton);
            UnbindButton(_openSettingsButton);
            UnbindButton(_quitButton);

            UnbindButton(_sfxToggleButton);
            if (_sfxVolumeSlider != null)
            {
                _sfxVolumeSlider.onValueChanged.RemoveAllListeners();
            }
            UnbindButton(_bgmToggleButton);
            if (_bgmVolumeSlider != null)
            {
                _bgmVolumeSlider.onValueChanged.RemoveAllListeners();
            }

            for (int i = 0; i < _speedButtons.Length; i++)
            {
                UnbindButton(_speedButtons[i]);
            }

            UnbindButton(_fullscreenToggleButton);
            UnbindButton(_res1080Button);
            UnbindButton(_res720Button);
            UnbindButton(_autoSaveToggleButton);
            for (int i = 0; i < _autoSaveModeButtons.Length; i++)
            {
                UnbindButton(_autoSaveModeButtons[i]);
            }
            UnbindButton(_resetMetaButton);
            UnbindButton(_returnMainMenuButton);
            UnbindButton(_saveCloseButton);

            if (sandboxController != null && _autoSaveEventBound)
            {
                sandboxController.OnAutoSaveTriggered -= HandleAutoSaveTriggered;
                _autoSaveEventBound = false;
            }

            if (_autoSaveToastCanvas != null)
            {
                Destroy(_autoSaveToastCanvas.gameObject);
                _autoSaveToastCanvas = null;
            }
            if (_settingsCanvas != null)
            {
                Destroy(_settingsCanvas.gameObject);
                _settingsCanvas = null;
            }
            if (_mainMenuCanvas != null)
            {
                Destroy(_mainMenuCanvas.gameObject);
                _mainMenuCanvas = null;
            }
        }

        public void OpenSettings()
        {
            EnsureSandboxController();
            PlayClickSfx();
            _resetMetaConfirmPending = false;
            SyncSettingsModalControls();
            UpdateReturnMenuButtonVisibility();
            SetSettingsOpen(true);
        }

        public void CloseSettings()
        {
            SavePreferences();
            PlayClickSfx();
            _resetMetaConfirmPending = false;
            SetSettingsOpen(false);
        }

        public void ToggleSettings()
        {
            if (_isSettingsOpen)
            {
                CloseSettings();
            }
            else
            {
                OpenSettings();
            }
        }

        public void RefreshMainMenuState()
        {
            if (_continueButton == null || _continueLabel == null) return;

            bool hasSave = sandboxController != null && sandboxController.HasAnySaveSlots();
            _continueButton.interactable = hasSave;
            _continueLabel.text = hasSave ? "TIẾP TỤC CHIẾN DỊCH" : "TIẾP TỤC (Chưa có File Save)";
            UnityEngine.UI.Image contBg = _continueButton.GetComponent<UnityEngine.UI.Image>();
            Sprite contSprite = hasSave
                ? UguiThemeFactory.GetRivetedWalnutButtonSprite()
                : UguiThemeFactory.GetRivetedMutedButtonSprite();
            if (contBg != null && contSprite != null)
            {
                contBg.sprite = contSprite;
                contBg.type = UnityEngine.UI.Image.Type.Sliced;
                contBg.pixelsPerUnitMultiplier = 1f;
            }
            if (_continueIconImage != null)
            {
                _continueIconImage.color = hasSave
                    ? Color.white
                    : new Color(0.55f, 0.55f, 0.55f, 0.50f);
            }

            if (_menuErrorText != null)
            {
                _menuErrorText.text = string.Empty;
                _menuErrorText.gameObject.SetActive(false);
            }
        }

        private void EnsureSandboxController()
        {
            if (sandboxController == null)
            {
                sandboxController = FindFirstObjectByType<BattleSandboxController>();
            }
        }

        private void LoadPreferences()
        {
            _isMuted = PlayerPrefs.GetInt(PrefSfxMuted, 0) != 0;
            _sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefSfxVolume, 0.50f));
            _isBgmMuted = PlayerPrefs.GetInt(PrefBgmMuted, 0) != 0;
            _bgmVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefBgmVolume, 0.30f));

            int speedRaw = PlayerPrefs.GetInt(PrefDefaultSpeed, 0);
            if (speedRaw < (int)PlaybackSpeedMode.Speed1x || speedRaw > (int)PlaybackSpeedMode.Speed4x)
            {
                speedRaw = (int)PlaybackSpeedMode.Speed1x;
            }
            _defaultSpeed = (PlaybackSpeedMode)speedRaw;

            _isFullscreen = PlayerPrefs.GetInt(PrefFullscreen, 1) != 0;
            _resIndex = PlayerPrefs.GetInt(PrefResIndex, 0) == 1 ? 1 : 0;
            _autoSaveEnabled = PlayerPrefs.GetInt(PrefAutoSaveEnabled, 1) != 0;
            int autoModeRaw = PlayerPrefs.GetInt(PrefAutoSaveMode, (int)AutoSaveFrequencyMode.EveryBattleAndEvent);
            if (autoModeRaw < 0 || autoModeRaw > (int)AutoSaveFrequencyMode.Periodic3Min)
            {
                autoModeRaw = (int)AutoSaveFrequencyMode.EveryBattleAndEvent;
            }
            _autoSaveMode = (AutoSaveFrequencyMode)autoModeRaw;
        }

        private void SavePreferences()
        {
            PlayerPrefs.SetInt(PrefSfxMuted, _isMuted ? 1 : 0);
            PlayerPrefs.SetFloat(PrefSfxVolume, _sfxVolume);
            PlayerPrefs.SetInt(PrefBgmMuted, _isBgmMuted ? 1 : 0);
            PlayerPrefs.SetFloat(PrefBgmVolume, _bgmVolume);
            PlayerPrefs.SetInt(PrefDefaultSpeed, (int)_defaultSpeed);
            PlayerPrefs.SetInt(PrefFullscreen, _isFullscreen ? 1 : 0);
            PlayerPrefs.SetInt(PrefResIndex, _resIndex);
            PlayerPrefs.SetInt(PrefAutoSaveEnabled, _autoSaveEnabled ? 1 : 0);
            PlayerPrefs.SetInt(PrefAutoSaveMode, (int)_autoSaveMode);
            PlayerPrefs.Save();
        }

        private void ApplyPreferencesToServices()
        {
            if (sandboxController == null) return;

            if (!_autoSaveEventBound)
            {
                sandboxController.OnAutoSaveTriggered += HandleAutoSaveTriggered;
                _autoSaveEventBound = true;
            }

            if (!_autoSaveSynced)
            {
                sandboxController.AutoSaveEnabled = _autoSaveEnabled;
                sandboxController.AutoSaveFrequency = _autoSaveMode;
                _autoSaveSynced = true;
            }

            if (!_audioSynced && sandboxController.AudioManager != null)
            {
                sandboxController.AudioManager.IsMuted = _isMuted;
                sandboxController.AudioManager.MasterVolume = _sfxVolume;
                sandboxController.AudioManager.IsBgmMuted = _isBgmMuted;
                sandboxController.AudioManager.BgmVolume = _bgmVolume;
                sandboxController.AudioManager.ApplyBgmSettings();
                _audioSynced = true;
            }

            if (!_presenterSynced && sandboxController.EventPresenter != null)
            {
                sandboxController.EventPresenter.SpeedMode = _defaultSpeed;
                _presenterSynced = true;
            }
        }

        private void SyncScreenVisibility(bool force)
        {
            if (_mainMenuCanvas == null) return;

            bool hasController = sandboxController != null;
            SandboxScreenMode currentMode = hasController ? sandboxController.ScreenMode : SandboxScreenMode.MainMenu;
            bool showMainMenu = hasController && currentMode == SandboxScreenMode.MainMenu;

            if (_mainMenuCanvas.gameObject.activeSelf != showMainMenu)
            {
                _mainMenuCanvas.gameObject.SetActive(showMainMenu);
            }

            bool modeChanged = !_hasObservedScreenMode || currentMode != _lastScreenMode;
            if (force || modeChanged)
            {
                _hasObservedScreenMode = true;
                _lastScreenMode = currentMode;

                if (showMainMenu)
                {
                    RefreshMainMenuState();
                }

                if (_isSettingsOpen)
                {
                    UpdateReturnMenuButtonVisibility();
                }
            }
        }

        private void SetSettingsOpen(bool open)
        {
            _isSettingsOpen = open;
            if (_settingsCanvas != null && _settingsCanvas.gameObject.activeSelf != open)
            {
                _settingsCanvas.gameObject.SetActive(open);
            }

            if (sandboxController != null)
            {
                sandboxController.IsSettingsOpen = open;
            }
        }

        private void UpdateReturnMenuButtonVisibility()
        {
            bool showReturn = sandboxController != null && sandboxController.ScreenMode != SandboxScreenMode.MainMenu;
            if (_returnMainMenuButton != null)
            {
                _returnMainMenuButton.gameObject.SetActive(showReturn);
                RectTransform returnRt = _returnMainMenuButton.GetComponent<RectTransform>();
                returnRt.anchorMin = new Vector2(0f, 0f);
                returnRt.anchorMax = new Vector2(0.48f, 1f);
                returnRt.offsetMin = Vector2.zero;
                returnRt.offsetMax = Vector2.zero;
            }

            if (_saveCloseButton != null)
            {
                RectTransform saveRt = _saveCloseButton.GetComponent<RectTransform>();
                saveRt.anchorMin = new Vector2(showReturn ? 0.52f : 0.26f, 0f);
                saveRt.anchorMax = new Vector2(showReturn ? 1f : 0.74f, 1f);
                saveRt.offsetMin = Vector2.zero;
                saveRt.offsetMax = Vector2.zero;
            }
        }

        private void BuildMainMenuCanvas()
        {
            _mainMenuCanvas = UguiThemeFactory.CreateOverlayCanvas("MainMenuCanvas", 20);
            RectTransform canvasRt = _mainMenuCanvas.GetComponent<RectTransform>();

            // Full-Screen Key Art Backdrop
            UnityEngine.UI.Image backdrop = UguiThemeFactory.CreatePanel(
                "Backdrop",
                canvasRt,
                new Color(0.05f, 0.07f, 0.11f, 1f),
                false);
            StretchFull(backdrop.rectTransform);

            Sprite backdropSprite = LoadMenuSprite(
                backdropKeyArtSprite,
                ref _cachedBackdropSprite,
                "UI/MainMenu/Menu_KeyArt_Backdrop",
                new Vector2(0.5f, 0.5f));
            if (backdropSprite != null)
            {
                backdrop.sprite = backdropSprite;
                backdrop.type = UnityEngine.UI.Image.Type.Simple;
                backdrop.color = Color.white;
            }

            // Subtle Horizontal Fade Gradient Scrim behind left-docked Menu Card
            UnityEngine.UI.Image leftScrim = UguiThemeFactory.CreatePanel(
                "LeftAtmosphereScrim",
                backdrop.rectTransform,
                new Color(0.05f, 0.08f, 0.14f, 0.36f),
                false);
            leftScrim.sprite = GetHorizontalFadeGradientSprite();
            leftScrim.type = UnityEngine.UI.Image.Type.Simple;
            leftScrim.raycastTarget = false;
            leftScrim.rectTransform.anchorMin = new Vector2(0f, 0f);
            leftScrim.rectTransform.anchorMax = new Vector2(0.48f, 1f);
            leftScrim.rectTransform.offsetMin = Vector2.zero;
            leftScrim.rectTransform.offsetMax = Vector2.zero;

            // Zero-GC Ambient Embers Layer behind MenuCard
            BuildAmbientEmbersLayer(backdrop.rectTransform);

            // Expanded Full-Height Pixel-2D Tactical Modal Card stretching from top header edge down to right above footer
            Sprite cardSprite = cardFrameSprite;
            if (cardSprite == null)
            {
                Texture2D cardFrameTex = Resources.Load<Texture2D>("UI/MainMenu/Menu_CardFrame");
                if (cardFrameTex != null && cardFrameTex.width > 0 && cardFrameTex.height > 0)
                {
                    cardFrameTex.filterMode = FilterMode.Point;
                    cardFrameTex.wrapMode = TextureWrapMode.Clamp;
                    cardSprite = Sprite.Create(
                        cardFrameTex,
                        new Rect(0f, 0f, cardFrameTex.width, cardFrameTex.height),
                        new Vector2(0.5f, 0.5f),
                        100f,
                        0u,
                        SpriteMeshType.FullRect,
                        new Vector4(32f, 32f, 32f, 32f));
                    cardSprite.name = "MenuCardFrame_PixelSprite";
                }
                else
                {
                    cardSprite = UguiThemeFactory.GetModalFrameSprite();
                }
            }
            UnityEngine.UI.Image card = UguiThemeFactory.CreateThemedPanel(
                "MenuCard",
                backdrop.rectTransform,
                cardSprite,
                Color.white,
                true);
            card.raycastTarget = true;
            RectTransform cardRt = card.rectTransform;
            cardRt.anchorMin = new Vector2(0f, 0f);
            cardRt.anchorMax = new Vector2(0f, 1f);
            cardRt.pivot = new Vector2(0f, 0.5f);
            cardRt.offsetMin = new Vector2(44f, 56f);
            cardRt.offsetMax = new Vector2(624f, -18f);

            const float cardPadX = 54f;

            // 1. Broken Crown Crest Emblem (156 x 156 centered top)
            _crestRect = null;
            _crestBaseY = -42f;
            Sprite crestSprite = LoadMenuSprite(
                brokenCrownCrestSprite,
                ref _cachedCrestSprite,
                "UI/MainMenu/Menu_BrokenCrown_Crest",
                new Vector2(0.5f, 0.5f));
            if (crestSprite != null)
            {
                RectTransform crestRt = UguiThemeFactory.CreateRect("CrestEmblem", cardRt);
                UnityEngine.UI.Image crestImg = crestRt.gameObject.AddComponent<UnityEngine.UI.Image>();
                crestImg.sprite = crestSprite;
                crestImg.preserveAspect = true;
                crestImg.raycastTarget = false;
                crestRt.anchorMin = new Vector2(0.5f, 1f);
                crestRt.anchorMax = new Vector2(0.5f, 1f);
                crestRt.pivot = new Vector2(0.5f, 1f);
                crestRt.sizeDelta = new Vector2(156f, 156f);
                crestRt.anchoredPosition = new Vector2(0f, _crestBaseY);
                _crestRect = crestRt;
            }

            // 2. Hand-Painted Sculpted Title Logo ("THE CROWNLESS WARBAND")
            Texture2D titleLogoTex = Resources.Load<Texture2D>("UI/MainMenu/Menu_TitleLogo");
            if (titleLogoTex != null)
            {
                titleLogoTex.filterMode = FilterMode.Point;
                Sprite logoSprite = Sprite.Create(
                    titleLogoTex,
                    new Rect(0f, 0f, titleLogoTex.width, titleLogoTex.height),
                    new Vector2(0.5f, 0.5f),
                    100f);
                UnityEngine.UI.Image logoImg = UguiThemeFactory.CreatePanel("TitleLogo", cardRt, Color.white, false);
                logoImg.sprite = logoSprite;
                logoImg.preserveAspect = true;
                logoImg.raycastTarget = false;
                SetAnchoredTopBox(logoImg.rectTransform, 186f, 132f, cardPadX - 18f);
            }
            else
            {
                TextMeshProUGUI titleText = UguiThemeFactory.CreateTmpText(
                    "Title",
                    cardRt,
                    "THE CROWNLESS\nWARBAND",
                    42f,
                    Color.white,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                titleText.enableAutoSizing = true;
                titleText.fontSizeMin = 28f;
                titleText.fontSizeMax = 44f;
                titleText.lineSpacing = -4f;
                titleText.characterSpacing = 2.4f;
                UguiThemeFactory.ApplyTitleGradient(
                    titleText,
                    new Color(1.00f, 0.94f, 0.65f, 1f),
                    new Color(0.92f, 0.54f, 0.04f, 1f));
                SetAnchoredTopBox(titleText.rectTransform, 200f, 94f, cardPadX);
            }

            // 3. Ornate Tactical Divider
            Sprite dividerSprite = LoadMenuSprite(
                tacticalDividerSprite,
                ref _cachedDividerSprite,
                "UI/MainMenu/Menu_TacticalDivider",
                new Vector2(0.5f, 0.5f));
            if (dividerSprite != null)
            {
                RectTransform divRt = UguiThemeFactory.CreateRect("HeaderDivider", cardRt);
                UnityEngine.UI.Image divImg = divRt.gameObject.AddComponent<UnityEngine.UI.Image>();
                divImg.sprite = dividerSprite;
                divImg.preserveAspect = true;
                divImg.color = Color.white;
                divImg.raycastTarget = false;
                SetAnchoredTopBox(divRt, 324f, 36f, cardPadX);
            }
            else
            {
                UnityEngine.UI.Image divider = UguiThemeFactory.CreatePanel(
                    "HeaderDivider",
                    cardRt,
                    new Color(0.98f, 0.78f, 0.18f, 0.45f),
                    false);
                divider.raycastTarget = false;
                SetAnchoredTopBox(divider.rectTransform, 341f, 2f, cardPadX);
            }

            // Load unified Pixel-2D Riveted Button Sprites & 4 PNG Icons
            Sprite goldBtnSprite = UguiThemeFactory.GetGoldButtonSprite();
            Sprite walnutBtnSprite = UguiThemeFactory.GetRivetedWalnutButtonSprite();
            Sprite dangerBtnSprite = UguiThemeFactory.GetRivetedDangerButtonSprite();
            Sprite iconNewRun = LoadMenuSprite(iconNewRunSprite, ref _cachedIconNewRunSprite, "UI/MainMenu/Icon_NewRun", new Vector2(0.5f, 0.5f));
            Sprite iconContinue = LoadMenuSprite(iconContinueSprite, ref _cachedIconContinueSprite, "UI/MainMenu/Icon_Continue", new Vector2(0.5f, 0.5f));
            Sprite iconSettings = LoadMenuSprite(iconSettingsSprite, ref _cachedIconSettingsSprite, "UI/MainMenu/Icon_Settings", new Vector2(0.5f, 0.5f));
            Sprite iconQuit = LoadMenuSprite(iconQuitSprite, ref _cachedIconQuitSprite, "UI/MainMenu/Icon_Quit", new Vector2(0.5f, 0.5f));

            // 4. Primary Action: CHƠI MỚI
            _newRunButton = UguiThemeFactory.CreateThemedButton(
                "NewRunButton",
                cardRt,
                "CHƠI MỚI",
                goldBtnSprite,
                Color.white,
                22f);
            StyleOrnateMenuButton(
                _newRunButton,
                goldBtnSprite,
                iconNewRun,
                40f,
                1.0f,
                Color.white,
                new Color(0.58f, 0.40f, 0.08f, 1f),
                UguiThemeFactory.AccentGold,
                UguiThemeFactory.AccentGold);
            SetAnchoredTopBox(_newRunButton.GetComponent<RectTransform>(), 396f, 86f, cardPadX);
            _newRunButton.onClick.AddListener(OnClickNewRun);

            // 5. Secondary Action: TIẾP TỤC CHIẾN DỊCH (Đồng bộ viền đinh tán + Nâu Đồng Ấm)
            _continueButton = UguiThemeFactory.CreateThemedButton(
                "ContinueButton",
                cardRt,
                "TIẾP TỤC CHIẾN DỊCH",
                walnutBtnSprite,
                Color.white,
                22f);
            _continueIconImage = StyleOrnateMenuButton(
                _continueButton,
                walnutBtnSprite,
                iconContinue,
                40f,
                0.8f,
                Color.white,
                UguiThemeFactory.CardBgWalnut,
                UguiThemeFactory.BorderBronze,
                UguiThemeFactory.AccentGold);
            _continueLabel = _continueButton.GetComponentInChildren<TextMeshProUGUI>();
            if (_continueLabel != null)
            {
                _continueLabel.enableAutoSizing = true;
                _continueLabel.fontSizeMin = 14f;
                _continueLabel.fontSizeMax = 21f;
            }
            SetAnchoredTopBox(_continueButton.GetComponent<RectTransform>(), 498f, 86f, cardPadX);
            _continueButton.onClick.AddListener(OnClickContinue);

            // 6. Utility Action: CÀI ĐẶT (Đồng bộ viền đinh tán + Nâu Đồng Ấm)
            _openSettingsButton = UguiThemeFactory.CreateThemedButton(
                "SettingsButton",
                cardRt,
                "CÀI ĐẶT HỆ THỐNG",
                walnutBtnSprite,
                Color.white,
                21f);
            StyleOrnateMenuButton(
                _openSettingsButton,
                walnutBtnSprite,
                iconSettings,
                38f,
                0.8f,
                Color.white,
                UguiThemeFactory.CardBgWalnut,
                UguiThemeFactory.BorderBronze,
                UguiThemeFactory.StatSandGold);
            SetAnchoredTopBox(_openSettingsButton.GetComponent<RectTransform>(), 600f, 86f, cardPadX);
            _openSettingsButton.onClick.AddListener(OpenSettings);

            // 7. Exit Action: THOÁT GAME (Đồng bộ viền đinh tán + Đỏ Rượu Cảnh Báo)
            _quitButton = UguiThemeFactory.CreateThemedButton(
                "QuitButton",
                cardRt,
                "THOÁT GAME",
                dangerBtnSprite,
                Color.white,
                21f);
            StyleOrnateMenuButton(
                _quitButton,
                dangerBtnSprite,
                iconQuit,
                38f,
                1.0f,
                Color.white,
                new Color(0.17f, 0.09f, 0.11f, 0.95f),
                new Color(0.84f, 0.34f, 0.32f, 0.78f),
                UguiThemeFactory.EnemyCrimson);
            SetAnchoredTopBox(_quitButton.GetComponent<RectTransform>(), 702f, 86f, cardPadX);
            _quitButton.onClick.AddListener(OnClickQuit);

            // Inline error feedback message
            _menuErrorText = UguiThemeFactory.CreateTmpText(
                "MenuErrorText",
                cardRt,
                string.Empty,
                14f,
                ErrorTextColor,
                TextAnchor.MiddleCenter,
                FontStyle.Normal);
            SetAnchoredTopBox(_menuErrorText.rectTransform, 808f, 26f, cardPadX);
            _menuErrorText.gameObject.SetActive(false);

            // Full-Width Bottom Footer Bar (Unified Pixel-2D Theme)
            UnityEngine.UI.Image footerBar = UguiThemeFactory.CreateThemedPanel(
                "BottomFooterBar",
                backdrop.rectTransform,
                UguiThemeFactory.GetFooterBarSprite(),
                Color.white,
                true);
            footerBar.raycastTarget = false;
            RectTransform footerRt = footerBar.rectTransform;
            footerRt.anchorMin = new Vector2(0f, 0f);
            footerRt.anchorMax = new Vector2(1f, 0f);
            footerRt.pivot = new Vector2(0.5f, 0f);
            footerRt.sizeDelta = new Vector2(0f, 50f);
            footerRt.anchoredPosition = Vector2.zero;
        }

        private void BuildSettingsCanvas()
        {
            _settingsCanvas = UguiThemeFactory.CreateOverlayCanvas("SettingsCanvas", 50);
            RectTransform canvasRt = _settingsCanvas.GetComponent<RectTransform>();

            // Dimmed click-blocking backdrop
            UnityEngine.UI.Image dimmer = UguiThemeFactory.CreatePanel(
                "DimmerBackdrop",
                canvasRt,
                new Color(0f, 0f, 0f, 0.72f),
                false);
            dimmer.raycastTarget = true;
            StretchFull(dimmer.rectTransform);

            // Centered Unified Pixel-2D Modal (740 x 910)
            UnityEngine.UI.Image modal = UguiThemeFactory.CreateThemedPanel(
                "SettingsModal",
                dimmer.rectTransform,
                UguiThemeFactory.GetModalFrameSprite(),
                Color.white,
                true);
            modal.raycastTarget = true;
            RectTransform modalRt = modal.rectTransform;
            modalRt.anchorMin = new Vector2(0.5f, 0.5f);
            modalRt.anchorMax = new Vector2(0.5f, 0.5f);
            modalRt.pivot = new Vector2(0.5f, 0.5f);
            modalRt.sizeDelta = new Vector2(740f, 910f);
            modalRt.anchoredPosition = Vector2.zero;

            const float padX = 52f;

            TextMeshProUGUI header = UguiThemeFactory.CreateTmpText(
                "Header",
                modalRt,
                "CÀI ĐẶT HỆ THỐNG",
                28f,
                Color.white,
                TextAnchor.MiddleCenter,
                FontStyle.Normal);
            UguiThemeFactory.ApplyTitleGradient(
                header,
                new Color(1.00f, 0.94f, 0.65f, 1f),
                new Color(0.92f, 0.54f, 0.04f, 1f));
            SetAnchoredTopBox(header.rectTransform, 38f, 40f, padX);

            UnityEngine.UI.Image headerLine = UguiThemeFactory.CreatePanel(
                "HeaderDivider",
                modalRt,
                new Color(0.98f, 0.78f, 0.18f, 0.40f),
                false);
            headerLine.raycastTarget = false;
            SetAnchoredTopBox(headerLine.rectTransform, 86f, 2f, padX);

            // Section 1: Audio (SFX + BGM)
            TextMeshProUGUI audioSection = UguiThemeFactory.CreateTmpText(
                "SfxSectionTitle",
                modalRt,
                "1. ÂM THANH",
                14f,
                UguiThemeFactory.AllyCyan,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            SetAnchoredTopBox(audioSection.rectTransform, 104f, 24f, padX);

            RectTransform sfxRow = UguiThemeFactory.CreateRect("SfxVolumeRow", modalRt);
            SetAnchoredTopBox(sfxRow, 134f, 46f, padX);

            TextMeshProUGUI sfxLabel = UguiThemeFactory.CreateTmpText(
                "SfxLabel",
                sfxRow,
                "Hiệu ứng (SFX)",
                16f,
                UguiThemeFactory.TextPrimary,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            SetLeftAnchoredBox(sfxLabel.rectTransform, 0f, 168f, 44f);

            _sfxVolumeSlider = UguiThemeFactory.CreateSlider("SfxVolumeSlider", sfxRow, 0f, 1f, _sfxVolume);
            RectTransform sliderRt = _sfxVolumeSlider.GetComponent<RectTransform>();
            sliderRt.anchorMin = new Vector2(0f, 0.5f);
            sliderRt.anchorMax = new Vector2(1f, 0.5f);
            sliderRt.pivot = new Vector2(0.5f, 0.5f);
            sliderRt.offsetMin = new Vector2(174f, -14f);
            sliderRt.offsetMax = new Vector2(-158f, 14f);
            _sfxVolumeSlider.onValueChanged.AddListener(OnVolumeSliderChanged);

            _sfxVolumeValueText = UguiThemeFactory.CreateTmpText(
                "VolumePercentText",
                sfxRow,
                "50%",
                15f,
                UguiThemeFactory.EnergyGold,
                TextAnchor.MiddleRight,
                FontStyle.Normal);
            SetRightAnchoredBox(_sfxVolumeValueText.rectTransform, 94f, 54f, 40f);

            _sfxToggleButton = UguiThemeFactory.CreateThemedButton(
                "SfxToggleButton",
                sfxRow,
                "BẬT",
                UguiThemeFactory.GetNeutralButtonSprite(),
                BtnPositiveColor,
                15f);
            _sfxToggleLabel = _sfxToggleButton.GetComponentInChildren<TextMeshProUGUI>();
            SetRightAnchoredBox(_sfxToggleButton.GetComponent<RectTransform>(), 0f, 86f, 42f);
            _sfxToggleButton.onClick.AddListener(OnClickToggleSfx);

            RectTransform bgmRow = UguiThemeFactory.CreateRect("BgmVolumeRow", modalRt);
            SetAnchoredTopBox(bgmRow, 188f, 46f, padX);

            TextMeshProUGUI bgmLabel = UguiThemeFactory.CreateTmpText(
                "BgmLabel",
                bgmRow,
                "Nhạc nền (BGM)",
                16f,
                UguiThemeFactory.TextPrimary,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            SetLeftAnchoredBox(bgmLabel.rectTransform, 0f, 168f, 44f);

            _bgmVolumeSlider = UguiThemeFactory.CreateSlider("BgmVolumeSlider", bgmRow, 0f, 1f, _bgmVolume);
            RectTransform bgmSliderRt = _bgmVolumeSlider.GetComponent<RectTransform>();
            bgmSliderRt.anchorMin = new Vector2(0f, 0.5f);
            bgmSliderRt.anchorMax = new Vector2(1f, 0.5f);
            bgmSliderRt.pivot = new Vector2(0.5f, 0.5f);
            bgmSliderRt.offsetMin = new Vector2(174f, -14f);
            bgmSliderRt.offsetMax = new Vector2(-158f, 14f);
            _bgmVolumeSlider.onValueChanged.AddListener(OnBgmVolumeSliderChanged);

            _bgmVolumeValueText = UguiThemeFactory.CreateTmpText(
                "BgmPercentText",
                bgmRow,
                "50%",
                15f,
                UguiThemeFactory.EnergyGold,
                TextAnchor.MiddleRight,
                FontStyle.Normal);
            SetRightAnchoredBox(_bgmVolumeValueText.rectTransform, 94f, 54f, 40f);

            _bgmToggleButton = UguiThemeFactory.CreateThemedButton(
                "BgmToggleButton",
                bgmRow,
                "BẬT",
                UguiThemeFactory.GetNeutralButtonSprite(),
                BtnPositiveColor,
                15f);
            _bgmToggleLabel = _bgmToggleButton.GetComponentInChildren<TextMeshProUGUI>();
            SetRightAnchoredBox(_bgmToggleButton.GetComponent<RectTransform>(), 0f, 86f, 42f);
            _bgmToggleButton.onClick.AddListener(OnClickToggleBgm);

            // Section 2: Default Combat Playback Speed
            TextMeshProUGUI speedSection = UguiThemeFactory.CreateTmpText(
                "SpeedSectionTitle",
                modalRt,
                "2. TỐC ĐỘ DIỄN HOẠT MẶC ĐỊNH",
                14f,
                UguiThemeFactory.AllyCyan,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            SetAnchoredTopBox(speedSection.rectTransform, 252f, 24f, padX);

            RectTransform speedRow = UguiThemeFactory.CreateRect("SpeedButtonsRow", modalRt);
            SetAnchoredTopBox(speedRow, 282f, 54f, padX);

            string[] speedLabels = new string[] { "1x", "2x", "4x" };
            for (int i = 0; i < 3; i++)
            {
                int capturedIndex = i;
                UnityEngine.UI.Button speedBtn = UguiThemeFactory.CreateTmpButton(
                    $"Speed_{speedLabels[i]}",
                    speedRow,
                    speedLabels[i],
                    BtnUnselectedColor,
                    17f);
                RectTransform btnRt = speedBtn.GetComponent<RectTransform>();
                float minX = i / 3f;
                float maxX = (i + 1) / 3f;
                btnRt.anchorMin = new Vector2(minX, 0f);
                btnRt.anchorMax = new Vector2(maxX, 1f);
                btnRt.offsetMin = new Vector2(i == 0 ? 0f : 6f, 0f);
                btnRt.offsetMax = new Vector2(i == 2 ? 0f : -6f, 0f);

                speedBtn.onClick.AddListener(() => OnClickSpeedPreset((PlaybackSpeedMode)capturedIndex));
                _speedButtons[i] = speedBtn;
            }

            // Section 3: Display
            TextMeshProUGUI displaySection = UguiThemeFactory.CreateTmpText(
                "DisplaySectionTitle",
                modalRt,
                "3. HIỂN THỊ",
                14f,
                UguiThemeFactory.AllyCyan,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            SetAnchoredTopBox(displaySection.rectTransform, 354f, 24f, padX);

            _fullscreenToggleButton = UguiThemeFactory.CreateTmpButton(
                "FullscreenToggleButton",
                modalRt,
                "Toàn màn hình",
                BtnUnselectedColor,
                16f);
            _fullscreenToggleLabel = _fullscreenToggleButton.GetComponentInChildren<TextMeshProUGUI>();
            SetAnchoredTopBox(_fullscreenToggleButton.GetComponent<RectTransform>(), 384f, 52f, padX);
            _fullscreenToggleButton.onClick.AddListener(OnClickToggleFullscreen);

            RectTransform resRow = UguiThemeFactory.CreateRect("ResolutionRow", modalRt);
            SetAnchoredTopBox(resRow, 448f, 52f, padX);

            _res1080Button = UguiThemeFactory.CreateTmpButton("Res1080Button", resRow, "1920 x 1080", BtnUnselectedColor, 16f);
            RectTransform res1080Rt = _res1080Button.GetComponent<RectTransform>();
            res1080Rt.anchorMin = new Vector2(0f, 0f);
            res1080Rt.anchorMax = new Vector2(0.5f, 1f);
            res1080Rt.offsetMin = Vector2.zero;
            res1080Rt.offsetMax = new Vector2(-6f, 0f);
            _res1080Button.onClick.AddListener(() => OnClickResolution(0));

            _res720Button = UguiThemeFactory.CreateTmpButton("Res720Button", resRow, "1280 x 720", BtnUnselectedColor, 16f);
            RectTransform res720Rt = _res720Button.GetComponent<RectTransform>();
            res720Rt.anchorMin = new Vector2(0.5f, 0f);
            res720Rt.anchorMax = new Vector2(1f, 1f);
            res720Rt.offsetMin = new Vector2(6f, 0f);
            res720Rt.offsetMax = Vector2.zero;
            _res720Button.onClick.AddListener(() => OnClickResolution(1));

            // Section 4: Auto-Save & Data Storage
            TextMeshProUGUI metaSection = UguiThemeFactory.CreateTmpText(
                "MetaSectionTitle",
                modalRt,
                "4. TỰ ĐỘNG LƯU & DỮ LIỆU LƯU TRỮ",
                14f,
                UguiThemeFactory.AllyCyan,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            SetAnchoredTopBox(metaSection.rectTransform, 518f, 24f, padX);

            RectTransform autoSaveRow = UguiThemeFactory.CreateRect("AutoSaveToggleRow", modalRt);
            SetAnchoredTopBox(autoSaveRow, 548f, 44f, padX);

            TextMeshProUGUI autoSaveLabel = UguiThemeFactory.CreateTmpText(
                "AutoSaveLabel",
                autoSaveRow,
                "Tự động lưu riêng (Tối đa 3 bản xoay vòng)",
                15.5f,
                UguiThemeFactory.TextPrimary,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            SetLeftAnchoredBox(autoSaveLabel.rectTransform, 0f, 480f, 42f);

            _autoSaveToggleButton = UguiThemeFactory.CreateThemedButton(
                "AutoSaveToggleButton",
                autoSaveRow,
                "BẬT",
                UguiThemeFactory.GetNeutralButtonSprite(),
                BtnPositiveColor,
                15f);
            _autoSaveToggleLabel = _autoSaveToggleButton.GetComponentInChildren<TextMeshProUGUI>();
            SetRightAnchoredBox(_autoSaveToggleButton.GetComponent<RectTransform>(), 0f, 110f, 42f);
            _autoSaveToggleButton.onClick.AddListener(OnClickToggleAutoSave);

            RectTransform autoModeRow = UguiThemeFactory.CreateRect("AutoSaveModeRow", modalRt);
            SetAnchoredTopBox(autoModeRow, 600f, 48f, padX);

            string[] autoModeLabels = new string[] { "Mỗi trận & sự kiện", "Boss & Trại", "Định kỳ (3p)" };
            for (int i = 0; i < 3; i++)
            {
                int capturedMode = i;
                UnityEngine.UI.Button modeBtn = UguiThemeFactory.CreateTmpButton(
                    $"AutoSaveMode_{i}",
                    autoModeRow,
                    autoModeLabels[i],
                    BtnUnselectedColor,
                    14.5f);
                RectTransform btnRt = modeBtn.GetComponent<RectTransform>();
                float minX = i / 3f;
                float maxX = (i + 1) / 3f;
                btnRt.anchorMin = new Vector2(minX, 0f);
                btnRt.anchorMax = new Vector2(maxX, 1f);
                btnRt.offsetMin = new Vector2(i == 0 ? 0f : 6f, 0f);
                btnRt.offsetMax = new Vector2(i == 2 ? 0f : -6f, 0f);
                modeBtn.onClick.AddListener(() => OnClickAutoSaveMode((AutoSaveFrequencyMode)capturedMode));
                _autoSaveModeButtons[i] = modeBtn;
            }

            RectTransform metaRow = UguiThemeFactory.CreateRect("MetaDangerRow", modalRt);
            SetAnchoredTopBox(metaRow, 668f, 54f, padX);

            _resetMetaButton = UguiThemeFactory.CreateTmpButton(
                "ResetMetaButton",
                metaRow,
                "Xóa Dữ Liệu Tiến Trình",
                BtnQuitColor,
                15f);
            _resetMetaLabel = _resetMetaButton.GetComponentInChildren<TextMeshProUGUI>();
            SetLeftAnchoredBox(_resetMetaButton.GetComponent<RectTransform>(), 0f, 330f, 52f);
            _resetMetaButton.onClick.AddListener(OnClickResetMetaSave);

            TextMeshProUGUI metaHint = UguiThemeFactory.CreateTmpText(
                "MetaDangerHint",
                metaRow,
                "Cẩn trọng: Sẽ xóa toàn bộ Cây Kỹ Năng và File Save.",
                13.5f,
                UguiThemeFactory.TextMuted,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            SetRightAnchoredBox(metaHint.rectTransform, 0f, 290f, 52f);

            // Bottom Action Row
            UnityEngine.UI.Image footerLine = UguiThemeFactory.CreatePanel(
                "FooterDivider",
                modalRt,
                new Color(1f, 1f, 1f, 0.22f),
                false);
            footerLine.raycastTarget = false;
            SetAnchoredBottomBox(footerLine.rectTransform, 120f, 2f, padX);

            RectTransform bottomRow = UguiThemeFactory.CreateRect("BottomActionsRow", modalRt);
            SetAnchoredBottomBox(bottomRow, 36f, 66f, padX);

            _returnMainMenuButton = UguiThemeFactory.CreateThemedButton(
                "ReturnMainMenuButton",
                bottomRow,
                "Quay về Main Menu",
                UguiThemeFactory.GetNeutralButtonSprite(),
                BtnQuitColor,
                16.5f);
            RectTransform returnRt = _returnMainMenuButton.GetComponent<RectTransform>();
            returnRt.anchorMin = new Vector2(0f, 0f);
            returnRt.anchorMax = new Vector2(0.48f, 1f);
            returnRt.offsetMin = Vector2.zero;
            returnRt.offsetMax = Vector2.zero;
            _returnMainMenuButton.onClick.AddListener(OnClickReturnToMainMenu);

            _saveCloseButton = UguiThemeFactory.CreateThemedButton(
                "SaveCloseButton",
                bottomRow,
                "Lưu & Đóng",
                UguiThemeFactory.GetGoldButtonSprite(),
                Color.white,
                18.5f);
            RectTransform saveCloseRt = _saveCloseButton.GetComponent<RectTransform>();
            saveCloseRt.anchorMin = new Vector2(0.52f, 0f);
            saveCloseRt.anchorMax = new Vector2(1f, 1f);
            saveCloseRt.offsetMin = Vector2.zero;
            saveCloseRt.offsetMax = Vector2.zero;
            _saveCloseButton.onClick.AddListener(OnClickSaveAndClose);
        }

        private void SyncSettingsModalControls()
        {
            UpdateReturnMenuButtonVisibility();

            if (_sfxToggleButton != null && _sfxToggleLabel != null)
            {
                _sfxToggleLabel.text = _isMuted ? "TẮT" : "BẬT";
                SetButtonColor(_sfxToggleButton, _isMuted ? BtnMutedColor : BtnPositiveColor);
            }

            if (_sfxVolumeSlider != null)
            {
                _sfxVolumeSlider.SetValueWithoutNotify(_sfxVolume);
            }

            if (_sfxVolumeValueText != null)
            {
                int pct = Mathf.RoundToInt(_sfxVolume * 100f);
                _sfxVolumeValueText.text = $"{pct}%";
            }

            if (_bgmToggleButton != null && _bgmToggleLabel != null)
            {
                _bgmToggleLabel.text = _isBgmMuted ? "TẮT" : "BẬT";
                SetButtonColor(_bgmToggleButton, _isBgmMuted ? BtnMutedColor : BtnPositiveColor);
            }

            if (_bgmVolumeSlider != null)
            {
                _bgmVolumeSlider.SetValueWithoutNotify(_bgmVolume);
            }

            if (_bgmVolumeValueText != null)
            {
                int bgmPct = Mathf.RoundToInt(_bgmVolume * 100f);
                _bgmVolumeValueText.text = $"{bgmPct}%";
            }

            for (int i = 0; i < _speedButtons.Length; i++)
            {
                if (_speedButtons[i] == null) continue;
                bool selected = (int)_defaultSpeed == i;
                SetButtonColor(_speedButtons[i], selected ? BtnActiveColor : BtnUnselectedColor);
            }

            if (_fullscreenToggleButton != null && _fullscreenToggleLabel != null)
            {
                _fullscreenToggleLabel.text = _isFullscreen
                    ? "Chế độ: Toàn màn hình"
                    : "Chế độ: Cửa sổ";
                SetButtonColor(_fullscreenToggleButton, _isFullscreen ? BtnActiveColor : BtnUnselectedColor);
            }

            if (_res1080Button != null)
            {
                SetButtonColor(_res1080Button, _resIndex == 0 ? BtnActiveColor : BtnUnselectedColor);
            }

            if (_res720Button != null)
            {
                SetButtonColor(_res720Button, _resIndex == 1 ? BtnActiveColor : BtnUnselectedColor);
            }

            if (_autoSaveToggleButton != null && _autoSaveToggleLabel != null)
            {
                _autoSaveToggleLabel.text = _autoSaveEnabled ? "BẬT" : "TẮT";
                SetButtonColor(_autoSaveToggleButton, _autoSaveEnabled ? BtnPositiveColor : BtnMutedColor);
            }

            for (int i = 0; i < _autoSaveModeButtons.Length; i++)
            {
                if (_autoSaveModeButtons[i] == null) continue;
                _autoSaveModeButtons[i].interactable = _autoSaveEnabled;
                bool selected = (int)_autoSaveMode == i;
                SetButtonColor(
                    _autoSaveModeButtons[i],
                    (_autoSaveEnabled && selected) ? BtnActiveColor : BtnUnselectedColor);
            }

            if (_resetMetaButton != null && _resetMetaLabel != null)
            {
                _resetMetaLabel.text = _resetMetaConfirmPending
                    ? "BẤM LẦN NỮA ĐỂ XÓA VĨNH VIỄN!"
                    : "Xóa Dữ Liệu Tiến Trình";
                SetButtonColor(_resetMetaButton, _resetMetaConfirmPending ? UguiThemeFactory.EnemyCrimson : BtnQuitColor);
            }
        }

        private void OnClickToggleBgm()
        {
            _isBgmMuted = !_isBgmMuted;
            PlayClickSfx();
            EnsureSandboxController();
            if (sandboxController != null && sandboxController.AudioManager != null)
            {
                sandboxController.AudioManager.IsBgmMuted = _isBgmMuted;
                sandboxController.AudioManager.ApplyBgmSettings();
            }
            SyncSettingsModalControls();
        }

        private void OnBgmVolumeSliderChanged(float value)
        {
            _bgmVolume = Mathf.Clamp01(value);
            EnsureSandboxController();
            if (sandboxController != null && sandboxController.AudioManager != null)
            {
                sandboxController.AudioManager.BgmVolume = _bgmVolume;
                sandboxController.AudioManager.ApplyBgmSettings();
            }

            if (_bgmVolumeValueText != null)
            {
                int pct = Mathf.RoundToInt(_bgmVolume * 100f);
                _bgmVolumeValueText.text = $"{pct}%";
            }
        }

        private void OnClickResetMetaSave()
        {
            PlayClickSfx();
            EnsureSandboxController();
            if (!_resetMetaConfirmPending)
            {
                _resetMetaConfirmPending = true;
                SyncSettingsModalControls();
                return;
            }

            _resetMetaConfirmPending = false;
            sandboxController?.ResetMetaSave();
            RefreshMainMenuState();
            if (_resetMetaLabel != null)
            {
                _resetMetaLabel.text = "ĐÃ XÓA SẠCH TẤT CẢ FILE SAVE";
            }
            if (_resetMetaButton != null)
            {
                SetButtonColor(_resetMetaButton, BtnUnselectedColor);
            }
        }

        private void OnClickNewRun()
        {
            EnsureSandboxController();
            PlayClickSfx();
            if (sandboxController == null) return;

            if (_menuErrorText != null)
            {
                _menuErrorText.text = string.Empty;
                _menuErrorText.gameObject.SetActive(false);
            }

            sandboxController.StartNewProfileToHub();
        }

        private void OnClickContinue()
        {
            EnsureSandboxController();
            PlayClickSfx();
            if (sandboxController == null) return;

            SaveSlotModalView saveModal = FindFirstObjectByType<SaveSlotModalView>();
            if (saveModal != null)
            {
                saveModal.OpenLoadMode();
                return;
            }

            bool loaded = sandboxController.ContinueSavedRun();
            if (!loaded && _menuErrorText != null)
            {
                _menuErrorText.text = string.IsNullOrEmpty(sandboxController.LastStatusMessage)
                    ? "Không thể nạp file save."
                    : sandboxController.LastStatusMessage;
                _menuErrorText.gameObject.SetActive(true);
            }
        }

        private void OnClickQuit()
        {
            PlayClickSfx();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void OnClickToggleSfx()
        {
            _isMuted = !_isMuted;
            EnsureSandboxController();
            if (sandboxController != null && sandboxController.AudioManager != null)
            {
                sandboxController.AudioManager.IsMuted = _isMuted;
            }
            if (!_isMuted)
            {
                PlayClickSfx();
            }
            SyncSettingsModalControls();
        }

        private void OnVolumeSliderChanged(float value)
        {
            _sfxVolume = Mathf.Clamp01(value);
            EnsureSandboxController();
            if (sandboxController != null && sandboxController.AudioManager != null)
            {
                sandboxController.AudioManager.MasterVolume = _sfxVolume;
            }

            if (_sfxVolumeValueText != null)
            {
                int pct = Mathf.RoundToInt(_sfxVolume * 100f);
                _sfxVolumeValueText.text = $"{pct}%";
            }
        }

        private void OnClickSpeedPreset(PlaybackSpeedMode mode)
        {
            PlayClickSfx();
            _defaultSpeed = mode;
            EnsureSandboxController();
            if (sandboxController != null && sandboxController.EventPresenter != null)
            {
                sandboxController.EventPresenter.SpeedMode = _defaultSpeed;
            }
            SyncSettingsModalControls();
        }

        private void OnClickToggleFullscreen()
        {
            PlayClickSfx();
            _isFullscreen = !_isFullscreen;
            ApplyResolutionSettings();
            SyncSettingsModalControls();
        }

        private void OnClickResolution(int index)
        {
            PlayClickSfx();
            _resIndex = index == 1 ? 1 : 0;
            ApplyResolutionSettings();
            SyncSettingsModalControls();
        }

        private void OnClickToggleAutoSave()
        {
            PlayClickSfx();
            _autoSaveEnabled = !_autoSaveEnabled;
            EnsureSandboxController();
            if (sandboxController != null)
            {
                sandboxController.AutoSaveEnabled = _autoSaveEnabled;
            }
            SavePreferences();
            SyncSettingsModalControls();
        }

        private void OnClickAutoSaveMode(AutoSaveFrequencyMode mode)
        {
            PlayClickSfx();
            _autoSaveMode = mode;
            EnsureSandboxController();
            if (sandboxController != null)
            {
                sandboxController.AutoSaveFrequency = _autoSaveMode;
            }
            SavePreferences();
            SyncSettingsModalControls();
        }

        private void BuildAutoSaveToastCanvas()
        {
            _autoSaveToastCanvas = UguiThemeFactory.CreateOverlayCanvas("AutoSaveToastCanvas", 55);
            RectTransform root = _autoSaveToastCanvas.GetComponent<RectTransform>();

            UnityEngine.UI.Image pill = UguiThemeFactory.CreatePanel(
                "AutoSaveToastPill",
                root,
                new Color(0.08f, 0.11f, 0.16f, 0.92f),
                true);
            pill.raycastTarget = false;
            RectTransform pillRt = pill.rectTransform;
            pillRt.anchorMin = new Vector2(0.5f, 1f);
            pillRt.anchorMax = new Vector2(0.5f, 1f);
            pillRt.pivot = new Vector2(0.5f, 1f);
            pillRt.sizeDelta = new Vector2(390f, 44f);
            pillRt.anchoredPosition = new Vector2(0f, -84f);
            UguiThemeFactory.CreateOutlineFrame("Outline", pillRt, new Color(0.36f, 0.88f, 0.90f, 0.78f));

            _autoSaveToastGroup = pill.gameObject.AddComponent<CanvasGroup>();
            _autoSaveToastGroup.alpha = 0f;
            _autoSaveToastGroup.blocksRaycasts = false;
            _autoSaveToastGroup.interactable = false;

            _autoSaveToastText = UguiThemeFactory.CreateTmpText(
                "ToastLabel",
                pillRt,
                "Đã tự động lưu",
                15f,
                UguiThemeFactory.AllyCyan,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            _autoSaveToastText.raycastTarget = false;
            StretchFull(_autoSaveToastText.rectTransform);

            _autoSaveToastCanvas.gameObject.SetActive(false);
        }

        private void HandleAutoSaveTriggered(string message)
        {
            if (_autoSaveToastCanvas == null || _autoSaveToastText == null || _autoSaveToastGroup == null) return;
            _autoSaveToastText.text = string.IsNullOrWhiteSpace(message) ? "Đã tự động lưu" : message;
            _autoSaveToastTimer = 2.4f;
            _autoSaveToastGroup.alpha = 1f;
            if (!_autoSaveToastCanvas.gameObject.activeSelf)
            {
                _autoSaveToastCanvas.gameObject.SetActive(true);
            }
        }

        private void UpdateAutoSaveToast()
        {
            if (_autoSaveToastCanvas == null || !_autoSaveToastCanvas.gameObject.activeSelf) return;

            _autoSaveToastTimer -= Time.unscaledDeltaTime;
            if (_autoSaveToastTimer <= 0f)
            {
                _autoSaveToastGroup.alpha = 0f;
                _autoSaveToastCanvas.gameObject.SetActive(false);
                return;
            }

            if (_autoSaveToastTimer < 0.6f && _autoSaveToastGroup != null)
            {
                _autoSaveToastGroup.alpha = Mathf.Clamp01(_autoSaveToastTimer / 0.6f);
            }
        }

        private void OnClickReturnToMainMenu()
        {
            EnsureSandboxController();
            PlayClickSfx();
            SetSettingsOpen(false);
            sandboxController?.ReturnToMainMenu();
        }

        private void OnClickSaveAndClose()
        {
            SavePreferences();
            CloseSettings();
        }

        private void ApplyResolutionSettings()
        {
            int width = _resIndex == 1 ? 1280 : 1920;
            int height = _resIndex == 1 ? 720 : 1080;
            FullScreenMode mode = _isFullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            Screen.SetResolution(width, height, mode);
        }

        private void PlayClickSfx()
        {
            if (sandboxController != null && sandboxController.AudioManager != null)
            {
                sandboxController.AudioManager.PlayUiClick();
            }
        }

        private void BuildAmbientEmbersLayer(RectTransform parent)
        {
            RectTransform layerRt = UguiThemeFactory.CreateRect("AmbientEmbersLayer", parent);
            StretchFull(layerRt);

            Sprite dotSprite = UguiThemeFactory.GetCircleSprite();
            for (int i = 0; i < _embers.Length; i++)
            {
                float frac = (float)i / _embers.Length;
                bool isCyanMote = i >= _embers.Length - 4;

                float baseX = isCyanMote
                    ? 840f + (i - (_embers.Length - 4)) * 260f
                    : 680f + ((i * 193) % 1180);
                float startY = ((i * 137) % 1080);
                float size = isCyanMote ? 5f + (i % 2) * 2f : 4f + (i % 4) * 1.5f;
                float speedY = isCyanMote ? 18f + (i % 3) * 6f : 26f + (i % 5) * 9f;
                float swayAmp = 10f + (i % 4) * 5f;
                float swayFreq = 0.7f + (i % 5) * 0.25f;
                float phase = frac * Mathf.PI * 2f;

                Color baseCol = isCyanMote
                    ? new Color(0.25f, 0.88f, 0.98f, 0.65f)
                    : Color.Lerp(
                        new Color(0.98f, 0.45f, 0.10f, 0.75f),
                        new Color(1.00f, 0.78f, 0.22f, 0.82f),
                        (i % 4) / 3f);

                RectTransform rt = UguiThemeFactory.CreateRect($"Ember_{i}", layerRt);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.zero;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(size, size);
                rt.anchoredPosition = new Vector2(baseX, startY);

                UnityEngine.UI.Image img = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
                img.sprite = dotSprite;
                img.color = baseCol;
                img.raycastTarget = false;

                _embers[i] = new AmbientEmber
                {
                    Rt = rt,
                    Img = img,
                    BaseX = baseX,
                    Y = startY,
                    SpeedY = speedY,
                    SwayAmp = swayAmp,
                    SwayFreq = swayFreq,
                    Phase = phase,
                    BaseColor = baseCol
                };
            }
        }

        private void UpdateMenuAmbience()
        {
            float now = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;

            if (_crestRect != null)
            {
                Vector2 pos = _crestRect.anchoredPosition;
                pos.y = _crestBaseY + Mathf.Sin(now * 1.4f) * 2.5f;
                _crestRect.anchoredPosition = pos;
            }

            if (dt <= 0f) return;

            for (int i = 0; i < _embers.Length; i++)
            {
                AmbientEmber e = _embers[i];
                if (e.Rt == null || e.Img == null) continue;

                e.Y += e.SpeedY * dt;
                if (e.Y > 1120f)
                {
                    e.Y = -20f;
                }

                float x = e.BaseX + Mathf.Sin(now * e.SwayFreq + e.Phase) * e.SwayAmp;
                e.Rt.anchoredPosition = new Vector2(x, e.Y);

                float pulse = 0.55f + 0.45f * Mathf.Sin(now * 2.2f + e.Phase);
                float heightFade = e.Y < 80f
                    ? Mathf.Clamp01(e.Y / 80f)
                    : (e.Y > 920f ? Mathf.Clamp01((1120f - e.Y) / 200f) : 1f);

                Color c = e.BaseColor;
                c.a = e.BaseColor.a * pulse * heightFade;
                e.Img.color = c;

                _embers[i] = e;
            }
        }

        private static TMP_FontAsset GetPixelTitleFontAsset()
        {
            if (_cachedPixelTitleFont != null)
            {
                return _cachedPixelTitleFont;
            }

            Font pixelFont = Resources.Load<Font>("Fonts/Silkscreen-Bold");
            if (pixelFont != null)
            {
                _cachedPixelTitleFont = TMP_FontAsset.CreateFontAsset(
                    pixelFont,
                    90,
                    9,
                    GlyphRenderMode.SDFAA,
                    1024,
                    1024,
                    AtlasPopulationMode.Dynamic,
                    true);
                if (_cachedPixelTitleFont != null)
                {
                    _cachedPixelTitleFont.name = $"{pixelFont.name} SDF";
                    Material mat = _cachedPixelTitleFont.material;
                    if (mat != null)
                    {
                        ShaderUtilities.GetShaderPropertyIDs();
                        mat.EnableKeyword(ShaderUtilities.Keyword_Outline);
                        if (mat.HasProperty(ShaderUtilities.ID_OutlineColor))
                        {
                            mat.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(6, 10, 18, 240));
                        }
                        if (mat.HasProperty(ShaderUtilities.ID_OutlineWidth))
                        {
                            mat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.16f);
                        }
                        mat.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                        if (mat.HasProperty(ShaderUtilities.ID_UnderlayColor))
                        {
                            mat.SetColor(ShaderUtilities.ID_UnderlayColor, new Color32(0, 0, 0, 190));
                        }
                        if (mat.HasProperty(ShaderUtilities.ID_UnderlayOffsetX))
                        {
                            mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.45f);
                        }
                        if (mat.HasProperty(ShaderUtilities.ID_UnderlayOffsetY))
                        {
                            mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.65f);
                        }
                        if (mat.HasProperty(ShaderUtilities.ID_UnderlayDilate))
                        {
                            mat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.14f);
                        }
                        if (mat.HasProperty(ShaderUtilities.ID_UnderlaySoftness))
                        {
                            mat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.30f);
                        }
                    }
                    return _cachedPixelTitleFont;
                }
            }

            return UguiThemeFactory.GetTmpFontAsset();
        }

        private static Sprite GetHorizontalFadeGradientSprite()
        {
            if (_cachedHorizontalGradientSprite != null)
            {
                return _cachedHorizontalGradientSprite;
            }

            const int width = 64;
            Texture2D tex = new Texture2D(width, 1, TextureFormat.RGBA32, false);
            tex.name = "MainMenuHorizontalFadeTex";
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color[] pixels = new Color[width];
            for (int x = 0; x < width; x++)
            {
                float t = (float)x / (width - 1);
                float alpha = (1f - t) * (1f - t) * (1f - t * 0.35f);
                pixels[x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            }
            tex.SetPixels(pixels);
            tex.Apply();

            _cachedHorizontalGradientSprite = Sprite.Create(tex, new Rect(0f, 0f, width, 1f), new Vector2(0.5f, 0.5f), 100f);
            _cachedHorizontalGradientSprite.name = "MainMenuHorizontalFadeSprite";
            return _cachedHorizontalGradientSprite;
        }

        private static UnityEngine.UI.Image StyleOrnateMenuButton(
            UnityEngine.UI.Button button,
            Sprite buttonFrame,
            Sprite iconSprite,
            float iconSize,
            float charSpacing,
            Color tintColor,
            Color fallbackBaseColor,
            Color fallbackOutlineColor,
            Color fallbackAccentColor)
        {
            if (button == null) return null;

            UnityEngine.UI.Image bgImage = button.GetComponent<UnityEngine.UI.Image>();
            UnityEngine.UI.Image iconImage = null;

            if (buttonFrame != null && bgImage != null)
            {
                bgImage.sprite = buttonFrame;
                bgImage.type = UnityEngine.UI.Image.Type.Sliced;
                bgImage.pixelsPerUnitMultiplier = 1f;

                UnityEngine.UI.ColorBlock colors = button.colors;
                colors.normalColor = tintColor;
                colors.highlightedColor = Color.Lerp(tintColor, Color.white, 0.25f);
                colors.pressedColor = Color.Lerp(tintColor, Color.black, 0.18f);
                colors.selectedColor = tintColor;
                colors.disabledColor = new Color(tintColor.r * 0.45f, tintColor.g * 0.45f, tintColor.b * 0.45f, 0.55f);
                button.colors = colors;

                if (iconSprite != null)
                {
                    RectTransform iconRt = UguiThemeFactory.CreateRect("ButtonIcon", button.transform);
                    iconImage = iconRt.gameObject.AddComponent<UnityEngine.UI.Image>();
                    iconImage.sprite = iconSprite;
                    iconImage.preserveAspect = true;
                    iconImage.raycastTarget = false;
                    iconRt.anchorMin = new Vector2(0f, 0.5f);
                    iconRt.anchorMax = new Vector2(0f, 0.5f);
                    iconRt.pivot = new Vector2(0f, 0.5f);
                    iconRt.sizeDelta = new Vector2(iconSize, iconSize);
                    iconRt.anchoredPosition = new Vector2(46f, 0f);
                }

                TextMeshProUGUI labelText = button.GetComponentInChildren<TextMeshProUGUI>();
                if (labelText != null)
                {
                    labelText.alignment = TextAlignmentOptions.Left;
                    labelText.characterSpacing = charSpacing;
                    RectTransform labelRt = labelText.rectTransform;
                    labelRt.offsetMin = new Vector2(iconSprite != null ? 96f : 44f, 6f);
                    labelRt.offsetMax = new Vector2(-36f, -6f);
                }
            }
            else
            {
                StyleTacticalMenuButton(button, fallbackBaseColor, fallbackOutlineColor, fallbackAccentColor);
            }

            return iconImage;
        }

        private static Sprite LoadMenuSprite(Sprite overrideSprite, ref Sprite cache, string resourcePath, Vector2 pivot)
        {
            if (overrideSprite != null)
            {
                return overrideSprite;
            }
            if (cache != null)
            {
                return cache;
            }

            Sprite loadedSprite = Resources.Load<Sprite>(resourcePath);
            if (loadedSprite != null)
            {
                cache = loadedSprite;
                return loadedSprite;
            }

            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null)
            {
                tex.filterMode = resourcePath.Contains("Backdrop") ? FilterMode.Bilinear : FilterMode.Point;
                tex.wrapMode = TextureWrapMode.Clamp;
                cache = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), pivot, 100f);
                cache.name = resourcePath;
                return cache;
            }

            return null;
        }

        private static void StyleTacticalMenuButton(
            UnityEngine.UI.Button button,
            Color baseColor,
            Color outlineColor,
            Color accentBarColor)
        {
            if (button == null) return;

            SetButtonColor(button, baseColor);
            UguiThemeFactory.CreateOutlineFrame("Outline", button.transform, outlineColor);

            UnityEngine.UI.Image accentBar = UguiThemeFactory.CreatePanel("LeftAccentBar", button.transform, accentBarColor, false);
            accentBar.raycastTarget = false;
            RectTransform barRt = accentBar.rectTransform;
            barRt.anchorMin = new Vector2(0f, 0f);
            barRt.anchorMax = new Vector2(0f, 1f);
            barRt.pivot = new Vector2(0f, 0.5f);
            barRt.offsetMin = new Vector2(2f, 2f);
            barRt.offsetMax = new Vector2(8f, -2f);

            TextMeshProUGUI labelText = button.GetComponentInChildren<TextMeshProUGUI>();
            if (labelText != null)
            {
                RectTransform labelRt = labelText.rectTransform;
                labelRt.offsetMin = new Vector2(16f, 4f);
                labelRt.offsetMax = new Vector2(-10f, -4f);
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

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetAnchoredTopBox(RectTransform rt, float topOffset, float height, float horizontalPadding)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(horizontalPadding, -(topOffset + height));
            rt.offsetMax = new Vector2(-horizontalPadding, -topOffset);
        }

        private static void SetAnchoredBottomBox(RectTransform rt, float bottomOffset, float height, float horizontalPadding)
        {
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.offsetMin = new Vector2(horizontalPadding, bottomOffset);
            rt.offsetMax = new Vector2(-horizontalPadding, bottomOffset + height);
        }

        private static void SetLeftAnchoredBox(RectTransform rt, float leftOffset, float width, float height)
        {
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = new Vector2(leftOffset, 0f);
        }

        private static void SetRightAnchoredBox(RectTransform rt, float rightOffset, float width, float height)
        {
            rt.anchorMin = new Vector2(1f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = new Vector2(-rightOffset, 0f);
        }
    }
}
