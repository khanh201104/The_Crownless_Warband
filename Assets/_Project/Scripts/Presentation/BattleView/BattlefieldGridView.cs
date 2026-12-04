using System;
using System.Collections.Generic;
using CrownlessWarband.Core.AI;
using CrownlessWarband.Core.Battle;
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
        private static Sprite _sharedSquareSprite;
        private static BattlefieldGridView _instance;

        [Header("References")]
        [SerializeField] private BattleSandboxController sandboxController;
        [SerializeField] private CombatEventPresenter eventPresenter = null;
        [SerializeField] private BattleArenaBackdropView arenaBackdrop;

        [Header("Optional Custom Sprites")]
        [SerializeField] private List<RoleSpriteEntry> roleSprites = new List<RoleSpriteEntry>();
        [SerializeField] private Sprite bossWardenSprite = null;

        public string SelectedUnitId { get; private set; }
        public event Action<string> OnUnitSelected;

        private readonly List<FormationSlotView> _slotViews = new List<FormationSlotView>(18);
        private readonly Dictionary<string, UnitVisualView> _unitVisuals = new Dictionary<string, UnitVisualView>(16);
        private readonly HashSet<string> _activeUnitIds = new HashSet<string>();
        private readonly List<string> _staleUnitIds = new List<string>(16);

        private GameObject _slotsContainer;
        private GameObject _unitsContainer;
        private BattleState _lastBattleState;
        private bool _isGridVisible = true;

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

        private void Update()
        {
            if (sandboxController == null)
            {
                sandboxController = FindFirstObjectByType<BattleSandboxController>();
                if (sandboxController == null)
                {
                    SetGridVisible(false);
                    arenaBackdrop?.SetBiomeAndVisible(BiomeType.RuinedCity, false);
                    return;
                }
            }

            bool shouldShow = sandboxController.ScreenMode == SandboxScreenMode.ActiveBattle &&
                              sandboxController.CurrentState != null;

            SetGridVisible(shouldShow);

            BiomeType currentBiome = shouldShow
                ? sandboxController.CurrentState.ActiveBiome
                : BiomeType.RuinedCity;
            arenaBackdrop?.SetBiomeAndVisible(currentBiome, shouldShow);

            if (shouldShow)
            {
                RefreshBattlefield(sandboxController.CurrentState);
            }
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
                    kvp.Value.OnUnitClicked -= HandleUnitClicked;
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
                    y = 0.45f;
                    widthMultiplier = 0.88f;
                    break;
                case 1:
                    y = -0.82f;
                    widthMultiplier = 1.00f;
                    break;
                default:
                    y = -2.12f;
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
                    view.OnUnitClicked += HandleUnitClicked;
                    _unitVisuals[unit.InstanceId] = view;
                }

                view.IsVisibleOnBattlefield = _isGridVisible;
                view.SuppressOverheadGui = suppressOverheadGui;
                Vector3 slotWorldPos = GetSlotWorldPosition(unit.Team, unit.Position);
                view.transform.localScale = Vector3.one * GetDepthScale(unit.Position.Column);
                SortingGroup existingGroup = view.GetComponent<SortingGroup>();
                if (existingGroup == null)
                {
                    existingGroup = view.gameObject.AddComponent<SortingGroup>();
                }
                existingGroup.sortingOrder = 10 + unit.Position.Column * 10;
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
                    staleView.OnUnitClicked -= HandleUnitClicked;
                    Destroy(staleView.gameObject);
                }
                _unitVisuals.Remove(staleId);
            }

            UpdateSlotHighlights(state);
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
                    view.OnUnitClicked += HandleUnitClicked;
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
        }

        private void SetGridVisible(bool visible)
        {
            BiomeType currentBiome = (sandboxController != null && sandboxController.CurrentState != null)
                ? sandboxController.CurrentState.ActiveBiome
                : BiomeType.RuinedCity;
            arenaBackdrop?.SetBiomeAndVisible(currentBiome, visible);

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

        public void SelectUnitFromHud(string unitInstanceId)
        {
            if (sandboxController == null || sandboxController.CurrentState == null || string.IsNullOrEmpty(unitInstanceId))
            {
                return;
            }

            SelectedUnitId = unitInstanceId;
            OnUnitSelected?.Invoke(SelectedUnitId);
            UpdateSlotHighlights(sandboxController.CurrentState);
            RefreshBattlefield(sandboxController.CurrentState);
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

        private void HandleUnitClicked(string clickedInstanceId)
        {
            if (IsPointerBlockedByUi()) return;
            if (sandboxController == null || sandboxController.CurrentState == null) return;
            BattleState state = sandboxController.CurrentState;

            UnitState clickedUnit = FindUnitById(state, clickedInstanceId);
            if (clickedUnit == null) return;

            bool isTurn1Planning = state.CurrentPhase == TurnPhase.Planning && state.CurrentTurn == 1;
            UnitState currentSelected = FindUnitById(state, SelectedUnitId);

            // Nếu đang chọn một unit phe Player ở Turn 1 Planning và click sang unit phe Player khác -> Hoán đổi vị trí
            if (isTurn1Planning &&
                currentSelected != null &&
                currentSelected.Team == TeamSide.Player &&
                currentSelected.IsAlive &&
                clickedUnit.Team == TeamSide.Player &&
                clickedUnit.IsAlive)
            {
                if (clickedUnit.InstanceId == currentSelected.InstanceId)
                {
                    SelectedUnitId = null;
                    UpdateSlotHighlights(state);
                    RefreshBattlefield(state);
                    return;
                }

                SwapUnitPositions(state, currentSelected, clickedUnit);
                SelectedUnitId = null;
                UpdateSlotHighlights(state);
                RefreshBattlefield(state);
                return;
            }

            SelectedUnitId = clickedInstanceId;
            OnUnitSelected?.Invoke(SelectedUnitId);
            UpdateSlotHighlights(state);
            RefreshBattlefield(state);
        }

        private void HandleSlotClicked(FormationSlotView clickedSlot)
        {
            if (IsPointerBlockedByUi()) return;
            if (clickedSlot == null || sandboxController == null || sandboxController.CurrentState == null) return;
            BattleState state = sandboxController.CurrentState;

            if (state.CurrentPhase != TurnPhase.Planning || state.CurrentTurn != 1) return;
            if (clickedSlot.Team != TeamSide.Player) return;

            UnitState selectedUnit = FindUnitById(state, SelectedUnitId);
            if (selectedUnit == null || selectedUnit.Team != TeamSide.Player || !selectedUnit.IsAlive)
            {
                // Nếu chưa chọn unit nào, click vào ô có unit Player đứng sẽ chọn unit đó
                UnitState occupantAtSlot = FindUnitAtSlot(state, TeamSide.Player, clickedSlot.Position);
                if (occupantAtSlot != null && occupantAtSlot.IsAlive)
                {
                    HandleUnitClicked(occupantAtSlot.InstanceId);
                }
                return;
            }

            if (selectedUnit.Position.Equals(clickedSlot.Position))
            {
                SelectedUnitId = null;
                UpdateSlotHighlights(state);
                RefreshBattlefield(state);
                return;
            }

            UnitState occupant = FindUnitAtSlot(state, TeamSide.Player, clickedSlot.Position);
            if (occupant != null && occupant.InstanceId != selectedUnit.InstanceId)
            {
                SwapUnitPositions(state, selectedUnit, occupant);
            }
            else
            {
                FormationPosition oldPos = selectedUnit.Position;
                selectedUnit.Position = clickedSlot.Position;
                state.AppendLog($"Formation Move: {selectedUnit.Name} moved from {oldPos} to {clickedSlot.Position}");
                NotifyFormationChanged(state);
            }

            SelectedUnitId = null;
            UpdateSlotHighlights(state);
            RefreshBattlefield(state);
        }

        private void UpdateSlotHighlights(BattleState state)
        {
            bool isPlaybackActive = eventPresenter != null && eventPresenter.IsPlayingEvents;
            bool isPreparationPhase = state != null &&
                                      state.CurrentPhase == TurnPhase.Planning &&
                                      state.CurrentTurn == 1 &&
                                      !isPlaybackActive;

            bool canSwapPlayerSlots = false;
            UnitState selectedUnit = null;
            if (isPreparationPhase)
            {
                selectedUnit = FindUnitById(state, SelectedUnitId);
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
                    bool isSelectedSlot = selectedUnit.Position.Equals(slot.Position);
                    Color highlightCol = isSelectedSlot ? SelectedSlotHighlightColor : SwapHighlightColor;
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
