using Photon.Pun;
using UnityEngine;

public class TestPhoton : MonoBehaviour
{
    void Start()
    {
        PhotonNetwork.ConnectUsingSettings();
        Debug.Log("Connecting...");
    }
}