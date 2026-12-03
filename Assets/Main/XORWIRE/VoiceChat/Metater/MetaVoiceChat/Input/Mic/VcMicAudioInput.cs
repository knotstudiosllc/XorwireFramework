using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace MetaVoiceChat.Input.Mic
{
    public class VcMicAudioInput : VcAudioInput
    {
        public event Action<string> OnActiveDeviceChanged;

        public string ActiveDevice => Mic?.ActiveDevice ?? null;

        public VcMic Mic { get; private set; } = null;

        public bool IsInitialized => Mic != null;

        private WaitForSecondsRealtime waitOneSecond;
        private WaitForSecondsRealtime waitFourSeconds;

        public override void StartLocalPlayer()
        {
            int samplesPerFrame = metaVc.config.samplesPerFrame;

            waitOneSecond = new WaitForSecondsRealtime(1f);
            waitFourSeconds = new WaitForSecondsRealtime(4f);

            Mic = new(this, samplesPerFrame);
            Mic.OnFrameReady += SendAndFilterFrame;
            Mic.OnActiveDeviceChanged += Mic_OnActiveDeviceChanged;

            if (Mic.Devices.Length > 0)
            {
                Mic.StartRecording();
            }

            StartCoroutine(CoReconnect());
        }

        private void OnDestroy()
        {
            if (Mic == null)
                return;

            Mic.OnFrameReady -= SendAndFilterFrame;
            Mic.OnActiveDeviceChanged -= Mic_OnActiveDeviceChanged;
            Mic.Dispose();
            Mic = null;

            StopAllCoroutines();
        }

        private IEnumerator CoReconnect()
        {
            yield return waitOneSecond;

            while (Mic != null)
            {
                while (!ShouldReconnect())
                {
                    yield return null;
                }

                if (Mic == null) yield break;

                Mic.StopRecording();

                yield return null;
                yield return null;

                if (Mic == null) yield break;

                if (Mic.Devices.Length > 0)
                {
                    if (!Mic.StartRecording())
                    {
                        yield return waitFourSeconds;
                    }
                }
                else
                {
                    yield return waitOneSecond;
                }

                yield return null;
                yield return null;
            }
        }

        private void Mic_OnActiveDeviceChanged(string device)
        {
            OnActiveDeviceChanged?.Invoke(device);
        }

        public void SetSelectedDevice(string device)
        {
            Mic?.SetSelectedDevice(device);
        }
        
        private bool ShouldReconnect()
        {
            if (Mic == null) return true;

            var devices = Mic.Devices;
            string active = Mic.ActiveDevice;
            string selected = Mic.SelectedDevice;

            if (!Mic.IsRecording || !IsDeviceInList(devices, active))
            {
                return true;
            }

            if (selected != active && IsDeviceInList(devices, selected))
            {
                return true;
            }

            return false;
        }

        private bool IsDeviceInList(string[] devices, string device)
        {
            if (devices == null || device == null) return false;
            
            for (int i = 0; i < devices.Length; i++)
            {
                if (string.Equals(devices[i], device, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }
    }
}