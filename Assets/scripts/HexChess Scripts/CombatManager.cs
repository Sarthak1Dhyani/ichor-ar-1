using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Resolves all combat — damage application, Tank shockwave push.
/// Called by TurnManager and InputManager.
/// </summary>
public class CombatManager : MonoBehaviour
{
    // ── Singleton ──────────────────────────────────────────────
    public static CombatManager Instance { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    // ───────────────────────────────────────────────────────────
    // Attack execution
    // ───────────────────────────────────────────────────────────

    /// <summary>
    /// Executes an attack from [attacker] in [dirIndex] direction.
    /// Resolves damage on all hit cells per class rules.
    /// Returns list of pieces that were hit.
    /// </summary>
    public List<GamePiece> ExecuteAttack(GamePiece attacker, int dirIndex)
    {
        var hit      = new List<GamePiece>();
        var targets  = attacker.GetAttackTargets(dirIndex);
        var board    = BoardManager.Instance;

        foreach (var cell in targets.targets)
        {
            GamePiece defender = board.GetPieceAt(cell);
            if (defender == null || !defender.IsAlive) continue;

            // Only hit enemies
            if (defender.owner == attacker.owner) continue;

            int damage = PieceData.CalculateDamage(attacker.data, defender.data);
            bool died  = defender.TakeDamage(damage);

            Debug.Log($"[Combat] {attacker.name} hit {defender.name} " +
                      $"for {damage} dmg. HP remaining: {defender.CurrentHP}");

            if (died)
            {
                board.RegisterDeath(defender);
                Debug.Log($"[Combat] {defender.name} eliminated.");
            }

            hit.Add(defender);
        }

        return hit;
    }

    // ───────────────────────────────────────────────────────────
    // Tank shockwave
    // Fires at the start of the Tank's turn automatically.
    // Pushes all enemies within 2 hex radius outward by 1 hex.
    // Push is blocked (silently) if destination is occupied or off-board.
    // Tank is immune to being pushed.
    // ───────────────────────────────────────────────────────────
    public void FireShockwave(GamePiece tank)
    {
        var grid  = HexGrid.Instance;
        var board = BoardManager.Instance;

        // Find all enemy pieces within 2 hex radius
        var cellsInRadius = grid.GetCellsInRange(tank.Cell, 2);

        foreach (var cell in cellsInRadius)
        {
            GamePiece enemy = board.GetPieceAt(cell);
            if (enemy == null || !enemy.IsAlive) continue;
            if (enemy.owner == tank.owner)       continue;

            // Calculate push direction: away from Tank
            Vector3Int pushDir = GetPushDirection(tank.Cell, enemy.Cell);
            if (pushDir == Vector3Int.zero) continue;

            // Find destination: 1 hex further in push direction
            Vector3Int destination = GetPushedCell(enemy.Cell, pushDir);

            // Blocked if off-board or occupied
            if (destination == Vector3Int.back)
            {
                Debug.Log($"[Shockwave] Push on {enemy.name} blocked — off board.");
                continue;
            }
            if (board.IsCellOccupied(destination))
            {
                Debug.Log($"[Shockwave] Push on {enemy.name} blocked — cell occupied.");
                continue;
            }

            // Execute push
            Vector3Int fromCell = enemy.Cell;
            enemy.PlaceOnCell(destination);
            board.RegisterMove(enemy, fromCell, destination);
            Debug.Log($"[Shockwave] {enemy.name} pushed from {fromCell} to {destination}.");
        }
    }

    /// <summary>
    /// Returns all valid attack directions for a piece as highlighted cells.
    /// Used by InputManager to show the player which directions they can attack.
    /// </summary>
    public List<Vector3Int> GetAttackHighlightCells(GamePiece piece, int dirIndex)
    {
        var targets = piece.GetAttackTargets(dirIndex);
        return targets.targets;
    }

    /// <summary>
    /// Returns all possible attack target cells across all 6 directions.
    /// Used to show the full attack reach overlay.
    /// </summary>
    public List<Vector3Int> GetAllAttackTargetCells(GamePiece piece)
    {
        var all = new List<Vector3Int>();
        for (int dir = 0; dir < 6; dir++)
        {
            var targets = piece.GetAttackTargets(dir);
            foreach (var cell in targets.targets)
                if (!all.Contains(cell)) all.Add(cell);
        }
        return all;
    }

    // ───────────────────────────────────────────────────────────
    // Push helpers
    // ───────────────────────────────────────────────────────────

    /// <summary>
    /// Determines push direction by comparing cube coordinates.
    /// Returns the offset direction away from the Tank toward the enemy.
    /// </summary>
    private Vector3Int GetPushDirection(Vector3Int tankCell, Vector3Int enemyCell)
    {
        Vector3Int cubeTank  = HexGrid.OffsetToCube(tankCell);
        Vector3Int cubeEnemy = HexGrid.OffsetToCube(enemyCell);

        // Delta in cube space
        int dx = cubeEnemy.x - cubeTank.x;
        int dy = cubeEnemy.y - cubeTank.y;
        int dz = cubeEnemy.z - cubeTank.z;

        // Normalise to unit cube direction
        int ax = (int)Mathf.Sign(dx);
        int ay = (int)Mathf.Sign(dy);
        int az = (int)Mathf.Sign(dz);

        return new Vector3Int(ax, ay, az); // cube direction
    }

    /// <summary>
    /// Finds the offset cell 1 step from [from] in the given cube direction.
    /// Returns Vector3Int.back if that cell is off the board.
    /// </summary>
    private Vector3Int GetPushedCell(Vector3Int fromOffset, Vector3Int cubeDir)
    {
        // Convert from to cube, step, convert back
        Vector3Int cubeFrom = HexGrid.OffsetToCube(fromOffset);
        Vector3Int cubeDest = cubeFrom + cubeDir;

        // Convert cube back to offset
        Vector3Int offsetDest = CubeToOffset(cubeDest);

        return HexGrid.Instance.IsOnBoard(offsetDest)
            ? offsetDest
            : Vector3Int.back;
    }

    /// <summary>Cube to offset coord conversion (pointed-top).</summary>
    private Vector3Int CubeToOffset(Vector3Int cube)
    {
        int col = cube.x + (cube.z - (cube.z & 1)) / 2;
        int row = cube.z;
        return new Vector3Int(col, row, 0);
    }
}