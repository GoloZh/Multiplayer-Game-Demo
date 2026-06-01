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

    [Header("玩家生成")]
    [SerializeField] private NetworkObject tankPrefab;
    [SerializeField] private Transform[] spawnPoints;

    private NetworkRunner currentRunner;
    private string currentSessionName;

    // 事件回调
    public event Action<PlayerRef> OnPlayerJoinedEvent;
    public event Action<PlayerRef> OnPlayerLeftEvent;
    public event Action OnConnectedToServerEvent;
    public event Action OnDisconnectedFromServerEvent;
    public event Action<ShutdownReason> OnShutdownEvent;

    public NetworkRunner CurrentRunner => currentRunner;
    public bool IsConnected => currentRunner != null && currentRunner.IsRunning;

    protected override void Awake()
    {
        base.Awake();

        // 自动查找输入管理器
        if (inputManager == null)
        {
            inputManager = FindFirstObjectByType<NetworkInputManager>();
        }
    }

    /// <summary>
    /// 创建房间 (Host模式)
    /// </summary>
    public Task<bool> CreateRoom(string roomName, int maxPlayers = 4)
    {
        return StartSession(GameMode.Host, roomName, maxPlayers);
    }

    /// <summary>
    /// 加入房间 (Client模式)
    /// </summary>
    public Task<bool> JoinRoom(string roomName)
    {
        return StartSession(GameMode.Client, roomName);
    }

    /// <summary>
    /// 快速匹配 (AutoHostOrClient模式)
    /// </summary>
    public Task<bool> QuickMatch()
    {
        return StartSession(GameMode.AutoHostOrClient);
    }

    /// <summary>
    /// 启动网络会话的通用方法
    /// </summary>
    private async Task<bool> StartSession(GameMode mode, string sessionName = null, int maxPlayers = 0)
    {
        if (currentRunner != null)
        {
            Debug.LogWarning($"NetworkManager: Session already active, cannot start new session with mode {mode}.");
            return false;
        }

        string label = sessionName ?? mode.ToString();
        Debug.Log($"NetworkManager: Starting session '{label}' (mode={mode})...");

        try
        {
            currentRunner = Instantiate(networkRunnerPrefab);
            currentRunner.AddCallbacks(this);

            var sceneManager = currentRunner.gameObject.AddComponent<NetworkSceneManagerDefault>();

            var startGameArgs = new StartGameArgs
            {
                GameMode = mode,
                SceneManager = sceneManager
            };

            if (sessionName != null)
            {
                startGameArgs.SessionName = sessionName;
            }

            if (maxPlayers > 0)
            {
                startGameArgs.PlayerCount = maxPlayers;
            }

            StartGameResult result = await currentRunner.StartGame(startGameArgs);

            if (result.Ok)
            {
                currentSessionName = sessionName;
                Debug.Log($"NetworkManager: Session '{label}' started successfully.");
                return true;
            }
            else
            {
                Debug.LogError($"NetworkManager: Failed to start session '{label}': {result.ShutdownReason}");
                Destroy(currentRunner.gameObject);
                currentRunner = null;
                return false;
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"NetworkManager: Exception starting session '{label}': {e.Message}");
            if (currentRunner != null)
            {
                Destroy(currentRunner.gameObject);
                currentRunner = null;
            }
            return false;
        }
    }

    /// <summary>
    /// 断开连接并清理Runner引用
    /// </summary>
    public void Disconnect()
    {
        if (currentRunner != null)
        {
            Debug.Log("NetworkManager: Disconnecting...");
            currentRunner.Shutdown();
            // Runner的销毁和currentRunner置null由OnShutdown回调处理
        }
    }

    // INetworkRunnerCallbacks 实现
    public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
    {
        Debug.Log($"NetworkManager: Player {player} joined.");
        OnPlayerJoinedEvent?.Invoke(player);

        // 在 Host/Server 上为玩家生成坦克
        if (runner.IsServer && tankPrefab != null)
        {
            Vector3 spawnPos = GetSpawnPosition(player);
            Quaternion spawnRot = Quaternion.identity;

            NetworkObject tankInstance = runner.Spawn(tankPrefab, spawnPos, spawnRot, player);

            if (tankInstance != null)
            {
                Debug.Log($"NetworkManager: Tank spawned for player {player} at {spawnPos}");
            }
            else
            {
                Debug.LogError($"NetworkManager: Failed to spawn tank for player {player}");
            }
        }
    }

    /// <summary>
    /// 获取生成位置
    /// </summary>
    private Vector3 GetSpawnPosition(PlayerRef player)
    {
        if (spawnPoints != null && spawnPoints.Length > 0)
        {
            int index = player.RawEncoded % spawnPoints.Length;
            return spawnPoints[index].position;
        }
        else
        {
            // 默认：围绕原点分布
            float angle = player.RawEncoded * 90f;
            float radius = 10f;
            return new Vector3(
                Mathf.Cos(angle * Mathf.Deg2Rad) * radius,
                1f,
                Mathf.Sin(angle * Mathf.Deg2Rad) * radius
            );
        }
    }

    public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
    {
        Debug.Log($"NetworkManager: Player {player} left.");
        OnPlayerLeftEvent?.Invoke(player);

        // 销毁该玩家的坦克
        if (runner.IsServer)
        {
            foreach (var networkObject in runner.GetAllNetworkObjects())
            {
                if (networkObject.InputAuthority == player)
                {
                    runner.Despawn(networkObject);
                    Debug.Log($"NetworkManager: Despawned tank for player {player}");
                }
            }
        }
    }

    public void OnConnectedToServer(NetworkRunner runner)
    {
        Debug.Log("NetworkManager: Connected to server.");
        OnConnectedToServerEvent?.Invoke();
    }

    public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason)
    {
        Debug.Log($"NetworkManager: Disconnected from server: {reason}");
        OnDisconnectedFromServerEvent?.Invoke();
    }

    public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
    {
        Debug.Log($"NetworkManager: Shutdown: {shutdownReason}");
        OnShutdownEvent?.Invoke(shutdownReason);

        if (currentRunner != null)
        {
            Destroy(currentRunner.gameObject);
            currentRunner = null;
        }
    }

    public void OnInput(NetworkRunner runner, NetworkInput input)
    {
        // 直接收集本地玩家输入（不依赖 NetworkInputManager 的 BeforeUpdate）
        TankNetworkInput tankInput = CollectInput();
        input.Set(tankInput);
    }

    /// <summary>
    /// 收集本地输入
    /// </summary>
    private TankNetworkInput CollectInput()
    {
        // 如果有 inputManager，使用它的输入
        if (inputManager != null)
        {
            return inputManager.GetNetworkInput();
        }

        // 否则返回空输入
        return default;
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
