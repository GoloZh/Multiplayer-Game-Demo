using Fusion;
using UnityEngine;

/// <summary>
/// 游戏网络回调 - 处理游戏特定的网络事件
/// </summary>
public class GameNetworkCallbacks : MonoBehaviour
{
    private void OnEnable()
    {
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnPlayerJoined += HandlePlayerJoined;
            NetworkManager.Instance.OnPlayerLeft += HandlePlayerLeft;
            NetworkManager.Instance.OnShutdown += HandleShutdown;
        }
    }

    private void OnDisable()
    {
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnPlayerJoined -= HandlePlayerJoined;
            NetworkManager.Instance.OnPlayerLeft -= HandlePlayerLeft;
            NetworkManager.Instance.OnShutdown -= HandleShutdown;
        }
    }

    private void HandlePlayerJoined(PlayerRef player)
    {
        Debug.Log($"GameNetworkCallbacks: Player {player} joined the game.");
        // TODO: 触发玩家加入事件，由GameManager处理
    }

    private void HandlePlayerLeft(PlayerRef player)
    {
        Debug.Log($"GameNetworkCallbacks: Player {player} left the game.");
        // TODO: 触发玩家离开事件，由GameManager处理
    }

    private void HandleShutdown(ShutdownReason reason)
    {
        Debug.Log($"GameNetworkCallbacks: Game shutdown: {reason}");
        // TODO: 返回主菜单
    }
}
