using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Spawns all 6 pieces onto the board at game start.
/// Owns the authoritative piece registry — every other system
/// queries BoardManager to find pieces by cell, by owner, or by index.
/// </summary>
public class BoardManager : MonoBehaviour
{
    // ── Inspector ──────────────────────────────────────────────
    [Header("Piece Prefab")]
    [SerializeField] private GamePiece piecePrefab;

    [Header("PieceData Assets")]
    [SerializeField] private PieceData tankData;
    [SerializeField] private PieceData swordsmanData;
    [SerializeField] private PieceData archerData;

    // ── Singleton ──────────────────────────────────────────────
    public static BoardManager Instance { get; private set; }

    // ── Registry ───────────────────────────────────────────────
    // All 6 live pieces. Index 0-2 = P1 (Tank/Sword/Archer),
    //                    Index 3-5 = P2 (Tank/Sword/Archer)
    private List<GamePiece> _allPieces = new List<GamePiece>();

    // Fast cell lookup — key: board cell, value: piece on that cell
    private Dictionary<Vector3Int, GamePiece> _cellOccupancy
        = new Dictionary<Vector3Int, GamePiece>();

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
        SpawnAllPieces();
    }

    // ───────────────────────────────────────────────────────────
    // Spawning
    // ───────────────────────────────────────────────────────────

    private void SpawnAllPieces()
    {
        _allPieces.Clear();
        _cellOccupancy.Clear();

        // Class order matches spawn slot order: [0]=Tank [1]=Swordsman [2]=Archer
        PieceData[] classOrder = new PieceData[] { tankData, swordsmanData, archerData };

        // Spawn P1 pieces at bottom-right spawn positions
        for (int i = 0; i < 3; i++)
        {
            SpawnPiece(classOrder[i], PlayerOwner.Player1, i,
                       HexGrid.P1SpawnPositions[i]);
        }

        // Spawn P2 pieces at top-left spawn positions
        for (int i = 0; i < 3; i++)
        {
            SpawnPiece(classOrder[i], PlayerOwner.Player2, i,
                       HexGrid.P2SpawnPositions[i]);
        }
    }

    private void SpawnPiece(PieceData data, PlayerOwner owner,
                            int index, Vector3Int cell)
    {
        GamePiece piece = Instantiate(piecePrefab, Vector3.zero, Quaternion.identity);
        piece.name = $"{owner}_{data.pieceClass}";
        piece.Initialise(data, owner, index, cell);

        _allPieces.Add(piece);
        _cellOccupancy[cell] = piece;
    }

    // ───────────────────────────────────────────────────────────
    // Registry — movement updates
    // ───────────────────────────────────────────────────────────

    /// <summary>
    /// Updates the occupancy map when a piece moves.
    /// Call this AFTER calling piece.PlaceOnCell().
    /// </summary>
    public void RegisterMove(GamePiece piece, Vector3Int fromCell, Vector3Int toCell)
    {
        if (_cellOccupancy.ContainsKey(fromCell) && _cellOccupancy[fromCell] == piece)
            _cellOccupancy.Remove(fromCell);

        _cellOccupancy[toCell] = piece;
    }

    /// <summary>
    /// Removes a piece from the occupancy map when it dies.
    /// </summary>
    public void RegisterDeath(GamePiece piece)
    {
        if (_cellOccupancy.ContainsKey(piece.Cell) &&
            _cellOccupancy[piece.Cell] == piece)
        {
            _cellOccupancy.Remove(piece.Cell);
        }
        // Note: piece stays in _allPieces but IsAlive = false
        // so alive-only queries filter it out
    }

    // ───────────────────────────────────────────────────────────
    // Registry — queries
    // ───────────────────────────────────────────────────────────

    /// <summary>Returns the piece on a given cell, or null if empty.</summary>
    public GamePiece GetPieceAt(Vector3Int cell)
    {
        _cellOccupancy.TryGetValue(cell, out GamePiece piece);
        return piece;
    }

    /// <summary>True if a cell has any piece on it (friend or foe).</summary>
    public bool IsCellOccupied(Vector3Int cell) => _cellOccupancy.ContainsKey(cell);

    /// <summary>True if a cell is occupied by an enemy of [asker].</summary>
    public bool IsEnemyAt(Vector3Int cell, PlayerOwner asker)
    {
        var piece = GetPieceAt(cell);
        return piece != null && piece.IsAlive && piece.owner != asker;
    }

    /// <summary>True if a cell is occupied by a friendly piece of [asker].</summary>
    public bool IsFriendlyAt(Vector3Int cell, PlayerOwner asker)
    {
        var piece = GetPieceAt(cell);
        return piece != null && piece.IsAlive && piece.owner == asker;
    }

    /// <summary>Returns all alive pieces belonging to a player.</summary>
    public List<GamePiece> GetAlivePieces(PlayerOwner owner)
    {
        var result = new List<GamePiece>();
        foreach (var p in _allPieces)
            if (p.IsAlive && p.owner == owner) result.Add(p);
        return result;
    }

    /// <summary>Returns all alive pieces on the board.</summary>
    public List<GamePiece> GetAllAlivePieces()
    {
        var result = new List<GamePiece>();
        foreach (var p in _allPieces)
            if (p.IsAlive) result.Add(p);
        return result;
    }

    /// <summary>
    /// Returns how many pieces of [owner] are currently
    /// on cells belonging to a specific capture cluster.
    /// </summary>
    public int CountPiecesOnCluster(PlayerOwner owner, int clusterIndex)
    {
        int count = 0;
        foreach (var cell in HexGrid.CaptureClusters[clusterIndex])
        {
            var piece = GetPieceAt(cell);
            if (piece != null && piece.IsAlive && piece.owner == owner)
                count++;
        }
        return count;
    }

    // ───────────────────────────────────────────────────────────
    // Movement validation
    // Called by InputManager / TurnManager before committing a move.
    // ───────────────────────────────────────────────────────────

    /// <summary>
    /// Returns all cells a piece can legally move to.
    /// Rules:
    ///   - BFS up to piece.data.movement steps
    ///   - Cannot land on an enemy-occupied cell
    ///   - Cannot land on a friendly-occupied cell
    ///   - Can pass through friendly cells but not enemy cells
    /// </summary>
    public List<Vector3Int> GetValidMoveTargets(GamePiece piece)
    {
        var grid      = HexGrid.Instance;
        var valid     = new List<Vector3Int>();
        var visited   = new HashSet<Vector3Int> { piece.Cell };
        var frontier  = new List<Vector3Int> { piece.Cell };

        for (int step = 0; step < piece.data.movement; step++)
        {
            var next = new List<Vector3Int>();
            foreach (var cell in frontier)
            {
                foreach (var neighbour in grid.GetNeighbours(cell))
                {
                    if (visited.Contains(neighbour)) continue;
                    visited.Add(neighbour);

                    // Cannot pass through OR land on enemy cells
                    if (IsEnemyAt(neighbour, piece.owner)) continue;

                    next.Add(neighbour);

                    // Can pass through friendly cells but cannot land on them
                    if (!IsFriendlyAt(neighbour, piece.owner))
                        valid.Add(neighbour);
                }
            }
            frontier = next;
        }

        return valid;
    }
}