using UnityEngine;


public class LabelsRead : MonoBehaviour
{
    public MouseLook mouselook1;

    public GameObject player;
    public GameObject noteUI;
    public GameObject pickUpText;

    public bool inReach;

    void Start()
    {
        noteUI.SetActive(false);
        pickUpText.SetActive(false);
        inReach = false;
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.tag == "Reach")
        {
            inReach = true;
            pickUpText.SetActive(true);
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.gameObject.tag == "Reach")
        {
            inReach = false;
            pickUpText.SetActive(false);
            mouselook1.state = "NotReading";
            ExitButton();
        }
    }

    void Update()
    {
        if (Input.GetButtonDown("LabelExit"))
        {
            ExitButton();
        }
    }

    public void TriggerAction(UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInteractor interactor)
    {
        if (!inReach) return;

        mouselook1.state = "Reading";
        noteUI.SetActive(true);
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        mouselook1.sensitivity = 0f;

        Debug.Log("XR Triggered by: " + interactor.name);
    }

    public void ExitButton()
    {
        noteUI.SetActive(false);
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
        mouselook1.sensitivity = 300f;
    }
}


