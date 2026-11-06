using UnityEngine;

public class ExhibitDatabase : MonoBehaviour
{
    public TextAsset jsonFile;

    private ExhibitList exhibitList;

    private void Awake()
    {
        if (jsonFile == null)
        {
            Debug.LogError("ExhibitDatabase: Βάλε το exhibits.json στο πεδίο Json File.");
            return;
        }

        exhibitList = JsonUtility.FromJson<ExhibitList>(jsonFile.text);

        if (exhibitList == null || exhibitList.exhibits == null)
        {
            Debug.LogError("ExhibitDatabase: Το JSON δεν διαβάστηκε σωστά.");
        }
    }

    public ExhibitData GetExhibitById(string id)
    {
        if (exhibitList == null || exhibitList.exhibits == null)
        {
            Debug.LogError("ExhibitDatabase: Δεν έχουν φορτωθεί exhibits.");
            return null;
        }

        foreach (ExhibitData exhibit in exhibitList.exhibits)
        {
            if (exhibit.id == id)
                return exhibit;
        }

        Debug.LogWarning("Δεν βρέθηκε exhibit με id: " + id);
        return null;
    }
}

[System.Serializable]
public class ExhibitList
{
    public ExhibitData[] exhibits;
}

[System.Serializable]
public class ExhibitData
{
    public string id;
    public string title;
    public string artist;
    public string dimensions;
    public string description;
}