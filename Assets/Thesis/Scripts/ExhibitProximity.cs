using System.Collections.Generic;
using System.Text;
using UnityEngine;

public class ExhibitProximity : MonoBehaviour
{
    [Header("Συνδέσεις")]
    public TextAsset exhibitsJson;

    [Header("Βλέμμα")]
    public float gazeMarginAngle = 15f;
    public float gazeMaxDistance = 10f;
    public bool checkLineOfSight = true;
    public float sightMargin = 0.05f;

    public string NearestExhibitId { get; private set; } = "";
    public float NearestDistance { get; private set; } = -1f;
    public float FacingAngle { get; private set; } = -1f;

    public string GazeExhibitId { get; private set; } = "";
    public float GazeDistance { get; private set; } = -1f;

    private class GazeTarget
    {
        public string exhibitId;
        public Transform root;
        public Bounds bounds;
    }

    private InfoPoint[] points;
    private readonly List<GazeTarget> targets = new List<GazeTarget>();

    private void Start()
    {
        points = FindObjectsByType<InfoPoint>();
        Debug.Log("ExhibitProximity: Βρέθηκαν " + points.Length + " σημεία εκθεμάτων (InfoPoints).");
        BuildGazeTargets();
    }

    private void BuildGazeTargets()
    {
        Dictionary<string, string> idByTitle = LoadTitles();
        HashSet<string> found = new HashSet<string>();
        List<string> unmatched = new List<string>();
        List<string> withLabel = new List<string>();

        foreach (Transform t in FindObjectsByType<Transform>())
        {
            string title = PaintingTitle(t.name);
            if (title == null)
                continue;

            string id;
            if (idByTitle.TryGetValue(Key(title), out id) && AddTarget(id, t))
                found.Add(id);
            else
                unmatched.Add(t.name);
        }

        int paintings = targets.Count;

        foreach (InfoPoint p in points)
        {
            if (!found.Contains(p.exhibitId) && AddTarget(p.exhibitId, p.transform))
                withLabel.Add(p.exhibitId);
        }

        Debug.Log("ExhibitProximity: Βλέμμα προς " + paintings + " πίνακες (" + found.Count + " εκθέματα)." +
                  "\nΜε ταμπέλα: " + string.Join(", ", withLabel) +
                  "\nΠίνακες χωρίς αντιστοίχιση: " + string.Join(", ", unmatched));
    }

    private Dictionary<string, string> LoadTitles()
    {
        Dictionary<string, string> result = new Dictionary<string, string>();

        ExhibitList list = exhibitsJson != null ? JsonUtility.FromJson<ExhibitList>(exhibitsJson.text) : null;
        if (list == null || list.exhibits == null)
        {
            Debug.LogWarning("ExhibitProximity: Λείπει το exhibits.json. Το βλέμμα θα μετριέται προς τις ταμπέλες.");
            return result;
        }

        foreach (ExhibitData e in list.exhibits)
        {
            int dash = e.title.IndexOf(" - ", System.StringComparison.Ordinal);
            string key = Key(dash >= 0 ? e.title.Substring(0, dash) : e.title);
            if (key != "" && !result.ContainsKey(key))
                result.Add(key, e.id);
        }

        return result;
    }

    private static string PaintingTitle(string objectName)
    {
        if (!objectName.StartsWith("MyPainting (", System.StringComparison.Ordinal) &&
            !objectName.StartsWith("Painting (", System.StringComparison.Ordinal))
            return null;

        int open = objectName.IndexOf('(');
        int close = objectName.IndexOf(')');
        return close > open ? objectName.Substring(open + 1, close - open - 1) : objectName.Substring(open + 1);
    }

    private static string Key(string text)
    {
        text = text.Trim().ToLowerInvariant();
        if (text.StartsWith("the ", System.StringComparison.Ordinal))
            text = text.Substring(4);

        StringBuilder sb = new StringBuilder();
        foreach (char c in text)
        {
            char k = c == 'é' || c == 'è' || c == 'ê' ? 'e' : c;
            if ((k >= 'a' && k <= 'z') || (k >= '0' && k <= '9'))
                sb.Append(k);
        }
        return sb.ToString();
    }

    private bool AddTarget(string exhibitId, Transform root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return false;

        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers)
            b.Encapsulate(r.bounds);

        targets.Add(new GazeTarget { exhibitId = exhibitId, root = root, bounds = b });
        return true;
    }

    public void UpdateFrom(Transform head)
    {
        NearestExhibitId = "";
        NearestDistance = -1f;
        FacingAngle = -1f;
        GazeExhibitId = "";
        GazeDistance = -1f;

        Vector3 headPos = head.position;
        Vector3 forward = head.forward;
        forward.y = 0f;
        bool hasForward = forward.sqrMagnitude > 0.0001f;

        UpdateNearest(headPos, forward, hasForward);

        if (hasForward)
            UpdateGaze(headPos, forward);
    }

    private void UpdateNearest(Vector3 headPos, Vector3 forward, bool hasForward)
    {
        if (points == null)
            return;

        float bestDist = float.MaxValue;

        foreach (InfoPoint p in points)
        {
            if (p == null)
                continue;

            Vector3 d = p.transform.position - headPos;
            d.y = 0f;
            float dist = d.magnitude;

            if (dist < bestDist)
            {
                bestDist = dist;
                NearestExhibitId = p.exhibitId;
                NearestDistance = dist;
                FacingAngle = hasForward && dist > 0.01f ? Vector3.Angle(forward, d) : -1f;
            }
        }
    }

    private void UpdateGaze(Vector3 headPos, Vector3 forward)
    {
        float bestAngle = float.MaxValue;
        float bestDist = float.MaxValue;

        foreach (GazeTarget t in targets)
        {
            if (t.root == null)
                continue;

            Vector3 closest = t.bounds.ClosestPoint(headPos);
            Vector3 d = closest - headPos;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist > gazeMaxDistance)
                continue;

            float angle = AngleToBounds(headPos, forward, t.bounds);
            if (angle > gazeMarginAngle)
                continue;

            bool better = angle < bestAngle || (angle == bestAngle && dist < bestDist);
            if (better && IsVisible(headPos, t))
            {
                bestAngle = angle;
                bestDist = dist;
                GazeExhibitId = t.exhibitId;
                GazeDistance = dist;
            }
        }
    }

    private static float AngleToBounds(Vector3 headPos, Vector3 forward, Bounds b)
    {
        Vector3 toCenter = b.center - headPos;
        toCenter.y = 0f;
        if (toCenter.sqrMagnitude < 0.0001f)
            return 0f;

        float left = 0f;
        float right = 0f;

        for (int i = 0; i < 4; i++)
        {
            float x = (i & 1) == 0 ? b.min.x : b.max.x;
            float z = (i & 2) == 0 ? b.min.z : b.max.z;
            Vector3 toCorner = new Vector3(x - headPos.x, 0f, z - headPos.z);
            float offset = Vector3.SignedAngle(toCenter, toCorner, Vector3.up);
            left = Mathf.Min(left, offset);
            right = Mathf.Max(right, offset);
        }

        float center = Vector3.SignedAngle(forward, toCenter, Vector3.up);
        left += center;
        right += center;

        if (left <= 0f && right >= 0f)
            return 0f;

        return Mathf.Min(Mathf.Abs(left), Mathf.Abs(right));
    }

    private bool IsVisible(Vector3 headPos, GazeTarget t)
    {
        if (!checkLineOfSight)
            return true;

        Vector3 aim = t.bounds.center;
        aim.y = Mathf.Clamp(headPos.y, t.bounds.min.y, t.bounds.max.y);

        Vector3 dir = aim - headPos;
        float length = dir.magnitude - sightMargin;
        if (length <= 0f)
            return true;

        RaycastHit hit;
        if (!Physics.Raycast(headPos, dir.normalized, out hit, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return true;

        return hit.collider.transform.IsChildOf(t.root);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        foreach (GazeTarget t in targets)
            Gizmos.DrawWireCube(t.bounds.center, t.bounds.size);
    }
}
