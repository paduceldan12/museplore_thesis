using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;   // ProfilerRecorderHandle, ProfilerRecorderDescription
using UnityEngine;

// Βήμα 9, «Έλεγχος απόδοσης»: μετρά τον χρόνο κάθε καρέ, με και χωρίς τον μηχανισμό της πτυχιακής.
// Μπαίνει σε δικό του GameObject (ThesisPerf), ώστε να μετρά και όταν τα υπόλοιπα είναι απενεργοποιημένα.
// Στη μέτρηση δεν γράφει τίποτα στον δίσκο και δεν δεσμεύει μνήμη: όλα πάνε σε πίνακες που
// φτιάχνονται στην αρχή και γράφονται μία φορά στο τέλος.
[DefaultExecutionOrder(-10000)]
public class PerfMonitor : MonoBehaviour
{
    [Tooltip("Για τη σύγκριση: απενεργοποιεί στο Play τα αντικείμενα της πτυχιακής. Η σκηνή δεν αλλάζει. ΝΑ ΞΕΤΣΕΚΑΡΙΣΤΕΙ μετά τη δοκιμή.")]
    public bool withoutThesis = false;
    public string[] thesisObjects = { "ThesisSystems", "ThesisUI", "ThesisDebug", "ThesisZones" };

    [Tooltip("Δευτερόλεπτα που δεν μετρώνται στην αρχή (φόρτωση, μεταγλώττιση).")]
    public float warmupSeconds = 10f;
    [Tooltip("Διάρκεια της μέτρησης.")]
    public float measureSeconds = 60f;
    public int maxFrames = 30000;

    // Χρόνοι του Unity για κάθε καρέ (ProfilerRecorder). PlayerLoop = όλος ο βρόχος του παιχνιδιού,
    // BehaviourUpdate / LateBehaviourUpdate / FixedBehaviourUpdate = όλα τα scripts (μουσείο + δικά μας).
    private static readonly string[] MarkerNames = { "PlayerLoop", "BehaviourUpdate", "LateBehaviourUpdate", "FixedBehaviourUpdate" };
    private const string GcCounter = "GC Allocated In Frame";

    private ProfilerRecorder[] markers;
    private bool[] markerOk;
    private ProfilerRecorder gc;
    private bool gcOk;

    private float[] dt;
    private float[][] markerMs;
    private long[] gcBytes;
    private bool[] focused;
    private int count;

    private float start;
    private bool measuring, done;
    private string sessionId = "", sessionFolder = "";
    private string thesisState = "";
    private bool thesisRanEarly;

    public bool Done { get { return done; } }

    private void Awake()
    {
        var states = new List<string>();
        foreach (string name in thesisObjects)
        {
            GameObject go = GameObject.Find(name);
            if (go != null && withoutThesis)
                go.SetActive(false);
            states.Add(name + (go == null ? " (δεν βρέθηκε)" : go.activeSelf ? " ενεργό" : " ανενεργό"));
        }
        thesisState = string.Join(", ", states);

        if (withoutThesis)
        {
            // Αν κάποιο script της πτυχιακής πρόλαβε να ξεκινήσει πριν από εμάς, η σύγκριση δεν είναι καθαρή.
            SessionManager sm = FindAnyObjectByType<SessionManager>(FindObjectsInactive.Include);
            thesisRanEarly = sm != null && !string.IsNullOrEmpty(sm.SessionId);
            Debug.LogWarning("PerfMonitor: ΧΩΡΙΣ τον μηχανισμό της πτυχιακής (μόνο για τη μέτρηση απόδοσης). " +
                             "Ξετσέκαρε το «Without Thesis» μετά τη δοκιμή.\n" + thesisState +
                             (thesisRanEarly ? "\nΠΡΟΣΟΧΗ: το SessionManager ξεκίνησε πριν από την απενεργοποίηση." : ""));
        }

        dt = new float[maxFrames];
        gcBytes = new long[maxFrames];
        focused = new bool[maxFrames];
        markerMs = new float[MarkerNames.Length][];
        for (int i = 0; i < MarkerNames.Length; i++)
            markerMs[i] = new float[maxFrames];
    }

    private void Start()
    {
        // Ποιοι μετρητές υπάρχουν σε αυτή την έκδοση / πλατφόρμα (στο build χωρίς Development δεν υπάρχουν όλοι).
        var available = new Dictionary<string, ProfilerRecorderDescription>();
        var handles = new List<ProfilerRecorderHandle>();
        ProfilerRecorderHandle.GetAvailable(handles);
        foreach (ProfilerRecorderHandle h in handles)
        {
            ProfilerRecorderDescription d = ProfilerRecorderHandle.GetDescription(h);
            if (!available.ContainsKey(d.Name))
                available.Add(d.Name, d);
        }

        markers = new ProfilerRecorder[MarkerNames.Length];
        markerOk = new bool[MarkerNames.Length];
        for (int i = 0; i < MarkerNames.Length; i++)
        {
            ProfilerRecorderDescription d;
            if (available.TryGetValue(MarkerNames[i], out d))
            {
                markers[i] = ProfilerRecorder.StartNew(d.Category, d.Name, 1);
                markerOk[i] = markers[i].Valid;
            }
        }
        ProfilerRecorderDescription g;
        if (available.TryGetValue(GcCounter, out g))
        {
            gc = ProfilerRecorder.StartNew(g.Category, g.Name, 1);
            gcOk = gc.Valid;
        }

        SessionManager sm = FindAnyObjectByType<SessionManager>();
        if (sm != null && sm.isActiveAndEnabled)
        {
            sessionId = sm.SessionId;
            sessionFolder = sm.SessionFolder;
        }

        start = Time.realtimeSinceStartup;
        Debug.Log("PerfMonitor: " + (withoutThesis ? "ΧΩΡΙΣ" : "ΜΕ") + " τον μηχανισμό. Αναμονή " + warmupSeconds +
                  " s, μέτρηση " + measureSeconds + " s. Μετρητές: " + MarkerList() + ".");
    }

    private void Update()
    {
        if (done)
            return;

        float now = Time.realtimeSinceStartup - start;
        if (!measuring)
        {
            measuring = now >= warmupSeconds;
            return;   // οι τιμές «LastValue» είναι του προηγούμενου καρέ: η πρώτη μετρημένη γραμμή είναι το επόμενο καρέ
        }

        if (count < maxFrames)
        {
            dt[count] = Time.unscaledDeltaTime * 1000f;
            for (int i = 0; i < markers.Length; i++)
                markerMs[i][count] = markerOk[i] ? markers[i].LastValue / 1e6f : -1f;
            gcBytes[count] = gcOk ? gc.LastValue : -1;
            focused[count] = Application.isFocused;
            count++;
        }

        if (now >= warmupSeconds + measureSeconds || count >= maxFrames)
            Finish(true);
    }

    private void OnDestroy()
    {
        if (!done && count > 0)
            Finish(false);   // Stop πριν τελειώσει η μέτρηση: γράφεται ό,τι μετρήθηκε, σημειωμένο ως ημιτελές
        if (markers != null)
            foreach (ProfilerRecorder r in markers)
                r.Dispose();
        gc.Dispose();
    }

    private void Finish(bool complete)
    {
        done = true;
        CultureInfo inv = CultureInfo.InvariantCulture;

        string run = DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + (withoutThesis ? "without" : "with");
        string folder = Path.Combine(Application.persistentDataPath, "ThesisPerf");
        Directory.CreateDirectory(folder);

        int lost = 0;
        double sumDt = 0;
        long gcTotal = 0;
        int gcFrames = 0;
        for (int k = 0; k < count; k++)
        {
            if (!focused[k]) lost++;
            sumDt += dt[k];
            if (gcBytes[k] > 0) { gcTotal += gcBytes[k]; gcFrames++; }
        }
        double fps = sumDt > 0 ? count * 1000.0 / sumDt : 0;

        // Ένα αρχείο με όλα τα καρέ (για την ανάλυση) ...
        var csv = new StringBuilder();
        csv.Append("frame,dt_ms");
        foreach (string m in MarkerNames) csv.Append(',').Append(m.ToLowerInvariant()).Append("_ms");
        csv.Append(",gc_bytes,focused\n");
        for (int k = 0; k < count; k++)
        {
            csv.Append(k).Append(',').Append(dt[k].ToString("F4", inv));
            for (int i = 0; i < MarkerNames.Length; i++)
                csv.Append(',').Append(markerMs[i][k].ToString("F4", inv));
            csv.Append(',').Append(gcBytes[k]).Append(',').Append(focused[k] ? 1 : 0).Append('\n');
        }

        // ... και μία σύνοψη με τις συνθήκες της μέτρησης.
        var js = new StringBuilder();
        js.Append("{\n");
        Field(js, "run", run);
        Field(js, "mode", withoutThesis ? "without" : "with");
        Field(js, "sessionId", sessionId);
        Raw(js, "complete", complete ? "true" : "false");
        Raw(js, "thesisRanEarly", thesisRanEarly ? "true" : "false");
        Field(js, "thesisObjects", thesisState);
        Field(js, "startedLocal", DateTime.Now.AddSeconds(-(Time.realtimeSinceStartup - start)).ToString("yyyy-MM-dd HH:mm:ss", inv));
        Field(js, "platform", Application.platform.ToString());
        Field(js, "device", SystemInfo.deviceModel);
        Field(js, "cpu", SystemInfo.processorType);
        Field(js, "gpu", SystemInfo.graphicsDeviceName);
        Field(js, "unityVersion", Application.unityVersion);
        Raw(js, "isEditor", Application.isEditor ? "true" : "false");
        Raw(js, "targetFrameRate", Application.targetFrameRate.ToString(inv));
        Raw(js, "vSyncCount", QualitySettings.vSyncCount.ToString(inv));
        Field(js, "quality", QualitySettings.names[QualitySettings.GetQualityLevel()]);
        Raw(js, "warmupSeconds", warmupSeconds.ToString("R", inv));
        Raw(js, "measureSeconds", measureSeconds.ToString("R", inv));
        Raw(js, "frames", count.ToString(inv));
        Raw(js, "focusLostFrames", lost.ToString(inv));
        Raw(js, "fps", fps.ToString("F2", inv));
        Raw(js, "gcTotalBytes", gcOk ? gcTotal.ToString(inv) : "-1");
        Raw(js, "gcFramesWithAlloc", gcOk ? gcFrames.ToString(inv) : "-1");
        js.Append("  \"stats\": {\n");
        Stats(js, "dt_ms", dt);
        for (int i = 0; i < MarkerNames.Length; i++)
            if (markerOk[i])
                Stats(js, MarkerNames[i].ToLowerInvariant() + "_ms", markerMs[i]);
        js.Length -= 2;   // το τελευταίο ",\n"
        js.Append("\n  }\n}\n");

        var utf8 = new UTF8Encoding(false);
        string csvPath = Path.Combine(folder, run + ".csv");
        File.WriteAllText(csvPath, csv.ToString(), utf8);
        File.WriteAllText(Path.Combine(folder, run + ".json"), js.ToString(), utf8);
        if (sessionFolder != "" && Directory.Exists(sessionFolder))
            File.WriteAllText(Path.Combine(sessionFolder, "perf.json"), js.ToString(), utf8);

        float[] sorted = Sorted(dt);
        string msg = "PerfMonitor (" + (withoutThesis ? "ΧΩΡΙΣ" : "ΜΕ") + " τον μηχανισμό" + (complete ? "" : ", ΗΜΙΤΕΛΗΣ") + "): " +
                     count + " καρέ, " + fps.ToString("F1", inv) + " FPS. Καρέ: διάμεσος " +
                     Pct(sorted, 0.5).ToString("F2", inv) + " ms, 99% ≤ " + Pct(sorted, 0.99).ToString("F2", inv) + " ms.";
        if (markerOk[1])
            msg += " Scripts (Update): διάμεσος " + Pct(Sorted(markerMs[1]), 0.5).ToString("F3", inv) + " ms.";
        if (gcOk)
            msg += " GC: " + (gcTotal / 1024.0).ToString("F1", inv) + " KB.";
        if (lost > 0)
            msg += " Χωρίς εστίαση: " + lost + " καρέ.";
        msg += (complete ? " Μπορείς να πατήσεις Stop." : "") + "\n" + csvPath;
        if (complete) Debug.Log(msg); else Debug.LogWarning(msg);
    }

    // ---------------------------------------------------------------------------------------------
    private string MarkerList()
    {
        var parts = new List<string>();
        for (int i = 0; i < MarkerNames.Length; i++)
            parts.Add(MarkerNames[i] + (markerOk[i] ? " ναι" : " όχι"));
        parts.Add("GC " + (gcOk ? "ναι" : "όχι"));
        return string.Join(", ", parts);
    }

    private float[] Sorted(float[] values)
    {
        var s = new float[count];
        Array.Copy(values, s, count);
        Array.Sort(s);
        return s;
    }

    private static double Pct(float[] sorted, double p)
    {
        if (sorted.Length == 0) return 0;
        int k = (int)Math.Ceiling(p * sorted.Length) - 1;
        return sorted[Math.Max(0, Math.Min(sorted.Length - 1, k))];
    }

    private void Stats(StringBuilder js, string name, float[] values)
    {
        CultureInfo inv = CultureInfo.InvariantCulture;
        float[] s = Sorted(values);
        double sum = 0;
        foreach (float v in s) sum += v;
        js.Append("    \"").Append(name).Append("\": { ")
          .Append("\"mean\": ").Append((s.Length > 0 ? sum / s.Length : 0).ToString("F4", inv))
          .Append(", \"median\": ").Append(Pct(s, 0.5).ToString("F4", inv))
          .Append(", \"p95\": ").Append(Pct(s, 0.95).ToString("F4", inv))
          .Append(", \"p99\": ").Append(Pct(s, 0.99).ToString("F4", inv))
          .Append(", \"max\": ").Append((s.Length > 0 ? s[s.Length - 1] : 0).ToString("F4", inv))
          .Append(" },\n");
    }

    private static void Field(StringBuilder js, string name, string value)
    {
        js.Append("  \"").Append(name).Append("\": \"")
          .Append((value ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"")).Append("\",\n");
    }

    private static void Raw(StringBuilder js, string name, string value)
    {
        js.Append("  \"").Append(name).Append("\": ").Append(value).Append(",\n");
    }
}
