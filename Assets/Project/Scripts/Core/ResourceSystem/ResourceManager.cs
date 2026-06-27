using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

/// <summary>
/// 资源管理器 — 基于 Addressables 的异步加载
/// </summary>
public class ResourceManager : MonoBehaviour
{
    public static ResourceManager Instance { get; private set; }

    // 已加载的资源句柄
    private Dictionary<string, AsyncOperationHandle> loadedHandles = new Dictionary<string, AsyncOperationHandle>();

    // 已缓存的资源
    private Dictionary<string, object> cachedAssets = new Dictionary<string, object>();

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
            Debug.LogError($"ResourceManager: 加载资源 '{address}' 失败: {handle.OperationException}");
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
            Debug.LogError($"ResourceManager: 实例化 '{address}' 失败: {handle.OperationException}");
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
}
