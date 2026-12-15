using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class ModelParityCheck
{
    private const string ModelAsset = "Assets/Thesis/Data/behavior_tree.json";
    private const int TimingRepeats = 100;
    private static readonly CultureInfo inv = CultureInfo.InvariantCulture;

    [MenuItem("Thesis/Έλεγχος συμφωνίας μοντέλου (C# - Python)")]
    public static void Run()
    {
        string csvPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ML", "results", "parity_python.csv"));
        if (!File.Exists(csvPath))
        {
            Debug.LogError("Έλεγχος συμφωνίας: Δεν βρέθηκε το " + csvPath + ". Τρέξε πρώτα το train.py.");
            return;
        }

        GameObject temp = new GameObject("ParityCheck");
        temp.hideFlags = HideFlags.HideAndDontSave;

        try
        {
            BehaviorClassifier classifier = temp.AddComponent<BehaviorClassifier>();
            if (!classifier.LoadModel(AssetDatabase.LoadAssetAtPath<TextAsset>(ModelAsset)))
            {
                Debug.LogError("Έλεγχος συμφωνίας: Το μοντέλο δεν φορτώθηκε.");
                return;
            }

            string[] lines = File.ReadAllLines(csvPath);
            string[] header = lines[0].Split(',');
            int sessionCol = System.Array.IndexOf(header, "session_id");
            int timeCol = System.Array.IndexOf(header, "t");
            int pythonCol = System.Array.IndexOf(header, "python_pred");

            int total = lines.Length - 1;
            FeatureVector[] rows = new FeatureVector[total];
            int same = 0;
            int different = 0;

            for (int r = 0; r < total; r++)
            {
                string[] cells = lines[r + 1].Split(',');

                FeatureVector f = new FeatureVector { valid = true };
                for (int c = 0; c < header.Length; c++)
                    Fill(ref f, header[c], cells[c]);
                rows[r] = f;

                string csharp = classifier.Predict(f);
                string python = cells[pythonCol];

                if (csharp == python)
                {
                    same++;
                }
                else
                {
                    different++;
                    if (different <= 10)
                        Debug.LogWarning("Διαφορά: " + cells[sessionCol] + " t=" + cells[timeCol] +
                                         " Python=" + python + " C#=" + csharp);
                }
            }

            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            for (int k = 0; k < TimingRepeats; k++)
                for (int r = 0; r < total; r++)
                    classifier.Predict(rows[r]);
            watch.Stop();

            double microseconds = watch.Elapsed.TotalMilliseconds * 1000.0 / (TimingRepeats * total);

            string message = "Έλεγχος συμφωνίας: " + same + " / " + total + " ίδιες προβλέψεις (" +
                             (100.0 * same / total).ToString("F2", inv) + "%). Χρόνος πρόβλεψης: " +
                             microseconds.ToString("F2", inv) + " μs (μέσος όρος σε " + (TimingRepeats * total) + " προβλέψεις).";

            if (different == 0)
                Debug.Log(message);
            else
                Debug.LogError(message);
        }
        finally
        {
            Object.DestroyImmediate(temp);
        }
    }

    private static void Fill(ref FeatureVector f, string column, string text)
    {
        switch (column)
        {
            case "t":                 f.t = float.Parse(text, inv); break;
            case "avg_speed":         f.avgSpeed = float.Parse(text, inv); break;
            case "still_time":        f.stillTime = float.Parse(text, inv); break;
            case "dir_changes":       f.directionChanges = int.Parse(text, inv); break;
            case "near_exhibit_time": f.nearExhibitTime = float.Parse(text, inv); break;
            case "viewing_time":      f.viewingTime = float.Parse(text, inv); break;
            case "interactions":      f.interactions = int.Parse(text, inv); break;
            case "returns":           f.returns = int.Parse(text, inv); break;
        }
    }
}