/// <summary>
/// 😭UI事件中心-静态C#事件，层与层之间的解耦通信
/// </summary>
public static class UIEvents
{
    //面板请求
    public static event System.Action<string> OnRequestOpenPanel;
    public static event System.Action OnRequestClosePanel;

    //游戏事件
    public static event System.Action<int, int> OnGameEnd;      //winnerID, winnerScore;
    public static event System.Action<int, int> OnKillNotify;   //killerID, victimID;

    //触发方法
    public static void RequestOpenPanel(string pannelName) => OnRequestOpenPanel?.Invoke(pannelName);
    public static void RequestClosePanel() => OnRequestClosePanel?.Invoke();
    public static void GameEnd(int winnerID, int score) => OnGameEnd?.Invoke(winnerID, score);
    public static void KillNotify(int killerID, int victimID) => OnKillNotify?.Invoke(killerID, victimID);


}