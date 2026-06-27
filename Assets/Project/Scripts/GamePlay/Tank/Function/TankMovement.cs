using UnityEngine;

public class TankMovement : MonoBehaviour
{
    [Header("配置")]
    [SerializeField] private TankConfig config;

    [Header("地面检测")]
    [SerializeField] private float groundCheckDistance = 1f;

    private Rigidbody _rb;
    private float currentMoveSpeed;
    private float currentMoveAccel;
    private float currentTurnSpeed;
    public bool isGrounded;

    public bool IsGrounded => isGrounded;
    public float CurrentSpeed => currentMoveSpeed;


    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _rb.interpolation = RigidbodyInterpolation.Interpolate; //将刚体转化为interpolate模式
        _rb.centerOfMass = new Vector3(0, -0.5f, 0);

        
    }

    //处理移动（本地输入）
    public void ProcessMovement(ITankinput input)
    {
        if (input == null) return;
        CheckGorund();
        if (!isGrounded) return;
        ApplyDrag();
        HandleMove(input);
        HandleSteer(input);
    }

    //处理移动（服务器调用，直接传入参数）
    public void ProcessMovement(float throttle, float steer)
    {
        CheckGorund();
        if (!isGrounded) return;
        ApplyDrag();
        HandleMove(throttle, steer);
        HandleSteer(throttle, steer);
    }

    //移动方法（本地输入）
    private void HandleMove(ITankinput input)
    {
        HandleMove(input.Throttle, input.Steer);
    }

    //移动方法（直接参数）
    private void HandleMove(float throttle, float steer)
    {
        float targetSpeed = throttle > 0 ? config.maxForwardSpeed * throttle : config.maxReverseSpeed * throttle;
        currentMoveAccel = Mathf.Abs(throttle) > 0.01f ? config.moveAcceleration : config.deceleration;
        if (Mathf.Sign(throttle) != Mathf.Sign(currentMoveSpeed) && Mathf.Abs(currentMoveSpeed) > 0.1f)
        {
            currentMoveAccel = config.brokeAcceleration;
        }
        currentMoveSpeed = Mathf.MoveTowards(currentMoveSpeed, targetSpeed, currentMoveAccel * Time.fixedDeltaTime);

        Vector3 moveDir = transform.forward * currentMoveSpeed;
        _rb.linearVelocity = new Vector3(moveDir.x, _rb.linearVelocity.y, moveDir.z);
    }


    //转向方法（本地输入）
    private void HandleSteer(ITankinput input)
    {
        HandleSteer(input.Throttle, input.Steer);
    }

    //转向方法（直接参数）
    private void HandleSteer(float throttle, float steer)
    {
        //如果转向输入过小的话，则不执行转向
        if (Mathf.Abs(steer) < 0.01f)
        {
            currentTurnSpeed = Mathf.MoveTowards(currentTurnSpeed, 0, config.turnAccel * Time.fixedDeltaTime);
            _rb.angularVelocity = new Vector3(_rb.angularVelocity.x, currentTurnSpeed * Mathf.Deg2Rad, _rb.angularVelocity.z);
            return;
        }

        float steerInput = throttle < -0.1f ? -steer : steer;

        float maxSpeed = throttle > 0 ? config.maxForwardSpeed : config.maxReverseSpeed;
        float speedRation = Mathf.Clamp01(Mathf.Abs(currentMoveSpeed) / maxSpeed);
        float currentMaxTurn = Mathf.Lerp(config.turnSpeedAtStop, config.turnSpeedAtForward, speedRation);

        float targetTurnSpeed = steerInput * currentMaxTurn;
        currentTurnSpeed = Mathf.MoveTowards(currentTurnSpeed, targetTurnSpeed, config.turnAccel * Time.fixedDeltaTime);

        _rb.angularVelocity = new Vector3(_rb.angularVelocity.x, currentTurnSpeed * Mathf.Deg2Rad, _rb.angularVelocity.z);
    }


    //检查地面
    private void CheckGorund()
    {
        isGrounded = Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down, groundCheckDistance, LayerMask.GetMask("Ground"));
#if UNITY_EDITOR
        Debug.DrawRay(transform.position + Vector3.up * 0.1f, Vector3.down * groundCheckDistance, isGrounded ? Color.green : Color.red);
#endif
    }

    //适配阻力
    private void ApplyDrag()
    {
        _rb.linearDamping = isGrounded ? config.groundDrag : config.airDrag;
    }

}
