using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Owns the turn loop.
/// Each turn the active player can use ANY of their 3 pieces,
/// each independently getting one move and one attack.
/// All piece action flags reset at the START of each turn.
///
/// End-of-round systems (capture checks, win checks, etc.)
/// are only evaluated AFTER BOTH players have completed a turn.
/// </summary>
public class TurnManager : MonoBehaviour
{
    // ── Singleton ──────────────────────────────────────────────
    public static TurnManager Instance { get; private set; }

    // ── State ──────────────────────────────────────────────────
    public PlayerOwner ActivePlayer { get; private set; }
    public int TurnNumber { get; private set; }
    public GamePiece SelectedPiece { get; private set; }
    public TurnPhase CurrentPhase { get; private set; }

    // Optional: tracks completed full rounds
    public int RoundNumber { get; private set; }

    // ── Events ─────────────────────────────────────────────────
    public UnityEvent<PlayerOwner> OnTurnStarted = new UnityEvent<PlayerOwner>();
    public UnityEvent<GamePiece> OnPieceSelected = new UnityEvent<GamePiece>();
    public UnityEvent<GamePiece> OnPieceDeselected = new UnityEvent<GamePiece>();
    public UnityEvent OnTurnEnded = new UnityEvent();
    public UnityEvent<PlayerOwner> OnGameOver = new UnityEvent<PlayerOwner>();

    // ───────────────────────────────────────────────────────────
    // Unity lifecycle
    // ───────────────────────────────────────────────────────────
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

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
        TurnNumber = 1;
        RoundNumber = 1;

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
        CurrentPhase = TurnPhase.SelectPiece;

        // Reset ALL of the active player's pieces at turn start
        // so each piece independently gets one move + one attack
        foreach (var piece in BoardManager.Instance.GetAlivePieces(ActivePlayer))
        {
            piece.ResetTurnState();
        }

        // Auto-fire Tank shockwave before any input
        GamePiece tank = GetActiveTank();

        if (tank != null)
        {
            Debug.Log($"[TurnManager] Tank shockwave fires — {ActivePlayer}'s turn.");
            CombatManager.Instance.FireShockwave(tank);
        }

        OnTurnStarted.Invoke(ActivePlayer);

        Debug.Log(
            $"[TurnManager] Round {RoundNumber} | Turn {TurnNumber} — {ActivePlayer}'s turn begins."
        );
    }

    private GamePiece GetActiveTank()
    {
        foreach (var p in BoardManager.Instance.GetAlivePieces(ActivePlayer))
        {
            if (p.PieceClass == PieceClass.Tank)
                return p;
        }

        return null;
    }

    // ───────────────────────────────────────────────────────────
    // Piece selection
    // Switching pieces mid-turn is allowed.
    // Each piece remembers its own HasMoved / HasAttacked state.
    // ───────────────────────────────────────────────────────────
    public bool TrySelectPiece(GamePiece piece)
    {
        if (CurrentPhase != TurnPhase.SelectPiece &&
            CurrentPhase != TurnPhase.PieceSelected)
        {
            return false;
        }

        if (piece == null || !piece.IsAlive)
            return false;

        if (piece.owner != ActivePlayer)
            return false;

        // Deselect previous
        if (SelectedPiece != null && SelectedPiece != piece)
        {
            SelectedPiece.SetSelected(false);
            OnPieceDeselected.Invoke(SelectedPiece);

            HexGrid.Instance.ClearHighlights();
        }

        SelectedPiece = piece;

        SelectedPiece.SetSelected(true);

        CurrentPhase = TurnPhase.PieceSelected;

        // No ResetTurnState here — flags were set at BeginTurn
        // and are consumed independently per piece

        OnPieceSelected.Invoke(piece);

        Debug.Log(
            $"[TurnManager] {ActivePlayer} selected {piece.name} " +
            $"(moved:{piece.HasMoved} attacked:{piece.HasAttacked})"
        );

        return true;
    }

    // ───────────────────────────────────────────────────────────
    // Action callbacks — called by InputManager
    // ───────────────────────────────────────────────────────────
    public void OnMoveExecuted()
    {
        if (SelectedPiece == null)
            return;

        SelectedPiece.ConsumeMove();

        Debug.Log($"[TurnManager] {SelectedPiece.name} move consumed.");
    }

    public void OnAttackExecuted()
    {
        if (SelectedPiece == null)
            return;

        SelectedPiece.ConsumeAttack();

        Debug.Log($"[TurnManager] {SelectedPiece.name} attack consumed.");
    }

    // ───────────────────────────────────────────────────────────
    // End turn — called by UI button via InputManager
    // ───────────────────────────────────────────────────────────
    public void EndTurn()
    {
        if (CurrentPhase == TurnPhase.GameOver)
            return;

        if (SelectedPiece != null)
        {
            SelectedPiece.SetSelected(false);

            HexGrid.Instance.ClearHighlights();

            SelectedPiece = null;
        }

        CurrentPhase = TurnPhase.ResolvingEndOfTurn;

        OnTurnEnded.Invoke();

        // ───────────────────────────────────────────────────────
        // ONLY resolve end-of-round systems after BOTH players
        // have completed their turns.
        //
        // Since ActivePlayer is still the current player here,
        // Player2 ending their turn means the round is complete.
        // ───────────────────────────────────────────────────────
        bool endOfRound = ActivePlayer == PlayerOwner.Player2;

        if (endOfRound)
        {
            Debug.Log("[TurnManager] End of round — resolving round systems.");

            CaptureManager.Instance.EvaluateAllClusters();

            PlayerOwner winner = WinConditionChecker.Instance.Check();

            if (winner != PlayerOwner.None)
            {
                CurrentPhase = TurnPhase.GameOver;

                Debug.Log($"[TurnManager] Game over — {winner} wins!");

                OnGameOver.Invoke(winner);

                return;
            }

            // Advance round counter AFTER both players acted
            RoundNumber++;
        }

        // Advance to next player
        TurnNumber++;

        ActivePlayer = ActivePlayer == PlayerOwner.Player1
            ? PlayerOwner.Player2
            : PlayerOwner.Player1;

        BeginTurn();
    }

    // ───────────────────────────────────────────────────────────
    // Input guards — queried by InputManager before acting
    // ───────────────────────────────────────────────────────────

    /// <summary>
    /// True if selected piece still has its move available.
    /// </summary>
    public bool CanMove()
    {
        return SelectedPiece != null
            && !SelectedPiece.HasMoved
            && CurrentPhase == TurnPhase.PieceSelected;
    }

    /// <summary>
    /// True if selected piece still has its attack available.
    /// </summary>
    public bool CanAttack()
    {
        return SelectedPiece != null
            && !SelectedPiece.HasAttacked
            && CurrentPhase == TurnPhase.PieceSelected;
    }

    /// <summary>
    /// True if selected piece has used both actions.
    /// </summary>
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