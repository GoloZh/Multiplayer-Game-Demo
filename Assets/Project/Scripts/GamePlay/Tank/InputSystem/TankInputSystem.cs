using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;

public class TankInputSystem :MonoBehaviour, ITankinput
{
    //实现接口
    public float Throttle { get; private set; }
    public float Steer { get; private set; }
    public bool FirePressed { get; private set; }
    public bool FireTriggered { get; private set; } 
    public Vector2 LookInput { get; private set; }  // camera的输入
    public bool isVisualable { get; private set; }    //是否显示鼠标

    [Header("输入组件")]
    [SerializeField] private InputActionAsset _input;
    private InputActionMap _tank;
    private InputAction _move;
    private InputAction _look;
    private InputAction _fire;
    private InputAction _visualable;


    [Header("平滑设置")]
    [SerializeField] private float throttleSmoothTime;
    [SerializeField] private float steerSmoothTime;
    private float throttleVelocity;
    private float steerVelocity;

    private bool wasPressedLastTime = false; //记录上一帧是否按下


    private void Awake()
    {
        if (_input == null)
        {
            Debug.Log("缺少_in");
            return;
        }
        _tank = _input.FindActionMap("Tank");
        if( _tank == null )
        {
            Debug.Log("缺少tank组件");
            return;
        }
        _move = _tank.FindAction("Move");
        if (_move == null)
        {
            Debug.Log("缺少move");
            return;
        }
        _look = _tank.FindAction("Look");
        if (_look == null)
        {
            Debug.Log("缺少look组件");
            return;
        }
        _visualable = _tank.FindAction("Visualable");
        _fire = _tank.FindAction("Fire");
    }


    private void OnEnable()
    {
        _tank?.Enable();
    }

    private void OnDisable()
    {
        _tank?.Disable();
    }

    
    private void Update()
    {
        Move();
        Fire();
        CameraAim();
        MouseVisualable();
    }



    //移动方法
    private void Move()
    {
        if (_move == null) return;

        //接收输入的值
        Vector2 moveInput = _move.ReadValue<Vector2>();
        float targetThrottle = moveInput.y;
        float targetSteer = moveInput.x;

        //设置平滑值
        Throttle = Mathf.SmoothDamp(Throttle, targetThrottle, ref throttleVelocity, throttleSmoothTime);
        Steer = Mathf.SmoothDamp(Steer, targetSteer, ref steerVelocity, steerSmoothTime);
    }

    //开火方法
    private void Fire()
    {
        if (_fire == null) return;
        bool wasPressed = FirePressed; //记录上一帧的按压状态
        FirePressed = _fire.IsPressed();
        FireTriggered = !wasPressed && FirePressed; //单次触发表示上一帧没有按压，这一帧按压
    }

    //摄像头瞄准
    private void CameraAim()
    {
        if (_look == null) return;
        LookInput = _look.ReadValue<Vector2>();
    }

    private void MouseVisualable()
    {
        bool isPressed = _visualable.IsPressed();

        //检测按下瞬间（上升沿
        if (isPressed && !wasPressedLastTime)
        {

            isVisualable = !isVisualable; //只切换一次状态
            Debug.Log($"【{gameObject.name}】按下了Tab，当前 isVisualable = {isVisualable}");
        }
        wasPressedLastTime = isPressed;
    }

}
