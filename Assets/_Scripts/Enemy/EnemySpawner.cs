using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public enum SpawnTriggerType
{
    MidSnare = 0,     // Default & Patern Atıcı (Pulse/Turret): Snare / Mid frekans enerjisi ve vuruşlarıyla doğar
    TrebleHiHat = 1,  // Küçük sürü (Swarmer): Hi-Hat / Tiz vuruş serileri ve tiz yoğunluğuyla doğar
    Bass = 2          // Ağır hücumcu (Charger): Kick / Sub-Bass vuruşları ve bas enerjisiyle doğar
}

[System.Serializable]
public class EnemySpawnOption
{
    public string name;
    public GameObject prefab;
    public SpawnTriggerType triggerType = SpawnTriggerType.MidSnare;

    [Range(1, 100)]
    [Tooltip("Aynı tetikleyici grubunda birden fazla düşman tipi aynı anda hazırsa seçilme ağırlığı")]
    public int spawnWeight = 50;

    [Header("Toplu Doğma (Sürü) Miktarı")]
    [Min(1)] public int minGroupCount = 1;
    [Min(1)] public int maxGroupCount = 1;

    [Header("Ritim Şarjı ve Sınırlar")]
    [Tooltip("Arka arkaya doğuşlar arasındaki minimum nefes payı (sn)")]
    [Min(0f)] public float spawnCooldown = 1.8f;

    [Tooltip("Şarj kovasını doldurmak için gereken temel vuruş sayısı")]
    [Min(1)] public int beatsRequired = 4;

    [Tooltip("Sahnede aynı anda bulunabilecek maksimum aktif düşman sayısı (0 = sınırsız)")]
    [Min(0)] public int maxActiveCount = 6;

    [HideInInspector] public bool triggerInitialized;

    [System.NonSerialized] public float nextAllowedSpawnTime;
    [System.NonSerialized] public float spawnCharge;
    [System.NonSerialized] public int currentBeatCount;
    [System.NonSerialized] public List<GameObject> activeInstances = new List<GameObject>();

    public void CleanupActiveList()
    {
        if (activeInstances == null)
        {
            activeInstances = new List<GameObject>();
            return;
        }

        for (int i = activeInstances.Count - 1; i >= 0; i--)
        {
            if (activeInstances[i] == null)
            {
                activeInstances.RemoveAt(i);
            }
        }
    }

    public bool HasCapacityForGroup(int dynamicMaxOverride = -1)
    {
        int cap = dynamicMaxOverride >= 0 ? dynamicMaxOverride : maxActiveCount;
        if (cap <= 0) return true;
        CleanupActiveList();
        return activeInstances.Count < cap;
    }

    public bool IsOffCooldown()
    {
        return Time.time >= nextAllowedSpawnTime;
    }
}

/// <summary>
/// Hibrit Ritim Şarj Kovası (Onset + Groove Streak + Canlı Bant Enerjisi) tabanlı düşman üretici.
/// Cooldown sırasında gelen vuruşları çöpe atmaz, şarj kovasında biriktirir; arka arkaya seri
/// hi-hat / snare / kick sekanslarında Groove çarpanıyla müzikle orantılı yoğunluk üretir.
/// </summary>
public class EnemySpawner : MonoBehaviour
{
    [Header("Çoklu Düşman Listesi (Tümü Müzik Enerjisi & Onset Bağlantılı)")]
    public List<EnemySpawnOption> enemyTypes = new List<EnemySpawnOption>();

    [Header("Konum ve Sürü Yayılım Ayarları")]
    public float spawnOffset = 2f;
    public float groupSpreadRadius = 1.5f;
    [Tooltip("Arena duvarlarının dışına düşman doğmasını önlemek için sınırdan bırakılacak iç pay")]
    public float arenaWallMargin = 1.5f;

    [Header("Son 30 Saniye Spawn Kesme Ayarı")]
    [Tooltip("Arena müziğinin bitimine bu kadar saniye kaldığında yeni düşman doğması tamamen kesilir")]
    public float stopSpawningRemainingSeconds = 30f;

    [Header("4 Evreli Şarkı İlerleme ve Spawn Çarpanları (%0 -> %100)")]
    public bool scaleFftWithMusicProgression = true;

    [Tooltip("Evre 1 -> Evre 2 geçiş oranı (%14: Kısa ısınma sonrası Swarmer 0.7x ile açılır)")]
    [Range(0.05f, 0.35f)] public float phase2UnlockProgress = 0.14f;

    [Tooltip("Evre 2 -> Evre 3 geçiş oranı (%40: Charger ve 4. düşman Pulse/Turret açılır)")]
    [Range(0.20f, 0.65f)] public float phase3UnlockProgress = 0.40f;

    [Tooltip("Evre 3 -> Evre 4 (Zirve) geçiş oranı (%72: Tüm çarpanlar 1.2x - 1.4x olur)")]
    [Range(0.50f, 0.92f)] public float phase4PeakProgress = 0.72f;

    public float phase2SwarmerStartMultiplier = 0.70f;
    public float phase4MinMultiplier = 1.20f;
    public float phase4MaxMultiplier = 1.40f;

    [Header("Seri Vuruş (Groove) & Tepe Enerji Desteği")]
    [Tooltip("Arka arkaya seri hi-hat/snare/kick vurduğunda şarj dolumunun ne kadar hızlanacağı (1.85 = +%85 daha seri spawn)")]
    [Range(1.0f, 2.5f)] public float maxStreakGrooveMultiplier = 1.85f;
    [Tooltip("Yalnızca bant enerjisi %70 tepe eşiğini aştığında (çok yoğun davul/drop anlarında) eklenecek hafif destek şarjı")]
    [Range(0f, 0.4f)] public float continuousEnergyChargePerSec = 0.10f;

    [Header("Düşman Can Çarpanı Eğrisi (1.0x -> 1.2x -> 1.35x)")]
    public float startEnemyHealthMultiplier = 1.0f;
    public float midEnemyHealthMultiplier = 1.2f;
    public float endEnemyHealthMultiplier = 1.35f;

    [Header("Single Player (1 Oyuncu) vs Co-op (2 Oyuncu) Ayarları")]
    [Tooltip("Tek oyuncuda Default (Mid/Snare)")]
    public int soloDefaultBeatsRequired = 6;
    public float soloDefaultBaseCooldown = 2.4f;
    public int soloDefaultMaxActive = 4;

    [Tooltip("Tek oyuncuda Pulse/Turret (Mid/Snare - 4. Düşman)")]
    public int soloPulseBeatsRequired = 10;
    public float soloPulseBaseCooldown = 5.8f;
    public int soloPulseMaxActive = 1;
    public int soloPulseBaseHealth = 50;
    public int coopPulseBaseHealth = 60;

    [Tooltip("Tek oyuncuda Swarmer (Hi-Hat): 3'lü çevik gruplar halinde arka arkaya akabilmesi için tavan 10")]
    public int soloSwarmerBeatsRequired = 5;
    public float soloSwarmerBaseCooldown = 1.35f;
    public int soloSwarmerMaxActive = 10;

    [Tooltip("Tek oyuncuda Ağır/Charger (Bass)")]
    public int soloChargerBeatsRequired = 12;
    public float soloChargerBaseCooldown = 8.5f;
    public int soloChargerMaxActive = 1;
    public int soloChargerBaseHealth = 90;
    public int coopChargerBaseHealth = 115;

    [Header("Sub-Bass ve Debounce Ayarları")]
    public float subBassTriggerThreshold = 20f;
    public float sustainedSubBassPulseInterval = 0.45f;
    public float bassBeatDebounce = 0.16f;
    public float midBeatDebounce = 0.12f;
    public float trebleBeatDebounce = 0.06f;

    private float nextBassBeatAllowedTime;
    private float nextMidBeatAllowedTime;
    private float nextTrebleBeatAllowedTime;
    private float nextSustainedSubPulseTime;
    private bool wasSubBassAboveThreshold;
    private Camera mainCam;

    private float liveBassActivity01;
    private float liveMidActivity01;
    private float liveTrebleActivity01;

    private readonly Queue<float> recentMidHits = new Queue<float>();
    private readonly Queue<float> recentTrebleHits = new Queue<float>();
    private readonly Queue<float> recentBassHits = new Queue<float>();

    private readonly List<int> validSpawnEdges = new List<int>(4);
    private readonly List<EnemySpawnOption> readyBuffer = new List<EnemySpawnOption>();

    public int CurrentArenaPhase { get; private set; } = 1;
    public float CurrentFftSpawnRateMultiplier { get; private set; } = 1f;
    public float CurrentEnemyHealthMultiplier { get; private set; } = 1f;

    void OnValidate()
    {
        AutoConfigureOptions();
    }

    void Awake()
    {
        AutoConfigureOptions();
        EnforceBalancedOptionDefaults();
        ResetRuntimeCounters();
    }

    void OnEnable()
    {
        GameEvents.OnSnareMidHit += HandleMidSnareBeat;
        GameEvents.OnHiHatHit += HandleTrebleBeat;
        GameEvents.OnKickHit += HandleKickBassBeat;
        GameEvents.OnSubIntensity += HandleSubBassIntensity;
        GameEvents.OnBandActivity += HandleBandActivity;
    }

    void OnDisable()
    {
        GameEvents.OnSnareMidHit -= HandleMidSnareBeat;
        GameEvents.OnHiHatHit -= HandleTrebleBeat;
        GameEvents.OnKickHit -= HandleKickBassBeat;
        GameEvents.OnSubIntensity -= HandleSubBassIntensity;
        GameEvents.OnBandActivity -= HandleBandActivity;
    }

    void Start()
    {
        mainCam = Camera.main;
        CollectibleManager.EnsureInstance();
    }

    void Update()
    {
        if (!IsSpawningAllowed() || enemyTypes == null || enemyTypes.Count == 0)
            return;

        float trackProgress = GetCurrentTrackProgress01();
        float dt = Time.deltaTime;

        // 1. Yoğun şarkı kısımlarında aktif frekans bantlarının sürekli enerjisi şarj kovalarını besler
        // (İlgili frekans gerçekten sustuğunda activity01 = 0 olduğu için hiçbir şarj eklenmez)
        if (continuousEnergyChargePerSec > 0f)
        {
            for (int i = 0; i < enemyTypes.Count; i++)
            {
                EnemySpawnOption opt = enemyTypes[i];
                if (opt == null || opt.prefab == null) continue;

                float phaseMult = EvaluatePhaseSpawnMultiplier(opt, trackProgress);
                if (phaseMult <= 0.001f)
                {
                    opt.spawnCharge = 0f;
                    continue;
                }

                float bandAct = GetChannelActivity01(opt.triggerType);
                // Normal melodi (%30-%65) sırasında kendi kendine şarj dolmasın; yalnızca %72+ tepe yoğunluğunda destek versin
                if (bandAct >= 0.72f)
                {
                    float energyFlow = ((bandAct - 0.72f) / 0.28f) * continuousEnergyChargePerSec * phaseMult * dt;
                    opt.spawnCharge = Mathf.Min(1.35f, opt.spawnCharge + energyFlow);
                }
            }
        }

        // 2. Şarjı dolmuş (>= 1.0) ve kısa nefes süresi (cooldown) bitmiş düşmanları hemen sahaya sür
        TryFlushReadyOptions(SpawnTriggerType.MidSnare, trackProgress);
        TryFlushReadyOptions(SpawnTriggerType.TrebleHiHat, trackProgress);
        TryFlushReadyOptions(SpawnTriggerType.Bass, trackProgress);
    }

    private void HandleBandActivity(float bass01, float mid01, float treble01)
    {
        liveBassActivity01 = bass01;
        liveMidActivity01 = mid01;
        liveTrebleActivity01 = treble01;
    }

    private float GetChannelActivity01(SpawnTriggerType type)
    {
        switch (type)
        {
            case SpawnTriggerType.TrebleHiHat: return liveTrebleActivity01;
            case SpawnTriggerType.Bass:        return liveBassActivity01;
            default:                           return liveMidActivity01;
        }
    }

    private bool IsSpawningAllowed()
    {
        if (GameManager.Instance == null || GameManager.Instance.currentState != GameManager.GameState.Playing)
            return false;

        // Arena müziğinin son 30 saniyesinde düşman spawnı tamamen kesilir
        if (MusicManager.Instance != null && MusicManager.Instance.IsWatchingArenaTrack)
        {
            if (MusicManager.Instance.TrackProgress01 > 0.05f &&
                MusicManager.Instance.GetRemainingArenaSeconds() <= stopSpawningRemainingSeconds)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsPulseTurret(EnemySpawnOption option)
    {
        return option != null && option.prefab != null && option.prefab.GetComponent<PulseTurretAI>() != null;
    }

    private void AutoConfigureOptions()
    {
        if (enemyTypes == null) return;

        foreach (EnemySpawnOption option in enemyTypes)
        {
            if (option == null || option.prefab == null)
                continue;

            if (option.prefab.GetComponent<SwarmerAI>() != null)
            {
                option.triggerType = SpawnTriggerType.TrebleHiHat;
                if (!option.triggerInitialized)
                {
                    option.minGroupCount = 3;
                    option.maxGroupCount = 4;
                    option.spawnCooldown = 0.95f;
                    option.beatsRequired = 4;
                    option.maxActiveCount = 15;
                    option.triggerInitialized = true;
                }
            }
            else if (option.prefab.GetComponent<ChargerAI>() != null)
            {
                option.triggerType = SpawnTriggerType.Bass;
                if (!option.triggerInitialized)
                {
                    option.minGroupCount = 1;
                    option.maxGroupCount = 1;
                    option.spawnCooldown = 5.5f;
                    option.beatsRequired = 8;
                    option.maxActiveCount = 2;
                    option.triggerInitialized = true;
                }
            }
            else if (option.prefab.GetComponent<PulseTurretAI>() != null)
            {
                option.triggerType = SpawnTriggerType.MidSnare;
                if (!option.triggerInitialized)
                {
                    option.minGroupCount = 1;
                    option.maxGroupCount = 1;
                    option.spawnCooldown = 4.5f;
                    option.beatsRequired = 8;
                    option.maxActiveCount = 2;
                    option.triggerInitialized = true;
                }
            }
            else
            {
                option.triggerType = SpawnTriggerType.MidSnare;
                if (!option.triggerInitialized)
                {
                    option.minGroupCount = 1;
                    option.maxGroupCount = 1;
                    option.spawnCooldown = 1.8f;
                    option.beatsRequired = 4;
                    option.maxActiveCount = 6;
                    option.triggerInitialized = true;
                }
            }
        }
    }

    private void EnforceBalancedOptionDefaults()
    {
        if (enemyTypes == null) return;

        // Sahnede tek doğuşta tavanı kilitleyen eski Swarmer (5 grup / 8 max) ayarı varsa akıcı dalga moduna güncelle
        foreach (EnemySpawnOption option in enemyTypes)
        {
            if (option == null || option.prefab == null) continue;

            if (option.prefab.GetComponent<SwarmerAI>() != null)
            {
                if (option.maxActiveCount <= 8 && option.minGroupCount >= 5)
                {
                    option.minGroupCount = 3;
                    option.maxGroupCount = 4;
                    option.maxActiveCount = 15;
                    option.beatsRequired = 4;
                    option.spawnCooldown = 0.95f;
                }
            }
        }
    }

    private void ResetRuntimeCounters()
    {
        if (enemyTypes == null) return;

        foreach (EnemySpawnOption option in enemyTypes)
        {
            if (option == null) continue;
            option.nextAllowedSpawnTime = 0f;
            option.spawnCharge = 0f;
            option.currentBeatCount = 0;
            option.activeInstances = new List<GameObject>();
        }
    }

    // --- 1. ORTA FREKANS (SNARE / MID) -> DEFAULT & PATERN ATICI (PULSE / TURRET) ---
    private void HandleMidSnareBeat()
    {
        if (!IsSpawningAllowed()) return;
        if (Time.time < nextMidBeatAllowedTime) return;

        nextMidBeatAllowedTime = Time.time + midBeatDebounce;
        float groove = RecordChannelStreakAndGetGroove(recentMidHits, 1.5f, 5f);
        AddBeatChargeToChannel(SpawnTriggerType.MidSnare, groove);
    }

    // --- 2. TİZ FREKANS (HI-HAT) -> KÜÇÜK SÜRÜ DÜŞMANLARI (SWARMER) ---
    private void HandleTrebleBeat()
    {
        if (!IsSpawningAllowed()) return;
        if (Time.time < nextTrebleBeatAllowedTime) return;

        nextTrebleBeatAllowedTime = Time.time + trebleBeatDebounce;
        // Hi-Hat arka arkaya hızlı vurduğunda (1.2 sn içinde 3..7 vuruş) groove çarpanı hızla yükselir!
        float groove = RecordChannelStreakAndGetGroove(recentTrebleHits, 1.25f, 6f);
        AddBeatChargeToChannel(SpawnTriggerType.TrebleHiHat, groove);
    }

    // --- 3. BAS FREKANS (KICK + SUB-BASS) -> AĞIR SALDIRGAN DÜŞMANLAR (CHARGER) ---
    private void HandleKickBassBeat()
    {
        RegisterBassBeat();
    }

    private void HandleSubBassIntensity(float intensity)
    {
        if (!IsSpawningAllowed())
        {
            wasSubBassAboveThreshold = false;
            return;
        }

        bool isAbove = intensity >= subBassTriggerThreshold;
        if (isAbove)
        {
            if (!wasSubBassAboveThreshold || Time.time >= nextSustainedSubPulseTime)
            {
                nextSustainedSubPulseTime = Time.time + sustainedSubBassPulseInterval;
                RegisterBassBeat();
            }
        }

        wasSubBassAboveThreshold = isAbove;
    }

    private void RegisterBassBeat()
    {
        if (!IsSpawningAllowed()) return;
        if (Time.time < nextBassBeatAllowedTime) return;

        nextBassBeatAllowedTime = Time.time + bassBeatDebounce;
        float groove = RecordChannelStreakAndGetGroove(recentBassHits, 1.8f, 5f);
        AddBeatChargeToChannel(SpawnTriggerType.Bass, groove);
    }

    private float RecordChannelStreakAndGetGroove(Queue<float> hitQueue, float windowSec, float fullStreakHits)
    {
        float now = Time.time;
        hitQueue.Enqueue(now);

        while (hitQueue.Count > 0 && now - hitQueue.Peek() > windowSec)
        {
            hitQueue.Dequeue();
        }

        // Tek vuruşta 1.0x; arka arkaya seri vuruşlarda maxStreakGrooveMultiplier'a (1.85x) çıkar
        float streak01 = Mathf.Clamp01((hitQueue.Count - 1f) / Mathf.Max(1f, fullStreakHits - 1f));
        return Mathf.Lerp(1.0f, maxStreakGrooveMultiplier, streak01);
    }

    private void AddBeatChargeToChannel(SpawnTriggerType targetTrigger, float grooveMultiplier)
    {
        if (enemyTypes == null || enemyTypes.Count == 0) return;

        float trackProgress = GetCurrentTrackProgress01();

        for (int i = 0; i < enemyTypes.Count; i++)
        {
            EnemySpawnOption option = enemyTypes[i];
            if (option == null || option.prefab == null || option.triggerType != targetTrigger)
                continue;

            float phaseMult = EvaluatePhaseSpawnMultiplier(option, trackProgress);
            if (phaseMult <= 0.001f)
            {
                option.spawnCharge = 0f;
                continue;
            }

            // Kapasite tamamen doluysa şarjı 0.95'te hazır beklet ki sahada yer açıldığı ilk vuruşta anında doğsun
            int cap = GetEffectiveMaxActive(option);
            if (!option.HasCapacityForGroup(cap))
            {
                option.spawnCharge = Mathf.Min(option.spawnCharge, 0.92f);
                continue;
            }

            int baseBeats = Mathf.Max(1, GetEffectiveBaseBeatsRequired(option));
            float liveRate = phaseMult * grooveMultiplier;
            CurrentFftSpawnRateMultiplier = liveRate;

            // Cooldown'da olsa bile vuruş çöpe gitmez, kovayı doldurur!
            float chargeStep = liveRate / baseBeats;
            option.spawnCharge = Mathf.Min(1.35f, option.spawnCharge + chargeStep);
        }

        TryFlushReadyOptions(targetTrigger, trackProgress, grooveMultiplier);
    }

    private void TryFlushReadyOptions(SpawnTriggerType targetTrigger, float trackProgress, float grooveMultiplier = 1f)
    {
        readyBuffer.Clear();

        for (int i = 0; i < enemyTypes.Count; i++)
        {
            EnemySpawnOption option = enemyTypes[i];
            if (option == null || option.prefab == null || option.triggerType != targetTrigger)
                continue;

            if (option.spawnCharge < 1.0f)
                continue;

            if (!option.IsOffCooldown())
                continue;

            int cap = GetEffectiveMaxActive(option);
            if (!option.HasCapacityForGroup(cap))
                continue;

            readyBuffer.Add(option);
        }

        if (readyBuffer.Count == 0) return;

        EnemySpawnOption selected = GetWeightedRandomFromList(readyBuffer);
        if (selected != null)
        {
            float phaseMult = Mathf.Max(0.35f, EvaluatePhaseSpawnMultiplier(selected, trackProgress));
            // Seri vuruş (groove) devam ederken bekleme süresi de akıcı biçimde kısalır
            float cooldownSpeedup = phaseMult * Mathf.Lerp(1f, grooveMultiplier, 0.65f);

            SpawnOptionOutsideCamera(selected, GetEffectiveMaxActive(selected));

            // Taşan şarjı sıfırlamak yerine 1.0 düşür (hızlı sekansın ivmesi korunur)
            selected.spawnCharge = Mathf.Max(0f, selected.spawnCharge - 1.0f);

            float baseCd = GetEffectiveBaseCooldown(selected);
            selected.nextAllowedSpawnTime = Time.time + Mathf.Max(0.25f, baseCd / Mathf.Max(0.35f, cooldownSpeedup));
        }
    }

    private bool IsCoopMode()
    {
        return PlayerInput.all.Count > 1;
    }

    private int GetEffectiveMaxActive(EnemySpawnOption option)
    {
        if (option == null) return 0;
        if (IsCoopMode()) return option.maxActiveCount;

        if (IsPulseTurret(option)) return soloPulseMaxActive;

        switch (option.triggerType)
        {
            case SpawnTriggerType.TrebleHiHat: return soloSwarmerMaxActive;
            case SpawnTriggerType.MidSnare:    return soloDefaultMaxActive;
            case SpawnTriggerType.Bass:        return soloChargerMaxActive;
            default:                           return option.maxActiveCount;
        }
    }

    private int GetEffectiveBaseBeatsRequired(EnemySpawnOption option)
    {
        if (option == null) return 1;
        if (IsCoopMode()) return option.beatsRequired;

        if (IsPulseTurret(option)) return soloPulseBeatsRequired;

        switch (option.triggerType)
        {
            case SpawnTriggerType.TrebleHiHat: return soloSwarmerBeatsRequired;
            case SpawnTriggerType.MidSnare:    return soloDefaultBeatsRequired;
            case SpawnTriggerType.Bass:        return soloChargerBeatsRequired;
            default:                           return option.beatsRequired;
        }
    }

    private float GetEffectiveBaseCooldown(EnemySpawnOption option)
    {
        if (option == null) return 1f;
        if (IsCoopMode()) return Mathf.Max(0.2f, option.spawnCooldown);

        if (IsPulseTurret(option)) return soloPulseBaseCooldown;

        switch (option.triggerType)
        {
            case SpawnTriggerType.TrebleHiHat: return soloSwarmerBaseCooldown;
            case SpawnTriggerType.MidSnare:    return soloDefaultBaseCooldown;
            case SpawnTriggerType.Bass:        return soloChargerBaseCooldown;
            default:                           return Mathf.Max(0.2f, option.spawnCooldown);
        }
    }

    private float GetCurrentTrackProgress01()
    {
        if (MusicManager.Instance != null && MusicManager.Instance.IsWatchingArenaTrack)
        {
            // 4 evrenin tamamının spawn kesilmeden (son 30 sn öncesi) yaşanabilmesi için aktif spawn süresine normalize et
            AudioSource src = MusicManager.Instance.musicSource;
            if (src != null && src.clip != null && src.clip.length > stopSpawningRemainingSeconds + 15f)
            {
                float activeWindow = src.clip.length - stopSpawningRemainingSeconds;
                float elapsed = MusicManager.Instance.TrackProgress01 * src.clip.length;
                return Mathf.Clamp01(elapsed / activeWindow);
            }

            return Mathf.Clamp01(MusicManager.Instance.TrackProgress01);
        }
        return 0f;
    }

    private static float EvaluateThreeStageProgress(float progress01, float startValue, float midValue, float endValue)
    {
        float p = Mathf.Clamp01(progress01);
        if (p <= 0.5f)
        {
            return Mathf.Lerp(startValue, midValue, p * 2f);
        }
        return Mathf.Lerp(midValue, endValue, (p - 0.5f) * 2f);
    }

    /// <summary>
    /// 4 Evreli Şarkı İlerleme Tablosu:
    /// - Evre 1 (Giriş: %0 - %14): Sadece Default (Mid/Snare) aktif (1.0x). Hi-Hat, Bass ve 4. düşman = 0.
    /// - Evre 2 (Yükseliş: %14 - %40): Swarmer kilidi açılır (0.7x ile başlar -> 1.0x). Bass ve 4. düşman = 0.
    /// - Evre 3 (İlk Drop & High-Cut: %40 - %72): Ağır (Charger) ve 4. düşman (Pulse/Turret) devreye girer (1.0x -> 1.12x).
    /// - Evre 4 (Zirve: %72 - %100): Tüm çarpanlar 1.2x -> 1.4x olur.
    /// </summary>
    public float EvaluatePhaseSpawnMultiplier(EnemySpawnOption option, float progress01)
    {
        if (option == null) return 0f;
        if (!scaleFftWithMusicProgression)
        {
            CurrentArenaPhase = 4;
            return 1f;
        }

        float p = Mathf.Clamp01(progress01);
        float p2 = Mathf.Clamp(phase2UnlockProgress, 0.05f, 0.40f);
        float p3 = Mathf.Clamp(phase3UnlockProgress, p2 + 0.05f, 0.72f);
        float p4 = Mathf.Clamp(phase4PeakProgress, p3 + 0.05f, 0.95f);

        bool isPulse = IsPulseTurret(option);
        bool isSwarmer = option.triggerType == SpawnTriggerType.TrebleHiHat;
        bool isCharger = option.triggerType == SpawnTriggerType.Bass;
        bool isDefaultMid = option.triggerType == SpawnTriggerType.MidSnare && !isPulse;

        if (p < p2)
        {
            CurrentArenaPhase = 1;
            return isDefaultMid ? 1.0f : 0f;
        }

        if (p < p3)
        {
            CurrentArenaPhase = 2;
            float t2 = Mathf.InverseLerp(p2, p3, p);
            if (isDefaultMid) return Mathf.Lerp(1.0f, 1.08f, t2);
            if (isSwarmer) return Mathf.Lerp(phase2SwarmerStartMultiplier, 1.05f, t2);
            return 0f;
        }

        if (p < p4)
        {
            CurrentArenaPhase = 3;
            float t3 = Mathf.InverseLerp(p3, p4, p);
            if (isDefaultMid) return Mathf.Lerp(1.08f, 1.15f, t3);
            if (isSwarmer) return Mathf.Lerp(1.05f, 1.15f, t3);
            if (isCharger || isPulse) return Mathf.Lerp(1.0f, 1.12f, t3);
            return 1.0f;
        }

        CurrentArenaPhase = 4;
        float t4 = Mathf.InverseLerp(p4, 1f, p);
        return Mathf.Lerp(phase4MinMultiplier, phase4MaxMultiplier, t4);
    }

    public float EvaluateCurrentEnemyHealthMultiplier()
    {
        if (!scaleFftWithMusicProgression)
        {
            CurrentEnemyHealthMultiplier = 1f;
            return 1f;
        }

        float p = GetCurrentTrackProgress01();
        CurrentEnemyHealthMultiplier = EvaluateThreeStageProgress(
            p,
            startEnemyHealthMultiplier,
            midEnemyHealthMultiplier,
            endEnemyHealthMultiplier
        );
        return CurrentEnemyHealthMultiplier;
    }

    private EnemySpawnOption GetWeightedRandomFromList(List<EnemySpawnOption> options)
    {
        if (options == null || options.Count == 0) return null;
        if (options.Count == 1) return options[0];

        int totalWeight = 0;
        for (int i = 0; i < options.Count; i++)
        {
            totalWeight += Mathf.Max(1, options[i].spawnWeight);
        }

        int randomRoll = Random.Range(0, totalWeight);
        int cumulative = 0;

        for (int i = 0; i < options.Count; i++)
        {
            cumulative += Mathf.Max(1, options[i].spawnWeight);
            if (randomRoll < cumulative)
            {
                return options[i];
            }
        }

        return options[options.Count - 1];
    }

    private void SpawnOptionOutsideCamera(EnemySpawnOption selected, int dynamicMaxCap = 0)
    {
        if (mainCam == null) mainCam = Camera.main;
        if (mainCam == null || selected == null || selected.prefab == null) return;

        Vector2 baseSpawnPos = GetSafeSpawnPositionOutsideCamera();

        int minCount = Mathf.Max(1, selected.minGroupCount);
        int maxCount = Mathf.Max(minCount, selected.maxGroupCount);
        int count = Random.Range(minCount, maxCount + 1);

        int effectiveCap = dynamicMaxCap > 0 ? dynamicMaxCap : selected.maxActiveCount;
        if (effectiveCap > 0)
        {
            selected.CleanupActiveList();
            int remainingCapacity = effectiveCap - selected.activeInstances.Count;
            if (remainingCapacity <= 0) return;
            count = Mathf.Min(count, remainingCapacity);
        }

        float hpMultiplier = EvaluateCurrentEnemyHealthMultiplier();
        float angleStep = 360f / count;
        float randomStartAngle = Random.Range(0f, 360f);

        for (int i = 0; i < count; i++)
        {
            Vector2 spawnPos = baseSpawnPos;

            if (count > 1)
            {
                float rad = (randomStartAngle + (i * angleStep)) * Mathf.Deg2Rad;
                Vector2 ringOffset = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * (groupSpreadRadius * 0.75f);
                Vector2 jitter = Random.insideUnitCircle * (groupSpreadRadius * 0.25f);
                spawnPos = ClampInsideArenaBounds(baseSpawnPos + ringOffset + jitter);
            }
            else
            {
                spawnPos = ClampInsideArenaBounds(baseSpawnPos);
            }

            GameObject spawned = Instantiate(selected.prefab, spawnPos, Quaternion.identity);
            if (spawned.TryGetComponent<EnemyHealth>(out EnemyHealth eh))
            {
                float modeHpRatio = 1f;
                if (!IsCoopMode())
                {
                    if (selected.triggerType == SpawnTriggerType.Bass && coopChargerBaseHealth > 0)
                    {
                        modeHpRatio = (float)soloChargerBaseHealth / coopChargerBaseHealth;
                    }
                    else if (IsPulseTurret(selected) && coopPulseBaseHealth > 0)
                    {
                        modeHpRatio = (float)soloPulseBaseHealth / coopPulseBaseHealth;
                    }
                }
                eh.ApplyHealthMultiplier(hpMultiplier * modeHpRatio);
            }
            selected.activeInstances.Add(spawned);
        }
    }

    private Vector2 GetSafeSpawnPositionOutsideCamera()
    {
        float camHeight = mainCam.orthographicSize;
        float camWidth = camHeight * mainCam.aspect;
        Vector2 camPos = mainCam.transform.position;

        BoxCollider2D arenaBounds = (DynamicCamera.Instance != null && DynamicCamera.Instance.enableBounds)
            ? DynamicCamera.Instance.currentBounds
            : null;

        validSpawnEdges.Clear();

        if (arenaBounds != null)
        {
            Bounds b = arenaBounds.bounds;
            if (camPos.y + camHeight + spawnOffset <= b.max.y - arenaWallMargin) validSpawnEdges.Add(0);
            if (camPos.y - camHeight - spawnOffset >= b.min.y + arenaWallMargin) validSpawnEdges.Add(1);
            if (camPos.x + camWidth + spawnOffset <= b.max.x - arenaWallMargin) validSpawnEdges.Add(2);
            if (camPos.x - camWidth - spawnOffset >= b.min.x + arenaWallMargin) validSpawnEdges.Add(3);
        }

        int edge = (validSpawnEdges.Count > 0)
            ? validSpawnEdges[Random.Range(0, validSpawnEdges.Count)]
            : Random.Range(0, 4);

        Vector2 pos = Vector2.zero;
        switch (edge)
        {
            case 0: pos = new Vector2(Random.Range(camPos.x - camWidth, camPos.x + camWidth), camPos.y + camHeight + spawnOffset); break;
            case 1: pos = new Vector2(Random.Range(camPos.x - camWidth, camPos.x + camWidth), camPos.y - camHeight - spawnOffset); break;
            case 2: pos = new Vector2(camPos.x + camWidth + spawnOffset, Random.Range(camPos.y - camHeight, camPos.y + camHeight)); break;
            case 3: pos = new Vector2(camPos.x - camWidth - spawnOffset, Random.Range(camPos.y - camHeight, camPos.y + camHeight)); break;
        }

        return ClampInsideArenaBounds(pos);
    }

    private Vector2 ClampInsideArenaBounds(Vector2 position)
    {
        if (DynamicCamera.Instance == null || !DynamicCamera.Instance.enableBounds || DynamicCamera.Instance.currentBounds == null)
            return position;

        Bounds b = DynamicCamera.Instance.currentBounds.bounds;
        float minX = b.min.x + arenaWallMargin;
        float maxX = b.max.x - arenaWallMargin;
        float minY = b.min.y + arenaWallMargin;
        float maxY = b.max.y - arenaWallMargin;

        if (minX > maxX || minY > maxY)
            return position;

        return new Vector2(
            Mathf.Clamp(position.x, minX, maxX),
            Mathf.Clamp(position.y, minY, maxY)
        );
    }
}
