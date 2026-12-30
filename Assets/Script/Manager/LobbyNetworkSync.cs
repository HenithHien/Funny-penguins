
using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Services.Authentication;
public class LobbyNetworkSync : NetworkBehaviour
{

    // Client ID cua hai nguoi choi
    public NetworkVariable<ulong> player1Id =
        new NetworkVariable<ulong>(ulong.MaxValue);

    public NetworkVariable<ulong> player2Id =
        new NetworkVariable<ulong>(ulong.MaxValue);

    // Ten cua hai nguoi choi
    public NetworkVariable<FixedString32Bytes> player1Name =
        new NetworkVariable<FixedString32Bytes>(
            "Player 1"
        );

    public NetworkVariable<FixedString32Bytes> player2Name =
        new NetworkVariable<FixedString32Bytes>(
            "Player 2"
        );

    // Trang thai Ready
    public NetworkVariable<bool> player1Ready =
        new NetworkVariable<bool>(false);

    public NetworkVariable<bool> player2Ready =
        new NetworkVariable<bool>(false);

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            NetworkManager.OnClientConnectedCallback += OnClientConnected;
            NetworkManager.OnClientDisconnectCallback += OnClientDisconnected;

            RefreshPlayers();
        }

        if (IsClient && AuthenticationService.Instance.IsSignedIn)
        {
            RegisterUnityPlayerIdServerRpc(AuthenticationService.Instance.PlayerId);
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RegisterUnityPlayerIdServerRpc(
        string unityPlayerId,
        RpcParams rpcParams = default)
    {
        SessionMigrationCoordinator.RegisterClientUnityPlayerId(
            rpcParams.Receive.SenderClientId,
            unityPlayerId
        );
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer && NetworkManager != null)
        {
            NetworkManager.OnClientConnectedCallback -= OnClientConnected;
            NetworkManager.OnClientDisconnectCallback -= OnClientDisconnected;
        }
    }

    // Khi co nguoi choi ket noi
    private void OnClientConnected(ulong clientId)
    {
        RefreshPlayers();
    }

    // Khi co nguoi choi roi phong
    private void OnClientDisconnected(ulong clientId)
    {
        if (clientId != NetworkManager.ServerClientId)
        {
            _ = SessionMigrationCoordinator.RemoveDisconnectedPlayerAsync(clientId);
        }

        RefreshPlayers();
    }

    // Sap xep Host vao Player 1, Client vao Player 2
    private void RefreshPlayers()
    {
        List<ulong> clients = new List<ulong>(
            NetworkManager.ConnectedClientsIds
        );

        ulong newPlayer1 = ulong.MaxValue;
        ulong newPlayer2 = ulong.MaxValue;

        if (clients.Contains(NetworkManager.ServerClientId))
        {
            newPlayer1 = NetworkManager.ServerClientId;
        }

        for (int i = 0; i < clients.Count; i++)
        {
            if (clients[i] != NetworkManager.ServerClientId)
            {
                newPlayer2 = clients[i];
                break;
            }
        }

        // Neu nguoi choi thay doi thi reset Ready
        if (player1Id.Value != newPlayer1)
        {
            player1Id.Value = newPlayer1;
            player1Ready.Value = false;
            player1Name.Value = "Player 1";
        }

        if (player2Id.Value != newPlayer2)
        {
            player2Id.Value = newPlayer2;
            player2Ready.Value = false;
            player2Name.Value = "Player 2";
        }
    }

    // Nguoi choi bam Ready
    public void SetReady(bool ready)
    {
        if (!IsSpawned) return;

        // Host co the thay doi truc tiep tren Server
        if (IsServer)
        {
            UpdateReady(NetworkManager.LocalClientId, ready);
        }
        else
        {
            SetReadyServerRpc(ready);
        }
    }

    // Client gui yeu cau len Host
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void SetReadyServerRpc(
        bool ready,
        RpcParams rpcParams = default)
    {
        ulong senderId = rpcParams.Receive.SenderClientId;

        UpdateReady(senderId, ready);
    }

    // Chi thay doi Ready cua dung nguoi gui yeu cau
    private void UpdateReady(ulong clientId, bool ready)
    {
        if (!IsServer) return;

        if (clientId == player1Id.Value)
        {
            player1Ready.Value = ready;
        }
        else if (clientId == player2Id.Value)
        {
            player2Ready.Value = ready;
        }
    }

    // Kiem tra ca hai da Ready chua
    public bool BothReady()
    {
        return player1Id.Value != ulong.MaxValue
            && player2Id.Value != ulong.MaxValue
            && player1Ready.Value
            && player2Ready.Value;
    }

    // Lay trang thai Ready cua nguoi dang choi tren may hien tai
    public bool IsLocalPlayerReady()
    {
        ulong localId = NetworkManager.LocalClientId;

        if (localId == player1Id.Value)
            return player1Ready.Value;

        if (localId == player2Id.Value)
            return player2Ready.Value;

        return false;
    }

    // Kiem tra may hien tai la Player 1 hay Player 2
    public bool IsLocalPlayer1()
    {
        return NetworkManager.LocalClientId == player1Id.Value;
    }

    // Nguoi choi doi ten
    public void SetPlayerName(string newName)
    {
        if (!IsSpawned) return;

        newName = newName.Trim();

        if (string.IsNullOrEmpty(newName))
            return;

        if (newName.Length > 16)
            newName = newName.Substring(0, 16);

        FixedString32Bytes nameValue = new FixedString32Bytes(newName);

        // Host cap nhat truc tiep
        if (IsServer)
        {
            UpdatePlayerName(NetworkManager.LocalClientId, nameValue);
        }
        else
        {
            SetPlayerNameServerRpc(nameValue);
        }
    }

    // Client gui ten len Host
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void SetPlayerNameServerRpc(
        FixedString32Bytes newName,
        RpcParams rpcParams = default)
    {
        ulong senderId = rpcParams.Receive.SenderClientId;

        UpdatePlayerName(senderId, newName);
    }

    // Host cap nhat ten dung nguoi choi
    private void UpdatePlayerName(
        ulong clientId,
        FixedString32Bytes newName)
    {
        if (!IsServer) return;

        if (clientId == player1Id.Value)
        {
            player1Name.Value = newName;
        }
        else if (clientId == player2Id.Value)
        {
            player2Name.Value = newName;
        }
    }
}
