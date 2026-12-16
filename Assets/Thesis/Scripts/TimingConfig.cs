using System;
using System.Globalization;
using UnityEngine;

// Ρυθμίσεις του μηχανισμού αποφάσεων (Βήμα 5). Διαβάζονται από το timing_config.json.
[Serializable]
public class TimingConfig
{
    public const string Adaptive = "adaptive";
    public const string FixedPoints = "fixed_points";
    public const string OnDemand = "on_demand";

    public string policy;
    public float minSecondsBetweenAuto;
    public int maxAutoPerVisit;
    public bool noRepeat;
    public bool suspendWhileInteracting;
    public float categoryMinSeconds;
    public float fixedPointDwellSeconds;
    public float contextMaxDistance;
    public float promptTimeoutSeconds;
    public bool debugMode;              // Βήμα 8: οθόνη debug από την αρχή (και με F9 στο PC)
    public string[] allowedAreas;
    public CategoryRule[] categoryRules;

    private static readonly string[] Policies = { Adaptive, FixedPoints, OnDemand };
    private static readonly string[] Categories =
        { "continuous_movement", "prolonged_observation", "repeated_movement", "limited_activity" };
    private static readonly string[] Types = { "observation", "comparison", "help_offer" };

    // Διαβάζει και ελέγχει το αρχείο. Αν κάτι δεν πάει καλά, επιστρέφει null και την αιτία στο error.
    public static TimingConfig Load(TextAsset file, out string error)
    {
        if (file == null) { error = "δεν ορίστηκε αρχείο"; return null; }
        return LoadText(file.text, out error);
    }

    // Το ίδιο, από κείμενο (Βήμα 8: εξωτερικό αρχείο, π.χ. στο Quest χωρίς νέο build).
    public static TimingConfig LoadText(string text, out string error)
    {
        if (string.IsNullOrWhiteSpace(text)) { error = "άδειο αρχείο"; return null; }

        TimingConfig config;
        try { config = JsonUtility.FromJson<TimingConfig>(text); }
        catch (Exception e) { error = "λάθος JSON: " + e.Message; return null; }

        if (config == null) { error = "άδειο αρχείο"; return null; }

        error = config.Validate();
        return error == null ? config : null;
    }

    private string Validate()
    {
        if (Array.IndexOf(Policies, policy) < 0)
            return "άγνωστη πολιτική «" + policy + "»";

        if (minSecondsBetweenAuto < 0 || maxAutoPerVisit < 0 || categoryMinSeconds < 0 ||
            fixedPointDwellSeconds < 0 || contextMaxDistance <= 0 || promptTimeoutSeconds < 0)
            return "αρνητική τιμή ή μηδενικό contextMaxDistance";

        if (allowedAreas == null || allowedAreas.Length == 0)
            return "κενό allowedAreas";

        if (categoryRules == null)
            return "λείπει το categoryRules";

        foreach (CategoryRule rule in categoryRules)
        {
            if (Array.IndexOf(Categories, rule.category) < 0)
                return "άγνωστη κατηγορία «" + rule.category + "»";
            if (rule.types == null)
                return "λείπει το types στην κατηγορία «" + rule.category + "»";
            foreach (string type in rule.types)
                if (Array.IndexOf(Types, type) < 0)
                    return "άγνωστος τύπος «" + type + "»";
        }
        return null;
    }

    // Όταν το αρχείο δεν φορτώνεται: μόνο βοήθεια κατ' απαίτηση, χωρίς αυτόματο κλείσιμο.
    public static TimingConfig OnDemandOnly()
    {
        return new TimingConfig
        {
            policy = OnDemand,
            allowedAreas = new string[0],
            categoryRules = new CategoryRule[0]
        };
    }

    public bool AreaAllowed(string areaId)
    {
        return Array.IndexOf(allowedAreas, areaId) >= 0;
    }

    // Οι τύποι παρέμβασης που επιτρέπει μια κατηγορία (άδειο αν δεν υπάρχει κανόνας).
    public string[] TypesFor(string category)
    {
        foreach (CategoryRule rule in categoryRules)
            if (rule.category == category) return rule.types;
        return new string[0];
    }

    public string Summary()
    {
        CultureInfo inv = CultureInfo.InvariantCulture;
        return "Πολιτική " + policy +
               " | ελάχιστο διάστημα " + minSecondsBetweenAuto.ToString(inv) + " s" +
               " | έως " + maxAutoPerVisit + " αυτόματες" +
               " | χωρίς επανάληψη: " + (noRepeat ? "ναι" : "όχι") +
               " | αναστολή σε αλληλεπίδραση: " + (suspendWhileInteracting ? "ναι" : "όχι") +
               " | " + allowedAreas.Length + " περιοχές, " + categoryRules.Length + " κανόνες κατηγοριών" +
               (debugMode ? " | debug: ναι" : "");
    }
}

[Serializable]
public class CategoryRule
{
    public string category;
    public string[] types;
}