using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;
using System.IO; //for the file handling
using System.Timers;

public class PlayerMovementScript : MonoBehaviour
{
    //Connection with MouseLook.cs
    public MouseLook mouselook;

    //connection with labelsread.cs
    //public LabelsRead labelsread;

    //player name / id
    public string playerName = "";

    //Movement
    public CharacterController controller;
    public float speed = 12f;
    public float jumpHeight = 2f; //How high the player jumps when "spacebar" is pressed

    //Gravity
    Vector3 velocity;
    public float gravity = -20f;

    public Transform groundCheck;
    public float groundDistance = 0.4f;
    public LayerMask groundMask;

    bool isGrounded;


    //for the timer
    private float startTimer;

    //For file writing

    public long unixTimeStamp;

    string folderName = "MuseumData"; //If it doesnt exist, it is being created

    //Walking Sound
    public AudioSource walkingSound;
    public static bool isJumping = false;

    //Creates the In Game data folder if it doesnt exist
    void CreateFolder(){
        if (!System.IO.Directory.Exists(folderName))
            {
                System.IO.Directory.CreateDirectory(folderName);
            }
    }


    //Create a file if it doesnt exist
    void CreateFile(){
        
        string filename = "/"+playerName+".txt";
        //string path = Application.dataPath + "/Data/" + filename;
        string path = System.IO.Directory.GetCurrentDirectory() + "/" + folderName + "/" + filename;
        //Debug.Log(Directory.GetCurrentDirectory());
        if(!File.Exists(path)){
            File.WriteAllText(path, "");
        }
    }

    void WriteToFile(string info){
        string filename = "/"+playerName+".txt";
        //string path = Application.dataPath + "/Data/" + filename;
        string path = System.IO.Directory.GetCurrentDirectory() + "/" + folderName + "/" + filename;

        File.AppendAllText(path, info+"\n");
    }

    // Start is called before the first frame update
    void Start()
    {   
        if (!System.IO.Directory.Exists("Session_id"))
        {
                System.IO.Directory.CreateDirectory("Session_id");
                File.WriteAllText(System.IO.Directory.GetCurrentDirectory() + "/Session_id/" + "SessionId" + ".txt", "1");
        }

        //Get The session id and increase it by 1
        string sessionPath = System.IO.Directory.GetCurrentDirectory() + "/Session_id/" + "SessionId" + ".txt";
        TextReader reader = File.OpenText(sessionPath);
        int Id = int.Parse(reader.ReadLine());
        reader.Close();
        
        int new_id = Id + 1;
        File.WriteAllText(sessionPath, new_id.ToString());
        //

        // Sets the id with which the file will be created
        playerName = Id.ToString();
        CreateFolder();
        CreateFile(); //calls the function

        //timer start
        startTimer = Time.time;
    }

    // Update is called once per frame
    void Update()
    {
        //Timer
        float tim = Time.time - startTimer;
        //Debug.Log(tim);

        //Game
        isGrounded = Physics.CheckSphere(groundCheck.position, groundDistance, groundMask); //Checks if gravitycube collides with anything
        if(isGrounded && velocity.y < 0){
            isJumping = false;
            velocity.y = -2f; //better than 0 to force the player to the ground
        }

        //Movement
        float x = Input.GetAxis("Horizontal");
        float z = Input.GetAxis("Vertical");

        //Data collection
        //keypressed
        string keypress = "";

        if(Input.GetKey("w")){
            keypress = keypress + "w";
        }

        if(Input.GetKey("s")){
            keypress = keypress + "s";
        }

        if(Input.GetKey("d")){
            keypress = keypress + "d";
        }

        if(Input.GetKey("a")){
            keypress = keypress + "a";
        }

        //Data collection unix time to milliseconds
        DateTime currenttime = DateTime.UtcNow;
        unixTimeStamp = ((DateTimeOffset)currenttime).ToUnixTimeMilliseconds();
        

        Vector3 move = transform.right * x + transform.forward * z; //so when the player moves forward it moves to the direction it is looking at and not at according to global coordinates

        //Writing Coordinates to Console And to a file
        //Debug.Log("Player : " + playerName + "   X : "+transform.position.x+"   Z : "+transform.position.z); //prints coordinates of the player
        //Rotation Y is given the starting position

        string coords = "X : "+transform.position.x + "   Z : " + transform.position.z + "   Rotation Y : " + transform.eulerAngles.y + "   Rotaion X : " + mouselook.xRotation.ToString("#.000") + "   Timer : " + tim.ToString("#.000") + "   UnixTimestamp : " + unixTimeStamp + "   state : " + mouselook.state + "   Keys pressed : " + keypress;
        WriteToFile(coords);


        //Just for testing the path plotting
        //string coords =transform.position.x + " " + transform.position.z ;
        //WriteToFile(coords);


        controller.Move(move * speed * Time.deltaTime);


        //
        if(Input.GetButtonDown("Jump") && isGrounded){
            isJumping = true;
            velocity.y = Mathf.Sqrt(jumpHeight * (-2f) * gravity);
        }

        //Gravity
        velocity.y += gravity * Time.deltaTime;
        controller.Move(velocity * Time.deltaTime);

        //Debug.Log(transform.eulerAngles.y);
        /**
                foreach(KeyCode kcode in Enum.GetValues(typeof(KeyCode)))
                {
                    if (Input.GetKey(kcode))
                        Debug.Log("KeyCode down: " + kcode);
                }
                **/

        
    }

    //never runs
    void onDestroy(){
        Debug.Log("Timer stopped");
    }
}
