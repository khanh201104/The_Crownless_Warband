using System;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Presentation.BattleView;
using TMPro;
using UnityEngine;

namespace CrownlessWarband.Presentation.UI
{
    public enum FloatingTextKind
    {
        NormalDamage = 0,
        HeavyDamage = 1,
        Critical = 2,
        Heal = 3,
        Shield = 4,
        StatusBadge = 5,
        SkillCallout = 6
    }

    /// <summary>
    /// Hệ thống hiển thị chữ nổi chiến đấu (Floating Combat Text) & Banner chiến thuật bằng uGUI TextMeshPro
    /// sử dụng Pool cố định (Zero-GC trong lúc diễn hoạt trận đấu):
    /// - Phóng to cỡ chữ sắc nét (viền đen dày + bóng đổ), thời gian hiển thị 1.9s–2.4s theo unscaledDeltaTime.
    /// - Hỗ trợ hiệu ứng bật nảy (pop-in), rung giật nhẹ cho CRIT/Heavy, quỹ đạo cong và khung badge phát sáng cho hiệu ứng (MARKED, STUN, INTERCEPT...).
    /// </summary>
    public class FloatingTextView : MonoBehaviour
    {
        private const int MaxEntries = 44;

        private struct FloatingTextEntry
        {
            public bool Active;
            public Vector3 WorldPos;
            public string Text;
            public Color Color;
            public FloatingTextKind Kind;
            public float Elapsed;
            public float Duration;
            public float FontSize;
            public float RiseSpeed;
            public float HorizontalVel;
            public float ShakeSeed;
        }

        private sealed class FloatingTextSlotUi
        {
            public GameObject RootObj;
            public RectTransform RootRt;
            public CanvasGroup Group;
            public UnityEngine.UI.Image BadgeBg;
            public UnityEngine.UI.Image BadgeOutline;
            public TextMeshProUGUI Label;
        }

        private readonly FloatingTextEntry[] _entries = new FloatingTextEntry[MaxEntries];
        private readonly FloatingTextSlotUi[] _slots = new FloatingTextSlotUi[MaxEntries];

        private BattleSandboxController _sandboxController;
        private CombatEventPresenter _eventPresenter;
        private bool _refsSearched;

        private Canvas _canvas;
        private RectTransform _canvasRt;

        // Tactical Banner (uGUI TMP)
        private GameObject _bannerObj;
        private RectTransform _bannerRt;
        private CanvasGroup _bannerGroup;
        private UnityEngine.UI.Image _bannerOutline;
        private TextMeshProUGUI _bannerLabel;
        private bool _bannerActive;
        private string _bannerText = string.Empty;
        private Color _bannerColor = Color.white;
        private float _bannerElapsed;
        private float _bannerDuration;

        private void Awake()
        {
            EnsureCanvasAndPool();
        }

        private void OnDestroy()
        {
            if (_canvas != null)
            {
                Destroy(_canvas.gameObject);
                _canvas = null;
            }
        }

        private void Update()
        {
            EnsureReferences();
            EnsureCanvasAndPool();

            bool shouldShow = ShouldDisplayInCurrentState();
            if (_canvas != null && _canvas.gameObject.activeSelf != shouldShow)
            {
                _canvas.gameObject.SetActive(shouldShow);
            }

            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            Camera cam = Camera.main;

            for (int i = 0; i < MaxEntries; i++)
            {
                if (!_entries[i].Active)
                {
                    if (_slots[i] != null && _slots[i].RootObj.activeSelf)
                    {
                        _slots[i].RootObj.SetActive(false);
                    }
                    continue;
                }

                _entries[i].Elapsed += dt;
                float progress = _entries[i].Duration > 0f ? (_entries[i].Elapsed / _entries[i].Duration) : 1f;

                if (progress >= 1f)
                {
                    _entries[i].Active = false;
                    _entries[i].Text = null;
                    if (_slots[i] != null)
                    {
                        _slots[i].RootObj.SetActive(false);
                    }
                    continue;
                }

                // Làm chậm dần tốc độ trôi sau 25% đầu để chữ đứng rõ rất dễ đọc
                float speedEase = progress < 0.25f ? 1.15f : (progress < 0.70f ? 0.32f : 0.45f);
                _entries[i].WorldPos.y += _entries[i].RiseSpeed * speedEase * dt;
                if (Mathf.Abs(_entries[i].HorizontalVel) > 0.001f)
                {
                    float hEase = Mathf.Max(0f, 1f - progress * 1.6f);
                    _entries[i].WorldPos.x += _entries[i].HorizontalVel * hEase * dt;
                }

                if (shouldShow && cam != null && _slots[i] != null)
                {
                    UpdateSlotVisual(i, cam, progress);
                }
            }

            UpdateBannerVisual(dt, shouldShow);
        }

        public void SpawnFloatingText(
            Vector3 worldPos,
            string text,
            Color color,
            float duration = 1.95f,
            int fontSize = 20,
            float riseSpeed = 0.42f)
        {
            FloatingTextKind inferredKind = InferKindFromText(text, fontSize);
            SpawnFloatingText(worldPos, text, color, inferredKind, duration, fontSize, riseSpeed, 0f);
        }

        public void SpawnFloatingText(
            Vector3 worldPos,
            string text,
            Color color,
            FloatingTextKind kind,
            float duration = 2.0f,
            int fontSize = 20,
            float riseSpeed = 0.42f,
            float arcHorizontalVelocity = 0f)
        {
            if (string.IsNullOrEmpty(text)) return;
            EnsureCanvasAndPool();

            int targetIndex = -1;
            int oldestIndex = 0;
            float highestProgress = -1f;
            int overlapCount = 0;

            // Tách hàng thông minh khi nhiều chữ xuất hiện sát nhau (AoE, Crit + Marked, Heal + Shield...)
            for (int i = 0; i < MaxEntries; i++)
            {
                if (!_entries[i].Active)
                {
                    if (targetIndex == -1) targetIndex = i;
                    continue;
                }

                float dx = _entries[i].WorldPos.x - worldPos.x;
                float dy = _entries[i].WorldPos.y - worldPos.y;
                if (dx * dx + dy * dy < 0.28f)
                {
                    overlapCount++;
                    worldPos.y += 0.42f;
                    worldPos.x += (overlapCount % 2 == 1 ? 0.14f : -0.14f);
                }

                float progress = _entries[i].Duration > 0f ? (_entries[i].Elapsed / _entries[i].Duration) : 1f;
                if (progress > highestProgress)
                {
                    highestProgress = progress;
                    oldestIndex = i;
                }
            }

            if (targetIndex == -1)
            {
                targetIndex = oldestIndex;
            }

            float minDur = kind == FloatingTextKind.SkillCallout ? 1.55f : 1.85f;
            float clampedFont = Mathf.Clamp(fontSize, 13, 32);

            _entries[targetIndex] = new FloatingTextEntry
            {
                Active = true,
                WorldPos = worldPos,
                Text = text,
                Color = color,
                Kind = kind,
                Elapsed = 0f,
                Duration = Mathf.Max(minDur, duration),
                FontSize = clampedFont,
                RiseSpeed = riseSpeed,
                HorizontalVel = arcHorizontalVelocity,
                ShakeSeed = (targetIndex * 1.73f) + Time.unscaledTime
            };

            ConfigureSlotAppearance(targetIndex);
        }

        public void SpawnTacticalBanner(string bannerText, Color color, float duration = 2.2f)
        {
            if (string.IsNullOrEmpty(bannerText)) return;
            EnsureCanvasAndPool();

            _bannerActive = true;
            _bannerText = bannerText;
            _bannerColor = color;
            _bannerElapsed = 0f;
            _bannerDuration = Mathf.Max(0.8f, duration);

            if (_bannerLabel != null)
            {
                _bannerLabel.text = bannerText;
                _bannerLabel.color = color;
            }
            if (_bannerOutline != null)
            {
                _bannerOutline.color = new Color(color.r, color.g, color.b, 0.85f);
            }
        }

        public void ClearAll()
        {
            for (int i = 0; i < MaxEntries; i++)
            {
                _entries[i].Active = false;
                _entries[i].Text = null;
                if (_slots[i] != null && _slots[i].RootObj != null)
                {
                    _slots[i].RootObj.SetActive(false);
                }
            }

            _bannerActive = false;
            _bannerText = null;
            if (_bannerObj != null)
            {
                _bannerObj.SetActive(false);
            }
        }

        private void EnsureReferences()
        {
            if (!_refsSearched)
            {
                _refsSearched = true;
                _sandboxController = FindFirstObjectByType<BattleSandboxController>();
                _eventPresenter = FindFirstObjectByType<CombatEventPresenter>();
            }
        }

        private bool ShouldDisplayInCurrentState()
        {
            if (_sandboxController == null) return true;
            if (_sandboxController.ScreenMode != SandboxScreenMode.ActiveBattle || _sandboxController.CurrentState == null)
            {
                return false;
            }
            if (!_sandboxController.IsDebugMode && _sandboxController.IsAnyModalOpen)
            {
                return false;
            }
            return true;
        }

        private void EnsureCanvasAndPool()
        {
            if (_canvas != null) return;

            _canvas = UguiThemeFactory.CreateOverlayCanvas("FloatingCombatTextCanvas", 15);
            _canvasRt = _canvas.GetComponent<RectTransform>();

            // Tắt GraphicRaycaster để chữ nổi không bao giờ cản thao tác chuột trên chiến trường
            UnityEngine.UI.GraphicRaycaster raycaster = _canvas.GetComponent<UnityEngine.UI.GraphicRaycaster>();
            if (raycaster != null)
            {
                raycaster.enabled = false;
            }

            for (int i = 0; i < MaxEntries; i++)
            {
                _slots[i] = CreatePooledSlot(i);
                _slots[i].RootObj.SetActive(false);
            }

            BuildTacticalBanner();
        }

        private FloatingTextSlotUi CreatePooledSlot(int index)
        {
            RectTransform rootRt = UguiThemeFactory.CreateRect($"CombatText_{index}", _canvasRt);
            rootRt.anchorMin = new Vector2(0.5f, 0.5f);
            rootRt.anchorMax = new Vector2(0.5f, 0.5f);
            rootRt.pivot = new Vector2(0.5f, 0.5f);
            rootRt.sizeDelta = new Vector2(280f, 52f);

            CanvasGroup group = rootRt.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            UnityEngine.UI.Image bg = UguiThemeFactory.CreatePanel(
                "BadgeBg",
                rootRt,
                new Color(0.06f, 0.08f, 0.13f, 0.88f),
                true);
            bg.raycastTarget = false;
            RectTransform bgRt = bg.rectTransform;
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;

            UnityEngine.UI.Image outline = UguiThemeFactory.CreateOutlineFrame(
                "BadgeOutline",
                bgRt,
                new Color(1f, 0.8f, 0.25f, 0.88f));
            outline.raycastTarget = false;

            TextMeshProUGUI label = UguiThemeFactory.CreateTmpText(
                "Label",
                rootRt,
                string.Empty,
                26f,
                Color.white,
                TextAnchor.MiddleCenter,
                FontStyle.Bold,
                autoFit: false);
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.outlineWidth = 0.24f;
            label.outlineColor = new Color32(8, 10, 14, 255);
            RectTransform lblRt = label.rectTransform;
            lblRt.anchorMin = Vector2.zero;
            lblRt.anchorMax = Vector2.one;
            lblRt.offsetMin = new Vector2(10f, 2f);
            lblRt.offsetMax = new Vector2(-10f, -2f);

            return new FloatingTextSlotUi
            {
                RootObj = rootRt.gameObject,
                RootRt = rootRt,
                Group = group,
                BadgeBg = bg,
                BadgeOutline = outline,
                Label = label
            };
        }

        private void BuildTacticalBanner()
        {
            UnityEngine.UI.Image bg = UguiThemeFactory.CreatePanel(
                "TacticalBanner",
                _canvasRt,
                new Color(0.05f, 0.07f, 0.12f, 0.90f),
                true);
            bg.raycastTarget = false;
            _bannerObj = bg.gameObject;
            _bannerRt = bg.rectTransform;
            _bannerRt.anchorMin = new Vector2(0.5f, 1f);
            _bannerRt.anchorMax = new Vector2(0.5f, 1f);
            _bannerRt.pivot = new Vector2(0.5f, 1f);
            _bannerRt.sizeDelta = new Vector2(600f, 44f);
            _bannerRt.anchoredPosition = new Vector2(0f, -158f);

            _bannerGroup = bg.gameObject.AddComponent<CanvasGroup>();
            _bannerGroup.blocksRaycasts = false;
            _bannerGroup.interactable = false;

            _bannerOutline = UguiThemeFactory.CreateOutlineFrame("BannerOutline", _bannerRt, new Color(1f, 0.85f, 0.30f, 0.85f));
            _bannerOutline.raycastTarget = false;

            _bannerLabel = UguiThemeFactory.CreateTmpText(
                "BannerLabel",
                _bannerRt,
                string.Empty,
                21f,
                Color.white,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            _bannerLabel.raycastTarget = false;
            _bannerLabel.outlineWidth = 0.20f;
            _bannerLabel.outlineColor = new Color32(6, 8, 12, 255);
            RectTransform lblRt = _bannerLabel.rectTransform;
            lblRt.anchorMin = Vector2.zero;
            lblRt.anchorMax = Vector2.one;
            lblRt.offsetMin = new Vector2(16f, 2f);
            lblRt.offsetMax = new Vector2(-16f, -2f);

            _bannerObj.SetActive(false);
        }

        private void ConfigureSlotAppearance(int index)
        {
            FloatingTextEntry entry = _entries[index];
            FloatingTextSlotUi slot = _slots[index];
            if (slot == null) return;

            slot.Label.text = entry.Text;
            slot.Label.fontSize = entry.FontSize;
            slot.Label.color = entry.Color;

            // Loại bỏ hoàn toàn khung viền chữ nhật & nền xám để giữ màn chiến trường thoáng, chỉ hiển thị chữ nổi viền đen sắc nét
            if (slot.BadgeBg != null)
            {
                slot.BadgeBg.gameObject.SetActive(false);
            }
            slot.RootRt.sizeDelta = new Vector2(260f, 44f);

            if (entry.Kind == FloatingTextKind.Critical ||
                entry.Kind == FloatingTextKind.StatusBadge ||
                entry.Kind == FloatingTextKind.Heal ||
                entry.Kind == FloatingTextKind.Shield)
            {
                slot.RootRt.SetAsLastSibling();
            }

            slot.RootObj.SetActive(true);
        }

        private void UpdateSlotVisual(int index, Camera cam, float progress)
        {
            FloatingTextEntry entry = _entries[index];
            FloatingTextSlotUi slot = _slots[index];

            Vector3 screenPos = cam.WorldToScreenPoint(entry.WorldPos);
            if (screenPos.z <= 0f)
            {
                if (slot.RootObj.activeSelf) slot.RootObj.SetActive(false);
                return;
            }

            if (!slot.RootObj.activeSelf) slot.RootObj.SetActive(true);

            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _canvasRt,
                new Vector2(screenPos.x, screenPos.y),
                null,
                out Vector2 localPos);

            // Hiệu ứng rung giật ngắn cho CRIT / HeavyDamage / StatusBadge / Heal / Shield ở 20% đầu
            if (progress < 0.20f)
            {
                float shakeMag = entry.Kind == FloatingTextKind.Critical
                    ? 7.5f
                    : (entry.Kind == FloatingTextKind.HeavyDamage
                        ? 4.0f
                        : ((entry.Kind == FloatingTextKind.StatusBadge ||
                            entry.Kind == FloatingTextKind.Heal ||
                            entry.Kind == FloatingTextKind.Shield) ? 3.5f : 0f));
                if (shakeMag > 0f)
                {
                    float decay = 1f - (progress / 0.20f);
                    float wave = Mathf.Sin((entry.Elapsed * 68f) + entry.ShakeSeed);
                    localPos.x += wave * shakeMag * decay;
                }
            }

            slot.RootRt.anchoredPosition = localPos;

            // Hiệu ứng Pop-in mạnh rồi đứng rõ ổn định
            float scale = 1f;
            if (progress < 0.14f)
            {
                float t = progress / 0.14f;
                float startScale = entry.Kind == FloatingTextKind.Critical
                    ? 1.72f
                    : (entry.Kind == FloatingTextKind.HeavyDamage
                        ? 1.48f
                        : ((entry.Kind == FloatingTextKind.StatusBadge ||
                            entry.Kind == FloatingTextKind.Heal ||
                            entry.Kind == FloatingTextKind.Shield) ? 1.38f : 1.28f));
                float settleScale = entry.Kind == FloatingTextKind.Critical ? 1.06f : 1.0f;
                scale = Mathf.Lerp(startScale, settleScale, 1f - ((1f - t) * (1f - t)));
            }
            else if (entry.Kind == FloatingTextKind.Critical)
            {
                scale = 1.06f;
            }
            slot.RootRt.localScale = new Vector3(scale, scale, 1f);

            // Giữ rõ 100% alpha suốt 65% đầu thời gian tồn tại, sau đó mờ dần mượt ở 35% cuối
            float alpha = progress > 0.65f
                ? Mathf.Clamp01((1f - progress) / 0.35f)
                : 1f;
            slot.Group.alpha = alpha;
        }

        private void UpdateBannerVisual(float dt, bool shouldShow)
        {
            if (!_bannerActive || _bannerObj == null) return;

            _bannerElapsed += dt;
            if (_bannerElapsed >= _bannerDuration)
            {
                _bannerActive = false;
                _bannerText = null;
                _bannerObj.SetActive(false);
                return;
            }

            bool isPostBattleModalShowing = _sandboxController != null &&
                                            !_sandboxController.IsDebugMode &&
                                            _sandboxController.CurrentState != null &&
                                            TurnManager.IsBattleOver(_sandboxController.CurrentState) &&
                                            (_eventPresenter == null || !_eventPresenter.IsPlayingEvents);

            bool visible = shouldShow && !isPostBattleModalShowing && !string.IsNullOrEmpty(_bannerText);
            if (_bannerObj.activeSelf != visible)
            {
                _bannerObj.SetActive(visible);
            }
            if (!visible) return;

            bool hasBossBar = false;
            if (_sandboxController != null && _sandboxController.CurrentState != null && _sandboxController.CurrentState.Units != null)
            {
                var units = _sandboxController.CurrentState.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    if (units[i] != null && units[i].Team == TeamSide.Enemy && units[i].BossPhase > 0)
                    {
                        hasBossBar = true;
                        break;
                    }
                }
            }

            _bannerRt.anchoredPosition = new Vector2(0f, hasBossBar ? -206f : -154f);

            float t = Mathf.Clamp01(_bannerElapsed / _bannerDuration);
            float alpha = 1f;
            if (t < 0.10f)
            {
                alpha = t / 0.10f;
            }
            else if (t > 0.72f)
            {
                alpha = Mathf.Clamp01((1f - t) / 0.28f);
            }
            _bannerGroup.alpha = alpha;
        }

        private static FloatingTextKind InferKindFromText(string text, int fontSize)
        {
            if (string.IsNullOrEmpty(text)) return FloatingTextKind.NormalDamage;
            if (text.IndexOf("CRIT", StringComparison.OrdinalIgnoreCase) >= 0) return FloatingTextKind.Critical;
            if (text.IndexOf("HP", StringComparison.OrdinalIgnoreCase) >= 0 && text.StartsWith("+")) return FloatingTextKind.Heal;
            if (text.IndexOf("SHD", StringComparison.OrdinalIgnoreCase) >= 0 && text.StartsWith("+")) return FloatingTextKind.Shield;
            if (text.EndsWith("!")) return FloatingTextKind.StatusBadge;
            if (fontSize >= 28) return FloatingTextKind.HeavyDamage;
            return FloatingTextKind.NormalDamage;
        }
    }
}
