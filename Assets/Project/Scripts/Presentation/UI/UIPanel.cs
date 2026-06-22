using UnityEngine;

/// <summary>
/// 🐒面板基类-所有UI面板继承他
/// </summary>
public abstract class UIPanel : MonoBehaviour
{
    [SerializeField] private CanvasGroup canvasGroup;

    /// <summary>
    /// 🐂显示面板
    /// </summary>
    public virtual void Show()
    {
        gameObject.SetActive(true);
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = true;      //interactable表示是否可以交互
            canvasGroup.blocksRaycasts = true;   //blocksRaycasts（是否阻挡射线检测，即能否被鼠标/触摸点击到）
        }
    }


    /// <summary>
    /// 🌳隐藏面板
    /// </summary>
    public virtual void Hide()
    {
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }
        else
        {
            gameObject.SetActive(false);
        }
    }


    /// <summary>
    /// 关闭面板（通过事件通知UIManager）
    /// </summary>
    public virtual void Close()
    {
        UIEvents.RequestClosePanel();
    }

}
