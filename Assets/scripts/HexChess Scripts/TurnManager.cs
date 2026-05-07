using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Owns the turn loop.
/// Sequence per turn:
///   1. BeginTurn fires → Tank shockwave auto-fires if active player has a Tank
///   2. Player selects one of their pieces
///   3. Optional move
///   4. Optional attack
///   5. End turn → CaptureManager evaluates clusters
///   6. WinConditionChecker runs
///   7. Pass to opponent
/// </summary>
public class TurnManager : MonoBehaviour
{
    // ── Singleton ──────────────────────────────────────────────
    public static TurnManager Instance { get; private set; }

    // ── State ──────────────────────────────────────────────────
    public PlayerOwner  ActivePlayer  { get; private set; }
    public int          TurnNumber    { get; private set; }
    public GamePiece    SelectedPiece { get; private set; }
    public TurnPhase    CurrentPhase  { get; private set; }

    // ── Events ─────────────────────────────────────────────────
    public UnityEvent<PlayerOwner> OnTurnStarted    = new UnityEvent<PlayerOwner>();
    public UnityEvent<GamePiece>   OnPieceSelected  = new UnityEvent<GamePiece>();
    public UnityEvent<GamePiece>   OnPieceDeselected= new UnityEvent<GamePiece>();
    public UnityEvent              OnTurnEnded      = new UnityEvent();
    public UnityEvent<PlayerOwner> OnGameOver       = new UnityEvent<PlayerOwner>();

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
        Debug.Log("[TurnManager] Start() called.");
		StartGame();
    }

    // ───────────────────────────────────────────────────────────
    // Game start
    // ───────────────────────────────────────────────────────────
    private void StartGame()
    {
        TurnNumber   = 1;
        ActivePlayer = PlayerOwner.Player1;
        CurrentPhase = TurnPhase.SelectPiece;
        BeginTurn();
    }

    // ───────────────────────────────────────────────────────────
    // Turn flow
    // ───────────────────────────────────────────────────────────
    private void BeginTurn()
    {
        SelectedPiece = null;
        CurrentPhase  = TurnPhase.SelectPiece;

        // ── Auto-fire Tank shockwave at turn start ─────────────
        // Find the active player's Tank (pieceIndex 0 = Tank).
        // If alive, fire shockwave before any player input.
        GamePiece tank = GetActiveTank();
        if (tank != null)
        {
            Debug.Log($"[TurnManager] Tank shockwave fires at start of {ActivePlayer}'s turn.");
            CombatManager.Instance.FireShockwave(tank);
        }

        OnTurnStarted.Invoke(ActivePlayer);
        Debug.Log($"[TurnManager] Turn {TurnNumber} — {ActivePlayer}'s turn begins.");
    }

    /// <summary>
    /// Finds the active player's Tank piece if it is alive.
    /// Tank is always pieceIndex 0.
    /// </summary>
    private GamePiece GetActiveTank()
    {
        var alivePieces = BoardManager.Instance.GetAlivePieces(ActivePlayer);
        foreach (var p in alivePieces)
            if (p.PieceClass == PieceClass.Tank) return p;
        return null; // Tank is dead — no shockwave
    }

    // ───────────────────────────────────────────────────────────
    // Piece selection
    // ───────────────────────────────────────────────────────────

    /// <summary>
    /// Called by InputManager when the player clicks one of their pieces.
    /// No shockwave here — that already fired at turn start.
    /// </summary>
    public bool TrySelectPiece(GamePiece piece)
    {
        if (CurrentPhase != TurnPhase.SelectPiece &&
            CurrentPhase != TurnPhase.PieceSelected) return false;

        if (piece == null || !piece.IsAlive)  return false;
        if (piece.owner != ActivePlayer)      return false;

        // Deselect previous if any
        if (SelectedPiece != null)
        {
            SelectedPiece.SetSelected(false);
            OnPieceDeselected.Invoke(SelectedPiece);
            HexGrid.Instance.ClearHighlights();
        }

        SelectedPiece = piece;
        SelectedPiece.SetSelected(true);
        SelectedPiece.ResetTurnState();
        CurrentPhase = TurnPhase.PieceSelected;

        OnPieceSelected.Invoke(piece);
        Debug.Log($"[TurnManager] {ActivePlayer} selected {piece.name}.");
        return true;
    }

    // ───────────────────────────────────────────────────────────
    // Action callbacks — called by InputManager
    // ───────────────────────────────────────────────────────────

    public void OnMoveExecuted()
    {
        if (SelectedPiece == null) return;
        SelectedPiece.ConsumeMove();
        Debug.Log($"[TurnManager] {SelectedPiece.name} move consumed.");
    }

    public void OnAttackExecuted()
    {
        if (SelectedPiece == null) return;
        SelectedPiece.ConsumeAttack();
        Debug.Log($"[TurnManager] {SelectedPiece.name} attack consumed.");
    }

    // ───────────────────────────────────────────────────────────
    // End turn
    // ───────────────────────────────────────────────────────────

    /// <summary>
    /// Ends the current turn. Called by UI End Turn button.
    /// </summary>
    public void EndTurn()
    {
        if (CurrentPhase == TurnPhase.GameOver) return;

        if (SelectedPiece != null)
        {
            SelectedPiece.SetSelected(false);
            HexGrid.Instance.ClearHighlights();
            SelectedPiece = null;
        }

        CurrentPhase = TurnPhase.ResolvingEndOfTurn;
        OnTurnEnded.Invoke();

        // Step 1: Evaluate capture clusters
        CaptureManager.Instance.EvaluateAllClusters();

        // Step 2: Check win conditions
        PlayerOwner winner = WinConditionChecker.Instance.Check();
        if (winner != PlayerOwner.None)
        {
            CurrentPhase = TurnPhase.GameOver;
            Debug.Log($"[TurnManager] Game over — {winner} wins!");
            OnGameOver.Invoke(winner);
            return;
        }

        // Step 3: Advance to next player's turn
        TurnNumber++;
        ActivePlayer = ActivePlayer == PlayerOwner.Player1
            ? PlayerOwner.Player2
            : PlayerOwner.Player1;

        BeginTurn();
    }

    // ───────────────────────────────────────────────────────────
    // Input guards — queried by InputManager
    // ───────────────────────────────────────────────────────────

    public bool CanMove()
    {
        return SelectedPiece != null
            && !SelectedPiece.HasMoved
            && CurrentPhase == TurnPhase.PieceSelected;
    }

    public bool CanAttack()
    {
        return SelectedPiece != null
            && !SelectedPiece.HasAttacked
            && CurrentPhase == TurnPhase.PieceSelected;
    }

    public bool BothActionsConsumed()
    {
        return SelectedPiece != null
            && SelectedPiece.HasMoved
            && SelectedPiece.HasAttacked;
    }
}

public enum TurnPhase
{
    SelectPiece,
    PieceSelected,
    ResolvingEndOfTurn,
    GameOver
}