using UnityEditor;
using UnityEngine;

public static class AreaZoneBuilder
{
    private static readonly string[] AreaNames =
    {
        "Lobby", "Room1", "Room2", "Room3", "Room4",
        "Room1Hall", "Room2Hall", "Room3Hall", "Room1Stairs", "Room2Stairs",
        "Center", "Curve"
    };

    [MenuItem("Thesis/Δημιουργία ζωνών δωματίων")]
    public static void Build()
    {
        GameObject old = GameObject.Find("/ThesisZones");
        if (old != null)
        {
            if (!EditorUtility.DisplayDialog("Ζώνες δωματίων",
                    "Υπάρχουν ήδη ζώνες. Να αντικατασταθούν;", "Ναι", "Άκυρο"))
                return;
            Undo.DestroyObjectImmediate(old);
        }

        GameObject root = new GameObject("ThesisZones");
        Undo.RegisterCreatedObjectUndo(root, "Δημιουργία ζωνών");

        int made = 0;
        foreach (string areaName in AreaNames)
        {
            GameObject area = GameObject.Find("/" + areaName);
            if (area == null)
            {
                Debug.LogWarning("AreaZoneBuilder: Δεν βρέθηκε το " + areaName);
                continue;
            }

            Renderer[] renderers = area.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                continue;

            Bounds b = renderers[0].bounds;
            foreach (Renderer r in renderers)
                b.Encapsulate(r.bounds);

            GameObject zone = new GameObject("Zone_" + areaName);
            zone.layer = 2;
            zone.transform.SetParent(root.transform, false);
            zone.transform.position = b.center;

            BoxCollider box = zone.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = b.size;

            AreaZone az = zone.AddComponent<AreaZone>();
            az.areaId = areaName;

            made++;
        }

        Selection.activeGameObject = root;
        Debug.Log("AreaZoneBuilder: Δημιουργήθηκαν " + made + " ζώνες. Έλεγξέ τες στο παράθυρο Scene και πάτα Ctrl+S.");
    }
}
