using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;

[DefaultExecutionOrder(-100)]
public class TrackingGuard : MonoBehaviour
{
    public EventLogger events;

    public bool IsTracking { get; private set; }

    private bool focused = true;

    private void Update()
    {
        bool now = focused && AnyHeadsetTracked();

        if (now != IsTracking)
        {
            IsTracking = now;
            if (events != null)
                events.Log(now ? "tracking_on" : "tracking_lost");
        }
    }

    private static bool AnyHeadsetTracked()
    {
        foreach (InputDevice device in InputSystem.devices)
        {
            XRHMD hmd = device as XRHMD;
            if (hmd != null && hmd.enabled && hmd.isTracked.isPressed)
                return true;
        }
        return false;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        focused = hasFocus;
    }
}
