using Fusion;

using UnityEngine;

namespace Xorwire.Player
{
    public class NetPlayerAvatar : NetworkBehaviour
    {
        [SerializeField] private PlayerAvatar playerAvatar;

        private const int FingerCount = 6;
        private const int BitsPerFinger = 4;
        private const int MaxQ = (1 << BitsPerFinger) - 1;

        [Networked] private ref uint Pose => ref MakeRef<uint>();

        private readonly float[] netTargets = new float[FingerCount];

        public override void Spawned()
        {
            playerAvatar.Init(true, HasStateAuthority);

            base.Spawned();

            if (!HasStateAuthority)
            {
                Unpack(Pose);
                playerAvatar.ApplyFromPose(netTargets); // instantly apply the network pose
                playerAvatar.ApplyPose();
            }
        }

        public override void FixedUpdateNetwork()
        {
            base.FixedUpdateNetwork();

            if (HasStateAuthority)
                Pose = Pack();
        }

        private void Update()
        {
            if(Object == null || !Object.IsValid) return;

            if (HasStateAuthority)
            {
                playerAvatar.UpdatePose();
            }
            else
            {
                Unpack(Pose);
                playerAvatar.LerpToPose(netTargets);
            }

            playerAvatar.ApplyPose();
        }

        #region Packing

        private uint Pack()
        {
            uint packed = 0;
            int count = Mathf.Min(playerAvatar.FingerCount, FingerCount);
            for (int i = 0; i < count; i++)
            {
                int q = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(playerAvatar.GetPoseValue(i)) * MaxQ), 0, MaxQ);
                packed |= (uint)q << (i * BitsPerFinger);
            }
            return packed;
        }

        private void Unpack(uint packed)
        {
            const float inv = 1f / MaxQ;
            for (int i = 0; i < FingerCount; i++)
            {
                int q = (int)((packed >> (i * BitsPerFinger)) & MaxQ);
                netTargets[i] = q * inv;
            }
        }

        #endregion
    }
}