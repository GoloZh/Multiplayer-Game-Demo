# TankTheftAuto 示例项目架构分析

> 基于 Mirror Networking 框架的坦克多人联机示例项目
> 场景文件：`Assets/Mirror/Examples/TankTheftAuto/MirrorTankTheftAuto.unity`

---

## 一、项目概述

TankTheftAuto 是 Mirror 网络框架自带的示例项目，演示了以下核心功能：

- **网络同步**：位置、旋转、颜色的多人同步
- **Authority 模式**：服务器授权 vs 客户端授权的对比
- **Reliable vs Unreliable**：可靠传输与不可靠传输的区别
- **玩家控制**：基于 CharacterController 的移动方案
- **触发区域**：颜色切换的网络同步演示

---

## 二、场景层级结构

```
MirrorTankTheftAuto (场景)
├── Floor                         # 地板（静态物体）
│   ├── Plane                     # 平面网格
│   ├── Box Collider              # 碰撞体
│   └── Network Transform         # 网络变换同步
│
├── SpawnPoints                    # 出生点容器
│   ├── Spawn Point (0, 0, 0)     # 出生点 1
│   ├── Spawn Point (5, 0, 0)     # 出生点 2
│   ├── Spawn Point (0, 0, 5)     # 出生点 3
│   └── Spawn Point (5, 0, 5)     # 出生点 4
│
├── Tank Authority                 # 坦克权限演示区域
│   ├── Tank Reliable              # 可靠传输坦克（服务器授权）
│   └── Tank Unreliable            # 不可靠传输坦克（客户端授权）
│
├── Right Trigger                  # 右侧触发区域
│   └── Cube (绿色)
│
├── Forward Trigger                # 前方触发区域
│   └── Cube (黄色)
│
├── Left Trigger                   # 左侧触发区域
│   └── Cube (蓝色)
│
├── TankTheftAutoNetMan            # 网络管理器
│   ├── Network Manager            # Mirror 核心组件
│   ├── TankTheftAutoNetMan.cs     # 自定义管理脚本
│   └── HUD                        # 连接 UI
│
└── helloworld                     # 空物体（测试用）
```

---

## 三、核心脚本架构

### 3.1 TankTheftAutoNetMan.cs — 网络管理器

```
┌─────────────────────────────────────────────┐
│           TankTheftAutoNetMan                │
├─────────────────────────────────────────────┤
│ - isServer: bool                            │
│ - server: Transport                         │
│ - hudRect: Rect                             │
│ - maxConnections: int                       │
│ - maxConnectionsPerIp: int                  │
│ - exceptionDisconnect: bool                 │
│ - timeToOffline: float                      │
│ - disconnectInactive: bool                  │
│ - inactiveTimeout: float                    │
│ - sleepTimeout: int                         │
│ - _authenticator: Authenticator             │
├─────────────────────────────────────────────┤
│ + Awake()                                   │
│ + Start()                                   │
│ + LateUpdate()                              │
│ + OnDestroy()                               │
│ # OnApplicationQuit()                       │
│ - Initialize()                              │
│ - SetupHUD()                                │
│ + OnStartServer()          [Server]         │
│ + OnStartClient()          [Client]         │
│ + OnStartHost()            [Host]           │
│ + OnStopServer()           [Server]         │
│ + OnStopClient()           [Client]         │
│ + OnStopHost()             [Host]           │
│ + OnClientConnect()        [Client]         │
│ + OnClientDisconnect()     [Client]         │
│ + OnServerConnect()        [Server]         │
│ + OnServerDisconnect()     [Server]         │
│ + OnServerAddPlayer()      [Server]         │
│ + OnServerError()          [Server]         │
│ + OnClientError()          [Client]         │
│ + OnServerChangeScene()    [Server]         │
│ + OnClientChangeScene()    [Client]         │
│ + OnClientSceneChanged()   [Client]         │
│ + OnServerSceneChanged()   [Server]         │
│ + OnServerReady()          [Server]         │
│ + OnClientNotReady()       [Client]         │
│ + OnServerAuthenticate()   [Server]         │
│ + OnClientAuthenticate()   [Client]         │
│ + StartHost()                               │
│ + StartServer()                             │
│ + StartClient()                             │
│ + StopHost()                                │
│ + StopServer()                              │
│ + StopClient()                              │
│ + Shutdown()                                │
│ + UnRegisterClientConnections()             │
│ + RegisterClientConnections()               │
│ + GetStartPosition()                        │
└─────────────────────────────────────────────┘
```

**关键设计点：**
- 继承自 Mirror 的 `NetworkManager`
- 使用事件驱动架构，通过 `virtual` 方法暴露生命周期钩子
- 支持 Host/Server/Client 三种运行模式
- 内置 HUD 界面用于快速连接测试
- 支持出生点随机选择（`GetStartPosition`）

---

### 3.2 TankAuthority.cs — 坦克控制器（核心）

```
┌─────────────────────────────────────────────────────────────┐
│                      TankAuthority                           │
├─────────────────────────────────────────────────────────────┤
│ <<Serializable>> RuntimeData                                 │
│   - moveX, moveY: float          移动输入                    │
│   - isGrounded: bool             是否着地                    │
│   - clientMoveInput: Vector3     客户端输入                   │
│   - lookRotation: Quaternion     朝向旋转                    │
│   - mouseSensitivity: float      鼠标灵敏度                  │
│   - groundState: GroundState     地面状态                    │
│   - controllerUI: ControllerUI   UI 引用                     │
├─────────────────────────────────────────────────────────────┤
│ - useAdditive: bool              使用累加旋转                 │
│ - additiveRotation: Quaternion   累加旋转值                   │
│ - movement: Vector3              移动向量                     │
│ - controller: CharacterController 角色控制器                  │
│ - MainCamera: GameObject         主摄像机引用                 │
│ - RuntimeData runtimeData        运行时数据                   │
├─────────────────────────────────────────────────────────────┤
│ + OnStartAuthority()             获得权限时初始化              │
│ - Rotate()                       处理旋转逻辑                 │
│ - Move()                         处理移动逻辑                 │
│ + OnTriggerEnter()               触发器进入事件               │
│ + OnTriggerExit()                触发器退出事件               │
│ + AddColor()                     添加颜色（ServerRpc）        │
│ - UpdateColor()                  更新颜色（SyncVar回调）      │
└─────────────────────────────────────────────────────────────┘
```

**关键设计点：**
- 使用 `CharacterController` 而非 `Rigidbody` 进行移动
- 实现了客户端预测（Client Prediction）机制
- `onlySyncOnChange` 优化：仅在数据变化时同步
- `isServer` 字段区分服务器/客户端逻辑路径
- 颜色同步通过 `[SyncVar]` 实现

---

## 四、Prefab 架构对比

### 4.1 Player (Capsule 角色)

```
PlayerReliable / PlayerUnreliable
└── Root (Capsule)
    ├── NetworkIdentity          # 网络身份标识
    │   ├── sceneId: 唯一场景ID
    │   └── visibility: 0 (可见性模式)
    ├── CharacterController      # 角色控制器（已禁用，由脚本控制）
    │   ├── Height: 2
    │   ├── Radius: 0.5
    │   └── SlopeLimit: 45°
    ├── CapsuleCollider          # 碰撞体
    ├── Rigidbody                # 刚体（Kinematic模式）
    ├── NetworkTransformReliable # 网络变换同步
    ├── RandomColorSync          # 颜色同步脚本
    └── PlayerController         # 玩家控制器（已禁用）
        └── Capsule (子物体)
            └── Visor (子物体)
```

### 4.2 Tank (坦克模型)

```
TankReliable / TankUnreliable
├── Body                        # 坦克主体
│   ├── NetworkIdentity
│   ├── NetworkTransformReliable/Unreliable
│   ├── TankAuthority           # 坦克控制脚本
│   └── Rigidbody (Kinematic)
│
├── Turret                      # 炮塔（子物体）
│   └── Barrel                  # 炮管（子物体）
│       ├── BoxCollider (Trigger)  # 炮管碰撞体
│       └── TankAuthority       # 炮管控制脚本
│
├── Visor                       # 视觉指示器
│
├── CannonBall                  # 炮弹（已禁用）
│   └── NetworkIdentity
│
└── CannonBallSpawnPoint        # 炮弹生成点
```

---

## 五、网络同步架构

### 5.1 同步数据流

```
┌──────────────────────────────────────────────────────────────┐
│                     同步数据流                                 │
├──────────────────────────────────────────────────────────────┤
│                                                              │
│   [Server]                    [Client]                       │
│      │                           │                           │
│      │    ┌─────────────────┐    │                           │
│      │    │  NetworkTransform│    │                           │
│      │    │  (Reliable/      │    │                           │
│      │    │   Unreliable)    │    │                           │
│      │    └────────┬────────┘    │                           │
│      │             │             │                           │
│      │    ┌────────▼────────┐    │                           │
│      │    │  SyncVar Hook   │    │                           │
│      │    │  (颜色、状态)   │    │                           │
│      │    └────────┬────────┘    │                           │
│      │             │             │                           │
│      │    ┌────────▼────────┐    │                           │
│      │    │  ServerRpc      │◄───┼── 客户端请求              │
│      │    │  (AddColor)     │    │                           │
│      │    └────────┬────────┘    │                           │
│      │             │             │                           │
│      │    ┌────────▼────────┐    │                           │
│      │    │  ClientRpc      │────┼──► 服务器广播              │
│      │    │  (UpdateColor)  │    │                           │
│      │    └─────────────────┘    │                           │
│      │                           │                           │
└──────────────────────────────────────────────────────────────┘
```

### 5.2 Reliable vs Unreliable 对比

| 特性 | Reliable | Unreliable |
|------|----------|------------|
| 传输协议 | TCP-like (可靠) | UDP (不可靠) |
| 数据包保证 | 保证到达 | 可能丢失 |
| 顺序保证 | 保证顺序 | 不保证顺序 |
| 延迟 | 较高 | 较低 |
| 适用场景 | 关键状态（颜色、生命值） | 频繁更新（位置、旋转） |
| 示例组件 | `NetworkTransformReliable` | `NetworkTransformUnreliable` |

---

## 六、Authority 权限模型

### 6.1 服务器授权模式（Server Authority）

```
┌─────────────────────────────────────────────────────────┐
│                 Server Authority 模式                     │
├─────────────────────────────────────────────────────────┤
│                                                         │
│   [Client A]                [Server]                [Client B]
│       │                        │                        │
│       │  1. 发送输入            │                        │
│       ├───────────────────────►│                        │
│       │                        │                        │
│       │                2. 验证并执行                     │
│       │                   物理计算                       │
│       │                        │                        │
│       │                3. 同步结果                       │
│       │◄───────────────────────┼───────────────────────►│
│       │                        │                        │
│   4. 插值平滑                                         4. 插值平滑
│                                                         │
└─────────────────────────────────────────────────────────┘
```

**特点：**
- 服务器是权威来源
- 客户端发送输入，服务器计算结果
- 防止作弊，但延迟较高
- 使用 `syncDirection: ServerToClient`

### 6.2 客户端授权模式（Client Authority）

```
┌─────────────────────────────────────────────────────────┐
│                 Client Authority 模式                     │
├─────────────────────────────────────────────────────────┤
│                                                         │
│   [Client A]                [Server]                [Client B]
│       │                        │                        │
│       │  1. 本地计算并执行      │                        │
│       │     物理移动            │                        │
│       │                        │                        │
│       │  2. 发送状态            │                        │
│       ├───────────────────────►│                        │
│       │                        │                        │
│       │                3. 转发给其他玩家                  │
│       │                        ├───────────────────────►│
│       │                        │                        │
│   4. 本地预测完成                                     4. 插值平滑
│                                                         │
└─────────────────────────────────────────────────────────┘
```

**特点：**
- 客户端自己计算移动
- 服务器仅转发状态
- 响应快，但可能被作弊
- 使用 `syncDirection: ClientToServer`

---

## 七、触发系统设计

### 7.1 Trigger Zone 工作流程

```
┌─────────────────────────────────────────────────────────────┐
│                    Trigger Zone 流程                         │
├─────────────────────────────────────────────────────────────┤
│                                                             │
│   ┌──────────┐    OnTriggerEnter    ┌──────────────────┐    │
│   │  Player  │────────────────────►│  Right Trigger    │    │
│   │  / Tank  │                     │  (BoxCollider,    │    │
│   └──────────┘                     │   IsTrigger=true) │    │
│        │                           └────────┬─────────┘    │
│        │                                    │              │
│        │                           ┌────────▼─────────┐    │
│        │                           │  AddColor()      │    │
│        │                           │  [ServerRpc]     │    │
│        │                           └────────┬─────────┘    │
│        │                                    │              │
│        │                           ┌────────▼─────────┐    │
│        │◄──────────────────────────│  SyncVar Hook    │    │
│        │                           │  UpdateColor()   │    │
│        │                           └──────────────────┘    │
│        │                                                   │
│   颜色改变（同步到所有客户端）                               │
│                                                             │
└─────────────────────────────────────────────────────────────┘
```

### 7.2 颜色对应关系

| 触发器 | 颜色 | RGB |
|--------|------|-----|
| Right Trigger | 绿色 | (0, 255, 0) |
| Forward Trigger | 黄色 | (255, 255, 0) |
| Left Trigger | 蓝色 | (0, 0, 255) |

---

## 八、移动系统架构

### 8.1 输入处理流程

```
┌─────────────────────────────────────────────────────────────┐
│                    移动输入处理流程                           │
├─────────────────────────────────────────────────────────────┤
│                                                             │
│   ┌──────────────┐                                          │
│   │  键盘/鼠标   │                                          │
│   └──────┬───────┘                                          │
│          │                                                  │
│   ┌──────▼───────┐    ┌──────────────┐    ┌─────────────┐  │
│   │ GetAxis()    │───►│ Move()       │───►│ Character   │  │
│   │ 获取输入     │    │ 计算移动向量  │    │ Controller  │  │
│   └──────────────┘    └──────────────┘    │ .Move()     │  │
│                                           └─────────────┘  │
│   ┌──────────────┐    ┌──────────────┐                     │
│   │ Mouse X/Y   │───►│ Rotate()     │                     │
│   │ 鼠标输入     │    │ 计算旋转     │                     │
│   └──────────────┘    └──────────────┘                     │
│                                                             │
└─────────────────────────────────────────────────────────────┘
```

### 8.2 键位映射

| 键位 | 功能 | KeyCode |
|------|------|---------|
| W | 前进 | 119 |
| S | 后退 | 115 |
| A | 左移 | 97 |
| D | 右移 | 100 |
| Q | 左转 | 113 |
| E | 右转 | 101 |
| Space | 跳跃 | 32 |
| M | 鼠标转向 | 109 |
| R | 自动跑步 | 114 |
| U | 切换UI | 117 |

---

## 九、组件依赖关系图

```
┌─────────────────────────────────────────────────────────────────┐
│                     组件依赖关系图                                │
├─────────────────────────────────────────────────────────────────┤
│                                                                 │
│   ┌─────────────────┐                                           │
│   │ NetworkIdentity │ ◄── 所有网络物体必备                       │
│   └────────┬────────┘                                           │
│            │                                                    │
│   ┌────────▼────────┐    ┌──────────────────┐                   │
│   │NetworkTransform │    │  TankAuthority   │                   │
│   │(Reliable/       │◄───┤  或 PlayerCtrl   │                   │
│   │ Unreliable)     │    └────────┬─────────┘                   │
│   └─────────────────┘             │                             │
│                                   │                             │
│                    ┌──────────────┼──────────────┐              │
│                    │              │              │              │
│            ┌───────▼──────┐ ┌────▼────┐ ┌──────▼───────┐      │
│            │Character     │ │SyncVar  │ │ ServerRpc /  │      │
│            │Controller    │ │(Color)  │ │ ClientRpc    │      │
│            └──────────────┘ └─────────┘ └──────────────┘      │
│                                                                 │
│   ┌─────────────────┐    ┌──────────────────┐                   │
│   │  Rigidbody      │    │  CapsuleCollider │                   │
│   │  (Kinematic)    │    │  (物理碰撞)      │                   │
│   └─────────────────┘    └──────────────────┘                   │
│                                                                 │
└─────────────────────────────────────────────────────────────────┘
```

---

## 十、关键设计模式总结

### 10.1 使用的设计模式

| 模式 | 应用位置 | 说明 |
|------|----------|------|
| **组件模式** | 整体架构 | 每个功能独立为组件，可自由组合 |
| **观察者模式** | SyncVar/Callbacks | 数据变化自动通知 |
| **命令模式** | ServerRpc | 客户端请求封装为命令 |
| **状态模式** | GroundState | 地面状态机管理 |
| **策略模式** | Reliable/Unreliable | 不同同步策略可切换 |

### 10.2 Mirror 核心概念映射

| Mirror 概念 | 对应组件/方法 | 作用 |
|-------------|--------------|------|
| NetworkIdentity | `NetworkIdentity` | 标识网络物体 |
| NetworkTransform | `NetworkTransformReliable/Unreliable` | 同步 Transform |
| SyncVar | `[SyncVar]` 属性 | 服务器权威变量同步 |
| ServerRpc | `[ServerRpc]` 方法 | 客户端调用服务器方法 |
| ClientRpc | `[ClientRpc]` 方法 | 服务器调用客户端方法 |
| Authority | `hasAuthority` | 控制权限判断 |
| Spawn | `NetworkServer.Spawn()` | 注册网络物体 |
| NetworkManager | `TankTheftAutoNetMan` | 管理连接和生命周期 |

---

## 十一、文件清单

| 文件路径 | 类型 | 说明 |
|----------|------|------|
| `MirrorTankTheftAuto.unity` | Scene | 主场景文件 |
| `Scripts/TankAuthority.cs` | C# | 坦克控制与同步脚本 |
| `Scripts/TankTheftAutoNetMan.cs` | C# | 网络管理器脚本 |
| `Prefabs/TankReliable.prefab` | Prefab | 可靠传输坦克预制体 |
| `Prefabs/TankUnreliable.prefab` | Prefab | 不可靠传输坦克预制体 |
| `Prefabs/PlayerReliable.prefab` | Prefab | 可靠传输玩家预制体 |
| `Prefabs/PlayerUnreliable.prefab` | Prefab | 不可靠传输玩家预制体 |
| `Materials/MaterialPlayer.mat` | Material | 玩家材质 |
| `Materials/MaterialTrigger.mat` | Material | 触发器材质 |
| `MirrorTankTheftAuto/LightingData.asset` | Asset | 光照数据 |

---

## 十二、对 TankDemo 项目的参考价值

### 可借鉴的设计

1. **Authority 分离**：服务器/客户端权限的清晰划分
2. **SyncVar 钩子**：颜色同步的实现方式
3. **触发区域系统**：网络触发器的设计模式
4. **NetworkManager 扩展**：生命周期事件的使用方式

### 可复用的组件

1. `TankAuthority.cs` — 可修改为坦克控制器的基础
2. `TankTheftAutoNetMan.cs` — 网络管理器的参考实现
3. Prefab 结构 — 网络物体的配置方式

### 需要改进的点

1. 缺少射击系统
2. 缺少生命值系统
3. 缺少 UI 系统
4. 没有使用 Unity Input System

---

*文档生成时间：2026-06-04*
*基于 Mirror 源码示例分析*
