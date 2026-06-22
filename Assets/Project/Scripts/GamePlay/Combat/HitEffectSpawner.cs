using UnityEngine;
using Mirror;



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
        if (hitEffectPrefab != null)
        {
            Instantiate(hitEffectPrefab, position, Quaternion.LookRotation(normal));
        }
    }

    
}
