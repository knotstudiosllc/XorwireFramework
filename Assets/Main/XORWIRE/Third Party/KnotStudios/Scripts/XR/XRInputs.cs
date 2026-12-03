using System;
using System.Collections.Generic;

using UnityEngine;

namespace KnotStudios.XR
{
    using UnityEngine.XR;

    public static class XRInputs 
    {
        #region Types

        private readonly struct XRInputKey : IEquatable<XRInputKey>
        {
            public readonly XRNode Node;
            public readonly string FeatureName;

            public XRInputKey(XRNode node, string featureName)
            {
                Node = node;
                FeatureName = featureName;
            }

            public bool Equals(XRInputKey other) =>
                Node == other.Node && FeatureName == other.FeatureName;

            public override bool Equals(object obj) =>
                obj is XRInputKey other && Equals(other);

            public override int GetHashCode() =>
                HashCode.Combine((int)Node, FeatureName);
        }

        #endregion

        #region Overrides

        private struct OverrideKey : IEquatable<OverrideKey>
        {
            public XRNode node;
            public string featureName;

            public readonly bool Equals(OverrideKey other) =>
                node == other.node && featureName == other.featureName;

            public override readonly int GetHashCode() =>
                HashCode.Combine((int)node, featureName);
        }

        private static readonly Dictionary<OverrideKey, object> overrides = new();

        public static void SetOverride<T>(XRNode node, InputFeatureUsage<T> feature, T value)
            where T : struct
        {
            var key = new OverrideKey { node = node, featureName = feature.name };

            if (EqualityComparer<T>.Default.Equals(value, default))
                overrides.Remove(key);
            else
                overrides[key] = value;
        }

        public static void ClearOverrides()
        {
            overrides.Clear();
        }

        private static bool TryGetOverride<T>(XRNode node, InputFeatureUsage<T> feature, out T value)
            where T : struct
        {
            var key = new OverrideKey { node = node, featureName = feature.name };

            if (overrides.TryGetValue(key, out var boxed) && boxed is T typed)
            {
                value = typed;
                return true;
            }

            value = default;
            return false;
        }

        #endregion

        #region Subscription

        private static readonly Dictionary<XRInputKey, SubscriptionBase> subscriptions = new();
        private static XRInputService service;

        private abstract class SubscriptionBase
        {
            public abstract bool HasSubscribers { get; }
            public abstract void Tick();
        }

        private sealed class Subscription<T> : SubscriptionBase
        {
            private readonly Func<T> read;
            private readonly Func<T, T, bool> fireCondition;

            private T lastValue;
            private bool initialized;

            private event Action<T> callbacks;
            private int count;

            public Subscription(Func<T> read, Func<T, T, bool> fireCondition)
            {
                this.read = read;
                this.fireCondition = fireCondition;
            }

            public void Add(Action<T> cb)
            {
                callbacks += cb;
                count++;
            }

            public void Remove(Action<T> cb)
            {
                callbacks -= cb;
                count--;
            }

            public override bool HasSubscribers => count > 0;

            public override void Tick()
            {
                T current = read();

                if (initialized && fireCondition(lastValue, current))
                    callbacks?.Invoke(current);

                lastValue = current;
                initialized = true;
            }
        }

        private sealed class XRInputService : MonoBehaviour
        {
            private void Update()
            {
                foreach(var sub in subscriptions.Values)
                    sub.Tick();
            }
        }

        private static void EnsureRunner()
        {
            if (service != null) return;

            GameObject go = new("[XRInputService]");
            UnityEngine.Object.DontDestroyOnLoad(go);
            service = go.AddComponent<XRInputService>();
        }

        private static void DisposeRunner()
        {
            if (service == null) return;

            UnityEngine.Object.Destroy(service.gameObject);
            service = null;
        }

        public static void Subscribe(InputFeatureUsage<bool> feature, bool leftHand, Action<bool> callback) =>
            SubscribeInternal(leftHand, feature.name, () => GetValue(feature, Controller(leftHand)), (last, current) => last != current, callback);
        public static void Subscribe(InputFeatureUsage<float> feature, bool leftHand, Action<float> callback, float delta = 0.01f) =>
            SubscribeInternal(leftHand, feature.name, () => GetValue(feature, Controller(leftHand)), (last, current) => Mathf.Abs(current - last) >= delta, callback);
        public static void Subscribe(InputFeatureUsage<Vector2> feature, bool leftHand, Action<Vector2> callback, float delta = 0.01f) =>
            SubscribeInternal(leftHand, feature.name, () => GetValue(feature, Controller(leftHand)), (last, current) => Vector2.Distance(current, last) >= delta, callback);
        public static void Subscribe(InputFeatureUsage<Vector3> feature, bool leftHand, Action<Vector3> callback, float delta = 0.01f) =>
            SubscribeInternal(leftHand, feature.name, () => GetValue(feature, Controller(leftHand)), (last, current) => Vector3.Distance(current, last) >= delta, callback);

        // for left and right hand subscriptions, to avoid having to subscribe separately for each hand
        public static void Subscribe(InputFeatureUsage<bool> feature, Action<bool, bool> callback)
        {
            Subscribe(feature, true,  v => callback(true, v));
            Subscribe(feature, false, v => callback(false, v));
        }

        public static void Subscribe(InputFeatureUsage<float> feature, Action<bool, float> callback, float delta = 0.01f)
        {
            Subscribe(feature, true,  v => callback(true, v),  delta);
            Subscribe(feature, false, v => callback(false, v), delta);
        }

        public static void Subscribe(InputFeatureUsage<Vector2> feature, Action<bool, Vector2> callback, float delta = 0.01f)
        {
            Subscribe(feature, true,  v => callback(true, v),  delta);
            Subscribe(feature, false, v => callback(false, v), delta);
        }

        private static void SubscribeInternal<T>(bool leftHand, string featureName, Func<T> reader, Func<T, T, bool> fireCondition, Action<T> callback) where T : struct
        {
            XRNode node = Controller(leftHand);
            var key = new XRInputKey(node, featureName);

            if (!subscriptions.TryGetValue(key, out var baseSub))
            {
                var sub = new Subscription<T>(reader, fireCondition);
                subscriptions[key] = sub;
                baseSub = sub;
            }

            ((Subscription<T>)baseSub).Add(callback);
            EnsureRunner();
        }

        public static void Unsubscribe<T>(InputFeatureUsage<T> feature, bool leftHand, Action<T> callback) where T : struct
        {
            XRNode node = Controller(leftHand);
            var key = new XRInputKey(node, feature.name);

            if (!subscriptions.TryGetValue(key, out var baseSub))
                return;

            var sub = (Subscription<T>)baseSub;
            sub.Remove(callback);

            if (!sub.HasSubscribers)
                subscriptions.Remove(key);

            if (subscriptions.Count == 0)
                DisposeRunner();
        }
        
        // get a load of this guy ↓ - knot
        // i dont know knot i tried i fucking hate coding like this because ITS SO STUPID LIKE NONE OF THIS MAKES SENSE TO ME ALL OF THIS IS HEIROGLYPHS TO ME BROOOO THIS STUPID CODING LANGUAGE WHY DID I CHOOSE THIS AS MY ONLY HOBBY DUDE C# IS ACTUALLY THE WORST CODING LANGUAGE INVENTED nvm actually i think that its Lua because they fr just be typing shi and it works :sob:
        public static void Unsubscribe<T>(InputFeatureUsage<T> feature, Action<bool, T> callback) where T : struct
        {
            Unsubscribe(feature, true,  v => callback(true, v));
            Unsubscribe(feature, false, v => callback(false, v));
        }
        public static void Unsubscribe(InputFeatureUsage<bool> feature, Action<bool, bool> callback)
        {
            Unsubscribe(feature, true,  v => callback(true, v));
            Unsubscribe(feature, false, v => callback(false, v));
        }

        #endregion

        private static readonly Dictionary<XRNode, InputDevice> nodeMap = new();
        private static XRNode Controller(bool leftHand) => leftHand ? XRNode.LeftHand : XRNode.RightHand;
        
        public static bool TriggerDown(bool leftHand, float threshold = 0.5f) => GetValue(CommonUsages.trigger, Controller(leftHand)) >= threshold;
        public static bool GripDown(bool leftHand, float threshold = 0.5f) => GetValue(CommonUsages.grip, Controller(leftHand)) >= threshold;
        
        public static float TriggerValue(bool leftHand) => GetValue(CommonUsages.trigger, Controller(leftHand));
        public static float GripValue(bool leftHand) => GetValue(CommonUsages.grip, Controller(leftHand));

        public static bool TriggerTouch(bool leftHand) => GetValue(CommonUsages.triggerButton, Controller(leftHand));
        public static bool GripTouch(bool leftHand) => GetValue(CommonUsages.gripButton, Controller(leftHand)); 

        public static bool PrimaryDown(bool leftHand) => GetValue(CommonUsages.primaryButton, Controller(leftHand));
        public static bool SecondaryDown(bool leftHand) => GetValue(CommonUsages.secondaryButton, Controller(leftHand));
        public static bool PrimaryTouch(bool leftHand) => GetValue(CommonUsages.primaryTouch, Controller(leftHand));
        public static bool SecondaryTouch(bool leftHand) => GetValue(CommonUsages.secondaryTouch, Controller(leftHand));

        public static Vector2 ThumbstickValue(bool leftHand) => GetValue(CommonUsages.primary2DAxis, Controller(leftHand));
        public static bool ThumbstickDown(bool leftHand) => GetValue(CommonUsages.primary2DAxisClick, Controller(leftHand));
        public static bool ThumbstickTouch(bool leftHand) => GetValue(CommonUsages.primary2DAxisTouch, Controller(leftHand));

        public static bool MenuButton(bool leftHand) => GetValue(CommonUsages.menuButton, Controller(leftHand));

        public static Vector3 HandPosition(bool leftHand) => GetValue(CommonUsages.devicePosition, Controller(leftHand));
        public static Quaternion HandRotation(bool leftHand) => GetValue(CommonUsages.deviceRotation, Controller(leftHand));
        public static Vector3 HandAcceleration(bool leftHand) => GetValue(CommonUsages.deviceAcceleration, Controller(leftHand));
        public static Vector3 HandVelocity(bool leftHand) => GetValue(CommonUsages.deviceVelocity, Controller(leftHand));
        public static Vector3 HandAngularVelocity(bool leftHand) => GetValue(CommonUsages.deviceAngularVelocity, Controller(leftHand));
        public static Vector3 HandAngularAcceleration(bool leftHand) => GetValue(CommonUsages.deviceAngularAcceleration, Controller(leftHand));

        public static bool IsTracked(bool leftHand) => GetValue(CommonUsages.isTracked, Controller(leftHand));
        public static float BatteryLevel(bool leftHand) => GetValue(CommonUsages.batteryLevel, Controller(leftHand));
        public static InputTrackingState TrackingState(bool leftHand) => GetValue(CommonUsages.trackingState, Controller(leftHand));

        public static void VibrateController(bool leftHand, float amplitude, float duration) => TriggerVibro(amplitude, duration, Controller(leftHand));

        #region Value Types

        /// <summary>
        /// Gets a float value from an xr device.
        /// </summary>
        /// <param name="feature">The feature you want to read.</param>
        /// <param name="node">The node you want to read from.</param>
        /// <returns>The feature's value. If value or feature is invalid, it will return the default value (0.0f).</returns>
        public static float GetValue(InputFeatureUsage<float> feature, XRNode node)
        {
            if (TryGetOverride(node, feature, out float overrideValue))
                return overrideValue;

            if (!TryGetDevice(node, out var device))
                return default;

            return device.TryGetFeatureValue(feature, out var value) ? value : default;
        }

        /// <summary>
        /// Gets a boolean value from an xr device.
        /// </summary>
        /// <param name="feature">The feature you want to read.</param>
        /// <param name="node">The node you want to read from.</param>
        /// <returns>The feature's value. If value or feature is invalid, it will return the default value (false).</returns>
        public static bool GetValue(InputFeatureUsage<bool> feature, XRNode node)
        {
            if (TryGetOverride(node, feature, out bool overrideValue))
                return overrideValue;

            if(!TryGetDevice(node, out var device))
                return default;

            return device.TryGetFeatureValue(feature, out var value) && value;
        }

        /// <summary>
        /// Gets a Vector2 value from an xr device.
        /// </summary>
        /// <param name="feature">The feature you want to read.</param>
        /// <param name="node">The node you want to read from.</param>
        /// <returns>The feature's value. If value or feature is invalid, it will return the default value (0, 0).</returns>
        public static Vector2 GetValue(InputFeatureUsage<Vector2> feature, XRNode node)
        {
            if (TryGetOverride(node, feature, out Vector2 overrideValue))
                return overrideValue;

            if(!TryGetDevice(node, out var device))
                return default;

            return device.TryGetFeatureValue(feature, out var value) ? value : default;
        }

        /// <summary>
        /// Gets a Vector3 value from an xr device.
        /// </summary>
        /// <param name="feature">The feature you want to read.</param>
        /// <param name="node">The node you want to read from.</param>
        /// <returns>The feature's value. If value or feature is invalid, it will return the default value (0, 0, 0).</returns>
        public static Vector3 GetValue(InputFeatureUsage<Vector3> feature, XRNode node)
        {
            if (TryGetOverride(node, feature, out Vector3 overrideValue))
                return overrideValue;

            if(!TryGetDevice(node, out var device))
                return default;

            return device.TryGetFeatureValue(feature, out var value) ? value : default;
        }

        /// <summary>
        /// Gets a Quaternion value from an xr device.
        /// </summary>
        /// <param name="feature">The feature you want to read.</param>
        /// <param name="node">The node you want to read from.</param>
        /// <returns>The feature's value. If value or feature is invalid, it will return the default value (0, 0, 0, 1).</returns>
        public static Quaternion GetValue(InputFeatureUsage<Quaternion> feature, XRNode node)
        {
            if (TryGetOverride(node, feature, out Quaternion overrideValue))
                return overrideValue;

            if(!TryGetDevice(node, out var device))
                return default;

            return device.TryGetFeatureValue(feature, out var value) ? value : default;
        }

        /// <summary>
        /// Gets a Tracking State value from an xr device.
        /// </summary>
        /// <param name="feature">The feature you want to read.</param>
        /// <param name="node">The node you want to read from.</param>
        /// <returns>The feature's value. If value or feature is invalid, it will return the default value (None = 0u).</returns>
        public static InputTrackingState GetValue(InputFeatureUsage<InputTrackingState> feature, XRNode node)
        {
            if (TryGetOverride(node, feature, out InputTrackingState overrideValue))
                return overrideValue;
                
            if(!TryGetDevice(node, out var device))
                return default;

            return device.TryGetFeatureValue(feature, out var value) ? value : default;
        }

        public static void TriggerVibro(float amplitude, float duration, XRNode node)
        {
            if(!TryGetDevice(node, out var device))
                return;

            if(device.TryGetHapticCapabilities(out var capabilities) && capabilities.supportsImpulse)
            {
                uint channel = 0;
                device.SendHapticImpulse(channel, amplitude, duration);
            }
        }

        #endregion

        #region Input

        public static bool TryGetDevice(XRNode node, out InputDevice device)
        {
            if (nodeMap.TryGetValue(node, out device) && device.isValid)
                return true;

            device = CacheInputDevice(node);
            return device.isValid;
        }

        static bool alreadyWarned = false;
        public static InputDevice CacheInputDevice(XRNode node)
        {
            InputDevice nodeDevice = InputDevices.GetDeviceAtXRNode(node);

            if (!nodeDevice.isValid && !alreadyWarned)
            {
                Debug.LogWarning("<color=lightblue>[XRInputs]</color> No device found at given XRNode!");
                alreadyWarned = true;
                return nodeDevice;
            }

            nodeMap[node] = nodeDevice;
            return nodeDevice;
        }

        #endregion
    }
}