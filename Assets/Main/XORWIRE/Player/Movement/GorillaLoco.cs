using System;
using System.Collections.Generic;

using Cysharp.Threading.Tasks;

using KnotStudios.XR;

using UnityEngine;

namespace Player.Movement
{
    public enum HitSoundType { Stone, Wood, Metal, Grass, Dirt, Glass, Snow, Soft }

    public class GorillaLoco : MonoBehaviour
    {
        public static GorillaLoco Instance { get; private set; }

        public SphereCollider headCollider;
        public CapsuleCollider bodyCollider;

        public Transform leftHandFollower;
        public Transform leftHandVisualTarget;

        public Transform rightHandFollower;
        public Transform rightHandVisualTarget;

        public Transform rightHandTransform;
        public Transform leftHandTransform;

        private Vector3 _lastLeftHandPosition;
        private Vector3 _lastRightHandPosition;
        private Vector3 _lastHeadPosition;

        public Rigidbody playerRigidBody;

        public int velocityHistorySize;
        public float maxArmLength = 1.5f;
        public float unStickDistance = 1f;

        public float velocityLimit;
        public float maxJumpSpeed;
        public float jumpMultiplier;
        public float minimumRaycastDistance = 0.05f;
        public float defaultSlideFactor = 0.03f;
        public float defaultPrecision = 0.995f;
        
        private Vector3[] _velocityHistory;
        private int _velocityIndex;
        private Vector3 _currentVelocity;
        private Vector3 _denormalizedVelocityAverage;
        private bool _jumpHandIsLeft;
        private Vector3 _lastPosition;

        private bool _leftTouchingForSound;
        private bool _rightTouchingForSound;

        public Vector3 rightHandOffset;
        public Vector3 leftHandOffset;

        public LayerMask locomotionEnabledLayers;

        public bool wasLeftHandTouching;
        public bool wasRightHandTouching;

        public bool disableMovement;
        public bool visualTargetsTrackFollowers;

        [Space]

        public List<HitSound> hitSounds = new();

        public float hitSoundCooldown = 0.1f;
        public float vibrationIntensity = 0.3f;
        public float vibrationDuration = 0.15f;

        public AudioSource leftHandSource;
        public AudioSource rightHandSource;

        private float rightHitSoundTimer;
        private float leftHitSoundTimer;

        private static readonly int HitSoundTypeId = Shader.PropertyToID("_HITSOUNDTYPE");
        private readonly Dictionary<Material, HitSound?> hitSoundCache = new();

        // removed because of gc alloc issues
        /*private int[] rgb = new int[3];
        private string testName;
        private void OnGUI()
        {
            for (int i = 0; i < 3; i++)
            {
                GUILayout.Label(rgb[i].ToString());
                rgb[i] = Mathf.RoundToInt(GUILayout.HorizontalSlider(rgb[i], 0f, 9f));
            }

            testName = GUILayout.TextField(testName);

            if (GUILayout.Button("Change color")) UniversalPlayerData.FurColor = new Color(rgb[0], rgb[1], rgb[2]) * 0.1f;
            if (GUILayout.Button("Change name")) UniversalPlayerData.Username = testName;
        }*/
        
        private void Awake()
        {
            if (Instance == null) Instance = this;
            else Destroy(gameObject);

            InitializeValues();
        }

        public async UniTaskVoid Teleport(Vector3 position)
        {
            LayerMask mask = locomotionEnabledLayers;

            disableMovement = true;
            locomotionEnabledLayers = 0;
            headCollider.enabled = false;
            bodyCollider.enabled = false;

            await UniTask.WaitForFixedUpdate();
            transform.position = position;
            await UniTask.WaitForFixedUpdate();

            disableMovement = false;
            locomotionEnabledLayers = mask;
            headCollider.enabled = true;
            bodyCollider.enabled = true;
        }

        public void InitializeValues()
        {
            playerRigidBody = GetComponent<Rigidbody>();
            _velocityHistory = new Vector3[velocityHistorySize];
            _lastLeftHandPosition = leftHandFollower.transform.position;
            _lastRightHandPosition = rightHandFollower.transform.position;
            _lastHeadPosition = headCollider.transform.position;
            _velocityIndex = 0;
            _lastPosition = transform.position;
        }

        private Vector3 CurrentLeftHandPosition()
        {
            if ((PositionWithOffset(leftHandTransform, leftHandOffset) - headCollider.transform.position).magnitude < maxArmLength)
            {
                return PositionWithOffset(leftHandTransform, leftHandOffset);
            }
            else
            {
                return headCollider.transform.position + (PositionWithOffset(leftHandTransform, leftHandOffset) - headCollider.transform.position).normalized * maxArmLength;
            }
        }

        private Vector3 CurrentRightHandPosition()
        {
            if ((PositionWithOffset(rightHandTransform, rightHandOffset) - headCollider.transform.position).magnitude < maxArmLength)
            {
                return PositionWithOffset(rightHandTransform, rightHandOffset);
            }
            else
            {
                return headCollider.transform.position + (PositionWithOffset(rightHandTransform, rightHandOffset) - headCollider.transform.position).normalized * maxArmLength;
            }
        }

        private Vector3 PositionWithOffset(Transform transformToModify, Vector3 offsetVector)
        {
            return transformToModify.position + transformToModify.rotation * offsetVector;
        }

        private void Update()
        {
            bool leftHandColliding = false;
            bool rightHandColliding = false;
            Vector3 rigidBodyMovement;
            Vector3 firstIterationLeftHand = Vector3.zero;
            Vector3 firstIterationRightHand = Vector3.zero;

            bodyCollider.transform.eulerAngles = new Vector3(0, headCollider.transform.eulerAngles.y, 0);

            //left hand

            Vector3 gravityAdjustment = Vector3.down * (2f * -Physics.gravity.y * Time.deltaTime * Time.deltaTime);
            Vector3 distanceTraveled = CurrentLeftHandPosition() - _lastLeftHandPosition + gravityAdjustment;
            bool leftTouchedThisFrame = IterativeCollisionSphereCast(_lastLeftHandPosition, minimumRaycastDistance, distanceTraveled, defaultPrecision, out var finalPosition, out RaycastHit leftHitInfo, out RaycastHit initialLeftHitInfo, out Surface leftHitSurface, true);

            if (leftTouchedThisFrame)
            {
                if (wasLeftHandTouching)
                    firstIterationLeftHand = _lastLeftHandPosition - CurrentLeftHandPosition();
                else
                    firstIterationLeftHand = finalPosition - CurrentLeftHandPosition();

                playerRigidBody.linearVelocity = Vector3.zero;
                leftHandColliding = true;
            }

            //right hand

            distanceTraveled = CurrentRightHandPosition() - _lastRightHandPosition + gravityAdjustment;
            bool rightTouchedThisFrame = IterativeCollisionSphereCast(_lastRightHandPosition, minimumRaycastDistance, distanceTraveled, defaultPrecision, out finalPosition, out RaycastHit rightHitInfo, out RaycastHit initialRightHitInfo, out Surface rightHitSurface, true);

            if(rightTouchedThisFrame)
            {
                if (wasRightHandTouching)
                    firstIterationRightHand = _lastRightHandPosition - CurrentRightHandPosition();
                else
                    firstIterationRightHand = finalPosition - CurrentRightHandPosition();

                playerRigidBody.linearVelocity = Vector3.zero;
                rightHandColliding = true;
            }

            //average or add

            if ((leftHandColliding || wasLeftHandTouching) && (rightHandColliding || wasRightHandTouching))
            {
                //this lets you grab stuff with both hands at the same time
                rigidBodyMovement = (firstIterationLeftHand + firstIterationRightHand) / 2;
            }
            else
            {
                rigidBodyMovement = firstIterationLeftHand + firstIterationRightHand;
            }

            //check valid head movement

            if (IterativeCollisionSphereCast(_lastHeadPosition, headCollider.radius, headCollider.transform.position + rigidBodyMovement - _lastHeadPosition, defaultPrecision, out finalPosition, out _, out _, out _, false))
            {
                rigidBodyMovement = finalPosition - _lastHeadPosition;
                //last check to make sure the head won't phase through geometry
                if (Physics.Raycast(_lastHeadPosition, headCollider.transform.position - _lastHeadPosition + rigidBodyMovement, out _, (headCollider.transform.position - _lastHeadPosition + rigidBodyMovement).magnitude + headCollider.radius * defaultPrecision * 0.999f, locomotionEnabledLayers.value))
                {
                    rigidBodyMovement = _lastHeadPosition - headCollider.transform.position;
                }
            }

            if (rigidBodyMovement != Vector3.zero)
            {
                transform.position = transform.position + rigidBodyMovement;
            }

            _lastHeadPosition = headCollider.transform.position;

            //do final left hand position

            distanceTraveled = CurrentLeftHandPosition() - _lastLeftHandPosition;
            bool leftFinalTouched = IterativeCollisionSphereCast(_lastLeftHandPosition, minimumRaycastDistance, distanceTraveled, defaultPrecision, out finalPosition, out RaycastHit finalLeftHitInfo, out RaycastHit finalInitialLeftHitInfo, out Surface finalLeftHitSurface, !((leftHandColliding || wasLeftHandTouching) && (rightHandColliding || wasRightHandTouching)));

            if (leftFinalTouched)
            {
                _lastLeftHandPosition = finalPosition;
                leftHandColliding = true;
            }
            else
            {
                _lastLeftHandPosition = CurrentLeftHandPosition();
            }

            //do final right hand position

            distanceTraveled = CurrentRightHandPosition() - _lastRightHandPosition;
            bool rightFinalTouched = IterativeCollisionSphereCast(_lastRightHandPosition, minimumRaycastDistance, distanceTraveled, defaultPrecision, out finalPosition, out RaycastHit finalRightHitInfo, out RaycastHit finalInitialRightHitInfo, out Surface finalRightHitSurface, !((leftHandColliding || wasLeftHandTouching) && (rightHandColliding || wasRightHandTouching)));

            if (rightFinalTouched)
            {
                _lastRightHandPosition = finalPosition;
                rightHandColliding = true;
            }
            else
            {
                _lastRightHandPosition = CurrentRightHandPosition();
            }

            StoreVelocities();

            if ((rightHandColliding || leftHandColliding) && !disableMovement)
            {
                if (_denormalizedVelocityAverage.magnitude > velocityLimit)
                {
                    if (_denormalizedVelocityAverage.magnitude * jumpMultiplier > maxJumpSpeed)
                    {
                        playerRigidBody.linearVelocity = _denormalizedVelocityAverage.normalized * maxJumpSpeed;
                    }
                    else
                    {
                        playerRigidBody.linearVelocity = jumpMultiplier * _denormalizedVelocityAverage;
                    }
                }
            }

            //check to see if left hand is stuck and we should unstick it

            if (leftHandColliding && (CurrentLeftHandPosition() - _lastLeftHandPosition).magnitude > unStickDistance && !Physics.SphereCast(headCollider.transform.position, minimumRaycastDistance * defaultPrecision, CurrentLeftHandPosition() - headCollider.transform.position, out _, (CurrentLeftHandPosition() - headCollider.transform.position).magnitude - minimumRaycastDistance, locomotionEnabledLayers.value))
            {
                _lastLeftHandPosition = CurrentLeftHandPosition();
                leftHandColliding = false;
            }

            //check to see if right hand is stuck and we should unstick it

            if (rightHandColliding && (CurrentRightHandPosition() - _lastRightHandPosition).magnitude > unStickDistance && !Physics.SphereCast(headCollider.transform.position, minimumRaycastDistance * defaultPrecision, CurrentRightHandPosition() - headCollider.transform.position, out _, (CurrentRightHandPosition() - headCollider.transform.position).magnitude - minimumRaycastDistance, locomotionEnabledLayers.value))
            {
                _lastRightHandPosition = CurrentRightHandPosition();
                rightHandColliding = false;
            }

            leftHandFollower.SetPositionAndRotation(_lastLeftHandPosition, leftHandTransform.rotation);
            rightHandFollower.SetPositionAndRotation(_lastRightHandPosition, rightHandTransform.rotation);

            if (visualTargetsTrackFollowers)
            {
                leftHandVisualTarget.SetPositionAndRotation(leftHandFollower.position, leftHandFollower.rotation);
                rightHandVisualTarget.SetPositionAndRotation(rightHandFollower.position, rightHandFollower.rotation);
            }
            else
            {
                // Changed to synchronize with the interpolated position rather than the real position
                leftHandVisualTarget.SetPositionAndRotation(_lastLeftHandPosition, leftHandTransform.rotation);
                rightHandVisualTarget.SetPositionAndRotation(_lastRightHandPosition, rightHandTransform.rotation);
            }

            bool leftTouchingCombined = leftTouchedThisFrame || leftFinalTouched;
            if (leftTouchingCombined && !_leftTouchingForSound)
            {
                Surface soundSurface = /*leftFinalTouched ? finalLeftHitSurface :*/ leftHitSurface;
                RaycastHit soundHit = /*leftFinalTouched ? finalInitialLeftHitInfo :*/ initialLeftHitInfo;
                PlaySound(soundSurface, soundHit, true);
            }
            _leftTouchingForSound = leftTouchingCombined;

            bool rightTouchingCombined = rightTouchedThisFrame || rightFinalTouched;
            if (rightTouchingCombined && !_rightTouchingForSound)
            {
                Surface soundSurface = /*rightFinalTouched ? finalRightHitSurface :*/ rightHitSurface;
                RaycastHit soundHit = /*rightFinalTouched ? finalInitialRightHitInfo :*/ initialRightHitInfo;
                PlaySound(soundSurface, soundHit, false);
            }
            _rightTouchingForSound = rightTouchingCombined;

            wasLeftHandTouching = leftHandColliding;
            wasRightHandTouching = rightHandColliding;
        }

        private bool IterativeCollisionSphereCast(Vector3 startPosition, float sphereRadius, Vector3 movementVector, float precision, out Vector3 endPosition, out RaycastHit hitInfo, out RaycastHit initialHitInfo, out Surface surface, bool singleHand)
        {
            if (CollisionsSphereCast(startPosition, sphereRadius * precision, movementVector, precision, out endPosition, out hitInfo))
            {
                initialHitInfo = hitInfo;
                surface = Surface.GetOrAdd(hitInfo.collider);

                Vector3 firstPosition = endPosition;
                var slipPercentage = surface != null ? surface.slipPercentage : (!singleHand ? defaultSlideFactor : 0.001f);
                var movementToProjectedAboveCollisionPlane = Vector3.ProjectOnPlane(startPosition + movementVector - firstPosition, hitInfo.normal) * slipPercentage;

                if (CollisionsSphereCast(endPosition, sphereRadius, movementToProjectedAboveCollisionPlane, precision * precision, out endPosition, out hitInfo))
                {
                    return true;
                }
                else if (CollisionsSphereCast(movementToProjectedAboveCollisionPlane + firstPosition, sphereRadius, startPosition + movementVector - (movementToProjectedAboveCollisionPlane + firstPosition), precision * precision * precision, out endPosition, out hitInfo))
                {
                    return true;
                }
                else
                {
                    endPosition = firstPosition;
                    return true;
                }
            }
            else if (CollisionsSphereCast(startPosition, sphereRadius * precision * 0.66f, movementVector.normalized * (movementVector.magnitude + sphereRadius * precision * 0.34f), precision * 0.66f, out endPosition, out hitInfo))
            {
                endPosition = startPosition;
                initialHitInfo = hitInfo; // this branch's hit IS the contact — no slide pass follows it
                surface = Surface.GetOrAdd(hitInfo.collider);
                return true;
            }
            else
            {
                endPosition = Vector3.zero;
                initialHitInfo = default;
                surface = null;
                return false;
            }
        }

        private bool CollisionsSphereCast(Vector3 startPosition, float sphereRadius, Vector3 movementVector, float precision, out Vector3 finalPosition, out RaycastHit hitInfo)
        {
            //kind of like a souped up spherecast. includes checks to make sure that the sphere we're using, if it touches a surface, is pushed away the correct distance (the original sphereradius distance). since you might
            //be pushing into sharp corners, this might not always be valid, so that's what the extra checks are for

            //initial spherecast
            if (Physics.SphereCast(startPosition, sphereRadius * precision, movementVector, out hitInfo, movementVector.magnitude + sphereRadius * (1 - precision), locomotionEnabledLayers.value))
            {
                //if we hit, we're trying to move to a position a sphereradius distance from the normal
                finalPosition = hitInfo.point + hitInfo.normal * sphereRadius;

                //check a spherecast from the original position to the intended final position
                if (Physics.SphereCast(startPosition, sphereRadius * precision * precision, finalPosition - startPosition, out var innerHit, (finalPosition - startPosition).magnitude + sphereRadius * (1 - precision * precision), locomotionEnabledLayers.value))
                {
                    finalPosition = startPosition + (finalPosition - startPosition).normalized * Mathf.Max(0, hitInfo.distance - sphereRadius * (1f - precision * precision));
                    hitInfo = innerHit;
                }
                //bonus raycast check to make sure that something odd didn't happen with the spherecast. helps prevent clipping through geometry
                else if (Physics.Raycast(startPosition, finalPosition - startPosition, out innerHit, (finalPosition - startPosition).magnitude + sphereRadius * precision * precision * 0.999f, locomotionEnabledLayers.value))
                {
                    finalPosition = startPosition;
                    hitInfo = innerHit;
                }

                return true;
            }
            //anti-clipping through geometry check

            if (Physics.Raycast(startPosition, movementVector, out hitInfo, movementVector.magnitude + sphereRadius * precision * 0.999f, locomotionEnabledLayers.value))
            {
                finalPosition = startPosition;
                return true;
            }
            finalPosition = Vector3.zero;
            return false;
        }

        public bool IsHandTouching(bool forLeftHand)
        {
            if (forLeftHand)
            {
                return wasLeftHandTouching;
            }
            else
            {
                return wasRightHandTouching;
            }
        }

        public void Turn(float degrees)
        {
            transform.RotateAround(headCollider.transform.position, transform.up, degrees);
            _denormalizedVelocityAverage = Quaternion.Euler(0, degrees, 0) * _denormalizedVelocityAverage;
            for (int i = 0; i < _velocityHistory.Length; i++)
            {
                _velocityHistory[i] = Quaternion.Euler(0, degrees, 0) * _velocityHistory[i];
            }
        }

        private void PlaySound(Surface surface, RaycastHit hitInfo, bool left)
        {
            if (Time.unscaledTime < (left ? leftHitSoundTimer : rightHitSoundTimer))
                return;

            if (left)
                leftHitSoundTimer = Time.unscaledTime + Mathf.Max(0f, hitSoundCooldown);
            else
                rightHitSoundTimer = Time.unscaledTime + Mathf.Max(0f, hitSoundCooldown);

            if (surface == null)
            {
                PlayResource(hitSounds[0].hitSound, left);
                return;
            }

            Material mat = surface.GetMaterial(hitInfo.triangleIndex);

            if (mat == null)
            {
                PlayResource(hitSounds[0].hitSound, left);
                return;
            }

            HitSound? hitSound = GetHitSound(mat);

            if (!hitSound.HasValue)
            {
                PlayResource(hitSounds[0].hitSound, left);
                return;
            }

            PlayResource(hitSound.Value.hitSound, left);
        }

        private void PlayResource(AudioClip clip, bool left)
        {
            XRInputs.TriggerVibro(vibrationIntensity, vibrationDuration, left ? UnityEngine.XR.XRNode.LeftHand : UnityEngine.XR.XRNode.RightHand);
            
            AudioSource source = left ? leftHandSource : rightHandSource;
            source.PlayOneShot(clip);
        }

        private HitSound? GetHitSound(Material mat)
        {
            if (hitSoundCache.TryGetValue(mat, out var cached)) return cached;

            HitSound? result = null;
            if (mat.HasFloat(HitSoundTypeId))
            {
                var type = (HitSoundType)(int)mat.GetFloat(HitSoundTypeId);
                foreach (var hs in hitSounds)
                {
                    if (hs.type != type) continue;
                    result = hs;
                    break;
                }
            }

            hitSoundCache[mat] = result;
            return result;
        }

        private void StoreVelocities()
        {
            _velocityIndex = (_velocityIndex + 1) % velocityHistorySize;
            Vector3 oldestVelocity = _velocityHistory[_velocityIndex];
            _currentVelocity = (transform.position - _lastPosition) / Time.deltaTime;
            _denormalizedVelocityAverage += (_currentVelocity - oldestVelocity) / velocityHistorySize;
            _velocityHistory[_velocityIndex] = _currentVelocity;
            _lastPosition = transform.position;
        }

        [Serializable]
        public struct HitSound
        {
            public HitSoundType type;
            public SoundReference hitSound;
        }

        [Serializable]
        public class SoundReference
        {
            public List<AudioClip> clips = new();

            public static AudioClip Get(SoundReference sound)
            {
                if(sound.clips == null || sound.clips.Count <= 0) return null;

                return sound.clips[UnityEngine.Random.Range(0, sound.clips.Count - 1)];
            }

            public static implicit operator AudioClip(SoundReference sound) => Get(sound);
        }
    }
}