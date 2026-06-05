using UnityEngine;

public class TankTurrent : MonoBehaviour
{
    [Header("引用物体")]
    [SerializeField] private Transform turrentBody;
    [SerializeField] private Transform gunBody;

    [Header("炮塔参数")]
    [SerializeField] private float turrentRotateSpeed = 120f;

    [Header("炮管参数")]
    [SerializeField] private float gunRotateSpeed = 30f;
    [SerializeField] private float minPitch = -30f;
    [SerializeField] private float maxPitch = 0f;

    private void Awake()
    {
        if(turrentBody == null)
        {
            Debug.Log("缺少TurrentBody");
            return;
        }

    }

    public void ProcessTurrentRotation(Vector3 aimPoint)
    {
        if (turrentBody == null || gunBody == null) return;

        HandleTurrent(aimPoint);
        HandleGun(aimPoint);
    }

    //旋转炮塔方法
    private void HandleTurrent(Vector3 targetPoint)
    {
        Vector3 dir = targetPoint - turrentBody.transform.position; //摄像相对要炮塔的方向
        dir.y = 0;
        if (dir.sqrMagnitude < 0.01f) return;  //如果激光与炮塔过于接近，直接返回

        Quaternion target = Quaternion.LookRotation(dir);  //将target的正前方指向这个dir
        turrentBody.rotation = Quaternion.RotateTowards(turrentBody.rotation, target, turrentRotateSpeed * Time.deltaTime);

    }


    //旋转炮管
    private void HandleGun(Vector3 targetPoint)
    {
        Vector3 dir = targetPoint - gunBody.position;
        Vector3 localDir = turrentBody.InverseTransformDirection(dir);

        //使用atan2计算俯仰角
        float horizontalDist = new Vector2(localDir.x, localDir.z).magnitude; //计算水平最近距离
        float targetPitch = -Mathf.Atan2(localDir.y, horizontalDist) * Mathf.Rad2Deg; //计算目标仰角 通过atan2计算本地坐标的y与

        //限制范围
        targetPitch = Mathf.Clamp(targetPitch, minPitch, maxPitch);

        //平滑旋转
        Quaternion target = Quaternion.Euler(targetPitch, 0, 0);
        //直升机效果
        //gunBody.localRotation = Quaternion.RotateTowards(gunBody.rotation, target, gunRotateSpeed * Time.deltaTime);

        gunBody.localRotation = Quaternion.RotateTowards(gunBody.localRotation, target, gunRotateSpeed * Time.deltaTime);

    }

}
