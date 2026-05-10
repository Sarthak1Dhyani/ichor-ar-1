using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// UI controller — reads serialized references to scene-built UI elements.
/// Toggle button removed — move then attack flow is automatic.
/// </summary>
public class GameUI : MonoBehaviour
{
    // ── Singleton ──────────────────────────────────────────────
    public static GameUI Instance { get; private set; }

    // ── Team colors ────────────────────────────────────────────
    private static readonly Color P1Color      = new Color(0.25f, 0.50f, 1.00f);
    private static readonly Color P2Color      = new Color(1.00f, 0.30f, 0.30f);
    private static readonly Color NeutralColor = Color.white;

    // ── Serialized UI references ───────────────────────────────
    [Header("Top Bar")]
    [SerializeField] private TextMeshProUGUI p2ScoreText;
    [SerializeField] private TextMeshProUGUI turnText;
    [SerializeField] private Image           dotA_Top;
    [SerializeField] private Image           dotB_Top;
    [SerializeField] private Image           dotC_Top;

    [Header("Bottom Bar")]
    [SerializeField] private TextMeshProUGUI p1ScoreText;
    [SerializeField] private Image           dotA_Bottom;
    [SerializeField] private Image           dotB_Bottom;
    [SerializeField] private Image           dotC_Bottom;

    [Header("Action Buttons")]
    [SerializeField] private Button endTurnButton;

    [Header("Win Screen")]
    [SerializeField] private GameObject      winScreen;
    [SerializeField] private TextMeshProUGUI winnerText;
    [SerializeField] private TextMeshProUGUI winConditionText;

    // ── Cluster dot arrays ─────────────────────────────────────
    private Image[] _topDots;
    private Image[] _bottomDots;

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
        _topDots    = new Image[] { dotA_Top,    dotB_Top,    dotC_Top    };
        _bottomDots = new Image[] { dotA_Bottom, dotB_Bottom, dotC_Bottom };

        ResetToDefaults();

        TurnManager.Instance.OnTurnStarted.AddListener(OnTurnStarted);
        TurnManager.Instance.OnGameOver.AddListener(OnGameOver);
        CaptureManager.Instance.OnClusterOwnerChanged.AddListener(OnClusterOwnerChanged);
        CaptureManager.Instance.OnScoreUpdated.AddListener(OnScoreUpdated);

        endTurnButton.onClick.AddListener(OnEndTurnPressed);

        winScreen.SetActive(false);
    }

    // ───────────────────────────────────────────────────────────
    // Defaults
    // ───────────────────────────────────────────────────────────
    private void ResetToDefaults()
    {
        p1ScoreText.text = "P1: 0 pts";
        p2ScoreText.text = "P2: 0 pts";

        UpdateTurnUI();

        foreach (var dot in _topDots)
            if (dot != null)
                dot.color = NeutralColor;

        foreach (var dot in _bottomDots)
            if (dot != null)
                dot.color = NeutralColor;
    }

    // ───────────────────────────────────────────────────────────
    // Multiplayer-aware turn UI
    // ───────────────────────────────────────────────────────────
    private void UpdateTurnUI()
    {
        if (TurnManager.Instance == null)
            return;

        bool isMyTurn =
            TurnManager.Instance.ActivePlayer ==
            LocalPlayer.LocalOwner;

        turnText.text = isMyTurn
            ? "YOUR TURN"
            : "ENEMY TURN";

        turnText.color =
            LocalPlayer.LocalOwner == PlayerOwner.Player1
            ? P1Color
            : P2Color;

        // OPTIONAL UX:
        // only local active player can press end turn
        endTurnButton.interactable = isMyTurn;
    }

    // ───────────────────────────────────────────────────────────
    // Event handlers
    // ───────────────────────────────────────────────────────────
    private void OnTurnStarted(PlayerOwner activePlayer)
    {
        UpdateTurnUI();
    }

    private void OnClusterOwnerChanged(int clusterIndex, PlayerOwner newOwner)
    {
        Color c = newOwner == PlayerOwner.Player1 ? P1Color
                : newOwner == PlayerOwner.Player2 ? P2Color
                : NeutralColor;

        if (clusterIndex >= 0 && clusterIndex < _topDots.Length)
        {
            if (_topDots[clusterIndex] != null)
                _topDots[clusterIndex].color = c;

            if (_bottomDots[clusterIndex] != null)
                _bottomDots[clusterIndex].color = c;
        }
    }

    private void OnScoreUpdated(int p1Score, int p2Score)
    {
        p1ScoreText.text = $"P1: {p1Score} pts";
        p2ScoreText.text = $"P2: {p2Score} pts";
    }

    private void OnGameOver(PlayerOwner winner)
    {
        string winnerStr =
            winner == PlayerOwner.Player1
            ? "PLAYER 1 WINS"
            : "PLAYER 2 WINS";

        Color winColor =
            winner == PlayerOwner.Player1
            ? P1Color
            : P2Color;

        string condStr =
            WinConditionChecker.Instance.LastWinCondition switch
            {
                WinCondition.Annihilation => "by Annihilation",
                WinCondition.Dominion     => "by Dominion",
                WinCondition.Score        => $"by Score ({CaptureManager.ScoreToWin} pts)",
                _                         => ""
            };

        winnerText.text       = winnerStr;
        winnerText.color      = winColor;
        winConditionText.text = condStr;

        winScreen.SetActive(true);

        endTurnButton.interactable = false;
    }

    // ───────────────────────────────────────────────────────────
    // Button callbacks
    // ───────────────────────────────────────────────────────────
    private void OnEndTurnPressed()
    {
        InputManager.Instance.OnEndTurnButtonPressed();
    }

    // ───────────────────────────────────────────────────────────
    // Hooks for future use
    // ───────────────────────────────────────────────────────────
    public void NotifyHPChanged(GamePiece piece) { }

    public void NotifyPieceDied(GamePiece piece) { }
}