using System;
using System.Collections.Generic;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Core.Meta;
using CrownlessWarband.Core.Roguelite;
using CrownlessWarband.Presentation.BattleView;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CrownlessWarband.Presentation.UI
{
    /// <summary>
    /// Modal Thông Tin Chi Tiết Nhân Vật (Bảng màu C: Gỗ Óc Chó & Giấy Da Cổ, bố cục rộng 1240x802).
    /// Mở khi double-click nhân vật trong Chuẩn Bị Đội Hình hoặc khung tướng ở Footer Bản Đồ.
    /// - Bên trên: Tên nhân vật, vai trò, vị trí & nút chuyển nhanh giữa 5 tướng.
    /// - Bên trái: Kỹ năng Cây Kỹ Năng + Chiêu Chiến Đấu (ít chữ, bấm icon mở modal chi tiết).
    /// - Ở giữa: Sprite Chibi tĩnh + thanh HP Hiện Tại & Mana Khởi Đầu.
    /// - Bên phải: 6 chỉ số gọn (HP, Attack, Defense, Speed, Armor, Mana) — click từng dòng để đổi giữa tổng và Gốc + Cộng (xanh lá).
    /// - Phía dưới: Dải Di vật hiện có (bấm icon mở modal chi tiết).
    /// </summary>
    public class HeroDetailModalView : MonoBehaviour
    {
        private const int MaxTreeSlots = 4;
        private const int MaxCombatSlots = 3;
        private const int StatRowCount = 6;
        private const int MaxRelicSlots = 24;

        private sealed class TreeSkillSlotUi
        {
            public Button Button;
            public Image Bg;
            public Image Outline;
            public Image IconBg;
            public Image Icon;
            public TextMeshProUGUI NameText;
            public TextMeshProUGUI LevelBadgeText;
            public Image LevelBadgeBg;
            public MetaSkillId BoundSkillId;
            public int BoundLevel;
            public int BoundMaxLevel;
        }

        private sealed class CombatSkillSlotUi
        {
            public Button Button;
            public Image Bg;
            public Image Icon;
            public TextMeshProUGUI NameText;
            public SkillInstance BoundSkill;
        }

        private sealed class StatRowUi
        {
            public Button Button;
            public Image RowBg;
            public TextMeshProUGUI LabelText;
            public TextMeshProUGUI ValueText;
            public int BaseValue;
            public int TotalValue;
            public bool Expanded;
            public bool IsPercent;
        }

        private sealed class RelicSlotUi
        {
            public Button Button;
            public Image Bg;
            public Image Outline;
            public Image Icon;
            public RelicType BoundRelic;
        }

        private struct BaseStatSnapshot
        {
            public int MaxHp;
            public int Attack;
            public int Defense;
            public int Speed;
            public int CritChance;
            public int HealAndShieldPercent;
            public int StartMana;
        }

        [SerializeField] private BattleSandboxController sandboxController;

        private static Dictionary<UnitRole, BaseStatSnapshot> _cachedBaseStats;

        private Canvas _canvas;
        private GameObject _modalRoot;

        // Header
        private TextMeshProUGUI _heroNameText;
        private Image _roleBadgeBg;
        private TextMeshProUGUI _roleBadgeText;
        private TextMeshProUGUI _positionBadgeText;
        private Button _prevHeroButton;
        private Button _nextHeroButton;
        private Button _closeButton;
        private Image _topAccentLine;

        // Left: Learned Skill Tree + Combat Skills
        private readonly TreeSkillSlotUi[] _treeSlots = new TreeSkillSlotUi[MaxTreeSlots];
        private readonly CombatSkillSlotUi[] _combatSlots = new CombatSkillSlotUi[MaxCombatSlots];

        // Center: Static Chibi + HP/Mana bars
        private Image _chibiGlow;
        private Image _chibiImage;
        private RectTransform _hpFillRect;
        private TextMeshProUGUI _hpBarValueText;
        private RectTransform _energyFillRect;
        private TextMeshProUGUI _energyBarValueText;

        // Right: 6 compact clickable Stat rows
        private readonly StatRowUi[] _statRows = new StatRowUi[StatRowCount];

        // Bottom: Relics strip
        private readonly RelicSlotUi[] _relicSlots = new RelicSlotUi[MaxRelicSlots];
        private TextMeshProUGUI _relicEmptyText;

        // Detail Popover Modal (sibling overlay + card so clicks inside card never dismiss it)
        private GameObject _detailPopoverRoot;
        private Image _popoverOutline;
        private Image _popoverIcon;
        private TextMeshProUGUI _popoverTitleText;
        private TextMeshProUGUI _popoverTagText;
        private TextMeshProUGUI _popoverMetaText;
        private TextMeshProUGUI _popoverDescText;

        private bool _isOpen;
        private bool _fromCampaignMap;
        private bool _fromBattlePrep;
        private UiWheelScroller _relicScroller;
        private string _activeUnitId;
        private readonly List<UnitState> _rosterBuffer = new List<UnitState>(8);

        public bool IsOpen => _isOpen;

        private void Awake()
        {
            if (sandboxController == null)
            {
                sandboxController = FindFirstObjectByType<BattleSandboxController>();
            }
            EnsureBaseStatsCache();
            BuildCanvas();
            SetModalVisible(false);
        }

        private void Update()
        {
            if (!_isOpen) return;

            if (sandboxController == null)
            {
                Close();
                return;
            }

            bool keepOpenInBattlePrep = _fromBattlePrep && sandboxController.IsBattlePreparationStage;
            if (!keepOpenInBattlePrep &&
                sandboxController.ScreenMode != SandboxScreenMode.FormationPrep &&
                sandboxController.ScreenMode != SandboxScreenMode.CampaignMap &&
                sandboxController.ScreenMode != SandboxScreenMode.WarbandHub &&
                sandboxController.ScreenMode != SandboxScreenMode.PostBattleReward)
            {
                Close();
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (_detailPopoverRoot != null && _detailPopoverRoot.activeSelf)
                {
                    CloseDetailPopover();
                }
                else
                {
                    Close();
                }
            }
        }

        public void OpenForHero(string unitInstanceId, bool fromCampaignMap, bool fromBattlePrep = false)
        {
            if (sandboxController == null)
            {
                sandboxController = FindFirstObjectByType<BattleSandboxController>();
            }
            if (sandboxController == null) return;

            _fromCampaignMap = fromCampaignMap;
            _fromBattlePrep = fromBattlePrep;
            CollectRoster(_rosterBuffer);
            if (_rosterBuffer.Count == 0) return;

            UnitState target = FindUnitInBuffer(unitInstanceId) ?? _rosterBuffer[0];
            _activeUnitId = target.InstanceId;

            ResetStatExpansions();
            CloseDetailPopover();
            SetModalVisible(true);
            RefreshAll();
            sandboxController.AudioManager?.PlayModalOpen();
        }

        public void Close()
        {
            if (!_isOpen) return;
            CloseDetailPopover();
            SetModalVisible(false);
            sandboxController?.AudioManager?.PlayModalClose();
        }

        public void OpenSkillDetailByIndex(bool isTreeSkill, int index)
        {
            if (!_isOpen) return;
            if (isTreeSkill)
            {
                if (index >= 0 && index < _treeSlots.Length && _treeSlots[index] != null && _treeSlots[index].Button.gameObject.activeSelf)
                {
                    OnClickTreeSkill(index);
                }
            }
            else
            {
                if (index >= 0 && index < _combatSlots.Length && _combatSlots[index] != null && _combatSlots[index].Button.gameObject.activeSelf)
                {
                    OnClickCombatSkill(index);
                }
            }
        }

        public void OpenRelicDetailByIndex(int index)
        {
            if (!_isOpen) return;
            if (index >= 0 && index < _relicSlots.Length && _relicSlots[index] != null && _relicSlots[index].Button.gameObject.activeSelf)
            {
                OnClickRelic(index);
            }
        }

        public void ToggleStatRowByIndex(int index)
        {
            if (!_isOpen) return;
            OnClickStatRow(index);
        }

        private void SetModalVisible(bool visible)
        {
            _isOpen = visible;
            if (_modalRoot != null) _modalRoot.SetActive(visible);
            if (sandboxController != null) sandboxController.IsHeroDetailModalOpen = visible;
        }

        private void ResetStatExpansions()
        {
            for (int i = 0; i < _statRows.Length; i++)
            {
                if (_statRows[i] != null) _statRows[i].Expanded = false;
            }
        }

        private static void EnsureBaseStatsCache()
        {
            if (_cachedBaseStats != null) return;
            _cachedBaseStats = new Dictionary<UnitRole, BaseStatSnapshot>(6);
            List<UnitState> defaults = CampaignGenerator.CreateDefaultPlayerWarband();
            for (int i = 0; i < defaults.Count; i++)
            {
                UnitState u = defaults[i];
                if (u == null) continue;
                _cachedBaseStats[u.Role] = new BaseStatSnapshot
                {
                    MaxHp = u.MaxHP,
                    Attack = u.Attack,
                    Defense = u.Defense,
                    Speed = u.Speed,
                    CritChance = u.EffectiveCritChance,
                    HealAndShieldPercent = 100,
                    StartMana = Math.Max(0, u.CurrentEnergy)
                };
            }
        }

        private static BaseStatSnapshot GetBaseStatsForRole(UnitRole role)
        {
            EnsureBaseStatsCache();
            if (_cachedBaseStats.TryGetValue(role, out BaseStatSnapshot snap))
            {
                return snap;
            }
            return default;
        }

        private void CollectRoster(List<UnitState> output)
        {
            output.Clear();
            if (sandboxController == null) return;

            // Giai đoạn chuẩn bị chiến đấu: lấy đúng đội hình đang đứng trên sân (đã gồm các thay đổi chỉ số trong trận)
            if (_fromBattlePrep && sandboxController.CurrentState != null && sandboxController.CurrentState.Units != null)
            {
                List<UnitState> battleUnits = sandboxController.CurrentState.Units;
                for (int i = 0; i < battleUnits.Count; i++)
                {
                    if (battleUnits[i] != null && battleUnits[i].Team == TeamSide.Player)
                    {
                        output.Add(battleUnits[i]);
                    }
                }
                if (output.Count > 0) return;
            }

            if (_fromCampaignMap && sandboxController.CurrentRun != null && sandboxController.CurrentRun.PlayerRoster != null)
            {
                List<UnitState> roster = sandboxController.CurrentRun.PlayerRoster;
                for (int i = 0; i < roster.Count; i++)
                {
                    if (roster[i] != null && roster[i].Team == TeamSide.Player)
                    {
                        output.Add(roster[i]);
                    }
                }
                if (output.Count > 0) return;
            }

            BattleState prep = sandboxController.FormationPrepState;
            if (prep != null && prep.Units != null)
            {
                for (int i = 0; i < prep.Units.Count; i++)
                {
                    if (prep.Units[i] != null && prep.Units[i].Team == TeamSide.Player)
                    {
                        output.Add(prep.Units[i]);
                    }
                }
                if (output.Count > 0) return;
            }

            if (sandboxController.CurrentRun != null && sandboxController.CurrentRun.PlayerRoster != null)
            {
                List<UnitState> runRoster = sandboxController.CurrentRun.PlayerRoster;
                for (int i = 0; i < runRoster.Count; i++)
                {
                    if (runRoster[i] != null && runRoster[i].Team == TeamSide.Player)
                    {
                        output.Add(runRoster[i]);
                    }
                }
                if (output.Count > 0) return;
            }

            List<UnitState> fallbackRoster = CampaignGenerator.CreateDefaultPlayerWarband();
            MetaSkillCatalog.ApplyMetaStatBonusesToRoster(fallbackRoster, sandboxController.MetaState);
            for (int i = 0; i < fallbackRoster.Count; i++)
            {
                if (fallbackRoster[i] != null && fallbackRoster[i].Team == TeamSide.Player)
                {
                    output.Add(fallbackRoster[i]);
                }
            }
        }

        private UnitState FindUnitInBuffer(string unitId)
        {
            if (string.IsNullOrEmpty(unitId)) return null;
            for (int i = 0; i < _rosterBuffer.Count; i++)
            {
                if (_rosterBuffer[i].InstanceId == unitId) return _rosterBuffer[i];
            }
            return null;
        }

        private void BuildCanvas()
        {
            _canvas = UguiThemeFactory.CreateOverlayCanvas("HeroDetailModalCanvas", 55);
            RectTransform root = _canvas.GetComponent<RectTransform>();

            // Plain container (NO Button here!) so Dimmer & Card are SIBLINGS — clicks inside Card NEVER close the modal!
            RectTransform modalContainer = UguiThemeFactory.CreateRect("HeroDetailModalRoot", root);
            StretchFull(modalContainer, 0f, 0f);
            _modalRoot = modalContainer.gameObject;

            // Sibling 0: Full-screen dimmer backdrop (ONLY catches clicks OUTSIDE the modal card)
            Image dimmer = UguiThemeFactory.CreatePanel("HeroDetailDimmer", modalContainer, new Color(0.04f, 0.03f, 0.025f, 0.78f), false);
            StretchFull(dimmer.rectTransform, 0f, 0f);
            Button dimmerBtn = dimmer.gameObject.AddComponent<Button>();
            dimmerBtn.transition = Selectable.Transition.None;
            dimmerBtn.onClick.AddListener(Close);

            // Sibling 1: Modal card (1240 x 802 — Palette C, +20% so với 1032 x 668)
            Image card = UguiThemeFactory.CreateThemedPanel(
                "HeroDetailCard",
                modalContainer,
                UguiThemeFactory.GetModalFrameSprite(),
                Color.white);
            card.raycastTarget = true;
            RectTransform cardRt = card.rectTransform;
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(1240f, 802f);
            cardRt.anchoredPosition = Vector2.zero;

            // Top class accent bar
            _topAccentLine = UguiThemeFactory.CreatePanel("TopAccent", cardRt, UguiThemeFactory.AccentGold, false);
            _topAccentLine.raycastTarget = false;
            RectTransform taRt = _topAccentLine.rectTransform;
            taRt.anchorMin = new Vector2(0f, 1f);
            taRt.anchorMax = new Vector2(1f, 1f);
            taRt.pivot = new Vector2(0.5f, 1f);
            taRt.offsetMin = new Vector2(26f, -22f);
            taRt.offsetMax = new Vector2(-26f, -17f);

            BuildHeader(cardRt);
            BuildBodyColumns(cardRt);
            BuildBottomRelicsStrip(cardRt);
            BuildDetailPopover(cardRt);
        }

        private void BuildHeader(RectTransform cardRt)
        {
            Image hdrBg = UguiThemeFactory.CreatePanel("HeaderBar", cardRt, UguiThemeFactory.PanelBgSoft, true);
            hdrBg.raycastTarget = false;
            RectTransform hRt = hdrBg.rectTransform;
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.offsetMin = new Vector2(28f, -110f);
            hRt.offsetMax = new Vector2(-28f, -26f);
            UguiThemeFactory.CreateOutlineFrame("HdrOutline", hRt, new Color(0.549f, 0.435f, 0.302f, 0.55f));

            // Prev button (<)
            _prevHeroButton = UguiThemeFactory.CreateTmpButton("PrevHeroBtn", hRt, "<", new Color(0.36f, 0.29f, 0.23f, 1f), 24f, true);
            RectTransform prevRt = _prevHeroButton.GetComponent<RectTransform>();
            prevRt.anchorMin = new Vector2(0f, 0.5f);
            prevRt.anchorMax = new Vector2(0f, 0.5f);
            prevRt.pivot = new Vector2(0f, 0.5f);
            prevRt.sizeDelta = new Vector2(52f, 52f);
            prevRt.anchoredPosition = new Vector2(16f, 0f);
            UguiThemeFactory.CreateOutlineFrame("Outline", prevRt, UguiThemeFactory.BorderBronze);
            _prevHeroButton.onClick.AddListener(() => StepHero(-1));

            // Hero Name
            _heroNameText = UguiThemeFactory.CreateTmpText(
                "HeroName",
                hRt,
                "ARTHUR",
                36f,
                UguiThemeFactory.TextPrimary,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            RectTransform nameRt = _heroNameText.rectTransform;
            nameRt.anchorMin = new Vector2(0f, 0.5f);
            nameRt.anchorMax = new Vector2(0f, 0.5f);
            nameRt.pivot = new Vector2(0f, 0.5f);
            nameRt.sizeDelta = new Vector2(248f, 58f);
            nameRt.anchoredPosition = new Vector2(86f, 0f);

            // Role badge
            _roleBadgeBg = UguiThemeFactory.CreatePanel("RoleBadge", hRt, new Color(0.24f, 0.34f, 0.44f, 0.92f), true);
            _roleBadgeBg.raycastTarget = false;
            RectTransform rbRt = _roleBadgeBg.rectTransform;
            rbRt.anchorMin = new Vector2(0f, 0.5f);
            rbRt.anchorMax = new Vector2(0f, 0.5f);
            rbRt.pivot = new Vector2(0f, 0.5f);
            rbRt.sizeDelta = new Vector2(150f, 42f);
            rbRt.anchoredPosition = new Vector2(344f, 0f);
            _roleBadgeText = UguiThemeFactory.CreateTmpText("RoleTxt", rbRt, "Hộ Vệ", 19f, UguiThemeFactory.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            StretchFull(_roleBadgeText.rectTransform, 6f, 2f);

            // Position badge
            Image posBg = UguiThemeFactory.CreatePanel("PosBadge", hRt, UguiThemeFactory.PanelCardAlt, true);
            posBg.raycastTarget = false;
            RectTransform pbRt = posBg.rectTransform;
            pbRt.anchorMin = new Vector2(0f, 0.5f);
            pbRt.anchorMax = new Vector2(0f, 0.5f);
            pbRt.pivot = new Vector2(0f, 0.5f);
            pbRt.sizeDelta = new Vector2(172f, 42f);
            pbRt.anchoredPosition = new Vector2(508f, 0f);
            UguiThemeFactory.CreateOutlineFrame("Outline", pbRt, new Color(0.549f, 0.435f, 0.302f, 0.65f));
            _positionBadgeText = UguiThemeFactory.CreateTmpText("PosTxt", pbRt, "Trước • Ô 1", 18.5f, UguiThemeFactory.AccentGold, TextAnchor.MiddleCenter, FontStyle.Bold);
            StretchFull(_positionBadgeText.rectTransform, 6f, 2f);

            // Next button (>)
            _nextHeroButton = UguiThemeFactory.CreateTmpButton("NextHeroBtn", hRt, ">", new Color(0.36f, 0.29f, 0.23f, 1f), 24f, true);
            RectTransform nextRt = _nextHeroButton.GetComponent<RectTransform>();
            nextRt.anchorMin = new Vector2(0f, 0.5f);
            nextRt.anchorMax = new Vector2(0f, 0.5f);
            nextRt.pivot = new Vector2(0f, 0.5f);
            nextRt.sizeDelta = new Vector2(52f, 52f);
            nextRt.anchoredPosition = new Vector2(696f, 0f);
            UguiThemeFactory.CreateOutlineFrame("Outline", nextRt, UguiThemeFactory.BorderBronze);
            _nextHeroButton.onClick.AddListener(() => StepHero(1));

            // Close button (X)
            _closeButton = UguiThemeFactory.CreateTmpButton("CloseBtn", hRt, "X", new Color(0.60f, 0.24f, 0.20f, 1f), 23f, true);
            RectTransform clRt = _closeButton.GetComponent<RectTransform>();
            clRt.anchorMin = new Vector2(1f, 0.5f);
            clRt.anchorMax = new Vector2(1f, 0.5f);
            clRt.pivot = new Vector2(1f, 0.5f);
            clRt.sizeDelta = new Vector2(52f, 52f);
            clRt.anchoredPosition = new Vector2(-16f, 0f);
            UguiThemeFactory.CreateOutlineFrame("Outline", clRt, new Color(0.86f, 0.50f, 0.42f, 0.85f));
            _closeButton.onClick.AddListener(Close);
        }

        private void BuildBodyColumns(RectTransform cardRt)
        {
            RectTransform bodyRt = UguiThemeFactory.CreateRect("BodyColumns", cardRt);
            bodyRt.anchorMin = new Vector2(0f, 0f);
            bodyRt.anchorMax = new Vector2(1f, 1f);
            bodyRt.offsetMin = new Vector2(28f, 132f);
            bodyRt.offsetMax = new Vector2(-28f, -124f);

            BuildLeftSkillsColumn(bodyRt);
            BuildCenterHeroColumn(bodyRt);
            BuildRightStatsColumn(bodyRt);
        }

        private void BuildLeftSkillsColumn(RectTransform bodyRt)
        {
            Image colBg = UguiThemeFactory.CreatePanel("LeftSkillsCol", bodyRt, UguiThemeFactory.PanelBgSoft, true);
            RectTransform colRt = colBg.rectTransform;
            colRt.anchorMin = new Vector2(0f, 0f);
            colRt.anchorMax = new Vector2(0f, 1f);
            colRt.pivot = new Vector2(0f, 0.5f);
            colRt.sizeDelta = new Vector2(418f, 0f);
            colRt.anchoredPosition = Vector2.zero;
            UguiThemeFactory.CreateOutlineFrame("Outline", colRt, new Color(0.549f, 0.435f, 0.302f, 0.48f));

            TextMeshProUGUI treeTitle = UguiThemeFactory.CreateTmpText(
                "TreeSkillsHeader",
                colRt,
                "CÂY KỸ NĂNG",
                18f,
                UguiThemeFactory.AccentGold,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            SetTopRect(treeTitle.rectTransform, 14f, 32f, 16f);

            float rowTop = 52f;
            const float rowH = 70f;
            const float rowGap = 8f;
            for (int i = 0; i < MaxTreeSlots; i++)
            {
                int captured = i;
                TreeSkillSlotUi slot = new TreeSkillSlotUi();

                Image bg = UguiThemeFactory.CreatePanel($"TreeSkill_{i}", colRt, UguiThemeFactory.PanelCardAlt, true);
                RectTransform rRt = bg.rectTransform;
                rRt.anchorMin = new Vector2(0f, 1f);
                rRt.anchorMax = new Vector2(1f, 1f);
                rRt.pivot = new Vector2(0.5f, 1f);
                rRt.offsetMin = new Vector2(14f, -(rowTop + i * (rowH + rowGap) + rowH));
                rRt.offsetMax = new Vector2(-14f, -(rowTop + i * (rowH + rowGap)));

                slot.Bg = bg;
                slot.Outline = UguiThemeFactory.CreateOutlineFrame("Outline", rRt, new Color(0.549f, 0.435f, 0.302f, 0.60f));

                Button btn = bg.gameObject.AddComponent<Button>();
                btn.targetGraphic = bg;
                btn.onClick.AddListener(() => OnClickTreeSkill(captured));
                slot.Button = btn;

                slot.IconBg = UguiThemeFactory.CreatePanel("IconBg", rRt, UguiThemeFactory.PortraitFrameDark, true);
                slot.IconBg.raycastTarget = false;
                RectTransform ibRt = slot.IconBg.rectTransform;
                ibRt.anchorMin = new Vector2(0f, 0.5f);
                ibRt.anchorMax = new Vector2(0f, 0.5f);
                ibRt.pivot = new Vector2(0f, 0.5f);
                ibRt.sizeDelta = new Vector2(52f, 52f);
                ibRt.anchoredPosition = new Vector2(9f, 0f);

                slot.Icon = UguiThemeFactory.CreatePanel("Icon", ibRt, Color.white, false);
                slot.Icon.preserveAspect = true;
                slot.Icon.raycastTarget = false;
                StretchFull(slot.Icon.rectTransform, 4f, 4f);

                slot.NameText = UguiThemeFactory.CreateTmpText(
                    "Name",
                    rRt,
                    string.Empty,
                    18f,
                    UguiThemeFactory.TextPrimary,
                    TextAnchor.MiddleLeft,
                    FontStyle.Bold);
                slot.NameText.enableAutoSizing = true;
                slot.NameText.textWrappingMode = TextWrappingModes.NoWrap;
                slot.NameText.fontSizeMin = 15f;
                slot.NameText.fontSizeMax = 18.5f;
                slot.NameText.overflowMode = TextOverflowModes.Ellipsis;
                RectTransform ntRt = slot.NameText.rectTransform;
                ntRt.anchorMin = new Vector2(0f, 0f);
                ntRt.anchorMax = new Vector2(1f, 1f);
                ntRt.offsetMin = new Vector2(70f, 5f);
                ntRt.offsetMax = new Vector2(-98f, -5f);

                slot.LevelBadgeBg = UguiThemeFactory.CreatePanel("LvBg", rRt, new Color(0.32f, 0.25f, 0.16f, 0.95f), true);
                slot.LevelBadgeBg.raycastTarget = false;
                RectTransform lbRt = slot.LevelBadgeBg.rectTransform;
                lbRt.anchorMin = new Vector2(1f, 0.5f);
                lbRt.anchorMax = new Vector2(1f, 0.5f);
                lbRt.pivot = new Vector2(1f, 0.5f);
                lbRt.sizeDelta = new Vector2(82f, 32f);
                lbRt.anchoredPosition = new Vector2(-10f, 0f);

                slot.LevelBadgeText = UguiThemeFactory.CreateTmpText(
                    "LvTxt",
                    lbRt,
                    "Lv.0/3",
                    15.5f,
                    UguiThemeFactory.AccentGold,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                StretchFull(slot.LevelBadgeText.rectTransform, 2f, 2f);

                _treeSlots[i] = slot;
            }

            Image div = UguiThemeFactory.CreatePanel("LeftDiv", colRt, new Color(0.549f, 0.435f, 0.302f, 0.35f), false);
            div.raycastTarget = false;
            SetTopRect(div.rectTransform, 374f, 2f, 16f);

            TextMeshProUGUI combatTitle = UguiThemeFactory.CreateTmpText(
                "CombatSkillsHeader",
                colRt,
                "CHIÊU CHIẾN ĐẤU",
                17.5f,
                UguiThemeFactory.AccentGold,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            SetTopRect(combatTitle.rectTransform, 384f, 28f, 16f);

            RectTransform combatRow = UguiThemeFactory.CreateRect("CombatSkillsRow", colRt);
            combatRow.anchorMin = new Vector2(0f, 0f);
            combatRow.anchorMax = new Vector2(1f, 0f);
            combatRow.pivot = new Vector2(0.5f, 0f);
            combatRow.offsetMin = new Vector2(14f, 14f);
            combatRow.offsetMax = new Vector2(-14f, 122f);

            HorizontalLayoutGroup hlg = combatRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            for (int i = 0; i < MaxCombatSlots; i++)
            {
                int captured = i;
                CombatSkillSlotUi cSlot = new CombatSkillSlotUi();
                Image bg = UguiThemeFactory.CreatePanel($"CombatSkill_{i}", combatRow, UguiThemeFactory.PanelCardAlt, true);
                UguiThemeFactory.CreateOutlineFrame("Outline", bg.rectTransform, new Color(0.549f, 0.435f, 0.302f, 0.55f));
                Button btn = bg.gameObject.AddComponent<Button>();
                btn.targetGraphic = bg;
                btn.onClick.AddListener(() => OnClickCombatSkill(captured));
                cSlot.Button = btn;
                cSlot.Bg = bg;

                Image icBg = UguiThemeFactory.CreatePanel("IcBg", bg.rectTransform, UguiThemeFactory.PortraitFrameDark, true);
                icBg.raycastTarget = false;
                RectTransform ibRt = icBg.rectTransform;
                ibRt.anchorMin = new Vector2(0.5f, 1f);
                ibRt.anchorMax = new Vector2(0.5f, 1f);
                ibRt.pivot = new Vector2(0.5f, 1f);
                ibRt.sizeDelta = new Vector2(56f, 56f);
                ibRt.anchoredPosition = new Vector2(0f, -10f);

                cSlot.Icon = UguiThemeFactory.CreatePanel("Ic", ibRt, Color.white, false);
                cSlot.Icon.preserveAspect = true;
                cSlot.Icon.raycastTarget = false;
                StretchFull(cSlot.Icon.rectTransform, 4f, 4f);

                cSlot.NameText = UguiThemeFactory.CreateTmpText(
                    "Name",
                    bg.rectTransform,
                    string.Empty,
                    15.5f,
                    UguiThemeFactory.TextPrimary,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                cSlot.NameText.enableAutoSizing = true;
                cSlot.NameText.fontSizeMin = 13f;
                cSlot.NameText.fontSizeMax = 16f;
                cSlot.NameText.overflowMode = TextOverflowModes.Ellipsis;
                RectTransform nRt = cSlot.NameText.rectTransform;
                nRt.anchorMin = new Vector2(0f, 0f);
                nRt.anchorMax = new Vector2(1f, 0f);
                nRt.pivot = new Vector2(0.5f, 0f);
                nRt.offsetMin = new Vector2(5f, 7f);
                nRt.offsetMax = new Vector2(-5f, 36f);

                _combatSlots[i] = cSlot;
            }
        }

        private void BuildCenterHeroColumn(RectTransform bodyRt)
        {
            Image colBg = UguiThemeFactory.CreatePanel("CenterHeroCol", bodyRt, UguiThemeFactory.PanelBgSoft, true);
            RectTransform colRt = colBg.rectTransform;
            colRt.anchorMin = new Vector2(0f, 0f);
            colRt.anchorMax = new Vector2(0f, 1f);
            colRt.pivot = new Vector2(0f, 0.5f);
            colRt.sizeDelta = new Vector2(386f, 0f);
            colRt.anchoredPosition = new Vector2(434f, 0f);
            UguiThemeFactory.CreateOutlineFrame("Outline", colRt, new Color(0.549f, 0.435f, 0.302f, 0.55f));

            Image stageBg = UguiThemeFactory.CreatePanel("ChibiStage", colRt, new Color(0.10f, 0.082f, 0.070f, 0.94f), true);
            stageBg.raycastTarget = false;
            RectTransform stRt = stageBg.rectTransform;
            stRt.anchorMin = new Vector2(0f, 0f);
            stRt.anchorMax = new Vector2(1f, 1f);
            stRt.offsetMin = new Vector2(16f, 158f);
            stRt.offsetMax = new Vector2(-16f, -16f);
            UguiThemeFactory.CreateOutlineFrame("Outline", stRt, new Color(0.549f, 0.435f, 0.302f, 0.38f));

            _chibiGlow = UguiThemeFactory.CreateThemedPanel("Glow", stRt, UguiThemeFactory.GetCircleSprite(), new Color(0.89f, 0.68f, 0.36f, 0.18f), false);
            _chibiGlow.raycastTarget = false;
            RectTransform glRt = _chibiGlow.rectTransform;
            glRt.anchorMin = new Vector2(0.5f, 0.5f);
            glRt.anchorMax = new Vector2(0.5f, 0.5f);
            glRt.pivot = new Vector2(0.5f, 0.5f);
            glRt.sizeDelta = new Vector2(258f, 258f);
            glRt.anchoredPosition = new Vector2(0f, 5f);

            Image groundShadow = UguiThemeFactory.CreateThemedPanel("GroundShadow", stRt, UguiThemeFactory.GetCircleSprite(), new Color(0f, 0f, 0f, 0.48f), false);
            groundShadow.raycastTarget = false;
            RectTransform gsRt = groundShadow.rectTransform;
            gsRt.anchorMin = new Vector2(0.5f, 0f);
            gsRt.anchorMax = new Vector2(0.5f, 0f);
            gsRt.pivot = new Vector2(0.5f, 0.5f);
            gsRt.sizeDelta = new Vector2(192f, 32f);
            gsRt.anchoredPosition = new Vector2(0f, 36f);

            _chibiImage = UguiThemeFactory.CreatePanel("StaticChibi", stRt, Color.white, false);
            _chibiImage.preserveAspect = true;
            _chibiImage.raycastTarget = false;
            RectTransform chRt = _chibiImage.rectTransform;
            chRt.anchorMin = new Vector2(0.5f, 0.5f);
            chRt.anchorMax = new Vector2(0.5f, 0.5f);
            chRt.pivot = new Vector2(0.5f, 0.5f);
            chRt.sizeDelta = new Vector2(276f, 276f);
            chRt.anchoredPosition = new Vector2(0f, 8f);

            BuildBarBlock(colRt, "HpBarBlock", 86f, "HP Hiện Tại", UguiThemeFactory.HpGreen, out _hpFillRect, out _hpBarValueText);
            BuildBarBlock(colRt, "EnergyBarBlock", 16f, "Năng Lượng Khởi Đầu", UguiThemeFactory.EnergyGold, out _energyFillRect, out _energyBarValueText);
        }

        private void BuildBarBlock(
            RectTransform parent,
            string name,
            float bottomY,
            string label,
            Color fillColor,
            out RectTransform fillRect,
            out TextMeshProUGUI valueText)
        {
            RectTransform blk = UguiThemeFactory.CreateRect(name, parent);
            blk.anchorMin = new Vector2(0f, 0f);
            blk.anchorMax = new Vector2(1f, 0f);
            blk.pivot = new Vector2(0.5f, 0f);
            blk.offsetMin = new Vector2(18f, bottomY);
            blk.offsetMax = new Vector2(-18f, bottomY + 58f);

            TextMeshProUGUI lbl = UguiThemeFactory.CreateTmpText("Lbl", blk, label, 17f, UguiThemeFactory.TextMuted, TextAnchor.MiddleLeft, FontStyle.Bold);
            RectTransform lblRt = lbl.rectTransform;
            lblRt.anchorMin = new Vector2(0f, 0.54f);
            lblRt.anchorMax = new Vector2(0.58f, 1f);
            lblRt.offsetMin = Vector2.zero;
            lblRt.offsetMax = Vector2.zero;

            valueText = UguiThemeFactory.CreateTmpText("Val", blk, string.Empty, 17.5f, UguiThemeFactory.TextPrimary, TextAnchor.MiddleRight, FontStyle.Bold);
            RectTransform valRt = valueText.rectTransform;
            valRt.anchorMin = new Vector2(0.45f, 0.54f);
            valRt.anchorMax = new Vector2(1f, 1f);
            valRt.offsetMin = Vector2.zero;
            valRt.offsetMax = Vector2.zero;

            Image track = UguiThemeFactory.CreatePanel("Track", blk, new Color(0.08f, 0.065f, 0.055f, 1f), true);
            track.raycastTarget = false;
            RectTransform trRt = track.rectTransform;
            trRt.anchorMin = new Vector2(0f, 0f);
            trRt.anchorMax = new Vector2(1f, 0f);
            trRt.pivot = new Vector2(0.5f, 0f);
            trRt.offsetMin = new Vector2(0f, 2f);
            trRt.offsetMax = new Vector2(0f, 24f);
            UguiThemeFactory.CreateOutlineFrame("Outline", trRt, new Color(0.549f, 0.435f, 0.302f, 0.40f));

            Image fill = UguiThemeFactory.CreatePanel("Fill", trRt, fillColor, true);
            fill.raycastTarget = false;
            fillRect = fill.rectTransform;
            fillRect.anchorMin = new Vector2(0f, 0f);
            fillRect.anchorMax = new Vector2(1f, 1f);
            fillRect.offsetMin = new Vector2(1f, 1f);
            fillRect.offsetMax = new Vector2(-1f, -1f);
        }

        private void BuildRightStatsColumn(RectTransform bodyRt)
        {
            Image colBg = UguiThemeFactory.CreatePanel("RightStatsCol", bodyRt, UguiThemeFactory.PanelBgSoft, true);
            RectTransform colRt = colBg.rectTransform;
            colRt.anchorMin = new Vector2(0f, 0f);
            colRt.anchorMax = new Vector2(1f, 1f);
            colRt.offsetMin = new Vector2(836f, 0f);
            colRt.offsetMax = Vector2.zero;
            UguiThemeFactory.CreateOutlineFrame("Outline", colRt, new Color(0.549f, 0.435f, 0.302f, 0.48f));

            TextMeshProUGUI title = UguiThemeFactory.CreateTmpText(
                "StatsHeader",
                colRt,
                "CHỈ SỐ",
                18f,
                UguiThemeFactory.AccentGold,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            SetTopRect(title.rectTransform, 14f, 34f, 18f);

            string[] labels = { "HP", "Tấn Công", "Phòng Thủ", "Tốc Độ", "Tỉ Lệ Chí Mạng", "Hồi Máu & Lá Chắn" };
            float topY = 58f;
            const float rowH = 74f;
            const float rowGap = 5f;

            for (int i = 0; i < StatRowCount; i++)
            {
                int captured = i;
                StatRowUi row = new StatRowUi();
                row.IsPercent = (i == 4 || i == 5);

                Image rowBg = UguiThemeFactory.CreatePanel($"StatRow_{i}", colRt, new Color(0.220f, 0.184f, 0.161f, 0.65f), true);
                RectTransform rRt = rowBg.rectTransform;
                rRt.anchorMin = new Vector2(0f, 1f);
                rRt.anchorMax = new Vector2(1f, 1f);
                rRt.pivot = new Vector2(0.5f, 1f);
                rRt.offsetMin = new Vector2(14f, -(topY + i * (rowH + rowGap) + rowH));
                rRt.offsetMax = new Vector2(-14f, -(topY + i * (rowH + rowGap)));
                UguiThemeFactory.CreateOutlineFrame("Outline", rRt, new Color(0.549f, 0.435f, 0.302f, 0.30f));

                Button btn = rowBg.gameObject.AddComponent<Button>();
                btn.targetGraphic = rowBg;
                ColorBlock cb = btn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1.16f, 1.12f, 1.06f, 1f);
                cb.pressedColor = new Color(0.92f, 0.88f, 0.84f, 1f);
                btn.colors = cb;
                btn.onClick.AddListener(() => OnClickStatRow(captured));

                row.Button = btn;
                row.RowBg = rowBg;

                row.LabelText = UguiThemeFactory.CreateTmpText(
                    "Label",
                    rRt,
                    labels[i],
                    18.5f,
                    UguiThemeFactory.TextMuted,
                    TextAnchor.MiddleLeft,
                    FontStyle.Bold);
                row.LabelText.textWrappingMode = TextWrappingModes.NoWrap;
                row.LabelText.enableAutoSizing = true;
                row.LabelText.fontSizeMin = 13.5f;
                row.LabelText.fontSizeMax = 19.5f;
                RectTransform lRt = row.LabelText.rectTransform;
                lRt.anchorMin = new Vector2(0f, 0f);
                lRt.anchorMax = new Vector2(0.56f, 1f);
                lRt.offsetMin = new Vector2(16f, 2f);
                lRt.offsetMax = new Vector2(-4f, -2f);

                row.ValueText = UguiThemeFactory.CreateTmpText(
                    "Value",
                    rRt,
                    string.Empty,
                    23.5f,
                    UguiThemeFactory.TextPrimary,
                    TextAnchor.MiddleRight,
                    FontStyle.Bold);
                row.ValueText.richText = true;
                row.ValueText.enableAutoSizing = true;
                row.ValueText.fontSizeMin = 17f;
                row.ValueText.fontSizeMax = 24f;
                RectTransform vRt = row.ValueText.rectTransform;
                vRt.anchorMin = new Vector2(0.50f, 0f);
                vRt.anchorMax = new Vector2(1f, 1f);
                vRt.offsetMin = new Vector2(4f, 2f);
                vRt.offsetMax = new Vector2(-16f, -2f);

                _statRows[i] = row;
            }
        }

        private void BuildBottomRelicsStrip(RectTransform cardRt)
        {
            Image stripBg = UguiThemeFactory.CreatePanel("BottomRelicsStrip", cardRt, UguiThemeFactory.PanelBgSoft, true);
            RectTransform sRt = stripBg.rectTransform;
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(1f, 0f);
            sRt.pivot = new Vector2(0.5f, 0f);
            sRt.offsetMin = new Vector2(28f, 26f);
            sRt.offsetMax = new Vector2(-28f, 118f);
            UguiThemeFactory.CreateOutlineFrame("Outline", sRt, new Color(0.549f, 0.435f, 0.302f, 0.55f));

            TextMeshProUGUI lbl = UguiThemeFactory.CreateTmpText(
                "RelicsLabel",
                sRt,
                "DI VẬT HIỆN CÓ:",
                18f,
                UguiThemeFactory.AccentGold,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            RectTransform lRt = lbl.rectTransform;
            lRt.anchorMin = new Vector2(0f, 0.5f);
            lRt.anchorMax = new Vector2(0f, 0.5f);
            lRt.pivot = new Vector2(0f, 0.5f);
            lRt.sizeDelta = new Vector2(180f, 40f);
            lRt.anchoredPosition = new Vector2(20f, 0f);

            _relicEmptyText = UguiThemeFactory.CreateTmpText(
                "RelicEmpty",
                sRt,
                "Chưa thu thập Di vật trong lượt chơi này",
                17.5f,
                UguiThemeFactory.TextMuted,
                TextAnchor.MiddleLeft,
                FontStyle.Italic);
            RectTransform eRt = _relicEmptyText.rectTransform;
            eRt.anchorMin = new Vector2(0f, 0.5f);
            eRt.anchorMax = new Vector2(1f, 0.5f);
            eRt.pivot = new Vector2(0f, 0.5f);
            eRt.offsetMin = new Vector2(210f, -22f);
            eRt.offsetMax = new Vector2(-20f, 22f);

            // Viewport cắt phần thừa + nội dung cuộn ngang bằng con lăn chuột khi nhiều Di vật
            RectTransform relicViewport = UguiThemeFactory.CreateRect("RelicViewport", sRt);
            relicViewport.anchorMin = Vector2.zero;
            relicViewport.anchorMax = Vector2.one;
            relicViewport.offsetMin = new Vector2(204f, 4f);
            relicViewport.offsetMax = new Vector2(-12f, -4f);
            relicViewport.gameObject.AddComponent<RectMask2D>();

            RectTransform relicContent = UguiThemeFactory.CreateRect("RelicContent", relicViewport);
            relicContent.anchorMin = new Vector2(0f, 0f);
            relicContent.anchorMax = new Vector2(0f, 1f);
            relicContent.pivot = new Vector2(0f, 0.5f);
            relicContent.anchoredPosition = Vector2.zero;
            relicContent.sizeDelta = new Vector2(0f, 0f);

            _relicScroller = relicViewport.gameObject.AddComponent<UiWheelScroller>();
            _relicScroller.Viewport = relicViewport;
            _relicScroller.Content = relicContent;
            _relicScroller.StepPixels = 82f;

            for (int i = 0; i < MaxRelicSlots; i++)
            {
                int captured = i;
                RelicSlotUi slot = new RelicSlotUi();
                Image bg = UguiThemeFactory.CreatePanel($"RelicSlot_{i}", relicContent, UguiThemeFactory.PortraitFrameDark, true);
                RectTransform rRt = bg.rectTransform;
                rRt.anchorMin = new Vector2(0f, 0.5f);
                rRt.anchorMax = new Vector2(0f, 0.5f);
                rRt.pivot = new Vector2(0f, 0.5f);
                rRt.sizeDelta = new Vector2(68f, 68f);
                rRt.anchoredPosition = new Vector2(8f + i * 82f, 0f);

                slot.Bg = bg;
                slot.Outline = UguiThemeFactory.CreateOutlineFrame("Outline", rRt, UguiThemeFactory.BorderBronze);

                slot.Icon = UguiThemeFactory.CreatePanel("Icon", rRt, Color.white, false);
                slot.Icon.preserveAspect = true;
                slot.Icon.raycastTarget = false;
                StretchFull(slot.Icon.rectTransform, 6f, 6f);

                Button btn = bg.gameObject.AddComponent<Button>();
                btn.targetGraphic = bg;
                btn.onClick.AddListener(() => OnClickRelic(captured));
                slot.Button = btn;

                bg.gameObject.SetActive(false);
                _relicSlots[i] = slot;
            }
        }

        private void BuildDetailPopover(RectTransform cardRt)
        {
            // Plain container so Dismiss Overlay & Popover Card are SIBLINGS (clicking inside PopoverCard never closes it!)
            RectTransform popRoot = UguiThemeFactory.CreateRect("DetailPopoverRoot", cardRt);
            StretchFull(popRoot, 16f, 16f);
            _detailPopoverRoot = popRoot.gameObject;

            Image overlay = UguiThemeFactory.CreatePanel("DetailPopoverDimmer", popRoot, new Color(0.03f, 0.022f, 0.018f, 0.72f), true);
            StretchFull(overlay.rectTransform, 0f, 0f);
            Button dismissBtn = overlay.gameObject.AddComponent<Button>();
            dismissBtn.transition = Selectable.Transition.None;
            dismissBtn.onClick.AddListener(CloseDetailPopover);

            Image popCard = UguiThemeFactory.CreatePanel("PopoverCard", popRoot, new Color(0.137f, 0.114f, 0.098f, 0.995f), true);
            popCard.raycastTarget = true;
            RectTransform pRt = popCard.rectTransform;
            pRt.anchorMin = new Vector2(0.5f, 0.5f);
            pRt.anchorMax = new Vector2(0.5f, 0.5f);
            pRt.pivot = new Vector2(0.5f, 0.5f);
            pRt.sizeDelta = new Vector2(680f, 360f);
            pRt.anchoredPosition = Vector2.zero;
            _popoverOutline = UguiThemeFactory.CreateOutlineFrame("Outline", pRt, UguiThemeFactory.AccentGold);

            Image iconBg = UguiThemeFactory.CreatePanel("IconBg", pRt, UguiThemeFactory.PortraitFrameDark, true);
            iconBg.raycastTarget = false;
            RectTransform ibRt = iconBg.rectTransform;
            ibRt.anchorMin = new Vector2(0f, 1f);
            ibRt.anchorMax = new Vector2(0f, 1f);
            ibRt.pivot = new Vector2(0f, 1f);
            ibRt.sizeDelta = new Vector2(72f, 72f);
            ibRt.anchoredPosition = new Vector2(24f, -24f);
            UguiThemeFactory.CreateOutlineFrame("Outline", ibRt, UguiThemeFactory.BorderBronze);

            _popoverIcon = UguiThemeFactory.CreatePanel("Icon", ibRt, Color.white, false);
            _popoverIcon.preserveAspect = true;
            _popoverIcon.raycastTarget = false;
            StretchFull(_popoverIcon.rectTransform, 5f, 5f);

            _popoverTitleText = UguiThemeFactory.CreateTmpText("Title", pRt, string.Empty, 25f, UguiThemeFactory.TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);
            _popoverTitleText.enableAutoSizing = true;
            _popoverTitleText.fontSizeMin = 20f;
            _popoverTitleText.fontSizeMax = 26f;
            RectTransform tRt = _popoverTitleText.rectTransform;
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0f, 1f);
            tRt.offsetMin = new Vector2(112f, -62f);
            tRt.offsetMax = new Vector2(-156f, -22f);

            Image tagBg = UguiThemeFactory.CreatePanel("TagBg", pRt, UguiThemeFactory.PanelCardAlt, true);
            tagBg.raycastTarget = false;
            RectTransform tgRt = tagBg.rectTransform;
            tgRt.anchorMin = new Vector2(1f, 1f);
            tgRt.anchorMax = new Vector2(1f, 1f);
            tgRt.pivot = new Vector2(1f, 1f);
            tgRt.sizeDelta = new Vector2(132f, 34f);
            tgRt.anchoredPosition = new Vector2(-22f, -26f);
            _popoverTagText = UguiThemeFactory.CreateTmpText("TagTxt", tgRt, string.Empty, 16f, UguiThemeFactory.AccentGold, TextAnchor.MiddleCenter, FontStyle.Bold);
            StretchFull(_popoverTagText.rectTransform, 5f, 2f);

            _popoverMetaText = UguiThemeFactory.CreateTmpText("Meta", pRt, string.Empty, 18.5f, UguiThemeFactory.AccentGold, TextAnchor.MiddleLeft, FontStyle.Bold);
            RectTransform mRt = _popoverMetaText.rectTransform;
            mRt.anchorMin = new Vector2(0f, 1f);
            mRt.anchorMax = new Vector2(1f, 1f);
            mRt.pivot = new Vector2(0f, 1f);
            mRt.offsetMin = new Vector2(112f, -98f);
            mRt.offsetMax = new Vector2(-24f, -62f);

            Image div = UguiThemeFactory.CreatePanel("PopDiv", pRt, new Color(0.549f, 0.435f, 0.302f, 0.45f), false);
            div.raycastTarget = false;
            SetTopRect(div.rectTransform, 110f, 2f, 24f);

            _popoverDescText = UguiThemeFactory.CreateTmpText("Desc", pRt, string.Empty, 20f, UguiThemeFactory.TextPrimary, TextAnchor.UpperLeft, FontStyle.Normal);
            _popoverDescText.richText = true;
            _popoverDescText.enableAutoSizing = true;
            _popoverDescText.fontSizeMin = 15f;
            _popoverDescText.fontSizeMax = 21f;
            _popoverDescText.overflowMode = TextOverflowModes.Overflow;
            RectTransform dRt = _popoverDescText.rectTransform;
            dRt.anchorMin = new Vector2(0f, 0f);
            dRt.anchorMax = new Vector2(1f, 1f);
            dRt.offsetMin = new Vector2(26f, 78f);
            dRt.offsetMax = new Vector2(-26f, -124f);

            Button popCloseBtn = UguiThemeFactory.CreateThemedButton("PopClose", pRt, "ĐÓNG", UguiThemeFactory.GetNeutralButtonSprite(), Color.white, 18f);
            RectTransform pcRt = popCloseBtn.GetComponent<RectTransform>();
            pcRt.anchorMin = new Vector2(1f, 0f);
            pcRt.anchorMax = new Vector2(1f, 0f);
            pcRt.pivot = new Vector2(1f, 0f);
            pcRt.sizeDelta = new Vector2(136f, 44f);
            pcRt.anchoredPosition = new Vector2(-24f, 18f);
            popCloseBtn.onClick.AddListener(CloseDetailPopover);

            _detailPopoverRoot.SetActive(false);
        }

        private void StepHero(int delta)
        {
            CollectRoster(_rosterBuffer);
            if (_rosterBuffer.Count <= 1) return;

            int idx = 0;
            for (int i = 0; i < _rosterBuffer.Count; i++)
            {
                if (_rosterBuffer[i].InstanceId == _activeUnitId)
                {
                    idx = i;
                    break;
                }
            }
            idx = (idx + delta + _rosterBuffer.Count) % _rosterBuffer.Count;
            _activeUnitId = _rosterBuffer[idx].InstanceId;
            ResetStatExpansions();
            CloseDetailPopover();
            RefreshAll();
            sandboxController?.AudioManager?.PlayUiClick();
        }

        private void RefreshAll()
        {
            CollectRoster(_rosterBuffer);
            UnitState unit = FindUnitInBuffer(_activeUnitId);
            if (unit == null)
            {
                if (_rosterBuffer.Count == 0)
                {
                    Close();
                    return;
                }
                unit = _rosterBuffer[0];
                _activeUnitId = unit.InstanceId;
            }

            MetaProgressionState meta = sandboxController != null ? sandboxController.MetaState : null;
            Color roleColor = GetRoleColor(unit.Role);

            // Header
            _topAccentLine.color = roleColor;
            _heroNameText.text = unit.Name.ToUpperInvariant();
            _roleBadgeBg.color = new Color(roleColor.r * 0.45f, roleColor.g * 0.45f, roleColor.b * 0.45f, 0.96f);
            _roleBadgeText.text = BattleUiDescriptions.GetRoleLabelVi(unit.Role);
            _positionBadgeText.text = FormatPositionLabel(unit.Position);

            // Center: Static Chibi Sprite (cleanest frame 0)
            _chibiGlow.color = new Color(roleColor.r, roleColor.g, roleColor.b, 0.22f);
            Sprite staticChibi = null;
            if (UnitSpriteAnimationSet.TryGet(TeamSide.Player, unit.Role, false, out UnitSpriteAnimationSet animSet) &&
                animSet != null &&
                animSet.IdleFrames != null &&
                animSet.IdleFrames.Length > 0)
            {
                staticChibi = animSet.IdleFrames[0];
            }
            if (staticChibi == null)
            {
                UnitSpriteAnimationSet.TryGetPortrait(unit, out staticChibi);
            }
            _chibiImage.sprite = staticChibi;
            _chibiImage.color = staticChibi != null ? Color.white : new Color(1f, 1f, 1f, 0f);

            // Center bars: Current HP & Starting Energy
            int hpCur = Mathf.Clamp(unit.CurrentHP, 0, Math.Max(1, unit.MaxHP));
            int hpMax = Math.Max(1, unit.MaxHP);
            float hpPct = Mathf.Clamp01((float)hpCur / hpMax);
            _hpFillRect.anchorMax = new Vector2(hpPct, 1f);
            _hpBarValueText.text = $"{hpCur} / {hpMax} ({Mathf.RoundToInt(hpPct * 100f)}%)";

            int startMana = ComputeStartingMana(unit, meta);
            int maxEnergy = Math.Max(1, unit.MaxEnergy);
            float enPct = Mathf.Clamp01((float)startMana / maxEnergy);
            _energyFillRect.anchorMax = new Vector2(enPct, 1f);
            _energyBarValueText.text = $"{startMana} / {maxEnergy}";

            // Left: Skill Tree (R0 + 3 class nodes)
            MetaSkillId[] heroTreeIds = GetTreeSkillIdsForRole(unit.Role);
            for (int i = 0; i < MaxTreeSlots; i++)
            {
                TreeSkillSlotUi slot = _treeSlots[i];
                if (i >= heroTreeIds.Length)
                {
                    slot.Button.gameObject.SetActive(false);
                    continue;
                }

                MetaSkillId id = heroTreeIds[i];
                MetaSkillDefinition def = MetaSkillCatalog.Get(id);
                if (def == null)
                {
                    slot.Button.gameObject.SetActive(false);
                    continue;
                }

                int lv = meta != null ? meta.GetLevel(id) : 0;
                bool learned = lv > 0;
                slot.Button.gameObject.SetActive(true);
                slot.BoundSkillId = id;
                slot.BoundLevel = lv;
                slot.BoundMaxLevel = def.MaxLevel;

                Sprite ic = UiIconCatalog.GetSkillIcon(id);
                slot.Icon.sprite = ic;
                slot.Icon.color = learned ? Color.white : new Color(0.55f, 0.50f, 0.45f, 0.65f);

                slot.NameText.text = def.Title;
                slot.NameText.color = learned ? UguiThemeFactory.TextPrimary : new Color(0.66f, 0.60f, 0.52f, 0.78f);

                slot.Bg.color = learned ? UguiThemeFactory.PanelCardAlt : new Color(0.14f, 0.115f, 0.098f, 0.85f);
                slot.Outline.color = learned
                    ? new Color(roleColor.r, roleColor.g, roleColor.b, 0.72f)
                    : new Color(0.45f, 0.36f, 0.27f, 0.35f);

                slot.LevelBadgeBg.color = learned
                    ? new Color(0.36f, 0.27f, 0.14f, 0.96f)
                    : new Color(0.16f, 0.13f, 0.11f, 0.90f);
                slot.LevelBadgeText.text = learned ? $"Lv.{lv}/{def.MaxLevel}" : "Chưa mở";
                slot.LevelBadgeText.color = learned ? UguiThemeFactory.AccentGold : UguiThemeFactory.TextMuted;
            }

            // Left bottom: Combat Skills
            for (int i = 0; i < MaxCombatSlots; i++)
            {
                CombatSkillSlotUi cSlot = _combatSlots[i];
                if (unit.Skills != null && i < unit.Skills.Count && unit.Skills[i] != null)
                {
                    SkillInstance sk = unit.Skills[i];
                    cSlot.Button.gameObject.SetActive(true);
                    cSlot.BoundSkill = sk;
                    cSlot.Icon.sprite = UiIconCatalog.GetCombatSkillIcon(sk);
                    cSlot.NameText.text = sk.Name;
                }
                else
                {
                    cSlot.BoundSkill = null;
                    cSlot.Button.gameObject.SetActive(false);
                }
            }

            // Right: 6 Compact Clickable Stat Rows (HP, Attack, Defense, Speed, CritChance, HealAndShield)
            RefreshStatRows(unit);

            // Bottom: Collected Relics
            RefreshRelicsStrip();
        }

        private void RefreshStatRows(UnitState unit)
        {
            BaseStatSnapshot baseStats = GetBaseStatsForRole(unit.Role);

            BindStatRow(0, baseStats.MaxHp, unit.MaxHP);
            BindStatRow(1, baseStats.Attack, unit.Attack);
            BindStatRow(2, baseStats.Defense, unit.Defense);
            BindStatRow(3, baseStats.Speed, unit.Speed);
            BindStatRow(4, baseStats.CritChance, unit.EffectiveCritChance);
            BindStatRow(5, baseStats.HealAndShieldPercent, 100 + unit.HealAndShieldPowerPercent);
        }

        private void BindStatRow(int idx, int baseVal, int totalVal)
        {
            if (idx < 0 || idx >= _statRows.Length) return;
            StatRowUi row = _statRows[idx];
            row.BaseValue = baseVal;
            row.TotalValue = totalVal;
            UpdateStatRowDisplay(row);
        }

        private void OnClickStatRow(int idx)
        {
            if (idx < 0 || idx >= _statRows.Length) return;
            StatRowUi row = _statRows[idx];
            if (row == null) return;

            row.Expanded = !row.Expanded;
            UpdateStatRowDisplay(row);
            sandboxController?.AudioManager?.PlayUiClick();
        }

        private static void UpdateStatRowDisplay(StatRowUi row)
        {
            if (row == null || row.ValueText == null) return;
            string unitSuffix = row.IsPercent ? "%" : string.Empty;

            if (!row.Expanded)
            {
                row.ValueText.text = $"{row.TotalValue}{unitSuffix}";
                if (row.RowBg != null)
                {
                    row.RowBg.color = new Color(0.220f, 0.184f, 0.161f, 0.65f);
                }
                return;
            }

            int delta = row.TotalValue - row.BaseValue;
            if (delta > 0)
            {
                row.ValueText.text = $"{row.BaseValue}{unitSuffix} <color=#4ADE80>+ {delta}{unitSuffix}</color>";
            }
            else if (delta < 0)
            {
                row.ValueText.text = $"{row.BaseValue}{unitSuffix} <color=#F87171>- {Math.Abs(delta)}{unitSuffix}</color>";
            }
            else
            {
                row.ValueText.text = $"{row.BaseValue}{unitSuffix} <color=#B8AA96>+ 0{unitSuffix}</color>";
            }

            if (row.RowBg != null)
            {
                row.RowBg.color = new Color(0.285f, 0.235f, 0.195f, 0.92f);
            }
        }

        private void RefreshRelicsStrip()
        {
            List<RelicType> relics = sandboxController != null && sandboxController.CurrentRun != null
                ? sandboxController.CurrentRun.CollectedRelics
                : null;

            int count = 0;
            if (relics != null)
            {
                for (int i = 0; i < relics.Count && count < MaxRelicSlots; i++)
                {
                    RelicType r = relics[i];
                    if (r == RelicType.None) continue;

                    RelicSlotUi slot = _relicSlots[count];
                    slot.BoundRelic = r;
                    slot.Icon.sprite = UiIconCatalog.GetRelicIcon(r);
                    bool risky = CampaignGenerator.IsHighRiskRelic(r);
                    slot.Outline.color = risky
                        ? new Color(0.90f, 0.42f, 0.24f, 0.92f)
                        : UguiThemeFactory.AccentGold;
                    slot.Button.gameObject.SetActive(true);
                    count++;
                }
            }

            for (int i = count; i < MaxRelicSlots; i++)
            {
                _relicSlots[i].BoundRelic = RelicType.None;
                _relicSlots[i].Button.gameObject.SetActive(false);
            }

            if (_relicEmptyText != null)
            {
                _relicEmptyText.gameObject.SetActive(count == 0);
            }

            if (_relicScroller != null)
            {
                _relicScroller.SetContentLength(count > 0 ? 8f + count * 82f : 0f);
            }
        }

        private void OnClickTreeSkill(int index)
        {
            if (index < 0 || index >= _treeSlots.Length) return;
            TreeSkillSlotUi slot = _treeSlots[index];
            MetaSkillDefinition def = MetaSkillCatalog.Get(slot.BoundSkillId);
            if (def == null) return;

            bool learned = slot.BoundLevel > 0;
            string tag = learned ? $"Lv.{slot.BoundLevel}/{def.MaxLevel}" : "Chưa mở";
            string metaLine = def.Tier == 0
                ? "Cây Kỹ Năng • Nút Gốc (Toàn đội)"
                : $"Cây Kỹ Năng • Nhánh Bậc {def.Tier}";

            ShowDetailPopover(
                UiIconCatalog.GetSkillIcon(slot.BoundSkillId),
                $"[{def.Code}] {def.Title}",
                tag,
                metaLine,
                def.Description,
                learned ? UguiThemeFactory.AccentGold : UguiThemeFactory.BorderBronze);
            sandboxController?.AudioManager?.PlayUiClick();
        }

        private void OnClickCombatSkill(int index)
        {
            if (index < 0 || index >= _combatSlots.Length) return;
            SkillInstance sk = _combatSlots[index].BoundSkill;
            if (sk == null) return;

            string slotTag = sk.Slot == SkillSlotType.BasicAttack
                ? "Đòn cơ bản"
                : (sk.Slot == SkillSlotType.Ultimate ? "Tuyệt kỹ" : "Kỹ năng");
            string categoryVi = BattleUiDescriptions.GetSkillCategoryLabelVi(sk);
            string metaLine = $"Loại: {categoryVi}   •   Năng lượng: {sk.EnergyCost}   •   Hồi chiêu: {sk.CooldownTurns} lượt";

            ShowDetailPopover(
                UiIconCatalog.GetCombatSkillIcon(sk),
                sk.Name,
                slotTag,
                metaLine,
                BattleUiDescriptions.GetSkillDescriptionVi(sk),
                UguiThemeFactory.AccentGold);
            sandboxController?.AudioManager?.PlayUiClick();
        }

        private void OnClickRelic(int index)
        {
            if (index < 0 || index >= _relicSlots.Length) return;
            RelicType relic = _relicSlots[index].BoundRelic;
            if (relic == RelicType.None) return;

            bool risky = CampaignGenerator.IsHighRiskRelic(relic);
            ShowDetailPopover(
                UiIconCatalog.GetRelicIcon(relic),
                BattleUiDescriptions.GetRelicTitle(relic),
                risky ? "Di vật rủi ro" : "Di vật",
                "Đang kích hoạt xuyên suốt hành trình",
                BattleUiDescriptions.GetRelicDescriptionVi(relic),
                risky ? new Color(0.92f, 0.45f, 0.25f, 1f) : UguiThemeFactory.AccentGold);
            sandboxController?.AudioManager?.PlayUiClick();
        }

        private void ShowDetailPopover(
            Sprite icon,
            string title,
            string tag,
            string metaLine,
            string description,
            Color accentColor)
        {
            if (_detailPopoverRoot == null) return;

            _popoverOutline.color = accentColor;
            _popoverIcon.sprite = icon;
            _popoverIcon.color = icon != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            _popoverTitleText.text = title;
            _popoverTagText.text = tag;
            _popoverTagText.color = accentColor;
            _popoverMetaText.text = metaLine;
            _popoverDescText.text = description;
            _detailPopoverRoot.SetActive(true);
        }

        private void CloseDetailPopover()
        {
            if (_detailPopoverRoot != null)
            {
                _detailPopoverRoot.SetActive(false);
            }
        }

        private int ComputeStartingMana(UnitState unit, MetaProgressionState meta)
        {
            int energy = Math.Max(0, unit.CurrentEnergy);
            int expectedMin = GetBaseStatsForRole(unit.Role).StartMana;
            if (unit.Role == UnitRole.Mage && meta != null)
            {
                expectedMin += meta.GetLevel(MetaSkillId.M1_ArcaneFlow) * 6;
            }
            if (sandboxController != null &&
                sandboxController.CurrentRun != null &&
                sandboxController.CurrentRun.HasRelic(RelicType.ManaWellspring))
            {
                expectedMin += 15;
            }
            return Math.Min(unit.MaxEnergy, Math.Max(energy, expectedMin));
        }

        private static MetaSkillId[] GetTreeSkillIdsForRole(UnitRole role)
        {
            switch (role)
            {
                case UnitRole.Guardian:
                    return new[] { MetaSkillId.R0_WarbandOath, MetaSkillId.G1_IronGuard, MetaSkillId.G2_OpeningAegis, MetaSkillId.G3_UndyingBastion };
                case UnitRole.Vanguard:
                    return new[] { MetaSkillId.R0_WarbandOath, MetaSkillId.V1_VanguardBlade, MetaSkillId.V2_ShatterImpact, MetaSkillId.V3_FrenzyVanguard };
                case UnitRole.Mage:
                    return new[] { MetaSkillId.R0_WarbandOath, MetaSkillId.M1_ArcaneFlow, MetaSkillId.M2_NumbedFrost, MetaSkillId.M3_CataclysmMeteor };
                case UnitRole.Ranger:
                    return new[] { MetaSkillId.R0_WarbandOath, MetaSkillId.R1_HawkEye, MetaSkillId.R2_FatedPrey, MetaSkillId.R3_ExecutionShot };
                case UnitRole.Medic:
                    return new[] { MetaSkillId.R0_WarbandOath, MetaSkillId.H1_RevivalBlessing, MetaSkillId.H2_FieldLogistics, MetaSkillId.H3_RadiantOverheal };
                default:
                    return new[] { MetaSkillId.R0_WarbandOath };
            }
        }

        private static string FormatPositionLabel(FormationPosition pos)
        {
            string rowName = pos.Row == RowType.Front ? "Trước" : (pos.Row == RowType.Mid ? "Giữa" : "Sau");
            return $"{rowName} • Ô {pos.Column + 1}";
        }

        private static Color GetRoleColor(UnitRole role)
        {
            switch (role)
            {
                case UnitRole.Guardian: return new Color(0.32f, 0.66f, 0.92f, 1f);
                case UnitRole.Vanguard: return new Color(0.90f, 0.50f, 0.28f, 1f);
                case UnitRole.Mage:     return new Color(0.64f, 0.46f, 0.94f, 1f);
                case UnitRole.Ranger:   return new Color(0.32f, 0.78f, 0.52f, 1f);
                case UnitRole.Medic:    return new Color(0.28f, 0.80f, 0.68f, 1f);
                default:                return UguiThemeFactory.AccentGold;
            }
        }

        private static void SetTopRect(RectTransform rt, float topOffset, float height, float padX)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(padX, -(topOffset + height));
            rt.offsetMax = new Vector2(-padX, -topOffset);
        }

        private static void StretchFull(RectTransform rt, float padX, float padY)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }
    }
}
