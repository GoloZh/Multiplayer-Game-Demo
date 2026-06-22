using UnityEngine;
using Mirror;

public class TankFire : MonoBehaviour
{
    [Header("引用")]
    [SerializeField] private Transform firePoint;
    [SerializeField] private TankConfig config;
    [SerializeField] private GameObject projectilePrefab; //弹丸预制体

    private float lastFireTime; //上一次的开火时间

    private void Awake()
    {
        if (firePoint == null)
        {
            Debug.Log($"[{nameof(TankFire)}]缺少 firePoint 引用", this);
            enabled = false;
        }
    }

    public void ProcessFire(ITankinput input, Vector3 aimPoint,int attackerID)
    {
        if (input == null) return;    //如果输入为空，退出
        if (!input.FireTriggered) return;   //如果刚开过火，退出
        if (!CanFire()) return;         //如果不能开火直接退出
        Fire(aimPoint,attackerID);
    }

    //服务器调用（开火已由客户端确认）
    public void ProcessFireServer(Vector3 aimPoint,int attackerID)
    {
        if (!CanFire()) return;
        Fire(aimPoint,attackerID);
    }

    //开火状态
    private bool CanFire()
    {
        return Time.time - lastFireTime >= config.fireCooldown; //
    }

    //射击方法（服务器调用）
    private void Fire(Vector3 targetPoint,int attackerID)
    {
        lastFireTime = Time.time;

        //计算从炮管到命中点的方向
        Vector3 fireDir = (targetPoint - firePoint.position).normalized;

        Debug.Log($"开火!方向 : {fireDir}");

        //在服务器上生成弹丸并同步到所有客户端
        if (projectilePrefab != null)
        {
            GameObject obj = Instantiate(projectilePrefab, firePoint.position, Quaternion.LookRotation(fireDir));
            Projectile proj = obj.GetComponent<Projectile>();
            if (proj != null)
            {
                proj.Initialize(fireDir, config.projectileSpeed, config.fireDamage, config.fireRange,attackerID);
            }
            //同步到所有客户端
            NetworkServer.Spawn(obj);
        }
    }




}
