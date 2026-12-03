using UnityEngine;

using Xorwire.Network;
using Xorwire.Network.Gamemode;

public class XWGamemodeHand : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        XorwireNetPlayer hit = other.GetComponentInParent<XorwireNetPlayer>();
        if (hit == null || hit == XorwireNetPlayer.LocalPlayer) return;

        foreach (XWGamemodePlayer player in hit.GamemodePlayers)
            if (player.IsActive) player.CollideWithPlayer(other);
    }
}
