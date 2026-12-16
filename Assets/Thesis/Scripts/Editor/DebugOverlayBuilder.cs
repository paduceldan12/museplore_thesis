using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Στήνει στη σκηνή την οθόνη debug (Βήμα 8) με ένα κλικ:
// ThesisDebug (DebugOverlay)
//   └ Panel (world-space canvas 600 x 340 mm, ακολουθεί το κεφάλι, δεξιά στο ύψος των ματιών): φόντο και κείμενο.
// Χωρίς collider: δεν κόβει το βλέμμα προς τους πίνακες ούτε την ακτίνα των χειριστηρίων.
// Ξεχωριστό από το ThesisUI, ώστε το ξαναστήσιμο του ενός να μην αγγίζει το άλλο.
public static class DebugOverlayBuilder
{
    private const string RootName = "ThesisDebug";
    private const int UILayer = 5;
    private static readonly Color PanelColor = new Color(0.02f, 0.03f, 0.05f, 0.92f);

    [MenuItem("Thesis/Δημιουργία οθόνης debug")]
    public static void Build()
    {
        DecisionEngine engine = Object.FindAnyObjectByType<DecisionEngine>();
        if (engine == null)
        {
            Debug.LogError("DebugOverlayBuilder: Δεν βρέθηκε DecisionEngine στη σκηνή.");
            return;
        }

        Camera cam = Camera.main;
        if (cam == null)
        {
            Debug.LogError("DebugOverlayBuilder: Δεν βρέθηκε κάμερα με tag MainCamera.");
            return;
        }
        Transform head = cam.transform;

        GameObject old = GameObject.Find("/" + RootName);
        if (old != null)
        {
            if (!EditorUtility.DisplayDialog("Οθόνη debug",
                    "Υπάρχει ήδη " + RootName + ". Να αντικατασταθεί;", "Ναι", "Άκυρο"))
                return;
            Undo.DestroyObjectImmediate(old);
        }

        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Δημιουργία οθόνης debug");
        DebugOverlay overlay = root.AddComponent<DebugOverlay>();

        // 600 x 340 mm, 1 m μπροστά, 0,55 m δεξιά, στο ύψος των ματιών (πάνω από το δεξί χειριστήριο)
        // (το πάνελ παρεμβάσεων είναι στη μέση, το «?» αριστερά).
        GameObject panelGo = InterventionUIBuilder.WorldCanvas("Panel", root.transform, new Vector2(600, 340),
                                                               head, 1.0f, 0.0f, 0.55f);
        HeadFollow follow = panelGo.GetComponent<HeadFollow>();
        follow.maxAngle = 45f; // λίγο πιο «χαλαρό» από το πάνελ παρεμβάσεων, για να μην κουνιέται συνέχεια

        Image background = panelGo.AddComponent<Image>();
        background.color = PanelColor;
        background.raycastTarget = false;

        TMP_Text text = InterventionUIBuilder.Text("Text", panelGo.transform, Vector2.zero, new Vector2(575, 320), 20,
                                                   FontStyles.Normal, Color.white, TextAlignmentOptions.TopLeft,
                                                   "<b>DEBUG</b>\nΑναμονή για την πρώτη αξιολόγηση…");
        text.richText = true;
        text.enableAutoSizing = true;
        text.fontSizeMin = 16;
        text.fontSizeMax = 20;

        overlay.engine = engine;
        overlay.panelRoot = panelGo;
        overlay.text = text;

        InterventionUIBuilder.SetLayer(root.transform, UILayer);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;

        Debug.Log("DebugOverlayBuilder: Δημιουργήθηκε το " + RootName + ". Συνδέθηκε με το " + engine.name +
                  " και την κάμερα " + head.name + ". Ανοίγει με F9 (Fn+F9) ή με \"debugMode\": true. Πάτα Ctrl+S.");
    }
}
