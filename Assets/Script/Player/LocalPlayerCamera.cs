using UnityEngine;
using Unity.Netcode;
using Unity.Cinemachine;

public class LocalPlayerCamera : MonoBehaviour
{
    public CinemachineCamera cinemachineCamera;

    private void Update()
    {
        if (cinemachineCamera == null)
            return;

        if (NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsListening)
            return;

        if (cinemachineCamera.Follow != null)
            return;

        NetworkObject[] players =
            FindObjectsByType<NetworkObject>(FindObjectsSortMode.None);

        foreach (NetworkObject player in players)
        {
            if (!player.IsSpawned)
                continue;

            if (player.OwnerClientId != NetworkManager.Singleton.LocalClientId)
                continue;

            if (player.IsPlayerObject || player.GetComponent<PlayerController>() != null)
            {
                cinemachineCamera.Follow = player.transform;
                Debug.Log("Camera follow local player: " + player.name + " (Owner: " + player.OwnerClientId + ")");
                return;
            }
        }
    }
}