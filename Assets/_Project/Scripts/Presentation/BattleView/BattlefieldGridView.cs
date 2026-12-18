using System;
using System.Collections.Generic;
using CrownlessWarband.Core.AI;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Core.Roguelite;
using CrownlessWarband.Presentation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrownlessWarband.Presentation.BattleView
{
    [Serializable]
    public struct RoleSpriteEntry
    {
        public TeamSide Team;
        public UnitRole Role;
        public Sprite Sprite;
    }

    /// <summary>
    /// Bộ điều khiển chính của Sàn đấu 2.5D 3x3 (GDD Sections 8, 9, 11).
    /// Sinh 18 ô lưới FormationSlotView, đồng bộ các UnitVisualView theo BattleState,
    /// áp dụng phối cảnh 2.5D hình thang + tỉ lệ chiều sâu và cho phép click đổi vị trí ở Turn 1 Planning.
    /// </summary>
    public class BattlefieldGridView : MonoBehaviour
    {
        private static readonly Color SelectedSlotHighlightColor = new Color(1.00f, 0.84f, 0.32f, 1.00f);
        private static readonly Color SwapHighlightColor = new Color(0.45f, 0.92f, 0.96f, 1.00f);
        private static readonly Color DragTargetHighlightColor = new Color(0.28f, 1.00f, 0.56f, 1.00f);
        private const float DragStartThresholdPx = 12f;
        private const float DragDropMaxDistanceWorld = 1.48f;
        private static Sprite _sharedSquareSprite;
        private static BattlefieldGridView _instance;

        [Header("References")]
        [SerializeField] private BattleSandboxController sandboxController;
        [SerializeField] private CombatEventPresenter eventPresenter = null;
        [SerializeField] private BattleArenaBackdropView arenaBackdrop;
        private BattleState _lastPrepPreview;
        private int _prepPreset;

        [Header("Optional Custom Sprites")]
        [SerializeField] private List<RoleSpriteEntry> roleSprites = new List<RoleSpriteEntry>();
        [SerializeField] private Sprite bossWardenSprite = null;

        public string SelectedUnitId { get; private set; }
        public event Action<string> OnUnitSelected;
        public event Action OnFormationChanged;

        private readonly List<FormationSlotView> _slotViews = new List<FormationSlotView>(18);
        private readonly Dictionary<string, UnitVisualView> _unitVisuals = new Dictionary<string, UnitVisualView>(16);
        private readonly HashSet<string> _activeUnitIds = new HashSet<string>();
        private readonly List<string> _staleUnitIds = new List<string>(16);

        private GameObject _slotsContainer;
        private GameObject _unitsContainer;
        private readonly GameObject[] _rowHeaderObjs = new GameObject[3];
        private BattleState _lastBattleState;
        private bool _isGridVisible = true;

        // Drag-and-Drop formation arrangement state
        private string _pointerDownUnitId;
        private Vector3 _pointerDownScreenPos;
        private string _draggingUnitId;
        private bool _hasDragHoverTarget;
        private FormationPosition _dragHoverTargetPos;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;

            if (sandboxController == null)
            {
                sandboxController = FindFirstObjectByType<BattleSandboxController>();
            }
            if (eventPresenter == null)
            {
                eventPresenter = FindFirstObjectByType<CombatEventPresenter>();
            }
            if (arenaBackdrop == null)
            {
                arenaBackdrop = GetComponent<BattleArenaBackdropView>();
                if (arenaBackdrop == null)
                {
                    arenaBackdrop = gameObject.AddComponent<BattleArenaBackdropView>();
                }
            }

            GetOrCreateDefaultSprite();
            EnsureContainers();
            SpawnGridSlots();
        }

        public BattleState GetActiveGridBattleState()
        {
            if (sandboxController == null) return null;
            if (sandboxController.ScreenMode == SandboxScreenMode.FormationPrep)
            {
                return sandboxController.FormationPrepState;
            }
            if (sandboxController.ScreenMode == SandboxScreenMode.ActiveBattle ||
                sandboxController.ScreenMode == SandboxScreenMode.PostBattleReward)
            {
                return sandboxController.CurrentState;
            }
            return null;
        }

        private void Update()
        {
            if (sandboxController == null)
            {
                sandboxController = FindFirstObjectByType<BattleSandboxController>();
                if (sandboxController == null)
                {
                    CancelActiveDrag();
                    SetGridVisible(false);
                    arenaBackdrop?.SetBiomeAndVisible(BiomeType.RuinedCity, false);
                    return;
                }
            }

            BattleState activeState = GetActiveGridBattleState();
            bool shouldShow = activeState != null;
            bool isFormationPrepMode = shouldShow && sandboxController.ScreenMode == SandboxScreenMode.FormationPrep;

            SetGridVisible(shouldShow);

            BiomeType currentBiome = shouldShow
                ? activeState.ActiveBiome
                : BiomeType.RuinedCity;
            int preset = 0;
            if (isFormationPrepMode)
            {
                // The preview has no floor. Resolve the upcoming sector only on entry.
                if (_lastPrepPreview != activeState)
                {
                    _lastPrepPreview = activeState;
                    _prepPreset = CampaignGenerator.ResolveMapPresetForRun(sandboxController.CurrentRun, out _);
                }
                preset = _prepPreset;
            }
            else
            {
                _lastPrepPreview = null;
            }
            if (shouldShow && !isFormationPrepMode && sandboxController.CurrentRun != null)
            {
                int floor = activeState.FloorIndex;
                int sector = floor < 5 ? 0 : 1 + (floor - 5) / CampaignGenerator.EndlessFloorsPerMap;
                preset = CampaignGenerator.GetMapPresetIndex(sector);
            }
            arenaBackdrop?.SetBiomeAndVisible(currentBiome, shouldShow, preset);
            arenaBackdrop?.SetModifier(shouldShow ? activeState.ActiveModifier : WorldModifierType.None);

            if (!shouldShow)
            {
                CancelActiveDrag();
                SelectedUnitId = null;
                return;
            }

            for (int i = 0; i < _slotViews.Count; i++)
            {
                FormationSlotView slot = _slotViews[i];
                if (slot != null)
                {
                    bool slotActive = slot.Team == TeamSide.Player || !isFormationPrepMode;
                    if (slot.gameObject.activeSelf != slotActive)
                    {
                        slot.gameObject.SetActive(slotActive);
                    }
                }
            }

            if (IsPointerBlockedByUi() && !string.IsNullOrEmpty(_draggingUnitId))
            {
                CancelActiveDrag();
            }
            else if (!string.IsNullOrEmpty(_draggingUnitId) && !Input.GetMouseButton(0))
            {
                HandleUnitPointerUp(_draggingUnitId, Input.mousePosition);
            }
            else if (Input.GetMouseButtonDown(0) &&
                     !string.IsNullOrEmpty(SelectedUnitId) &&
                     string.IsNullOrEmpty(_draggingUnitId) &&
                     !IsPointerBlockedByUi())
            {
                TryDeselectIfEmptyBattlefieldPoint(ScreenToWorldPointSafe(Input.mousePosition));
            }

            RefreshBattlefield(activeState);
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }

            for (int i = 0; i < _slotViews.Count; i++)
            {
                if (_slotViews[i] != null)
                {
                    _slotViews[i].OnSlotClicked -= HandleSlotClicked;
                }
            }

            foreach (KeyValuePair<string, UnitVisualView> kvp in _unitVisuals)
            {
                if (kvp.Value != null)
                {
                    kvp.Value.OnUnitPointerDown -= HandleUnitPointerDown;
                    kvp.Value.OnUnitPointerDrag -= HandleUnitPointerDrag;
                    kvp.Value.OnUnitPointerUp -= HandleUnitPointerUp;
                }
            }
        }

        public static Sprite GetOrCreateDefaultSprite()
        {
            if (_sharedSquareSprite != null) return _sharedSquareSprite;

            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.name = "ProceduralWhite1x1";
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();

            _sharedSquareSprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, 1f, 1f),
                new Vector2(0.5f, 0.5f),
                1f
            );
            _sharedSquareSprite.name = "ProceduralWhiteSquareSprite";
            return _sharedSquareSprite;
        }

        public float GetDepthScale(int column)
        {
            switch (column)
            {
                case 0:  return 1.12f;
                case 1:  return 1.24f;
                default: return 1.36f;
            }
        }

        private float GetSlotDepthScale(int column)
        {
            switch (column)
            {
                case 0:  return 0.90f;
                case 1:  return 1.00f;
                default: return 1.10f;
            }
        }

        public Vector3 GetSlotWorldPosition(TeamSide team, FormationPosition pos)
        {
            float widthMultiplier;
            float y;
            switch (pos.Column)
            {
                case 0:
                    y = 0.68f;
                    widthMultiplier = 0.88f;
                    break;
                case 1:
                    y = -0.78f;
                    widthMultiplier = 1.00f;
                    break;
                default:
                    y = -2.24f;
                    widthMultiplier = 1.12f;
                    break;
            }

            float baseAbsX;
            switch (pos.Row)
            {
                case RowType.Front: baseAbsX = 1.75f; break;
                case RowType.Mid:   baseAbsX = 3.50f; break;
                default:            baseAbsX = 5.25f; break;
            }

            float sign = team == TeamSide.Player ? -1f : 1f;
            float x = sign * baseAbsX * widthMultiplier;

            return new Vector3(x, y, 0f);
        }

        public UnitVisualView GetUnitVisual(string instanceId)
        {
            if (string.IsNullOrEmpty(instanceId)) return null;
            UnitVisualView view;
            return _unitVisuals.TryGetValue(instanceId, out view) ? view : null;
        }

        public void RefreshBattlefield(BattleState state)
        {
            if (state == null) return;

            if (_lastBattleState != state)
            {
                _lastBattleState = state;
                SelectedUnitId = null;
            }

            if (eventPresenter == null)
            {
                eventPresenter = FindFirstObjectByType<CombatEventPresenter>();
            }

            bool isPlaybackActive = eventPresenter != null && eventPresenter.IsPlayingEvents;
            bool suppressOverheadGui = sandboxController != null && !sandboxController.IsDebugMode && sandboxController.IsAnyModalOpen;
            Sprite defaultSprite = GetOrCreateDefaultSprite();
            _activeUnitIds.Clear();

            for (int i = 0; i < state.Units.Count; i++)
            {
                UnitState unit = state.Units[i];
                if (unit == null || string.IsNullOrEmpty(unit.InstanceId)) continue;

                _activeUnitIds.Add(unit.InstanceId);

                UnitVisualView view;
                if (!_unitVisuals.TryGetValue(unit.InstanceId, out view) || view == null)
                {
                    GameObject unitObj = new GameObject($"UnitVisual_{unit.InstanceId}");
                    unitObj.transform.SetParent(_unitsContainer.transform, false);
                    SortingGroup sortingGroup = unitObj.AddComponent<SortingGroup>();
                    sortingGroup.sortingOrder = 10 + unit.Position.Column * 10;
                    view = unitObj.AddComponent<UnitVisualView>();
                    view.Initialize(unit, defaultSprite, ResolveCustomSprite(unit));
                    view.OnUnitPointerDown += HandleUnitPointerDown;
                    view.OnUnitPointerDrag += HandleUnitPointerDrag;
                    view.OnUnitPointerUp += HandleUnitPointerUp;
                    _unitVisuals[unit.InstanceId] = view;
                }

                view.IsVisibleOnBattlefield = _isGridVisible;
                view.SuppressOverheadGui = suppressOverheadGui;
                view.ShowCompactNameOnly = sandboxController != null && sandboxController.ScreenMode == SandboxScreenMode.FormationPrep;
                Vector3 slotWorldPos = GetSlotWorldPosition(unit.Team, unit.Position);
                view.transform.localScale = Vector3.one * GetDepthScale(unit.Position.Column);
                SortingGroup existingGroup = view.GetComponent<SortingGroup>();
                if (existingGroup == null)
                {
                    existingGroup = view.gameObject.AddComponent<SortingGroup>();
                }
                existingGroup.sortingOrder = view.IsBeingDragged ? 100 : (10 + unit.Position.Column * 10);
                bool isSelected = !string.IsNullOrEmpty(SelectedUnitId) && unit.InstanceId == SelectedUnitId;
                view.SyncFromState(unit, slotWorldPos, isSelected, isPlaybackActive);
            }

            // Dọn dẹp các UnitVisualView không còn trong BattleState hiện tại
            _staleUnitIds.Clear();
            foreach (KeyValuePair<string, UnitVisualView> kvp in _unitVisuals)
            {
                if (!_activeUnitIds.Contains(kvp.Key))
                {
                    _staleUnitIds.Add(kvp.Key);
                }
            }

            for (int i = 0; i < _staleUnitIds.Count; i++)
            {
                string staleId = _staleUnitIds[i];
                UnitVisualView staleView = _unitVisuals[staleId];
                if (staleView != null)
                {
                    staleView.OnUnitPointerDown -= HandleUnitPointerDown;
                    staleView.OnUnitPointerDrag -= HandleUnitPointerDrag;
                    staleView.OnUnitPointerUp -= HandleUnitPointerUp;
                    Destroy(staleView.gameObject);
                }
                _unitVisuals.Remove(staleId);
            }

            UpdateSlotHighlights(state);
            UpdatePlayerRowHeadersVisibility(state, suppressOverheadGui);
        }

        private void UpdatePlayerRowHeadersVisibility(BattleState state, bool suppressOverheadGui)
        {
            bool showHeaders = _isGridVisible &&
                               !suppressOverheadGui &&
                               sandboxController != null &&
                               sandboxController.ScreenMode == SandboxScreenMode.FormationPrep;
            for (int i = 0; i < _rowHeaderObjs.Length; i++)
            {
                if (_rowHeaderObjs[i] != null && _rowHeaderObjs[i].activeSelf != showHeaders)
                {
                    _rowHeaderObjs[i].SetActive(showHeaders);
                }
            }
        }

        public void SnapshotAllUnitsForPlayback(BattleState state)
        {
            if (state == null || state.Units == null) return;

            EnsureContainers();
            Sprite defaultSprite = GetOrCreateDefaultSprite();

            for (int i = 0; i < state.Units.Count; i++)
            {
                UnitState unit = state.Units[i];
                if (unit == null || string.IsNullOrEmpty(unit.InstanceId)) continue;

                UnitVisualView view;
                if (!_unitVisuals.TryGetValue(unit.InstanceId, out view) || view == null)
                {
                    GameObject unitObj = new GameObject($"UnitVisual_{unit.InstanceId}");
                    unitObj.transform.SetParent(_unitsContainer.transform, false);
                    view = unitObj.AddComponent<UnitVisualView>();
                    view.Initialize(unit, defaultSprite, ResolveCustomSprite(unit));
                    view.OnUnitPointerDown += HandleUnitPointerDown;
                    view.OnUnitPointerDrag += HandleUnitPointerDrag;
                    view.OnUnitPointerUp += HandleUnitPointerUp;
                    _unitVisuals[unit.InstanceId] = view;
                }

                view.SnapshotFromUnitState(unit);
            }
        }

        private void EnsureContainers()
        {
            if (_slotsContainer == null)
            {
                if (_slotViews.Count == 0)
                {
                    for (int i = transform.childCount - 1; i >= 0; i--)
                    {
                        Transform child = transform.GetChild(i);
                        if (child.name == "GridSlots")
                        {
                            child.gameObject.SetActive(false);
                            Destroy(child.gameObject);
                        }
                    }
                }

                _slotsContainer = new GameObject("GridSlots");
                _slotsContainer.transform.SetParent(transform, false);
            }

            if (_unitsContainer == null)
            {
                if (_unitVisuals.Count == 0)
                {
                    for (int i = transform.childCount - 1; i >= 0; i--)
                    {
                        Transform child = transform.GetChild(i);
                        if (child.name == "UnitVisuals")
                        {
                            child.gameObject.SetActive(false);
                            Destroy(child.gameObject);
                        }
                    }
                }

                _unitsContainer = new GameObject("UnitVisuals");
                _unitsContainer.transform.SetParent(transform, false);
            }
        }

        private void SpawnGridSlots()
        {
            if (_slotViews.Count > 0) return;

            Sprite squareSprite = GetOrCreateDefaultSprite();
            TeamSide[] teams = new TeamSide[] { TeamSide.Player, TeamSide.Enemy };
            RowType[] rows = new RowType[] { RowType.Front, RowType.Mid, RowType.Back };

            for (int t = 0; t < teams.Length; t++)
            {
                TeamSide team = teams[t];
                for (int r = 0; r < rows.Length; r++)
                {
                    RowType row = rows[r];
                    for (int col = 0; col < 3; col++)
                    {
                        FormationPosition pos = new FormationPosition(row, col);
                        Vector3 worldPos = GetSlotWorldPosition(team, pos);
                        worldPos.z = 0.1f; // Đặt ô hơi lùi ra sau Unit để Unit nhận click trước

                        GameObject slotObj = new GameObject($"Slot_{team}_{row}_{col}");
                        slotObj.transform.SetParent(_slotsContainer.transform, false);
                        slotObj.transform.position = worldPos;
                        slotObj.transform.localScale = Vector3.one * GetSlotDepthScale(col);

                        FormationSlotView slotView = slotObj.AddComponent<FormationSlotView>();
                        slotView.Initialize(team, pos, squareSprite);
                        slotView.OnSlotClicked += HandleSlotClicked;

                        _slotViews.Add(slotView);
                    }
                }
            }

            CreatePlayerRowHeaders();
        }

        private void CreatePlayerRowHeaders()
        {
            if (_slotsContainer == null) return;
            RowType[] rows = { RowType.Back, RowType.Mid, RowType.Front };
            string[] labels = { "SAU", "GIỮA", "TRƯỚC" };
            Color[] colors =
            {
                new Color(0.45f, 0.94f, 0.72f, 1f),
                new Color(0.50f, 0.86f, 1.00f, 1f),
                new Color(1.00f, 0.82f, 0.34f, 1f)
            };

            Sprite pillSprite = ProceduralUnitArtFactory.GetRoundedBarSprite();
            TMP_FontAsset fontAsset = UguiThemeFactory.GetTmpFontAsset();

            for (int i = 0; i < 3; i++)
            {
                Vector3 colPos = GetSlotWorldPosition(TeamSide.Player, new FormationPosition(rows[i], 0));
                GameObject hdrObj = new GameObject($"RowHeader_{rows[i]}");
                hdrObj.transform.SetParent(_slotsContainer.transform, false);
                hdrObj.transform.position = new Vector3(colPos.x, 2.72f, 0f);

                SpriteRenderer bg = hdrObj.AddComponent<SpriteRenderer>();
                bg.sprite = pillSprite != null ? pillSprite : GetOrCreateDefaultSprite();
                bg.color = new Color(0.05f, 0.08f, 0.14f, 0.88f);
                bg.sortingOrder = 14;
                hdrObj.transform.localScale = new Vector3(1.52f, 0.34f, 1f);

                GameObject txtObj = new GameObject("Text");
                txtObj.transform.SetParent(hdrObj.transform, false);
                txtObj.transform.localScale = new Vector3(1f / 1.52f, 1f / 0.34f, 1f);
                TextMeshPro tmp = txtObj.AddComponent<TextMeshPro>();
                if (fontAsset != null)
                {
                    tmp.font = fontAsset;
                    if (fontAsset.material != null) tmp.fontSharedMaterial = fontAsset.material;
                }
                tmp.text = labels[i];
                tmp.fontSize = 1.62f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.color = colors[i];
                tmp.sortingOrder = 15;
                tmp.rectTransform.sizeDelta = new Vector2(2.4f, 0.5f);

                hdrObj.SetActive(false);
                _rowHeaderObjs[i] = hdrObj;
            }
        }

        private void SetGridVisible(bool visible)
        {
            if (_isGridVisible == visible) return;
            _isGridVisible = visible;

            if (_slotsContainer != null)
            {
                _slotsContainer.SetActive(visible);
            }

            if (_unitsContainer != null)
            {
                _unitsContainer.SetActive(visible);
            }

            foreach (KeyValuePair<string, UnitVisualView> kvp in _unitVisuals)
            {
                if (kvp.Value != null)
                {
                    kvp.Value.IsVisibleOnBattlefield = visible;
                }
            }
        }

        public void ClearSelection()
        {
            ClearSelection(GetActiveGridBattleState());
        }

        private void ClearSelection(BattleState state)
        {
            if (string.IsNullOrEmpty(SelectedUnitId)) return;
            SelectedUnitId = null;
            OnUnitSelected?.Invoke(null);
            if (state != null)
            {
                UpdateSlotHighlights(state);
                RefreshBattlefield(state);
            }
        }

        public bool TryDeselectIfEmptyBattlefieldPoint(Vector3 worldPos)
        {
            BattleState state = GetActiveGridBattleState();
            if (state == null || string.IsNullOrEmpty(SelectedUnitId) || !string.IsNullOrEmpty(_draggingUnitId))
            {
                return false;
            }

            Collider2D[] hits = Physics2D.OverlapPointAll(new Vector2(worldPos.x, worldPos.y));
            bool canArrange = CanArrangeUnits(state);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D col = hits[i];
                if (col == null) continue;

                if (col.GetComponent<UnitVisualView>() != null)
                {
                    return false;
                }

                FormationSlotView slot = col.GetComponent<FormationSlotView>();
                if (slot != null && canArrange && slot.Team == TeamSide.Player)
                {
                    return false;
                }
            }

            ClearSelection(state);
            return true;
        }

        public void SelectUnitFromHud(string unitInstanceId)
        {
            BattleState state = GetActiveGridBattleState();
            if (state == null || string.IsNullOrEmpty(unitInstanceId))
            {
                return;
            }

            SelectedUnitId = unitInstanceId;
            OnUnitSelected?.Invoke(SelectedUnitId);
            UpdateSlotHighlights(state);
            RefreshBattlefield(state);
        }

        public bool TryMoveOrSwapPlayerUnit(string unitId, FormationPosition targetPos)
        {
            BattleState state = GetActiveGridBattleState();
            if (state == null || string.IsNullOrEmpty(unitId)) return false;
            if (!CanArrangeUnits(state)) return false;

            UnitState unit = FindUnitById(state, unitId);
            if (unit == null || unit.Team != TeamSide.Player || !unit.IsAlive) return false;
            if (targetPos.Column < 0 || targetPos.Column > 2) return false;
            if (unit.Position.Equals(targetPos)) return false;

            UnitState occupant = FindUnitAtSlot(state, TeamSide.Player, targetPos);
            if (occupant != null && occupant.InstanceId != unit.InstanceId)
            {
                SwapUnitPositions(state, unit, occupant);
            }
            else
            {
                FormationPosition oldPos = unit.Position;
                unit.Position = targetPos;
                state.AppendLog($"Formation Move: {unit.Name} moved from {oldPos} to {targetPos}");
                NotifyFormationChanged(state);
            }

            UpdateSlotHighlights(state);
            RefreshBattlefield(state);
            return true;
        }

        private bool CanArrangeUnits(BattleState state)
        {
            if (state == null) return false;
            if (sandboxController != null && sandboxController.ScreenMode == SandboxScreenMode.FormationPrep)
            {
                return true;
            }
            return state.CurrentPhase == TurnPhase.Planning && state.CurrentTurn == 1;
        }

        private void CancelActiveDrag()
        {
            if (!string.IsNullOrEmpty(_draggingUnitId))
            {
                UnitVisualView view = GetUnitVisual(_draggingUnitId);
                if (view != null)
                {
                    view.SetDragVisualState(false, Vector3.zero);
                }
            }
            _pointerDownUnitId = null;
            _draggingUnitId = null;
            _hasDragHoverTarget = false;
        }

        private void HandleUnitPointerDown(string unitId, Vector3 screenPos)
        {
            if (IsPointerBlockedByUi()) return;
            BattleState state = GetActiveGridBattleState();
            if (state == null || string.IsNullOrEmpty(unitId)) return;

            _pointerDownUnitId = unitId;
            _pointerDownScreenPos = screenPos;
            _draggingUnitId = null;
            _hasDragHoverTarget = false;
        }

        private void HandleUnitPointerDrag(string unitId, Vector3 screenPos)
        {
            if (_pointerDownUnitId != unitId) return;
            if (IsPointerBlockedByUi())
            {
                CancelActiveDrag();
                return;
            }

            BattleState state = GetActiveGridBattleState();
            if (!CanArrangeUnits(state)) return;

            UnitState unit = FindUnitById(state, unitId);
            if (unit == null || unit.Team != TeamSide.Player || !unit.IsAlive) return;

            if (string.IsNullOrEmpty(_draggingUnitId))
            {
                if (Vector3.Distance(screenPos, _pointerDownScreenPos) < DragStartThresholdPx)
                {
                    return;
                }
                _draggingUnitId = unitId;
                SelectedUnitId = unitId;
                OnUnitSelected?.Invoke(SelectedUnitId);
                sandboxController?.AudioManager?.PlayFormationPickup();
            }

            Vector3 dragWorld = ScreenToWorldPointSafe(screenPos);
            UnitVisualView view = GetUnitVisual(unitId);
            if (view != null)
            {
                view.SetDragVisualState(true, dragWorld);
            }

            FormationPosition nearestPos;
            _hasDragHoverTarget = TryFindNearestPlayerSlot(dragWorld, out nearestPos);
            _dragHoverTargetPos = nearestPos;
            UpdateSlotHighlights(state);
        }

        private void HandleUnitPointerUp(string unitId, Vector3 screenPos)
        {
            bool wasDraggingThis = _draggingUnitId == unitId;
            bool hadPointerDown = _pointerDownUnitId == unitId;
            _pointerDownUnitId = null;

            if (wasDraggingThis)
            {
                UnitVisualView view = GetUnitVisual(unitId);
                if (view != null)
                {
                    view.SetDragVisualState(false, Vector3.zero);
                }

                Vector3 dropWorld = ScreenToWorldPointSafe(screenPos);
                FormationPosition targetPos;
                bool validDrop = TryFindNearestPlayerSlot(dropWorld, out targetPos);

                _draggingUnitId = null;
                _hasDragHoverTarget = false;

                if (validDrop)
                {
                    TryMoveOrSwapPlayerUnit(unitId, targetPos);
                    if (sandboxController != null && sandboxController.AudioManager != null)
                    {
                        sandboxController.AudioManager.PlayFormationDrop();
                    }
                }
                else
                {
                    BattleState state = GetActiveGridBattleState();
                    UpdateSlotHighlights(state);
                    RefreshBattlefield(state);
                }
                return;
            }

            if (hadPointerDown)
            {
                HandleUnitClicked(unitId);
            }
        }

        private static Vector3 ScreenToWorldPointSafe(Vector3 screenPos)
        {
            Camera cam = Camera.main;
            if (cam == null) return Vector3.zero;
            Vector3 world = cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, Mathf.Abs(cam.transform.position.z)));
            world.z = 0f;
            return world;
        }

        private bool TryFindNearestPlayerSlot(Vector3 worldPos, out FormationPosition bestPos)
        {
            bestPos = default;
            float bestDistSq = DragDropMaxDistanceWorld * DragDropMaxDistanceWorld;
            bool found = false;

            for (int i = 0; i < _slotViews.Count; i++)
            {
                FormationSlotView slot = _slotViews[i];
                if (slot == null || slot.Team != TeamSide.Player) continue;
                Vector3 slotPos = GetSlotWorldPosition(TeamSide.Player, slot.Position);
                float dx = worldPos.x - slotPos.x;
                float dy = worldPos.y - slotPos.y;
                float distSq = dx * dx + dy * dy;
                if (distSq <= bestDistSq)
                {
                    bestDistSq = distSq;
                    bestPos = slot.Position;
                    found = true;
                }
            }
            return found;
        }

        private bool IsPointerBlockedByUi()
        {
            if (sandboxController != null && sandboxController.IsAnyModalOpen)
            {
                return true;
            }

            if (UnityEngine.EventSystems.EventSystem.current != null &&
                UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
            {
                return true;
            }

            return false;
        }

        private string _lastPrepClickUnitId;
        private float _lastPrepClickTime = -10f;

        private void HandleUnitClicked(string clickedInstanceId)
        {
            if (IsPointerBlockedByUi()) return;
            BattleState state = GetActiveGridBattleState();
            if (state == null) return;

            UnitState clickedUnit = FindUnitById(state, clickedInstanceId);
            if (clickedUnit == null) return;

            if (sandboxController != null &&
                sandboxController.ScreenMode == SandboxScreenMode.FormationPrep &&
                clickedUnit.Team == TeamSide.Player &&
                clickedUnit.IsAlive)
            {
                float now = Time.unscaledTime;
                if (_lastPrepClickUnitId == clickedUnit.InstanceId && (now - _lastPrepClickTime) <= 0.40f)
                {
                    _lastPrepClickTime = -10f;
                    SelectedUnitId = clickedUnit.InstanceId;
                    OnUnitSelected?.Invoke(SelectedUnitId);
                    UpdateSlotHighlights(state);
                    sandboxController.OpenHeroDetailModal(clickedUnit.InstanceId, false);
                    return;
                }
                _lastPrepClickUnitId = clickedUnit.InstanceId;
                _lastPrepClickTime = now;
            }

            // Sắp xếp đội hình chỉ thực hiện qua kéo-thả (drag & drop); click chỉ để chọn/xem nhân vật.
            SelectedUnitId = clickedInstanceId;
            OnUnitSelected?.Invoke(SelectedUnitId);
            UpdateSlotHighlights(state);
            RefreshBattlefield(state);
        }

        private void HandleSlotClicked(FormationSlotView clickedSlot)
        {
            if (IsPointerBlockedByUi()) return;
            BattleState state = GetActiveGridBattleState();
            if (clickedSlot == null || state == null) return;

            if (!CanArrangeUnits(state)) return;
            if (clickedSlot.Team != TeamSide.Player)
            {
                ClearSelection(state);
                return;
            }

            UnitState occupantAtSlot = FindUnitAtSlot(state, TeamSide.Player, clickedSlot.Position);
            if (occupantAtSlot != null && occupantAtSlot.IsAlive)
            {
                HandleUnitClicked(occupantAtSlot.InstanceId);
            }
            else
            {
                ClearSelection(state);
            }
        }

        private void UpdateSlotHighlights(BattleState state)
        {
            bool isPlaybackActive = eventPresenter != null && eventPresenter.IsPlayingEvents;
            bool isPreparationPhase = CanArrangeUnits(state) && !isPlaybackActive;

            bool isDragging = !string.IsNullOrEmpty(_draggingUnitId);
            bool canSwapPlayerSlots = false;
            UnitState selectedUnit = null;
            if (isPreparationPhase && isDragging)
            {
                selectedUnit = FindUnitById(state, _draggingUnitId);
                if (selectedUnit != null && selectedUnit.Team == TeamSide.Player && selectedUnit.IsAlive)
                {
                    canSwapPlayerSlots = true;
                }
            }

            for (int i = 0; i < _slotViews.Count; i++)
            {
                FormationSlotView slot = _slotViews[i];
                if (slot == null) continue;

                slot.SetPhaseVisibility(isPreparationPhase);

                if (canSwapPlayerSlots && slot.Team == TeamSide.Player)
                {
                    bool isDragTarget = isDragging && _hasDragHoverTarget && _dragHoverTargetPos.Equals(slot.Position);
                    bool isSelectedSlot = selectedUnit.Position.Equals(slot.Position);
                    Color highlightCol = isDragTarget
                        ? DragTargetHighlightColor
                        : (isSelectedSlot ? SelectedSlotHighlightColor : SwapHighlightColor);
                    slot.SetHighlighted(true, highlightCol);
                }
                else
                {
                    slot.SetHighlighted(false, SwapHighlightColor);
                }
            }
        }

        private void SwapUnitPositions(BattleState state, UnitState unitA, UnitState unitB)
        {
            FormationPosition posA = unitA.Position;
            FormationPosition posB = unitB.Position;

            unitA.Position = posB;
            unitB.Position = posA;

            state.AppendLog($"Formation Swap: {unitA.Name} ({posA}) <-> {unitB.Name} ({posB})");
            NotifyFormationChanged(state);
        }

        private void NotifyFormationChanged(BattleState state)
        {
            if (state == null) return;
            state.LastPlayerStrategyChangeTurn = -1;
            state.LastEnemyStrategyChangeTurn = -1;
            SquadAI.EvaluateAndUpdateStrategy(state, TeamSide.Player);
            SquadAI.EvaluateAndUpdateStrategy(state, TeamSide.Enemy);
            OnFormationChanged?.Invoke();
            sandboxController?.BumpProfileRevision();
        }

        private static UnitState FindUnitById(BattleState state, string instanceId)
        {
            if (state == null || string.IsNullOrEmpty(instanceId)) return null;

            for (int i = 0; i < state.Units.Count; i++)
            {
                UnitState u = state.Units[i];
                if (u != null && u.InstanceId == instanceId)
                {
                    return u;
                }
            }
            return null;
        }

        private static UnitState FindUnitAtSlot(BattleState state, TeamSide team, FormationPosition pos)
        {
            if (state == null) return null;

            for (int i = 0; i < state.Units.Count; i++)
            {
                UnitState u = state.Units[i];
                if (u != null && u.Team == team && u.IsAlive && u.Position.Equals(pos))
                {
                    return u;
                }
            }

            // Nếu không có unit sống, kiểm tra xem có unit đã gục ở ô đó không để tránh đè vị trí
            for (int i = 0; i < state.Units.Count; i++)
            {
                UnitState u = state.Units[i];
                if (u != null && u.Team == team && u.Position.Equals(pos))
                {
                    return u;
                }
            }
            return null;
        }

        private Sprite ResolveCustomSprite(UnitState unit)
        {
            if (unit == null) return null;

            if ((unit.BossPhase > 0 || unit.InstanceId == "e_boss_warden") && bossWardenSprite != null)
            {
                return bossWardenSprite;
            }

            for (int i = 0; i < roleSprites.Count; i++)
            {
                RoleSpriteEntry entry = roleSprites[i];
                if (entry.Team == unit.Team && entry.Role == unit.Role && entry.Sprite != null)
                {
                    return entry.Sprite;
                }
            }

            return null;
        }
    }
}
