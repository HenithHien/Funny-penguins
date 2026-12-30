using UnityEngine;
using Unity.Netcode;

public class Checkpoint : MonoBehaviour
{
    private void OnTriggerEnter2D(Collider2D other)
    {
        // Tìm PlayerCheckpoint ở object cha
        PlayerCheckpoint playerCheckpoint =
            other.GetComponentInParent<PlayerCheckpoint>();

        if (playerCheckpoint != null && playerCheckpoint.IsOwner)
        {
            playerCheckpoint.SetCheckpoint(
                playerCheckpoint.transform.position,
                playerCheckpoint.transform.rotation
            );
        }

        // Tìm WoodCheckpoint ở object cha
        WoodCheckpoint woodCheckpoint =
            other.GetComponentInParent<WoodCheckpoint>();

        if (woodCheckpoint != null &&
            NetworkManager.Singleton.IsServer)
        {
            woodCheckpoint.SetCheckpoint(
                woodCheckpoint.transform.position,
                woodCheckpoint.transform.rotation
            );
        }
    }
}