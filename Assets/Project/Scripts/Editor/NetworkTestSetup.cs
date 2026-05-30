using UnityEditor;
using UnityEngine;

/// <summary>
/// 网络测试设置编辑器工具
/// </summary>
public class NetworkTestSetup : EditorWindow
{
    [MenuItem("TankDemo/Network Test Setup")]
    public static void ShowWindow()
    {
        GetWindow<NetworkTestSetup>("Network Test Setup");
    }

    private void OnGUI()
    {
        GUILayout.Label("Network Test Setup", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        if (GUILayout.Button("Create NetworkManager GameObject"))
        {
            CreateNetworkManager();
        }

        if (GUILayout.Button("Create NetworkInputManager GameObject"))
        {
            CreateNetworkInputManager();
        }

        if (GUILayout.Button("Create GameNetworkCallbacks GameObject"))
        {
            CreateGameNetworkCallbacks();
        }

        EditorGUILayout.Space();
        GUILayout.Label("Quick Setup", EditorStyles.boldLabel);

        if (GUILayout.Button("Setup All Network Components"))
        {
            CreateNetworkManager();
            CreateNetworkInputManager();
            CreateGameNetworkCallbacks();
        }
    }

    private void CreateNetworkManager()
    {
        if (FindFirstObjectByType<NetworkManager>() != null)
        {
            Debug.LogWarning("NetworkManager already exists in the scene.");
            return;
        }

        GameObject go = new GameObject("NetworkManager");
        go.AddComponent<NetworkManager>();
        Debug.Log("NetworkManager created.");
    }

    private void CreateNetworkInputManager()
    {
        if (FindFirstObjectByType<NetworkInputManager>() != null)
        {
            Debug.LogWarning("NetworkInputManager already exists in the scene.");
            return;
        }

        GameObject go = new GameObject("NetworkInputManager");
        go.AddComponent<NetworkInputManager>();
        Debug.Log("NetworkInputManager created.");
    }

    private void CreateGameNetworkCallbacks()
    {
        if (FindFirstObjectByType<GameNetworkCallbacks>() != null)
        {
            Debug.LogWarning("GameNetworkCallbacks already exists in the scene.");
            return;
        }

        GameObject go = new GameObject("GameNetworkCallbacks");
        go.AddComponent<GameNetworkCallbacks>();
        Debug.Log("GameNetworkCallbacks created.");
    }
}
