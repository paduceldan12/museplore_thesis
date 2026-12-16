using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Έλεγχος του μηχανισμού αποφάσεων (Βήμα 5, και Β9 «Έλεγχος αποφάσεων»).
// Τρέχει τους κανόνες χωρίς Play, με σενάρια, και γράφει αναμενόμενο / πραγματικό αποτέλεσμα.
// Οι ρυθμίσεις και ο κατάλογος των σεναρίων φτιάχνονται εδώ, ώστε ο έλεγχος να μην αλλάζει
// όταν αλλάζουν τα πραγματικά αρχεία. Τα πραγματικά αρχεία ελέγχονται χωριστά (ενότητα Α).
public static class DecisionRulesCheck
{
    private const string ConfigAsset = "Assets/Thesis/Data/timing_config.json";
    private const string InterventionsAsset = "Assets/Thesis/Data/interventions.json";

    private static int passed;
    private static int total;

    [MenuItem("Thesis/Έλεγχος κανόνων αποφάσεων")]
    public static void Run()
    {
        passed = 0;
        total = 0;

        CheckFiles();
        CheckSettings();
        CheckAdaptive();
        CheckLimits();
        CheckPriority();
        CheckFixedPoints();
        CheckHelp();
        CheckAccept();

        string message = "Έλεγχος κανόνων: " + passed + " / " + total + " έλεγχοι πέτυχαν.";
        if (passed == total)
            Debug.Log(message);
        else
            Debug.LogError(message);
    }

    // Α. Τα πραγματικά αρχεία του project.
    private static void CheckFiles()
    {
        TextAsset configFile = AssetDatabase.LoadAssetAtPath<TextAsset>(ConfigAsset);
        TimingConfig config = TimingConfig.Load(configFile, out string error);
        Expect("Α1. Φόρτωση του timing_config.json", "φορτώθηκε", config != null ? "φορτώθηκε" : "σφάλμα: " + error);

        TextAsset catalogFile = AssetDatabase.LoadAssetAtPath<TextAsset>(InterventionsAsset);
        int help = 0;
        if (catalogFile != null)
        {
            InterventionList list = JsonUtility.FromJson<InterventionList>(catalogFile.text);
            if (list != null && list.interventions != null)
                foreach (InterventionData x in list.interventions)
                    if (x.type == "help_offer" && string.IsNullOrEmpty(x.exhibitId) && string.IsNullOrEmpty(x.areaId))
                        help++;
        }
        Expect("Α2. Γενική βοήθεια στο interventions.json (για τη βοήθεια κατ' απαίτηση)", "ναι", help > 0 ? "ναι" : "όχι");
    }

    // Β. Έλεγχος των ρυθμίσεων κατά τη φόρτωση.
    private static void CheckSettings()
    {
        TimingConfig c;

        Expect("Β1. Κανονικές ρυθμίσεις", "φορτώθηκε", LoadResult(Base()));

        c = Base(); c.policy = "adaptiv";
        Expect("Β2. Άγνωστη πολιτική", "σφάλμα", LoadResult(c));

        c = Base(); c.minSecondsBetweenAuto = -1;
        Expect("Β3. Αρνητικό ελάχιστο διάστημα", "σφάλμα", LoadResult(c));

        c = Base(); c.promptTimeoutSeconds = -5;
        Expect("Β4. Αρνητικός χρόνος απόκρισης", "σφάλμα", LoadResult(c));

        c = Base(); c.allowedAreas = new string[0];
        Expect("Β5. Καμία επιτρεπτή περιοχή", "σφάλμα", LoadResult(c));

        c = Base(); c.categoryRules[3].category = "bored";
        Expect("Β6. Άγνωστη κατηγορία σε κανόνα", "σφάλμα", LoadResult(c));

        c = Base(); c.categoryRules[2].types = new[] { "help" };
        Expect("Β7. Άγνωστος τύπος παρέμβασης", "σφάλμα", LoadResult(c));

        TimingConfig broken = TimingConfig.Load(new TextAsset("{ \"policy\": "), out string error);
        Expect("Β8. Κομμένο JSON", "σφάλμα", broken == null ? "σφάλμα" : "φορτώθηκε");

        TimingConfig missing = TimingConfig.Load(null, out error);
        Expect("Β9. Χωρίς αρχείο", "σφάλμα", missing == null ? "σφάλμα" : "φορτώθηκε");

        Expect("Β10. Ασφαλείς ρυθμίσεις όταν αποτύχει η φόρτωση", TimingConfig.OnDemand, TimingConfig.OnDemandOnly().policy);
    }

    // Γ. Λειτουργία Α (προσαρμοστική): η σειρά των κανόνων.
    private static void CheckAdaptive()
    {
        TimingConfig c = Base(); c.policy = TimingConfig.OnDemand;
        DecisionRules r = new DecisionRules(c, Catalog(false));
        Check("Γ1. Λειτουργία Γ: ποτέ αυτόματα", r.Evaluate(In(100, ex: "exhibit_guernica")), "policy_on_demand");

        r = new DecisionRules(Base(), Catalog(false));
        Check("Γ2. Λίγα δεδομένα στο παράθυρο", r.Evaluate(In(100, valid: false)), "features_invalid");
        Check("Γ3. Πριν περάσει το ελάχιστο διάστημα από την αρχή", r.Evaluate(In(30, ex: "exhibit_guernica")), "min_interval");
        Check("Γ4. Χωρίς περιοχή", r.Evaluate(In(70, area: "")), "area_not_allowed");
        Check("Γ5. Περιοχή εκτός λίστας", r.Evaluate(In(70, area: "Nowhere")), "area_not_allowed");
        Check("Γ6. Άγνωστη κατηγορία (αποτυχία μοντέλου)", r.Evaluate(In(70, cat: BehaviorClassifier.Unknown)), "no_category");
        Check("Γ7. Κατηγορία σταθερή μόνο 2 s", r.Evaluate(In(70, catAge: 2)), "category_unstable");
        Check("Γ8. Συνεχής μετακίνηση: κανένας τύπος", r.Evaluate(In(70, cat: "continuous_movement")), "category_no_types");
        Check("Γ9. Παρατήρηση έργου χωρίς παρέμβαση", r.Evaluate(In(70, ex: "exhibit_la_vie")), "no_candidate");
        Check("Γ10. Ανοιχτό πάνελ πληροφοριών", r.Evaluate(In(70, ex: "exhibit_guernica", inter: true)), "interacting");
        Check("Γ11. Παρατήρηση της Γκερνίκας", r.Evaluate(In(70, ex: "exhibit_guernica")), "rules_passed", "OBS_GUERNICA");
        Check("Γ12. Ενώ φαίνεται ήδη παρέμβαση", r.Evaluate(In(71, cat: "limited_activity")), "intervention_active");
        r.Close("dismissed");
        Check("Γ13. 10 s μετά την προηγούμενη", r.Evaluate(In(80, cat: "limited_activity")), "min_interval");
        Check("Γ14. Ξανά η Γκερνίκα (απορρίφθηκε)", r.Evaluate(In(140, ex: "exhibit_guernica")), "already_shown");
        Check("Γ15. Σύγκριση στον Γέρο κιθαρίστα", r.Evaluate(In(141, ex: "exhibit_old_guitarist")), "rules_passed", "CMP_OLD_GUITARIST");
        r.Close("accepted");
        Check("Γ16. Περιορισμένη δραστηριότητα: προσφορά βοήθειας", r.Evaluate(In(210, cat: "limited_activity")), "rules_passed", "HELP_GENERAL");
        r.Close("no_response");
        Check("Γ17. Ξανά βοήθεια (χωρίς επανάληψη)", r.Evaluate(In(280, cat: "repeated_movement")), "already_shown");
        Expect("Γ18. Αυτόματες παρεμβάσεις μέχρι εδώ", "3", r.AutoCount.ToString());
    }

    // Δ. Οι ρυθμίσεις που αλλάζουν τη συμπεριφορά.
    private static void CheckLimits()
    {
        TimingConfig c = Base(); c.maxAutoPerVisit = 1; c.noRepeat = false;
        DecisionRules r = new DecisionRules(c, Catalog(false));
        Check("Δ1. Πρώτη αυτόματη (μέγιστο 1)", r.Evaluate(In(70, cat: "limited_activity")), "rules_passed", "HELP_GENERAL");
        r.Close("accepted");
        Check("Δ2. Δεύτερη: έφτασε το μέγιστο", r.Evaluate(In(200, cat: "limited_activity")), "max_reached");

        c = Base(); c.noRepeat = false;
        r = new DecisionRules(c, Catalog(false));
        r.Evaluate(In(70, cat: "limited_activity"));
        r.Close("accepted");
        Check("Δ3. Επανάληψη επιτρέπεται: ξανά η ίδια", r.Evaluate(In(140, cat: "limited_activity")), "rules_passed", "HELP_GENERAL");
        r.Close("dismissed");
        Check("Δ4. Επανάληψη επιτρέπεται, αλλά απορρίφθηκε", r.Evaluate(In(210, cat: "limited_activity")), "already_shown");

        c = Base(); c.suspendWhileInteracting = false;
        r = new DecisionRules(c, Catalog(false));
        Check("Δ5. Χωρίς αναστολή, με ανοιχτό πάνελ", r.Evaluate(In(70, ex: "exhibit_guernica", inter: true)), "rules_passed", "OBS_GUERNICA");

        c = Base(); c.allowedAreas = new[] { "Room1", "Room2" };
        r = new DecisionRules(c, Catalog(false));
        Check("Δ6. Lobby εκτός επιτρεπτών περιοχών", r.Evaluate(In(70, cat: "limited_activity", area: "Lobby")), "area_not_allowed");

        c = Base(); c.categoryRules[1].types = new[] { "comparison" };
        r = new DecisionRules(c, Catalog(false));
        Check("Δ7. Παρατήρηση επιτρέπει μόνο σύγκριση", r.Evaluate(In(70, ex: "exhibit_guernica")), "no_candidate");
    }

    // Ε. Προτεραιότητα: έκθεμα, μετά περιοχή, μετά γενική.
    private static void CheckPriority()
    {
        DecisionRules r = new DecisionRules(Base(), Catalog(true));
        Check("Ε1. Βοήθεια της περιοχής πριν από τη γενική", r.Evaluate(In(70, cat: "limited_activity", area: "Room1")), "rules_passed", "HELP_ROOM1");
        r.Close("accepted");
        Check("Ε2. Παρατήρηση εκθέματος πριν από της περιοχής", r.Evaluate(In(140, area: "Room1", ex: "exhibit_starry_night")), "rules_passed", "OBS_STARRY_NIGHT");
        r.Close("accepted");
        Check("Ε3. Μετά, η παρατήρηση της περιοχής", r.Evaluate(In(210, area: "Room1", ex: "exhibit_starry_night")), "rules_passed", "OBS_ROOM1");
    }

    // ΣΤ. Λειτουργία Β (προκαθορισμένα σημεία): χωρίς το μοντέλο.
    private static void CheckFixedPoints()
    {
        TimingConfig c = Base(); c.policy = TimingConfig.FixedPoints;
        DecisionRules r = new DecisionRules(c, Catalog(false));
        Check("ΣΤ1. Μακριά από προκαθορισμένο σημείο", r.Evaluate(In(70, cat: BehaviorClassifier.Unknown)), "no_fixed_point");
        Check("ΣΤ2. Στη Γκερνίκα μόνο 1 s", r.Evaluate(In(70, cat: BehaviorClassifier.Unknown, ex: "exhibit_guernica", exAge: 1)), "dwell_short");
        Check("ΣΤ3. Στη Γκερνίκα 3 s, χωρίς μοντέλο", r.Evaluate(In(71, cat: BehaviorClassifier.Unknown, ex: "exhibit_guernica", exAge: 3)), "rules_passed", "OBS_GUERNICA");
        r.Close("accepted");
        Check("ΣΤ4. Η γενική βοήθεια δεν είναι σημείο", r.Evaluate(In(140, cat: "limited_activity")), "no_fixed_point");
        Check("ΣΤ5. Το ίδιο σημείο ξανά", r.Evaluate(In(140, ex: "exhibit_guernica")), "already_shown");

        r = new DecisionRules(c, Catalog(true));
        Check("ΣΤ6. Περιοχή Room1 για 2 s", r.Evaluate(In(70, area: "Room1", areaAge: 2)), "dwell_short");
        Check("ΣΤ7. Περιοχή Room1 για 5 s", r.Evaluate(In(70, area: "Room1", areaAge: 5)), "rules_passed", "HELP_ROOM1");
    }

    // Ζ. Βοήθεια κατ' απαίτηση: σε κάθε λειτουργία.
    private static void CheckHelp()
    {
        TimingConfig c = Base(); c.policy = TimingConfig.OnDemand;
        DecisionRules r = new DecisionRules(c, Catalog(false));
        Check("Ζ1. Βοήθεια στη Λειτουργία Γ, από την αρχή", r.RequestHelp(In(5, valid: false)), "help_request", "HELP_GENERAL");
        Check("Ζ2. Βοήθεια ενώ φαίνεται ήδη", r.RequestHelp(In(6)), "intervention_active");
        r.Close("closed");
        Check("Ζ3. Ξανά βοήθεια (επιτρέπεται πάντα)", r.RequestHelp(In(7)), "help_request", "HELP_GENERAL");
        Expect("Ζ4. Η βοήθεια δεν μετρά στις αυτόματες", "0", r.AutoCount.ToString());

        r = new DecisionRules(Base(), Catalog(true));
        Check("Ζ5. Βοήθεια στο Room1: της περιοχής", r.RequestHelp(In(5, area: "Room1")), "help_request", "HELP_ROOM1");

        r = new DecisionRules(Base(), new List<InterventionData>());
        Check("Ζ6. Κατάλογος χωρίς βοήθεια", r.RequestHelp(In(5)), "no_help_content");

        r = new DecisionRules(TimingConfig.OnDemandOnly(), Catalog(false));
        Check("Ζ7. Χαλασμένες ρυθμίσεις: αυτόματη", r.Evaluate(In(100, ex: "exhibit_guernica")), "policy_on_demand");
        Check("Ζ8. Χαλασμένες ρυθμίσεις: βοήθεια", r.RequestHelp(In(100)), "help_request", "HELP_GENERAL");
    }

    // Η. «Ναι, δείξε μου» (Βήμα 6): η παρέμβαση μένει ενεργή όσο φαίνεται το περιεχόμενο.
    private static void CheckAccept()
    {
        DecisionRules r = new DecisionRules(Base(), Catalog(false));
        Check("Η1. Παρατήρηση της Γκερνίκας", r.Evaluate(In(70, ex: "exhibit_guernica")), "rules_passed", "OBS_GUERNICA");
        Expect("Η2. «Ναι» στην πρόταση", "true", r.Accept(75).ToString().ToLower());
        Expect("Η3. Δεύτερο «Ναι» στην ίδια πρόταση", "false", r.Accept(76).ToString().ToLower());
        Check("Η4. Όσο φαίνεται το περιεχόμενο (και μετά το ελάχιστο διάστημα)", r.Evaluate(In(200, cat: "limited_activity")), "intervention_active");
        Check("Η5. Βοήθεια όσο φαίνεται το περιεχόμενο", r.RequestHelp(In(201)), "intervention_active");
        r.Close("content_closed");
        Check("Η6. Μετά το κλείσιμο του περιεχομένου", r.Evaluate(In(202, cat: "limited_activity")), "rules_passed", "HELP_GENERAL");
        Expect("Η7. Η νέα πρόταση περιμένει απάντηση", "false", r.Accepted.ToString().ToLower());
        r.Close("no_response");
        Check("Η8. Ξανά η Γκερνίκα (έγινε αποδεκτή, χωρίς επανάληψη)", r.Evaluate(In(300, ex: "exhibit_guernica")), "already_shown");
        Expect("Η9. «Ναι» χωρίς ενεργή παρέμβαση", "false", r.Accept(301).ToString().ToLower());
    }

    // Οι ρυθμίσεις των σεναρίων (ίδιες με το αρχικό timing_config.json).
    private static TimingConfig Base()
    {
        return new TimingConfig
        {
            policy = TimingConfig.Adaptive,
            minSecondsBetweenAuto = 60,
            maxAutoPerVisit = 5,
            noRepeat = true,
            suspendWhileInteracting = true,
            categoryMinSeconds = 5,
            fixedPointDwellSeconds = 3,
            contextMaxDistance = 4,
            promptTimeoutSeconds = 20,
            allowedAreas = new[] { "Lobby", "Room1", "Room2", "Room3", "Room4", "Room1Hall", "Room2Hall",
                                   "Room3Hall", "Room1Stairs", "Room2Stairs", "Center", "Curve" },
            categoryRules = new[]
            {
                new CategoryRule { category = "continuous_movement", types = new string[0] },
                new CategoryRule { category = "prolonged_observation", types = new[] { "observation", "comparison" } },
                new CategoryRule { category = "repeated_movement", types = new[] { "help_offer" } },
                new CategoryRule { category = "limited_activity", types = new[] { "help_offer" } }
            }
        };
    }

    // Ο κατάλογος των σεναρίων. withArea: και δύο παρεμβάσεις δεμένες με την περιοχή Room1.
    private static List<InterventionData> Catalog(bool withArea)
    {
        List<InterventionData> list = new List<InterventionData>
        {
            Item("OBS_STARRY_NIGHT", "observation", "exhibit_starry_night", ""),
            Item("OBS_GUERNICA", "observation", "exhibit_guernica", ""),
            Item("CMP_PERSISTENCE", "comparison", "exhibit_persistence_memory", ""),
            Item("CMP_OLD_GUITARIST", "comparison", "exhibit_old_guitarist", ""),
            Item("HELP_GENERAL", "help_offer", "", "")
        };
        if (withArea)
        {
            list.Add(Item("HELP_ROOM1", "help_offer", "", "Room1"));
            list.Add(Item("OBS_ROOM1", "observation", "", "Room1"));
        }
        return list;
    }

    private static InterventionData Item(string id, string type, string exhibitId, string areaId)
    {
        return new InterventionData { id = id, type = type, promptText = "", contentText = "",
                                      exhibitId = exhibitId, relatedExhibitId = "", areaId = areaId };
    }

    private static DecisionRules.Input In(float t, string cat = "prolonged_observation", float catAge = 10,
                                          string area = "Room2", string ex = "", float exAge = 10,
                                          bool valid = true, bool inter = false, float areaAge = 10)
    {
        return new DecisionRules.Input
        {
            t = t, valid = valid, category = cat, categoryAge = catAge, areaId = area, areaAge = areaAge,
            exhibitId = ex, exhibitAge = exAge, interacting = inter
        };
    }

    private static string LoadResult(TimingConfig c)
    {
        TimingConfig loaded = TimingConfig.Load(new TextAsset(JsonUtility.ToJson(c)), out string error);
        return loaded != null ? "φορτώθηκε" : "σφάλμα";
    }

    private static void Check(string name, DecisionRules.Decision d, string reason, string id = null)
    {
        string expected = id == null ? "καμία (" + reason + ")" : id + " (" + reason + ")";
        string actual = d.show ? d.intervention.id + " (" + d.reason + ")" : "καμία (" + d.reason + ")";
        Expect(name, expected, actual);
    }

    private static void Expect(string name, string expected, string actual)
    {
        total++;
        string line = name + ": αναμενόμενο «" + expected + "», πραγματικό «" + actual + "»";
        if (actual == expected)
        {
            passed++;
            Debug.Log("[ΟΚ] " + line);
        }
        else
        {
            Debug.LogError("[ΑΠΟΤΥΧΙΑ] " + line);
        }
    }
}
