using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Handles all mouse input for the local player.
/// Click flow:
///   1. Click own piece          → select it, show move highlights
///   2. Click highlighted cell   → move there
///   3. Click Attack button (UI) → show attack highlights
///   4. Click highlighted cell   → attack in that direction
///   5. End Turn button          → calls TurnManager.EndTurn()
/// </summary>
public class InputManager : MonoBehaviour
{
    // ── Singleton ──────────────────────────────────────────────
    public static InputManager Instance { get; private set; }

    // ── State ──────────────────────────────────────────────────
    private InputMode _mode = InputMode.SelectPiece;

    // Valid move destinations for selected piece
    private List<Vector3Int> _validMoveTargets  = new List<Vector3Int>();

    // Valid attack cells across all directions
    private List<Vector3Int> _validAttackCells  = new List<Vector3Int>();

    // ── Camera ref ─────────────────────────────────────────────
    private Camera _cam;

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
        _cam = Camera.main;

        // Listen for turn events to reset input state
        TurnManager.Instance.OnTurnStarted.AddListener(OnTurnStarted);
        TurnManager.Instance.OnPieceSelected.AddListener(OnPieceSelected);
    }

    private void Update()
    {
        if (TurnManager.Instance.CurrentPhase == TurnPhase.GameOver)         return;
        if (TurnManager.Instance.CurrentPhase == TurnPhase.ResolvingEndOfTurn) return;

        if (Input.GetMouseButtonDown(0))
            HandleClick();
    }

    // ───────────────────────────────────────────────────────────
    // Click handling
    // ───────────────────────────────────────────────────────────
    private void HandleClick()
    {
        Vector3Int clickedCell = GetClickedCell();
        if (clickedCell == Vector3Int.back) return; // clicked off board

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

        if (piece != null && piece.owner == TurnManager.Instance.ActivePlayer)
        {
            // Select this piece
            TurnManager.Instance.TrySelectPiece(piece);
            // Show move highlights by default after selection
            ShowMoveHighlights();
            _mode = InputMode.Move;
        }
    }

    // ───────────────────────────────────────────────────────────
    // Move
    // ───────────────────────────────────────────────────────────
    private void ShowMoveHighlights()
    {
        var piece = TurnManager.Instance.SelectedPiece;
        if (piece == null) return;

        if (!TurnManager.Instance.CanMove())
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
        var turn  = TurnManager.Instance;
        var board = BoardManager.Instance;
        var piece = turn.SelectedPiece;

        // Clicked another own piece — reselect
        if (board.IsFriendlyAt(cell, turn.ActivePlayer))
        {
            var other = board.GetPieceAt(cell);
            if (other != null && other != piece)
            {
                turn.TrySelectPiece(other);
                ShowMoveHighlights();
                _mode = InputMode.Move;
                return;
            }
        }

        // Clicked a valid move target
        if (turn.CanMove() && _validMoveTargets.Contains(cell))
        {
            Vector3Int fromCell = piece.Cell;
            piece.PlaceOnCell(cell);
            board.RegisterMove(piece, fromCell, cell);
            turn.OnMoveExecuted();

            HexGrid.Instance.ClearHighlights();
            _validMoveTargets.Clear();

            // After moving, show attack highlights if attack not yet used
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

        // Clicked empty/invalid cell — try reselect or deselect
        TrySelectPieceAt(cell);
    }

    // ───────────────────────────────────────────────────────────
    // Attack
    // ───────────────────────────────────────────────────────────

    /// <summary>
    /// Called by UI Attack button to switch into attack mode.
    /// Also callable directly after a move completes.
    /// </summary>
    public void EnterAttackMode()
    {
        if (!TurnManager.Instance.CanAttack()) return;
        ShowAttackHighlights();
        _mode = InputMode.Attack;
    }

    /// <summary>
    /// Called by UI Move button to switch back into move mode.
    /// </summary>
    public void EnterMoveMode()
    {
        if (!TurnManager.Instance.CanMove()) return;
        ShowMoveHighlights();
        _mode = InputMode.Move;
    }

    private void ShowAttackHighlights()
    {
        var piece = TurnManager.Instance.SelectedPiece;
        if (piece == null) return;

        _validAttackCells = CombatManager.Instance.GetAllAttackTargetCells(piece);
        HexGrid.Instance.ShowHighlights(_validAttackCells);
    }

    private void TryAttackCell(Vector3Int cell)
    {
        var turn  = TurnManager.Instance;
        var piece = turn.SelectedPiece;

        if (!turn.CanAttack()) { _mode = InputMode.SelectPiece; return; }

        // Find which direction index leads to this cell
        int dirIndex = GetDirectionToCell(piece, cell);
        if (dirIndex == -1)
        {
            // Clicked outside attack range — try reselect
            TrySelectPieceAt(cell);
            return;
        }

        // Execute attack
        CombatManager.Instance.ExecuteAttack(piece, dirIndex);
        turn.OnAttackExecuted();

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

    /// <summary>
    /// Finds the direction index (0-5) from the selected piece
    /// that produces an attack hitting the clicked cell.
    /// Returns -1 if no direction hits that cell.
    /// </summary>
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
        // Reset input state at start of each turn
        _mode = InputMode.SelectPiece;
        _validMoveTargets.Clear();
        _validAttackCells.Clear();
        HexGrid.Instance.ClearHighlights();
    }

    private void OnPieceSelected(GamePiece piece)
    {
        // When a new piece is selected, default to move mode
        ShowMoveHighlights();
        _mode = InputMode.Move;
    }

    // ───────────────────────────────────────────────────────────
    // UI button callbacks
    // ───────────────────────────────────────────────────────────

    /// <summary>Called by End Turn UI button.</summary>
    public void OnEndTurnButtonPressed()
    {
        HexGrid.Instance.ClearHighlights();
        _validMoveTargets.Clear();
        _validAttackCells.Clear();
        _mode = InputMode.SelectPiece;
        TurnManager.Instance.EndTurn();
    }

    // ───────────────────────────────────────────────────────────
    // Raycasting — converts mouse position to board cell
    // ───────────────────────────────────────────────────────────
    private Vector3Int GetClickedCell()
    {
        Vector3 worldPos = _cam.ScreenToWorldPoint(Input.mousePosition);
        worldPos.z = 0f;
        Vector3Int cell = HexGrid.Instance.WorldToCell(worldPos);

        return HexGrid.Instance.IsOnBoard(cell) ? cell : Vector3Int.back;
    }
}

/// <summary>
/// What the input manager is currently listening for.
/// </summary>
public enum InputMode
{
    SelectPiece,  // waiting for player to click one of their pieces
    Move,         // piece selected, waiting for move destination click
    Attack        // waiting for player to click an attack target cell
}