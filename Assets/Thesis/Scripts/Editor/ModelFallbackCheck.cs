using UnityEditor;
using UnityEngine;

public static class ModelFallbackCheck
{
    private const string ModelAsset = "Assets/Thesis/Data/behavior_tree.json";

    private static int passed;
    private static int total;

    [MenuItem("Thesis/Έλεγχος fallback μοντέλου")]
    public static void Run()
    {
        TextAsset real = AssetDatabase.LoadAssetAtPath<TextAsset>(ModelAsset);
        if (real == null)
        {
            Debug.LogError("Έλεγχος fallback: Δεν βρέθηκε το " + ModelAsset);
            return;
        }

        passed = 0;
        total = 0;

        FeatureVector walking = new FeatureVector { valid = true, avgSpeed = 1.05f, stillTime = 0f, directionChanges = 0, viewingTime = 2f };
        FeatureVector notReady = walking;
        notReady.valid = false;

        GameObject temp = new GameObject("FallbackCheck");
        temp.hideFlags = HideFlags.HideAndDontSave;

        try
        {
            BehaviorClassifier classifier = temp.AddComponent<BehaviorClassifier>();
            DecisionTreeModel broken;

            classifier.LoadModel(real);
            Check("1. Κανονικό μοντέλο", classifier, walking, "continuous_movement");
            Check("2. Παράθυρο χωρίς αρκετά δεδομένα (valid = false)", classifier, notReady, BehaviorClassifier.Unknown);

            classifier.LoadModel(null);
            Check("3. Χωρίς αρχείο μοντέλου", classifier, walking, BehaviorClassifier.Unknown);

            classifier.LoadModel(new TextAsset("{ \"nodes\": [ { \"feature\": "));
            Check("4. Σπασμένο JSON", classifier, walking, BehaviorClassifier.Unknown);

            broken = Copy(real);
            broken.nodes = new DecisionTreeNode[0];
            classifier.LoadModel(ToAsset(broken));
            Check("5. Δέντρο χωρίς κόμβους", classifier, walking, BehaviorClassifier.Unknown);

            broken = Copy(real);
            broken.features[0] = "walking_speed";
            classifier.LoadModel(ToAsset(broken));
            Check("6. Άγνωστο χαρακτηριστικό", classifier, walking, BehaviorClassifier.Unknown);

            broken = Copy(real);
            broken.nodes[0].left = 0;
            classifier.LoadModel(ToAsset(broken));
            Check("7. Κύκλος στο δέντρο", classifier, walking, BehaviorClassifier.Unknown);

            broken = Copy(real);
            broken.nodes[0].right = 99;
            classifier.LoadModel(ToAsset(broken));
            Check("8. Κόμβος έξω από το δέντρο", classifier, walking, BehaviorClassifier.Unknown);

            broken = Copy(real);
            broken.nodes[FirstLeaf(broken)].label = "bored";
            classifier.LoadModel(ToAsset(broken));
            Check("9. Άγνωστη κατηγορία σε φύλλο", classifier, walking, BehaviorClassifier.Unknown);

            classifier.LoadModel(real);
            Check("10. Ξαναφόρτωση του κανονικού μοντέλου", classifier, walking, "continuous_movement");
        }
        finally
        {
            Object.DestroyImmediate(temp);
        }

        string message = "Έλεγχος fallback: " + passed + " / " + total + " έλεγχοι πέτυχαν.";
        if (passed == total)
            Debug.Log(message);
        else
            Debug.LogError(message);
    }

    private static void Check(string name, BehaviorClassifier classifier, FeatureVector f, string expected)
    {
        string actual = classifier.Predict(f);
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

    private static DecisionTreeModel Copy(TextAsset file)
    {
        return JsonUtility.FromJson<DecisionTreeModel>(file.text);
    }

    private static TextAsset ToAsset(DecisionTreeModel model)
    {
        return new TextAsset(JsonUtility.ToJson(model));
    }

    private static int FirstLeaf(DecisionTreeModel model)
    {
        for (int i = 0; i < model.nodes.Length; i++)
        {
            if (model.nodes[i].feature < 0)
                return i;
        }
        return 0;
    }
}