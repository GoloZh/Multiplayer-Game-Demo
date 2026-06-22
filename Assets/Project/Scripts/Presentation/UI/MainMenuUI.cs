using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Mirror;

/// <summary>
/// 主菜单UI-创建房间、加入房间
/// </summary>

public class MainMenuUI : MonoBehaviour
{
    [Header("按钮")]
    [SerializeField] private Button hostButton;
    [SerializeField] private Button clientButton;

    [Header("输入")]
    [SerializeField] private TMP_InputField addressInput;

    [Header("状态")]
    [SerializeField] private TextMeshProUGUI statusText;

    private void Start()
    {
        hostButton.onClick.AddListener(OnHost);
        clientButton.onClick.AddListener(OnClient);

        //默认地址
        if (addressInput != null)
        {
            addressInput.text = "localhost";
        }
    }

    private void OnHost()
    {
        ShowStatus("正在创建房间");
        NetworkManager.singleton.StartHost();
    }

    private void OnClient()
    {
        string address = addressInput != null ? addressInput.text : "localhost";
        if (string.IsNullOrEmpty(address))
        {
            address = "localhost";
        }
        NetworkManager.singleton.networkAddress = address;
        ShowStatus("正在连接" + address);
        NetworkManager.singleton.StartClient();
    }

    private void ShowStatus(string message)
    {
        if (statusText != null)
        {
            statusText.text = message;

        }
    }



}
