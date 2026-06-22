using Mirror;
using UnityEngine;

public class LocalPlayerNotifier : NetworkBehaviour
{
    public static event System.Action<NetworkIdentity> OnLocalPlayerReady;

    /// <summary>
    /// 
    /// </summary>
    public override void OnStartLocalPlayer()
    {
        OnLocalPlayerReady?.Invoke(netIdentity);

    }

}