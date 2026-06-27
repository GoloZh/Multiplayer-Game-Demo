using Mirror;
using UnityEngine;

/// <summary>
/// 可破坏障碍物 — 被弹丸命中会损坏，支持多个损坏阶段
/// 网络同步：血量 SyncVar + 外观 ClientRpc
/// </summary>
public class DestructibleObstacle : NetworkBehaviour, IDamageable
{
    [Header("生命值")]
    [SerializeField] private float maxHealth = 100f;

    [SyncVar(hook = nameof(OnHealthChanged))]
    private float currentHealth;

    [Header("损坏阶段")]
    [SerializeField] private GameObject intactModel;
    [SerializeField] private GameObject damagedModel;
    [SerializeField] private GameObject destroyedModel;

    [Header("特效")]
    [SerializeField] private GameObject destroyEffectPrefab;

    [Header("损坏阈值")]
    [SerializeField] private float damagedThreshold = 0.5f;
    [SerializeField] private float destroyedThreshold = 0f;

    // IDamageable 接口
    public float Health => currentHealth;
    public float MaxHealth => maxHealth;
    public bool Alive => currentHealth > 0;

    private void Awake()
    {
        currentHealth = maxHealth;
    }

    public override void OnStartClient()
    {
        // 客户端加入时，根据当前血量同步外观
        UpdateVisual();
    }

    private void OnHealthChanged(float oldHealth, float newHealth)
    {
        // 客户端收到血量变化时更新外观
        UpdateVisual();
    }

    public void TakeDamage(float damage, int attackerConnectionID)
    {
        if (!Alive) return;
        if (NetworkServer.active && !isServer) return;

        currentHealth -= damage;
        currentHealth = Mathf.Max(currentHealth, 0);

        if (currentHealth <= destroyedThreshold)
        {
            Die();
        }
    }

    private void UpdateVisual()
    {
        float healthPercent = currentHealth / maxHealth;

        if (healthPercent > damagedThreshold)
        {
            SetModelActive(intactModel, true);
            SetModelActive(damagedModel, false);
            SetModelActive(destroyedModel, false);
        }
        else if (healthPercent > destroyedThreshold)
        {
            SetModelActive(intactModel, false);
            SetModelActive(damagedModel, true);
            SetModelActive(destroyedModel, false);
        }
        else
        {
            SetModelActive(intactModel, false);
            SetModelActive(damagedModel, false);
            SetModelActive(destroyedModel, true);
        }
    }

    private void SetModelActive(GameObject model, bool active)
    {
        if (model != null)
            model.SetActive(active);
    }

    private void Die()
    {
        // 通知所有客户端播放销毁特效
        RpcPlayDestroyEffect();

        // 网络销毁（同步到所有客户端）
        NetworkServer.Destroy(gameObject);
    }

    [ClientRpc]
    private void RpcPlayDestroyEffect()
    {
        if (destroyEffectPrefab != null)
        {
            Instantiate(destroyEffectPrefab, transform.position, Quaternion.identity);
        }
    }
}
