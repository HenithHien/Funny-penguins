using UnityEngine;
using UnityEngine.UI;
using Unity.Netcode;
using System.Collections;

public class DefeatPanelUI : MonoBehaviour
{
    [Header("References")]
    public GameManager gameManager;
    public GameObject defeatPanel;
    public Button playAgainButton;
    public Button mainMenuButton;

    [Header("Fade")]
    public Image fadeImage;
    public float fadeDuration = 0.5f;

    private GameManager.GameState lastState;
    private Coroutine fadeCoroutine;

    private void Start()
    {
        if (gameManager == null ||
            defeatPanel == null ||
            playAgainButton == null ||
            mainMenuButton == null ||
            fadeImage == null)
        {
            Debug.LogError("DefeatPanelUI thiếu Reference!");
            return;
        }

        defeatPanel.SetActive(false);

        // Bắt đầu bằng màn hình đen để chờ game load và spawn player xong
        if (fadeImage.TryGetComponent(out CanvasGroup cg))
        {
            cg.alpha = 1f;
        }
        SetFadeAlpha(1f);
        fadeImage.raycastTarget = true;

        playAgainButton.onClick.AddListener(OnPlayAgain);
        mainMenuButton.onClick.AddListener(OnMainMenu);

        // Main Menu chỉ Host được thấy
        if (NetworkManager.Singleton != null)
        {
            mainMenuButton.gameObject.SetActive(
                NetworkManager.Singleton.IsServer
            );
        }

        gameManager.CurrentState.OnValueChanged += OnStateChanged;

        lastState = gameManager.CurrentState.Value;

        UpdatePanel(lastState);

        StartCoroutine(WaitForGameReadyAndFadeIn());
    }

    private IEnumerator WaitForGameReadyAndFadeIn()
    {
        float elapsed = 0f;
        const float maxWaitSeconds = 5f;

        while (elapsed < maxWaitSeconds)
        {
            bool serverReady = gameManager != null &&
                               gameManager.IsSpawned &&
                               gameManager.IsLevelReady.Value;

            bool hasPlayer1 = GameObject.FindGameObjectWithTag("Player1") != null;
            bool hasPlayer2 = GameObject.FindGameObjectWithTag("Player2") != null;
            bool hasWood = GameObject.FindGameObjectWithTag("MainObject") != null;

            if (serverReady && hasPlayer1 && hasPlayer2 && hasWood)
                break;

            elapsed += Time.deltaTime;
            yield return null;
        }

        FadeToClear(fadeDuration);
    }

    private void Update()
    {
        if (gameManager == null)
            return;

        GameManager.GameState currentState =
            gameManager.CurrentState.Value;

        if (currentState != lastState)
        {
            lastState = currentState;
            UpdatePanel(currentState);
        }
    }

    private void OnStateChanged(
        GameManager.GameState oldState,
        GameManager.GameState newState)
    {
        lastState = newState;
        UpdatePanel(newState);
    }

    private void UpdatePanel(GameManager.GameState state)
    {
        if (defeatPanel == null)
            return;

        bool shouldShow =
            state == GameManager.GameState.Defeat;

        defeatPanel.SetActive(shouldShow);
    }

    // =========================
    // PLAY AGAIN
    // =========================

    private void OnPlayAgain()
    {
        Debug.Log("Play Again được nhấn!");

        if (gameManager != null)
        {
            playAgainButton.interactable = false;
            gameManager.RequestPlayAgain();
        }
    }

    private IEnumerator FadeInAfterRespawn()
    {
        // Đợi một chút để GameManager xử lý Respawn
        yield return new WaitForSeconds(0.2f);

        StartFade(0f, fadeDuration, () =>
        {
            playAgainButton.interactable = true;
        });
    }

    // =========================
    // FADE
    // =========================

    private void StartFade(
        float targetAlpha,
        float duration,
        System.Action onComplete = null)
    {
        if (fadeImage != null && fadeImage.TryGetComponent(out CanvasGroup cg))
        {
            cg.alpha = 1f;
        }

        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
        }

        fadeCoroutine = StartCoroutine(
            FadeRoutine(targetAlpha, duration, onComplete)
        );
    }

    private IEnumerator FadeRoutine(
        float targetAlpha,
        float duration,
        System.Action onComplete)
    {
        float startAlpha = fadeImage.color.a;
        float elapsed = 0f;

        fadeImage.raycastTarget = true;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float t = elapsed / duration;

            float alpha = Mathf.Lerp(
                startAlpha,
                targetAlpha,
                t
            );

            SetFadeAlpha(alpha);

            yield return null;
        }

        SetFadeAlpha(targetAlpha);

        // Chỉ chặn click khi màn hình đang tối
        fadeImage.raycastTarget = targetAlpha > 0.01f;

        fadeCoroutine = null;

        onComplete?.Invoke();
    }

    private void SetFadeAlpha(float alpha)
    {
        if (fadeImage == null)
            return;

        Color color = fadeImage.color;
        color.a = alpha;

        fadeImage.color = color;
    }

    // =========================
    // MAIN MENU
    // =========================

    private void OnMainMenu()
    {
        if (NetworkManager.Singleton == null)
            return;

        if (!NetworkManager.Singleton.IsServer)
            return;

        if (gameManager != null)
        {
            gameManager.ReturnToMainMenu();
        }
    }

    private void OnDestroy()
    {
        if (gameManager != null)
        {
            gameManager.CurrentState.OnValueChanged -=
                OnStateChanged;
        }

        playAgainButton?.onClick.RemoveListener(OnPlayAgain);
        mainMenuButton?.onClick.RemoveListener(OnMainMenu);
    }

    public void FadeToBlack(float duration)
    {
        StartFade(1f, duration);
    }

    public void FadeToClear(float duration)
    {
        StartFade(0f, duration, () =>
        {
            if (playAgainButton != null)
                playAgainButton.interactable = true;
        });
    }
}