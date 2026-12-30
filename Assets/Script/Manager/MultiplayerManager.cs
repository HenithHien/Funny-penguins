
using UnityEngine;
using TMPro;
using Unity.Services.Core;
using Unity.Services.Authentication;
using Unity.Services.Multiplayer;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using Unity.Netcode;
using UnityEngine.SceneManagement;

public class MultiplayerManager : MonoBehaviour
{
    public static string CurrentJoinCode;

    [Header("UI")]
    public TMP_InputField joinCodeInput;
    public TMP_Text joinCodeText;
    public TMP_Text statusText;

    [Header("Join Room Panel")]
    public GameObject joinRoomPanel;

    private ISession currentSession;
    private bool isBusy = false;

    /// <summary>
    /// Xác định Authentication Profile cho phiên bản đang chạy.
    /// Đối với Clone (ParrelSync), sử dụng profile riêng biệt để tránh xung đột PlayerID với Host.
    /// </summary>
    private string GetProfileName()
    {
        string profile = "Primary";

#if UNITY_EDITOR
        if (ParrelSync.ClonesManager.IsClone())
        {
            // Lấy custom argument từ ParrelSync nếu có
            string customArgument = ParrelSync.ClonesManager.GetArgument();
            if (!string.IsNullOrEmpty(customArgument))
            {
                profile = customArgument;
            }
            else
            {
                // Tự động gán profile dựa trên tên thư mục clone (ví dụ: clone_0, clone_1,...)
                string projectPath = ParrelSync.ClonesManager.GetCurrentProjectPath();
                string folderName = System.IO.Path.GetFileName(projectPath);
                int cloneIndex = folderName.IndexOf("_clone", StringComparison.OrdinalIgnoreCase);
                if (cloneIndex >= 0)
                {
                    profile = folderName.Substring(cloneIndex + 1); // "clone_0", "clone_1", ...
                }
                else
                {
                    profile = "Clone";
                }
            }

        }
#else
        // Khi chạy bản Build trên cùng máy tính, có thể truyền qua dòng lệnh: -profile <ten_profile>
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i].Equals("-profile", StringComparison.OrdinalIgnoreCase))
            {
                profile = args[i + 1];
                break;
            }
        }
#endif

        // Chuẩn hóa tên profile: chỉ gồm a-z, A-Z, 0-9, '-', '_' và tối đa 30 ký tự (theo chuẩn Unity Authentication)
        profile = Regex.Replace(profile, @"[^a-zA-Z0-9_-]", "");
        if (profile.Length > 30)
        {
            profile = profile.Substring(0, 30);
        }

        if (string.IsNullOrEmpty(profile))
        {
            profile = "Primary";
        }

        return profile;
    }

    private async Task InitializeServices()
    {
        string profile = GetProfileName();

        // Khởi tạo Unity Services kèm Profile tương ứng
        if (UnityServices.State != ServicesInitializationState.Initialized)
        {
            InitializationOptions options = new InitializationOptions();
            options.SetProfile(profile);
            await UnityServices.InitializeAsync(options);
        }
        else
        {
            // Nếu Services đã init trước đó nhưng chưa đăng nhập hoặc profile khác
            if (!AuthenticationService.Instance.IsSignedIn)
            {
                if (AuthenticationService.Instance.Profile != profile)
                {
                    AuthenticationService.Instance.SwitchProfile(profile);
                }
            }
        }

        // Đăng nhập ẩn danh
        if (!AuthenticationService.Instance.IsSignedIn)
        {
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        Debug.Log($"[MultiplayerManager] Services Initialized. Profile: '{AuthenticationService.Instance.Profile}', PlayerID: '{AuthenticationService.Instance.PlayerId}'");
    }

    // HOST: Tạo phòng
    public async void CreateRoom()
    {
        if (isBusy) return;

        // Kiểm tra NetworkManager
        if (NetworkManager.Singleton == null)
        {
            if (statusText != null) statusText.text = "Khong tim thay NetworkManager!";
            Debug.LogError("NetworkManager.Singleton is NULL!");
            return;
        }

        isBusy = true;
        if (statusText != null) statusText.text = "Dang tao phong...";

        try
        {
            await InitializeServices();
            await SessionMigrationCoordinator.LeaveOrDeleteSessionAsync();
            currentSession = null;

            SessionOptions options = new SessionOptions
            {
                MaxPlayers = 2
            }
            .WithRelayNetwork()
            .WithHostMigration(new LobbyOnlyMigrationDataHandler());

            currentSession = await MultiplayerService.Instance.CreateSessionAsync(options);
            SessionMigrationCoordinator.RegisterSession(currentSession);
            CurrentJoinCode = currentSession.Code;

            if (joinCodeText != null) joinCodeText.text = CurrentJoinCode;
            if (statusText != null) statusText.text = "Tao phong thanh cong!";

            PlayerPrefs.SetString("RoomCode", currentSession.Code);
            PlayerPrefs.Save();

            Debug.Log("[HOST] Tạo phòng thành công! Join Code: " + currentSession.Code);

            // Host chuyển sang scene Lobby
            NetworkManager.Singleton.SceneManager.LoadScene(
                "Lobby",
                LoadSceneMode.Single
            );
        }
        catch (Exception e)
        {
            if (statusText != null) statusText.text = "Mã lỗi khi tạo phòng!";
            Debug.LogError("[HOST] Tạo phòng thất bại: " + e);
        }
        finally
        {
            isBusy = false;
        }
    }

    // CLIENT: Tham gia phòng bằng Join Code
    public async void JoinRoom()
    {
        if (isBusy) return;

        if (joinCodeInput == null)
        {
            Debug.LogError("joinCodeInput chưa được gán!");
            return;
        }

        string joinCode = joinCodeInput.text.Trim();
        if (string.IsNullOrEmpty(joinCode))
        {
            if (statusText != null) statusText.text = "Join Code đang trống!";
            Debug.LogError("Join Code đang trống!");
            return;
        }

        isBusy = true;
        if (statusText != null) statusText.text = "Đang tham gia phòng...";

        try
        {
            // Khởi tạo Services với profile riêng của Client trước
            await InitializeServices();
            await SessionMigrationCoordinator.LeaveOrDeleteSessionAsync();
            currentSession = null;

            Debug.Log($"[CLIENT] Đang tham gia phòng với Code: {joinCode} (Profile: {AuthenticationService.Instance.Profile}, PlayerID: {AuthenticationService.Instance.PlayerId})...");

            JoinSessionOptions options = new JoinSessionOptions()
                .WithHostMigration(new LobbyOnlyMigrationDataHandler());

            currentSession = await MultiplayerService.Instance.JoinSessionByCodeAsync(
                joinCode,
                options
            );
            SessionMigrationCoordinator.RegisterSession(currentSession);
            CurrentJoinCode = currentSession.Code;
            PlayerPrefs.SetString("RoomCode", currentSession.Code);
            PlayerPrefs.Save();

            if (statusText != null) statusText.text = "Vào phòng thành công!";
            Debug.Log($"[CLIENT] Vào phòng thành công! Session ID: {currentSession.Id}");

            CloseJoinRoomPanel();
        }
        catch (Exception e)
        {
            if (statusText != null) statusText.text = "Vào phòng thất bại!";
            Debug.LogError("[CLIENT] Vào phòng thất bại: " + e);
        }
        finally
        {
            isBusy = false;
        }
    }

    // Mở panel nhập Join Code
    public void OpenJoinRoomPanel()
    {
        if (joinRoomPanel != null)
            joinRoomPanel.SetActive(true);
    }

    // Đóng panel
    public void CloseJoinRoomPanel()
    {
        if (joinRoomPanel != null)
            joinRoomPanel.SetActive(false);
    }

    private void OnApplicationQuit()
    {
        _ = SessionMigrationCoordinator.LeaveOrDeleteSessionAsync();
    }

    public class KeepNetworkManager : MonoBehaviour
    {
        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
        }
    }

    private sealed class LobbyOnlyMigrationDataHandler : IMigrationDataHandler
    {
        public byte[] Generate()
        {
            return Array.Empty<byte>();
        }

        public void Apply(byte[] migrationData)
        {
        }
    }
}

public static class SessionMigrationCoordinator
{
    private static ISession session;
    private static readonly Dictionary<ulong, string> clientUnityPlayerIds =
        new Dictionary<ulong, string>();

    public static void RegisterSession(ISession newSession)
    {
        if (newSession == null)
        {
            Debug.LogError("Không thể theo dõi migration của session null.");
            return;
        }

        if (session == newSession)
            return;

        UnsubscribeFromSession();
        session = newSession;
        session.SessionMigrated += OnSessionMigrated;
        session.Network.MigrationFailed += OnMigrationFailed;
    }

    private static void OnSessionMigrated()
    {
        if (session == null)
            return;

        if (!string.IsNullOrEmpty(session.Code))
        {
            MultiplayerManager.CurrentJoinCode = session.Code;
        }

        if (!session.IsHost)
            return;

        NetworkManager networkManager = NetworkManager.Singleton;
        if (networkManager == null ||
            !networkManager.IsListening ||
            !networkManager.IsServer)
        {
            Debug.LogError(
                "Host migration hoàn tất nhưng NetworkManager mới chưa sẵn sàng làm Server."
            );
            return;
        }

        if (SceneManager.GetActiveScene().name == "Lobby")
            return;

        GameManager.DespawnAllRemainingLevelObjects();

        SceneEventProgressStatus status =
            networkManager.SceneManager.LoadScene(
                "Lobby",
                LoadSceneMode.Single
            );

        if (status != SceneEventProgressStatus.Started)
        {
            Debug.LogError(
                "Không thể đưa host mới về Lobby sau host migration: " +
                status
            );
        }
    }

    private static async void OnMigrationFailed(SessionError error)
    {
        Debug.LogError("Host migration thất bại: " + error);

        GameManager.DespawnAllRemainingLevelObjects();
        await LeaveOrDeleteSessionAsync();

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
        {
            NetworkManager.Singleton.Shutdown();
        }

        if (SceneManager.GetActiveScene().name != "MainMenu")
        {
            SceneManager.LoadScene("MainMenu");
        }
    }

    private static void UnsubscribeFromSession()
    {
        clientUnityPlayerIds.Clear();

        if (session == null)
            return;

        session.SessionMigrated -= OnSessionMigrated;
        session.Network.MigrationFailed -= OnMigrationFailed;
        session = null;
    }

    public static void RegisterClientUnityPlayerId(ulong clientId, string unityPlayerId)
    {
        if (string.IsNullOrEmpty(unityPlayerId))
            return;

        clientUnityPlayerIds[clientId] = unityPlayerId;
    }

    public static async Task RemoveDisconnectedPlayerAsync(ulong clientId)
    {
        bool hadMappedId = clientUnityPlayerIds.TryGetValue(clientId, out string unityPlayerId);
        if (hadMappedId)
        {
            clientUnityPlayerIds.Remove(clientId);
        }

        if (session == null || !session.IsHost)
            return;

        try
        {
            if (hadMappedId && !string.IsNullOrEmpty(unityPlayerId))
            {
                await session.AsHost().RemovePlayerAsync(unityPlayerId);
                Debug.Log($"[Session] Đã xóa player {unityPlayerId} khỏi session ngay khi rời phòng.");
                return;
            }

            // Fallback khi client ngắt kết nối trước khi kịp gửi PlayerId
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || nm.ConnectedClientsIds.Count <= 1)
            {
                string localPlayerId = AuthenticationService.Instance.IsSignedIn
                    ? AuthenticationService.Instance.PlayerId
                    : null;

                List<string> playersToRemove = new List<string>();
                foreach (IReadOnlyPlayer player in session.Players)
                {
                    if (!string.IsNullOrEmpty(player.Id) && player.Id != localPlayerId)
                    {
                        playersToRemove.Add(player.Id);
                    }
                }

                foreach (string id in playersToRemove)
                {
                    await session.AsHost().RemovePlayerAsync(id);
                    Debug.Log($"[Session] Đã xóa player {id} khỏi session.");
                }
            }
        }
        catch (Exception e)
        {
            // Có thể player đã tự LeaveAsync() xong trước đó
            Debug.LogWarning("[Session] RemovePlayerAsync: " + e.Message);
        }
    }

    public static string GetRoomCode()
    {
        if (session != null && !string.IsNullOrEmpty(session.Code))
        {
            return session.Code;
        }

        return MultiplayerManager.CurrentJoinCode;
    }

    public static async Task LeaveOrDeleteSessionAsync()
    {
        ISession targetSession = session;
        UnsubscribeFromSession();

        MultiplayerManager.CurrentJoinCode = null;
        PlayerPrefs.DeleteKey("RoomCode");
        PlayerPrefs.Save();

        if (targetSession == null)
            return;

        try
        {
            if (targetSession.IsHost && targetSession.Players.Count <= 1)
            {
                await targetSession.AsHost().DeleteAsync();
                Debug.Log("[Session] Đã xóa phòng vì tất cả người chơi đã rời.");
            }
            else
            {
                await targetSession.LeaveAsync();
                Debug.Log("[Session] Đã rời phòng.");
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Session] Lỗi khi rời/xóa phòng: " + e.Message);
        }
    }
}
