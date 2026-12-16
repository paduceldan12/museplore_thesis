using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Στήνει στη σκηνή τη διεπαφή παρεμβάσεων (Βήμα 6) με ένα κλικ, όπως το εργαλείο των ζωνών:
// ThesisUI
//   ├ Panel      (world-space canvas, ακολουθεί το κεφάλι): τίτλος, κείμενο, × (κλείσιμο),
//   │             PromptButtons («Ναι, δείξε μου» / «Όχι, ευχαριστώ»), ContentButtons («Κλείσιμο»)
//   └ HelpButton (world-space canvas, ακολουθεί το κεφάλι): «?»
// Μονάδες του canvas: 1 = 1 mm (κλίμακα 0,001). Τα κουμπιά έχουν BoxCollider και XRSimpleInteractable,
// όπως οι ταμπέλες του μουσείου, και layer UI, που το «βλέπει» η ακτίνα των χειριστηρίων (Near-Far Interactor).
// Τα colliders υπάρχουν μόνο στα κουμπιά, χαμηλά στο οπτικό πεδίο, ώστε να μην κόβουν το βλέμμα προς τους πίνακες.
public static class InterventionUIBuilder
{
    private const string RootName = "ThesisUI";
    private const int UILayer = 5;

    private static readonly Color PanelColor = new Color(0.08f, 0.10f, 0.13f, 0.92f);
    private static readonly Color TitleColor = new Color(0.55f, 0.75f, 1f, 1f);

    [MenuItem("Thesis/Δημιουργία πάνελ παρεμβάσεων")]
    public static void Build()
    {
        DecisionEngine engine = Object.FindAnyObjectByType<DecisionEngine>();
        if (engine == null)
        {
            Debug.LogError("InterventionUIBuilder: Δεν βρέθηκε DecisionEngine στη σκηνή.");
            return;
        }

        Camera cam = Camera.main;
        if (cam == null)
        {
            Debug.LogError("InterventionUIBuilder: Δεν βρέθηκε κάμερα με tag MainCamera.");
            return;
        }
        Transform head = cam.transform;

        GameObject old = GameObject.Find("/" + RootName);
        if (old != null)
        {
            if (!EditorUtility.DisplayDialog("Πάνελ παρεμβάσεων",
                    "Υπάρχει ήδη " + RootName + ". Να αντικατασταθεί;", "Ναι", "Άκυρο"))
                return;
            Undo.DestroyObjectImmediate(old);
        }

        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Δημιουργία πάνελ παρεμβάσεων");
        InterventionPanel panel = root.AddComponent<InterventionPanel>();

        // Το πάνελ: 640 x 360 mm, 1 m μπροστά, κέντρο 0,30 m κάτω από τα μάτια.
        GameObject panelGo = WorldCanvas("Panel", root.transform, new Vector2(640, 360), head, 1.0f, -0.30f, 0f);
        Image background = panelGo.AddComponent<Image>();
        background.color = PanelColor;

        TMP_Text title = Text("Title", panelGo.transform, new Vector2(0, 140), new Vector2(560, 50), 30,
                              FontStyles.Bold, TitleColor, TextAlignmentOptions.Left, "Παρατήρηση");
        TMP_Text body = Text("Body", panelGo.transform, new Vector2(0, 25), new Vector2(600, 180), 26,
                             FontStyles.Normal, Color.white, TextAlignmentOptions.TopLeft,
                             "Θα ήθελες να παρατηρήσεις ένα ενδιαφέρον χαρακτηριστικό αυτού του έργου;");
        body.enableAutoSizing = true;
        body.fontSizeMin = 18;
        body.fontSizeMax = 26;

        Button("Close", panelGo.transform, new Vector2(285, 145), new Vector2(50, 50), "×", 34,
               panel, InterventionPanel.ButtonAction.Close);

        GameObject prompt = Group("PromptButtons", panelGo.transform, new Vector2(0, -130));
        Button("Yes", prompt.transform, new Vector2(-145, 0), new Vector2(270, 70), "Ναι, δείξε μου", 26,
               panel, InterventionPanel.ButtonAction.Yes);
        Button("No", prompt.transform, new Vector2(145, 0), new Vector2(270, 70), "Όχι, ευχαριστώ", 26,
               panel, InterventionPanel.ButtonAction.No);

        GameObject content = Group("ContentButtons", panelGo.transform, new Vector2(0, -130));
        Button("CloseContent", content.transform, Vector2.zero, new Vector2(270, 70), "Κλείσιμο", 26,
               panel, InterventionPanel.ButtonAction.Close);

        // Το κουμπί βοήθειας: 90 x 90 mm, κάτω αριστερά, πάντα ορατό.
        GameObject helpGo = WorldCanvas("HelpButton", root.transform, new Vector2(90, 90), head, 1.0f, -0.40f, -0.40f);
        Button("Help", helpGo.transform, Vector2.zero, new Vector2(90, 90), "?", 56,
               panel, InterventionPanel.ButtonAction.Help);

        panel.engine = engine;
        panel.panelRoot = panelGo;
        panel.titleText = title;
        panel.bodyText = body;
        panel.promptButtons = prompt;
        panel.contentButtons = content;

        SetLayer(root.transform, UILayer);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;

        Debug.Log("InterventionUIBuilder: Δημιουργήθηκε το " + RootName + " (πάνελ, 4 κουμπιά, κουμπί βοήθειας). " +
                  "Συνδέθηκε με το " + engine.name + " και την κάμερα " + head.name + ". Πάτα Ctrl+S.");
    }

    // World-space canvas με HeadFollow, τοποθετημένο ήδη μπροστά από την κάμερα για να φαίνεται στο Scene.
    internal static GameObject WorldCanvas(string name, Transform parent, Vector2 sizeMm, Transform head,
                                          float distance, float height, float side)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;

        RectTransform rt = (RectTransform)go.transform;
        rt.sizeDelta = sizeMm;
        rt.localScale = Vector3.one * 0.001f;

        HeadFollow follow = go.AddComponent<HeadFollow>();
        follow.head = head;
        follow.distance = distance;
        follow.height = height;
        follow.side = side;

        Quaternion yaw = Quaternion.Euler(0f, head.eulerAngles.y, 0f);
        go.transform.position = head.position + yaw * new Vector3(side, height, distance);
        go.transform.rotation = yaw;
        return go;
    }

    private static GameObject Group(string name, Transform parent, Vector2 position)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchoredPosition = position;
        rt.sizeDelta = Vector2.zero;
        return go;
    }

    internal static TMP_Text Text(string name, Transform parent, Vector2 position, Vector2 size, float fontSize,
                                 FontStyles style, Color color, TextAlignmentOptions align, string text)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;

        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (TMP_Settings.defaultFontAsset != null)
            t.font = TMP_Settings.defaultFontAsset;
        t.text = text;
        t.fontSize = fontSize;
        t.fontStyle = style;
        t.color = color;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.raycastTarget = false;
        return t;
    }

    // Κουμπί: φόντο (Image), collider λίγο πιο χοντρό από το φόντο, XRSimpleInteractable, PanelButton, ετικέτα.
    private static void Button(string name, Transform parent, Vector2 position, Vector2 size, string label,
                               float fontSize, InterventionPanel panel, InterventionPanel.ButtonAction action)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;

        Image image = go.AddComponent<Image>();

        BoxCollider box = go.AddComponent<BoxCollider>();
        box.size = new Vector3(size.x, size.y, 10f); // 10 mm πάχος

        go.AddComponent<XRSimpleInteractable>();

        PanelButton button = go.AddComponent<PanelButton>();
        button.panel = panel;
        button.action = action;
        button.background = image;
        image.color = button.normalColor;

        TMP_Text text = Text("Label", go.transform, Vector2.zero, size, fontSize, FontStyles.Normal, Color.white,
                             TextAlignmentOptions.Center, label);
        text.textWrappingMode = TextWrappingModes.NoWrap;
    }

    internal static void SetLayer(Transform t, int layer)
    {
        t.gameObject.layer = layer;
        foreach (Transform child in t)
            SetLayer(child, layer);
    }
}
