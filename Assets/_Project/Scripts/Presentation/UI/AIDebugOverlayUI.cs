using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using CrownlessWarband.Core.AI;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Core.Meta;
using CrownlessWarband.Presentation.BattleView;

namespace CrownlessWarband.Presentation.UI
{
    /// <summary>
    /// Giao diện [F3] Bảng Phân Tích AI Giải Thích Được (Explainable AI Debug).
    /// Thiết kế đồng bộ Palette C (nâu gỗ trầm + viền đồng cổ), tiếng Việt chuẩn sát nghĩa,
    /// hiển thị trực quan điểm chấm mục tiêu, điểm kỹ năng Utility AI và chiến thuật Squad AI theo thời gian thực.
    /// </summary>
    public class AIDebugOverlayUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private BattleSandboxController sandboxController;

        [Header("Debug Settings")]
        public bool isVisible = false;
        public bool autoFollowActingUnit = true;

        private BattlefieldGridView _gridView;
        private bool _subscribedToGrid;
        private CombatEventPresenter _eventPresenter;
        private bool _subscribedToPresenter;
        private string _selectedUnitId = "p_vanguard";
        private Vector2 _decisionScrollPos = Vector2.zero;

        // Cửa sổ nổi: kéo bằng chuột ở thanh tiêu đề, đổi cỡ bằng góc dưới-phải.
        private const int WindowId = 0x0F3D;
        private const float MinWinW = 520f;
        private const float MinWinH = 360f;
        private Rect _windowRect;
        private bool _windowPlaced;
        private bool _resizing;
        private bool _faded;
        private const float FadedAlpha = 0.5f;
        private Vector2 _resizeStartMouse;
        private Vector2 _resizeStartSize;

        private GUIStyle _windowStyle;
        private GUIStyle _cardStyle;
        private GUIStyle _chosenCardStyle;
        private GUIStyle _scrollBoxStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _subHeaderStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _mutedStyle;
        private GUIStyle _pillBtnStyle;

        private Texture2D _windowBgTex;
        private Texture2D _cardBgTex;
        private Texture2D _chosenCardBgTex;
        private Texture2D _scrollBgTex;
        private Texture2D _btnBgTex;
        private bool _stylesInitialized;

        private void Awake()
        {
            if (sandboxController == null)
            {
                sandboxController = FindFirstObjectByType<BattleSandboxController>();
            }
            EnsureGridSubscription();
        }

        private void Update()
        {
            EnsureGridSubscription();

            if (sandboxController == null)
            {
                sandboxController = FindFirstObjectByType<BattleSandboxController>();
            }

            bool canToggleF3 = sandboxController == null ||
                               (!sandboxController.IsAnyModalOpen &&
                                (sandboxController.ScreenMode == SandboxScreenMode.ActiveBattle ||
                                 (sandboxController.IsDebugMode && sandboxController.ScreenMode == SandboxScreenMode.BatchSimulator)));

            if (Input.GetKeyDown(KeyCode.F3) && canToggleF3)
            {
                isVisible = !isVisible;
            }
        }

        public void ToggleVisible()
        {
            isVisible = !isVisible;
        }

        public void SetVisible(bool visible)
        {
            isVisible = visible;
        }

        private void OnDestroy()
        {
            if (_gridView != null && _subscribedToGrid)
            {
                _gridView.OnUnitSelected -= HandleGridUnitSelected;
                _subscribedToGrid = false;
            }

            if (_eventPresenter != null && _subscribedToPresenter)
            {
                _eventPresenter.OnActingUnitChanged -= HandleActingUnitChanged;
                _subscribedToPresenter = false;
            }

            DestroyTex(ref _windowBgTex);
            DestroyTex(ref _cardBgTex);
            DestroyTex(ref _chosenCardBgTex);
            DestroyTex(ref _scrollBgTex);
            DestroyTex(ref _btnBgTex);
        }

        private static void DestroyTex(ref Texture2D tex)
        {
            if (tex != null)
            {
                Destroy(tex);
                tex = null;
            }
        }

        private static Texture2D CreateBorderedTex(Color fill, Color border)
        {
            const int sz = 16;
            Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Point
            };
            Color[] pixels = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    bool isBorder = (x == 0 || y == 0 || x == sz - 1 || y == sz - 1);
                    pixels[y * sz + x] = isBorder ? border : fill;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private void EnsureGridSubscription()
        {
            if (_gridView == null)
            {
                _gridView = FindFirstObjectByType<BattlefieldGridView>();
            }

            if (_gridView != null && !_subscribedToGrid)
            {
                _gridView.OnUnitSelected += HandleGridUnitSelected;
                _subscribedToGrid = true;
            }

            if (_eventPresenter == null)
            {
                _eventPresenter = FindFirstObjectByType<CombatEventPresenter>();
            }

            if (_eventPresenter != null && !_subscribedToPresenter)
            {
                _eventPresenter.OnActingUnitChanged += HandleActingUnitChanged;
                _subscribedToPresenter = true;
            }
        }

        public void HandleGridUnitSelected(string unitInstanceId)
        {
            if (!string.IsNullOrEmpty(unitInstanceId))
            {
                _selectedUnitId = unitInstanceId;
            }
        }

        private void HandleActingUnitChanged(string actingUnitId)
        {
            if (autoFollowActingUnit && !string.IsNullOrEmpty(actingUnitId))
            {
                _selectedUnitId = actingUnitId;
            }
        }

        private void InitStyles()
        {
            if (_stylesInitialized) return;

            _windowBgTex = CreateBorderedTex(new Color(0.13f, 0.11f, 0.095f, 0.96f), new Color(0.55f, 0.435f, 0.30f, 0.95f));
            _cardBgTex = CreateBorderedTex(new Color(0.19f, 0.16f, 0.135f, 0.96f), new Color(0.42f, 0.335f, 0.24f, 0.85f));
            _chosenCardBgTex = CreateBorderedTex(new Color(0.24f, 0.21f, 0.13f, 0.98f), new Color(0.86f, 0.69f, 0.32f, 1.0f));
            _scrollBgTex = CreateBorderedTex(new Color(0.10f, 0.085f, 0.075f, 0.97f), new Color(0.36f, 0.29f, 0.21f, 0.80f));
            _btnBgTex = CreateBorderedTex(new Color(0.24f, 0.20f, 0.165f, 0.98f), new Color(0.58f, 0.46f, 0.32f, 0.95f));

            _windowStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(14, 14, 12, 12),
                border = new RectOffset(2, 2, 2, 2)
            };
            SetAllBackgrounds(_windowStyle, _windowBgTex);

            _cardStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(10, 10, 8, 8),
                margin = new RectOffset(0, 0, 3, 4),
                border = new RectOffset(2, 2, 2, 2)
            };
            SetAllBackgrounds(_cardStyle, _cardBgTex);

            _chosenCardStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(10, 10, 8, 8),
                margin = new RectOffset(0, 0, 3, 4),
                border = new RectOffset(2, 2, 2, 2)
            };
            SetAllBackgrounds(_chosenCardStyle, _chosenCardBgTex);

            _scrollBoxStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(10, 10, 8, 8),
                border = new RectOffset(2, 2, 2, 2)
            };
            SetAllBackgrounds(_scrollBoxStyle, _scrollBgTex);

            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                richText = true,
                normal = { textColor = new Color(0.95f, 0.82f, 0.52f) }
            };

            _subHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                richText = true,
                normal = { textColor = new Color(0.92f, 0.78f, 0.48f) }
            };

            _bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                wordWrap = true,
                richText = true,
                normal = { textColor = new Color(0.95f, 0.91f, 0.84f) }
            };

            _mutedStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                wordWrap = true,
                richText = true,
                normal = { textColor = new Color(0.76f, 0.71f, 0.63f) }
            };

            _pillBtnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(8, 8, 4, 4),
                border = new RectOffset(2, 2, 2, 2),
                normal = { textColor = new Color(0.96f, 0.92f, 0.86f) },
                hover = { textColor = Color.white },
                active = { textColor = Color.white }
            };
            SetAllBackgrounds(_pillBtnStyle, _btnBgTex);

            _headerStyle.font = _subHeaderStyle.font = UguiThemeFactory.GetTitleFont();
            _bodyStyle.font = _mutedStyle.font = UguiThemeFactory.GetDefaultFont();
            _pillBtnStyle.font = UguiThemeFactory.GetButtonFont();
            _stylesInitialized = true;
        }

        private static void SetAllBackgrounds(GUIStyle style, Texture2D tex)
        {
            style.normal.background = tex;
            style.hover.background = tex;
            style.active.background = tex;
            style.focused.background = tex;
        }

        private void OnGUI()
        {
            if (!isVisible) return;

            if (sandboxController == null)
            {
                sandboxController = FindFirstObjectByType<BattleSandboxController>();
            }

            if (sandboxController == null || sandboxController.CurrentState == null)
            {
                return;
            }

            bool validScreen = sandboxController.ScreenMode == SandboxScreenMode.ActiveBattle ||
                               (sandboxController.IsDebugMode && sandboxController.ScreenMode == SandboxScreenMode.BatchSimulator);
            if (!validScreen)
            {
                return;
            }

            if (!sandboxController.IsDebugMode && sandboxController.IsAnyModalOpen)
            {
                return;
            }

            InitStyles();

            if (!_windowPlaced)
            {
                float w = Mathf.Clamp(Screen.width * 0.40f, MinWinW, 760f);
                float h = Mathf.Clamp(Screen.height * 0.78f, MinWinH, 900f);
                _windowRect = new Rect(Screen.width - w - 16f, 16f, w, h);
                _windowPlaced = true;
            }

            // Xử lý đổi cỡ (tay nắm góc dưới-phải) trước khi vẽ cửa sổ
            Rect grip = new Rect(_windowRect.xMax - 26f, _windowRect.yMax - 26f, 26f, 26f);
            Event ev = Event.current;
            if (ev.type == EventType.MouseDown && ev.button == 0 && grip.Contains(ev.mousePosition))
            {
                _resizing = true;
                _resizeStartMouse = ev.mousePosition;
                _resizeStartSize = _windowRect.size;
                ev.Use();
            }
            else if (_resizing && ev.type == EventType.MouseDrag)
            {
                Vector2 d = ev.mousePosition - _resizeStartMouse;
                _windowRect.width = Mathf.Clamp(_resizeStartSize.x + d.x, MinWinW, Screen.width);
                _windowRect.height = Mathf.Clamp(_resizeStartSize.y + d.y, MinWinH, Screen.height);
                ev.Use();
            }
            else if (_resizing && (ev.rawType == EventType.MouseUp || ev.type == EventType.MouseUp))
            {
                _resizing = false;
                ev.Use();
            }

            GUI.backgroundColor = Color.white;
            Color prevGuiColor = GUI.color;
            GUI.color = _faded ? new Color(1f, 1f, 1f, FadedAlpha) : Color.white; // khung cửa sổ
            _windowRect = GUI.Window(WindowId, _windowRect, DrawWindow, GUIContent.none, _windowStyle);
            GUI.color = prevGuiColor;
            GUI.color = _faded ? new Color(1f, 1f, 1f, FadedAlpha) : Color.white;

            // Giữ cửa sổ luôn nằm trong màn hình
            _windowRect.x = Mathf.Clamp(_windowRect.x, -_windowRect.width + 120f, Screen.width - 120f);
            _windowRect.y = Mathf.Clamp(_windowRect.y, 0f, Screen.height - 40f);

            // Vẽ tay nắm đổi cỡ đè lên trên cùng
            GUI.Label(new Rect(_windowRect.xMax - 24f, _windowRect.yMax - 24f, 22f, 22f), "//", _mutedStyle);
            GUI.color = prevGuiColor;
        }

        private void DrawWindow(int windowId)
        {
            var state = sandboxController != null ? sandboxController.CurrentState : null;
            if (state == null) return;

            // Áp độ mờ cho TOÀN BỘ nội dung cửa sổ (nền, thẻ, nút, chữ) — GUI.color bên ngoài không lan vào trong callback
            Color outerColor = GUI.color;
            GUI.color = _faded ? new Color(1f, 1f, 1f, FadedAlpha) : Color.white;
            DrawWindowContents(state);
            GUI.color = outerColor;

            GUI.DragWindow(new Rect(0f, 0f, 10000f, 46f));
        }

        private void DrawWindowContents(BattleState state)
        {

            // 1. Header bar
            GUILayout.BeginHorizontal();
            GUILayout.Label("PHÂN TÍCH AI CHIẾN THUẬT [F3]", _headerStyle);
            GUILayout.FlexibleSpace();

            GUI.backgroundColor = _faded ? new Color(0.36f, 0.58f, 0.80f) : new Color(0.50f, 0.46f, 0.42f);
            if (GUILayout.Button(_faded ? "Làm mờ: BẬT" : "Làm mờ: TẮT", _pillBtnStyle, GUILayout.Width(130f), GUILayout.Height(32f)))
            {
                _faded = !_faded;
            }

            // "Khóa nhân vật" BẬT = giữ nguyên nhân vật đang xem, không tự nhảy theo lượt
            GUI.backgroundColor = !autoFollowActingUnit ? new Color(0.32f, 0.72f, 0.44f) : new Color(0.50f, 0.46f, 0.42f);
            if (GUILayout.Button(!autoFollowActingUnit ? "Khóa nhân vật: BẬT" : "Khóa nhân vật: TẮT", _pillBtnStyle, GUILayout.Width(180f), GUILayout.Height(32f)))
            {
                autoFollowActingUnit = !autoFollowActingUnit;
            }

            GUI.backgroundColor = new Color(0.72f, 0.36f, 0.32f);
            if (GUILayout.Button("Đóng [F3]", _pillBtnStyle, GUILayout.Width(104f), GUILayout.Height(32f)))
            {
                isVisible = false;
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

            // 2. Bối cảnh trận đấu
            GUILayout.BeginVertical(_cardStyle);
            string pStrat = BattleUiDescriptions.GetSquadStrategyVi(state.PlayerSquadStrategy);
            string eStrat = BattleUiDescriptions.GetSquadStrategyVi(state.EnemySquadStrategy);
            GUILayout.Label($"<b>Chiến thuật đội hình:</b>  Quân Ta <color=#7CE0F4>[{pStrat}]</color>  •  Quân Địch <color=#F28C7E>[{eStrat}]</color>", _bodyStyle);

            int endlessDepth = sandboxController.CurrentRun != null ? sandboxController.CurrentRun.EndlessFloorDepth : 0;
            string endlessTag = endlessDepth > 0 ? $" (Vô Tận +{endlessDepth})" : string.Empty;
            string modVi = BattleUiDescriptions.GetWorldModifierVi(state.ActiveModifier);
            string biomeVi = BattleUiDescriptions.GetBiomeLabelVi(state.ActiveBiome);
            GUILayout.Label(
                $"<b>Bối cảnh:</b> <color=#F2CE68>Tầng {state.FloorIndex + 1}{endlessTag}</color> • {biomeVi} • Hiệu ứng: <color=#F2CE68>{modVi}</color>",
                _mutedStyle);
            GUILayout.EndVertical();

            // 3. Bộ chọn đơn vị cần soi tư duy AI
            GUILayout.Space(4f);
            GUILayout.Label("CHỌN ĐƠN VỊ ĐỂ XEM PHÂN TÍCH AI", _subHeaderStyle);

            GUILayout.BeginHorizontal();
            GUILayout.Label("<color=#7CE0F4><b>Quân Ta:</b></color>", _bodyStyle, GUILayout.Width(100f));
            for (int i = 0; i < state.Units.Count; i++)
            {
                var u = state.Units[i];
                if (u == null || u.Team != TeamSide.Player) continue;

                bool isSelected = u.InstanceId == _selectedUnitId;
                GUI.backgroundColor = isSelected
                    ? new Color(0.88f, 0.70f, 0.30f)
                    : (u.IsAlive ? new Color(0.32f, 0.56f, 0.74f) : new Color(0.40f, 0.38f, 0.36f));
                if (GUILayout.Button(u.Name, _pillBtnStyle, GUILayout.Height(32f)))
                {
                    _selectedUnitId = u.InstanceId;
                }
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.Space(3f);

            // Quân Địch: tự động chia lưới 2 nút / hàng và rút gọn prefix dài để không bao giờ bị xén cụt
            List<UnitState> enemies = new List<UnitState>(6);
            for (int i = 0; i < state.Units.Count; i++)
            {
                var u = state.Units[i];
                if (u != null && u.Team == TeamSide.Enemy)
                {
                    enemies.Add(u);
                }
            }

            const int enemiesPerRow = 2;
            for (int rowStart = 0; rowStart < enemies.Count; rowStart += enemiesPerRow)
            {
                GUILayout.BeginHorizontal();
                if (rowStart == 0)
                {
                    GUILayout.Label("<color=#F28C7E><b>Quân Địch:</b></color>", _bodyStyle, GUILayout.Width(100f));
                }
                else
                {
                    GUILayout.Space(104f);
                }

                int rowEnd = Mathf.Min(rowStart + enemiesPerRow, enemies.Count);
                for (int e = rowStart; e < rowEnd; e++)
                {
                    var u = enemies[e];
                    bool isSelected = u.InstanceId == _selectedUnitId;
                    GUI.backgroundColor = isSelected
                        ? new Color(0.88f, 0.70f, 0.30f)
                        : (u.IsAlive ? new Color(0.68f, 0.32f, 0.30f) : new Color(0.40f, 0.38f, 0.36f));
                    string shortName = GetCompactEnemyTabName(u.Name);
                    if (GUILayout.Button(shortName, _pillBtnStyle, GUILayout.Height(32f), GUILayout.ExpandWidth(true)))
                    {
                        _selectedUnitId = u.InstanceId;
                    }
                }
                GUI.backgroundColor = Color.white;
                GUILayout.EndHorizontal();
                if (rowEnd < enemies.Count)
                {
                    GUILayout.Space(2f);
                }
            }

            GUILayout.Space(6f);

            // 4. Thông tin tổng quan đơn vị đang xem
            UnitState selectedUnit = null;
            for (int i = 0; i < state.Units.Count; i++)
            {
                if (state.Units[i] != null && state.Units[i].InstanceId == _selectedUnitId)
                {
                    selectedUnit = state.Units[i];
                    break;
                }
            }

            if (selectedUnit != null)
            {
                DrawSelectedUnitHeader(state, selectedUnit);
                GUILayout.Space(4f);

                _decisionScrollPos = GUILayout.BeginScrollView(_decisionScrollPos, _scrollBoxStyle);

                if (state.LastUnitDecisions.TryGetValue(selectedUnit.InstanceId, out var decisionLog) && decisionLog != null)
                {
                    DrawDecisionBreakdownVi(decisionLog);
                }
                else
                {
                    GUILayout.Label(
                        "<color=#D2C5AE>Đơn vị này chưa thực hiện lượt đánh nào trong trận hiện tại.\nNhấn <b>BẮT ĐẦU [SPACE]</b> để AI bắt đầu chấm điểm mục tiêu và kỹ năng.</color>",
                        _bodyStyle);
                }

                GUILayout.EndScrollView();
            }
            else
            {
                GUILayout.Label("<color=#D2C5AE>Hãy chọn một đơn vị ở hàng trên (hoặc click trực tiếp trên sân đấu) để xem bảng chấm điểm AI.</color>", _bodyStyle);
            }

            // Vùng kéo cửa sổ = toàn bộ thanh tiêu đề (đặt sau cùng để các nút vẫn bấm được)
        }

        private void DrawSelectedUnitHeader(BattleState state, UnitState unit)
        {
            GUILayout.BeginVertical(_cardStyle);

            bool isPlayingEvents = _eventPresenter != null && _eventPresenter.IsPlayingEvents;
            UnitVisualView vis = (isPlayingEvents && _gridView != null) ? _gridView.GetUnitVisual(unit.InstanceId) : null;
            int dispHp = vis != null ? vis.DisplayHp : unit.CurrentHP;
            int dispMaxHp = vis != null ? vis.DisplayMaxHp : unit.MaxHP;
            int dispShield = vis != null ? vis.DisplayShield : unit.Shield;
            int dispEnergy = vis != null ? vis.DisplayEnergy : unit.CurrentEnergy;
            int dispMaxEnergy = vis != null ? vis.DisplayMaxEnergy : unit.MaxEnergy;
            bool dispAlive = vis != null ? vis.DisplayIsAlive : unit.IsAlive;

            string teamVi = BattleUiDescriptions.GetTeamLabelVi(unit.Team);
            string roleVi = BattleUiDescriptions.GetRoleLabelVi(unit.Role);
            string rowVi = BattleUiDescriptions.GetRowLabelVi(unit.Position.Row);
            string aliveText = dispAlive
                ? $"<color=#7EE09B>Còn sống</color> • HP: <b>{dispHp}/{dispMaxHp}</b>"
                : "<color=#F27870>Đã gục</color>";
            string shieldText = dispShield > 0 ? $" <color=#7CE0F4>(+{dispShield} Giáp)</color>" : string.Empty;

            GUILayout.Label(
                $"<b>{unit.Name}</b> <color=#D8C8AE>({teamVi} • {roleVi} • {rowVi})</color> — {aliveText}{shieldText}",
                _bodyStyle);

            string statusExtra = $"Năng lượng: <color=#F2CE68>{dispEnergy}/{dispMaxEnergy}</color>  •  Tốc độ: <b>{unit.Speed}</b>  •  Công: {unit.Attack}  •  Thủ: {unit.Defense}  •  Chí mạng: <color=#FFD144>{unit.EffectiveCritChance}%</color>  •  Hồi/Khiên: <color=#66EE88>{100 + unit.HealAndShieldPowerPercent}%</color>";
            if (unit.Team == TeamSide.Player && !string.IsNullOrEmpty(unit.QueuedSkillId))
            {
                string queuedName = unit.QueuedSkillId;
                for (int s = 0; s < unit.Skills.Count; s++)
                {
                    if (unit.Skills[s] != null && unit.Skills[s].SkillId == unit.QueuedSkillId)
                    {
                        queuedName = unit.Skills[s].Name;
                        break;
                    }
                }
                statusExtra += $"  •  <color=#4EF4FF><b>Đang hẹn dùng: {queuedName}</b></color>";
            }
            GUILayout.Label(statusExtra, _mutedStyle);

            if (unit.Team == TeamSide.Enemy)
            {
                GUILayout.Label(
                    "<color=#7EE09B><b>Nhận thức công bằng: ĐANG BẬT</b></color> <color=#BCAE98>(AI địch chỉ đọc thông tin công khai trên sân, không đọc lén Cây Kỹ Năng / Di Vật / Chiến thuật)</color>",
                    _mutedStyle);
            }
            else
            {
                int metaLv = state.ActiveMeta != null ? state.ActiveMeta.GetTotalUpgradedLevels() : 0;
                string relicText = FormatRelicsVi(state.ActiveRelics);
                string policySummary = BattleUiDescriptions.GetCompactPolicySummaryVi(unit.AIPolicy);
                GUILayout.Label(
                    $"<color=#7CE0F4>Chiến thuật:</color> {policySummary}  •  <color=#F2CE68>Kỹ năng gốc:</color> Cấp {metaLv}/{MetaSkillCatalog.TotalMaxLevels}  •  <color=#7EE09B>Di vật:</color> {relicText}",
                    _mutedStyle);
            }

            GUILayout.EndVertical();
        }

        private void DrawDecisionBreakdownVi(UnitAIDecisionLog log)
        {
            string stratVi = BattleUiDescriptions.GetSquadStrategyVi(log.ActiveSquadStrategy);

            GUILayout.BeginVertical(_chosenCardStyle);
            GUILayout.Label(
                $"<color=#F2CE68><b>QUYẾT ĐỊNH LƯỢT {log.TurnNumber}</b></color>  <color=#D8C8AE>(Chiến thuật: {stratVi})</color>",
                _bodyStyle);
            string targetHpNote = !string.IsNullOrEmpty(log.FinalTargetHpAtDecision)
                ? $" <color=#D8C8AE>(HP lúc chọn: {log.FinalTargetHpAtDecision})</color>"
                : string.Empty;
            GUILayout.Label(
                $"• Thi triển: <color=#7EE09B><b>{log.FinalChosenSkillName}</b></color>  →  Mục tiêu: <color=#7CE0F4><b>{log.FinalChosenTargetName}</b></color>{targetHpNote}",
                _bodyStyle);
            GUILayout.EndVertical();

            GUILayout.Space(6f);

            GUILayout.Label("1. CHẤM ĐIỂM MỤC TIÊU (UTILITY TARGETING)", _subHeaderStyle);
            if (log.EvaluatedTargets == null || log.EvaluatedTargets.Count == 0)
            {
                GUILayout.Label("<color=#BCAE98>  (Lượt này dùng kỹ năng hỗ trợ/tự thân hoặc không có mục tiêu địch hợp lệ)</color>", _mutedStyle);
            }
            else
            {
                for (int i = 0; i < log.EvaluatedTargets.Count; i++)
                {
                    TargetScoreBreakdown tb = log.EvaluatedTargets[i];
                    if (tb == null) continue;

                    bool isFinalTarget = string.Equals(tb.TargetName, log.FinalChosenTargetName, StringComparison.Ordinal);
                    GUILayout.BeginVertical(isFinalTarget ? _chosenCardStyle : _cardStyle);

                    string mark = isFinalTarget ? "<color=#F2CE68>• </color>" : $"{i + 1}. ";
                    string tagsVi = BattleUiDescriptions.FormatReasonTagsVi(tb.ReasonTags);
                    string tagSuffix = string.IsNullOrEmpty(tagsVi) ? string.Empty : $"  <color=#7CE0F4>[{tagsVi}]</color>";
                    GUILayout.Label($"{mark}<b>{tb.TargetName}</b> — Tổng điểm: <color=#F2CE68><b>{tb.TotalScore:F1}</b></color>{tagSuffix}", _bodyStyle);

                    GUILayout.Label(
                        $"Đe dọa: {tb.ThreatScore:F0}  •  Giá trị: {tb.StrategicValueScore:F0}  •  Kết liễu: {tb.KillProbabilityScore:F0}  •  Dễ tổn thương: {tb.VulnerabilityScore:F0}\n" +
                        $"Ưu tiên vai trò: {tb.RolePriorityScore:F0}  •  Lệnh đội: {tb.SquadDirectiveBonus:F0}  •  Trừ rủi ro: -{tb.CounterRiskPenalty:F0}",
                        _mutedStyle);

                    GUILayout.EndVertical();
                }
            }

            GUILayout.Space(6f);

            GUILayout.Label("2. CHẤM ĐIỂM KỸ NĂNG & HÀNH ĐỘNG", _subHeaderStyle);
            if (log.EvaluatedActions == null || log.EvaluatedActions.Count == 0)
            {
                GUILayout.Label("<color=#BCAE98>  (Chưa có hành động nào được đánh giá)</color>", _mutedStyle);
            }
            else
            {
                for (int i = 0; i < log.EvaluatedActions.Count; i++)
                {
                    ActionScoreBreakdown act = log.EvaluatedActions[i];
                    if (act == null) continue;

                    bool isChosen = string.Equals(act.SkillName, log.FinalChosenSkillName, StringComparison.Ordinal) &&
                                    string.Equals(act.ChosenTargetName, log.FinalChosenTargetName, StringComparison.Ordinal);

                    GUILayout.BeginVertical(isChosen ? _chosenCardStyle : _cardStyle);
                    string prefix = isChosen ? "<color=#7EE09B>• [ĐÃ CHỌN] </color>" : $"  {i + 1}. ";
                    string tagsVi = BattleUiDescriptions.FormatReasonTagsVi(act.ReasonTags);
                    string tagSuffix = string.IsNullOrEmpty(tagsVi) ? string.Empty : $"  <color=#7CE0F4>[{tagsVi}]</color>";
                    GUILayout.Label(
                        $"{prefix}<b>{act.SkillName}</b> → {act.ChosenTargetName} — Điểm: <color=#F2CE68><b>{act.TotalScore:F1}</b></color>{tagSuffix}",
                        _bodyStyle);
                    GUILayout.Label(
                        $"Hữu ích gốc: {act.BaseUtilityScore:F0}  •  Hợp chiến thuật: {act.TacticalFitScore:F0}  •  Độ khẩn cấp: {act.UrgencyScore:F0}",
                        _mutedStyle);
                    GUILayout.EndVertical();
                }
            }
        }

        private static string GetCompactEnemyTabName(string rawName)
        {
            if (string.IsNullOrEmpty(rawName)) return "Địch";
            string trimmed = rawName.Trim();
            if (trimmed.StartsWith("[", StringComparison.Ordinal))
            {
                int closeIdx = trimmed.IndexOf(']');
                if (closeIdx > 0 && closeIdx + 1 < trimmed.Length)
                {
                    string prefix = trimmed.Substring(1, closeIdx - 1);
                    string shortPrefix = prefix.Length >= 3 ? prefix.Substring(0, 3) : prefix;
                    string baseName = trimmed.Substring(closeIdx + 1).Trim();
                    return $"[{shortPrefix}] {baseName}";
                }
            }
            return trimmed;
        }

        private static string FormatRelicsVi(List<CrownlessWarband.Core.Roguelite.RelicType> relics)
        {
            if (relics == null || relics.Count == 0) return "Chưa có";
            var sb = new StringBuilder();
            for (int i = 0; i < relics.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(BattleUiDescriptions.GetRelicTitle(relics[i]));
            }
            return sb.ToString();
        }
    }
}
