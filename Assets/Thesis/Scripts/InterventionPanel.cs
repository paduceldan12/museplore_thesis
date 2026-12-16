using TMPro;
using UnityEngine;

// Διεπαφή παρεμβάσεων (Βήμα 6). Δείχνει την πρόταση του DecisionEngine με «Ναι, δείξε μου» / «Όχι, ευχαριστώ»
// και ✕, μετά το «Ναι» το περιεχόμενο με «Κλείσιμο». Το κουμπί βοήθειας είναι ξεχωριστό και πάντα διαθέσιμο.
// Δεν αποφασίζει τίποτα: δείχνει ό,τι λέει ο μηχανισμός και του στέλνει τις απαντήσεις.
// Ποτέ δύο παρεμβάσεις μαζί: ο μηχανισμός έχει μία ενεργή, και το πάνελ μία θέση.
public class InterventionPanel : MonoBehaviour
{
    // Τι κάνει κάθε κουμπί (PanelButton).
    public enum ButtonAction { Yes, No, Close, Help }

    [Header("Συνδέσεις")]
    public DecisionEngine engine;

    [Header("Πάνελ")]
    public GameObject panelRoot;      // ολόκληρο το πάνελ (κρύβεται όταν δεν υπάρχει παρέμβαση)
    public TMP_Text titleText;        // τύπος παρέμβασης
    public TMP_Text bodyText;         // ερώτηση ή περιεχόμενο
    public GameObject promptButtons;  // «Ναι, δείξε μου» / «Όχι, ευχαριστώ»
    public GameObject contentButtons; // «Κλείσιμο» (μετά το «Ναι»)

    [Header("Τίτλοι ανά τύπο")]
    public string observationTitle = "Παρατήρηση";
    public string comparisonTitle = "Σύγκριση";
    public string helpTitle = "Βοήθεια";

    private void Start()
    {
        if (engine == null || panelRoot == null || titleText == null || bodyText == null ||
            promptButtons == null || contentButtons == null)
        {
            Debug.LogError("InterventionPanel: Συμπλήρωσε όλα τα πεδία στον Inspector.");
            enabled = false;
            return;
        }

        engine.InterventionShown += OnShown;
        engine.InterventionAccepted += OnAccepted;
        engine.InterventionClosed += OnClosed;
        panelRoot.SetActive(false);
    }

    private void OnDestroy()
    {
        if (engine == null) return;

        engine.InterventionShown -= OnShown;
        engine.InterventionAccepted -= OnAccepted;
        engine.InterventionClosed -= OnClosed;
    }

    // Νέα πρόταση: τίτλος, ερώτηση, «Ναι» / «Όχι».
    private void OnShown(InterventionData x, bool onDemand)
    {
        titleText.text = Title(x.type);
        bodyText.text = x.promptText;
        promptButtons.SetActive(true);
        contentButtons.SetActive(false);
        panelRoot.SetActive(true);
    }

    // «Ναι»: το ίδιο πάνελ δείχνει το περιεχόμενο.
    private void OnAccepted(InterventionData x)
    {
        bodyText.text = x.contentText;
        promptButtons.SetActive(false);
        contentButtons.SetActive(true);
    }

    // Η παρέμβαση έκλεισε (απάντηση, λήξη χρόνου, βοήθεια, κλείσιμο περιεχομένου).
    private void OnClosed(InterventionData x, string response)
    {
        panelRoot.SetActive(false);
    }

    // Καλείται από τα κουμπιά (PanelButton). Ο μηχανισμός αποφασίζει τι θα γίνει.
    public void Press(ButtonAction action)
    {
        if (!enabled || engine == null) return;

        switch (action)
        {
            case ButtonAction.Yes:
                engine.Respond("accepted");
                break;
            case ButtonAction.No:
                engine.Respond("dismissed");
                break;
            case ButtonAction.Close:
                if (engine.Rules != null && engine.Rules.Accepted)
                    engine.CloseContent();
                else
                    engine.Respond("closed");
                break;
            case ButtonAction.Help:
                engine.RequestHelp();
                break;
        }
    }

    private string Title(string type)
    {
        if (type == "observation") return observationTitle;
        if (type == "comparison") return comparisonTitle;
        if (type == "help_offer") return helpTitle;
        return "";
    }
}
