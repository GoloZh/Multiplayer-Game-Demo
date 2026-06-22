# 摄像机系统重构实现计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 将 TankCamera 重构为标准子功能组件，由控制器统一调度，实现联机模式下的坦克跟随视角

**Architecture:** TankCamera 成为与 TankMovement/TankTurrent 同级的子功能组件，通过 ITankinput 接口接收鼠标输入，控制场景摄像机跟随坦克并提供瞄准点。控制器（TankNetworkController/TankController）统一分发输入给所有子组件，TankTurrent 和 TankFire 不再直接依赖 TankCamera。

**Tech Stack:** Unity 6.3 LTS, Mirror Networking, Unity Input System 1.18.0

**Spec:** `docs/superpowers/specs/2026-06-05-camera-system-redesign.md`

---

## File Structure

| 文件 | 操作 | 职责 |
|------|------|------|
| `Assets/Project/Scripts/GamePlay/Tank/TankCamera.cs` | 重写 | 摄像机跟随 + 瞄准点计算 |
| `Assets/Project/Scripts/GamePlay/Tank/Function/TankTurrent.cs` | 修改 | 接收 aimPoint 参数，去掉 TankCamera 依赖 |
| `Assets/Project/Scripts/GamePlay/Tank/Function/TankFire.cs` | 修改 | 接收 aimPoint 参数，去掉 TankCamera 依赖 |
| `Assets/Project/Scripts/GamePlay/Tank/TankNetworkController.cs` | 重写 | 统一调度所有子组件（联机） |
| `Assets/Project/Scripts/GamePlay/Tank/TankController.cs` | 重写 | 统一调度所有子组件（单机） |

---

### Task 1: 重写 TankCamera

**Files:**
- Rewrite: `Assets/Project/Scripts/GamePlay/Tank/TankCamera.cs`

- [ ] **Step 1: 删除旧的 TankCamera.cs（如果存在），创建新文件**

当前 `TankCamera.cs` 已从磁盘删除（git status 显示 deleted），直接创建新文件。

```csharp
using UnityEngine;

/// <summary>
/// 坦克摄像机 - 子功能组件，由控制器驱动
/// 负责：接收鼠标输入，控制场景摄像机跟随坦克，提供瞄准点
/// </summary>
public class TankCamera : MonoBehaviour
{
    [Header("跟随设置")]
    [SerializeField] private Vector3 offset = new Vector3(0, 5, -10);
    [SerializeField] private float positionSmoothSpeed = 5f;
    [SerializeField] private float rotationSmoothSpeed = 3f;

    [Header("鼠标灵敏度")]
    [SerializeField] private float mouseSensitivityX = 0.3f;
    [SerializeField] private float mouseSensitivityY = 0.1f;

    [Header("角度限制")]
    [SerializeField] private float maxPitch = 0f;
    [SerializeField] private float minPitch = -30f;

    [Header("瞄准设置")]
    [SerializeField] private float rayDistance = 1000f;

    private float currentYaw;
    private float currentPitch;
    private Camera mainCamera;

    private void Awake()
    {
        mainCamera = Camera.main;
        if (mainCamera == null)
        {
            Debug.LogError("[TankCamera] 场景中没有找到 MainCamera！", this);
        }
    }

    /// <summary>
    /// 控制器调用，处理输入并控制场景摄像机
    /// </summary>
    public void ProcessCamera(ITankinput input)
    {
        if (input == null || mainCamera == null) return;

        // 处理鼠标输入
        currentYaw += input.LookInput.x * mouseSensitivityX;
        currentPitch -= input.LookInput.y * mouseSensitivityY;
        currentPitch = Mathf.Clamp(currentPitch, minPitch, maxPitch);

        // 计算摄像机位置和旋转
        Quaternion rotation = Quaternion.Euler(currentPitch, currentYaw, 0);
        Vector3 targetPosition = transform.position + rotation * offset;

        // 控制场景摄像机
        mainCamera.transform.position = Vector3.Lerp(
            mainCamera.transform.position, targetPosition,
            positionSmoothSpeed * Time.deltaTime);
        mainCamera.transform.rotation = Quaternion.Slerp(
            mainCamera.transform.rotation, rotation,
            rotationSmoothSpeed * Time.deltaTime);
    }

    /// <summary>
    /// 控制器调用，获取屏幕中心瞄准点
    /// </summary>
    public Vector3 GetAimPoint()
    {
        if (mainCamera == null) return transform.position + transform.forward * rayDistance;

        Ray ray = mainCamera.ScreenPointToRay(
            new Vector3(Screen.width / 2f, Screen.height / 2f, 0));

        // 排除 Player 层 (layer 7)，防止射线打到自己的坦克
        int mask = ~(1 << 7);
        if (Physics.Raycast(ray, out RaycastHit hit, rayDistance, mask))
            return hit.point;

        return ray.origin + ray.direction * rayDistance;
    }

    /// <summary>
    /// 获取屏幕中心射线（供外部需要射线的场景使用）
    /// </summary>
    public Ray GetCenterRay()
    {
        if (mainCamera != null)
            return mainCamera.ScreenPointToRay(
                new Vector3(Screen.width / 2f, Screen.height / 2f, 0));
        return new Ray(transform.position, transform.forward);
    }
}
```

- [ ] **Step 2: 验证脚本编译**

在 Unity Editor 中确认无编译错误。Console 窗口不应有红色错误。

- [ ] **Step 3: 提交**

```bash
git add Assets/Project/Scripts/GamePlay/Tank/TankCamera.cs
git commit -m "feat(camera): rewrite TankCamera as controller-driven sub-component"
```

---

### Task 2: 重构 TankTurrent 接口

**Files:**
- Modify: `Assets/Project/Scripts/GamePlay/Tank/Function/TankTurrent.cs`

- [ ] **Step 1: 修改 TankTurrent.cs**

当前代码（第 29-39 行）：
```csharp
public void ProcessTurrentRotation( )
{
    if (turrentBody == null || gunBody == null || tankCamera == null) return;

    Ray ray = tankCamera.GetCenterRay();
    Vector3 targetPoint = Physics.Raycast(ray, out RaycastHit hit, rayDistance) ? hit.point : ray.origin + ray.direction * rayDistance;

    HandleTurrent(targetPoint);
    HandleGun(targetPoint);
}
```

改为：
```csharp
public void ProcessTurrentRotation(Vector3 aimPoint)
{
    if (turrentBody == null || gunBody == null) return;

    HandleTurrent(aimPoint);
    HandleGun(aimPoint);
}
```

- [ ] **Step 2: 删除 tankCamera 引用**

删除第 8 行：
```csharp
[SerializeField] private TankCamera tankCamera;
```

同时删除不再需要的 rayDistance 字段（第 17 行）：
```csharp
[SerializeField] private float rayDistance = 1000f;
```

- [ ] **Step 3: 验证脚本编译**

在 Unity Editor 中确认无编译错误。此时 TankController 和 TankNetworkController 会报错（调用签名变了），这是预期的，后续 Task 会修复。

- [ ] **Step 4: 提交**

```bash
git add Assets/Project/Scripts/GamePlay/Tank/Function/TankTurrent.cs
git commit -m "refactor(turrent): accept aimPoint parameter, remove TankCamera dependency"
```

---

### Task 3: 重构 TankFire 接口

**Files:**
- Modify: `Assets/Project/Scripts/GamePlay/Tank/Function/TankFire.cs`

- [ ] **Step 1: 删除 tankCamera 引用**

删除第 6 行：
```csharp
[SerializeField] private TankCamera tankCamera;
```

删除第 14 行：
```csharp
[SerializeField] private float rayDistance = 500f;
```

- [ ] **Step 2: 修改 Awake 方法**

当前代码（第 18-25 行）：
```csharp
private void Awake()
{
    if (tankCamera == null || firePoint == null)
    {
        Debug.Log($"[{nameof(TankFire)}]缺少引用", this);
        enabled = false;
    }
}
```

改为：
```csharp
private void Awake()
{
    if (firePoint == null)
    {
        Debug.Log($"[{nameof(TankFire)}]缺少 firePoint 引用", this);
        enabled = false;
    }
}
```

- [ ] **Step 3: 修改 ProcessFire 方法签名**

当前代码（第 27-33 行）：
```csharp
public void ProcessFire(ITankinput input)
{
    if (input == null) return;
    if (!input.FireTriggered) return;
    if (!CanFire()) return;
    Fire();
}
```

改为：
```csharp
public void ProcessFire(ITankinput input, Vector3 aimPoint)
{
    if (input == null) return;
    if (!input.FireTriggered) return;
    if (!CanFire()) return;
    Fire(aimPoint);
}
```

- [ ] **Step 4: 修改 Fire 方法**

当前代码（第 42-66 行）：
```csharp
private void Fire()
{
    lastFireTime = Time.time;

    Ray ray = tankCamera.GetCenterRay();
    Vector3 targetPoint = Physics.Raycast(ray, out RaycastHit hit, rayDistance) ?
        hit.point : ray.origin + ray.direction * rayDistance;

    Vector3 fireDir = (targetPoint - firePoint.position).normalized;

    Debug.Log($"开火!方向 : {fireDir}");

    if (projectilePrefab != null)
    {
        GameObject obj = Instantiate(projectilePrefab, firePoint.position, Quaternion.LookRotation(fireDir));
        Projectile proj = obj.GetComponent<Projectile>();
        if (proj != null)
        {
            proj.Initialize(fireDir, config.projectileSpeed, config.fireDamage, config.fireRange);
        }
    }
}
```

改为：
```csharp
private void Fire(Vector3 targetPoint)
{
    lastFireTime = Time.time;

    Vector3 fireDir = (targetPoint - firePoint.position).normalized;

    Debug.Log($"开火!方向 : {fireDir}");

    if (projectilePrefab != null)
    {
        GameObject obj = Instantiate(projectilePrefab, firePoint.position, Quaternion.LookRotation(fireDir));
        Projectile proj = obj.GetComponent<Projectile>();
        if (proj != null)
        {
            proj.Initialize(fireDir, config.projectileSpeed, config.fireDamage, config.fireRange);
        }
    }
}
```

- [ ] **Step 5: 验证脚本编译**

在 Unity Editor 中确认无编译错误。TankController 和 TankNetworkController 仍会报错，等下一 Task 修复。

- [ ] **Step 6: 提交**

```bash
git add Assets/Project/Scripts/GamePlay/Tank/Function/TankFire.cs
git commit -m "refactor(fire): accept aimPoint parameter, remove TankCamera dependency"
```

---

### Task 4: 重写 TankNetworkController

**Files:**
- Rewrite: `Assets/Project/Scripts/GamePlay/Tank/TankNetworkController.cs`

- [ ] **Step 1: 重写 TankNetworkController.cs**

```csharp
using UnityEngine;
using Mirror;

/// <summary>
/// 联机模式控制器 - 统一调度所有坦克子组件
/// </summary>
public class TankNetworkController : NetworkBehaviour
{
    [Header("组件引用")]
    [SerializeField] private TankMovement movement;
    [SerializeField] private TankTurrent turrent;
    [SerializeField] private TankFire fire;
    [SerializeField] private TankCamera camera;

    private ITankinput input;

    private void Awake()
    {
        input = GetComponent<ITankinput>();
    }

    private void Update()
    {
        if (!isLocalPlayer) return;

        // 1. 摄像机处理（输入 + 跟随 + 计算瞄准点）
        camera.ProcessCamera(input);
        Vector3 aimPoint = camera.GetAimPoint();

        // 2. 炮塔旋转
        turrent.ProcessTurrentRotation(aimPoint);

        // 3. 开火
        fire.ProcessFire(input, aimPoint);
    }

    private void FixedUpdate()
    {
        if (!isLocalPlayer) return;
        movement.ProcessMovement(input);
    }
}
```

- [ ] **Step 2: 验证编译通过**

此时所有编译错误应已消除。Unity Console 中不应有红色错误。

- [ ] **Step 3: 提交**

```bash
git add Assets/Project/Scripts/GamePlay/Tank/TankNetworkController.cs
git commit -m "feat(network-controller): unified dispatch for all sub-components"
```

---

### Task 5: 重写 TankController（单机模式）

**Files:**
- Rewrite: `Assets/Project/Scripts/GamePlay/Tank/TankController.cs`

- [ ] **Step 1: 重写 TankController.cs**

```csharp
using UnityEngine;

/// <summary>
/// 单机模式控制器 - 统一调度所有坦克子组件
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class TankController : MonoBehaviour
{
    [Header("组件引用")]
    [SerializeField] private TankMovement movement;
    [SerializeField] private TankTurrent turrent;
    [SerializeField] private TankFire fire;
    [SerializeField] private TankCamera camera;

    private ITankinput input;

    private void Awake()
    {
        input = GetComponent<ITankinput>();
        if (input == null)
        {
            Debug.LogError("[TankController] 缺少输入组件 (ITankinput)", this);
            enabled = false;
        }
    }

    private void Update()
    {
        // 1. 摄像机处理
        camera.ProcessCamera(input);
        Vector3 aimPoint = camera.GetAimPoint();

        // 2. 炮塔旋转
        turrent.ProcessTurrentRotation(aimPoint);

        // 3. 开火
        fire.ProcessFire(input, aimPoint);
    }

    private void FixedUpdate()
    {
        movement.ProcessMovement(input);
    }
}
```

- [ ] **Step 2: 验证编译通过**

Unity Console 中不应有红色错误。

- [ ] **Step 3: 提交**

```bash
git add Assets/Project/Scripts/GamePlay/Tank/TankController.cs
git commit -m "feat(controller): unified dispatch for all sub-components"
```

---

### Task 6: 预制体配置与场景清理

**Files:**
- Modify: Tank_Network 预制体（Unity Inspector）
- Modify: SampleScene 场景

- [ ] **Step 1: 更新 Tank_Network 预制体上的组件引用**

在 Unity Editor 中选中 Tank_Network 预制体：

1. **TankCamera 组件**：
   - 确认已添加 TankCamera 组件
   - 确认 MainCamera 在 Awake 中自动获取（无需手动赋值）
   - 调整 offset、灵敏度等参数（可选）

2. **TankNetworkController 组件**：
   - 赋值 Movement → TankMovement 组件
   - 赋值 Turrent → TankTurrent 组件
   - 赋值 Fire → TankFire 组件
   - 赋值 Camera → TankCamera 组件

3. **TankTurrent 组件**：
   - 确认已删除 tankCamera 引用（脚本改了，旧引用会自动变 null）

4. **TankFire 组件**：
   - 确认已删除 tankCamera 引用

- [ ] **Step 2: 更新 TankController 组件引用（如果用于单机模式）**

如果预制体上同时有 TankController：
- 赋值 Movement、Turrent、Fire、Camera 引用
- 与 TankNetworkController 赋值相同的组件

- [ ] **Step 3: 从场景中删除静态的 Tank_Network**

场景中有一个手动放置的 Tank_Network 对象。Mirror 的 NetworkManager 会在玩家连接时自动 spawn playerPrefab。删除场景中的静态 Tank_Network 避免重复。

在 Hierarchy 中找到 Tank_Network → 右键 → Delete

- [ ] **Step 4: 验证 NetworkManager 配置**

确认 NetworkSystem/NetworkManager：
- playerPrefab 设置为 Tank_Network 预制体
- autoCreatePlayer = true

- [ ] **Step 5: 提交**

```bash
git add -A
git commit -m "config(prefab): update Tank_Network component references and clean up scene"
```

---

### Task 7: 功能验证

- [ ] **Step 1: 单机模式测试**

1. 创建一个测试场景，放入 Tank_Network 预制体
2. 确保场景有 MainCamera（tagged MainCamera）
3. 确保 Tank_Network 上有 TankController（单机用）+ TankInputSystem
4. Play → 验证：
   - 摄像机跟随坦克移动
   - 鼠标移动控制视角旋转
   - 炮塔瞄准屏幕中心
   - 开火命中屏幕中心目标

- [ ] **Step 2: 联机模式测试**

1. 使用 ParrelSync 打开 Clone
2. Host 端点 Start Host
3. Client 端点 Start Client
4. 验证：
   - Host 的摄像机跟随自己的坦克
   - Client 的摄像机跟随自己的坦克
   - 两个玩家的坦克独立控制
   - 炮塔各自瞄准各自的屏幕中心
   - 开火正常

- [ ] **Step 3: 最终提交**

```bash
git add -A
git commit -m "feat: camera system redesign complete - controller-driven sub-component architecture"
```
