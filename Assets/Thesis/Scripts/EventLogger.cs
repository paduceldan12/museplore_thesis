using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

public class EventLogger : MonoBehaviour
{
    [Header("Συνδέσεις")]
    public SessionManager session;
    public Transform head;
    public TrackingGuard tracking;

    [Header("Ρυθμίσεις")]
    public float flushInterval = 2f;
    public bool logToConsole = true;

    public string CurrentAreaId { get; set; } = "";

    public event System.Action<LoggedEvent> EventLogged;

    private StreamWriter writer;
    private StringBuilder buffer = new StringBuilder();
    private float flushTimer;
    private int eventCount;

    private Vector3 lastHeadPosition;
    private bool hasLastPosition;

    private static readonly CultureInfo inv = CultureInfo.InvariantCulture;

    private void Start()
    {
        if (session == null)
        {
            Debug.LogError("EventLogger: Συμπλήρωσε το πεδίο Session στο Inspector.");
            enabled = false;
            return;
        }

        string path = Path.Combine(session.SessionFolder, "events.csv");
        writer = new StreamWriter(path, false, new UTF8Encoding(false));
        writer.WriteLine("session_id,t,event,exhibit_id,area_id,value,pos_x,pos_y,pos_z");

        Log("session_start");
        Debug.Log("EventLogger: Καταγραφή γεγονότων στο " + path);
    }

    public void Log(string eventType, string exhibitId = "", float value = float.NaN)
    {
        if (session == null)
            return;

        float now = session.Elapsed;
        Vector3 p = CurrentPosition();

        buffer.Append(session.SessionId).Append(',')
              .Append(now.ToString("F3", inv)).Append(',')
              .Append(eventType).Append(',')
              .Append(exhibitId).Append(',')
              .Append(CurrentAreaId).Append(',')
              .Append(float.IsNaN(value) ? "" : value.ToString("F3", inv)).Append(',')
              .Append(p.x.ToString("F3", inv)).Append(',')
              .Append(p.y.ToString("F3", inv)).Append(',')
              .Append(p.z.ToString("F3", inv)).Append('\n');

        eventCount++;

        if (logToConsole)
            Debug.Log("EventLogger: " + eventType + (exhibitId != "" ? " " + exhibitId : ""));

        if (EventLogged != null)
            EventLogged(new LoggedEvent { t = now, type = eventType, exhibitId = exhibitId, areaId = CurrentAreaId, value = value });
    }

    private bool HeadIsValid()
    {
        return head != null && (tracking == null || tracking.IsTracking);
    }

    private Vector3 CurrentPosition()
    {
        if (HeadIsValid())
            return head.position;
        if (hasLastPosition)
            return lastHeadPosition;
        return head != null ? head.position : Vector3.zero;
    }

    private void Update()
    {
        if (HeadIsValid())
        {
            lastHeadPosition = head.position;
            hasLastPosition = true;
        }

        flushTimer += Time.deltaTime;
        if (flushTimer >= flushInterval)
        {
            flushTimer = 0f;
            Flush();
        }
    }

    private void Flush()
    {
        if (writer == null || buffer.Length == 0)
            return;

        writer.Write(buffer.ToString());
        writer.Flush();
        buffer.Clear();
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

        Log("session_end");
        Flush();
        writer.Close();
        writer = null;

        Debug.Log("EventLogger: Το αρχείο γεγονότων έκλεισε με " + eventCount + " γεγονότα.");
    }
}

public struct LoggedEvent
{
    public float t;
    public string type;
    public string exhibitId;
    public string areaId;
    public float value;
}
