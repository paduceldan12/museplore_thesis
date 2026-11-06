using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class ToExitScene : MonoBehaviour
{
    
    void Update()
    {
        if(Input.GetButtonDown("Exit"))
        {
            SceneManager.LoadScene("ExitScene");
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }
    }
}
