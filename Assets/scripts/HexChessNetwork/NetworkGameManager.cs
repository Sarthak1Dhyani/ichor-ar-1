using Photon.Pun;
using Photon.Realtime;
using ExitGames.Client.Photon;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class NetworkGameManager : MonoBehaviourPunCallbacks, IOnEventCallback
{
    public static NetworkGameManager Instance;

    [SerializeField] private TMP_InputField roomInput;

    private const string ACTIVE_PLAYER_KEY = "ActivePlayer";
    private const string TURN_NUMBER_KEY   = "TurnNumber";
    private const string ROUND_NUMBER_KEY  = "RoundNumber";

    public const byte MOVE_EVENT_CODE = 1;
    public const byte ATTACK_EVENT_CODE = 2;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        Debug.Log("Connecting to Photon...");

        PhotonNetwork.AutomaticallySyncScene = true;

        PhotonNetwork.ConnectUsingSettings();
    }

    public override void OnConnectedToMaster()
    {
        Debug.Log("Connected to Master Server.");

        PhotonNetwork.JoinLobby();
    }

    public override void OnJoinedLobby()
    {
        Debug.Log("Joined Lobby.");
    }

    // CREATE ROOM
    public void CreateRoom()
    {
        string roomName = roomInput.text;

        RoomOptions options = new RoomOptions();
        options.MaxPlayers = 2;

        PhotonNetwork.CreateRoom(roomName, options);

        Debug.Log("Creating Room: " + roomName);
    }

    // JOIN ROOM
    public void JoinRoom()
    {
        string roomName = roomInput.text;

        PhotonNetwork.JoinRoom(roomName);

        Debug.Log("Joining Room: " + roomName);
    }

    public override void OnJoinedRoom()
    {
        Debug.Log("Joined Room Successfully.");

        Debug.Log("Players In Room: " +
                  PhotonNetwork.CurrentRoom.PlayerCount);
    }

    public override void OnPlayerEnteredRoom(Player newPlayer)
    {
        Debug.Log("PLAYER 2 JOINED THE ROOM!");

        if (PhotonNetwork.IsMasterClient)
        {
            int nextSceneIndex =
                SceneManager.GetActiveScene().buildIndex + 1;

            PhotonNetwork.LoadLevel(nextSceneIndex);
        }
    }

    // =========================================
    // TURN STATE SYNCHRONIZATION
    // =========================================

    public void SyncTurnState(
        PlayerOwner activePlayer,
        int turnNumber,
        int roundNumber)
    {
        Hashtable props = new Hashtable();

        props[ACTIVE_PLAYER_KEY] = (int)activePlayer;
        props[TURN_NUMBER_KEY]   = turnNumber;
        props[ROUND_NUMBER_KEY]  = roundNumber;

        PhotonNetwork.CurrentRoom.SetCustomProperties(props);

        Debug.Log("TURN STATE SYNCED TO ROOM");
    }

    // AUTOMATICALLY FIRES ON ALL CLIENTS
    public override void OnRoomPropertiesUpdate(Hashtable propertiesThatChanged)
    {
        if (propertiesThatChanged.ContainsKey(ACTIVE_PLAYER_KEY))
        {
            PlayerOwner activePlayer =
                (PlayerOwner)(int)propertiesThatChanged[ACTIVE_PLAYER_KEY];

            int turnNumber =
                (int)propertiesThatChanged[TURN_NUMBER_KEY];

            int roundNumber =
                (int)propertiesThatChanged[ROUND_NUMBER_KEY];

            if (TurnManager.Instance != null)
            {
                TurnManager.Instance.ApplyNetworkTurnState(activePlayer, turnNumber, roundNumber);
            }

            Debug.Log("ROOM PROP SYNC → " + activePlayer);
        }
    }

    // =========================================
    // ACTION SYNCHRONIZATION (MOVES & ATTACKS)
    // =========================================

    public void SendMoveEvent(PlayerOwner owner, int pieceIndex, Vector3Int targetCell)
    {
        object[] content = new object[] { (int)owner, pieceIndex, targetCell.x, targetCell.y, targetCell.z };
        RaiseEventOptions raiseEventOptions = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
        PhotonNetwork.RaiseEvent(MOVE_EVENT_CODE, content, raiseEventOptions, SendOptions.SendReliable);
    }

    public void SendAttackEvent(PlayerOwner owner, int pieceIndex, int dirIndex)
    {
        object[] content = new object[] { (int)owner, pieceIndex, dirIndex };
        RaiseEventOptions raiseEventOptions = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
        PhotonNetwork.RaiseEvent(ATTACK_EVENT_CODE, content, raiseEventOptions, SendOptions.SendReliable);
    }

    public void OnEvent(EventData photonEvent)
    {
        byte eventCode = photonEvent.Code;

        if (eventCode == MOVE_EVENT_CODE)
        {
            object[] data = (object[])photonEvent.CustomData;
            PlayerOwner owner = (PlayerOwner)(int)data[0];
            int pieceIndex = (int)data[1];
            Vector3Int cell = new Vector3Int((int)data[2], (int)data[3], (int)data[4]);

            GamePiece piece = BoardManager.Instance.GetPiece(owner, pieceIndex);
            if (piece != null)
            {
                Vector3Int fromCell = piece.Cell;
                piece.PlaceOnCell(cell);
                BoardManager.Instance.RegisterMove(piece, fromCell, cell);
                piece.ConsumeMove();
            }
        }
        else if (eventCode == ATTACK_EVENT_CODE)
        {
            object[] data = (object[])photonEvent.CustomData;
            PlayerOwner owner = (PlayerOwner)(int)data[0];
            int pieceIndex = (int)data[1];
            int dirIndex = (int)data[2];

            GamePiece piece = BoardManager.Instance.GetPiece(owner, pieceIndex);
            if (piece != null)
            {
                CombatManager.Instance.ExecuteAttack(piece, dirIndex);
                piece.ConsumeAttack();
            }
        }
    }
}