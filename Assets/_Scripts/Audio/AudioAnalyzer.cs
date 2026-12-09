using UnityEngine;

public class AudioAnalyzer : MonoBehaviour
{
    private AudioSource audioSource;
    public float[] samples = new float[512];

    [Header("1. Sub-Bass Ayarları (20Hz - 60Hz)")]
    public float subMin = 20f;
    public float subMax = 60f;
    public float subThreshold = 15f;

    [Header("2. Kick / Bas Gövde Ayarları (70Hz - 180Hz)")]
    public float kickMin = 75f;
    public float kickMax = 180f;
    public float kickThreshold = 35f;
    public float kickCooldown = 0.15f;
    [Tooltip("Sahnede eski 110Hz kayıtlı olsa bile 60Hz-110Hz arasındaki ana kick gövdesini de analize dahil eder")]
    public bool includeLowKickBody = true;
    public float lowKickBodyMinHz = 70f;
    private float nextKickTime;

    [Header("3. Hi-Hat Ayarları (7500Hz - 10500Hz)")]
    public float hihatMin = 7500f;
    public float hihatMax = 10500f;
    public float hihatThreshold = 8f;
    public float hihatCooldown = 0.05f;
    private float nextHiHatTime;

    void Start()
    {
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null && MusicManager.Instance != null)
        {
            audioSource = MusicManager.Instance.musicSource;
        }
    }

    void Update()
    {
        if (audioSource == null || !audioSource.isPlaying)
            return;

        audioSource.GetSpectrumData(samples, 0, FFTWindow.BlackmanHarris);

        // --- SUB-BASS ---
        float subPeak = GetFrequencyBandPeak(subMin, subMax) * 100f;
        if (subPeak > subThreshold)
        {
            GameEvents.TriggerSubIntensity(subPeak);
        }
        else
        {
            GameEvents.TriggerSubIntensity(0f);
        }

        // --- KICK (60-110Hz kör noktasını da kapsar) ---
        float effectiveKickMin = includeLowKickBody ? Mathf.Min(kickMin, lowKickBodyMinHz) : kickMin;
        float kickPeak = GetFrequencyBandPeak(effectiveKickMin, kickMax) * 100f;
        if (kickPeak > kickThreshold && Time.time > nextKickTime)
        {
            GameEvents.TriggerKickHit();
            nextKickTime = Time.time + kickCooldown;
        }

        // --- HI-HAT ---
        float hihatPeak = GetFrequencyBandPeak(hihatMin, hihatMax) * 100f;
        if (hihatPeak > hihatThreshold && Time.time > nextHiHatTime)
        {
            GameEvents.TriggerHiHatHit();
            nextHiHatTime = Time.time + hihatCooldown;
        }
    }

    private float GetFrequencyBandPeak(float minHz, float maxHz)
    {
        float nyquist = AudioSettings.outputSampleRate / 2f;

        int minIndex = Mathf.FloorToInt((minHz / nyquist) * samples.Length);
        int maxIndex = Mathf.FloorToInt((maxHz / nyquist) * samples.Length);

        minIndex = Mathf.Clamp(minIndex, 0, samples.Length - 1);
        maxIndex = Mathf.Clamp(maxIndex, 0, samples.Length - 1);

        float peakValue = 0f;
        for (int i = minIndex; i <= maxIndex; i++)
        {
            if (samples[i] > peakValue) peakValue = samples[i];
        }

        return peakValue;
    }
}