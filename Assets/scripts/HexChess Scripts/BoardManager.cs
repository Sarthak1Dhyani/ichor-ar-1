using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Spawns all 6 pieces onto the board at game start.
/// Owns the authoritative piece registry.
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
    private List<GamePiece> _allPieces = new List<GamePiece>();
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

        PieceData[] classOrder = new PieceData[] { tankData, swordsmanData, archerData };

        for (int i = 0; i < 3; i++)
            SpawnPiece(classOrder[i], PlayerOwner.Player1, i, HexGrid.P1SpawnPositions[i]);

        for (int i = 0; i < 3; i++)
            SpawnPiece(classOrder[i], PlayerOwner.Player2, i, HexGrid.P2SpawnPositions[i]);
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
    public void RegisterMove(GamePiece piece, Vector3Int fromCell, Vector3Int toCell)
    {
        if (_cellOccupancy.ContainsKey(fromCell) && _cellOccupancy[fromCell] == piece)
            _cellOccupancy.Remove(fromCell);
        _cellOccupancy[toCell] = piece;
    }

    public void RegisterDeath(GamePiece piece)
    {
        if (_cellOccupancy.ContainsKey(piece.Cell) &&
            _cellOccupancy[piece.Cell] == piece)
            _cellOccupancy.Remove(piece.Cell);
    }

    // ───────────────────────────────────────────────────────────
    // Registry — queries
    // ───────────────────────────────────────────────────────────
    public GamePiece GetPiece(PlayerOwner owner, int pieceIndex)
    {
        foreach (var p in _allPieces)
        {
            if (p.owner == owner && p.pieceIndex == pieceIndex)
                return p;
        }
        return null;
    }

    public GamePiece GetPieceAt(Vector3Int cell)
    {
        _cellOccupancy.TryGetValue(cell, out GamePiece piece);
        return piece;
    }

    public bool IsCellOccupied(Vector3Int cell) => _cellOccupancy.ContainsKey(cell);

    public bool IsEnemyAt(Vector3Int cell, PlayerOwner asker)
    {
        var piece = GetPieceAt(cell);
        return piece != null && piece.IsAlive && piece.owner != asker;
    }

    public bool IsFriendlyAt(Vector3Int cell, PlayerOwner asker)
    {
        var piece = GetPieceAt(cell);
        return piece != null && piece.IsAlive && piece.owner == asker;
    }

    public List<GamePiece> GetAlivePieces(PlayerOwner owner)
    {
        var result = new List<GamePiece>();
        foreach (var p in _allPieces)
            if (p.IsAlive && p.owner == owner) result.Add(p);
        return result;
    }

    public List<GamePiece> GetAllAlivePieces()
    {
        var result = new List<GamePiece>();
        foreach (var p in _allPieces)
            if (p.IsAlive) result.Add(p);
        return result;
    }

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
    // ───────────────────────────────────────────────────────────
    public List<Vector3Int> GetValidMoveTargets(GamePiece piece)
    {
        var grid     = HexGrid.Instance;
        var valid    = new List<Vector3Int>();
        var visited  = new HashSet<Vector3Int> { piece.Cell };
        var frontier = new List<Vector3Int> { piece.Cell };

        for (int step = 0; step < piece.data.movement; step++)
        {
            var next = new List<Vector3Int>();
            foreach (var cell in frontier)
            {
                foreach (var neighbour in grid.GetNeighbours(cell))
                {
                    if (visited.Contains(neighbour)) continue;
                    visited.Add(neighbour);
                    if (IsEnemyAt(neighbour, piece.owner)) continue;
                    next.Add(neighbour);
                    if (!IsFriendlyAt(neighbour, piece.owner))
                        valid.Add(neighbour);
                }
            }
            frontier = next;
        }
        return valid;
    }
}