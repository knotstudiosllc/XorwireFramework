using UnityEngine;
using Fusion;

namespace Xorwire.Network
{
    public class XorwirePredictedTransform : NetworkBehaviour
    {
        [SerializeField, Tooltip("The visual transform that shows the predicted position of the Transform.")] private Transform visualTarget;
        [SerializeField, Range(0, 0.3f)] private float predictionTime = 0.05f;
        [Space]
        [SerializeField] private float maxPredictedPosition = 0.25f;

        [SerializeField] private float predictionSmoothing = 15f;
        [SerializeField] private float minPredictionSpeed = 0.02f;

        private Vector3 lastNetworkPos;
        private Vector3 smoothedVelocity;

        private bool hasLast;

        public override void Spawned()
        {
            base.Spawned();
            ResetPrediction();
        }

        private void ResetPrediction()
        {
            hasLast = false;
            smoothedVelocity = Vector3.zero;

            if(visualTarget != null)
            {
                visualTarget.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            }
        }

        public void LateUpdate()
        {
            if(visualTarget == null || Object == null || !Object.IsValid) return;

            if (Object.HasStateAuthority)
            {
                visualTarget.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                hasLast = false;
                return;
            }

            if(Time.deltaTime <= 0f) return;

            Vector3 netPos = transform.position;

            if (!hasLast)
            {
                lastNetworkPos = netPos;
                hasLast = true;
                return;
            }

            Vector3 raw = (netPos - lastNetworkPos) / Time.deltaTime;
            lastNetworkPos = netPos;

            float blend = 1f - Mathf.Exp(-predictionSmoothing * Time.deltaTime);
            smoothedVelocity = Vector3.Lerp(smoothedVelocity, raw, blend);

            float speed = smoothedVelocity.magnitude;
            float fade = Mathf.Clamp01((speed - minPredictionSpeed) / Mathf.Max(minPredictionSpeed, 0.0001f));

            Vector3 predictedPos = Vector3.ClampMagnitude(fade * predictionTime * smoothedVelocity, maxPredictedPosition);

            visualTarget.SetLocalPositionAndRotation(predictedPos, Quaternion.identity);
        }
    }
}