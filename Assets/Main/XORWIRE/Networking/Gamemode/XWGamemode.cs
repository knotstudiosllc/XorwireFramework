using System;

using Fusion;

using UnityEngine;

using Xorwire.Network;
using Xorwire.Network.Gamemode;

[Serializable]
public enum XWGamemodeState : byte
{
    None,
    Waiting,
    Countdown,
    Playing,
    Ended
}

public abstract class XWGamemode : NetworkBehaviour, IOnNetEvents
{
    public static XWGamemode Current { get; private set; }

    [SerializeField] private int minPlayers = 2;
    [SerializeField] private float roundStartBuffer = 10f;
    [SerializeField] private float roundEndBuffer = 10f;
    [SerializeField] private float roundDuration = 0f;
    
    [Networked, OnChangedRender(nameof(NetStateChanged)), UnitySerializeField] private XWGamemodeState NetState { get; set; }
    [Networked] private TickTimer RoundTimer { get; set; }

    private OldProperty<XWGamemodeState> oldState;

    public XWGamemodeState State => NetState;
    
    public static bool IsMaster(PlayerRef player) => Current != null && Current.Object.StateAuthority == player;

    public static void StartGamemode(NetworkRunner runner, NetworkPrefabRef gamemode)
    {
        if(!runner.IsSharedModeMasterClient) return;

        StopGamemode();

        runner.Spawn(gamemode, flags: NetworkSpawnFlags.DontDestroyOnLoad | NetworkSpawnFlags.SharedModeStateAuthMasterClient);
    }
    
    public static void StopGamemode()
    {
        if(Current != null && Current.HasStateAuthority) Current.Runner.Despawn(Current.Object);
    }

    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority) return;

        switch (NetState)
        {
            case XWGamemodeState.Waiting:
                if (CanStart()) SetState(XWGamemodeState.Countdown, roundStartBuffer);
                break;
            case XWGamemodeState.Countdown:
                if (!CanStart()) SetState(XWGamemodeState.Waiting, 0f);
                else if (RoundTimer.Expired(Runner)) SetState(XWGamemodeState.Playing, roundDuration);
                break;
            case XWGamemodeState.Playing:
                if (GamemodeOver()) SetState(XWGamemodeState.Ended, roundEndBuffer);
                else MasterPlaying();
                break;
            case XWGamemodeState.Ended:
                if (RoundTimer.Expired(Runner)) SetState(XWGamemodeState.Waiting, 0f);
                break;
        }
    }

    public abstract bool Uses(XWGamemodePlayer player);

    public override void Spawned()
    {
        Current = this;
        oldState = new(this, nameof(NetState));
        XorwireNetwork.AddCallbacks(this);

        if (HasStateAuthority) SetState(XWGamemodeState.Waiting, 0f);

        NetStateChanged();
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        XorwireNetwork.RemoveCallbacks(this);

        if (XorwireNetwork.MunkiePlayers != null)
            foreach (XorwireNetPlayer netPlayer in XorwireNetwork.MunkiePlayers)
                Notify(netPlayer, false);

        if (Current == this) Current = null;
    }

    protected void SetState(XWGamemodeState state, float duration)
    {
        if (!HasStateAuthority) return;

        NetState = state;
        RoundTimer = duration > 0f ? TickTimer.CreateFromSeconds(Runner, duration) : TickTimer.None;
        MasterStateChanged(state);
    }

    protected virtual bool CanStart() => XorwireNetwork.MunkiePlayers != null && XorwireNetwork.MunkiePlayers.Count >= minPlayers;
    protected virtual bool GamemodeOver() => RoundTimer.Expired(Runner);
    protected virtual void MasterStateChanged(XWGamemodeState state) { }
    protected virtual void MasterPlaying() { }
    protected virtual void StateChanged(XWGamemodeState old, XWGamemodeState now) { }

    private void NetStateChanged()
    {
        if (oldState.Changed(out XWGamemodeState old, out XWGamemodeState now)) StateChanged(old, now);
    }

    public void OnPlayerJoined(NetworkRunner localRunner, PlayerRef player, XorwireNetPlayer netPlayer) => Notify(netPlayer, true);
    public void OnPlayerLeft(NetworkRunner localRunner, PlayerRef player, XorwireNetPlayer netPlayer) => Notify(netPlayer, false);

    private void Notify(XorwireNetPlayer netPlayer, bool start)
    {
        if (netPlayer == null) return;

        foreach (XWGamemodePlayer player in netPlayer.GamemodePlayers)
        {
            if (!Uses(player)) continue;

            if (start) player.GamemodeStart();
            else player.GamemodeEnd();
        }
    }
}
