using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem; // Sử dụng Unity New Input System Package

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : NetworkBehaviour
{
    [Header("--- Di Chuyển (Movement) ---")]
    [SerializeField] private float moveSpeed = 6.0f;
    [SerializeField] private bool defaultFacingRight = true;

    [Header("--- Nhảy (Jump) ---")]
    [SerializeField] private float jumpForce = 12.0f;
    [SerializeField] private Transform groundCheckPoint;
    [SerializeField] private float groundCheckRadius = 0.2f;
    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private float groundedGracePeriod = 0.12f;

    [Header("--- Trượt (Slide) ---")]
    [SerializeField] private float slideSpeed = 10.0f;
    [SerializeField] private float slideCooldown = 0.6f;
    [SerializeField] private bool shrinkColliderOnSlide = true;
    [SerializeField] private float slideColliderHeightMultiplier = 0.5f;

    [Header("--- Tấn Công (Attack) ---")]
    [SerializeField] private float attackCooldown = 0.4f;
    [SerializeField] private bool canMoveWhileAttacking = false;

    [Header("--- anim parameter ---")]
    [SerializeField] private string animSpeedParam = "Speed";
    [SerializeField] private string animGroundedParam = "Grounded";
    [SerializeField] private string animSlideBool = "isSliding";
    [SerializeField] private string animAttackTrigger = "Attack";

    // Components
    // ----- Controls -----
    [Header("--- Điều khiển ---")]
    [SerializeField] private Key leftKey = Key.A;
    [SerializeField] private Key rightKey = Key.D;
    [SerializeField] private Key jumpKey1 = Key.Space;
    [SerializeField] private Key jumpKey2 = Key.W;
    [SerializeField] private Key slideKey = Key.S;
    [SerializeField] private Key attackKey = Key.Q;

    public GameManager gameManager; // Assigned in Awake if not set in inspector

    private bool hasReportedObstacle;
    private Rigidbody2D rb;
    private Animator anim;
    private Collider2D col;

    // Movement states
    private float horizontalInput = 0f;
    private bool isFacingRight = true;
    private bool isGrounded = false;
    private bool isSliding = false;
    private bool isAttacking = false;
    private bool isJump = false;
    private bool hasLeftGround = false;
    private bool jumpRequested = false;
    private float lastGroundedTime = float.NegativeInfinity;

    // Private slide direction (0 = no movement)
    private float slideDirection = 0f;
    private float nextSlideTime = 0f;
    private float nextAttackTime = 0f;
    // Direction used during slide (0 = no movement)

    // Collider original dimensions
    private Vector2 originalColliderSize;
    private Vector2 originalColliderOffset;
    private BoxCollider2D boxCol;
    private CapsuleCollider2D capsuleCol;

    // Helper property hỗ trợ cả Unity 6 (linearVelocity) và Unity cũ (velocity)
    private Vector2 Velocity
    {
        get
        {
#if UNITY_6000_0_OR_NEWER
            return rb != null ? rb.linearVelocity : Vector2.zero;
#else
            return rb != null ? rb.velocity : Vector2.zero;
#endif
        }
        set
        {
#if UNITY_6000_0_OR_NEWER
            if (rb != null) rb.linearVelocity = value;
#else
            if (rb != null) rb.velocity = value;
#endif
        }
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponentInChildren<Animator>();
        col = GetComponentInChildren<Collider2D>();

        isFacingRight = defaultFacingRight;

        // Assign GameManager if not set in inspector
        if (gameManager == null)
        {
            gameManager = FindObjectOfType<GameManager>();
        }

        // Lưu kích thước collider để thu nhỏ khi trượt
        if (col is BoxCollider2D box)
        {
            boxCol = box;
            originalColliderSize = boxCol.size;
            originalColliderOffset = boxCol.offset;
        }
        else if (col is CapsuleCollider2D capsule)
        {
            capsuleCol = capsule;
            originalColliderSize = capsuleCol.size;
            originalColliderOffset = capsuleCol.offset;
        }
    }

    public override void OnNetworkSpawn()
    {
        gameObject.tag = OwnerClientId == NetworkManager.ServerClientId
            ? "Player1"
            : "Player2";
    }

    private bool IsGamePlaying
    {
        get
        {
            return gameManager == null ||
                   gameManager.CurrentState.Value ==
                   GameManager.GameState.Playing;
        }
    }

    private void Update()
    {
        if (!IsOwner) return;

        if (!IsGamePlaying)
        {
            horizontalInput = 0f;
            jumpRequested = false;
            if (isSliding && shrinkColliderOnSlide)
                ApplyColliderSlide(false);
            isSliding = false;
            isAttacking = false;
            UpdateAnimations();
            return;
        }

        CheckGrounded();
        HandleInput();
        UpdateAnimations();
    }

    private void UpdateAnimations()
    {
        if (anim == null) return;

        anim.SetFloat(animSpeedParam, Mathf.Abs(horizontalInput));
        anim.SetBool(animGroundedParam, isGrounded);
        anim.SetBool(animSlideBool, isSliding);
    }
    private void FixedUpdate()
    {
        if (!IsOwner) return;

        if (!IsGamePlaying)
        {
            jumpRequested = false;
            Velocity = Vector2.zero;
            return;
        }

        if (jumpRequested)
        {
            jumpRequested = false;

            if (isGrounded && !isSliding)
            {
                Jump();
            }
        }

        ApplyMovement();
    }

    /// <summary>
    /// Xử lý nhận phím từ người chơi qua New Input System (Keyboard.current)
    /// </summary>
    private void HandleInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return; // Tránh lỗi nếu chưa phát hiện bàn phím

        // 1. Phím di chuyển trái / phải (có thể tùy chỉnh)
        horizontalInput = 0f;
        if (keyboard[leftKey].isPressed)
        {
            horizontalInput -= 1f;
        }
        if (keyboard[rightKey].isPressed)
        {
            horizontalInput += 1f;
        }

        // Đảo hướng nhân vật (Flip)
        if (!isSliding && (!isAttacking || canMoveWhileAttacking))
        {
            if (horizontalInput > 0.01f && !isFacingRight)
            {
                Flip();
            }
            else if (horizontalInput < -0.01f && isFacingRight)
            {
                Flip();
            }
        }

        // 2. Phím Nhảy: Space hoặc W
        // Chỉ ghi nhận đúng thời điểm vừa nhấn phím, không dùng isPressed.
        bool jumpPressed =
            keyboard[jumpKey1].wasPressedThisFrame ||
            keyboard[jumpKey2].wasPressedThisFrame;

        if (jumpPressed && isGrounded && !isSliding)
        {
            jumpRequested = true;
        }

        bool slideHeld = keyboard[slideKey].isPressed;

        // Bắt đầu trượt khi giữ S
        if (slideHeld && isGrounded && !isAttacking &&
            !isSliding && Time.time >= nextSlideTime)
        {
            slideDirection = Mathf.Abs(horizontalInput) > 0.01f
                ? Mathf.Sign(horizontalInput)
                : (isFacingRight ? 1f : -1f);

            isSliding = true;

            if (shrinkColliderOnSlide)
                ApplyColliderSlide(true);
        }

        // Dừng trượt ngay khi thả S
        if (!slideHeld && isSliding)
        {
            isSliding = false;
            nextSlideTime = Time.time + slideCooldown;

            if (shrinkColliderOnSlide)
                ApplyColliderSlide(false);
        }

        // 3. Phím Tấn công: Q
        bool attackPressed = keyboard[attackKey].wasPressedThisFrame;
        if (attackPressed && Time.time >= nextAttackTime)
        {
            StartCoroutine(AttackRoutine());
        }
    }

    /// <summary>
    /// Áp dụng vận tốc vật lý trong FixedUpdate
    /// </summary>
    private void ApplyMovement()
    {
        if (isSliding)
        {
            // Khi đang trượt: nếu có hướng di chuyển (slideDirection != 0) thì trượt,
            // nếu không có hướng thì chỉ phát anim mà không di chuyển.
            Velocity = new Vector2(slideDirection * slideSpeed, Velocity.y);
            return;
        }

        if (isAttacking && !canMoveWhileAttacking)
        {
            // Đứng yên khi đánh nếu không cho phép vừa đi vừa đánh
            Velocity = new Vector2(0f, Velocity.y);
            return;
        }

        // Di chuyển bình thường
        Velocity = new Vector2(horizontalInput * moveSpeed, Velocity.y);
    }

    /// <summary>
    /// Thực hiện cú nhảy
    /// </summary>
    private void Jump()
    {
        if (rb == null) return;

        Velocity = new Vector2(Velocity.x, jumpForce);
        Debug.Log(
        $"JUMP: Owner={OwnerClientId}, " +
        $"Velocity={Velocity}, " +
        $"BodyType={rb.bodyType}, " +
        $"Simulated={rb.simulated}"
    );
        isJump = true;
        hasLeftGround = false;
        isGrounded = false;

        if (anim != null)
        {
            anim.SetBool(animGroundedParam, false);
        }
    }


    /// <summary>
    /// Thay đổi kích thước Collider khi trượt
    /// </summary>
    private void ApplyColliderSlide(bool sliding)
    {
        if (boxCol != null)
        {
            if (sliding)
            {
                float newHeight = originalColliderSize.y * slideColliderHeightMultiplier;
                boxCol.size = new Vector2(originalColliderSize.x, newHeight);
                boxCol.offset = new Vector2(originalColliderOffset.x, originalColliderOffset.y - (originalColliderSize.y - newHeight) / 2f);
            }
            else
            {
                boxCol.size = originalColliderSize;
                boxCol.offset = originalColliderOffset;
            }
        }
        else if (capsuleCol != null)
        {
            if (sliding)
            {
                float newHeight = originalColliderSize.y * slideColliderHeightMultiplier;
                capsuleCol.size = new Vector2(capsuleCol.size.x, newHeight);
                capsuleCol.offset = new Vector2(originalColliderOffset.x, originalColliderOffset.y - (originalColliderSize.y - newHeight) / 2f);
            }
            else
            {
                capsuleCol.size = originalColliderSize;
                capsuleCol.offset = originalColliderOffset;
            }
        }
    }

    /// <summary>
    /// Coroutine xử lý tấn công (Attack)
    /// </summary>
    private IEnumerator AttackRoutine()
    {
        isAttacking = true;
        nextAttackTime = Time.time + attackCooldown;

        // Trigger attack animation removed – parameters are set elsewhere
        if (anim != null)
        {
            anim.SetTrigger(animAttackTrigger);
        }

        yield return new WaitForSeconds(attackCooldown);

        isAttacking = false;
    }

    /// <summary>
    /// Kiểm tra nhân vật có đang đứng trên mặt đất không
    /// </summary>
    private void CheckGrounded()
    {
        bool groundedCheck = false;

        if (col != null)
        {
            Bounds bounds = col.bounds;
            Vector2 probeSize = new Vector2(bounds.size.x * 0.8f, 0.05f);
            Vector2 probeCenter = new Vector2(
                bounds.center.x,
                bounds.min.y - probeSize.y / 2f
            );

            groundedCheck = Physics2D.BoxCast(
                probeCenter,
                probeSize,
                0f,
                Vector2.down,
                groundCheckRadius,
                groundLayer
            ).collider != null;
        }

        if (!groundedCheck && groundCheckPoint != null)
        {
            groundedCheck = Physics2D.OverlapCircle(
                groundCheckPoint.position,
                groundCheckRadius,
                groundLayer
            );
        }

        if (groundedCheck)
        {
            lastGroundedTime = Time.time;
        }

        // Đã nhảy: chờ nhân vật thực sự rời mặt đất
        if (isJump)
        {
            if (!groundedCheck)
            {
                hasLeftGround = true;
            }

            // Chỉ kết thúc trạng thái nhảy khi đã rời đất rồi chạm đất lại
            if (hasLeftGround && groundedCheck)
            {
                isJump = false;
                hasLeftGround = false;
            }

            isGrounded = groundedCheck && !isJump;
            return;
        }

        isGrounded = groundedCheck ||
                     Time.time - lastGroundedTime <= groundedGracePeriod;
    }

    /// <summary>
    /// Đổi chiều nhân vật khi quay trái / phải
    /// </summary>
    private void Flip()
    {
        isFacingRight = !isFacingRight;
        Vector3 currentScale = transform.localScale;
        currentScale.x *= -1f;
        transform.localScale = currentScale;
    }

    /// <summary>
    /// Cập nhật các thông số Animator
    /// </summary>


    // Vẽ gizmos kiểm tra mặt đất trong cửa sổ Scene
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        if (groundCheckPoint != null)
        {
            Gizmos.DrawWireSphere(groundCheckPoint.position, groundCheckRadius);
        }
        else if (col != null)
        {
            Vector2 checkPosition = new Vector2(col.bounds.center.x, col.bounds.min.y);
            Gizmos.DrawLine(checkPosition, checkPosition + Vector2.down * groundCheckRadius);
        }
    }
    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (!IsOwner)
            return;

        if (collision.gameObject.CompareTag("Obstacle"))
        {
            ReportObstacleRpc();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!IsOwner)
            return;

        if (other.CompareTag("Obstacle"))
        {
            ReportObstacleRpc();
        }
    }

    [Rpc(SendTo.Server)]
    private void ReportObstacleRpc()
    {
        if (hasReportedObstacle)
            return;

        hasReportedObstacle = true;

        if (gameManager != null)
        {
            gameManager.LoseLevel();
        }
    }
}
