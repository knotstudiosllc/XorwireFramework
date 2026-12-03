using Fusion;

using UnityEngine;

using Xorwire.Player;

public class NetPlayerHealth : NetworkBehaviour
{
    [SerializeField] private PlayerHealth playerHealth;

    public int Health => playerHealth.Health;

    [Networked, OnChangedRender(nameof(NetHealthChanged))]
    private byte NetHealth { get; set; }

    private PlayerHealth localHealth;

    public override void Spawned()
    {
        base.Spawned();
        playerHealth.ToggleVisibility(!HasStateAuthority);
        playerHealth.ExternallyDriven = true;

        if (HasStateAuthority)
        {
            localHealth = LocalPlayerAvatar.Instance != null ? LocalPlayerAvatar.Instance.avatar.PlayerHealth : null;
            if (localHealth != null) NetHealth = ToNet(localHealth.Health);
        }

        playerHealth.Health = NetHealth;
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        localHealth = null;
        playerHealth.ExternallyDriven = false;
    }

    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority || localHealth == null) return;

        NetHealth = ToNet(localHealth.Health);
        playerHealth.Health = NetHealth;
    }

    private void NetHealthChanged()
    {
        if (HasStateAuthority) return;

        playerHealth.Health = NetHealth;
    }

    private static byte ToNet(int health) => (byte)Mathf.Clamp(health, 0, PlayerHealth.MAXHEALTH);
}
