using Xorwire.Network;
using UnityEngine;

public class PlayerVoice : MonoBehaviour
{
    [SerializeField] private float smoothingFactor = 2f;
    [SerializeField] private bool accurateFrequency = false;

    [Space]

    [SerializeField] private XorwireNetPlayer player;

    public float Amplitude => amplitude;
    private float amplitude;

    public float SmoothedAmplitude => smoothedAmplitude;
    private float smoothedAmplitude;

    public float Frequency => frequency;
    private float frequency;

    public float SmoothedFrequency => smoothedFrequency;
    private float smoothedFrequency;

    public void PushSamples(float[] samples)
    {
        amplitude = GetRMS(samples);

        if (amplitude >= 0.1f)
            frequency = accurateFrequency ? GetFrequency_Autocorrelation(samples) : GetFrequency_ZeroCrossing(samples);
    }

    public bool IsOutput() => player.Object != null && player.Object.IsValid && !player.Object.HasStateAuthority;

    public static float GetRMS(float[] samples)
    {
        float sum = 0f;
        for (int i = 0; i < samples.Length; i++)
            sum += samples[i] * samples[i];
        return Mathf.Sqrt(sum / samples.Length);
    }

    public static float GetFrequency_ZeroCrossing(float[] samples)
    {
        int crossings = 0;
        for (int i = 1; i < samples.Length; i++)
            if ((samples[i - 1] >= 0f) != (samples[i] >= 0f))
                crossings++;

        float duration = (float)samples.Length / 48000;
        return crossings / (2f * duration);
    }

    public static float GetFrequency_Autocorrelation(float[] samples, float minHz = 85f, float maxHz = 300f)
    {
        int minLag = Mathf.RoundToInt(48000 / maxHz);
        int maxLag = Mathf.Min(Mathf.RoundToInt(48000 / minHz), samples.Length / 2);

        float power = 0f;
        for (int i = 0; i < samples.Length; i++)
            power += samples[i] * samples[i];

        if (power < 1e-6f) return 0f;

        float bestCorrelation = float.MinValue;
        int bestLag = minLag;

        for (int lag = minLag; lag <= maxLag; lag++)
        {
            float sum = 0f;
            int count = samples.Length - lag;
            for (int i = 0; i < count; i++)
                sum += samples[i] * samples[i + lag];

            float normalised = sum / (power + 1e-6f);
            if (normalised > bestCorrelation)
            {
                bestCorrelation = normalised;
                bestLag = lag;
            }
        }

        return (float)48000 / bestLag;
    }

    private void Update()
    {
        smoothedAmplitude = Mathf.Lerp(amplitude, smoothedAmplitude, Time.deltaTime * smoothingFactor);
        smoothedFrequency = Mathf.Lerp(frequency, smoothedFrequency, Time.deltaTime * smoothingFactor);
    }
}
