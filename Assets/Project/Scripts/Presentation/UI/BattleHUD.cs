using Mirror;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BattleHUD : MonoBehaviour
{
    [Header("引用")]
    [SerializeField] private TankHealth tankHealth;
    [SerializeField] private PlayerGameSync playerSync;

    [Header("UI元素")]
    [SerializeField] private Slider healthBar;
    [SerializeField] private Image Crosshair;

    [Header("游戏信息")]
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private TextMeshProUGUI timerText;

    private bool isBound = false;

    private void OnEnable()
    {
        LocalPlayerNotifier.OnLocalPlayerReady += OnLocalPlayerReady;
        UIEvents.OnGameEnd += OnGameEnd;
       
    }

    private void OnDisable()
    {
        LocalPlayerNotifier.OnLocalPlayerReady -= OnLocalPlayerReady;
        UIEvents.OnGameEnd -= OnGameEnd;
    }

    private void OnGameEnd(int winnerID, int winnerScore)
    {
        Hide();
    }

    private void Hide()
    {
        gameObject.SetActive(false);
    }

    private void OnLocalPlayerReady(NetworkIdentity identity)
    {
        tankHealth = identity.GetComponent<TankHealth>();
        playerSync = identity.GetComponent<PlayerGameSync>();
        if (tankHealth != null && playerSync != null)
        {
            isBound = true;
        }
    }

    private void Update()
    {
        // 如果还没绑定，尝试一次（玩家还没 Spawn 的情况）
        if (!isBound)
        {
            TryBindLocalPlayer();
            return; // 没绑定就不往下走，避免空引用
        }

        UpdateHealthBar();
        UpdateGameInfo();
    }

    /// <summary>
    /// 统一查找本地玩家组件，只执行一次
    /// </summary>
    private void TryBindLocalPlayer()
    {
        var localPlayer = NetworkClient.localPlayer;
        if (localPlayer == null) return;

        if (tankHealth == null)
            tankHealth = localPlayer.GetComponent<TankHealth>();

        if (playerSync == null)
            playerSync = localPlayer.GetComponent<PlayerGameSync>();

        if (tankHealth != null && playerSync != null)
            isBound = true;
    }

    private void UpdateHealthBar()
    {
        healthBar.value = tankHealth.Health / tankHealth.MaxHealth;
        healthBar.fillRect.gameObject.SetActive(tankHealth.Alive);
    }

    private void UpdateGameInfo()
    {
        if (scoreText != null)
            scoreText.text = $"分数:{playerSync.playerScore}/10";

        if (timerText != null)
        {
            int minutes = Mathf.FloorToInt(playerSync.syncRemainingTime / 60f);
            int seconds = Mathf.FloorToInt(playerSync.syncRemainingTime % 60f);
            timerText.text = $"{minutes:00} : {seconds:00}";
        }
    }
}