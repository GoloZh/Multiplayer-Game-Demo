using Fusion;
using UnityEngine;

/// <summary>
/// 坦克网络输入结构体 - 用于Fusion输入系统
/// </summary>
public struct TankNetworkInput : INetworkInput
{
    /// <summary>
    /// 移动输入 (x: 左右, z: 前后)
    /// </summary>
    public Vector2 MoveInput;

    /// <summary>
    /// 瞄准方向 (世界空间)
    /// </summary>
    public Vector3 LookDirection;

    /// <summary>
    /// 开火按钮状态
    /// </summary>
    public NetworkButtons FireButton;

    /// <summary>
    /// 开火按钮按下检测
    /// </summary>
    public NetworkButtons FireButtonDown;
}
