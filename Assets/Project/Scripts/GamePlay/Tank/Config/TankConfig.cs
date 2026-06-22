using UnityEngine;

[CreateAssetMenu(menuName = "TankDemo/TankConfig",fileName ="TankConfig")]
public class TankConfig :ScriptableObject
{
    [Header("移动参数")]
    public float maxForwardSpeed = 15f;  //最大前进速度
    public float  maxReverseSpeed = 9f;   //最大后退速度
    public float moveAcceleration = 8f; //移动加速度
    public float brokeAcceleration = 12f; //刹车加速度
    public float deceleration = 10f; //自然减速


    [Header("转向参数")]
    public float turnSpeedAtStop; //原地转向速度
    public float turnSpeedAtForward; //前进转向速度
    public float turnAccel; //转向加速度


    [Header("阻力")]
    public float groundDrag = 3f; // 地面阻力
    public float airDrag = 0.5f; //空气阻力

    [Header("生命参数")]
    public float maxHealth = 100f;//最大血量
    public float armor = 10f; //护甲值

    [Header("武器参数")]
    public float fireDamage = 25f;
    public float fireCooldown = 2f;
    public float fireRange = 50f;
    public float projectileSpeed = 30f;
}
