using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class AreaZone : MonoBehaviour
{
    public string areaId;

    private BoxCollider box;

    private void Awake()
    {
        box = GetComponent<BoxCollider>();
    }

    private void Reset()
    {
        areaId = name;
        GetComponent<BoxCollider>().isTrigger = true;
    }

    public bool Contains(Vector3 point)
    {
        return box.bounds.Contains(point);
    }

    public float Volume
    {
        get
        {
            Vector3 s = box.bounds.size;
            return s.x * s.y * s.z;
        }
    }

    private void OnDrawGizmos()
    {
        BoxCollider b = GetComponent<BoxCollider>();
        Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.12f);
        Gizmos.DrawCube(b.bounds.center, b.bounds.size);
        Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.9f);
        Gizmos.DrawWireCube(b.bounds.center, b.bounds.size);
    }
}
