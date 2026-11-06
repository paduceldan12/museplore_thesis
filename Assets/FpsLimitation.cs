using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FpsLimitation : MonoBehaviour
{
    int targetFPS = 120;
    void Awake(){
        Application.targetFrameRate = targetFPS; 
    }

    void Update(){
        if(Application.targetFrameRate != targetFPS){
            Application.targetFrameRate = targetFPS;
        }
    }
}
