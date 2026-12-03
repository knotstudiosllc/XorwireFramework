using UnityEngine;
using Player.Movement;

namespace Xorwire.Player
{
    using Xorwire.Data;

    public class LocalPlayerAvatar : MonoBehaviour
    {
        public static LocalPlayerAvatar Instance { get; set; }
        
        public Transform head, leftHand, rightHand;
        public PlayerAvatar avatar;

        public Transform healthRespawnPoint;

        private void Awake()
        {
            Instance = this;

            avatar.UpdateFurColor(UniversalPlayerData.FurColor);
            avatar.UpdateNameTag(UniversalPlayerData.Username);
            avatar.UpdateCosmetics(UniversalPlayerData.Cosmetics);
                    
            UniversalPlayerData.OnColorUpdated += _ => avatar.UpdateFurColor(UniversalPlayerData.FurColor);
            UniversalPlayerData.OnUsernameUpdated += _ => avatar.UpdateNameTag(UniversalPlayerData.Username);
            UniversalPlayerData.OnCosmeticsUpdated += _ => avatar.UpdateCosmetics(UniversalPlayerData.Cosmetics);
                
            if(avatar.PlayerHealth != null) avatar.PlayerHealth.playerDeath += PlayerDeath;
        }

        private void OnDestroy()
        {
            UniversalPlayerData.OnColorUpdated -= _ => avatar.UpdateFurColor(UniversalPlayerData.FurColor);
            UniversalPlayerData.OnUsernameUpdated -= _ => avatar.UpdateNameTag(UniversalPlayerData.Username);
            UniversalPlayerData.OnCosmeticsUpdated -= _ => avatar.UpdateCosmetics(UniversalPlayerData.Cosmetics);

            if(avatar.PlayerHealth != null) avatar.PlayerHealth.playerDeath -= PlayerDeath;
        }

        private void Start()
        {
            avatar.Init(false);
        }

        private void LateUpdate()
        {
            Instance = this;
            avatar.AlignToTransforms(head, leftHand, rightHand);
        }

        private void PlayerDeath()
        {
            avatar.PlayerHealth.Revive();
            _ = GorillaLoco.Instance.Teleport(healthRespawnPoint.position);
        }
    }
}