using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Owns the turn loop.
/// Sequence per turn:
///   1. BeginTurn — Tank shockwave auto-fires if active player has a Tank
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
    public UnityEvent<PlayerOwner> OnTurnStarted     = new UnityEvent<PlayerOwner>();
    public UnityEvent<GamePiece>   OnPieceSelected   = new UnityEvent<GamePiece>();
    public UnityEvent<GamePiece>   OnPieceDeselected = new UnityEvent<GamePiece>();
    public UnityEvent              OnTurnEnded       = new UnityEvent();
    public UnityEvent<PlayerOwner> OnGameOver        = new UnityEvent<PlayerOwner>();

    // ── Tracks which piece was active this turn ────────────────
    // ResetTurnState is called ONCE when a piece is first
    // activated at the start of the turn, not on every reselect.
    private GamePiece _activePieceThisTurn = null;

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
        SelectedPiece        = null;
        _activePieceThisTurn = null;
        CurrentPhase         = TurnPhase.SelectPiece;

        // Auto-fire Tank shockwave at turn start
        GamePiece tank = GetActiveTank();
        if (tank != null)
        {
            Debug.Log($"[TurnManager] Tank shockwave fires — {ActivePlayer}'s turn.");
            CombatManager.Instance.FireShockwave(tank);
        }

        OnTurnStarted.Invoke(ActivePlayer);
        Debug.Log($"[TurnManager] Turn {TurnNumber} — {ActivePlayer}'s turn begins.");
    }

    private GamePiece GetActiveTank()
    {
        foreach (var p in BoardManager.Instance.GetAlivePieces(ActivePlayer))
            if (p.PieceClass == PieceClass.Tank) return p;
        return null;
    }

    // ───────────────────────────────────────────────────────────
    // Piece selection
    // ───────────────────────────────────────────────────────────
    public bool TrySelectPiece(GamePiece piece)
    {
        if (CurrentPhase != TurnPhase.SelectPiece &&
            CurrentPhase != TurnPhase.PieceSelected) return false;

        if (piece == null || !piece.IsAlive)  return false;
        if (piece.owner != ActivePlayer)      return false;

        // Deselect previous
        if (SelectedPiece != null)
        {
            SelectedPiece.SetSelected(false);
            OnPieceDeselected.Invoke(SelectedPiece);
            HexGrid.Instance.ClearHighlights();
        }

        SelectedPiece = piece;
        SelectedPiece.SetSelected(true);
        CurrentPhase = TurnPhase.PieceSelected;

        // Reset turn state only the FIRST time a piece is picked this turn.
        // Reselecting the same or a different piece does NOT reset actions.
        if (_activePieceThisTurn == null)
        {
            _activePieceThisTurn = piece;
            piece.ResetTurnState();
        }
        else if (_activePieceThisTurn != piece)
        {
            // Player switched to a different piece mid-turn.
            // The new piece keeps whatever state it has.
            // The old piece's consumed actions are preserved too.
            _activePieceThisTurn = piece;
        }

        OnPieceSelected.Invoke(piece);
        Debug.Log($"[TurnManager] {ActivePlayer} selected {piece.name}.");
        return true;
    }

    // ───────────────────────────────────────────────────────────
    // Action callbacks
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

        // Evaluate clusters then check win conditions
        CaptureManager.Instance.EvaluateAllClusters();

        PlayerOwner winner = WinConditionChecker.Instance.Check();
        if (winner != PlayerOwner.None)
        {
            CurrentPhase = TurnPhase.GameOver;
            Debug.Log($"[TurnManager] Game over — {winner} wins!");
            OnGameOver.Invoke(winner);
            return;
        }

        // Advance turn
        TurnNumber++;
        ActivePlayer = ActivePlayer == PlayerOwner.Player1
            ? PlayerOwner.Player2
            : PlayerOwner.Player1;

        BeginTurn();
    }

    // ───────────────────────────────────────────────────────────
    // Input guards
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