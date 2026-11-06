using UnityEngine;
using TMPro;

public class ExhibitInfoPanel : MonoBehaviour
{
    public GameObject panelRoot;

    public TMP_Text titleText;
    public TMP_Text descriptionText;

    public TMP_Text artistText;
    public TMP_Text dimensionsText;

    private string activeExhibitId = "None";

    public bool IsOpen()
    {
        return panelRoot.activeSelf;
    }

    public void ShowInfo(
        string title,
        string description,
        string exhibitId,
        string artist,
        string dimensions
    )
    {
        panelRoot.SetActive(true);

        titleText.text = title;
        descriptionText.text = description;

        artistText.text = artist;
        dimensionsText.text = dimensions;

        activeExhibitId = exhibitId;
    }

    public void HideInfo()
    {
        panelRoot.SetActive(false);
    }

    public string GetActiveExhibitId()
    {
        return activeExhibitId;
    }
}