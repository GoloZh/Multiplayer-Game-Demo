using Fusion;
using Fusion.Sockets;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// 网络管理器 - 处理Fusion网络连接
/// </summary>
public class NetworkManager : Singleton<NetworkManager>, INetworkRunnerCallbacks
{
    [Header("配置")]
    [SerializeField] private NetworkRunner networkRunnerPrefab;
    [SerializeField] private NetworkSceneManagerDefault sceneManagerPrefab;
    [SerializeField] private NetworkInputManager inputManager;

    private NetworkRunner currentRunner;
    private string currentSessionName;

    // 事件回调
    public event Action<PlayerRef> OnPlayerJoined;
    public event Action<PlayerRef> OnPlayerLeft;
    public event Action OnConnectedToServer;
    public event Action OnDisconnectedFromServer;
    public event Action<ShutdownReason> OnShutdown;

    public NetworkRunner CurrentRunner => currentRunner;
    public bool IsConnected => currentRunner != null && currentRunner.IsRunning;

    protected override void Awake()
    {
        base.Awake();

        // 自动查找输入管理器
        if (inputManager == null)
        {
            inputManager = FindObjectOfType<NetworkInputManager>();
        }
    }

    /// <summary>
    /// 创建房间 (Host模式)
    /// </summary>
    public async Task<bool> CreateRoom(string roomName, int maxPlayers = 4)
    {
        try
        {
            Debug.Log($"NetworkManager: Creating room '{roomName}'...");

            currentRunner = Instantiate(networkRunnerPrefab);
            currentRunner.AddCallbacks(this);

            var sceneManager = currentRunner.gameObject.AddComponent<NetworkSceneManagerDefault>();

            var startGameArgs = new StartGameArgs
            {
                GameMode = GameMode.Host,
                SessionName = roomName,
                PlayerCount = maxPlayers,
                SceneManager = sceneManager
            };

            StartGameResult result = await currentRunner.StartGame(startGameArgs);

            if (result.Ok)
            {
                currentSessionName = roomName;
                Debug.Log($"NetworkManager: Room '{roomName}' created successfully.");
                return true;
            }
            else
            {
                Debug.LogError($"NetworkManager: Failed to create room: {result.ShutdownReason}");
                Destroy(currentRunner.gameObject);
                return false;
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"NetworkManager: Exception creating room: {e.Message}");
            return false;
        }
    }

    /// <summary>
    /// 加入房间 (Client模式)
    /// </summary>
    public async Task<bool> JoinRoom(string roomName)
    {
        try
        {
            Debug.Log($"NetworkManager: Joining room '{roomName}'...");

            currentRunner = Instantiate(networkRunnerPrefab);
            currentRunner.AddCallbacks(this);

            var sceneManager = currentRunner.gameObject.AddComponent<NetworkSceneManagerDefault>();

            var startGameArgs = new StartGameArgs
            {
                GameMode = GameMode.Client,
                SessionName = roomName,
                SceneManager = sceneManager
            };

            StartGameResult result = await currentRunner.StartGame(startGameArgs);

            if (result.Ok)
            {
                currentSessionName = roomName;
                Debug.Log($"NetworkManager: Joined room '{roomName}' successfully.");
                return true;
            }
            else
            {
                Debug.LogError($"NetworkManager: Failed to join room: {result.ShutdownReason}");
                Destroy(currentRunner.gameObject);
                return false;
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"NetworkManager: Exception joining room: {e.Message}");
            return false;
        }
    }

    /// <summary>
    /// 快速匹配 (AutoHostOrClient模式)
    /// </summary>
    public async Task<bool> QuickMatch()
    {
        try
        {
            Debug.Log("NetworkManager: Starting quick match...");

            currentRunner = Instantiate(networkRunnerPrefab);
            currentRunner.AddCallbacks(this);

            var sceneManager = currentRunner.gameObject.AddComponent<NetworkSceneManagerDefault>();

            var startGameArgs = new StartGameArgs
            {
                GameMode = GameMode.AutoHostOrClient,
                SceneManager = sceneManager
            };

            StartGameResult result = await currentRunner.StartGame(startGameArgs);

            if (result.Ok)
            {
                Debug.Log("NetworkManager: Quick match successful.");
                return true;
            }
            else
            {
                Debug.LogError($"NetworkManager: Quick match failed: {result.ShutdownReason}");
                Destroy(currentRunner.gameObject);
                return false;
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"NetworkManager: Exception in quick match: {e.Message}");
            return false;
        }
    }

    /// <summary>
    /// 断开连接
    /// </summary>
    public void Disconnect()
    {
        if (currentRunner != null)
        {
            Debug.Log("NetworkManager: Disconnecting...");
            currentRunner.Shutdown();
        }
    }

    // INetworkRunnerCallbacks 实现
    public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
    {
        Debug.Log($"NetworkManager: Player {player} joined.");
        OnPlayerJoined?.Invoke(player);
    }

    public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
    {
        Debug.Log($"NetworkManager: Player {player} left.");
        OnPlayerLeft?.Invoke(player);
    }

    public void OnConnectedToServer(NetworkRunner runner)
    {
        Debug.Log("NetworkManager: Connected to server.");
        OnConnectedToServer?.Invoke();
    }

    public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason)
    {
        Debug.Log($"NetworkManager: Disconnected from server: {reason}");
        OnDisconnectedFromServer?.Invoke();
    }

    public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
    {
        Debug.Log($"NetworkManager: Shutdown: {shutdownReason}");
        OnShutdown?.Invoke(shutdownReason);

        if (currentRunner != null)
        {
            Destroy(currentRunner.gameObject);
            currentRunner = null;
        }
    }

    public void OnInput(NetworkRunner runner, NetworkInput input)
    {
        // 收集本地玩家输入
        if (inputManager != null)
        {
            TankNetworkInput tankInput = inputManager.GetNetworkInput();
            input.Set(tankInput);
        }
    }

    public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
    public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
    public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason) { }
    public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
    public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList) { }
    public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
    public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }
    public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ArraySegment<byte> data) { }
    public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
    public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    public void OnSceneLoadDone(NetworkRunner runner) { }
    public void OnSceneLoadStart(NetworkRunner runner) { }
}
