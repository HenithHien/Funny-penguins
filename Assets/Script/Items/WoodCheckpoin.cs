using UnityEngine;
using Unity.Netcode;

public class WoodCheckpoint : NetworkBehaviour
{
    private Rigidbody2D rb;

    public NetworkVariable<Vector3> CheckpointPosition =
        new NetworkVariable<Vector3>(
            Vector3.zero,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public NetworkVariable<Vector3> CheckpointEulerAngles =
        new NetworkVariable<Vector3>(
            Vector3.zero,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            CheckpointPosition.Value = transform.position;
            CheckpointEulerAngles.Value = transform.eulerAngles;
        }
    }

    // Chỉ Server cập nhật checkpoint Wood
    public void SetCheckpoint(Vector3 position, Quaternion rotation)
    {
        if (!IsServer)
            return;

        CheckpointPosition.Value = position;
        CheckpointEulerAngles.Value = rotation.eulerAngles;

        Debug.Log("Wood checkpoint: " + position);
    }

    public void RespawnAtCheckpoint()
    {
        if (!IsServer)
            return;

        Vector3 position = CheckpointPosition.Value;
        Quaternion rotation =
            Quaternion.Euler(CheckpointEulerAngles.Value);

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            rb.position = position;
            rb.rotation = rotation.eulerAngles.z;
        }

        transform.SetPositionAndRotation(position, rotation);
    }
}