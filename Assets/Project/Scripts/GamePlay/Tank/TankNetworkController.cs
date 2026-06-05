using UnityEngine;
using Mirror;

/// <summary>
/// 联机模式控制器 - 统一调度所有坦克子组件
/// </summary>
public class TankNetworkController : NetworkBehaviour
{
    [Header("组件引用")]
    [SerializeField] private TankMovement movement;
    [SerializeField] private TankTurrent turrent;
    [SerializeField] private TankFire fire;
    [SerializeField] private TankCamera camera;

    private ITankinput input;

    private void Awake()
    {
        input = GetComponent<ITankinput>();
    }

    private void Update()
    {
        if (!isLocalPlayer) return;

        // 1. 摄像机处理（输入 + 跟随 + 计算瞄准点）
        camera.ProcessCamera(input);
        Vector3 aimPoint = camera.GetAimPoint();

        // 2. 炮塔旋转
        turrent.ProcessTurrentRotation(aimPoint);

        // 3. 开火
        fire.ProcessFire(input, aimPoint);
    }

    private void FixedUpdate()
    {
        if (!isLocalPlayer) return;
        movement.ProcessMovement(input);
    }
}
