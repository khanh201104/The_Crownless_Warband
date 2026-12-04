using System;
using System.Collections.Generic;
using CrownlessWarband.Core.Battle;
using UnityEngine;

namespace CrownlessWarband.Presentation.BattleView
{
    public class BattleArenaBackdropView : MonoBehaviour
    {
        private const string BackdropResourcePrefix = "UI/BattleArena/BattleArena_";
        private const float DefaultOrthoWorldHeight = 10.8f;
        private const float ViewportOverscan = 1.01f;

        private static readonly Dictionary<BiomeType, Sprite> _biomeSprites = new Dictionary<BiomeType, Sprite>(4);

        private GameObject _backdropContainer;
        private SpriteRenderer _backdropRenderer;

        private bool _isBuilt;
        private bool _hasInitializedVisibility;
        private bool _lastVisible;
        private BiomeType _lastBiome;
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
        }

        private void OnDestroy()
        {
            if (_backdropContainer != null)
            {
                Destroy(_backdropContainer);
                _backdropContainer = null;
            }
            _backdropRenderer = null;
            _isBuilt = false;
        }

        public void SetBiomeAndVisible(BiomeType biome, bool visible)
        {
            EnsureBuilt();

            if (_hasInitializedVisibility && _lastVisible == visible && (!visible || _lastBiome == biome))
            {
                return;
            }

            _hasInitializedVisibility = true;
            _lastVisible = visible;

            if (_backdropContainer != null && _backdropContainer.activeSelf != visible)
            {
                _backdropContainer.SetActive(visible);
            }

            if (visible)
            {
                if (_lastBiome != biome || _backdropRenderer.sprite == null)
                {
                    _lastBiome = biome;
                    _backdropRenderer.sprite = GetOrCreateBiomeSprite(biome);
                }
                else
                {
                    _lastBiome = biome;
                }

                FitBackdropToCamera(Camera.main);
            }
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
            _backdropRenderer.sprite = GetOrCreateBiomeSprite(BiomeType.RuinedCity);

            FitBackdropToCamera(Camera.main);
            _isBuilt = true;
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
