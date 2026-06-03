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

    [Header("开火设置")]
    [SerializeField] private float fireCooldown = 1.5f;

    #endregion

    #region 网络同步变量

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
    private Camera mainCamera;

    // 缓存的输入，用于 FixedUpdate 中执行物理移动
    private SimpleInput cachedInput;

    // 服务器端开火冷却
    private float lastFireTime;

    #endregion

    #region 生命周期

    private void Awake()
    {
        SetupInputSystem();
        SetupAimLayerMask();
        mainCamera = Camera.main;
    }

    private void Start()
    {
        Debug.Log($"[NetworkTankAdapter] {gameObject.name} 启动 - isLocalPlayer: {isLocalPlayer}, isServer: {isServer}");

        if (NetworkManager.singleton == null) return;

        if (isLocalPlayer)
        {
            DisableLegacyInputSystem();
        }
        else
        {
            // 远程玩家：设置为 Kinematic，不参与物理碰撞
            var rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = true;
                Debug.Log($"[NetworkTankAdapter] {gameObject.name} - 远程玩家，设置为 Kinematic");
            }
        }

        if (health != null)
        {
            syncHealth = health.Health;
            syncAlive = health.Alive;
        }
    }

    private void Update()
    {
        if (NetworkManager.singleton == null) return;

        if (isLocalPlayer)
        {
            UpdateLocalPlayerInput();
        }
        else
        {
            UpdateRemotePlayerVisuals();
        }
    }

    private void FixedUpdate()
    {
        if (NetworkManager.singleton == null) return;

        if (isLocalPlayer)
        {
            // 客户端预测：本地立即执行物理移动
            if (movement != null)
            {
                movement.ProcessMovement(cachedInput);
            }
        }
        // 远程玩家：已经是 Kinematic，不需要物理驱动
        // 位置由 Mirror 的 NetworkTransform 同步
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
    /// 本地玩家输入更新：读取输入、瞄准、开火、同步状态（物理移动在 FixedUpdate 中执行）
    /// </summary>
    private void UpdateLocalPlayerInput()
    {
        // 1. 读取输入并缓存（供 FixedUpdate 使用）
        cachedInput = ReadInput();

        // 2. 计算瞄准点并旋转炮塔
        CalculateAimPoint();
        RotateTurretToAimPoint();

        // 3. 处理开火
        if (fire != null && cachedInput.FireTriggered)
        {
            fire.ProcessFire(cachedInput);
            CmdFire();
        }

        // 4. 定期同步到服务器
        if (Time.time - lastSyncTime >= syncInterval)
        {
            CmdSyncInput(cachedInput.Throttle, cachedInput.Steer);
            CmdSyncTurret(turrentBody.localEulerAngles.y, gunBody.localEulerAngles.x);
            lastSyncTime = Time.time;
        }
    }

    #endregion

    #region 远程玩家逻辑

    /// <summary>
    /// 远程玩家视觉更新：插值炮塔旋转（物理移动在 FixedUpdate 中执行）
    /// </summary>
    private void UpdateRemotePlayerVisuals()
    {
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

    // 调试日志计时器
    private float turretDebugTimer = 0f;
    private const float TurretDebugInterval = 0.5f;

    // 射线遮罩：忽略 Player 层，避免命中自己的坦克或队友的坦克
    private int aimLayerMask;

    private void SetupAimLayerMask()
    {
        // 忽略 Player 层（Layer 6 通常是 Player）
        aimLayerMask = ~LayerMask.GetMask("Player");
        // 如果 Player 层不存在，则使用默认遮罩（忽略所有层）
        if (aimLayerMask == 0)
        {
            aimLayerMask = ~0; // 检测所有层
            Debug.LogWarning("[NetworkTankAdapter] 未找到 Player 层，射线将检测所有层");
        }
    }

    /// <summary>
    /// 计算瞄准点（不依赖 TankCamera）
    /// </summary>
    private void CalculateAimPoint()
    {
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
            if (mainCamera == null)
            {
                Debug.LogWarning($"[NetworkTankAdapter] {gameObject.name} - 无法获取 Camera.main!");
                return;
            }
        }

        Ray ray = mainCamera.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f, 0));

        // 使用 LayerMask 忽略 Player 层，避免命中玩家坦克
        aimPoint = Physics.Raycast(ray, out RaycastHit hit, rayDistance, aimLayerMask)
            ? hit.point
            : ray.origin + ray.direction * rayDistance;

        // 调试日志
        turretDebugTimer -= Time.deltaTime;
        if (turretDebugTimer <= 0f)
        {
            turretDebugTimer = TurretDebugInterval;
            Debug.Log($"[TurretAim] {gameObject.name} - " +
                      $"mainCamera: {mainCamera.name}, " +
                      $"rayOrigin: {ray.origin}, " +
                      $"rayDir: {ray.direction}, " +
                      $"aimPoint: {aimPoint}, " +
                      $"hitObject: {(hit.collider != null ? hit.collider.name : "none")}");
        }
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
    /// 客户端 -> 服务器：请求开火（含服务器端冷却验证）
    /// </summary>
    [Command]
    void CmdFire()
    {
        // 服务器端冷却检查，防止客户端作弊
        if (Time.time - lastFireTime < fireCooldown) return;
        lastFireTime = Time.time;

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
            // 重置摄像机目标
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
        // Mirror 自动处理游戏对象销毁，无需手动调用 NetworkServer.Destroy
    }

    #endregion
}
