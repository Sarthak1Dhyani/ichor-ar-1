using Photon.Pun;
using Photon.Realtime;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class NetworkGameManager : MonoBehaviourPunCallbacks
{
    public static NetworkGameManager Instance;

    [SerializeField] private TMP_InputField roomInput;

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

    // SUCCESSFULLY JOINED ROOM
    public override void OnJoinedRoom()
    {
        Debug.Log("Joined Room Successfully.");

        Debug.Log("Players In Room: " +
                  PhotonNetwork.CurrentRoom.PlayerCount);
    }

    // ANOTHER PLAYER JOINED
    public override void OnPlayerEnteredRoom(Player newPlayer)
    {
        Debug.Log("PLAYER 2 JOINED THE ROOM!");

        // MASTER CLIENT loads next scene
        if (PhotonNetwork.IsMasterClient)
        {
            int nextSceneIndex =
                SceneManager.GetActiveScene().buildIndex + 1;

            PhotonNetwork.LoadLevel(nextSceneIndex);
        }
    }

    // ====================================
    // NETWORKED TURN SYNCHRONIZATION
    // ====================================
}