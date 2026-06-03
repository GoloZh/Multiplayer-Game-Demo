using Mirror;
using UnityEngine;

/// <summary>
/// 坦克摄像机 - 支持单机和联机模式
/// 自动寻找并追随本地玩家的坦克
/// </summary>
public class TankCamera : MonoBehaviour
{
    [Header("跟随设置")]
    [SerializeField] private Vector3 offset = new Vector3(0, 5, -10);
    [SerializeField] private float smoothSpeed = 5f;
    [SerializeField] private float rotationSpeed = 3f;

    [Header("瞄准设置")]
    [SerializeField] private float rayDistance = 1000f;

    private const float FindTargetInterval = 0.5f;
    private float findTargetTimer;

    private Transform target;
    private Camera mainCamera;

    void Awake()
    {
        mainCamera = GetComponent<Camera>();
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }
    }

    void LateUpdate()
    {
        // 如果没有目标，按间隔轮询寻找（避免每帧调用 FindObjectsOfType）
        if (target == null)
        {
            findTargetTimer -= Time.deltaTime;
            if (findTargetTimer <= 0f)
            {
                findTargetTimer = FindTargetInterval;
                FindLocalPlayer();
            }
            return;
        }

        // 跟随目标
        FollowTarget();
    }

    /// <summary>
    /// 寻找本地玩家的坦克
    /// </summary>
    void FindLocalPlayer()
    {
        // 方法1：通过 NetworkTankAdapter_Mirror 查找
        var adapters = FindObjectsOfType<NetworkTankAdapter_Mirror>();
        foreach (var adapter in adapters)
        {
            // 关键：只追随本地玩家
            if (adapter.isLocalPlayer)
            {
                target = adapter.transform;
                Debug.Log($"[TankCamera] 找到本地玩家: {adapter.name}");
                return;
            }
        }

        // 方法2：如果没找到适配器，尝试单机模式
        if (NetworkManager.singleton == null)
        {
            var tankController = FindObjectOfType<TankController>();
            if (tankController != null)
            {
                target = tankController.transform;
                Debug.Log($"[TankCamera] 单机模式 - 跟随: {tankController.name}");
            }
        }
    }

    /// <summary>
    /// 跟随目标
    /// </summary>
    void FollowTarget()
    {
        // 计算目标位置
        Vector3 desiredPosition = target.position + target.TransformDirection(offset);

        // 平滑移动
        Vector3 smoothedPosition = Vector3.Lerp(
            transform.position,
            desiredPosition,
            smoothSpeed * Time.deltaTime
        );
        transform.position = smoothedPosition;

        // 看向目标
        Vector3 lookDirection = target.position - transform.position;
        if (lookDirection.magnitude > 0.1f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(lookDirection);
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                targetRotation,
                rotationSpeed * Time.deltaTime
            );
        }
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
    }
}
