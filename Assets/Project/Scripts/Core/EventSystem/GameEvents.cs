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
public class TankSpawnEvent:GameEvent
{
    public int TankID;
    public Vector3 Position;
}

/// <summary>
/// 坦克死亡事件
/// </summary>
public class TankDeathEvent: GameEvent
{
    public int VictimID;
    public int KillerID;
    public Vector3 DeathPosition;
}

/// <summary>
/// 伤害事件
/// </summary>
public class DamageEvent: GameEvent
{
    public int AttackerID;
    public int TargetID;
    public float Damage;
    public Vector3 HitPoint;
}

/// <summary>
///  卡火事件
/// </summary>
public class WeaponFireEvent : GameEvent
{
    public int TankID;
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
    public int WinnerID;
    public int WinnerScore;
}

/// <summary>
/// 玩家加入事件
/// </summary>
public class PlayerJoinEvent : GameEvent
{
    public int PlayerID;
}


/// <summary>
/// 玩家离开事件
/// </summary>
public class PlayerLeaveEvent : GameEvent
{
    public int PlayerID;
}