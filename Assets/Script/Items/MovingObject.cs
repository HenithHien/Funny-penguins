
using UnityEngine;
using System.Collections;

public class MovingObject : MonoBehaviour
{
    public enum MoveType
    {
        PhysicsDrop,
        MoveToTarget
    }

    [Header("Detection")]
    public MoveType moveType;

    public LayerMask playerLayer;
    public Vector2 detectionSize = new Vector2(3f, 2f);
    public Vector2 detectionOffset;

    [Header("Delay")]
    public float delay = 1f;

    [Header("Physics Drop")]
    public Rigidbody2D rb;
    public float gravityScale = 1f;

    [Header("Move To Target")]
    public Transform target;
    public float moveSpeed = 5f;

    [Header("Settings")]
    public bool triggerOnce = true;

    private bool isTriggered = false;
    private bool isMoving = false;

    void Start()
    {
        if (rb == null)
            rb = GetComponent<Rigidbody2D>();

        if (rb != null && moveType == MoveType.PhysicsDrop)
        {
            rb.bodyType = RigidbodyType2D.Kinematic;
        }
    }

    void Update()
    {
        if (!isTriggered)
        {
            DetectPlayer();
        }
    }

    void DetectPlayer()
    {
        Vector2 center = (Vector2)transform.position + detectionOffset;

        Collider2D hit = Physics2D.OverlapBox(
            center,
            detectionSize,
            0f,
            playerLayer
        );

        if (hit != null)
        {
            isTriggered = true;
            StartCoroutine(ActivateObject());
        }
    }

    IEnumerator ActivateObject()
    {
        yield return new WaitForSeconds(delay);

        if (moveType == MoveType.PhysicsDrop)
        {
            if (rb != null)
            {
                rb.bodyType = RigidbodyType2D.Dynamic;
                rb.gravityScale = gravityScale;
            }
        }
        else if (moveType == MoveType.MoveToTarget)
        {
            if (target != null)
            {
                StartCoroutine(MoveObject());
            }
        }
    }

    IEnumerator MoveObject()
    {
        isMoving = true;

        while (Vector2.Distance(transform.position, target.position) > 0.02f)
        {
            transform.position = Vector2.MoveTowards(
                transform.position,
                target.position,
                moveSpeed * Time.deltaTime
            );

            yield return null;
        }

        transform.position = target.position;
        isMoving = false;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;

        Vector2 center = (Vector2)transform.position + detectionOffset;

        Gizmos.DrawWireCube(center, detectionSize);

        if (target != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawLine(transform.position, target.position);
            Gizmos.DrawWireSphere(target.position, 0.2f);
        }
    }
}
