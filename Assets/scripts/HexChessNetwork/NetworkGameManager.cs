using Photon.Pun;
using Photon.Realtime;
using TMPro;
using UnityEngine;

public class NetworkGameManager : MonoBehaviourPunCallbacks
{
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

    public override void OnJoinedRoom()
    {
        Debug.Log("Joined Room Successfully.");

        Debug.Log("Players In Room: " +
                  PhotonNetwork.CurrentRoom.PlayerCount);
    }

    public override void OnPlayerEnteredRoom(Player newPlayer)
    {
        Debug.Log("Another player joined.");
    }
}