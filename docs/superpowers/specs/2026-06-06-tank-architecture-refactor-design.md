# Tank 架构改进设计 — P0+P1

**日期**: 2026-06-06
**范围**: 消除耦合问题，统一 Controller，分离网络逻辑

---

## 1. 问题总结

| 编号 | 问题 | 严重度 |
|------|------|--------|
| P0-1 | BattleHUD 直接引用 `TankHealth` 具体类，忽略 `IDamageable` 接口 | 高 |
| P1-1 | `TankController` 和 `TankNetworkController` 代码重复 | 高 |
| P1-2 | 子组件被迫暴露双重 API（ITankinput 重载 + 标量重载） | 中 |
| P1-3 | `TankFire.Fire()` 直接调用 `NetworkServer.Spawn()`，混合游戏/网络逻辑 | 中 |

---

## 2. 设计方案

### 2.1 P0: BattleHUD 改用 IDamageable

**目标**: HUD 通过接口访问生命值，不依赖具体实现类。

**方案**: 保留 `[SerializeField] TankHealth` 用于 Inspector 拖拽和自动发现，运行时 cast 为 `IDamageable` 使用。

**改动文件**: `BattleHUD.cs`

**改动内容**:
- 新增 `private IDamageable damageable` 字段
- `Start()` 或首次访问时将 `tankHealth` cast 为 `damageable`
- 所有后续访问使用 `damageable.Health`、`damageable.MaxHealth`、`damageable.Alive`
- 移除 `Update()` 中的 `FindAnyObjectByType` 循环查找（改为 `Start()` 中一次性查找）

**接口兼容性**: `IDamageable` 已提供 `Health`、`MaxHealth`、`Alive` 属性，完全满足 HUD 需求。

---

### 2.2 P1: Controller 基类 + 网络子类

**目标**: 消除 Controller 代码重复，统一子组件 API。

#### 2.2.1 架构变更

```
改动前:
  TankController (独立 MonoBehaviour)
  TankNetworkController (独立 MonoBehaviour)

改动后:
  TankController (基类, MonoBehaviour)
  TankNetworkController : TankController (子类, NetworkBehaviour)
```

#### 2.2.2 TankController 基类职责

```
TankController : MonoBehaviour
├── [SerializeField] TankMovement movement
├── [SerializeField] TankTurrent turrent
├── [SerializeField] TankFire fire
├── [SerializeField] TankCamera camera
├── ITankinput input (GetComponent in Awake)
│
├── Update():
│   ├── camera.ProcessCamera(input)          // 相机始终本地处理
│   ├── Vector3 aimPoint = camera.GetAimPoint()
│   ├── float throttle = input.Throttle
│   ├── float steer = input.Steer
│   └── OnInputReady(throttle, steer, aimPoint)  // 虚方法
│
├── FixedUpdate():
│   └── movement.ProcessMovement(throttle, steer)  // 物理在 FixedUpdate
│
└── virtual OnInputReady(throttle, steer, aimPoint):
    ├── turrent.ProcessTurrentRotation(aimPoint)
    └── HandleFire(aimPoint)
```

**关键设计**:
- `OnInputReady` 是虚方法，单机模式下直接执行，网络模式下被 override 为发 Command
- `FixedUpdate` 中的物理移动在基类中直接调用（服务端权威模式下由服务器执行）
- 相机处理始终在本地（不走网络）

#### 2.2.3 TankNetworkController 子类职责

```
TankNetworkController : TankController
├── 继承 TankController 的所有编排逻辑
│
├── override Update():
│   ├── if (!isLocalPlayer) return;  // 非本地玩家不处理输入
│   └── base.Update();               // 正常走基类逻辑
│
├── override FixedUpdate():
│   ├── if (!isServer) return;       // 物理只在服务器执行
│   └── base.FixedUpdate();
│
├── override OnInputReady(throttle, steer, aimPoint):
│   └── CmdSendInput(throttle, steer, aimPoint)
│
├── [Command] CmdSendInput(throttle, steer, aimPoint):
│   ├── turrent.ProcessTurrentRotation(aimPoint)
│   └── HandleFire(aimPoint)
│
└── override SpawnProjectile(GameObject bullet):
    └── NetworkServer.Spawn(bullet)
```

**注意**: `CmdSendInput` 中直接调用子组件（不走 `base.OnInputReady`），因为 Command 已经在服务器上执行。

#### 2.2.4 子组件 API 统一

所有子组件删除 `ITankinput` 参数的重载，只保留标量 API:

| 组件 | 改动前 | 改动后 |
|------|--------|--------|
| TankMovement | `ProcessMovement(ITankinput)` + `ProcessMovement(float, float)` | `ProcessMovement(float throttle, float steer)` |
| TankFire | `ProcessFire(ITankinput, Vector3)` + `ProcessFireServer(Vector3)` | `TryFire(Vector3 aimPoint, out GameObject projectile)` |
| TankTurrent | `ProcessTurrentRotation(Vector3)` | 不变（已经是标量） |

---

### 2.3 P1: TankFire 网络逻辑分离

**目标**: TankFire 不引用 Mirror，发射与同步解耦。

**方案**: TankFire.TryFire 只负责冷却判断和弹丸实例化，返回弹丸对象；Controller 基类通过虚方法 `SpawnProjectile` 决定同步方式。

**改动文件**: `TankFire.cs`, `TankController.cs`, `TankNetworkController.cs`

**TankFire 新 API**:
```csharp
/// <summary>
/// 尝试发射弹丸。返回 true 表示成功发射。
/// </summary>
public bool TryFire(Vector3 aimPoint, out GameObject projectile)
```

- 内部逻辑：冷却检查 → 计算发射方向 → 实例化弹丸 → Initialize
- 不调用 `NetworkServer.Spawn`
- 返回实例化的弹丸 GameObject（或 null）

**TankController 基类新增**:
```csharp
protected void HandleFire(Vector3 aimPoint) {
    if (fire.TryFire(aimPoint, out var bullet)) {
        SpawnProjectile(bullet);
    }
}

protected virtual void SpawnProjectile(GameObject bullet) {
    // 单机模式：什么都不做，本地实例已生效
}
```

**TankNetworkController override**:
```csharp
protected override void SpawnProjectile(GameObject bullet) {
    NetworkServer.Spawn(bullet);
}
```

---

## 3. 改动影响矩阵

| 文件 | 改动类型 | 改动量 |
|------|----------|--------|
| `BattleHUD.cs` | 小改 | ~10 行 |
| `TankController.cs` | 重构 | 重写为基类 |
| `TankNetworkController.cs` | 重构 | 改为继承 TankController |
| `TankMovement.cs` | 小改 | 删除 ITankinput 重载 |
| `TankFire.cs` | 中改 | 重构 Fire → TryFire，移除 Mirror 引用 |
| `TankTurrent.cs` | 无改动 | — |
| `TankHealth.cs` | 无改动 | — |
| `TankCamera.cs` | 无改动 | — |
| `Projectile.cs` | 无改动 | — |

---

## 4. 改动后组件依赖图

```
ITankinput (interface)
    ↑
    │ GetComponent<ITankinput>
    │
TankController (基类)
    ├─→ TankMovement → TankConfig
    ├─→ TankTurrent  → Transform refs
    ├─→ TankFire     → TankConfig, Projectile (实例化)
    └─→ TankCamera   → ITankinput, Camera.main
         │
         │ (网络模式)
         ↓
TankNetworkController : TankController
    └─→ Mirror.NetworkServer (Spawn 逻辑隔离在此)

BattleHUD → IDamageable (interface) ← TankHealth (implements)
```

---

## 5. 不改动的部分（保持现状）

以下问题在本次改进中**不处理**，记录为后续优化项：

- `TankConfig` 单体 ScriptableObject 未拆分（P2）
- 子组件没有各自接口（P2，当前规模不需要）
- `TankHealth` 的 `public SyncVar health` 字段封装性（Mirror 限制，暂不处理）
- `TankCamera` 中的光标管理逻辑（与本次改动无关）
- `TankMovement` 中硬编码 `"Ground"` Layer 名称（与本次改动无关）

---

## 6. 验证标准

改进完成后，需要验证：

1. **单机模式正常运行**: 挂 TankController 的坦克可以移动、转向、开火
2. **网络模式正常运行**: 挂 TankNetworkController 的坦克在客户端和服务器都正常
3. **BattleHUD 正确显示**: 单机和网络模式下血条都正常更新
4. **TankFire 不引用 Mirror**: 编译时不依赖 Mirror 命名空间
5. **无编译错误**: 所有改动完成后项目正常编译

---

## 7. 实施顺序

```
Step 1: TankFire 重构 (TryFire API)
Step 2: TankController 基类重写
Step 3: TankNetworkController 继承改造
Step 4: 子组件 API 清理 (删除 ITankinput 重载)
Step 5: BattleHUD 改用 IDamageable
Step 6: 编译验证 + 单机/网络模式测试
```

Step 1 必须在 Step 2 之前，因为基类需要调用新的 TryFire API。
Step 2 和 Step 3 是配套的，一起完成。
Step 4 可以在 Step 2/3 之后立即做。
Step 5 独立，可在任何时间完成。
