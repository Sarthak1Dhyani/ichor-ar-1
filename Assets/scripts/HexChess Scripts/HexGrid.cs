using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Foundation system — owns the 10x8 hex board.
/// Pointed-top hex orientation, Unity offset coords, Cell Size 2.
/// Board tiles randomly sampled from grass pool.
/// Capture cluster tiles randomly sampled from marble pool.
/// Highlights use a yellow tint via SetColor — no separate tile needed.
/// </summary>
public class HexGrid : MonoBehaviour
{
    // ── Inspector ──────────────────────────────────────────────
    [Header("References")]
    [SerializeField] private Tilemap boardTilemap;

    [Header("Grass Tile Pool (Board)")]
    [SerializeField] private TileBase grassTile1;
    [SerializeField] private TileBase grassTile2;
    [SerializeField] private TileBase grassTile3;

    [Header("Marble Tile Pool (Capture Points)")]
    [SerializeField] private TileBase marbleTile1;
    [SerializeField] private TileBase marbleTile2;
    [SerializeField] private TileBase marbleTile3;

    [Header("Board Dimensions")]
    public int columns = 10;
    public int rows    = 8;

    // ── Highlight color ────────────────────────────────────────
    private static readonly Color HighlightColor = new Color(1f, 0.92f, 0.016f, 0.6f); // translucent yellow

    // ── Capture Clusters ───────────────────────────────────────
    public static readonly Vector3Int[][] CaptureClusters = new Vector3Int[][]
    {
        new Vector3Int[] // Cluster A — near P1 (bottom-right)
        {
            new Vector3Int(7, 1, 0),
            new Vector3Int(8, 1, 0),
            new Vector3Int(7, 2, 0)
        },
        new Vector3Int[] // Cluster B — center (4 tiles)
        {
            new Vector3Int(4, 3, 0),
            new Vector3Int(5, 3, 0),
            new Vector3Int(4, 4, 0),
            new Vector3Int(5, 4, 0)
        },
        new Vector3Int[] // Cluster C — near P2 (top-left)
        {
            new Vector3Int(2, 6, 0),
            new Vector3Int(1, 6, 0),
            new Vector3Int(2, 5, 0)
        }
    };

    // ── Spawn Positions ────────────────────────────────────────
    // Order: [0]=Tank  [1]=Swordsman  [2]=Archer
    public static readonly Vector3Int[] P1SpawnPositions = new Vector3Int[]
    {
        new Vector3Int(7, 0, 0),
        new Vector3Int(8, 0, 0),
        new Vector3Int(9, 0, 0)
    };

    public static readonly Vector3Int[] P2SpawnPositions = new Vector3Int[]
    {
        new Vector3Int(2, 7, 0),
        new Vector3Int(1, 7, 0),
        new Vector3Int(0, 7, 0)
    };

    // ── Internal state ─────────────────────────────────────────
    private HashSet<Vector3Int>            _boardCells      = new HashSet<Vector3Int>();
    private List<Vector3Int>               _activeHighlights = new List<Vector3Int>();
    private Dictionary<Vector3Int, TileBase> _cellTileMap   = new Dictionary<Vector3Int, TileBase>();

    // ── Tile pools ─────────────────────────────────────────────
    private TileBase[] _grassPool;
    private TileBase[] _marblePool;

    // ── Singleton ──────────────────────────────────────────────
    public static HexGrid Instance { get; private set; }

    // ───────────────────────────────────────────────────────────
    // Unity lifecycle
    // ───────────────────────────────────────────────────────────
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private void Start()
    {
        BuildTilePools();
        PaintBoard();
    }

    // ───────────────────────────────────────────────────────────
    // Tile pool construction
    // ───────────────────────────────────────────────────────────
    private void BuildTilePools()
    {
        _grassPool  = BuildPool(grassTile1,  grassTile2,  grassTile3);
        _marblePool = BuildPool(marbleTile1, marbleTile2, marbleTile3);

        if (_grassPool.Length == 0)
            Debug.LogWarning("[HexGrid] No grass tiles assigned — board will be empty.");
        if (_marblePool.Length == 0)
            Debug.LogWarning("[HexGrid] No marble tiles assigned — capture points will use grass.");
    }

    private TileBase[] BuildPool(TileBase a, TileBase b, TileBase c)
    {
        var pool = new List<TileBase>();
        if (a != null) pool.Add(a);
        if (b != null) pool.Add(b);
        if (c != null) pool.Add(c);
        return pool.ToArray();
    }

    private TileBase RandomFrom(TileBase[] pool)
    {
        if (pool == null || pool.Length == 0) return null;
        return pool[Random.Range(0, pool.Length)];
    }

    // ───────────────────────────────────────────────────────────
    // Board painting
    // ───────────────────────────────────────────────────────────
    private void PaintBoard()
    {
        boardTilemap.ClearAllTiles();
        _boardCells.Clear();
        _cellTileMap.Clear();

        for (int col = 0; col < columns; col++)
        {
            for (int row = 0; row < rows; row++)
            {
                Vector3Int cell = new Vector3Int(col, row, 0);

                TileBase[] pool = IsCaptureTile(cell)
                    ? (_marblePool.Length > 0 ? _marblePool : _grassPool)
                    : _grassPool;

                TileBase tile = RandomFrom(pool);
                if (tile == null) continue;

                boardTilemap.SetTile(cell, tile);
                boardTilemap.SetTileFlags(cell, TileFlags.None);
                boardTilemap.SetColor(cell, Color.white); // default — no tint

                _boardCells.Add(cell);
                _cellTileMap[cell] = tile;
            }
        }

        CenterCamera();
    }

    private bool IsCaptureTile(Vector3Int cell)
    {
        foreach (var cluster in CaptureClusters)
            foreach (var c in cluster)
                if (c == cell) return true;
        return false;
    }

    private void CenterCamera()
    {
        if (Camera.main == null) return;
        Vector3 origin = boardTilemap.GetCellCenterWorld(new Vector3Int(0, 0, 0));
        Vector3 corner = boardTilemap.GetCellCenterWorld(new Vector3Int(columns - 1, rows - 1, 0));
        Vector3 center = (origin + corner) * 0.5f;
        center.z = Camera.main.transform.position.z;
        Camera.main.transform.position = center;
        float boardHeight = Mathf.Abs(corner.y - origin.y);
        Camera.main.orthographicSize = (boardHeight * 0.5f) + 1.5f;
    }

    // ───────────────────────────────────────────────────────────
    // Coordinate helpers
    // ───────────────────────────────────────────────────────────
    public bool IsOnBoard(Vector3Int cell)          => _boardCells.Contains(cell);
    public Vector3Int WorldToCell(Vector3 worldPos) => boardTilemap.WorldToCell(worldPos);
    public Vector3 CellToWorld(Vector3Int cell)     => boardTilemap.GetCellCenterWorld(cell);

    // ───────────────────────────────────────────────────────────
    // Pointed-Top Hex Neighbour Offsets
    // ───────────────────────────────────────────────────────────
    public static Vector3Int[] GetNeighbourOffsets(int row)
    {
        if (row % 2 == 0)
        {
            return new Vector3Int[]
            {
                new Vector3Int( 1,  0, 0), // E   [0]
                new Vector3Int( 0,  1, 0), // NE  [1]
                new Vector3Int(-1,  1, 0), // NW  [2]
                new Vector3Int(-1,  0, 0), // W   [3]
                new Vector3Int(-1, -1, 0), // SW  [4]
                new Vector3Int( 0, -1, 0)  // SE  [5]
            };
        }
        else
        {
            return new Vector3Int[]
            {
                new Vector3Int( 1,  0, 0), // E   [0]
                new Vector3Int( 1,  1, 0), // NE  [1]
                new Vector3Int( 0,  1, 0), // NW  [2]
                new Vector3Int(-1,  0, 0), // W   [3]
                new Vector3Int( 0, -1, 0), // SW  [4]
                new Vector3Int( 1, -1, 0)  // SE  [5]
            };
        }
    }

    public List<Vector3Int> GetNeighbours(Vector3Int cell)
    {
        var result = new List<Vector3Int>();
        foreach (var offset in GetNeighbourOffsets(cell.y))
        {
            Vector3Int neighbour = cell + offset;
            if (IsOnBoard(neighbour)) result.Add(neighbour);
        }
        return result;
    }

    public List<Vector3Int> GetCellsInRange(Vector3Int origin, int range)
    {
        var visited  = new HashSet<Vector3Int> { origin };
        var frontier = new List<Vector3Int> { origin };
        var result   = new List<Vector3Int>();

        for (int step = 0; step < range; step++)
        {
            var next = new List<Vector3Int>();
            foreach (var cell in frontier)
            {
                foreach (var neighbour in GetNeighbours(cell))
                {
                    if (!visited.Contains(neighbour))
                    {
                        visited.Add(neighbour);
                        next.Add(neighbour);
                        result.Add(neighbour);
                    }
                }
            }
            frontier = next;
        }
        return result;
    }

    public Vector3Int GetCellInDirection(Vector3Int origin, int dirIndex, int distance)
    {
        Vector3Int current = origin;
        for (int i = 0; i < distance; i++)
        {
            Vector3Int[] offsets = GetNeighbourOffsets(current.y);
            current = current + offsets[dirIndex];
            if (!IsOnBoard(current)) return Vector3Int.back;
        }
        return current;
    }

    public List<Vector3Int> GetRay(Vector3Int origin, int dirIndex, int maxDistance)
    {
        var ray            = new List<Vector3Int>();
        Vector3Int current = origin;
        for (int i = 0; i < maxDistance; i++)
        {
            Vector3Int[] offsets = GetNeighbourOffsets(current.y);
            current = current + offsets[dirIndex];
            if (!IsOnBoard(current)) break;
            ray.Add(current);
        }
        return ray;
    }

    // ───────────────────────────────────────────────────────────
    // Hex distance
    // ───────────────────────────────────────────────────────────
    public static int HexDistance(Vector3Int a, Vector3Int b)
    {
        Vector3Int ca = OffsetToCube(a);
        Vector3Int cb = OffsetToCube(b);
        return Mathf.Max(
            Mathf.Abs(ca.x - cb.x),
            Mathf.Abs(ca.y - cb.y),
            Mathf.Abs(ca.z - cb.z)
        );
    }

    public static Vector3Int OffsetToCube(Vector3Int offset)
    {
        int x = offset.x - (offset.y - (offset.y & 1)) / 2;
        int z = offset.y;
        int y = -x - z;
        return new Vector3Int(x, y, z);
    }

    // ───────────────────────────────────────────────────────────
    // Capture cluster helpers
    // ───────────────────────────────────────────────────────────
    public bool IsInCluster(Vector3Int cell, int clusterIndex)
    {
        foreach (var c in CaptureClusters[clusterIndex])
            if (c == cell) return true;
        return false;
    }

    public int GetClusterIndex(Vector3Int cell)
    {
        for (int i = 0; i < CaptureClusters.Length; i++)
            if (IsInCluster(cell, i)) return i;
        return -1;
    }

    // ───────────────────────────────────────────────────────────
    // Highlight helpers — tint only, no tile swap
    // ───────────────────────────────────────────────────────────

    /// <summary>Applies a translucent yellow tint to highlight cells.</summary>
    public void ShowHighlights(List<Vector3Int> cells)
    {
        ClearHighlights();
        foreach (var cell in cells)
        {
            boardTilemap.SetColor(cell, HighlightColor);
            _activeHighlights.Add(cell);
        }
    }

    /// <summary>Restores all highlighted cells to their original white tint.</summary>
    public void ClearHighlights()
    {
        foreach (var cell in _activeHighlights)
            boardTilemap.SetColor(cell, Color.white);
        _activeHighlights.Clear();
    }
}