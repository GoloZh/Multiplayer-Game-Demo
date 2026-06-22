using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 游戏结算界面-监听游戏结束事件
/// </summary>
public class GameResultUI : UIPanel
{
    [Header("显示")]
    [SerializeField] private TextMeshProUGUI winnerText;
    [SerializeField] private TextMeshProUGUI scoreText;

    [Header("按钮")]
    [SerializeField] private Button backButton;

    private void Awake()
    {
        //开始时隐藏
        Hide();
    }

    private void OnEnable()
    {
        UIEvents.OnGameEnd += OnGameEnd;
        if (backButton != null)
        {
            backButton.onClick.AddListener(OnBackToMenu);
        }
    }
    private void OnDisable()
    {
        UIEvents.OnGameEnd -= OnGameEnd;
        if (backButton != null)
        {
            backButton.onClick.RemoveListener(OnBackToMenu);
        }
    }

    private void OnGameEnd(int winnerID, int winnerScore)
    {
        Show();
        if (winnerText != null)
        {
            winnerText.text = $"Player{winnerID}Win";

        }

        if (scoreText != null)
        {
            scoreText.text = $"KillNumber: {winnerScore}";

        }
    }


    private void OnBackToMenu()
    {
        //断开网络连接
        if (Mirror.NetworkManager.singleton != null)
        {
            Mirror.NetworkManager.singleton.StopHost();
        }
        //加载主菜单场景
        UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");

    }


}
