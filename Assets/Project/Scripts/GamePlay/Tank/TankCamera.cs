using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 坦克摄像机 - 支持单机和联机模式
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

    private InputActionMap tankMap;
    private InputAction lookAction;

    private float currentYaw;
    private float currentPitch;

    private Transform target;
    private Camera mainCamera;

    // 本地玩家的 netId，用于识别正确的坦克
    private uint localPlayerNetId = 0;

    void Awake()
    {
        if (inputActionAsset != null)
        {
            tankMap = inputActionAsset.FindActionMap("Tank");
            if (tankMap != null)
            {
                lookAction = tankMap.FindAction("Look");
            }
        }

        mainCamera = GetComponent<Camera>();
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }
    }

    void LateUpdate()
    {
        if (target == null)
        {
            FindLocalPlayer();
            if (target == null) return;
        }

        HandleInput();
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

    private void HandleInput()
    {
        Vector2 lookInput;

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

        currentYaw += lookInput.x * mouseSensitivityX;
        currentPitch -= lookInput.y * mouseSensitivityY;
        currentPitch = Mathf.Clamp(currentPitch, minPitch, maxPitch);
    }

    /// <summary>
    /// 寻找本地玩家 - 使用 netId 识别
    /// </summary>
    void FindLocalPlayer()
    {
        // 联机模式
        if (NetworkClient.active)
        {
            // 第一次找到本地玩家时，记录其 netId
            if (localPlayerNetId == 0)
            {
                var adapters = FindObjectsByType<NetworkTankAdapter_Mirror>(FindObjectsSortMode.None);
                foreach (var adapter in adapters)
                {
                    if (adapter.isLocalPlayer)
                    {
                        localPlayerNetId = adapter.netId;
                        target = adapter.transform;
                        Debug.Log($"[TankCamera] 找到本地玩家: {adapter.name}, netId={adapter.netId}");
                        return;
                    }
                }
            }
            else
            {
                // 使用记录的 netId 查找
                var adapters = FindObjectsByType<NetworkTankAdapter_Mirror>(FindObjectsSortMode.None);
                foreach (var adapter in adapters)
                {
                    if (adapter.netId == localPlayerNetId)
                    {
                        target = adapter.transform;
                        return;
                    }
                }
                // 如果找不到，重置 netId
                localPlayerNetId = 0;
            }
        }
        else
        {
            // 单机模式
            var tankController = FindAnyObjectByType<TankController>();
            if (tankController != null)
            {
                target = tankController.transform;
            }
        }
    }

    void FollowTarget()
    {
        Quaternion rotation = Quaternion.Euler(currentPitch, currentYaw, 0);
        Vector3 targetPosition = target.position + rotation * offset;

        transform.position = Vector3.Lerp(transform.position, targetPosition, positionSmoothSpeed * Time.deltaTime);
        transform.rotation = Quaternion.Slerp(transform.rotation, rotation, rotationSmoothSpeed * Time.deltaTime);
    }

    public Ray GetCenterRay()
    {
        if (mainCamera != null)
        {
            return mainCamera.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f, 0));
        }
        return new Ray(transform.position, transform.forward);
    }

    public Vector3 GetAimPoint()
    {
        Ray ray = GetCenterRay();
        if (Physics.Raycast(ray, out RaycastHit hit, rayDistance))
        {
            return hit.point;
        }
        return ray.origin + ray.direction * rayDistance;
    }

    public void ResetTarget()
    {
        target = null;
        localPlayerNetId = 0;
    }
}
