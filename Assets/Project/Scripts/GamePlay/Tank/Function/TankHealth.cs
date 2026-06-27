using UnityEngine;
using Mirror;
using Unity.VisualScripting;


public class TankHealth : NetworkBehaviour,IDamageable
{
    /// <summary>
    /// 该生命组件处理受伤方法，伤害计算，死亡，复活等方法
    /// 生命值通过 Mirror SyncVar 自动同步到所有客户端
    /// 单机模式下同样可用（NetworkServer.active = false 时跳过网络检查）
    /// </summary>

    //SyncVar : 服务器修改后 ， mirror自动同步到所有的客户端
    //hook：值发生变化的时候，在客户端触发回调（扩展点）
    [SyncVar(hook = nameof(OnHealthChanged))]
    public float health;

    //本地缓存，从ScriptableObject初始化，所有客户端相同无需同步
    private float maxHealth;

    //接口实现
    public float Health => health;
    public float MaxHealth => maxHealth;
    public bool Alive => health > 0;

    //静态死亡事件（victimID，killerID）
    public static event System.Action<int, int> OnTankDeath;
    private int ownerConnectionID;


    [Header("参数引入")]
    [SerializeField] private TankConfig config;

    private void Awake()
    {
        if (config == null)
        {
            Debug.Log("缺少生命参数组件");
            enabled = false;
            return;
        }
        maxHealth = config.maxHealth;
        health = maxHealth;
    }

    public override void OnStartServer()     //对象被spawn的时候触发
    {
        ownerConnectionID = connectionToClient.connectionId;
    }

    
    private void OnHealthChanged(float oldHealth,float newHealth)
    {
        // 扩展点：后续可添加受伤闪烁、受击音效等
    }




    //接口受伤方法
    public void TakeDamage(float damage,int attackerConnectionID)
    {
        //网络模式下只允许服务器执行；单机模式下直接执行
        if ((NetworkServer.active && !isServer))
        {
            return;
        }
        if (!Alive) return;

        float resultDamage = CalculateDamage(damage);
        health -= resultDamage;
        health = Mathf.Max(health, 0);
        Debug.Log("当前生命剩余" + health);
        if (health <= 0)
        {
            Die(attackerConnectionID);
        }

    }


    //关于伤害的计算
    private float CalculateDamage(float baseDamage)
    {
        //护甲减伤
        float damage = DamageSystem.CalculateArmorReduction(baseDamage, config.armor);

        //护甲判定(10%暴击率，1.5倍暴击伤害）
        damage = DamageSystem.CalculateCriticalDamage(damage, 1.5f, 0.1f);

        return damage;
    }

    //死亡入口-根据网络模式选择执行方式
    private void Die(int killerConnectionID)
    {
        //事件在两种模式下都触发
        OnTankDeath?.Invoke(ownerConnectionID, killerConnectionID);

        // 通过 EventSystem 发布死亡事件（解耦）
        if (GameEventSystem.Instance != null)
        {
            GameEventSystem.Instance.Publish(new TankDeathEvent
            {
                VictimID = ownerConnectionID,
                KillerID = killerConnectionID,
                DeathPosition = transform.position
            });
        }

        if (NetworkServer.active)
        {
            DieRpc();
        }
        else
        {
            DieLocal();
        }
    }

    //ClientRpc:通知所有客户端执行死亡逻辑
    [ClientRpc]
    private void DieRpc()
    {
        DieLocal();
        Debug.Log("通知所有客户端，死亡");

    }

    //本地死亡逻辑
    private void DieLocal()
    {
        Debug.Log("坦克被击毁");
        // TODO: 后续死亡效果
    }


    //复活效果
    public void Respawn(Vector3 spawnPosition)
    {
        if (NetworkServer.active && !isServer) return;
        health = maxHealth;
        transform.position = spawnPosition;
        var rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
    }


}
