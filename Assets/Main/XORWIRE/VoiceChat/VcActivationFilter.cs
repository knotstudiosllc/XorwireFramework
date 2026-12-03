using MetaVoiceChat;
using MetaVoiceChat.Input;

using UnityEngine;

public class VoiceActivationFilter : VcInputFilter
{
    public float voiceActivationThreshold = .25f;
    public float voiceGain = 1;

    protected override void Filter(int index, ref float[] samples)
    {
        if (samples == null || samples.Length == 0)
            return;

        float sum = 0f;
        for (int i = 0; i < samples.Length; i++)
            sum += samples[i] * samples[i];

        float rms = Mathf.Sqrt(sum / samples.Length);
        float amp = Mathf.Clamp01(rms * (voiceGain * 100));
        if (amp < voiceActivationThreshold)
            samples = null;
    }
}
