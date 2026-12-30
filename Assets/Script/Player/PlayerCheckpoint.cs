using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Components;

public class PlayerCheckpoint : NetworkBehaviour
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

    // Player cập nhật checkpoint khi chạm Checkpoint
    public void SetCheckpoint(Vector3 position, Quaternion rotation)
    {
        if (!IsOwner)
            return;

        SetCheckpointServerRpc(position, rotation.eulerAngles);
    }

    [Rpc(SendTo.Server)]
    private void SetCheckpointServerRpc(
        Vector3 position,
        Vector3 eulerAngles)
    {
        CheckpointPosition.Value = position;
        CheckpointEulerAngles.Value = eulerAngles;

        Debug.Log(
            "Player " + OwnerClientId +
            " checkpoint: " + position
        );
    }

    // Server gọi khi người chơi chọn Play Again
    public void RespawnAtCheckpoint()
    {
        if (!IsServer)
            return;

        RespawnOwnerRpc(
            CheckpointPosition.Value,
            Quaternion.Euler(CheckpointEulerAngles.Value)
        );
    }

    public void RespawnAtPosition(Vector3 position, Quaternion rotation)
    {
        if (!IsServer)
            return;

        CheckpointPosition.Value = position;
        CheckpointEulerAngles.Value = rotation.eulerAngles;
        RespawnOwnerRpc(position, rotation);
    }

    [Rpc(SendTo.Owner)]
    private void RespawnOwnerRpc(Vector3 position, Quaternion rotation)
    {
        if (!IsOwner)
            return;

        NetworkTransform networkTransform =
            GetComponent<NetworkTransform>();

        if (networkTransform == null)
        {
            Debug.LogError(
                name +
                " thiếu NetworkTransform, không thể đồng bộ vị trí hồi sinh."
            );
            return;
        }

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            rb.position = position;
            rb.rotation = rotation.eulerAngles.z;
        }

        transform.SetPositionAndRotation(position, rotation);

        networkTransform.Teleport(
            position,
            rotation,
            transform.localScale
        );
    }

    public void FreezePlayer()
    {
        if (!IsServer)
            return;

        FreezeOwnerRpc();
    }

    [Rpc(SendTo.Owner)]
    private void FreezeOwnerRpc()
    {
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }
    }
}