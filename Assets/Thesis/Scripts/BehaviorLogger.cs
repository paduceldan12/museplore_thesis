using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using Debug = UnityEngine.Debug;

public class BehaviorLogger : MonoBehaviour
{
    [Header("Συνδέσεις")]
    public SessionManager session;
    public Transform head;
    public ExhibitProximity proximity;
    public AreaTracker areas;
    public TrackingGuard tracking;
    public LocomotionWatcher locomotion;

    [Header("Ρυθμίσεις")]
    public float sampleInterval = 0.2f;
    public float flushInterval = 2f;

    public event System.Action<BehaviorSample> SampleTaken;

    private StreamWriter writer;
    private StringBuilder buffer = new StringBuilder();
    private float sampleTimer;
    private float flushTimer;
    private int rowCount;
    private int lastTeleportCount;

    private Stopwatch sampleWatch = new Stopwatch();
    private Stopwatch flushWatch = new Stopwatch();
    private int flushCount;

    private static readonly CultureInfo inv = CultureInfo.InvariantCulture;

    private void Start()
    {
        if (session == null || head == null)
        {
            Debug.LogError("BehaviorLogger: Συμπλήρωσε τα πεδία Session και Head στο Inspector.");
            enabled = false;
            return;
        }

        string path = Path.Combine(session.SessionFolder, "samples.csv");
        writer = new StreamWriter(path, false, new UTF8Encoding(false));
        writer.WriteLine("session_id,t,pos_x,pos_y,pos_z,yaw,pitch,nearest_exhibit,exhibit_dist,facing_angle,gaze_exhibit,gaze_dist,area_id,teleport");

        Debug.Log("BehaviorLogger: Καταγραφή στο " + path);
    }

    private void Update()
    {
        sampleTimer += Time.deltaTime;
        if (sampleTimer >= sampleInterval)
        {
            sampleTimer -= sampleInterval;
            sampleWatch.Start();
            AddSample();
            sampleWatch.Stop();
        }

        flushTimer += Time.deltaTime;
        if (flushTimer >= flushInterval)
        {
            flushTimer = 0f;
            Flush();
        }
    }

    private void AddSample()
    {
        if (tracking != null && !tracking.IsTracking)
            return;

        if (proximity != null)
            proximity.UpdateFrom(head);

        Vector3 p = head.position;
        Vector3 e = head.eulerAngles;

        float yaw = e.y;
        float pitch = e.x > 180f ? e.x - 360f : e.x;

        int teleported = 0;
        if (locomotion != null)
        {
            if (locomotion.TeleportCount != lastTeleportCount)
                teleported = 1;
            lastTeleportCount = locomotion.TeleportCount;
        }

        BehaviorSample s = new BehaviorSample
        {
            t = session.Elapsed,
            position = p,
            yaw = yaw,
            nearestExhibitId = proximity != null ? proximity.NearestExhibitId : "",
            exhibitDistance = proximity != null ? proximity.NearestDistance : -1f,
            facingAngle = proximity != null ? proximity.FacingAngle : -1f,
            gazeExhibitId = proximity != null ? proximity.GazeExhibitId : "",
            areaId = areas != null ? areas.CurrentAreaId : "",
            teleported = teleported == 1
        };
        float gazeDistance = proximity != null ? proximity.GazeDistance : -1f;

        buffer.Append(session.SessionId).Append(',')
              .Append(s.t.ToString("F3", inv)).Append(',')
              .Append(s.position.x.ToString("F3", inv)).Append(',')
              .Append(s.position.y.ToString("F3", inv)).Append(',')
              .Append(s.position.z.ToString("F3", inv)).Append(',')
              .Append(s.yaw.ToString("F1", inv)).Append(',')
              .Append(pitch.ToString("F1", inv)).Append(',')
              .Append(s.nearestExhibitId).Append(',')
              .Append(s.exhibitDistance.ToString("F2", inv)).Append(',')
              .Append(s.facingAngle.ToString("F1", inv)).Append(',')
              .Append(s.gazeExhibitId).Append(',')
              .Append(gazeDistance.ToString("F2", inv)).Append(',')
              .Append(s.areaId).Append(',')
              .Append(teleported).Append('\n');

        rowCount++;

        if (SampleTaken != null)
            SampleTaken(s);
    }

    private void Flush()
    {
        if (writer == null || buffer.Length == 0)
            return;

        flushWatch.Start();
        writer.Write(buffer.ToString());
        writer.Flush();
        buffer.Clear();
        flushWatch.Stop();
        flushCount++;
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
            Flush();
    }

    private void OnDestroy()
    {
        if (writer == null)
            return;

        Flush();
        writer.Close();
        writer = null;

        double msPerSample = rowCount > 0 ? sampleWatch.Elapsed.TotalMilliseconds / rowCount : 0;
        double msPerFlush = flushCount > 0 ? flushWatch.Elapsed.TotalMilliseconds / flushCount : 0;

        Debug.Log("BehaviorLogger: Το αρχείο έκλεισε με " + rowCount + " δείγματα.\n" +
                  "Μέσος χρόνος ανά δείγμα: " + msPerSample.ToString("F4", inv) + " ms, " +
                  "ανά εγγραφή στον δίσκο: " + msPerFlush.ToString("F4", inv) + " ms (" + flushCount + " εγγραφές).");
    }
}
