using UnityEngine;

/// <summary>
/// Angled top-down "dollhouse" camera.
/// Follows the player and zooms in/out so the hunter always stays on screen:
/// close-up when the hunter is near, wider when it is far away.
/// </summary>
public class CameraRig : MonoBehaviour
{
    [Range(30f, 89f)] public float pitch = 58f;
    public float minDistance = 16f;   // closest zoom (big characters)
    public float smoothing = 3f;

    private Transform player;
    private Transform hunter;
    private Vector3 focus;
    private float distance;
    private float maxDistance = 40f;
    private Camera cam;

    public void Setup(Transform player, Transform hunter, float gridSize)
    {
        this.player = player;
        this.hunter = hunter;
        cam = GetComponent<Camera>();
        maxDistance = gridSize * 1.1f;  // far enough to show the whole grid
        focus = DesiredFocus();
        distance = DesiredDistance();
        Apply(); // snap, no smoothing on level start
    }

    /// <summary>Mostly on the player, pulled a quarter of the way toward the hunter.</summary>
    private Vector3 DesiredFocus()
    {
        if (player == null) return Vector3.zero;
        Vector3 p = player.position;
        if (hunter != null) p = Vector3.Lerp(p, hunter.position, 0.25f);
        p.y = 0f;
        return p;
    }

    /// <summary>How far back the camera must be so the hunter fits on screen.</summary>
    private float DesiredDistance()
    {
        if (player == null || hunter == null || cam == null) return minDistance;

        Vector3 offset = hunter.position - DesiredFocus();
        float halfFov = cam.fieldOfView * 0.5f * Mathf.Deg2Rad;
        // Rough size of the visible floor area per unit of camera distance
        float visibleDepthPerUnit = 2f * Mathf.Tan(halfFov) / Mathf.Sin(pitch * Mathf.Deg2Rad);
        float visibleWidthPerUnit = 2f * Mathf.Tan(halfFov) * cam.aspect;

        const float margin = 1.35f; // keep the hunter away from the screen edge
        float needForDepth = Mathf.Abs(offset.z) * 2f * margin / visibleDepthPerUnit;
        float needForWidth = Mathf.Abs(offset.x) * 2f * margin / visibleWidthPerUnit;

        return Mathf.Clamp(Mathf.Max(needForDepth, needForWidth), minDistance, maxDistance);
    }

    private void LateUpdate()
    {
        float t = 1f - Mathf.Exp(-smoothing * Time.deltaTime);
        focus = Vector3.Lerp(focus, DesiredFocus(), t);
        distance = Mathf.Lerp(distance, DesiredDistance(), t);
        Apply();
    }

    private void Apply()
    {
        Quaternion rotation = Quaternion.Euler(pitch, 0f, 0f);
        transform.rotation = rotation;
        transform.position = focus - rotation * Vector3.forward * distance;
    }
}
