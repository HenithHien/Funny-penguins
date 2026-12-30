
using Unity.Netcode;
using UnityEngine;

public class WoodSupport : NetworkBehaviour
{
    [Header("Rigidbody")]
    public Rigidbody2D rb;
    public Collider2D woodCollider;
    public float normalGravity = 1f;

    [Header("Player Colliders")]
    public Collider2D player1Collider;
    public Collider2D player2Collider;

    [Header("Settings")]
    public float supportDistance = 0.25f;
    public float supportLossGracePeriod = 0.12f;
    public float followSmoothTime = 0.08f;
    public float heightOffset = 0.05f;

    [Header("Rotation")]
    public float maxTiltAngle = 35f;
    public float rotationSmoothSpeed = 12f;

    [Header("Game Manager")]
    public GameManager gameManager;

    private bool isHeld;
    private bool hasStartedSupporting;
    private bool hasReportedDefeat;

    private float supportLossTimer;

    private Vector2 followVelocity;
    private float initialRotationZ;

    private Vector3 initialPosition;
    private Quaternion initialRotation;

    private void Awake()
    {
        if (rb == null)
            rb = GetComponent<Rigidbody2D>();

        if (woodCollider == null)
            woodCollider = GetComponent<Collider2D>();

        if (gameManager == null)
            gameManager = FindAnyObjectByType<GameManager>();

        initialPosition = transform.position;
        initialRotation = transform.rotation;
        initialRotationZ = transform.eulerAngles.z;

        if (rb != null)
        {
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = normalGravity;
            rb.freezeRotation = false;
        }

        // Wood không đẩy Player.
        // Vị trí Wood vẫn được điều khiển bằng script.
        if (woodCollider != null && player1Collider != null)
        {
            Physics2D.IgnoreCollision(
                woodCollider,
                player1Collider,
                true
            );
        }

        if (woodCollider != null && player2Collider != null)
        {
            Physics2D.IgnoreCollision(
                woodCollider,
                player2Collider,
                true
            );
        }
    }

    public override void OnNetworkSpawn()
    {
        // Trên Client, Wood chỉ nhận vị trí/góc xoay đồng bộ từ Server qua NetworkTransform.
        // Đặt Kinematic để trọng lực cục bộ không kéo Wood xuống giữa các tick mạng.
        if (!IsServer && rb != null)
        {
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }

        IgnoreExistingPlayerByTag("Player1", ref player1Collider);
        IgnoreExistingPlayerByTag("Player2", ref player2Collider);
    }

    private void IgnoreExistingPlayerByTag(string tagName, ref Collider2D targetCollider)
    {
        if (woodCollider == null || targetCollider != null)
            return;

        GameObject playerObj = GameObject.FindGameObjectWithTag(tagName);
        if (playerObj == null)
            return;

        Collider2D col = playerObj.GetComponentInChildren<Collider2D>();
        if (col == null)
            return;

        targetCollider = col;
        Physics2D.IgnoreCollision(woodCollider, col, true);
    }

    private void FixedUpdate()
    {
        if (NetworkManager.Singleton == null || !IsServer)
            return;

        if (rb == null || woodCollider == null ||
            player1Collider == null || player2Collider == null)
            return;

        if (gameManager != null &&
            gameManager.CurrentState.Value !=
            GameManager.GameState.Playing)
            return;

        Bounds p1 = player1Collider.bounds;
        Bounds p2 = player2Collider.bounds;

        // Kiểm tra hai Player có còn nằm dưới thanh gỗ không.
        bool p1Supported = IsPlayerUnderWood(p1);
        bool p2Supported = IsPlayerUnderWood(p2);

        if (p1Supported && p2Supported)
        {
            hasStartedSupporting = true;
            hasReportedDefeat = false;
            supportLossTimer = 0f;

            FollowPlayers(p1, p2);
        }
        else
        {
            if (hasStartedSupporting)
            {
                supportLossTimer += Time.fixedDeltaTime;

                if (supportLossTimer >= supportLossGracePeriod)
                {
                    if (!hasReportedDefeat)
                    {
                        hasReportedDefeat = true;
                        gameManager?.LoseLevel();
                    }
                }
            }

            if (isHeld)
            {
                ReleaseWood();
            }
        }
    }

    [Rpc(SendTo.Everyone)]
    public void SyncPlayerCollidersRpc(
        NetworkObjectReference player1Ref,
        NetworkObjectReference player2Ref)
    {
        Collider2D p1Collider = player1Ref.TryGet(out NetworkObject p1NetObj)
            ? p1NetObj.GetComponentInChildren<Collider2D>()
            : null;

        Collider2D p2Collider = player2Ref.TryGet(out NetworkObject p2NetObj)
            ? p2NetObj.GetComponentInChildren<Collider2D>()
            : null;

        SetPlayerColliders(p1Collider, p2Collider);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (woodCollider == null || collision.collider == null)
            return;

        if (collision.gameObject.CompareTag("Player1") ||
            collision.gameObject.CompareTag("Player2"))
        {
            Physics2D.IgnoreCollision(woodCollider, collision.collider, true);
        }
    }

    public void SetPlayerColliders(
        Collider2D newPlayer1Collider,
        Collider2D newPlayer2Collider)
    {
        player1Collider = newPlayer1Collider;
        player2Collider = newPlayer2Collider;

        if (woodCollider == null)
            return;

        if (player1Collider != null)
        {
            Physics2D.IgnoreCollision(
                woodCollider,
                player1Collider,
                true
            );
        }

        if (player2Collider != null)
        {
            Physics2D.IgnoreCollision(
                woodCollider,
                player2Collider,
                true
            );
        }
    }

    // Kiểm tra Player có nằm bên dưới Wood theo trục ngang.
    private bool IsPlayerUnderWood(Bounds player)
    {
        Vector2 localPoint = transform.InverseTransformPoint(
            player.center
        );

        float scaleX = Mathf.Abs(transform.lossyScale.x);
        if (scaleX < 0.0001f)
            return false;

        Vector2 localColliderCenter = transform.InverseTransformPoint(
            woodCollider.bounds.center
        );

        float halfWidth = woodCollider is BoxCollider2D boxCollider
            ? boxCollider.size.x * 0.5f
            : woodCollider.bounds.extents.x / scaleX;

        float localSupportDistance = supportDistance / scaleX;

        return Mathf.Abs(localPoint.x - localColliderCenter.x) <=
               halfWidth + localSupportDistance;
    }

    private void FollowPlayers(Bounds p1, Bounds p2)
    {
        isHeld = true;

        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;

        // Tâm của hai Player.
        Vector2 player1Top = new Vector2(
            p1.center.x,
            p1.max.y
        );

        Vector2 player2Top = new Vector2(
            p2.center.x,
            p2.max.y
        );

        // Tính góc nghiêng theo độ cao của hai Player.
        Vector2 direction = player2Top - player1Top;

        float targetAngle = Mathf.Atan2(
            direction.y,
            direction.x
        ) * Mathf.Rad2Deg;

        // Giới hạn góc nghiêng.
        targetAngle = Mathf.Clamp(
            targetAngle,
            -maxTiltAngle,
            maxTiltAngle
        );

        // Nếu hai Player đổi vị trí trái phải,
        // giữ hướng góc ổn định.
        if (direction.x < 0f)
        {
            targetAngle = Mathf.Clamp(
                targetAngle + 180f,
                -maxTiltAngle,
                maxTiltAngle
            );
        }

        // Điểm giữa hai Player.
        Vector2 middlePoint = (player1Top + player2Top) * 0.5f;

        // Khoảng cách từ đầu Player đến tâm thanh gỗ.
        float woodHalfHeight = woodCollider.bounds.extents.y;

        Vector2 targetPosition = middlePoint +
            Vector2.up * (woodHalfHeight + heightOffset);

        // Làm mượt vị trí.
        Vector2 smoothedPosition = Vector2.SmoothDamp(
            rb.position,
            targetPosition,
            ref followVelocity,
            Mathf.Max(0.001f, followSmoothTime),
            Mathf.Infinity,
            Time.fixedDeltaTime
        );

        rb.MovePosition(smoothedPosition);

        // Làm mượt góc nghiêng.
        float smoothedAngle = Mathf.LerpAngle(
            rb.rotation,
            targetAngle,
            rotationSmoothSpeed * Time.fixedDeltaTime
        );

        rb.MoveRotation(smoothedAngle);

        // Wood được điều khiển bằng MovePosition/MoveRotation.
        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;
    }

    private void ReleaseWood()
    {
        isHeld = false;

        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = normalGravity;

        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;

        followVelocity = Vector2.zero;
    }

    public void ResetWood()
    {
        if (!IsServer)
            return;

        if (rb == null)
            rb = GetComponent<Rigidbody2D>();

        if (rb == null)
            return;

        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = normalGravity;

        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;

        rb.position = initialPosition;
        rb.rotation = initialRotationZ;

        transform.position = initialPosition;
        transform.rotation = initialRotation;

        isHeld = false;
        hasStartedSupporting = false;
        hasReportedDefeat = false;

        supportLossTimer = 0f;
        followVelocity = Vector2.zero;
    }

    public void ResetSupportState()
    {
        if (!IsServer)
            return;

        if (rb == null)
            rb = GetComponent<Rigidbody2D>();

        if (rb == null)
            return;

        isHeld = false;
        hasStartedSupporting = false;
        hasReportedDefeat = false;

        supportLossTimer = 0f;
        followVelocity = Vector2.zero;

        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;

        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = normalGravity;
        rb.freezeRotation = false;

        Debug.Log("WoodSupport đã reset!");
    }
}
