using System;
using System.Collections.Generic;

using Fusion;

using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Xorwire.Network
{
    using MetaVoiceChat;

    using Xorwire.Data;
    using Xorwire.Cloud;
    using Xorwire.Player;
    using Xorwire.Cosmetics;

    using Xorwire.Network.Gamemode;

    public class XorwireNetPlayer : NetworkBehaviour
    {
        public static XorwireNetPlayer LocalPlayer { get; private set; }

        [Header("Player")]
        [SerializeField] private NetworkTransform headTransform;
        [SerializeField] private NetworkTransform leftHandTransform;
        [SerializeField] private NetworkTransform rightHandTransform;

        [Space]

        [SerializeField] private Transform headVisualTarget;
        [SerializeField] private Transform leftVisualTarget;
        [SerializeField] private Transform rightVisualTarget;

        public Transform Head => headTransform.transform;
        public Transform LeftHand => leftHandTransform.transform;
        public Transform RightHand => rightHandTransform.transform;

        [Header("Avatar")]
        [SerializeField] private PlayerAvatar playerAvatar;
        public PlayerAvatar PlayerAvatar => playerAvatar;

        [Header("Voice")]
        [SerializeField] private MetaVc metaVc;
        [SerializeField] private PlayerVoice playerVoice;
        public MetaVc MetaVC => metaVc;
        public PlayerVoice PlayerVoice => playerVoice;

        private Transform headRef, leftHandRef, rightHandRef;
        
        // Network properties.
        [Networked, OnChangedRender(nameof(NetPropertyChanged))] private NetBColor NetColor { get; set; }
        [Networked, OnChangedRender(nameof(NetPropertyChanged))] private NetworkString<_32> NetName { get; set; }
        //[Networked] private NetworkProfile NetProfile { get; set; } // already synced with PlayerId
        [Networked, OnChangedRender(nameof(NetPropertyChanged)), Capacity(3 /* Amount of cosmetics allowed to equip */)] private NetworkLinkedList<NetCosmetic> NetCosmetics { get; }

        // Public accessors. Not to be set, readonly.
        public NetBColor PlayerColor => NetColor;
        public string PlayerName => NetName.Value;
        public string Profile => Runner.GetPlayerUserId(Object.StateAuthority);

        /// <summary>
        /// WARNING: This is an allocative get operation, cache this value and do not read it every frame. Use NetPlayerCosmetics to get a non allocative value.
        /// </summary>
        public NetCosmetic[] PlayerCosmetics => NetCosmetics.ToArray();
        public NetworkLinkedList<NetCosmetic> NetPlayerCosmetics => NetCosmetics;

        // old property tracking
        private OldProperty<NetBColor> oldColor;
        private OldProperty<NetworkString<_32>> oldName;
        private readonly OldLinkedList<NetCosmetic> oldCosmetics = new(16);

        // gamemodes
        private XWGamemodePlayer[] gamemodePlayers;
        public ReadOnlySpan<XWGamemodePlayer> GamemodePlayers => gamemodePlayers;

        public T GetGamemodePlayer<T>() where T : XWGamemodePlayer
        {
            foreach (XWGamemodePlayer player in gamemodePlayers)
                if (player is T match) return match;
            return null;
        }

        public bool TryGetGamemodePlayer<T>(out T result) where T : XWGamemodePlayer
        {
            result = GetGamemodePlayer<T>();
            return result != null;
        }

        // owner property???
        private PlayerRef owner;
        public PlayerRef Owner => owner;

        public override void Spawned()
        {
            base.Spawned();

            gamemodePlayers = GetComponentsInChildren<XWGamemodePlayer>();

            owner = Object.StateAuthority;
            ResetOldProperties();
            
            if(HasStateAuthority)
            {
                // Set transforms from the Xorwire Network
                XorwireNetwork.SetTransforms(ref headRef, ref leftHandRef, ref rightHandRef);

                NetName = UniversalPlayerData.Username;
                NetColor = UniversalPlayerData.FurColor;
                //NetProfile = NetworkProfile.From(XWCloudManager.ProfileId);

                NetCosmetics.Clear();
                NetCosmetic[] savedCosmetics = UniversalPlayerData.Cosmetics;
                for (int i = 0; i < savedCosmetics.Length; i++)
                    NetCosmetics.Add(savedCosmetics[i]);
                
                UniversalPlayerData.OnUsernameUpdated += UpdateName;
                UniversalPlayerData.OnColorUpdated += UpdateColor;
                UniversalPlayerData.OnCosmeticsUpdated += UpdateCosmetics;

                LocalPlayer = this;
            }

            playerAvatar.ToggleVisibility(!HasStateAuthority);

            NetPropertyChanged();

            XorwireNetwork.RegisterPlayer(this, owner);
            
            XWLogger.Log($"Player joined! Id: {Object.StateAuthority.PlayerId}.");
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            UniversalPlayerData.OnUsernameUpdated -= UpdateName;
            UniversalPlayerData.OnColorUpdated -= UpdateColor;
            UniversalPlayerData.OnCosmeticsUpdated -= UpdateCosmetics;

            if (LocalPlayer == this)
                LocalPlayer = null;

            XorwireNetwork.UnRegisterPlayer(this, owner);

            if (hasState && HasStateAuthority)
                XorwireNetwork.Shutdown(); // You should not be in the room if your network player gets despawned.
        }

        public void SetNetworkName(string name)
        {
            if(!HasStateAuthority) return;

            NetName = name;
            UniversalPlayerData.Username = name;
        }

        public void SetNetworkColor(Color color)
        {
            if(!HasStateAuthority) return;

            NetColor = color;
            UniversalPlayerData.FurColor = color;
        }

        public void SetNetworkCosmetic(NetCosmetic cosmetic, bool? equip = null)
        {
            if (!HasStateAuthority) return;

            NetCosmetic currentInSlot = default;
            bool foundInSlot = false;
            bool isExactMatch = false;

            for (int i = 0; i < NetCosmetics.Count; i++)
            {
                if (NetCosmetics[i].Slot == cosmetic.Slot)
                {
                    currentInSlot = NetCosmetics[i];
                    foundInSlot = true;
                    isExactMatch = currentInSlot.Id == cosmetic.Id;
                    break;
                }
            }

            bool shouldEquip = equip ?? !isExactMatch;

            if (shouldEquip)
            {
                if (foundInSlot)
                {
                    NetCosmetics.Remove(currentInSlot);
                }
                
                if (NetCosmetics.Count < 3)
                {
                    NetCosmetics.Add(cosmetic);
                }
            }
            else if (isExactMatch)
            {
                NetCosmetics.Remove(currentInSlot);
            }

            UniversalPlayerData.SetCosmetic(cosmetic, equip);
        }

        private void UpdateName(string newName)
        {
            if(playerAvatar == null) return;
            
            playerAvatar.UpdateNameTag(newName);

            UpdateObject();
        }

        private void UpdateColor(Color newColor)
        {
            if(playerAvatar == null) return;

            playerAvatar.UpdateFurColor(newColor);

            UpdateObject();
        }

        private void UpdateCosmetics(IEnumerable<NetCosmetic> oldNetCosmetics)
        {
            if(playerAvatar == null || Object == null || !Object.IsValid) return;

            playerAvatar.UpdateCosmetics(NetCosmetics);
        }

        private void ResetOldProperties()
        {
            oldName = new(this, nameof(NetName));
            oldColor = new(this, nameof(NetColor));
            oldCosmetics.Clear();
        }

        private void NetPropertyChanged()
        {
            //XWLogger.Log("Network property changed"); // lowk dont need this no more

            XWChangedMask mask = XWChangedMask.None;

            // name
            if(oldName.Changed())
            {
                mask |= XWChangedMask.Name;
                UpdateName(NetName.Value);
            }

            // color
            if(oldColor.Changed())
            {
                mask |= XWChangedMask.Color;
                UpdateColor(NetColor);
            }            

            // cosmetics
            if (oldCosmetics.Changed(NetCosmetics))
            {
                mask |= XWChangedMask.Cosmetics;
                UpdateCosmetics(NetCosmetics);
            }

            // forwards the update to the XorwireNetwork
            XorwireNetwork.PlayerUpdate(this, owner, new(mask, NetName.Value, NetColor, oldCosmetics.New));
        }

        private void UpdateObject()
        {
            name = $"Player: <color={NetColor.GetHexCode()}>{NetName.Value}</color>";
        }

        private void LateUpdate()
        {
            if(HasStateAuthority)
                SyncTransforms();

            if(headVisualTarget != null && leftVisualTarget != null && rightVisualTarget != null && !HasStateAuthority)
            {
                playerAvatar.AlignToTransforms(headVisualTarget, leftVisualTarget, rightVisualTarget);
                return;
            }
            
            playerAvatar.AlignToTransforms(headTransform.transform, leftHandTransform.transform, rightHandTransform.transform);
        }

        internal void ResetPlayer()
        {
            headRef = null;
            leftHandRef = null;
            rightHandRef = null;
        }

        protected void SyncTransforms()
        {
            headTransform.transform.SetPositionAndRotation(headRef.position, headRef.rotation);
            leftHandTransform.transform.SetPositionAndRotation(leftHandRef.position, leftHandRef.rotation);
            rightHandTransform.transform.SetPositionAndRotation(rightHandRef.position, rightHandRef.rotation);
        }
    }

    /// <summary>
    /// Compresses a regular float based color into 3 bytes. 1 byte per color.
    /// </summary>
    [System.Serializable]
    public struct NetBColor : INetworkStruct
    {
        public byte Red;
        public byte Green;
        public byte Blue;

        public static NetBColor White => new(255, 255, 255);
        public static NetBColor Black => new(0, 0, 0);

        public NetBColor(Color c)
        {
            Red = (byte)(Mathf.Clamp01(c.r) * 255);
            Green = (byte)(Mathf.Clamp01(c.g) * 255);
            Blue = (byte)(Mathf.Clamp01(c.b) * 255);
        }

        public NetBColor(byte r, byte g, byte b)
        {
            Red = r; Green = g; Blue = b;
        }

        public readonly Color ToColor()
        {
            return new Color(Red / 255f, Green / 255f, Blue / 255f);
        }

        public override readonly string ToString()
        {
            return $"R:{Red} G:{Green} B:{Blue}";
        }

        public static implicit operator Color(NetBColor bColor) => bColor.ToColor();
        public static implicit operator NetBColor(Color color) => new(color);

        public static bool operator ==(NetBColor a, NetBColor b)
        {
            return a.Red == b.Red && a.Green == b.Green && a.Blue == b.Blue;
        }

        public static bool operator !=(NetBColor a, NetBColor b)
        {
            return !(a == b);
        }

        public override readonly bool Equals(object obj)
        {
            return obj is NetBColor other && this == other;
        }

        public override readonly int GetHashCode()
        {
            return System.HashCode.Combine(Red, Green, Blue);
        }

        public readonly string GetHexCode()
        {
            return $"#{Red:X2}{Green:X2}{Blue:X2}";
        }
    }

    /// <summary>
    /// Network type to sync a 32 char guid for profile ids.
    /// </summary>
    [System.Serializable]
    public struct NetworkProfile : INetworkStruct
    {
        public ulong Hi;
        public ulong Lo;

        public readonly bool IsValid => Hi != 0 || Lo != 0;

        public static NetworkProfile From(string id)
        {
            if (!Guid.TryParse(id, out Guid guid)) return default;
            byte[] bytes = guid.ToByteArray();
            return new NetworkProfile { Hi = BitConverter.ToUInt64(bytes, 0), Lo = BitConverter.ToUInt64(bytes, 8) };
        }

        public override readonly string ToString()
        {
            if (!IsValid) return string.Empty;
            byte[] bytes = new byte[16];
            BitConverter.TryWriteBytes(bytes.AsSpan(0, 8), Hi);
            BitConverter.TryWriteBytes(bytes.AsSpan(8, 8), Lo);
            return new Guid(bytes).ToString();
        }
    }
}