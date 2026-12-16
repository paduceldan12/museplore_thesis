using System.Collections.Generic;
using UnityEngine;

public class InterventionDatabase : MonoBehaviour
{
    public TextAsset jsonFile;

    public bool IsLoaded { get; private set; }

    private Dictionary<string, InterventionData> byId = new Dictionary<string, InterventionData>();
    private List<InterventionData> all = new List<InterventionData>();

    private void Awake()
    {
        if (jsonFile == null)
        {
            Debug.LogError("InterventionDatabase: Βάλε το interventions.json στο πεδίο Json File.");
            return;
        }

        InterventionList list = JsonUtility.FromJson<InterventionList>(jsonFile.text);

        if (list == null || list.interventions == null)
        {
            Debug.LogError("InterventionDatabase: Το JSON δεν διαβάστηκε σωστά.");
            return;
        }

        foreach (InterventionData item in list.interventions)
        {
            if (string.IsNullOrEmpty(item.id))
            {
                Debug.LogWarning("InterventionDatabase: Βρέθηκε παρέμβαση χωρίς id, αγνοείται.");
                continue;
            }

            if (byId.ContainsKey(item.id))
            {
                Debug.LogWarning("InterventionDatabase: Διπλό id, αγνοείται: " + item.id);
                continue;
            }

            byId.Add(item.id, item);
            all.Add(item);
        }

        IsLoaded = true;
        Debug.Log("InterventionDatabase: Φορτώθηκαν " + all.Count + " παρεμβάσεις.");
    }

    public InterventionData GetById(string id)
    {
        if (string.IsNullOrEmpty(id))
            return null;

        InterventionData result;
        byId.TryGetValue(id, out result);
        return result;
    }

    public List<InterventionData> GetForExhibit(string exhibitId, string type)
    {
        List<InterventionData> result = new List<InterventionData>();

        foreach (InterventionData item in all)
        {
            if (item.exhibitId == exhibitId && item.type == type)
                result.Add(item);
        }

        return result;
    }

    public List<InterventionData> GetAll()
    {
        return new List<InterventionData>(all);
    }

    public List<InterventionData> GetByType(string type)
    {
        List<InterventionData> result = new List<InterventionData>();

        foreach (InterventionData item in all)
        {
            if (item.type == type)
                result.Add(item);
        }

        return result;
    }
}

[System.Serializable]
public class InterventionList
{
    public InterventionData[] interventions;
}

[System.Serializable]
public class InterventionData
{
    public string id;
    public string type;
    public string promptText;
    public string contentText;
    public string exhibitId;
    public string relatedExhibitId;
    public string areaId;
}
