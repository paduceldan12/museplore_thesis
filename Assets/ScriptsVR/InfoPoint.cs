using UnityEngine;

public class InfoPoint : MonoBehaviour
{
    public ExhibitInfoPanel infoPanel;
    public ExhibitDatabase exhibitDatabase;

    public string exhibitId;

    public void SelectInfoPoint()
    {
        if (infoPanel.IsOpen())
        {
            infoPanel.HideInfo();
            return;
        }

        ExhibitData data = exhibitDatabase.GetExhibitById(exhibitId);

        if (data == null)
        {
            Debug.LogWarning("No exhibit found with ID: " + exhibitId);
            return;
        }

        infoPanel.ShowInfo(
            data.title,
            data.description,
            data.id,
            data.artist,
            data.dimensions
        );
    }
}