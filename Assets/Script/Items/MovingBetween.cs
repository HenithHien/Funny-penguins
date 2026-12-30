
using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class MovingBetweenPoints : MonoBehaviour
{
    public enum MoveMode
    {
        Loop,
        PingPong
    }

    [Header("Movement Points")]
    public Transform[] points;

    [Header("Settings")]
    public float moveSpeed = 3f;
    public float waitAtPoint = 1f;
    public MoveMode moveMode = MoveMode.Loop;

    [Header("Player Settings")]
    public string player1Tag = "Player1";
    public string player2Tag = "Player2";

    private int currentPoint = 0;
    private int direction = 1;

    private HashSet<Rigidbody2D> playerBodies = new HashSet<Rigidbody2D>();
    private HashSet<Transform> playerTransforms = new HashSet<Transform>();

    private Collider2D platformCollider;

    void Start()
    {
        platformCollider = GetComponent<Collider2D>();

        if (points == null || points.Length < 2)
        {
            Debug.LogWarning("Need at least 2 movement points!");
            enabled = false;
            return;
        }

        StartCoroutine(MoveRoutine());
    }

    IEnumerator MoveRoutine()
    {
        while (true)
        {
            Transform target = points[currentPoint];

            while (Vector2.Distance(transform.position, target.position) > 0.02f)
            {
                Vector3 oldPosition = transform.position;

                Vector3 newPosition = Vector3.MoveTowards(
                    transform.position,
                    target.position,
                    moveSpeed * Time.deltaTime
                );

                Vector3 delta = newPosition - oldPosition;

                transform.position = newPosition;

                // Move players standing on this object
                MovePlayers(delta);

                yield return null;
            }

            Vector3 finalDelta = target.position - transform.position;

            transform.position = target.position;
            MovePlayers(finalDelta);

            yield return new WaitForSeconds(waitAtPoint);

            if (moveMode == MoveMode.Loop)
            {
                currentPoint++;

                if (currentPoint >= points.Length)
                    currentPoint = 0;
            }
            else
            {
                currentPoint += direction;

                if (currentPoint >= points.Length)
                {
                    direction = -1;
                    currentPoint = points.Length - 2;
                }
                else if (currentPoint < 0)
                {
                    direction = 1;
                    currentPoint = 1;
                }
            }
        }
    }

    void MovePlayers(Vector3 delta)
    {
        foreach (Rigidbody2D rb in playerBodies)
        {
            if (rb != null && rb.simulated)
            {
                rb.position += (Vector2)delta;
            }
        }

        foreach (Transform player in playerTransforms)
        {
            if (player != null)
            {
                player.position += delta;
            }
        }
    }

    void OnCollisionStay2D(Collision2D collision)
    {
        GameObject obj = collision.rigidbody != null
            ? collision.rigidbody.gameObject
            : collision.gameObject;

        if (obj.CompareTag(player1Tag) || obj.CompareTag(player2Tag))
        {
            // Only carry players standing above the platform
            if (platformCollider != null)
            {
                float playerBottom = collision.collider.bounds.min.y;
                float platformTop = platformCollider.bounds.max.y;

                if (playerBottom >= platformTop - 0.2f)
                {
                    Rigidbody2D rb = collision.rigidbody;

                    if (rb != null)
                        playerBodies.Add(rb);
                    else
                        playerTransforms.Add(obj.transform);
                }
            }
        }
    }

    void OnCollisionExit2D(Collision2D collision)
    {
        GameObject obj = collision.rigidbody != null
            ? collision.rigidbody.gameObject
            : collision.gameObject;

        if (obj.CompareTag(player1Tag) || obj.CompareTag(player2Tag))
        {
            if (collision.rigidbody != null)
                playerBodies.Remove(collision.rigidbody);

            playerTransforms.Remove(obj.transform);
        }
    }

    void OnDrawGizmos()
    {
        if (points == null || points.Length < 2)
            return;

        Gizmos.color = Color.green;

        for (int i = 0; i < points.Length; i++)
        {
            if (points[i] == null)
                continue;

            Gizmos.DrawWireSphere(points[i].position, 0.15f);

            int next = i + 1;

            if (next >= points.Length)
            {
                if (moveMode == MoveMode.Loop)
                    next = 0;
                else
                    continue;
            }

            if (points[next] != null)
            {
                Gizmos.DrawLine(
                    points[i].position,
                    points[next].position
                );
            }
        }
    }
}
