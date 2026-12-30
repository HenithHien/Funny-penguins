
using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;

public class KeyTeleport : NetworkBehaviour
{
    [Header("Game Manager")]
    public GameManager gameManager;

    [Header("Tags")]
    public string player1Tag = "Player1";
    public string player2Tag = "Player2";
    public string mainObjectTag = "MainObject";

    [Header("Destinations")]
    public Transform player1Destination;
    public Transform player2Destination;
    public Transform woodDestination;

    [Header("Animation Settings")]
    public float shrinkDuration = 1f;
    public float growDuration = 1f;
    public float spinSpeed = 720f;
    public float tinyScale = 0.05f;

    [Header("Trigger Delay")]
    public float triggerDelay = 1f;

    [Header("Camera Fade")]
    public CanvasGroup fadePanel;
    public float fadeDuration = 0.8f;

    private bool activated = false;
    private bool startingTeleport = false;

    // Lưu tất cả Collider đang nằm trong vùng Key
    private Dictionary<GameObject, HashSet<Collider2D>> detectedObjects =
        new Dictionary<GameObject, HashSet<Collider2D>>();

    private readonly List<Transform> localOwnedObjects = new List<Transform>();
    private readonly List<Vector3> localOriginalScales = new List<Vector3>();
    private readonly List<Quaternion> localOriginalRotations = new List<Quaternion>();

    // Lưu tất cả Rigidbody2D của cả object con thuộc quyền sở hữu cục bộ
    private readonly List<Rigidbody2D> rigidbodies = new List<Rigidbody2D>();
    private readonly List<bool> originalSimulated = new List<bool>();

    private Coroutine visualCoroutine;
    private bool isVisualPhaseRunning = false;

    private void Start()
    {
    }

    // Tìm object có tag phù hợp từ Collider hoặc các object cha
    GameObject GetTaggedObject(Collider2D other)
    {
        Transform current = other.transform;

        while (current != null)
        {
            if (current.CompareTag(player1Tag) ||
                current.CompareTag(player2Tag) ||
                current.CompareTag(mainObjectTag))
            {
                return current.gameObject;
            }

            current = current.parent;
        }

        // Kiểm tra thêm Rigidbody nếu cần
        if (other.attachedRigidbody != null)
        {
            GameObject obj = other.attachedRigidbody.gameObject;

            if (obj.CompareTag(player1Tag) ||
                obj.CompareTag(player2Tag) ||
                obj.CompareTag(mainObjectTag))
            {
                return obj;
            }
        }

        return null;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!IsServer) return;
        if (activated || startingTeleport) return;

        GameObject obj = GetTaggedObject(other);

        if (obj == null) return;

        if (!detectedObjects.ContainsKey(obj))
        {
            detectedObjects.Add(obj, new HashSet<Collider2D>());
        }

        detectedObjects[obj].Add(other);

        CheckAllObjects();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!IsServer) return;
        if (activated || startingTeleport) return;

        GameObject obj = GetTaggedObject(other);

        if (obj == null) return;

        if (detectedObjects.ContainsKey(obj))
        {
            detectedObjects[obj].Remove(other);

            if (detectedObjects[obj].Count == 0)
            {
                detectedObjects.Remove(obj);
            }
        }
    }

    void CheckAllObjects()
    {
        if (!IsServer)
            return;

        if (gameManager == null)
            return;

        if (gameManager.CurrentState.Value != GameManager.GameState.Playing)
            return;

        GameObject player1 = GameObject.FindGameObjectWithTag(player1Tag);
        GameObject player2 = GameObject.FindGameObjectWithTag(player2Tag);
        GameObject wood = GameObject.FindGameObjectWithTag(mainObjectTag);

        if (player1 == null || player2 == null || wood == null)
            return;

        bool hasPlayer1 = detectedObjects.ContainsKey(player1);
        bool hasPlayer2 = detectedObjects.ContainsKey(player2);
        bool hasWood = detectedObjects.ContainsKey(wood);

        if (hasPlayer1 && hasPlayer2 && hasWood)
        {
            startingTeleport = true;

            // Báo thắng cho GameManager
            gameManager.WinLevel();

            StartCoroutine(TeleportSequence());
        }
    }

    IEnumerator TeleportSequence()
    {
        yield return new WaitForSeconds(triggerDelay);

        GameObject player1 = GameObject.FindGameObjectWithTag(player1Tag);
        GameObject player2 = GameObject.FindGameObjectWithTag(player2Tag);
        GameObject wood = GameObject.FindGameObjectWithTag(mainObjectTag);

        if (player1 == null || player2 == null || wood == null)
        {
            Debug.LogWarning("Missing Player or MainObject!");
            startingTeleport = false;
            yield break;
        }

        if (player1Destination == null ||
            player2Destination == null ||
            woodDestination == null)
        {
            Debug.LogWarning("Missing teleport destination!");
            startingTeleport = false;
            yield break;
        }

        if (fadePanel == null)
        {
            Debug.LogWarning("Please assign Fade Panel!");
            startingTeleport = false;
            yield break;
        }

        PlayerCheckpoint[] playerCheckpoints =
        {
            player1.GetComponent<PlayerCheckpoint>(),
            player2.GetComponent<PlayerCheckpoint>()
        };

        if (playerCheckpoints[0] == null || playerCheckpoints[1] == null)
        {
            Debug.LogError(
                "Both players need PlayerCheckpoint to teleport safely."
            );
            startingTeleport = false;
            yield break;
        }

        WoodCheckpoint woodCheckpoint =
            wood.GetComponent<WoodCheckpoint>();

        if (woodCheckpoint == null)
        {
            Debug.LogError("Wood needs WoodCheckpoint to save its destination.");
            startingTeleport = false;
            yield break;
        }

        NetworkObject player1NetObj = player1.GetComponent<NetworkObject>();
        NetworkObject player2NetObj = player2.GetComponent<NetworkObject>();
        NetworkObject woodNetObj = wood.GetComponent<NetworkObject>();

        if (player1NetObj == null || player2NetObj == null || woodNetObj == null)
        {
            Debug.LogError("Player1, Player2, and Wood all need NetworkObject.");
            startingTeleport = false;
            yield break;
        }

        activated = true;

        Quaternion[] serverOriginalRotations =
        {
            player1.transform.rotation,
            player2.transform.rotation,
            wood.transform.rotation
        };

        // Chạy hiệu ứng thu nhỏ, xoay và fade màn hình trên cả Host lẫn Client
        // (mỗi máy tự điều khiển các object mình sở hữu để NetworkTransform đồng bộ)
        isVisualPhaseRunning = true;
        BeginTeleportVisualsRpc(player1NetObj, player2NetObj, woodNetObj);

        while (isVisualPhaseRunning)
        {
            yield return null;
        }

        // TELEPORT (khi màn hình đã đen)
        playerCheckpoints[0].RespawnAtPosition(
            player1Destination.position,
            serverOriginalRotations[0]
        );
        playerCheckpoints[1].RespawnAtPosition(
            player2Destination.position,
            serverOriginalRotations[1]
        );

        wood.transform.SetPositionAndRotation(
            woodDestination.position,
            serverOriginalRotations[2]
        );

        if (wood.TryGetComponent(out Unity.Netcode.Components.NetworkTransform woodNetTransform))
        {
            woodNetTransform.Teleport(
                woodDestination.position,
                serverOriginalRotations[2],
                wood.transform.localScale
            );
        }

        woodCheckpoint.SetCheckpoint(
            woodDestination.position,
            serverOriginalRotations[2]
        );

        // Phóng to lại, khôi phục vật lý và làm sáng màn hình trên mọi máy
        isVisualPhaseRunning = true;
        FinishTeleportVisualsRpc();

        while (isVisualPhaseRunning)
        {
            yield return null;
        }

        gameManager.ResumeGameplayAfterTeleport();
    }

    [Rpc(SendTo.Everyone)]
    private void BeginTeleportVisualsRpc(
        NetworkObjectReference player1Ref,
        NetworkObjectReference player2Ref,
        NetworkObjectReference woodRef)
    {
        if (visualCoroutine != null)
        {
            StopCoroutine(visualCoroutine);
        }

        localOwnedObjects.Clear();
        localOriginalScales.Clear();
        localOriginalRotations.Clear();
        rigidbodies.Clear();
        originalSimulated.Clear();

        RegisterOwnedObject(player1Ref);
        RegisterOwnedObject(player2Ref);
        RegisterOwnedObject(woodRef);

        isVisualPhaseRunning = true;
        visualCoroutine = StartCoroutine(BeginTeleportVisualsCoroutine());
    }

    private void RegisterOwnedObject(NetworkObjectReference objRef)
    {
        if (!objRef.TryGet(out NetworkObject netObj) || !netObj.IsOwner)
        {
            return;
        }

        Transform target = netObj.transform;
        localOwnedObjects.Add(target);
        localOriginalScales.Add(target.localScale);
        localOriginalRotations.Add(target.rotation);

        Rigidbody2D[] childBodies = target.GetComponentsInChildren<Rigidbody2D>(true);
        foreach (Rigidbody2D rb in childBodies)
        {
            if (!rigidbodies.Contains(rb))
            {
                rigidbodies.Add(rb);
                originalSimulated.Add(rb.simulated);

                rb.linearVelocity = Vector2.zero;
                rb.angularVelocity = 0f;
                rb.simulated = false;
            }
        }
    }

    private IEnumerator BeginTeleportVisualsCoroutine()
    {
        // SHRINK + SPIN
        float timer = 0f;

        while (timer < shrinkDuration)
        {
            timer += Time.deltaTime;
            float t = shrinkDuration > 0f ? Mathf.Clamp01(timer / shrinkDuration) : 1f;

            for (int i = 0; i < localOwnedObjects.Count; i++)
            {
                if (localOwnedObjects[i] == null) continue;

                localOwnedObjects[i].localScale = Vector3.Lerp(
                    localOriginalScales[i],
                    localOriginalScales[i] * tinyScale,
                    t
                );

                localOwnedObjects[i].Rotate(
                    0f, 0f, spinSpeed * Time.deltaTime
                );
            }

            yield return null;
        }

        for (int i = 0; i < localOwnedObjects.Count; i++)
        {
            if (localOwnedObjects[i] != null)
            {
                localOwnedObjects[i].localScale = localOriginalScales[i] * tinyScale;
            }
        }

        // FADE TO BLACK
        yield return StartCoroutine(FadeToBlack());

        isVisualPhaseRunning = false;
        visualCoroutine = null;
    }

    [Rpc(SendTo.Everyone)]
    private void FinishTeleportVisualsRpc()
    {
        if (visualCoroutine != null)
        {
            StopCoroutine(visualCoroutine);
        }

        isVisualPhaseRunning = true;
        visualCoroutine = StartCoroutine(FinishTeleportVisualsCoroutine());
    }

    private IEnumerator FinishTeleportVisualsCoroutine()
    {
        for (int i = 0; i < localOwnedObjects.Count; i++)
        {
            if (localOwnedObjects[i] != null)
            {
                localOwnedObjects[i].localScale = localOriginalScales[i] * tinyScale;
            }
        }

        // GROW WHILE SCREEN IS BLACK
        float timer = 0f;

        while (timer < growDuration)
        {
            timer += Time.deltaTime;
            float t = growDuration > 0f ? Mathf.Clamp01(timer / growDuration) : 1f;

            for (int i = 0; i < localOwnedObjects.Count; i++)
            {
                if (localOwnedObjects[i] == null) continue;

                localOwnedObjects[i].localScale = Vector3.Lerp(
                    localOriginalScales[i] * tinyScale,
                    localOriginalScales[i],
                    t
                );
            }

            yield return null;
        }

        // RESTORE
        for (int i = 0; i < localOwnedObjects.Count; i++)
        {
            if (localOwnedObjects[i] == null) continue;

            localOwnedObjects[i].localScale = localOriginalScales[i];
            localOwnedObjects[i].rotation = localOriginalRotations[i];
        }

        for (int i = 0; i < rigidbodies.Count; i++)
        {
            Rigidbody2D rb = rigidbodies[i];

            if (rb != null)
            {
                rb.simulated = originalSimulated[i];
                rb.linearVelocity = Vector2.zero;
                rb.angularVelocity = 0f;
            }
        }

        yield return StartCoroutine(FadeToClear());

        isVisualPhaseRunning = false;
        visualCoroutine = null;
    }

    private void EnsureFadeGraphicOpaque()
    {
        if (fadePanel == null)
            return;

        if (!fadePanel.gameObject.activeSelf)
            fadePanel.gameObject.SetActive(true);

        if (fadePanel.TryGetComponent(out UnityEngine.UI.Graphic fadeGraphic))
        {
            Color c = fadeGraphic.color;
            c.a = 1f;
            fadeGraphic.color = c;
        }
    }

    IEnumerator FadeToBlack()
    {
        if (fadePanel == null)
            yield break;

        EnsureFadeGraphicOpaque();
        fadePanel.blocksRaycasts = true;

        float time = 0f;

        if (fadeDuration <= 0f)
        {
            fadePanel.alpha = 1f;
            yield break;
        }

        while (time < fadeDuration)
        {
            time += Time.deltaTime;

            fadePanel.alpha = Mathf.Lerp(
                0f, 1f, Mathf.Clamp01(time / fadeDuration)
            );

            yield return null;
        }

        fadePanel.alpha = 1f;
    }

    IEnumerator FadeToClear()
    {
        if (fadePanel == null)
            yield break;

        EnsureFadeGraphicOpaque();

        float time = 0f;

        if (fadeDuration <= 0f)
        {
            fadePanel.alpha = 0f;
            fadePanel.blocksRaycasts = false;
            yield break;
        }

        while (time < fadeDuration)
        {
            time += Time.deltaTime;

            fadePanel.alpha = Mathf.Lerp(
                1f, 0f, Mathf.Clamp01(time / fadeDuration)
            );

            yield return null;
        }

        fadePanel.alpha = 0f;
        fadePanel.blocksRaycasts = false;
    }
}
