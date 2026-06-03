# 网络层重新设计规格文档

> **目标**：重新设计 TankDemo 的 Mirror 网络层，解决炮塔旋转同步问题，实现混合同步架构。

**创建日期**：2026-06-03

---

## 1. 架构概览

### 核心原则

- **本地玩家**：立即执行所有操作（客户端预测）
- **远程玩家**：通过 SyncVar 插值同步
- **离散事件**：Command → 服务器验证 → ClientRpc 广播

### 组件结构

```
NetworkTankAdapter_Mirror (NetworkBehaviour)
├── 管理输入（本地玩家）
├── 同步状态（SyncVar）
├── 处理命令（Command/RPC）
└── 协调坦克组件
```

### 数据流向

```
本地玩家：
  Input → ProcessInput() → 立即执行 + CmdSyncState()

远程玩家：
  SyncVar 变更 → OnValueChanged 回调 → 插值执行
```

---

## 2. 同步策略

### SyncVar 状态同步（高频、持续变化）

| 变量 | 类型 | 说明 |
|------|------|------|
| `syncPosition` | Vector3 | 坦克位置 |
| `syncRotation` | Quaternion | 坦克朝向 |
| `syncTurretYaw` | float | 炮塔水平旋转（Y轴） |
| `syncGunPitch` | float | 炮管俯仰角（X轴） |
| `syncThrottle` | float | 油门输入 |
| `syncSteer` | float | 转向输入 |
| `syncHealth` | float | 当前血量 |
| `syncAlive` | bool | 存活状态 |

### Command 命令（客户端 → 服务器）

| 命令 | 用途 |
|------|------|
| `CmdSyncTransform(Vector3 pos, Quaternion rot)` | 同步位置和朝向 |
| `CmdSyncTurret(float yaw, float pitch)` | 同步炮塔旋转 |
| `CmdSyncInput(float throttle, float steer)` | 同步输入值 |
| `CmdFire()` | 请求开火 |
| `CmdTakeDamage(float damage)` | 请求受伤（服务器计算） |

### ClientRpc 广播（服务器 → 所有客户端）

| RPC | 用途 |
|-----|------|
| `RpcFireEffect()` | 播放开火特效 |
| `RpcHitEffect(Vector3 pos)` | 播放命中特效 |
| `RpcDeathEffect()` | 播放死亡特效 |

### 同步频率

- 位置/旋转：每 0.05 秒（20次/秒）
- 炮塔旋转：每 0.05 秒（20次/秒）
- 血量：仅变化时同步

---

## 3. 输入处理

### 输入流程

```
本地玩家：
  Input System → ReadInput() → ProcessInput() → 立即执行
                                      ↓
                              CmdSyncInput() + CmdSyncTurret()

远程玩家：
  不处理输入，只接收 SyncVar 更新
```

### 输入数据结构

```csharp
public struct SimpleInput : ITankinput
{
    public float Throttle;      // 前后移动
    public float Steer;         // 左右转向
    public bool FirePressed;    // 开火按住
    public bool FireTriggered;  // 开火按下瞬间
}
```

### 本地玩家 Update 流程

```csharp
void Update()
{
    if (!isLocalPlayer) return;
    
    // 1. 读取输入
    var input = ReadInput();
    
    // 2. 立即执行（客户端预测）
    movement.ProcessMovement(input);
    RotateTurretToAimPoint(aimPoint);
    
    // 3. 定期同步到服务器
    if (Time.time - lastSyncTime >= syncInterval)
    {
        CmdSyncInput(input.Throttle, input.Steer);
        CmdSyncTurret(turrentBody.localEulerAngles.y, gunBody.localEulerAngles.x);
        lastSyncTime = Time.time;
    }
}
```

### 远程玩家 Update 流程

```csharp
void Update()
{
    if (isLocalPlayer) return;
    
    // 使用同步的输入，调用相同的移动逻辑
    var input = new SimpleInput(syncThrottle, syncSteer, false, false);
    movement.ProcessMovement(input);
    
    // 插值炮塔旋转
    Quaternion targetTurretRot = Quaternion.Euler(0, syncTurretYaw, 0);
    turrentBody.localRotation = Quaternion.Slerp(
        turrentBody.localRotation, 
        targetTurretRot, 
        Time.deltaTime * turretLerpSpeed
    );
    
    Quaternion targetGunRot = Quaternion.Euler(syncGunPitch, 0, 0);
    gunBody.localRotation = Quaternion.Slerp(
        gunBody.localRotation, 
        targetGunRot, 
        Time.deltaTime * turretLerpSpeed
    );
}
```

---

## 4. 炮塔同步（核心问题解决方案）

### 问题根源

- 炮塔旋转发生在子对象（`turrentBody`、`gunBody`）
- `NetworkTransformHybrid` 只同步根对象
- `TankTurrent` 依赖 `TankCamera` 获取射线，导致多人游戏混乱

### 解决方案：解耦瞄准系统

将瞄准逻辑从 `TankTurrent` 移到 `NetworkTankAdapter_Mirror`：

```csharp
[Header("瞄准设置")]
[SerializeField] private float rayDistance = 1000f;

private Vector3 aimPoint;

void Update()
{
    if (!isLocalPlayer) return;
    
    // 本地玩家：计算瞄准点
    Ray ray = GetCameraRay();
    aimPoint = Physics.Raycast(ray, out RaycastHit hit, rayDistance) 
        ? hit.point 
        : ray.origin + ray.direction * rayDistance;
    
    // 本地玩家：立即旋转炮塔到瞄准点
    RotateTurretToAimPoint(aimPoint);
    
    // 同步炮塔旋转到服务器
    if (Time.time - lastSyncTime >= syncInterval)
    {
        CmdSyncTurret(turrentBody.localEulerAngles.y, gunBody.localEulerAngles.x);
        lastSyncTime = Time.time;
    }
}

Ray GetCameraRay()
{
    Camera cam = Camera.main;
    if (cam != null)
    {
        return cam.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f, 0));
    }
    return new Ray(transform.position, transform.forward);
}

void RotateTurretToAimPoint(Vector3 targetPoint)
{
    if (turrentBody == null || gunBody == null) return;
    
    // 炮塔水平旋转
    Vector3 dir = targetPoint - turrentBody.position;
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
    Vector3 gunDir = targetPoint - gunBody.position;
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
```

### 远程玩家炮塔同步

```csharp
void Update()
{
    if (isLocalPlayer) return;
    
    // 远程玩家：插值到同步的炮塔旋转
    Quaternion targetTurretRot = Quaternion.Euler(0, syncTurretYaw, 0);
    turrentBody.localRotation = Quaternion.Slerp(
        turrentBody.localRotation, 
        targetTurretRot, 
        Time.deltaTime * turretLerpSpeed
    );
    
    Quaternion targetGunRot = Quaternion.Euler(syncGunPitch, 0, 0);
    gunBody.localRotation = Quaternion.Slerp(
        gunBody.localRotation, 
        targetGunRot, 
        Time.deltaTime * turretLerpSpeed
    );
}
```

### 关键保障

- 不依赖 TankCamera 组件，直接用 Camera.main 获取射线
- 本地立即响应，炮塔立即转向瞄准点
- 只同步最终旋转值，不同步瞄准点
- 每个客户端独立计算各自的瞄准点

---

## 5. 移动同步

### 移动同步策略

同步输入值，而非位置，确保远程玩家移动逻辑与本地完全一致：

```
本地玩家：
  Input → ProcessInput() → 立即执行 + CmdSyncInput(throttle, steer)

远程玩家：
  接收输入 → 使用相同的 TankMovement.ProcessMovement() → 物理驱动
```

### 本地玩家移动

```csharp
// Rigidbody 物理移动（FixedUpdate）
movement.ProcessMovement(input);

// 定期同步输入（Update）
if (Time.time - lastSyncTime >= syncInterval)
{
    CmdSyncInput(input.Throttle, input.Steer);
    lastSyncTime = Time.time;
}
```

### 远程玩家移动

```csharp
void Update()
{
    if (isLocalPlayer) return;
    
    // 使用同步的输入，调用相同的移动逻辑
    var input = new SimpleInput(syncThrottle, syncSteer, false, false);
    movement.ProcessMovement(input);
}
```

### 插值参数

| 参数 | 默认值 | 说明 |
|------|--------|------|
| `positionLerpSpeed` | 10f | 位置插值速度 |
| `rotationLerpSpeed` | 10f | 旋转插值速度 |
| `turretLerpSpeed` | 10f | 炮塔插值速度 |
| `syncInterval` | 0.05f | 同步间隔（秒） |

---

## 6. 战斗同步

### 开火同步流程

```
本地玩家：
  检测开火输入 → 立即执行 ProcessFire() → CmdFire()

服务器：
  验证冷却时间 → 生成弹丸 → RpcFireEffect()

所有客户端：
  播放开火特效（音效、粒子）
```

### 开火代码实现

```csharp
// 本地玩家
void Update()
{
    if (!isLocalPlayer) return;
    
    var input = ReadInput();
    
    // 立即执行开火（客户端预测）
    if (input.FireTriggered && fire.CanFire())
    {
        fire.ProcessFire(input);
        CmdFire();
    }
}

// 服务器验证
[Command]
void CmdFire()
{
    // 服务器检查冷却
    if (Time.time - lastFireTime < config.fireCooldown) return;
    lastFireTime = Time.time;
    
    // 生成弹丸（服务器权威）
    var projectile = Instantiate(projectilePrefab, firePoint.position, firePoint.rotation);
    NetworkServer.Spawn(projectile);
    
    // 广播特效
    RpcFireEffect();
}

// 所有客户端播放特效
[ClientRpc]
void RpcFireEffect()
{
    // 播放枪口火焰、音效
}
```

### 伤害同步流程

```
弹丸命中 → 服务器计算伤害 → 更新 SyncVar → 客户端响应
```

### 伤害代码实现

```csharp
// 弹丸脚本（服务器端）
void OnTriggerEnter(Collider other)
{
    if (!isServer) return;
    
    var target = other.GetComponentInParent<NetworkTankAdapter_Mirror>();
    if (target != null)
    {
        // 服务器计算伤害（含装甲减伤）
        float damage = CalculateDamage();
        target.TakeDamage(damage);
    }
}

// 受伤处理（服务器端）
public void TakeDamage(float damage)
{
    if (!isServer) return;
    
    // 装甲减伤公式
    float actualDamage = damage * (100f / (100f + armor));
    syncHealth -= actualDamage;
    
    if (syncHealth <= 0)
    {
        syncHealth = 0;
        syncAlive = false;
        RpcDeathEffect();
    }
    else
    {
        RpcHitEffect();
    }
}
```

### 血量同步

```csharp
[SyncVar(hook = nameof(OnHealthChanged))]
private float syncHealth = 100f;

void OnHealthChanged(float oldHealth, float newHealth)
{
    // 更新 UI 血条
    if (healthBar != null)
    {
        healthBar.value = newHealth / maxHealth;
    }
}
```

---

## 7. 摄像机追随方案

### 问题

每个客户端的摄像机必须只追随本地玩家的坦克，不能追随远程玩家的坦克。

### TankCamera 实现

```csharp
using Mirror;
using UnityEngine;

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
    private bool isFollowing = false;
    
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
        isFollowing = false;
    }
    
    void LateUpdate()
    {
        if (target == null)
        {
            FindLocalPlayer();
            return;
        }
        
        FollowTarget();
    }
    
    void FindLocalPlayer()
    {
        // 通过 NetworkTankAdapter_Mirror 查找本地玩家
        var adapters = FindObjectsOfType<NetworkTankAdapter_Mirror>();
        foreach (var adapter in adapters)
        {
            if (adapter.isLocalPlayer)
            {
                target = adapter.transform;
                isFollowing = true;
                Debug.Log($"[TankCamera] 找到本地玩家: {adapter.name}");
                return;
            }
        }
        
        // 单机模式
        if (NetworkManager.singleton == null)
        {
            var tankController = FindObjectOfType<TankController>();
            if (tankController != null)
            {
                target = tankController.transform;
                isFollowing = true;
            }
        }
    }
    
    void FollowTarget()
    {
        Vector3 desiredPosition = target.position + target.TransformDirection(offset);
        Vector3 smoothedPosition = Vector3.Lerp(
            transform.position, 
            desiredPosition, 
            smoothSpeed * Time.deltaTime
        );
        transform.position = smoothedPosition;
        
        Vector3 lookDirection = target.position - transform.position;
        if (lookDirection.magnitude > 0.1f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(lookDirection);
            transform.rotation = Quaternion.Slerp(
                transform.rotation, 
                targetRotation, 
                rotationSpeed * Time.deltaTime
            );
        }
    }
    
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
    
    public Vector3 GetAimPoint()
    {
        Ray ray = GetCenterRay();
        if (Physics.Raycast(ray, out RaycastHit hit, rayDistance))
        {
            return hit.point;
        }
        return ray.origin + ray.direction * rayDistance;
    }
    
    public void ResetTarget()
    {
        target = null;
        isFollowing = false;
    }
}
```

### 关键保障

- `isLocalPlayer` 检查：只追随标记为本地玩家的坦克
- 持续寻找：如果目标丢失，每帧重新寻找
- 单机兼容：自动检测单机模式
- 摄像机场景放置：不要放在坦克预制体上

---

## 8. 预制体结构

### Tank_Network 预制体层级

```
Tank_Network (Root)
├── NetworkIdentity
├── NetworkTankAdapter_Mirror
│   ├── Movement: TankMovement
│   ├── Turrent: TankTurrent
│   ├── Fire: TankFire
│   ├── Health: TankHealth
│   ├── TurretBody: Turret (Transform)
│   ├── GunBody: Gun (Transform)
│   └── InputActionAsset: InputSystem_Actions
├── TankMovement
├── TankTurrent (禁用，由适配器接管)
├── TankFire
├── TankHealth
└── Rigidbody
```

### NetworkTankAdapter_Mirror 完整配置

```csharp
[RequireComponent(typeof(NetworkIdentity))]
[RequireComponent(typeof(TankMovement))]
[RequireComponent(typeof(TankFire))]
[RequireComponent(typeof(TankHealth))]
public class NetworkTankAdapter_Mirror : NetworkBehaviour
{
    [Header("坦克组件")]
    [SerializeField] private TankMovement movement;
    [SerializeField] private TankFire fire;
    [SerializeField] private TankHealth health;
    
    [Header("炮塔引用")]
    [SerializeField] private Transform turrentBody;
    [SerializeField] private Transform gunBody;
    
    [Header("炮塔参数")]
    [SerializeField] private float turrentRotateSpeed = 120f;
    [SerializeField] private float gunRotateSpeed = 30f;
    [SerializeField] private float minPitch = -30f;
    [SerializeField] private float maxPitch = 0f;
    
    [Header("瞄准设置")]
    [SerializeField] private float rayDistance = 1000f;
    
    [Header("输入配置")]
    [SerializeField] private InputActionAsset inputActionAsset;
    
    [Header("同步设置")]
    [SerializeField] private float syncInterval = 0.05f;
    [SerializeField] private float positionLerpSpeed = 10f;
    [SerializeField] private float rotationLerpSpeed = 10f;
    [SerializeField] private float turretLerpSpeed = 10f;
}
```

### 场景配置

```
场景层级
├── Camera (挂载 TankCamera)
├── NetworkManager
│   ├── TankNetworkManager
│   └── KcpTransport
├── DebugUI
│   └── NetworkDebugUI_Mirror
├── Ground
└── SpawnPoints
    ├── SpawnPoint1
    └── SpawnPoint2
```

### 关键设置

| 组件 | 设置 | 说明 |
|------|------|------|
| TankNetworkManager | Player Prefab: Tank_Network | 联机模式预制体 |
| TankCamera | 跟随速度: 5, 旋转速度: 3 | 摄像机跟随参数 |
| NetworkIdentity | Local Player Authority: ✓ | 本地玩家控制权 |

---

## 9. 错误处理与边界情况

### 网络断线处理

```csharp
public override void OnStopClient()
{
    base.OnStopClient();
    
    if (isLocalPlayer)
    {
        var camera = FindObjectOfType<TankCamera>();
        if (camera != null)
        {
            camera.ResetTarget();
        }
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
```

### 重生处理

```csharp
public void Respawn()
{
    if (!isServer) return;
    
    syncHealth = maxHealth;
    syncAlive = true;
    
    var spawnPoints = FindObjectsOfType<NetworkStartPosition>();
    if (spawnPoints.Length > 0)
    {
        var spawn = spawnPoints[Random.Range(0, spawnPoints.Length)];
        RpcRespawn(spawn.position, spawn.rotation);
    }
}

[ClientRpc]
void RpcRespawn(Vector3 position, Quaternion rotation)
{
    transform.position = position;
    transform.rotation = rotation;
    
    if (isLocalPlayer)
    {
        var camera = FindObjectOfType<TankCamera>();
        if (camera != null)
        {
            camera.ResetTarget();
        }
    }
}
```

### 输入丢失处理

```csharp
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
    
    return new SimpleInput(
        throttle: moveInput.y,
        steer: moveInput.x,
        firePressed: fireAction.IsPressed(),
        fireTriggered: fireAction.WasPressedThisFrame()
    );
}
```

### 性能优化

```csharp
private Vector3 lastSyncedPosition;
private Quaternion lastSyncedRotation;
private float lastSyncTime;

void Update()
{
    if (!isLocalPlayer) return;
    
    bool positionChanged = Vector3.Distance(transform.position, lastSyncedPosition) > 0.01f;
    bool rotationChanged = Quaternion.Angle(transform.rotation, lastSyncedRotation) > 0.1f;
    bool timeToSync = Time.time - lastSyncTime >= syncInterval;
    
    if ((positionChanged || rotationChanged) && timeToSync)
    {
        CmdSyncTransform(transform.position, transform.rotation);
        lastSyncedPosition = transform.position;
        lastSyncedRotation = transform.rotation;
        lastSyncTime = Time.time;
    }
}
```

---

## 10. 实施计划

### 文件清单

| 文件 | 操作 | 说明 |
|------|------|------|
| `NetworkTankAdapter_Mirror.cs` | 重写 | 核心网络适配器 |
| `TankCamera.cs` | 修改 | 支持网络模式 |
| `TankTurrent.cs` | 保持 | 本地逻辑不变 |
| `TankMovement.cs` | 保持 | 本地逻辑不变 |
| `TankFire.cs` | 保持 | 本地逻辑不变 |
| `Tank_Network.prefab` | 重配 | 更新组件配置 |

### 实施步骤

1. **重写 NetworkTankAdapter_Mirror** - 实现混合同步架构
2. **修改 TankCamera** - 支持网络模式自动寻找本地玩家
3. **配置 Tank_Network 预制体** - 挂载新组件
4. **测试单机模式** - 验证基础功能
5. **测试联机模式** - 验证同步效果
6. **调整参数** - 根据测试结果优化

### 预期效果

- ✅ Host 炮塔准确跟随摄像机射线
- ✅ Client 炮塔旋转同步到 Host
- ✅ Host 炮塔旋转同步到 Client
- ✅ 移动逻辑本地/远程一致
- ✅ 摄像机各自追随各自的坦克

---

## 附录：关键参数参考

| 参数 | 默认值 | 说明 |
|------|--------|------|
| `turrentRotateSpeed` | 120f | 炮塔旋转速度 |
| `gunRotateSpeed` | 30f | 炮管俯仰速度 |
| `minPitch` | -30f | 炮管最小俯仰角 |
| `maxPitch` | 0f | 炮管最大俯仰角 |
| `rayDistance` | 1000f | 瞄准射线距离 |
| `syncInterval` | 0.05f | 同步间隔（秒） |
| `positionLerpSpeed` | 10f | 位置插值速度 |
| `rotationLerpSpeed` | 10f | 旋转插值速度 |
| `turretLerpSpeed` | 10f | 炮塔插值速度 |
| `smoothSpeed` | 5f | 摄像机跟随速度 |
| `rotationSpeed` | 3f | 摄像机旋转速度 |
