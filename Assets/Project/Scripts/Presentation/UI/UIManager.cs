using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// UI管理器-管理面板栈，通过事件驱动
/// </summary>
public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    //已注册过的面板
    [SerializeField] private UIPanel[] registeredPanels;

    private Stack<UIPanel> panelStack = new Stack<UIPanel>();     //栈类型的数据
    private Dictionary<string, UIPanel> panelDict = new Dictionary<string, UIPanel>();


    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        //注册面板到字典
        foreach (var panel in registeredPanels)
        {
            if (panel != null)
            {
                panelDict[panel.gameObject.name] = panel;
            }
        }

    }


    private void OnEnable()
    {
        UIEvents.OnRequestOpenPanel += OpenPanel;
        UIEvents.OnRequestClosePanel += CloseCurrentPanel;
    }

    private void OnDisable()
    {
        UIEvents.OnRequestOpenPanel -= OpenPanel;
        UIEvents.OnRequestClosePanel -= CloseCurrentPanel;
    }

    #region 🌳注册事件
    /// <summary>
    /// 打开面板
    /// </summary>
    /// <param name="panelName"></param>
    public void OpenPanel(string panelName)
    {
        if (!panelDict.TryGetValue(panelName, out UIPanel panel))
        {
            Debug.LogWarning($"UIManager:面板 {panelName}未注册");
            return; 
        }

        panel.Show();
        panelStack.Push(panel);
    }
    
    /// <summary>
    /// 关闭当前的面板
    /// </summary>
    public void CloseCurrentPanel()
    {
        if (panelStack.Count == 0) return;
        UIPanel panel = panelStack.Pop();
        panel.Hide();
    }

    /// <summary>
    /// 关闭所有面板
    /// </summary>
    public void CloseAllPanels()
    {
        while (panelStack.Count > 0)
        {
            UIPanel panel = panelStack.Pop();
            panel.Hide();
        }
    }


    #endregion
}
