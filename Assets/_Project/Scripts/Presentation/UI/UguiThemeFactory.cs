using System;
using System.Collections.Generic;
using CrownlessWarband.Core.Roguelite;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace CrownlessWarband.Presentation.UI
{
    public static class UguiThemeFactory
    {
        public static readonly Color PanelBg = new Color(0.137f, 0.114f, 0.098f, 0.96f);      // #231D19 Dark Walnut
        public static readonly Color PanelBgSoft = new Color(0.180f, 0.149f, 0.129f, 0.94f);  // #2E2621 Warm Espresso
        public static readonly Color PanelCardAlt = new Color(0.220f, 0.184f, 0.161f, 0.96f); // #382F29 Elevated Walnut
        public static readonly Color BorderBronze = new Color(0.549f, 0.435f, 0.302f, 0.92f); // #8C6F4D Antique Bronze
        public static readonly Color PortraitFrameDark = new Color(0.082f, 0.067f, 0.055f, 0.96f); // #15110E Dark Portrait Frame
        public static readonly Color AccentGold = new Color(0.890f, 0.678f, 0.357f, 1f);      // #E3AD5B Honey Gold
        public static readonly Color AllyCyan = new Color(0.32f, 0.78f, 0.88f, 1f);
        public static readonly Color EnemyCrimson = new Color(0.92f, 0.33f, 0.31f, 1f);
        public static readonly Color HpGreen = new Color(0.22f, 0.78f, 0.44f, 1f);
        public static readonly Color ShieldBlue = new Color(0.30f, 0.66f, 0.94f, 1f);
        public static readonly Color EnergyGold = new Color(0.94f, 0.76f, 0.28f, 1f);
        public static readonly Color TextPrimary = new Color(0.969f, 0.937f, 0.886f, 1f);     // #F7EFE2 Warm Cream
        public static readonly Color TextMuted = new Color(0.808f, 0.749f, 0.663f, 1f);       // #CEBFA9 Soft Parchment

        // Phương án A — Gỗ Óc Chó & Đồng Cổ (Warm Parchment & Bronze) dùng thống nhất toàn game
        public static readonly Color CardBgWalnut = new Color(0.169f, 0.137f, 0.114f, 0.96f);      // #2B231D
        public static readonly Color CardBorderBronze = new Color(0.361f, 0.290f, 0.227f, 0.94f);  // #5C4A3A
        public static readonly Color CardSelectedGold = new Color(0.831f, 0.639f, 0.349f, 1f);     // #D4A359
        public static readonly Color StatSandGold = new Color(0.875f, 0.753f, 0.478f, 1f);         // #DFC07A
        public static readonly Color PillWalnutBg = new Color(0.227f, 0.184f, 0.149f, 0.96f);      // #3A2F26
        public static readonly Color PillBronzeBorder = new Color(0.420f, 0.337f, 0.267f, 0.94f);  // #6B5644
        public static readonly Color ButtonPrimaryGold = new Color(0.860f, 0.620f, 0.240f, 1f);     // #DB9E3D Vàng Đồng (CTA chính)
        public static readonly Color ButtonSecondaryWalnut = new Color(0.560f, 0.430f, 0.315f, 1f); // #8F6E50 tint -> Nâu Đồng Ấm (#644C38) nổi rõ trên nền gỗ tối
        public static readonly Color ButtonDangerTerracotta = new Color(0.760f, 0.235f, 0.230f, 1f);// #C23C3B Đỏ Rượu Cảnh Báo (Thoát / Tẩy điểm / Đầu hàng / Xóa)
        public static readonly Color ButtonMutedWalnut = new Color(0.320f, 0.255f, 0.205f, 0.88f);  // #524134 Nâu Tối (nút khóa/phụ mờ)

        /// <summary>
        /// Đồng bộ hóa màu nút bấm toàn game theo Phương án B (Vàng Đồng CTA / Nâu Đồng Ấm điều hướng / Đỏ Rượu cảnh báo),
        /// loại bỏ các nút xanh/tím/cyan rời rạc và tách biệt rõ thao tác nguy hiểm.
        /// </summary>
        public static Color HarmonizeButtonColor(Color requested, bool isGoldSprite = false)
        {
            if (isGoldSprite)
            {
                return Color.white;
            }

            // Giữ nguyên nếu đã truyền đúng token nút phụ Đỏ Rượu Vang hoặc nút mờ
            if (Mathf.Abs(requested.r - ButtonSecondaryWalnut.r) < 0.02f &&
                Mathf.Abs(requested.g - ButtonSecondaryWalnut.g) < 0.02f &&
                Mathf.Abs(requested.b - ButtonSecondaryWalnut.b) < 0.02f)
            {
                return new Color(ButtonSecondaryWalnut.r, ButtonSecondaryWalnut.g, ButtonSecondaryWalnut.b, requested.a);
            }

            if (Mathf.Abs(requested.r - ButtonMutedWalnut.r) < 0.02f &&
                Mathf.Abs(requested.g - ButtonMutedWalnut.g) < 0.02f &&
                Mathf.Abs(requested.b - ButtonMutedWalnut.b) < 0.02f)
            {
                return new Color(ButtonMutedWalnut.r, ButtonMutedWalnut.g, ButtonMutedWalnut.b, requested.a);
            }

            // Nút hành động chính (tông vàng ấm hoặc xanh lá CTA cũ)
            bool isWarmGoldCta = requested.r > 0.56f && requested.g > 0.42f && requested.b < 0.36f;
            bool isGreenCta = requested.g > requested.r + 0.15f && requested.g > 0.44f;
            if (isWarmGoldCta || isGreenCta)
            {
                return new Color(ButtonPrimaryGold.r, ButtonPrimaryGold.g, ButtonPrimaryGold.b, requested.a);
            }

            // Nút cảnh báo / xóa / tẩy điểm / đầu hàng / thoát (tông đỏ rõ)
            if (requested.r > requested.g + 0.16f && requested.r > 0.46f)
            {
                return new Color(ButtonDangerTerracotta.r, ButtonDangerTerracotta.g, ButtonDangerTerracotta.b, requested.a);
            }

            // Nút mờ / bị khóa
            if (requested.a < 0.85f || (requested.r < 0.23f && requested.g < 0.24f && requested.b < 0.28f))
            {
                return new Color(ButtonMutedWalnut.r, ButtonMutedWalnut.g, ButtonMutedWalnut.b, requested.a);
            }

            // Mặc định toàn bộ nút điều hướng phụ về Nâu Đồng Ấm nổi rõ trên nền Gỗ Óc Chó
            return new Color(ButtonSecondaryWalnut.r, ButtonSecondaryWalnut.g, ButtonSecondaryWalnut.b, requested.a);
        }

        private static Font _cachedFont;
        private static TMP_FontAsset _cachedTmpFont;
        private static TMP_FontAsset _buttonFont;
        private static TMP_FontAsset _titleFont;
        private static Sprite _roundedPanelSprite;
        private static Sprite _roundedOutlineSprite;
        private static Sprite _circleSprite;
        private static Sprite _modalFrameSprite;
        private static Sprite _headerBarSprite;
        private static Sprite _footerBarSprite;
        private static Sprite _neutralButtonSprite;
        private static Sprite _compactButtonSprite;
        private static Sprite _goldButtonSprite;
        private static Sprite _characterCardSprite;
        private static Sprite _skillOrbSprite;
        private static Sprite _silverCardSprite;
        private static Sprite _goldCardSprite;
        private static Sprite _diamondCardSprite;
        private static Sprite _supplyCardSprite;
        private static Sprite _shopBackdropSprite;
        private static Sprite _rivetedWalnutButtonSprite;
        private static Sprite _rivetedDangerButtonSprite;
        private static Sprite _rivetedMutedButtonSprite;
        private static Sprite _rivetedTealButtonSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSpriteCaches()
        {
            _cachedFont = null;
            _cachedTmpFont = null;
            _buttonFont = null;
            _titleFont = null;
            _roundedPanelSprite = null;
            _roundedOutlineSprite = null;
            _circleSprite = null;
            _modalFrameSprite = null;
            _headerBarSprite = null;
            _footerBarSprite = null;
            _neutralButtonSprite = null;
            _compactButtonSprite = null;
            _goldButtonSprite = null;
            _characterCardSprite = null;
            _skillOrbSprite = null;
            _silverCardSprite = null;
            _goldCardSprite = null;
            _diamondCardSprite = null;
            _supplyCardSprite = null;
            _shopBackdropSprite = null;
            _rivetedWalnutButtonSprite = null;
            _rivetedDangerButtonSprite = null;
            _rivetedMutedButtonSprite = null;
            _rivetedTealButtonSprite = null;
        }

        public static Font GetDefaultFont()
        {
            if (_cachedFont == null)
                _cachedFont = Resources.Load<Font>("Fonts/BeVietnamPro-600") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return _cachedFont;
        }

        public static Font GetTitleFont() => Resources.Load<Font>("Fonts/Alegreya-800") ?? GetDefaultFont();
        public static Font GetButtonFont() => Resources.Load<Font>("Fonts/BeVietnamPro-700") ?? GetDefaultFont();

        private static TMP_FontAsset CreateUiFont(Font source, TMP_FontAsset fallback)
        {
            if (source == null) return fallback;
            var asset = TMP_FontAsset.CreateFontAsset(source, 90, 9, GlyphRenderMode.SDFAA,
                1024, 1024, AtlasPopulationMode.Dynamic, true);
            if (asset == null) return fallback;

            asset.name = source.name + " SDF";
            ConfigureTmpMaterial(asset.material);
            if (fallback != null && fallback != asset)
            {
                asset.fallbackFontAssetTable ??= new List<TMP_FontAsset>();
                asset.fallbackFontAssetTable.Add(fallback);
            }
            return asset;
        }

        public static TMP_FontAsset GetTmpFontAsset()
        {
            if (_cachedTmpFont == null)
                _cachedTmpFont = CreateUiFont(GetDefaultFont(), TMP_Settings.defaultFontAsset);
            return _cachedTmpFont;
        }

        private static TMP_FontAsset GetLabelFont(string name, FontStyle style, bool button)
        {
            if (!button && (name.EndsWith("Title", StringComparison.Ordinal) ||
                name.EndsWith("Header", StringComparison.Ordinal) ||
                name is "TurnBannerText" or "BannerLabel" or "HeaderSummaryText"))
            {
                if (_titleFont == null)
                    _titleFont = CreateUiFont(GetTitleFont(), GetTmpFontAsset());
                return _titleFont;
            }
            if (button || style == FontStyle.Bold || style == FontStyle.BoldAndItalic)
            {
                if (_buttonFont == null)
                    _buttonFont = CreateUiFont(GetButtonFont(), GetTmpFontAsset());
                return _buttonFont;
            }
            return GetTmpFontAsset();
        }

        private static void ConfigureTmpMaterial(Material mat)
        {
            if (mat == null) return;

            ShaderUtilities.GetShaderPropertyIDs();
            mat.EnableKeyword(ShaderUtilities.Keyword_Outline);
            if (mat.HasProperty(ShaderUtilities.ID_OutlineColor))
            {
                mat.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(6, 10, 18, 235));
            }
            if (mat.HasProperty(ShaderUtilities.ID_OutlineWidth))
            {
                mat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.14f);
            }

            mat.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            if (mat.HasProperty(ShaderUtilities.ID_UnderlayColor))
            {
                mat.SetColor(ShaderUtilities.ID_UnderlayColor, new Color32(0, 0, 0, 175));
            }
            if (mat.HasProperty(ShaderUtilities.ID_UnderlayOffsetX))
            {
                mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.35f);
            }
            if (mat.HasProperty(ShaderUtilities.ID_UnderlayOffsetY))
            {
                mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.55f);
            }
            if (mat.HasProperty(ShaderUtilities.ID_UnderlayDilate))
            {
                mat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.12f);
            }
            if (mat.HasProperty(ShaderUtilities.ID_UnderlaySoftness))
            {
                mat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.35f);
            }
        }

        public static UnityEngine.EventSystems.EventSystem EnsureEventSystem()
        {
            UnityEngine.EventSystems.EventSystem existing = UnityEngine.Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>();
            if (existing != null)
            {
                return existing;
            }

            GameObject go = new GameObject("EventSystem");
            UnityEngine.EventSystems.EventSystem eventSystem = go.AddComponent<UnityEngine.EventSystems.EventSystem>();
            go.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            return eventSystem;
        }

        public static Canvas CreateOverlayCanvas(string name, int sortingOrder = 10)
        {
            EnsureEventSystem();

            GameObject canvasGo = new GameObject(string.IsNullOrEmpty(name) ? "UIOverlayCanvas" : name);
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            UnityEngine.UI.CanvasScaler scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            return canvas;
        }

        public static Sprite GetRoundedPanelSprite()
        {
            if (_roundedPanelSprite != null)
            {
                return _roundedPanelSprite;
            }

            const int size = 32;
            const float radius = 6f;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "UguiRoundedPanelTex";
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float alpha = ComputeRoundedRectAlpha(x + 0.5f, y + 0.5f, size, size, radius);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();

            _roundedPanelSprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0u,
                SpriteMeshType.FullRect,
                new Vector4(6f, 6f, 6f, 6f));
            _roundedPanelSprite.name = "UguiRoundedPanelSprite";
            return _roundedPanelSprite;
        }

        public static Sprite GetRoundedOutlineSprite()
        {
            if (_roundedOutlineSprite != null)
            {
                return _roundedOutlineSprite;
            }

            const int size = 32;
            const float radius = 6f;
            const float borderWidth = 2f;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "UguiRoundedOutlineTex";
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f;
                    float py = y + 0.5f;
                    float outerAlpha = ComputeRoundedRectAlpha(px, py, size, size, radius);
                    float innerAlpha = ComputeRoundedRectAlpha(
                        px - borderWidth,
                        py - borderWidth,
                        size - borderWidth * 2f,
                        size - borderWidth * 2f,
                        Mathf.Max(1f, radius - borderWidth));
                    float alpha = Mathf.Clamp01(outerAlpha - innerAlpha);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();

            _roundedOutlineSprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0u,
                SpriteMeshType.FullRect,
                new Vector4(6f, 6f, 6f, 6f));
            _roundedOutlineSprite.name = "UguiRoundedOutlineSprite";
            return _roundedOutlineSprite;
        }

        public static Sprite GetCircleSprite()
        {
            if (_circleSprite != null)
            {
                return _circleSprite;
            }

            const int size = 64;
            float center = size * 0.5f;
            float radius = center - 1f;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "UguiCircleTex";
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) - center;
                    float dy = (y + 0.5f) - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(radius - dist + 0.5f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();

            _circleSprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                100f);
            _circleSprite.name = "UguiCircleSprite";
            return _circleSprite;
        }

        public static Sprite GetModalFrameSprite()
        {
            return LoadOrCreateThemeSprite(ref _modalFrameSprite, "UI/Theme/UI_Modal_Frame", new Vector4(26f, 26f, 26f, 26f), GetRoundedPanelSprite);
        }

        public static Sprite GetHeaderBarSprite()
        {
            return LoadOrCreateThemeSprite(ref _headerBarSprite, "UI/Theme/UI_Header_Bar", new Vector4(38f, 16f, 38f, 16f), GetRoundedPanelSprite);
        }

        public static Sprite GetFooterBarSprite()
        {
            return LoadOrCreateThemeSprite(ref _footerBarSprite, "UI/Theme/UI_Footer_Bar", new Vector4(20f, 16f, 20f, 16f), GetRoundedPanelSprite);
        }

        public static Sprite GetNeutralButtonSprite()
        {
            return LoadOrCreateThemeSprite(ref _neutralButtonSprite, "UI/Theme/UI_Button_RoyalNeutral", new Vector4(29f, 19f, 29f, 19f), GetCompactButtonSprite);
        }

        private static Sprite GetCompactButtonSprite()
        {
            return LoadOrCreateThemeSprite(ref _compactButtonSprite, "UI/Theme/UI_Button_Neutral", new Vector4(16f, 14f, 16f, 14f), GetRoundedPanelSprite);
        }

        public static Sprite GetGoldButtonSprite()
        {
            return LoadOrCreateThemeSprite(ref _goldButtonSprite, "UI/Theme/UI_Button_Gold", new Vector4(28f, 19f, 28f, 19f), GetRoundedPanelSprite);
        }

        public static Sprite GetRivetedWalnutButtonSprite()
        {
            return LoadOrCreateThemeSprite(ref _rivetedWalnutButtonSprite, "UI/Theme/UI_Button_Riveted_Walnut", new Vector4(28f, 19f, 28f, 19f), GetNeutralButtonSprite);
        }

        public static Sprite GetRivetedDangerButtonSprite()
        {
            return LoadOrCreateThemeSprite(ref _rivetedDangerButtonSprite, "UI/Theme/UI_Button_Riveted_Danger", new Vector4(28f, 19f, 28f, 19f), GetNeutralButtonSprite);
        }

        public static Sprite GetRivetedMutedButtonSprite()
        {
            return LoadOrCreateThemeSprite(ref _rivetedMutedButtonSprite, "UI/Theme/UI_Button_Riveted_Muted", new Vector4(28f, 19f, 28f, 19f), GetNeutralButtonSprite);
        }

        public static Sprite GetRivetedTealButtonSprite()
        {
            return LoadOrCreateThemeSprite(ref _rivetedTealButtonSprite, "UI/Theme/UI_Button_Riveted_Teal", new Vector4(28f, 19f, 28f, 19f), GetNeutralButtonSprite);
        }

        public static bool IsPreColoredButtonSprite(Sprite sprite)
        {
            if (sprite == null) return false;
            return sprite == GetGoldButtonSprite() ||
                   sprite == GetRivetedWalnutButtonSprite() ||
                   sprite == GetRivetedDangerButtonSprite() ||
                   sprite == GetRivetedMutedButtonSprite() ||
                   sprite == GetRivetedTealButtonSprite();
        }

        public static Sprite GetCharacterCardSprite()
        {
            return LoadOrCreateThemeSprite(ref _characterCardSprite, "UI/Theme/UI_Character_Card", new Vector4(18f, 18f, 18f, 18f), GetRoundedPanelSprite);
        }

        public static Sprite GetSkillOrbSprite()
        {
            return LoadOrCreateThemeSprite(ref _skillOrbSprite, "UI/Theme/UI_Skill_Orb", Vector4.zero, GetCircleSprite);
        }

        public static Sprite GetTierCardSprite(RewardTier tier)
        {
            switch (tier)
            {
                case RewardTier.Diamond:
                    return LoadOrCreateThemeSprite(ref _diamondCardSprite, "UI/Theme/UI_Card_Diamond", new Vector4(27f, 27f, 27f, 27f), GetCharacterCardSprite);
                case RewardTier.Gold:
                    return LoadOrCreateThemeSprite(ref _goldCardSprite, "UI/Theme/UI_Card_Gold", new Vector4(24f, 24f, 24f, 24f), GetCharacterCardSprite);
                default:
                    return LoadOrCreateThemeSprite(ref _silverCardSprite, "UI/Theme/UI_Card_Silver", new Vector4(20f, 19f, 20f, 19f), GetCharacterCardSprite);
            }
        }

        public static Sprite GetShopBackdropSprite()
        {
            return LoadOrCreateThemeSprite(ref _shopBackdropSprite, "UI/Theme/UI_Shop_Backdrop", Vector4.zero, GetModalFrameSprite);
        }

        public static Sprite GetSupplyCardSprite()
        {
            return LoadOrCreateThemeSprite(ref _supplyCardSprite, "UI/Theme/UI_Card_SupplyPurple", new Vector4(27f, 27f, 27f, 27f), GetCharacterCardSprite);
        }

        private static Sprite LoadOrCreateThemeSprite(
            ref Sprite cacheField,
            string resourcePath,
            Vector4 border,
            Func<Sprite> fallbackFactory)
        {
            if (cacheField != null)
            {
                return cacheField;
            }

            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null || tex.width <= 0 || tex.height <= 0)
            {
                return fallbackFactory != null ? fallbackFactory() : null;
            }

            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            cacheField = Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                100f,
                0u,
                SpriteMeshType.FullRect,
                border);
            cacheField.name = $"{tex.name}_ThemeSprite";
            return cacheField;
        }

        public static void AttachButtonIcon(UnityEngine.UI.Button btn, Sprite iconSprite, float size = 38f, float inset = 46f, float rightPadding = 42f)
        {
            if (btn == null || iconSprite == null) return;
            RectTransform iconRt = CreateRect("ButtonIcon", btn.transform);
            UnityEngine.UI.Image img = iconRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            img.sprite = iconSprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            iconRt.anchorMin = new Vector2(0f, 0.5f);
            iconRt.anchorMax = new Vector2(0f, 0.5f);
            iconRt.pivot = new Vector2(0f, 0.5f);
            iconRt.sizeDelta = new Vector2(size, size);
            iconRt.anchoredPosition = new Vector2(inset, 0f);

            TextMeshProUGUI lbl = btn.GetComponentInChildren<TextMeshProUGUI>();
            if (lbl != null)
            {
                lbl.alignment = TextAlignmentOptions.Center;
                lbl.textWrappingMode = TextWrappingModes.NoWrap;
                RectTransform lRt = lbl.rectTransform;
                lRt.offsetMin = new Vector2(inset + size + 4f, 2f);
                lRt.offsetMax = new Vector2(-rightPadding, -2f);
            }
        }

        public static RectTransform CreateRect(string name, Transform parent)
        {
            GameObject go = new GameObject(string.IsNullOrEmpty(name) ? "Rect" : name, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            if (parent != null)
            {
                rt.SetParent(parent, false);
            }
            rt.localScale = Vector3.one;
            return rt;
        }

        public static UnityEngine.UI.Image CreateThemedPanel(
            string name,
            Transform parent,
            Sprite sprite,
            Color tint,
            bool sliced = true)
        {
            RectTransform rt = CreateRect(name, parent);
            UnityEngine.UI.Image image = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = tint;
            if (sprite != null)
            {
                image.sprite = sprite;
                image.type = (sliced && sprite.border != Vector4.zero)
                    ? UnityEngine.UI.Image.Type.Sliced
                    : UnityEngine.UI.Image.Type.Simple;
                if (image.type == UnityEngine.UI.Image.Type.Sliced)
                {
                    image.pixelsPerUnitMultiplier = 1f;
                }
            }
            return image;
        }

        public static UnityEngine.UI.Image CreatePanel(string name, Transform parent, Color color, bool rounded = true)
        {
            RectTransform rt = CreateRect(name, parent);
            UnityEngine.UI.Image image = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = color;
            if (rounded)
            {
                image.sprite = GetRoundedPanelSprite();
                image.type = UnityEngine.UI.Image.Type.Sliced;
            }
            return image;
        }

        public static TextAlignmentOptions ConvertAlignment(TextAnchor anchor)
        {
            switch (anchor)
            {
                case TextAnchor.UpperLeft:    return TextAlignmentOptions.TopLeft;
                case TextAnchor.UpperCenter:  return TextAlignmentOptions.Top;
                case TextAnchor.UpperRight:   return TextAlignmentOptions.TopRight;
                case TextAnchor.MiddleLeft:   return TextAlignmentOptions.Left;
                case TextAnchor.MiddleCenter: return TextAlignmentOptions.Center;
                case TextAnchor.MiddleRight:  return TextAlignmentOptions.Right;
                case TextAnchor.LowerLeft:    return TextAlignmentOptions.BottomLeft;
                case TextAnchor.LowerCenter:  return TextAlignmentOptions.Bottom;
                case TextAnchor.LowerRight:   return TextAlignmentOptions.BottomRight;
                default:                      return TextAlignmentOptions.Left;
            }
        }

        public static void ApplyTitleGradient(TextMeshProUGUI tmp, Color topColor, Color bottomColor)
        {
            if (tmp == null) return;
            tmp.enableVertexGradient = true;
            tmp.colorGradient = new VertexGradient(topColor, topColor, bottomColor, bottomColor);
        }

        public static TextMeshProUGUI CreateTmpText(
            string name,
            Transform parent,
            string text,
            float fontSize,
            Color color,
            TextAnchor alignment = TextAnchor.MiddleLeft,
            FontStyle fontStyle = FontStyle.Normal,
            bool buttonLabel = false,
            bool autoFit = true)
        {
            RectTransform rt = CreateRect(name, parent);
            TextMeshProUGUI tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset fontAsset = GetLabelFont(name, fontStyle, buttonLabel);
            if (fontAsset != null)
            {
                tmp.font = fontAsset;
                if (fontAsset.material != null)
                {
                    tmp.fontSharedMaterial = fontAsset.material;
                }
            }
            tmp.text = text ?? string.Empty;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = ConvertAlignment(alignment);
            tmp.fontStyle = (fontStyle == FontStyle.Italic || fontStyle == FontStyle.BoldAndItalic)
                ? FontStyles.Italic
                : FontStyles.Normal;
            // Keep manual line breaks. Single-line actions shrink before wrapping.
            tmp.textWrappingMode = buttonLabel ? TextWrappingModes.NoWrap : TextWrappingModes.Normal;
            if (autoFit)
            {
                tmp.fontSizeMax = fontSize;
                tmp.fontSizeMin = Mathf.Min(fontSize, Mathf.Max(11f, fontSize * 0.74f));
                tmp.enableAutoSizing = true;
            }
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.extraPadding = true;
            tmp.raycastTarget = false;
            return tmp;
        }

        public static UnityEngine.UI.Button CreateTmpButton(
            string name,
            Transform parent,
            string label,
            Color bgColor,
            float fontSize = 20f,
            bool isCircle = false)
        {
            // Retain the plain frame for small selectors, item controls and portrait tabs.
            bool compact = name == "ModePill" || name == "PrevOptionButton" || name == "NextOptionButton"
                || name == "PrevHeroBtn" || name == "NextHeroBtn" || name == "CloseBtn"
                || name.StartsWith("Shard_", StringComparison.Ordinal) || name.StartsWith("Relic_", StringComparison.Ordinal)
                || name.StartsWith("PolicyTab_", StringComparison.Ordinal) || name.StartsWith("PrepTab_", StringComparison.Ordinal);
            Sprite btnSprite = isCircle ? GetSkillOrbSprite() : compact ? GetCompactButtonSprite() : GetNeutralButtonSprite();
            return CreateThemedButton(name, parent, label, btnSprite, bgColor, fontSize, isCircle);
        }

        public static UnityEngine.UI.Button CreateThemedButton(
            string name,
            Transform parent,
            string label,
            Sprite sprite,
            Color bgColor,
            float fontSize = 20f,
            bool isCircle = false)
        {
            RectTransform rt = CreateRect(name, parent);
            UnityEngine.UI.Image bgImage = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
            bgImage.color = Color.white;
            Sprite chosenSprite = sprite != null ? sprite : (isCircle ? GetCircleSprite() : GetRoundedPanelSprite());
            bgImage.sprite = chosenSprite;
            if (isCircle || chosenSprite.border == Vector4.zero)
            {
                bgImage.type = UnityEngine.UI.Image.Type.Simple;
                bgImage.preserveAspect = isCircle;
            }
            else
            {
                bgImage.type = UnityEngine.UI.Image.Type.Sliced;
                bgImage.pixelsPerUnitMultiplier = 1f;
            }

            UnityEngine.UI.Button button = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = bgImage;
            button.transition = UnityEngine.UI.Selectable.Transition.ColorTint;

            // Tắt keyboard/Space navigation mặc định để phím [SPACE] không vô tình bấm lại nút vừa click
            UnityEngine.UI.Navigation noNav = button.navigation;
            noNav.mode = UnityEngine.UI.Navigation.Mode.None;
            button.navigation = noNav;

            bool isPreColoredSprite = IsPreColoredButtonSprite(sprite);
            Color finalBgColor = isCircle ? bgColor : HarmonizeButtonColor(bgColor, isPreColoredSprite);

            UnityEngine.UI.ColorBlock colors = button.colors;
            colors.normalColor = finalBgColor;
            colors.highlightedColor = Color.Lerp(finalBgColor, Color.white, 0.18f);
            colors.pressedColor = Color.Lerp(finalBgColor, Color.black, 0.22f);
            colors.selectedColor = finalBgColor;
            colors.disabledColor = new Color(finalBgColor.r * 0.48f, finalBgColor.g * 0.48f, finalBgColor.b * 0.48f, finalBgColor.a * 0.65f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            TextMeshProUGUI labelText = CreateTmpText(
                "Label",
                rt,
                label,
                fontSize,
                TextPrimary,
                TextAnchor.MiddleCenter,
                FontStyle.Normal,
                buttonLabel: true);
            RectTransform labelRt = labelText.rectTransform;
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = new Vector2(10f, 4f);
            labelRt.offsetMax = new Vector2(-10f, -4f);

            if (isPreColoredSprite && !isCircle)
            {
                // Hub and shop actions can swap between gold and dark sprites after creation.
                void SyncInk()
                {
                    if (labelText == null) return;
                    labelText.color = bgImage.sprite == _goldButtonSprite
                        ? new Color32(55, 25, 7, 255) : TextPrimary;
                }
                SyncInk();
                bgImage.RegisterDirtyVerticesCallback(SyncInk);
            }

            return button;
        }

        public static TMP_InputField CreateTmpInputField(
            string name,
            Transform parent,
            string placeholderText,
            float fontSize = 16f)
        {
            UnityEngine.UI.Image bgImage = CreatePanel(
                string.IsNullOrEmpty(name) ? "InputField" : name,
                parent,
                new Color(0.06f, 0.08f, 0.12f, 0.96f),
                true);
            RectTransform bgRt = bgImage.rectTransform;

            CreateOutlineFrame("Outline", bgRt, new Color(0.28f, 0.36f, 0.48f, 0.9f));

            TMP_InputField inputField = bgRt.gameObject.AddComponent<TMP_InputField>();
            inputField.targetGraphic = bgImage;
            inputField.lineType = TMP_InputField.LineType.SingleLine;

            RectTransform textAreaRt = CreateRect("Text Area", bgRt);
            textAreaRt.anchorMin = Vector2.zero;
            textAreaRt.anchorMax = Vector2.one;
            textAreaRt.offsetMin = new Vector2(12f, 4f);
            textAreaRt.offsetMax = new Vector2(-12f, -4f);
            UnityEngine.UI.RectMask2D mask = textAreaRt.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            mask.padding = new Vector4(-2f, -2f, -2f, -2f);

            TextMeshProUGUI placeholder = CreateTmpText(
                "Placeholder",
                textAreaRt,
                placeholderText,
                fontSize,
                TextMuted,
                TextAnchor.MiddleLeft,
                FontStyle.Italic,
                autoFit: false);
            placeholder.raycastTarget = false;
            placeholder.textWrappingMode = TextWrappingModes.NoWrap;
            placeholder.overflowMode = TextOverflowModes.Truncate;
            RectTransform placeholderRt = placeholder.rectTransform;
            placeholderRt.anchorMin = Vector2.zero;
            placeholderRt.anchorMax = Vector2.one;
            placeholderRt.offsetMin = Vector2.zero;
            placeholderRt.offsetMax = Vector2.zero;

            TextMeshProUGUI inputText = CreateTmpText(
                "Text",
                textAreaRt,
                string.Empty,
                fontSize,
                TextPrimary,
                TextAnchor.MiddleLeft,
                FontStyle.Normal,
                autoFit: false);
            inputText.richText = false;
            inputText.raycastTarget = false;
            inputText.textWrappingMode = TextWrappingModes.NoWrap;
            inputText.overflowMode = TextOverflowModes.Overflow;
            RectTransform textRt = inputText.rectTransform;
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = Vector2.zero;
            textRt.offsetMax = Vector2.zero;

            inputField.textViewport = textAreaRt;
            inputField.textComponent = inputText;
            inputField.placeholder = placeholder;
            TMP_FontAsset fontAsset = GetTmpFontAsset();
            if (fontAsset != null)
            {
                inputField.fontAsset = fontAsset;
            }
            inputField.pointSize = fontSize;
            inputField.customCaretColor = true;
            inputField.caretColor = AccentGold;
            inputField.selectionColor = new Color(0.13f, 0.83f, 0.93f, 0.35f);
            return inputField;
        }

        public static UnityEngine.UI.Slider CreateSlider(
            string name,
            Transform parent,
            float minValue,
            float maxValue,
            float value)
        {
            RectTransform rootRt = CreateRect(name, parent);
            UnityEngine.UI.Slider slider = rootRt.gameObject.AddComponent<UnityEngine.UI.Slider>();
            UnityEngine.UI.Navigation sliderNoNav = slider.navigation;
            sliderNoNav.mode = UnityEngine.UI.Navigation.Mode.None;
            slider.navigation = sliderNoNav;
            slider.minValue = minValue;
            slider.maxValue = maxValue;
            slider.value = value;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;

            // Background
            UnityEngine.UI.Image bgImage = CreatePanel("Background", rootRt, new Color(0.16f, 0.20f, 0.28f, 1f), true);
            RectTransform bgRt = bgImage.rectTransform;
            bgRt.anchorMin = new Vector2(0f, 0.25f);
            bgRt.anchorMax = new Vector2(1f, 0.75f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;

            // Fill Area
            RectTransform fillAreaRt = CreateRect("Fill Area", rootRt);
            fillAreaRt.anchorMin = new Vector2(0f, 0.25f);
            fillAreaRt.anchorMax = new Vector2(1f, 0.75f);
            fillAreaRt.offsetMin = new Vector2(4f, 0f);
            fillAreaRt.offsetMax = new Vector2(-4f, 0f);

            UnityEngine.UI.Image fillImage = CreatePanel("Fill", fillAreaRt, AccentGold, true);
            RectTransform fillRt = fillImage.rectTransform;
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;

            // Handle Slide Area
            RectTransform handleAreaRt = CreateRect("Handle Slide Area", rootRt);
            handleAreaRt.anchorMin = Vector2.zero;
            handleAreaRt.anchorMax = Vector2.one;
            handleAreaRt.offsetMin = new Vector2(8f, 0f);
            handleAreaRt.offsetMax = new Vector2(-8f, 0f);

            RectTransform handleRt = CreateRect("Handle", handleAreaRt);
            handleRt.sizeDelta = new Vector2(20f, 0f);
            UnityEngine.UI.Image handleImage = handleRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            handleImage.sprite = GetCircleSprite();
            handleImage.color = TextPrimary;
            handleImage.preserveAspect = true;

            slider.targetGraphic = handleImage;
            slider.fillRect = fillRt;
            slider.handleRect = handleRt;
            slider.SetValueWithoutNotify(Mathf.Clamp(value, minValue, maxValue));

            return slider;
        }

        public static UnityEngine.UI.Image CreateOutlineFrame(string name, Transform parent, Color borderColor)
        {
            RectTransform rt = CreateRect(string.IsNullOrEmpty(name) ? "Outline" : name, parent);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            UnityEngine.UI.Image outlineImage = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
            outlineImage.sprite = GetRoundedOutlineSprite();
            outlineImage.type = UnityEngine.UI.Image.Type.Sliced;
            outlineImage.color = borderColor;
            outlineImage.raycastTarget = false;
            return outlineImage;
        }

        private static float ComputeRoundedRectAlpha(float px, float py, float width, float height, float radius)
        {
            if (width <= 0f || height <= 0f)
            {
                return 0f;
            }

            float halfW = width * 0.5f;
            float halfH = height * 0.5f;
            float r = Mathf.Clamp(radius, 0f, Mathf.Min(halfW, halfH));
            float qx = Mathf.Abs(px - halfW) - (halfW - r);
            float qy = Mathf.Abs(py - halfH) - (halfH - r);
            float outsideDist = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
            float insideDist = Mathf.Min(Mathf.Max(qx, qy), 0f);
            float signedDist = outsideDist + insideDist - r;
            return Mathf.Clamp01(0.5f - signedDist);
        }
    }
}
