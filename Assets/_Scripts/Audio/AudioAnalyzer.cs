using UnityEngine;

/// <summary>
/// Otomatik Kazançlı Spektral Akı (Spectral Flux) + Şarkı Tepe Yüzdesi Eşiği (%70 Peak Ratio Gate)
/// kullanan gerçek zamanlı müzik analizörü.
/// Yalnızca hem ani sıçrama (transient/darbe) yapan HEM DE şarkının o frekans bandındaki
/// en yüksek vuruş noktasının %70 ve üzerine çıkan güçlü Kick, Snare ve Hi-Hat darbelerini tetikler;
/// böylece normal melodi notalarını ve arka plan armonilerini otomatik olarak eler.
/// </summary>
public class AudioAnalyzer : MonoBehaviour
{
    public static AudioAnalyzer Instance { get; private set; }

    private class AdaptiveBandTracker
    {
        public float fluxMean;
        public float fluxDeviation;
        public float songReferencePeak = 0.015f;
        public float smoothedActivity01;
        public float nextAllowedHitTime;

        public void Reset()
        {
            fluxMean = 0f;
            fluxDeviation = 0f;
            songReferencePeak = 0.015f;
            smoothedActivity01 = 0f;
            nextAllowedHitTime = 0f;
        }
    }

    private const int SpectrumSize = 1024;
    [System.NonSerialized] private readonly float[] currentSpectrum = new float[SpectrumSize];
    [System.NonSerialized] private readonly float[] prevCompressedSpectrum = new float[SpectrumSize];

    [HideInInspector] public float[] samples = new float[64];

    [Header("1. Sub-Bass & Kick / Bas Bandı (20Hz - 175Hz)")]
    public float subMin = 20f;
    public float subMax = 65f;
    public float kickMin = 60f;
    public float kickMax = 175f;
    [Tooltip("Şarkının bu banttaki en yüksek vuruşunun en az yüzde kaçına ulaşan ani darbelerin sayılacağı (0.70 = %70 ve üstü)")]
    [Range(0.30f, 0.95f)] public float kickPeakRatioThreshold = 0.70f;
    [Range(0.6f, 2.5f)] public float kickFluxSensitivity = 1.25f;
    public float kickCooldown = 0.14f;

    [Header("2. Snare / Mid Gövde Bandı (240Hz - 2600Hz)")]
    public float midMin = 240f;
    public float midMax = 2600f;
    [Tooltip("Normal melodi vuruşlarını elemek için yalnızca tepe noktasının %70 ve üstündeki güçlü Snare/Mid darbelerini alır")]
    [Range(0.30f, 0.95f)] public float midPeakRatioThreshold = 0.70f;
    [Range(0.6f, 2.5f)] public float midFluxSensitivity = 1.25f;
    public float midCooldown = 0.15f;

    [Header("3. Hi-Hat / Tiz Perküsyon Bandı (3600Hz - 14000Hz)")]
    public float hihatMin = 3600f;
    public float hihatMax = 14000f;
    [Tooltip("Tiz melodi harmoniklerini elemek için yalnızca tepe noktasının %70 ve üstündeki belirgin Hi-Hat vuruşlarını alır")]
    [Range(0.30f, 0.95f)] public float hihatPeakRatioThreshold = 0.70f;
    [Range(0.5f, 2.2f)] public float hihatFluxSensitivity = 1.05f;
    public float hihatCooldown = 0.065f;

    [Header("Şarkı Tepe Hafızası ve Sessizlik Koruması")]
    [Tooltip("Tepe referansının saniyedeki çok yavaş gevşeme oranı. Düşük değer sayesinde davul sustuğunda tepe noktası melodi seviyesine çökmez.")]
    [Range(0.005f, 0.15f)] public float peakMemoryDecayRate = 0.025f;
    public float bassNoiseGate = 0.0025f;
    public float midNoiseGate = 0.0014f;
    public float trebleNoiseGate = 0.00045f;

    public float BassActivity01 => kickTracker.smoothedActivity01;
    public float MidActivity01 => midTracker.smoothedActivity01;
    public float TrebleActivity01 => hihatTracker.smoothedActivity01;

    private AudioSource audioSource;
    private AudioClip lastAnalyzedClip;

    private readonly AdaptiveBandTracker subTracker = new AdaptiveBandTracker();
    private readonly AdaptiveBandTracker kickTracker = new AdaptiveBandTracker();
    private readonly AdaptiveBandTracker midTracker = new AdaptiveBandTracker();
    private readonly AdaptiveBandTracker hihatTracker = new AdaptiveBandTracker();

    void Awake()
    {
        Instance = this;
        EnforceHealthyFrequencyRanges();
    }

    void Start()
    {
        GameEvents.ResetSnareMidBeatCount();
        ResolveAudioSource();
        ResetAllTrackers();
    }

    private void EnforceHealthyFrequencyRanges()
    {
        if (kickMin > 80f) kickMin = 60f;
        if (kickMax < 160f) kickMax = 175f;

        if (midMin < 180f || midMin > 400f) midMin = 240f;
        if (midMax < 1800f) midMax = 2600f;

        if (hihatMin > 4500f || hihatMin < 2500f) hihatMin = 3600f;
        if (hihatMax < 11000f) hihatMax = 14000f;

        if (hihatCooldown < 0.04f || hihatCooldown > 0.11f) hihatCooldown = 0.065f;
        if (midCooldown < 0.08f || midCooldown > 0.25f) midCooldown = 0.15f;
        if (kickCooldown < 0.08f || kickCooldown > 0.25f) kickCooldown = 0.14f;

        if (kickPeakRatioThreshold <= 0.01f) kickPeakRatioThreshold = 0.70f;
        if (midPeakRatioThreshold <= 0.01f) midPeakRatioThreshold = 0.70f;
        if (hihatPeakRatioThreshold <= 0.01f) hihatPeakRatioThreshold = 0.70f;
        if (peakMemoryDecayRate <= 0.001f) peakMemoryDecayRate = 0.025f;
    }

    private void ResolveAudioSource()
    {
        if (MusicManager.Instance != null && MusicManager.Instance.musicSource != null)
        {
            audioSource = MusicManager.Instance.musicSource;
        }
        else if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }
    }

    public void ResetAllTrackers()
    {
        System.Array.Clear(prevCompressedSpectrum, 0, SpectrumSize);
        subTracker.Reset();
        kickTracker.Reset();
        midTracker.Reset();
        hihatTracker.Reset();
    }

    void Update()
    {
        if (audioSource == null)
        {
            ResolveAudioSource();
        }

        if (audioSource == null || !audioSource.isPlaying)
        {
            GameEvents.TriggerSubIntensity(0f);
            GameEvents.TriggerBandActivity(0f, 0f, 0f);
            return;
        }

        if (audioSource.clip != lastAnalyzedClip)
        {
            lastAnalyzedClip = audioSource.clip;
            ResetAllTrackers();
        }

        audioSource.GetSpectrumData(currentSpectrum, 0, FFTWindow.BlackmanHarris);

        float dt = Mathf.Max(0.001f, Time.unscaledDeltaTime);

        // 1. SUB-BASS
        EvaluateBand(subMin, subMax, bassNoiseGate, 0.70f, 1.3f, 0.2f, dt, subTracker, out _);
        float subOut = subTracker.smoothedActivity01 >= 0.65f ? (subTracker.smoothedActivity01 * 75f) : 0f;
        GameEvents.TriggerSubIntensity(subOut);

        // 2. KICK / BASS (%70+ Tepe Oranı + Ani Sıçrama)
        EvaluateBand(kickMin, kickMax, bassNoiseGate, kickPeakRatioThreshold, kickFluxSensitivity, kickCooldown, dt, kickTracker, out bool kickHit);
        if (kickHit)
        {
            GameEvents.TriggerKickHit();
        }

        // 3. SNARE / MID (%70+ Tepe Oranı + Ani Sıçrama -> Normal melodi vuruşlarını eler)
        EvaluateBand(midMin, midMax, midNoiseGate, midPeakRatioThreshold, midFluxSensitivity, midCooldown, dt, midTracker, out bool midHit);
        if (midHit)
        {
            GameEvents.TriggerSnareMidHit();
        }

        // 4. HI-HAT / TREBLE (%70+ Tepe Oranı + Ani Sıçrama -> Tiz melodi yansımalarını eler, seri hi-hat'leri yakalar)
        EvaluateBand(hihatMin, hihatMax, trebleNoiseGate, hihatPeakRatioThreshold, hihatFluxSensitivity, hihatCooldown, dt, hihatTracker, out bool hihatHit);
        if (hihatHit)
        {
            GameEvents.TriggerHiHatHit();
        }

        for (int i = 0; i < SpectrumSize; i++)
        {
            prevCompressedSpectrum[i] = Mathf.Sqrt(Mathf.Max(0f, currentSpectrum[i]));
        }

        GameEvents.TriggerBandActivity(
            kickTracker.smoothedActivity01,
            midTracker.smoothedActivity01,
            hihatTracker.smoothedActivity01
        );
    }

    private void EvaluateBand(
        float minHz,
        float maxHz,
        float absoluteNoiseFloor,
        float minPeakRatioThreshold,
        float fluxSensitivity,
        float hitCooldown,
        float dt,
        AdaptiveBandTracker tracker,
        out bool onsetTriggered)
    {
        onsetTriggered = false;

        float nyquist = AudioSettings.outputSampleRate * 0.5f;
        if (nyquist <= 100f) nyquist = 22050f;

        int minIdx = Mathf.Clamp(Mathf.FloorToInt((minHz / nyquist) * SpectrumSize), 1, SpectrumSize - 1);
        int maxIdx = Mathf.Clamp(Mathf.CeilToInt((maxHz / nyquist) * SpectrumSize), minIdx, SpectrumSize - 1);
        int binCount = (maxIdx - minIdx) + 1;

        float compressedSum = 0f;
        float compressedPeak = 0f;
        float positiveFluxSum = 0f;

        for (int i = minIdx; i <= maxIdx; i++)
        {
            float comp = Mathf.Sqrt(Mathf.Max(0f, currentSpectrum[i]));
            compressedSum += comp;
            if (comp > compressedPeak) compressedPeak = comp;

            float diff = comp - prevCompressedSpectrum[i];
            if (diff > 0f)
            {
                positiveFluxSum += diff;
            }
        }

        // Vuruş tepe enerjisi ağırlıklı ölçüm (perküsif transient'ler tepe bin'lerde parlar)
        float bandEnergy = ((compressedSum / binCount) * 0.45f) + (compressedPeak * 0.55f);
        float rawFlux = positiveFluxSum / binCount;

        // 1. Uzun Hafızalı Şarkı Tepe Referansı (Song Peak Memory):
        // Yeni güçlü bir davul vuruşu geldiğinde tepeyi hemen yukarı taşır;
        // davul sustuğunda ise çok yavaş gevşer ki tepe noktası melodi seviyesine inip melodiyi %100 sanmasın!
        float slowDecay = Mathf.Exp(-dt * peakMemoryDecayRate);
        tracker.songReferencePeak = Mathf.Max(absoluteNoiseFloor * 3.0f, tracker.songReferencePeak * slowDecay);
        if (bandEnergy > tracker.songReferencePeak)
        {
            tracker.songReferencePeak = Mathf.Lerp(tracker.songReferencePeak, bandEnergy, 0.80f);
        }

        bool aboveSilenceGate = bandEnergy > absoluteNoiseFloor;
        float currentPeakRatio01 = aboveSilenceGate
            ? Mathf.Clamp01(bandEnergy / Mathf.Max(0.0001f, tracker.songReferencePeak))
            : 0f;

        float smoothRate = currentPeakRatio01 > tracker.smoothedActivity01 ? 22f : 8f;
        tracker.smoothedActivity01 = Mathf.Lerp(tracker.smoothedActivity01, currentPeakRatio01, 1f - Mathf.Exp(-dt * smoothRate));

        // 2. Ani Sıçrama (Spectral Flux) + %70 Tepe Oranı Kapısı:
        // Hem yerel ortalamanın üstünde ani bir vuruş sıçraması olmalı,
        // HEM DE bu vuruş şarkının o banttaki en yüksek vuruş noktasının %70 ve üzerine (minPeakRatioThreshold) çıkmalı!
        float adaptAlpha = 1f - Mathf.Exp(-dt * 5.5f);
        float absDiffFromMean = Mathf.Abs(rawFlux - tracker.fluxMean);
        float adaptiveFluxGate = tracker.fluxMean + (fluxSensitivity * tracker.fluxDeviation) + (absoluteNoiseFloor * 0.20f);

        if (aboveSilenceGate &&
            currentPeakRatio01 >= minPeakRatioThreshold &&
            rawFlux > adaptiveFluxGate &&
            Time.time >= tracker.nextAllowedHitTime)
        {
            onsetTriggered = true;
            tracker.nextAllowedHitTime = Time.time + hitCooldown;
        }

        float clampedFluxForStats = Mathf.Min(rawFlux, tracker.fluxMean + (tracker.fluxDeviation * 3.5f) + 0.05f);
        tracker.fluxMean = Mathf.Lerp(tracker.fluxMean, clampedFluxForStats, adaptAlpha);
        tracker.fluxDeviation = Mathf.Lerp(tracker.fluxDeviation, absDiffFromMean, adaptAlpha);
    }
}
