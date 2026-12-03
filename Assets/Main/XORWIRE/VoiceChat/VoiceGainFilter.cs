using MetaVoiceChat.Input;
using UnityEngine;

public class VoiceGainFilter : VcInputFilter
{
    public float gain = 1;

    protected override void Filter(int index, ref float[] samples)
    {
        if(samples != null)
        {
            for(int i = 0; i < samples.Length; i++)
                samples[i] = Mathf.Clamp(samples[i] * gain, -1f, 1f);
        }
    }
}
