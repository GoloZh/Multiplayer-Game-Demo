using UnityEngine;

/// <summary>
/// 网络调试UI - 用于快速测试网络连接
/// </summary>
public class NetworkDebugUI : MonoBehaviour
{
    private string roomName = "TestRoom";
    private string statusMessage = "未连接";
    private bool showUI = true;

    private void OnGUI()
    {
        if (!showUI) return;

        GUILayout.BeginArea(new Rect(10, 10, 300, 250));
        GUILayout.BeginVertical("box");

        GUILayout.Label("网络调试面板", new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold });
        GUILayout.Space(10);

        // 房间名称输入
        GUILayout.Label("房间名称:");
        roomName = GUILayout.TextField(roomName, 20);

        GUILayout.Space(10);

        // 连接按钮
        if (GUILayout.Button("创建房间 (Host)", GUILayout.Height(35)))
        {
            CreateRoom();
        }

        if (GUILayout.Button("加入房间 (Client)", GUILayout.Height(35)))
        {
            JoinRoom();
        }

        if (GUILayout.Button("快速匹配", GUILayout.Height(35)))
        {
            QuickMatch();
        }

        GUILayout.Space(10);

        if (GUILayout.Button("断开连接", GUILayout.Height(30)))
        {
            Disconnect();
        }

        GUILayout.Space(10);

        // 状态显示
        GUILayout.Label("状态: " + statusMessage);

        // 连接信息
        if (NetworkManager.Instance != null)
        {
            GUILayout.Label("已连接: " + NetworkManager.Instance.IsConnected);
        }

        GUILayout.EndVertical();
        GUILayout.EndArea();
    }

    private async void CreateRoom()
    {
        if (NetworkManager.Instance == null)
        {
            statusMessage = "错误: NetworkManager 未找到";
            return;
        }

        statusMessage = "正在创建房间...";
        bool success = await NetworkManager.Instance.CreateRoom(roomName);

        if (success)
        {
            statusMessage = "房间创建成功: " + roomName;
        }
        else
        {
            statusMessage = "创建房间失败";
        }
    }

    private async void JoinRoom()
    {
        if (NetworkManager.Instance == null)
        {
            statusMessage = "错误: NetworkManager 未找到";
            return;
        }

        statusMessage = "正在加入房间...";
        bool success = await NetworkManager.Instance.JoinRoom(roomName);

        if (success)
        {
            statusMessage = "成功加入房间: " + roomName;
        }
        else
        {
            statusMessage = "加入房间失败";
        }
    }

    private async void QuickMatch()
    {
        if (NetworkManager.Instance == null)
        {
            statusMessage = "错误: NetworkManager 未找到";
            return;
        }

        statusMessage = "正在快速匹配...";
        bool success = await NetworkManager.Instance.QuickMatch();

        if (success)
        {
            statusMessage = "快速匹配成功";
        }
        else
        {
            statusMessage = "快速匹配失败";
        }
    }

    private void Disconnect()
    {
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.Disconnect();
            statusMessage = "已断开连接";
        }
    }
}
