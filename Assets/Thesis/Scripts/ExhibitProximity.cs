using UnityEngine;

public class ExhibitProximity : MonoBehaviour
{
    [Header("Βλέμμα")]
    public float gazeMaxAngle = 30f;
    public float gazeMaxDistance = 10f;
    public bool checkLineOfSight = true;

    public string NearestExhibitId { get; private set; } = "";
    public float NearestDistance { get; private set; } = -1f;
    public float FacingAngle { get; private set; } = -1f;

    public string GazeExhibitId { get; private set; } = "";
    public float GazeDistance { get; private set; } = -1f;

    private InfoPoint[] points;

    private void Start()
    {
        points = FindObjectsByType<InfoPoint>();
        Debug.Log("ExhibitProximity: Βρέθηκαν " + points.Length + " σημεία εκθεμάτων (InfoPoints).");
    }

    public void UpdateFrom(Transform head)
    {
        NearestExhibitId = "";
        NearestDistance = -1f;
        FacingAngle = -1f;
        GazeExhibitId = "";
        GazeDistance = -1f;

        if (points == null || points.Length == 0)
            return;

        Vector3 headPos = head.position;
        Vector3 forward = head.forward;
        forward.y = 0f;
        bool hasForward = forward.sqrMagnitude > 0.0001f;

        InfoPoint nearest = null;
        float nearestDist = float.MaxValue;
        float nearestAngle = -1f;

        InfoPoint gaze = null;
        float gazeDist = -1f;
        float gazeAngle = float.MaxValue;

        foreach (InfoPoint p in points)
        {
            if (p == null)
                continue;

            Vector3 d = p.transform.position - headPos;
            d.y = 0f;
            float dist = d.magnitude;

            float angle = -1f;
            if (hasForward && dist > 0.01f)
                angle = Vector3.Angle(forward, d);

            if (dist < nearestDist)
            {
                nearestDist = dist;
                nearest = p;
                nearestAngle = angle;
            }

            bool inView = angle >= 0f && angle <= gazeMaxAngle && dist <= gazeMaxDistance;
            if (inView && angle < gazeAngle && IsVisible(headPos, p.transform.position))
            {
                gazeAngle = angle;
                gaze = p;
                gazeDist = dist;
            }
        }

        if (nearest != null)
        {
            NearestExhibitId = nearest.exhibitId;
            NearestDistance = nearestDist;
            FacingAngle = nearestAngle;
        }

        if (gaze != null)
        {
            GazeExhibitId = gaze.exhibitId;
            GazeDistance = gazeDist;
        }
    }

    private bool IsVisible(Vector3 from, Vector3 to)
    {
        if (!checkLineOfSight)
            return true;

        Vector3 dir = to - from;
        float length = dir.magnitude - 0.3f;
        if (length <= 0f)
            return true;

        return !Physics.Raycast(from, dir.normalized, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }
}
