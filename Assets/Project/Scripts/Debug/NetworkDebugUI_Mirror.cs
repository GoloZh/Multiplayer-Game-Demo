using Mirror;
using UnityEngine;


/// <summary>
/// Mirror网络调试UI
/// 提供创建房间，加入房间，快速匹配等功能
/// </summary>
public class NetworkDebugUI_Mirror : MonoBehaviour
{
    private string roomName = "TestRoom";
    private string statusMessage = "未连接";
    private bool showUI = true;

    //窗口位置和大小
    private Rect windowRect = new Rect(10, 10, 250, 300);
    private int windowID = 9999;

    private NetworkManager manager;

    private void Start()
    {
        manager = NetworkManager.singleton;
        
    }

    private void OnGUI()
    {
        if (!showUI) return;
        windowRect = GUILayout.Window(windowID, windowRect, DrawWindow, "Mirror 网络调试");
    }

    void DrawWindow(int id)
    {
        GUILayout.BeginVertical();

        //房间名称输入
        GUILayout.Label("房间名称");
        roomName = GUILayout.TextField(roomName, 20);

        GUILayout.Space(5);

        //连接按钮
        if ( GUILayout.Button("创建房间（Host）",GUILayout.Height(28))  )
        {
            StartHost();
        }

        if ( GUILayout.Button("仅启动服务器",GUILayout.Height(28)) )
        {
            StartServer();
        }

        if (GUILayout.Button("加入房间（Client）", GUILayout.Height(28)))
        {
            StartClient();
        }

        GUILayout.Space(5);
        if (GUILayout.Button("断开连接", GUILayout.Height(25)))
        {
            StopConnection();
        }

        GUILayout.Space(10);

        //状态显示
        GUILayout.Label("状态");
        GUILayout.Label(statusMessage,new GUIStyle(GUI.skin.label)
        {
            wordWrap = true,
            fontSize = 11

        });

        //连接信息
        if (manager != null)
        {
            GUILayout.Label("模式" + manager.mode);
            if (NetworkClient.isConnected)
            {
                GUILayout.Label("已连接到服务器");
            }
            if(NetworkServer.active)
            {
                GUILayout.Label("服务器正在运行中");

            }
        }
        GUILayout.EndVertical();
        GUI.DragWindow();

    }


    /// <summary>
    /// 启动Host（服务器+客户端）
    /// </summary>
    void StartHost()
    {
        if (manager == null) return;
        statusMessage = "正在启动Host...";
        manager.StartHost();
    }

    /// <summary>
    /// 仅启动服务器
    /// </summary>
    void StartServer()
    {
        if (manager == null) return;
        statusMessage = "正在启动服务器";
        manager.StartServer();
        statusMessage = "服务器启动成功";

    }

    /// <summary>
    /// 加入房间（客户端）
    /// </summary>
    void StartClient()
    {
        if (manager == null) return;
        statusMessage = "正在连接";
        manager.StartClient();
        statusMessage = "已连接'";
    }


    /// <summary>
    /// 断开连接（Host/Server/Client）
    /// </summary>
    void StopConnection()
    {
        if (manager == null) return;

        if (NetworkServer.active && NetworkClient.isConnected)
        {
            manager.StopHost();
        }
        else if (NetworkClient.isConnected)
        {
            manager.StopClient();
        }
        else if (NetworkServer.active)
        {
            manager.StopServer();
        }

        statusMessage = "已断开连接";


    }


    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            showUI = !showUI;
            if (showUI)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }


    }

}
