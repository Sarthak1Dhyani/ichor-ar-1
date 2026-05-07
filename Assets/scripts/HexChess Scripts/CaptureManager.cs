using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Evaluates capture cluster ownership at the end of every turn.
/// Applies majority rule per cluster, handles ties, and broadcasts changes.
/// </summary>
public class CaptureManager : MonoBehaviour
{
    // ── Singleton ──────────────────────────────────────────────
    public static CaptureManager Instance { get; private set; }

    // ── State ──────────────────────────────────────────────────
    // Current owner of each cluster: index 0=A, 1=B, 2=C
    private PlayerOwner[] _clusterOwners = new PlayerOwner[]
    {
        PlayerOwner.None,
        PlayerOwner.None,
        PlayerOwner.None
    };

    public PlayerOwner[] ClusterOwners => _clusterOwners;

    // ── Events ─────────────────────────────────────────────────
    // Fires when any cluster changes ownership
    public UnityEvent<int, PlayerOwner> OnClusterOwnerChanged
        = new UnityEvent<int, PlayerOwner>();

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    // ───────────────────────────────────────────────────────────
    // Evaluation — called by TurnManager at end of every turn
    // ───────────────────────────────────────────────────────────

    public void EvaluateAllClusters()
    {
        for (int i = 0; i < HexGrid.CaptureClusters.Length; i++)
            EvaluateCluster(i);
    }

    private void EvaluateCluster(int clusterIndex)
    {
        var board = BoardManager.Instance;

        int p1Count = board.CountPiecesOnCluster(PlayerOwner.Player1, clusterIndex);
        int p2Count = board.CountPiecesOnCluster(PlayerOwner.Player2, clusterIndex);

        PlayerOwner currentOwner = _clusterOwners[clusterIndex];
        PlayerOwner newOwner     = ResolveOwnership(p1Count, p2Count, currentOwner);

        if (newOwner != currentOwner)
        {
            _clusterOwners[clusterIndex] = newOwner;
            OnClusterOwnerChanged.Invoke(clusterIndex, newOwner);
            Debug.Log($"[Capture] Cluster {(char)('A' + clusterIndex)} " +
                      $"ownership changed to {newOwner}.");
        }
    }

    /// <summary>
    /// Resolves cluster ownership from piece counts.
    ///
    /// Rules (apply to both 3-hex and 4-hex clusters):
    ///   0v0           → Neutral
    ///   Xv0 or 0vX    → that player owns
    ///   majority wins → majority player owns
    ///   tie (1v1,2v2) → stays with current owner
    /// </summary>
    private PlayerOwner ResolveOwnership(int p1, int p2, PlayerOwner current)
    {
        // No pieces on cluster → always neutral
        if (p1 == 0 && p2 == 0)
            return PlayerOwner.None;

        // Clear majority
        if (p1 > p2) return PlayerOwner.Player1;
        if (p2 > p1) return PlayerOwner.Player2;

        // Tie — stays with current owner (could be None if never claimed)
        return current;
    }

    // ───────────────────────────────────────────────────────────
    // Queries
    // ───────────────────────────────────────────────────────────

    public PlayerOwner GetClusterOwner(int clusterIndex)
        => _clusterOwners[clusterIndex];

    /// <summary>
    /// True if one player owns all 3 clusters simultaneously.
    /// Used by WinConditionChecker for Dominion win.
    /// </summary>
    public bool CheckDominion(out PlayerOwner winner)
    {
        PlayerOwner first = _clusterOwners[0];
        if (first == PlayerOwner.None)
        {
            winner = PlayerOwner.None;
            return false;
        }

        foreach (var owner in _clusterOwners)
        {
            if (owner != first)
            {
                winner = PlayerOwner.None;
                return false;
            }
        }

        winner = first;
        return true;
    }
}
