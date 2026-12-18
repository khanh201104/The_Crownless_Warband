using System;
using System.Collections.Generic;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Core.Roguelite;
using CrownlessWarband.Presentation.BattleView;
using TMPro;
using UnityEngine;

namespace CrownlessWarband.Presentation.UI
{
    public class MapNodeMarkerView : MonoBehaviour,
        UnityEngine.EventSystems.IPointerEnterHandler,
        UnityEngine.EventSystems.IPointerExitHandler
    {
        private static readonly Dictionary<CampaignNodeType, Sprite> _iconSpriteCache = new Dictionary<CampaignNodeType, Sprite>(8);
        private static readonly Dictionary<CampaignNodeType, Sprite> _customNodeSpriteCache = new Dictionary<CampaignNodeType, Sprite>(4);
        private static Sprite _auraGlowSprite;
        private static Sprite _auraSwirlSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCaches()
        {
            _iconSpriteCache.Clear();
            _customNodeSpriteCache.Clear();
            _auraGlowSprite = null;
            _auraSwirlSprite = null;
        }

        public event Action<CampaignNode> OnNodeClicked;
        public event Action<CampaignNode, RectTransform, bool> OnNodeHoverChanged;

        public CampaignNode BoundNode => _boundNode;
        public RectTransform RootRect => _rootRect;

        private RectTransform _rootRect;
        private CanvasGroup _canvasGroup;
        private UnityEngine.UI.Image _shadowImg;
        private UnityEngine.UI.Image _haloRing;
        private UnityEngine.UI.Image _borderCircle;
        private UnityEngine.UI.Image _auraBackGlow;
        private UnityEngine.UI.Image _auraSwirlRing;
        private UnityEngine.UI.Button _iconButton;
        private UnityEngine.UI.Image _iconArt;
        private GameObject _doneBadgeRoot;
        private UnityEngine.UI.Image _plateOutline;
        private UnityEngine.UI.Image _plateBackground;
        private UnityEngine.UI.Image _typeBadgeIcon;
        private TextMeshProUGUI _plateText;

        private CampaignNode _boundNode;
        private bool _isBuilt;
        private bool _canSelect;
        private bool _isTravelingLocked;
        private bool _isHovered;

        private Sprite[] _unitIdleFrames;
        private int _animFrameIndex;
        private float _animTimer;
        private float _animFrameDuration = 0.183f;
        private bool _usesUnitSprite;

        private bool _hasAura;
        private bool _allowHaloRing;
        private Color _auraGlowBaseColor;
        private Color _auraSwirlBaseColor;
        private float _auraPhaseOffset;

        private void Awake()
        {
            EnsureBuilt();
        }

        private void Update()
        {
            if (_haloRing != null)
            {
                bool showHalo = _canSelect && !_isTravelingLocked && _allowHaloRing;
                if (_haloRing.gameObject.activeSelf != showHalo)
                {
                    _haloRing.gameObject.SetActive(showHalo);
                }

                if (showHalo)
                {
                    float pulse = 1.0f + 0.14f * Mathf.Sin(Time.unscaledTime * 4.5f);
                    _haloRing.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
                }
            }

            if (_iconButton != null)
            {
                float targetScale = (_isHovered && _canSelect && !_isTravelingLocked) ? 1.08f : 1.0f;
                float currentScale = _iconButton.transform.localScale.x;
                float nextScale = Mathf.Lerp(currentScale, targetScale, Time.unscaledDeltaTime * 14f);
                _iconButton.transform.localScale = new Vector3(nextScale, nextScale, 1f);
            }

            if (_usesUnitSprite && _unitIdleFrames != null && _unitIdleFrames.Length > 1 && _iconArt != null)
            {
                _animTimer += Time.unscaledDeltaTime;
                if (_animTimer >= _animFrameDuration)
                {
                    _animTimer -= _animFrameDuration;
                    _animFrameIndex = (_animFrameIndex + 1) % _unitIdleFrames.Length;
                    _iconArt.sprite = _unitIdleFrames[_animFrameIndex];
                }
            }

            if (_hasAura)
            {
                float t = Time.unscaledTime;
                if (_auraBackGlow != null)
                {
                    float glowPulse = 1.0f + 0.07f * Mathf.Sin(t * 3.4f + _auraPhaseOffset);
                    _auraBackGlow.rectTransform.localScale = new Vector3(glowPulse, glowPulse, 1f);
                    Color gc = _auraGlowBaseColor;
                    gc.a *= 0.82f + 0.18f * Mathf.Sin(t * 4.2f + _auraPhaseOffset);
                    _auraBackGlow.color = gc;
                }
                if (_auraSwirlRing != null)
                {
                    float swirlPulse = 1.0f + 0.05f * Mathf.Cos(t * 2.7f + _auraPhaseOffset);
                    _auraSwirlRing.rectTransform.localScale = new Vector3(swirlPulse, swirlPulse, 1f);
                    float angle = (t * 30f + _auraPhaseOffset * 45f) % 360f;
                    _auraSwirlRing.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
                    Color sc = _auraSwirlBaseColor;
                    sc.a *= 0.78f + 0.22f * Mathf.Cos(t * 3.6f + _auraPhaseOffset);
                    _auraSwirlRing.color = sc;
                }
            }
        }

        private void OnDestroy()
        {
            if (_iconButton != null)
            {
                _iconButton.onClick.RemoveAllListeners();
            }
            OnNodeClicked = null;
            OnNodeHoverChanged = null;
        }

        public void Bind(CampaignNode node, bool isCurrent, bool isAvailable, bool isInteractable,
            bool isUnreachableOrCompleted = false, int preset = 1, Sprite pedestal = null)
        {
            EnsureBuilt();
            _boundNode = node;
            if (node == null)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);

            bool isBoss = node.NodeType == CampaignNodeType.Boss;
            bool isElite = node.NodeType == CampaignNodeType.EliteCombat;
            bool hasUnitSprite = TryResolveEnemyAnimSet(node, out UnitSpriteAnimationSet animSet) &&
                                 animSet != null &&
                                 animSet.IdleFrames != null &&
                                 animSet.IdleFrames.Length > 0;
            _usesUnitSprite = hasUnitSprite;

            _canSelect = isAvailable && isInteractable;
            _iconButton.interactable = isInteractable && !_isTravelingLocked;

            bool showPedestalCircle = isElite || isBoss;
            bool isSelectableNow = isAvailable && isInteractable;
            _allowHaloRing = isSelectableNow;
            _borderCircle.gameObject.SetActive(showPedestalCircle || isSelectableNow);
            if (!_allowHaloRing)
            {
                _haloRing.gameObject.SetActive(false);
            }

            bool isDimmed = isUnreachableOrCompleted || node.IsCompleted;
            bool isLockedFuture = !isDimmed && !isAvailable && !isCurrent;
            float groupAlpha = isDimmed ? 0.62f : (isLockedFuture ? 0.88f : 1.0f);
            Color artTint = isDimmed
                ? new Color(0.70f, 0.68f, 0.65f, 1f)
                : (isLockedFuture ? new Color(0.91f, 0.92f, 0.96f, 1f) : Color.white);

            Color bgColor;
            Color borderColor;
            Color haloColor;

            if (hasUnitSprite)
            {
                _unitIdleFrames = animSet.IdleFrames;
                _animFrameDuration = animSet.GetFrameDuration(UnitAnimState.Idle);
                _animFrameIndex = Math.Abs((node.FloorIndex * 3 + node.LaneIndex) % _unitIdleFrames.Length);
                _animTimer = 0f;

                float spriteSize = isBoss ? 206f : (isElite ? 174f : 150f);
                RectTransform btnRt = _iconButton.GetComponent<RectTransform>();
                btnRt.anchoredPosition = new Vector2(0f, 28f);
                btnRt.sizeDelta = new Vector2(spriteSize, spriteSize);

                if (_shadowImg != null)
                {
                    _shadowImg.gameObject.SetActive(true);
                    _shadowImg.rectTransform.anchoredPosition = new Vector2(0f, -22f);
                    _shadowImg.rectTransform.sizeDelta = new Vector2(isBoss ? 142f : (isElite ? 116f : 98f), isBoss ? 40f : 32f);
                }

                _borderCircle.rectTransform.anchoredPosition = new Vector2(0f, -20f);
                _borderCircle.rectTransform.sizeDelta = new Vector2(isBoss ? 132f : (isElite ? 108f : 90f), isBoss ? 38f : 30f);
                _haloRing.rectTransform.anchoredPosition = new Vector2(0f, -20f);
                _haloRing.rectTransform.sizeDelta = new Vector2(isBoss ? 158f : (isElite ? 130f : 110f), isBoss ? 52f : 42f);

                _iconArt.rectTransform.anchoredPosition = new Vector2(0f, isBoss ? 20f : 14f);
                _iconArt.rectTransform.sizeDelta = new Vector2(spriteSize, spriteSize);
                _iconArt.sprite = _unitIdleFrames[_animFrameIndex];
                _iconArt.color = artTint;

                bgColor = new Color(0f, 0f, 0f, 0f);
                if (isCurrent)
                {
                    borderColor = UguiThemeFactory.AccentGold;
                    haloColor = new Color(0.98f, 0.72f, 0.12f, 0.55f);
                }
                else if (isAvailable)
                {
                    borderColor = isBoss
                        ? new Color(0.98f, 0.22f, 0.18f, 1f)
                        : (isElite ? new Color(0.76f, 0.30f, 1.00f, 1f) : UguiThemeFactory.AccentGold);
                    haloColor = isBoss
                        ? new Color(0.98f, 0.24f, 0.20f, 0.82f)
                        : (isElite ? new Color(0.74f, 0.30f, 1.00f, 0.78f) : new Color(1.00f, 0.84f, 0.26f, 0.85f));
                }
                else if (node.IsCompleted)
                {
                    borderColor = new Color(0.32f, 0.76f, 0.46f, 0.88f);
                    haloColor = Color.clear;
                }
                else
                {
                    borderColor = isBoss
                        ? new Color(0.86f, 0.18f, 0.14f, 0.62f)
                        : (isElite ? new Color(0.68f, 0.24f, 0.92f, 0.60f) : new Color(0.62f, 0.52f, 0.32f, 0.82f));
                    haloColor = Color.clear;
                }

                SetCircleButtonColor(_iconButton, bgColor);
                UnityEngine.UI.ColorBlock cb = _iconButton.colors;
                cb.highlightedColor = new Color(1f, 0.86f, 0.38f, 0.18f);
                cb.pressedColor = new Color(1f, 0.74f, 0.20f, 0.24f);
                cb.selectedColor = cb.highlightedColor;
                cb.disabledColor = Color.clear;
                _iconButton.colors = cb;
            }
            else
            {
                _unitIdleFrames = null;
                Sprite customSprite = TryLoadCustomNodeSprite(node.NodeType);
                bool hasCustomArt = customSprite != null;

                if (hasCustomArt)
                {
                    float spriteSize = 152f;
                    RectTransform btnRt = _iconButton.GetComponent<RectTransform>();
                    btnRt.anchoredPosition = new Vector2(0f, 26f);
                    btnRt.sizeDelta = new Vector2(spriteSize, spriteSize);

                    if (_shadowImg != null)
                    {
                        _shadowImg.gameObject.SetActive(true);
                        _shadowImg.rectTransform.anchoredPosition = new Vector2(0f, -22f);
                        _shadowImg.rectTransform.sizeDelta = new Vector2(100f, 32f);
                    }

                    _iconArt.rectTransform.anchoredPosition = new Vector2(0f, 12f);
                    _iconArt.rectTransform.sizeDelta = new Vector2(spriteSize, spriteSize);
                    _iconArt.sprite = customSprite;
                    _iconArt.color = artTint;

                    bgColor = new Color(0f, 0f, 0f, 0f);
                    borderColor = isCurrent
                        ? UguiThemeFactory.AccentGold
                        : (isAvailable
                            ? UguiThemeFactory.AccentGold
                            : (node.IsCompleted ? new Color(0.32f, 0.76f, 0.46f, 0.88f) : new Color(0.62f, 0.52f, 0.32f, 0.82f)));
                    haloColor = (isCurrent || isAvailable)
                        ? new Color(1.00f, 0.80f, 0.22f, 0.60f)
                        : Color.clear;

                    SetCircleButtonColor(_iconButton, bgColor);
                    UnityEngine.UI.ColorBlock cb = _iconButton.colors;
                    cb.highlightedColor = new Color(1f, 0.86f, 0.38f, 0.18f);
                    cb.pressedColor = new Color(1f, 0.74f, 0.20f, 0.24f);
                    cb.selectedColor = cb.highlightedColor;
                    cb.disabledColor = Color.clear;
                    _iconButton.colors = cb;
                }
                else
                {
                    float btnSize = 84f;
                    RectTransform btnRt = _iconButton.GetComponent<RectTransform>();
                    btnRt.anchoredPosition = new Vector2(0f, 16f);
                    btnRt.sizeDelta = new Vector2(btnSize, btnSize);

                    if (_shadowImg != null)
                    {
                        _shadowImg.gameObject.SetActive(true);
                        _shadowImg.rectTransform.anchoredPosition = new Vector2(0f, -18f);
                        _shadowImg.rectTransform.sizeDelta = new Vector2(72f, 24f);
                    }

                    _iconArt.rectTransform.anchoredPosition = Vector2.zero;
                    _iconArt.rectTransform.sizeDelta = new Vector2(btnSize * 0.78f, btnSize * 0.78f);
                    _iconArt.sprite = GetOrCreateNodeIconSprite(node.NodeType);
                    _iconArt.color = artTint;

                    if (isCurrent)
                    {
                        bgColor = new Color(0.32f, 0.22f, 0.08f, 0.98f);
                        borderColor = UguiThemeFactory.AccentGold;
                        haloColor = new Color(0.98f, 0.72f, 0.12f, 0.46f);
                    }
                    else if (isAvailable)
                    {
                        bgColor = new Color(0.14f, 0.26f, 0.30f, 0.98f);
                        borderColor = UguiThemeFactory.AllyCyan;
                        haloColor = new Color(0.13f, 0.83f, 0.93f, 0.45f);
                    }
                    else if (node.IsCompleted)
                    {
                        bgColor = new Color(0.15f, 0.23f, 0.16f, 0.95f);
                        borderColor = new Color(0.32f, 0.78f, 0.48f, 0.88f);
                        haloColor = Color.clear;
                    }
                    else
                    {
                        bgColor = new Color(0.20f, 0.17f, 0.13f, 0.94f);
                        borderColor = new Color(0.68f, 0.55f, 0.32f, 0.82f);
                        haloColor = Color.clear;
                    }

                    SetCircleButtonColor(_iconButton, bgColor);
                }
            }

            if (pedestal != null)
            {
                _borderCircle.gameObject.SetActive(true);
                _borderCircle.sprite = pedestal;
                _borderCircle.rectTransform.anchoredPosition = new Vector2(0f, -20f);
                _borderCircle.rectTransform.sizeDelta = isBoss ? new Vector2(146f, 49f)
                    : isElite ? new Vector2(120f, 44f) : new Vector2(104f, 40f);
                _borderCircle.color = artTint;
                _haloRing.rectTransform.anchoredPosition = new Vector2(0f, -20f);
                _haloRing.rectTransform.sizeDelta = _borderCircle.rectTransform.sizeDelta + new Vector2(32f, 17f);
            }
            else
            {
                _borderCircle.sprite = UguiThemeFactory.GetCircleSprite();
                _borderCircle.color = borderColor;
            }
            _haloRing.color = haloColor;
            _canvasGroup.alpha = groupAlpha;

            // Map-only procedural aura for Elite (purple) and Boss Warden (red)
            _hasAura = (isElite || isBoss) && !isDimmed;
            _auraPhaseOffset = node.FloorIndex * 1.37f + node.LaneIndex * 2.11f;
            if (_hasAura && _auraBackGlow != null && _auraSwirlRing != null)
            {
                if (isBoss)
                {
                    _auraGlowBaseColor = new Color(1.00f, 0.16f, 0.12f, 1.00f);
                    _auraSwirlBaseColor = new Color(1.00f, 0.45f, 0.18f, 0.96f);
                    _auraBackGlow.rectTransform.anchoredPosition = new Vector2(0f, 44f);
                    _auraBackGlow.rectTransform.sizeDelta = new Vector2(268f, 286f);
                    _auraSwirlRing.rectTransform.anchoredPosition = new Vector2(0f, 44f);
                    _auraSwirlRing.rectTransform.sizeDelta = new Vector2(236f, 246f);
                }
                else
                {
                    _auraGlowBaseColor = new Color(0.74f, 0.22f, 1.00f, 0.98f);
                    _auraSwirlBaseColor = new Color(0.92f, 0.52f, 1.00f, 0.94f);
                    _auraBackGlow.rectTransform.anchoredPosition = new Vector2(0f, 34f);
                    _auraBackGlow.rectTransform.sizeDelta = new Vector2(226f, 242f);
                    _auraSwirlRing.rectTransform.anchoredPosition = new Vector2(0f, 34f);
                    _auraSwirlRing.rectTransform.sizeDelta = new Vector2(198f, 208f);
                }

                _auraBackGlow.color = _auraGlowBaseColor;
                _auraSwirlRing.color = _auraSwirlBaseColor;
                _auraBackGlow.gameObject.SetActive(true);
                _auraSwirlRing.gameObject.SetActive(true);
            }
            else
            {
                if (_auraBackGlow != null) _auraBackGlow.gameObject.SetActive(false);
                if (_auraSwirlRing != null) _auraSwirlRing.gameObject.SetActive(false);
            }

            bool runic = preset == 2 || preset == 3;
            _plateBackground.color = isSelectableNow ? new Color32(101, 58, 12, 255)
                : runic ? new Color32(12, 25, 48, 255)
                : preset == 4 ? new Color32(35, 21, 27, 255) : new Color32(48, 29, 17, 255);
            Color trim = runic ? new Color32(102, 222, 226, 255)
                : preset == 4 ? new Color32(239, 124, 64, 255) : new Color32(215, 157, 86, 255);
            if (_plateOutline != null)
            {
                _plateOutline.color = isSelectableNow ? UguiThemeFactory.AccentGold
                    : node.IsCompleted ? new Color32(96, 199, 132, 255) : trim;
            }

            _doneBadgeRoot.SetActive(node.IsCompleted);

            Sprite typeIcon = UiIconCatalog.GetMapNodeTypeIcon(node.NodeType);
            if (_typeBadgeIcon != null)
            {
                _typeBadgeIcon.sprite = typeIcon;
                _typeBadgeIcon.color = isDimmed ? new Color(0.55f, 0.55f, 0.58f, 0.85f) : Color.white;
                _typeBadgeIcon.gameObject.SetActive(typeIcon != null);
            }
            if (_plateText != null)
            {
                _plateText.rectTransform.offsetMin = new Vector2(typeIcon != null ? 34f : 8f, 2f);
            }

            string shortTitle = BattleUiDescriptions.GetMapNodeTitleVi(node.Title, node.NodeType);
            if (shortTitle.Length > 28)
            {
                shortTitle = shortTitle.Substring(0, 26) + "..";
            }
            _plateText.text = shortTitle;
            _plateText.color = isBoss
                ? new Color(1.00f, 0.76f, 0.42f, 1f)
                : (isElite
                    ? new Color(0.92f, 0.78f, 1.00f, 1f)
                    : (isAvailable || isCurrent ? Color.white : new Color(0.92f, 0.88f, 0.78f, 1f)));
        }

        public void SetTravelingLock(bool locked)
        {
            _isTravelingLocked = locked;
            if (_iconButton != null)
            {
                _iconButton.interactable = _canSelect && !locked;
            }
        }

        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData eventData)
        {
            _isHovered = true;
            if (_boundNode != null)
            {
                OnNodeHoverChanged?.Invoke(_boundNode, _rootRect, true);
            }
        }

        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData eventData)
        {
            _isHovered = false;
            if (_boundNode != null)
            {
                OnNodeHoverChanged?.Invoke(_boundNode, _rootRect, false);
            }
        }

        private void EnsureBuilt()
        {
            if (_isBuilt) return;
            _isBuilt = true;

            _rootRect = GetComponent<RectTransform>();
            if (_rootRect == null)
            {
                _rootRect = gameObject.AddComponent<RectTransform>();
            }
            _rootRect.sizeDelta = new Vector2(204f, 156f);

            _canvasGroup = gameObject.AddComponent<CanvasGroup>();

            // Ground DropShadow beneath unit/medallion
            RectTransform shadowRt = UguiThemeFactory.CreateRect("DropShadow", _rootRect);
            shadowRt.anchorMin = new Vector2(0.5f, 0.5f);
            shadowRt.anchorMax = new Vector2(0.5f, 0.5f);
            shadowRt.anchoredPosition = new Vector2(0f, -18f);
            shadowRt.sizeDelta = new Vector2(76f, 26f);
            _shadowImg = shadowRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            _shadowImg.sprite = ProceduralUnitArtFactory.GetDropShadowSprite();
            _shadowImg.color = new Color(0f, 0f, 0f, 0.55f);
            _shadowImg.raycastTarget = false;

            // Halo pulse ring behind button
            RectTransform haloRt = UguiThemeFactory.CreateRect("HaloRing", _rootRect);
            haloRt.anchorMin = new Vector2(0.5f, 0.5f);
            haloRt.anchorMax = new Vector2(0.5f, 0.5f);
            haloRt.anchoredPosition = new Vector2(0f, 16f);
            haloRt.sizeDelta = new Vector2(116f, 116f);
            _haloRing = haloRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            _haloRing.sprite = UguiThemeFactory.GetCircleSprite();
            _haloRing.raycastTarget = false;
            _haloRing.gameObject.SetActive(false);

            // Crisp circular outline ring
            RectTransform borderRt = UguiThemeFactory.CreateRect("BorderCircle", _rootRect);
            borderRt.anchorMin = new Vector2(0.5f, 0.5f);
            borderRt.anchorMax = new Vector2(0.5f, 0.5f);
            borderRt.anchoredPosition = new Vector2(0f, 16f);
            borderRt.sizeDelta = new Vector2(100f, 100f);
            _borderCircle = borderRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            _borderCircle.sprite = UguiThemeFactory.GetCircleSprite();
            _borderCircle.raycastTarget = false;

            // Procedural Aura Back Glow (Map-only, Elite purple / Boss red)
            RectTransform auraGlowRt = UguiThemeFactory.CreateRect("MapAuraGlow", _rootRect);
            auraGlowRt.anchorMin = new Vector2(0.5f, 0.5f);
            auraGlowRt.anchorMax = new Vector2(0.5f, 0.5f);
            auraGlowRt.anchoredPosition = new Vector2(0f, 34f);
            auraGlowRt.sizeDelta = new Vector2(206f, 224f);
            _auraBackGlow = auraGlowRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            _auraBackGlow.sprite = GetOrCreateAuraGlowSprite();
            _auraBackGlow.raycastTarget = false;
            _auraBackGlow.gameObject.SetActive(false);

            // Procedural Aura Swirl & Sparks Ring (Map-only)
            RectTransform auraSwirlRt = UguiThemeFactory.CreateRect("MapAuraSwirl", _rootRect);
            auraSwirlRt.anchorMin = new Vector2(0.5f, 0.5f);
            auraSwirlRt.anchorMax = new Vector2(0.5f, 0.5f);
            auraSwirlRt.anchoredPosition = new Vector2(0f, 34f);
            auraSwirlRt.sizeDelta = new Vector2(188f, 196f);
            _auraSwirlRing = auraSwirlRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            _auraSwirlRing.sprite = GetOrCreateAuraSwirlSprite();
            _auraSwirlRing.raycastTarget = false;
            _auraSwirlRing.gameObject.SetActive(false);

            // Circular clickable button
            _iconButton = UguiThemeFactory.CreateTmpButton("NodeIconButton", _rootRect, string.Empty, UguiThemeFactory.PanelBg, 12f, true);
            RectTransform btnRt = _iconButton.GetComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(0.5f, 0.5f);
            btnRt.anchorMax = new Vector2(0.5f, 0.5f);
            btnRt.anchoredPosition = new Vector2(0f, 16f);
            btnRt.sizeDelta = new Vector2(88f, 88f);

            TextMeshProUGUI defaultBtnTxt = _iconButton.GetComponentInChildren<TextMeshProUGUI>();
            if (defaultBtnTxt != null) defaultBtnTxt.gameObject.SetActive(false);

            _iconButton.onClick.AddListener(HandleClicked);

            // Node Icon Sprite centered inside button
            RectTransform artRt = UguiThemeFactory.CreateRect("IconArt", btnRt);
            artRt.anchorMin = new Vector2(0.5f, 0.5f);
            artRt.anchorMax = new Vector2(0.5f, 0.5f);
            artRt.sizeDelta = new Vector2(67f, 67f);
            _iconArt = artRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            _iconArt.preserveAspect = true;
            _iconArt.raycastTarget = false;

            // Done Badge (top-right XONG pill)
            UnityEngine.UI.Image doneBg = UguiThemeFactory.CreatePanel(
                "DoneBadge",
                _rootRect,
                new Color(0.11f, 0.54f, 0.31f, 1f),
                true);
            doneBg.raycastTarget = false;
            RectTransform doneRt = doneBg.rectTransform;
            doneRt.anchorMin = new Vector2(0.5f, 0.5f);
            doneRt.anchorMax = new Vector2(0.5f, 0.5f);
            doneRt.anchoredPosition = new Vector2(-78f, -34f);
            doneRt.sizeDelta = new Vector2(46f, 22f);
            _doneBadgeRoot = doneBg.gameObject;

            TextMeshProUGUI doneText = UguiThemeFactory.CreateTmpText(
                "OkText",
                doneRt,
                "XONG",
                11f,
                UguiThemeFactory.TextPrimary,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            doneText.rectTransform.anchorMin = Vector2.zero;
            doneText.rectTransform.anchorMax = Vector2.one;
            doneText.rectTransform.offsetMin = Vector2.zero;
            doneText.rectTransform.offsetMax = Vector2.zero;
            _doneBadgeRoot.SetActive(false);

            // Nameplate beneath marker (228 x 34, warm dark amber-slate with Imagen node type badge)
            UnityEngine.UI.Image plateBg = UguiThemeFactory.CreatePanel(
                "CompactPlate",
                _rootRect,
                new Color(0.08f, 0.09f, 0.11f, 0.95f),
                true);
            plateBg.raycastTarget = false;
            _plateBackground = plateBg;
            RectTransform plateRt = plateBg.rectTransform;
            plateRt.anchorMin = new Vector2(0.5f, 0f);
            plateRt.anchorMax = new Vector2(0.5f, 0f);
            plateRt.pivot = new Vector2(0.5f, 0f);
            plateRt.sizeDelta = new Vector2(228f, 34f);
            plateRt.anchoredPosition = new Vector2(0f, -15f);
            _plateOutline = UguiThemeFactory.CreateOutlineFrame("Outline", plateRt, new Color(0.76f, 0.60f, 0.28f, 0.88f));

            RectTransform badgeRt = UguiThemeFactory.CreateRect("TypeBadgeIcon", plateRt);
            badgeRt.anchorMin = new Vector2(0f, 0.5f);
            badgeRt.anchorMax = new Vector2(0f, 0.5f);
            badgeRt.pivot = new Vector2(0f, 0.5f);
            badgeRt.sizeDelta = new Vector2(24f, 24f);
            badgeRt.anchoredPosition = new Vector2(7f, 0f);
            _typeBadgeIcon = badgeRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            _typeBadgeIcon.preserveAspect = true;
            _typeBadgeIcon.raycastTarget = false;

            _plateText = UguiThemeFactory.CreateTmpText(
                "PlateText",
                plateRt,
                string.Empty,
                14f,
                UguiThemeFactory.TextPrimary,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            _plateText.enableAutoSizing = true;
            _plateText.fontSizeMin = 11f;
            _plateText.fontSizeMax = 16f;
            _plateText.overflowMode = TextOverflowModes.Truncate;
            _plateText.rectTransform.anchorMin = Vector2.zero;
            _plateText.rectTransform.anchorMax = Vector2.one;
            _plateText.rectTransform.offsetMin = new Vector2(34f, 2f);
            _plateText.rectTransform.offsetMax = new Vector2(-8f, -2f);
        }

        private void HandleClicked()
        {
            if (_boundNode != null && _canSelect && !_isTravelingLocked)
            {
                OnNodeClicked?.Invoke(_boundNode);
            }
        }

        private static void SetCircleButtonColor(UnityEngine.UI.Button button, Color normalColor)
        {
            if (button == null) return;
            UnityEngine.UI.ColorBlock colors = button.colors;
            colors.normalColor = normalColor;
            colors.highlightedColor = Color.Lerp(normalColor, Color.white, 0.20f);
            colors.pressedColor = Color.Lerp(normalColor, Color.black, 0.22f);
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = normalColor;
            button.colors = colors;
        }

        private static bool TryResolveEnemyAnimSet(CampaignNode node, out UnitSpriteAnimationSet animSet)
        {
            if (node == null)
            {
                animSet = null;
                return false;
            }

            switch (node.NodeType)
            {
                case CampaignNodeType.Boss:
                    return UnitSpriteAnimationSet.TryGet(TeamSide.Enemy, UnitRole.Guardian, true, out animSet);

                case CampaignNodeType.EliteCombat:
                {
                    int pick = Math.Abs(node.FloorIndex) % 2;
                    UnitRole eliteRole = pick == 0 ? UnitRole.Guardian : UnitRole.Mage;
                    return UnitSpriteAnimationSet.TryGet(TeamSide.Enemy, eliteRole, false, out animSet);
                }

                case CampaignNodeType.Combat:
                {
                    int pick = Math.Abs(node.FloorIndex) % 3;
                    UnitRole role = pick == 0
                        ? UnitRole.Vanguard
                        : (pick == 1 ? UnitRole.Ranger : UnitRole.Medic);
                    return UnitSpriteAnimationSet.TryGet(TeamSide.Enemy, role, false, out animSet);
                }

                default:
                    animSet = null;
                    return false;
            }
        }

        private static Sprite TryLoadCustomNodeSprite(CampaignNodeType nodeType)
        {
            if (_customNodeSpriteCache.TryGetValue(nodeType, out Sprite cached))
            {
                return cached;
            }

            string resourcePath;
            switch (nodeType)
            {
                case CampaignNodeType.Recovery: resourcePath = "UI/CampaignMap/Nodes/MapNode_Recovery"; break;
                case CampaignNodeType.Shop:     resourcePath = "UI/CampaignMap/Nodes/MapNode_Shop"; break;
                case CampaignNodeType.Event:    resourcePath = "UI/CampaignMap/Nodes/MapNode_Event"; break;
                default:                        resourcePath = null; break;
            }

            if (string.IsNullOrEmpty(resourcePath))
            {
                _customNodeSpriteCache[nodeType] = null;
                return null;
            }

            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null || tex.width <= 0 || tex.height <= 0)
            {
                _customNodeSpriteCache[nodeType] = null;
                return null;
            }

            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            Sprite sp = Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                100f);
            sp.name = $"CustomNode_{nodeType}";
            _customNodeSpriteCache[nodeType] = sp;
            return sp;
        }

        private static Sprite GetOrCreateAuraGlowSprite()
        {
            if (_auraGlowSprite != null) return _auraGlowSprite;

            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "MapAuraGlowTex";
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = ((y + 0.5f) / size) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = ((x + 0.5f) / size) * 2f - 1f;
                    // Stretch slightly taller so arcane flame aura rises above shoulders
                    float sx = nx * 1.06f;
                    float sy = (ny - 0.06f) * 0.92f;
                    float r = Mathf.Sqrt(sx * sx + sy * sy);
                    if (r >= 1.0f)
                    {
                        pixels[y * size + x] = Color.clear;
                        continue;
                    }

                    float angle = Mathf.Atan2(sy, sx);
                    float flameMod = 0.14f * Mathf.Sin(angle * 7f + ny * 3.8f) +
                                     0.08f * Mathf.Cos(angle * 11f - ny * 4.5f);
                    float effR = Mathf.Clamp01(r + flameMod * Mathf.Clamp01(r * 1.6f));

                    float innerCore = Mathf.Exp(-effR * effR * 4.0f);
                    float flameRing = Mathf.Exp(-Mathf.Pow((effR - 0.56f) * 3.1f, 2f)) * 0.95f;
                    float outerWisp = Mathf.Exp(-Mathf.Pow((effR - 0.74f) * 4.4f, 2f)) * 0.60f;
                    float edgeFade = Mathf.Clamp01(1f - Mathf.SmoothStep(0.80f, 1.0f, r));
                    float alpha = Mathf.Clamp01((innerCore * 0.95f + flameRing + outerWisp) * edgeFade);

                    float lum = Mathf.Lerp(0.85f, 1.35f, innerCore);
                    pixels[y * size + x] = new Color(Mathf.Min(1f, lum), Mathf.Min(1f, lum), Mathf.Min(1f, lum), alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();

            _auraGlowSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 128f);
            _auraGlowSprite.name = "MapAuraGlowSprite";
            return _auraGlowSprite;
        }

        private static Sprite GetOrCreateAuraSwirlSprite()
        {
            if (_auraSwirlSprite != null) return _auraSwirlSprite;

            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "MapAuraSwirlTex";
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = ((y + 0.5f) / size) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = ((x + 0.5f) / size) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r >= 1.0f || r < 0.25f)
                    {
                        pixels[y * size + x] = Color.clear;
                        continue;
                    }

                    float angle = Mathf.Atan2(ny, nx);
                    float swirlArc1 = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(angle * 3f + r * 7.5f)), 5f);
                    float swirlArc2 = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(angle * 5f - r * 5.0f)), 6f);
                    float band = Mathf.Exp(-Mathf.Pow((r - 0.68f) * 5.2f, 2f));
                    float wisps = (swirlArc1 * 0.72f + swirlArc2 * 0.58f) * band;

                    // Crisp orbiting spark dots
                    float sparkMask = Mathf.Exp(-Mathf.Pow((r - 0.78f) * 14f, 2f)) *
                                      Mathf.Pow(Mathf.Max(0f, Mathf.Sin(angle * 9f)), 14f);

                    float edgeFade = Mathf.Clamp01(1f - Mathf.SmoothStep(0.84f, 1.0f, r));
                    float alpha = Mathf.Clamp01((wisps + sparkMask * 0.95f) * edgeFade);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();

            _auraSwirlSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 128f);
            _auraSwirlSprite.name = "MapAuraSwirlSprite";
            return _auraSwirlSprite;
        }

        private static Sprite GetOrCreateNodeIconSprite(CampaignNodeType nodeType)
        {
            if (_iconSpriteCache.TryGetValue(nodeType, out Sprite cached) && cached != null)
            {
                return cached;
            }

            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = $"MapNodeIcon_{nodeType}";
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float py = ((y + 0.5f) / size) - 0.5f;
                for (int x = 0; x < size; x++)
                {
                    float px = ((x + 0.5f) / size) - 0.5f;
                    pixels[y * size + x] = SampleNodeIconPixel(nodeType, px, py);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();

            Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 128f);
            sprite.name = $"NodeIconSprite_{nodeType}";
            _iconSpriteCache[nodeType] = sprite;
            return sprite;
        }

        private static Color SampleNodeIconPixel(CampaignNodeType nodeType, float px, float py)
        {
            // Medieval medallion base with bronze/gold rim
            float dist = Mathf.Sqrt(px * px + py * py);
            float baseDist = dist - 0.44f;
            float baseAlpha = Mathf.Clamp01((0.01f - baseDist) / 0.02f);
            if (baseAlpha <= 0f) return Color.clear;

            Color centerBg = new Color(0.10f, 0.14f, 0.20f, 0.95f);
            Color rimBronze = new Color(0.72f, 0.56f, 0.28f, 0.95f);
            float rimMask = Mathf.Clamp01((dist - 0.375f) / 0.015f);
            Color bg = Color.Lerp(centerBg, rimBronze, rimMask);
            Color fg = Color.clear;

            switch (nodeType)
            {
                case CampaignNodeType.Combat:
                {
                    float blade1 = SdfSegment(px, py, -0.22f, -0.22f, 0.24f, 0.24f) - 0.032f;
                    float blade2 = SdfSegment(px, py, 0.22f, -0.22f, -0.24f, 0.24f) - 0.032f;
                    float guard1 = SdfSegment(px, py, -0.18f, -0.06f, -0.06f, -0.18f) - 0.024f;
                    float guard2 = SdfSegment(px, py, 0.18f, -0.06f, 0.06f, -0.18f) - 0.024f;
                    float hilts = Mathf.Min(guard1, guard2);
                    float blades = Mathf.Min(blade1, blade2);
                    float d = Mathf.Min(blades, hilts);
                    if (d < 0.01f)
                    {
                        float a = Mathf.Clamp01((0.01f - d) / 0.02f);
                        Color col = hilts <= blades ? new Color(0.96f, 0.55f, 0.18f, 1f) : new Color(0.92f, 0.95f, 1.0f, 1f);
                        fg = new Color(col.r, col.g, col.b, a);
                    }
                    break;
                }

                case CampaignNodeType.EliteCombat:
                {
                    float shieldBody = SdfRoundedBox(px, py + 0.03f, 0.16f, 0.18f, 0.06f);
                    float hornL = SdfTriangle(px + 0.15f, py - 0.17f, 0.07f, 0.11f);
                    float hornR = SdfTriangle(px - 0.15f, py - 0.17f, 0.07f, 0.11f);
                    float eyeL = SdfCircle(px + 0.07f, py - 0.01f, 0.035f);
                    float eyeR = SdfCircle(px - 0.07f, py - 0.01f, 0.035f);
                    float d = Mathf.Min(shieldBody, Mathf.Min(hornL, hornR));
                    if (d < 0.01f)
                    {
                        float a = Mathf.Clamp01((0.01f - d) / 0.02f);
                        Color col = (eyeL < 0f || eyeR < 0f)
                            ? new Color(1.0f, 0.85f, 0.25f, 1f)
                            : new Color(0.96f, 0.36f, 0.18f, 1f);
                        fg = new Color(col.r, col.g, col.b, a);
                    }
                    break;
                }

                case CampaignNodeType.Boss:
                {
                    float crownBase = SdfRoundedBox(px, py + 0.11f, 0.25f, 0.075f, 0.02f);
                    float p1 = SdfTriangle(px, py - 0.09f, 0.08f, 0.17f);
                    float p2 = SdfTriangle(px + 0.17f, py - 0.05f, 0.07f, 0.13f);
                    float p3 = SdfTriangle(px - 0.17f, py - 0.05f, 0.07f, 0.13f);
                    float gem = SdfCircle(px, py + 0.11f, 0.055f);
                    float d = Mathf.Min(crownBase, Mathf.Min(p1, Mathf.Min(p2, p3)));
                    if (d < 0.01f)
                    {
                        float a = Mathf.Clamp01((0.01f - d) / 0.02f);
                        Color col = gem < 0f
                            ? new Color(0.94f, 0.27f, 0.27f, 1f)
                            : new Color(0.96f, 0.62f, 0.04f, 1f);
                        fg = new Color(col.r, col.g, col.b, a);
                    }
                    break;
                }

                case CampaignNodeType.Shop:
                {
                    float coinOuter = SdfCircle(px, py, 0.24f);
                    float coinInner = SdfCircle(px, py, 0.17f);
                    float diamond = SdfDiamond(px, py, 0.10f);
                    if (coinOuter < 0.01f)
                    {
                        float a = Mathf.Clamp01((0.01f - coinOuter) / 0.02f);
                        Color col = diamond < 0f
                            ? new Color(1.0f, 0.96f, 0.72f, 1f)
                            : (coinInner < 0f ? new Color(0.85f, 0.56f, 0.08f, 1f) : new Color(0.98f, 0.78f, 0.20f, 1f));
                        fg = new Color(col.r, col.g, col.b, a);
                    }
                    break;
                }

                case CampaignNodeType.Recovery:
                {
                    float crossV = SdfRoundedBox(px, py, 0.065f, 0.22f, 0.02f);
                    float crossH = SdfRoundedBox(px, py, 0.22f, 0.065f, 0.02f);
                    float ring = Mathf.Abs(SdfCircle(px, py, 0.30f)) - 0.025f;
                    float d = Mathf.Min(Mathf.Min(crossV, crossH), ring);
                    if (d < 0.01f)
                    {
                        float a = Mathf.Clamp01((0.01f - d) / 0.02f);
                        Color col = new Color(0.24f, 0.88f, 0.58f, 1f);
                        fg = new Color(col.r, col.g, col.b, a);
                    }
                    break;
                }

                case CampaignNodeType.Event:
                default:
                {
                    float d1 = SdfRoundedBox(px, py, 0.04f, 0.26f, 0.015f);
                    float d2 = SdfRoundedBox(px, py, 0.26f, 0.04f, 0.015f);
                    float core = SdfDiamond(px, py, 0.13f);
                    float d = Mathf.Min(Mathf.Min(d1, d2), core);
                    if (d < 0.01f)
                    {
                        float a = Mathf.Clamp01((0.01f - d) / 0.02f);
                        Color col = core < 0f
                            ? new Color(0.35f, 0.88f, 0.98f, 1f)
                            : new Color(0.68f, 0.42f, 0.96f, 1f);
                        fg = new Color(col.r, col.g, col.b, a);
                    }
                    break;
                }
            }

            Color finalCol = Color.Lerp(bg, fg, fg.a);
            finalCol.a = baseAlpha;
            return finalCol;
        }

        private static float SdfCircle(float x, float y, float radius)
        {
            return Mathf.Sqrt(x * x + y * y) - radius;
        }

        private static float SdfDiamond(float x, float y, float radius)
        {
            return (Mathf.Abs(x) + Mathf.Abs(y)) * 0.70710678f - radius * 0.70710678f;
        }

        private static float SdfRoundedBox(float x, float y, float halfW, float halfH, float radius)
        {
            float qx = Mathf.Abs(x) - Mathf.Max(0f, halfW - radius);
            float qy = Mathf.Abs(y) - Mathf.Max(0f, halfH - radius);
            float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
            float inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
            return outside + inside - radius;
        }

        private static float SdfTriangle(float x, float y, float halfBase, float halfHeight)
        {
            float ax = Mathf.Abs(x);
            float ny = (y + halfHeight) / Mathf.Max(0.0001f, halfHeight * 2f);
            float allowedWidth = halfBase * (1f - Mathf.Clamp01(ny));
            float horizDist = ax - allowedWidth;
            float vertDist = Mathf.Abs(y) - halfHeight;
            return Mathf.Max(horizDist * 0.85f, vertDist);
        }

        private static float SdfSegment(float px, float py, float ax, float ay, float bx, float by)
        {
            float pax = px - ax;
            float pay = py - ay;
            float bax = bx - ax;
            float bay = by - ay;
            float lenSq = bax * bax + bay * bay;
            float h = lenSq > 0.00001f ? Mathf.Clamp01((pax * bax + pay * bay) / lenSq) : 0f;
            float dx = pax - bax * h;
            float dy = pay - bay * h;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }
    }
}
