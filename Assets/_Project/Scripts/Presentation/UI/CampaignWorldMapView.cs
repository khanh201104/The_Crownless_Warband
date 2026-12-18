using System;
using System.Collections.Generic;
using CrownlessWarband.Core.Battle;
using CrownlessWarband.Core.Roguelite;
using CrownlessWarband.Presentation.BattleView;
using TMPro;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CrownlessWarband.Presentation.UI
{
    public class CampaignWorldMapView : MonoBehaviour
    {
        private const int MaxMiniRosterPills = 5;
        private const int MaxMapRelicTraySlots = 24;
        private const float NormalTravelStepDuration = 0.17f;
        private const float ShortHopDuration = 0.32f;

        private sealed class MapRelicSlot
        {
            public GameObject Root;
            public UnityEngine.UI.Image Outline;
            public UnityEngine.UI.Image IconImage;
            public RelicType BoundRelic;
        }

        // Unity 2D Tilemap Fixed Viewport Grid (Method A: Sector Paging, 26 x 14 tiles)
        private const float TileCellWorldSize = 0.8f;
        private const float TilePixelsPerUnit = 80f;
        private const int GridMinX = -13;
        private const int GridMaxX = 12;
        private const int GridMinY = -7;
        private const int GridMaxY = 6;
        private const int GridWidth = GridMaxX - GridMinX + 1;
        private const int GridHeight = GridMaxY - GridMinY + 1;

        private const string TileResourcesRoot = "UI/CampaignMap/Tiles/";
        private static readonly string[] SectorAtlasNames = { "AutumnFrontier", "RuneCrossing", "RunePeninsula", "IronCitadel" };
        private static readonly Tile[][] SectorTiles = new Tile[SectorAtlasNames.Length][];
        private static readonly Tile[,] SectorProps = new Tile[3, 3];
        private static readonly Sprite[] NodeBases = new Sprite[3];
        private static int DetailRow(int preset) => preset == 1 ? 0 : preset == 4 ? 2 : 1;
        private const string TrailheadNodeKey = "__TRAILHEAD__";

        private enum TerrainCellKind
        {
            Grass = 0,
            FlowerStone = 1,
            Water = 2,
            WaterShore = 3,
            Road = 4
        }

        private enum DecorPropKind
        {
            None = 0,
            Tree = 1,
            Rock = 2,
            BushSign = 3,
            Pillar = 4,
            Stump = 5,
            Campfire = 6,
            WarBanner = 7,
            SupplyCart = 8,
            BrokenCrown = 9,
            RuneStone = 10,
            RuinWall = 11,
            Reeds = 12,
            PineTree = 13,
            Watchtower = 14,
            StoneWell = 15,
            Brazier = 16,
            BarrelCrate = 17
        }

        private enum MapStructureTemplate
        {
            FrontierForestValley = 0,
            TwinRiversCrossing = 1,
            SunkenAncientRuins = 2,
            CitadelCausewayIsles = 3
        }

        private enum RoadVisualState
        {
            Locked = 0,
            Traveled = 1,
            Available = 2
        }

        private sealed class MiniRosterPill
        {
            public GameObject Root;
            public string BoundUnitId;
            public UnityEngine.UI.Image RoleBadge;
            public UnityEngine.UI.Image PortraitOutline;
            public UnityEngine.UI.Image PortraitIcon;
            public TextMeshProUGUI NameText;
            public TextMeshProUGUI HpValueText;
            public RectTransform HpFillRect;
        }

        private sealed class MarkerCellBinding
        {
            public MapNodeMarkerView Marker;
            public Vector2Int Cell;
        }

        // Shared pixel-art tiles loaded from Resources/UI/CampaignMap/Tiles
        private static Tile _tileGrass;
        private static Tile _tileFlowerStone;
        private static Tile _tileCobbleRoad;
        private static readonly Tile[] _tileCobbleRoadVariants = new Tile[4];
        private static Tile _tileRoadPlaza;
        private static Tile _tileCliffTerraceTop;
        private static Tile _tileCliffTerraceBottom;
        private static Tile _tileWater;
        private static Tile _tileWaterShore;
        private static Tile _tilePropTree;
        private static Tile _tilePropRock;
        private static Tile _tilePropBushSign;
        private static Tile _tilePropPillar;
        private static Tile _tilePropStump;
        private static Tile _tilePropCampfire;
        private static Tile _tilePropWarBanner;
        private static Tile _tilePropSupplyCart;
        private static Tile _tilePropBrokenCrown;
        private static Tile _tilePropRuneStone;
        private static Tile _tilePropRuinWall;
        private static Tile _tilePropReeds;
        private static Tile _tilePropPineTree;
        private static Tile _tilePropWatchtower;
        private static Tile _tilePropStoneWell;
        private static Tile _tilePropBrazier;
        private static Tile _tilePropBarrelCrate;
        private static bool _tilesInitialized;

        // Runtime cached autotile overhang, shoreline, 2.5D terrace & arched bridge overlays
        private static readonly Dictionary<int, Tile> _roadFringeTileCache = new Dictionary<int, Tile>(64);
        private static readonly Dictionary<int, Tile> _shorelineTileCache = new Dictionary<int, Tile>(128);
        private static readonly Dictionary<int, Tile> _bridgeTileCache = new Dictionary<int, Tile>(32);
        private static readonly Dictionary<int, Tile> _terraceTileCache = new Dictionary<int, Tile>(192);
        private static Color32 _sampledGrassBaseColor = new Color32(152, 162, 49, 255);
        private static Sprite[] _cachedKalvinWalkFrames;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticMapCaches()
        {
            _cachedKalvinWalkFrames = null;
            _tilesInitialized = false;
            Array.Clear(SectorTiles, 0, SectorTiles.Length);
            Array.Clear(SectorProps, 0, SectorProps.Length);
            Array.Clear(NodeBases, 0, NodeBases.Length);
            _roadFringeTileCache.Clear();
            _shorelineTileCache.Clear();
            _bridgeTileCache.Clear();
            _terraceTileCache.Clear();
        }

        [SerializeField] private BattleSandboxController sandboxController;
        [SerializeField] private BattleModalsView modalsView;
        [SerializeField] private MainMenuAndSettingsView mainMenuAndSettingsView;

        private Canvas _worldMapCanvas;
        private RectTransform _canvasRect;

        // World-Space Unity 2D Tilemap Hierarchy
        private GameObject _tilemapGridRoot;
        private CampaignAmbient _ambient;
        private Grid _worldGrid;
        private Tilemap _groundTilemap;
        private Tilemap _roadTilemap;
        private Tilemap _fringeTilemap;
        private Tilemap _decorTilemap;

        // Top Header Bar
        private RectTransform _headerLeftGroupRt;
        private TextMeshProUGUI _headerSummaryText;
        private TextMeshProUGUI _headerGoldText;
        private TextMeshProUGUI _headerShardText;
        private UnityEngine.UI.Button _surrenderButton;
        private UnityEngine.UI.Button _policyButton;
        private UnityEngine.UI.Button _saveButton;
        private UnityEngine.UI.Button _unlockEndlessButton;
        private UnityEngine.UI.Button _settingsButton;

        // Surrender Confirmation Modal
        private GameObject _surrenderConfirmModalRoot;
        private UnityEngine.UI.Button _surrenderCancelButton;
        private UnityEngine.UI.Button _surrenderConfirmButton;

        // Screen-space Node Overlay Layer above Tilemap
        private RectTransform _mapContent;
        private RectTransform _markersLayer;
        private RectTransform _avatarLayer;

        // Player Avatar & Toast
        private RectTransform _avatarRoot;
        private RectTransform _avatarBodyRt;
        private UnityEngine.UI.Image _avatarImage;
        private Sprite[] _avatarIdleFrames;
        private Sprite[] _avatarWalkFrames;
        private int _avatarAnimFrame;
        private float _avatarAnimTimer;
        private float _avatarAnimDuration = 0.183f;
        private float _avatarWalkDuration = 0.135f;
        private bool _wasAvatarTraveling;
        private bool _avatarFacingLeft;
        private GameObject _travelToastRoot;
        private RectTransform _travelToastRt;
        private TextMeshProUGUI _travelToastText;
        private float _travelToastTimer;

        // Mini Roster Strip Bottom-Left + Bottom-Right Relic Tray & Map Legend
        private readonly MiniRosterPill[] _miniRosterPills = new MiniRosterPill[MaxMiniRosterPills];
        private readonly MapRelicSlot[] _mapRelicSlots = new MapRelicSlot[MaxMapRelicTraySlots];
        private UiWheelScroller _mapRelicScroller;
        private TextMeshProUGUI _mapRelicEmptyText;

        // Floating Hover Tooltip Card
        private GameObject _tooltipRoot;
        private RectTransform _tooltipRt;
        private UnityEngine.UI.Image _tooltipOutline;
        private UnityEngine.UI.Image _tooltipTypeIcon;
        private TextMeshProUGUI _tooltipTitleText;
        private TextMeshProUGUI _tooltipMetaText;
        private TextMeshProUGUI _tooltipStatusText;

        // Sector Paging & Tile Grid Buffers (Zero-GC)
        private readonly TerrainCellKind[,] _terrainGrid = new TerrainCellKind[GridWidth, GridHeight];
        private readonly TerrainCellKind[,] _underRoadTerrainGrid = new TerrainCellKind[GridWidth, GridHeight];
        private readonly DecorPropKind[,] _decorGrid = new DecorPropKind[GridWidth, GridHeight];
        private readonly RoadVisualState[,] _roadStateGrid = new RoadVisualState[GridWidth, GridHeight];
        private readonly bool[,] _nodeReservedMask = new bool[GridWidth, GridHeight];
        private readonly bool[,] _decorBlockedMask = new bool[GridWidth, GridHeight];
        private readonly bool[,] _roadTurnCells = new bool[GridWidth, GridHeight];

        public int ActiveSectorIndex { get; private set; } = 0;
        public int ActiveMapPresetIndex { get; private set; } = 1;

        private readonly List<MapNodeMarkerView> _spawnedMarkers = new List<MapNodeMarkerView>(16);
        private readonly List<MarkerCellBinding> _markerBindings = new List<MarkerCellBinding>(16);
        private readonly List<CampaignNode> _sectorNodesBuffer = new List<CampaignNode>(16);
        private readonly Dictionary<string, Vector2Int> _nodeGridCells = new Dictionary<string, Vector2Int>(24);
        private readonly Dictionary<string, List<Vector2Int>> _roadPathsByEdgeKey = new Dictionary<string, List<Vector2Int>>(32);
        private readonly List<Vector2Int> _activeTravelCells = new List<Vector2Int>(32);
        private readonly Dictionary<int, int> _floorNodeCounts = new Dictionary<int, int>(8);
        private readonly HashSet<string> _reachableNodeIds = new HashSet<string>(32);
        private readonly List<string> _reachabilityQueue = new List<string>(32);
        private readonly Dictionary<string, CampaignNode> _nodesByIdLookup = new Dictionary<string, CampaignNode>(32);

        // Travel interpolation state
        private bool _isTraveling;
        private float _travelElapsed;
        private float _activeTravelDuration = 0.5f;
        private Vector2Int _avatarCurrentCell;
        private Vector2 _avatarBasePos;
        private Vector2Int _travelTargetCell;
        private CampaignNode _pendingTravelNode;

        // Dirty-tracking state (zero-GC in Update)
        private bool _mapDirty = true;
        private RunState _lastRun;
        private string _lastCurrentNodeId;
        private int _lastFloor = -1;
        private int _lastBattlesWon = -1;
        private int _lastEndlessDepth = -1;
        private bool _lastRunCompleted;
        private int _lastRelicCount = -1;
        private int _lastRunShards = -1;
        private int _lastBankedShards = -1;
        private int _lastGold = -1;
        private int _lastScreenWidth = -1;
        private int _lastScreenHeight = -1;
        private readonly Vector3[] _worldCornersBuffer = new Vector3[4];

        private static readonly Color BtnActiveColor = new Color(0.14f, 0.52f, 0.62f, 1f);
        private static readonly Color BtnGreenColor = new Color(0.14f, 0.48f, 0.32f, 1f);
        private static readonly Color BtnGoldColor = new Color(0.58f, 0.40f, 0.08f, 1f);

        private static readonly Color RoadLockedTint = new Color(0.92f, 0.84f, 0.66f, 1f);
        private static readonly Color RoadTraveledTint = new Color(0.98f, 0.91f, 0.74f, 1f);
        private static readonly Color RoadAvailableTint = new Color(1.00f, 0.94f, 0.74f, 1f);

        private void Awake()
        {
            EnsureReferences();
            EnsureTilesLoaded();
            BuildWorldTilemapGrid();
            BuildWorldMapCanvas();
            SetMapActive(false);
        }

        private void Update()
        {
            EnsureReferences();

            bool showBehindEventReward = sandboxController != null &&
                                         sandboxController.ScreenMode == SandboxScreenMode.PostBattleReward &&
                                         sandboxController.CurrentState == null;
            bool shouldShow = sandboxController != null &&
                              (sandboxController.ScreenMode == SandboxScreenMode.CampaignMap || showBehindEventReward) &&
                              !sandboxController.IsDebugMode;

            bool canvasActive = _worldMapCanvas != null && _worldMapCanvas.gameObject.activeSelf;
            bool gridActive = _tilemapGridRoot != null && _tilemapGridRoot.activeSelf;
            if (canvasActive != shouldShow || gridActive != shouldShow)
            {
                SetMapActive(shouldShow);
                if (shouldShow)
                {
                    _mapDirty = true;
                    HideTooltip();
                }
                else
                {
                    CancelPendingTravel();
                    HideTooltip();
                    HideTravelToast();
                    if (_surrenderConfirmModalRoot != null)
                    {
                        _surrenderConfirmModalRoot.SetActive(false);
                    }
                }
            }

            if (!shouldShow) return;

            if (sandboxController.IsAnyModalOpen)
            {
                HideTooltip();
            }

            RefreshIfDirty();
            SyncCanvasPositionsIfScreenChanged();
            UpdateAvatarMotion();
            UpdateTravelToast();
        }

        private void OnDestroy()
        {
            _ambient?.Dispose();
            _ambient = null;
            UnbindButton(_surrenderButton);
            UnbindButton(_surrenderCancelButton);
            UnbindButton(_surrenderConfirmButton);
            UnbindButton(_policyButton);
            UnbindButton(_saveButton);
            UnbindButton(_unlockEndlessButton);
            UnbindButton(_settingsButton);

            ClearMapElements();

            if (_tilemapGridRoot != null)
            {
                Destroy(_tilemapGridRoot);
                _tilemapGridRoot = null;
            }
            _worldGrid = null;
            _groundTilemap = null;
            _roadTilemap = null;
            _fringeTilemap = null;
            _decorTilemap = null;

            if (_worldMapCanvas != null)
            {
                Destroy(_worldMapCanvas.gameObject);
                _worldMapCanvas = null;
            }
        }

        private void SetMapActive(bool active)
        {
            if (_tilemapGridRoot != null && _tilemapGridRoot.activeSelf != active)
            {
                _tilemapGridRoot.SetActive(active);
            }
            if (_worldMapCanvas != null && _worldMapCanvas.gameObject.activeSelf != active)
            {
                _worldMapCanvas.gameObject.SetActive(active);
            }
        }

        private void EnsureReferences()
        {
            if (sandboxController == null)
            {
                sandboxController = FindFirstObjectByType<BattleSandboxController>();
            }
            if (modalsView == null)
            {
                modalsView = FindFirstObjectByType<BattleModalsView>();
            }
            if (mainMenuAndSettingsView == null)
            {
                mainMenuAndSettingsView = FindFirstObjectByType<MainMenuAndSettingsView>();
            }
        }

        private static void EnsureTilesLoaded()
        {
            if (_tilesInitialized && _tileGrass != null && _tileCobbleRoad != null)
            {
                return;
            }

            _tileGrass = LoadPixelTile("Tile_Grass", new Vector2(0.5f, 0.5f));
            _tileFlowerStone = LoadPixelTile("Tile_FlowerStoneGrass", new Vector2(0.5f, 0.5f));
            _tileCobbleRoad = LoadPixelTile("Tile_CobbleRoad", new Vector2(0.5f, 0.5f));
            _tileCobbleRoadVariants[0] = _tileCobbleRoad;
            _tileCobbleRoadVariants[1] = LoadPixelTileOptional("Tile_CobbleRoad_1", new Vector2(0.5f, 0.5f)) ?? _tileCobbleRoad;
            _tileCobbleRoadVariants[2] = LoadPixelTileOptional("Tile_CobbleRoad_2", new Vector2(0.5f, 0.5f)) ?? _tileCobbleRoad;
            _tileCobbleRoadVariants[3] = LoadPixelTileOptional("Tile_CobbleRoad_3", new Vector2(0.5f, 0.5f)) ?? _tileCobbleRoad;
            _tileRoadPlaza = LoadPixelTileOptional("Tile_RoadPlaza", new Vector2(0.5f, 0.5f));
            _tileCliffTerraceTop = LoadPixelTileOptional("Tile_CliffTerrace_Top", new Vector2(0.5f, 0.5f));
            _tileCliffTerraceBottom = LoadPixelTileOptional("Tile_CliffTerrace_Bottom", new Vector2(0.5f, 0.5f));

            if (_tileGrass != null && _tileGrass.sprite != null && _tileGrass.sprite.texture != null && _tileGrass.sprite.texture.isReadable)
            {
                Texture2D gTex = _tileGrass.sprite.texture;
                Color c = gTex.GetPixel(gTex.width / 2, gTex.height / 2);
                _sampledGrassBaseColor = new Color32(
                    (byte)Mathf.RoundToInt(c.r * 255f),
                    (byte)Mathf.RoundToInt(c.g * 255f),
                    (byte)Mathf.RoundToInt(c.b * 255f),
                    255);
            }

            _tileWater = LoadPixelTile("Tile_Water", new Vector2(0.5f, 0.5f));
            _tileWaterShore = LoadPixelTile("Tile_WaterShore", new Vector2(0.5f, 0.5f));

            // Harmonized world-tile PPU per prop (lower PPU = larger on map, higher PPU = smaller)
            // Reference: 1 ground tile = 64px @ 80 PPU; hero Kalvin ≈ 1.1 tiles tall
            _tilePropTree        = LoadPixelTile("Prop_Tree",        new Vector2(0.5f, 0.28f), 68f);
            _tilePropPineTree    = LoadPixelTile("Prop_PineTree",    new Vector2(0.5f, 0.24f), 62f);
            _tilePropWatchtower  = LoadPixelTile("Prop_Watchtower",  new Vector2(0.5f, 0.22f), 56f);
            _tilePropStoneWell   = LoadPixelTile("Prop_StoneWell",   new Vector2(0.5f, 0.34f), 80f);
            _tilePropCampfire    = LoadPixelTile("Prop_Campfire",    new Vector2(0.5f, 0.40f), 66f);
            _tilePropSupplyCart  = LoadPixelTile("Prop_SupplyCart",  new Vector2(0.5f, 0.42f), 74f);
            _tilePropBarrelCrate = LoadPixelTile("Prop_BarrelCrate", new Vector2(0.5f, 0.42f), 102f);
            _tilePropBrazier     = LoadPixelTile("Prop_Brazier",     new Vector2(0.5f, 0.32f), 96f);
            _tilePropPillar      = LoadPixelTile("Prop_Pillar",      new Vector2(0.5f, 0.30f), 72f);
            _tilePropRuinWall    = LoadPixelTile("Prop_RuinWall",    new Vector2(0.5f, 0.38f), 72f);
            _tilePropRuneStone   = LoadPixelTile("Prop_RuneStone",   new Vector2(0.5f, 0.30f), 70f);
            _tilePropWarBanner   = LoadPixelTile("Prop_WarBanner",   new Vector2(0.5f, 0.32f), 76f);
            _tilePropBrokenCrown = LoadPixelTile("Prop_BrokenCrown", new Vector2(0.5f, 0.42f), 92f);
            _tilePropBushSign    = LoadPixelTile("Prop_BushSign",    new Vector2(0.5f, 0.46f), 96f);
            _tilePropRock        = LoadPixelTile("Prop_Rock",        new Vector2(0.5f, 0.48f), 108f);
            _tilePropStump       = LoadPixelTile("Prop_Stump",       new Vector2(0.5f, 0.48f), 124f);
            _tilePropReeds       = LoadPixelTile("Prop_Reeds",       new Vector2(0.5f, 0.36f), 112f);
            _tilesInitialized = true;
        }

        private static Tile LoadPixelTileOptional(string resourceName, Vector2 pivot, float pixelsPerUnit = TilePixelsPerUnit)
        {
            Texture2D tex = Resources.Load<Texture2D>(TileResourcesRoot + resourceName);
            if (tex == null) return null;

            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), pivot, pixelsPerUnit);
            sprite.name = $"TileSprite_{resourceName}";

            Tile tile = ScriptableObject.CreateInstance<Tile>();
            tile.name = $"Tile_{resourceName}";
            tile.sprite = sprite;
            tile.color = Color.white;
            tile.flags = TileFlags.None;
            tile.colliderType = Tile.ColliderType.None;
            return tile;
        }

        private static Tile LoadPixelTile(string resourceName, Vector2 pivot, float pixelsPerUnit = TilePixelsPerUnit)
        {
            Texture2D tex = Resources.Load<Texture2D>(TileResourcesRoot + resourceName);
            if (tex == null)
            {
                tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
                tex.name = $"Fallback_{resourceName}";
            }

            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), pivot, pixelsPerUnit);
            sprite.name = $"TileSprite_{resourceName}";

            Tile tile = ScriptableObject.CreateInstance<Tile>();
            tile.name = $"Tile_{resourceName}";
            tile.sprite = sprite;
            tile.color = Color.white;
            tile.flags = TileFlags.None;
            tile.colliderType = Tile.ColliderType.None;
            return tile;
        }

        private void BuildWorldTilemapGrid()
        {
            _tilemapGridRoot = new GameObject("CampaignWorldTilemapGrid");
            _tilemapGridRoot.transform.SetParent(transform, false);
            _tilemapGridRoot.transform.localPosition = Vector3.zero;

            _worldGrid = _tilemapGridRoot.AddComponent<Grid>();
            _worldGrid.cellLayout = GridLayout.CellLayout.Rectangle;
            _worldGrid.cellSize = new Vector3(TileCellWorldSize, TileCellWorldSize, 0f);
            _worldGrid.cellGap = Vector3.zero;

            _groundTilemap = CreateTilemapLayer("EnvironmentGroundTilemap", _tilemapGridRoot.transform, -15);
            _roadTilemap = CreateTilemapLayer("RoadPathTilemap", _tilemapGridRoot.transform, -10);
            _fringeTilemap = CreateTilemapLayer("EdgeFringeTilemap", _tilemapGridRoot.transform, -8);
            _decorTilemap = CreateTilemapLayer("EnvironmentDecorTilemap", _tilemapGridRoot.transform, -5, true);
        }

        private static Tilemap CreateTilemapLayer(
            string layerName,
            Transform parent,
            int sortingOrder,
            bool enableTopDownYSort = false)
        {
            GameObject layerObj = new GameObject(layerName);
            layerObj.transform.SetParent(parent, false);
            layerObj.transform.localPosition = Vector3.zero;

            Tilemap tilemap = layerObj.AddComponent<Tilemap>();
            tilemap.tileAnchor = new Vector3(0.5f, 0.5f, 0f);

            TilemapRenderer renderer = layerObj.AddComponent<TilemapRenderer>();
            renderer.sortingOrder = sortingOrder;
            if (enableTopDownYSort)
            {
                renderer.mode = TilemapRenderer.Mode.Individual;
                renderer.sortOrder = TilemapRenderer.SortOrder.TopLeft;
            }
            else
            {
                renderer.mode = TilemapRenderer.Mode.Chunk;
            }
            return tilemap;
        }

        private void BuildWorldMapCanvas()
        {
            _worldMapCanvas = UguiThemeFactory.CreateOverlayCanvas("CampaignWorldMapCanvas", 16);
            _canvasRect = _worldMapCanvas.GetComponent<RectTransform>();

            // Transparent overlay area over the world-space 2D Tilemap
            _mapContent = UguiThemeFactory.CreateRect("TilemapOverlayLayer", _canvasRect);
            StretchFull(_mapContent, 0f, 0f);

            _markersLayer = UguiThemeFactory.CreateRect("MarkersContainer", _mapContent);
            _markersLayer.anchorMin = new Vector2(0.5f, 0.5f);
            _markersLayer.anchorMax = new Vector2(0.5f, 0.5f);
            _markersLayer.pivot = new Vector2(0.5f, 0.5f);
            _markersLayer.sizeDelta = Vector2.zero;
            _markersLayer.anchoredPosition = Vector2.zero;

            _avatarLayer = UguiThemeFactory.CreateRect("AvatarContainer", _mapContent);
            _avatarLayer.anchorMin = new Vector2(0.5f, 0.5f);
            _avatarLayer.anchorMax = new Vector2(0.5f, 0.5f);
            _avatarLayer.pivot = new Vector2(0.5f, 0.5f);
            _avatarLayer.sizeDelta = Vector2.zero;
            _avatarLayer.anchoredPosition = Vector2.zero;

            BuildPlayerAvatar(_avatarLayer);
            BuildTopStatusHeader(_canvasRect);
            BuildBottomMiniRosterStrip(_canvasRect);
            BuildBottomRightInfoDock(_canvasRect);
            BuildTooltipCard(_canvasRect);
            BuildSurrenderConfirmModal(_canvasRect);
        }

        private void BuildTopStatusHeader(RectTransform root)
        {
            UnityEngine.UI.Image headerBg = UguiThemeFactory.CreateThemedPanel(
                "TopStatusHeader",
                root,
                UguiThemeFactory.GetHeaderBarSprite(),
                Color.white);
            RectTransform hdrRt = headerBg.rectTransform;
            hdrRt.anchorMin = new Vector2(0f, 1f);
            hdrRt.anchorMax = new Vector2(1f, 1f);
            hdrRt.pivot = new Vector2(0.5f, 1f);
            hdrRt.offsetMin = new Vector2(8f, -86f);
            hdrRt.offsetMax = new Vector2(-8f, -4f);

            // Left Group: Map Title & Floor -> Gold Pill -> Shard Pill
            _headerLeftGroupRt = UguiThemeFactory.CreateRect("HeaderLeftGroup", hdrRt);
            _headerLeftGroupRt.anchorMin = new Vector2(0f, 0.5f);
            _headerLeftGroupRt.anchorMax = new Vector2(0f, 0.5f);
            _headerLeftGroupRt.pivot = new Vector2(0f, 0.5f);
            _headerLeftGroupRt.sizeDelta = new Vector2(960f, 52f);
            _headerLeftGroupRt.anchoredPosition = new Vector2(62f, 0f);

            UnityEngine.UI.HorizontalLayoutGroup leftLayout = _headerLeftGroupRt.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            leftLayout.spacing = 12f;
            leftLayout.childAlignment = TextAnchor.MiddleLeft;
            leftLayout.childControlWidth = false;
            leftLayout.childControlHeight = false;
            leftLayout.childForceExpandWidth = false;
            leftLayout.childForceExpandHeight = false;

            _headerSummaryText = UguiThemeFactory.CreateTmpText(
                "HeaderSummaryText",
                _headerLeftGroupRt,
                string.Empty,
                21f,
                UguiThemeFactory.AccentGold,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            _headerSummaryText.enableAutoSizing = false;
            _headerSummaryText.textWrappingMode = TextWrappingModes.NoWrap;
            _headerSummaryText.overflowMode = TextOverflowModes.Truncate;
            _headerSummaryText.raycastTarget = false;
            RectTransform sumRt = _headerSummaryText.rectTransform;
            sumRt.sizeDelta = new Vector2(420f, 44f);
            UnityEngine.UI.ContentSizeFitter sumFitter = _headerSummaryText.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            sumFitter.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            sumFitter.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained;

            UnityEngine.UI.Image mapGoldPill = UguiThemeFactory.CreatePanel("HeaderGoldPill", _headerLeftGroupRt, new Color(0.06f, 0.09f, 0.14f, 0.94f), true);
            mapGoldPill.rectTransform.sizeDelta = new Vector2(142f, 44f);
            UguiThemeFactory.CreateOutlineFrame("Outline", mapGoldPill.rectTransform, UguiThemeFactory.AccentGold);

            Sprite mapGoldSprite = UiIconCatalog.GetGoldCoinIcon();
            UnityEngine.UI.Image mapGoldIcon = UguiThemeFactory.CreatePanel("GoldIcon", mapGoldPill.rectTransform, Color.white, false);
            mapGoldIcon.sprite = mapGoldSprite;
            mapGoldIcon.preserveAspect = true;
            mapGoldIcon.raycastTarget = false;
            mapGoldIcon.gameObject.SetActive(mapGoldSprite != null);
            RectTransform mgiRt = mapGoldIcon.rectTransform;
            mgiRt.anchorMin = new Vector2(0f, 0.5f);
            mgiRt.anchorMax = new Vector2(0f, 0.5f);
            mgiRt.pivot = new Vector2(0f, 0.5f);
            mgiRt.sizeDelta = new Vector2(24f, 24f);
            mgiRt.anchoredPosition = new Vector2(10f, 0f);

            _headerGoldText = UguiThemeFactory.CreateTmpText(
                "HeaderGoldText",
                mapGoldPill.rectTransform,
                string.Empty,
                14.5f,
                UguiThemeFactory.EnergyGold,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            _headerGoldText.richText = true;
            _headerGoldText.enableAutoSizing = true;
            _headerGoldText.fontSizeMin = 11.5f;
            _headerGoldText.fontSizeMax = 14.5f;
            RectTransform mgtRt = _headerGoldText.rectTransform;
            mgtRt.anchorMin = Vector2.zero;
            mgtRt.anchorMax = Vector2.one;
            mgtRt.offsetMin = new Vector2(mapGoldSprite != null ? 38f : 8f, 2f);
            mgtRt.offsetMax = new Vector2(-8f, -2f);

            UnityEngine.UI.Image mapShardPill = UguiThemeFactory.CreatePanel("HeaderShardPill", _headerLeftGroupRt, new Color(0.06f, 0.09f, 0.14f, 0.94f), true);
            mapShardPill.rectTransform.sizeDelta = new Vector2(142f, 44f);
            UguiThemeFactory.CreateOutlineFrame("Outline", mapShardPill.rectTransform, UguiThemeFactory.AccentGold);

            Sprite mapShardSprite = UiIconCatalog.GetCrownShardIcon();
            UnityEngine.UI.Image mapShardIcon = UguiThemeFactory.CreatePanel("ShardIcon", mapShardPill.rectTransform, Color.white, false);
            mapShardIcon.sprite = mapShardSprite;
            mapShardIcon.preserveAspect = true;
            mapShardIcon.raycastTarget = false;
            mapShardIcon.gameObject.SetActive(mapShardSprite != null);
            RectTransform msiRt = mapShardIcon.rectTransform;
            msiRt.anchorMin = new Vector2(0f, 0.5f);
            msiRt.anchorMax = new Vector2(0f, 0.5f);
            msiRt.pivot = new Vector2(0f, 0.5f);
            msiRt.sizeDelta = new Vector2(26f, 26f);
            msiRt.anchoredPosition = new Vector2(10f, 0f);

            _headerShardText = UguiThemeFactory.CreateTmpText(
                "HeaderShardText",
                mapShardPill.rectTransform,
                string.Empty,
                14.5f,
                UguiThemeFactory.EnergyGold,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            _headerShardText.richText = true;
            _headerShardText.enableAutoSizing = true;
            _headerShardText.fontSizeMin = 11.5f;
            _headerShardText.fontSizeMax = 14.5f;
            RectTransform mstRt = _headerShardText.rectTransform;
            mstRt.anchorMin = Vector2.zero;
            mstRt.anchorMax = Vector2.one;
            mstRt.offsetMin = new Vector2(mapShardSprite != null ? 40f : 8f, 2f);
            mstRt.offsetMax = new Vector2(-8f, -2f);

            // Right Group: Đầu hàng -> Chiến thuật -> Đội Hình -> Lưu Run -> (Mở Tầng Endless) -> Cài Đặt
            RectTransform btnsRt = UguiThemeFactory.CreateRect("HeaderButtonsRow", hdrRt);
            btnsRt.anchorMin = new Vector2(1f, 0.5f);
            btnsRt.anchorMax = new Vector2(1f, 0.5f);
            btnsRt.pivot = new Vector2(1f, 0.5f);
            btnsRt.sizeDelta = new Vector2(880f, 52f);
            btnsRt.anchoredPosition = new Vector2(-62f, 0f);

            UnityEngine.UI.HorizontalLayoutGroup layout = btnsRt.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            layout.spacing = 10f;
            layout.childAlignment = TextAnchor.MiddleRight;
            layout.childControlWidth = false;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;

            _surrenderButton = UguiThemeFactory.CreateThemedButton(
                "SurrenderBtn",
                btnsRt,
                "Đầu hàng",
                UguiThemeFactory.GetRivetedDangerButtonSprite(),
                Color.white,
                16.5f);
            _surrenderButton.GetComponent<RectTransform>().sizeDelta = new Vector2(124f, 50f);
            UnityEngine.UI.Image surrenderBgImg = _surrenderButton.GetComponent<UnityEngine.UI.Image>();
            if (surrenderBgImg != null)
            {
                surrenderBgImg.pixelsPerUnitMultiplier = 2.0f;
            }
            AttachHeaderIcon(_surrenderButton, "Surrender");
            _surrenderButton.onClick.AddListener(OnClickSurrenderRun);

            _policyButton = CreateHeaderButton("PolicyBtn", btnsRt, "Chiến thuật", 124f, new Color(0.24f, 0.66f, 0.78f, 1f), UguiThemeFactory.AllyCyan);
            AttachHeaderIcon(_policyButton, "Policy");
            _policyButton.onClick.AddListener(OnClickOpenPolicy);

            UnityEngine.UI.Button rosterInfoBtn = CreateHeaderButton("RosterInfoBtn", btnsRt, "Đội Hình", 114f, new Color(0.24f, 0.50f, 0.68f, 1f), UguiThemeFactory.CardSelectedGold);
            AttachHeaderIcon(rosterInfoBtn, "Roster");
            rosterInfoBtn.onClick.AddListener(OnClickOpenRosterDetail);

            _saveButton = CreateHeaderButton("SaveBtn", btnsRt, "Lưu Run", 118f, new Color(0.24f, 0.62f, 0.42f, 1f), UguiThemeFactory.HpGreen);
            AttachHeaderIcon(_saveButton, "Journal");
            _saveButton.onClick.AddListener(OnClickSaveJson);

            _unlockEndlessButton = UguiThemeFactory.CreateThemedButton(
                "UnlockEndlessBtn",
                btnsRt,
                "Mở Tầng Endless",
                UguiThemeFactory.GetGoldButtonSprite(),
                Color.white,
                17f);
            _unlockEndlessButton.GetComponent<RectTransform>().sizeDelta = new Vector2(196f, 50f);
            _unlockEndlessButton.onClick.AddListener(OnClickUnlockEndless);
            _unlockEndlessButton.gameObject.SetActive(false);

            _settingsButton = CreateHeaderButton("SettingsBtn", btnsRt, "Cài Đặt", 126f, new Color(0.32f, 0.42f, 0.56f, 1f), new Color(0.55f, 0.65f, 0.82f, 0.85f));
            AttachHeaderIcon(_settingsButton, "Settings");
            _settingsButton.onClick.AddListener(OnClickOpenSettings);
        }

        private void BuildPlayerAvatar(RectTransform parent)
        {
            _avatarRoot = UguiThemeFactory.CreateRect("PlayerMapAvatar", parent);
            _avatarRoot.sizeDelta = new Vector2(150f, 162f);

            RectTransform shadowRt = UguiThemeFactory.CreateRect("DropShadow", _avatarRoot);
            shadowRt.anchorMin = new Vector2(0.5f, 0.5f);
            shadowRt.anchorMax = new Vector2(0.5f, 0.5f);
            shadowRt.sizeDelta = new Vector2(88f, 28f);
            shadowRt.anchoredPosition = new Vector2(0f, -20f);
            UnityEngine.UI.Image shadowImg = shadowRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            shadowImg.sprite = ProceduralUnitArtFactory.GetDropShadowSprite();
            shadowImg.color = new Color(0f, 0f, 0f, 0.52f);
            shadowImg.raycastTarget = false;

            _avatarBodyRt = UguiThemeFactory.CreateRect("AvatarSprite", _avatarRoot);
            _avatarBodyRt.anchorMin = new Vector2(0.5f, 0.5f);
            _avatarBodyRt.anchorMax = new Vector2(0.5f, 0.5f);
            _avatarBodyRt.sizeDelta = new Vector2(148f, 148f);
            _avatarBodyRt.anchoredPosition = new Vector2(0f, 34f);
            _avatarImage = _avatarBodyRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            _avatarImage.preserveAspect = true;
            _avatarImage.raycastTarget = false;
            EnsureKalvinAvatarSprite();

            // Floating Toast near avatar after resolving non-combat nodes
            UnityEngine.UI.Image toastBg = UguiThemeFactory.CreatePanel(
                "AvatarToast",
                parent,
                new Color(0.07f, 0.11f, 0.17f, 0.96f),
                true);
            toastBg.raycastTarget = false;
            _travelToastRoot = toastBg.gameObject;
            _travelToastRt = toastBg.rectTransform;
            _travelToastRt.sizeDelta = new Vector2(460f, 70f);
            UguiThemeFactory.CreateOutlineFrame("Outline", _travelToastRt, UguiThemeFactory.AccentGold);

            _travelToastText = UguiThemeFactory.CreateTmpText(
                "ToastText",
                _travelToastRt,
                string.Empty,
                14f,
                UguiThemeFactory.AccentGold,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            _travelToastText.enableAutoSizing = true;
            _travelToastText.fontSizeMin = 11f;
            _travelToastText.fontSizeMax = 14.5f;
            _travelToastText.overflowMode = TextOverflowModes.Truncate;
            StretchFull(_travelToastText.rectTransform, 12f, 6f);
            _travelToastRoot.SetActive(false);
        }

        private void BuildBottomMiniRosterStrip(RectTransform root)
        {
            // Compact 5-hero dock anchored at bottom-left, paired cleanly with Bottom-Right Info Dock
            UnityEngine.UI.Image bottomBackdrop = UguiThemeFactory.CreateThemedPanel(
                "BottomBarBackdrop",
                root,
                UguiThemeFactory.GetFooterBarSprite(),
                Color.white);
            bottomBackdrop.raycastTarget = false;
            RectTransform bdRt = bottomBackdrop.rectTransform;
            bdRt.anchorMin = new Vector2(0f, 0f);
            bdRt.anchorMax = new Vector2(0f, 0f);
            bdRt.pivot = new Vector2(0f, 0f);
            bdRt.anchoredPosition = new Vector2(14f, 10f);
            bdRt.sizeDelta = new Vector2(1148f, 106f);

            RectTransform stripRt = UguiThemeFactory.CreateRect("BottomLeftMiniRosterStrip", bdRt);
            stripRt.anchorMin = new Vector2(0f, 0.5f);
            stripRt.anchorMax = new Vector2(0f, 0.5f);
            stripRt.pivot = new Vector2(0f, 0.5f);
            stripRt.sizeDelta = new Vector2(1120f, 86f);
            stripRt.anchoredPosition = new Vector2(14f, 0f);

            for (int i = 0; i < MaxMiniRosterPills; i++)
            {
                int capturedIdx = i;
                MiniRosterPill pill = new MiniRosterPill();
                UnityEngine.UI.Image bg = UguiThemeFactory.CreateThemedPanel(
                    $"MiniPill_{i}",
                    stripRt,
                    UguiThemeFactory.GetCharacterCardSprite(),
                    Color.white);
                bg.raycastTarget = true;
                UnityEngine.UI.Button pillBtn = bg.gameObject.AddComponent<UnityEngine.UI.Button>();
                pillBtn.targetGraphic = bg;
                pillBtn.onClick.AddListener(() => OnClickMiniRosterPill(capturedIdx));
                RectTransform pRt = bg.rectTransform;
                pRt.anchorMin = new Vector2(0f, 0.5f);
                pRt.anchorMax = new Vector2(0f, 0.5f);
                pRt.pivot = new Vector2(0f, 0.5f);
                pRt.sizeDelta = new Vector2(216f, 82f);
                pRt.anchoredPosition = new Vector2(i * 224f, 0f);

                UnityEngine.UI.Image roleBadge = UguiThemeFactory.CreatePanel(
                    "RoleBadge",
                    pRt,
                    UguiThemeFactory.AllyCyan,
                    false);
                roleBadge.raycastTarget = false;
                RectTransform rbRt = roleBadge.rectTransform;
                rbRt.anchorMin = new Vector2(0f, 0f);
                rbRt.anchorMax = new Vector2(0f, 1f);
                rbRt.pivot = new Vector2(0f, 0.5f);
                rbRt.offsetMin = new Vector2(6f, 10f);
                rbRt.offsetMax = new Vector2(12f, -10f);

                UnityEngine.UI.Image portFrame = UguiThemeFactory.CreatePanel(
                    "PortraitFrame",
                    pRt,
                    UguiThemeFactory.PortraitFrameDark,
                    true);
                portFrame.raycastTarget = false;
                RectTransform pfRt = portFrame.rectTransform;
                pfRt.anchorMin = new Vector2(0f, 0.5f);
                pfRt.anchorMax = new Vector2(0f, 0.5f);
                pfRt.pivot = new Vector2(0f, 0.5f);
                pfRt.sizeDelta = new Vector2(52f, 52f);
                pfRt.anchoredPosition = new Vector2(17f, 0f);
                pill.PortraitOutline = UguiThemeFactory.CreateOutlineFrame("Outline", pfRt, UguiThemeFactory.CardBorderBronze);

                UnityEngine.UI.Image portImg = UguiThemeFactory.CreatePanel("PortraitIcon", pfRt, Color.white, false);
                portImg.raycastTarget = false;
                portImg.preserveAspect = true;
                StretchFull(portImg.rectTransform, 2f, 2f);
                pill.PortraitIcon = portImg;
                pill.PortraitIcon.gameObject.SetActive(false);

                pill.Root = bg.gameObject;
                pill.RoleBadge = roleBadge;
                pill.NameText = UguiThemeFactory.CreateTmpText(
                    "Name",
                    pRt,
                    string.Empty,
                    17f,
                    UguiThemeFactory.TextPrimary,
                    TextAnchor.MiddleLeft,
                    FontStyle.Bold);
                pill.NameText.enableAutoSizing = true;
                pill.NameText.fontSizeMin = 13f;
                pill.NameText.fontSizeMax = 17f;
                pill.NameText.overflowMode = TextOverflowModes.Truncate;
                RectTransform nameRt = pill.NameText.rectTransform;
                nameRt.anchorMin = new Vector2(0f, 0.48f);
                nameRt.anchorMax = new Vector2(1f, 1f);
                nameRt.offsetMin = new Vector2(76f, 0f);
                nameRt.offsetMax = new Vector2(-10f, -6f);

                UnityEngine.UI.Image hpTrack = UguiThemeFactory.CreatePanel("HpTrack", pRt, new Color(0.08f, 0.065f, 0.055f, 1f), false);
                hpTrack.raycastTarget = false;
                RectTransform trackRt = hpTrack.rectTransform;
                trackRt.anchorMin = new Vector2(0f, 0f);
                trackRt.anchorMax = new Vector2(1f, 0f);
                trackRt.pivot = new Vector2(0.5f, 0f);
                trackRt.offsetMin = new Vector2(76f, 12f);
                trackRt.offsetMax = new Vector2(-12f, 34f);

                UnityEngine.UI.Image hpFill = UguiThemeFactory.CreatePanel("HpFill", trackRt, UguiThemeFactory.HpGreen, false);
                hpFill.raycastTarget = false;
                pill.HpFillRect = hpFill.rectTransform;
                StretchFull(pill.HpFillRect, 0f, 0f);

                pill.HpValueText = UguiThemeFactory.CreateTmpText(
                    "HpValueText",
                    trackRt,
                    string.Empty,
                    13.5f,
                    Color.white,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold);
                StretchFull(pill.HpValueText.rectTransform, 2f, 0f);

                pill.Root.SetActive(false);
                _miniRosterPills[i] = pill;
            }
        }

        private void BuildBottomRightInfoDock(RectTransform root)
        {
            UnityEngine.UI.Image rightDock = UguiThemeFactory.CreateThemedPanel(
                "BottomRightMapInfoDock",
                root,
                UguiThemeFactory.GetFooterBarSprite(),
                Color.white);
            RectTransform rdRt = rightDock.rectTransform;
            rdRt.anchorMin = new Vector2(1f, 0f);
            rdRt.anchorMax = new Vector2(1f, 0f);
            rdRt.pivot = new Vector2(1f, 0f);
            rdRt.anchoredPosition = new Vector2(-14f, 10f);
            rdRt.sizeDelta = new Vector2(730f, 106f);

            // Top Half: Collected Relic Tray (up to 9 relics with hover tooltips)
            TextMeshProUGUI relicLabel = UguiThemeFactory.CreateTmpText(
                "RelicTrayLabel",
                rdRt,
                "DI VẬT:",
                16f,
                UguiThemeFactory.AccentGold,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            relicLabel.raycastTarget = false;
            RectTransform rlRt = relicLabel.rectTransform;
            rlRt.anchorMin = new Vector2(0f, 1f);
            rlRt.anchorMax = new Vector2(0f, 1f);
            rlRt.pivot = new Vector2(0f, 1f);
            rlRt.sizeDelta = new Vector2(92f, 42f);
            rlRt.anchoredPosition = new Vector2(18f, -10f);

            _mapRelicEmptyText = UguiThemeFactory.CreateTmpText(
                "RelicEmptyText",
                rdRt,
                "Chưa có Di vật",
                15.5f,
                UguiThemeFactory.TextMuted,
                TextAnchor.MiddleLeft,
                FontStyle.Italic);
            _mapRelicEmptyText.raycastTarget = false;
            RectTransform retRt = _mapRelicEmptyText.rectTransform;
            retRt.anchorMin = new Vector2(0f, 1f);
            retRt.anchorMax = new Vector2(1f, 1f);
            retRt.pivot = new Vector2(0f, 1f);
            retRt.offsetMin = new Vector2(106f, -52f);
            retRt.offsetMax = new Vector2(-18f, -10f);

            // Viewport cắt + nội dung tự giãn theo số Di vật, cuộn ngang bằng con lăn chuột
            RectTransform relicRowRt = UguiThemeFactory.CreateRect("MapRelicViewport", rdRt);
            relicRowRt.anchorMin = new Vector2(0f, 1f);
            relicRowRt.anchorMax = new Vector2(1f, 1f);
            relicRowRt.pivot = new Vector2(0f, 1f);
            relicRowRt.offsetMin = new Vector2(106f, -52f);
            relicRowRt.offsetMax = new Vector2(-18f, -10f);
            relicRowRt.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();

            RectTransform relicContentRt = UguiThemeFactory.CreateRect("MapRelicIconsRow", relicRowRt);
            relicContentRt.anchorMin = new Vector2(0f, 0f);
            relicContentRt.anchorMax = new Vector2(0f, 1f);
            relicContentRt.pivot = new Vector2(0f, 0.5f);
            relicContentRt.anchoredPosition = Vector2.zero;
            relicContentRt.sizeDelta = Vector2.zero;
            UnityEngine.UI.HorizontalLayoutGroup rLayout = relicContentRt.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            rLayout.spacing = 8f;
            rLayout.padding = new RectOffset(2, 2, 0, 0);
            rLayout.childAlignment = TextAnchor.MiddleLeft;
            rLayout.childControlWidth = false;
            rLayout.childControlHeight = false;
            rLayout.childForceExpandWidth = false;
            rLayout.childForceExpandHeight = false;
            UnityEngine.UI.ContentSizeFitter relicFitter = relicContentRt.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            relicFitter.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            relicFitter.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained;

            _mapRelicScroller = relicRowRt.gameObject.AddComponent<UiWheelScroller>();
            _mapRelicScroller.Viewport = relicRowRt;
            _mapRelicScroller.Content = relicContentRt;
            _mapRelicScroller.StepPixels = 46f;

            for (int i = 0; i < MaxMapRelicTraySlots; i++)
            {
                int capturedIdx = i;
                MapRelicSlot rSlot = new MapRelicSlot();
                UnityEngine.UI.Image slotBg = UguiThemeFactory.CreatePanel($"MapRelic_{i}", relicContentRt, new Color(0.06f, 0.09f, 0.15f, 0.96f), true);
                slotBg.raycastTarget = true;
                slotBg.rectTransform.sizeDelta = new Vector2(38f, 38f);
                rSlot.Root = slotBg.gameObject;
                rSlot.Outline = UguiThemeFactory.CreateOutlineFrame("Outline", slotBg.rectTransform, UguiThemeFactory.AccentGold);

                UnityEngine.UI.Image ic = UguiThemeFactory.CreatePanel("Icon", slotBg.rectTransform, Color.white, false);
                ic.preserveAspect = true;
                ic.raycastTarget = false;
                StretchFull(ic.rectTransform, 4f, 4f);
                rSlot.IconImage = ic;

                UiHoverTrigger trigger = slotBg.gameObject.AddComponent<UiHoverTrigger>();
                trigger.OnEnter = () => ShowMapRelicTooltip(_mapRelicSlots[capturedIdx].BoundRelic, slotBg.rectTransform);
                trigger.OnExit = HideTooltip;

                rSlot.Root.SetActive(false);
                _mapRelicSlots[i] = rSlot;
            }

            // Divider line
            UnityEngine.UI.Image divider = UguiThemeFactory.CreatePanel("LegendDivider", rdRt, new Color(0.42f, 0.54f, 0.70f, 0.30f), false);
            divider.raycastTarget = false;
            RectTransform dvRt = divider.rectTransform;
            dvRt.anchorMin = new Vector2(0f, 0f);
            dvRt.anchorMax = new Vector2(1f, 0f);
            dvRt.pivot = new Vector2(0.5f, 0f);
            dvRt.offsetMin = new Vector2(18f, 48f);
            dvRt.offsetMax = new Vector2(-18f, 50f);

            // Bottom Half: 5-Icon Map Legend
            RectTransform legendRowRt = UguiThemeFactory.CreateRect("MapLegendRow", rdRt);
            legendRowRt.anchorMin = new Vector2(0f, 0f);
            legendRowRt.anchorMax = new Vector2(1f, 0f);
            legendRowRt.pivot = new Vector2(0.5f, 0f);
            legendRowRt.offsetMin = new Vector2(18f, 10f);
            legendRowRt.offsetMax = new Vector2(-18f, 44f);
            UnityEngine.UI.HorizontalLayoutGroup lLayout = legendRowRt.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            lLayout.spacing = 12f;
            lLayout.childAlignment = TextAnchor.MiddleCenter;
            lLayout.childControlWidth = true;
            lLayout.childControlHeight = true;
            lLayout.childForceExpandWidth = true;
            lLayout.childForceExpandHeight = true;

            CreateLegendChip(legendRowRt, CampaignNodeType.Combat, "Thường", UguiThemeFactory.TextPrimary);
            CreateLegendChip(legendRowRt, CampaignNodeType.EliteCombat, "Tinh Anh", new Color(0.86f, 0.64f, 1.00f, 1f));
            CreateLegendChip(legendRowRt, CampaignNodeType.Event, "Kho Báu", new Color(1.00f, 0.84f, 0.36f, 1f));
            CreateLegendChip(legendRowRt, CampaignNodeType.Shop, "Cửa Hàng", new Color(1.00f, 0.72f, 0.28f, 1f));
            CreateLegendChip(legendRowRt, CampaignNodeType.Boss, "Boss", UguiThemeFactory.AccentGold);
        }

        private static void CreateLegendChip(Transform parent, CampaignNodeType nodeType, string label, Color textColor)
        {
            RectTransform chipRt = UguiThemeFactory.CreateRect($"Legend_{nodeType}", parent);
            Sprite icSprite = UiIconCatalog.GetMapNodeTypeIcon(nodeType);
            UnityEngine.UI.Image icImg = UguiThemeFactory.CreatePanel("Icon", chipRt, Color.white, false);
            icImg.sprite = icSprite;
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;
            icImg.gameObject.SetActive(icSprite != null);
            RectTransform icRt = icImg.rectTransform;
            icRt.anchorMin = new Vector2(0f, 0.5f);
            icRt.anchorMax = new Vector2(0f, 0.5f);
            icRt.pivot = new Vector2(0f, 0.5f);
            icRt.sizeDelta = new Vector2(28f, 28f);
            icRt.anchoredPosition = new Vector2(4f, 0f);

            TextMeshProUGUI txt = UguiThemeFactory.CreateTmpText("Text", chipRt, label, 16f, textColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            txt.raycastTarget = false;
            txt.enableAutoSizing = true;
            txt.fontSizeMin = 13.5f;
            txt.fontSizeMax = 16.5f;
            RectTransform tRt = txt.rectTransform;
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.one;
            tRt.offsetMin = new Vector2(icSprite != null ? 36f : 6f, 0f);
            tRt.offsetMax = new Vector2(-2f, 0f);
        }

        private void BuildTooltipCard(RectTransform root)
        {
            UnityEngine.UI.Image panel = UguiThemeFactory.CreatePanel(
                "FloatingTooltipCard",
                root,
                UguiThemeFactory.PanelBg,
                true);
            panel.raycastTarget = false;
            _tooltipRoot = panel.gameObject;
            _tooltipRt = panel.rectTransform;
            _tooltipRt.anchorMin = new Vector2(0.5f, 0.5f);
            _tooltipRt.anchorMax = new Vector2(0.5f, 0.5f);
            _tooltipRt.pivot = new Vector2(0.5f, 0f);
            _tooltipRt.sizeDelta = new Vector2(540f, 238f);

            _tooltipOutline = UguiThemeFactory.CreateOutlineFrame("Outline", _tooltipRt, UguiThemeFactory.AccentGold);

            RectTransform iconRt = UguiThemeFactory.CreateRect("TypeIcon", _tooltipRt);
            iconRt.anchorMin = new Vector2(0f, 1f);
            iconRt.anchorMax = new Vector2(0f, 1f);
            iconRt.pivot = new Vector2(0f, 1f);
            iconRt.sizeDelta = new Vector2(42f, 42f);
            iconRt.anchoredPosition = new Vector2(20f, -14f);
            _tooltipTypeIcon = iconRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            _tooltipTypeIcon.preserveAspect = true;
            _tooltipTypeIcon.raycastTarget = false;

            _tooltipTitleText = UguiThemeFactory.CreateTmpText(
                "Title",
                _tooltipRt,
                string.Empty,
                22f,
                UguiThemeFactory.AccentGold,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            _tooltipTitleText.enableAutoSizing = true;
            _tooltipTitleText.fontSizeMin = 18f;
            _tooltipTitleText.fontSizeMax = 22f;
            _tooltipTitleText.overflowMode = TextOverflowModes.Truncate;
            RectTransform titleRt = _tooltipTitleText.rectTransform;
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.offsetMin = new Vector2(72f, -54f);
            titleRt.offsetMax = new Vector2(-20f, -14f);

            UnityEngine.UI.Image tipDiv = UguiThemeFactory.CreatePanel("TipDivider", _tooltipRt, new Color(0.45f, 0.58f, 0.78f, 0.35f), false);
            tipDiv.raycastTarget = false;
            RectTransform tdRt = tipDiv.rectTransform;
            tdRt.anchorMin = new Vector2(0f, 1f);
            tdRt.anchorMax = new Vector2(1f, 1f);
            tdRt.pivot = new Vector2(0.5f, 1f);
            tdRt.offsetMin = new Vector2(20f, -63.5f);
            tdRt.offsetMax = new Vector2(-20f, -62f);

            _tooltipMetaText = UguiThemeFactory.CreateTmpText(
                "Meta",
                _tooltipRt,
                string.Empty,
                18f,
                new Color(0.94f, 0.96f, 1.00f, 1f),
                TextAnchor.UpperLeft,
                FontStyle.Normal);
            _tooltipMetaText.richText = true;
            _tooltipMetaText.lineSpacing = 4f;
            _tooltipMetaText.enableAutoSizing = true;
            _tooltipMetaText.fontSizeMin = 15.5f;
            _tooltipMetaText.fontSizeMax = 18.5f;
            _tooltipMetaText.overflowMode = TextOverflowModes.Truncate;
            RectTransform metaRt = _tooltipMetaText.rectTransform;
            metaRt.anchorMin = new Vector2(0f, 0f);
            metaRt.anchorMax = new Vector2(1f, 1f);
            metaRt.offsetMin = new Vector2(20f, 48f);
            metaRt.offsetMax = new Vector2(-20f, -72f);

            _tooltipStatusText = UguiThemeFactory.CreateTmpText(
                "Status",
                _tooltipRt,
                string.Empty,
                16.5f,
                UguiThemeFactory.AllyCyan,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            RectTransform statusRt = _tooltipStatusText.rectTransform;
            statusRt.anchorMin = new Vector2(0f, 0f);
            statusRt.anchorMax = new Vector2(1f, 0f);
            statusRt.pivot = new Vector2(0.5f, 0f);
            statusRt.offsetMin = new Vector2(20f, 14f);
            statusRt.offsetMax = new Vector2(-20f, 44f);

            _tooltipRoot.SetActive(false);
        }

        private void RefreshIfDirty()
        {
            RunState run = sandboxController != null ? sandboxController.CurrentRun : null;

            if (run == null)
            {
                if (_mapDirty || _lastRun != null)
                {
                    _mapDirty = false;
                    _lastRun = null;
                    ClearMapElements();
                    ClearTilemaps();
                    _headerSummaryText.text = "CHƯA CÓ DỮ LIỆU BẢN ĐỒ";
                    _unlockEndlessButton.gameObject.SetActive(false);
                }
                return;
            }

            int relicCount = run.CollectedRelics != null ? run.CollectedRelics.Count : 0;
            int bankedShards = (sandboxController != null && sandboxController.MetaState != null)
                ? sandboxController.MetaState.CrownShards
                : 0;
            bool structuralDirty = _mapDirty ||
                                   _lastRun != run ||
                                   _lastCurrentNodeId != run.CurrentNodeId ||
                                   _lastFloor != run.CurrentFloor ||
                                   _lastBattlesWon != run.BattlesWon ||
                                   _lastEndlessDepth != run.EndlessFloorDepth ||
                                   _lastRunCompleted != run.IsRunCompleted ||
                                   _lastRelicCount != relicCount ||
                                   _lastRunShards != run.ShardsEarnedThisRun ||
                                   _lastBankedShards != bankedShards ||
                                   _lastGold != run.Gold;

            if (structuralDirty)
            {
                if (_lastRun != run)
                {
                    HideTravelToast();
                }

                _mapDirty = false;
                _lastRun = run;
                _lastCurrentNodeId = run.CurrentNodeId;
                _lastFloor = run.CurrentFloor;
                _lastBattlesWon = run.BattlesWon;
                _lastEndlessDepth = run.EndlessFloorDepth;
                _lastRunCompleted = run.IsRunCompleted;
                _lastRelicCount = relicCount;
                _lastRunShards = run.ShardsEarnedThisRun;
                _lastBankedShards = bankedShards;
                _lastGold = run.Gold;

                RebuildWorldMap(run);
            }
        }

        private void RebuildWorldMap(RunState run)
        {
            EnsureTilesLoaded();
            if (_worldGrid == null)
            {
                BuildWorldTilemapGrid();
            }

            ClearMapElements();
            ResetGridBuffers();

            int sectorIndex;
            int startFloor;
            int endFloor;
            ResolveCurrentSectorRange(run, out sectorIndex, out startFloor, out endFloor);

            if (sectorIndex >= 1)
            {
                EnsureEndlessSectorPopulated(run, endFloor);
                _lastEndlessDepth = run.EndlessFloorDepth;
            }

            int presetIndex = CampaignGenerator.GetMapPresetIndex(sectorIndex);
            ActiveSectorIndex = sectorIndex;
            ActiveMapPresetIndex = presetIndex;

            CampaignNode currentNode = run.GetCurrentNode();
            // Nếu đã hoàn thành node hiện tại và có tầng tiếp theo thì hiển thị đúng số tầng đang chuẩn bị tiến tới
            int displayFloor = (currentNode != null && currentNode.IsCompleted && currentNode.NextNodeIds.Count > 0)
                ? (run.CurrentFloor + 2)
                : (run.CurrentFloor + 1);
            int bankedShards = (sandboxController != null && sandboxController.MetaState != null)
                ? sandboxController.MetaState.CrownShards
                : 0;
            string presetName = GetMapPresetDisplayName(presetIndex);
            _headerSummaryText.text = $"MAP {presetIndex}: {presetName}  •  TẦNG {displayFloor}";
            if (_headerLeftGroupRt != null)
            {
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(_headerLeftGroupRt);
            }
            if (_headerGoldText != null)
            {
                _headerGoldText.text = $"<color=#FFD144>{run.Gold}</color> Vàng";
            }
            if (_headerShardText != null)
            {
                int currentShards = bankedShards + (!run.ShardsBankedForRun ? run.ShardsEarnedThisRun : 0);
                _headerShardText.text = $"<color=#FFD144>{currentShards}</color> Shards";
            }

            bool canUnlockEndless = run.IsRunCompleted ||
                                    (currentNode != null && currentNode.IsCompleted && currentNode.NextNodeIds.Count == 0);
            _unlockEndlessButton.gameObject.SetActive(canUnlockEndless);

            // Collect only the nodes belonging to the active Sector (Method A: Sector Paging)
            _sectorNodesBuffer.Clear();
            _floorNodeCounts.Clear();
            for (int i = 0; i < run.Nodes.Count; i++)
            {
                CampaignNode n = run.Nodes[i];
                if (n == null || n.FloorIndex < startFloor || n.FloorIndex > endFloor) continue;

                _sectorNodesBuffer.Add(n);
                int existingCount;
                _floorNodeCounts.TryGetValue(n.FloorIndex, out existingCount);
                _floorNodeCounts[n.FloorIndex] = existingCount + 1;
            }

            int presetSeed = unchecked(CampaignGenerator.FixedCampaignSeed + presetIndex * 1009);

            // 1. Handcrafted coordinates for Trailhead and all Nodes inside the active 1..4 preset
            Vector2Int trailheadCell = new Vector2Int(-11, 0);

            for (int i = 0; i < _sectorNodesBuffer.Count; i++)
            {
                CampaignNode n = _sectorNodesBuffer[i];

                Vector2Int nodeCell = ResolveHandcraftedNodeCell(
                    presetIndex,
                    n.FloorIndex,
                    n.LaneIndex,
                    startFloor);
                _nodeGridCells[n.NodeId] = nodeCell;
                ReserveNodeArea(nodeCell);
                ReserveDecorExclusionForNode(nodeCell, n.NodeType == CampaignNodeType.Boss);
            }
            ReserveNodeArea(trailheadCell);
            ReserveDecorExclusionForCell(trailheadCell, 1, 1, 1, 1);

            // 2. Carve clean handcrafted 1-tile road & bridge network
            CarveCleanSectorRoadNetwork(run, currentNode, presetIndex, sectorIndex, startFloor, endFloor, trailheadCell);

            // 3. Apply fixed preset biome, lakes/rivers/moat and curated props
            MapStructureTemplate template;
            BiomeType sectorBiome;
            SelectSectorTemplateAndBiome(presetIndex, out template, out sectorBiome);

            ApplyBiomeStructureTemplate(template, presetIndex, presetSeed, endFloor, sectorIndex, startFloor);
            ApplyWaterShoreTransitions();
            if (!TryPaintSectorAtlas(presetIndex))
            {
                PlaceDecorProps(template, presetIndex, sectorBiome, presetSeed, trailheadCell);
                PaintTilemaps(sectorBiome);
            }

            // 5. Spawn UI node markers positioned cleanly over their respective tile centers
            ComputeReachableNodeIds(run, currentNode);

            for (int i = 0; i < _sectorNodesBuffer.Count; i++)
            {
                CampaignNode node = _sectorNodesBuffer[i];
                if (!_nodeGridCells.TryGetValue(node.NodeId, out Vector2Int markerCell)) continue;

                bool isCurrent = node.NodeId == run.CurrentNodeId;
                bool isNextAvailable = currentNode != null &&
                                       currentNode.IsCompleted &&
                                       currentNode.NextNodeIds != null &&
                                       currentNode.NextNodeIds.Contains(node.NodeId);
                bool isStartSelectable = node.FloorIndex == 0 && !node.IsCompleted;
                bool canSelect = (isCurrent && !node.IsCompleted) || isNextAvailable || isStartSelectable;
                bool isAvailableHighlight = isNextAvailable || isStartSelectable || (isCurrent && !node.IsCompleted);
                bool isUnreachableOrCompleted = node.IsCompleted || !_reachableNodeIds.Contains(node.NodeId);

                GameObject markerObj = new GameObject($"MapMarker_{node.NodeId}", typeof(RectTransform));
                RectTransform markerRt = markerObj.GetComponent<RectTransform>();
                markerRt.SetParent(_markersLayer, false);
                markerRt.anchorMin = new Vector2(0.5f, 0.5f);
                markerRt.anchorMax = new Vector2(0.5f, 0.5f);
                markerRt.pivot = new Vector2(0.5f, 0.5f);
                markerRt.anchoredPosition = CellToCanvasPosition(markerCell);

                MapNodeMarkerView marker = markerObj.AddComponent<MapNodeMarkerView>();
                marker.Bind(node, isCurrent, isAvailableHighlight, canSelect, isUnreachableOrCompleted,
                    presetIndex, NodeBases[DetailRow(presetIndex)]);
                marker.SetTravelingLock(_isTraveling);
                marker.OnNodeClicked += HandleMarkerClicked;
                marker.OnNodeHoverChanged += HandleMarkerHoverChanged;
                _spawnedMarkers.Add(marker);

                MarkerCellBinding binding = new MarkerCellBinding();
                binding.Marker = marker;
                binding.Cell = markerCell;
                _markerBindings.Add(binding);
            }

            // 6. Sync Player Avatar resting cell & sprite (Kalvin)
            EnsureKalvinAvatarSprite();

            if (!_isTraveling)
            {
                bool standAtTrailhead = currentNode == null ||
                                        currentNode.FloorIndex < startFloor ||
                                        (currentNode.FloorIndex == startFloor && !currentNode.IsCompleted);

                if (standAtTrailhead)
                {
                    _avatarCurrentCell = trailheadCell;
                }
                else if (currentNode != null && _nodeGridCells.TryGetValue(currentNode.NodeId, out Vector2Int currCell))
                {
                    _avatarCurrentCell = currCell;
                }
                else
                {
                    _avatarCurrentCell = trailheadCell;
                }

                _avatarBasePos = CellToCanvasPosition(_avatarCurrentCell);
                _avatarRoot.anchoredPosition = _avatarBasePos;
            }

            _lastScreenWidth = Screen.width;
            _lastScreenHeight = Screen.height;
            RefreshMiniRosterPills(run);
            RefreshBottomRightRelicTray(run);
        }

        private static void ResolveCurrentSectorRange(RunState run, out int sectorIndex, out int startFloor, out int endFloor)
        {
            int maxFloor = GetMaxFloor(run);
            if (run.EndlessFloorDepth <= 0 || maxFloor <= 4)
            {
                sectorIndex = 0;
                startFloor = 0;
                endFloor = 4;
                return;
            }

            int activeEndlessFloor = -1;
            CampaignNode currentNode = run.GetCurrentNode();

            if (currentNode != null && currentNode.IsCompleted)
            {
                if (currentNode.NextNodeIds != null)
                {
                    for (int i = 0; i < currentNode.NextNodeIds.Count; i++)
                    {
                        CampaignNode nextNode = run.GetNode(currentNode.NextNodeIds[i]);
                        if (nextNode != null &&
                            nextNode.FloorIndex >= 5 &&
                            (activeEndlessFloor < 0 || nextNode.FloorIndex < activeEndlessFloor))
                        {
                            activeEndlessFloor = nextNode.FloorIndex;
                        }
                    }
                }

                if (activeEndlessFloor < 0 && currentNode.FloorIndex >= 5)
                {
                    activeEndlessFloor = currentNode.FloorIndex;
                }
            }
            else if (currentNode != null && !currentNode.IsCompleted && currentNode.FloorIndex >= 5)
            {
                activeEndlessFloor = currentNode.FloorIndex;
            }

            if (activeEndlessFloor < 0)
            {
                int highestCompletedFloor = 4;
                if (run.Nodes != null)
                {
                    for (int i = 0; i < run.Nodes.Count; i++)
                    {
                        CampaignNode n = run.Nodes[i];
                        if (n != null && n.IsCompleted && n.FloorIndex > highestCompletedFloor)
                        {
                            highestCompletedFloor = n.FloorIndex;
                        }
                    }
                }
                activeEndlessFloor = Mathf.Clamp(highestCompletedFloor + 1, 5, maxFloor);
            }

            sectorIndex = 1 + ((activeEndlessFloor - 5) / CampaignGenerator.EndlessFloorsPerMap);
            startFloor = 5 + (sectorIndex - 1) * CampaignGenerator.EndlessFloorsPerMap;
            endFloor = startFloor + CampaignGenerator.EndlessFloorsPerMap - 1;
        }

        private static int GetMaxFloor(RunState run)
        {
            int maxFloor = 0;
            if (run == null || run.Nodes == null) return 0;
            for (int i = 0; i < run.Nodes.Count; i++)
            {
                CampaignNode n = run.Nodes[i];
                if (n != null && n.FloorIndex > maxFloor)
                {
                    maxFloor = n.FloorIndex;
                }
            }
            return maxFloor;
        }

        private static void EnsureEndlessSectorPopulated(RunState run, int targetEndFloor)
        {
            if (run == null) return;
            int safety = 0;
            while (GetMaxFloor(run) < targetEndFloor && safety < 8)
            {
                CampaignGenerator.AdvanceToNextEndlessFloor(run);
                safety++;
            }
        }

        private static string GetMapPresetDisplayName(int presetIndex)
        {
            switch (presetIndex)
            {
                case 1:  return "BIÊN GIỚI";
                case 2:  return "HÀO THÀNH CỔ";
                case 3:  return "BÁN ĐẢO TÀN TÍCH";
                default: return "PHÁO ĐÀI CỔ NGỮ";
            }
        }

        private static int ResolveNodeTileX(int floorIndex, int sectorIndex, int startFloor)
        {
            if (sectorIndex == 0)
            {
                switch (floorIndex)
                {
                    case 0:  return -8;
                    case 1:  return -4;
                    case 2:  return 0;
                    case 3:  return 4;
                    default: return 9;
                }
            }

            int presetIndex = CampaignGenerator.GetMapPresetIndex(sectorIndex);
            int localCol = floorIndex - startFloor;
            switch (presetIndex)
            {
                case 2:
                    switch (localCol)
                    {
                        case 0:  return -8;
                        case 1:  return -4;
                        case 2:  return 2;
                        case 3:  return 6;
                        default: return 9;
                    }
                case 3:
                    switch (localCol)
                    {
                        case 0:  return -8;
                        case 1:  return -4;
                        case 2:  return 0;
                        case 3:  return 4;
                        default: return 9;
                    }
                default: // Preset 4
                    switch (localCol)
                    {
                        case 0:  return -9;
                        case 1:  return -5;
                        case 2:  return -1;
                        case 3:  return 3;
                        default: return 9;
                    }
            }
        }

        private static Vector2Int ResolveHandcraftedNodeCell(
            int presetIndex,
            int floorIndex,
            int laneIndex,
            int startFloor)
        {
            if (presetIndex == 1)
            {
                switch (floorIndex)
                {
                    case 0: return new Vector2Int(-8, 0);
                    case 1: return laneIndex == 0 ? new Vector2Int(-4, 3) : new Vector2Int(-4, -3);
                    case 2: return laneIndex == 0 ? new Vector2Int(0, 2) : new Vector2Int(0, -2);
                    case 3: return laneIndex == 0 ? new Vector2Int(4, 3) : new Vector2Int(4, -3);
                    default: return new Vector2Int(9, 0);
                }
            }

            int localCol = floorIndex - startFloor;
            switch (presetIndex)
            {
                case 2: // River Crossing (5 tầng): Entry (-8,0) -> West Bank (-4,+3/-2) -> Twin Bridges x=-1..0 -> East Bank (+2,+3/-2) -> (+6,+3/-2) -> Boss (+9,0)
                    switch (localCol)
                    {
                        case 0:  return new Vector2Int(-8, 0);
                        case 1:  return laneIndex == 0 ? new Vector2Int(-4, 3) : new Vector2Int(-4, -2);
                        case 2:  return laneIndex == 0 ? new Vector2Int(2, 3) : new Vector2Int(2, -2);
                        case 3:  return laneIndex == 0 ? new Vector2Int(6, 3) : new Vector2Int(6, -2);
                        default: return new Vector2Int(9, 0);
                    }

                case 3: // Sunken Peninsula (5 tầng 1-2-1-2-1 Hourglass): (-8,0) -> (-4,±2) -> (0,0) -> (+4,±2) -> Boss (+9,0)
                    switch (localCol)
                    {
                        case 0:  return new Vector2Int(-8, 0);
                        case 1:  return laneIndex == 0 ? new Vector2Int(-4, 2) : new Vector2Int(-4, -2);
                        case 2:  return new Vector2Int(0, 0);
                        case 3:  return laneIndex == 0 ? new Vector2Int(4, 2) : new Vector2Int(4, -2);
                        default: return new Vector2Int(9, 0);
                    }

                default: // Preset 4 (Citadel Moat 5 tầng): West mainland (-9,0 -> -5,+3/-2 -> -1,+3/-2 -> +3,+3/-2) -> Drawbridge (+6..+7,0) -> Boss Island (+9,0)
                    switch (localCol)
                    {
                        case 0:  return new Vector2Int(-9, 0);
                        case 1:  return laneIndex == 0 ? new Vector2Int(-5, 3) : new Vector2Int(-5, -2);
                        case 2:  return laneIndex == 0 ? new Vector2Int(-1, 3) : new Vector2Int(-1, -2);
                        case 3:  return laneIndex == 0 ? new Vector2Int(3, 3) : new Vector2Int(3, -2);
                        default: return new Vector2Int(9, 0);
                    }
            }
        }

        private void ResetGridBuffers()
        {
            for (int gx = 0; gx < GridWidth; gx++)
            {
                for (int gy = 0; gy < GridHeight; gy++)
                {
                    _terrainGrid[gx, gy] = TerrainCellKind.Grass;
                    _underRoadTerrainGrid[gx, gy] = TerrainCellKind.Grass;
                    _decorGrid[gx, gy] = DecorPropKind.None;
                    _roadStateGrid[gx, gy] = RoadVisualState.Locked;
                    _nodeReservedMask[gx, gy] = false;
                    _decorBlockedMask[gx, gy] = false;
                    _roadTurnCells[gx, gy] = false;
                }
            }
        }

        private static bool TryToGridIndex(int cellX, int cellY, out int gx, out int gy)
        {
            gx = cellX - GridMinX;
            gy = cellY - GridMinY;
            return gx >= 0 && gx < GridWidth && gy >= 0 && gy < GridHeight;
        }

        private void ReserveNodeArea(Vector2Int centerCell)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    int gx, gy;
                    if (TryToGridIndex(centerCell.x + dx, centerCell.y + dy, out gx, out gy))
                    {
                        _nodeReservedMask[gx, gy] = true;
                    }
                }
            }
        }

        private void ReserveDecorExclusionForNode(Vector2Int centerCell, bool isBoss)
        {
            if (isBoss)
            {
                ReserveDecorExclusionForCell(centerCell, 2, 2, 2, 2);
            }
            else
            {
                // Protects sprite head (y+1) and nameplate hanging below node (y-1 / y-2)
                ReserveDecorExclusionForCell(centerCell, 1, 1, 2, 1);
            }
        }

        private void ReserveDecorExclusionForCell(Vector2Int centerCell, int minDx, int maxDx, int downDy, int upDy)
        {
            for (int dx = -minDx; dx <= maxDx; dx++)
            {
                for (int dy = -downDy; dy <= upDy; dy++)
                {
                    int gx, gy;
                    if (TryToGridIndex(centerCell.x + dx, centerCell.y + dy, out gx, out gy))
                    {
                        _decorBlockedMask[gx, gy] = true;
                    }
                }
            }
        }

        private static int ResolveCrossroadsX(int presetIndex, int floor, int startFloor)
        {
            int localCol = floor - startFloor;
            switch (presetIndex)
            {
                case 1:
                    if (localCol == 0) return -6;
                    if (localCol == 1) return -2;
                    if (localCol == 2) return 2;
                    return 6;
                case 2:
                    // col 1->2 crosses river x=-1..0 horizontally along y=+3 & y=-2 via twin bridges; crossX=7 converges col3->Boss cleanly east of river
                    if (localCol == 0) return -6;
                    if (localCol == 1) return -2;
                    if (localCol == 2) return 4;
                    return 7;
                case 3:
                    if (localCol == 0) return -6;
                    if (localCol == 1) return -2;
                    if (localCol == 2) return 2;
                    return 6;
                default: // Preset 4
                    // col 3->4 converges at x=+5 on West Bank, then crosses Citadel Moat cleanly at (+6..+7, 0)
                    if (localCol == 0) return -7;
                    if (localCol == 1) return -3;
                    if (localCol == 2) return 1;
                    return 5;
            }
        }

        private void CarveCleanSectorRoadNetwork(
            RunState run,
            CampaignNode currentNode,
            int presetIndex,
            int sectorIndex,
            int startFloor,
            int endFloor,
            Vector2Int trailheadCell)
        {
            const int entryY = 0;
            const int exitY = 0;

            // 1. Entry road from far-left map border (GridMinX, entryY) -> trailheadCell
            List<Vector2Int> entryPath = new List<Vector2Int>(8);
            entryPath.Add(new Vector2Int(GridMinX, entryY));
            AppendManhattanSegment(trailheadCell, entryPath, true);
            StampRoadPathCells(entryPath, RoadVisualState.Traveled, false);

            // 2. Trailhead -> startFloor node(s)
            List<CampaignNode> startNodes = CollectFloorNodes(startFloor);
            if (startNodes.Count == 1)
            {
                CampaignNode entryNode = startNodes[0];
                if (_nodeGridCells.TryGetValue(entryNode.NodeId, out Vector2Int f0Cell))
                {
                    RoadVisualState st = ResolveEntryRoadState(run, currentNode, sectorIndex, startFloor, entryNode);
                    List<Vector2Int> path = new List<Vector2Int>(12);
                    path.Add(trailheadCell);
                    int turnX = (trailheadCell.x + f0Cell.x) / 2;
                    AppendManhattanSegment(new Vector2Int(turnX, trailheadCell.y), path, true);
                    AppendManhattanSegment(new Vector2Int(turnX, f0Cell.y), path, false);
                    AppendManhattanSegment(f0Cell, path, true);
                    StampRoadPathCells(path, st, true);
                    _roadPathsByEdgeKey[GetEdgeKey(TrailheadNodeKey, entryNode.NodeId)] = path;
                }
            }
            else if (startNodes.Count >= 2)
            {
                RoadVisualState trunkState = RoadVisualState.Locked;
                for (int i = 0; i < startNodes.Count; i++)
                {
                    RoadVisualState st = ResolveEntryRoadState(run, currentNode, sectorIndex, startFloor, startNodes[i]);
                    if ((int)st > (int)trunkState) trunkState = st;
                }

                int forkX = -8;
                Vector2Int forkHub = new Vector2Int(forkX, trailheadCell.y);

                List<Vector2Int> trunk = new List<Vector2Int>(8);
                trunk.Add(trailheadCell);
                AppendManhattanSegment(forkHub, trunk, true);
                StampRoadPathCells(trunk, trunkState, false);

                for (int i = 0; i < startNodes.Count; i++)
                {
                    CampaignNode entryNode = startNodes[i];
                    if (!_nodeGridCells.TryGetValue(entryNode.NodeId, out Vector2Int targetCell)) continue;
                    RoadVisualState st = ResolveEntryRoadState(run, currentNode, sectorIndex, startFloor, entryNode);

                    List<Vector2Int> fullPath = new List<Vector2Int>(16);
                    for (int t = 0; t < trunk.Count; t++) fullPath.Add(trunk[t]);
                    AppendManhattanSegment(new Vector2Int(forkX, targetCell.y), fullPath, false);
                    AppendManhattanSegment(targetCell, fullPath, true);
                    StampRoadPathCells(fullPath, st, true);
                    _roadPathsByEdgeKey[GetEdgeKey(TrailheadNodeKey, entryNode.NodeId)] = fullPath;
                }
            }

            // 3. Floor-to-floor links using clean handcrafted crossroads per preset
            for (int floor = startFloor; floor < endFloor; floor++)
            {
                List<CampaignNode> nodesA = CollectFloorNodes(floor);
                List<CampaignNode> nodesB = CollectFloorNodes(floor + 1);
                if (nodesA.Count == 0 || nodesB.Count == 0) continue;

                int crossX = ResolveCrossroadsX(presetIndex, floor, startFloor);

                for (int i = 0; i < nodesA.Count; i++)
                {
                    CampaignNode fromNode = nodesA[i];
                    if (fromNode.NextNodeIds == null || !_nodeGridCells.TryGetValue(fromNode.NodeId, out Vector2Int fromCell)) continue;

                    for (int k = 0; k < fromNode.NextNodeIds.Count; k++)
                    {
                        string nextId = fromNode.NextNodeIds[k];
                        if (string.IsNullOrEmpty(nextId) || !_nodeGridCells.TryGetValue(nextId, out Vector2Int toCell)) continue;
                        CampaignNode toNode = run.GetNode(nextId);

                        RoadVisualState edgeState = ResolveEdgeVisualState(run, currentNode, fromNode, toNode);
                        List<Vector2Int> edgePath = new List<Vector2Int>(20);
                        edgePath.Add(fromCell);
                        AppendManhattanSegment(new Vector2Int(crossX, fromCell.y), edgePath, true);
                        AppendManhattanSegment(new Vector2Int(crossX, toCell.y), edgePath, false);
                        AppendManhattanSegment(toCell, edgePath, true);

                        StampRoadPathCells(edgePath, edgeState, true);
                        _roadPathsByEdgeKey[GetEdgeKey(fromNode.NodeId, nextId)] = edgePath;
                    }
                }
            }

            // 4. Straight clean exit road from final Boss node to far-right border
            List<CampaignNode> endNodes = CollectFloorNodes(endFloor);
            Vector2Int rightBorderExitCell = new Vector2Int(GridMaxX, exitY);
            for (int i = 0; i < endNodes.Count; i++)
            {
                CampaignNode exitNode = endNodes[i];
                if (!_nodeGridCells.TryGetValue(exitNode.NodeId, out Vector2Int exitNodeCell)) continue;

                RoadVisualState exitState = exitNode.IsCompleted ? RoadVisualState.Available : RoadVisualState.Traveled;
                List<Vector2Int> exitPath = new List<Vector2Int>(8);
                exitPath.Add(exitNodeCell);
                AppendManhattanSegment(rightBorderExitCell, exitPath, true);
                StampRoadPathCells(exitPath, exitState, false);
            }
        }

        private List<CampaignNode> CollectFloorNodes(int floorIndex)
        {
            List<CampaignNode> list = new List<CampaignNode>(2);
            for (int i = 0; i < _sectorNodesBuffer.Count; i++)
            {
                CampaignNode n = _sectorNodesBuffer[i];
                if (n != null && n.FloorIndex == floorIndex)
                {
                    list.Add(n);
                }
            }
            return list;
        }

        private static RoadVisualState ResolveEntryRoadState(
            RunState run,
            CampaignNode currentNode,
            int sectorIndex,
            int startFloor,
            CampaignNode entryNode)
        {
            bool entryTraveled = entryNode.IsCompleted ||
                                 (currentNode != null && currentNode.FloorIndex > startFloor);
            bool entryAvailable = !entryNode.IsCompleted &&
                                  (sectorIndex == 0 || entryNode.NodeId == run.CurrentNodeId ||
                                   (currentNode != null && currentNode.IsCompleted &&
                                    currentNode.NextNodeIds != null &&
                                    currentNode.NextNodeIds.Contains(entryNode.NodeId)));

            return entryAvailable
                ? RoadVisualState.Available
                : (entryTraveled ? RoadVisualState.Traveled : RoadVisualState.Locked);
        }

        private static RoadVisualState ResolveEdgeVisualState(
            RunState run,
            CampaignNode currentNode,
            CampaignNode fromNode,
            CampaignNode toNode)
        {
            bool isTraveled = fromNode.IsCompleted && toNode != null &&
                              (toNode.IsCompleted || toNode.NodeId == run.CurrentNodeId ||
                               (currentNode != null && currentNode.FloorIndex >= toNode.FloorIndex &&
                                fromNode.NodeId == run.CurrentNodeId && toNode.IsCompleted));
            bool isAvailable = fromNode.IsCompleted && fromNode.NodeId == run.CurrentNodeId && toNode != null;

            return isAvailable
                ? RoadVisualState.Available
                : (isTraveled ? RoadVisualState.Traveled : RoadVisualState.Locked);
        }

        private void StampRoadPathCells(List<Vector2Int> path, RoadVisualState roadState, bool markTurnCells)
        {
            for (int i = 0; i < path.Count; i++)
            {
                Vector2Int c = path[i];
                int gx, gy;
                if (TryToGridIndex(c.x, c.y, out gx, out gy))
                {
                    _terrainGrid[gx, gy] = TerrainCellKind.Road;
                    if ((int)roadState > (int)_roadStateGrid[gx, gy])
                    {
                        _roadStateGrid[gx, gy] = roadState;
                    }
                }

                if (markTurnCells && i > 0 && i < path.Count - 1)
                {
                    Vector2Int prev = path[i - 1];
                    Vector2Int next = path[i + 1];
                    if (prev.x != next.x && prev.y != next.y)
                    {
                        int tgx, tgy;
                        if (TryToGridIndex(c.x, c.y, out tgx, out tgy))
                        {
                            _roadTurnCells[tgx, tgy] = true;
                        }
                    }
                }
            }
        }

        private static void AppendManhattanSegment(Vector2Int target, List<Vector2Int> output, bool horizontalFirst)
        {
            if (output.Count == 0)
            {
                output.Add(target);
                return;
            }

            Vector2Int cur = output[output.Count - 1];
            if (horizontalFirst)
            {
                while (cur.x != target.x)
                {
                    cur.x += (target.x > cur.x) ? 1 : -1;
                    output.Add(cur);
                }
                while (cur.y != target.y)
                {
                    cur.y += (target.y > cur.y) ? 1 : -1;
                    output.Add(cur);
                }
            }
            else
            {
                while (cur.y != target.y)
                {
                    cur.y += (target.y > cur.y) ? 1 : -1;
                    output.Add(cur);
                }
                while (cur.x != target.x)
                {
                    cur.x += (target.x > cur.x) ? 1 : -1;
                    output.Add(cur);
                }
            }
        }

        private static void BuildWindingCellPath(
            Vector2Int fromCell,
            Vector2Int toCell,
            int sectorSeed,
            int edgeSalt,
            List<Vector2Int> output)
        {
            output.Clear();
            output.Add(fromCell);
            int turnX = (fromCell.x + toCell.x) / 2;
            AppendManhattanSegment(new Vector2Int(turnX, fromCell.y), output, true);
            AppendManhattanSegment(new Vector2Int(turnX, toCell.y), output, false);
            AppendManhattanSegment(toCell, output, true);
        }

        private static string GetEdgeKey(string fromNodeId, string toNodeId)
        {
            return fromNodeId + "->" + toNodeId;
        }

        private static void SelectSectorTemplateAndBiome(
            int presetIndex,
            out MapStructureTemplate template,
            out BiomeType sectorBiome)
        {
            switch (presetIndex)
            {
                case 1:
                    template = MapStructureTemplate.FrontierForestValley;
                    sectorBiome = BiomeType.RuinedCity;
                    break;
                case 2:
                    template = MapStructureTemplate.TwinRiversCrossing;
                    sectorBiome = BiomeType.RuinedCity;
                    break;
                case 3:
                    template = MapStructureTemplate.SunkenAncientRuins;
                    sectorBiome = BiomeType.IndustrialZone;
                    break;
                default:
                    template = MapStructureTemplate.CitadelCausewayIsles;
                    sectorBiome = BiomeType.LabComplex;
                    break;
            }
        }

        private void ApplyBiomeStructureTemplate(
            MapStructureTemplate template,
            int presetIndex,
            int sectorSeed,
            int endFloor,
            int sectorIndex,
            int startFloor)
        {
            // Step 1: Assign handcrafted terrain & water silhouettes per preset 1..4
            for (int gx = 0; gx < GridWidth; gx++)
            {
                int cellX = GridMinX + gx;
                for (int gy = 0; gy < GridHeight; gy++)
                {
                    int cellY = GridMinY + gy;
                    bool isRoad = _terrainGrid[gx, gy] == TerrainCellKind.Road;

                    int h = CellHash(cellX, cellY, sectorSeed);
                    bool defaultFlower = (h % 100) < 28;

                    TerrainCellKind baseTerrain = defaultFlower ? TerrainCellKind.FlowerStone : TerrainCellKind.Grass;
                    bool forceWater = false;
                    bool allowBridgeCrossing = false;

                    switch (presetIndex)
                    {
                        case 1: // Map 1 — Frontier Valley: symmetric curved NW & SE lakes
                        {
                            bool nwLake = cellX <= -9 && cellY >= 3 && !(cellX == -9 && cellY == 3);
                            bool seLake = cellX >= 8 && cellY <= -3 && !(cellX == 8 && cellY == -3);
                            if (nwLake || seLake)
                            {
                                forceWater = true;
                            }
                            break;
                        }

                        case 2: // Map 2 — River Crossing: crisp N-S river at x=-1..0 with 2 pure horizontal wooden bridges at y=+3 & y=-2
                        {
                            bool inRiver = (cellY >= 5 && (cellX == -2 || cellX == -1)) ||
                                           (cellY >= -3 && cellY <= 4 && (cellX == -1 || cellX == 0)) ||
                                           (cellY <= -4 && (cellX == 0 || cellX == 1));
                            if (inRiver)
                            {
                                forceWater = true;
                                allowBridgeCrossing = true;
                            }
                            else if (Mathf.Abs(cellX) <= 2)
                            {
                                baseTerrain = (h % 100) < 52 ? TerrainCellKind.FlowerStone : TerrainCellKind.Grass;
                            }
                            break;
                        }

                        case 3: // Map 3 — Sunken Peninsula: coastal waters top & bottom framing central dry peninsula
                        {
                            bool northBay = cellY >= 5 ||
                                            (cellY == 4 && ((cellX >= -10 && cellX <= -7) ||
                                                            (cellX >= -2 && cellX <= 1) ||
                                                            (cellX >= 5 && cellX <= 8)));
                            bool southBay = cellY <= -5 ||
                                            (cellY == -4 && ((cellX >= -10 && cellX <= -7) ||
                                                             (cellX >= -2 && cellX <= 1) ||
                                                             (cellX >= 5 && cellX <= 8)));
                            if (northBay || southBay)
                            {
                                forceWater = true;
                            }
                            else
                            {
                                baseTerrain = (h % 100) < 42 ? TerrainCellKind.FlowerStone : TerrainCellKind.Grass;
                            }
                            break;
                        }

                        default: // Map 4 — Citadel Moat: clean 1-tile eastern moat (x=+7, 1-tile grass buffer east of x=+5 road) with 1 grand drawbridge at (7,0)
                        {
                            bool bossMoat = (cellX == 7);
                            bool moatWings = cellX >= 7 && (cellY >= 5 || cellY <= -5);
                            bool westCoves = cellX <= -11 && (cellY >= 4 || cellY <= -4);
                            if (bossMoat)
                            {
                                forceWater = true;
                                allowBridgeCrossing = true;
                            }
                            else if (moatWings || westCoves)
                            {
                                forceWater = true;
                            }
                            else if (cellX >= 8)
                            {
                                baseTerrain = (h % 100) < 48 ? TerrainCellKind.FlowerStone : TerrainCellKind.Grass;
                            }
                            break;
                        }
                    }

                    if (_nodeReservedMask[gx, gy])
                    {
                        forceWater = false;
                    }

                    if (isRoad)
                    {
                        bool hasVerticalRoad = IsTerrainAt(gx, gy + 1, TerrainCellKind.Road) ||
                                               IsTerrainAt(gx, gy - 1, TerrainCellKind.Road);
                        bool hasHorizRoad = IsTerrainAt(gx - 1, gy, TerrainCellKind.Road) ||
                                            IsTerrainAt(gx + 1, gy, TerrainCellKind.Road);
                        bool isCleanHorizontalCrossing = allowBridgeCrossing && forceWater && hasHorizRoad && !hasVerticalRoad;
                        _underRoadTerrainGrid[gx, gy] = isCleanHorizontalCrossing ? TerrainCellKind.Water : TerrainCellKind.Grass;
                    }
                    else
                    {
                        _terrainGrid[gx, gy] = forceWater ? TerrainCellKind.Water : baseTerrain;
                    }
                }
            }

            // Step 2: Keep at least 1-tile Grass buffer around non-bridge Roads so water never slices along parallel paths
            for (int gx = 0; gx < GridWidth; gx++)
            {
                for (int gy = 0; gy < GridHeight; gy++)
                {
                    if (_terrainGrid[gx, gy] != TerrainCellKind.Water) continue;

                    if (TouchesNonBridgeRoadOrthogonally(gx, gy))
                    {
                        int h = CellHash(GridMinX + gx, GridMinY + gy, sectorSeed + 19);
                        _terrainGrid[gx, gy] = (h % 100) < 30 ? TerrainCellKind.FlowerStone : TerrainCellKind.Grass;
                    }
                }
            }

            // Step 3: Safety invariant — a bridge tile must border actual Water on north or south (never float over dry grass)
            for (int gx = 0; gx < GridWidth; gx++)
            {
                for (int gy = 0; gy < GridHeight; gy++)
                {
                    if (_terrainGrid[gx, gy] != TerrainCellKind.Road) continue;
                    if (_underRoadTerrainGrid[gx, gy] != TerrainCellKind.Water) continue;

                    bool waterNorth = IsAnyWater(gx, gy + 1);
                    bool waterSouth = IsAnyWater(gx, gy - 1);
                    if (!waterNorth && !waterSouth)
                    {
                        _underRoadTerrainGrid[gx, gy] = TerrainCellKind.Grass;
                    }
                }
            }
        }

        private bool TouchesNonBridgeRoadOrthogonally(int gx, int gy)
        {
            for (int dir = 0; dir < 4; dir++)
            {
                int nx = gx + (dir == 0 ? 1 : (dir == 1 ? -1 : 0));
                int ny = gy + (dir == 2 ? 1 : (dir == 3 ? -1 : 0));
                if (nx < 0 || nx >= GridWidth || ny < 0 || ny >= GridHeight) continue;
                if (_terrainGrid[nx, ny] == TerrainCellKind.Road &&
                    _underRoadTerrainGrid[nx, ny] != TerrainCellKind.Water)
                {
                    return true;
                }
            }
            return false;
        }

        private void ApplyWaterShoreTransitions()
        {
            for (int gx = 0; gx < GridWidth; gx++)
            {
                for (int gy = 0; gy < GridHeight; gy++)
                {
                    if (_terrainGrid[gx, gy] != TerrainCellKind.Water) continue;

                    bool touchesLand = false;
                    for (int dir = 0; dir < 4; dir++)
                    {
                        int nx = gx + (dir == 0 ? 1 : (dir == 1 ? -1 : 0));
                        int ny = gy + (dir == 2 ? 1 : (dir == 3 ? -1 : 0));
                        if (nx < 0 || nx >= GridWidth || ny < 0 || ny >= GridHeight) continue;

                        TerrainCellKind neighbor = _terrainGrid[nx, ny];
                        if (neighbor == TerrainCellKind.Grass ||
                            neighbor == TerrainCellKind.FlowerStone ||
                            neighbor == TerrainCellKind.Road)
                        {
                            touchesLand = true;
                            break;
                        }
                    }

                    if (touchesLand)
                    {
                        _terrainGrid[gx, gy] = TerrainCellKind.WaterShore;
                    }
                }
            }
        }

        private static readonly int[] RuinPillarOffsetsX = { 1, -1, 2, -2, 1, -1, 1, -1 };
        private static readonly int[] RuinPillarOffsetsY = { 0, 0, 0, 0, 1, 1, -1, -1 };

        private void PlaceDecorProps(
            MapStructureTemplate template,
            int presetIndex,
            BiomeType sectorBiome,
            int sectorSeed,
            Vector2Int trailheadCell)
        {
            // Pass 1: Handcrafted scenic landmarks tailored cleanly per Preset 1..4
            switch (presetIndex)
            {
                case 1: // Map 1 — Frontier Valley
                    TryPlaceExactDecor(-10, 2, DecorPropKind.Campfire);
                    TryPlaceExactDecor(-12, -2, DecorPropKind.SupplyCart);
                    TryPlaceExactDecor(-10, -3, DecorPropKind.BarrelCrate);
                    TryPlaceExactDecor(-7, -3, DecorPropKind.StoneWell);
                    TryPlaceExactDecor(-8, 2, DecorPropKind.WarBanner);
                    TryPlaceExactDecor(-6, 3, DecorPropKind.Watchtower);
                    TryPlaceExactDecor(2, 4, DecorPropKind.WarBanner);
                    TryPlaceExactDecor(6, -4, DecorPropKind.WarBanner);
                    TryPlaceExactDecor(6, 4, DecorPropKind.Campfire);
                    TryPlaceExactDecor(10, 3, DecorPropKind.RuinWall);
                    TryPlaceExactDecor(9, 3, DecorPropKind.Pillar);
                    TryPlaceExactDecor(11, 3, DecorPropKind.Pillar);
                    TryPlaceExactDecor(8, 3, DecorPropKind.Brazier);
                    TryPlaceExactDecor(8, -3, DecorPropKind.Brazier);
                    TryPlaceExactDecor(11, 2, DecorPropKind.BrokenCrown);
                    TryPlaceExactDecor(0, 4, DecorPropKind.BushSign);
                    break;

                case 2: // Map 2 — River Crossing (Watchtower, StoneWell, Braziers & WarBanners)
                    TryPlaceExactDecor(-11, 2, DecorPropKind.Campfire);
                    TryPlaceExactDecor(-11, -2, DecorPropKind.SupplyCart);
                    TryPlaceExactDecor(-9, -3, DecorPropKind.BarrelCrate);
                    TryPlaceExactDecor(-7, -3, DecorPropKind.StoneWell);
                    TryPlaceExactDecor(-6, 3, DecorPropKind.Watchtower);
                    TryPlaceExactDecor(-2, 4, DecorPropKind.WarBanner);
                    TryPlaceExactDecor(1, 4, DecorPropKind.Brazier);
                    TryPlaceExactDecor(-2, -3, DecorPropKind.Brazier);
                    TryPlaceExactDecor(1, -3, DecorPropKind.WarBanner);
                    TryPlaceExactDecor(-8, 2, DecorPropKind.BushSign);
                    TryPlaceExactDecor(7, -3, DecorPropKind.BushSign);
                    TryPlaceExactDecor(8, 3, DecorPropKind.Brazier);
                    TryPlaceExactDecor(10, 3, DecorPropKind.RuinWall);
                    TryPlaceExactDecor(11, 3, DecorPropKind.Pillar);
                    TryPlaceExactDecor(11, 2, DecorPropKind.BrokenCrown);
                    break;

                case 3: // Map 3 — Sunken Peninsula (Ruin clusters, Watchtower, StoneWell & Braziers)
                    TryPlaceExactDecor(-11, 2, DecorPropKind.SupplyCart);
                    TryPlaceExactDecor(-10, 3, DecorPropKind.BarrelCrate);
                    TryPlaceExactDecor(-11, -2, DecorPropKind.Campfire);
                    TryPlaceExactDecor(-7, -2, DecorPropKind.StoneWell);
                    TryPlaceExactDecor(-7, 2, DecorPropKind.Watchtower);
                    TryPlaceExactDecor(-2, 3, DecorPropKind.RuinWall);
                    TryPlaceExactDecor(-1, 3, DecorPropKind.Pillar);
                    TryPlaceExactDecor(1, -3, DecorPropKind.RuinWall);
                    TryPlaceExactDecor(2, -3, DecorPropKind.Pillar);
                    TryPlaceExactDecor(6, 2, DecorPropKind.RuinWall);
                    TryPlaceExactDecor(7, 2, DecorPropKind.Pillar);
                    TryPlaceExactDecor(8, 3, DecorPropKind.Brazier);
                    TryPlaceExactDecor(8, -3, DecorPropKind.Brazier);
                    TryPlaceExactDecor(11, 2, DecorPropKind.BrokenCrown);
                    TryPlaceExactDecor(6, -3, DecorPropKind.WarBanner);
                    break;

                default: // Map 4 — Citadel Moat (RuneStones, Watchtowers, StoneWell & Flaming Braziers)
                    TryPlaceExactDecor(4, 2, DecorPropKind.RuneStone);
                    TryPlaceExactDecor(4, -2, DecorPropKind.RuneStone);
                    TryPlaceExactDecor(8, 3, DecorPropKind.Brazier);
                    TryPlaceExactDecor(8, -3, DecorPropKind.Brazier);
                    TryPlaceExactDecor(10, 3, DecorPropKind.RuinWall);
                    TryPlaceExactDecor(11, 3, DecorPropKind.Pillar);
                    TryPlaceExactDecor(10, -3, DecorPropKind.RuinWall);
                    TryPlaceExactDecor(11, -3, DecorPropKind.Pillar);
                    TryPlaceExactDecor(-8, 3, DecorPropKind.Watchtower);
                    TryPlaceExactDecor(11, 2, DecorPropKind.BrokenCrown);
                    TryPlaceExactDecor(-11, 2, DecorPropKind.Campfire);
                    TryPlaceExactDecor(-11, -2, DecorPropKind.BarrelCrate);
                    TryPlaceExactDecor(-8, -3, DecorPropKind.StoneWell);
                    TryPlaceExactDecor(-2, 4, DecorPropKind.WarBanner);
                    TryPlaceExactDecor(3, 4, DecorPropKind.WarBanner);
                    break;
            }

            // Pass 2: Waterside Ecology (Reeds & Rocks beside water, respecting _decorBlockedMask)
            for (int gx = 0; gx < GridWidth; gx++)
            {
                int cellX = GridMinX + gx;
                for (int gy = 0; gy < GridHeight; gy++)
                {
                    int cellY = GridMinY + gy;
                    if (!CanPlaceDecorAtGrid(gx, gy)) continue;

                    bool nearWater = IsAnyWater(gx - 1, gy) || IsAnyWater(gx + 1, gy) ||
                                     IsAnyWater(gx, gy - 1) || IsAnyWater(gx, gy + 1);
                    if (!nearWater) continue;
                    if (HasAnyDecorWithin(gx, gy, 1)) continue;

                    int h = CellHash(cellX, cellY, sectorSeed + 31);
                    int roll = h % 100;
                    if (roll < 36 && !HasNearbyDecor(gx, gy, DecorPropKind.Reeds, 1))
                    {
                        _decorGrid[gx, gy] = DecorPropKind.Reeds;
                    }
                    else if (roll < 52 && !HasNearbyDecor(gx, gy, DecorPropKind.Rock, 2))
                    {
                        _decorGrid[gx, gy] = DecorPropKind.Rock;
                    }
                }
            }

            // Pass 3: Border & Inner Forest Framing (strictly inside safe zones)
            for (int gx = 0; gx < GridWidth; gx++)
            {
                int cellX = GridMinX + gx;
                for (int gy = 0; gy < GridHeight; gy++)
                {
                    int cellY = GridMinY + gy;
                    if (!CanPlaceDecorAtGrid(gx, gy)) continue;
                    if (HasAnyDecorWithin(gx, gy, 1)) continue;

                    bool isBorderForest = (cellY >= 5 || cellY <= -5 || cellX <= -12 || cellX >= 11);
                    int h = CellHash(cellX, cellY, sectorSeed + 97) % 100;

                    if (isBorderForest)
                    {
                        int treeChance = presetIndex == 1 ? 44 : 36;
                        if (h < treeChance)
                        {
                            // Blend PineTree & Apple Tree for richer forest silhouettes across all 4 maps
                            bool usePine = ((CellHash(cellX, cellY, sectorSeed + 211) % 100) < (presetIndex >= 3 ? 62 : 48));
                            _decorGrid[gx, gy] = usePine ? DecorPropKind.PineTree : DecorPropKind.Tree;
                        }
                        else if (h < treeChance + 14)
                        {
                            _decorGrid[gx, gy] = DecorPropKind.Stump;
                        }
                    }
                    else
                    {
                        if (HasNearbyDecor(gx, gy, DecorPropKind.Tree, 2) || HasNearbyDecor(gx, gy, DecorPropKind.PineTree, 2)) continue;

                        int innerRoll = CellHash(cellX, cellY, sectorSeed + 149) % 100;
                        int innerTreeChance = presetIndex == 1 ? 15 : 10;
                        if (innerRoll < innerTreeChance)
                        {
                            bool usePine = ((CellHash(cellX, cellY, sectorSeed + 223) % 100) < (presetIndex >= 3 ? 65 : 45));
                            _decorGrid[gx, gy] = usePine ? DecorPropKind.PineTree : DecorPropKind.Tree;
                        }
                        else if (innerRoll < innerTreeChance + 7)
                        {
                            _decorGrid[gx, gy] = DecorPropKind.Rock;
                        }
                    }
                }
            }
        }

        private bool TryPlaceExactDecor(int cellX, int cellY, DecorPropKind prop)
        {
            int gx, gy;
            if (!TryToGridIndex(cellX, cellY, out gx, out gy)) return false;
            if (!CanPlaceDecorAtGrid(gx, gy)) return false;
            if (prop != DecorPropKind.Pillar && prop != DecorPropKind.RuinWall && HasAnyDecorWithin(gx, gy, 1))
            {
                return false;
            }
            _decorGrid[gx, gy] = prop;
            return true;
        }

        private bool TryPlaceRuinClusterNearCell(
            Vector2Int anchorCell,
            int minDist,
            int maxDist,
            int seedSalt,
            bool includeBrokenCrown,
            out bool placedCrown)
        {
            placedCrown = false;
            int bestGx = -1;
            int bestGy = -1;
            int bestScore = int.MinValue;

            for (int dy = -maxDist; dy <= maxDist; dy++)
            {
                for (int dx = -maxDist; dx <= maxDist; dx++)
                {
                    int dist = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
                    if (dist < minDist || dist > maxDist) continue;

                    int gx, gy;
                    if (!TryToGridIndex(anchorCell.x + dx, anchorCell.y + dy, out gx, out gy)) continue;
                    if (!CanPlaceDecorAtGrid(gx, gy)) continue;
                    if (HasAnyDecorWithin(gx, gy, 1)) continue;
                    if (HasNearbyDecor(gx, gy, DecorPropKind.RuinWall, 4)) continue;
                    if (HasNearbyDecor(gx, gy, DecorPropKind.Pillar, 4)) continue;

                    int dummyPx, dummyPy;
                    if (!TryFindRuinPillarSlot(gx, gy, seedSalt, out dummyPx, out dummyPy)) continue;

                    int score = (CellHash(anchorCell.x + dx, anchorCell.y + dy, seedSalt) & 0xFF);
                    if (dy >= 0) score += 180;
                    if (dx != 0) score += 90;

                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestGx = gx;
                        bestGy = gy;
                    }
                }
            }

            if (bestGx < 0) return false;
            return TryPlaceRuinClusterAt(bestGx, bestGy, seedSalt, includeBrokenCrown, out placedCrown);
        }

        private bool TryPlaceRuinClusterAt(
            int wallGx,
            int wallGy,
            int seedSalt,
            bool tryAddBrokenCrown,
            out bool placedCrown)
        {
            placedCrown = false;
            if (!CanPlaceDecorAtGrid(wallGx, wallGy)) return false;
            if (HasAnyDecorWithin(wallGx, wallGy, 1)) return false;
            if (HasNearbyDecor(wallGx, wallGy, DecorPropKind.RuinWall, 4)) return false;
            if (HasNearbyDecor(wallGx, wallGy, DecorPropKind.Pillar, 4)) return false;

            int pillarGx, pillarGy;
            if (!TryFindRuinPillarSlot(wallGx, wallGy, seedSalt, out pillarGx, out pillarGy))
            {
                return false;
            }

            _decorGrid[wallGx, wallGy] = DecorPropKind.RuinWall;
            _decorGrid[pillarGx, pillarGy] = DecorPropKind.Pillar;

            int pillar2Gx = -1;
            int pillar2Gy = -1;
            int dx1 = pillarGx - wallGx;
            int dy1 = pillarGy - wallGy;
            if ((Math.Abs(seedSalt) % 100) < 45)
            {
                int symGx = wallGx - dx1;
                int symGy = wallGy - dy1;
                if (CanPlaceDecorAtGrid(symGx, symGy) &&
                    !HasOtherDecorWithin(symGx, symGy, 1, wallGx, wallGy, pillarGx, pillarGy))
                {
                    _decorGrid[symGx, symGy] = DecorPropKind.Pillar;
                    pillar2Gx = symGx;
                    pillar2Gy = symGy;
                }
            }

            if (tryAddBrokenCrown)
            {
                for (int dy = -1; dy <= 1 && !placedCrown; dy++)
                {
                    for (int dx = -2; dx <= 2 && !placedCrown; dx++)
                    {
                        if (dx == 0 && Math.Abs(dy) == 1) continue; // avoid vertically stacking on RuinWall
                        int cgx = wallGx + dx;
                        int cgy = wallGy + dy;
                        if (cgx == pillarGx && Math.Abs(cgy - pillarGy) == 1) continue;
                        if (pillar2Gx >= 0 && cgx == pillar2Gx && Math.Abs(cgy - pillar2Gy) == 1) continue;
                        if (!CanPlaceDecorAtGrid(cgx, cgy)) continue;
                        if (HasNearbyDecor(cgx, cgy, DecorPropKind.BrokenCrown, 5)) continue;
                        if (HasOtherDecorWithin3(cgx, cgy, 1, wallGx, wallGy, pillarGx, pillarGy, pillar2Gx, pillar2Gy)) continue;

                        _decorGrid[cgx, cgy] = DecorPropKind.BrokenCrown;
                        placedCrown = true;
                    }
                }
            }

            return true;
        }

        private bool TryFindRuinPillarSlot(int wallGx, int wallGy, int seedSalt, out int pillarGx, out int pillarGy)
        {
            int startIdx = ((seedSalt & 1) == 0) ? 0 : 1;
            for (int step = 0; step < RuinPillarOffsetsX.Length; step++)
            {
                int idx = step;
                if (step < 2) idx = (step + startIdx) % 2;
                else if (step < 4) idx = 2 + ((step - 2 + startIdx) % 2);

                int px = wallGx + RuinPillarOffsetsX[idx];
                int py = wallGy + RuinPillarOffsetsY[idx];
                if (!CanPlaceDecorAtGrid(px, py)) continue;
                if (HasOtherDecorWithin(px, py, 1, wallGx, wallGy, -1, -1)) continue;

                pillarGx = px;
                pillarGy = py;
                return true;
            }

            pillarGx = -1;
            pillarGy = -1;
            return false;
        }

        private bool TryPlacePropNearCell(
            Vector2Int anchorCell,
            DecorPropKind prop,
            int minDist,
            int maxDist,
            int seedSalt,
            bool preferRoadAdjacent,
            int samePropMinSpacing)
        {
            int bestGx = -1;
            int bestGy = -1;
            int bestScore = int.MinValue;

            for (int dy = -maxDist; dy <= maxDist; dy++)
            {
                for (int dx = -maxDist; dx <= maxDist; dx++)
                {
                    int dist = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
                    if (dist < minDist || dist > maxDist) continue;

                    int gx, gy;
                    if (!TryToGridIndex(anchorCell.x + dx, anchorCell.y + dy, out gx, out gy)) continue;
                    if (!CanPlaceDecorAtGrid(gx, gy)) continue;
                    if (HasAnyDecorWithin(gx, gy, 1)) continue;
                    if (samePropMinSpacing > 0 && HasNearbyDecor(gx, gy, prop, samePropMinSpacing)) continue;

                    int score = (CellHash(anchorCell.x + dx, anchorCell.y + dy, seedSalt) & 0xFF);
                    // Prefer side/upper positions so props never tuck right behind the nameplate below the node
                    if (dy >= 0) score += 180;
                    if (dx != 0) score += 90;

                    bool adjRoad = IsTerrainAt(gx - 1, gy, TerrainCellKind.Road) ||
                                   IsTerrainAt(gx + 1, gy, TerrainCellKind.Road) ||
                                   IsTerrainAt(gx, gy - 1, TerrainCellKind.Road);
                    if (preferRoadAdjacent && adjRoad)
                    {
                        score += 320;
                    }

                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestGx = gx;
                        bestGy = gy;
                    }
                }
            }

            if (bestGx >= 0)
            {
                _decorGrid[bestGx, bestGy] = prop;
                return true;
            }
            return false;
        }

        private bool HasOtherDecorWithin(int gx, int gy, int radius, int allowX1, int allowY1, int allowX2, int allowY2)
        {
            return HasOtherDecorWithin3(gx, gy, radius, allowX1, allowY1, allowX2, allowY2, -1, -1);
        }

        private bool HasOtherDecorWithin3(
            int gx,
            int gy,
            int radius,
            int allowX1,
            int allowY1,
            int allowX2,
            int allowY2,
            int allowX3,
            int allowY3)
        {
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dy = -radius; dy <= radius; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int nx = gx + dx;
                    int ny = gy + dy;
                    if (nx < 0 || nx >= GridWidth || ny < 0 || ny >= GridHeight) continue;
                    if ((nx == allowX1 && ny == allowY1) ||
                        (nx == allowX2 && ny == allowY2) ||
                        (nx == allowX3 && ny == allowY3))
                    {
                        continue;
                    }
                    if (_decorGrid[nx, ny] != DecorPropKind.None) return true;
                }
            }
            return false;
        }

        private bool HasAnyDecorWithin(int gx, int gy, int radius)
        {
            if (radius <= 0) return _decorGrid[gx, gy] != DecorPropKind.None;
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dy = -radius; dy <= radius; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int nx = gx + dx;
                    int ny = gy + dy;
                    if (nx < 0 || nx >= GridWidth || ny < 0 || ny >= GridHeight) continue;
                    if (_decorGrid[nx, ny] != DecorPropKind.None) return true;
                }
            }
            return false;
        }

        private bool CanPlaceDecorAtGrid(int gx, int gy)
        {
            if (gx < 0 || gx >= GridWidth || gy < 0 || gy >= GridHeight) return false;
            if (_nodeReservedMask[gx, gy] || _decorBlockedMask[gx, gy]) return false;
            if (_decorGrid[gx, gy] != DecorPropKind.None) return false;

            int cellX = GridMinX + gx;
            int cellY = GridMinY + gy;
            // Protect Top Status Header (y >= 6) and Bottom-Left Mini Roster Strip (y <= -5, x <= 5)
            if (cellY >= 6) return false;
            if (cellY <= -5 && cellX <= 5) return false;

            TerrainCellKind kind = _terrainGrid[gx, gy];
            if (kind != TerrainCellKind.Grass && kind != TerrainCellKind.FlowerStone)
            {
                return false;
            }

            // Never allow any prop directly below a Road cell so tall sprites (Tree/Pillar) never overlap the path
            if (IsTerrainAt(gx, gy + 1, TerrainCellKind.Road))
            {
                return false;
            }

            return true;
        }

        private bool HasNearbyDecor(int gx, int gy, DecorPropKind prop, int radius)
        {
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dy = -radius; dy <= radius; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int nx = gx + dx;
                    int ny = gy + dy;
                    if (nx < 0 || nx >= GridWidth || ny < 0 || ny >= GridHeight) continue;
                    if (_decorGrid[nx, ny] == prop) return true;
                }
            }
            return false;
        }

        private bool IsTerrainAt(int gx, int gy, TerrainCellKind expected)
        {
            if (gx < 0 || gx >= GridWidth || gy < 0 || gy >= GridHeight) return false;
            return _terrainGrid[gx, gy] == expected;
        }

        private bool IsAnyWater(int gx, int gy)
        {
            if (gx < 0 || gx >= GridWidth || gy < 0 || gy >= GridHeight) return false;
            TerrainCellKind k = _terrainGrid[gx, gy];
            return k == TerrainCellKind.Water || k == TerrainCellKind.WaterShore;
        }

        private void ClearTilemaps()
        {
            _ambient?.Clear();
            if (_groundTilemap != null) _groundTilemap.ClearAllTiles();
            if (_roadTilemap != null) _roadTilemap.ClearAllTiles();
            if (_fringeTilemap != null) _fringeTilemap.ClearAllTiles();
            if (_decorTilemap != null) _decorTilemap.ClearAllTiles();
        }

        // Each row of SectorDetails holds a tree, a landmark, a small prop and a node base.
        private static void LoadSectorDetails(int row)
        {
            if (NodeBases[row] != null) return;
            var sheet = Resources.Load<Texture2D>(TileResourcesRoot + "SectorDetails");
            if (sheet == null || sheet.width != 1448 || sheet.height != 1086) return;
            int top = row == 0 ? 0 : row == 1 ? 360 : 710;
            int bottom = row == 0 ? 350 : row == 1 ? 702 : 1086;
            for (int col = 0; col < 3; col++)
            {
                var rect = new Rect(col * 362, sheet.height - bottom, 362, bottom - top);
                float width = col == 0 ? 1.55f : col == 1 ? 1.28f : 1.04f;
                var tile = ScriptableObject.CreateInstance<Tile>();
                tile.colliderType = Tile.ColliderType.None;
                tile.sprite = Sprite.Create(sheet, rect, new Vector2(0.5f, 0.32f),
                    rect.width / (width * TileCellWorldSize), 0, SpriteMeshType.FullRect);
                SectorProps[row, col] = tile;
            }
            int baseTop = row == 0 ? 104 : row == 1 ? 463 : 828;
            NodeBases[row] = Sprite.Create(sheet, new Rect(1086, sheet.height - baseTop - 194, 362, 194),
                new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        private void PaintSectorDetails(int preset)
        {
            int row = DetailRow(preset);
            LoadSectorDetails(row);
            if (NodeBases[row] == null) return;
            if (_ambient == null)
            {
                var shader = Resources.Load<Shader>(TileResourcesRoot + "CampaignAmbient");
                var flame = Resources.Load<Texture2D>(TileResourcesRoot + "CampaignFlame");
                if (shader != null && shader.isSupported && flame != null)
                    _ambient = new CampaignAmbient(_tilemapGridRoot.transform, TileCellWorldSize,
                        shader, NodeBases[row].texture, flame);
            }

            // Keep landmarks on whole cells, offset smaller details to break up the grid.
            void Place(int x, int y, Tile tile, float scale = 1f, float dx = 0f, float dy = 0f)
            {
                var pos = new Vector3Int(x, y, 0);
                if (tile == null || _decorTilemap.HasTile(pos) || _roadTilemap.HasTile(pos) ||
                    IsTerrainAt(x - GridMinX, y - GridMinY, TerrainCellKind.Road)) return;

                if (_ambient != null)
                {
                    float px = (x - GridMinX + 0.5f + dx) * 32f;
                    float py = (GridMaxY - y + 0.5f - dy) * 32f;
                    if (tile == SectorProps[row, 0])
                    {
                        _ambient.AddTree(tile.sprite, px, py, scale);
                        return;
                    }
                    if (tile == _tilePropBrazier)
                        _ambient.Fire(px, py - 8f * scale, 0.45f * scale);
                }
                _decorTilemap.SetTile(pos, tile);
                _decorTilemap.SetTileFlags(pos, TileFlags.None);
                _decorTilemap.SetTransformMatrix(pos, Matrix4x4.TRS(
                    new Vector3(dx, dy, 0f) * TileCellWorldSize, Quaternion.identity,
                    new Vector3(scale, scale, 1f)));
            }

            Tile tree = SectorProps[row, 0];
            Tile landmark = SectorProps[row, 1];
            Tile detail = SectorProps[row, 2];
            Place(-8, 2, tree);
            Place(-9, 2, _tilePropRock, 0.85f, 0.24f, -0.22f);
            Place(-7, 1, _tilePropBushSign, 0.9f, -0.2f, 0.15f);
            Place(-10, -1, _tilePropStump, 0.86f, -0.22f, -0.12f);
            Place(preset == 2 ? -8 : -9, -2, detail);
            switch (preset)
            {
                case 1:
                    // Orchard, ruined gateway and a small grove below the keep.
                    Place(-10, 3, tree, 0.78f, 0.26f);
                    Place(-8, -3, _tilePropStoneWell);
                    Place(-10, -3, tree, 1.12f, 0.12f, -0.2f);
                    Place(-9, -4, _tilePropRock);
                    Place(-4, 0, landmark);
                    Place(-5, 0, tree, 0.76f, 0f, 0.34f);
                    Place(-3, -1, _tilePropRock, 0.83f, -0.32f, 0.35f);
                    Place(0, 0, _tilePropBrokenCrown, 0.86f, 0.15f);
                    Place(4, 0, tree);
                    Place(5, 0, tree, 0.66f, 0.04f, -0.29f);
                    Place(3, -1, _tilePropStump, 1f, 0.28f, 0.35f);
                    Place(8, -3, tree);
                    Place(7, -3, _tilePropRock, 1f, 0.27f, -0.24f);
                    Place(7, 3, _tilePropWarBanner);
                    Place(1, 4, tree, 0.85f);
                    Place(0, 4, _tilePropRock, 0.78f, 0.28f, -0.22f);
                    Place(-1, -4, _tilePropRuinWall, 0.92f, 0.28f);
                    Place(1, -4, tree, 0.75f, 0.17f);
                    break;
                case 2:
                    // Twin riverbanks, leaving both bridge approaches clear.
                    Place(-9, 3, tree, 0.65f, 0.18f, -0.23f);
                    Place(-7, -3, _tilePropRock, 0.95f, -0.32f, 0.27f);
                    Place(-4, 0, landmark);
                    Place(-5, 0, detail, 0.77f, 0.24f, -0.19f);
                    Place(-3, 0, _tilePropRuinWall, 0.78f, -0.1f, 0.15f);
                    Place(-2, 1, _tilePropReeds);
                    Place(-2, -1, _tilePropReeds, 0.81f, 0.1f);
                    Place(1, 1, _tilePropReeds, 0.92f);
                    Place(1, -1, _tilePropRock, 0.95f, 0.05f, 0.24f);
                    Place(2, 0, detail);
                    Place(3, 0, landmark, 0.82f, -0.12f, 0.23f);
                    Place(6, 0, tree);
                    Place(5, 0, _tilePropRock, 0.9f, 0.25f, -0.27f);
                    Place(-3, -4, tree, 0.84f, 0.4f, 0.08f);
                    Place(4, -4, detail, 0.92f, -0.24f, 0.26f);
                    break;
                case 3:
                    // Collapsed colonnade around the central encounter.
                    Place(-8, -3, _tilePropRock, 1f, -0.28f, 0.35f);
                    Place(-8, -2, tree, 0.73f, -0.12f);
                    Place(-5, 0, detail);
                    Place(-4, 0, _tilePropRuinWall, 0.85f, 0.06f, 0.13f);
                    Place(-3, 0, _tilePropRock, 0.9f, -0.23f, -0.12f);
                    Place(0, 2, landmark);
                    Place(-1, 2, landmark, 0.67f, 0.08f, 0.28f);
                    Place(1, 2, detail, 0.75f, -0.25f, -0.08f);
                    Place(4, 0, tree);
                    Place(3, 0, detail, 0.65f, 0.22f, -0.22f);
                    Place(0, -3, detail);
                    Place(-1, -3, _tilePropRuinWall, 0.85f, 0.1f, 0.15f);
                    Place(1, -3, _tilePropRock, 0.9f, -0.25f);
                    Place(7, 2, tree, 0.88f, -0.04f, 0.28f);
                    Place(7, -2, landmark, 0.86f);
                    break;
                case 4:
                    // Outpost and smithy with paired braziers at the moat.
                    Place(-10, 2, _tilePropWarBanner);
                    Place(-8, -2, _tilePropBarrelCrate, 0.85f, -0.18f);
                    Place(-7, -3, _tilePropRock);
                    Place(-4, 0, landmark);
                    Place(-5, 0, _tilePropRuinWall, 0.93f, 0.03f, -0.18f);
                    Place(-6, 1, _tilePropBrazier, 0.88f, 0.15f, -0.44f);
                    Place(-2, 0, tree, 0.92f, 0.3f, 0.32f);
                    Place(1, 0, _tilePropBarrelCrate, 0.94f, 0.2f, -0.34f);
                    Place(2, 0, detail);
                    Place(3, 0, _tilePropSupplyCart, 0.86f, 0f, 0.42f);
                    Place(4, 0, _tilePropBrazier, 0.9f, -0.17f, -0.28f);
                    Place(-3, -4, tree, 0.86f, 0.08f, -0.1f);
                    Place(6, 1, _tilePropBrazier);
                    Place(6, -1, _tilePropBrazier);
                    Place(6, 3, landmark, 0.79f);
                    Place(6, -3, _tilePropWarBanner);
                    break;
            }
        }

        // The atlas has a 26x14 landscape above a strip of 16 connected paving tiles.
        // Sprite rects and grid coordinates both start at the lower left.
        private bool TryPaintSectorAtlas(int presetIndex)
        {
            const int size = 64;
            const int roadStart = GridWidth * GridHeight;
            if (_groundTilemap == null || _roadTilemap == null) return false;
            int index = presetIndex - 1;
            if (index < 0 || index >= SectorTiles.Length) return false;
            Tile[] sectorTiles = SectorTiles[index];
            if (sectorTiles == null)
            {
                Texture2D atlas = Resources.Load<Texture2D>(TileResourcesRoot + SectorAtlasNames[index]);
                if (atlas == null || atlas.width != GridWidth * size || atlas.height != (GridHeight + 1) * size)
                    return false;

                atlas.filterMode = FilterMode.Point;
                var tiles = new Tile[roadStart + 16];
                for (int i = 0; i < tiles.Length; i++)
                {
                    int row = i < roadStart ? 1 + i / GridWidth : 0;
                    var rect = new Rect(i % GridWidth * size, row * size, size, size);
                    Tile tile = ScriptableObject.CreateInstance<Tile>();
                    tile.sprite = Sprite.Create(atlas, rect, new Vector2(0.5f, 0.5f),
                        size / TileCellWorldSize, 0, SpriteMeshType.FullRect);
                    tile.flags = TileFlags.None;
                    tile.colliderType = Tile.ColliderType.None;
                    tiles[i] = tile;
                }
                SectorTiles[index] = sectorTiles = tiles;
            }

            ClearTilemaps();
            for (int y = 0; y < GridHeight; y++)
            {
                for (int x = 0; x < GridWidth; x++)
                {
                    var pos = new Vector3Int(GridMinX + x, GridMinY + y, 0);
                    _groundTilemap.SetTile(pos, sectorTiles[y * GridWidth + x]);
                    _groundTilemap.SetColor(pos, Color.white);
                    if (_terrainGrid[x, y] != TerrainCellKind.Road) continue;
                    // The exit continues under the gatehouse. Keep its travel cells intact.
                    if (pos.x > 9 && pos.y == 0) continue;

                    Color tint = ResolveRoadTint(_roadStateGrid[x, y]);
                    if (presetIndex == 2 || presetIndex == 3)
                        tint = new Color(tint.g, tint.r, tint.r, 1f);
                    // Bridge decks are part of the landscape on the river and moat maps.
                    if (_underRoadTerrainGrid[x, y] == TerrainCellKind.Water)
                    {
                        _groundTilemap.SetColor(pos, tint);
                        continue;
                    }
                    int mask = 0;
                    if (IsTerrainAt(x - 1, y, TerrainCellKind.Road)) mask |= 1;
                    if (pos.x != 9 && IsTerrainAt(x + 1, y, TerrainCellKind.Road)) mask |= 2;
                    if (IsTerrainAt(x, y + 1, TerrainCellKind.Road)) mask |= 4;
                    if (IsTerrainAt(x, y - 1, TerrainCellKind.Road)) mask |= 8;
                    _roadTilemap.SetTile(pos, sectorTiles[roadStart + mask]);
                    _roadTilemap.SetColor(pos, tint);
                }
            }
            if (_decorTilemap != null)
            {
                _decorTilemap.SetTile(new Vector3Int(-11, 1, 0), _tilePropWarBanner);
                _decorTilemap.SetTile(new Vector3Int(-10, 1, 0), _tilePropCampfire);
                _decorTilemap.SetTile(new Vector3Int(-11, -1, 0), _tilePropBarrelCrate);
                PaintSectorDetails(presetIndex);
                _ambient?.Build(presetIndex);
            }
            return true;
        }

        private void PaintTilemaps(BiomeType sectorBiome)
        {
            ClearTilemaps();
            if (_groundTilemap == null || _roadTilemap == null || _decorTilemap == null) return;

            Color biomeGroundTint = ResolveBiomeGroundTint(sectorBiome);

            for (int gx = 0; gx < GridWidth; gx++)
            {
                int cellX = GridMinX + gx;
                for (int gy = 0; gy < GridHeight; gy++)
                {
                    int cellY = GridMinY + gy;
                    Vector3Int pos = new Vector3Int(cellX, cellY, 0);
                    int variant = ((gx * 13 + gy * 29) & 3);

                    TerrainCellKind cellKind = _terrainGrid[gx, gy];
                    if (cellKind == TerrainCellKind.Road)
                    {
                        bool isBridgeOverWater = _underRoadTerrainGrid[gx, gy] == TerrainCellKind.Water;
                        if (isBridgeOverWater)
                        {
                            _groundTilemap.SetTile(pos, _tileWater);
                            _groundTilemap.SetTileFlags(pos, TileFlags.None);
                            _groundTilemap.SetColor(pos, Color.white);

                            bool horizontal = !IsTerrainAt(gx, gy + 1, TerrainCellKind.Road) &&
                                              !IsTerrainAt(gx, gy - 1, TerrainCellKind.Road);
                            bool westLand = IsGrassOrLandRoadAt(gx - 1, gy);
                            bool eastLand = IsGrassOrLandRoadAt(gx + 1, gy);
                            bool northLand = IsGrassOrLandRoadAt(gx, gy + 1);
                            bool southLand = IsGrassOrLandRoadAt(gx, gy - 1);

                            Tile bridgeTile = GetOrCreateWoodenBridgeTile(horizontal, westLand, eastLand, northLand, southLand);
                            _roadTilemap.SetTile(pos, bridgeTile);
                            _roadTilemap.SetTileFlags(pos, TileFlags.None);
                            _roadTilemap.SetColor(pos, ResolveRoadTint(_roadStateGrid[gx, gy]));
                        }
                        else
                        {
                            _groundTilemap.SetTile(pos, _tileGrass);
                            _groundTilemap.SetTileFlags(pos, TileFlags.None);
                            _groundTilemap.SetColor(pos, biomeGroundTint);

                            Tile roadVariant = (_tileRoadPlaza != null && IsRoadJunctionOrCorner(gx, gy))
                                ? _tileRoadPlaza
                                : (_tileCobbleRoadVariants[(gx * 7 + gy * 11) & 3] ?? _tileCobbleRoad);
                            _roadTilemap.SetTile(pos, roadVariant);
                            _roadTilemap.SetTileFlags(pos, TileFlags.None);
                            _roadTilemap.SetColor(pos, ResolveRoadTint(_roadStateGrid[gx, gy]));

                            if (_fringeTilemap != null)
                            {
                                int grassMask = ComputeGrassNeighborMask(gx, gy);
                                Tile fringeTile = GetOrCreateRoadFringeTile(grassMask, variant);
                                if (fringeTile != null)
                                {
                                    _fringeTilemap.SetTile(pos, fringeTile);
                                    _fringeTilemap.SetTileFlags(pos, TileFlags.None);
                                    _fringeTilemap.SetColor(pos, biomeGroundTint);
                                }
                            }
                        }
                    }
                    else if (cellKind == TerrainCellKind.Water || cellKind == TerrainCellKind.WaterShore)
                    {
                        _groundTilemap.SetTile(pos, _tileWater);
                        _groundTilemap.SetTileFlags(pos, TileFlags.None);
                        _groundTilemap.SetColor(pos, Color.white);

                        if (_fringeTilemap != null)
                        {
                            int grassMask;
                            int roadMask;
                            ComputeGrassAndRoadMasksForShoreline(gx, gy, out grassMask, out roadMask);
                            Tile shoreTile = GetOrCreateSmartShorelineTile(grassMask, roadMask, variant);
                            if (shoreTile != null)
                            {
                                _fringeTilemap.SetTile(pos, shoreTile);
                                _fringeTilemap.SetTileFlags(pos, TileFlags.None);
                                _fringeTilemap.SetColor(pos, biomeGroundTint);
                            }
                        }
                    }
                    else
                    {
                        Tile groundTile = cellKind == TerrainCellKind.FlowerStone ? _tileFlowerStone : _tileGrass;
                        _groundTilemap.SetTile(pos, groundTile);
                        _groundTilemap.SetTileFlags(pos, TileFlags.None);
                        _groundTilemap.SetColor(pos, biomeGroundTint);
                    }

                    DecorPropKind prop = _decorGrid[gx, gy];
                    if (prop != DecorPropKind.None)
                    {
                        Tile propTile;
                        switch (prop)
                        {
                            case DecorPropKind.Tree:        propTile = _tilePropTree; break;
                            case DecorPropKind.PineTree:    propTile = _tilePropPineTree; break;
                            case DecorPropKind.Watchtower:  propTile = _tilePropWatchtower; break;
                            case DecorPropKind.StoneWell:   propTile = _tilePropStoneWell; break;
                            case DecorPropKind.Brazier:     propTile = _tilePropBrazier; break;
                            case DecorPropKind.BarrelCrate: propTile = _tilePropBarrelCrate; break;
                            case DecorPropKind.Rock:        propTile = _tilePropRock; break;
                            case DecorPropKind.BushSign:    propTile = _tilePropBushSign; break;
                            case DecorPropKind.Stump:       propTile = _tilePropStump; break;
                            case DecorPropKind.Campfire:    propTile = _tilePropCampfire; break;
                            case DecorPropKind.WarBanner:   propTile = _tilePropWarBanner; break;
                            case DecorPropKind.SupplyCart:  propTile = _tilePropSupplyCart; break;
                            case DecorPropKind.BrokenCrown: propTile = _tilePropBrokenCrown; break;
                            case DecorPropKind.RuneStone:   propTile = _tilePropRuneStone; break;
                            case DecorPropKind.RuinWall:    propTile = _tilePropRuinWall; break;
                            case DecorPropKind.Reeds:       propTile = _tilePropReeds; break;
                            default:                        propTile = _tilePropPillar; break;
                        }

                        _decorTilemap.SetTile(pos, propTile);
                        _decorTilemap.SetTileFlags(pos, TileFlags.None);
                        _decorTilemap.SetColor(pos, biomeGroundTint);
                    }
                }
            }

            Paint25DTerraceOverlays(biomeGroundTint);
        }

        private void Paint25DTerraceOverlays(Color biomeGroundTint)
        {
            if (_fringeTilemap == null) return;

            bool[] topClear = new bool[GridWidth];
            bool[] botClear = new bool[GridWidth];

            for (int gx = 0; gx < GridWidth; gx++)
            {
                topClear[gx] = IsGrassForFringe(gx, GridHeight - 1) && IsGrassForFringe(gx, GridHeight - 2);
                botClear[gx] = IsGrassForFringe(gx, 0) && IsGrassForFringe(gx, 1);
            }

            for (int gx = 0; gx < GridWidth; gx++)
            {
                int cellX = GridMinX + gx;

                if (topClear[gx])
                {
                    bool leftBlocked = gx > 0 && !topClear[gx - 1];
                    bool rightBlocked = gx < GridWidth - 1 && !topClear[gx + 1];
                    for (int rowFromTop = 0; rowFromTop < 3; rowFromTop++)
                    {
                        int gy = GridHeight - 1 - rowFromTop;
                        if (!IsGrassForFringe(gx, gy)) continue;

                        Tile tTile = GetOrCreate25DTerraceTile(gx, rowFromTop, true, leftBlocked, rightBlocked);
                        if (tTile != null)
                        {
                            Vector3Int pos = new Vector3Int(cellX, GridMinY + gy, 0);
                            _fringeTilemap.SetTile(pos, tTile);
                            _fringeTilemap.SetTileFlags(pos, TileFlags.None);
                            _fringeTilemap.SetColor(pos, biomeGroundTint);
                        }
                    }
                }

                if (botClear[gx])
                {
                    bool leftBlocked = gx > 0 && !botClear[gx - 1];
                    bool rightBlocked = gx < GridWidth - 1 && !botClear[gx + 1];
                    for (int rowFromBot = 0; rowFromBot < 3; rowFromBot++)
                    {
                        int gy = rowFromBot;
                        if (!IsGrassForFringe(gx, gy)) continue;

                        Tile tTile = GetOrCreate25DTerraceTile(gx, rowFromBot, false, leftBlocked, rightBlocked);
                        if (tTile != null)
                        {
                            Vector3Int pos = new Vector3Int(cellX, GridMinY + gy, 0);
                            _fringeTilemap.SetTile(pos, tTile);
                            _fringeTilemap.SetTileFlags(pos, TileFlags.None);
                            _fringeTilemap.SetColor(pos, biomeGroundTint);
                        }
                    }
                }
            }
        }

        private static float TerraceHash01(int ix, int iy)
        {
            unchecked
            {
                uint n = (uint)(ix * 374761393 + iy * 668265263) ^ 0x5BF03635u;
                n = (n ^ (n >> 13)) * 1274126177u;
                n = n ^ (n >> 16);
                return (n & 0x00FFFFFFu) / 16777215f;
            }
        }

        private static Tile GetOrCreate25DTerraceTile(int gx, int rowIndex, bool isTop, bool leftBlocked, bool rightBlocked)
        {
            int cacheKey = ((gx & 0x3F) << 6) |
                           ((rowIndex & 0x3) << 4) |
                           (isTop ? 8 : 0) |
                           (leftBlocked ? 4 : 0) |
                           (rightBlocked ? 2 : 0);
            Tile cached;
            if (_terraceTileCache.TryGetValue(cacheKey, out cached))
            {
                return cached;
            }

            const int LP = 32;
            const int TilePx = 64;
            int totalW = GridWidth * LP;

            Color32 colLipHi = new Color32(178, 194, 70, 255);
            Color32 colLipMid = new Color32(126, 148, 48, 255);
            Color32 colLipDark = new Color32(84, 106, 36, 255);
            Color32 colRockHi = new Color32(182, 134, 84, 255);
            Color32 colRockMid = new Color32(146, 98, 60, 255);
            Color32 colRockLow = new Color32(114, 74, 44, 255);
            Color32 colCrevice = new Color32(66, 42, 26, 255);
            Color32 colDarkShadow = new Color32(30, 48, 22, 125);
            Color32 colSoftShadow = new Color32(30, 48, 22, 62);

            Color32 colBotRimHi = new Color32(186, 200, 78, 255);
            Color32 colBotRimEarth = new Color32(94, 68, 40, 255);
            Color32 colBotShade = new Color32(38, 62, 28, 72);
            Color32 colBotShadeSoft = new Color32(38, 62, 28, 34);
            Color32 colBotRimSoft = new Color32(162, 174, 56, 115);
            Color32 colFlowerY = new Color32(248, 224, 96, 255);
            Color32 colFlowerW = new Color32(245, 248, 250, 255);
            Color32 colClear = new Color32(0, 0, 0, 0);

            bool anyOpaque = false;

            for (int ly = 0; ly < LP; ly++)
            {
                int pyFromTop = LP - 1 - ly;
                int wyFromTop = rowIndex * LP + pyFromTop;
                int wyFromBot = rowIndex * LP + ly;

                for (int lx = 0; lx < LP; lx++)
                {
                    int wx = gx * LP + lx;
                    float u = wx / (float)totalW;

                    // Taper gracefully into adjacent water/road columns
                    float edgeFactor = 1f;
                    if (leftBlocked && lx < 22) edgeFactor = Mathf.Min(edgeFactor, 0.45f + 0.55f * (lx / 22f));
                    if (rightBlocked && lx > LP - 23) edgeFactor = Mathf.Min(edgeFactor, 0.45f + 0.55f * ((LP - 1 - lx) / 22f));

                    Color32 col = colClear;

                    if (isTop)
                    {
                        float cornerBoost = 0f;
                        if (u < 0.14f) cornerBoost = 28f * Mathf.Pow((0.14f - u) / 0.14f, 1.3f);
                        else if (u > 0.84f) cornerBoost = 34f * Mathf.Pow((u - 0.84f) / 0.16f, 1.3f);

                        float shelf = (18f + cornerBoost + 6.5f * Mathf.Sin(wx * 0.032f + 0.5f) + 3.0f * Mathf.Cos(wx * 0.085f)) * edgeFactor;
                        int lipY = Mathf.RoundToInt(shelf);
                        int cliffH = 15 + Mathf.RoundToInt(2.5f * Mathf.Sin(wx * 0.06f));
                        int baseY = lipY + cliffH;
                        int tuft = Mathf.RoundToInt(1.6f * Mathf.Sin(wx * 0.45f) + 0.8f * Mathf.Cos(wx * 0.9f));
                        int effLip = lipY + tuft;

                        if (wyFromTop >= effLip - 2 && wyFromTop < baseY + 9)
                        {
                            if (wyFromTop < effLip)
                            {
                                col = ((wx + wyFromTop) % 3 == 0) ? colLipHi : colLipMid;
                            }
                            else if (wyFromTop == effLip)
                            {
                                col = colLipDark;
                            }
                            else if (wyFromTop < baseY)
                            {
                                int relY = wyFromTop - effLip;
                                int course = (relY < cliffH / 2) ? 0 : 1;
                                int bw = (course == 0) ? 9 : 11;
                                int bx = (wx + course * 5) / bw;
                                int lxIn = (wx + course * 5) % bw;
                                bool rowEdge = (relY == cliffH / 2) || (wyFromTop == baseY - 1);
                                bool colEdge = (lxIn == 0);

                                if (rowEdge || colEdge)
                                {
                                    col = colCrevice;
                                }
                                else
                                {
                                    float h = TerraceHash01(bx + course * 31, course + 7);
                                    if ((relY == 1 || relY == 2 || relY == cliffH / 2 + 1) && lxIn < bw - 2)
                                    {
                                        col = (h > 0.25f) ? colRockHi : colRockMid;
                                    }
                                    else if (relY >= cliffH - 3 || lxIn >= bw - 2)
                                    {
                                        col = colRockLow;
                                    }
                                    else
                                    {
                                        col = (h > 0.30f) ? colRockMid : colRockHi;
                                    }
                                }
                            }
                            else if (wyFromTop == baseY)
                            {
                                col = colCrevice;
                            }
                            else if (wyFromTop < baseY + 4)
                            {
                                col = colDarkShadow;
                            }
                            else
                            {
                                col = colSoftShadow;
                            }
                        }
                    }
                    else
                    {
                        float cornerRise = 0f;
                        if (u < 0.28f) cornerRise = 30f * Mathf.Pow((0.28f - u) / 0.28f, 1.45f);
                        else if (u > 0.68f) cornerRise = 28f * Mathf.Pow((u - 0.68f) / 0.32f, 1.35f);

                        float ridgeH = (18f + cornerRise + 5.5f * Mathf.Sin(wx * 0.036f + 1.2f) + 2.2f * Mathf.Cos(wx * 0.09f)) * edgeFactor;
                        int effRim = Mathf.RoundToInt(ridgeH) - Mathf.RoundToInt(1.2f * Mathf.Sin(wx * 0.42f));

                        // wyFromBot = 0 at bottom edge, increasing upward
                        if (wyFromBot <= effRim + 14)
                        {
                            if (wyFromBot > effRim + 6)
                            {
                                col = colBotShadeSoft;
                            }
                            else if (wyFromBot > effRim + 1)
                            {
                                col = colBotShade;
                            }
                            else if (wyFromBot == effRim + 1)
                            {
                                col = colBotRimEarth;
                            }
                            else if (wyFromBot == effRim)
                            {
                                col = (wx % 4 == 0) ? colBotRimEarth : colBotRimHi;
                            }
                            else if (wyFromBot == effRim - 1)
                            {
                                col = colBotRimHi;
                            }
                            else if (wyFromBot == effRim - 2)
                            {
                                col = ((wx + wyFromBot) % 3 == 0) ? colLipMid : colBotRimSoft;
                            }
                            else if (TerraceHash01(wx, wyFromBot + 101) > 0.992f)
                            {
                                col = ((wx & 1) == 0) ? colFlowerY : colFlowerW;
                            }
                        }
                    }

                    if (col.a > 0) anyOpaque = true;
                    int row0 = (ly * 2) * TilePx + (lx * 2);
                    int row1 = row0 + TilePx;
                    _fringePixelBuffer[row0] = col;
                    _fringePixelBuffer[row0 + 1] = col;
                    _fringePixelBuffer[row1] = col;
                    _fringePixelBuffer[row1 + 1] = col;
                }
            }

            if (!anyOpaque)
            {
                _terraceTileCache[cacheKey] = null;
                return null;
            }

            Texture2D tex = new Texture2D(TilePx, TilePx, TextureFormat.RGBA32, false);
            tex.name = $"Terrace25DTex_{cacheKey}";
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(_fringePixelBuffer);
            tex.Apply(false, true);

            Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, TilePx, TilePx), new Vector2(0.5f, 0.5f), TilePixelsPerUnit);
            sprite.name = $"Terrace25DSprite_{cacheKey}";
            Tile tile = ScriptableObject.CreateInstance<Tile>();
            tile.name = $"Terrace25DTile_{cacheKey}";
            tile.sprite = sprite;
            tile.color = Color.white;
            tile.flags = TileFlags.None;
            tile.colliderType = Tile.ColliderType.None;
            _terraceTileCache[cacheKey] = tile;
            return tile;
        }

        private bool IsGrassForFringe(int gx, int gy)
        {
            if (gx < 0 || gx >= GridWidth || gy < 0 || gy >= GridHeight) return false;
            TerrainCellKind k = _terrainGrid[gx, gy];
            return k == TerrainCellKind.Grass || k == TerrainCellKind.FlowerStone;
        }

        private bool IsRoadJunctionOrCorner(int gx, int gy)
        {
            bool n = IsTerrainAt(gx, gy + 1, TerrainCellKind.Road);
            bool s = IsTerrainAt(gx, gy - 1, TerrainCellKind.Road);
            bool w = IsTerrainAt(gx - 1, gy, TerrainCellKind.Road);
            bool e = IsTerrainAt(gx + 1, gy, TerrainCellKind.Road);
            int count = (n ? 1 : 0) + (s ? 1 : 0) + (w ? 1 : 0) + (e ? 1 : 0);
            if (count >= 3) return true;
            return (n || s) && (w || e);
        }

        private bool IsGrassOrLandRoadAt(int gx, int gy)
        {
            if (gx < 0 || gx >= GridWidth || gy < 0 || gy >= GridHeight) return false;
            TerrainCellKind k = _terrainGrid[gx, gy];
            if (k == TerrainCellKind.Grass || k == TerrainCellKind.FlowerStone) return true;
            return k == TerrainCellKind.Road && _underRoadTerrainGrid[gx, gy] != TerrainCellKind.Water;
        }

        private int GetShorelineNeighborKind(int gx, int gy)
        {
            if (gx < 0 || gx >= GridWidth || gy < 0 || gy >= GridHeight) return 0;
            TerrainCellKind k = _terrainGrid[gx, gy];
            if (k == TerrainCellKind.Grass || k == TerrainCellKind.FlowerStone) return 1;
            if (k == TerrainCellKind.Road && _underRoadTerrainGrid[gx, gy] != TerrainCellKind.Water) return 2;
            return 0;
        }

        private int ComputeGrassNeighborMask(int gx, int gy)
        {
            int mask = 0;
            if (IsGrassForFringe(gx, gy + 1)) mask |= 1 << 0;     // North (top)
            if (IsGrassForFringe(gx, gy - 1)) mask |= 1 << 1;     // South (bottom)
            if (IsGrassForFringe(gx - 1, gy)) mask |= 1 << 2;     // West (left)
            if (IsGrassForFringe(gx + 1, gy)) mask |= 1 << 3;     // East (right)
            if (IsGrassForFringe(gx - 1, gy + 1)) mask |= 1 << 4; // NW
            if (IsGrassForFringe(gx + 1, gy + 1)) mask |= 1 << 5; // NE
            if (IsGrassForFringe(gx - 1, gy - 1)) mask |= 1 << 6; // SW
            if (IsGrassForFringe(gx + 1, gy - 1)) mask |= 1 << 7; // SE
            return mask;
        }

        private void ComputeGrassAndRoadMasksForShoreline(int gx, int gy, out int grassMask, out int roadMask)
        {
            grassMask = 0;
            roadMask = 0;

            int k;
            k = GetShorelineNeighborKind(gx, gy + 1);     if (k == 1) grassMask |= 1 << 0; else if (k == 2) roadMask |= 1 << 0;
            k = GetShorelineNeighborKind(gx, gy - 1);     if (k == 1) grassMask |= 1 << 1; else if (k == 2) roadMask |= 1 << 1;
            k = GetShorelineNeighborKind(gx - 1, gy);     if (k == 1) grassMask |= 1 << 2; else if (k == 2) roadMask |= 1 << 2;
            k = GetShorelineNeighborKind(gx + 1, gy);     if (k == 1) grassMask |= 1 << 3; else if (k == 2) roadMask |= 1 << 3;
            k = GetShorelineNeighborKind(gx - 1, gy + 1); if (k == 1) grassMask |= 1 << 4; else if (k == 2) roadMask |= 1 << 4;
            k = GetShorelineNeighborKind(gx + 1, gy + 1); if (k == 1) grassMask |= 1 << 5; else if (k == 2) roadMask |= 1 << 5;
            k = GetShorelineNeighborKind(gx - 1, gy - 1); if (k == 1) grassMask |= 1 << 6; else if (k == 2) roadMask |= 1 << 6;
            k = GetShorelineNeighborKind(gx + 1, gy - 1); if (k == 1) grassMask |= 1 << 7; else if (k == 2) roadMask |= 1 << 7;
        }

        private static readonly Color32[] _fringePixelBuffer = new Color32[64 * 64];

        private static Tile GetOrCreateRoadFringeTile(int mask, int variant)
        {
            if (mask == 0) return null;
            int cacheKey = (mask << 2) | (variant & 3);
            Tile cached;
            if (_roadFringeTileCache.TryGetValue(cacheKey, out cached) && cached != null)
            {
                return cached;
            }

            const int LP = 32;
            const int TilePx = 64;
            bool nGrass = (mask & (1 << 0)) != 0;
            bool sGrass = (mask & (1 << 1)) != 0;
            bool wGrass = (mask & (1 << 2)) != 0;
            bool eGrass = (mask & (1 << 3)) != 0;
            bool nwGrass = (mask & (1 << 4)) != 0;
            bool neGrass = (mask & (1 << 5)) != 0;
            bool swGrass = (mask & (1 << 6)) != 0;
            bool seGrass = (mask & (1 << 7)) != 0;

            Color32 colGrassBase = _sampledGrassBaseColor;
            Color32 colGrassLight = new Color32(166, 184, 72, 255);
            Color32 colGrassMid = new Color32(124, 146, 48, 255);
            Color32 colDirtEdge = new Color32(138, 124, 96, 255);
            Color32 colClear = new Color32(0, 0, 0, 0);

            float ph = (variant & 3) * 1.57f;

            for (int ly = 0; ly < LP; ly++)
            {
                // Texture2D y=0 is bottom (South); pyFromTop=0 is top (North)
                int pyFromTop = LP - 1 - ly;
                for (int lx = 0; lx < LP; lx++)
                {
                    float waveN = nGrass ? (4.2f + 1.6f * Mathf.Sin(lx * 0.55f + ph) + 0.9f * Mathf.Cos(lx * 1.15f - ph)) : -10f;
                    float waveS = sGrass ? (4.0f + 1.5f * Mathf.Sin(lx * 0.52f - ph) + 0.9f * Mathf.Cos(lx * 1.10f + ph)) : -10f;
                    float waveW = wGrass ? (4.2f + 1.6f * Mathf.Sin(pyFromTop * 0.55f + ph) + 0.9f * Mathf.Cos(pyFromTop * 1.15f + ph)) : -10f;
                    float waveE = eGrass ? (4.2f + 1.6f * Mathf.Sin(pyFromTop * 0.55f - ph) + 0.9f * Mathf.Cos(pyFromTop * 1.15f - ph)) : -10f;

                    float dN = waveN - pyFromTop;
                    float dS = waveS - ly;
                    float dW = waveW - lx;
                    float dE = waveE - (LP - 1 - lx);

                    float cornerBoost = -10f;
                    if (nGrass && wGrass) cornerBoost = Mathf.Max(cornerBoost, 10.5f - Mathf.Sqrt(lx * lx + pyFromTop * pyFromTop));
                    if (nGrass && eGrass) cornerBoost = Mathf.Max(cornerBoost, 10.5f - Mathf.Sqrt((LP - 1 - lx) * (LP - 1 - lx) + pyFromTop * pyFromTop));
                    if (sGrass && wGrass) cornerBoost = Mathf.Max(cornerBoost, 10.5f - Mathf.Sqrt(lx * lx + ly * ly));
                    if (sGrass && eGrass) cornerBoost = Mathf.Max(cornerBoost, 10.5f - Mathf.Sqrt((LP - 1 - lx) * (LP - 1 - lx) + ly * ly));

                    float diagTuft = -10f;
                    if (nwGrass && !nGrass && !wGrass) diagTuft = Mathf.Max(diagTuft, 5.5f - Mathf.Sqrt(lx * lx + pyFromTop * pyFromTop));
                    if (neGrass && !nGrass && !eGrass) diagTuft = Mathf.Max(diagTuft, 5.5f - Mathf.Sqrt((LP - 1 - lx) * (LP - 1 - lx) + pyFromTop * pyFromTop));
                    if (swGrass && !sGrass && !wGrass) diagTuft = Mathf.Max(diagTuft, 5.5f - Mathf.Sqrt(lx * lx + ly * ly));
                    if (seGrass && !sGrass && !eGrass) diagTuft = Mathf.Max(diagTuft, 5.5f - Mathf.Sqrt((LP - 1 - lx) * (LP - 1 - lx) + ly * ly));

                    float pen = Mathf.Max(Mathf.Max(dN, dS), Mathf.Max(Mathf.Max(dW, dE), Mathf.Max(cornerBoost, diagTuft)));
                    Color32 col = colClear;
                    if (pen >= -0.8f)
                    {
                        if (pen < 0.25f)
                        {
                            col = colDirtEdge;
                        }
                        else if (pen < 1.35f)
                        {
                            bool isTip = ((lx + pyFromTop + variant) % 3) == 0;
                            col = isTip ? colGrassLight : colGrassMid;
                        }
                        else if (pen < 2.4f)
                        {
                            col = ((lx * 3 + pyFromTop) % 4 == 0) ? colGrassMid : colGrassBase;
                        }
                        else
                        {
                            col = colGrassBase;
                        }
                    }

                    int row0 = (ly * 2) * TilePx + (lx * 2);
                    int row1 = row0 + TilePx;
                    _fringePixelBuffer[row0] = col;
                    _fringePixelBuffer[row0 + 1] = col;
                    _fringePixelBuffer[row1] = col;
                    _fringePixelBuffer[row1 + 1] = col;
                }
            }

            Texture2D tex = new Texture2D(TilePx, TilePx, TextureFormat.RGBA32, false);
            tex.name = $"RoadFringeTex_{mask}_{variant}";
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(_fringePixelBuffer);
            tex.Apply(false, true);

            Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, TilePx, TilePx), new Vector2(0.5f, 0.5f), TilePixelsPerUnit);
            sprite.name = $"RoadFringeSprite_{mask}_{variant}";
            Tile tile = ScriptableObject.CreateInstance<Tile>();
            tile.name = $"RoadFringeTile_{mask}_{variant}";
            tile.sprite = sprite;
            tile.color = Color.white;
            tile.flags = TileFlags.None;
            tile.colliderType = Tile.ColliderType.None;
            _roadFringeTileCache[cacheKey] = tile;
            return tile;
        }

        private static Tile GetOrCreateWoodenBridgeTile(
            bool horizontal,
            bool westLand,
            bool eastLand,
            bool northLand,
            bool southLand)
        {
            int key = (horizontal ? 1 : 0) |
                      (westLand ? 2 : 0) |
                      (eastLand ? 4 : 0) |
                      (northLand ? 8 : 0) |
                      (southLand ? 16 : 0);
            Tile cached;
            if (_bridgeTileCache.TryGetValue(key, out cached) && cached != null)
            {
                return cached;
            }

            const int LP = 32;
            const int TilePx = 64;
            // Demo 3 True 2.5D Parabolic Arched Stone-and-Timber Bridge palette
            Color32 colWoodHi = new Color32(196, 138, 78, 255);
            Color32 colWoodBase = new Color32(162, 108, 56, 255);
            Color32 colWoodDark = new Color32(118, 74, 38, 255);
            Color32 colWoodOut = new Color32(54, 36, 24, 255);
            Color32 colStoneHi = new Color32(212, 198, 168, 255);
            Color32 colStoneMid = new Color32(168, 154, 128, 255);
            Color32 colStoneDark = new Color32(112, 100, 82, 255);
            Color32 colArchUnderside = new Color32(62, 54, 44, 255);
            Color32 colArchShadow = new Color32(18, 58, 72, 210);
            Color32 colCliffTop = new Color32(158, 118, 76, 255);
            Color32 colCliffDark = new Color32(86, 58, 38, 255);
            Color32 colGrassMid = new Color32(124, 146, 48, 255);
            Color32 colClear = new Color32(0, 0, 0, 0);

            for (int ly = 0; ly < LP; ly++)
            {
                int pyFromTop = LP - 1 - ly;
                for (int lx = 0; lx < LP; lx++)
                {
                    Color32 col = colClear;
                    if (horizontal)
                    {
                        if ((westLand && lx < 5) || (eastLand && lx >= LP - 5))
                        {
                            if (pyFromTop < 4 || pyFromTop >= LP - 4)
                            {
                                int distE = (westLand && lx < 5) ? lx : (LP - 1 - lx);
                                col = (distE == 4) ? colCliffDark : (pyFromTop >= LP - 4 ? colCliffTop : colGrassMid);
                            }
                        }

                        // Compute normalized arch coordinate norm in [-1..+1] across 1-tile or 2-tile bridge span
                        float norm;
                        if (westLand && !eastLand) norm = -1f + (lx / (float)(LP - 1));       // Left half: -1 -> 0 (peak at right edge)
                        else if (!westLand && eastLand) norm = lx / (float)(LP - 1);          // Right half: 0 -> +1 (peak at left edge)
                        else if (westLand && eastLand) norm = -1f + 2f * (lx / (float)(LP - 1)); // Single tile: -1 -> +1
                        else norm = 0f;                                                       // Middle span of 3+ tile bridge

                        int archLift = Mathf.RoundToInt(4.5f * (1f - norm * norm));
                        int topY = 5 - archLift;
                        int botDeckY = topY + 20;
                        int archUnderY = Mathf.Min(LP - 2, botDeckY + 3 + Mathf.RoundToInt(2f * norm * norm));

                        if (pyFromTop == topY || pyFromTop == botDeckY)
                        {
                            col = colWoodOut;
                        }
                        else if (pyFromTop == topY + 1 || pyFromTop == topY + 2 || pyFromTop == botDeckY - 2 || pyFromTop == botDeckY - 1)
                        {
                            bool isJoint = (lx % 6) == 0;
                            bool isTopEdge = (pyFromTop == topY + 1 || pyFromTop == botDeckY - 2);
                            col = isJoint ? colStoneDark : (isTopEdge ? colStoneHi : colStoneMid);
                        }
                        else if (pyFromTop == topY + 3 || pyFromTop == botDeckY - 3)
                        {
                            col = colStoneDark;
                        }
                        else if (pyFromTop > topY + 3 && pyFromTop < botDeckY - 3)
                        {
                            int mod = lx % 4;
                            col = (mod == 0) ? colWoodOut : (mod == 1 ? colWoodHi : (mod == 2 ? colWoodBase : colWoodDark));
                        }
                        else if (pyFromTop > botDeckY && pyFromTop <= archUnderY)
                        {
                            if (pyFromTop == archUnderY)
                            {
                                col = colWoodOut;
                            }
                            else if (Mathf.Abs(norm) > 0.62f)
                            {
                                bool isJoint = (lx % 5 == 0) || (pyFromTop % 3 == 0);
                                col = isJoint ? colStoneDark : colStoneMid;
                            }
                            else
                            {
                                col = colArchUnderside;
                            }
                        }
                        else if (pyFromTop > archUnderY && pyFromTop <= Mathf.Min(LP - 1, archUnderY + 3))
                        {
                            col = colArchShadow;
                        }
                    }
                    else
                    {
                        if ((northLand && pyFromTop < 5) || (southLand && pyFromTop >= LP - 5))
                        {
                            if (lx < 4 || lx >= LP - 4)
                            {
                                int distE = (northLand && pyFromTop < 5) ? pyFromTop : (LP - 1 - pyFromTop);
                                col = (distE == 4) ? colCliffDark : colGrassMid;
                            }
                        }

                        if (lx >= 3 && lx < 29)
                        {
                            if (lx == 3 || lx == 28)
                            {
                                col = colWoodOut;
                            }
                            else if (lx == 4 || lx == 5 || lx == 26 || lx == 27)
                            {
                                bool isJoint = (pyFromTop % 6) == 0;
                                bool isLeftSide = (lx == 4 || lx == 26);
                                col = isJoint ? colStoneDark : (isLeftSide ? colStoneHi : colStoneMid);
                            }
                            else if (lx == 6 || lx == 25)
                            {
                                col = colStoneDark;
                            }
                            else
                            {
                                int mod = pyFromTop % 4;
                                col = (mod == 0) ? colWoodOut : (mod == 1 ? colWoodHi : colWoodBase);
                            }
                        }
                    }

                    int row0 = (ly * 2) * TilePx + (lx * 2);
                    int row1 = row0 + TilePx;
                    _fringePixelBuffer[row0] = col;
                    _fringePixelBuffer[row0 + 1] = col;
                    _fringePixelBuffer[row1] = col;
                    _fringePixelBuffer[row1 + 1] = col;
                }
            }

            Texture2D tex = new Texture2D(TilePx, TilePx, TextureFormat.RGBA32, false);
            tex.name = $"BridgeTex_{key}";
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(_fringePixelBuffer);
            tex.Apply(false, true);

            Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, TilePx, TilePx), new Vector2(0.5f, 0.5f), TilePixelsPerUnit);
            sprite.name = $"BridgeSprite_{key}";
            Tile tile = ScriptableObject.CreateInstance<Tile>();
            tile.name = $"BridgeTile_{key}";
            tile.sprite = sprite;
            tile.color = Color.white;
            tile.flags = TileFlags.None;
            tile.colliderType = Tile.ColliderType.None;
            _bridgeTileCache[key] = tile;
            return tile;
        }

        private static Tile GetOrCreateSmartShorelineTile(int grassMask, int roadMask, int variant)
        {
            if (grassMask == 0 && roadMask == 0) return null;
            int cacheKey = ((grassMask & 0xFF) << 10) | ((roadMask & 0xFF) << 2) | (variant & 3);
            Tile cached;
            if (_shorelineTileCache.TryGetValue(cacheKey, out cached) && cached != null)
            {
                return cached;
            }

            const int LP = 32;
            const int TilePx = 64;

            int nKind = ((grassMask & (1 << 0)) != 0) ? 1 : (((roadMask & (1 << 0)) != 0) ? 2 : 0);
            int sKind = ((grassMask & (1 << 1)) != 0) ? 1 : (((roadMask & (1 << 1)) != 0) ? 2 : 0);
            int wKind = ((grassMask & (1 << 2)) != 0) ? 1 : (((roadMask & (1 << 2)) != 0) ? 2 : 0);
            int eKind = ((grassMask & (1 << 3)) != 0) ? 1 : (((roadMask & (1 << 3)) != 0) ? 2 : 0);
            int nwKind = ((grassMask & (1 << 4)) != 0) ? 1 : (((roadMask & (1 << 4)) != 0) ? 2 : 0);
            int neKind = ((grassMask & (1 << 5)) != 0) ? 1 : (((roadMask & (1 << 5)) != 0) ? 2 : 0);
            int swKind = ((grassMask & (1 << 6)) != 0) ? 1 : (((roadMask & (1 << 6)) != 0) ? 2 : 0);
            int seKind = ((grassMask & (1 << 7)) != 0) ? 1 : (((roadMask & (1 << 7)) != 0) ? 2 : 0);

            bool nLand = nKind > 0;
            bool sLand = sKind > 0;
            bool wLand = wKind > 0;
            bool eLand = eKind > 0;
            bool nwLand = nwKind > 0;
            bool neLand = neKind > 0;
            bool swLand = swKind > 0;
            bool seLand = seKind > 0;

            Color32 colGrassBase = _sampledGrassBaseColor;
            Color32 colGrassMid = new Color32(124, 146, 48, 255);
            Color32 colDirtBase = new Color32(174, 148, 108, 255);
            Color32 colDirtEdge = new Color32(138, 124, 96, 255);
            Color32 colStoneFill = new Color32(203, 188, 144, 255);
            Color32 colCliffTop = new Color32(158, 118, 76, 255);
            Color32 colCliffMid = new Color32(126, 88, 56, 255);
            Color32 colCliffDark = new Color32(86, 58, 38, 255);
            Color32 colWaterFoam = new Color32(158, 214, 218, 255);
            Color32 colWaterShallow = new Color32(64, 158, 166, 255);
            Color32 colClear = new Color32(0, 0, 0, 0);

            float ph = (variant & 3) * 1.3f;

            for (int ly = 0; ly < LP; ly++)
            {
                int pyFromTop = LP - 1 - ly;
                for (int lx = 0; lx < LP; lx++)
                {
                    float waveN = nLand ? (((nKind == 1) ? 7.5f : 6.8f) + 1.4f * Mathf.Sin(lx * 0.50f + ph)) : -10f;
                    float waveS = sLand ? (((sKind == 1) ? 3.8f : 4.2f) + 1.2f * Mathf.Sin(lx * 0.55f - ph)) : -10f;
                    float waveW = wLand ? (((wKind == 1) ? 4.2f : 5.2f) + 1.5f * Mathf.Sin(pyFromTop * 0.52f + ph) + 0.6f * Mathf.Cos(pyFromTop * 1.05f)) : -10f;
                    float waveE = eLand ? (((eKind == 1) ? 4.2f : 5.2f) + 1.5f * Mathf.Sin(pyFromTop * 0.52f - ph) + 0.6f * Mathf.Cos(pyFromTop * 1.05f)) : -10f;

                    float dN = waveN - pyFromTop;
                    float dS = waveS - ly;
                    float dW = waveW - lx;
                    float dE = waveE - (LP - 1 - lx);

                    float cBoost = -10f;
                    if (nLand && wLand) cBoost = Mathf.Max(cBoost, 12.0f - Mathf.Sqrt(lx * lx + pyFromTop * pyFromTop));
                    if (nLand && eLand) cBoost = Mathf.Max(cBoost, 12.0f - Mathf.Sqrt((LP - 1 - lx) * (LP - 1 - lx) + pyFromTop * pyFromTop));
                    if (sLand && wLand) cBoost = Mathf.Max(cBoost, 9.5f - Mathf.Sqrt(lx * lx + ly * ly));
                    if (sLand && eLand) cBoost = Mathf.Max(cBoost, 9.5f - Mathf.Sqrt((LP - 1 - lx) * (LP - 1 - lx) + ly * ly));

                    if (nwLand && !nLand && !wLand) cBoost = Mathf.Max(cBoost, 6.0f - Mathf.Sqrt(lx * lx + pyFromTop * pyFromTop));
                    if (neLand && !nLand && !eLand) cBoost = Mathf.Max(cBoost, 6.0f - Mathf.Sqrt((LP - 1 - lx) * (LP - 1 - lx) + pyFromTop * pyFromTop));
                    if (swLand && !sLand && !wLand) cBoost = Mathf.Max(cBoost, 5.0f - Mathf.Sqrt(lx * lx + ly * ly));
                    if (seLand && !sLand && !eLand) cBoost = Mathf.Max(cBoost, 5.0f - Mathf.Sqrt((LP - 1 - lx) * (LP - 1 - lx) + ly * ly));

                    float pen = Mathf.Max(Mathf.Max(dN, dS), Mathf.Max(Mathf.Max(dW, dE), cBoost));
                    if (pen < -1.8f)
                    {
                        int clrRow0 = (ly * 2) * TilePx + (lx * 2);
                        _fringePixelBuffer[clrRow0] = colClear;
                        _fringePixelBuffer[clrRow0 + 1] = colClear;
                        _fringePixelBuffer[clrRow0 + TilePx] = colClear;
                        _fringePixelBuffer[clrRow0 + TilePx + 1] = colClear;
                        continue;
                    }

                    // Determine dominant shoreline material (Grass=1 vs Dirt Road=2) cleanly across corners
                    float grassInf = -10f;
                    if (nKind == 1) grassInf = Mathf.Max(grassInf, dN);
                    if (sKind == 1) grassInf = Mathf.Max(grassInf, dS);
                    if (wKind == 1) grassInf = Mathf.Max(grassInf, dW);
                    if (eKind == 1) grassInf = Mathf.Max(grassInf, dE);
                    if (nwKind == 1 && (nKind == 1 || wKind == 1)) grassInf = Mathf.Max(grassInf, 12.0f - Mathf.Sqrt(lx * lx + pyFromTop * pyFromTop));
                    if (neKind == 1 && (nKind == 1 || eKind == 1)) grassInf = Mathf.Max(grassInf, 12.0f - Mathf.Sqrt((LP - 1 - lx) * (LP - 1 - lx) + pyFromTop * pyFromTop));
                    if (swKind == 1 && (sKind == 1 || wKind == 1)) grassInf = Mathf.Max(grassInf, 9.5f - Mathf.Sqrt(lx * lx + ly * ly));
                    if (seKind == 1 && (sKind == 1 || eKind == 1)) grassInf = Mathf.Max(grassInf, 9.5f - Mathf.Sqrt((LP - 1 - lx) * (LP - 1 - lx) + ly * ly));

                    float roadInf = -10f;
                    if (nKind == 2) roadInf = Mathf.Max(roadInf, dN);
                    if (sKind == 2) roadInf = Mathf.Max(roadInf, dS);
                    if (wKind == 2) roadInf = Mathf.Max(roadInf, dW);
                    if (eKind == 2) roadInf = Mathf.Max(roadInf, dE);

                    bool isRoadBank = roadInf > grassInf;
                    float maxOtherDir = Mathf.Max(dS, Mathf.Max(dW, dE));

                    Color32 col;
                    if (pen < -1.1f)
                    {
                        col = (((lx + pyFromTop + variant) % 4) == 0) ? colWaterFoam : colClear;
                    }
                    else if (pen < -0.1f)
                    {
                        col = new Color32(22, 74, 86, 175);
                    }
                    else if (pen < 0.7f)
                    {
                        col = colCliffDark;
                    }
                    else if (pen < (isRoadBank ? 3.2f : 3.9f))
                    {
                        // 2.5D Stepped rocky embankment around ALL recessed river/lake banks (N, W, E, S)
                        bool isBlockSeam = (dN >= maxOtherDir)
                            ? ((lx % 6) == 0 || (pyFromTop % 4 == 0 && pen < 2.2f))
                            : ((pyFromTop % 6) == 0);
                        if (isBlockSeam)
                        {
                            col = colCliffDark;
                        }
                        else
                        {
                            col = (pen > 2.4f) ? colCliffTop : colCliffMid;
                        }
                    }
                    else if (isRoadBank)
                    {
                        if (pen < 4.8f)
                        {
                            col = (((lx + pyFromTop + variant) % 3) != 0) ? colCliffTop : colDirtEdge;
                        }
                        else if (((lx * 5 + pyFromTop * 7 + variant) % 19) == 0)
                        {
                            col = colStoneFill;
                        }
                        else
                        {
                            col = colDirtBase;
                        }
                    }
                    else
                    {
                        col = (pen < 5.0f) ? colGrassMid : colGrassBase;
                    }

                    int row0 = (ly * 2) * TilePx + (lx * 2);
                    int row1 = row0 + TilePx;
                    _fringePixelBuffer[row0] = col;
                    _fringePixelBuffer[row0 + 1] = col;
                    _fringePixelBuffer[row1] = col;
                    _fringePixelBuffer[row1 + 1] = col;
                }
            }

            Texture2D tex = new Texture2D(TilePx, TilePx, TextureFormat.RGBA32, false);
            tex.name = $"SmartShorelineTex_{grassMask}_{roadMask}_{variant}";
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(_fringePixelBuffer);
            tex.Apply(false, true);

            Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, TilePx, TilePx), new Vector2(0.5f, 0.5f), TilePixelsPerUnit);
            sprite.name = $"SmartShorelineSprite_{grassMask}_{roadMask}_{variant}";
            Tile tile = ScriptableObject.CreateInstance<Tile>();
            tile.name = $"SmartShorelineTile_{grassMask}_{roadMask}_{variant}";
            tile.sprite = sprite;
            tile.color = Color.white;
            tile.flags = TileFlags.None;
            tile.colliderType = Tile.ColliderType.None;
            _shorelineTileCache[cacheKey] = tile;
            return tile;
        }

        private static Color ResolveBiomeGroundTint(BiomeType biome)
        {
            switch (biome)
            {
                case BiomeType.IndustrialZone: return new Color(0.96f, 0.85f, 0.62f, 1f);
                case BiomeType.LabComplex:     return new Color(0.94f, 0.89f, 0.70f, 1f);
                default:                       return new Color(0.98f, 0.90f, 0.68f, 1f);
            }
        }

        private static Color ResolveRoadTint(RoadVisualState state)
        {
            switch (state)
            {
                case RoadVisualState.Available: return RoadAvailableTint;
                case RoadVisualState.Traveled:  return RoadTraveledTint;
                default:                        return RoadLockedTint;
            }
        }

        private static int CellHash(int cellX, int cellY, int seed)
        {
            unchecked
            {
                int h = seed;
                h = (h * 397) ^ (cellX * 73856093);
                h = (h * 397) ^ (cellY * 19349663);
                h ^= h >> 16;
                h *= 0x45d9f3b;
                h ^= h >> 16;
                return h & 0x7FFFFFFF;
            }
        }

        private Vector2 CellToCanvasPosition(Vector2Int cell)
        {
            Vector3 worldCenter = _groundTilemap != null
                ? _groundTilemap.GetCellCenterWorld(new Vector3Int(cell.x, cell.y, 0))
                : new Vector3((cell.x + 0.5f) * TileCellWorldSize, (cell.y + 0.5f) * TileCellWorldSize, 0f);

            Camera cam = Camera.main;
            if (cam != null && _canvasRect != null && _canvasRect.rect.width > 1f)
            {
                Vector3 screenPt = cam.WorldToScreenPoint(worldCenter);
                Vector2 localPt;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _canvasRect,
                    new Vector2(screenPt.x, screenPt.y),
                    null,
                    out localPt))
                {
                    return localPt;
                }
            }

            return new Vector2(worldCenter.x * 100f, worldCenter.y * 100f);
        }

        private void SyncCanvasPositionsIfScreenChanged()
        {
            if (_lastScreenWidth == Screen.width && _lastScreenHeight == Screen.height) return;
            _lastScreenWidth = Screen.width;
            _lastScreenHeight = Screen.height;

            for (int i = 0; i < _markerBindings.Count; i++)
            {
                MarkerCellBinding binding = _markerBindings[i];
                if (binding.Marker != null)
                {
                    binding.Marker.GetComponent<RectTransform>().anchoredPosition = CellToCanvasPosition(binding.Cell);
                }
            }

            if (!_isTraveling && _avatarRoot != null)
            {
                _avatarBasePos = CellToCanvasPosition(_avatarCurrentCell);
                _avatarRoot.anchoredPosition = _avatarBasePos;
            }
        }

        private void HandleMarkerClicked(CampaignNode targetNode)
        {
            if (_isTraveling || targetNode == null || sandboxController == null || sandboxController.CurrentRun == null)
            {
                return;
            }

            Vector2Int targetCell;
            if (!_nodeGridCells.TryGetValue(targetNode.NodeId, out targetCell))
            {
                return;
            }

            HideTooltip();

            _activeTravelCells.Clear();
            bool sameCell = _avatarCurrentCell == targetCell;
            if (!sameCell && sandboxController.AudioManager != null)
            {
                sandboxController.AudioManager.PlayMapStep();
            }
            else
            {
                PlayClickSfx();
            }

            if (!sameCell)
            {
                RunState run = sandboxController.CurrentRun;
                string fromKey = (!string.IsNullOrEmpty(run.CurrentNodeId) &&
                                  _nodeGridCells.TryGetValue(run.CurrentNodeId, out Vector2Int curNodeCell) &&
                                  curNodeCell == _avatarCurrentCell)
                    ? run.CurrentNodeId
                    : TrailheadNodeKey;

                List<Vector2Int> cachedPath;
                if (_roadPathsByEdgeKey.TryGetValue(GetEdgeKey(fromKey, targetNode.NodeId), out cachedPath) &&
                    cachedPath != null && cachedPath.Count >= 2)
                {
                    for (int i = 0; i < cachedPath.Count; i++)
                    {
                        _activeTravelCells.Add(cachedPath[i]);
                    }
                }
                else
                {
                    BuildWindingCellPath(_avatarCurrentCell, targetCell, run.Seed, 77, _activeTravelCells);
                }
            }
            else
            {
                _activeTravelCells.Add(targetCell);
            }

            _isTraveling = true;
            _travelElapsed = 0f;
            _travelTargetCell = targetCell;
            _activeTravelDuration = sameCell
                ? ShortHopDuration
                : Mathf.Clamp((_activeTravelCells.Count - 1) * NormalTravelStepDuration, 0.95f, 1.90f);
            _pendingTravelNode = targetNode;

            SetAllMarkersTravelingLock(true);
        }

        private void UpdateAvatarMotion()
        {
            if (_avatarRoot == null) return;

            Sprite[] activeFrames = (_isTraveling && _avatarWalkFrames != null && _avatarWalkFrames.Length > 0)
                ? _avatarWalkFrames
                : _avatarIdleFrames;
            float frameDuration = _isTraveling ? _avatarWalkDuration : _avatarAnimDuration;

            if (_wasAvatarTraveling != _isTraveling)
            {
                _wasAvatarTraveling = _isTraveling;
                _avatarAnimFrame = 0;
                _avatarAnimTimer = 0f;
                if (activeFrames != null && activeFrames.Length > 0 && _avatarImage != null)
                {
                    _avatarImage.sprite = activeFrames[0];
                }
            }

            if (activeFrames != null && activeFrames.Length > 1 && _avatarImage != null)
            {
                _avatarAnimTimer += Time.unscaledDeltaTime;
                if (_avatarAnimTimer >= frameDuration)
                {
                    _avatarAnimTimer -= frameDuration;
                    _avatarAnimFrame = (_avatarAnimFrame + 1) % activeFrames.Length;
                    _avatarImage.sprite = activeFrames[_avatarAnimFrame];
                }
            }

            if (_isTraveling)
            {
                _travelElapsed += Time.unscaledDeltaTime;
                float progress = _activeTravelDuration > 0.001f
                    ? Mathf.Clamp01(_travelElapsed / _activeTravelDuration)
                    : 1f;

                int cellCount = _activeTravelCells.Count;
                if (cellCount >= 2)
                {
                    float exactStep = progress * (cellCount - 1);
                    int stepIdx = Mathf.Clamp(Mathf.FloorToInt(exactStep), 0, cellCount - 2);
                    float localStepT = exactStep - stepIdx;

                    Vector2 posA = CellToCanvasPosition(_activeTravelCells[stepIdx]);
                    Vector2 posB = CellToCanvasPosition(_activeTravelCells[stepIdx + 1]);
                    if (posB.x < posA.x - 1f) _avatarFacingLeft = true;
                    else if (posB.x > posA.x + 1f) _avatarFacingLeft = false;

                    Vector2 basePos = Vector2.Lerp(posA, posB, localStepT);
                    float stepHop = Mathf.Sin(localStepT * Mathf.PI) * 4.5f;
                    float tiltDeg = Mathf.Sin(exactStep * Mathf.PI) * 2.5f;

                    _avatarRoot.anchoredPosition = new Vector2(basePos.x, basePos.y + stepHop);
                    if (_avatarBodyRt != null)
                    {
                        _avatarBodyRt.localRotation = Quaternion.Euler(0f, 0f, tiltDeg);
                        _avatarBodyRt.localScale = new Vector3(_avatarFacingLeft ? -1f : 1f, 1f, 1f);
                    }
                }
                else
                {
                    Vector2 stayPos = CellToCanvasPosition(_travelTargetCell);
                    float hop = Mathf.Sin(progress * Mathf.PI) * 4.5f;
                    _avatarRoot.anchoredPosition = new Vector2(stayPos.x, stayPos.y + hop);
                }

                if (progress >= 1f)
                {
                    CompleteTravel();
                }
            }
            else
            {
                _avatarBasePos = CellToCanvasPosition(_avatarCurrentCell);
                float breathY = Mathf.Sin(Time.unscaledTime * 3.2f) * 3.5f;
                _avatarRoot.anchoredPosition = new Vector2(_avatarBasePos.x, _avatarBasePos.y + breathY);
                if (_avatarBodyRt != null)
                {
                    _avatarBodyRt.localRotation = Quaternion.identity;
                    _avatarBodyRt.localScale = Vector3.one;
                }
            }
        }

        private void CompleteTravel()
        {
            CampaignNode arrivedNode = _pendingTravelNode;
            _avatarCurrentCell = _travelTargetCell;
            _avatarBasePos = CellToCanvasPosition(_avatarCurrentCell);
            _avatarRoot.anchoredPosition = _avatarBasePos;
            _avatarFacingLeft = false;
            if (_avatarBodyRt != null)
            {
                _avatarBodyRt.localRotation = Quaternion.identity;
                _avatarBodyRt.localScale = Vector3.one;
            }

            _isTraveling = false;
            _pendingTravelNode = null;
            _activeTravelCells.Clear();
            SetAllMarkersTravelingLock(false);

            if (arrivedNode == null || sandboxController == null) return;

            bool isNonCombat = arrivedNode.NodeType == CampaignNodeType.Recovery ||
                               arrivedNode.NodeType == CampaignNodeType.Shop ||
                               arrivedNode.NodeType == CampaignNodeType.Event;

            sandboxController.SelectCampaignNode(arrivedNode);
            _mapDirty = true;

            if (isNonCombat && !string.IsNullOrEmpty(sandboxController.LastStatusMessage))
            {
                ShowTravelToast(sandboxController.LastStatusMessage, _avatarBasePos);
            }
        }

        private void CancelPendingTravel()
        {
            _isTraveling = false;
            _pendingTravelNode = null;
            _activeTravelCells.Clear();
            _avatarFacingLeft = false;
            SetAllMarkersTravelingLock(false);
            if (_avatarBodyRt != null)
            {
                _avatarBodyRt.localRotation = Quaternion.identity;
                _avatarBodyRt.localScale = Vector3.one;
            }
        }

        private void ShowTravelToast(string message, Vector2 avatarPos)
        {
            if (_travelToastRoot == null || _travelToastText == null) return;
            _travelToastText.text = message;
            float targetY = avatarPos.y > 140f ? (avatarPos.y - 86f) : (avatarPos.y + 92f);
            float clampedX = Mathf.Clamp(avatarPos.x, -640f, 640f);
            float clampedY = Mathf.Clamp(targetY, -250f, 340f);
            _travelToastRt.anchoredPosition = new Vector2(clampedX, clampedY);
            _travelToastRoot.SetActive(true);
            _travelToastTimer = 3.8f;
        }

        private void HideTravelToast()
        {
            _travelToastTimer = 0f;
            if (_travelToastRoot != null && _travelToastRoot.activeSelf)
            {
                _travelToastRoot.SetActive(false);
            }
        }

        private void UpdateTravelToast()
        {
            if (_travelToastTimer <= 0f) return;
            _travelToastTimer -= Time.unscaledDeltaTime;
            if (_travelToastTimer <= 0f && _travelToastRoot != null)
            {
                _travelToastRoot.SetActive(false);
            }
        }

        private void SetAllMarkersTravelingLock(bool locked)
        {
            for (int i = 0; i < _spawnedMarkers.Count; i++)
            {
                if (_spawnedMarkers[i] != null)
                {
                    _spawnedMarkers[i].SetTravelingLock(locked);
                }
            }
        }

        private void HandleMarkerHoverChanged(CampaignNode node, RectTransform markerRect, bool isEntering)
        {
            if (!isEntering ||
                node == null ||
                markerRect == null ||
                _isTraveling ||
                (sandboxController != null && sandboxController.IsAnyModalOpen))
            {
                HideTooltip();
                return;
            }

            RunState run = sandboxController != null ? sandboxController.CurrentRun : null;
            CampaignNode currentNode = run != null ? run.GetCurrentNode() : null;
            bool isCurrent = run != null && node.NodeId == run.CurrentNodeId;
            bool isNextAvailable = currentNode != null &&
                                   currentNode.IsCompleted &&
                                   currentNode.NextNodeIds != null &&
                                   currentNode.NextNodeIds.Contains(node.NodeId);
            bool isStartSelectable = node.FloorIndex == 0 && !node.IsCompleted;

            string statusLabel;
            Color statusColor;
            if (isCurrent && !node.IsCompleted)
            {
                statusLabel = "Đang đứng tại đây — Click để thực hiện";
                statusColor = UguiThemeFactory.AccentGold;
            }
            else if (node.IsCompleted)
            {
                statusLabel = "Đã hoàn thành";
                statusColor = UguiThemeFactory.HpGreen;
            }
            else if (isNextAvailable || isStartSelectable)
            {
                statusLabel = "Có thể tiến tới";
                statusColor = UguiThemeFactory.AllyCyan;
            }
            else
            {
                statusLabel = "Chưa mở khóa";
                statusColor = UguiThemeFactory.TextMuted;
            }

            string typeDisplay = GetNodeTypeDisplayName(node.NodeType);
            string viNodeTitle = BattleUiDescriptions.GetMapNodeTitleVi(node.Title, node.NodeType);
            _tooltipTitleText.text = $"{viNodeTitle}  •  Tầng {node.FloorIndex + 1}";

            Sprite nodeTypeIcon = UiIconCatalog.GetMapNodeTypeIcon(node.NodeType);
            if (_tooltipTypeIcon != null)
            {
                _tooltipTypeIcon.sprite = nodeTypeIcon;
                _tooltipTypeIcon.gameObject.SetActive(nodeTypeIcon != null);
            }
            if (_tooltipTitleText != null)
            {
                _tooltipTitleText.rectTransform.offsetMin = new Vector2(nodeTypeIcon != null ? 72f : 20f, -54f);
            }

            string enemyPreview = BattleUiDescriptions.GetMapNodeEnemyPreviewVi(node);
            _tooltipMetaText.text =
                $"<color=#88CCFF>Loại:</color> {typeDisplay}   •   <color=#88CCFF>Khu vực:</color> {BattleUiDescriptions.GetBiomeLabelVi(node.Biome)}\n" +
                $"{enemyPreview}";
            _tooltipStatusText.text = statusLabel;
            _tooltipStatusText.color = statusColor;
            _tooltipOutline.color = statusColor;

            // Compute position above hovered marker in Canvas coordinates & clamp within screen bounds
            markerRect.GetWorldCorners(_worldCornersBuffer);
            Vector3 topCenterWorld = (_worldCornersBuffer[1] + _worldCornersBuffer[2]) * 0.5f;
            Vector2 localPoint;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _canvasRect,
                RectTransformUtility.WorldToScreenPoint(null, topCenterWorld),
                null,
                out localPoint);

            float halfCanvasW = _canvasRect.rect.width * 0.5f;
            float halfCanvasH = _canvasRect.rect.height * 0.5f;
            float clampedX = Mathf.Clamp(localPoint.x, -halfCanvasW + 280f, halfCanvasW - 280f);
            float clampedY = Mathf.Clamp(localPoint.y + 14f, -halfCanvasH + 126f, halfCanvasH - 336f);

            _tooltipRt.anchoredPosition = new Vector2(clampedX, clampedY);
            _tooltipRoot.SetActive(true);
        }

        private void OnClickOpenRosterDetail()
        {
            if (sandboxController == null || sandboxController.CurrentRun == null) return;
            var roster = sandboxController.CurrentRun.PlayerRoster;
            string firstId = (roster != null && roster.Count > 0 && roster[0] != null) ? roster[0].InstanceId : "p_guardian";
            sandboxController.AudioManager?.PlayUiClick();
            sandboxController.OpenHeroDetailModal(firstId, true);
        }

        public void PreviewNodeHoverForDebug(string nodeId)
        {
            for (int i = 0; i < _spawnedMarkers.Count; i++)
            {
                MapNodeMarkerView marker = _spawnedMarkers[i];
                if (marker != null && marker.BoundNode != null && marker.BoundNode.NodeId == nodeId)
                {
                    HandleMarkerHoverChanged(marker.BoundNode, marker.RootRect, true);
                    return;
                }
            }
        }

        private void ShowMapRelicTooltip(RelicType relic, RectTransform anchorRect)
        {
            if (relic == RelicType.None || _tooltipRoot == null || anchorRect == null) return;
            RewardTier tier = RelicTierCatalog.GetTier(relic);
            Sprite relicIcon = UiIconCatalog.GetRelicIcon(relic);
            if (_tooltipTypeIcon != null)
            {
                _tooltipTypeIcon.sprite = relicIcon;
                _tooltipTypeIcon.gameObject.SetActive(relicIcon != null);
            }
            if (_tooltipTitleText != null)
            {
                _tooltipTitleText.rectTransform.offsetMin = new Vector2(relicIcon != null ? 72f : 20f, -54f);
                _tooltipTitleText.text = BattleUiDescriptions.GetRelicTitle(relic);
            }
            _tooltipMetaText.text = BattleUiDescriptions.GetRelicDescriptionVi(relic);
            _tooltipStatusText.text = $"Di vật {BattleUiDescriptions.GetRewardTierLabelVi(tier)}";
            Color col = BattleUiDescriptions.GetRewardTierColor(tier);
            _tooltipStatusText.color = col;
            _tooltipOutline.color = col;

            anchorRect.GetWorldCorners(_worldCornersBuffer);
            Vector3 topCenter = (_worldCornersBuffer[1] + _worldCornersBuffer[2]) * 0.5f;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _canvasRect,
                RectTransformUtility.WorldToScreenPoint(null, topCenter),
                null,
                out Vector2 localPt);

            float halfW = _canvasRect.rect.width * 0.5f;
            float halfH = _canvasRect.rect.height * 0.5f;
            _tooltipRt.anchoredPosition = new Vector2(
                Mathf.Clamp(localPt.x, -halfW + 280f, halfW - 280f),
                Mathf.Clamp(localPt.y + 18f, -halfH + 126f, halfH - 336f));
            _tooltipRoot.SetActive(true);
        }

        private void RefreshBottomRightRelicTray(RunState run)
        {
            List<RelicType> relics = run != null ? run.CollectedRelics : null;
            int count = relics != null ? Mathf.Min(relics.Count, MaxMapRelicTraySlots) : 0;
            if (_mapRelicEmptyText != null)
            {
                _mapRelicEmptyText.gameObject.SetActive(count == 0);
            }
            for (int i = 0; i < MaxMapRelicTraySlots; i++)
            {
                MapRelicSlot slot = _mapRelicSlots[i];
                if (slot == null) continue;
                bool active = i < count;
                slot.Root.SetActive(active);
                if (!active)
                {
                    slot.BoundRelic = RelicType.None;
                    continue;
                }

                RelicType r = relics[i];
                slot.BoundRelic = r;
                Sprite sp = UiIconCatalog.GetRelicIcon(r);
                slot.IconImage.sprite = sp;
                slot.IconImage.gameObject.SetActive(sp != null);
                slot.Outline.color = BattleUiDescriptions.GetRewardTierColor(RelicTierCatalog.GetTier(r));
            }
            if (_mapRelicScroller != null)
            {
                _mapRelicScroller.ClampToBounds();
            }
        }

        private void HideTooltip()
        {
            if (_tooltipRoot != null && _tooltipRoot.activeSelf)
            {
                _tooltipRoot.SetActive(false);
            }
        }

        private string _lastFooterHeroClickId;
        private float _lastFooterHeroClickTime = -10f;

        private void OnClickMiniRosterPill(int index)
        {
            if (index < 0 || index >= _miniRosterPills.Length) return;
            MiniRosterPill pill = _miniRosterPills[index];
            if (pill == null || string.IsNullOrEmpty(pill.BoundUnitId)) return;

            float now = Time.unscaledTime;
            bool isDoubleClick = _lastFooterHeroClickId == pill.BoundUnitId && (now - _lastFooterHeroClickTime) <= 0.40f;
            _lastFooterHeroClickId = pill.BoundUnitId;
            _lastFooterHeroClickTime = now;

            if (isDoubleClick)
            {
                _lastFooterHeroClickTime = -10f;
                sandboxController?.OpenHeroDetailModal(pill.BoundUnitId, true);
            }
            else
            {
                sandboxController?.AudioManager?.PlayUiClick();
            }
        }

        private void RefreshMiniRosterPills(RunState run)
        {
            int count = (run != null && run.PlayerRoster != null) ? Mathf.Min(run.PlayerRoster.Count, MaxMiniRosterPills) : 0;
            for (int i = 0; i < MaxMiniRosterPills; i++)
            {
                MiniRosterPill pill = _miniRosterPills[i];
                bool active = i < count;
                pill.Root.SetActive(active);
                if (!active)
                {
                    pill.BoundUnitId = null;
                    continue;
                }

                UnitState u = run.PlayerRoster[i];
                pill.BoundUnitId = u.InstanceId;
                pill.NameText.text = u.Name;
                if (pill.RoleBadge != null)
                {
                    pill.RoleBadge.color = u.IsAlive ? UguiThemeFactory.CardSelectedGold : UguiThemeFactory.EnemyCrimson;
                }
                if (pill.PortraitOutline != null)
                {
                    pill.PortraitOutline.color = u.IsAlive ? UguiThemeFactory.CardBorderBronze : UguiThemeFactory.EnemyCrimson;
                }
                if (pill.PortraitIcon != null)
                {
                    if (UnitSpriteAnimationSet.TryGetPortrait(u, out Sprite portrait))
                    {
                        pill.PortraitIcon.sprite = portrait;
                        pill.PortraitIcon.color = u.IsAlive ? Color.white : new Color(0.45f, 0.45f, 0.48f, 0.78f);
                        pill.PortraitIcon.gameObject.SetActive(true);
                    }
                    else
                    {
                        pill.PortraitIcon.gameObject.SetActive(false);
                    }
                }
                if (pill.HpValueText != null)
                {
                    pill.HpValueText.text = $"{u.CurrentHP}/{u.MaxHP} HP";
                }
                float ratio = u.MaxHP > 0 ? Mathf.Clamp01((float)u.CurrentHP / u.MaxHP) : 0f;
                pill.HpFillRect.anchorMax = new Vector2(ratio, 1f);
            }
        }

        private void ClearMapElements()
        {
            for (int i = 0; i < _spawnedMarkers.Count; i++)
            {
                MapNodeMarkerView marker = _spawnedMarkers[i];
                if (marker != null)
                {
                    marker.OnNodeClicked -= HandleMarkerClicked;
                    marker.OnNodeHoverChanged -= HandleMarkerHoverChanged;
                    Destroy(marker.gameObject);
                }
            }
            _spawnedMarkers.Clear();
            _markerBindings.Clear();
            _nodeGridCells.Clear();
            _roadPathsByEdgeKey.Clear();
            _sectorNodesBuffer.Clear();
        }

        private static Sprite[] GetOrLoadKalvinWalkFrames()
        {
            if (_cachedKalvinWalkFrames != null && _cachedKalvinWalkFrames.Length > 0)
            {
                return _cachedKalvinWalkFrames;
            }

            Texture2D tex = Resources.Load<Texture2D>("Units/Player/Mage/Kalvin_Walk");
            if (tex == null || tex.width < 4 || tex.height <= 0)
            {
                return null;
            }

            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            const int frameCount = 4;
            int frameW = tex.width / frameCount;
            Sprite[] frames = new Sprite[frameCount];
            for (int i = 0; i < frameCount; i++)
            {
                frames[i] = Sprite.Create(
                    tex,
                    new Rect(i * frameW, 0f, frameW, tex.height),
                    new Vector2(0.5f, 0.1f),
                    100f);
                frames[i].name = $"Kalvin_Walk_{i}";
            }

            _cachedKalvinWalkFrames = frames;
            return _cachedKalvinWalkFrames;
        }

        private void EnsureKalvinAvatarSprite()
        {
            if (_avatarImage == null) return;

            if (UnitSpriteAnimationSet.TryGet(TeamSide.Player, UnitRole.Mage, false, out UnitSpriteAnimationSet kalvinAnim) &&
                kalvinAnim != null &&
                kalvinAnim.IdleFrames != null &&
                kalvinAnim.IdleFrames.Length > 0)
            {
                _avatarIdleFrames = kalvinAnim.IdleFrames;
                _avatarAnimDuration = kalvinAnim.GetFrameDuration(UnitAnimState.Idle);
                _avatarWalkFrames = GetOrLoadKalvinWalkFrames() ?? _avatarIdleFrames;
                if (_avatarAnimFrame >= _avatarIdleFrames.Length) _avatarAnimFrame = 0;
                _avatarImage.sprite = (_isTraveling ? _avatarWalkFrames : _avatarIdleFrames)[_avatarAnimFrame];
                return;
            }

            _avatarIdleFrames = null;
            _avatarWalkFrames = GetOrLoadKalvinWalkFrames();
            _avatarImage.sprite = ProceduralUnitArtFactory.GetUnitSprite(UnitRole.Mage, TeamSide.Player, false);
        }

        private void ComputeReachableNodeIds(RunState run, CampaignNode currentNode)
        {
            _reachableNodeIds.Clear();
            _reachabilityQueue.Clear();
            _nodesByIdLookup.Clear();

            if (run == null || run.Nodes == null) return;

            for (int i = 0; i < run.Nodes.Count; i++)
            {
                CampaignNode n = run.Nodes[i];
                if (n != null && !string.IsNullOrEmpty(n.NodeId))
                {
                    _nodesByIdLookup[n.NodeId] = n;
                }
            }

            if (currentNode != null && !string.IsNullOrEmpty(currentNode.NodeId))
            {
                if (_reachableNodeIds.Add(currentNode.NodeId))
                {
                    _reachabilityQueue.Add(currentNode.NodeId);
                }
            }
            else
            {
                for (int i = 0; i < run.Nodes.Count; i++)
                {
                    CampaignNode n = run.Nodes[i];
                    if (n != null && n.FloorIndex == 0 && !string.IsNullOrEmpty(n.NodeId))
                    {
                        if (_reachableNodeIds.Add(n.NodeId))
                        {
                            _reachabilityQueue.Add(n.NodeId);
                        }
                    }
                }
            }

            for (int idx = 0; idx < _reachabilityQueue.Count; idx++)
            {
                string id = _reachabilityQueue[idx];
                if (!_nodesByIdLookup.TryGetValue(id, out CampaignNode node) || node.NextNodeIds == null) continue;

                for (int j = 0; j < node.NextNodeIds.Count; j++)
                {
                    string nextId = node.NextNodeIds[j];
                    if (!string.IsNullOrEmpty(nextId) && _reachableNodeIds.Add(nextId))
                    {
                        _reachabilityQueue.Add(nextId);
                    }
                }
            }
        }

        private static UnitRole ResolveLeaderRole(RunState run)
        {
            if (run != null && run.PlayerRoster != null)
            {
                for (int i = 0; i < run.PlayerRoster.Count; i++)
                {
                    UnitState u = run.PlayerRoster[i];
                    if (u != null && u.IsAlive) return u.Role;
                }
                if (run.PlayerRoster.Count > 0 && run.PlayerRoster[0] != null)
                {
                    return run.PlayerRoster[0].Role;
                }
            }
            return UnitRole.Guardian;
        }

        private static Color GetRoleAccentColor(UnitRole role)
        {
            switch (role)
            {
                case UnitRole.Guardian: return new Color32(0x33, 0xBF, 0xFF, 255);
                case UnitRole.Vanguard: return new Color32(0x33, 0xD9, 0x8C, 255);
                case UnitRole.Ranger:   return new Color32(0xA6, 0xE6, 0x40, 255);
                case UnitRole.Mage:     return new Color32(0x99, 0x66, 0xF2, 255);
                case UnitRole.Medic:    return new Color32(0x59, 0xF2, 0xA6, 255);
                default:                return UguiThemeFactory.AllyCyan;
            }
        }

        private static string GetNodeTypeDisplayName(CampaignNodeType nodeType)
        {
            switch (nodeType)
            {
                case CampaignNodeType.Combat:      return "Chiến Đấu";
                case CampaignNodeType.EliteCombat: return "Tinh Anh";
                case CampaignNodeType.Recovery:    return "Hồi Phục";
                case CampaignNodeType.Shop:        return "Cửa Hàng";
                case CampaignNodeType.Event:       return "Kho Báu";
                case CampaignNodeType.Boss:        return "Boss";
                default:                           return nodeType.ToString();
            }
        }

        private void BuildSurrenderConfirmModal(RectTransform root)
        {
            RectTransform overlayRt = UguiThemeFactory.CreateRect("SurrenderConfirmModal", root);
            StretchFull(overlayRt, 0f, 0f);
            _surrenderConfirmModalRoot = overlayRt.gameObject;

            UnityEngine.UI.Image dimmer = UguiThemeFactory.CreatePanel(
                "DimmerBackdrop",
                overlayRt,
                new Color(0f, 0f, 0f, 0.78f),
                false);
            dimmer.raycastTarget = true;
            StretchFull(dimmer.rectTransform, 0f, 0f);

            UnityEngine.UI.Image modalCard = UguiThemeFactory.CreateThemedPanel(
                "SurrenderConfirmCard",
                overlayRt,
                UguiThemeFactory.GetModalFrameSprite(),
                Color.white);
            modalCard.raycastTarget = true;
            RectTransform cardRt = modalCard.rectTransform;
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(620f, 300f);
            cardRt.anchoredPosition = Vector2.zero;

            TextMeshProUGUI titleText = UguiThemeFactory.CreateTmpText(
                "SurrenderTitle",
                cardRt,
                "XÁC NHẬN ĐẦU HÀNG",
                26f,
                UguiThemeFactory.EnemyCrimson,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            RectTransform titleRt = titleText.rectTransform;
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.offsetMin = new Vector2(28f, -78f);
            titleRt.offsetMax = new Vector2(-28f, -26f);

            TextMeshProUGUI descText = UguiThemeFactory.CreateTmpText(
                "SurrenderDesc",
                cardRt,
                "Bạn có chắc muốn đầu hàng và kết thúc Run hiện tại?\n\n<color=#FFD144>Crown Shards</color> kiếm được trong Run sẽ được giữ lại và tự động lưu vào bản ghi hiện tại.",
                17.5f,
                UguiThemeFactory.TextPrimary,
                TextAnchor.MiddleCenter,
                FontStyle.Normal);
            descText.richText = true;
            RectTransform descRt = descText.rectTransform;
            descRt.anchorMin = new Vector2(0f, 0f);
            descRt.anchorMax = new Vector2(1f, 1f);
            descRt.offsetMin = new Vector2(36f, 96f);
            descRt.offsetMax = new Vector2(-36f, -86f);

            RectTransform btnRow = UguiThemeFactory.CreateRect("SurrenderButtonsRow", cardRt);
            btnRow.anchorMin = new Vector2(0.5f, 0f);
            btnRow.anchorMax = new Vector2(0.5f, 0f);
            btnRow.pivot = new Vector2(0.5f, 0f);
            btnRow.sizeDelta = new Vector2(520f, 56f);
            btnRow.anchoredPosition = new Vector2(0f, 28f);

            UnityEngine.UI.HorizontalLayoutGroup btnLayout = btnRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            btnLayout.spacing = 24f;
            btnLayout.childAlignment = TextAnchor.MiddleCenter;
            btnLayout.childControlWidth = false;
            btnLayout.childControlHeight = true;
            btnLayout.childForceExpandWidth = false;
            btnLayout.childForceExpandHeight = true;

            _surrenderCancelButton = UguiThemeFactory.CreateThemedButton(
                "SurrenderCancelBtn",
                btnRow,
                "Hủy",
                UguiThemeFactory.GetRivetedWalnutButtonSprite(),
                Color.white,
                18f);
            _surrenderCancelButton.GetComponent<RectTransform>().sizeDelta = new Vector2(210f, 54f);
            _surrenderCancelButton.onClick.AddListener(OnClickCancelSurrender);

            _surrenderConfirmButton = UguiThemeFactory.CreateThemedButton(
                "SurrenderConfirmBtn",
                btnRow,
                "Xác nhận đầu hàng",
                UguiThemeFactory.GetRivetedDangerButtonSprite(),
                Color.white,
                18f);
            _surrenderConfirmButton.GetComponent<RectTransform>().sizeDelta = new Vector2(250f, 54f);
            _surrenderConfirmButton.onClick.AddListener(OnClickConfirmSurrender);

            _surrenderConfirmModalRoot.SetActive(false);
        }

        private void OnClickSurrenderRun()
        {
            PlayClickSfx();
            EnsureReferences();
            if (sandboxController == null || sandboxController.CurrentRun == null || sandboxController.IsAnyModalOpen)
            {
                return;
            }
            CancelPendingTravel();
            HideTooltip();
            if (_surrenderConfirmModalRoot != null)
            {
                _surrenderConfirmModalRoot.SetActive(true);
            }
        }

        private void OnClickCancelSurrender()
        {
            PlayClickSfx();
            if (_surrenderConfirmModalRoot != null)
            {
                _surrenderConfirmModalRoot.SetActive(false);
            }
        }

        private void OnClickConfirmSurrender()
        {
            PlayClickSfx();
            EnsureReferences();
            if (_surrenderConfirmModalRoot != null)
            {
                _surrenderConfirmModalRoot.SetActive(false);
            }
            if (sandboxController == null || sandboxController.CurrentRun == null)
            {
                return;
            }

            sandboxController.SurrenderCurrentRun();
            BattleHudView hudView = FindFirstObjectByType<BattleHudView>();
            if (hudView != null)
            {
                hudView.OpenFinalGameOverModal(isCampaignVictory: false, isSurrender: true);
            }
            else
            {
                sandboxController.ReturnToWarbandHub();
            }
        }

        private void OnClickOpenPolicy()
        {
            PlayClickSfx();
            EnsureReferences();
            modalsView?.OpenPolicyModal(null);
        }

        private void OnClickSaveJson()
        {
            PlayClickSfx();
            EnsureReferences();
            SaveSlotModalView saveModal = FindFirstObjectByType<SaveSlotModalView>();
            if (saveModal != null)
            {
                saveModal.OpenSaveMode();
                return;
            }
            sandboxController?.SaveRunToJson();
        }

        private void OnClickUnlockEndless()
        {
            PlayClickSfx();
            EnsureReferences();
            sandboxController?.UnlockNextEndlessFloor();
            _mapDirty = true;
        }

        private void OnClickOpenSettings()
        {
            EnsureReferences();
            mainMenuAndSettingsView?.OpenSettings();
        }

        private void PlayClickSfx()
        {
            if (sandboxController != null && sandboxController.AudioManager != null)
            {
                sandboxController.AudioManager.PlayUiClick();
            }
        }

        private static void AttachHeaderIcon(UnityEngine.UI.Button button, string key)
        {
            UguiThemeFactory.AttachButtonIcon(button, UiIconCatalog.GetHudButtonIcon(key), 24f, 12f, 12f);
            TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>();
            if (label == null) return;
            label.enableAutoSizing = true;
            label.fontSizeMin = 12f;
            label.fontSizeMax = label.fontSize;
        }

        private static UnityEngine.UI.Button CreateHeaderButton(
            string name,
            Transform parent,
            string label,
            float width,
            Color bgColor,
            Color borderColor)
        {
            UnityEngine.UI.Button btn = UguiThemeFactory.CreateTmpButton(name, parent, label, bgColor, 17f);
            btn.GetComponent<RectTransform>().sizeDelta = new Vector2(width, 50f);
            return btn;
        }

        private static void UnbindButton(UnityEngine.UI.Button button)
        {
            if (button != null)
            {
                button.onClick.RemoveAllListeners();
            }
        }

        private static void StretchFull(RectTransform rt, float horizontalPadding, float verticalPadding)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(horizontalPadding, verticalPadding);
            rt.offsetMax = new Vector2(-horizontalPadding, -verticalPadding);
        }
    }
}
