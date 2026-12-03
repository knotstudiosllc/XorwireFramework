using Cysharp.Threading.Tasks;

using Fusion;

using UnityEngine;
using UnityEngine.XR;

using KnotStudios.XR;

using Player.Movement;

using Xorwire.Network;
using Xorwire.Network.Gamemode;
using Xorwire.Player;

public class InfectionPlayer : XWGamemodePlayer
{
    public static InfectionPlayer Local { get; private set; }

    [SerializeField] private PlayerAvatar avatar;
    [SerializeField] private string skinDef = "Infected";
    [SerializeField] private float tagFreezeDuration = 3f;

    [Space]

    private OldProperty<NetworkBool> oldTagged;

    [Networked, OnChangedRender(nameof(TaggedChanged))] public NetworkBool Tagged { get; private set; }

    public override void Spawned()
    {
        if (HasStateAuthority) Local = this;
        oldTagged = new(this, nameof(Tagged));
        TaggedChanged();
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        if (Local == this) Local = null;
    }

    public override void GamemodeEnd()
    {
        if (HasStateAuthority) Tagged = false;
        avatar.UpdateSkin(null);
    }

    public override void CollideWithPlayer(Collider collider)
    {
        if (Local != null && Local != this && Local.Tagged && !Tagged) RpcTag();
    }

    internal void SetTagged(bool tagged) => RpcSetTagged(tagged);

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RpcTag(RpcInfo info = default)
    {
        if (Tagged || XWGamemode.Current == null || XWGamemode.Current.State != XWGamemodeState.Playing) return;

        XorwireNetPlayer sender = XorwireNetwork.GetPlayer(info.Source);
        if (sender == null || !sender.TryGetGamemodePlayer(out InfectionPlayer tagger) || !tagger.Tagged) return;

        Tagged = true;
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RpcSetTagged(NetworkBool tagged, RpcInfo info = default)
    {
        if (XWGamemode.IsMaster(info.Source)) Tagged = tagged;
    }

    private void TaggedChanged()
    {
        //XWLogger.Log($"Player - {NetPlayer.PlayerName} Id - {NetPlayer.Owner.PlayerId} tagged changed: {Tagged}");

        avatar.UpdateSkin(Tagged ? skinDef : null);

        if(HasStateAuthority)
            LocalPlayerAvatar.Instance.avatar.UpdateSkin(Tagged ? skinDef : null);

        if (oldTagged.Changed(out NetworkBool old, out NetworkBool now) && oldTagged.HasOld && HasStateAuthority && now && !old)
            Freeze().Forget();
    }

    private async UniTaskVoid Freeze()
    {
        GorillaLoco loco = GorillaLoco.Instance;
        if (loco == null) return;

        loco.disableMovement = true;
        XRInputs.TriggerVibro(1f, 0.3f, XRNode.LeftHand);
        XRInputs.TriggerVibro(1f, 0.3f, XRNode.RightHand);

        try
        {
            await UniTask.Delay((int)(tagFreezeDuration * 1000), cancellationToken: destroyCancellationToken);
        }
        finally
        {
            if (loco != null) loco.disableMovement = false;
        }
    }
}