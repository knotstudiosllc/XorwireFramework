using Fusion;

using UnityEngine;

namespace Xorwire.Network.Gamemode
{
    public abstract class XWGamemodePlayer : NetworkBehaviour
    {
        public XorwireNetPlayer NetPlayer { get; private set; }
        public PlayerRef Owner => Object.StateAuthority;
        public bool IsActive => XWGamemode.Current != null && XWGamemode.Current.Uses(this);

        protected virtual void Awake()
        {
            if(!TryGetComponent(out XorwireNetPlayer p))
            {
                p = GetComponentInParent<XorwireNetPlayer>();
                
                if(p == null)
                {
                    XWLogger.LogWarning("Failed to find XorwireNetPlayer component on a XWGamemodePlayer!");
                    enabled = false;
                    return;
                }
            }

            NetPlayer = p;
        }

        public virtual void GamemodeStart() { }
        public virtual void GamemodeEnd() { }
        public virtual void CollideWithPlayer(Collider collider) { }
    }
}