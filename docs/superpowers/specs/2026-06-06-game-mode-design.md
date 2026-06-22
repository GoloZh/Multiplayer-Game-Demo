# Game Mode Design — FreeForAllMode (第六章)

**日期**: 2026-06-06
**状态**: 设计完成，待实施
**范围**: 最小可用版本 — 计分、重生、胜利条件

---

## 1. 目标

实现个人死斗（Free-for-All）游戏模式，让 demo 从"能跑"变成"能玩"：

- 玩家击杀他人 → +1 分
- 死亡后 3 秒自动重生
- 胜利条件：先到 10 杀 或 5 分钟倒计时结束
- 支持单机测试和联机对战（`NetworkServer.active` 区分）

## 2. 前置条件：攻击者追踪链路

当前 `IDamageable.TakeDamage(damage)` 不知道谁打的。需要在整条链路中传递 `attackerConnectionId`。

### 2.1 IDamageable 接口

```csharp
// 修改前
void TakeDamage(float damage);

// 修改后
void TakeDamage(float damage, int attackerConnectionId);
```

### 2.2 数据流

```
TankNetworkController.CmdSendInput
    → fire.ProcessFireServer(aimPoint, connectionToClient.connectionId)
        → Projectile.Initialize(dir, spd, dmg, dist, attackerConnectionId)
            → OnHit → target.TakeDamage(damage, attackerConnectionId)
                → TankHealth.TakeDamage → Die(killerId)
                    → static OnTankDeath(victimId, killerId)
```

### 2.3 受影响文件

| 文件 | 改动 |
|------|------|
| `IDamageable.cs` | `TakeDamage` 加 `int attackerConnectionId` 参数 |
| `Projectile.cs` | `Initialize` 加 `attackerId` 字段，`OnHit` 传递 |
| `TankFire.cs` | `Fire`/`ProcessFireServer` 加 `attackerId` 参数 |
| `TankNetworkController.cs` | `CmdSendInput` 传 `connectionToClient.connectionId` |
| `TankController.cs` | 单机模式传 `0` 作为 attackerId（单机唯一玩家） |
| `TankHealth.cs` | `TakeDamage` 接收 `attackerId`，`Die` 记录 killerId |

---

## 3. FreeForAllMode 组件

### 3.1 职责

- 订阅 `TankHealth.OnTankDeath` 静态事件
- 管理计分数组（按 connectionId 索引）
- 服务器每帧递减倒计时
- 检查胜利条件（分数达标 / 时间用尽）
- 协程驱动重生（3 秒后传送 + 重置血量）
- `ClientRpc` 广播击杀通知和游戏结束

### 3.2 网络同步

| 数据 | 同步方式 | 说明 |
|------|---------|------|
| `int[] playerScores` | `[SyncVar]` | 客户端可读，用于 HUD 显示 |
| `int[] playerDeaths` | `[SyncVar]` | 统计用 |
| `float remainingTime` | `[SyncVar]` | 客户端可读，用于 HUD 倒计时 |
| `bool isGameActive` | `[SyncVar]` | 客户端可读 |
| 击杀通知 | `[ClientRpc]` | 一次性广播 |
| 游戏结束 | `[ClientRpc]` | 广播 winnerId + score |

### 3.3 关键流程

```
TankHealth.OnTankDeath(victimId, killerId) 触发
    ↓
FreeForAllMode.HandleTankDeath(victimId, killerId)
    ├── playerScores[killerId]++
    ├── playerDeaths[victimId]++
    ├── RpcKillNotification(killerId, victimId)
    ├── StartCoroutine(RespawnTank(victimId))
    └── if (CheckWinCondition()) → EndGame()
                                      ├── isGameActive = false
                                      └── RpcGameEnd(winnerId, winnerScore)
```

### 3.4 重生逻辑

```csharp
private IEnumerator RespawnTank(int connectionId)
{
    yield return new WaitForSeconds(respawnDelay);

    TankHealth tankHealth = null;

    if (NetworkServer.active)
    {
        // 联机模式：通过 connectionId 查找
        if (NetworkServer.connections.TryGetValue(connectionId, out var conn))
            tankHealth = conn.identity.GetComponent<TankHealth>();
    }
    else
    {
        // 单机模式：直接查找场景中唯一的 TankHealth
        tankHealth = FindAnyObjectByType<TankHealth>();
    }

    if (tankHealth != null)
    {
        Transform spawn = spawnPoints[Random.Range(0, spawnPoints.Length)];
        tankHealth.Respawn(spawn.position);
    }
}
```

### 3.5 配置参数

| 参数 | 默认值 | 说明 |
|------|--------|------|
| `scoreToWin` | 10 | 胜利所需击杀数 |
| `timeLimit` | 300 | 每局时间限制（秒） |
| `respawnDelay` | 3 | 重生延迟（秒） |
| `spawnPoints` | — | 场景中的重生点 Transform 数组 |

### 3.6 单机/联机兼容

```csharp
// TankHealth 中的静态事件
public static event System.Action<int, int> OnTankDeath;

// 单机模式：victimId = 0, killerId = 0（唯一玩家，使用 connectionId=0）
// 联机模式：victimId = connectionId, killerId = attackerConnectionId

// FreeForAllMode 事件订阅：两种模式都订阅
private void Start()
{
    // 单机模式：NetworkServer.active = false，OnStartServer 不会调用
    // 联机模式：OnStartServer 会调用
    // 两种模式都订阅事件（去重安全）
    TankHealth.OnTankDeath += HandleTankDeath;
    InitializeState();
}

public override void OnStartServer()
{
    InitializeState();
}

private bool initialized = false;
private void InitializeState()
{
    if (initialized) return;
    initialized = true;
    playerScores = new int[MAX_PLAYERS];
    playerDeaths = new int[MAX_PLAYERS];
    remainingTime = timeLimit;
    isGameActive = true;
}

// FreeForAllMode 中兼容处理
private void HandleTankDeath(int victimId, int killerId)
{
    if (killerId >= 0 && killerId < MAX_PLAYERS)
        playerScores[killerId]++;
    if (victimId >= 0 && victimId < MAX_PLAYERS)
        playerDeaths[victimId]++;

    // 重生协程在单机模式下也能工作（直接操作 TankHealth）
    StartCoroutine(RespawnTank(victimId));
}
```

---

## 4. TankHealth 改动

### 4.1 新增静态事件

```csharp
// 事件签名：victimConnectionId, killerConnectionId
public static event System.Action<int, int> OnTankDeath;
```

### 4.2 Die 方法重构

```csharp
private int ownerConnectionId; // 在 OnStartServer 中设置

public override void OnStartServer()
{
    ownerConnectionId = connectionToClient.connectionId;
}

private void Die(int killerConnectionId)
{
    // 事件在两种模式下都触发（单机模式 ownerConnectionId=0）
    OnTankDeath?.Invoke(ownerConnectionId, killerConnectionId);

    if (NetworkServer.active)
    {
        DieRpc();
    }
    else
    {
        DieLocal();
    }
}
```

### 4.3 Respawn 方法增强

```csharp
// 修改前
public void Respawn()
{
    if (NetworkServer.active && !isServer) return;
    health = maxHealth;
}

// 修改后
[Server]
public void Respawn(Vector3 spawnPosition)
{
    health = maxHealth;
    transform.position = spawnPosition;
    var rb = GetComponent<Rigidbody>();
    if (rb != null)
    {
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
    }
}
```

---

## 5. BattleHUD 扩展

### 5.1 新增 UI 元素

| 元素 | 类型 | 数据来源 |
|------|------|---------|
| `scoreText` | TextMeshProUGUI | `FreeForAllMode.GetScore(localPlayerId)` |
| `timerText` | TextMeshProUGUI | `FreeForAllMode.RemainingTime` |
| `killFeedContainer` | Transform | 接收击杀通知 |

### 5.2 数据获取方式

```csharp
private FreeForAllMode gameMode;

private void UpdateGameMode()
{
    if (gameMode == null)
        gameMode = FindAnyObjectByType<FreeForAllMode>();
}

private void UpdateScore()
{
    if (gameMode == null) return;
    int localId = GetLocalConnectionId();
    scoreText.text = $"分数: {gameMode.GetScore(localId)}/{gameMode.ScoreToWin}";
    timerText.text = FormatTime(gameMode.RemainingTime);
}

private int GetLocalConnectionId()
{
    // 联机模式
    var localPlayer = NetworkClient.localPlayer;
    if (localPlayer != null)
        return localPlayer.connectionToClient.connectionId;
    // 单机模式
    return -1;
}
```

### 5.3 击杀通知

FreeForAllMode 通过 `ClientRpc` 广播击杀信息，BattleHUD 接收并显示：

```csharp
// FreeForAllMode 中
[ClientRpc]
private void RpcKillNotification(int killerId, int victimId)
{
    // BattleHUD 监听此事件或直接调用
    BattleHUD.Instance?.AddKillFeed(killerId, victimId);
}
```

---

## 6. 场景配置

### Battle_01 场景需要的对象

1. **NetworkManager** (已有)
   - Player Prefab = 坦克预制体
   - Registered Spawnable Prefabs = [坦克, 弹丸]
   - Auto Create Player = true

2. **GameMode** (新建空对象)
   - `FreeForAllMode` 组件
   - `spawnPoints` — 拖入场景中的重生点
   - `scoreToWin = 10`
   - `timeLimit = 300`
   - `respawnDelay = 3`

3. **SpawnPoints** (新建空对象)
   - 在地图上放置 4-6 个重生点
   - 位置分散，避免重生时扎堆

4. **BattleHUD** (已有，需扩展)
   - 增加 scoreText、timerText、killFeedContainer

---

## 7. 文件清单

| 操作 | 文件 | 改动量 |
|------|------|--------|
| 修改 | `IDamageable.cs` | +1 行参数 |
| 修改 | `Projectile.cs` | +1 字段，~3 行改动 |
| 修改 | `TankFire.cs` | +2 参数，~4 行改动 |
| 修改 | `TankNetworkController.cs` | +1 行传参 |
| 修改 | `TankController.cs` | +1 行传参 |
| 修改 | `TankHealth.cs` | +20 行（事件、Die 重构、Respawn 增强） |
| **新建** | `FreeForAllMode.cs` | ~120 行 |
| 修改 | `BattleHUD.cs` | +40 行（分数、时间、击杀通知） |

**总计：7 修改 + 1 新建 = 8 个文件**

---

## 8. 实施顺序

1. **Phase 1：攻击者追踪链路** — IDamageable → Projectile → TankFire → TankNetworkController → TankController → TankHealth
2. **Phase 2：游戏模式** — FreeForAllMode 新建
3. **Phase 3：UI 扩展** — BattleHUD 增加分数/时间/击杀通知
4. **Phase 4：场景配置** — GameMode 对象、重生点、NetworkManager 配置

---

## 9. 范围限制

- 不做 EventSystem（第二章后补）
- 不做 ObjectPool（第二章后补）
- 不做 MainMenuUI / GameResultUI（第七章后续）
- 不做 DamageSystem 静态工具类（第四章后续）
- 不做命中特效（第四章后续）
- 最大 16 人（硬编码数组大小）
