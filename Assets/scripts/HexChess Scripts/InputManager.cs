using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Handles all mouse/touch input.
/// Flow: select piece → move → attack → end turn.
/// Move highlights show first. After moving, attack highlights show automatically.
/// Player can attack without moving and vice versa.
/// </summary>
public class InputManager : MonoBehaviour
{
    // ── Singleton ──────────────────────────────────────────────
    public static InputManager Instance { get; private set; }

    // ── State ──────────────────────────────────────────────────
    private InputMode _mode = InputMode.SelectPiece;

    private List<Vector3Int> _validMoveTargets = new List<Vector3Int>();
    private List<Vector3Int> _validAttackCells = new List<Vector3Int>();

    private Camera _cam;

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
        _cam = Camera.main;

        TurnManager.Instance.OnTurnStarted.AddListener(OnTurnStarted);
        TurnManager.Instance.OnPieceSelected.AddListener(OnPieceSelected);
    }

    private void Update()
    {
        if (TurnManager.Instance.CurrentPhase == TurnPhase.GameOver)
            return;

        if (TurnManager.Instance.CurrentPhase == TurnPhase.ResolvingEndOfTurn)
            return;

        if (Input.GetMouseButtonDown(0))
            HandleClick();
    }

    // ───────────────────────────────────────────────────────────
    // Click handling
    // ───────────────────────────────────────────────────────────
    private void HandleClick()
    {
        // MULTIPLAYER TURN LOCK
        if (TurnManager.Instance.ActivePlayer != LocalPlayer.LocalOwner)
            return;

        Vector3Int clickedCell = GetClickedCell();

        if (clickedCell == Vector3Int.back)
            return;

        switch (_mode)
        {
            case InputMode.SelectPiece:
                TrySelectPieceAt(clickedCell);
                break;

            case InputMode.Move:
                TryMoveToCell(clickedCell);
                break;

            case InputMode.Attack:
                TryAttackCell(clickedCell);
                break;
        }
    }

    // ───────────────────────────────────────────────────────────
    // Select
    // ───────────────────────────────────────────────────────────
    private void TrySelectPieceAt(Vector3Int cell)
    {
        var piece = BoardManager.Instance.GetPieceAt(cell);

        if (piece == null)
            return;

        if (piece.owner != TurnManager.Instance.ActivePlayer)
            return;

        TurnManager.Instance.TrySelectPiece(piece);
    }

    // ───────────────────────────────────────────────────────────
    // Move
    // ───────────────────────────────────────────────────────────
    private void ShowMoveHighlights()
    {
        var piece = TurnManager.Instance.SelectedPiece;

        if (piece == null || !TurnManager.Instance.CanMove())
        {
            HexGrid.Instance.ClearHighlights();
            _validMoveTargets.Clear();
            return;
        }

        _validMoveTargets = BoardManager.Instance.GetValidMoveTargets(piece);

        HexGrid.Instance.ShowHighlights(_validMoveTargets);
    }

    private void TryMoveToCell(Vector3Int cell)
    {
        var turn = TurnManager.Instance;
        var board = BoardManager.Instance;
        var piece = turn.SelectedPiece;

        // Clicked another friendly piece — reselect it
        if (board.IsFriendlyAt(cell, turn.ActivePlayer))
        {
            var other = board.GetPieceAt(cell);

            if (other != null && other != piece)
            {
                turn.TrySelectPiece(other);
                return;
            }
        }

        // Valid move target clicked
        if (turn.CanMove() && _validMoveTargets.Contains(cell))
        {
            Vector3Int fromCell = piece.Cell;

            piece.PlaceOnCell(cell);

            board.RegisterMove(piece, fromCell, cell);

            turn.OnMoveExecuted();

            // SEND NETWORK EVENT
            NetworkGameManager.Instance.SendMoveEvent(piece.owner, piece.pieceIndex, cell);

            HexGrid.Instance.ClearHighlights();
            _validMoveTargets.Clear();

            // Automatically show attack highlights after moving
            if (turn.CanAttack())
            {
                ShowAttackHighlights();
                _mode = InputMode.Attack;
            }
            else
            {
                _mode = InputMode.SelectPiece;
            }

            return;
        }

        // Clicked elsewhere — try to reselect
        TrySelectPieceAt(cell);
    }

    // ───────────────────────────────────────────────────────────
    // Attack
    // ───────────────────────────────────────────────────────────
    private void ShowAttackHighlights()
    {
        var piece = TurnManager.Instance.SelectedPiece;

        if (piece == null)
            return;

        _validAttackCells =
            CombatManager.Instance.GetAllAttackTargetCells(piece);

        HexGrid.Instance.ShowHighlights(_validAttackCells);
    }

    private void TryAttackCell(Vector3Int cell)
    {
        var turn = TurnManager.Instance;
        var piece = turn.SelectedPiece;

        if (!turn.CanAttack())
        {
            _mode = InputMode.SelectPiece;
            return;
        }

        // Find direction that hits this cell
        int dirIndex = GetDirectionToCell(piece, cell);

        if (dirIndex == -1)
        {
            // Clicked outside attack range — try reselect
            TrySelectPieceAt(cell);
            return;
        }

        CombatManager.Instance.ExecuteAttack(piece, dirIndex);

        turn.OnAttackExecuted();

        // SEND NETWORK EVENT
        NetworkGameManager.Instance.SendAttackEvent(piece.owner, piece.pieceIndex, dirIndex);

        HexGrid.Instance.ClearHighlights();
        _validAttackCells.Clear();

        // After attack, show move highlights if move not yet used
        if (turn.CanMove())
        {
            ShowMoveHighlights();
            _mode = InputMode.Move;
        }
        else
        {
            _mode = InputMode.SelectPiece;
        }
    }

    private int GetDirectionToCell(GamePiece piece, Vector3Int cell)
    {
        for (int dir = 0; dir < 6; dir++)
        {
            var result = piece.GetAttackTargets(dir);

            if (result.targets.Contains(cell))
                return dir;
        }

        return -1;
    }

    // ───────────────────────────────────────────────────────────
    // Event listeners
    // ───────────────────────────────────────────────────────────
    private void OnTurnStarted(PlayerOwner activePlayer)
    {
        _mode = InputMode.SelectPiece;

        _validMoveTargets.Clear();
        _validAttackCells.Clear();

        HexGrid.Instance.ClearHighlights();
    }

    private void OnPieceSelected(GamePiece piece)
    {
        // After selecting, show move highlights first.
        // If piece already moved, jump straight to attack highlights.
        if (TurnManager.Instance.CanMove())
        {
            ShowMoveHighlights();
            _mode = InputMode.Move;
        }
        else if (TurnManager.Instance.CanAttack())
        {
            ShowAttackHighlights();
            _mode = InputMode.Attack;
        }
        else
        {
            _mode = InputMode.SelectPiece;
        }
    }

    // ───────────────────────────────────────────────────────────
    // End turn — called by UI button
    // ───────────────────────────────────────────────────────────
   public void OnEndTurnButtonPressed()
{
    // ONLY ACTIVE PLAYER may advance turns
    if (TurnManager.Instance.ActivePlayer != LocalPlayer.LocalOwner)
    {
        Debug.Log("Only the Active Player can end the turn.");
        return;
    }

    HexGrid.Instance.ClearHighlights();

    _validMoveTargets.Clear();
    _validAttackCells.Clear();

    _mode = InputMode.SelectPiece;

    TurnManager.Instance.EndTurn();
}
    // ───────────────────────────────────────────────────────────
    // Raycasting
    // ───────────────────────────────────────────────────────────
    private Vector3Int GetClickedCell()
    {
        Vector3 worldPos = _cam.ScreenToWorldPoint(Input.mousePosition);

        worldPos.z = 0f;

        Vector3Int cell = HexGrid.Instance.WorldToCell(worldPos);

        return HexGrid.Instance.IsOnBoard(cell)
            ? cell
            : Vector3Int.back;
    }
}

public enum InputMode
{
    SelectPiece,
    Move,
    Attack
}