using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class InteractionWatcher : MonoBehaviour
{
    [Header("Συνδέσεις")]
    public EventLogger events;
    public ExhibitInfoPanel infoPanel;

    public bool IsInteracting { get; private set; }
    public string ActiveExhibitId { get; private set; } = "";
    public int SelectCount { get; private set; }
    public int OpenCount { get; private set; }

    private float openedAt;

    private void Start()
    {
        if (infoPanel == null)
            infoPanel = FindAnyObjectByType<ExhibitInfoPanel>();

        if (events == null || infoPanel == null)
        {
            Debug.LogError("InteractionWatcher: Λείπει το Events ή δεν βρέθηκε ExhibitInfoPanel.");
            enabled = false;
            return;
        }

        int hooked = 0;
        foreach (InfoPoint p in FindObjectsByType<InfoPoint>())
        {
            XRBaseInteractable interactable = p.GetComponent<XRBaseInteractable>();
            if (interactable == null)
                continue;

            string id = p.exhibitId;
            interactable.selectEntered.AddListener(args => OnSelect(id));
            hooked++;
        }

        Debug.Log("InteractionWatcher: Παρακολουθώ " + hooked + " εκθέματα.");
    }

    private void OnSelect(string exhibitId)
    {
        SelectCount++;
        events.Log("exhibit_select", exhibitId);
    }

    private void Update()
    {
        bool open = infoPanel.IsOpen();
        string id = open ? infoPanel.GetActiveExhibitId() : "";

        if (open && !IsInteracting)
        {
            StartInteraction(id);
        }
        else if (!open && IsInteracting)
        {
            EndInteraction();
        }
        else if (open && id != ActiveExhibitId)
        {
            EndInteraction();
            StartInteraction(id);
        }
    }

    private void StartInteraction(string exhibitId)
    {
        IsInteracting = true;
        ActiveExhibitId = exhibitId;
        openedAt = Time.time;
        OpenCount++;
        events.Log("info_open", exhibitId);
    }

    private void EndInteraction()
    {
        float duration = Time.time - openedAt;
        events.Log("info_close", ActiveExhibitId, duration);
        IsInteracting = false;
        ActiveExhibitId = "";
    }

    private void OnApplicationQuit()
    {
        if (IsInteracting)
            EndInteraction();
    }
}
