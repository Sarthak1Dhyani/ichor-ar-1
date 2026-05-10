using UnityEngine;
using UnityEngine.Events;
using Photon.Pun;

public class TurnManager : MonoBehaviour
{
    public static TurnManager Instance { get; private set; }

    public PlayerOwner ActivePlayer { get; set; }
    public int TurnNumber { get; set; }
    public GamePiece SelectedPiece { get; private set; }
    public TurnPhase CurrentPhase { get; private set; }
    public int RoundNumber { get; set; }

    public UnityEvent<PlayerOwner> OnTurnStarted = new UnityEvent<PlayerOwner>();
    public UnityEvent<GamePiece> OnPieceSelected = new UnityEvent<GamePiece>();
    public UnityEvent<GamePiece> OnPieceDeselected = new UnityEvent<GamePiece>();
    public UnityEvent OnTurnEnded = new UnityEvent();
    public UnityEvent<PlayerOwner> OnGameOver = new UnityEvent<PlayerOwner>();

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
        // BOTH clients initialize local systems
        InitializeLocalState();

        if (PhotonNetwork.CurrentRoom != null && PhotonNetwork.CurrentRoom.CustomProperties.ContainsKey("ActivePlayer"))
        {
            var props = PhotonNetwork.CurrentRoom.CustomProperties;
            ApplyNetworkTurnState((PlayerOwner)(int)props["ActivePlayer"], (int)props["TurnNumber"], (int)props["RoundNumber"]);
        }
        else if (PhotonNetwork.IsMasterClient)
        {
            StartGame();
        }
    }

    // LOCAL initialization for ALL clients
    private void InitializeLocalState()
    {
        CurrentPhase = TurnPhase.SelectPiece;

        Debug.Log("LOCAL TURNMANAGER INITIALIZED");
    }

    private void StartGame()
    {
        // INITIAL authoritative sync
        NetworkGameManager.Instance.SyncTurnState(
            PlayerOwner.Player1,
            1,
            1);
    }

    public void BeginTurn()
    {
        SelectedPiece = null;
        CurrentPhase = TurnPhase.SelectPiece;

        foreach (var piece in BoardManager.Instance.GetAlivePieces(ActivePlayer))
        {
            piece.ResetTurnState();
        }

        GamePiece tank = GetActiveTank();

        if (tank != null)
        {
            CombatManager.Instance.FireShockwave(tank);
        }

        OnTurnStarted.Invoke(ActivePlayer);

        Debug.Log("ACTIVE TURN: " + ActivePlayer);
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

    public bool TrySelectPiece(GamePiece piece)
    {
        if (piece == null || !piece.IsAlive)
            return false;

        if (piece.owner != ActivePlayer)
            return false;

        if (SelectedPiece != null && SelectedPiece != piece)
        {
            SelectedPiece.SetSelected(false);

            OnPieceDeselected.Invoke(SelectedPiece);

            HexGrid.Instance.ClearHighlights();
        }

        SelectedPiece = piece;

        SelectedPiece.SetSelected(true);

        CurrentPhase = TurnPhase.PieceSelected;

        OnPieceSelected.Invoke(piece);

        return true;
    }

    public void OnMoveExecuted()
    {
        if (SelectedPiece == null)
            return;

        SelectedPiece.ConsumeMove();
    }

    public void OnAttackExecuted()
    {
        if (SelectedPiece == null)
            return;

        SelectedPiece.ConsumeAttack();
    }

    public void EndTurn()
    {
        // ONLY ACTIVE PLAYER advances turns
        if (ActivePlayer != LocalPlayer.LocalOwner)
            return;

        if (SelectedPiece != null)
        {
            SelectedPiece.SetSelected(false);

            HexGrid.Instance.ClearHighlights();

            SelectedPiece = null;
        }

        CurrentPhase = TurnPhase.ResolvingEndOfTurn;

        OnTurnEnded.Invoke();

        bool endOfRound = ActivePlayer == PlayerOwner.Player2;
        int nextRoundNumber = RoundNumber;

        if (endOfRound)
        {
            nextRoundNumber++;
        }

        int nextTurnNumber = TurnNumber + 1;
        PlayerOwner nextPlayer = ActivePlayer == PlayerOwner.Player1 ? PlayerOwner.Player2 : PlayerOwner.Player1;

        // AUTHORITATIVE TURN SYNC
        NetworkGameManager.Instance.SyncTurnState(
            nextPlayer,
            nextTurnNumber,
            nextRoundNumber);
    }

    public void ApplyNetworkTurnState(PlayerOwner newActivePlayer, int newTurnNumber, int newRoundNumber)
    {
        // Evaluate clusters if a round just ended
        if (newRoundNumber > RoundNumber && RoundNumber > 0)
        {
            CaptureManager.Instance.EvaluateAllClusters();

            PlayerOwner winner = WinConditionChecker.Instance.Check();
            if (winner != PlayerOwner.None)
            {
                CurrentPhase = TurnPhase.GameOver;
                OnGameOver.Invoke(winner);
                return;
            }
        }

        ActivePlayer = newActivePlayer;
        TurnNumber = newTurnNumber;
        RoundNumber = newRoundNumber;

        BeginTurn();
    }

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