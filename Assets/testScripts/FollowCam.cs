using UnityEngine;

// ai generated - display only, no physics.
// Chase camera that follows the stone's position and direction of TRAVEL, not its spin.
// Put this on a camera that is NOT a child of the stone.
public class FollowCam : MonoBehaviour
{
    public Rigidbody stone;                 // drag the Stone here
    public float distanceBehind = 3.0f;     // m
    public float height = 1.2f;             // m
    public float smoothing = 5f;            // higher = snappier

    private Vector3 travelDir = Vector3.forward;   // +z, down the sheet

    private void LateUpdate()
    {
        if (stone == null) return;

        // direction of travel along the ice; keep the last one when the stone stops
        Vector3 v = stone.linearVelocity;
        v.y = 0f;
        if (v.sqrMagnitude > 0.0025f) travelDir = v.normalized;   // above 5 cm/s

        Vector3 target = stone.position - travelDir * distanceBehind + Vector3.up * height;
        float t = 1f - Mathf.Exp(-smoothing * Time.deltaTime);    // frame-rate independent smoothing

        transform.position = Vector3.Lerp(transform.position, target, t);
        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            Quaternion.LookRotation(stone.position - transform.position, Vector3.up),
            t);
    }
}
