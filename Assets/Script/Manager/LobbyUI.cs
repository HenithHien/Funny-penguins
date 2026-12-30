
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using Unity.Netcode;

public class LobbyUI : MonoBehaviour
{
    private bool hasSentInitialName = false;
    private bool isLeaving = false;
    [Header("Network")]
    public LobbyNetworkSync networkSync;

    [Header("Room Code")]
    public TMP_Text roomCodeText;

    [Header("Player 1")]
    public TMP_Text player1Name;
    public TMP_Text player1Status;

    [Header("Player 2")]
    public TMP_Text player2Name;
    public TMP_Text player2Status;

    [Header("Buttons")]
    public Button readyButton;
    public Button notReadyButton;
    public Button startButton;
    public Button leaveButton;

    [Header("Edit Name")]
    public Button editNameButton;
    public GameObject nameInputPanel;
    public TMP_InputField nameInput;
    public Button confirmNameButton;
    public Button cancelNameButton;

    private void Start()
    {
        editNameButton.onClick.AddListener(OnEditNameClicked);
        confirmNameButton.onClick.AddListener(OnConfirmNameClicked);
        cancelNameButton.onClick.AddListener(OnCancelNameClicked);

        nameInputPanel.SetActive(false);

        // Lay ten da luu tren may
        string savedName = PlayerPrefs.GetString("PlayerName", "");

        if (string.IsNullOrEmpty(savedName))
        {
            savedName = "Player";
        }

        nameInput.text = savedName;
        readyButton.onClick.AddListener(OnReadyClicked);
        notReadyButton.onClick.AddListener(OnNotReadyClicked);
        startButton.onClick.AddListener(OnStartClicked);
        leaveButton.onClick.AddListener(OnLeaveClicked);

        roomCodeText.text = GetDisplayRoomCode();

        RefreshUI();
    }

    private string GetDisplayRoomCode()
    {
        string code = SessionMigrationCoordinator.GetRoomCode();
        if (string.IsNullOrEmpty(code))
        {
            code = PlayerPrefs.GetString("RoomCode", "------");
        }

        return string.IsNullOrEmpty(code) ? "------" : code;
    }

    private void Update()
    {
        if (networkSync == null || !networkSync.IsSpawned)
            return;

        // Gui ten da luu len Server mot lan
        if (!hasSentInitialName)
        {
            string savedName =
                PlayerPrefs.GetString("PlayerName", "Player");

            networkSync.SetPlayerName(savedName);
            hasSentInitialName = true;
        }

        RefreshUI();
    }

    private void RefreshUI()
    {
        if (roomCodeText != null)
        {
            roomCodeText.text = GetDisplayRoomCode();
        }

        if (networkSync == null || !networkSync.IsSpawned)
            return;

        // PLAYER 1
        if (networkSync.player1Id.Value != ulong.MaxValue)
        {
            player1Name.text = "Player 1 (Host)";

            player1Status.text =
                networkSync.player1Ready.Value ? "Ready" : "Not Ready";
        }
        else
        {
            player1Name.text = "Player 1";
            player1Status.text = "Waiting...";
        }

        // PLAYER 2
        if (networkSync.player2Id.Value != ulong.MaxValue)
        {
            player2Name.text = "Player 2";

            player2Status.text =
                networkSync.player2Ready.Value ? "Ready" : "Not Ready";
        }
        else
        {
            player2Name.text = "Player 2";
            player2Status.text = "Waiting for player...";
        }

        // KIEM TRA TRANG THAI CUA NGUOI CHOI HIEN TAI
        bool isReady = networkSync.IsLocalPlayerReady();

        // Chi hien mot trong hai nut
        readyButton.gameObject.SetActive(!isReady);
        notReadyButton.gameObject.SetActive(isReady);

        // START GAME CHI HOST MOI THAY
        bool isHost = networkSync.IsServer;

        startButton.gameObject.SetActive(isHost);

        // Host chi duoc Start khi ca hai Ready
        startButton.interactable =
            isHost && networkSync.BothReady();
    }

    // Bam READY
    private void OnReadyClicked()
    {
        if (networkSync == null || !networkSync.IsSpawned)
            return;

        networkSync.SetReady(true);
    }

    // Bam NOT READY
    private void OnNotReadyClicked()
    {
        if (networkSync == null || !networkSync.IsSpawned)
            return;

        networkSync.SetReady(false);
    }

    // HOST BAT DAU GAME
    private void OnStartClicked()
    {
        if (!networkSync.IsServer || !networkSync.BothReady())
            return;

        NetworkManager.Singleton.SceneManager.LoadScene(
            "GameScene",
            LoadSceneMode.Single
        );
    }

    // ROI PHONG
    private async void OnLeaveClicked()
    {
        if (isLeaving)
            return;

        isLeaving = true;
        if (leaveButton != null)
            leaveButton.interactable = false;

        await SessionMigrationCoordinator.LeaveOrDeleteSessionAsync();

        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.Shutdown();
        }

        SceneManager.LoadScene("MainMenu");
    }

    // Mo bang doi ten
    private void OnEditNameClicked()
    {
        nameInputPanel.SetActive(true);

        nameInput.text = PlayerPrefs.GetString("PlayerName", "Player");
    }

    // Xac nhan ten moi
    private void OnConfirmNameClicked()
    {
        string newName = nameInput.text.Trim();

        if (string.IsNullOrEmpty(newName))
            return;

        if (newName.Length > 16)
            newName = newName.Substring(0, 16);

        PlayerPrefs.SetString("PlayerName", newName);
        PlayerPrefs.Save();

        if (networkSync != null && networkSync.IsSpawned)
        {
            networkSync.SetPlayerName(newName);
        }

        nameInputPanel.SetActive(false);
    }

    // Dong bang doi ten
    private void OnCancelNameClicked()
    {
        nameInputPanel.SetActive(false);
    }
}
