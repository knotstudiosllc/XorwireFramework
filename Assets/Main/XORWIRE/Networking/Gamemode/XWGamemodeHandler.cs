using Fusion;

using UnityEngine;

namespace Xorwire.Network.Gamemode
{
    public class XWGamemodeHandler : NetworkBehaviour, IStateAuthorityChanged
    {
        public static XWGamemodeHandler Instance { get; private set; }

        [SerializeField] private NetworkPrefabRef[] gamemodes;
        [SerializeField] private int defaultGamemode;

        [Networked] private byte NetIndex { get; set; }

        public int Index => NetIndex;
        public int Count => gamemodes.Length;

        public override void Spawned()
        {
            Instance = this;

            if (HasStateAuthority && XWGamemode.Current == null) SetGamemode(defaultGamemode);
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            if (Instance == this) Instance = null;
        }

        public void StateAuthorityChanged()
        {
            if (HasStateAuthority && XWGamemode.Current == null) SetGamemode(NetIndex);
        }

        public void SetGamemode(int index)
        {
            if (!HasStateAuthority || index < 0 || index >= gamemodes.Length) return;

            NetIndex = (byte)index;
            XWGamemode.StartGamemode(Runner, gamemodes[index]);
        }
    }
}
