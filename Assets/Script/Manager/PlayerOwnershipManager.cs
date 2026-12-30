using UnityEngine;
using Unity.Netcode;

public class PlayerOwnershipManager : MonoBehaviour
{
    [Header("Player References")]
    public NetworkObject player1;
    public NetworkObject player2;

    private NetworkManager networkManager;

    private void Start()
    {
        networkManager = NetworkManager.Singleton;

        if (networkManager == null)
            return;

        if (!networkManager.IsServer)
            return;

        // Kiểm tra Player đã Spawn chưa
        if (player1 != null && player1.IsSpawned)
        {
            player1.ChangeOwnership(NetworkManager.ServerClientId);
        }

        if (player2 != null && player2.IsSpawned)
        {
            // Ban đầu Host sở hữu Player 2
            player2.ChangeOwnership(NetworkManager.ServerClientId);
        }

        // Đăng ký callback
        networkManager.OnClientConnectedCallback += OnClientConnected;
        networkManager.OnClientDisconnectCallback += OnClientDisconnected;

        // Xử lý các Client đã kết nối
        foreach (ulong clientId in networkManager.ConnectedClientsIds)
        {
            OnClientConnected(clientId);
        }
    }

    private void OnClientConnected(ulong clientId)
    {
        if (networkManager == null)
            return;

        if (!networkManager.IsListening)
            return;

        if (!networkManager.IsServer)
            return;

        // Bỏ qua Host
        if (clientId == NetworkManager.ServerClientId)
            return;

        if (player2 == null)
        {
            Debug.LogError("Player2 chưa được gán!");
            return;
        }

        // Kiểm tra NetworkObject đã Spawn
        if (!player2.IsSpawned)
        {
            Debug.LogWarning("Player2 chưa Spawn, không thể đổi Ownership!");
            return;
        }

        if (player2.OwnerClientId != clientId)
        {
            player2.ChangeOwnership(clientId);
            Debug.Log("Player 2 thuộc quyền Client: " + clientId);
        }
    }

    private void OnClientDisconnected(ulong clientId)
    {
        // Không xử lý nếu NetworkManager đang Shutdown
        if (networkManager == null)
            return;

        if (!networkManager.IsListening)
            return;

        if (!networkManager.IsServer)
            return;

        if (player2 == null)
            return;

        // Kiểm tra Player2 đã Spawn
        if (!player2.IsSpawned)
            return;

        // Chỉ trả quyền sở hữu nếu Client vừa rời là Owner hiện tại
        if (player2.OwnerClientId == clientId)
        {
            player2.ChangeOwnership(NetworkManager.ServerClientId);

            Debug.Log("Player 2 đã trở về quyền sở hữu của Host");
        }
    }

    private void OnDestroy()
    {
        if (networkManager == null)
            return;

        // Gỡ callback
        networkManager.OnClientConnectedCallback -= OnClientConnected;
        networkManager.OnClientDisconnectCallback -= OnClientDisconnected;
    }
}