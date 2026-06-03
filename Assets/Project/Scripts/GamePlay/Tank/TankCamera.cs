using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 坦克摄像机 - 支持单机和联机模式
/// 使用 NetworkClient.localPlayer 获取本地玩家，确保只追随自己的坦克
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

    private Transform target;
    private Camera mainCamera;

    // 搜索目标计时器（仅用于单机模式）
    private const float FindTargetInterval = 0.5f;
    private float findTargetTimer;

    // 调试日志计时器
    private float debugLogTimer = 0f;
    private const float DebugLogInterval = 1f;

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
        // 联机模式：使用 NetworkClient.localPlayer 获取本地玩家
        if (NetworkClient.active && NetworkClient.localPlayer != null)
        {
            Transform localPlayerTransform = NetworkClient.localPlayer.transform;

            // 调试日志：每秒输出一次
            debugLogTimer -= Time.deltaTime;
            if (debugLogTimer <= 0f)
            {
                debugLogTimer = DebugLogInterval;
                Debug.Log($"[TankCamera] NetworkClient.localPlayer: {localPlayerTransform.name}, " +
                          $"isLocalPlayer: {NetworkClient.localPlayer.isLocalPlayer}, " +
                          $"isServer: {NetworkClient.localPlayer.isServer}, " +
                          $"netId: {NetworkClient.localPlayer.netId}");

                // 列出场景中所有的 NetworkTankAdapter_Mirror
                var adapters = FindObjectsByType<NetworkTankAdapter_Mirror>(FindObjectsSortMode.None);
                foreach (var adapter in adapters)
                {
                    Debug.Log($"[TankCamera] 发现适配器: {adapter.name}, " +
                              $"isLocalPlayer: {adapter.isLocalPlayer}, " +
                              $"isServer: {adapter.isServer}, " +
                              $"netId: {adapter.netId}");
                }
            }

            if (target != localPlayerTransform)
            {
                target = localPlayerTransform;
                Debug.Log($"[TankCamera] 联机模式 - 切换追随目标: {target.name}");
            }
        }
        // 单机模式：寻找 TankController
        else if (!NetworkClient.active && target == null)
        {
            findTargetTimer -= Time.deltaTime;
            if (findTargetTimer <= 0f)
            {
                FindSinglePlayerTarget();
                findTargetTimer = FindTargetInterval;
            }
            return;
        }

        // 如果没有目标，返回
        if (target == null) return;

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
        findTargetTimer = 0f;
    }
}
