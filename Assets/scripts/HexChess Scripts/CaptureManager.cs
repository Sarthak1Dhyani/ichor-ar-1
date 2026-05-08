using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Evaluates capture cluster ownership and awards points at the end of every turn.
/// 1 point per owned cluster per turn. Points are banked and never reset.
/// </summary>
public class CaptureManager : MonoBehaviour
{
    // ── Singleton ──────────────────────────────────────────────
    public static CaptureManager Instance { get; private set; }

    // ── Cluster ownership ──────────────────────────────────────
    private PlayerOwner[] _clusterOwners = new PlayerOwner[]
    {
        PlayerOwner.None,
        PlayerOwner.None,
        PlayerOwner.None
    };

    // ── Scores ─────────────────────────────────────────────────
    private int _p1Score = 0;
    private int _p2Score = 0;

    public int P1Score => _p1Score;
    public int P2Score => _p2Score;

    public const int ScoreToWin = 10;

    public PlayerOwner[] ClusterOwners => _clusterOwners;

    // ── Events ─────────────────────────────────────────────────
    public UnityEvent<int, PlayerOwner> OnClusterOwnerChanged
        = new UnityEvent<int, PlayerOwner>();

    // Fires after points are awarded each turn — UI listens to update score display
    public UnityEvent<int, int> OnScoreUpdated
        = new UnityEvent<int, int>(); // (p1Score, p2Score)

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
        // Step 1: resolve ownership for all clusters
        for (int i = 0; i < HexGrid.CaptureClusters.Length; i++)
            EvaluateCluster(i);

        // Step 2: award points based on current ownership
        AwardPoints();
    }

    private void EvaluateCluster(int clusterIndex)
    {
        var board = BoardManager.Instance;

        int p1Count      = board.CountPiecesOnCluster(PlayerOwner.Player1, clusterIndex);
        int p2Count      = board.CountPiecesOnCluster(PlayerOwner.Player2, clusterIndex);
        PlayerOwner current = _clusterOwners[clusterIndex];
        PlayerOwner newOwner = ResolveOwnership(p1Count, p2Count, current);

        if (newOwner != current)
        {
            _clusterOwners[clusterIndex] = newOwner;
            OnClusterOwnerChanged.Invoke(clusterIndex, newOwner);
            Debug.Log($"[Capture] Cluster {(char)('A' + clusterIndex)} " +
                      $"→ {newOwner}.");
        }
    }

    private void AwardPoints()
    {
        foreach (var owner in _clusterOwners)
        {
            if (owner == PlayerOwner.Player1) _p1Score++;
            else if (owner == PlayerOwner.Player2) _p2Score++;
        }

        Debug.Log($"[Capture] Scores — P1: {_p1Score}  P2: {_p2Score}");
        OnScoreUpdated.Invoke(_p1Score, _p2Score);
    }

    // ───────────────────────────────────────────────────────────
    // Ownership resolution
    // ───────────────────────────────────────────────────────────
    private PlayerOwner ResolveOwnership(int p1, int p2, PlayerOwner current)
    {
        if (p1 == 0 && p2 == 0) return PlayerOwner.None;
        if (p1 > p2)             return PlayerOwner.Player1;
        if (p2 > p1)             return PlayerOwner.Player2;
        return current; // tie — stays with current owner
    }

    // ───────────────────────────────────────────────────────────
    // Queries
    // ───────────────────────────────────────────────────────────
    public PlayerOwner GetClusterOwner(int clusterIndex)
        => _clusterOwners[clusterIndex];

    public int GetScore(PlayerOwner owner)
        => owner == PlayerOwner.Player1 ? _p1Score : _p2Score;

    /// <summary>
    /// True if one player owns all 3 clusters — Dominion win.
    /// </summary>
    public bool CheckDominion(out PlayerOwner winner)
    {
        PlayerOwner first = _clusterOwners[0];
        if (first == PlayerOwner.None) { winner = PlayerOwner.None; return false; }

        foreach (var owner in _clusterOwners)
        {
            if (owner != first) { winner = PlayerOwner.None; return false; }
        }

        winner = first;
        return true;
    }

    /// <summary>
    /// True if either player has reached ScoreToWin points.
    /// Returns the winner via out param.
    /// </summary>
    public bool CheckScoreWin(out PlayerOwner winner)
    {
        if (_p1Score >= ScoreToWin) { winner = PlayerOwner.Player1; return true; }
        if (_p2Score >= ScoreToWin) { winner = PlayerOwner.Player2; return true; }
        winner = PlayerOwner.None;
        return false;
    }
}