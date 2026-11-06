using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MenuScript : MonoBehaviour
{

    public void playButton(){
        SceneManager.LoadScene("GameScene");
    }

    void Awake(){

    }
}
