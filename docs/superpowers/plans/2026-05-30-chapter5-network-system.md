# Chapter 5: Network System Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implement the complete network system layer for TankDemo using Photon Fusion 2.0.12, enabling multiplayer session management, networked input collection, and game event callbacks.

**Architecture:** Adapter pattern — keep existing MonoBehaviours (TankMovement, TankTurrent, TankFire, TankHealth) mostly unchanged. A NetworkTankAdapter (NetworkBehaviour) bridges them with Fusion's simulation lifecycle. NetworkManager handles session creation/joining. NetworkInputManager collects local input into Fusion's input system. GameNetworkCallbacks routes network events to game logic.

**Tech Stack:** Unity 6.3 LTS, Photon Fusion 2.0.12 (Shared Mode), Unity Input System 1.18.0

---

## File Structure

| File | Responsibility |
|------|----------------|
| `Assets/Project/Scripts/Core/Utilities/Singleton.cs` | Generic MonoBehaviour singleton base class |
| `Assets/Project/Scripts/Core/NetworkSystem/NetworkManager.cs` | Fusion session management (create/join/quickmatch/disconnect) |
| `Assets/Project/Scripts/Core/NetworkSystem/NetworkInputManager.cs` | Collect local input into Fusion-compatible struct |
| `Assets/Project/Scripts/Core/NetworkSystem/GameNetworkCallbacks.cs` | Route network events to game logic |
| `Assets/Project/Scripts/Core/NetworkSystem/TankNetworkInput.cs` | Define network input struct for Fusion |
| `Assets/Project/Scripts/Core/NetworkSystem/NetworkTankAdapter.cs` | Bridge existing tank components with Fusion lifecycle |
| `Assets/Project/Prefabs/NetworkRunner.prefab` | Update existing prefab with NetworkSceneManagerDefault |

---

### Task 1: Create Singleton Base Class

**Files:**
- Create: `Assets/Project/Scripts/Core/Utilities/Singleton.cs`

- [ ] **Step 1: Create the Singleton class**

```csharp
using UnityEngine;

/// <summary>
/// MonoBehaviour单例基类
/// </summary>
public abstract class Singleton<T> : MonoBehaviour where T : MonoBehaviour
{
    private static T instance;
    private static readonly object lockObj = new object();
    private static bool applicationIsQuitting = false;

    public static T Instance
    {
        get
        {
            if (applicationIsQuitting)
            {
                Debug.LogWarning($"[Singleton] Instance of {typeof(T)} already destroyed on application quit.");
                return null;
            }

            lock (lockObj)
            {
                if (instance == null)
                {
                    instance = FindObjectOfType<T>();

                    if (instance == null)
                    {
                        GameObject singletonObj = new GameObject();
                        instance = singletonObj.AddComponent<T>();
                        singletonObj.name = $"[Singleton] {typeof(T)}";
                        DontDestroyOnLoad(singletonObj);
                    }
                }
                return instance;
            }
        }
    }

    protected virtual void Awake()
    {
        if (instance == null)
        {
            instance = this as T;
            DontDestroyOnLoad(gameObject);
        }
        else if (instance != this)
        {
            Destroy(gameObject);
        }
    }

    protected virtual void OnApplicationQuit()
    {
        applicationIsQuitting = true;
    }
}
```

- [ ] **Step 2: Verify compilation**

Open Unity and check the Console for compilation errors. Expected: No errors.

- [ ] **Step 3: Commit**

```bash
git add Assets/Project/Scripts/Core/Utilities/Singleton.cs
git commit -m "feat(core): add Singleton<T> base class"
```

---

### Task 2: Define Network Input Struct

**Files:**
- Create: `Assets/Project/Scripts/Core/NetworkSystem/TankNetworkInput.cs`

- [ ] **Step 1: Create the TankNetworkInput struct**

```csharp
using Fusion;
using UnityEngine;

/// <summary>
/// 坦克网络输入结构体 - 用于Fusion输入系统
/// </summary>
public struct TankNetworkInput : INetworkInput
{
    /// <summary>
    /// 移动输入 (x: 左右, z: 前后)
    /// </summary>
    public Vector2 MoveInput;

    /// <summary>
    /// 瞄准方向 (世界空间)
    /// </summary>
    public Vector3 LookDirection;

    /// <summary>
    /// 开火按钮状态
    /// </summary>
    public NetworkButtons FireButton;

    /// <summary>
    /// 开火按钮按下检测
    /// </summary>
    public NetworkButtons FireButtonDown;
}
```

- [ ] **Step 2: Verify compilation**

Open Unity and check the Console for compilation errors. Expected: No errors.

- [ ] **Step 3: Commit**

```bash
git add Assets/Project/Scripts/Core/NetworkSystem/TankNetworkInput.cs
git commit -m "feat(network): add TankNetworkInput struct"
```

---

### Task 3: Create NetworkManager

**Files:**
- Create: `Assets/Project/Scripts/Core/NetworkSystem/NetworkManager.cs`

- [ ] **Step 1: Create the NetworkManager class**

```csharp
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

    protected override void Awake()
    {
        base.Awake();

        // 自动查找输入管理器
        if (inputManager == null)
        {
            inputManager = FindObjectOfType<NetworkInputManager>();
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
    public void OnSceneLoadDone(NetworkRunner runner) { }
    public void OnSceneLoadStart(NetworkRunner runner) { }
}
```

- [ ] **Step 2: Verify compilation**

Open Unity and check the Console for compilation errors. Expected: No errors.

- [ ] **Step 3: Commit**

```bash
git add Assets/Project/Scripts/Core/NetworkSystem/NetworkManager.cs
git commit -m "feat(network): add NetworkManager with session management"
```

---

### Task 4: Create NetworkInputManager

**Files:**
- Create: `Assets/Project/Scripts/Core/NetworkSystem/NetworkInputManager.cs`

- [ ] **Step 1: Create the NetworkInputManager class**

```csharp
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 网络输入管理器 - 收集本地输入并转换为Fusion输入格式
/// </summary>
public class NetworkInputManager : SimulationBehaviour, IBeforeUpdate
{
    [Header("输入配置")]
    [SerializeField] private InputActionAsset inputActionAsset;

    private InputActionMap tankActionMap;
    private InputAction moveAction;
    private InputAction lookAction;
    private InputAction fireAction;

    private TankNetworkInput currentInput;
    private NetworkButtons previousFireButton;

    private void Awake()
    {
        if (inputActionAsset == null)
        {
            Debug.LogError("[NetworkInputManager] InputActionAsset is missing!");
            enabled = false;
            return;
        }

        tankActionMap = inputActionAsset.FindActionMap("Tank");
        if (tankActionMap == null)
        {
            Debug.LogError("[NetworkInputManager] 'Tank' action map not found!");
            enabled = false;
            return;
        }

        moveAction = tankActionMap.FindAction("Move");
        lookAction = tankActionMap.FindAction("Look");
        fireAction = tankActionMap.FindAction("Fire");
    }

    private void OnEnable()
    {
        tankActionMap?.Enable();
    }

    private void OnDisable()
    {
        tankActionMap?.Disable();
    }

    /// <summary>
    /// Fusion在每帧更新前调用此方法收集输入
    /// </summary>
    public void BeforeUpdate()
    {
        if (Runner == null || Runner.LocalPlayer == PlayerRef.None) return;

        // 收集移动输入
        Vector2 moveInput = Vector2.zero;
        if (moveAction != null)
        {
            moveInput = moveAction.ReadValue<Vector2>();
        }

        // 收集开火输入
        NetworkButtons fireButton = default;
        if (fireAction != null)
        {
            fireButton.Set(0, fireAction.IsPressed());
        }

        // 计算按下检测
        NetworkButtons fireButtonDown = fireButton ^ previousFireButton;
        previousFireButton = fireButton;

        // 收集瞄准方向（从摄像机中心射线）
        Vector3 lookDirection = Vector3.forward;
        if (Camera.main != null)
        {
            Ray ray = Camera.main.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f, 0));
            if (Physics.Raycast(ray, out RaycastHit hit, 1000f))
            {
                lookDirection = (hit.point - ray.origin).normalized;
            }
            else
            {
                lookDirection = ray.direction;
            }
        }

        currentInput = new TankNetworkInput
        {
            MoveInput = moveInput,
            LookDirection = lookDirection,
            FireButton = fireButton,
            FireButtonDown = fireButtonDown
        };
    }

    /// <summary>
    /// 获取当前输入（供Fusion OnInput回调使用）
    /// </summary>
    public TankNetworkInput GetNetworkInput()
    {
        return currentInput;
    }
}
```

- [ ] **Step 2: Verify compilation**

Open Unity and check the Console for compilation errors. Expected: No errors.

- [ ] **Step 3: Commit**

```bash
git add Assets/Project/Scripts/Core/NetworkSystem/NetworkInputManager.cs
git commit -m "feat(network): add NetworkInputManager for input collection"
```

---

### Task 5: Create GameNetworkCallbacks

**Files:**
- Create: `Assets/Project/Scripts/Core/NetworkSystem/GameNetworkCallbacks.cs`

- [ ] **Step 1: Create the GameNetworkCallbacks class**

```csharp
using Fusion;
using UnityEngine;

/// <summary>
/// 游戏网络回调 - 处理游戏特定的网络事件
/// </summary>
public class GameNetworkCallbacks : MonoBehaviour
{
    private void OnEnable()
    {
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnPlayerJoined += HandlePlayerJoined;
            NetworkManager.Instance.OnPlayerLeft += HandlePlayerLeft;
            NetworkManager.Instance.OnShutdown += HandleShutdown;
        }
    }

    private void OnDisable()
    {
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnPlayerJoined -= HandlePlayerJoined;
            NetworkManager.Instance.OnPlayerLeft -= HandlePlayerLeft;
            NetworkManager.Instance.OnShutdown -= HandleShutdown;
        }
    }

    private void HandlePlayerJoined(PlayerRef player)
    {
        Debug.Log($"GameNetworkCallbacks: Player {player} joined the game.");
        // TODO: 触发玩家加入事件，由GameManager处理
    }

    private void HandlePlayerLeft(PlayerRef player)
    {
        Debug.Log($"GameNetworkCallbacks: Player {player} left the game.");
        // TODO: 触发玩家离开事件，由GameManager处理
    }

    private void HandleShutdown(ShutdownReason reason)
    {
        Debug.Log($"GameNetworkCallbacks: Game shutdown: {reason}");
        // TODO: 返回主菜单
    }
}
```

- [ ] **Step 2: Verify compilation**

Open Unity and check the Console for compilation errors. Expected: No errors.

- [ ] **Step 3: Commit**

```bash
git add Assets/Project/Scripts/Core/NetworkSystem/GameNetworkCallbacks.cs
git commit -m "feat(network): add GameNetworkCallbacks for game events"
```

---

### Task 6: Create NetworkTankAdapter

**Files:**
- Create: `Assets/Project/Scripts/Core/NetworkSystem/NetworkTankAdapter.cs`

- [ ] **Step 1: Create the NetworkTankAdapter class**

```csharp
using Fusion;
using UnityEngine;

/// <summary>
/// 网络坦克适配器 - 桥接现有坦克组件与Fusion网络系统
/// </summary>
[RequireComponent(typeof(NetworkObject))]
[RequireComponent(typeof(TankMovement))]
[RequireComponent(typeof(TankTurrent))]
[RequireComponent(typeof(TankFire))]
[RequireComponent(typeof(TankHealth))]
public class NetworkTankAdapter : NetworkBehaviour
{
    [Header("组件引用")]
    [SerializeField] private TankMovement movement;
    [SerializeField] private TankTurrent turrent;
    [SerializeField] private TankFire fire;
    [SerializeField] private TankHealth health;

    // 网络同步的状态
    [Networked]
    public NetworkButtons FireButtonState { get; set; }

    [Networked]
    public Vector3 NetworkPosition { get; set; }

    [Networked]
    public Quaternion NetworkRotation { get; set; }

    public override void Spawned()
    {
        base.Spawned();

        // 自动获取组件引用（如果未手动设置）
        if (movement == null) movement = GetComponent<TankMovement>();
        if (turrent == null) turrent = GetComponent<TankTurrent>();
        if (fire == null) fire = GetComponent<TankFire>();
        if (health == null) health = GetComponent<TankHealth>();

        // 设置初始网络状态
        NetworkPosition = transform.position;
        NetworkRotation = transform.rotation;
    }

    /// <summary>
    /// Fusion固定更新 - 在模拟模式下运行
    /// </summary>
    public override void FixedUpdateNetwork()
    {
        if (GetInput<TankNetworkInput>(out var input))
        {
            // 创建临时输入提供者
            var inputProvider = new NetworkInputProvider(input);

            // 处理移动
            if (movement != null)
            {
                movement.ProcessMovement(inputProvider);
            }

            // 处理炮塔旋转
            if (turrent != null)
            {
                turrent.ProcessTurrentRotation();
            }

            // 更新网络状态
            NetworkPosition = transform.position;
            NetworkRotation = transform.rotation;
        }
    }

    /// <summary>
    /// Fusion渲染更新 - 在所有模式下运行
    /// </summary>
    public override void Render()
    {
        // 本地玩家处理开火（只在渲染模式）
        if (Object.HasInputAuthority)
        {
            if (fire != null && GetInput<TankNetworkInput>(out var input))
            {
                var inputProvider = new NetworkInputProvider(input);
                fire.ProcessFire(inputProvider);
            }
        }
    }

    /// <summary>
    /// 简单的输入提供者实现
    /// </summary>
    private struct NetworkInputProvider : ITankinput
    {
        public float Throttle { get; }
        public float Steer { get; }
        public bool FirePressed { get; }
        public bool FireTriggered { get; }

        public NetworkInputProvider(TankNetworkInput input)
        {
            Throttle = input.MoveInput.y;
            Steer = input.MoveInput.x;
            FirePressed = input.FireButton.IsSet(0);
            FireTriggered = input.FireButtonDown.IsSet(0);
        }
    }
}
```

- [ ] **Step 2: Verify compilation**

Open Unity and check the Console for compilation errors. Expected: No errors.

- [ ] **Step 3: Commit**

```bash
git add Assets/Project/Scripts/Core/NetworkSystem/NetworkTankAdapter.cs
git commit -m "feat(network): add NetworkTankAdapter to bridge tank with Fusion"
```

---

### Task 7: Update NetworkRunner Prefab

**Files:**
- Modify: `Assets/Project/Prefabs/NetworkRunner.prefab`

- [ ] **Step 1: Open Unity Editor**

Open the TankDemo project in Unity.

- [ ] **Step 2: Select NetworkRunner prefab**

Navigate to `Assets/Project/Prefabs/NetworkRunner.prefab` in the Project window.

- [ ] **Step 3: Add NetworkSceneManagerDefault component**

1. Select the NetworkRunner prefab
2. In the Inspector, click "Add Component"
3. Search for "NetworkSceneManagerDefault"
4. Add the component

- [ ] **Step 4: Verify prefab configuration**

The NetworkRunner prefab should now have:
- `NetworkRunner` component (existing)
- `NetworkSceneManagerDefault` component (new)

- [ ] **Step 5: Apply prefab changes**

1. In the Inspector, click "Overrides" → "Apply All"
2. Verify the prefab is saved

- [ ] **Step 6: Commit**

```bash
git add Assets/Project/Prefabs/NetworkRunner.prefab
git commit -m "feat(network): update NetworkRunner prefab with scene manager"
```

---

### Task 8: Create Test Scene Setup Script

**Files:**
- Create: `Assets/Project/Scripts/Editor/NetworkTestSetup.cs`

- [ ] **Step 1: Create the test setup editor script**

```csharp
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
        if (FindObjectOfType<NetworkManager>() != null)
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
        if (FindObjectOfType<NetworkInputManager>() != null)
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
        if (FindObjectOfType<GameNetworkCallbacks>() != null)
        {
            Debug.LogWarning("GameNetworkCallbacks already exists in the scene.");
            return;
        }

        GameObject go = new GameObject("GameNetworkCallbacks");
        go.AddComponent<GameNetworkCallbacks>();
        Debug.Log("GameNetworkCallbacks created.");
    }
}
```

- [ ] **Step 2: Verify compilation**

Open Unity and check the Console for compilation errors. Expected: No errors.

- [ ] **Step 3: Test the editor menu**

1. In Unity, click `TankDemo` → `Network Test Setup`
2. Verify the window opens
3. Click "Setup All Network Components"
4. Verify three new GameObjects appear in the scene

- [ ] **Step 4: Commit**

```bash
git add Assets/Project/Scripts/Editor/NetworkTestSetup.cs
git commit -m "feat(editor): add NetworkTestSetup editor tool"
```

---

### Task 9: Integration Verification

**Files:**
- None (verification only)

- [ ] **Step 1: Open Unity project**

Open the TankDemo project in Unity.

- [ ] **Step 2: Verify all scripts compile**

Check the Console window for any compilation errors. Expected: No errors.

- [ ] **Step 3: Verify scene setup**

1. Open the test setup window: `TankDemo` → `Network Test Setup`
2. Click "Setup All Network Components"
3. Verify three GameObjects are created:
   - NetworkManager
   - NetworkInputManager
   - GameNetworkCallbacks

- [ ] **Step 4: Verify NetworkRunner prefab**

1. Navigate to `Assets/Project/Prefabs/NetworkRunner.prefab`
2. Verify it has both `NetworkRunner` and `NetworkSceneManagerDefault` components

- [ ] **Step 5: Verify Tank prefab can accept adapter**

1. Navigate to `Assets/Project/Prefabs/Tank.prefab`
2. Verify it has the required components:
   - TankMovement
   - TankTurrent
   - TankFire
   - TankHealth
3. Note: Do NOT add NetworkTankAdapter yet (that's for Chapter 6 integration)

- [ ] **Step 6: Document any issues**

If any issues are found, document them and fix before proceeding.

---

## Summary

This plan creates the complete network system infrastructure for Chapter 5:

1. **Singleton<T>** - Base class for singleton pattern
2. **TankNetworkInput** - Network input struct for Fusion
3. **NetworkManager** - Session management (create/join/quickmatch)
4. **NetworkInputManager** - Local input collection
5. **GameNetworkCallbacks** - Game event routing
6. **NetworkTankAdapter** - Bridge between existing tank and Fusion
7. **NetworkRunner prefab update** - Add scene manager
8. **Editor test setup** - Quick setup tool for testing

The architecture uses the adapter pattern to keep existing gameplay scripts mostly unchanged while enabling Fusion networking.
