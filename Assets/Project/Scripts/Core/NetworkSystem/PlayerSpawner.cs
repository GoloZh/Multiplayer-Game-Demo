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

    private NetworkRunner runner;

    public override void Spawned()
    {
        base.Spawned();
        runner = Runner;
    }

    /// <summary>
    /// 玩家加入时调用
    /// </summary>
    public void PlayerJoined(PlayerRef player)
    {
        if (runner == null) return;

        // 只在 Host/Server 上生成玩家
        if (!runner.IsServer) return;

        Debug.Log($"PlayerSpawner: Spawning tank for player {player}");

        // 选择生成点
        Vector3 spawnPosition = GetSpawnPosition(player);
        Quaternion spawnRotation = Quaternion.identity;

        // 生成坦克
        NetworkObject tankInstance = runner.Spawn(
            tankPrefab,
            spawnPosition,
            spawnRotation,
            player
        );

        if (tankInstance != null)
        {
            Debug.Log($"PlayerSpawner: Tank spawned for player {player}");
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
        if (runner == null) return;

        Debug.Log($"PlayerSpawner: Player {player} left, despawning tank");

        // 查找并销毁该玩家的所有网络对象
        foreach (var networkObject in runner.GetAllNetworkObjects())
        {
            if (networkObject.InputAuthority == player)
            {
                runner.Despawn(networkObject);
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
