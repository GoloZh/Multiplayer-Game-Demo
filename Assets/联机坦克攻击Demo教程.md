# 联机坦克攻击 Demo 完整教程

## 目录

- [第一章：环境准备与项目搭建](#第一章环境准备与项目搭建)
- [第二章：核心框架开发](#第二章核心框架开发)
- [第三章：坦克系统开发](#第三章坦克系统开发)
- [第四章：战斗系统开发](#第四章战斗系统开发)
- [第五章：网络系统开发](#第五章网络系统开发)
- [第六章：游戏模式开发](#第六章游戏模式开发)
- [第七章：UI系统开发](#第七章ui系统开发)
- [第八章：联调测试与发布](#第八章联调测试与发布)

***

# 第一章：环境准备与项目搭建

## 1.1 安装Unity 6.3 LTS

### 步骤1：下载Unity Hub

1. 访问 <https://unity.com/download>
2. 下载并安装Unity Hub

### 步骤2：安装Unity 6.3 LTS

1. 打开Unity Hub
2. 点击 "Installs" → "Install Editor"
3. 选择 "Unity 6.3 LTS"
4. 勾选以下模块：
   - Windows Build Support
   - Android Build Support (如需移动端)
5. 点击 "Install"

### 步骤3：创建项目

1. 点击 "New Project"
2. 选择 "3D (URP)" 模板
3. 设置项目名称：`TankAssaultDemo`
4. 选择保存位置
5. 点击 "Create project"

## 1.2 配置URP渲染管线

### 步骤1：检查URP设置

1. 打开 `Edit` → `Project Settings` → `Graphics`
2. 确认 "Scriptable Render Pipeline Settings" 已设置为URP资产

### 步骤2：创建URP资产（如不存在）

1. 在Project窗口右键 → `Create` → `Rendering` → `URP Asset (with Universal Renderer)`
2. 命名为 `URPSettings`
3. 将其拖入 `Graphics` 设置中

### 步骤3：配置URP质量

1. 打开 `Edit` → `Project Settings` → `Quality`
2. 为不同平台设置不同质量级别

## 1.3 安装Mirror Networking

### 步骤1：获取Mirror

1. 访问 <https://github.com/MirrorNetworking/Mirror>
2. 在Releases页面下载最新 `.unitypackage` 文件
3. 在Unity中 `Assets` → `Import Package` → `Custom Package` 导入

### 步骤2：配置Mirror

1. 导入后，Unity菜单栏会自动出现 `Tools` → `Mirror` 菜单
2. 确认 `Mirror` 文件夹已出现在 `Assets/Mirror/` 目录下

### 步骤3：验证安装

1. 打开 `Window` → `Package Manager`
2. 确认无编译错误
3. 在 `Assets/Mirror/Examples/` 中可以查看Mirror自带的示例项目

## 1.4 配置Addressables

### 步骤1：安装Addressables

1. 打开 `Window` → `Package Manager`
2. 搜索 "Addressables"
3. 点击 "Install"

### 步骤2：初始化Addressables

1. 打开 `Window` → `Asset Management` → `Addressables` → `Groups`
2. 点击 "Create Addressables Settings"

### 步骤3：配置Addressables组

1. 在Groups窗口中，你会看到默认的 "Default Local Group"
2. 右键 → `Create` → `Addressables Group` 创建新组：
   - `TankAssets` - 坦克资源
   - `UIAssets` - UI资源
   - `VFXAssets` - 特效资源

## 1.5 创建项目目录结构

### 步骤1：创建目录

在 `Assets` 文件夹下创建以下结构：

```
Assets/
├── _Project/
│   ├── Scripts/
│   │   ├── Core/
│   │   │   ├── EventSystem/
│   │   │   ├── NetworkSystem/
│   │   │   └── ResourceSystem/
│   │   ├── Gameplay/
│   │   │   ├── Tank/
│   │   │   ├── Combat/
│   │   │   └── GameMode/
│   │   ├── Presentation/
│   │   │   ├── UI/
│   │   │   └── VFX/
│   │   └── Infrastructure/
│   │       ├── ObjectPool/
│   │       └── Utilities/
│   ├── Prefabs/
│   │   ├── Tank/
│   │   ├── Projectile/
│   │   ├── VFX/
│   │   └── UI/
│   ├── Materials/
│   ├── Textures/
│   ├── Configs/
│   └── Scenes/
```

### 步骤2：创建基础场景

1. 保存当前场景为 `MainMenu` 到 `_Project/Scenes/`
2. 创建新场景 `Battle_01`

***

# 第二章：核心框架开发

## 2.1 单例基类

### 文件：`_Project/Scripts/Infrastructure/Utilities/Singleton.cs`

```csharp
using UnityEngine;

/// <summary>
/// MonoBehaviour单例基类
/// </summary>
public abstract class Singleton<T> : MonoBehaviour where T : MonoBehaviour
{
    private static T instance;
    private static readonly object lockObj = new object();
    private static bool applicationIsQuitting = false;

    public static T Instance
    {
        get
        {
            if (applicationIsQuitting)
            {
                Debug.LogWarning($"[Singleton] Instance of {typeof(T)} already destroyed on application quit.");
                return null;
            }

            lock (lockObj)
            {
                if (instance == null)
                {
                    instance = FindObjectOfType<T>();

                    if (instance == null)
                    {
                        GameObject singletonObj = new GameObject();
                        instance = singletonObj.AddComponent<T>();
                        singletonObj.name = $"[Singleton] {typeof(T)}";
                        DontDestroyOnLoad(singletonObj);
                    }
                }
                return instance;
            }
        }
    }

    protected virtual void Awake()
    {
        if (instance == null)
        {
            instance = this as T;
            DontDestroyOnLoad(gameObject);
        }
        else if (instance != this)
        {
            Destroy(gameObject);
        }
    }

    protected virtual void OnApplicationQuit()
    {
        applicationIsQuitting = true;
    }
}
```

## 2.2 事件系统

### 文件：`_Project/Scripts/Core/EventSystem/GameEvents.cs`

```csharp
using UnityEngine;

/// <summary>
/// 游戏事件基类
/// </summary>
public abstract class GameEvent
{
    public float Timestamp { get; private set; }

    public GameEvent()
    {
        Timestamp = Time.time;
    }
}

/// <summary>
/// 坦克生成事件
/// </summary>
public class TankSpawnEvent : GameEvent
{
    public int TankId;
    public Vector3 Position;
    public int PlayerId;
}

/// <summary>
/// 坦克死亡事件
/// </summary>
public class TankDeathEvent : GameEvent
{
    public int TankId;
    public int KillerId;
    public Vector3 DeathPosition;
}

/// <summary>
/// 伤害事件
/// </summary>
public class DamageEvent : GameEvent
{
    public int AttackerId;
    public int TargetId;
    public float Damage;
    public Vector3 HitPoint;
}

/// <summary>
/// 开火事件
/// </summary>
public class WeaponFireEvent : GameEvent
{
    public int TankId;
    public Vector3 FirePosition;
    public Vector3 FireDirection;
}

/// <summary>
/// 游戏开始事件
/// </summary>
public class GameStartEvent : GameEvent
{
    public string MapName;
    public int MaxPlayers;
}

/// <summary>
/// 游戏结束事件
/// </summary>
public class GameEndEvent : GameEvent
{
    public int WinnerId;
    public System.Collections.Generic.Dictionary<int, int> PlayerScores;
}

/// <summary>
/// 玩家加入事件
/// </summary>
public class PlayerJoinEvent : GameEvent
{
    public int PlayerId;
    public string PlayerName;
}

/// <summary>
/// 玩家离开事件
/// </summary>
public class PlayerLeaveEvent : GameEvent
{
    public int PlayerId;
}
```

### 文件：`_Project/Scripts/Core/EventSystem/EventSystem.cs`

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 事件系统 - 实现模块间解耦通信
/// </summary>
public class EventSystem : Singleton<EventSystem>
{
    // 事件处理器字典
    private Dictionary<Type, List<Delegate>> eventHandlers = new Dictionary<Type, List<Delegate>>();

    /// <summary>
    /// 订阅事件
    /// </summary>
    public void Subscribe<T>(Action<T> handler) where T : GameEvent
    {
        Type eventType = typeof(T);

        if (!eventHandlers.ContainsKey(eventType))
        {
            eventHandlers[eventType] = new List<Delegate>();
        }

        if (!eventHandlers[eventType].Contains(handler))
        {
            eventHandlers[eventType].Add(handler);
        }
    }

    /// <summary>
    /// 取消订阅事件
    /// </summary>
    public void Unsubscribe<T>(Action<T> handler) where T : GameEvent
    {
        Type eventType = typeof(T);

        if (eventHandlers.ContainsKey(eventType))
        {
            eventHandlers[eventType].Remove(handler);
        }
    }

    /// <summary>
    /// 发布事件
    /// </summary>
    public void Publish<T>(T gameEvent) where T : GameEvent
    {
        Type eventType = typeof(T);

        if (eventHandlers.ContainsKey(eventType))
        {
            // 复制列表，避免在迭代时修改
            var handlers = new List<Delegate>(eventHandlers[eventType]);

            foreach (var handler in handlers)
            {
                try
                {
                    (handler as Action<T>)?.Invoke(gameEvent);
                }
                catch (Exception e)
                {
                    Debug.LogError($"EventSystem: Error handling event {eventType.Name}: {e.Message}");
                }
            }
        }
    }

    /// <summary>
    /// 清除所有事件订阅
    /// </summary>
    public void ClearAll()
    {
        eventHandlers.Clear();
    }

    /// <summary>
    /// 清除特定事件的所有订阅
    /// </summary>
    public void ClearEvent<T>() where T : GameEvent
    {
        Type eventType = typeof(T);
        if (eventHandlers.ContainsKey(eventType))
        {
            eventHandlers[eventType].Clear();
        }
    }
}
```

## 2.3 对象池系统

### 文件：`_Project/Scripts/Infrastructure/ObjectPool/ObjectPool.cs`

```csharp
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 对象池系统 - 减少GC，优化性能
/// </summary>
public class ObjectPool : Singleton<ObjectPool>
{
    [System.Serializable]
    public class PoolConfig
    {
        public string poolId;
        public GameObject prefab;
        public int initialSize = 10;
        public int maxSize = 50;
        public bool expandable = true;
    }

    private class Pool
    {
        public Queue<GameObject> available = new Queue<GameObject>();
        public HashSet<GameObject> inUse = new HashSet<GameObject>();
        public PoolConfig config;
        public Transform parent;
    }

    private Dictionary<string, Pool> pools = new Dictionary<string, Pool>>();
    private Transform poolContainer;

    protected override void Awake()
    {
        base.Awake();
        poolContainer = new GameObject("ObjectPoolContainer").transform;
        poolContainer.SetParent(transform);
    }

    /// <summary>
    /// 初始化对象池
    /// </summary>
    public void InitializePool(PoolConfig config)
    {
        if (pools.ContainsKey(config.poolId))
        {
            Debug.LogWarning($"ObjectPool: Pool '{config.poolId}' already exists.");
            return;
        }

        Transform parent = new GameObject(config.poolId).transform;
        parent.SetParent(poolContainer);

        Pool pool = new Pool
        {
            config = config,
            parent = parent
        };

        // 预创建对象
        for (int i = 0; i < config.initialSize; i++)
        {
            GameObject obj = CreateObject(config.prefab, parent);
            obj.SetActive(false);
            pool.available.Enqueue(obj);
        }

        pools[config.poolId] = pool;
    }

    /// <summary>
    /// 从池中获取对象
    /// </summary>
    public GameObject Get(string poolId, Vector3 position, Quaternion rotation)
    {
        if (!pools.TryGetValue(poolId, out Pool pool))
        {
            Debug.LogError($"ObjectPool: Pool '{poolId}' not found.");
            return null;
        }

        GameObject obj;

        if (pool.available.Count > 0)
        {
            obj = pool.available.Dequeue();
        }
        else if (pool.config.expandable && pool.inUse.Count < pool.config.maxSize)
        {
            obj = CreateObject(pool.config.prefab, pool.parent);
        }
        else
        {
            Debug.LogWarning($"ObjectPool: Pool '{poolId}' is full.");
            return null;
        }

        obj.transform.position = position;
        obj.transform.rotation = rotation;
        obj.SetActive(true);
        pool.inUse.Add(obj);

        // 调用IPoolable接口
        IPoolable poolable = obj.GetComponent<IPoolable>();
        if (poolable != null)
        {
            poolable.OnGetFromPool();
        }

        return obj;
    }

    /// <summary>
    /// 返回对象到池
    /// </summary>
    public void Return(string poolId, GameObject obj)
    {
        if (!pools.TryGetValue(poolId, out Pool pool))
        {
            Debug.LogWarning($"ObjectPool: Pool '{poolId}' not found, destroying object.");
            Destroy(obj);
            return;
        }

        // 调用IPoolable接口
        IPoolable poolable = obj.GetComponent<IPoolable>();
        if (poolable != null)
        {
            poolable.OnReturnToPool();
        }

        obj.SetActive(false);
        pool.inUse.Remove(obj);
        pool.available.Enqueue(obj);
    }

    /// <summary>
    /// 创建对象
    /// </summary>
    private GameObject CreateObject(GameObject prefab, Transform parent)
    {
        GameObject obj = Instantiate(prefab, parent);
        obj.name = prefab.name;
        return obj;
    }

    /// <summary>
    /// 清空所有池
    /// </summary>
    public void ClearAll()
    {
        foreach (var pool in pools.Values)
        {
            foreach (var obj in pool.available)
            {
                Destroy(obj);
            }
            foreach (var obj in pool.inUse)
            {
                Destroy(obj);
            }
        }
        pools.Clear();
    }
}

/// <summary>
/// 可池化对象接口
/// </summary>
public interface IPoolable
{
    void OnGetFromPool();
    void OnReturnToPool();
}
```

## 2.4 资源管理器

### 文件：`_Project/Scripts/Core/ResourceSystem/ResourceManager.cs`

```csharp
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

/// <summary>
/// 资源管理器 - 基于Addressables
/// </summary>
public class ResourceManager : Singleton<ResourceManager>
{
    // 已加载的资源句柄
    private Dictionary<string, AsyncOperationHandle> loadedHandles = new Dictionary<string, AsyncOperationHandle>();

    // 已缓存的资源
    private Dictionary<string, object> cachedAssets = new Dictionary<string, object>();

    /// <summary>
    /// 异步加载资源
    /// </summary>
    public async Task<T> LoadAssetAsync<T>(string address) where T : class
    {
        // 检查缓存
        if (cachedAssets.TryGetValue(address, out object cached))
        {
            return cached as T;
        }

        // 检查是否正在加载
        if (loadedHandles.TryGetValue(address, out AsyncOperationHandle existingHandle))
        {
            await existingHandle.Task;
            return existingHandle.Result as T;
        }

        // 异步加载
        AsyncOperationHandle<T> handle = Addressables.LoadAssetAsync<T>(address);
        loadedHandles[address] = handle;

        await handle.Task;

        if (handle.Status == AsyncOperationStatus.Succeeded)
        {
            cachedAssets[address] = handle.Result;
            return handle.Result;
        }
        else
        {
            Debug.LogError($"ResourceManager: Failed to load asset '{address}': {handle.OperationException}");
            loadedHandles.Remove(address);
            return null;
        }
    }

    /// <summary>
    /// 异步实例化对象
    /// </summary>
    public async Task<GameObject> InstantiateAsync(string address, Transform parent = null)
    {
        AsyncOperationHandle<GameObject> handle = Addressables.InstantiateAsync(address, parent);
        await handle.Task;

        if (handle.Status == AsyncOperationStatus.Succeeded)
        {
            return handle.Result;
        }
        else
        {
            Debug.LogError($"ResourceManager: Failed to instantiate '{address}': {handle.OperationException}");
            return null;
        }
    }

    /// <summary>
    /// 释放资源
    /// </summary>
    public void ReleaseAsset(string address)
    {
        if (loadedHandles.TryGetValue(address, out AsyncOperationHandle handle))
        {
            Addressables.Release(handle);
            loadedHandles.Remove(address);
            cachedAssets.Remove(address);
        }
    }

    /// <summary>
    /// 释放所有资源
    /// </summary>
    public void ReleaseAll()
    {
        foreach (var handle in loadedHandles.Values)
        {
            Addressables.Release(handle);
        }
        loadedHandles.Clear();
        cachedAssets.Clear();
    }

    /// <summary>
    /// 预加载资源
    /// </summary>
    public async Task PreloadAssets(IEnumerable<string> addresses)
    {
        List<Task> tasks = new List<Task>();
        foreach (string address in addresses)
        {
            tasks.Add(LoadAssetAsync<object>(address));
        }
        await Task.WhenAll(tasks);
    }
}
```

### 文件：`_Project/Scripts/Core/ResourceSystem/ResourceLabels.cs`

```csharp
/// <summary>
/// 资源标签常量
/// </summary>
public static class ResourceLabels
{
    // 坦克相关
    public const string Tank = "tank";
    public const string TankPrefab = "Assets/_Project/Prefabs/Tank/BasicTank.prefab";

    // 弹丸相关
    public const string Projectile = "projectile";
    public const string ShellPrefab = "Assets/_Project/Prefabs/Projectile/Shell.prefab";

    // UI相关
    public const string UI = "ui";
    public const string BattleHUDPrefab = "Assets/_Project/Prefabs/UI/BattleHUD.prefab";
    public const string MainMenuPrefab = "Assets/_Project/Prefabs/UI/MainMenu.prefab";
    public const string GameResultPrefab = "Assets/_Project/Prefabs/UI/GameResult.prefab";

    // 特效相关
    public const string VFX = "vfx";
    public const string ExplosionPrefab = "Assets/_Project/Prefabs/VFX/Explosion.prefab";
    public const string HitEffectPrefab = "Assets/_Project/Prefabs/VFX/HitEffect.prefab";
}
```

***

# 第三章：坦克系统开发

## 3.1 架构设计（核心概念）

### 设计思路

将坦克分为**子功能组件** + **控制器协调**的架构，支持单机和联机两种模式：

```
┌─────────────────────────────────────────────────────────────┐
│                    输入接口 (ITankinput)                      │
│                                                             │
│    float Throttle { get; }     // 前后移动                   │
│    float Steer { get; }        // 左右转向                   │
│    Vector2 LookInput { get; }  // 鼠标瞄准                   │
│    bool FirePressed { get; }   // 按住开火                   │
│    bool FireTriggered { get; } // 单次开火                   │
│    bool isVisualable { get; }  // 显示鼠标                   │
└─────────────────────────────────────────────────────────────┘
                              ▲
                              │ 实现接口
                              │
┌─────────────────────────────────────────────────────────────┐
│                  TankInputSystem（Unity Input System）        │
│                  读取键盘/鼠标输入，实现 ITankinput            │
└─────────────────────────────────────────────────────────────┘

┌─────────────────────────────────────────────────────────────┐
│                    子功能组件（互相解耦）                      │
│                                                             │
│    TankMovement   — Rigidbody 驱动移动                      │
│    TankTurrent    — 炮塔 + 炮管旋转                         │
│    TankFire       — 开火 + 生成弹丸                         │
│    TankHealth     — 生命值 + 伤害 + 死亡                     │
│    TankCamera     — 摄像机跟随 + 瞄准点                      │
└─────────────────────────────────────────────────────────────┘
                              ▲
                              │ 控制器协调
                              │
        ┌─────────────────────┼─────────────────────┐
        │                     │                     │
        ▼                     ▼                     ▼
┌───────────────┐   ┌───────────────────┐   ┌───────────────┐
│ TankController│   │TankNetworkController│  │   AI 控制     │
│   单机模式    │   │    联机模式        │   │  （可选）     │
└───────────────┘   └───────────────────┘   └───────────────┘
```

### 为什么这样设计？

**场景1：单机/联机切换**

```
单机模式 → TankController 直接读取输入，本地处理
联机模式 → TankNetworkController 读取输入，通过 Command 发送到服务器

子组件（Movement、Turret、Fire）代码完全不用改！
```

**场景2：输入与逻辑分离**

```
TankInputSystem 实现 ITankinput 接口
控制器通过接口获取输入，不关心输入来源

将来支持手柄、AI 等只需要新的 ITankinput 实现
```

### 文件结构

```
Project/Scripts/GamePlay/Tank/
├── Interface/
│   ├── ITankinput.cs              # 输入接口定义
│   └── IDamageable.cs             # 可受击接口
│
├── InputSystem/
│   └── TankInputSystem.cs         # Unity Input System 实现
│
├── Config/
│   ├── TankConfig.cs              # ScriptableObject 配置
│   └── TankConfig.asset           # 配置资产实例
│
├── Function/
│   ├── TankMovement.cs            # 移动系统（Rigidbody）
│   ├── TankTurrent.cs             # 炮塔系统
│   ├── TankFire.cs                # 开火系统
│   └── TankHealth.cs              # 生命系统
│
├── TankCamera.cs                  # 摄像机系统
├── TankController.cs              # 单机控制器
└── TankNetworkController.cs       # 联机控制器
```

***

## 3.2 配置Input System（新输入系统）

### 步骤1：安装Input System包

1. 打开 `Window` → `Package Manager`
2. 搜索 "Input System"
3. 点击 "Install"
4. 重启Unity

### 步骤2：创建Input Actions

1. 在 `Project/Configs/` 右键
2. `Create` → `Input Actions`
3. 命名为 `TankInputActions`
4. 双击打开编辑器

### 步骤3：配置Input Actions

在编辑器中创建 Action Map 命名为 "Tank"，包含以下 Actions：

```
Tank (Action Map)
├── Move (Value, Vector2)
│   ├── WASD (2D Vector)
│   │   ├── W → Up
│   │   ├── S → Down
│   │   ├── A → Left
│   │   └── D → Right
│   └── Left Stick (Gamepad)
│
├── Look (Value, Vector2)
│   ├── Mouse Delta
│   └── Right Stick (Gamepad)
│
├── Fire (Button)
│   ├── Mouse Left Button
│   └── Right Trigger (Gamepad)
│
└── Visualable (Button)
    └── Tab
```

### 步骤4：配置TankInputSystem组件

`TankInputSystem` 通过 `InputActionAsset` 引用这个资产，在 Inspector 中拖入即可。不需要生成 C# 类，直接通过 `FindActionMap` 和 `FindAction` 动态查找。

***

## 3.3 坦克配置

### 文件：`Project/Scripts/GamePlay/Tank/Config/TankConfig.cs`

```csharp
using UnityEngine;

[CreateAssetMenu(menuName = "TankDemo/TankConfig", fileName = "TankConfig")]
public class TankConfig : ScriptableObject
{
    [Header("移动参数")]
    public float maxForwardSpeed = 15f;   // 最大前进速度
    public float maxReverseSpeed = 9f;    // 最大后退速度
    public float moveAcceleration = 8f;   // 移动加速度
    public float brokeAcceleration = 12f; // 刹车加速度
    public float deceleration = 10f;      // 自然减速

    [Header("转向参数")]
    public float turnSpeedAtStop = 60f;    // 原地转向速度
    public float turnSpeedAtForward = 25f; // 前进转向速度
    public float turnAccel = 45f;          // 转向加速度

    [Header("阻力")]
    public float groundDrag = 3f;   // 地面阻力
    public float airDrag = 0.5f;    // 空气阻力

    [Header("生命参数")]
    public float maxHealth = 100f;  // 最大血量
    public float armor = 10f;       // 护甲值

    [Header("武器参数")]
    public float fireDamage = 25f;
    public float fireCooldown = 2f;
    public float fireRange = 50f;
    public float projectileSpeed = 30f;
}
```

### 创建配置资产

1. 在 `Project/Configs/` 右键
2. `Create` → `TankDemo` → `TankConfig`
3. 命名为 `TankConfig`
4. 在 Inspector 中设置参数值

***

## 3.4 输入接口定义

### 文件：`Project/Scripts/GamePlay/Tank/Interface/ITankinput.cs`

```csharp
using UnityEngine;

public interface ITankinput
{
    // 移动
    float Throttle { get; }      // 前后移动（-1 到 1）
    float Steer { get; }         // 左右转向（-1 到 1）

    // 瞄准
    Vector2 LookInput { get; }   // 鼠标移动增量

    // 开火
    bool FirePressed { get; }    // 按住开火键
    bool FireTriggered { get; }  // 单次按下开火键

    // 鼠标显示
    bool isVisualable { get; }   // 是否显示鼠标
}
```

### 接口的好处

| 场景        | 说明                        |
| --------- | ------------------------- |
| **玩家键盘鼠标** | 挂 `TankInputSystem`       |
| **AI控制**  | 实现 `ITankinput` 接口      |
| **网络同步**  | 通过 Command 传参，不需要额外组件 |

**坦克控制器代码完全不用改！只需要换一个输入组件。**

***

## 3.5 键盘输入实现

### 文件：`Project/Scripts/GamePlay/Tank/InputSystem/TankInputSystem.cs`

```csharp
using UnityEngine;
using UnityEngine.InputSystem;

public class TankInputSystem : MonoBehaviour, ITankinput
{
    // 接口实现
    public float Throttle { get; private set; }
    public float Steer { get; private set; }
    public bool FirePressed { get; private set; }
    public bool FireTriggered { get; private set; }
    public Vector2 LookInput { get; private set; }
    public bool isVisualable { get; private set; }

    [Header("输入组件")]
    [SerializeField] private InputActionAsset _input;
    private InputActionMap _tank;
    private InputAction _move;
    private InputAction _look;
    private InputAction _fire;
    private InputAction _visualable;

    [Header("平滑设置")]
    [SerializeField] private float throttleSmoothTime;
    [SerializeField] private float steerSmoothTime;
    private float throttleVelocity;
    private float steerVelocity;

    private bool wasPressedLastTime = false;

    private void Awake()
    {
        if (_input == null) { Debug.Log("缺少Input"); return; }
        _tank = _input.FindActionMap("Tank");
        if (_tank == null) { Debug.Log("缺少Tank ActionMap"); return; }
        _move = _tank.FindAction("Move");
        _look = _tank.FindAction("Look");
        _fire = _tank.FindAction("Fire");
        _visualable = _tank.FindAction("Visualable");
    }

    private void OnEnable() { _tank?.Enable(); }
    private void OnDisable() { _tank?.Disable(); }

    private void Update()
    {
        Move();
        Fire();
        CameraAim();
        MouseVisualable();
    }

    // 移动输入（带平滑）
    private void Move()
    {
        if (_move == null) return;
        Vector2 moveInput = _move.ReadValue<Vector2>();
        float targetThrottle = moveInput.y;
        float targetSteer = moveInput.x;
        Throttle = Mathf.SmoothDamp(Throttle, targetThrottle, ref throttleVelocity, throttleSmoothTime);
        Steer = Mathf.SmoothDamp(Steer, targetSteer, ref steerVelocity, steerSmoothTime);
    }

    // 开火输入（单次触发检测）
    private void Fire()
    {
        if (_fire == null) return;
        bool wasPressed = FirePressed;
        FirePressed = _fire.IsPressed();
        FireTriggered = !wasPressed && FirePressed;
    }

    // 鼠标瞄准
    private void CameraAim()
    {
        if (_look == null) return;
        LookInput = _look.ReadValue<Vector2>();
    }

    // Tab 切换鼠标显示
    private void MouseVisualable()
    {
        bool isPressed = _visualable.IsPressed();
        if (isPressed && !wasPressedLastTime)
        {
            isVisualable = !isVisualable;
        }
        wasPressedLastTime = isPressed;
    }
}
```

***

## 3.6 AI输入实现（可选）

实现 `ITankinput` 接口即可控制坦克。AI 输入的思路：

```csharp
// 伪代码示意
public class AIInputProvider : MonoBehaviour, ITankinput
{
    // 实现 ITankinput 的所有属性
    // 在 Update 中根据 AI 逻辑设置 Throttle、Steer、FireTriggered 等
    // 寻找敌人 → 移动靠近 → 瞄准 → 开火
}
```

将 AI 组件挂到坦克上，替换 `TankInputSystem`，控制器代码无需修改。

***

## 3.7 网络输入实现

### 文件：`_Project/Scripts/Gameplay/Tank/Input/NetworkInputProvider.cs`

```csharp
using UnityEngine;

/// <summary>
/// 网络输入提供者
/// 用于接收远程玩家的输入（由TankNetworkController通过Command传入）
/// </summary>
public class NetworkInputProvider : MonoBehaviour, ITankInputProvider
{
    // 网络同步的输入数据
    private Vector2 networkMoveInput;
    private Vector2 networkLookInput;
    private bool networkFirePressed;
    private bool networkFireTriggered;

    // 接口实现
    public Vector2 MoveInput => networkMoveInput;
    public Vector2 LookInput => networkLookInput;
    public bool FirePressed => networkFirePressed;
    public bool FireTriggered => networkFireTriggered;

    /// <summary>
    /// 更新输入状态（由TankNetworkController的Command调用）
    /// </summary>
    public void SetNetworkInput(float throttle, float steer, bool fireTriggered, Vector3 aimPoint)
    {
        networkMoveInput = new Vector2(steer, throttle);
        networkFireTriggered = fireTriggered;
    }
}
```

***

## 3.8 坦克移动系统

### 文件：`Project/Scripts/GamePlay/Tank/Function/TankMovement.cs`

```csharp
using UnityEngine;

public class TankMovement : MonoBehaviour
{
    [Header("配置")]
    [SerializeField] private TankConfig config;

    [Header("地面检测")]
    [SerializeField] private float groundCheckDistance = 1f;

    private Rigidbody _rb;
    private float currentMoveSpeed;
    private float currentMoveAccel;
    private float currentTurnSpeed;
    public bool isGrounded;

    public bool IsGrounded => isGrounded;
    public float CurrentSpeed => currentMoveSpeed;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _rb.interpolation = RigidbodyInterpolation.Interpolate;
        _rb.centerOfMass = new Vector3(0, -0.5f, 0);
    }

    // 处理移动（本地输入，ITankinput 接口）
    public void ProcessMovement(ITankinput input)
    {
        if (input == null) return;
        CheckGorund();
        if (!isGrounded) return;
        ApplyDrag();
        HandleMove(input.Throttle, input.Steer);
        HandleSteer(input.Throttle, input.Steer);
    }

    // 处理移动（服务器调用，直接传入参数）
    public void ProcessMovement(float throttle, float steer)
    {
        CheckGorund();
        if (!isGrounded) return;
        ApplyDrag();
        HandleMove(throttle, steer);
        HandleSteer(throttle, steer);
    }

    // 移动方法（加速度驱动）
    private void HandleMove(float throttle, float steer)
    {
        float targetSpeed = throttle > 0
            ? config.maxForwardSpeed * throttle
            : config.maxReverseSpeed * throttle;

        currentMoveAccel = Mathf.Abs(throttle) > 0.01f
            ? config.moveAcceleration
            : config.deceleration;

        // 刹车判断：输入方向与当前速度方向相反
        if (Mathf.Sign(throttle) != Mathf.Sign(currentMoveSpeed)
            && Mathf.Abs(currentMoveSpeed) > 0.1f)
        {
            currentMoveAccel = config.brokeAcceleration;
        }

        currentMoveSpeed = Mathf.MoveTowards(
            currentMoveSpeed, targetSpeed,
            currentMoveAccel * Time.fixedDeltaTime);

        Vector3 moveDir = transform.forward * currentMoveSpeed;
        _rb.linearVelocity = new Vector3(moveDir.x, _rb.linearVelocity.y, moveDir.z);
    }

    // 转向方法（速度依赖转向角度）
    private void HandleSteer(float throttle, float steer)
    {
        if (Mathf.Abs(steer) < 0.01f)
        {
            currentTurnSpeed = Mathf.MoveTowards(
                currentTurnSpeed, 0,
                config.turnAccel * Time.fixedDeltaTime);
            _rb.angularVelocity = new Vector3(
                _rb.angularVelocity.x,
                currentTurnSpeed * Mathf.Deg2Rad,
                _rb.angularVelocity.z);
            return;
        }

        // 倒车时反转转向
        float steerInput = throttle < -0.1f ? -steer : steer;

        // 速度越快，转向越小
        float maxSpeed = throttle > 0 ? config.maxForwardSpeed : config.maxReverseSpeed;
        float speedRation = Mathf.Clamp01(Mathf.Abs(currentMoveSpeed) / maxSpeed);
        float currentMaxTurn = Mathf.Lerp(config.turnSpeedAtStop, config.turnSpeedAtForward, speedRation);

        float targetTurnSpeed = steerInput * currentMaxTurn;
        currentTurnSpeed = Mathf.MoveTowards(
            currentTurnSpeed, targetTurnSpeed,
            config.turnAccel * Time.fixedDeltaTime);

        _rb.angularVelocity = new Vector3(
            _rb.angularVelocity.x,
            currentTurnSpeed * Mathf.Deg2Rad,
            _rb.angularVelocity.z);
    }

    // 地面检测
    private void CheckGorund()
    {
        isGrounded = Physics.Raycast(
            transform.position + Vector3.up * 0.1f,
            Vector3.down, groundCheckDistance,
            LayerMask.GetMask("Ground"));
    }

    // 阻力适配
    private void ApplyDrag()
    {
        _rb.linearDamping = isGrounded ? config.groundDrag : config.airDrag;
    }
}
```

### 核心设计

- **Rigidbody 驱动**：物理碰撞更真实，支持坦克互相推开
- **加速度曲线**：不是瞬间达到最大速度，而是有加速/刹车过程
- **速度依赖转向**：静止时原地转，高速时转向幅度减小
- **双 API**：`ProcessMovement(ITankinput)` 给单机用，`ProcessMovement(float, float)` 给服务器用

***

## 3.9 坦克炮塔系统

### 文件：`Project/Scripts/GamePlay/Tank/Function/TankTurrent.cs`

```csharp
using UnityEngine;

public class TankTurrent : MonoBehaviour
{
    [Header("引用物体")]
    [SerializeField] private Transform turrentBody;  // 炮塔旋转体
    [SerializeField] private Transform gunBody;       // 炮管

    [Header("炮塔参数")]
    [SerializeField] private float turrentRotateSpeed = 120f;

    [Header("炮管参数")]
    [SerializeField] private float gunRotateSpeed = 30f;
    [SerializeField] private float minPitch = -30f;
    [SerializeField] private float maxPitch = 0f;

    /// <summary>
    /// 处理炮塔旋转（接收瞄准点）
    /// </summary>
    public void ProcessTurrentRotation(Vector3 aimPoint)
    {
        if (turrentBody == null || gunBody == null) return;
        HandleTurrent(aimPoint);
        HandleGun(aimPoint);
    }

    // 炮塔水平旋转（只转 Y 轴）
    private void HandleTurrent(Vector3 targetPoint)
    {
        Vector3 dir = targetPoint - turrentBody.position;
        dir.y = 0;
        if (dir.sqrMagnitude < 0.01f) return;

        Quaternion target = Quaternion.LookRotation(dir);
        turrentBody.rotation = Quaternion.RotateTowards(
            turrentBody.rotation, target,
            turrentRotateSpeed * Time.deltaTime);
    }

    // 炮管俯仰旋转（用 atan2 计算角度）
    private void HandleGun(Vector3 targetPoint)
    {
        Vector3 dir = targetPoint - gunBody.position;
        Vector3 localDir = turrentBody.InverseTransformDirection(dir);

        float horizontalDist = new Vector2(localDir.x, localDir.z).magnitude;
        float targetPitch = -Mathf.Atan2(localDir.y, horizontalDist) * Mathf.Rad2Deg;
        targetPitch = Mathf.Clamp(targetPitch, minPitch, maxPitch);

        Quaternion target = Quaternion.Euler(targetPitch, 0, 0);
        gunBody.localRotation = Quaternion.RotateTowards(
            gunBody.localRotation, target,
            gunRotateSpeed * Time.deltaTime);
    }
}
```

### 核心设计

- **接收瞄准点**：控制器传入世界坐标的 `aimPoint`，炮塔自动计算朝向
- **炮塔水平旋转**：只转 Y 轴，通过 `Quaternion.LookRotation` + `RotateTowards` 平滑旋转
- **炮管俯仰旋转**：用 `atan2` 计算目标角度，限制在 minPitch(-30°) 到 maxPitch(0°) 之间
- **InverseTransformDirection**：将世界方向转换为炮塔本地坐标，用于计算俯仰角

***

## 3.10 坦克生命系统

### 文件：`_Project/Scripts/Gameplay/Tank/TankHealth.cs`

```csharp
using UnityEngine;
using Mirror;

/// <summary>
/// 可受伤害接口
/// </summary>
public interface IDamageable
{
    float Health { get; }
    float MaxHealthValue { get; }
    bool Alive { get; }
    void TakeDamage(float damage, int attackerConnectionId);
}

/// <summary>
/// 坦克生命系统 - 只负责血量管理
/// 支持单机/联机双模式
/// </summary>
public class TankHealth : NetworkBehaviour, IDamageable
{
    [Header("配置")]
    [SerializeField] private TankConfig config;

    // SyncVar: 服务器修改后自动同步到所有客户端
    [SyncVar(hook = nameof(OnHealthChanged))]
    private float currentHealth;

    // 接口实现
    public float Health => currentHealth;
    public float MaxHealthValue => maxHealth;
    public bool Alive => currentHealth > 0;

    // 本地缓存
    private float maxHealth;
    private int ownerConnectionId;

    // 静态死亡事件 — 游戏模式订阅
    public static event System.Action<int, int> OnTankDeath;
    // 参数: victimConnectionId, killerConnectionId

    private void Awake()
    {
        maxHealth = config.maxHealth;
        currentHealth = maxHealth;
    }

    public override void OnStartServer()
    {
        ownerConnectionId = connectionToClient.connectionId;
    }

    private void OnHealthChanged(float oldHealth, float newHealth)
    {
        // 扩展点：受伤特效、音效等
    }

    /// <summary>
    /// 受到伤害
    /// </summary>
    public void TakeDamage(float damage, int attackerConnectionId)
    {
        // 网络模式下只允许服务器执行；单机模式下直接执行
        if (NetworkServer.active && !isServer) return;
        if (!Alive) return;

        float actualDamage = CalculateDamage(damage);
        currentHealth -= actualDamage;
        currentHealth = Mathf.Max(currentHealth, 0);
        Debug.Log("当前生命剩余: " + currentHealth);

        if (currentHealth <= 0)
        {
            Die(attackerConnectionId);
        }
    }

    private float CalculateDamage(float baseDamage)
    {
        // 公式: 实际伤害 = 基础伤害 * (100 / (100 + 装甲))
        return baseDamage * (100f / (100f + config.armor));
    }

    private void Die(int killerConnectionId)
    {
        if (NetworkServer.active)
        {
            // 触发死亡事件（服务器端）
            OnTankDeath?.Invoke(ownerConnectionId, killerConnectionId);
            DieRpc();
        }
        else
        {
            DieLocal();
        }
    }

    [ClientRpc]
    private void DieRpc()
    {
        DieLocal();
    }

    private void DieLocal()
    {
        Debug.Log("坦克被击毁");
        // TODO: 死亡特效
    }

    /// <summary>
    /// 复活（传送到指定位置）
    /// </summary>
    [Server]
    public void Respawn(Vector3 spawnPosition)
    {
        currentHealth = maxHealth;
        transform.position = spawnPosition;
        var rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
    }
}
```

***

## 3.11 坦克控制器（调用接口）

### 文件：`_Project/Scripts/Gameplay/Tank/TankNetworkController.cs`（联机模式）

```csharp
using Mirror;
using UnityEngine;

/// <summary>
/// 坦克网络控制器
/// 联机模式下协调所有子组件，通过Command同步输入到服务器
/// </summary>
public class TankNetworkController : NetworkBehaviour
{
    [Header("组件引用")]
    [SerializeField] private TankMovement movement;
    [SerializeField] private TankTurret turrent;
    [SerializeField] private TankFire fire;
    [SerializeField] private TankCamera camera;

    private ITankinput input;

    private void Awake()
    {
        input = GetComponent<ITankinput>();
    }

    private void Update()
    {
        // 只有本地玩家处理摄像机（纯视觉）
        if (!isLocalPlayer) return;
        camera.ProcessCamera(input);
    }

    private void FixedUpdate()
    {
        // 只有本地玩家读取输入并发送到服务器
        if (!isLocalPlayer) return;

        Vector3 aimPoint = camera.GetAimPoint();

        // 发送输入到服务器
        CmdSendInput(
            input.Throttle,
            input.Steer,
            input.FireTriggered,
            aimPoint
        );
    }

    /// <summary>
    /// 客户端发送输入到服务器
    /// </summary>
    [Command]
    private void CmdSendInput(float throttle, float steer, bool fireTriggered, Vector3 aimPoint)
    {
        // 服务器处理移动
        movement.ProcessMovement(throttle, steer);

        // 服务器处理炮塔旋转
        turrent.ProcessTurrentRotation(aimPoint);

        // 服务器处理开火（传入connectionId用于击杀追踪）
        if (fireTriggered)
        {
            fire.ProcessFireServer(aimPoint, connectionToClient.connectionId);
        }
    }
}
```

### 文件：`Project/Scripts/GamePlay/Tank/TankController.cs`（单机模式）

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

***

## 3.12 坦克摄像机系统

### 文件：`Project/Scripts/GamePlay/Tank/TankCamera.cs`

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
    [SerializeField] private LayerMask aimExcludeLayers;

    private float currentYaw;
    private float currentPitch;
    private Camera mainCamera;

    private void Awake()
    {
        mainCamera = Camera.main;
    }

    /// <summary>
    /// 控制器调用，处理输入并控制场景摄像机
    /// </summary>
    public void ProcessCamera(ITankinput input)
    {
        HandleInput(input);
        HandlePosition();
        MouseVisualable(input);
    }

    // 鼠标输入 → 摄像机角度
    private void HandleInput(ITankinput input)
    {
        if (input == null || mainCamera == null) return;
        currentYaw += input.LookInput.x * mouseSensitivityX;
        currentPitch -= input.LookInput.y * mouseSensitivityY;
        currentPitch = Mathf.Clamp(currentPitch, minPitch, maxPitch);
    }

    // 摄像机跟随坦克
    private void HandlePosition()
    {
        Quaternion rotation = Quaternion.Euler(currentPitch, currentYaw, 0);
        Vector3 targetPosition = transform.position + rotation * offset;

        mainCamera.transform.position = Vector3.Lerp(
            mainCamera.transform.position, targetPosition,
            positionSmoothSpeed * Time.deltaTime);
        mainCamera.transform.rotation = Quaternion.Slerp(
            mainCamera.transform.rotation, rotation,
            rotationSmoothSpeed * Time.deltaTime);
    }

    /// <summary>
    /// 获取屏幕中心瞄准点（供炮塔和开火使用）
    /// </summary>
    public Vector3 GetAimPoint()
    {
        if (mainCamera == null) return transform.position + transform.forward * rayDistance;

        Ray ray = mainCamera.ScreenPointToRay(
            new Vector3(Screen.width / 2f, Screen.height / 2f, 0));

        int mask = ~aimExcludeLayers;
        if (Physics.Raycast(ray, out RaycastHit hit, rayDistance, mask))
            return hit.point;

        return ray.origin + ray.direction * rayDistance;
    }

    // Tab 键切换鼠标显示
    private void MouseVisualable(ITankinput input)
    {
        if (input.isVisualable)
        {
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }
        else
        {
            Cursor.visible = false;
            Cursor.lockState = CursorLockMode.Locked;
        }
    }
}
```

### 核心设计

- **控制器驱动**：不自己读取输入，由控制器调用 `ProcessCamera(input)`
- **屏幕中心瞄准**：`GetAimPoint()` 从屏幕中心发射射线，返回命中点世界坐标
- **排除自身层**：`aimExcludeLayers` 排除 Tank 层，防止射线打到自己的坦克
- **鼠标锁定**：Tab 键切换鼠标显示/隐藏

***

## 3.13 创建坦克预制体

### 步骤1：创建坦克模型

1. 在 `Project/Prefabs/Tank/` 创建空对象 `Tank`
2. 添加子对象：
   - `Body` (Cube，缩放为 2, 0.8, 3) - 车身
   - `Turret` (Cylinder，缩放为 0.8, 0.3, 0.8) - 炮塔
   - `Gun` (Cube，缩放为 0.2, 0.2, 1.5) - 炮管
   - `FirePoint` (空对象，放在炮管前端) - 开火点

### 步骤2：添加组件

选中 `Tank` 对象，添加以下组件：

**基础组件：**

- `Rigidbody` - 用于物理移动（Freeze Rotation X/Z）
- `NetworkIdentity` - Mirror 网络标识
- `NetworkTransformReliable` - Mirror 网络同步变换

**坦克系统组件：**

- `TankMovement` - 移动系统
- `TankTurrent` - 炮塔系统
- `TankFire` - 开火系统
- `TankHealth` - 生命系统
- `TankCamera` - 摄像机系统

**控制器（选择一个）：**

- `TankController` + `TankInputSystem` — 单机模式
- `TankNetworkController` + `TankInputSystem` — 联机模式

### 步骤3：配置组件

1. **Rigidbody**:
   - Mass: 1
   - Drag: 0（由 TankMovement 控制）
   - Angular Drag: 0
   - Freeze Rotation: ✅ X, ✅ Z（Y 轴由代码控制）
   - Interpolate: Interpolate
2. **TankMovement**:
   - Config: 拖入 TankConfig 资产
   - Ground Check Distance: 1
3. **TankTurrent**:
   - Turrent Body: 拖入 Turret 对象
   - Gun Body: 拖入 Gun 对象
4. **TankFire**:
   - Fire Point: 拖入 FirePoint 对象
   - Config: 拖入 TankConfig 资产
   - Projectile Prefab: 拖入弹丸预制体
5. **TankHealth**:
   - Config: 拖入 TankConfig 资产
6. **TankCamera**:
   - Offset: (0, 5, -10)
   - Aim Exclude Layers: 排除 Tank 层
7. **TankController / TankNetworkController**:
   - Movement: 拖入 TankMovement
   - Turrent: 拖入 TankTurrent
   - Fire: 拖入 TankFire
   - Camera: 拖入 TankCamera
8. **TankInputSystem**:
   - Input: 拖入 TankInputActions 资产
   - Throttle Smooth Time: 0.1
   - Steer Smooth Time: 0.1

### 步骤4：设置标签和图层

1. 创建新 Tag: `Tank`
2. 创建新 Layer: `Tank`（例如 Layer 6）
3. 将 Tank 的 Tag 设为 `Tank`，Layer 设为 `Tank`

### 步骤5：保存为 Prefab

将 `Tank` 拖入 `Project/Prefabs/Tank/` 文件夹保存为预制体

***

# 第四章：战斗系统开发

## 4.1 弹丸系统

### 文件：`_Project/Scripts/Gameplay/Combat/Projectile.cs`

```csharp
using UnityEngine;
using Mirror;

/// <summary>
/// 弹丸系统 - 只负责弹丸行为
/// 服务器处理物理逻辑，Mirror自动同步到客户端
/// </summary>
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(NetworkIdentity))]
public class Projectile : NetworkBehaviour
{
    private float speed;
    private float damage;
    private float maxDistance;
    private Vector3 startPosition;
    private Vector3 direction;
    private int attackerConnectionId;
    private bool isActive;

    [Header("特效")]
    [SerializeField] private TrailRenderer trail;

    /// <summary>
    /// 初始化弹丸（服务器调用后同步到客户端）
    /// </summary>
    public void Initialize(Vector3 dir, float spd, float dmg, float dist, int attackerId)
    {
        direction = dir.normalized;
        speed = spd;
        damage = dmg;
        maxDistance = dist;
        attackerConnectionId = attackerId;
        startPosition = transform.position;
        isActive = true;
        if (trail != null) trail.Clear();
    }

    private void FixedUpdate()
    {
        // 只在服务器上处理物理逻辑
        if (!isServer) return;
        if (!isActive) return;

        float moveDistance = speed * Time.fixedDeltaTime;

        // 射线碰撞检测
        if (Physics.Raycast(transform.position, direction, out RaycastHit hit, moveDistance))
        {
            OnHit(hit);
            return;
        }

        // 移动弹丸
        transform.position += direction * moveDistance;

        // 超出最大距离销毁
        if (Vector3.Distance(startPosition, transform.position) > maxDistance)
        {
            NetworkServer.Destroy(gameObject);
        }
    }

    /// <summary>
    /// 命中处理（服务器）
    /// </summary>
    private void OnHit(RaycastHit hit)
    {
        IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
        if (target != null)
        {
            target.TakeDamage(damage, attackerConnectionId);
        }

        // TODO: 命中特效
        NetworkServer.Destroy(gameObject);
    }
}
```

## 4.2 伤害系统

### 文件：`_Project/Scripts/Gameplay/Combat/DamageSystem.cs`

```csharp
using UnityEngine;

/// <summary>
/// 伤害系统 - 只负责伤害计算
/// </summary>
public static class DamageSystem
{
    /// <summary>
    /// 计算伤害（考虑装甲）
    /// </summary>
    public static float CalculateDamage(float baseDamage, float armor)
    {
        // 公式: 实际伤害 = 基础伤害 * (100 / (100 + 装甲))
        return baseDamage * (100f / (100f + armor));
    }

    /// <summary>
    /// 计算暴击伤害
    /// </summary>
    public static float CalculateCriticalDamage(float damage, float criticalMultiplier, float criticalChance)
    {
        if (Random.value <= criticalChance)
        {
            return damage * criticalMultiplier;
        }
        return damage;
    }

    /// <summary>
    /// 计算距离衰减
    /// </summary>
    public static float CalculateDistanceFalloff(float damage, float distance, float maxRange, float falloffStart)
    {
        if (distance <= falloffStart)
        {
            return damage;
        }

        float falloffFactor = 1f - Mathf.InverseLerp(falloffStart, maxRange, distance);
        return damage * falloffFactor;
    }
}
```

## 4.3 创建弹丸预制体

### 步骤1：创建弹丸模型

1. 在 `_Project/Prefabs/Projectile/` 创建空对象 `Shell`
2. 添加子对象：
   - `Body` (Capsule，缩放为 0.2, 0.2, 0.5) - 弹体
   - `Trail` (Trail Renderer) - 拖尾效果

### 步骤2：添加组件

- `Rigidbody` (Is Kinematic = true)
- `Capsule Collider` (Is Trigger = true)
- `NetworkObject`
- `Projectile`

### 步骤3：配置Projectile组件

- Hit Effect Prefab: 拖入命中特效预制体

### 步骤4：保存为Prefab

## 4.4 创建特效预制体

### 命中特效 (`HitEffect`)

1. 创建粒子系统
2. 设置：
   - Duration: 0.5
   - Start Lifetime: 0.3
   - Start Speed: 5
   - Start Size: 0.5
   - Emission: Burst 20
   - Shape: Sphere
3. 保存到 `_Project/Prefabs/VFX/HitEffect.prefab`

### 爆炸特效 (`Explosion`)

1. 创建粒子系统
2. 设置更大的爆炸效果
3. 保存到 `_Project/Prefabs/VFX/Explosion.prefab`

***

# 第五章：网络系统开发

## 5.1 网络管理器

Mirror 提供了内置的 `NetworkManager`，无需自己编写网络管理器。

### 配置步骤

1. 在场景中创建空对象 `NetworkManager`
2. 添加 `Mirror` → `NetworkManager` 组件
3. 添加 `Mirror` → `KcpTransport` 组件（KCP 是 Mirror 默认传输层，比 TCP 更适合游戏）
4. 在 `NetworkManager` 组件的 `Registered Spawnable Prefabs` 中添加坦克和弹丸预制体
5. 设置 `Player Prefab` 为坦克预制体（可选，也可在 GameManager 中手动生成）

### NetworkManager 配置参数

| 参数 | 值 | 说明 |
|------|-----|------|
| Dont Destroy On Load | ✅ | 跨场景保持 |
| Run In Background | ✅ | 后台运行 |
| Auto Create Player | ❌ | 由 GameManager 控制生成 |
| Log Level | Info | 开发时显示日志 |

## 5.2 网络输入管理器

Mirror 不需要单独的输入管理器。输入通过 `TankInputSystem` 收集，在 `TankNetworkController` 中通过 `[Command]` 发送到服务器。

### 输入流程

```
客户端: InputSystem → TankInputSystem → TankNetworkController
                                            ├── camera.ProcessCamera(input) [本地]
                                            └── CmdSendInput() → 服务器

服务器: CmdSendInput()
            ├── movement.ProcessMovement(throttle, steer)
            ├── turrent.ProcessTurrentRotation(aimPoint)
            └── fire.ProcessFireServer(aimPoint) → NetworkServer.Spawn(bullet)
```

## 5.3 网络回调

### 文件：`_Project/Scripts/Core/NetworkSystem/GameNetworkCallbacks.cs`

```csharp
using Mirror;
using UnityEngine;

/// <summary>
/// 游戏网络回调 - 处理游戏特定的网络事件
/// 继承 NetworkManager 来监听连接事件
/// </summary>
public class GameNetworkCallbacks : NetworkManager
{
    /// <summary>
    /// 服务器端：玩家连接时调用
    /// </summary>
    public override void OnServerAddPlayer(NetworkConnectionToClient conn)
    {
        base.OnServerAddPlayer(conn);
        Debug.Log($"GameNetworkCallbacks: Player {conn.connectionId} joined.");
    }

    /// <summary>
    /// 服务器端：玩家断开时调用
    /// </summary>
    public override void OnServerDisconnect(NetworkConnectionToClient conn)
    {
        Debug.Log($"GameNetworkCallbacks: Player {conn.connectionId} disconnected.");
        base.OnServerDisconnect(conn);
    }
}
```

> **使用方式**：将场景中的 `NetworkManager` 组件替换为 `GameNetworkCallbacks`，或在 `NetworkManager` 子类中 override 这些方法。

***

# 第六章：游戏模式开发

## 6.1 游戏模式接口

### 文件：`_Project/Scripts/Gameplay/GameMode/IGameMode.cs`

```csharp
using Mirror;

/// <summary>
/// 游戏模式接口
/// </summary>
public interface IGameMode
{
    string ModeName { get; }
    int MaxPlayers { get; }

    void Initialize();
    void OnPlayerJoin(int connectionId);
    void OnPlayerLeave(int connectionId);
    void OnTankDeath(int victimId, int killerId);
    bool CheckWinCondition();
    int GetWinnerId();
    System.Collections.Generic.Dictionary<int, int> GetPlayerScores();
}
```

## 6.2 个人死斗模式

### 文件：`_Project/Scripts/Gameplay/GameMode/FreeForAllMode.cs`

```csharp
using Mirror;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 个人死斗模式 - 只负责游戏规则
/// </summary>
public class FreeForAllMode : NetworkBehaviour, IGameMode
{
    [Header("游戏配置")]
    [SerializeField] private int scoreToWin = 10;
    [SerializeField] private float timeLimit = 300f;
    [SerializeField] private float respawnDelay = 3f;
    [SerializeField] private Transform[] spawnPoints;

    private const int MAX_PLAYERS = 16;

    // 网络同步变量
    [SyncVar] private int[] playerScores;
    [SyncVar] private int[] playerDeaths;
    [SyncVar] private float remainingTime;
    [SyncVar] private bool isGameActive;

    // 接口实现
    public string ModeName => "个人死斗";
    public int MaxPlayers => MAX_PLAYERS;

    // 公开属性（供 UI 读取）
    public bool IsGameActive => isGameActive;
    public float RemainingTime => remainingTime;
    public int[] PlayerScores => playerScores;
    public int ScoreToWin => scoreToWin;

    public override void OnStartServer()
    {
        playerScores = new int[MAX_PLAYERS];
        playerDeaths = new int[MAX_PLAYERS];
        remainingTime = timeLimit;
        isGameActive = true;

        // 订阅死亡事件
        TankHealth.OnTankDeath += HandleTankDeath;
    }

    void OnDestroy()
    {
        TankHealth.OnTankDeath -= HandleTankDeath;
    }

    [Server]
    void Update()
    {
        if (!isServer || !isGameActive) return;

        remainingTime -= Time.deltaTime;
        if (remainingTime <= 0)
        {
            remainingTime = 0;
            EndGame();
        }
    }

    public void Initialize()
    {
        // 由 OnStartServer 处理
    }

    public void OnPlayerJoin(int connectionId)
    {
        Debug.Log($"FreeForAllMode: Player {connectionId} joined.");
    }

    public void OnPlayerLeave(int connectionId)
    {
        Debug.Log($"FreeForAllMode: Player {connectionId} left.");
    }

    /// <summary>
    /// 处理坦克死亡事件
    /// </summary>
    [Server]
    private void HandleTankDeath(int victimId, int killerId)
    {
        if (!isGameActive) return;

        // 更新统计
        if (killerId >= 0 && killerId < MAX_PLAYERS)
            playerScores[killerId]++;
        if (victimId >= 0 && victimId < MAX_PLAYERS)
            playerDeaths[victimId]++;

        // 广播击杀通知
        RpcKillNotification(killerId, victimId);

        // 启动重生倒计时
        StartCoroutine(RespawnTank(victimId));

        // 检查胜利
        if (CheckWinCondition())
            EndGame();
    }

    public void OnTankDeath(int victimId, int killerId)
    {
        // 由 HandleTankDeath 处理
    }

    public bool CheckWinCondition()
    {
        // 检查是否有人达到目标分数
        for (int i = 0; i < MAX_PLAYERS; i++)
        {
            if (playerScores[i] >= scoreToWin)
                return true;
        }

        // 检查时间是否结束
        if (remainingTime <= 0)
            return true;

        return false;
    }

    public int GetWinnerId()
    {
        int maxScore = -1;
        int winner = -1;
        for (int i = 0; i < MAX_PLAYERS; i++)
        {
            if (playerScores[i] > maxScore)
            {
                maxScore = playerScores[i];
                winner = i;
            }
        }
        return winner;
    }

    public Dictionary<int, int> GetPlayerScores()
    {
        var scores = new Dictionary<int, int>();
        for (int i = 0; i < MAX_PLAYERS; i++)
        {
            if (playerScores[i] > 0)
                scores[i] = playerScores[i];
        }
        return scores;
    }

    /// <summary>
    /// 根据 connectionId 获取分数
    /// </summary>
    public int GetScore(int connectionId)
    {
        if (connectionId >= 0 && connectionId < MAX_PLAYERS)
            return playerScores[connectionId];
        return 0;
    }

    /// <summary>
    /// 结束游戏
    /// </summary>
    [Server]
    private void EndGame()
    {
        isGameActive = false;
        int winnerId = GetWinnerId();
        int winnerScore = (winnerId >= 0) ? playerScores[winnerId] : 0;

        RpcGameEnd(winnerId, winnerScore);
        Debug.Log($"FreeForAllMode: Game Over! Winner: Player {winnerId}, Score: {winnerScore}");
    }

    /// <summary>
    /// 重生坦克
    /// </summary>
    [Server]
    private IEnumerator RespawnTank(int connectionId)
    {
        yield return new WaitForSeconds(respawnDelay);

        if (NetworkServer.connections.TryGetValue(connectionId, out var conn))
        {
            var tank = conn.identity.GetComponent<TankHealth>();
            if (tank != null)
            {
                Transform spawn = spawnPoints[Random.Range(0, spawnPoints.Length)];
                tank.Respawn(spawn.position);
            }
        }
    }

    // ClientRpc 广播
    [ClientRpc]
    private void RpcKillNotification(int killerId, int victimId)
    {
        Debug.Log($"玩家{killerId} 击杀了 玩家{victimId}");
    }

    [ClientRpc]
    private void RpcGameEnd(int winnerId, int winnerScore)
    {
        Debug.Log($"游戏结束！玩家{winnerId} 获胜，击杀数: {winnerScore}");
    }
}
```

## 6.3 游戏管理器

### 文件：`_Project/Scripts/Gameplay/GameMode/GameManager.cs`

```csharp
using Mirror;
using UnityEngine;

/// <summary>
/// 游戏管理器 - 协调游戏流程
/// 负责玩家加入/离开、生成坦克
/// </summary>
public class GameManager : NetworkBehaviour
{
    [Header("配置")]
    [SerializeField] private GameObject tankPrefab;
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField] private FreeForAllMode gameMode;

    public override void OnStartServer()
    {
        // 监听玩家连接
        NetworkManager.singleton.OnServerAddPlayerEvent += OnPlayerJoin;
    }

    void OnDestroy()
    {
        if (NetworkManager.singleton != null)
            NetworkManager.singleton.OnServerAddPlayerEvent -= OnPlayerJoin;
    }

    /// <summary>
    /// 玩家加入处理
    /// </summary>
    [Server]
    private void OnPlayerJoin(NetworkConnectionToClient conn)
    {
        Debug.Log($"GameManager: Player {conn.connectionId} joined.");

        // 通知游戏模式
        gameMode.OnPlayerJoin(conn.connectionId);

        // 为玩家生成坦克
        SpawnTankForPlayer(conn);
    }

    /// <summary>
    /// 为玩家生成坦克
    /// </summary>
    [Server]
    private void SpawnTankForPlayer(NetworkConnectionToClient conn)
    {
        // 随机出生点
        Transform spawn = spawnPoints[Random.Range(0, spawnPoints.Length)];

        // 生成坦克
        GameObject tank = Instantiate(tankPrefab, spawn.position, spawn.rotation);

        // 分配控制权给这个客户端
        NetworkServer.Spawn(tank, conn);
    }
}
```

***

# 第七章：UI系统开发 

## 7.1 UI管理器

### 文件：`_Project/Scripts/Presentation/UI/UIManager.cs`

```csharp
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// UI管理器 - 只负责UI管理
/// </summary>
public class UIManager : Singleton<UIManager>
{
    [Header("配置")]
    [SerializeField] private Transform uiRoot;
    [SerializeField] private CanvasGroup fadeCanvasGroup;

    // UI栈
    private Stack<UIPanel> panelStack = new Stack<UIPanel>();
    private Dictionary<string, UIPanel> loadedPanels = new Dictionary<string, UIPanel>();

    /// <summary>
    /// 打开UI面板
    /// </summary>
    public async Task<T> OpenPanel<T>(string panelName) where T : UIPanel
    {
        // 检查是否已加载
        if (loadedPanels.TryGetValue(panelName, out UIPanel existingPanel))
        {
            existingPanel.Show();
            panelStack.Push(existingPanel);
            return existingPanel as T;
        }

        // 异步加载UI预制体
        GameObject prefab = await ResourceManager.Instance.LoadAssetAsync<GameObject>(panelName);
        if (prefab == null)
        {
            Debug.LogError($"UIManager: Failed to load panel '{panelName}'");
            return null;
        }

        // 实例化UI
        GameObject panelObj = Instantiate(prefab, uiRoot);
        T panel = panelObj.GetComponent<T>();

        if (panel == null)
        {
            Debug.LogError($"UIManager: Panel '{panelName}' missing component {typeof(T).Name}");
            Destroy(panelObj);
            return null;
        }

        panel.Initialize();
        panel.Show();
        panelStack.Push(panel);
        loadedPanels[panelName] = panel;

        return panel;
    }

    /// <summary>
    /// 关闭当前面板
    /// </summary>
    public void CloseCurrentPanel()
    {
        if (panelStack.Count == 0) return;

        UIPanel panel = panelStack.Pop();
        panel.Hide();

        // 显示上一个面板
        if (panelStack.Count > 0)
        {
            panelStack.Peek().Show();
        }
    }

    /// <summary>
    /// 关闭所有面板
    /// </summary>
    public void CloseAllPanels()
    {
        while (panelStack.Count > 0)
        {
            UIPanel panel = panelStack.Pop();
            panel.Hide();
        }
    }

    /// <summary>
    /// 淡入效果
    /// </summary>
    public async Task FadeIn(float duration = 0.5f)
    {
        if (fadeCanvasGroup == null) return;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            fadeCanvasGroup.alpha = Mathf.Lerp(1f, 0f, elapsed / duration);
            await Task.Yield();
        }
        fadeCanvasGroup.alpha = 0f;
    }

    /// <summary>
    /// 淡出效果
    /// </summary>
    public async Task FadeOut(float duration = 0.5f)
    {
        if (fadeCanvasGroup == null) return;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            fadeCanvasGroup.alpha = Mathf.Lerp(0f, 1f, elapsed / duration);
            await Task.Yield();
        }
        fadeCanvasGroup.alpha = 1f;
    }
}
```

## 7.2 UI面板基类

### 文件：`_Project/Scripts/Presentation/UI/UIPanel.cs`

```csharp
using UnityEngine;

/// <summary>
/// UI面板基类
/// </summary>
public abstract class UIPanel : MonoBehaviour
{
    [Header("面板配置")]
    [SerializeField] protected CanvasGroup canvasGroup;
    [SerializeField] protected string panelName;

    // 动画
    protected Animator animator;
    private static readonly int ShowHash = Animator.StringToHash("Show");
    private static readonly int HideHash = Animator.StringToHash("Hide");

    public string PanelName => panelName;

    /// <summary>
    /// 初始化
    /// </summary>
    public virtual void Initialize()
    {
        animator = GetComponent<Animator>();
    }

    /// <summary>
    /// 显示面板
    /// </summary>
    public virtual void Show()
    {
        gameObject.SetActive(true);

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
        }

        if (animator != null)
        {
            animator.SetTrigger(ShowHash);
        }
    }

    /// <summary>
    /// 隐藏面板
    /// </summary>
    public virtual void Hide()
    {
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        if (animator != null)
        {
            animator.SetTrigger(HideHash);
        }
        else
        {
            gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// 关闭面板
    /// </summary>
    public virtual void Close()
    {
        UIManager.Instance.CloseCurrentPanel();
    }
}
```

## 7.3 战斗HUD

### 文件：`_Project/Scripts/Presentation/UI/BattleHUD.cs`

```csharp
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 战斗HUD - 显示战斗信息
/// </summary>
public class BattleHUD : UIPanel
{
    [Header("生命值")]
    [SerializeField] private Slider healthBar;
    [SerializeField] private TextMeshProUGUI healthText;

    [Header("准星")]
    [SerializeField] private Image crosshair;

    [Header("计分板")]
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private TextMeshProUGUI timerText;

    [Header("击杀信息")]
    [SerializeField] private Transform killFeedContainer;
    [SerializeField] private GameObject killFeedItemPrefab;

    [Header("游戏信息")]
    [SerializeField] private TextMeshProUGUI playerCountText;
    [SerializeField] private TextMeshProUGUI pingText;

    private void OnEnable()
    {
        // 订阅事件
        EventSystem.Instance.Subscribe<DamageEvent>(OnDamageEvent);
        EventSystem.Instance.Subscribe<TankDeathEvent>(OnTankDeathEvent);
        EventSystem.Instance.Subscribe<GameEndEvent>(OnGameEndEvent);
    }

    private void OnDisable()
    {
        // 取消订阅
        EventSystem.Instance.Unsubscribe<DamageEvent>(OnDamageEvent);
        EventSystem.Instance.Unsubscribe<TankDeathEvent>(OnTankDeathEvent);
        EventSystem.Instance.Unsubscribe<GameEndEvent>(OnGameEndEvent);
    }

    /// <summary>
    /// 更新生命值显示
    /// </summary>
    public void UpdateHealth(float current, float max)
    {
        if (healthBar != null)
        {
            healthBar.value = current / max;
        }

        if (healthText != null)
        {
            healthText.text = $"{Mathf.CeilToInt(current)}/{Mathf.CeilToInt(max)}";
        }
    }

    /// <summary>
    /// 更新分数显示
    /// </summary>
    public void UpdateScore(int score)
    {
        if (scoreText != null)
        {
            scoreText.text = $"分数: {score}";
        }
    }

    /// <summary>
    /// 更新时间显示
    /// </summary>
    public void UpdateTimer(float timeRemaining)
    {
        if (timerText != null)
        {
            int minutes = Mathf.FloorToInt(timeRemaining / 60f);
            int seconds = Mathf.FloorToInt(timeRemaining % 60f);
            timerText.text = $"{minutes:00}:{seconds:00}";
        }
    }

    /// <summary>
    /// 添加击杀信息
    /// </summary>
    public void AddKillFeed(string killerName, string victimName)
    {
        if (killFeedContainer == null || killFeedItemPrefab == null) return;

        GameObject item = Instantiate(killFeedItemPrefab, killFeedContainer);
        TextMeshProUGUI text = item.GetComponentInChildren<TextMeshProUGUI>();

        if (text != null)
        {
            text.text = $"{killerName} 击杀了 {victimName}";
        }

        // 自动销毁
        Destroy(item, 5f);
    }

    /// <summary>
    /// 更新玩家数量
    /// </summary>
    public void UpdatePlayerCount(int current, int max)
    {
        if (playerCountText != null)
        {
            playerCountText.text = $"玩家: {current}/{max}";
        }
    }

    /// <summary>
    /// 更新延迟
    /// </summary>
    public void UpdatePing(int ping)
    {
        if (pingText != null)
        {
            pingText.text = $"延迟: {ping}ms";
        }
    }

    // 事件处理
    private void OnDamageEvent(DamageEvent e)
    {
        // 如果是本地玩家受伤，更新生命值
        // 这里需要判断是否是本地玩家
    }

    private void OnTankDeathEvent(TankDeathEvent e)
    {
        // 添加击杀信息
        // 这里需要获取击杀者和被击杀者的名字
    }

    private void OnGameEndEvent(GameEndEvent e)
    {
        // 显示游戏结束UI
        UIManager.Instance.OpenPanel<GameResultUI>(ResourceLabels.GameResultPrefab);
    }
}
```

## 7.4 主菜单UI

### 文件：`_Project/Scripts/Presentation/UI/MainMenuUI.cs`

```csharp
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 主菜单UI
/// </summary>
public class MainMenuUI : UIPanel
{
    [Header("按钮")]
    [SerializeField] private Button createRoomButton;
    [SerializeField] private Button joinRoomButton;
    [SerializeField] private Button quickMatchButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button quitButton;

    [Header("输入")]
    [SerializeField] private TMP_InputField roomNameInput;
    [SerializeField] private TMP_InputField playerNameInput;

    [Header("状态")]
    [SerializeField] private TextMeshProUGUI statusText;
    [SerializeField] private GameObject loadingPanel;

    private void Start()
    {
        // 绑定按钮事件
        createRoomButton.onClick.AddListener(OnCreateRoom);
        joinRoomButton.onClick.AddListener(OnJoinRoom);
        quickMatchButton.onClick.AddListener(OnQuickMatch);
        settingsButton.onClick.AddListener(OnSettings);
        quitButton.onClick.AddListener(OnQuit);

        // 初始化玩家名称
        if (playerNameInput != null)
        {
            playerNameInput.text = PlayerPrefs.GetString("PlayerName", "Player");
        }
    }

    /// <summary>
    /// 创建房间
    /// </summary>
    private async void OnCreateRoom()
    {
        string roomName = roomNameInput.text;

        if (string.IsNullOrEmpty(roomName))
        {
            ShowStatus("请输入房间名称");
            return;
        }

        ShowLoading(true);
        ShowStatus("正在创建房间...");

        bool success = await NetworkManager.Instance.CreateRoom(roomName);

        if (success)
        {
            ShowStatus("房间创建成功！");
            // 切换到游戏场景
            // UnityEngine.SceneManagement.SceneManager.LoadScene("Battle_01");
        }
        else
        {
            ShowStatus("创建房间失败，请重试");
        }

        ShowLoading(false);
    }

    /// <summary>
    /// 加入房间
    /// </summary>
    private async void OnJoinRoom()
    {
        string roomName = roomNameInput.text;

        if (string.IsNullOrEmpty(roomName))
        {
            ShowStatus("请输入房间名称");
            return;
        }

        ShowLoading(true);
        ShowStatus("正在加入房间...");

        bool success = await NetworkManager.Instance.JoinRoom(roomName);

        if (success)
        {
            ShowStatus("加入房间成功！");
            // 切换到游戏场景
        }
        else
        {
            ShowStatus("加入房间失败，请重试");
        }

        ShowLoading(false);
    }

    /// <summary>
    /// 快速匹配
    /// </summary>
    private async void OnQuickMatch()
    {
        ShowLoading(true);
        ShowStatus("正在匹配...");

        bool success = await NetworkManager.Instance.QuickMatch();

        if (success)
        {
            ShowStatus("匹配成功！");
            // 切换到游戏场景
        }
        else
        {
            ShowStatus("匹配失败，请重试");
        }

        ShowLoading(false);
    }

    /// <summary>
    /// 设置
    /// </summary>
    private void OnSettings()
    {
        // 打开设置面板
    }

    /// <summary>
    /// 退出
    /// </summary>
    private void OnQuit()
    {
        #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
        #else
            Application.Quit();
        #endif
    }

    /// <summary>
    /// 显示状态信息
    /// </summary>
    private void ShowStatus(string message)
    {
        if (statusText != null)
        {
            statusText.text = message;
        }
    }

    /// <summary>
    /// 显示/隐藏加载界面
    /// </summary>
    private void ShowLoading(bool show)
    {
        if (loadingPanel != null)
        {
            loadingPanel.SetActive(show);
        }
    }

    /// <summary>
    /// 保存玩家名称
    /// </summary>
    private void OnPlayerNameChanged(string newName)
    {
        PlayerPrefs.SetString("PlayerName", newName);
    }
}
```

## 7.5 游戏结算UI

### 文件：`_Project/Scripts/Presentation/UI/GameResultUI.cs`

```csharp
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 游戏结算UI
/// </summary>
public class GameResultUI : UIPanel
{
    [Header("结果显示")]
    [SerializeField] private TextMeshProUGUI winnerText;
    [SerializeField] private TextMeshProUGUI resultText;

    [Header("计分板")]
    [SerializeField] private Transform scoreContainer;
    [SerializeField] private GameObject scoreItemPrefab;

    [Header("按钮")]
    [SerializeField] private Button backToMenuButton;
    [SerializeField] private Button playAgainButton;

    private void Start()
    {
        // 绑定按钮事件
        backToMenuButton.onClick.AddListener(OnBackToMenu);
        playAgainButton.onClick.AddListener(OnPlayAgain);
    }

    /// <summary>
    /// 显示游戏结果
    /// </summary>
    public void ShowResult(int winnerId, Dictionary<int, int> scores)
    {
        // 显示获胜者
        if (winnerText != null)
        {
            winnerText.text = $"玩家 {winnerId} 获胜！";
        }

        // 显示结果文字
        if (resultText != null)
        {
            resultText.text = "游戏结束";
        }

        // 显示计分板
        DisplayScores(scores);
    }

    /// <summary>
    /// 显示计分板
    /// </summary>
    private void DisplayScores(Dictionary<int, int> scores)
    {
        // 清空现有内容
        foreach (Transform child in scoreContainer)
        {
            Destroy(child.gameObject);
        }

        // 按分数排序
        List<KeyValuePair<int, int>> sortedScores = new List<KeyValuePair<int, int>>(scores);
        sortedScores.Sort((x, y) => y.Value.CompareTo(x.Value));

        // 创建计分项
        int rank = 1;
        foreach (var score in sortedScores)
        {
            GameObject item = Instantiate(scoreItemPrefab, scoreContainer);

            TextMeshProUGUI rankText = item.transform.Find("RankText")?.GetComponent<TextMeshProUGUI>();
            TextMeshProUGUI nameText = item.transform.Find("NameText")?.GetComponent<TextMeshProUGUI>();
            TextMeshProUGUI scoreText = item.transform.Find("ScoreText")?.GetComponent<TextMeshProUGUI>();

            if (rankText != null) rankText.text = $"#{rank}";
            if (nameText != null) nameText.text = $"玩家 {score.Key}";
            if (scoreText != null) scoreText.text = score.Value.ToString();

            rank++;
        }
    }

    /// <summary>
    /// 返回主菜单
    /// </summary>
    private void OnBackToMenu()
    {
        // 断开网络连接
        NetworkManager.Instance.Disconnect();

        // 加载主菜单场景
        UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
    }

    /// <summary>
    /// 再来一局
    /// </summary>
    private void OnPlayAgain()
    {
        // 重新加载当前场景
        UnityEngine.SceneManagement.SceneManager.LoadScene(
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name
        );
    }
}
```

## 7.6 创建UI预制体

### 主菜单UI预制体

1. 创建Canvas对象 `MainMenuCanvas`
2. 设置Canvas：
   - Render Mode: Screen Space - Overlay
   - Canvas Scaler: Scale With Screen Size, 1920x1080
3. 添加UI元素：
   - 标题文本
   - 玩家名称输入框
   - 房间名称输入框
   - 创建房间按钮
   - 加入房间按钮
   - 快速匹配按钮
   - 状态文本
   - 加载面板
4. 添加 `MainMenuUI` 组件
5. 绑定所有引用
6. 保存为Prefab

### 战斗HUD预制体

1. 创建Canvas对象 `BattleHUDCanvas`
2. 添加UI元素：
   - 生命值条（Slider）
   - 生命值文本
   - 准星图片
   - 分数文本
   - 时间文本
   - 击杀信息容器
   - 玩家数量文本
   - 延迟文本
3. 添加 `BattleHUD` 组件
4. 绑定所有引用
5. 保存为Prefab

### 游戏结算UI预制体

1. 创建Canvas对象 `GameResultCanvas`
2. 添加UI元素：
   - 获胜者文本
   - 结果文本
   - 计分板容器
   - 返回菜单按钮
   - 再来一局按钮
3. 添加 `GameResultUI` 组件
4. 绑定所有引用
5. 保存为Prefab

***

# 第八章：联调测试与发布

## 8.1 创建测试场景

### 步骤1：创建Battle\_01场景

1. 创建新场景 `Battle_01`
2. 保存到 `_Project/Scenes/`

### 步骤2：添加基础环境

1. 创建地面：
   - Plane，缩放 (10, 1, 10)
   - 添加材质
2. 创建障碍物：
   - 几个Cube作为掩体
   - 添加碰撞体

### 步骤3：添加网络管理器

1. 创建空对象 `NetworkManager`
2. 添加 `NetworkManager` 组件
3. 添加 `NetworkInputManager` 组件
4. 添加 `GameNetworkCallbacks` 组件

### 步骤4：添加游戏管理器

1. 创建空对象 `GameManager`
2. 添加 `GameManager` 组件
3. 添加 `FreeForAllMode` 组件
4. 配置：
   - Tank Prefab: 拖入坦克预制体
   - Spawn Points: 创建几个重生点
   - Score To Win: 10
   - Time Limit: 300

### 步骤5：添加UI

1. 删除场景中的默认Canvas
2. 添加 `UIManager` 空对象
3. 添加 `BattleHUDCanvas` 预制体

### 步骤6：添加相机

1. 创建 `CameraController` 脚本：

```csharp
using UnityEngine;

/// <summary>
/// 相机控制器 - 跟随本地玩家坦克
/// </summary>
public class CameraController : MonoBehaviour
{
    [Header("配置")]
    [SerializeField] private Vector3 offset = new Vector3(0, 10, -10);
    [SerializeField] private float smoothSpeed = 5f;

    private Transform target;

    private void LateUpdate()
    {
        if (target == null)
        {
            // 尝试找到本地玩家坦克
            FindLocalTank();
            return;
        }

        // 平滑跟随目标
        Vector3 targetPosition = target.position + offset;
        transform.position = Vector3.Lerp(transform.position, targetPosition, smoothSpeed * Time.deltaTime);

        // 看向目标
        transform.LookAt(target);
    }

    private void FindLocalTank()
    {
        // 这里需要从GameManager获取本地坦克
        // 简化处理
        TankController[] tanks = FindObjectsOfType<TankController>();
        foreach (var tank in tanks)
        {
            if (tank.Object != null && tank.Object.HasInputAuthority)
            {
                target = tank.transform;
                break;
            }
        }
    }
}
```

1. 将脚本添加到主相机
2. 配置offset参数

## 8.2 测试流程

### 单机测试

1. 运行Battle\_01场景
2. 检查坦克是否正确生成
3. 测试移动（WASD）
4. 测试炮塔旋转（鼠标）
5. 测试开火（鼠标左键）
6. 检查UI显示是否正确

### 双机联机测试

1. **电脑A**：创建房间
   - 运行游戏
   - 输入房间名称
   - 点击创建房间
2. **电脑B**：加入房间
   - 运行游戏
   - 输入相同房间名称
   - 点击加入房间
3. **测试项目**：
   - 两台电脑是否都能看到对方
   - 移动是否同步
   - 开火是否同步
   - 伤害是否正确
   - 分数是否正确
   - 游戏结束是否正常

## 8.3 常见问题解决

### 问题1：Mirror连接失败

**解决方案**：

1. 检查NetworkManager组件是否正确配置
2. 检查KcpTransport组件是否存在
3. 检查网络连接和防火墙设置

### 问题2：网络同步延迟

**解决方案**：

1. 检查网络环境
2. 调整NetworkTransform的同步频率
3. 使用预测和插值

### 问题3：UI不显示

**解决方案**：

1. 检查Canvas设置
2. 检查EventSystem是否存在
3. 检查UI组件引用

### 问题4：坦克穿模

**解决方案**：

1. 检查CharacterController设置
2. 检查碰撞体设置
3. 调整移动速度

## 8.4 发布准备

### 步骤1：优化设置

1. **Quality Settings**：
   - 根据目标平台调整质量
   - 设置合适的阴影距离
2. **Player Settings**：
   - 设置公司名称和产品名称
   - 设置版本号
   - 设置图标
3. **Build Settings**：
   - 添加所有需要的场景
   - 选择目标平台

### 步骤2：打包测试

1. 打包Windows版本
2. 在不同电脑上测试
3. 测试联机功能

### 步骤3：发布

1. 创建安装包
2. 编写说明文档
3. 上传到服务器或平台

***

# 附录

## A. 完整项目结构

```
Assets/
├── _Project/
│   ├── Scripts/
│   │   ├── Core/
│   │   │   ├── EventSystem/
│   │   │   │   ├── EventSystem.cs
│   │   │   │   └── GameEvents.cs
│   │   │   ├── NetworkSystem/
│   │   │   │   ├── NetworkManager.cs
│   │   │   │   ├── NetworkInputManager.cs
│   │   │   │   └── GameNetworkCallbacks.cs
│   │   │   └── ResourceSystem/
│   │   │       ├── ResourceManager.cs
│   │   │       └── ResourceLabels.cs
│   │   │
│   │   ├── Gameplay/
│   │   │   ├── Tank/
│   │   │   │   ├── TankController.cs
│   │   │   │   ├── TankMovement.cs
│   │   │   │   ├── TankTurret.cs
│   │   │   │   ├── TankHealth.cs
│   │   │   │   └── TankConfig.cs
│   │   │   ├── Combat/
│   │   │   │   ├── Projectile.cs
│   │   │   │   └── DamageSystem.cs
│   │   │   └── GameMode/
│   │   │       ├── IGameMode.cs
│   │   │       ├── FreeForAllMode.cs
│   │   │       └── GameManager.cs
│   │   │
│   │   ├── Presentation/
│   │   │   ├── UI/
│   │   │   │   ├── UIManager.cs
│   │   │   │   ├── UIPanel.cs
│   │   │   │   ├── BattleHUD.cs
│   │   │   │   ├── MainMenuUI.cs
│   │   │   │   └── GameResultUI.cs
│   │   │   └── VFX/
│   │   │       └── VFXManager.cs
│   │   │
│   │   └── Infrastructure/
│   │       ├── ObjectPool/
│   │       │   └── ObjectPool.cs
│   │       └── Utilities/
│   │           ├── Singleton.cs
│   │           └── CameraController.cs
│   │
│   ├── Prefabs/
│   │   ├── Tank/
│   │   │   └── BasicTank.prefab
│   │   ├── Projectile/
│   │   │   └── Shell.prefab
│   │   ├── VFX/
│   │   │   ├── Explosion.prefab
│   │   │   └── HitEffect.prefab
│   │   └── UI/
│   │       ├── BattleHUD.prefab
│   │       ├── MainMenu.prefab
│   │       └── GameResult.prefab
│   │
│   ├── Materials/
│   ├── Textures/
│   ├── Configs/
│   │   └── BasicTankConfig.asset
│   └── Scenes/
│       ├── MainMenu.unity
│       └── Battle_01.unity
│
├── Mirror/                    （Mirror框架，自动生成）
│   ├── Core/
│   ├── Examples/
│   └── Transports/
│
└── Settings/
    └── URPSettings/
```

## B. 参考资源

- [Unity 6.3 LTS Documentation](https://docs.unity3d.com/6000.0/Documentation/Manual/)
- [Mirror Documentation](https://mirror-networking.com/docs/)
- [Mirror GitHub](https://github.com/MirrorNetworking/Mirror)
- [Addressables Documentation](https://docs.unity3d.com/Packages/com.unity.addressables@2.2/manual/index.html)

## C. 版本历史

| 版本   | 日期         | 说明   |
| ---- | ---------- | ---- |
| v1.0 | 2026-05-21 | 初始版本（Photon Fusion） |
| v2.0 | 2026-06-06 | 迁移至 Mirror Networking |

***

**文档版本**: v2.0
**创建日期**: 2026年5月21日
**更新日期**: 2026年6月6日
