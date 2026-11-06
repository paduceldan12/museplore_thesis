using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FootSteps : MonoBehaviour
{
    public AudioSource footStepsSFX;

    void Update(){
        if(( Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.A)) && PlayerMovementScript.isJumping==false ){
            footStepsSFX.enabled = true;
        }
        else{
            footStepsSFX.enabled = false;
        }
    }
}
