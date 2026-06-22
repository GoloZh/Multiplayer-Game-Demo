using Mirror;
using UnityEngine;

/// <summary>
/// 玩家级游戏数据同步-服务器写入，客户端读取
/// 每个玩家的坦克上面挂载一个
/// 只用来管理时间及分数的syncvar同步
/// </summary>
/// 

//battleHUD读取PlayerGameSync的数据
public class PlayerGameSync : NetworkBehaviour
{
    [SyncVar] public int playerScore;
    [SyncVar] public float syncRemainingTime;
}