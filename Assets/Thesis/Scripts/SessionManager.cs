using System;
using System.IO;
using UnityEngine;

public class SessionManager : MonoBehaviour
{
    public string SessionId { get; private set; }
    public string SessionFolder { get; private set; }

    private float startTime;
    private float lastElapsed;

    public float Elapsed
    {
        get
        {
            float now = Time.time - startTime;
            return now < lastElapsed ? lastElapsed : now;
        }
    }

    private void Update()
    {
        lastElapsed = Time.time - startTime;
    }

    private void Awake()
    {
        SessionId = DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + UnityEngine.Random.Range(1000, 10000);

        SessionFolder = Path.Combine(Application.persistentDataPath, "ThesisData", SessionId);
        Directory.CreateDirectory(SessionFolder);

        startTime = Time.time;

        Debug.Log("SessionManager: Νέα συνεδρία " + SessionId + "\nΦάκελος: " + SessionFolder);
    }
}
