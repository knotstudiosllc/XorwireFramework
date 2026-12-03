using System;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace MetaVoiceChat.Input.Mic
{
    public sealed class AndroidMic : IDisposable
    {
        private volatile bool dirty = true;

#if UNITY_ANDROID && !UNITY_EDITOR
        private static volatile bool permissionGranted;
        private static bool permissionRequested;
#endif

        public static bool HasPermission
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                if (!permissionGranted && Permission.HasUserAuthorizedPermission(Permission.Microphone))
                    permissionGranted = true;
                return permissionGranted;
#else
                return true;
#endif
            }
        }

        public static void RequestPermission()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (permissionRequested || HasPermission) return;
            permissionRequested = true;

            var callbacks = new PermissionCallbacks();
            callbacks.PermissionGranted += _ => permissionGranted = true;
            callbacks.PermissionDenied += _ => Debug.LogWarning("Microphone permission denied, voice chat can't send audio.");
            Permission.RequestUserPermission(Permission.Microphone, callbacks);
#endif
        }

        public bool TryConsumeDirty()
        {
            if (!dirty) return false;
            dirty = false;
            return true;
        }

        public static AndroidMic TryCreate()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { return new AndroidMic(); }
            catch (Exception e)
            {
                Debug.LogWarning($"Android Mic unavailable, falling back to unity's mic: {e.Message}");
                return null;
            }
#else
            return null;
#endif
        }

        #if UNITY_ANDROID && !UNITY_EDITOR
        private class Listener : AndroidJavaProxy
        {
            private readonly AndroidMic owner;
            public Listener(AndroidMic owner) : base("com.xorwiregames.audio.MicWatcher$Listener") => this.owner = owner;
            public void onDevicesChanged() => owner.dirty = true;
        }

        private readonly Listener listener;
        private AndroidJavaObject jobject;

        private AndroidMic()
        {
            listener = new Listener(this);
            using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
            jobject = new AndroidJavaObject("com.xorwiregames.audio.MicWatcher", activity, listener);
        }

        public void Dispose()
        {
            if (jobject == null) return;
            jobject.Call("stop");
            jobject.Dispose();
            jobject = null;
        }
        #else
        public void Dispose() { }
        #endif
    }
}