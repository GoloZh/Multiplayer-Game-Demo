using UnityEngine;

/// <summary>
/// 单机模式控制器 - 统一调度所有坦克子组件
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class TankController : MonoBehaviour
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
        if (input == null)
        {
            Debug.LogError("[TankController] 缺少输入组件 (ITankinput)", this);
            enabled = false;
        }
    }

    private void Update()
    {
        // 1. 摄像机处理
        camera.ProcessCamera(input);
        Vector3 aimPoint = camera.GetAimPoint();

        // 2. 炮塔旋转
        turrent.ProcessTurrentRotation(aimPoint);

        // 3. 开火
        fire.ProcessFire(input, aimPoint,0);
    }

    private void FixedUpdate()
    {
        movement.ProcessMovement(input);
    }
}
