using MetaVoiceChat.Output;
public class PlayerOutput : VcOutputFilter
{
    [UnityEngine.SerializeField] private PlayerVoice voice;
    protected override void Filter(int index, float[] samples, float targetLatency)
    {
        if (samples == null) return;

        if (voice.IsOutput())
            voice.PushSamples(samples);
    }
}