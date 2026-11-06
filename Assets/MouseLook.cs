using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MouseLook : MonoBehaviour
{
    public float sensitivity = 300f;

    public Transform playerBody; //So the body moves with the camera

    public float xRotation = 0f;
    
    public string state = "walking"; //state is changed depending on wether the cursor is free or not because its free only when a label is oppen 

    // Start is called before the first frame update
    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked; //Locks the mouse cursor in the middle of the screen
    }



    // Update is called once per frame
    void Update()
    {
        float mouseX = Input.GetAxis("Mouse X") * sensitivity * Time.deltaTime;
        float mouseY = Input.GetAxis("Mouse Y") * sensitivity * Time.deltaTime;
        
        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -90f, 90f);
        
        transform.localRotation = Quaternion.Euler(xRotation, 0f, 0f); //x,y,z
        playerBody.Rotate(Vector3.up * mouseX);

        /**
        if(Cursor.lockState != CursorLockMode.Locked){
            state = "reading";
        }
        else{
            state = "walking";
        }
        **/

        //if he is doing something then the state changes in the coresponding script example: Labelsread, PaintingReach

        //check if not doing enything
        
        if(state =="NotPainting" || state == "NotReading"){ //if he isnt doing anything else then he is just walking
            state = "walking";
        }
        

        //Debug.Log(xRotation); //When 90 player looks down, when -90 player looks up 
    }
}
