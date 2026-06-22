using UnityEngine;

namespace Mirror.Examples.Test
{
    [RequireComponent(typeof(CharacterController))]
    public class NetworkPlayerController : NetworkBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float moveSpeed = 6f;
        [SerializeField] private float rotationSpeed = 120f;
        [SerializeField] private float gravity = -9.81f;

        private CharacterController controller;
        private Vector3 velocity;

        /// <summary>
        /// 本地玩家启动时：启用 CharacterController 并设置摄像机跟随
        /// </summary>
        public override void OnStartLocalPlayer()
        {
            // 确保 CharacterController 启用
            if (controller != null)
                controller.enabled = true;

            // 设置摄像机跟随本地玩家
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.transform.SetParent(transform);
                mainCam.transform.localPosition = new Vector3(0f, 3f, -8f);
                mainCam.transform.localRotation = Quaternion.Euler(10f, 0f, 0f);
            }
        }

        /// <summary>
        ///     权限变化时：启用或禁用 CharacterController
        /// </summary>
        public override void OnStartAuthority()
        {
            // 本地玩家获得权限时：启用 CharacterController
            if (controller != null)
                controller.enabled = true;
        }
        /// <summary>
        /// 权限变化时：启用或禁用 CharacterController
        /// </summary>
        public override void OnStopAuthority()
        {
            // 失去权限时：禁用 CharacterController
            if (controller != null)
                controller.enabled = false;
        }


        void Awake()
        {
            controller = GetComponent<CharacterController>();
        }

        void Update()
        {
            // 只有本地玩家才能输入
            if (!isLocalPlayer) return;
            if (controller == null) return;

            // 读取输入
            float horizontal = Input.GetAxis("Horizontal");  // A/D
            float vertical = Input.GetAxis("Vertical");      // W/S

            // 计算移动方向（基于自身朝向）
            Vector3 move = transform.right * horizontal + transform.forward * vertical;

            // 应用重力
            if (controller.isGrounded && velocity.y < 0f)
                velocity.y = -2f;  // 轻微下压，确保贴地
            velocity.y += gravity * Time.deltaTime;

            // 移动
            controller.Move((move * moveSpeed + velocity) * Time.deltaTime);

            // 鼠标左右旋转（可选，按住右键旋转）
            if (Input.GetMouseButton(1))
            {
                float mouseX = Input.GetAxis("Mouse X") * rotationSpeed * Time.deltaTime;
                transform.Rotate(Vector3.up, mouseX);
            }
        }
    }
}
