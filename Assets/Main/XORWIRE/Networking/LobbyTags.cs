using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Fusion;

namespace Xorwire.Network
{
    using Xorwire.Cloud;

    public class LobbyTags : NetworkBehaviour, IOnNetEvents, IStateAuthorityChanged
    {
        public static LobbyTags Instance { get; private set; }
        public static event Action<XorwireNetPlayer, ulong> OnTagsChanged;

        [Networked, Capacity(20), OnChangedRender(nameof(TagsChanged))] private NetworkDictionary<PlayerRef, ulong> Tags => default;

        private readonly Dictionary<PlayerRef, ulong> known = new();
        private readonly List<PlayerRef> removed = new();
        private readonly List<XorwireNetPlayer> pending = new();

        public static ulong GetMask(XorwireNetPlayer netPlayer) => Instance != null && netPlayer != null && netPlayer.Object != null && Instance.Tags.TryGet(netPlayer.Object.StateAuthority, out ulong mask) ? mask : 0;

        public override void Spawned()
        {
            Instance = this;
            XorwireNetwork.AddCallbacks(this);
            TagsChanged();
            if (HasStateAuthority) FetchMissing().Forget();
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            XorwireNetwork.RemoveCallbacks(this);
            if (Instance == this) Instance = null;
            known.Clear();
        }

        public void StateAuthorityChanged()
        {
            if (HasStateAuthority) FetchMissing().Forget();
        }

        public void OnPlayerJoined(NetworkRunner localRunner, PlayerRef player, XorwireNetPlayer netPlayer)
        {
            if (HasStateAuthority) Fetch(player, netPlayer).Forget();
        }

        public void OnPlayerLeft(NetworkRunner localRunner, PlayerRef player, XorwireNetPlayer netPlayer)
        {
            if (!HasStateAuthority) return;
            Tags.Remove(player);
            TagsChanged();
        }

        private void TagsChanged()
        {
            foreach (var pair in Tags)
            {
                if (known.TryGetValue(pair.Key, out ulong old) && old == pair.Value) continue;
                known[pair.Key] = pair.Value;

                XorwireNetPlayer netPlayer = XorwireNetwork.GetPlayer(pair.Key);
                if (netPlayer != null) OnTagsChanged?.Invoke(netPlayer, pair.Value);
            }

            removed.Clear();
            foreach (PlayerRef player in known.Keys)
                if (!Tags.ContainsKey(player)) removed.Add(player);

            foreach (PlayerRef player in removed)
                known.Remove(player);
        }

        private async UniTaskVoid FetchMissing()
        {
            pending.Clear();
            if (XorwireNetwork.MunkiePlayers != null) pending.AddRange(XorwireNetwork.MunkiePlayers);

            foreach (XorwireNetPlayer netPlayer in pending)
            {
                if (netPlayer == null || netPlayer.Object == null) continue;

                PlayerRef player = netPlayer.Object.StateAuthority;
                if (!Tags.ContainsKey(player)) await Fetch(player, netPlayer);
            }
        }

        private async UniTask Fetch(PlayerRef player, XorwireNetPlayer netPlayer)
        {
            if (netPlayer == null || string.IsNullOrEmpty(netPlayer.Profile)) return;

            TagsResponse res = await XWCloudManager.CI.GetTags(netPlayer);
            if (!res.ok || !HasStateAuthority || netPlayer == null || netPlayer.Object == null || !netPlayer.Object.IsValid) return;

            try { Tags.Set(player, res.data.mask); } catch (Exception e) { XWLogger.LogError($"[Tags] Set failed: {e}"); return; }
            TagsChanged();
        }
    }
}
