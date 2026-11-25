using System.Collections.Generic;
using UnityEngine;

public class AreaTracker : MonoBehaviour
{
    [Header("Συνδέσεις")]
    public Transform head;
    public EventLogger events;
    public TrackingGuard tracking;

    [Header("Ρυθμίσεις")]
    public float checkInterval = 0.2f;

    public string CurrentAreaId { get; private set; } = "";
    public int ReturnCount { get; private set; }

    public float TimeInArea
    {
        get { return CurrentAreaId == "" ? 0f : Time.time - enteredAt; }
    }

    private AreaZone[] zones;
    private Dictionary<string, int> visits = new Dictionary<string, int>();
    private float enteredAt;
    private float timer;

    private void Start()
    {
        if (head == null)
        {
            Debug.LogError("AreaTracker: Συμπλήρωσε το πεδίο Head στο Inspector.");
            enabled = false;
            return;
        }

        zones = FindObjectsByType<AreaZone>();
        Debug.Log("AreaTracker: Βρέθηκαν " + zones.Length + " ζώνες περιοχών.");
        Check();
    }

    private void Update()
    {
        timer += Time.deltaTime;
        if (timer >= checkInterval)
        {
            timer = 0f;
            Check();
        }
    }

    public int VisitCount(string areaId)
    {
        int n;
        return visits.TryGetValue(areaId, out n) ? n : 0;
    }

    private void Check()
    {
        if (tracking != null && !tracking.IsTracking)
            return;

        Vector3 p = head.position;

        if (CurrentAreaId != "" && IsInside(CurrentAreaId, p))
            return;

        AreaZone best = null;
        float bestVolume = float.MaxValue;

        foreach (AreaZone z in zones)
        {
            if (z != null && z.Contains(p) && z.Volume < bestVolume)
            {
                best = z;
                bestVolume = z.Volume;
            }
        }

        if (best == null || best.areaId == CurrentAreaId)
            return;

        ChangeArea(best.areaId);
    }

    private bool IsInside(string areaId, Vector3 p)
    {
        foreach (AreaZone z in zones)
        {
            if (z != null && z.areaId == areaId && z.Contains(p))
                return true;
        }
        return false;
    }

    private void ChangeArea(string newAreaId)
    {
        if (CurrentAreaId != "" && events != null)
            events.Log("area_exit", "", TimeInArea);

        int visit = VisitCount(newAreaId) + 1;
        visits[newAreaId] = visit;
        if (visit > 1)
            ReturnCount++;

        CurrentAreaId = newAreaId;
        enteredAt = Time.time;

        if (events != null)
        {
            events.CurrentAreaId = newAreaId;
            events.Log("area_enter", "", visit);
        }
    }

    private void OnApplicationQuit()
    {
        if (CurrentAreaId != "" && events != null)
            events.Log("area_exit", "", TimeInArea);
    }
}
