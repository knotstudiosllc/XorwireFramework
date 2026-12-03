using MetaVoiceChat.Input;
public class PlayerInput : VcInputFilter
{
    [UnityEngine.SerializeField] private PlayerVoice voice;
    protected override void Filter(int index, ref float[] samples)
    {
        if (samples == null) return;

        if (!voice.IsOutput())
            voice.PushSamples(samples);
    }
}