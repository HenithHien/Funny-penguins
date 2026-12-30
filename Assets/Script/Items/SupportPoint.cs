
using UnityEngine;

public class SupportPointFollow : MonoBehaviour
{
    public BoxCollider2D playerCollider;

    private void LateUpdate()
    {
        if (playerCollider == null)
            return;

        Bounds bounds = playerCollider.bounds;

        // Điểm ở chính giữa phía trên Collider
        transform.position = new Vector3(
            bounds.center.x,
            bounds.max.y,
            transform.position.z
        );
    }
}
