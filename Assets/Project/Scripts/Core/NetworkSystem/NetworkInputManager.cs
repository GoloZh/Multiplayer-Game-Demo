using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 网络输入管理器 - 收集本地输入并转换为Fusion输入格式
/// 注意：使用普通 MonoBehaviour，在 Update 中收集输入
/// </summary>
public class NetworkInputManager : MonoBehaviour
{
    [Header("输入配置")]
    [SerializeField] private InputActionAsset inputActionAsset;

    private InputActionMap tankActionMap;
    private InputAction moveAction;
    private InputAction fireAction;

    private Camera mainCamera;
    private TankNetworkInput currentInput;

    private void Awake()
    {
        if (inputActionAsset == null)
        {
            Debug.LogError("[NetworkInputManager] InputActionAsset is missing!");
            enabled = false;
            return;
        }

        tankActionMap = inputActionAsset.FindActionMap("Tank");
        if (tankActionMap == null)
        {
            Debug.LogError("[NetworkInputManager] 'Tank' action map not found!");
            enabled = false;
            return;
        }

        moveAction = tankActionMap.FindAction("Move");
        fireAction = tankActionMap.FindAction("Fire");
        mainCamera = Camera.main;

        Debug.Log($"[NetworkInputManager] Setup complete: moveAction={moveAction != null}, fireAction={fireAction != null}");
    }

    private void OnEnable()
    {
        tankActionMap?.Enable();
    }

    private void OnDisable()
    {
        tankActionMap?.Disable();
    }

    /// <summary>
    /// 在 Update 中收集输入（每帧更新）
    /// </summary>
    private void Update()
    {
        CollectInput();
    }

    /// <summary>
    /// 收集本地输入
    /// </summary>
    private void CollectInput()
    {
        // 收集移动输入
        Vector2 moveInput = Vector2.zero;
        if (moveAction != null)
        {
            moveInput = moveAction.ReadValue<Vector2>();
        }

        // 收集开火输入
        NetworkButtons fireButton = default;
        if (fireAction != null)
        {
            fireButton.Set(0, fireAction.IsPressed());
        }

        // 收集瞄准方向（从摄像机中心射线）
        Vector3 lookDirection = Vector3.forward;
        if (mainCamera != null)
        {
            Ray ray = mainCamera.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f, 0));
            if (Physics.Raycast(ray, out RaycastHit hit, 1000f))
            {
                lookDirection = (hit.point - ray.origin).normalized;
            }
            else
            {
                lookDirection = ray.direction;
            }
        }

        currentInput = new TankNetworkInput
        {
            MoveInput = moveInput,
            LookDirection = lookDirection,
            FireButton = fireButton
        };
    }

    /// <summary>
    /// 获取当前输入（供 NetworkManager 的 OnInput 回调使用）
    /// </summary>
    public TankNetworkInput GetNetworkInput()
    {
        return currentInput;
    }
}
