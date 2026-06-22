using UnityEngine;
using Mirror;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(NetworkIdentity))]
public class Projectile : NetworkBehaviour
{
    //弹丸的各种参数
    private float speed;
    private float damage;
    private float maxDistance;
    private Vector3 startPosition;
    private Vector3 direction;
    private bool isActive;
    //存储攻击者的ConnectionID
    private int attackerConnectionID;

    [Header("特效")]
    [SerializeField] private TrailRenderer trail;

    [Header("命中特效")]
    [SerializeField] private GameObject hitEffectPrefab;


    






    //初始化方法（服务器调用后同步到客户端）
    public void Initialize(Vector3 dir, float spd, float dmg, float dist, int attackerID)
    {
        direction = dir.normalized;
        speed = spd;
        damage = dmg;
        maxDistance = dist;
        startPosition = transform.position;
        isActive = true;
        attackerConnectionID = attackerID;
        if (trail != null) trail.Clear();
    }

    private void FixedUpdate()
    {
        // 只在服务器上处理物理逻辑
        if (!isServer) return;
        if (!isActive) return;

        float moveDistance = speed * Time.fixedDeltaTime; //移动距离

        //射线碰撞检测
        if (Physics.Raycast(transform.position, direction, out RaycastHit hit, moveDistance))
        {
            OnHit(hit);
            return;
        }

        //移动弹丸
        transform.position += direction * moveDistance;

        //超出最大距离销毁
        if (Vector3.Distance(startPosition, transform.position) > maxDistance)
        {
            NetworkServer.Destroy(gameObject);
        }
    }

    //射线检测目标（服务器）
    private void OnHit(RaycastHit hit)
    {
        IDamageable target = hit.collider.GetComponentInParent<IDamageable>(); //获得弹丸触碰到的物体的idamage组件
        if (target != null)
        {
            target.TakeDamage(damage,attackerConnectionID); //造成相应的伤害
        }

        //TODO:在这里加命中特效
        if (hitEffectPrefab != null && HitEffectSpawner.Instance != null)
        {
            HitEffectSpawner.Instance.SpawnEffect(hit.point, hit.normal);
        }

       
        NetworkServer.Destroy(gameObject);
    }





}
