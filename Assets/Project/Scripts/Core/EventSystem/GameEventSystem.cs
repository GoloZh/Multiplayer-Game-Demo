using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 事件系统 — 解耦模块通信
/// 订阅/发布模式，支持泛型事件
/// </summary>
public class GameEventSystem : MonoBehaviour
{
    public static GameEventSystem Instance { get; private set; }

    // 事件处理器字典
    private Dictionary<Type, List<Delegate>> eventHandlers = new Dictionary<Type, List<Delegate>>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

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
                    Debug.LogError($"GameEventSystem: 处理事件 {eventType.Name} 时出错: {e.Message}");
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