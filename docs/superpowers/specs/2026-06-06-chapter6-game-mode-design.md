# 第六章：游戏模式设计文档

## 概述

为 TankDemo 联机坦克项目实现游戏模式系统，包含 FreeForAll（个人死斗）模式。玩家通过击杀获得分数，先达到目标击杀数或时间耗尽时游戏结束。

## 网络框架迁移记录

**原始设计**：基于 Photon Fusion（教程原文全部使用 Fusion API）
**实际实现**：Mirror Networking（Unity 6.3 LTS 兼容性更好，开源免费）

### Fusion → Mirror API 对照

| Fusion | Mirror | 说明 |
|--------|--------|------|
| `NetworkBehaviour` + `[Networked]` | `NetworkBehaviour` + `[SyncVar]` | 状态同步 |
| `Object.HasStateAuthority` | `isServer` | 服务器权限检查 |
| `Runner.Spawn(prefab, pos, rot, player)` | `Instantiate` + `NetworkServer.Spawn(obj, conn)` | 对象生成 |
| `Runner.Despawn(obj)` | `NetworkServer.Destroy(obj)` | 对象销毁 |
| `PlayerRef` | `NetworkConnectionToClient` / `int connectionId` | 玩家标识 |
| `Runner.ActivePlayers.Count()` | `NetworkServer.connections.Count` | 在线人数 |
| `FixedUpdateNetwork()` | `Update()` + `isServer` 守卫 | 服务器帧更新 |
| `[Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]` | `[Command]` | 客户端→服务器 |
| `[Rpc(RpcSources.StateAuthority, RpcTargets.All)]` | `[ClientRpc]` | 服务器→所有客户端 |
| `Runner.DeltaTime` | `Time.deltaTime` | 帧时间 |
| `NetworkBool` | `bool` | 布尔值 |
| `SimulationBehaviour` | `MonoBehaviour` | 非网络组件 |
| `INetworkRunnerCallbacks` | `NetworkManager` 子类 override | 网络回调 |

### 迁移原因

1. Photon Fusion 需要 Photon Cloud 服务，有并发用户数限制和费用
2. Mirror 开源免费，社区活跃，文档完善
3. Mirror 的 NetworkManager 提供完整的房间管理、场景同步功能
4. Unity 6.3 LTS 对 Mirror 兼容性更好

## 设计决策

| 决策 | 选择 | 理由 |
|------|------|------|
| 死亡事件机制 | C# static event 委托 | 轻量、无额外依赖、适合项目规模 |
| 玩家标识 | connectionId | Mirror 连接唯一整数 ID，简单直观 |
| 击杀者追踪 | Projectile 记录发射者 ID | 从源头传递，链路完整 |
| 重生机制 | 延迟 + 随机出生点 | 服务器控制，通过 SyncVar 同步状态 |
| 胜利条件 | 击杀数 + 时间限制 | scoreToWin=10, timeLimit=300s |
| 整体架构 | 拆分（GameManager + FreeForAllMode） | 职责清晰，便于扩展 |

## 文件结构

```
GamePlay/
├── GameMode/                    ← 新建目录
│   ├── FreeForAllMode.cs        ← 游戏规则/计分/胜利
│   └── GameManager.cs           ← 玩家生命周期/生成坦克
├── Tank/
│   ├── Function/
│   │   └── TankHealth.cs        ← 改动：加 attackerId、死亡事件
│   ├── Interface/
│   │   └── IDamageable.cs       ← 改动：TakeDamage 加 attackerId
│   └── TankFire.cs              ← 改动：传入 attackerId
├── Combat/
│   └── Projectile.cs            ← 改动：记录发射者 ID
└── TankNetworkController.cs     ← 改动：传入 connectionId
```

## 数据流

```
玩家A 开火
    ↓
TankNetworkController.CmdSendInput()
    → fire.ProcessFireServer(aimPoint, connectionToClient.connectionId)
    ↓
TankFire 生成 Projectile
    → projectile.Initialize(..., attackerConnectionId)
    ↓
Projectile 记录 attackerConnectionId
    → 命中 → target.TakeDamage(damage, attackerConnectionId)
    ↓
TankHealth.TakeDamage()
    → health = 0 → Die(attackerConnectionId)
    → OnTankDeath?.Invoke(victimId, killerId)
    ↓
FreeForAllMode.HandleTankDeath()
    → 计分 → 检查胜利 → 启动重生倒计时
    → RpcKillNotification()
    ↓
N 秒后 Respawn(spawnPosition)
    → 回满血 + 传送到随机出生点
```

## Mirror 同步策略

| 数据 | 同步方式 | 说明 |
|------|---------|------|
| health | 已有 SyncVar | 自动同步 |
| playerScores | SyncVar (int[]) | index 对应 connectionId |
| playerDeaths | SyncVar (int[]) | index 对应 connectionId |
| remainingTime | SyncVar (float) | 服务器倒计时同步 |
| isGameActive | SyncVar (bool) | 控制 UI 显示 |
| 击杀通知 | ClientRpc | 广播给所有人 |
| 游戏结束 | ClientRpc | 广播获胜者和分数 |

## 组件设计

### 1. IDamageable 接口改动

```csharp
public interface IDamageable
{
    float Health { get; }
    float MaxHealth { get; }
    bool Alive { get; }
    void TakeDamage(float damage, int attackerConnectionId);  // 新增参数
}
```

### 2. TankHealth 改动

**新增字段：**
- `private int ownerConnectionId` — 在 `OnStartServer()` 中通过 `connectionToClient.connectionId` 获取
- `public static event Action<int, int> OnTankDeath` — 参数为 (victimConnectionId, killerConnectionId)

**TakeDamage 变化：**
- 签名加 `int attackerConnectionId`
- 服务器守卫不变：`if (NetworkServer.active && !isServer) return`
- 死亡时传入 attackerId：`Die(attackerConnectionId)`

**Die 变化：**
- 签名加 `int killerConnectionId`
- 服务器端触发事件：`OnTankDeath?.Invoke(ownerConnectionId, killerConnectionId)`
- 网络模式调用 `DieRpc()`，单机模式调用 `DieLocal()`

**Respawn 变化：**
- 签名改为 `Respawn(Vector3 spawnPosition)`
- 服务器守卫：`if (NetworkServer.active && !isServer) return`
- 重置 health、传送位置、清零 Rigidbody 速度

### 3. Projectile 改动

**新增字段：**
- `private int attackerConnectionId`

**Initialize 变化：**
- 签名加 `int attackerId`，赋值给 `attackerConnectionId`

**OnHit 变化：**
- 调用 `target.TakeDamage(damage, attackerConnectionId)`

### 4. TankFire 改动

**ProcessFireServer 变化：**
- 签名加 `int attackerConnectionId`
- 生成弹丸后调用 `Initialize(..., attackerConnectionId)`

### 5. TankNetworkController 改动

**CmdSendInput 变化：**
- 调用 `fire.ProcessFireServer(aimPoint, connectionToClient.connectionId)`

### 6. FreeForAllMode（新建）

**类型：** `NetworkBehaviour`

**配置字段（SerializeField）：**
- `int scoreToWin = 10`
- `float timeLimit = 300f`
- `float respawnDelay = 3f`
- `Transform[] spawnPoints`

**同步字段（SyncVar）：**
- `int[] playerScores` — 最大 16 人
- `int[] playerDeaths`
- `float remainingTime`
- `bool isGameActive`

**公开属性：**
- `bool IsGameActive`
- `float RemainingTime`
- `int[] PlayerScores`
- `int ScoreToWin`
- `int GetScore(int connectionId)`

**服务器逻辑：**
- `OnStartServer()` — 初始化数组、订阅 `TankHealth.OnTankDeath`
- `Update()` — 服务器端倒计时，时间耗尽触发 `EndGame()`
- `HandleTankDeath(int victimId, int killerId)` — 计分、广播击杀通知、启动重生、检查胜利
- `RespawnTank(int connectionId)` — 协程等待 respawnDelay 秒，通过 `NetworkServer.connections` 找到坦克，调用 `Respawn(spawnPosition)`
- `CheckWinCondition()` — 检查击杀数或时间
- `EndGame()` — 设置 isGameActive=false，广播游戏结束
- `GetWinner()` — 返回击杀数最高的 connectionId

**ClientRpc：**
- `RpcKillNotification(int killerId, int victimId)` — 击杀通知
- `RpcGameEnd(int winnerId, int winnerScore)` — 游戏结束

### 7. GameManager（新建）

**类型：** `NetworkBehaviour`

**配置字段（SerializeField）：**
- `GameObject tankPrefab`
- `Transform[] spawnPoints`
- `FreeForAllMode gameMode`

**服务器逻辑：**
- `OnStartServer()` — 注册 `NetworkServer.OnConnectedEvent` / `OnDisconnectedEvent`
- `OnPlayerConnected(NetworkConnectionToClient conn)` — 调用 `SpawnTankForPlayer(conn)`
- `OnPlayerDisconnected(NetworkConnectionToClient conn)` — 清理
- `SpawnTankForPlayer(NetworkConnectionToClient conn)` — 随机出生点生成坦克，`NetworkServer.Spawn(tank, conn)` 分配控制权

## 玩家加入/离开流程

```
服务器启动
    ↓
OnStartServer() → 注册回调
    ↓
玩家A连接
    ↓
OnPlayerConnected → SpawnTankForPlayer(A)
    → 随机出生点生成坦克
    → NetworkServer.Spawn(tank, connA)
    → 客户端A: isLocalPlayer = true
    ↓
玩家B连接
    → 同样流程
    ↓
两辆坦克在场，开始对战
```

## 单机模式兼容

TankHealth 的改动保持单机兼容：
- `NetworkServer.active && !isServer` 检查不变
- 静态事件 `OnTankDeath` 在单机下也可触发（如果有订阅者）
- `Respawn(Vector3)` 在单机下直接执行

FreeForAllMode 和 GameManager 是纯网络组件，单机模式不挂载。

## UI 支持（第七章对接）

FreeForAllMode 暴露以下数据供 UI 读取：
- `IsGameActive` — 是否在游戏中
- `RemainingTime` — 剩余时间（格式 mm:ss）
- `GetScore(connectionId)` — 某玩家击杀数
- `RpcKillNotification` — 击杀通知（后续接滚动提示）
- `RpcGameEnd` — 游戏结束（后续接结算面板）

第六章用 Debug.Log 验证逻辑，UI 实现在第七章完成。

## 不需要改动的文件

- `BattleHUD.cs` — Health/MaxHealth 接口不变
- `TankMovement.cs` — 移动逻辑无关
- `TankTurrent.cs` — 炮塔逻辑无关
- `TankInputSystem.cs` — 输入逻辑无关
- `TankConfig.cs` — 配置无关
- `TankController.cs` — 单机控制器无关
