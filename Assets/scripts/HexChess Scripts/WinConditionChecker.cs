using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Checks all three win conditions at the end of every turn.
/// Priority order:
///   1. Annihilation — all enemy pieces eliminated
///   2. Dominion     — all 3 clusters held simultaneously
///   3. Score        — first to 10 points
/// </summary>
public class WinConditionChecker : MonoBehaviour
{
    // ── Singleton ──────────────────────────────────────────────
    public static WinConditionChecker Instance { get; private set; }

    // Stores how the game was won — read by win screen UI
    public WinCondition LastWinCondition { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    /// <summary>
    /// Runs all three win condition checks in priority order.
    /// Returns the winning PlayerOwner, or None if game continues.
    /// </summary>
    public PlayerOwner Check()
    {
        var board   = BoardManager.Instance;
        var capture = CaptureManager.Instance;

        // ── 1. Annihilation ────────────────────────────────────
        bool p1Alive = board.GetAlivePieces(PlayerOwner.Player1).Count > 0;
        bool p2Alive = board.GetAlivePieces(PlayerOwner.Player2).Count > 0;

        if (!p1Alive)
        {
            LastWinCondition = WinCondition.Annihilation;
            Debug.Log("[WinCheck] Annihilation — Player 2 wins!");
            return PlayerOwner.Player2;
        }
        if (!p2Alive)
        {
            LastWinCondition = WinCondition.Annihilation;
            Debug.Log("[WinCheck] Annihilation — Player 1 wins!");
            return PlayerOwner.Player1;
        }

        // ── 2. Dominion ────────────────────────────────────────
        if (capture.CheckDominion(out PlayerOwner domWinner))
        {
            LastWinCondition = WinCondition.Dominion;
            Debug.Log($"[WinCheck] Dominion — {domWinner} wins!");
            return domWinner;
        }

        // ── 3. Score ───────────────────────────────────────────
        if (capture.CheckScoreWin(out PlayerOwner scoreWinner))
        {
            LastWinCondition = WinCondition.Score;
            Debug.Log($"[WinCheck] Score victory — {scoreWinner} wins " +
                      $"with {capture.GetScore(scoreWinner)} points!");
            return scoreWinner;
        }

        return PlayerOwner.None;
    }
}

/// <summary>
/// How the game was won — used by the win screen to display the right message.
/// </summary>
public enum WinCondition
{
    Annihilation,  // all enemy pieces eliminated
    Dominion,      // all 3 clusters held simultaneously
    Score          // first to 10 points
}