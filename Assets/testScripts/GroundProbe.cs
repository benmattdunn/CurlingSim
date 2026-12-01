using UnityEngine;

public class GroundProbe : MonoBehaviour
{
    public float maxDistance = 0.01f;
    public LayerMask mask = ~0;



    public bool Cast(out RaycastHit hit, float extra = 0f)
    {
        return Physics.Raycast(transform.position, Vector3.down, out hit,
                               maxDistance + extra, mask, QueryTriggerInteraction.Ignore);
    }

    // shows the ray in the Scene view, handy for checking the gap
    private void OnDrawGizmos()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(transform.position, transform.position + Vector3.down * maxDistance);
    }
}
