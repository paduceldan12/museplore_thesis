using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PaintingReach : MonoBehaviour
{
    public MouseLook mouseLookPainting;

    public bool PaintingFocus;
    // Start is called before the first frame update
    void Start()
    {
        PaintingFocus = false;
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.tag == "Reach")
        {
            PaintingFocus = true;
            //Debug.Log("--Yes--");
            mouseLookPainting.state = "Painting";

        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.gameObject.tag == "Reach")
        {
            PaintingFocus = false;
            //Debug.Log("--No--");
            mouseLookPainting.state = "NotPainting";
        }
    }

    // Update is called once per frame
    
    
}
