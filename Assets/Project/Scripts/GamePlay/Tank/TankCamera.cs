using UnityEngine;

/// <summary>
/// 坦克摄像机 - 子功能组件，由控制器驱动
/// 负责：接收鼠标输入，控制场景摄像机跟随坦克，提供瞄准点
/// </summary>
public class TankCamera : MonoBehaviour
{
    [Header("跟随设置")]
    [SerializeField] private Vector3 offset = new Vector3(0, 5, -10);
    [SerializeField] private float positionSmoothSpeed = 5f;
    [SerializeField] private float rotationSmoothSpeed = 3f;

    [Header("鼠标灵敏度")]
    [SerializeField] private float mouseSensitivityX = 0.3f;
    [SerializeField] private float mouseSensitivityY = 0.1f;

    [Header("角度限制")]
    [SerializeField] private float maxPitch = 0f;
    [SerializeField] private float minPitch = -30f;

    [Header("瞄准设置")]
    [SerializeField] private float rayDistance = 1000f;
    [SerializeField] private LayerMask aimExcludeLayers;

    private float currentYaw;
    private float currentPitch;
    private Camera mainCamera;

    private void Awake()
    {
        mainCamera = Camera.main;
        if (mainCamera == null)
        {
            Debug.LogError("[TankCamera] 场景中没有找到 MainCamera！", this);
        }
    }

    /// <summary>
    /// 控制器调用，处理输入并控制场景摄像机
    /// </summary>
    public void ProcessCamera(ITankinput input)
    {

        HandleInput(input);
        HandlePosition();
        MouseVisualable(input);
    }

    /// <summary>
    /// 处理输入问题
    /// </summary>
    /// <param name="input"></param>
    private void HandleInput(ITankinput input)
    {
        if (input == null || mainCamera == null) return;

        // 处理鼠标输入
        currentYaw += input.LookInput.x * mouseSensitivityX;
        currentPitch -= input.LookInput.y * mouseSensitivityY;
        currentPitch = Mathf.Clamp(currentPitch, minPitch, maxPitch);
    }

    /// <summary>
    /// 处理相机的位置及旋转
    /// </summary>
    private void HandlePosition()
    {
        // 计算摄像机位置和旋转
        Quaternion rotation = Quaternion.Euler(currentPitch, currentYaw, 0);
        Vector3 targetPosition = transform.position + rotation * offset;

        // 控制场景摄像机
        mainCamera.transform.position = Vector3.Lerp(
            mainCamera.transform.position, targetPosition,
            positionSmoothSpeed * Time.deltaTime);
        mainCamera.transform.rotation = Quaternion.Slerp(
            mainCamera.transform.rotation, rotation,
            rotationSmoothSpeed * Time.deltaTime);
    }


    /// <summary>
    /// 控制器调用，获取屏幕中心瞄准点
    /// </summary>
    public Vector3 GetAimPoint()
    {
        if (mainCamera == null) return transform.position + transform.forward * rayDistance;

        Ray ray = mainCamera.ScreenPointToRay(
            new Vector3(Screen.width / 2f, Screen.height / 2f, 0));

        // 排除指定层，防止射线打到自己的坦克
        int mask = ~aimExcludeLayers;
        if (Physics.Raycast(ray, out RaycastHit hit, rayDistance, mask))
            return hit.point;

        return ray.origin + ray.direction * rayDistance;
    }

    /// <summary>
    /// 获取屏幕中心射线（供外部需要射线的场景使用）
    /// </summary>
    public Ray GetCenterRay()
    {
        if (mainCamera != null)
            return mainCamera.ScreenPointToRay(
                new Vector3(Screen.width / 2f, Screen.height / 2f, 0));
        return new Ray(transform.position, transform.forward);
    }

    /// <summary>
    /// 隐藏鼠标与显示鼠标
    /// </summary>
    /// <param name="input"></param>
    private void MouseVisualable(ITankinput input)
    {
        if (input.isVisualable)
        {
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }
        else
        {
            Cursor.visible = false;
            Cursor.lockState = CursorLockMode.Locked;
        }
    }

}
