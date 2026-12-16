using UnityEngine;

// Κρατά ένα αντικείμενο (πάνελ παρέμβασης, κουμπί βοήθειας) μπροστά από τον επισκέπτη (Βήμα 6).
// «Τεμπέλικη» παρακολούθηση: όσο ο επισκέπτης κοιτάει γύρω-γύρω ή στοχεύει, το αντικείμενο μένει ακίνητο
// στον χώρο, για να πατηθεί εύκολα. Επανέρχεται ομαλά μπροστά του μόνο όταν
//   - γυρίσει το κεφάλι περισσότερο από maxAngle μοίρες, ή
//   - απομακρυνθεί / πλησιάσει περισσότερο από maxDrift μέτρα (π.χ. περπατά).
// Ακολουθεί μόνο τη στροφή γύρω από τον κατακόρυφο άξονα, όχι το κοίταγμα πάνω-κάτω.
public class HeadFollow : MonoBehaviour
{
    public Transform head;               // Main Camera

    [Header("Θέση σε σχέση με το κεφάλι (m)")]
    public float distance = 1.0f;        // μπροστά
    public float height = -0.30f;        // πάνω (+) / κάτω (-)
    public float side = 0f;              // δεξιά (+) / αριστερά (-)

    [Header("Πότε επανέρχεται μπροστά")]
    public float maxAngle = 35f;         // μοίρες στροφής του κεφαλιού
    public float maxDrift = 0.4f;        // μέτρα από τη σωστή θέση
    public float moveSpeed = 4f;         // πόσο γρήγορα επανέρχεται

    private float yaw;
    private bool recentering;

    private void OnEnable()
    {
        if (head == null && Camera.main != null)
            head = Camera.main.transform;

        if (head != null)
            Snap();
    }

    // Αμέσως μπροστά από τον επισκέπτη (π.χ. όταν εμφανίζεται νέα παρέμβαση).
    public void Snap()
    {
        yaw = head.eulerAngles.y;
        recentering = false;
        transform.position = Target();
        transform.rotation = Quaternion.Euler(0f, yaw, 0f); // το world-space canvas διαβάζεται όταν κοιτάς προς το forward του
    }

    private void LateUpdate()
    {
        if (head == null) return;

        float headYaw = head.eulerAngles.y;

        if (!recentering &&
            (Mathf.Abs(Mathf.DeltaAngle(yaw, headYaw)) > maxAngle ||
             Vector3.Distance(transform.position, Target()) > maxDrift))
            recentering = true;

        if (!recentering) return;

        float k = 1f - Mathf.Exp(-moveSpeed * Time.deltaTime);
        yaw = Mathf.LerpAngle(yaw, headYaw, k);
        Vector3 target = Target();
        transform.position = Vector3.Lerp(transform.position, target, k);
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        if (Mathf.Abs(Mathf.DeltaAngle(yaw, headYaw)) < 1f && Vector3.Distance(transform.position, target) < 0.02f)
            recentering = false;
    }

    // Η σωστή θέση για τη γωνία yaw, από την τρέχουσα θέση του κεφαλιού.
    private Vector3 Target()
    {
        return head.position + Quaternion.Euler(0f, yaw, 0f) * new Vector3(side, height, distance);
    }
}
