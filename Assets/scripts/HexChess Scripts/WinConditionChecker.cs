using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Checks both win conditions at the end of every turn.
/// Called by TurnManager after CaptureManager has evaluated clusters.
/// </summary>
public class WinConditionChecker : MonoBehaviour
{
    // ── Singleton ──────────────────────────────────────────────
    public static WinConditionChecker Instance { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    /// <summary>
    /// Runs both win condition checks.
    /// Returns the winning player, or PlayerOwner.None if game continues.
    /// </summary>
    public PlayerOwner Check()
    {
        // ── Annihilation ───────────────────────────────────────
        // Check if either player has no pieces left
        var board = BoardManager.Instance;

        bool p1Alive = board.GetAlivePieces(PlayerOwner.Player1).Count > 0;
        bool p2Alive = board.GetAlivePieces(PlayerOwner.Player2).Count > 0;

        if (!p1Alive)
        {
            Debug.Log("[WinCheck] Annihilation — Player 2 wins!");
            return PlayerOwner.Player2;
        }
        if (!p2Alive)
        {
            Debug.Log("[WinCheck] Annihilation — Player 1 wins!");
            return PlayerOwner.Player1;
        }

        // ── Dominion ───────────────────────────────────────────
        // Check if one player holds all 3 clusters
        if (CaptureManager.Instance.CheckDominion(out PlayerOwner domWinner))
        {
            Debug.Log($"[WinCheck] Dominion — {domWinner} wins!");
            return domWinner;
        }

        return PlayerOwner.None;
    }
}