using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

public class VRSessionLogger : MonoBehaviour
{
    [Header("References")]
    public Transform headCamera;
    public ExhibitInfoPanel infoPanel;

    [Header("Logging Settings")]
    public float logInterval = 0.1f;

    private string filePath;
    private float timer;
    private float startTime;

    void Start()
    {
        startTime = Time.time;

        string fileName = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                          + "_"
                          + UnityEngine.Random.Range(100000, 999999)
                          + ".csv";

        //string folderPath = Path.Combine(Application.dataPath, "Data");
        string folderPath = Path.Combine(Application.persistentDataPath, "Data");

        if (!Directory.Exists(folderPath))
        {
            Directory.CreateDirectory(folderPath);
        }

        filePath = Path.Combine(folderPath, fileName);

        WriteHeader();
    }

    void Update()
    {
        timer += Time.deltaTime;

        if (timer >= logInterval)
        {
            timer = 0f;
            LogRow();
        }
    }

    void WriteHeader()
    {
        string header =
            "timestamp_unix_ms,elapsed_time_sec," +
            "head_pos_x,head_pos_y,head_pos_z," +
            "head_rot_x,head_rot_y,head_rot_z,head_rot_w," +
            "head_forward_x,head_forward_y,head_forward_z," +
            "panel_visible,active_panel,active_exhibit_id," +
            "left_trigger,left_grip,left_primary,left_secondary," +
            "right_trigger,right_grip,right_primary,right_secondary";

        File.WriteAllText(filePath, header + "\n", Encoding.UTF8);
    }

    void LogRow()
    {
        long timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        float elapsed = Time.time - startTime;

        Vector3 pos = headCamera.position;
        Quaternion rot = headCamera.rotation;
        Vector3 forward = headCamera.forward;

        bool panelVisible = infoPanel != null && infoPanel.IsOpen();

        string activePanel = panelVisible ? "InfoPanel" : "None";
        string activeExhibitId = panelVisible ? infoPanel.GetActiveExhibitId() : "None";

        string row =
            timestamp + "," +
            elapsed.ToString("F3") + "," +

            pos.x.ToString("F4") + "," +
            pos.y.ToString("F4") + "," +
            pos.z.ToString("F4") + "," +

            rot.x.ToString("F5") + "," +
            rot.y.ToString("F5") + "," +
            rot.z.ToString("F5") + "," +
            rot.w.ToString("F5") + "," +

            forward.x.ToString("F5") + "," +
            forward.y.ToString("F5") + "," +
            forward.z.ToString("F5") + "," +

            panelVisible + "," +
            activePanel + "," +
            activeExhibitId + "," +

            GetButton("LeftHand/trigger") + "," +
            GetButton("LeftHand/grip") + "," +
            GetButton("LeftHand/primaryButton") + "," +
            GetButton("LeftHand/secondaryButton") + "," +

            GetButton("RightHand/trigger") + "," +
            GetButton("RightHand/grip") + "," +
            GetButton("RightHand/primaryButton") + "," +
            GetButton("RightHand/secondaryButton");

        File.AppendAllText(filePath, row + "\n", Encoding.UTF8);
    }

    float GetButton(string controlPath)
    {
        var control = InputSystem.FindControl("<XRController>{" + controlPath + "}");

        if (control == null)
            return 0f;

        if (control is ButtonControl button)
            return button.isPressed ? 1f : 0f;

        if (control is AxisControl axis)
            return axis.ReadValue();

        return 0f;
    }
}