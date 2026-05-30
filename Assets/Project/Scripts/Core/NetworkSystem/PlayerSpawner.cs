using Fusion;
using UnityEngine;

/// <summary>
/// 玩家生成器 - 当玩家加入时生成坦克
/// </summary>
public class PlayerSpawner : SimulationBehaviour, IPlayerJoined, IPlayerLeft
{
    [Header("生成设置")]
    [SerializeField] private NetworkObject tankPrefab;
    [SerializeField] private Transform[] spawnPoints;

    private void Awake()
    {
        Debug.Log("PlayerSpawner: Awake called");
    }

    private void Start()
    {
        Debug.Log($"PlayerSpawner: Start called, tankPrefab={tankPrefab != null}");
    }

    /// <summary>
    /// 玩家加入时调用
    /// </summary>
    public void PlayerJoined(PlayerRef player)
    {
        Debug.Log($"PlayerSpawner: PlayerJoined called for player {player}");

        if (Runner == null)
        {
            Debug.LogError("PlayerSpawner: Runner is null!");
            return;
        }

        Debug.Log($"PlayerSpawner: Runner.IsServer={Runner.IsServer}");

        // 只在 Host/Server 上生成玩家
        if (!Runner.IsServer) return;

        if (tankPrefab == null)
        {
            Debug.LogError("PlayerSpawner: tankPrefab is null! Please assign it in Inspector.");
            return;
        }

        Debug.Log($"PlayerSpawner: Spawning tank for player {player}");

        // 选择生成点
        Vector3 spawnPosition = GetSpawnPosition(player);
        Quaternion spawnRotation = Quaternion.identity;

        // 生成坦克
        NetworkObject tankInstance = Runner.Spawn(
            tankPrefab,
            spawnPosition,
            spawnRotation,
            player
        );

        if (tankInstance != null)
        {
            Debug.Log($"PlayerSpawner: Tank spawned for player {player} at {spawnPosition}");
        }
        else
        {
            Debug.LogError($"PlayerSpawner: Failed to spawn tank for player {player}");
        }
    }

    /// <summary>
    /// 玩家离开时调用
    /// </summary>
    public void PlayerLeft(PlayerRef player)
    {
        Debug.Log($"PlayerSpawner: PlayerLeft called for player {player}");

        if (Runner == null) return;

        // 查找并销毁该玩家的所有网络对象
        foreach (var networkObject in Runner.GetAllNetworkObjects())
        {
            if (networkObject.InputAuthority == player)
            {
                Runner.Despawn(networkObject);
            }
        }
    }

    /// <summary>
    /// 获取生成位置
    /// </summary>
    private Vector3 GetSpawnPosition(PlayerRef player)
    {
        if (spawnPoints != null && spawnPoints.Length > 0)
        {
            // 使用预设的生成点
            int index = player.RawEncoded % spawnPoints.Length;
            return spawnPoints[index].position;
        }
        else
        {
            // 默认生成位置：围绕原点分布
            float angle = player.RawEncoded * 90f;
            float radius = 10f;
            return new Vector3(
                Mathf.Cos(angle * Mathf.Deg2Rad) * radius,
                1f,
                Mathf.Sin(angle * Mathf.Deg2Rad) * radius
            );
        }
    }
}
