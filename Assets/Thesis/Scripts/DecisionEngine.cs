using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

// Μηχανισμός αποφάσεων (Βήμα 5). Κάθε φορά που υπολογίζονται χαρακτηριστικά (1 s), μαζεύει
// την κατάσταση της σκηνής και ρωτά τους κανόνες (DecisionRules) αν θα δείξει παρέμβαση.
// Το μοντέλο ΜΟΝΟ αναγνωρίζει την κατηγορία. Την απόφαση την παίρνει αυτό το script.
[DefaultExecutionOrder(100)] // ξεκινά μετά το BehaviorClassifier: βλέπει την κατηγορία του ίδιου δευτερολέπτου
public class DecisionEngine : MonoBehaviour
{
    [Header("Ρυθμίσεις")]
    public TextAsset configFile;

    [Header("Συνδέσεις")]
    public SessionManager session;
    public FeatureExtractor features;
    public BehaviorClassifier classifier;
    public InterventionDatabase interventions;
    public InteractionWatcher interaction;
    public ExhibitProximity proximity;
    public EventLogger events;

    public TimingConfig Config { get; private set; }
    public DecisionRules Rules { get; private set; }
    public DecisionRules.Input LastInput { get; private set; }
    public DecisionRules.Decision LastDecision { get; private set; }
    public string Policy { get { return Config.policy; } }

    // Από πού ήρθαν οι ρυθμίσεις (Βήμα 8). Αποθηκεύονται και με τη συνεδρία.
    public const string ExternalConfigName = "timing_config.json";
    public const string ExampleConfigName = "timing_config.example.json";
    public const string SourceExternal = "external";   // εξωτερικό αρχείο στο persistentDataPath
    public const string SourceBuiltIn = "built_in";    // το αρχείο του build
    public const string SourceFallback = "fallback";   // αποτυχία φόρτωσης: μόνο βοήθεια κατ' απαίτηση
    public string ConfigSource { get; private set; }
    public string ConfigPath { get; private set; }
    public string ConfigError { get; private set; }

    // Για τη διεπαφή (Βήμα 6): εμφάνιση (παρέμβαση, κατ' απαίτηση), αποδοχή («Ναι»: δείξε το περιεχόμενο)
    // και κλείσιμο (παρέμβαση, απόκριση ή "content_closed" όταν κλείνει το περιεχόμενο).
    public event Action<InterventionData, bool> InterventionShown;
    public event Action<InterventionData> InterventionAccepted;
    public event Action<InterventionData, string> InterventionClosed;

    // Για την καταγραφή (Βήμα 7): κάθε αξιολόγηση, και όσες κατέληξαν σε «καμία παρέμβαση».
    // (είσοδος των κανόνων, απόφαση, χαρακτηριστικά, true αν ήταν αίτηση βοήθειας)
    public event Action<DecisionRules.Input, DecisionRules.Decision, FeatureVector, bool> Evaluated;

    private static readonly string[] Responses = { "accepted", "dismissed", "closed", "no_response", "superseded" };
    private static readonly CultureInfo inv = CultureInfo.InvariantCulture;

    private string lastCategory, lastArea, lastExhibit;
    private float categorySince, areaSince, exhibitSince;
    private string lastReason = "";

    private void Awake()
    {
        LoadConfig();
        WriteExample();
    }

    // Βήμα 8: οι ρυθμίσεις αλλάζουν χωρίς νέο build. Αν υπάρχει εξωτερικό timing_config.json στον φάκελο
    // της εφαρμογής (persistentDataPath, στο Quest: Android/data/<εφαρμογή>/files/), ισχύει αυτό.
    // Αλλιώς ισχύει το αρχείο του build (configFile). Αν αυτό που διαλέχτηκε είναι χαλασμένο, ισχύει
    // η ασφαλής λειτουργία (μόνο βοήθεια κατ' απαίτηση): ποτέ σιωπηλά άλλο αρχείο από αυτό που διαλέχτηκε.
    private void LoadConfig()
    {
        string external = Path.Combine(Application.persistentDataPath, ExternalConfigName);
        string error;

        if (File.Exists(external))
        {
            ConfigPath = external;
            string text = null;
            try { text = File.ReadAllText(external); }
            catch (Exception e) { Debug.LogWarning("DecisionEngine: Δεν διαβάστηκε το " + external + ": " + e.Message); }

            Config = TimingConfig.LoadText(text, out error);
            ConfigSource = SourceExternal;
        }
        else
        {
            ConfigPath = configFile != null ? configFile.name + " (build)" : "";
            Config = TimingConfig.Load(configFile, out error);
            ConfigSource = SourceBuiltIn;
        }

        if (Config != null)
        {
            ConfigError = "";
            string from = ConfigSource == SourceExternal ? "εξωτερικό αρχείο " + ConfigPath : "αρχείο του build";
            string message = "DecisionEngine: Ρυθμίσεις από " + from + ". " + Config.Summary();

            // Στον Editor κίτρινο, για να μην ξεχαστεί ένα εξωτερικό αρχείο από κάποια δοκιμή.
            if (ConfigSource == SourceExternal && Application.isEditor) Debug.LogWarning(message);
            else Debug.Log(message);
        }
        else
        {
            ConfigError = error;
            ConfigSource = SourceFallback;
            Debug.LogWarning("DecisionEngine: Οι ρυθμίσεις δεν φορτώθηκαν από " + ConfigPath + " (" + error + "). " +
                             "Χωρίς αυτόματες παρεμβάσεις, μόνο βοήθεια κατ' απαίτηση.");
            Config = TimingConfig.OnDemandOnly();
        }
    }

    // Υπόδειγμα για τον διαχειριστή: αντίγραφο του αρχείου του build δίπλα στο σημείο όπου μπαίνει
    // το εξωτερικό. Ξαναγράφεται σε κάθε εκκίνηση, ώστε να είναι πάντα ίδιο με το build.
    private void WriteExample()
    {
        if (configFile == null) return;

        string example = Path.Combine(Application.persistentDataPath, ExampleConfigName);
        try { File.WriteAllText(example, configFile.text); }
        catch (Exception e) { Debug.LogWarning("DecisionEngine: Δεν γράφτηκε το υπόδειγμα " + example + ": " + e.Message); }
    }

    private void Start()
    {
        if (session == null || features == null || classifier == null || interventions == null ||
            interaction == null || proximity == null || events == null)
        {
            Debug.LogError("DecisionEngine: Συμπλήρωσε όλα τα πεδία στις Συνδέσεις.");
            enabled = false;
            return;
        }

        Rules = new DecisionRules(Config, interventions.GetAll());
        features.FeaturesComputed += OnFeatures;
    }

    private void OnDestroy()
    {
        if (features != null)
            features.FeaturesComputed -= OnFeatures;
    }

    // Κάθε 1 s: αυτόματη αξιολόγηση.
    private void OnFeatures(FeatureVector f)
    {
        DecisionRules.Input input = BuildInput(f.t, f.valid, f.areaId);
        DecisionRules.Decision d = Rules.Evaluate(input);
        LastInput = input;
        LastDecision = d;

        if (Evaluated != null)
            Evaluated(input, d, f, false);

        if (d.show)
            Show(d, input);
        else if (d.reason != lastReason)
            Debug.Log("Απόφαση: καμία παρέμβαση (" + d.reason + ", " + Describe(input) + ")");

        lastReason = d.show ? "" : d.reason;
    }

    // Κουμπί βοήθειας (Βήμα 6). Δουλεύει σε κάθε πολιτική.
    public void RequestHelp()
    {
        if (!enabled) return;

        if (Rules.Active != null)
        {
            if (Rules.Accepted)
                CloseContent();
            else
                Respond("superseded");
        }

        FeatureVector f = features.Current;
        DecisionRules.Input input = BuildInput(session.Elapsed, f.valid, f.areaId);
        DecisionRules.Decision d = Rules.RequestHelp(input);

        if (Evaluated != null)
            Evaluated(input, d, f, true);

        if (d.show)
            Show(d, input);
        else
            Debug.Log("Βοήθεια: δεν βρέθηκε περιεχόμενο (" + d.reason + ")");
    }

    // Απόκριση του επισκέπτη στην πρόταση (Βήμα 6) ή λήξη χρόνου.
    // Το "accepted" δεν κλείνει την παρέμβαση: δείχνει το περιεχόμενο, που κλείνει με το CloseContent.
    public void Respond(string response)
    {
        if (!enabled || Rules == null || Rules.Active == null) return;

        if (Array.IndexOf(Responses, response) < 0)
        {
            Debug.LogWarning("DecisionEngine: Άγνωστη απόκριση «" + response + "».");
            return;
        }

        if (Rules.Accepted)
        {
            Debug.LogWarning("DecisionEngine: Η πρόταση έχει ήδη απαντηθεί («" + response + "» αγνοήθηκε).");
            return;
        }

        float responseTime = session.Elapsed - Rules.ActiveSince;
        InterventionData x = Rules.Active;

        if (response == "accepted")
            Rules.Accept(session.Elapsed);
        else
            Rules.Close(response);

        events.Log("intervention_" + response, x.exhibitId, responseTime);
        Debug.Log("Παρέμβαση " + x.id + ": " + response + " σε " + responseTime.ToString("F1", inv) + " s");

        if (response == "accepted")
        {
            if (InterventionAccepted != null)
                InterventionAccepted(x);
        }
        else if (InterventionClosed != null)
        {
            InterventionClosed(x, response);
        }
    }

    // Κλείσιμο του περιεχομένου μετά το «Ναι». Τιμή στο events.csv: πόσα s φαινόταν.
    public void CloseContent()
    {
        if (!enabled || Rules == null || Rules.Active == null || !Rules.Accepted) return;

        float readTime = session.Elapsed - Rules.AcceptedAt;
        InterventionData x = Rules.Close("content_closed");

        events.Log("intervention_content_closed", x.exhibitId, readTime);
        Debug.Log("Παρέμβαση " + x.id + ": κλείσιμο περιεχομένου μετά από " + readTime.ToString("F1", inv) + " s");

        if (InterventionClosed != null)
            InterventionClosed(x, "content_closed");
    }

    // Αν ο επισκέπτης δεν απαντήσει, η πρόταση κλείνει μόνη της (0 = ποτέ).
    // Μετά το «Ναι» δεν υπάρχει όριο: το περιεχόμενο το κλείνει ο επισκέπτης.
    private void Update()
    {
        if (Rules == null || Rules.Active == null || Rules.Accepted || Config.promptTimeoutSeconds <= 0f) return;

        if (session.Elapsed - Rules.ActiveSince >= Config.promptTimeoutSeconds)
            Respond("no_response");
    }

    private DecisionRules.Input BuildInput(float t, bool valid, string areaId)
    {
        string category = classifier.CurrentCategory;
        string exhibit = ContextExhibit();

        if (category != lastCategory) { lastCategory = category; categorySince = t; }
        if (areaId != lastArea) { lastArea = areaId; areaSince = t; }
        if (exhibit != lastExhibit) { lastExhibit = exhibit; exhibitSince = t; }

        return new DecisionRules.Input
        {
            t = t,
            valid = valid,
            category = category,
            categoryAge = t - categorySince,
            areaId = areaId,
            areaAge = t - areaSince,
            exhibitId = exhibit,
            exhibitAge = t - exhibitSince,
            interacting = interaction.IsInteracting
        };
    }

    // Το έκθεμα του πλαισίου: αυτό που κοιτάει, αλλιώς το πλησιέστερο αν είναι αρκετά κοντά.
    private string ContextExhibit()
    {
        if (proximity.GazeExhibitId != "")
            return proximity.GazeExhibitId;

        if (proximity.NearestExhibitId != "" && proximity.NearestDistance >= 0f &&
            proximity.NearestDistance <= Config.contextMaxDistance)
            return proximity.NearestExhibitId;

        return "";
    }

    private void Show(DecisionRules.Decision d, DecisionRules.Input input)
    {
        InterventionData x = d.intervention;
        bool onDemand = Rules.ActiveOnDemand;

        events.Log("intervention_shown", x.exhibitId);
        Debug.Log("Παρέμβαση " + (onDemand ? "κατ' απαίτηση" : "αυτόματη") + ": " + x.id +
                  " (" + d.reason + ", " + Describe(input) + ") «" + x.promptText + "»");

        if (InterventionShown != null)
            InterventionShown(x, onDemand);
    }

    private static string Describe(DecisionRules.Input i)
    {
        return "t=" + i.t.ToString("F1", inv) + ", " + i.category + " " + i.categoryAge.ToString("F0", inv) + " s, " +
               (i.areaId == "" ? "-" : i.areaId) + ", " + (i.exhibitId == "" ? "-" : i.exhibitId);
    }
}
