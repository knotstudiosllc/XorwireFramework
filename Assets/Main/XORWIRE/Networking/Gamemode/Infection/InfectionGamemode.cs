using UnityEngine;

using Xorwire.Network;
using Xorwire.Network.Gamemode;

public class InfectionGamemode : XWGamemode
{
    [SerializeField] private float repickDelay = 2f;

    private float nextPick;

    public override bool Uses(XWGamemodePlayer player) => player is InfectionPlayer;

    protected override void MasterStateChanged(XWGamemodeState state)
    {
        if (state == XWGamemodeState.Waiting) SetAll(false);
        if (state == XWGamemodeState.Playing) PickInfected();
    }

    protected override void MasterPlaying()
    {
        Count(out int tagged, out _);
        if (tagged == 0 && Time.time >= nextPick) PickInfected();
    }

    protected override bool GamemodeOver()
    {
        Count(out int tagged, out int total);
        return (total > 0 && tagged == total) || base.GamemodeOver();
    }

    private void PickInfected()
    {
        nextPick = Time.time + repickDelay;

        int pick = Random.Range(0, XorwireNetwork.MunkiePlayers.Count);
        int i = 0;
        foreach (XorwireNetPlayer netPlayer in XorwireNetwork.MunkiePlayers)
            if (netPlayer.TryGetGamemodePlayer(out InfectionPlayer player)) player.SetTagged(i++ == pick);
    }

    private void SetAll(bool tagged)
    {
        foreach (XorwireNetPlayer netPlayer in XorwireNetwork.MunkiePlayers)
            if (netPlayer.TryGetGamemodePlayer(out InfectionPlayer player)) player.SetTagged(tagged);
    }

    private void Count(out int tagged, out int total)
    {
        tagged = 0;
        total = 0;
        foreach (XorwireNetPlayer netPlayer in XorwireNetwork.MunkiePlayers)
        {
            if (!netPlayer.TryGetGamemodePlayer(out InfectionPlayer player)) continue;
            total++;
            if (player.Tagged) tagged++;
        }
    }
}