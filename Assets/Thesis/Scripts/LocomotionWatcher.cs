using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

public class LocomotionWatcher : MonoBehaviour
{
    public Transform head;
    public EventLogger events;

    public int TeleportCount { get; private set; }
    public int SnapTurnCount { get; private set; }

    private Vector3 startPosition;

    private void Start()
    {
        int hooked = 0;
        foreach (LocomotionProvider provider in FindObjectsByType<LocomotionProvider>())
        {
            if (provider is TeleportationProvider || provider is SnapTurnProvider)
            {
                provider.locomotionStarted += OnStarted;
                provider.locomotionEnded += OnEnded;
                hooked++;
            }
        }
        Debug.Log("LocomotionWatcher: Παρακολουθώ " + hooked + " τρόπους μετακίνησης (teleport, snap turn).");
    }

    private void OnStarted(LocomotionProvider provider)
    {
        if (head != null)
            startPosition = head.position;
    }

    private void OnEnded(LocomotionProvider provider)
    {
        if (provider is TeleportationProvider)
        {
            TeleportCount++;
            Vector3 d = head != null ? head.position - startPosition : Vector3.zero;
            d.y = 0f;
            if (events != null)
                events.Log("teleport", "", d.magnitude);
        }
        else if (provider is SnapTurnProvider)
        {
            SnapTurnCount++;
            if (events != null)
                events.Log("snap_turn");
        }
    }
}
