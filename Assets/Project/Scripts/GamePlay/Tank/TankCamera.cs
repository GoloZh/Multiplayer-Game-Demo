using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 坦克摄像机 - 支持单机和联机模式
/// 使用主动注册机制追踪本地玩家，避免搜索错误
/// </summary>
public class TankCamera : MonoBehaviour
{
    [Header("跟随设置")]
    [SerializeField] private Vector3 offset = new Vector3(0, 5, -10);
    [SerializeField] private float positionSmoothSpeed = 5f;
    [SerializeField] private float rotationSmoothSpeed = 3f;

    [Header("瞄准设置")]
    [SerializeField] private float rayDistance = 1000f;

    [Header("输入组件")]
    [SerializeField] private InputActionAsset inputActionAsset;

    [Header("鼠标灵敏度")]
    [SerializeField] private float mouseSensitivityX = 0.3f;
    [SerializeField] private float mouseSensitivityY = 0.1f;

    [Header("角度限制")]
    [SerializeField] private float maxPitch = 0f;
    [SerializeField] private float minPitch = -30f;

    // 输入相关
    private InputActionMap tankMap;
    private InputAction lookAction;

    private float currentYaw;    // 水平角度
    private float currentPitch;  // 俯仰角度

    // 目标追踪 - 使用静态注册机制
    private static Transform localPlayerTarget;
    private Transform target;
    private Camera mainCamera;

    // 搜索目标计时器（仅用于单机模式）
    private const float FindTargetInterval = 0.5f;
    private float findTargetTimer;

    /// <summary>
    /// 由 NetworkTankAdapter_Mirror 调用，注册本地玩家目标
    /// </summary>
    public static void RegisterLocalPlayer(Transform playerTransform)
    {
        localPlayerTarget = playerTransform;
        Debug.Log($"[TankCamera] 注册本地玩家: {playerTransform.name}");
    }

    /// <summary>
    /// 由 NetworkTankAdapter_Mirror 调用，注销本地玩家目标
    /// </summary>
    public static void UnregisterLocalPlayer()
    {
        Debug.Log($"[TankCamera] 注销本地玩家");
        localPlayerTarget = null;
    }

    void Awake()
    {
        // 初始化输入系统
        if (inputActionAsset != null)
        {
            tankMap = inputActionAsset.FindActionMap("Tank");
            if (tankMap != null)
            {
                lookAction = tankMap.FindAction("Look");
            }
        }

        // 缓存摄像机引用
        mainCamera = GetComponent<Camera>();
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }
    }

    void LateUpdate()
    {
        // 优先使用静态注册的目标
        if (localPlayerTarget != null)
        {
            if (target != localPlayerTarget)
            {
                target = localPlayerTarget;
                Debug.Log($"[TankCamera] 切换到注册的本地玩家: {target.name}");
            }
        }
        // 如果没有注册的目标，尝试搜索（单机模式）
        else if (target == null)
        {
            findTargetTimer -= Time.deltaTime;
            if (findTargetTimer <= 0f)
            {
                FindSinglePlayerTarget();
                findTargetTimer = FindTargetInterval;
            }
            return;
        }

        // 处理鼠标输入
        HandleInput();

        // 跟随目标
        FollowTarget();
    }

    private void OnEnable()
    {
        tankMap?.Enable();
    }

    private void OnDisable()
    {
        tankMap?.Disable();
    }

    /// <summary>
    /// 处理鼠标输入
    /// </summary>
    private void HandleInput()
    {
        Vector2 lookInput;

        // 安全检验：优先使用 Input Action，否则使用鼠标直接输入
        if (lookAction != null)
        {
            lookInput = lookAction.ReadValue<Vector2>();
        }
        else if (Mouse.current != null)
        {
            lookInput = Mouse.current.delta.ReadValue();
        }
        else
        {
            return;
        }

        float mouseX = lookInput.x * mouseSensitivityX;
        float mouseY = lookInput.y * mouseSensitivityY;

        currentPitch -= mouseY;
        currentYaw += mouseX;

        currentPitch = Mathf.Clamp(currentPitch, minPitch, maxPitch);
    }

    /// <summary>
    /// 单机模式下寻找目标
    /// </summary>
    void FindSinglePlayerTarget()
    {
        // 仅在单机模式下搜索
        if (NetworkManager.singleton != null) return;

        var tankController = FindAnyObjectByType<TankController>();
        if (tankController != null)
        {
            target = tankController.transform;
            Debug.Log($"[TankCamera] 单机模式 - 跟随坦克: {tankController.name}");
        }
    }

    /// <summary>
    /// 跟随目标
    /// </summary>
    void FollowTarget()
    {
        // 根据鼠标输入计算旋转
        Quaternion rotation = Quaternion.Euler(currentPitch, currentYaw, 0);

        // 计算目标位置
        Vector3 targetPosition = target.position + rotation * offset;

        // 平滑移动
        transform.position = Vector3.Lerp(
            transform.position,
            targetPosition,
            positionSmoothSpeed * Time.deltaTime
        );

        // 平滑旋转
        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            rotation,
            rotationSmoothSpeed * Time.deltaTime
        );
    }

    /// <summary>
    /// 获取摄像机中心射线（供瞄准使用）
    /// </summary>
    public Ray GetCenterRay()
    {
        if (mainCamera != null)
        {
            return mainCamera.ScreenPointToRay(
                new Vector3(Screen.width / 2f, Screen.height / 2f, 0)
            );
        }
        return new Ray(transform.position, transform.forward);
    }

    /// <summary>
    /// 获取瞄准点
    /// </summary>
    public Vector3 GetAimPoint()
    {
        Ray ray = GetCenterRay();
        if (Physics.Raycast(ray, out RaycastHit hit, rayDistance))
        {
            return hit.point;
        }
        return ray.origin + ray.direction * rayDistance;
    }

    /// <summary>
    /// 强制重新寻找目标（用于重生等场景）
    /// </summary>
    public void ResetTarget()
    {
        target = null;
        localPlayerTarget = null;
        findTargetTimer = 0f;
    }
}
