using UnityEngine;
using UnityEngine.InputSystem;

public class ScenarioLabeler : MonoBehaviour
{
    public static readonly string[] Labels =
    {
        "continuous_movement", "prolonged_observation", "repeated_movement", "limited_activity"
    };

    private static readonly string[] GreekNames =
    {
        "Συνεχής μετακίνηση", "Παρατεταμένη παρατήρηση", "Επαναλαμβανόμενες μετακινήσεις", "Περιορισμένη δραστηριότητα"
    };

    [Header("Συνδέσεις")]
    public SessionManager session;
    public EventLogger events;

    [Header("Ρυθμίσεις")]
    public bool enableHotkeys = true;
    [Range(0, 4)] public int startLabel = 0;

    public string CurrentLabel { get; private set; } = "";

    public float LabelAge
    {
        get { return CurrentLabel == "" || session == null ? 0f : session.Elapsed - labelSetAt; }
    }

    private float labelSetAt;

    private void Start()
    {
        if (startLabel > 0)
            SetLabel(startLabel);
    }

    private void Update()
    {
        if (!enableHotkeys)
            return;

        Keyboard kb = Keyboard.current;
        if (kb == null)
            return;

        if (kb.f1Key.wasPressedThisFrame) SetLabel(1);
        else if (kb.f2Key.wasPressedThisFrame) SetLabel(2);
        else if (kb.f3Key.wasPressedThisFrame) SetLabel(3);
        else if (kb.f4Key.wasPressedThisFrame) SetLabel(4);
        else if (kb.f5Key.wasPressedThisFrame) SetLabel(0);
    }

    public void SetLabel(int index)
    {
        string label = index >= 1 && index <= 4 ? Labels[index - 1] : "";
        if (label == CurrentLabel)
            return;

        CurrentLabel = label;
        labelSetAt = session != null ? session.Elapsed : 0f;

        if (events != null)
            events.Log(label == "" ? "label_clear" : "label_" + label);

        Debug.Log("Ετικέτα: " + (label == "" ? "καμία (F5)" : GreekNames[index - 1] + " (F" + index + ")"));
    }
}
