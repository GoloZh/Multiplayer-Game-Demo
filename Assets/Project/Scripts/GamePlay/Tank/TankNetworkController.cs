using UnityEngine;
using Mirror;

/// <summary>
/// 联机模式控制器 - 统一调度所有坦克子组件
/// 客户端读取输入 → 发送到服务器 → 服务器处理 → NetworkTransformReliable 同步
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

        // 摄像机始终在本地处理（纯视觉，不影响网络同步）
        camera.ProcessCamera(input);
    }

    private void FixedUpdate()
    {
        if (!isLocalPlayer) return;

        // 读取本地输入，发送到服务器
        Vector3 aimPoint = camera.GetAimPoint();
        CmdSendInput(input.Throttle, input.Steer, input.FireTriggered, aimPoint);
    }

    /// <summary>
    /// 客户端发送输入到服务器
    /// </summary>
    [Command]
    private void CmdSendInput(float throttle, float steer, bool fireTriggered, Vector3 aimPoint)
    {
        // 服务器处理移动
        movement.ProcessMovement(throttle, steer);

        // 服务器处理炮塔旋转
        turrent.ProcessTurrentRotation(aimPoint);

        // 服务器处理开火
        if (fireTriggered)
        {
            //调用目标点及id，通过connectionTOClient.connectionID
            fire.ProcessFireServer(aimPoint,connectionToClient.connectionId);
        }
    }
}
