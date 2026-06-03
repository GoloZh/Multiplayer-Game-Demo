using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 坦克摄像机 - 支持单机和联机模式
/// 坦克主动注册自己，摄像机不需要搜索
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

    /// <summary>
    /// 暴露摄像机引用给 NetworkTankAdapter_Mirror
    /// </summary>
    public Camera MainCamera => mainCamera;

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
        // 单机模式：如果没有目标，寻找 TankController
        if (!NetworkClient.active && target == null)
        {
            var tankController = FindAnyObjectByType<TankController>();
            if (tankController != null)
            {
                target = tankController.transform;
            }
        }

        if (target == null) return;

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

    void FollowTarget()
    {
        Quaternion rotation = Quaternion.Euler(currentPitch, currentYaw, 0);
        Vector3 targetPosition = target.position + rotation * offset;

        transform.position = Vector3.Lerp(transform.position, targetPosition, positionSmoothSpeed * Time.deltaTime);
        transform.rotation = Quaternion.Slerp(transform.rotation, rotation, rotationSmoothSpeed * Time.deltaTime);
    }

    /// <summary>
    /// 由坦克调用，告诉摄像机跟随谁
    /// </summary>
    public void Follow(Transform newTarget)
    {
        target = newTarget;
        Debug.Log($"[TankCamera] 跟随目标: {newTarget.name}, 当前摄像机: {gameObject.name}");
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
    }
}
