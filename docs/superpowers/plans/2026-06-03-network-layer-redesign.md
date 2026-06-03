# Network Layer Redesign Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 重新设计 TankDemo 的 Mirror 网络层，解决炮塔旋转同步问题，实现混合同步架构。

**Architecture:** 使用 SyncVar 同步状态（位置、旋转、炮塔、血量），Command/RPC 处理离散事件（开火、受伤）。本地玩家立即执行操作（客户端预测），远程玩家通过 SyncVar 插值同步。

**Tech Stack:** Unity 6.3 LTS, Mirror (最新稳定版), Unity Input System 1.18.0

---

## 文件结构

| 文件 | 操作 | 说明 |
|------|------|------|
| `Assets/Project/Scripts/Core/NetworkSystem/NetworkTankAdapter_Mirror.cs` | 重写 | 核心网络适配器 |
| `Assets/Project/Scripts/GamePlay/Tank/TankCamera.cs` | 修改 | 支持网络模式 |
| `Assets/Project/Scripts/Core/NetworkSystem/SimpleInput.cs` | 保持 | 输入数据结构 |
| `Assets/Project/Scripts/Core/NetworkSystem/TankNetworkManager.cs` | 保持 | 网络管理器 |
| `Assets/Project/Prefabs/Tank_Network.prefab` | 重配 | 更新组件配置 |

---

### Task 1: 重写 NetworkTankAdapter_Mirror - 核心框架

**Files:**
- 重写: `Assets/Project/Scripts/Core/NetworkSystem/NetworkTankAdapter_Mirror.cs`

- [ ] **Step 1: 备份现有文件**

```bash
cp Assets/Project/Scripts/Core/NetworkSystem/NetworkTankAdapter_Mirror.cs Assets/Project/Scripts/Core/NetworkSystem/NetworkTankAdapter_Mirror.cs.bak
```

- [ ] **Step 2: 重写 NetworkTankAdapter_Mirror 核心框架**

```csharp
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Mirror网络坦克适配器 - 混合同步架构
/// 职责：管理输入、同步状态、处理命令
/// </summary>
[RequireComponent(typeof(NetworkIdentity))]
[RequireComponent(typeof(TankMovement))]
[RequireComponent(typeof(TankFire))]
[RequireComponent(typeof(TankHealth))]
public class NetworkTankAdapter_Mirror : NetworkBehaviour
{
    #region 组件引用

    [Header("坦克组件")]
    [SerializeField] private TankMovement movement;
    [SerializeField] private TankFire fire;
    [SerializeField] private TankHealth health;

    [Header("炮塔引用")]
    [SerializeField] private Transform turrentBody;
    [SerializeField] private Transform gunBody;

    #endregion

    #region 炮塔参数

    [Header("炮塔参数")]
    [SerializeField] private float turrentRotateSpeed = 120f;
    [SerializeField] private float gunRotateSpeed = 30f;
    [SerializeField] private float minPitch = -30f;
    [SerializeField] private float maxPitch = 0f;

    [Header("瞄准设置")]
    [SerializeField] private float rayDistance = 1000f;

    #endregion

    #region 输入配置

    [Header("输入配置")]
    [SerializeField] private InputActionAsset inputActionAsset;

    #endregion

    #region 同步设置

    [Header("同步设置")]
    [SerializeField] private float syncInterval = 0.05f;
    [SerializeField] private float turretLerpSpeed = 10f;

    #endregion

    #region 网络同步变量

    [SyncVar]
    private Vector3 syncPosition;

    [SyncVar]
    private Quaternion syncRotation;

    [SyncVar]
    private float syncTurretYaw;

    [SyncVar]
    private float syncGunPitch;

    [SyncVar]
    private float syncThrottle;

    [SyncVar]
    private float syncSteer;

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

    private float throttleVelocity;
    private float steerVelocity;
    private float currentThrottle;
    private float currentSteer;

    private float lastSyncTime;
    private Vector3 aimPoint;

    #endregion

    #region 生命周期

    private void Awake()
    {
        SetupInputSystem();
    }

    private void Start()
    {
        Debug.Log($"[NetworkTankAdapter] {gameObject.name} 启动 - isLocalPlayer: {isLocalPlayer}, isServer: {isServer}");

        if (NetworkManager.singleton == null) return;

        if (isLocalPlayer)
        {
            DisableLegacyInputSystem();
            // 注册到摄像机系统，让摄像机追随本地玩家
            TankCamera.RegisterLocalPlayer(transform);
        }

        if (health != null)
        {
            syncHealth = health.Health;
            syncAlive = health.Alive;
        }

        syncPosition = transform.position;
        syncRotation = transform.rotation;
    }

    private void Update()
    {
        if (NetworkManager.singleton == null) return;

        if (isLocalPlayer)
        {
            UpdateLocalPlayer();
        }
        else
        {
            UpdateRemotePlayer();
        }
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

    #region 本地玩家逻辑

    /// <summary>
    /// 本地玩家更新：处理输入、立即执行、同步状态
    /// </summary>
    private void UpdateLocalPlayer()
    {
        // 1. 读取输入
        var input = ReadInput();

        // 2. 立即执行移动（客户端预测）
        if (movement != null)
        {
            movement.ProcessMovement(input);
        }

        // 3. 计算瞄准点并旋转炮塔
        CalculateAimPoint();
        RotateTurretToAimPoint();

        // 4. 处理开火
        if (fire != null && input.FireTriggered)
        {
            fire.ProcessFire(input);
            CmdFire();
        }

        // 5. 定期同步到服务器
        if (Time.time - lastSyncTime >= syncInterval)
        {
            CmdSyncInput(input.Throttle, input.Steer);
            CmdSyncTurret(turrentBody.localEulerAngles.y, gunBody.localEulerAngles.x);
            CmdSyncTransform(transform.position, transform.rotation);
            lastSyncTime = Time.time;
        }
    }

    #endregion

    #region 远程玩家逻辑

    /// <summary>
    /// 远程玩家更新：使用同步数据驱动
    /// </summary>
    private void UpdateRemotePlayer()
    {
        // 使用同步的输入，调用相同的移动逻辑
        var input = new SimpleInput(syncThrottle, syncSteer, false, false);
        if (movement != null)
        {
            movement.ProcessMovement(input);
        }

        // 插值炮塔旋转
        if (turrentBody != null)
        {
            Quaternion targetTurretRot = Quaternion.Euler(0, syncTurretYaw, 0);
            turrentBody.localRotation = Quaternion.Slerp(
                turrentBody.localRotation,
                targetTurretRot,
                Time.deltaTime * turretLerpSpeed
            );
        }

        if (gunBody != null)
        {
            Quaternion targetGunRot = Quaternion.Euler(syncGunPitch, 0, 0);
            gunBody.localRotation = Quaternion.Slerp(
                gunBody.localRotation,
                targetGunRot,
                Time.deltaTime * turretLerpSpeed
            );
        }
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
        if (!isSetup)
        {
            SetupInputSystem();
            return default;
        }

        if (moveAction == null || fireAction == null)
        {
            Debug.LogWarning("[NetworkTankAdapter] 输入动作丢失，尝试重新绑定");
            SetupInputSystem();
            return default;
        }

        Vector2 moveInput = moveAction.ReadValue<Vector2>();

        currentThrottle = Mathf.SmoothDamp(currentThrottle, moveInput.y, ref throttleVelocity, 0.15f);
        currentSteer = Mathf.SmoothDamp(currentSteer, moveInput.x, ref steerVelocity, 0.1f);

        return new SimpleInput(
            throttle: currentThrottle,
            steer: currentSteer,
            firePressed: fireAction.IsPressed(),
            fireTriggered: fireAction.WasPressedThisFrame()
        );
    }

    #endregion

    #region 炮塔瞄准

    /// <summary>
    /// 计算瞄准点（不依赖 TankCamera）
    /// </summary>
    private void CalculateAimPoint()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        Ray ray = cam.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f, 0));
        aimPoint = Physics.Raycast(ray, out RaycastHit hit, rayDistance)
            ? hit.point
            : ray.origin + ray.direction * rayDistance;
    }

    /// <summary>
    /// 旋转炮塔到瞄准点
    /// </summary>
    private void RotateTurretToAimPoint()
    {
        if (turrentBody == null || gunBody == null) return;

        // 炮塔水平旋转
        Vector3 dir = aimPoint - turrentBody.position;
        dir.y = 0;
        if (dir.sqrMagnitude > 0.01f)
        {
            Quaternion targetRot = Quaternion.LookRotation(dir);
            turrentBody.rotation = Quaternion.RotateTowards(
                turrentBody.rotation,
                targetRot,
                turrentRotateSpeed * Time.deltaTime
            );
        }

        // 炮管俯仰
        Vector3 gunDir = aimPoint - gunBody.position;
        Vector3 localDir = turrentBody.InverseTransformDirection(gunDir);
        float horizontalDist = new Vector2(localDir.x, localDir.z).magnitude;
        float targetPitch = -Mathf.Atan2(localDir.y, horizontalDist) * Mathf.Rad2Deg;
        targetPitch = Mathf.Clamp(targetPitch, minPitch, maxPitch);

        gunBody.localRotation = Quaternion.RotateTowards(
            gunBody.localRotation,
            Quaternion.Euler(targetPitch, 0, 0),
            gunRotateSpeed * Time.deltaTime
        );
    }

    #endregion

    #region 网络同步方法

    /// <summary>
    /// 客户端 -> 服务器：同步输入
    /// </summary>
    [Command]
    void CmdSyncInput(float throttle, float steer)
    {
        syncThrottle = throttle;
        syncSteer = steer;
    }

    /// <summary>
    /// 客户端 -> 服务器：同步炮塔旋转
    /// </summary>
    [Command]
    void CmdSyncTurret(float yaw, float pitch)
    {
        syncTurretYaw = yaw;
        syncGunPitch = pitch;
    }

    /// <summary>
    /// 客户端 -> 服务器：同步位置
    /// </summary>
    [Command]
    void CmdSyncTransform(Vector3 position, Quaternion rotation)
    {
        syncPosition = position;
        syncRotation = rotation;
    }

    /// <summary>
    /// 客户端 -> 服务器：请求开火
    /// </summary>
    [Command]
    void CmdFire()
    {
        // 服务器验证开火（可以在这里检查冷却时间等）
        RpcFireEffect();
    }

    /// <summary>
    /// 服务器 -> 所有客户端：播放开火特效
    /// </summary>
    [ClientRpc]
    void RpcFireEffect()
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
        var tankController = GetComponent<TankController>();
        if (tankController != null)
        {
            tankController.enabled = false;
            Debug.Log("[NetworkTankAdapter] Disabled TankController");
        }

        var tankInputSystem = GetComponent<TankInputSystem>();
        if (tankInputSystem != null)
        {
            tankInputSystem.enabled = false;
            Debug.Log("[NetworkTankAdapter] Disabled TankInputSystem");
        }
    }

    #endregion

    #region 网络事件

    public override void OnStopClient()
    {
        base.OnStopClient();

        if (isLocalPlayer)
        {
            // 注销摄像机追踪
            TankCamera.UnregisterLocalPlayer();
        }
    }

    public override void OnStopServer()
    {
        base.OnStopServer();

        if (gameObject != null)
        {
            NetworkServer.Destroy(gameObject);
        }
    }

    #endregion
}
```

- [ ] **Step 3: 验证编译**

打开 Unity，检查 Console 是否有编译错误。预期：无错误。

- [ ] **Step 4: 提交**

```bash
git add Assets/Project/Scripts/Core/NetworkSystem/NetworkTankAdapter_Mirror.cs
git commit -m "feat(network): rewrite NetworkTankAdapter_Mirror with hybrid sync architecture"
```

---

### Task 2: 修改 TankCamera 支持网络模式

**Files:**
- 修改: `Assets/Project/Scripts/GamePlay/Tank/TankCamera.cs`

- [ ] **Step 1: 备份现有文件**

```bash
cp Assets/Project/Scripts/GamePlay/Tank/TankCamera.cs Assets/Project/Scripts/GamePlay/Tank/TankCamera.cs.bak
```

- [ ] **Step 2: 重写 TankCamera 支持网络模式（使用静态注册机制）**

```csharp
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 坦克摄像机 - 支持单机和联机模式
/// 使用主动注册机制追踪本地玩家，避免搜索错误
/// </summary>
public class TankCamera : MonoBehaviour
{
    [Header("跟随设置")]
    [SerializeField] private Vector3 offset = new Vector3(0, 5, -10);
    [SerializeField] private float positionSmoothSpeed = 5f;
    [SerializeField] private float rotationSmoothSpeed = 3f;

    [Header("瞄准设置")]
    [SerializeField] private float rayDistance = 1000f;

    [Header("输入组件")]
    [SerializeField] private InputActionAsset inputActionAsset;

    [Header("鼠标灵敏度")]
    [SerializeField] private float mouseSensitivityX = 0.3f;
    [SerializeField] private float mouseSensitivityY = 0.1f;

    [Header("角度限制")]
    [SerializeField] private float maxPitch = 0f;
    [SerializeField] private float minPitch = -30f;

    // 输入相关
    private InputActionMap tankMap;
    private InputAction lookAction;

    private float currentYaw;    // 水平角度
    private float currentPitch;  // 俯仰角度

    // 目标追踪 - 使用静态注册机制
    private static Transform localPlayerTarget;
    private Transform target;
    private Camera mainCamera;

    // 搜索目标计时器（仅用于单机模式）
    private const float FindTargetInterval = 0.5f;
    private float findTargetTimer;

    /// <summary>
    /// 由 NetworkTankAdapter_Mirror 调用，注册本地玩家目标
    /// </summary>
    public static void RegisterLocalPlayer(Transform playerTransform)
    {
        localPlayerTarget = playerTransform;
        Debug.Log($"[TankCamera] 注册本地玩家: {playerTransform.name}");
    }

    /// <summary>
    /// 由 NetworkTankAdapter_Mirror 调用，注销本地玩家目标
    /// </summary>
    public static void UnregisterLocalPlayer()
    {
        Debug.Log($"[TankCamera] 注销本地玩家");
        localPlayerTarget = null;
    }

    void Awake()
    {
        // 初始化输入系统
        if (inputActionAsset != null)
        {
            tankMap = inputActionAsset.FindActionMap("Tank");
            if (tankMap != null)
            {
                lookAction = tankMap.FindAction("Look");
            }
        }

        // 缓存摄像机引用
        mainCamera = GetComponent<Camera>();
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }
    }

    void LateUpdate()
    {
        // 优先使用静态注册的目标
        if (localPlayerTarget != null)
        {
            if (target != localPlayerTarget)
            {
                target = localPlayerTarget;
                Debug.Log($"[TankCamera] 切换到注册的本地玩家: {target.name}");
            }
        }
        // 如果没有注册的目标，尝试搜索（单机模式）
        else if (target == null)
        {
            findTargetTimer -= Time.deltaTime;
            if (findTargetTimer <= 0f)
            {
                FindSinglePlayerTarget();
                findTargetTimer = FindTargetInterval;
            }
            return;
        }

        // 处理鼠标输入
        HandleInput();

        // 跟随目标
        FollowTarget();
    }

    private void OnEnable()
    {
        tankMap?.Enable();
    }

    private void OnDisable()
    {
        tankMap?.Disable();
    }

    /// <summary>
    /// 处理鼠标输入
    /// </summary>
    private void HandleInput()
    {
        Vector2 lookInput;

        // 安全检验：优先使用 Input Action，否则使用鼠标直接输入
        if (lookAction != null)
        {
            lookInput = lookAction.ReadValue<Vector2>();
        }
        else if (Mouse.current != null)
        {
            lookInput = Mouse.current.delta.ReadValue();
        }
        else
        {
            return;
        }

        float mouseX = lookInput.x * mouseSensitivityX;
        float mouseY = lookInput.y * mouseSensitivityY;

        currentPitch -= mouseY;
        currentYaw += mouseX;

        currentPitch = Mathf.Clamp(currentPitch, minPitch, maxPitch);
    }

    /// <summary>
    /// 单机模式下寻找目标
    /// </summary>
    void FindSinglePlayerTarget()
    {
        // 仅在单机模式下搜索
        if (NetworkManager.singleton != null) return;

        var tankController = FindAnyObjectByType<TankController>();
        if (tankController != null)
        {
            target = tankController.transform;
            Debug.Log($"[TankCamera] 单机模式 - 跟随坦克: {tankController.name}");
        }
    }

    /// <summary>
    /// 跟随目标
    /// </summary>
    void FollowTarget()
    {
        // 根据鼠标输入计算旋转
        Quaternion rotation = Quaternion.Euler(currentPitch, currentYaw, 0);

        // 计算目标位置
        Vector3 targetPosition = target.position + rotation * offset;

        // 平滑移动
        transform.position = Vector3.Lerp(
            transform.position,
            targetPosition,
            positionSmoothSpeed * Time.deltaTime
        );

        // 平滑旋转
        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            rotation,
            rotationSmoothSpeed * Time.deltaTime
        );
    }

    /// <summary>
    /// 获取摄像机中心射线（供瞄准使用）
    /// </summary>
    public Ray GetCenterRay()
    {
        if (mainCamera != null)
        {
            return mainCamera.ScreenPointToRay(
                new Vector3(Screen.width / 2f, Screen.height / 2f, 0)
            );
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

    /// <summary>
    /// 强制重新寻找目标（用于重生等场景）
    /// </summary>
    public void ResetTarget()
    {
        target = null;
        localPlayerTarget = null;
        findTargetTimer = 0f;
    }
}
```

- [ ] **Step 3: 验证编译**

打开 Unity，检查 Console 是否有编译错误。预期：无错误。

- [ ] **Step 4: 提交**

```bash
git add Assets/Project/Scripts/GamePlay/Tank/TankCamera.cs
git commit -m "feat(camera): update TankCamera to support network mode with local player detection"
```

---

### Task 3: 配置 Tank_Network 预制体

**Files:**
- 修改: `Assets/Project/Prefabs/Tank_Network.prefab`

- [ ] **Step 1: 打开 Tank_Network 预制体**

1. 在 Project 窗口找到 `Assets/Project/Prefabs/Tank_Network.prefab`
2. 双击进入编辑模式

- [ ] **Step 2: 检查并配置组件**

确保以下组件存在并正确配置：

| 组件 | 配置 |
|------|------|
| NetworkIdentity | Local Player Authority: ✓ |
| NetworkTankAdapter_Mirror | 见下方详细配置 |
| TankMovement | 保持现有配置 |
| TankFire | 保持现有配置 |
| TankHealth | 保持现有配置 |

- [ ] **Step 3: 配置 NetworkTankAdapter_Mirror**

在 Inspector 中设置以下字段：

| 字段 | 值 |
|------|-----|
| Movement | 拖入 TankMovement 组件 |
| Fire | 拖入 TankFire 组件 |
| Health | 拖入 TankHealth 组件 |
| TurrentBody | 拖入炮塔 Transform |
| GunBody | 拖入炮管 Transform |
| InputActionAsset | 拖入 InputSystem_Actions 资产 |
| TurrentRotateSpeed | 120 |
| GunRotateSpeed | 30 |
| MinPitch | -30 |
| MaxPitch | 0 |
| RayDistance | 1000 |
| SyncInterval | 0.05 |
| TurretLerpSpeed | 10 |

- [ ] **Step 4: 禁用 TankTurrent 组件**

在 Inspector 中禁用 `TankTurrent` 组件（由 NetworkTankAdapter_Mirror 接管）。

- [ ] **Step 5: 保存预制体**

按 Ctrl+S 保存预制体。

- [ ] **Step 6: 提交**

```bash
git add Assets/Project/Prefabs/Tank_Network.prefab
git commit -m "feat(prefab): configure Tank_Network prefab with new network adapter"
```

---

### Task 4: 测试单机模式

**Files:**
- 无（测试任务）

- [ ] **Step 1: 准备测试环境**

1. 打开 Unity Editor
2. 确保场景中有 `Tank_SinglePlayer.prefab`（单机模式预制体）
3. 确保场景中的 `NetworkManager` 物体**禁用**或**删除**

- [ ] **Step 2: 测试单机模式**

1. 点击 Play
2. 测试移动（WASD 前进后退、左右转向）
3. 测试炮塔旋转（鼠标移动）
4. 测试开火（鼠标左键）

- [ ] **Step 3: 验证预期行为**

| 功能 | 预期行为 |
|------|----------|
| 移动 | 坦克可以前进/后退/转向 |
| 炮塔 | 炮塔跟随鼠标旋转 |
| 开火 | 可以开火 |
| 摄像机 | 摄像机跟随坦克 |

- [ ] **Step 4: 记录测试结果**

如果发现问题，记录并修复。

- [ ] **Step 5: 提交（如有修复）**

```bash
git add -A
git commit -m "fix: resolve single-player mode issues"
```

---

### Task 5: 测试联机模式

**Files:**
- 无（测试任务）

- [ ] **Step 1: 准备测试环境**

1. 打开 Unity Editor
2. 打开打包好的 EXE（或使用 ParrelSync 克隆）
3. 确保场景中有 `NetworkManager` 物体（挂载 TankNetworkManager）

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

测试以下功能：

| 功能 | 测试步骤 |
|------|----------|
| 移动同步 | Host 移动，观察 Client 视角 |
| 炮塔同步 | Host 旋转炮塔，观察 Client 视角 |
| 开火同步 | Host 开火，观察 Client 视角 |
| 反向测试 | 控制 Client，观察 Host 视角 |

- [ ] **Step 5: 验证预期行为**

| 功能 | 预期行为 |
|------|----------|
| 移动 | 各自控制自己的坦克，对方可见 |
| 炮塔 | 各自独立旋转，对方可见同步 |
| 开火 | 所有客户端同步显示 |
| 摄像机 | 各自追随各自的坦克 |

- [ ] **Step 6: 记录测试结果**

如果发现问题，记录并修复。

- [ ] **Step 7: 提交（如有修复）**

```bash
git add -A
git commit -m "fix: resolve multiplayer mode issues"
```

---

### Task 6: 调整参数优化体验

**Files:**
- 修改: `Assets/Project/Scripts/Core/NetworkSystem/NetworkTankAdapter_Mirror.cs`
- 修改: `Assets/Project/Scripts/GamePlay/Tank/TankCamera.cs`

- [ ] **Step 1: 根据测试结果调整参数**

根据 Task 5 的测试结果，调整以下参数：

| 参数 | 文件 | 默认值 | 调整建议 |
|------|------|--------|----------|
| `turretLerpSpeed` | NetworkTankAdapter_Mirror.cs | 10f | 如果炮塔抖动，降低到 5f |
| `syncInterval` | NetworkTankAdapter_Mirror.cs | 0.05f | 如果延迟高，降低到 0.03f |
| `smoothSpeed` | TankCamera.cs | 5f | 如果摄像机抖动，降低到 3f |
| `rotationSpeed` | TankCamera.cs | 3f | 如果摄像机旋转不平滑，降低到 2f |

- [ ] **Step 2: 测试调整后的效果**

1. 重新测试联机模式
2. 验证调整后的效果

- [ ] **Step 3: 提交**

```bash
git add Assets/Project/Scripts/Core/NetworkSystem/NetworkTankAdapter_Mirror.cs Assets/Project/Scripts/GamePlay/Tank/TankCamera.cs
git commit -m "tweak: optimize network sync parameters based on testing"
```

---

## 总结

这个计划将 TankDemo 的网络层重新设计为混合同步架构：

1. **重写 NetworkTankAdapter_Mirror** - 实现混合同步架构
2. **修改 TankCamera** - 支持网络模式，使用静态注册机制追踪本地玩家
3. **配置 Tank_Network 预制体** - 挂载新组件
4. **测试单机模式** - 验证基础功能
5. **测试联机模式** - 验证同步效果
6. **调整参数** - 根据测试结果优化

**关键优势：**

- 炮塔旋转本地立即响应，远程同步
- 移动逻辑本地/远程一致
- 摄像机使用静态注册机制，确保各自追随各自的坦克
- 解耦瞄准系统，避免 TankCamera 依赖问题

**重要修复：摄像机追踪机制**

原方案使用 `FindObjectsByType` 搜索 `isLocalPlayer`，但测试发现这会导致摄像机追随错误的玩家（后加入的玩家会被所有摄像机追随）。

**新方案：静态注册机制**
- `TankCamera.RegisterLocalPlayer(Transform)` - 由 NetworkTankAdapter_Mirror 在 Start() 中调用
- `TankCamera.UnregisterLocalPlayer()` - 由 NetworkTankAdapter_Mirror 在 OnStopClient() 中调用
- 使用静态变量 `localPlayerTarget` 存储本地玩家引用
- 不再依赖搜索，确保每个客户端的摄像机只追随自己的坦克
