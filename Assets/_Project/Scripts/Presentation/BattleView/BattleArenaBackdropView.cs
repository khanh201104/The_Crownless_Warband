using System;
using System.Collections.Generic;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Presentation.UI;
using UnityEngine;

namespace CrownlessWarband.Presentation.BattleView
{
    public class BattleArenaBackdropView : MonoBehaviour
    {
        private const string BackdropResourcePrefix = "UI/BattleArena/BattleArena_";
        private const float DefaultOrthoWorldHeight = 10.8f;
        private const float ViewportOverscan = 1.01f;
        private const int AcidRainDropCount = 44;

        private static readonly Dictionary<BiomeType, Sprite> _biomeSprites = new Dictionary<BiomeType, Sprite>(4);
        private static Sprite _acidRainStreakSprite;

        private GameObject _backdropContainer;
        private SpriteRenderer _backdropRenderer;

        // Procedural Acid Rain Weather VFX (Zero-GC fixed pool)
        private GameObject _acidWeatherContainer;
        private SpriteRenderer _acidTintRenderer;
        private readonly SpriteRenderer[] _rainDrops = new SpriteRenderer[AcidRainDropCount];
        private readonly Vector2[] _rainPos = new Vector2[AcidRainDropCount];
        private readonly float[] _rainSpeed = new float[AcidRainDropCount];
        private WorldModifierType _activeModifier = WorldModifierType.None;

        private bool _isBuilt;
        private bool _hasInitializedVisibility;
        private bool _lastVisible;
        private BiomeType _lastBiome;
        private readonly Sprite[] _arenas = new Sprite[4];
        private int _lastPreset = -1;
        private CampaignAmbient _ambient;
        private float _lastCameraOrthoSize = -1f;
        private float _lastCameraAspect = -1f;

        private void Awake()
        {
            EnsureBuilt();
            SetBiomeAndVisible(BiomeType.RuinedCity, false);
        }

        private void LateUpdate()
        {
            if (!_isBuilt || _backdropContainer == null || !_backdropContainer.activeSelf)
            {
                return;
            }

            Camera cam = Camera.main;
            if (cam == null) return;

            if (!Mathf.Approximately(_lastCameraOrthoSize, cam.orthographicSize) ||
                !Mathf.Approximately(_lastCameraAspect, cam.aspect))
            {
                FitBackdropToCamera(cam);
            }

            if (_activeModifier == WorldModifierType.AcidRain && _acidWeatherContainer != null && _acidWeatherContainer.activeSelf)
            {
                UpdateAcidRainDrops(cam, Time.unscaledDeltaTime);
            }
        }

        private void OnDestroy()
        {
            _ambient?.Dispose();
            foreach (var sprite in _arenas)
                if (sprite != null) Destroy(sprite);
            if (_backdropContainer != null)
            {
                Destroy(_backdropContainer);
                _backdropContainer = null;
            }
            _backdropRenderer = null;
            _isBuilt = false;
        }

        public void SetModifier(WorldModifierType modifier)
        {
            EnsureBuilt();
            _activeModifier = modifier;
            bool showAcidRain = _lastVisible && modifier == WorldModifierType.AcidRain;
            if (_acidWeatherContainer != null && _acidWeatherContainer.activeSelf != showAcidRain)
            {
                _acidWeatherContainer.SetActive(showAcidRain);
            }
        }

        public void SetBiomeAndVisible(BiomeType biome, bool visible, int preset = 0)
        {
            EnsureBuilt();

            if (_hasInitializedVisibility && _lastVisible == visible &&
                (!visible || (_lastBiome == biome && _lastPreset == preset)))
            {
                return;
            }

            _hasInitializedVisibility = true;
            _lastVisible = visible;

            if (_backdropContainer != null && _backdropContainer.activeSelf != visible)
            {
                _backdropContainer.SetActive(visible);
            }
            if (_acidWeatherContainer != null)
            {
                bool showAcidRain = visible && _activeModifier == WorldModifierType.AcidRain;
                if (_acidWeatherContainer.activeSelf != showAcidRain)
                {
                    _acidWeatherContainer.SetActive(showAcidRain);
                }
            }

            if (visible)
            {
                if (_lastPreset != preset || _backdropRenderer.sprite == null || _lastBiome != biome)
                {
                    _lastPreset = preset;
                    Sprite arena = GetArena(preset);
                    _backdropRenderer.sprite = arena != null ? arena : GetOrCreateBiomeSprite(biome);
                    _ambient?.Clear();
                    if (arena != null)
                    {
                        _ambient ??= CampaignAmbient.CreateArenaLayer(_backdropRenderer.transform, arena.bounds.size);
                        _ambient?.BuildArena(preset);
                    }
                }
                _lastBiome = biome;
                FitBackdropToCamera(Camera.main);
            }
        }

        private Sprite GetArena(int preset)
        {
            if (preset < 1 || preset > _arenas.Length) return null;
            // Both runic sectors share the same backdrop, but retain their own ambient effects.
            if (preset == 3) preset = 2;
            int index = preset - 1;
            if (_arenas[index] != null) return _arenas[index];
            var tex = Resources.Load<Texture2D>($"UI/BattleArena/Arena{preset}");
            if (tex == null) return null;
            _arenas[index] = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
                new Vector2(0.5f, 0.5f), tex.height / DefaultOrthoWorldHeight, 0, SpriteMeshType.FullRect);
            return _arenas[index];
        }

        private void EnsureBuilt()
        {
            if (_isBuilt && _backdropContainer != null) return;

            _backdropContainer = new GameObject("ArenaBackdropContainer");
            _backdropContainer.transform.SetParent(transform, false);

            GameObject bgObj = new GameObject("ArenaBackdropSprite");
            bgObj.transform.SetParent(_backdropContainer.transform, false);
            bgObj.transform.localPosition = new Vector3(0f, 0f, 1f);
            _backdropRenderer = bgObj.AddComponent<SpriteRenderer>();
            _backdropRenderer.sortingOrder = -20;

            BuildAcidRainWeather();
            FitBackdropToCamera(Camera.main);
            _isBuilt = true;
        }

        private void BuildAcidRainWeather()
        {
            if (_acidWeatherContainer != null) return;

            _acidWeatherContainer = new GameObject("AcidRainWeatherVfx");
            _acidWeatherContainer.transform.SetParent(_backdropContainer.transform, false);

            // Phủ sương xanh độc nhẹ lên nền trời/sân đấu
            GameObject tintObj = new GameObject("AcidAtmosphereTint");
            tintObj.transform.SetParent(_acidWeatherContainer.transform, false);
            tintObj.transform.localPosition = new Vector3(0f, 0f, 0.5f);
            _acidTintRenderer = tintObj.AddComponent<SpriteRenderer>();
            _acidTintRenderer.sprite = BattlefieldGridView.GetOrCreateDefaultSprite();
            _acidTintRenderer.color = new Color(0.14f, 0.42f, 0.16f, 0.16f);
            _acidTintRenderer.sortingOrder = -18;
            tintObj.transform.localScale = new Vector3(26f, 16f, 1f);

            Sprite streak = GetOrCreateAcidRainStreakSprite();
            System.Random rng = new System.Random(90421);
            for (int i = 0; i < AcidRainDropCount; i++)
            {
                GameObject drop = new GameObject($"AcidDrop_{i}");
                drop.transform.SetParent(_acidWeatherContainer.transform, false);
                drop.transform.localRotation = Quaternion.Euler(0f, 0f, -14f);

                SpriteRenderer sr = drop.AddComponent<SpriteRenderer>();
                sr.sprite = streak;
                float alpha = 0.34f + (float)rng.NextDouble() * 0.36f;
                sr.color = new Color(0.48f, 0.98f, 0.36f, alpha);
                sr.sortingOrder = 45;

                float scaleX = 0.032f + (float)rng.NextDouble() * 0.022f;
                float scaleY = 0.55f + (float)rng.NextDouble() * 0.55f;
                drop.transform.localScale = new Vector3(scaleX, scaleY, 1f);

                float x = -10.5f + (float)rng.NextDouble() * 21.0f;
                float y = -6.0f + (float)rng.NextDouble() * 12.0f;
                _rainPos[i] = new Vector2(x, y);
                _rainSpeed[i] = 7.5f + (float)rng.NextDouble() * 4.5f;
                drop.transform.localPosition = new Vector3(x, y, 0f);
                _rainDrops[i] = sr;
            }

            _acidWeatherContainer.SetActive(false);
        }

        private void UpdateAcidRainDrops(Camera cam, float dt)
        {
            if (dt <= 0f) return;
            float clampedDt = Mathf.Min(dt, 0.05f);
            float halfH = cam != null ? cam.orthographicSize + 1.2f : 6.6f;
            float halfW = cam != null ? (cam.orthographicSize * cam.aspect) + 1.5f : 11.2f;
            Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;

            if (_acidTintRenderer != null)
            {
                _acidTintRenderer.transform.position = new Vector3(camPos.x, camPos.y, 0.5f);
            }

            for (int i = 0; i < AcidRainDropCount; i++)
            {
                SpriteRenderer sr = _rainDrops[i];
                if (sr == null) continue;

                float spd = _rainSpeed[i];
                Vector2 p = _rainPos[i];
                p.x -= spd * 0.24f * clampedDt;
                p.y -= spd * clampedDt;

                if (p.y < -halfH)
                {
                    p.y += halfH * 2f;
                    p.x += 2.6f;
                }
                if (p.x < -halfW) p.x += halfW * 2f;
                else if (p.x > halfW) p.x -= halfW * 2f;

                _rainPos[i] = p;
                sr.transform.position = new Vector3(camPos.x + p.x, camPos.y + p.y, 0f);
            }
        }

        private static Sprite GetOrCreateAcidRainStreakSprite()
        {
            if (_acidRainStreakSprite != null) return _acidRainStreakSprite;

            const int w = 4;
            const int h = 32;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "AcidRainStreakTex",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color[] px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float tY = (float)y / (h - 1);
                // Đầu giọt phía dưới đậm sáng, đuôi trên mờ dần
                float alphaY = Mathf.Sin(tY * Mathf.PI) * (1f - 0.55f * tY);
                for (int x = 0; x < w; x++)
                {
                    float distX = Mathf.Abs((x + 0.5f) / w - 0.5f) * 2f;
                    float alphaX = Mathf.Clamp01(1f - distX * distX);
                    px[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alphaY * alphaX * 1.4f));
                }
            }
            tex.SetPixels(px);
            tex.Apply();

            _acidRainStreakSprite = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), h);
            _acidRainStreakSprite.name = "AcidRainStreakSprite";
            return _acidRainStreakSprite;
        }

        private void FitBackdropToCamera(Camera cam)
        {
            if (_backdropRenderer == null || _backdropRenderer.sprite == null || cam == null)
            {
                return;
            }

            float camHeight = cam.orthographicSize * 2f;
            float camWidth = camHeight * cam.aspect;
            Vector2 spriteSize = _backdropRenderer.sprite.bounds.size;
            if (spriteSize.x <= 0.001f || spriteSize.y <= 0.001f)
            {
                return;
            }

            float uniformScale = Mathf.Max(camWidth / spriteSize.x, camHeight / spriteSize.y) * ViewportOverscan;
            _backdropRenderer.transform.localScale = new Vector3(uniformScale, uniformScale, 1f);
            Vector3 camPos = cam.transform.position;
            _backdropRenderer.transform.position = new Vector3(camPos.x, camPos.y, 1f);

            _lastCameraOrthoSize = cam.orthographicSize;
            _lastCameraAspect = cam.aspect;
        }

        private static Sprite GetOrCreateBiomeSprite(BiomeType biome)
        {
            if (_biomeSprites.TryGetValue(biome, out Sprite cached) && cached != null)
            {
                return cached;
            }

            Texture2D tex = Resources.Load<Texture2D>($"{BackdropResourcePrefix}{biome}");
            if (tex != null)
            {
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Clamp;

                float ppu = Mathf.Max(1f, tex.height / DefaultOrthoWorldHeight);
                Sprite loadedSprite = Sprite.Create(
                    tex,
                    new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f),
                    ppu);
                loadedSprite.name = $"ArenaBiomeSprite_{biome}";
                _biomeSprites[biome] = loadedSprite;
                return loadedSprite;
            }

            return CreateFallbackGradientSprite(biome);
        }

        private static Sprite CreateFallbackGradientSprite(BiomeType biome)
        {
            const int width = 64;
            const int height = 36;

            Color topColor;
            Color bottomColor;
            switch (biome)
            {
                case BiomeType.IndustrialZone:
                    topColor = new Color32(0x4A, 0x2B, 0x18, 255);
                    bottomColor = new Color32(0x27, 0x1C, 0x16, 255);
                    break;
                case BiomeType.LabComplex:
                    topColor = new Color32(0x1D, 0x42, 0x40, 255);
                    bottomColor = new Color32(0x16, 0x29, 0x2A, 255);
                    break;
                default:
                    topColor = new Color32(0x4D, 0x6B, 0x8A, 255);
                    bottomColor = new Color32(0x52, 0x46, 0x35, 255);
                    break;
            }

            Texture2D fallbackTex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            fallbackTex.name = $"ArenaFallbackTex_{biome}";
            fallbackTex.filterMode = FilterMode.Bilinear;
            fallbackTex.wrapMode = TextureWrapMode.Clamp;

            Color[] pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float t = y / (float)(height - 1);
                Color rowColor = Color.Lerp(bottomColor, topColor, t);
                for (int x = 0; x < width; x++)
                {
                    pixels[y * width + x] = rowColor;
                }
            }

            fallbackTex.SetPixels(pixels);
            fallbackTex.Apply();

            Sprite fallbackSprite = Sprite.Create(
                fallbackTex,
                new Rect(0f, 0f, width, height),
                new Vector2(0.5f, 0.5f),
                height / DefaultOrthoWorldHeight);
            fallbackSprite.name = $"ArenaFallbackSprite_{biome}";
            _biomeSprites[biome] = fallbackSprite;
            return fallbackSprite;
        }
    }
}
