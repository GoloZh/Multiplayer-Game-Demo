# 摄像机系统重构设计

**日期**: 2026-06-05
**状态**: 待实现
**目标**: 将 TankCamera 重构为标准子功能组件，由控制器统一调度，实现联机模式下的坦克跟随视角

## 问题背景

当前摄像机系统存在以下问题：

1. **TankCamera.MainCamera 为 null** — 组件挂在坦克上但没有正确获取场景摄像机引用
2. **FindTarget() 搜索不存在的组件** — 搜索 `NetworkTankAdapter_Mirror`（已删除）和 `TankController`（网络模式下不存在），导致 `target` 永远为 null
3. **TankNetworkController 的相机代码被注释掉** — `OnStartLocalPlayer()` 和 LateUpdate 中的相机逻辑全部注释
4. **组件间耦合不当** — TankTurrent 和 TankFire 直接依赖 TankCamera 获取瞄准点

## 设计方案

### 核心架构

```
Unity Input System
    ↓
TankInputSystem (ITankinput)
    ↓
TankNetworkController / TankController
    ├── camera.ProcessCamera(input)          → 控制场景摄像机
    ├── aimPoint = camera.GetAimPoint()      → 获取瞄准点
    ├── turrent.ProcessTurrentRotation(aim)  → 旋转炮塔
    ├── fire.ProcessFire(input, aim)         → 开火逻辑
    └── movement.ProcessMovement(input)      → 物理移动
```

**设计原则**：
- TankCamera 是标准子功能组件，与 TankMovement、TankTurrent 同级
- 控制器统一分发输入，子组件不互相依赖
- 只有 isLocalPlayer 的坦克控制场景摄像机

### 组件 1：TankCamera

**文件**: `Assets/Project/Scripts/GamePlay/Tank/TankCamera.cs`
**挂载位置**: Tank_Network 预制体上

**职责**：
- 接收控制器传入的鼠标输入
- 控制场景摄像机 (Camera.main) 跟随坦克
- 提供瞄准点给控制器中转

**接口**：
```csharp
public class TankCamera : MonoBehaviour
{
    // 控制器调用，处理输入并控制场景摄像机
    public void ProcessCamera(ITankinput input);

    // 控制器调用，获取屏幕中心瞄准点
    public Vector3 GetAimPoint();
}
```

**配置参数**：
| 参数 | 类型 | 默认值 | 说明 |
|------|------|--------|------|
| offset | Vector3 | (0, 5, -10) | 摄像机相对于坦克的偏移 |
| positionSmoothSpeed | float | 5 | 位置跟随平滑速度 |
| rotationSmoothSpeed | float | 3 | 旋转跟随平滑速度 |
| mouseSensitivityX | float | 0.3 | 水平鼠标灵敏度 |
| mouseSensitivityY | float | 0.1 | 垂直鼠标灵敏度 |
| maxPitch | float | 0 | 最大俯仰角 |
| minPitch | float | -30 | 最小俯仰角 |
| rayDistance | float | 1000 | 瞄准射线距离 |

**实现要点**：
- `Awake()` 中通过 `Camera.main` 获取场景摄像机引用
- `ProcessCamera()` 中处理鼠标输入、计算摄像机位置/旋转、直接设置场景摄像机
- `GetAimPoint()` 从场景摄像机中心发射射线，排除 Player 层 (layer 7)
- 不再有 `LateUpdate()` 和 `FindTarget()` — 完全由控制器驱动

### 组件 2：TankTurrent（接口重构）

**文件**: `Assets/Project/Scripts/GamePlay/Tank/Function/TankTurrent.cs`

**改动**：
```csharp
// 改前
public void ProcessTurrentRotation()
{
    Vector3 aimPoint = camera.GetAimPoint();  // 依赖 TankCamera
    RotateToward(aimPoint);
}

// 改后
public void ProcessTurrentRotation(Vector3 aimPoint)
{
    RotateToward(aimPoint);
}
```

- 方法签名增加 `Vector3 aimPoint` 参数
- 去掉对 TankCamera 的依赖引用
- 内部旋转逻辑不变

### 组件 3：TankFire（接口重构）

**文件**: `Assets/Project/Scripts/GamePlay/Tank/Function/TankFire.cs`

**改动**：
```csharp
// 改前
public void ProcessFire(ITankinput input)
{
    Ray ray = tankCamera.GetCenterRay();  // 依赖 TankCamera
    Vector3 targetPoint = ...;
    Fire(targetPoint);
}

// 改后
public void ProcessFire(ITankinput input, Vector3 aimPoint)
{
    if (input == null) return;
    if (!input.FireTriggered) return;
    if (!CanFire()) return;
    Fire(aimPoint);
}

private void Fire(Vector3 targetPoint)
{
    lastFireTime = Time.time;
    Vector3 fireDir = (targetPoint - firePoint.position).normalized;
    // 生成弹丸...
}
```

- `ProcessFire()` 增加 `Vector3 aimPoint` 参数
- 去掉 `[SerializeField] private TankCamera tankCamera` 引用
- `Fire()` 直接使用传入的 aimPoint 计算射击方向
- `Awake()` 中去掉 `tankCamera == null` 的检查（不再依赖 TankCamera）

### 组件 4：TankNetworkController（联机模式）

**文件**: `Assets/Project/Scripts/GamePlay/Tank/TankNetworkController.cs`

**职责**：统一调度所有子组件，isLocalPlayer 守卫

```csharp
public class TankNetworkController : NetworkBehaviour
{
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

        camera.ProcessCamera(input);
        Vector3 aimPoint = camera.GetAimPoint();
        turrent.ProcessTurrentRotation(aimPoint);
        fire.ProcessFire(input, aimPoint);
    }

    private void FixedUpdate()
    {
        if (!isLocalPlayer) return;
        movement.ProcessMovement(input);
    }
}
```

**执行顺序**：Camera → Turrent → Fire（Update），Movement（FixedUpdate）

### 组件 5：TankController（单机模式）

**文件**: `Assets/Project/Scripts/GamePlay/Tank/TankController.cs`

与 TankNetworkController 逻辑一致，但继承 MonoBehaviour，无 isLocalPlayer 守卫：

```csharp
public class TankController : MonoBehaviour
{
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
        camera.ProcessCamera(input);
        Vector3 aimPoint = camera.GetAimPoint();
        turrent.ProcessTurrentRotation(aimPoint);
        fire.ProcessFire(input, aimPoint);
    }

    private void FixedUpdate()
    {
        movement.ProcessMovement(input);
    }
}
```

## 输入链路

```
Unity Input System (Mouse Delta)
    ↓
TankInputSystem.LookInput (Vector2)     ← 已实现，读取 "Look" action
    ↓
ITankinput.LookInput
    ↓
TankNetworkController.Update()
    ↓
TankCamera.ProcessCamera(input)         ← 使用 input.LookInput
    ↓
mainCamera.transform.position/rotation  ← 控制场景摄像机
```

## 场景配置

### 场景摄像机
- 场景中的 `Camera` 对象（tagged MainCamera）不需要任何改动
- TankCamera 通过 `Camera.main` 拿到引用，直接控制位置和旋转

### Tank_Network 预制体
- 添加 TankCamera 组件（如果还没有）
- 在 Inspector 中赋值所有子组件引用：movement、turrent、fire、camera
- 删除场景中静态的 Tank_Network 对象（Mirror 会自动 spawn）

### 射线层排除
- `GetAimPoint()` 中排除 Player 层 (layer 7) 防止射线打到自己的坦克
- 使用 LayerMask: `int mask = ~(1 << 7);`

## 涉及文件

| 文件 | 改动类型 | 说明 |
|------|----------|------|
| TankCamera.cs | 重写 | 改为控制器驱动的子功能组件 |
| TankTurrent.cs | 接口修改 | ProcessTurrentRotation 增加 aimPoint 参数 |
| TankFire.cs | 接口修改 | ProcessFire 增加 aimPoint 参数，去掉 TankCamera 依赖 |
| TankNetworkController.cs | 重写 | 统一调度所有子组件 |
| TankController.cs | 重写 | 同步改为统一调度模式 |

## 验证标准

1. **单机模式**：摄像机跟随坦克，鼠标控制视角旋转，炮塔瞄准屏幕中心
2. **联机 Host**：本地玩家坦克控制摄像机，远程玩家坦克不受影响
3. **联机 Client**：同上，每个客户端只控制自己的摄像机
4. **瞄准**：屏幕中心射线命中点正确传递给炮塔和开火
5. **开火**：弹丸从炮管射向屏幕中心瞄准点
