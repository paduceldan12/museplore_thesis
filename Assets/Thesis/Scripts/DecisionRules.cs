using System;
using System.Collections.Generic;

// Οι κανόνες του μηχανισμού αποφάσεων (Βήμα 5) και η κατάστασή τους.
// Απλή κλάση C#, όχι component: δεν διαβάζει τη σκηνή, παίρνει ό,τι χρειάζεται στο Input.
// Έτσι οι κανόνες ελέγχονται και χωρίς Play (εργαλείο ελέγχου του 5γ).
public class DecisionRules
{
    // Η κατάσταση του επισκέπτη τη στιγμή της αξιολόγησης.
    public struct Input
    {
        public float t;             // χρόνος συνεδρίας (s)
        public bool valid;          // αρκετά δεδομένα στο χρονικό παράθυρο
        public string category;     // κατηγορία του μοντέλου (BehaviorClassifier)
        public float categoryAge;   // πόσα s μένει ίδια η κατηγορία
        public string areaId;       // τρέχουσα περιοχή
        public float areaAge;       // πόσα s είναι στην περιοχή
        public string exhibitId;    // έκθεμα του πλαισίου ("" αν κανένα)
        public float exhibitAge;    // πόσα s είναι το ίδιο έκθεμα
        public bool interacting;    // ανοιχτό πάνελ πληροφοριών
    }

    // Το αποτέλεσμα: δείχνω ή όχι, γιατί, και ποια παρέμβαση.
    public struct Decision
    {
        public bool show;
        public string reason;
        public InterventionData intervention;
    }

    public TimingConfig Config { get; private set; }
    public InterventionData Active { get; private set; }
    public float ActiveSince { get; private set; }
    public bool ActiveOnDemand { get; private set; }
    public bool Accepted { get; private set; }      // «Ναι»: φαίνεται το περιεχόμενο, η παρέμβαση μένει ενεργή
    public float AcceptedAt { get; private set; }
    public int AutoCount { get; private set; }
    public float LastAutoTime { get; private set; }

    private readonly List<InterventionData> catalog;
    private readonly HashSet<string> shown = new HashSet<string>();
    private readonly HashSet<string> dismissed = new HashSet<string>();

    private static readonly string[] HelpTypes = { "help_offer" };

    public DecisionRules(TimingConfig config, List<InterventionData> catalog)
    {
        Config = config;
        this.catalog = catalog;
    }

    // Αυτόματη αξιολόγηση. Ο πρώτος κανόνας που αποτυγχάνει δίνει τον λόγο.
    // Αν περάσουν όλοι, η παρέμβαση γίνεται ενεργή.
    public Decision Evaluate(Input i)
    {
        if (Config.policy == TimingConfig.OnDemand) return No("policy_on_demand");
        if (!i.valid) return No("features_invalid");
        if (Active != null) return No("intervention_active");
        if (Config.suspendWhileInteracting && i.interacting) return No("interacting");
        if (AutoCount >= Config.maxAutoPerVisit) return No("max_reached");
        if (i.t - LastAutoTime < Config.minSecondsBetweenAuto) return No("min_interval");
        if (!Config.AreaAllowed(i.areaId)) return No("area_not_allowed");

        List<InterventionData> found;
        if (Config.policy == TimingConfig.Adaptive)
        {
            if (string.IsNullOrEmpty(i.category) || i.category == BehaviorClassifier.Unknown) return No("no_category");
            if (i.categoryAge < Config.categoryMinSeconds) return No("category_unstable");

            string[] types = Config.TypesFor(i.category);
            if (types.Length == 0) return No("category_no_types");

            found = ForContext(i, types, true);
            if (found.Count == 0) return No("no_candidate");
        }
        else
        {
            List<InterventionData> points = ForContext(i, null, false);
            if (points.Count == 0) return No("no_fixed_point");

            found = new List<InterventionData>();
            foreach (InterventionData x in points)
                if ((HasExhibit(x) ? i.exhibitAge : i.areaAge) >= Config.fixedPointDwellSeconds)
                    found.Add(x);
            if (found.Count == 0) return No("dwell_short");
        }

        foreach (InterventionData x in found)
        {
            if (dismissed.Contains(x.id)) continue;
            if (Config.noRepeat && shown.Contains(x.id)) continue;

            AutoCount++;
            LastAutoTime = i.t;
            return Open(x, i.t, false, "rules_passed");
        }
        return No("already_shown");
    }

    // Βοήθεια κατ' απαίτηση: σε κάθε πολιτική, χωρίς τα όρια των αυτόματων παρεμβάσεων.
    public Decision RequestHelp(Input i)
    {
        if (Active != null) return No("intervention_active");

        List<InterventionData> found = ForContext(i, HelpTypes, true);
        if (found.Count == 0) return No("no_help_content");

        return Open(found[0], i.t, true, "help_request");
    }

    // «Ναι, δείξε μου»: η πρόταση απαντήθηκε, αλλά η παρέμβαση μένει ενεργή όσο φαίνεται το περιεχόμενο,
    // ώστε να μην εμφανιστεί άλλη (Βήμα 6). Επιστρέφει false αν καμία πρόταση δεν περιμένει απάντηση.
    public bool Accept(float t)
    {
        if (Active == null || Accepted) return false;

        Accepted = true;
        AcceptedAt = t;
        return true;
    }

    // Κλείνει την ενεργή παρέμβαση. Η απόρριψη τη βγάζει οριστικά από τις επόμενες προτάσεις.
    public InterventionData Close(string response)
    {
        InterventionData x = Active;
        if (x == null) return null;

        if (response == "dismissed")
            dismissed.Add(x.id);

        Active = null;
        Accepted = false;
        return x;
    }

    // Οι παρεμβάσεις που ταιριάζουν στο πλαίσιο, με σειρά προτεραιότητας:
    // πρώτα του εκθέματος, μετά της περιοχής, μετά οι γενικές. types == null: όλοι οι τύποι.
    private List<InterventionData> ForContext(Input i, string[] types, bool withGeneral)
    {
        List<InterventionData> result = new List<InterventionData>();
        int levels = withGeneral ? 3 : 2;

        for (int level = 0; level < levels; level++)
            foreach (InterventionData x in catalog)
            {
                if (types != null && Array.IndexOf(types, x.type) < 0) continue;
                if (Level(x) != level) continue;
                if (level == 0 && x.exhibitId != i.exhibitId) continue;
                if (level == 1 && x.areaId != i.areaId) continue;
                result.Add(x);
            }
        return result;
    }

    private static bool HasExhibit(InterventionData x) { return !string.IsNullOrEmpty(x.exhibitId); }

    private static int Level(InterventionData x)
    {
        if (HasExhibit(x)) return 0;
        if (!string.IsNullOrEmpty(x.areaId)) return 1;
        return 2;
    }

    private Decision Open(InterventionData x, float t, bool onDemand, string reason)
    {
        Active = x;
        ActiveSince = t;
        ActiveOnDemand = onDemand;
        Accepted = false;
        shown.Add(x.id);
        return new Decision { show = true, reason = reason, intervention = x };
    }

    private static Decision No(string reason)
    {
        return new Decision { show = false, reason = reason };
    }
}
