using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

public class FeatureExtractor : MonoBehaviour
{
    [Header("Συνδέσεις")]
    public SessionManager session;
    public BehaviorLogger behavior;
    public EventLogger events;
    public ScenarioLabeler labeler;

    [Header("Παράθυρο")]
    public float windowSeconds = 30f;
    public float computeInterval = 1f;
    [Range(0f, 1f)] public float minCoverage = 0.5f;

    [Header("Όρια")]
    public float stillSpeed = 0.15f;
    public float segmentLength = 1f;
    public float directionChangeAngle = 45f;
    public float nearDistance = 4f;
    public float maxGap = 1f;

    [Header("Έξοδος")]
    public bool writeCsv = true;
    public float flushInterval = 5f;
    public float consoleEvery = 5f;

    public FeatureVector Current { get; private set; }
    public event System.Action<FeatureVector> FeaturesComputed;

    private readonly List<BehaviorSample> samples = new List<BehaviorSample>();
    private readonly List<LoggedEvent> recentEvents = new List<LoggedEvent>();
    private float lastInterventionTime;

    private float computeTimer;
    private float flushTimer;
    private float consoleTimer;
    private StreamWriter writer;
    private StringBuilder buffer = new StringBuilder();
    private static readonly CultureInfo inv = CultureInfo.InvariantCulture;

    private void Start()
    {
        if (session == null || behavior == null || events == null)
        {
            Debug.LogError("FeatureExtractor: Συμπλήρωσε τα πεδία Session, Behavior και Events.");
            enabled = false;
            return;
        }

        behavior.SampleTaken += OnSample;
        events.EventLogged += OnEvent;

        if (writeCsv)
        {
            string path = Path.Combine(session.SessionFolder, "features.csv");
            writer = new StreamWriter(path, false, new UTF8Encoding(false));
            writer.WriteLine("session_id,t,window,coverage,valid,avg_speed,still_time,dir_changes," +
                             "near_exhibit_time,viewing_time,interactions,returns,time_since_intervention,area_id,nearest_exhibit,label,label_age");
            Debug.Log("FeatureExtractor: Χαρακτηριστικά στο " + path);
        }
    }

    private void OnSample(BehaviorSample s)
    {
        samples.Add(s);
    }

    private void OnEvent(LoggedEvent e)
    {
        recentEvents.Add(e);
        if (e.type == "intervention_shown")
            lastInterventionTime = e.t;
    }

    private void Update()
    {
        computeTimer += Time.deltaTime;
        if (computeTimer >= computeInterval)
        {
            computeTimer = 0f;
            Compute(session.Elapsed);
        }

        flushTimer += Time.deltaTime;
        if (flushTimer >= flushInterval)
        {
            flushTimer = 0f;
            Flush();
        }
    }

    private void Compute(float now)
    {
        float start = now - windowSeconds;
        while (samples.Count > 0 && samples[0].t < start)
            samples.RemoveAt(0);
        while (recentEvents.Count > 0 && recentEvents[0].t < start)
            recentEvents.RemoveAt(0);

        float coverage = 0f, pathLength = 0f, pathTime = 0f, stillTime = 0f, nearTime = 0f, viewTime = 0f;
        int directionChanges = 0;
        bool hasHeading = false;
        float refHeading = 0f;
        Vector3 segStart = samples.Count > 0 ? samples[0].position : Vector3.zero;

        for (int i = 1; i < samples.Count; i++)
        {
            BehaviorSample a = samples[i - 1];
            BehaviorSample b = samples[i];
            float dt = b.t - a.t;
            if (dt <= 0f || dt > maxGap || b.teleported)
            {
                segStart = b.position;
                if (dt > 0f && dt <= maxGap)
                    coverage += dt;
                continue;
            }

            coverage += dt;

            if (b.exhibitDistance >= 0f && b.exhibitDistance <= nearDistance)
                nearTime += dt;

            if (!string.IsNullOrEmpty(b.gazeExhibitId))
                viewTime += dt;

            float dx = b.position.x - a.position.x;
            float dz = b.position.z - a.position.z;
            float d = Mathf.Sqrt(dx * dx + dz * dz);

            pathLength += d;
            pathTime += dt;

            if (d / dt < stillSpeed)
                stillTime += dt;

            float sx = b.position.x - segStart.x;
            float sz = b.position.z - segStart.z;
            if (sx * sx + sz * sz >= segmentLength * segmentLength)
            {
                float heading = Mathf.Atan2(sx, sz) * Mathf.Rad2Deg;
                if (!hasHeading)
                {
                    refHeading = heading;
                    hasHeading = true;
                }
                else if (Mathf.Abs(Mathf.DeltaAngle(refHeading, heading)) >= directionChangeAngle)
                {
                    directionChanges++;
                    refHeading = heading;
                }
                segStart = b.position;
            }
        }

        int interactions = 0, returns = 0;
        foreach (LoggedEvent e in recentEvents)
        {
            if (e.type == "info_open")
                interactions++;
            else if (e.type == "area_enter" && e.value >= 2f)
                returns++;
        }

        BehaviorSample last = samples.Count > 0 ? samples[samples.Count - 1] : default(BehaviorSample);

        FeatureVector f = new FeatureVector
        {
            t = now,
            window = windowSeconds,
            coverage = coverage,
            valid = coverage >= minCoverage * windowSeconds,
            avgSpeed = pathTime > 0f ? pathLength / pathTime : 0f,
            stillTime = stillTime,
            directionChanges = directionChanges,
            nearExhibitTime = nearTime,
            viewingTime = viewTime,
            interactions = interactions,
            returns = returns,
            timeSinceIntervention = now - lastInterventionTime,
            areaId = last.areaId ?? "",
            nearestExhibitId = last.nearestExhibitId ?? "",
            label = labeler != null ? labeler.CurrentLabel : "",
            labelAge = labeler != null ? labeler.LabelAge : 0f
        };

        Current = f;
        if (FeaturesComputed != null)
            FeaturesComputed(f);

        if (writer != null)
            WriteRow(f);

        consoleTimer += computeInterval;
        if (consoleEvery > 0f && consoleTimer >= consoleEvery)
        {
            consoleTimer = 0f;
            Debug.Log("Features: valid=" + (f.valid ? 1 : 0) +
                      " ταχύτητα=" + f.avgSpeed.ToString("F2", inv) +
                      " ακινησία=" + f.stillTime.ToString("F1", inv) +
                      " αλλαγές=" + f.directionChanges +
                      " κοντά=" + f.nearExhibitTime.ToString("F1", inv) +
                      " κοιτάει=" + f.viewingTime.ToString("F1", inv) +
                      " αλληλ.=" + f.interactions +
                      " επιστρ.=" + f.returns);
        }
    }

    private void WriteRow(FeatureVector f)
    {
        buffer.Append(session.SessionId).Append(',')
              .Append(f.t.ToString("F3", inv)).Append(',')
              .Append(f.window.ToString("F1", inv)).Append(',')
              .Append(f.coverage.ToString("F2", inv)).Append(',')
              .Append(f.valid ? 1 : 0).Append(',')
              .Append(f.avgSpeed.ToString("F3", inv)).Append(',')
              .Append(f.stillTime.ToString("F2", inv)).Append(',')
              .Append(f.directionChanges).Append(',')
              .Append(f.nearExhibitTime.ToString("F2", inv)).Append(',')
              .Append(f.viewingTime.ToString("F2", inv)).Append(',')
              .Append(f.interactions).Append(',')
              .Append(f.returns).Append(',')
              .Append(f.timeSinceIntervention.ToString("F2", inv)).Append(',')
              .Append(f.areaId).Append(',')
              .Append(f.nearestExhibitId).Append(',')
              .Append(f.label).Append(',')
              .Append(f.labelAge.ToString("F2", inv)).Append('\n');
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
        if (behavior != null)
            behavior.SampleTaken -= OnSample;
        if (events != null)
            events.EventLogged -= OnEvent;

        if (writer == null)
            return;
        Flush();
        writer.Close();
        writer = null;
    }
}
