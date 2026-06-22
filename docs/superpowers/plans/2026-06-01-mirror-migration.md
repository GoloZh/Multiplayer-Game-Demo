# Mirror 网络迁移实现计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 将 TankDemo 项目从 Photon Fusion 迁移到 Mirror 网络框架，保留现有游戏逻辑不变。

**Architecture:** 使用适配器模式，只替换 Core/NetworkSystem 文件夹中的网络层代码。游戏逻辑层（GamePlay/Tank）保持不变。Mirror 使用 NetworkBehaviour + SyncVar + Command/ClientRpc 实现网络同步。

**Tech Stack:** Unity 6.3 LTS, Mirror (最新稳定版), Unity Input System 1.18.0

***

## 文件结构

| 文件                                                                       | 操作  | 说明              |
| ------------------------------------------------------------------------ | --- | --------------- |
| `Assets/Project/Scripts/Core/NetworkSystem/NetworkTankAdapter_Mirror.cs` | 新建  | Mirror 网络适配器    |
| `Assets/Project/Scripts/Core/NetworkSystem/NetworkDebugUI_Mirror.cs`     | 新建  | Mirror 调试 UI    |
| `Assets/Project/Scripts/Core/NetworkSystem/TankNetworkManager.cs`        | 新建  | 自定义 NetworkManager（控制生成位置） |
| `Assets/Project/Scripts/GamePlay/Tank/TankCamera.cs`                     | 修改  | 支持网络模式，自动寻找本地玩家 |
| `Assets/Project/Prefabs/Tank_SinglePlayer.prefab`                        | 新建  | 单机模式预制体（无网络组件） |
| `Assets/Project/Prefabs/Tank_Network.prefab`                             | 新建  | 联机模式预制体（有网络组件） |
| `Assets/Scenes/SampleScene.unity`                                        | 修改  | 配置 Mirror 网络管理器 |

***

### Task 1: 安装 Mirror 并清理 Fusion

**Files:**

- 删除: `Assets/Photon/` 文件夹（Fusion SDK）
- 修改: `Packages/manifest.json`

- [ ] **Step 1: 安装 Mirror**

在 Unity 中：

1. 打开 `Window` → `Package Manager`

2. 点击左上角 "+" 按钮

3. 选择 "Add package from git URL"

4. 输入：`https://github.com/MirrorNetworking/Mirror.git`

5. 等待安装完成
- [ ] **Step 2: 删除 Fusion 文件夹**

```bash
# 在 Unity 外部执行（关闭 Unity 后）
rm -rf Assets/Photon/
```

或者在 Unity Editor 中：

1. 在 Project 窗口选择 `Assets/Photon` 文件夹

2. 右键 → Delete

3. 确认删除
- [ ] **Step 3: 删除旧的网络脚本**

删除以下文件：

- `Assets/Project/Scripts/Core/NetworkSystem/NetworkManager.cs`
- `Assets/Project/Scripts/Core/NetworkSystem/NetworkInputManager.cs`
- `Assets/Project/Scripts/Core/NetworkSystem/NetworkTankAdapter.cs`
- `Assets/Project/Scripts/Core/NetworkSystem/TankNetworkInput.cs`
- `Assets/Project/Scripts/Core/NetworkSystem/GameNetworkCallbacks.cs`
- `Assets/Project/Scripts/Core/NetworkSystem/PlayerSpawner.cs`

- [ ] **Step 4: 验证编译**

打开 Unity，检查 Console 是否有编译错误。预期：无错误。

- [ ] **Step 5: 提交**

```bash
git add -A
git commit -m "chore: remove Fusion, prepare for Mirror migration"
```

***

### Task 2: 创建 SimpleInput 结构体

**Files:**

- 创建: `Assets/Project/Scripts/Core/NetworkSystem/SimpleInput.cs`

- [ ] **Step 1: 创建 SimpleInput 结构体**

```csharp
using UnityEngine;

/// <summary>
/// 简单输入提供者 - 实现 ITankinput 接口
/// 用于将 Input System 的输入转换为坦克系统可用的格式
/// </summary>
public struct SimpleInput : ITankinput
{
    public float Throttle { get; }
    public float Steer { get; }
    public bool FirePressed { get; }
    public bool FireTriggered { get; }

    public SimpleInput(float throttle, float steer, bool firePressed, bool fireTriggered)
    {
        Throttle = throttle;
        Steer = steer;
        FirePressed = firePressed;
        FireTriggered = fireTriggered;
    }
}
```

- [ ] **Step 2: 验证编译**

打开 Unity，检查 Console 是否有编译错误。预期：无错误。

- [ ] **Step 3: 提交**

```bash
git add Assets/Project/Scripts/Core/NetworkSystem/SimpleInput.cs
git commit -m "feat(network): add SimpleInput struct implementing ITankinput"
```

***

### Task 3: 创建 NetworkTankAdapter\_Mirror

**Files:**

- 创建: `Assets/Project/Scripts/Core/NetworkSystem/NetworkTankAdapter_Mirror.cs`

- [ ] **Step 1: 创建 NetworkTankAdapter\_Mirror 类**

```csharp
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Mirror 网络坦克适配器
/// 职责：连接 Input System、坦克组件、网络同步
/// </summary>
[RequireComponent(typeof(NetworkIdentity))]
[RequireComponent(typeof(NetworkTransformHybrid))]  
[RequireComponent(typeof(TankMovement))]
[RequireComponent(typeof(TankTurrent))]
[RequireComponent(typeof(TankFire))]
[RequireComponent(typeof(TankHealth))]
public class NetworkTankAdapter_Mirror : NetworkBehaviour
{
    #region 组件引用

    [Header("坦克组件")]
    [SerializeField] private TankMovement movement;
    [SerializeField] private TankTurrent turrent;
    [SerializeField] private TankFire fire;
    [SerializeField] private TankHealth health;

    [Header("输入配置")]
    [SerializeField] private InputActionAsset inputActionAsset;

    #endregion

    #region 网络同步变量

    [Header("网络同步")]
    [SyncVar(hook = nameof(OnHealthChanged))]
    private float syncHealth = 100f;

    [SyncVar]
    private bool syncAlive = true;

    #endregion

    #region 私有变量

    private InputActionMap tankActionMap;
    private InputAction moveAction;
    private InputAction fireAction;
    private bool isSetup = false;

    #endregion

    #region 生命周期

    void Awake()
    {
        SetupInputSystem();
    }

    void Start()
    {
        // 联机模式：禁用旧的输入系统
        if (isLocalPlayer)
        {
            DisableLegacyInputSystem();
        }

        // 初始化网络同步变量
        if (health != null)
        {
            syncHealth = health.Health;
            syncAlive = health.Alive;
        }
    }

    void Update()
    {
        // 只有本地玩家处理输入
        if (!isLocalPlayer) return;

        // 读取并处理输入
        var input = ReadInput();
        ProcessInput(input);
    }

    private void OnEnable()
    {
        tankActionMap?.Enable();
    }

    private void OnDisable()
    {
        tankActionMap?.Disable();
    }

    #endregion

    #region 输入系统

    /// <summary>
    /// 初始化 Input System
    /// </summary>
    private void SetupInputSystem()
    {
        if (inputActionAsset == null)
        {
            Debug.LogError("[NetworkTankAdapter] InputActionAsset is missing!");
            return;
        }

        tankActionMap = inputActionAsset.FindActionMap("Tank");
        moveAction = tankActionMap?.FindAction("Move");
        fireAction = tankActionMap?.FindAction("Fire");

        if (moveAction != null && fireAction != null)
        {
            isSetup = true;
            Debug.Log("[NetworkTankAdapter] Input System setup complete");
        }
        else
        {
            Debug.LogError("[NetworkTankAdapter] Input actions not found!");
        }
    }

    /// <summary>
    /// 读取输入
    /// </summary>
    private SimpleInput ReadInput()
    {
        if (!isSetup) return default;

        Vector2 moveInput = moveAction.ReadValue<Vector2>();

        return new SimpleInput(
            throttle: moveInput.y,
            steer: moveInput.x,
            firePressed: fireAction.IsPressed(),
            fireTriggered: fireAction.WasPressedThisFrame()
        );
    }

    /// <summary>
    /// 处理输入
    /// </summary>
    private void ProcessInput(SimpleInput input)
    {
        // 处理移动
        if (movement != null)
        {
            movement.ProcessMovement(input);
        }

        // 处理炮塔
        if (turrent != null)
        {
            turrent.ProcessTurrentRotation();
        }

        // 处理开火
        if (fire != null && input.FireTriggered)
        {
            fire.ProcessFire(input);
            CmdFire();  // 网络同步开火
        }
    }

    #endregion

    #region 网络同步

    /// <summary>
    /// 客户端调用：开火（发送到服务器）
    /// </summary>
    [Command]
    void CmdFire()
    {
        // 服务器验证开火（可以在这里检查冷却时间等）
        RpcFire();
    }

    /// <summary>
    /// 服务器调用：所有客户端播放开火效果
    /// </summary>
    [ClientRpc]
    void RpcFire()
    {
        // 播放开火特效、音效等
        Debug.Log("Fire effect!");
    }

    /// <summary>
    /// 生命值变化回调
    /// </summary>
    void OnHealthChanged(float oldHealth, float newHealth)
    {
        // 更新 UI
        Debug.Log($"Health changed: {oldHealth} -> {newHealth}");
    }

    #endregion

    #region 模式切换

    /// <summary>
    /// 禁用旧的输入系统（联机模式）
    /// </summary>
    private void DisableLegacyInputSystem()
    {
        // 禁用 TankController
        var tankController = GetComponent<TankController>();
        if (tankController != null)
        {
            tankController.enabled = false;
            Debug.Log("[NetworkTankAdapter] Disabled TankController");
        }

        // 禁用 TankInputSystem
        var tankInput = GetComponent<TankInputSystem>();
        if (tankInput != null)
        {
            tankInput.enabled = false;
            Debug.Log("[NetworkTankAdapter] Disabled TankInputSystem");
        }
    }

    #endregion
}
```

- [ ] **Step 2: 验证编译**

打开 Unity，检查 Console 是否有编译错误。预期：无错误。

- [ ] **Step 3: 提交**

```bash
git add Assets/Project/Scripts/Core/NetworkSystem/NetworkTankAdapter_Mirror.cs
git commit -m "feat(network): add NetworkTankAdapter_Mirror with Input System support"
```

***

### Task 4: 创建 TankNetworkManager

**Files:**

- 创建: `Assets/Project/Scripts/Core/NetworkSystem/TankNetworkManager.cs`

- [ ] **Step 1: 创建 TankNetworkManager 类**

```csharp
using Mirror;
using UnityEngine;

/// <summary>
/// 自定义 NetworkManager - 控制玩家生成位置
/// 继承 Mirror 的 NetworkManager，重写玩家生成逻辑
/// </summary>
public class TankNetworkManager : NetworkManager
{
    [Header("生成设置")]
    [SerializeField] private Transform[] spawnPoints;

    /// <summary>
    /// 当服务器添加玩家时调用（重写基类方法）
    /// </summary>
    public override void OnServerAddPlayer(NetworkConnectionToClient conn)
    {
        // 选择生成位置
        Vector3 spawnPos = GetSpawnPosition(conn.connectionId);
        Quaternion spawnRot = Quaternion.identity;

        // 使用 playerPrefab 生成玩家
        GameObject player = Instantiate(playerPrefab, spawnPos, spawnRot);

        // 将生成的玩家添加到连接
        NetworkServer.AddPlayerForConnection(conn, player);

        Debug.Log($"TankNetworkManager: Player {conn.connectionId} spawned at {spawnPos}");
    }

    /// <summary>
    /// 获取生成位置
    /// </summary>
    private Vector3 GetSpawnPosition(int connectionId)
    {
        if (spawnPoints != null && spawnPoints.Length > 0)
        {
            // 使用预设的生成点
            int index = connectionId % spawnPoints.Length;
            return spawnPoints[index].position;
        }
        else
        {
            // 默认：围绕原点分布
            float angle = connectionId * 90f;
            float radius = 10f;
            return new Vector3(
                Mathf.Cos(angle * Mathf.Deg2Rad) * radius,
                1f,
                Mathf.Sin(angle * Mathf.Deg2Rad) * radius
            );
        }
    }
}
```

- [ ] **Step 2: 验证编译**

打开 Unity，检查 Console 是否有编译错误。预期：无错误。

- [ ] **Step 3: 提交**

```bash
git add Assets/Project/Scripts/Core/NetworkSystem/TankNetworkManager.cs
git commit -m "feat(network): add TankNetworkManager with custom spawn positions"
```

***

### Task 5: 创建 NetworkDebugUI\_Mirror

**Files:**

- 创建: `Assets/Project/Scripts/Debug/NetworkDebugUI_Mirror.cs`

- [ ] **Step 1: 创建 NetworkDebugUI\_Mirror 类**

```csharp
using Mirror;
using UnityEngine;

/// <summary>
/// Mirror 网络调试 UI
/// 提供创建房间、加入房间、快速匹配等功能
/// </summary>
public class NetworkDebugUI_Mirror : MonoBehaviour
{
    private string roomName = "TestRoom";
    private string statusMessage = "未连接";
    private bool showUI = true;

    // 窗口位置和大小
    private Rect windowRect = new Rect(10, 10, 250, 300);
    private int windowId = 9999;

    private NetworkManager manager;

    void Start()
    {
        manager = NetworkManager.singleton;
    }

    void OnGUI()
    {
        if (!showUI) return;
        windowRect = GUILayout.Window(windowId, windowRect, DrawWindow, "Mirror 网络调试");
    }

    void DrawWindow(int id)
    {
        GUILayout.BeginVertical();

        // 房间名称输入
        GUILayout.Label("房间名称:");
        roomName = GUILayout.TextField(roomName, 20);

        GUILayout.Space(5);

        // 连接按钮
        if (GUILayout.Button("创建房间 (Host)", GUILayout.Height(28)))
        {
            StartHost();
        }

        if (GUILayout.Button("仅启动服务器", GUILayout.Height(28)))
        {
            StartServer();
        }

        if (GUILayout.Button("加入房间 (Client)", GUILayout.Height(28)))
        {
            StartClient();
        }

        GUILayout.Space(5);

        if (GUILayout.Button("断开连接", GUILayout.Height(25)))
        {
            StopConnection();
        }

        GUILayout.Space(10);

        // 状态显示
        GUILayout.Label("状态:");
        GUILayout.Label(statusMessage, new GUIStyle(GUI.skin.label)
        {
            wordWrap = true,
            fontSize = 11
        });

        // 连接信息
        if (manager != null)
        {
            GUILayout.Label($"模式: {manager.mode}");
            if (NetworkClient.isConnected)
            {
                GUILayout.Label("已连接到服务器");
            }
            if (NetworkServer.active)
            {
                GUILayout.Label("服务器运行中");
            }
        }

        GUILayout.EndVertical();
        GUI.DragWindow();
    }

    void StartHost()
    {
        if (manager == null) return;
        statusMessage = "正在启动 Host...";
        manager.StartHost();
        statusMessage = "Host 启动成功";
    }

    void StartServer()
    {
        if (manager == null) return;
        statusMessage = "正在启动服务器...";
        manager.StartServer();
        statusMessage = "服务器启动成功";
    }

    void StartClient()
    {
        if (manager == null) return;
        statusMessage = "正在连接...";
        manager.StartClient();
        statusMessage = "已连接";
    }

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

    void Update()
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
```

- [ ] **Step 2: 验证编译**

打开 Unity，检查 Console 是否有编译错误。预期：无错误。

- [ ] **Step 3: 提交**

```bash
git add Assets/Project/Scripts/Debug/NetworkDebugUI_Mirror.cs
git commit -m "feat(debug): add NetworkDebugUI_Mirror for network testing"
```

***

### Task 6: 配置 Tank 预制体（两个版本）

**Files:**

- 修改: `Assets/Project/Prefabs/Tank.prefab` → 重命名为 `Tank_SinglePlayer.prefab`
- 创建: `Assets/Project/Prefabs/Tank_Network.prefab`

- [ ] **Step 1: 创建单机模式预制体**
1. 在 Project 窗口找到 `Assets/Project/Prefabs/Tank.prefab`
2. 复制并重命名为 `Tank_SinglePlayer.prefab`
3. 双击 `Tank_SinglePlayer.prefab` 进入编辑模式
4. 确保以下组件**启用**：
   - `TankController`
   - `TankInputSystem`
   - `TankMovement`
   - `TankTurrent`
   - `TankFire`
   - `TankHealth`
5. 确保以下组件**不存在**（如果有就删除）：
   - `NetworkIdentity`
   - `NetworkTransformHybrid`
   - `NetworkTankAdapter_Mirror`
6. 保存预制体

- [ ] **Step 2: 创建联机模式预制体**
1. 在 Project 窗口找到 `Tank_SinglePlayer.prefab`
2. 复制并重命名为 `Tank_Network.prefab`
3. 双击 `Tank_Network.prefab` 进入编辑模式
4. 添加 Mirror 组件：
   - `NetworkIdentity`
   - `NetworkTransformHybrid`（注意：不是 NetworkTransform）
5. 添加 `NetworkTankAdapter_Mirror` 组件
6. 设置 `NetworkTankAdapter_Mirror` 字段：
   - **Movement**: 拖入 TankMovement 组件
   - **Turrent**: 拖入 TankTurrent 组件
   - **Fire**: 拖入 TankFire 组件
   - **Health**: 拖入 TankHealth 组件
   - **Input Action Asset**: 拖入 InputSystem\_Actions 资产
7. 配置 `NetworkTransformHybrid`：
   - 勾选 "Sync Position" 和 "Sync Rotation"
   - 设置 "Interpolate Speed" 为 15
8. 保存预制体

- [ ] **Step 3: 验证预制体**

检查两个预制体的区别：

| 预制体 | 网络组件 | 本地输入 |
|--------|---------|---------|
| Tank_SinglePlayer | ❌ 无 | ✅ TankController + TankInputSystem |
| Tank_Network | ✅ NetworkIdentity + NetworkTransformHybrid + NetworkTankAdapter_Mirror | ❌ 联机时禁用 |

- [ ] **Step 4: 删除原 Tank.prefab（可选）**
如果不再需要原版 Tank.prefab，可以删除它。或者保留作为备份。

***

### Task 7: 配置场景

**Files:**

- 修改: `Assets/Scenes/SampleScene.unity`

- [ ] **Step 1: 删除场景中的旧网络物体**
1. 删除场景中的 `NetworkManager` 物体（如果有）

2. 删除场景中的 `PlayerSpawner` 物体（如果有）

3. 删除场景中的 `GameNetworkCallbacks` 物体（如果有）
- [ ] **Step 2: 创建 TankNetworkManager**
1. 在 Hierarchy 中创建空物体，命名为 "NetworkManager"

2. 添加 `TankNetworkManager` 组件（我们自定义的）

3. 添加 `KcpTransport` 组件（Mirror 内置传输层）

4. 设置 `TankNetworkManager` 组件：
   
   - **Player Prefab**: 拖入 `Tank_Network.prefab`（联机版本）
   
   - **Spawn Points**: 可以留空（使用默认生成位置）或添加生成点
- [ ] **Step 3: 创建调试 UI**
1. 在 Hierarchy 中创建空物体，命名为 "DebugUI"

2. 添加 `NetworkDebugUI_Mirror` 组件
- [ ] **Step 4: 保存场景**

按 Ctrl+S 保存场景

- [ ] **Step 5: 提交**

```bash
git add Assets/Scenes/SampleScene.unity
git commit -m "feat(scene): configure scene for Mirror networking"
```

***

### Task 8: 测试单机模式

**Files:**

- 无（测试任务）

- [ ] **Step 1: 测试单机模式**
1. 把 `Tank_SinglePlayer.prefab` 拖入场景（不要通过 NetworkManager 生成）
2. 确保场景中的 `NetworkManager` 物体**禁用**或**删除**
3. 点击 Play
4. 测试移动（WASD）和开火
4. 验证 TankController 和 TankInputSystem 正常工作
- [ ] **Step 2: 验证预期行为**

- 坦克可以移动（W/S 前进后退）
- 坦克可以转向（A/D 左右）
- 炮塔跟随鼠标旋转
- 可以开火

- [ ] **Step 3: 记录测试结果**

如果发现问题，记录并修复。

***

### Task 9: 测试联机模式

**Files:**

- 无（测试任务）

- [ ] **Step 1: 准备测试环境**
1. 打开 Unity Editor
2. 打开打包好的 EXE（或使用 ParrelSync 克隆）
- [ ] **Step 2: 创建房间**
1. Unity Editor 点击 Play
2. 按 Tab 显示调试 UI
3. 点击 "创建房间 (Host)"
4. 等待 Host 启动成功
- [ ] **Step 3: 加入房间**
1. EXE 点击 Play
2. 按 Tab 显示调试 UI
3. 点击 "加入房间 (Client)"
4. 等待连接成功
- [ ] **Step 4: 测试联机功能**

- 两个玩家都能看到对方的坦克
- 两个玩家都能独立控制自己的坦克
- 开火效果同步显示
- 生命值同步

- [ ] **Step 5: 验证预期行为**

| 功能  | 预期行为         |
| --- | ------------ |
| 移动  | 各自控制自己的坦克    |
| 炮塔  | 各自独立旋转       |
| 开火  | 所有客户端同步显示    |
| 生命值 | 受伤时所有客户端同步更新 |

- [ ] **Step 6: 记录测试结果**

如果发现问题，记录并修复。

***

### Task 10: 修复 Client 输入问题

**问题描述：**
- 房主可以正常移动、转向、开火
- Client 无法移动、转向、开火

**Files:**
- 修改: `Assets/Project/Scripts/Core/NetworkSystem/NetworkTankAdapter_Mirror.cs`
- 修改: `Assets/Project/Scripts/GamePlay/Tank/TankCamera.cs`

- [ ] **Step 1: 添加调试日志**

在 `NetworkTankAdapter_Mirror.cs` 的 `Start()` 方法中添加详细调试信息：

```csharp
private void Start()
{
    // 详细调试信息
    Debug.Log($"[NetworkTankAdapter] {gameObject.name} 启动");
    Debug.Log($"  - isLocalPlayer: {isLocalPlayer}");
    Debug.Log($"  - isServer: {isServer}");
    Debug.Log($"  - connectionId: {connectionToClient?.connectionId}");
    Debug.Log($"  - inputActionAsset: {inputActionAsset != null}");
    Debug.Log($"  - isSetup: {isSetup}");
    
    // 单机模式：直接返回
    if (NetworkManager.singleton == null)
    {
        return;
    }
    
    // 联机模式：禁用旧的输入系统
    if (isLocalPlayer)
    {
        DisableLegacyInputSystem();
        Debug.Log($"[NetworkTankAdapter] {gameObject.name} - 本地玩家，已禁用旧输入系统");
    }
    else
    {
        Debug.Log($"[NetworkTankAdapter] {gameObject.name} - 远程玩家，保持禁用输入");
    }
    
    // 初始化网络同步变量
    if (health != null)
    {
        syncHealth = health.Health;
        syncAlive = health.Alive;
    }
}
```

- [ ] **Step 2: 在 Update() 中添加调试**

```csharp
private void Update()
{
    // 单机模式：直接返回
    if (NetworkManager.singleton == null) return;
    
    // 联机模式：只有本地玩家处理输入
    if (!isLocalPlayer)
    {
        return;
    }
    
    // 检查输入系统是否就绪
    if (!isSetup)
    {
        Debug.LogError($"[NetworkTankAdapter] {gameObject.name} - 输入系统未就绪!");
        return;
    }
    
    // 读取并处理输入
    var input = ReadInput();
    ProcessInput(input);
}
```

- [ ] **Step 3: 修改 TankCamera 支持网络模式**

修改 `TankCamera.cs`，让它自动寻找本地玩家的坦克：

```csharp
using Mirror;
using UnityEngine;

/// <summary>
/// 坦克摄像机 - 支持单机和联机模式
/// </summary>
public class TankCamera : MonoBehaviour
{
    [Header("跟随设置")]
    [SerializeField] private Vector3 offset = new Vector3(0, 5, -10);
    [SerializeField] private float smoothSpeed = 5f;
    [SerializeField] private float rotationSpeed = 3f;
    
    [Header("瞄准设置")]
    [SerializeField] private float rayDistance = 1000f;
    
    private Transform target;
    private Camera mainCamera;
    
    void Awake()
    {
        mainCamera = GetComponent<Camera>();
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }
    }
    
    void Start()
    {
        // 寻找跟随目标
        FindTarget();
    }
    
    void LateUpdate()
    {
        // 如果没有目标，重新寻找
        if (target == null)
        {
            FindTarget();
            return;
        }
        
        // 跟随目标
        FollowTarget();
    }
    
    /// <summary>
    /// 寻找跟随目标
    /// </summary>
    void FindTarget()
    {
        // 检测是否是联机模式
        if (NetworkManager.singleton != null)
        {
            // 联机模式：寻找本地玩家的坦克
            var tanks = FindObjectsOfType<NetworkTankAdapter_Mirror>();
            foreach (var tank in tanks)
            {
                if (tank.isLocalPlayer)
                {
                    target = tank.transform;
                    Debug.Log($"[TankCamera] 联机模式 - 跟随本地玩家: {tank.name}");
                    return;
                }
            }
        }
        else
        {
            // 单机模式：寻找本地坦克
            var tankController = FindObjectOfType<TankController>();
            if (tankController != null)
            {
                target = tankController.transform;
                Debug.Log($"[TankCamera] 单机模式 - 跟随坦克: {tankController.name}");
            }
        }
    }
    
    /// <summary>
    /// 跟随目标
    /// </summary>
    void FollowTarget()
    {
        // 计算目标位置
        Vector3 desiredPosition = target.position + target.TransformDirection(offset);
        
        // 平滑移动
        Vector3 smoothedPosition = Vector3.Lerp(transform.position, desiredPosition, smoothSpeed * Time.deltaTime);
        transform.position = smoothedPosition;
        
        // 看向目标
        Vector3 lookDirection = target.position - transform.position;
        if (lookDirection.magnitude > 0.1f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(lookDirection);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
        }
    }
    
    /// <summary>
    /// 获取摄像机中心射线（供瞄准使用）
    /// </summary>
    public Ray GetCenterRay()
    {
        if (mainCamera != null)
        {
            return mainCamera.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f, 0));
        }
        return new Ray(transform.position, transform.forward);
    }
    
    /// <summary>
    /// 获取瞄准点
    /// </summary>
    public Vector3 GetAimPoint()
    {
        Ray ray = GetCenterRay();
        if (Physics.Raycast(ray, out RaycastHit hit, rayDistance))
        {
            return hit.point;
        }
        return ray.origin + ray.direction * rayDistance;
    }
}
```

- [ ] **Step 4: 测试并查看日志**

1. 房主创建房间
2. Client 加入房间
3. 查看 Console 日志
4. 根据日志判断问题：
   - 如果 `isLocalPlayer: False` → 检查 TankNetworkManager
   - 如果 `InputActionAsset is missing!` → 在 Inspector 中设置
   - 如果 `Input actions not found!` → 检查 Action Map 名称

- [ ] **Step 5: 根据日志修复问题**

根据日志输出，修复相应的问题：
- 确保 Client 的 `isLocalPlayer` 是 `True`
- 确保 `InputActionAsset` 已正确设置
- 确保 Input System 的 Action Map 名称是 "Tank"

***

## 总结

## 总结

这个计划将 TankDemo 从 Photon Fusion 迁移到 Mirror 网络框架：

1. **安装 Mirror 并清理 Fusion** - 移除旧代码
2. **创建 SimpleInput** - 实现 ITankinput 接口
3. **创建 NetworkTankAdapter\_Mirror** - 核心网络适配器
4. **创建 TankNetworkManager** - 自定义 NetworkManager（控制生成位置）
5. **创建 NetworkDebugUI\_Mirror** - 调试 UI
6. **配置 Tank 预制体（两个版本）** - 创建单机和联机两个预制体
7. **配置场景** - 设置 TankNetworkManager
8. **测试单机模式** - 验证本地功能
9. **测试联机模式** - 验证网络功能
10. **修复 Client 输入问题** - 调试并修复 Client 无法操作的问题

**关键优势：**

- 游戏逻辑层（TankMovement、TankFire 等）完全不变
- 使用相同的 ITankinput 接口
- 自动切换单机/联机模式
- 学习曲线更平缓
