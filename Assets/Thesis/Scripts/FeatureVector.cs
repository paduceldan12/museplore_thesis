public struct FeatureVector
{
    public float t;
    public float window;
    public float coverage;
    public bool valid;

    public float avgSpeed;
    public float stillTime;
    public int directionChanges;
    public float nearExhibitTime;
    public float viewingTime;
    public int interactions;
    public int returns;
    public float timeSinceIntervention;

    public string areaId;
    public string nearestExhibitId;

    public string label;
    public float labelAge;
}
