using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 网络输入管理器 - 收集本地输入并转换为Fusion输入格式
/// </summary>
public class NetworkInputManager : SimulationBehaviour, IBeforeUpdate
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

        // 列出所有可用的 Action Map
        Debug.Log("[NetworkInputManager] Available Action Maps:");
        foreach (var map in inputActionAsset.actionMaps)
        {
            Debug.Log($"  - {map.name}");
        }

        tankActionMap = inputActionAsset.FindActionMap("Tank");
        if (tankActionMap == null)
        {
            Debug.LogError("[NetworkInputManager] 'Tank' action map not found! Please check the name.");
            enabled = false;
            return;
        }

        // 列出 Tank Map 中的所有 Action
        Debug.Log("[NetworkInputManager] Actions in 'Tank' map:");
        foreach (var action in tankActionMap.actions)
        {
            Debug.Log($"  - {action.name}");
        }

        moveAction = tankActionMap.FindAction("Move");
        if (moveAction == null)
        {
            Debug.LogError("[NetworkInputManager] 'Move' action not found in Tank map!");
        }

        fireAction = tankActionMap.FindAction("Fire");
        if (fireAction == null)
        {
            Debug.LogError("[NetworkInputManager] 'Fire' action not found in Tank map!");
        }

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
    /// Fusion在每帧更新前调用此方法收集输入
    /// </summary>
    public void BeforeUpdate()
    {
        if (Runner == null || Runner.LocalPlayer == PlayerRef.None) return;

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

        // 调试日志 - 每720帧打印一次（约10秒）
        if (Time.frameCount % 720 == 0)
        {
            Debug.Log($"NetworkInputManager: MoveInput=({moveInput.x:F2}, {moveInput.y:F2}), Fire={fireButton.IsSet(0)}");
        }
    }

    /// <summary>
    /// 获取当前输入（供Fusion OnInput回调使用）
    /// </summary>
    public TankNetworkInput GetNetworkInput()
    {
        return currentInput;
    }
}
