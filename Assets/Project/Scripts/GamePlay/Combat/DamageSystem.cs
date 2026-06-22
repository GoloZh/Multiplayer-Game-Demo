using UnityEngine;

/// <summary>
/// 伤害计算工具类-静态方法，纯计算，不依赖网络
/// </summary>
public static class DamageSystem
{

    /// <summary>
    /// 计算护甲伤害减伤
    /// 公式：实际伤害 = 基础伤害 * （100 / (100 * 护甲)）
    /// </summary>
    public static float CalculateArmorReduction(float baseDamage, float armor)
    {
        return baseDamage * (100f / (100f + armor));
    }



    /// <summary>
    /// 计算暴击伤害
    /// </summary>
    public static float CalculateCriticalDamage(float damage, float criticalMultiplier, float criticcalChance)
    {
        if (Random.value <= criticcalChance)
        {
            Debug.Log("触发了暴击伤害:" + damage * criticalMultiplier);

            return damage * criticalMultiplier;
        }
        return damage;
    }

    /// <summary>
    /// 计算剧里衰减
    /// 在falloffStart之前全额伤害，之后线性衰减到maxrange处为0
    /// </summary>
    public static float CalculateDistanceFalloff(float damage, float distance, float maxRange, float falloffStart)
    {
        if (distance <= falloffStart)
        {
            return damage;
        }
        float falloffFactor = 1f - Mathf.InverseLerp(falloffStart, maxRange, distance);
        return damage * falloffFactor;

    }

}