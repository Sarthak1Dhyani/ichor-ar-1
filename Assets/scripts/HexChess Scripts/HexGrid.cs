using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Foundation system — owns the 10x8 hex board.
/// Pointed-top hex orientation, Unity offset coords, Cell Size 2.
/// Full 180-degree rotational symmetry around board center (4.5, 3.5).
/// </summary>
public class HexGrid : MonoBehaviour
{
    // ── Inspector ──────────────────────────────────────────────
    [Header("References")]
    [SerializeField] private Tilemap boardTilemap;
    [SerializeField] private TileBase hexTile;

    [Header("Board Dimensions")]
    public int columns = 10;
    public int rows    = 8;

    [Header("Tile Tint Colors")]
    [SerializeField] private Color colorDefault   = Color.white;
    [SerializeField] private Color colorCaptureA  = new Color(0.30f, 0.80f, 0.30f, 1f); // green  — near P1
    [SerializeField] private Color colorCaptureB  = new Color(0.90f, 0.65f, 0.10f, 1f); // orange — center
    [SerializeField] private Color colorCaptureC  = new Color(0.10f, 0.75f, 0.75f, 1f); // teal   — near P2
    [SerializeField] private Color colorHighlight = new Color(1.00f, 0.95f, 0.20f, 1f); // yellow — selection

    // ── Capture Clusters ───────────────────────────────────────
    // Board center: (4.5, 3.5)  Mirror rule: (9-col, 7-row)
    //
    // Cluster A — near P1 spawn (bottom-right)
    //   (7,1)(8,1)(7,2)
    // Cluster B — dead center (4-tile diamond, self-symmetric)
    //   (4,3)(5,3)(4,4)(5,4)
    // Cluster C — near P2 spawn (top-left), mirror of A
    //   (2,6)(1,6)(2,5)  ← verified: mirror of (7,1)(8,1)(7,2)
    //
    public static readonly Vector3Int[][] CaptureClusters = new Vector3Int[][]
    {
        new Vector3Int[] // Cluster A — near P1 (bottom-right)
        {
            new Vector3Int(7, 1, 0),
            new Vector3Int(8, 1, 0),
            new Vector3Int(7, 2, 0)
        },
        new Vector3Int[] // Cluster B — center (4 tiles, self-symmetric)
        {
            new Vector3Int(4, 3, 0),
            new Vector3Int(5, 3, 0),
            new Vector3Int(4, 4, 0),
            new Vector3Int(5, 4, 0)
        },
        new Vector3Int[] // Cluster C — near P2 (top-left), mirror of A
        {
            new Vector3Int(2, 6, 0),
            new Vector3Int(1, 6, 0),
            new Vector3Int(2, 5, 0)
        }
    };

    // ── Spawn Positions ────────────────────────────────────────
    // P1 bottom-right: cols 7,8,9 on row 0
    // P2 top-left:     cols 0,1,2 on row 7  (mirror: 9-col, 7-row)
    // Order: [0]=Tank  [1]=Swordsman  [2]=Archer
    public static readonly Vector3Int[] P1SpawnPositions = new Vector3Int[]
    {
        new Vector3Int(7, 0, 0), // Tank
        new Vector3Int(8, 0, 0), // Swordsman
        new Vector3Int(9, 0, 0)  // Archer
    };

    public static readonly Vector3Int[] P2SpawnPositions = new Vector3Int[]
    {
        new Vector3Int(2, 7, 0), // Tank
        new Vector3Int(1, 7, 0), // Swordsman
        new Vector3Int(0, 7, 0)  // Archer
    };

    // ── Internal state ─────────────────────────────────────────
    private HashSet<Vector3Int> _boardCells      = new HashSet<Vector3Int>();
    private List<Vector3Int>    _activeHighlights = new List<Vector3Int>();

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
        PaintBoard();
    }

    // ───────────────────────────────────────────────────────────
    // Board painting
    // ───────────────────────────────────────────────────────────
    private void PaintBoard()
    {
        boardTilemap.ClearAllTiles();
        _boardCells.Clear();

        for (int col = 0; col < columns; col++)
        {
            for (int row = 0; row < rows; row++)
            {
                Vector3Int cell = new Vector3Int(col, row, 0);
                boardTilemap.SetTile(cell, hexTile);
                boardTilemap.SetTileFlags(cell, TileFlags.None);
                boardTilemap.SetColor(cell, GetCellColor(cell));
                _boardCells.Add(cell);
            }
        }

        CenterCamera();
    }

    private Color GetCellColor(Vector3Int cell)
    {
        if (IsInCluster(cell, 0)) return colorCaptureA;
        if (IsInCluster(cell, 1)) return colorCaptureB;
        if (IsInCluster(cell, 2)) return colorCaptureC;
        return colorDefault;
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
    // Odd rows shift RIGHT by half a cell.
    //
    // Even row:                    Odd row:
    //   NW(-1,+1) NE(0,+1)          NW(0,+1) NE(+1,+1)
    //   W (-1, 0) E (+1, 0)         W (-1, 0) E (+1, 0)
    //   SW(-1,-1) SE(0,-1)          SW(0,-1) SE(+1,-1)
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

    /// <summary>Returns all valid on-board neighbours of a cell.</summary>
    public List<Vector3Int> GetNeighbours(Vector3Int cell)
    {
        var result = new List<Vector3Int>();
        foreach (var offset in GetNeighbourOffsets(cell.y))
        {
            Vector3Int neighbour = cell + offset;
            if (IsOnBoard(neighbour))
                result.Add(neighbour);
        }
        return result;
    }

    /// <summary>
    /// BFS flood-fill — all cells reachable within [range] steps.
    /// Does not account for occupancy; caller filters.
    /// </summary>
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

    /// <summary>
    /// Walks [distance] steps from origin in direction [dirIndex] (0-5).
    /// Directions: E[0] NE[1] NW[2] W[3] SW[4] SE[5]
    /// Returns Vector3Int.back if path leaves the board.
    /// </summary>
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

    /// <summary>
    /// Returns all cells along a ray up to maxDistance steps.
    /// Stops at board edge. Used for Swordsman strike and Archer targeting.
    /// </summary>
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
    // Hex distance via cube coordinates
    // Pointed-top offset → cube:
    //   x = col - (row - (row & 1)) / 2
    //   z = row,  y = -x - z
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

    /// <summary>Returns cluster index (0/1/2) or -1 if not a capture cell.</summary>
    public int GetClusterIndex(Vector3Int cell)
    {
        for (int i = 0; i < CaptureClusters.Length; i++)
            if (IsInCluster(cell, i)) return i;
        return -1;
    }

    // ───────────────────────────────────────────────────────────
    // Highlight helpers
    // ───────────────────────────────────────────────────────────
    public void ShowHighlights(List<Vector3Int> cells)
    {
        ClearHighlights();
        foreach (var cell in cells)
        {
            boardTilemap.SetColor(cell, colorHighlight);
            _activeHighlights.Add(cell);
        }
    }

    public void ClearHighlights()
    {
        foreach (var cell in _activeHighlights)
            boardTilemap.SetColor(cell, GetCellColor(cell));
        _activeHighlights.Clear();
    }
}