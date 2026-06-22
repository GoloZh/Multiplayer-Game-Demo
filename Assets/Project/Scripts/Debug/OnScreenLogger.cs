using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 屏幕日志显示器 - 在游戏窗口中显示日志
/// </summary>
public class OnScreenLogger : MonoBehaviour
{
    [Header("显示设置")]
    [SerializeField] private int maxLines = 20;
    [SerializeField] private int fontSize = 14;
    [SerializeField] private bool showLogs = true;

    private List<string> logLines = new List<string>();
    private GUIStyle logStyle;
    private bool initialized = false;

    void OnEnable()
    {
        Application.logMessageReceived += HandleLog;
    }

    void OnDisable()
    {
        Application.logMessageReceived -= HandleLog;
    }

    void HandleLog(string logString, string stackTrace, LogType type)
    {
        // 只显示包含特定标签的日志
        if (logString.Contains("[NetworkTankAdapter]") ||
            logString.Contains("[TankCamera]") ||
            logString.Contains("[TankNetworkManager]") ||
            logString.Contains("isLocalPlayer") ||
            logString.Contains("isServer"))
        {
            logLines.Add($"[{type}] {logString}");

            // 限制行数
            while (logLines.Count > maxLines)
            {
                logLines.RemoveAt(0);
            }
        }
    }

    void Update()
    {
        // 按 L 键切换显示
        if (Input.GetKeyDown(KeyCode.L))
        {
            showLogs = !showLogs;
        }
    }

    void OnGUI()
    {
        if (!showLogs || logLines.Count == 0) return;

        // 初始化样式
        if (!initialized)
        {
            logStyle = new GUIStyle(GUI.skin.label);
            logStyle.fontSize = fontSize;
            logStyle.normal.textColor = Color.white;
            initialized = true;
        }

        // 绘制背景
        GUI.Box(new Rect(10, 10, 800, logLines.Count * (fontSize + 5) + 20), "");

        // 绘制日志
        float y = 15;
        foreach (string line in logLines)
        {
            // 根据日志类型设置颜色
            if (line.Contains("[Error]"))
                logStyle.normal.textColor = Color.red;
            else if (line.Contains("[Warning]"))
                logStyle.normal.textColor = Color.yellow;
            else
                logStyle.normal.textColor = Color.white;

            GUI.Label(new Rect(15, y, 780, fontSize + 5), line, logStyle);
            y += fontSize + 5;
        }
    }
}
