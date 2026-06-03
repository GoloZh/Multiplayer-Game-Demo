using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Mirror网络坦克适配器 - 混合同步架构
/// 职责：管理输入、同步状态、处理命令
/// </summary>
[RequireComponent(typeof(NetworkIdentity))]
[RequireComponent(typeof(TankMovement))]
[RequireComponent(typeof(TankFire))]
[RequireComponent(typeof(TankHealth))]
public class NetworkTankAdapter_Mirror : NetworkBehaviour
{
    #region 组件引用

    [Header("坦克组件")]
    [SerializeField] private TankMovement movement;
    [SerializeField] private TankFire fire;
    [SerializeField] private TankHealth health;

    [Header("炮塔引用")]
    [SerializeField] private Transform turrentBody;
    [SerializeField] private Transform gunBody;

    #endregion

    #region 炮塔参数

    [Header("炮塔参数")]
    [SerializeField] private float turrentRotateSpeed = 120f;
    [SerializeField] private float gunRotateSpeed = 30f;
    [SerializeField] private float minPitch = -30f;
    [SerializeField] private float maxPitch = 0f;

    [Header("瞄准设置")]
    [SerializeField] private float rayDistance = 1000f;

    #endregion

    #region 输入配置

    [Header("输入配置")]
    [SerializeField] private InputActionAsset inputActionAsset;

    #endregion

    #region 同步设置

    [Header("同步设置")]
    [SerializeField] private float syncInterval = 0.05f;
    [SerializeField] private float turretLerpSpeed = 10f;

    #endregion

    #region 网络同步变量

    [SyncVar]
    private Vector3 syncPosition;

    [SyncVar]
    private Quaternion syncRotation;

    [SyncVar]
    private float syncTurretYaw;

    [SyncVar]
    private float syncGunPitch;

    [SyncVar]
    private float syncThrottle;

    [SyncVar]
    private float syncSteer;

    [SyncVar(hook = nameof(OnHealthChanged))]
    private float syncHealth = 100f;

    [SyncVar]
    private bool syncAlive = true;

    #endregion

    #region 私有变量

    private InputActionMap tankActionMap;
    private InputAction moveAction;
    private InputAction fireAction;
    private bool isSetup = false;

    private float throttleVelocity;
    private float steerVelocity;
    private float currentThrottle;
    private float currentSteer;

    private float lastSyncTime;
    private Vector3 aimPoint;

    #endregion

    #region 生命周期

    private void Awake()
    {
        SetupInputSystem();
    }

    private void Start()
    {
        Debug.Log($"[NetworkTankAdapter] {gameObject.name} 启动 - isLocalPlayer: {isLocalPlayer}, isServer: {isServer}");

        if (NetworkManager.singleton == null) return;

        if (isLocalPlayer)
        {
            DisableLegacyInputSystem();
        }

        if (health != null)
        {
            syncHealth = health.Health;
            syncAlive = health.Alive;
        }

        syncPosition = transform.position;
        syncRotation = transform.rotation;
    }

    private void Update()
    {
        if (NetworkManager.singleton == null) return;

        if (isLocalPlayer)
        {
            UpdateLocalPlayer();
        }
        else
        {
            UpdateRemotePlayer();
        }
    }

    private void OnEnable()
    {
        tankActionMap?.Enable();
    }

    private void OnDisable()
    {
        tankActionMap?.Disable();
    }

    #endregion

    #region 本地玩家逻辑

    /// <summary>
    /// 本地玩家更新：处理输入、立即执行、同步状态
    /// </summary>
    private void UpdateLocalPlayer()
    {
        // 1. 读取输入
        var input = ReadInput();

        // 2. 立即执行移动（客户端预测）
        if (movement != null)
        {
            movement.ProcessMovement(input);
        }

        // 3. 计算瞄准点并旋转炮塔
        CalculateAimPoint();
        RotateTurretToAimPoint();

        // 4. 处理开火
        if (fire != null && input.FireTriggered)
        {
            fire.ProcessFire(input);
            CmdFire();
        }

        // 5. 定期同步到服务器
        if (Time.time - lastSyncTime >= syncInterval)
        {
            CmdSyncInput(input.Throttle, input.Steer);
            CmdSyncTurret(turrentBody.localEulerAngles.y, gunBody.localEulerAngles.x);
            CmdSyncTransform(transform.position, transform.rotation);
            lastSyncTime = Time.time;
        }
    }

    #endregion

    #region 远程玩家逻辑

    /// <summary>
    /// 远程玩家更新：使用同步数据驱动
    /// </summary>
    private void UpdateRemotePlayer()
    {
        // 使用同步的输入，调用相同的移动逻辑
        var input = new SimpleInput(syncThrottle, syncSteer, false, false);
        if (movement != null)
        {
            movement.ProcessMovement(input);
        }

        // 插值炮塔旋转
        if (turrentBody != null)
        {
            Quaternion targetTurretRot = Quaternion.Euler(0, syncTurretYaw, 0);
            turrentBody.localRotation = Quaternion.Slerp(
                turrentBody.localRotation,
                targetTurretRot,
                Time.deltaTime * turretLerpSpeed
            );
        }

        if (gunBody != null)
        {
            Quaternion targetGunRot = Quaternion.Euler(syncGunPitch, 0, 0);
            gunBody.localRotation = Quaternion.Slerp(
                gunBody.localRotation,
                targetGunRot,
                Time.deltaTime * turretLerpSpeed
            );
        }
    }

    #endregion

    #region 输入系统

    /// <summary>
    /// 初始化 Input System
    /// </summary>
    private void SetupInputSystem()
    {
        if (inputActionAsset == null)
        {
            Debug.LogError("[NetworkTankAdapter] InputActionAsset is missing!");
            return;
        }

        tankActionMap = inputActionAsset.FindActionMap("Tank");
        moveAction = tankActionMap?.FindAction("Move");
        fireAction = tankActionMap?.FindAction("Fire");

        if (moveAction != null && fireAction != null)
        {
            isSetup = true;
            Debug.Log("[NetworkTankAdapter] Input System setup complete");
        }
        else
        {
            Debug.LogError("[NetworkTankAdapter] Input actions not found!");
        }
    }

    /// <summary>
    /// 读取输入
    /// </summary>
    private SimpleInput ReadInput()
    {
        if (!isSetup)
        {
            SetupInputSystem();
            return default;
        }

        if (moveAction == null || fireAction == null)
        {
            Debug.LogWarning("[NetworkTankAdapter] 输入动作丢失，尝试重新绑定");
            SetupInputSystem();
            return default;
        }

        Vector2 moveInput = moveAction.ReadValue<Vector2>();

        currentThrottle = Mathf.SmoothDamp(currentThrottle, moveInput.y, ref throttleVelocity, 0.15f);
        currentSteer = Mathf.SmoothDamp(currentSteer, moveInput.x, ref steerVelocity, 0.1f);

        return new SimpleInput(
            throttle: currentThrottle,
            steer: currentSteer,
            firePressed: fireAction.IsPressed(),
            fireTriggered: fireAction.WasPressedThisFrame()
        );
    }

    #endregion

    #region 炮塔瞄准

    /// <summary>
    /// 计算瞄准点（不依赖 TankCamera）
    /// </summary>
    private void CalculateAimPoint()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        Ray ray = cam.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f, 0));
        aimPoint = Physics.Raycast(ray, out RaycastHit hit, rayDistance)
            ? hit.point
            : ray.origin + ray.direction * rayDistance;
    }

    /// <summary>
    /// 旋转炮塔到瞄准点
    /// </summary>
    private void RotateTurretToAimPoint()
    {
        if (turrentBody == null || gunBody == null) return;

        // 炮塔水平旋转
        Vector3 dir = aimPoint - turrentBody.position;
        dir.y = 0;
        if (dir.sqrMagnitude > 0.01f)
        {
            Quaternion targetRot = Quaternion.LookRotation(dir);
            turrentBody.rotation = Quaternion.RotateTowards(
                turrentBody.rotation,
                targetRot,
                turrentRotateSpeed * Time.deltaTime
            );
        }

        // 炮管俯仰
        Vector3 gunDir = aimPoint - gunBody.position;
        Vector3 localDir = turrentBody.InverseTransformDirection(gunDir);
        float horizontalDist = new Vector2(localDir.x, localDir.z).magnitude;
        float targetPitch = -Mathf.Atan2(localDir.y, horizontalDist) * Mathf.Rad2Deg;
        targetPitch = Mathf.Clamp(targetPitch, minPitch, maxPitch);

        gunBody.localRotation = Quaternion.RotateTowards(
            gunBody.localRotation,
            Quaternion.Euler(targetPitch, 0, 0),
            gunRotateSpeed * Time.deltaTime
        );
    }

    #endregion

    #region 网络同步方法

    /// <summary>
    /// 客户端 -> 服务器：同步输入
    /// </summary>
    [Command]
    void CmdSyncInput(float throttle, float steer)
    {
        syncThrottle = throttle;
        syncSteer = steer;
    }

    /// <summary>
    /// 客户端 -> 服务器：同步炮塔旋转
    /// </summary>
    [Command]
    void CmdSyncTurret(float yaw, float pitch)
    {
        syncTurretYaw = yaw;
        syncGunPitch = pitch;
    }

    /// <summary>
    /// 客户端 -> 服务器：同步位置
    /// </summary>
    [Command]
    void CmdSyncTransform(Vector3 position, Quaternion rotation)
    {
        syncPosition = position;
        syncRotation = rotation;
    }

    /// <summary>
    /// 客户端 -> 服务器：请求开火
    /// </summary>
    [Command]
    void CmdFire()
    {
        // 服务器验证开火（可以在这里检查冷却时间等）
        RpcFireEffect();
    }

    /// <summary>
    /// 服务器 -> 所有客户端：播放开火特效
    /// </summary>
    [ClientRpc]
    void RpcFireEffect()
    {
        // 播放开火特效、音效等
        Debug.Log("Fire effect!");
    }

    /// <summary>
    /// 生命值变化回调
    /// </summary>
    void OnHealthChanged(float oldHealth, float newHealth)
    {
        // 更新 UI
        Debug.Log($"Health changed: {oldHealth} -> {newHealth}");
    }

    #endregion

    #region 模式切换

    /// <summary>
    /// 禁用旧的输入系统（联机模式）
    /// </summary>
    private void DisableLegacyInputSystem()
    {
        var tankController = GetComponent<TankController>();
        if (tankController != null)
        {
            tankController.enabled = false;
            Debug.Log("[NetworkTankAdapter] Disabled TankController");
        }

        var tankInputSystem = GetComponent<TankInputSystem>();
        if (tankInputSystem != null)
        {
            tankInputSystem.enabled = false;
            Debug.Log("[NetworkTankAdapter] Disabled TankInputSystem");
        }
    }

    #endregion

    #region 网络事件

    public override void OnStopClient()
    {
        base.OnStopClient();

        if (isLocalPlayer)
        {
            var camera = FindObjectOfType<TankCamera>();
            if (camera != null)
            {
                camera.ResetTarget();
            }
        }
    }

    public override void OnStopServer()
    {
        base.OnStopServer();

        if (gameObject != null)
        {
            NetworkServer.Destroy(gameObject);
        }
    }

    #endregion
}
