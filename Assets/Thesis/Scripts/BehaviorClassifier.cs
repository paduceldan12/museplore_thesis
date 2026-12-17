using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using UnityEngine;

public class BehaviorClassifier : MonoBehaviour
{
    public const string Unknown = "unknown";

    private static readonly string[] KnownFeatures =
        { "avg_speed", "still_time", "dir_changes", "near_exhibit_time", "viewing_time", "interactions", "returns" };

    private static readonly string[] KnownLabels =
        { "continuous_movement", "prolonged_observation", "repeated_movement", "limited_activity" };

    [Header("Συνδέσεις")]
    public FeatureExtractor features;
    public TextAsset modelFile;

    public bool IsLoaded { get; private set; }
    public string CurrentCategory { get; private set; } = Unknown;

    private DecisionTreeModel model;
    private static readonly CultureInfo inv = CultureInfo.InvariantCulture;

    // Τα στοιχεία του φορτωμένου μοντέλου (Βήμα 8: αποθηκεύονται με τη συνεδρία). null χωρίς μοντέλο.
    public DecisionTreeModel Model { get { return IsLoaded ? model : null; } }

    // Βήμα 9: χρόνος των προβλέψεων στο Play (μήνυμα στο Stop).
    public int PredictionCount { get; private set; }
    public int ModelPredictionCount { get; private set; }
    private readonly List<long> ticksList = new List<long>();   // όλες εκτός από την πρώτη
    private long totalTicks, maxTicks;
    private long firstTicks;   // η πρώτη περιλαμβάνει τη μεταγλώττιση (JIT)

    private void Awake()
    {
        LoadModel(modelFile);
    }

    public bool LoadModel(TextAsset file)
    {
        modelFile = file;
        IsLoaded = Load();

        if (IsLoaded)
            UnityEngine.Debug.Log("BehaviorClassifier: Δέντρο με " + model.nodes.Length + " κόμβους, " +
                      model.features.Length + " χαρακτηριστικά (εκπαίδευση " + model.created + ").");
        else
            UnityEngine.Debug.LogWarning("BehaviorClassifier: Χωρίς μοντέλο. Η κατηγορία θα είναι πάντα «" + Unknown + "».");

        return IsLoaded;
    }
    private void Start()
    {
        if (features == null)
        {
            UnityEngine.Debug.LogError("BehaviorClassifier: Συμπλήρωσε το πεδίο Features.");
            enabled = false;
            return;
        }

        features.FeaturesComputed += OnFeatures;
    }

    private void OnDestroy()
    {
        if (features != null)
            features.FeaturesComputed -= OnFeatures;

        if (ticksList.Count > 0)
        {
            // Ο διάμεσος και το 99% δεν επηρεάζονται από μία-δύο παύσεις του Editor ή του garbage collector.
            ticksList.Sort();
            UnityEngine.Debug.Log("BehaviorClassifier: " + PredictionCount + " προβλέψεις (" + ModelPredictionCount +
                                  " με το δέντρο). Διάμεσος " + Micro(ticksList[ticksList.Count / 2]) +
                                  " μs, 99% ≤ " + Micro(ticksList[(int)((ticksList.Count - 1) * 0.99)]) +
                                  " μs, μέσος " + Micro(totalTicks / (double)ticksList.Count) +
                                  " μs, μέγιστος " + Micro(maxTicks) + " μs (η πρώτη " + Micro(firstTicks) +
                                  " μs, με τη μεταγλώττιση).");
        }
    }

    private void OnFeatures(FeatureVector f)
    {
        long start = Stopwatch.GetTimestamp();
        string category = Predict(f);
        long ticks = Stopwatch.GetTimestamp() - start;
        if (PredictionCount == 0)
        {
            firstTicks = ticks;
        }
        else
        {
            ticksList.Add(ticks);
            totalTicks += ticks;
            maxTicks = System.Math.Max(maxTicks, ticks);
        }
        PredictionCount++;
        if (IsLoaded && f.valid)
            ModelPredictionCount++;

        if (category != CurrentCategory)
            UnityEngine.Debug.Log("Κατηγορία: " + CurrentCategory + " → " + category + " (t=" + f.t.ToString("F1", inv) + ")");

        CurrentCategory = category;
    }

    public string Predict(FeatureVector f)
    {
        if (!IsLoaded || !f.valid)
            return Unknown;

        int i = 0;
        while (model.nodes[i].feature >= 0)
        {
            DecisionTreeNode node = model.nodes[i];
            double value = GetFeature(f, model.features[node.feature]);
            i = value <= node.threshold ? node.left : node.right;
        }

        return model.nodes[i].label;
    }

    private bool Load()
    {
        if (modelFile == null)
        {
            UnityEngine.Debug.LogWarning("BehaviorClassifier: Δεν έχει οριστεί αρχείο μοντέλου (Model File).");
            return false;
        }

        try
        {
            model = JsonUtility.FromJson<DecisionTreeModel>(modelFile.text);
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogWarning("BehaviorClassifier: Το JSON δεν διαβάστηκε: " + e.Message);
            return false;
        }

        if (model == null || model.features == null || model.nodes == null || model.nodes.Length == 0)
        {
            UnityEngine.Debug.LogWarning("BehaviorClassifier: Λείπουν τα features ή τα nodes.");
            return false;
        }

        foreach (string name in model.features)
        {
            if (System.Array.IndexOf(KnownFeatures, name) < 0)
            {
                UnityEngine.Debug.LogWarning("BehaviorClassifier: Άγνωστο χαρακτηριστικό: " + name);
                return false;
            }
        }

        for (int i = 0; i < model.nodes.Length; i++)
        {
            DecisionTreeNode node = model.nodes[i];

            if (node.feature < 0)
            {
                if (System.Array.IndexOf(KnownLabels, node.label) < 0)
                {
                    UnityEngine.Debug.LogWarning("BehaviorClassifier: Άγνωστη κατηγορία στον κόμβο " + i + ": " + node.label);
                    return false;
                }
            }
            else if (node.feature >= model.features.Length ||
                     node.left <= i || node.left >= model.nodes.Length ||
                     node.right <= i || node.right >= model.nodes.Length)
            {
                UnityEngine.Debug.LogWarning("BehaviorClassifier: Λάθος κόμβος " + i + ".");
                return false;
            }
        }

        return true;
    }

    private static double GetFeature(FeatureVector f, string name)
    {
        switch (name)
        {
            case "avg_speed":         return AsInCsv(f.avgSpeed, "F3");
            case "still_time":        return AsInCsv(f.stillTime, "F2");
            case "dir_changes":       return f.directionChanges;
            case "near_exhibit_time": return AsInCsv(f.nearExhibitTime, "F2");
            case "viewing_time":      return AsInCsv(f.viewingTime, "F2");
            case "interactions":      return f.interactions;
            case "returns":           return f.returns;
            default:                  return double.NaN;
        }
    }

    private static string Micro(double ticks)
    {
        return (ticks * 1000000.0 / Stopwatch.Frequency).ToString("F2", inv);
    }

    private static float AsInCsv(float value, string format)
    {
        return (float)double.Parse(value.ToString(format, inv), inv);
    }
}

[System.Serializable]
public class DecisionTreeModel
{
    public string created;
    public string sklearn_version;
    public int max_depth;
    public int train_sessions;
    public float test_accuracy;
    public string[] features;
    public DecisionTreeNode[] nodes;
}

[System.Serializable]
public class DecisionTreeNode
{
    public int feature;
    public double threshold;
    public int left;
    public int right;
    public string label;
}