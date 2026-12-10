using System;
using CrownlessWarband.Core.Battle;
using UnityEngine;

namespace CrownlessWarband.Presentation.BattleView
{
    /// <summary>
    /// Đại diện trực quan 2.5D dạng đế chân dẹt nằm sát mặt đất cho một ô lưới đội hình 3x3.
    /// Chỉ hiện mờ trong pha Chuẩn Bị (Turn 1 Planning) và tự động ẩn mượt khi vào Chiến Đấu.
    /// </summary>
    public class FormationSlotView : MonoBehaviour
    {
        private const int TexWidth = 128;
        private const int TexHeight = 64;
        private const float FadeSpeed = 4.5f;

        private static readonly Color HoverBorderColor = new Color(1.00f, 0.86f, 0.42f, 0.55f);
        private static readonly Color HoverFloorColor = new Color(1.00f, 0.84f, 0.36f, 0.16f);

        private static Sprite _perspectiveBracketSprite;
        private static Sprite _perspectiveFillSprite;

        public TeamSide Team { get; private set; }
        public FormationPosition Position { get; private set; }
        public event Action<FormationSlotView> OnSlotClicked;

        private SpriteRenderer _borderRenderer;
        private SpriteRenderer _floorRenderer;
        private BoxCollider2D _collider;

        private Color _baseFloorColor;
        private Color _baseBorderColor;
        private Color _highlightColor;

        private bool _isInitialized;
        private bool _isPreparationPhase = true;
        private bool _isHighlighted;
        private bool _isHovered;

        private float _currentVisibility = 1f;
        private float _targetVisibility = 1f;

        public void Initialize(TeamSide team, FormationPosition pos, Sprite defaultSquareSprite)
        {
            Team = team;
            Position = pos;
            gameObject.name = $"Slot_{team}_{pos.Row}_{pos.Column}";

            _collider = GetComponent<BoxCollider2D>();
            if (_collider == null)
            {
                _collider = gameObject.AddComponent<BoxCollider2D>();
            }
            _collider.size = new Vector2(1.28f, 1.10f);
            _collider.offset = new Vector2(0f, -0.10f);

            if (!_isInitialized)
            {
                GameObject floorObj = new GameObject("TileFloor");
                floorObj.transform.SetParent(transform, false);
                floorObj.transform.localPosition = new Vector3(0f, -0.54f, 0f);
                floorObj.transform.localScale = new Vector3(0.78f, 0.74f, 1f);
                _floorRenderer = floorObj.AddComponent<SpriteRenderer>();
                _floorRenderer.sortingOrder = -5;

                GameObject borderObj = new GameObject("TileBorder");
                borderObj.transform.SetParent(transform, false);
                borderObj.transform.localPosition = new Vector3(0f, -0.54f, 0f);
                borderObj.transform.localScale = new Vector3(0.78f, 0.74f, 1f);
                _borderRenderer = borderObj.AddComponent<SpriteRenderer>();
                _borderRenderer.sortingOrder = -4;

                _isInitialized = true;
            }

            _floorRenderer.sprite = GetPerspectiveFillSprite();
            _borderRenderer.sprite = GetPerspectiveBracketSprite();

            ResolvePreparationColors(team, out _baseBorderColor, out _baseFloorColor);
            _isPreparationPhase = true;
            _currentVisibility = 1f;
            _targetVisibility = 1f;
            _isHovered = false;
            _isHighlighted = false;

            ApplyVisualColors();
        }

        public void SetPhaseVisibility(bool isPreparationPhase)
        {
            _isPreparationPhase = isPreparationPhase;
            _targetVisibility = isPreparationPhase ? 1f : 0f;

            if (!isPreparationPhase)
            {
                _isHovered = false;
            }

            if (_collider != null)
            {
                _collider.enabled = isPreparationPhase;
            }
        }

        public void SetHighlighted(bool highlighted, Color highlightColor)
        {
            if (!_isInitialized) return;
            _isHighlighted = highlighted;
            _highlightColor = highlightColor;
            ApplyVisualColors();
        }

        private void Update()
        {
            if (!_isInitialized) return;

            if (!Mathf.Approximately(_currentVisibility, _targetVisibility))
            {
                _currentVisibility = Mathf.MoveTowards(_currentVisibility, _targetVisibility, FadeSpeed * Time.unscaledDeltaTime);
            }

            ApplyVisualColors();
        }

        private void OnMouseEnter()
        {
            if (!_isPreparationPhase || Team != TeamSide.Player) return;
            _isHovered = true;
            ApplyVisualColors();
        }

        private void OnMouseExit()
        {
            if (!_isHovered) return;
            _isHovered = false;
            ApplyVisualColors();
        }

        private void OnMouseDown()
        {
            if (!_isPreparationPhase) return;
            OnSlotClicked?.Invoke(this);
        }

        private void ApplyVisualColors()
        {
            if (!_isInitialized) return;

            bool visible = _currentVisibility > 0.005f;
            if (_borderRenderer != null) _borderRenderer.enabled = visible;
            if (_floorRenderer != null) _floorRenderer.enabled = visible;
            if (_collider != null) _collider.enabled = visible && _isPreparationPhase;

            if (!visible) return;

            Color targetBorder;
            Color targetFloor;

            if (_isHighlighted)
            {
                targetBorder = new Color(_highlightColor.r, _highlightColor.g, _highlightColor.b, 0.82f);
                targetFloor = new Color(_highlightColor.r, _highlightColor.g, _highlightColor.b, 0.24f);
            }
            else if (_isHovered && _isPreparationPhase && Team == TeamSide.Player)
            {
                targetBorder = HoverBorderColor;
                targetFloor = HoverFloorColor;
            }
            else
            {
                targetBorder = _baseBorderColor;
                targetFloor = _baseFloorColor;
            }

            targetBorder.a *= _currentVisibility;
            targetFloor.a *= _currentVisibility;

            _borderRenderer.color = targetBorder;
            _floorRenderer.color = targetFloor;
        }

        private static void ResolvePreparationColors(TeamSide team, out Color borderColor, out Color floorColor)
        {
            if (team == TeamSide.Player)
            {
                borderColor = new Color(0.28f, 0.90f, 1.00f, 0.88f);
                floorColor = new Color(0.06f, 0.14f, 0.24f, 0.42f);
            }
            else
            {
                borderColor = new Color(1.00f, 0.44f, 0.36f, 0.72f);
                floorColor = new Color(0.28f, 0.06f, 0.05f, 0.30f);
            }
        }

        private static Sprite GetPerspectiveBracketSprite()
        {
            if (_perspectiveBracketSprite != null) return _perspectiveBracketSprite;

            Texture2D tex = new Texture2D(TexWidth, TexHeight, TextureFormat.RGBA32, false);
            tex.name = "SlotPerspectiveBracket25D";
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color[] pixels = new Color[TexWidth * TexHeight];
            const float bottomMargin = 0.04f;
            const float topInset = 0.18f;
            const float minV = 0.08f;
            const float maxV = 0.92f;
            const float strokeX = 0.036f;
            const float strokeY = 0.068f;
            const float cornerArmU = 0.30f;
            const float cornerArmV = 0.36f;

            for (int y = 0; y < TexHeight; y++)
            {
                float v = (y + 0.5f) / TexHeight;
                float tV = Mathf.Clamp01((v - minV) / (maxV - minV));
                float leftU = Mathf.Lerp(bottomMargin, topInset, tV);
                float rightU = 1f - leftU;

                for (int x = 0; x < TexWidth; x++)
                {
                    float u = (x + 0.5f) / TexWidth;
                    float alpha = 0f;

                    if (v >= minV - strokeY && v <= maxV + strokeY &&
                        u >= leftU - strokeX && u <= rightU + strokeX)
                    {
                        float distLeft = Mathf.Abs(u - leftU);
                        float distRight = Mathf.Abs(rightU - u);
                        float distBottom = Mathf.Abs(v - minV);
                        float distTop = Mathf.Abs(maxV - v);

                        bool nearVerticalEdge = (distLeft <= strokeX || distRight <= strokeX) &&
                                                v >= minV - strokeY * 0.5f && v <= maxV + strokeY * 0.5f;
                        bool nearHorizontalEdge = (distBottom <= strokeY || distTop <= strokeY) &&
                                                  u >= leftU - strokeX * 0.5f && u <= rightU + strokeX * 0.5f;

                        bool inCornerU = (u - leftU) <= cornerArmU || (rightU - u) <= cornerArmU;
                        bool inCornerV = (v - minV) <= cornerArmV || (maxV - v) <= cornerArmV;

                        if ((nearVerticalEdge && inCornerV) || (nearHorizontalEdge && inCornerU))
                        {
                            float edgeDistX = nearVerticalEdge ? Mathf.Min(distLeft, distRight) / strokeX : 0f;
                            float edgeDistY = nearHorizontalEdge ? Mathf.Min(distBottom, distTop) / strokeY : 0f;
                            float d = nearVerticalEdge && nearHorizontalEdge
                                ? Mathf.Min(edgeDistX, edgeDistY)
                                : (nearVerticalEdge ? edgeDistX : edgeDistY);
                            alpha = Mathf.Clamp01(1.15f - d * 0.85f);
                        }
                    }

                    pixels[y * TexWidth + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();

            _perspectiveBracketSprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, TexWidth, TexHeight),
                new Vector2(0.5f, 0.5f),
                TexHeight);
            _perspectiveBracketSprite.name = "SlotPerspectiveBracket25D_Sprite";
            return _perspectiveBracketSprite;
        }

        private static Sprite GetPerspectiveFillSprite()
        {
            if (_perspectiveFillSprite != null) return _perspectiveFillSprite;

            Texture2D tex = new Texture2D(TexWidth, TexHeight, TextureFormat.RGBA32, false);
            tex.name = "SlotPerspectiveFill25D";
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color[] pixels = new Color[TexWidth * TexHeight];
            const float bottomMargin = 0.05f;
            const float topInset = 0.185f;
            const float minV = 0.09f;
            const float maxV = 0.91f;

            for (int y = 0; y < TexHeight; y++)
            {
                float v = (y + 0.5f) / TexHeight;
                float tV = Mathf.Clamp01((v - minV) / (maxV - minV));
                float leftU = Mathf.Lerp(bottomMargin, topInset, tV);
                float rightU = 1f - leftU;

                for (int x = 0; x < TexWidth; x++)
                {
                    float u = (x + 0.5f) / TexWidth;
                    float alpha = 0f;

                    if (v >= minV && v <= maxV && u >= leftU && u <= rightU)
                    {
                        float marginU = Mathf.Min(u - leftU, rightU - u);
                        float marginV = Mathf.Min(v - minV, maxV - v);
                        float feather = Mathf.Clamp01(Mathf.Min(marginU * 26f, marginV * 14f));
                        alpha = feather;
                    }

                    pixels[y * TexWidth + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();

            _perspectiveFillSprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, TexWidth, TexHeight),
                new Vector2(0.5f, 0.5f),
                TexHeight);
            _perspectiveFillSprite.name = "SlotPerspectiveFill25D_Sprite";
            return _perspectiveFillSprite;
        }
    }
}
