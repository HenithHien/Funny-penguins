
using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class FishRope : MonoBehaviour
{
    public DistanceJoint2D ropeJoint;

    private LineRenderer line;

    private void Awake()
    {
        line = GetComponent<LineRenderer>();
        line.positionCount = 2;
        line.useWorldSpace = true;
    }

    private void LateUpdate()
    {
        if (ropeJoint == null || ropeJoint.connectedBody == null)
            return;

        Vector2 fishPoint =
            ropeJoint.transform.TransformPoint(ropeJoint.anchor);

        Vector2 woodPoint =
            ropeJoint.connectedBody.transform.TransformPoint(
                ropeJoint.connectedAnchor
            );

        line.SetPosition(0, woodPoint);
        line.SetPosition(1, fishPoint);
    }
}
