using Photon.Pun;
using UnityEngine;

public class LocalPlayer : MonoBehaviour
{
    public static PlayerOwner LocalOwner { get; private set; }

    private void Awake()
    {
        if (PhotonNetwork.IsMasterClient)
        {
            LocalOwner = PlayerOwner.Player1;
        }
        else
        {
            LocalOwner = PlayerOwner.Player2;
        }

        Debug.Log("LOCAL PLAYER IS: " + LocalOwner);
    }
}