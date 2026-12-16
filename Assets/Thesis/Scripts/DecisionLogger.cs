using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using Debug = UnityEngine.Debug;

// Καταγραφή αποφάσεων και αποκρίσεων (Βήμα 7). Δύο αρχεία στον φάκελο της συνεδρίας:
//  - decisions.csv:     μία γραμμή για ΚΑΘΕ αξιολόγηση (κάθε 1 s και κάθε αίτηση βοήθειας),
//                       και όταν η απόφαση είναι «καμία παρέμβαση».
//  - interventions.csv: μία γραμμή για κάθε παρέμβαση που εμφανίστηκε: απόκριση, χρόνος απόκρισης,
//                       χρόνος ανάγνωσης και η επόμενη αλληλεπίδραση με το σχετικό έκθεμα.
// Γράφει με buffer, όπως τα άλλα αρχεία, ώστε να μην επηρεάζει την απόδοση.
public class DecisionLogger : MonoBehaviour
{
    [Header("Συνδέσεις")]
    public SessionManager session;
    public DecisionEngine engine;

    [Header("Ρυθμίσεις")]
    public float flushInterval = 2f;
    [Tooltip("Πόσα s μετά την εμφάνιση μετρά μια αλληλεπίδραση με το έκθεμα ως «επόμενη αλληλεπίδραση».")]
    public float followupWindow = 60f;

    public int RowCount { get; private set; }           // γραμμές στο decisions.csv
    public int InterventionCount { get; private set; }  // γραμμές στο interventions.csv

    private const string DecisionsHeader =
        "session_id,t,kind,policy,area_id,exhibit_id,valid," +
        "avg_speed,still_time,dir_changes,viewing_time,interactions,returns," +
        "category,category_age,interacting,decision,reason,intervention_id";

    private const string InterventionsHeader =
        "session_id,intervention_id,type,trigger,policy,area_id,exhibit_id,category,target_exhibits," +
        "shown_t,response,response_t,response_time,content_closed_t,read_time," +
        "followup_exhibit,followup_event,followup_t,followup_delay";

    private static readonly CultureInfo inv = CultureInfo.InvariantCulture;

    private StreamWriter writer, interventionsWriter;
    private readonly StringBuilder buffer = new StringBuilder();
    private readonly StringBuilder interventionsBuffer = new StringBuilder();
    private float flushTimer;
    private readonly Stopwatch watch = new Stopwatch(); // χρόνος που ξοδεύεται στην καταγραφή

    // Μία παρέμβαση που εμφανίστηκε και δεν έχει γραφτεί ακόμα.
    private class Record
    {
        public InterventionData x;
        public bool onDemand;
        public DecisionRules.Input input;   // η αξιολόγηση που την εμφάνισε
        public float shownT;
        public string response = "";
        public float responseT = float.NaN;
        public float contentClosedT = float.NaN;
        public bool closed;                 // δεν φαίνεται πια (απάντηση ή κλείσιμο περιεχομένου)
        public string followupExhibit = "", followupEvent = "";
        public float followupT = float.NaN;
    }

    private readonly List<Record> pending = new List<Record>();
    private Record current;                         // αυτή που φαίνεται τώρα (το πολύ μία)
    private DecisionRules.Input lastShowInput;      // η αξιολόγηση με «show», λίγο πριν από την εμφάνιση

    private void Start()
    {
        if (session == null || engine == null || engine.events == null)
        {
            Debug.LogError("DecisionLogger: Συμπλήρωσε τα πεδία Session και Engine στον Inspector.");
            enabled = false;
            return;
        }

        string path = Path.Combine(session.SessionFolder, "decisions.csv");
        writer = new StreamWriter(path, false, new UTF8Encoding(false));
        writer.WriteLine(DecisionsHeader);

        string path2 = Path.Combine(session.SessionFolder, "interventions.csv");
        interventionsWriter = new StreamWriter(path2, false, new UTF8Encoding(false));
        interventionsWriter.WriteLine(InterventionsHeader);

        engine.Evaluated += OnEvaluated;
        engine.InterventionShown += OnShown;
        engine.InterventionAccepted += OnAccepted;
        engine.InterventionClosed += OnClosed;
        engine.events.EventLogged += OnEvent;

        Debug.Log("DecisionLogger: Καταγραφή αποφάσεων στο " + path + " και παρεμβάσεων στο interventions.csv");
    }

    // ---------- decisions.csv ----------

    // Μία αξιολόγηση: ό,τι είδαν οι κανόνες, τι αποφάσισαν και γιατί.
    private void OnEvaluated(DecisionRules.Input i, DecisionRules.Decision d, FeatureVector f, bool help)
    {
        if (writer == null) return;
        watch.Start();

        if (d.show) lastShowInput = i;

        // Τα χαρακτηριστικά με τις ίδιες στρογγυλοποιήσεις με το features.csv (είσοδος του μοντέλου).
        buffer.Append(session.SessionId).Append(',')
              .Append(i.t.ToString("F3", inv)).Append(',')
              .Append(help ? "help" : "auto").Append(',')
              .Append(engine.Policy).Append(',')
              .Append(i.areaId).Append(',')
              .Append(i.exhibitId).Append(',')
              .Append(i.valid ? 1 : 0).Append(',')
              .Append(f.avgSpeed.ToString("F3", inv)).Append(',')
              .Append(f.stillTime.ToString("F2", inv)).Append(',')
              .Append(f.directionChanges).Append(',')
              .Append(f.viewingTime.ToString("F2", inv)).Append(',')
              .Append(f.interactions).Append(',')
              .Append(f.returns).Append(',')
              .Append(i.category).Append(',')
              .Append(i.categoryAge.ToString("F1", inv)).Append(',')
              .Append(i.interacting ? 1 : 0).Append(',')
              .Append(d.show ? "show" : "none").Append(',')
              .Append(d.reason).Append(',')
              .Append(d.show && d.intervention != null ? d.intervention.id : "").Append('\n');

        RowCount++;
        watch.Stop();
    }

    // ---------- interventions.csv ----------

    private void OnShown(InterventionData x, bool onDemand)
    {
        current = new Record { x = x, onDemand = onDemand, input = lastShowInput, shownT = session.Elapsed };
        pending.Add(current);
    }

    private void OnAccepted(InterventionData x)
    {
        if (current == null || current.x != x) return;
        current.response = "accepted";
        current.responseT = session.Elapsed;
    }

    private void OnClosed(InterventionData x, string response)
    {
        if (current == null || current.x != x) return;

        if (response == "content_closed")
        {
            current.contentClosedT = session.Elapsed;   // η απόκριση έμεινε "accepted"
        }
        else
        {
            current.response = response;
            current.responseT = session.Elapsed;
        }

        current.closed = true;
        current = null;
    }

    // Επόμενη αλληλεπίδραση: η πρώτη επιλογή εκθέματος ή άνοιγμα πληροφοριών για το σχετικό έκθεμα
    // (της παρέμβασης ή της σύγκρισης) μέσα σε followupWindow s από την εμφάνιση.
    // Η γενική βοήθεια δεν έχει έκθεμα: μετρά η πρώτη αλληλεπίδραση με οποιοδήποτε έκθεμα.
    private void OnEvent(LoggedEvent e)
    {
        if (e.type != "exhibit_select" && e.type != "info_open") return;
        if (string.IsNullOrEmpty(e.exhibitId)) return;

        foreach (Record r in pending)
        {
            if (r.followupEvent != "" || e.t < r.shownT || e.t - r.shownT > followupWindow) continue;
            if (!IsRelated(r.x, e.exhibitId)) continue;

            r.followupExhibit = e.exhibitId;
            r.followupEvent = e.type;
            r.followupT = e.t;
        }
    }

    private static bool IsRelated(InterventionData x, string exhibitId)
    {
        bool hasTarget = !string.IsNullOrEmpty(x.exhibitId) || !string.IsNullOrEmpty(x.relatedExhibitId);
        if (!hasTarget) return true;
        return exhibitId == x.exhibitId || exhibitId == x.relatedExhibitId;
    }

    // Μια παρέμβαση γράφεται όταν έχει κλείσει ΚΑΙ (βρέθηκε επόμενη αλληλεπίδραση ή πέρασε το παράθυρο).
    private void CheckPending(bool final)
    {
        float now = session.Elapsed;

        // Με τη σειρά εμφάνισης.
        for (int k = 0; k < pending.Count; )
        {
            Record r = pending[k];
            bool done = r.closed && (r.followupEvent != "" || now - r.shownT > followupWindow);
            if (!done && !final) { k++; continue; }

            WriteRecord(r);
            pending.RemoveAt(k);
        }
    }

    private void WriteRecord(Record r)
    {
        string response = r.response == "" ? "open_at_end" : r.response;   // έκλεισε το Play ενώ φαινόταν
        string targets = r.x.exhibitId +
                         (string.IsNullOrEmpty(r.x.relatedExhibitId) ? "" : "|" + r.x.relatedExhibitId);

        interventionsBuffer.Append(session.SessionId).Append(',')
            .Append(r.x.id).Append(',')
            .Append(r.x.type).Append(',')
            .Append(r.onDemand ? "help" : "auto").Append(',')
            .Append(engine.Policy).Append(',')
            .Append(r.input.areaId).Append(',')
            .Append(r.input.exhibitId).Append(',')
            .Append(r.input.category).Append(',')
            .Append(targets).Append(',')
            .Append(F(r.shownT)).Append(',')
            .Append(response).Append(',')
            .Append(F(r.responseT)).Append(',')
            .Append(F(r.responseT - r.shownT)).Append(',')
            .Append(F(r.contentClosedT)).Append(',')
            .Append(F(r.contentClosedT - r.responseT)).Append(',')
            .Append(r.followupExhibit).Append(',')
            .Append(r.followupEvent).Append(',')
            .Append(F(r.followupT)).Append(',')
            .Append(F(r.followupT - r.shownT)).Append('\n');

        InterventionCount++;
    }

    private static string F(float v)
    {
        return float.IsNaN(v) ? "" : v.ToString("F3", inv);
    }

    // ---------- εγγραφή ----------

    private void Update()
    {
        flushTimer += Time.deltaTime;
        if (flushTimer >= flushInterval)
        {
            flushTimer = 0f;
            Flush(false);
        }
    }

    private void Flush(bool final)
    {
        if (writer == null) return;

        watch.Start();
        CheckPending(final);

        if (buffer.Length > 0)
        {
            writer.Write(buffer.ToString());
            writer.Flush();
            buffer.Clear();
        }
        if (interventionsBuffer.Length > 0)
        {
            interventionsWriter.Write(interventionsBuffer.ToString());
            interventionsWriter.Flush();
            interventionsBuffer.Clear();
        }
        watch.Stop();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) Flush(false);
    }

    private void OnDestroy()
    {
        if (engine != null)
        {
            engine.Evaluated -= OnEvaluated;
            engine.InterventionShown -= OnShown;
            engine.InterventionAccepted -= OnAccepted;
            engine.InterventionClosed -= OnClosed;
            if (engine.events != null) engine.events.EventLogged -= OnEvent;
        }
        if (writer == null) return;

        Flush(true);   // ό,τι εκκρεμεί γράφεται με ό,τι είναι γνωστό
        writer.Close();
        interventionsWriter.Close();
        writer = null;
        interventionsWriter = null;

        double perRow = RowCount > 0 ? watch.Elapsed.TotalMilliseconds / RowCount : 0;
        Debug.Log("DecisionLogger: Το αρχείο αποφάσεων έκλεισε με " + RowCount + " αξιολογήσεις (" +
                  perRow.ToString("F3", inv) + " ms ανά γραμμή, μαζί με την εγγραφή στον δίσκο). " +
                  "Παρεμβάσεις: " + InterventionCount + ".");
    }
}
