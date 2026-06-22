# Mirror Tanks 示例 — 完整架构解析

> 本文档基于 `Assets/Mirror/Examples/Tanks` 示例场景，深入解析 Mirror 网络框架的核心概念与运行机制。

---

## 目录

- [一、场景总览](#一场景总览)
- [二、核心 Mirror 概念](#二核心-mirror-概念)
  - [1. NetworkBehaviour](#1-networkbehaviour--一切网络脚本的基类)
  - [2. SyncVar](#2-syncvar--服务端变量自动同步到客户端)
  - [3. [Command]](#3-command--客户端--服务端的-rpc)
  - [4. [ClientRpc]](#4-clientrpc--服务端--所有客户端的-rpc)
  - [5. [Server] / [ServerCallback]](#5-server--servercallback--只在服务端执行)
  - [6. NetworkServer.Spawn / Destroy](#6-networkserverspawn--destroy--服务端控制物体生命周期)
  - [7. isLocalPlayer](#7-islocalplayer--区分我的和别人的)
- [三、完整运行流程](#三完整运行流程)
  - [启动阶段](#启动阶段)
  - [运行阶段（每帧）](#运行阶段每帧)
  - [射击流程（完整网络往返）](#射击流程完整网络往返)
- [四、Mirror 核心设计模式总结](#四mirror-核心设计模式总结)
- [五、关键学习点](#五关键学习点)
- [六、核心脚本源码解析](#六核心脚本源码解析)

---

## 一、场景总览

```
MirrorTanks 场景
│
├── Directional light              ← 平行光
├── Ground                         ← 静态地面 (MeshCollider)
├── Main Camera                    ← 主摄像机 (带 GUIConsole)
│
├── NetworkManager                 ← ⭐ 网络核心
│   ├── NetworkManager             ← Mirror 核心管理器
│   ├── NetworkManagerHUD          ← 联机 UI (Host / Client 按钮)
│   ├── KcpTransport               ← 传输层 (KCP 可靠 UDP)
│   └── NetworkPingDisplay         ← 延迟显示
│
├── Spawn ×4                       ← 4 个出生点 (NetworkStartPosition)
│
├── Tank (Prefab)                  ← ⭐ 坦克网络预制体
│   ├── NetworkIdentity            ← 网络身份标识
│   ├── NetworkTransformUnreliable ×2  ← 位置 / 旋转同步
│   ├── Tank.cs                    ← 核心逻辑脚本
│   ├── NavMeshAgent               ← 寻路代理 (用于移动)
│   ├── BasePrefab                 ← 坦克模型
│   │   └── Recon_Tank_Rig / Root /
│   │       ├── Chasis /
│   │       │   └── Turret → Barrel → Barrel_end → ProjectileMount  ← 炮弹生成点
│   │       └── Wheel_Front / Middle / Rear_L  ← 轮子
│   └── HealthBar                  ← 血条 (TextMesh + FaceCamera)
│
└── Projectile (Prefab)            ← ⭐ 炮弹网络预制体
    ├── NetworkIdentity            ← 网络身份
    ├── Projectile.cs              ← 炮弹逻辑
    ├── CapsuleCollider            ← 碰撞体
    ├── Rigidbody                  ← 物理刚体
    └── 3D Model                   ← 炮弹模型
```

### 各物体职责

| 物体 | 职责 | 关键组件 |
|------|------|----------|
| **NetworkManager** | 管理连接、生成、传输 | `NetworkManager`, `KcpTransport`, `NetworkManagerHUD` |
| **Spawn × 4** | 标记出生点位置 | `NetworkStartPosition` |
| **Tank** | 玩家坦克，可移动/射击 | `NetworkIdentity`, `Tank.cs`, `NavMeshAgent` |
| **Projectile** | 炮弹，碰撞造成伤害 | `NetworkIdentity`, `Projectile.cs`, `Rigidbody` |
| **Ground** | 战场地形 | `MeshCollider` |
| **Main Camera** | 跟随摄像机 | `Camera` |

---

## 二、核心 Mirror 概念

### 2.1 NetworkBehaviour — 一切网络脚本的基类

`Tank.cs` 和 `Projectile.cs` 都继承自 `NetworkBehaviour`（而非 `MonoBehaviour`）。

它提供了 **网络生命周期回调**：

```csharp
public class Tank : NetworkBehaviour
{
    // 服务端启动时调用
    public override void OnStartServer() { }

    // 客户端启动时调用
    public override void OnStartClient() { }

    // 本地玩家对象启动时调用（只有"我的坦克"会触发）
    public override void OnStartLocalPlayer() { }
}
```

> **理解要点**：场景中的每个网络物体，在每个客户端上都有实例。`OnStartClient()` 在所有客户端的实例上都会调用，而 `OnStartLocalPlayer()` 只在"属于我的那个"上调用。

---

### 2.2 SyncVar — 服务端变量自动同步到客户端

```csharp
[SyncVar] public int health = 5;
```

**Mirror 最核心的功能之一**。服务端修改 `health` 后，所有客户端的 `health` 自动更新，无需手动发包。

```
服务端: health = 5 → 3
         │
         ▼  自动同步
客户端A: health = 3  ✅
客户端B: health = 3  ✅
客户端C: health = 3  ✅
```

> **注意**：`SyncVar` 是 **单向的** — 只能服务端改 → 客户端读，不能反过来。

---

### 2.3 [Command] — 客户端 → 服务端的 RPC

```csharp
[Command]
void CmdFire()   // 客户端调用，但实际在服务端执行
{
    GameObject projectile = Instantiate(projectilePrefab,
        projectileMount.position, projectileMount.rotation);
    NetworkServer.Spawn(projectile);  // 服务端生成物体，自动同步到所有客户端
    RpcOnFire();                      // 通知所有客户端播放射击动画
}
```

**调用链**：

```
客户端按空格 → CmdFire() → 网络传输 → 服务端执行 → 生成炮弹 + 通知客户端
```

> **命名约定**：Command 方法以 `Cmd` 开头，这是 Mirror 的强制要求。

---

### 2.4 [ClientRpc] — 服务端 → 所有客户端的 RPC

```csharp
[ClientRpc]
void RpcOnFire()   // 服务端调用，在所有客户端执行
{
    animator.SetTrigger("Shoot");  // 所有人看到射击动画
}
```

**调用链**：

```
服务端调用 RpcOnFire() → 网络传输 → 客户端A 执行 + 客户端B 执行 + ...
```

> **命名约定**：ClientRpc 方法以 `Rpc` 开头。

---

### 2.5 [Server] / [ServerCallback] — 只在服务端执行

```csharp
[Server]
void DestroySelf()  // 只在服务端运行，不会在客户端执行
{
    NetworkServer.Destroy(gameObject);
}

[ServerCallback]
void OnTriggerEnter(Collider other)  // 物理回调，只在服务端触发
{
    --tank.health;  // 直接改 SyncVar → 自动同步到所有客户端
}
```

> **区别**：`[Server]` 用于自定义方法，`[ServerCallback]` 用于 Unity 回调方法（如 `Update`、`OnTriggerEnter`），防止客户端触发时产生警告。

---

### 2.6 NetworkServer.Spawn / Destroy — 服务端控制物体生命周期

```csharp
// 服务端生成 → 自动在所有客户端生成
NetworkServer.Spawn(projectile);

// 服务端销毁 → 自动在所有客户端销毁
NetworkServer.Destroy(gameObject);
```

> 这是 Mirror 的"魔法" — 一行代码，所有客户端同步出现/消失。

---

### 2.7 isLocalPlayer — 区分"我的"和"别人的"

```csharp
void Update()
{
    if (isLocalPlayer)  // 只有控制这台电脑的玩家才处理输入
    {
        float horizontal = Input.GetAxis("Horizontal");
        // ... 移动、射击
    }
}
```

**关键理解**：每个客户端上都有 **所有玩家** 的 Tank 对象，但只有 `isLocalPlayer == true` 的那个才是"我的坦克"。

```
客户端A 的场景中:
├── Tank[1|local]   ← 我的坦克 (isLocalPlayer = true)  → 处理输入
├── Tank[2|remote]  ← 别人的坦克 (isLocalPlayer = false) → 只显示
└── Tank[3|remote]  ← 别人的坦克 (isLocalPlayer = false) → 只显示
```

---

## 三、完整运行流程

### 启动阶段

```
1. 游戏启动
   └── NetworkManager 初始化
       ├── 注册 Spawnable Prefabs (Tank, Projectile)
       └── 等待玩家选择 Host 或 Client

2. 玩家点击 "Host (Server+Client)"
   ├── 启动服务器
   ├── 本地客户端连接自己
   └── NetworkManager.OnServerAddPlayer()
       ├── 从 4 个 Spawn 点中随机选一个
       └── 在该位置实例化 Tank prefab
           ├── Tank.OnStartServer()  → 设置服务端名称
           ├── Tank.OnStartClient()  → 设置客户端名称
           └── Tank.OnStartLocalPlayer() → 标记为本地玩家

3. 第二个玩家点击 "Client"
   ├── 连接到服务器
   ├── 服务器为其生成 Tank
   └── 所有客户端都能看到新坦克出现
```

### 运行阶段（每帧）

```
Update() 每帧循环:
│
├── 更新血条显示
│   └── healthBar.text = new string('-', health)
│       // SyncVar 保证 health 始终是最新值
│
└── if (isLocalPlayer)  ← 只处理自己的坦克
    │
    ├── 读取键盘输入 (WASD)
    ├── 通过 NavMeshAgent 设置移动速度
    │
    ├── 读取鼠标位置 → 旋转炮塔 (RotateTurret)
    │   └── Camera.main.ScreenPointToRay(Input.mousePosition)
    │       → Physics.Raycast → 获取目标点
    │       → turret.transform.LookAt(目标点)
    │
    └── 按空格 → CmdFire()
```

### 射击流程（完整网络往返）

```
                    客户端 A                    服务端                    客户端 B/C
                       │                          │                          │
  按下空格键            │                          │                          │
       │               │                          │                          │
       ▼               │                          │                          │
  CmdFire()  ──────────┼────── 网络传输 ──────────▶│                          │
                       │                          │                          │
                       │                     服务端执行:                      │
                       │                     ├── Instantiate(projectile)     │
                       │                     ├── NetworkServer.Spawn() ─────▶│ 自动实例化炮弹
                       │                     └── RpcOnFire() ───────────────▶│ 播放射击动画
                       │                          │                          │
                       │                          │                          ▼
                       │                          │                   炮弹 Start():
                       │                          │                   AddForce(前进方向)
                       │                          │                   → 本地物理模拟
                       │                          │                   → 不需要同步位置！
                       │                          │                          │
                       │                          │                    (炮弹飞行中...)
                       │                          │                          │
                       │                     炮弹碰撞:                       │
                       │                     OnTriggerEnter()                │
                       │                     ├── --tank.health  ────────────▶│ SyncVar 自动更新
                       │                     ├── if health == 0             │
                       │                     │   └── 销毁坦克  ─────────────▶│ 自动销毁
                       │                     └── DestroySelf() ────────────▶│ 自动销毁炮弹
```

> **物理模拟技巧**：炮弹在 `Start()` 中施加力，每个客户端独立模拟物理。因为初始位置和方向相同，物理结果也基本一致，所以 **不需要同步炮弹位置**。

---

## 四、Mirror 核心设计模式总结

| 模式 | 方向 | 作用 | 示例代码 |
|:-----|:-----|:-----|:---------|
| `[SyncVar]` | 服务端 → 客户端 | 变量自动同步 | `health = 5` |
| `[Command]` | 客户端 → 服务端 | 客户端请求服务端执行 | `CmdFire()` |
| `[ClientRpc]` | 服务端 → 所有客户端 | 服务端通知所有客户端 | `RpcOnFire()` |
| `[Server]` | 仅服务端 | 方法只在服务端执行 | `DestroySelf()` |
| `[ServerCallback]` | 仅服务端 | Unity 回调只在服务端执行 | `OnTriggerEnter()` |
| `isLocalPlayer` | 本地判断 | 区分"我的"和"别人的" | 输入处理 |
| `NetworkServer.Spawn()` | 服务端 → 所有客户端 | 生成网络物体 | 生成炮弹 |
| `NetworkServer.Destroy()` | 服务端 → 所有客户端 | 销毁网络物体 | 销毁炮弹/坦克 |
| `NetworkStartPosition` | 场景配置 | 标记出生点 | 4 个 Spawn 点 |
| `NetworkTransform` | 自动同步 | Transform 自动同步 | 坦克位置/旋转 |

---

## 五、关键学习点

### 1. 权威模型：Server Authority

Mirror 采用 **服务端权威** 模型：

- 所有游戏状态由服务端决定
- 客户端只是"请求"（Command）和"显示"（SyncVar / ClientRpc）
- 防止客户端作弊

```
客户端 ──[Command]──▶ 服务端 (权威) ──[SyncVar/ClientRpc]──▶ 所有客户端
```

### 2. SyncVar 是单向的

```
服务端 ──▶ 客户端  ✅  (自动同步)
客户端 ──▶ 服务端  ❌  (要用 Command)
```

### 3. Command 是客户端影响状态的唯一合法途径

客户端不能直接修改 `SyncVar`，只能通过 `[Command]` 请求服务端修改。

### 4. NetworkServer.Spawn 是核心魔法

```csharp
// 一行代码 = 服务端生成 + 所有客户端自动同步生成
NetworkServer.Spawn(projectile);
```

### 5. 物理模拟可以省带宽

炮弹不需要同步位置，因为初始状态相同 + 物理确定性 = 结果相同。

### 6. 网络物体生命周期由服务端控制

```
服务端 Spawn  → 所有客户端出现
服务端 Destroy → 所有客户端消失
```

---

## 六、核心脚本源码解析

### Tank.cs — 坦克核心逻辑

```csharp
using UnityEngine;
using UnityEngine.AI;

namespace Mirror.Examples.Tanks
{
    public class Tank : NetworkBehaviour
    {
        [Header("Components")]
        public NavMeshAgent agent;
        public Animator  animator;
        public TextMesh  healthBar;
        public Transform turret;

        [Header("Movement")]
        public float rotationSpeed = 100;

        [Header("Firing")]
        public KeyCode shootKey = KeyCode.Space;
        public GameObject projectilePrefab;
        public Transform  projectileMount;

        [Header("Stats")]
        [SyncVar] public int health = 5;  // ⭐ 服务端改，客户端自动同步

        // 客户端启动：设置名称便于调试
        public override void OnStartClient()
        {
            name = $"Player[{netId}|{(isLocalPlayer ? "local" : "remote")}]";
        }

        // 服务端启动：设置名称
        public override void OnStartServer()
        {
            name = $"Player[{netId}|server]";
        }

        void Update()
        {
            // 始终更新血条（SyncVar hook 只在客户端触发，服务端需要手动更新）
            healthBar.text = new string('-', health);

            // 窗口未聚焦时不处理输入
            if(!Application.isFocused) return;

            // ⭐ 只有本地玩家才处理输入
            if (isLocalPlayer)
            {
                // 旋转
                float horizontal = Input.GetAxis("Horizontal");
                transform.Rotate(0, horizontal * rotationSpeed * Time.deltaTime, 0);

                // 移动
                float vertical = Input.GetAxis("Vertical");
                Vector3 forward = transform.TransformDirection(Vector3.forward);
                agent.velocity = forward * Mathf.Max(vertical, 0) * agent.speed;
                animator.SetBool("Moving", agent.velocity != Vector3.zero);

                // 射击
                if (Input.GetKeyDown(shootKey))
                {
                    CmdFire();  // ⭐ 客户端调用 → 服务端执行
                }

                RotateTurret();
            }
        }

        // ⭐ [Command] 客户端请求 → 服务端执行
        [Command]
        void CmdFire()
        {
            // 服务端生成炮弹
            GameObject projectile = Instantiate(projectilePrefab,
                projectileMount.position, projectileMount.rotation);
            NetworkServer.Spawn(projectile);  // 同步到所有客户端
            RpcOnFire();                      // 通知所有客户端播放动画
        }

        // ⭐ [ClientRpc] 服务端 → 所有客户端
        [ClientRpc]
        void RpcOnFire()
        {
            animator.SetTrigger("Shoot");
        }

        // 炮塔瞄准：射线检测鼠标位置
        void RotateTurret()
        {
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit, 100))
            {
                Debug.DrawLine(ray.origin, hit.point);
                Vector3 lookRotation = new Vector3(
                    hit.point.x, turret.transform.position.y, hit.point.z);
                turret.transform.LookAt(lookRotation);
            }
        }
    }
}
```

---

### Projectile.cs — 炮弹逻辑

```csharp
using UnityEngine;

namespace Mirror.Examples.Tanks
{
    public class Projectile : NetworkBehaviour
    {
        public float destroyAfter = 2f;
        public Rigidbody rigidBody;
        public float force = 1000f;

        // ⭐ 服务端启动：设定自动销毁时间
        public override void OnStartServer()
        {
            Invoke(nameof(DestroySelf), destroyAfter);
        }

        // ⭐ Start 在所有客户端都执行
        // 施加相同的力 → 本地物理模拟 → 无需同步位置
        void Start()
        {
            rigidBody.AddForce(transform.forward * force);
        }

        // ⭐ [Server] 只在服务端执行
        [Server]
        void DestroySelf()
        {
            NetworkServer.Destroy(gameObject);  // 销毁同步到所有客户端
        }

        // ⭐ [ServerCallback] 碰撞只在服务端检测
        [ServerCallback]
        void OnTriggerEnter(Collider other)
        {
            Debug.Log("Hit: " + other.name);
            if (other.transform.parent.TryGetComponent(out Tank tank))
            {
                --tank.health;  // SyncVar 自动同步到所有客户端
                if (tank.health == 0)
                    NetworkServer.RemovePlayerForConnection(
                        tank.netIdentity.connectionToClient,
                        RemovePlayerOptions.Destroy);

                DestroySelf();  // 销毁炮弹
            }
        }
    }
}
```

---

### Box.cs — 可破坏箱子（示例）

```csharp
// 展示了 NetworkBehaviour 的完整生命周期回调
public class Box : NetworkBehaviour
{
    public Rigidbody rigidBody;

    // 服务端启动：启用物理
    public override void OnStartServer()
    {
        rigidBody.isKinematic = false;
    }

    // 服务端停止：禁用物理
    public override void OnStopServer()
    {
        rigidBody.isKinematic = true;
    }

    // 以下回调留空，展示完整的生命周期接口
    public override void OnStartClient() { }
    public override void OnStopClient() { }
    public override void OnStartLocalPlayer() { }
    public override void OnStopLocalPlayer() { }
    public override void OnStartAuthority() { }
    public override void OnStopAuthority() { }
}
```

---

## 附录：Mirror 组件速查表

| 组件 | 挂载位置 | 作用 |
|:-----|:---------|:-----|
| `NetworkManager` | 场景空物体 | 管理连接、生成、场景切换 |
| `NetworkManagerHUD` | 同上 | 提供默认的 Host/Client UI |
| `KcpTransport` | 同上 | KCP 可靠 UDP 传输层 |
| `NetworkIdentity` | 网络预制体 | 标记物体为网络物体，分配 netId |
| `NetworkTransformReliable` | 网络预制体 | 可靠同步 Transform（TCP 风格） |
| `NetworkTransformUnreliable` | 网络预制体 | 不可靠同步 Transform（UDP 风格，更快） |
| `NetworkStartPosition` | 场景空物体 | 标记出生点 |
| `NetworkBehaviour` | 脚本基类 | 提供网络生命周期和 RPC 支持 |

---

> **参考资料**
>
> - Mirror 官方文档：https://mirror-networking.com/docs/
> - 示例源码：`Assets/Mirror/Examples/Tanks/`
> - Mirror GitHub：https://github.com/MirrorNetworking/Mirror
