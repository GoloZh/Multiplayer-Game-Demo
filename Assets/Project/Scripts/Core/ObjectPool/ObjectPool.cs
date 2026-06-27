using UnityEngine;
using System.Collections.Generic;
using System;

/// <summary>
/// 对象池-减少 Instantiate/Destroy 的GC
/// </summary>
public class ObjectPool : MonoBehaviour
{
    //单列模式
    public static ObjectPool Instance { get; private set; }

    [Serializable]
    public class Pool
    {
        public string id;    //池标识
        public GameObject prefab;   //预制体
        public int initialSize = 10; //初始数量
        public int maxSize = 50;     //最大数量

    }

    [SerializeField] private Pool[] pools;

    private Dictionary<string, Queue<GameObject>> available = new Dictionary<string, Queue<GameObject>>();
    private Dictionary<string, GameObject> prefabMap = new Dictionary<string, GameObject>();
    private Dictionary<string, int> activeCount = new Dictionary<string, int>();
    private Transform poolContainer;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        poolContainer = new GameObject("PoolContainer").transform;
        poolContainer.SetParent(transform);

        //初始化所有池
        foreach (var pool in pools)
        {
            InitializePool(pool);
        }


    }

    private void InitializePool(Pool pool)
    {
        available[pool.id] = new Queue<GameObject>();
        prefabMap[pool.id] = pool.prefab;
        activeCount[pool.id] = 0;

        for (int i = 0; i < pool.initialSize; i++)
        {
            GameObject obj = CreateObject(pool.id, pool.prefab);
            obj.SetActive(false);
            available[pool.id].Enqueue(obj);
        }
    }

    private GameObject CreateObject(string id, GameObject prefab)
    {
        GameObject obj = Instantiate(prefab, poolContainer);
        obj.name = prefab.name + id;
        return obj;
    }



    /// <summary>
    /// 从对象池中获取对象
    /// </summary>

    public GameObject Get(string id, Vector3 position, Quaternion rotation)
    {
        if (!prefabMap.ContainsKey(id))
        {
            Debug.Log("对象池" + id + "不存在");
            return null;
        }

        GameObject obj;

        if (available[id].Count > 0)
        {
            obj = available[id].Dequeue();

        }
        else if (activeCount[id] < pools[Array.FindIndex(pools, p => p.id == id)].maxSize)
        {
            obj = CreateObject(id, prefabMap[id]);

        }
        else
        {
            Debug.LogWarning("对象池" + id + "已满");
            return null;
        }

        obj.transform.position = position;
        obj.transform.rotation = rotation;
        obj.SetActive(true);
        activeCount[id]++;
        return obj;

    }

    public void Return(string id, GameObject obj)
    {
        if (!available.ContainsKey(id))
        {
            Destroy(obj);
            return;
        }

        obj.SetActive(false);
        available[id].Enqueue(obj);
        activeCount[id]--;
        

    }




}
