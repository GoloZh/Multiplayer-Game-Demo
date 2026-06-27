using UnityEngine;
using Mirror;
using System;
using System.Collections;


public class HitEffectSpawner : NetworkBehaviour
{
    public static HitEffectSpawner Instance { get; private set; }

    [SerializeField] private GameObject hitEffectPrefab;



    private void Awake()
    {
        Instance = this;
    }

    public void SpawnEffect(Vector3 position, Vector3 normal)
    {
        RpcSpawn(position, normal);

    }


    [ClientRpc]
    private void RpcSpawn(Vector3 position, Vector3 normal)
    {
        //优先使用对象池，没有就直接实例化
        if (ObjectPool.Instance != null)
        {
            GameObject effect = ObjectPool.Instance.Get("HitEffect", position, Quaternion.LookRotation(normal));
            if (effect != null)
            {
                //3秒后归还到池
                StartCoroutine(ReturnAfterDelay("HitEffect", effect, 3f));
            }
        }
        else if (hitEffectPrefab != null)
        {
            Instantiate(hitEffectPrefab, position, Quaternion.LookRotation(normal));

        }


    }

    private IEnumerator ReturnAfterDelay(string id, GameObject obj, float delay)
    {
        yield return new WaitForSeconds(delay);
        if(obj != null && obj.activeInHierarchy)
        {
            ObjectPool.Instance.Return(id, obj);
        }
    }


    
}
