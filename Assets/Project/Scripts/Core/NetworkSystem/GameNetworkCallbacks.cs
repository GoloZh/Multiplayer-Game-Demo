using Fusion;
using UnityEngine;

/// <summary>
/// 游戏网络回调 - 处理游戏特定的网络事件
/// </summary>
public class GameNetworkCallbacks : MonoBehaviour
{
    private bool _subscribed;

    private void Update()
    {
        if (!_subscribed && NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnPlayerJoinedEvent += HandlePlayerJoined;
            NetworkManager.Instance.OnPlayerLeftEvent += HandlePlayerLeft;
            NetworkManager.Instance.OnShutdownEvent += HandleShutdown;
            _subscribed = true;
            enabled = false; // stop polling
        }
    }

    private void OnDisable()
    {
        if (_subscribed && NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnPlayerJoinedEvent -= HandlePlayerJoined;
            NetworkManager.Instance.OnPlayerLeftEvent -= HandlePlayerLeft;
            NetworkManager.Instance.OnShutdownEvent -= HandleShutdown;
            _subscribed = false;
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
