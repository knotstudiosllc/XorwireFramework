using System;
using Fusion;

namespace Xorwire.Network
{
    using Xorwire.Cosmetics;

    public interface IOnNetEvents
    {
        /// <summary>
        /// Fires when a player joins the current lobby.
        /// </summary>
        /// <param name="localRunner">The local NetworkRunner.</param>
        /// <param name="player">The PlayerRef that belongs to the joining player.</param>
        /// <param name="netPlayer">The XorwireNetPlayer object that belongs to the joining player.</param>
        public virtual void OnPlayerJoined(NetworkRunner localRunner, PlayerRef player, XorwireNetPlayer netPlayer) { }
        
        /// <summary>
        /// Fires when a player leaves the current lobby.
        /// </summary>
        /// <param name="localRunner">The local NetworkRunner.</param>
        /// <param name="player">The PlayerRef that belonged to the leaving player.</param>
        /// <param name="netPlayer">The XorwireNetPlayer object that belonged to the leaving player.</param>
        public virtual void OnPlayerLeft(NetworkRunner localRunner, PlayerRef player, XorwireNetPlayer netPlayer) { }


        /// <summary>
        /// Fires when the client joins a lobby.
        /// </summary>
        /// <param name="localRunner">The local NetworkRunner.</param>
        /// <param name="localNetPlayer">The local spawned XorwireNetPlayer.</param>
        public virtual void OnJoinedLobby(NetworkRunner localRunner, XorwireNetPlayer localNetPlayer) { }
        
        /// <summary>
        /// Fires when the client leaves a lobby.
        /// </summary>
        public virtual void OnLeftLobby(ShutdownReason reason) { }
        
        /// <summary>
        /// Fires when a player changes their name, color, cosmetics, or other properties.
        /// </summary>
        /// <param name="localRunner">The local NetworkRunner.</param>
        /// <param name="player">The PlayerRef that belongs to the updating player.</param>
        /// <param name="netPlayer">The XorwireNetPlayer object that belongs to the updating player.</param>
        public virtual void OnPlayerPropertyChanged(NetworkRunner localRunner, PlayerRef player, XorwireNetPlayer netPlayer, XWChangedProperties changedProperties) { }
    }

    [Flags]
    public enum XWChangedMask : byte
    {
        None = 0,
        Name = 1 << 0,
        Color = 1 << 1,
        Cosmetics = 1 << 2
    }

    public readonly ref struct XWChangedProperties
    {
        public readonly XWChangedMask Mask;
        public readonly string Name;
        public readonly NetBColor Color;
        public readonly ReadOnlySpan<NetCosmetic> Cosmetics;

        public readonly bool IsValid;

        public static XWChangedProperties None => new(); // A net event will not be pushed with this value, its just to be a null value;

        public XWChangedProperties(XWChangedMask mask, string name, NetBColor color, ReadOnlySpan<NetCosmetic> cosmetics)
        {
            Mask = mask;
            Name = name;
            Color = color;
            Cosmetics = cosmetics;
            IsValid = true;
        }
    }
}