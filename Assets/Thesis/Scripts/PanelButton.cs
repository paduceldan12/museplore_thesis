using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Ένα κουμπί της διεπαφής παρεμβάσεων (Βήμα 6). Πατιέται όπως οι ταμπέλες του μουσείου:
// στόχευση με το χειριστήριο και grip (XRSimpleInteractable, χρειάζεται collider).
// Όταν το στοχεύεις αλλάζει χρώμα, για να φαίνεται ποιο θα πατηθεί.
[RequireComponent(typeof(XRSimpleInteractable))]
public class PanelButton : MonoBehaviour
{
    public InterventionPanel panel;
    public InterventionPanel.ButtonAction action;

    [Header("Χρώματα")]
    public Image background;
    public Color normalColor = new Color(0.20f, 0.24f, 0.30f, 0.95f);
    public Color hoverColor = new Color(0.22f, 0.45f, 0.75f, 1f);

    private XRSimpleInteractable interactable;

    private void Awake()
    {
        interactable = GetComponent<XRSimpleInteractable>();
        interactable.selectEntered.AddListener(OnSelect);
        interactable.hoverEntered.AddListener(OnHoverEnter);
        interactable.hoverExited.AddListener(OnHoverExit);
        SetColor(normalColor);
    }

    private void OnDestroy()
    {
        if (interactable == null) return;

        interactable.selectEntered.RemoveListener(OnSelect);
        interactable.hoverEntered.RemoveListener(OnHoverEnter);
        interactable.hoverExited.RemoveListener(OnHoverExit);
    }

    // Όταν κρύβεται το πάνελ, το κουμπί δεν μένει «φωτισμένο».
    private void OnDisable()
    {
        SetColor(normalColor);
    }

    private void OnSelect(SelectEnterEventArgs args)
    {
        if (panel != null)
            panel.Press(action);
    }

    private void OnHoverEnter(HoverEnterEventArgs args) { SetColor(hoverColor); }
    private void OnHoverExit(HoverExitEventArgs args) { SetColor(normalColor); }

    private void SetColor(Color c)
    {
        if (background != null)
            background.color = c;
    }
}
