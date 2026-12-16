using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// Οθόνη debug (Βήμα 8): δείχνει σε πραγματικό χρόνο τι «βλέπει» και τι αποφασίζει ο μηχανισμός,
// δηλαδή χαρακτηριστικά, κατηγορία, πολιτική, απόφαση και λόγο, σε κάθε αξιολόγηση (κάθε 1 s και σε κάθε «?»).
// Ανοίγει από την αρχή αν το timing_config.json έχει "debugMode": true (δουλεύει και στο Quest, με το
// εξωτερικό αρχείο), και ανοιγοκλείνει με F9 στο PC (στο laptop: Fn+F9).
// Μόνο διαβάζει: δεν αλλάζει καμία απόφαση. Δεν έχει collider, οπότε δεν κόβει το βλέμμα προς τους πίνακες
// ούτε την ακτίνα των χειριστηρίων.
// Ξεκινά μετά τα υπόλοιπα (EventLogger: session_start, DecisionEngine: κανόνες), ώστε το debug_on
// να γράφεται μετά το session_start στο events.csv.
[DefaultExecutionOrder(110)]
public class DebugOverlay : MonoBehaviour
{
    public DecisionEngine engine;
    public GameObject panelRoot;      // το canvas που ανοιγοκλείνει
    public TMP_Text text;

    [Tooltip("Ανοιγοκλείσιμο με F9 (Fn+F9 στο laptop)")]
    public bool enableHotkey = true;

    public bool Visible { get; private set; }
    public int UpdateCount { get; private set; }   // πόσες φορές ξαναγράφτηκε το κείμενο (για έλεγχο)

    private static readonly CultureInfo inv = CultureInfo.InvariantCulture;

    private bool hasData;
    private DecisionRules.Input lastInput;
    private DecisionRules.Decision lastDecision;
    private FeatureVector lastFeatures;
    private bool lastHelp;
    private readonly StringBuilder sb = new StringBuilder(512);

    private void Start()
    {
        if (engine == null || panelRoot == null || text == null)
        {
            Debug.LogError("DebugOverlay: Λείπει σύνδεση (Engine, Panel Root ή Text).");
            enabled = false;
            return;
        }

        engine.Evaluated += OnEvaluated;
        engine.InterventionShown += OnShown;
        engine.InterventionAccepted += OnAccepted;
        engine.InterventionClosed += OnClosed;

        bool fromConfig = engine.Config != null && engine.Config.debugMode;
        SetVisible(fromConfig, fromConfig ? "debugMode στις ρυθμίσεις" : null);
    }

    private void OnDestroy()
    {
        if (engine == null) return;
        engine.Evaluated -= OnEvaluated;
        engine.InterventionShown -= OnShown;
        engine.InterventionAccepted -= OnAccepted;
        engine.InterventionClosed -= OnClosed;
    }

    private void Update()
    {
        if (!enableHotkey) return;
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.f9Key.wasPressedThisFrame)
            Toggle();
    }

    public void Toggle()
    {
        SetVisible(!Visible, "F9");
    }

    // reason == null: χωρίς μήνυμα (κλειστή από την αρχή).
    public void SetVisible(bool visible, string reason)
    {
        Visible = visible;
        panelRoot.SetActive(visible);
        if (visible) Refresh();

        if (reason == null) return;
        Debug.Log("DebugOverlay: " + (visible ? "ανοιχτή" : "κλειστή") + " (" + reason + ")");
        // Στο events.csv, ώστε να φαίνεται πότε ο «επισκέπτης» έβλεπε την οθόνη debug.
        if (engine.events != null)
            engine.events.Log(visible ? "debug_on" : "debug_off");
    }

    private void OnEvaluated(DecisionRules.Input input, DecisionRules.Decision d, FeatureVector f, bool help)
    {
        hasData = true;
        lastInput = input;
        lastDecision = d;
        lastFeatures = f;
        lastHelp = help;
        Refresh();
    }

    private void OnShown(InterventionData x, bool onDemand) { Refresh(); }
    private void OnAccepted(InterventionData x) { Refresh(); }
    private void OnClosed(InterventionData x, string response) { Refresh(); }

    // Ξαναγράφει το κείμενο μόνο όταν η οθόνη φαίνεται (κλειστή: σχεδόν μηδενικό κόστος).
    private void Refresh()
    {
        if (!Visible || text == null) return;
        text.text = Compose();
        UpdateCount++;
    }

    public string Compose()
    {
        sb.Length = 0;
        TimingConfig c = engine.Config;
        DecisionRules rules = engine.Rules;

        sb.Append("<b>DEBUG</b>   t = ").Append(F1(lastInput.t)).Append(" s   πολιτική <b>")
          .Append(c != null ? c.policy : "-").Append("</b> (").Append(engine.ConfigSource).Append(")\n");

        if (!hasData)
        {
            sb.Append("<color=#999>Αναμονή για την πρώτη αξιολόγηση…</color>");
            return sb.ToString();
        }

        FeatureVector f = lastFeatures;
        sb.Append("<color=#8CF>Χαρακτηριστικά</color> (").Append(F0(f.window)).Append(" s): ")
          .Append(lastInput.valid ? "έγκυρα" : "<color=#FA4>μη έγκυρα</color>").Append('\n');
        sb.Append("  ταχύτητα ").Append(f.avgSpeed.ToString("F2", inv)).Append(" m/s · ακινησία ")
          .Append(F1(f.stillTime)).Append(" s · αλλαγές κατεύθυνσης ").Append(f.directionChanges).Append('\n');
        sb.Append("  βλέμμα σε πίνακα ").Append(F1(f.viewingTime)).Append(" s · αλληλεπιδράσεις ")
          .Append(f.interactions).Append(" · επιστροφές ").Append(f.returns).Append('\n');

        sb.Append("<color=#8CF>Κατηγορία</color>: ").Append(lastInput.category)
          .Append(" (").Append(F0(lastInput.categoryAge)).Append(" s)\n");
        sb.Append("<color=#8CF>Περιοχή</color>: ").Append(Dash(lastInput.areaId)).Append(" (")
          .Append(F0(lastInput.areaAge)).Append(" s) · <color=#8CF>Έκθεμα</color>: ")
          .Append(Dash(lastInput.exhibitId)).Append('\n');
        sb.Append("<color=#8CF>Αλληλεπίδραση</color>: ").Append(lastInput.interacting ? "ναι (πάνελ πληροφοριών)" : "όχι")
          .Append('\n');

        sb.Append("<color=#8CF>Απόφαση</color> (").Append(lastHelp ? "βοήθεια" : "αυτόματη").Append("): ");
        if (lastDecision.show)
            sb.Append("<color=#6E6><b>ΕΜΦΑΝΙΣΗ</b> ").Append(lastDecision.intervention != null ? lastDecision.intervention.id : "")
              .Append("</color>");
        else
            sb.Append("<color=#BBB><b>ΚΑΜΙΑ</b></color>");
        sb.Append(" · λόγος <b>").Append(lastDecision.reason).Append("</b>\n");

        if (rules != null)
        {
            sb.Append("<color=#8CF>Ενεργή</color>: ");
            if (rules.Active == null) sb.Append("-");
            else sb.Append(rules.Active.id).Append(rules.Accepted ? " (περιεχόμενο)" : " (πρόταση)");
            sb.Append(" · αυτόματες ").Append(rules.AutoCount).Append(" / ").Append(c != null ? c.maxAutoPerVisit : 0);
            if (rules.AutoCount > 0) sb.Append(" · τελευταία στο ").Append(F1(rules.LastAutoTime)).Append(" s");
        }
        return sb.ToString();
    }

    private static string F0(float v) { return v.ToString("F0", inv); }
    private static string F1(float v) { return v.ToString("F1", inv); }
    private static string Dash(string s) { return string.IsNullOrEmpty(s) ? "-" : s; }
}
