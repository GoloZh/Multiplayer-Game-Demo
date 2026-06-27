using Mirror;
using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class FreeForAllMode : NetworkBehaviour
{
    [Header("游戏配置")]
    [SerializeField] private int scoreToWin = 10;    //胜利条件
    [SerializeField] private float timeLimit = 300f; //时间限制
    [SerializeField] private float respawnDelay = 3f; //重生延迟
    [SerializeField] private Transform[] spawnPoints; //生成点集合

    private const int MAX_PLAYERS = 16;               //最大玩家数量

    //网络同步变量
    private Dictionary<int, int> playerScores = new Dictionary<int, int>();
    private Dictionary<int, int> playerDeaths = new Dictionary<int, int>();
    [SyncVar] private float remainingTime;            //剩余时间
    [SyncVar] private bool isGameActive;              //游戏是否处于活跃状态

    //公开属性(供HUD读取 )
    public bool IsGameActive => isGameActive;
    public float RemainingTime => remainingTime;
    public int ScoreToWin => scoreToWin;

    private bool initialized = false;     //是否初始化过了



    [System.NonSerialized] private float lastSyncTime = 0f;

    #region 生命周期方法
    private void Start()
    {
        //单机、联机都订阅事件
        TankHealth.OnTankDeath += HandleTankDeath;
        InitializeState();
    }


    private void Update()
    {
        //单机、联机兼容
        if (NetworkServer.active && !isServer) return;
        if (!isGameActive) return;

        remainingTime -= Time.deltaTime;
        if (remainingTime <= 0)
        {
            remainingTime = 0;
            EndGame();
        }

        //每秒同步一次给客户端
        if (Time.time - lastSyncTime >= 1f)
        {
            lastSyncTime = Time.time;
            SyncDataToTanks();
        }

    }


    //生成玩家触发
    public override void OnStartServer()
    {

        InitializeState();
    }

    private void OnDestroy()
    {
        TankHealth.OnTankDeath -= HandleTankDeath;   //取消订阅
    }

    #endregion

    #region 初始化方法
    //初始化
    private void InitializeState()
    {
        if (initialized) return;
        initialized = true;
        playerScores.Clear();
        playerDeaths.Clear();
        remainingTime = timeLimit;
        isGameActive = true;
    }
    #endregion



    #region 死亡事件
    //处理坦克死亡
    private void HandleTankDeath(int victimId, int killerId)
    {
        if (!isGameActive) return;

        //更新记分
        if (!playerScores.ContainsKey(killerId))
        {
            playerScores[killerId] = 0;

        }
        playerScores[killerId]++;

        if (!playerDeaths.ContainsKey(victimId))
        {
            playerDeaths[victimId] = 0;
        }
        playerDeaths[victimId]++;

        RpcKillNotification(killerId, victimId);
        StartCoroutine(RespawnTank(victimId));
        SyncDataToTanks();

        if (CheckWinCondition())
        {
            EndGame();
        }


    }

    #endregion



    #region 游戏玩法功能

    #region 检查获胜条件
    private bool CheckWinCondition()
    {
        foreach (var score in playerScores.Values)
        {
            if (score >= scoreToWin)
            {
                return true;
            }
        }

        if (remainingTime <= 0)
        {
            return true;
        }
        return false;
    }
    #endregion

    #region 游戏结束功能
    private void EndGame()
    {
        isGameActive = false;
        int winnerID = GetWinnerId();
        int winnerScore = playerScores.ContainsKey(winnerID) ? playerScores[winnerID] : 0;
        RpcGameEnd(winnerID, winnerScore);

    }
    #endregion

    #region 获取胜者ID功能、
    //获取胜者的连接ID
    private int GetWinnerId()
    {
        int maxScore = -1;
        int winner = -1;
        foreach (var kvp in playerScores)
        {
            if (kvp.Value > maxScore)
            {
                maxScore = kvp.Value;
                winner = kvp.Key;
            }
        }
        return winner;
    }
    #endregion


    #region 获得指定ID的分数
    public int GetScore(int connectionId)
    {
        if (playerScores.TryGetValue(connectionId, out int score))
        {
            return score;
        }
        return 0;
    }
    #endregion

    #region 根据坦克ID复活指定坦克
    private IEnumerator RespawnTank(int connectionId)
    {
        yield return new WaitForSeconds(respawnDelay);

        TankHealth tankHealth = null;

        if (NetworkServer.active)
        {
            // 联机模式：通过 connectionId 查找
            // 注意：NetworkServer.connections 不包含 host 的 LocalConnection
            // 需要遍历所有已 Spawn 的玩家对象
            foreach (var identity in NetworkServer.spawned.Values)
            {
                if (identity.connectionToClient != null && identity.connectionToClient.connectionId == connectionId)
                {
                    tankHealth = identity.GetComponent<TankHealth>();
                    break;
                }
            }
        }
        else
        {
            // 单机模式：直接查找
            tankHealth = FindAnyObjectByType<TankHealth>();
        }

        if (tankHealth != null)
        {
            Transform spawn = spawnPoints[Random.Range(0, spawnPoints.Length)];
            tankHealth.Respawn(spawn.position);
        }
    }
    #endregion


    #region 网络客户端相关功能
    //CLientRpc用来通告客户端
    [ClientRpc]
    private void RpcKillNotification(int killerId, int victimId)
    {
        Debug.Log($"玩家{killerId} 击杀了 玩家{victimId}");
    }

    [ClientRpc]
    private void RpcGameEnd(int winnerId, int winnerScore)
    {
        Debug.Log($"游戏结束！玩家{winnerId} 获胜，击杀数: {winnerScore}");
        UIEvents.GameEnd(winnerId, winnerScore);
    }

    //[ClientRpc]
    //private void RpcUpdateScoreboard(int[] scores, float time)
    //{
    //    //客户端收到后存到本地，HUD读取
    //    playerScores = scores;
    //    remainingTime = time;
    //}
    #endregion

    #region 坦克分数及时间的同步

    private void SyncDataToTanks()
    {
        foreach (var conn in NetworkServer.connections.Values)
        {
            if (conn.identity != null) 
            {
                var sync = conn.identity.GetComponent<PlayerGameSync>();
                if (sync != null)
                {
                    int id = conn.connectionId;
                    sync.playerScore = playerScores.ContainsKey(id) ? playerScores[id] : 0;
                    sync.syncRemainingTime = remainingTime;
                }

            }
        }


    }

    #endregion

    #endregion
}
