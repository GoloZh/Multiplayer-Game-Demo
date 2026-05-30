using UnityEngine;

/// <summary>
/// 网络调试UI - 可拖拽的小窗口
/// </summary>
public class NetworkDebugUI : MonoBehaviour
{
    private string roomName = "TestRoom";
    private string statusMessage = "未连接";
    private bool showUI = true;

    // 窗口位置和大小
    private Rect windowRect = new Rect(10, 10, 250, 280);
    private int windowId = 9999;

    private void OnGUI()
    {
        if (!showUI) return;

        // 创建可拖拽窗口
        windowRect = GUILayout.Window(windowId, windowRect, DrawWindow, "网络调试");
    }

    private void DrawWindow(int id)
    {
        GUILayout.BeginVertical();

        // 房间名称输入
        GUILayout.Label("房间名称:");
        roomName = GUILayout.TextField(roomName, 20);

        GUILayout.Space(5);

        // 连接按钮
        if (GUILayout.Button("创建房间 (Host)", GUILayout.Height(28)))
        {
            CreateRoom();
        }

        if (GUILayout.Button("加入房间 (Client)", GUILayout.Height(28)))
        {
            JoinRoom();
        }

        if (GUILayout.Button("快速匹配", GUILayout.Height(28)))
        {
            QuickMatch();
        }

        GUILayout.Space(5);

        if (GUILayout.Button("断开连接", GUILayout.Height(25)))
        {
            Disconnect();
        }

        GUILayout.Space(5);

        // 状态显示
        GUILayout.Label("状态:");
        GUILayout.Label(statusMessage, new GUIStyle(GUI.skin.label)
        {
            wordWrap = true,
            fontSize = 11
        });

        // 连接信息
        if (NetworkManager.Instance != null)
        {
            GUILayout.Label("已连接: " + NetworkManager.Instance.IsConnected);
        }

        GUILayout.EndVertical();

        // 允许拖拽窗口
        GUI.DragWindow();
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

    // 按 Tab 键切换显示/隐藏，同时切换鼠标锁定
    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            showUI = !showUI;

            if (showUI)
            {
                // 显示UI时，解锁鼠标
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                // 隐藏UI时，锁定鼠标
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }
    }
}
