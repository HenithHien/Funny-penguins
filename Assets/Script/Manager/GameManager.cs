using UnityEngine;
using Unity.Netcode;
using UnityEngine.SceneManagement;
using System.Collections;

public class GameManager : NetworkBehaviour
{
    public enum GameState
    {
        Playing,
        Victory,
        Defeat
    }

    [Header("Player Prefabs")]
    public NetworkObject playerPrefab;

    [Header("Wood Prefab")]
    public NetworkObject woodPrefab;

    [Header("Spawn Points")]
    public Transform player1SpawnPoint;
    public Transform player2SpawnPoint;
    public Transform woodSpawnPoint;

    [Header("Spawned Objects")]
    public NetworkObject player1;
    public NetworkObject player2;
    public NetworkObject wood;

    [Header("Defeat UI")]
    public DefeatPanelUI defeatUI;
    public float fadeDuration = 0.5f;

    [Header("Level")]
    public int levelNumber = 1;

    public NetworkVariable<GameState> CurrentState =
        new NetworkVariable<GameState>(
            GameState.Playing,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public NetworkVariable<bool> IsLevelReady =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private bool isRestarting;
    private bool isReturningToLobby;

    private Vector3 player1RespawnPosition;
    private Quaternion player1RespawnRotation;
    private Vector3 player2RespawnPosition;
    private Quaternion player2RespawnRotation;
    private Vector3 woodRespawnPosition;
    private Quaternion woodRespawnRotation;

    // =========================================
    // NETWORK SPAWN
    // =========================================

    public override void OnNetworkSpawn()
    {
        if (!IsServer)
            return;

        InitializeRespawnPoints();
        CurrentState.Value = GameState.Playing;
        IsLevelReady.Value = false;

        SpawnPlayer1();
        SpawnWood();

        NetworkManager.OnClientConnectedCallback += OnClientConnected;
        NetworkManager.OnClientDisconnectCallback += OnClientDisconnected;

        foreach (ulong clientId in NetworkManager.ConnectedClientsIds)
        {
            if (clientId != NetworkManager.ServerClientId)
            {
                SpawnPlayer2(clientId);
                break;
            }
        }

        SetupWood();
        IsLevelReady.Value = true;
    }

    private void InitializeRespawnPoints()
    {
        if (player1SpawnPoint != null)
        {
            player1RespawnPosition = player1SpawnPoint.position;
            player1RespawnRotation = player1SpawnPoint.rotation;
        }

        if (player2SpawnPoint != null)
        {
            player2RespawnPosition = player2SpawnPoint.position;
            player2RespawnRotation = player2SpawnPoint.rotation;
        }

        if (woodSpawnPoint != null)
        {
            woodRespawnPosition = woodSpawnPoint.position;
            woodRespawnRotation = woodSpawnPoint.rotation;
        }
    }

    public override void OnNetworkDespawn()
    {
        if (NetworkManager != null)
        {
            NetworkManager.OnClientConnectedCallback -=
                OnClientConnected;
            NetworkManager.OnClientDisconnectCallback -=
                OnClientDisconnected;
        }

        if (IsServer)
        {
            DespawnLevelObjects();
        }
    }

    private void OnClientConnected(ulong clientId)
    {
        if (!IsServer)
            return;

        if (clientId == NetworkManager.ServerClientId)
            return;

        if (player2 != null && player2.IsSpawned)
            return;

        SpawnPlayer2(clientId);

        SetupWood();
    }

    private void OnClientDisconnected(ulong clientId)
    {
        if (!IsServer ||
            clientId == NetworkManager.ServerClientId ||
            isReturningToLobby)
        {
            return;
        }

        _ = SessionMigrationCoordinator.RemoveDisconnectedPlayerAsync(clientId);

        Debug.LogWarning(
            "Người chơi đã rời trận. Đưa người chơi còn lại về Lobby."
        );
        ReturnToLobby();
    }

    private void ReturnToLobby()
    {
        if (!IsServer ||
            NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsListening ||
            isReturningToLobby)
        {
            return;
        }

        isReturningToLobby = true;
        DespawnLevelObjects();
        DespawnAllRemainingLevelObjects();

        SceneEventProgressStatus status = NetworkManager.SceneManager.LoadScene(
            "Lobby",
            LoadSceneMode.Single
        );

        if (status != SceneEventProgressStatus.Started)
        {
            isReturningToLobby = false;
            Debug.LogError("Không thể đưa người chơi còn lại về Lobby: " + status);
        }
    }

    // =========================================
    // SPAWN PLAYER
    // =========================================

    private void SpawnPlayer1()
    {
        if (playerPrefab == null || player1SpawnPoint == null)
        {
            Debug.LogError("Thiếu Player Prefab hoặc Player1 Spawn Point!");
            return;
        }

        if (player1 != null && player1.IsSpawned)
            return;

        player1 = Instantiate(
            playerPrefab,
            player1RespawnPosition,
            player1RespawnRotation
        );
        player1.name = "Player1";

        player1.SpawnAsPlayerObject(NetworkManager.ServerClientId);

        Debug.Log(
            "[SERVER] Player1 Spawned. ID: " +
            player1.NetworkObjectId
        );
    }

    private void SpawnPlayer2(ulong clientId)
    {
        if (playerPrefab == null || player2SpawnPoint == null)
        {
            Debug.LogError("Thiếu Player Prefab hoặc Player2 Spawn Point!");
            return;
        }

        if (player2 != null && player2.IsSpawned)
            return;

        player2 = Instantiate(
            playerPrefab,
            player2RespawnPosition,
            player2RespawnRotation
        );
        player2.name = "Player2";

        player2.SpawnAsPlayerObject(clientId);

        Debug.Log(
            "[SERVER] Player2 Spawned. Owner: " +
            clientId +
            " | ID: " +
            player2.NetworkObjectId
        );

        SetupWood();
    }
    // =========================================
    // SPAWN WOOD
    // =========================================

    private void SpawnWood()
    {
        if (wood != null && wood.IsSpawned)
            return;

        if (woodPrefab == null || woodSpawnPoint == null)
        {
            Debug.LogError("Thiếu Wood Prefab hoặc SpawnPoint!");
            return;
        }

        wood = Instantiate(
            woodPrefab,
            woodRespawnPosition,
            woodRespawnRotation
        );

        wood.Spawn();

        Debug.Log("Spawn Wood");
    }

    private void SetupWood()
    {
        if (wood == null || !wood.IsSpawned)
            return;

        WoodSupport support =
            wood.GetComponent<WoodSupport>();

        if (support == null)
        {
            Debug.LogError("Wood thiếu WoodSupport!");
            return;
        }

        support.gameManager = this;

        NetworkObjectReference p1Ref =
            player1 != null && player1.IsSpawned
                ? new NetworkObjectReference(player1)
                : default;

        NetworkObjectReference p2Ref =
            player2 != null && player2.IsSpawned
                ? new NetworkObjectReference(player2)
                : default;

        support.SyncPlayerCollidersRpc(p1Ref, p2Ref);
    }

    // =========================================
    // VICTORY
    // =========================================

    public void WinLevel()
    {
        if (!IsServer)
            return;

        if (CurrentState.Value != GameState.Playing)
            return;

        CurrentState.Value = GameState.Victory;

        SaveProgress();

        Debug.Log("VICTORY!");
    }

    public void ResumeGameplayAfterTeleport()
    {
        if (!IsServer ||
            CurrentState.Value != GameState.Victory)
        {
            return;
        }

        CurrentState.Value = GameState.Playing;
    }

    private void SaveProgress()
    {
        int highestCompleted =
            PlayerPrefs.GetInt("HighestCompletedLevel", 0);

        int unlockedLevel =
            PlayerPrefs.GetInt("UnlockedLevel", 1);

        if (levelNumber > highestCompleted)
        {
            PlayerPrefs.SetInt(
                "HighestCompletedLevel",
                levelNumber
            );
        }

        if (levelNumber + 1 > unlockedLevel)
        {
            PlayerPrefs.SetInt(
                "UnlockedLevel",
                levelNumber + 1
            );
        }

        PlayerPrefs.Save();

        Debug.Log("Đã lưu tiến trình!");
    }

    // =========================================
    // DEFEAT
    // =========================================

    public void LoseLevel()
    {
        if (!IsServer)
            return;

        if (CurrentState.Value != GameState.Playing)
            return;

        SaveCurrentCheckpoints();
        CurrentState.Value = GameState.Defeat;
        DespawnLevelObjects();

        Debug.Log("DEFEAT!");
    }

    private void SaveCurrentCheckpoints()
    {
        SavePlayerCheckpoint(
            player1,
            ref player1RespawnPosition,
            ref player1RespawnRotation
        );
        SavePlayerCheckpoint(
            player2,
            ref player2RespawnPosition,
            ref player2RespawnRotation
        );

        if (wood != null && wood.IsSpawned)
        {
            WoodCheckpoint checkpoint =
                wood.GetComponent<WoodCheckpoint>();

            if (checkpoint != null)
            {
                woodRespawnPosition = checkpoint.CheckpointPosition.Value;
                woodRespawnRotation = Quaternion.Euler(
                    checkpoint.CheckpointEulerAngles.Value
                );
            }
        }
    }

    private static void SavePlayerCheckpoint(
        NetworkObject player,
        ref Vector3 respawnPosition,
        ref Quaternion respawnRotation)
    {
        if (player == null || !player.IsSpawned)
            return;

        PlayerCheckpoint checkpoint =
            player.GetComponent<PlayerCheckpoint>();

        if (checkpoint == null)
            return;

        respawnPosition = checkpoint.CheckpointPosition.Value;
        respawnRotation = Quaternion.Euler(
            checkpoint.CheckpointEulerAngles.Value
        );
    }

    private void DespawnLevelObjects()
    {
        DespawnLevelObject(ref player1);
        DespawnLevelObject(ref player2);
        DespawnLevelObject(ref wood);
    }

    private static void DespawnLevelObject(ref NetworkObject networkObject)
    {
        if (networkObject != null && networkObject.IsSpawned)
            networkObject.Despawn(true);

        networkObject = null;
    }

    // =========================================
    // PLAY AGAIN
    // =========================================

    public void RequestPlayAgain()
    {
        RequestPlayAgainRpc();
    }

    [Rpc(
        SendTo.Server,
        InvokePermission = RpcInvokePermission.Everyone
    )]
    private void RequestPlayAgainRpc()
    {
        if (!IsServer)
            return;

        if (CurrentState.Value != GameState.Defeat)
            return;

        if (isRestarting)
            return;

        StartCoroutine(RestartSequence());
    }

    private IEnumerator RestartSequence()
    {
        isRestarting = true;

        Debug.Log("Restarting...");

        // Fade tối tất cả Client và Host
        FadeOutClientRpc(fadeDuration);

        // Chờ màn hình tối hoàn toàn
        yield return new WaitForSeconds(fadeDuration);

        if (!SpawnLevelObjects())
        {
            FadeInClientRpc(fadeDuration);
            yield return new WaitForSeconds(fadeDuration);
            isRestarting = false;
            yield break;
        }

        // Reset GameState
        CurrentState.Value = GameState.Playing;

        Debug.Log("RESPAWN COMPLETE!");

        // Fade sáng lại tất cả Client
        FadeInClientRpc(fadeDuration);

        yield return new WaitForSeconds(fadeDuration);

        isRestarting = false;
    }

    private bool SpawnLevelObjects()
    {
        SpawnPlayer1();
        SpawnWood();

        bool expectsPlayer2 = false;
        foreach (ulong clientId in NetworkManager.ConnectedClientsIds)
        {
            if (clientId == NetworkManager.ServerClientId)
                continue;

            expectsPlayer2 = true;
            SpawnPlayer2(clientId);
            break;
        }

        SetupWood();

        bool spawnedSuccessfully =
            player1 != null &&
            player1.IsSpawned &&
            wood != null &&
            wood.IsSpawned &&
            (!expectsPlayer2 ||
             (player2 != null && player2.IsSpawned));

        if (!spawnedSuccessfully)
        {
            Debug.LogError("Không thể spawn lại đầy đủ player và wood.");
            DespawnLevelObjects();
        }

        return spawnedSuccessfully;
    }

    // =========================================
    // FADE RPC
    // =========================================

    [ClientRpc]
    private void FadeOutClientRpc(float duration)
    {
        if (defeatUI != null)
        {
            defeatUI.FadeToBlack(duration);
        }
    }

    [ClientRpc]
    private void FadeInClientRpc(float duration)
    {
        if (defeatUI != null)
        {
            defeatUI.FadeToClear(duration);
        }
    }

    // =========================================
    // MAIN MENU
    // =========================================

    public void ReturnToMainMenu()
    {
        if (!IsServer)
            return;

        DespawnLevelObjects();
        DespawnAllRemainingLevelObjects();

        NetworkManager.SceneManager.LoadScene(
            "MainMenu",
            LoadSceneMode.Single
        );
    }

    public static void DespawnAllRemainingLevelObjects()
    {
        NetworkManager networkManager = NetworkManager.Singleton;
        bool isServer = networkManager != null && networkManager.IsServer;

        PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        foreach (PlayerController player in players)
        {
            if (player == null) continue;

            if (player.TryGetComponent(out NetworkObject netObj) && netObj.IsSpawned)
            {
                if (isServer)
                    netObj.Despawn(true);
            }
            else
            {
                Destroy(player.gameObject);
            }
        }

        WoodSupport[] woods = FindObjectsByType<WoodSupport>(FindObjectsSortMode.None);
        foreach (WoodSupport woodObj in woods)
        {
            if (woodObj == null) continue;

            if (woodObj.TryGetComponent(out NetworkObject netObj) && netObj.IsSpawned)
            {
                if (isServer)
                    netObj.Despawn(true);
            }
            else
            {
                Destroy(woodObj.gameObject);
            }
        }
    }
}