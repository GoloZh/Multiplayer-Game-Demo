using Fusion;
using UnityEngine;

/// <summary>
/// 网络坦克适配器 - 桥接现有坦克组件与Fusion网络系统
/// </summary>
[RequireComponent(typeof(NetworkObject))]
[RequireComponent(typeof(TankMovement))]
[RequireComponent(typeof(TankTurrent))]
[RequireComponent(typeof(TankFire))]
[RequireComponent(typeof(TankHealth))]
public class NetworkTankAdapter : NetworkBehaviour
{
    [Header("组件引用")]
    [SerializeField] private TankMovement movement;
    [SerializeField] private TankTurrent turrent;
    [SerializeField] private TankFire fire;
    [SerializeField] private TankHealth health;

    // 网络同步的状态
    [Networked]
    public Vector3 NetworkPosition { get; set; }

    [Networked]
    public Quaternion NetworkRotation { get; set; }

    // 上一帧的输入，用于检测按钮按下
    private NetworkButtons previousFireButton;
    // 缓存最近一次输入，供Render()使用
    private TankNetworkInput lastInput;

    public override void Spawned()
    {
        base.Spawned();

        // 自动获取组件引用（如果未手动设置）
        if (movement == null) movement = GetComponent<TankMovement>();
        if (turrent == null) turrent = GetComponent<TankTurrent>();
        if (fire == null) fire = GetComponent<TankFire>();
        if (health == null) health = GetComponent<TankHealth>();

        // 禁用旧的输入系统（联机模式下）
        DisableLegacyInputSystem();

        // 设置初始网络状态
        NetworkPosition = transform.position;
        NetworkRotation = transform.rotation;

        Debug.Log($"NetworkTankAdapter.Spawned: Object={Object.name}, HasInputAuthority={Object.HasInputAuthority}, InputAuthority={Object.InputAuthority}, HasStateAuthority={Object.HasStateAuthority}");
    }

    /// <summary>
    /// 禁用旧的输入系统，避免与网络输入冲突
    /// </summary>
    private void DisableLegacyInputSystem()
    {
        // 禁用 TankController
        var tankController = GetComponent<TankController>();
        if (tankController != null)
        {
            tankController.enabled = false;
            Debug.Log("NetworkTankAdapter: Disabled TankController (network mode)");
        }

        // 禁用 TankInputSystem
        var tankInput = GetComponent<TankInputSystem>();
        if (tankInput != null)
        {
            tankInput.enabled = false;
            Debug.Log("NetworkTankAdapter: Disabled TankInputSystem (network mode)");
        }
    }

    /// <summary>
    /// Fusion固定更新 - 在模拟模式下运行
    /// </summary>
    public override void FixedUpdateNetwork()
    {
        // 只处理有输入权限的坦克（本地玩家的坦克）
        if (!Object.HasInputAuthority)
        {
            // 远程玩家的坦克：应用网络同步的位置
            transform.position = NetworkPosition;
            transform.rotation = NetworkRotation;
            return;
        }

        if (GetInput<TankNetworkInput>(out var input))
        {
            // 创建临时输入提供者
            var inputProvider = new NetworkInputProvider(input, previousFireButton);

            // 调试日志 - 每720帧打印一次
            if (Time.frameCount % 720 == 0)
            {
                Debug.Log($"NetworkTankAdapter: Throttle={inputProvider.Throttle:F2}, Steer={inputProvider.Steer:F2}, FirePressed={inputProvider.FirePressed}");
            }

            // 处理移动
            if (movement != null)
            {
                movement.ProcessMovement(inputProvider);
            }

            // 处理炮塔旋转
            if (turrent != null)
            {
                turrent.ProcessTurrentRotation();
            }

            // 保存当前帧的输入用于下一帧的按下检测
            previousFireButton = input.FireButton;
            // 缓存输入供Render()使用
            lastInput = input;

            // 更新网络状态
            NetworkPosition = transform.position;
            NetworkRotation = transform.rotation;
        }
    }

    /// <summary>
    /// Fusion渲染更新 - 在所有模式下运行
    /// </summary>
    public override void Render()
    {
        if (Object.HasInputAuthority)
        {
            // 本地玩家处理开火
            if (fire != null)
            {
                var inputProvider = new NetworkInputProvider(lastInput, previousFireButton);
                fire.ProcessFire(inputProvider);
            }
        }
        else
        {
            // 远程玩家：平滑插值到网络状态
            float lerpSpeed = 15f;
            transform.position = Vector3.Lerp(transform.position, NetworkPosition, Time.deltaTime * lerpSpeed);
            transform.rotation = Quaternion.Slerp(transform.rotation, NetworkRotation, Time.deltaTime * lerpSpeed);
        }
    }

    /// <summary>
    /// 简单的输入提供者实现
    /// </summary>
    private struct NetworkInputProvider : ITankinput
    {
        public float Throttle { get; }
        public float Steer { get; }
        public bool FirePressed { get; }
        public bool FireTriggered { get; }

        public NetworkInputProvider(TankNetworkInput input, NetworkButtons previousFireButton)
        {
            Throttle = input.MoveInput.y;
            Steer = input.MoveInput.x;
            FirePressed = input.FireButton.IsSet(0);
            // 使用 WasPressed 检测按下事件
            FireTriggered = input.FireButton.WasPressed(previousFireButton, 0);
        }
    }
}
