using System;
using System.IO;
using UnityEngine;

// Βήμα 8: η λειτουργία και οι ρυθμίσεις αποθηκεύονται μαζί με τα δεδομένα κάθε συνεδρίας.
// Γράφει ένα session_config.json στον φάκελο της συνεδρίας, στην αρχή της:
//  - από πού ήρθαν οι ρυθμίσεις του μηχανισμού (εξωτερικό αρχείο, build ή ασφαλής λειτουργία, και γιατί),
//  - τις ρυθμίσεις που ίσχυσαν (πολιτική, όρια, κανόνες),
//  - τις ρυθμίσεις του Inspector που επηρεάζουν τα δεδομένα (χαρακτηριστικά, δείγματα, βλέμμα, καταγραφή),
//  - τα στοιχεία του μοντέλου.
// Έτσι τα αρχεία της συνεδρίας ερμηνεύονται και ελέγχονται χωρίς το project.
// Τα πεδία που μένουν κενά συμπληρώνονται από το ίδιο GameObject (ThesisSystems).
public class SessionConfigWriter : MonoBehaviour
{
    public const string FileName = "session_config.json";

    [Header("Συνδέσεις (κενά = από το ίδιο GameObject)")]
    public SessionManager session;
    public DecisionEngine engine;
    public FeatureExtractor features;
    public BehaviorLogger behavior;
    public ExhibitProximity proximity;
    public AreaTracker areas;
    public BehaviorClassifier classifier;
    public DecisionLogger decisions;
    public InterventionDatabase interventions;

    public string WrittenPath { get; private set; }

    private void Start()
    {
        if (session == null) session = GetComponent<SessionManager>();
        if (engine == null) engine = GetComponent<DecisionEngine>();
        if (features == null) features = GetComponent<FeatureExtractor>();
        if (behavior == null) behavior = GetComponent<BehaviorLogger>();
        if (proximity == null) proximity = GetComponent<ExhibitProximity>();
        if (areas == null) areas = GetComponent<AreaTracker>();
        if (classifier == null) classifier = GetComponent<BehaviorClassifier>();
        if (decisions == null) decisions = GetComponent<DecisionLogger>();
        if (interventions == null) interventions = GetComponent<InterventionDatabase>();

        if (session == null || engine == null)
        {
            Debug.LogError("SessionConfigWriter: Δεν βρέθηκαν SessionManager και DecisionEngine.");
            enabled = false;
            return;
        }

        Write();
    }

    public void Write()
    {
        SessionConfig c = Build();
        WrittenPath = Path.Combine(session.SessionFolder, FileName);

        try
        {
            File.WriteAllText(WrittenPath, JsonUtility.ToJson(c, true));
            Debug.Log("SessionConfigWriter: Ρυθμίσεις συνεδρίας στο " + WrittenPath +
                      " (πολιτική " + c.timing.policy + ", από " + c.timingSource + ")");
        }
        catch (Exception e)
        {
            Debug.LogWarning("SessionConfigWriter: Δεν γράφτηκε το " + WrittenPath + ": " + e.Message);
        }
    }

    public SessionConfig Build()
    {
        SessionConfig c = new SessionConfig
        {
            sessionId = session.SessionId,
            startedLocal = DateTime.Now.AddSeconds(-session.Elapsed).ToString("yyyy-MM-ddTHH:mm:ss"),
            platform = Application.platform.ToString(),
            device = SystemInfo.deviceModel,
            unityVersion = Application.unityVersion,
            appVersion = Application.version,

            timingSource = engine.ConfigSource,
            timingPath = engine.ConfigPath,
            timingError = engine.ConfigError ?? "",
            timing = engine.Config,
        };

        if (features != null)
            c.features = new FeatureSettings
            {
                windowSeconds = features.windowSeconds,
                computeInterval = features.computeInterval,
                minCoverage = features.minCoverage,
                stillSpeed = features.stillSpeed,
                segmentLength = features.segmentLength,
                directionChangeAngle = features.directionChangeAngle,
                nearDistance = features.nearDistance,
                maxGap = features.maxGap,
            };

        c.sampling = new SamplingSettings
        {
            sampleInterval = behavior != null ? behavior.sampleInterval : -1f,
            areaCheckInterval = areas != null ? areas.checkInterval : -1f,
            gazeMarginAngle = proximity != null ? proximity.gazeMarginAngle : -1f,
            gazeMaxDistance = proximity != null ? proximity.gazeMaxDistance : -1f,
            checkLineOfSight = proximity != null && proximity.checkLineOfSight,
            sightMargin = proximity != null ? proximity.sightMargin : -1f,
            followupWindow = decisions != null ? decisions.followupWindow : -1f,
        };

        DecisionTreeModel m = classifier != null ? classifier.Model : null;
        c.model = new ModelInfo { loaded = m != null };
        if (m != null)
        {
            c.model.file = classifier.modelFile != null ? classifier.modelFile.name : "";
            c.model.created = m.created;
            c.model.sklearnVersion = m.sklearn_version;
            c.model.maxDepth = m.max_depth;
            c.model.trainSessions = m.train_sessions;
            c.model.testAccuracy = m.test_accuracy;
            c.model.features = m.features;
        }

        c.interventionCount = interventions != null && interventions.IsLoaded ? interventions.GetAll().Count : 0;
        return c;
    }
}

[Serializable]
public class SessionConfig
{
    public string sessionId;
    public string startedLocal;
    public string platform;
    public string device;
    public string unityVersion;
    public string appVersion;

    public string timingSource;   // external | built_in | fallback
    public string timingPath;
    public string timingError;
    public TimingConfig timing;   // οι ρυθμίσεις που ίσχυσαν (στο fallback: οι ασφαλείς)

    public FeatureSettings features;
    public SamplingSettings sampling;
    public ModelInfo model;
    public int interventionCount;
}

[Serializable]
public class FeatureSettings
{
    public float windowSeconds, computeInterval, minCoverage, stillSpeed, segmentLength,
                 directionChangeAngle, nearDistance, maxGap;
}

[Serializable]
public class SamplingSettings
{
    public float sampleInterval, areaCheckInterval, gazeMarginAngle, gazeMaxDistance;
    public bool checkLineOfSight;
    public float sightMargin, followupWindow;
}

[Serializable]
public class ModelInfo
{
    public bool loaded;
    public string file;
    public string created;
    public string sklearnVersion;
    public int maxDepth;
    public int trainSessions;
    public float testAccuracy;
    public string[] features;
}
