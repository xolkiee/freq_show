using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public enum SpawnTriggerType
{
    Timer = 0,        // Klasik düşmanlar: Süreye bağlı doğar
    TrebleHiHat = 1,  // Küçük 5'li sürü (Swarmer): Beat'in tiz (Hi-Hat) vuruşlarıyla doğar
    Bass = 2          // Ağır hücumcu (Charger): Bas (Kick / Sub-Bass) vuruşlarıyla doğar
}

[System.Serializable]
public class EnemySpawnOption
{
    public string name;
    public GameObject prefab;
    public SpawnTriggerType triggerType = SpawnTriggerType.Timer;

    [Range(1, 100)]
    [Tooltip("Aynı tetikleyici grubunda birden fazla düşman tipi varsa seçilme ağırlığı")]
    public int spawnWeight = 50;

    [Header("Toplu Doğma (Sürü) Miktarı")]
    [Min(1)] public int minGroupCount = 1;
    [Min(1)] public int maxGroupCount = 1;

    [Header("FFT Ritim Dengesi ve Sınırlar")]
    [Tooltip("Bu düşman tipinin tekrar doğabilmesi için geçmesi gereken minimum süre (sn)")]
    [Min(0f)] public float spawnCooldown = 0f;

    [Tooltip("Doğmak için gereken FFT vuruş sayısı (Örn: 4 = her 4 tiz/bas vuruşunda bir, ölçüye tam oturur)")]
    [Min(1)] public int beatsRequired = 1;

    [Tooltip("Sahnede aynı anda bulunabilecek maksimum aktif düşman sayısı (0 = sınırsız)")]
    [Min(0)] public int maxActiveCount = 0;

    // Sahnedeki mevcut kayıtları tek seferlik otomatik eşleştirmek için kullanılır; sonrasında Inspector ayarlarını ezmez
    [HideInInspector] public bool triggerInitialized;

    [System.NonSerialized] public float nextAllowedSpawnTime;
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

public class EnemySpawner : MonoBehaviour
{
    [Header("Çoklu Düşman Listesi")]
    public List<EnemySpawnOption> enemyTypes = new List<EnemySpawnOption>();

    [Header("Klasik (Timer / Default) Üretim Ayarları (Şarkı Oranına Göre: Baş -> Orta -> Son)")]
    public float startDefaultSpawnInterval = 2.8f;
    public float midDefaultSpawnInterval = 2.0f;
    public float endDefaultSpawnInterval = 1.5f;
    [HideInInspector] public float baseSpawnInterval = 2.8f;
    [HideInInspector] public float minSpawnInterval = 1.5f;
    public float spawnOffset = 2f;
    public float groupSpreadRadius = 1.5f;

    [Tooltip("Arena duvarlarının dışına düşman doğmasını önlemek için sınırdan bırakılacak iç pay")]
    public float arenaWallMargin = 1.5f;

    [Header("Şarkı İlerlemesine Göre Cooldown ve Can Çarpanları (0% Baş -> 50% Orta -> 100% Son)")]
    [Tooltip("Açıkken tüm düşmanların cooldown, doğma aralığı ve can çarpanları şarkının %0 -> %100 ilerleme oranına göre yükselir")]
    public bool scaleFftWithMusicProgression = true;

    [Tooltip("Swarmer (Hi-Hat) Cooldown Eğrisi: 2.0 sn -> 1.4 sn -> 0.9 sn")]
    public float swarmerStartCooldown = 2.0f;
    public float swarmerMidCooldown = 1.4f;
    public float swarmerEndCooldown = 0.9f;

    [Tooltip("Ağır / Charger (Bass) Cooldown Eğrisi: 8.0 sn -> 6.0 sn -> 4.5 sn")]
    public float chargerStartCooldown = 8.0f;
    public float chargerMidCooldown = 6.0f;
    public float chargerEndCooldown = 4.5f;

    [Tooltip("Düşman Can Çarpanı Eğrisi: 1.0x -> 1.2x -> 1.35x")]
    public float startEnemyHealthMultiplier = 1.0f;
    public float midEnemyHealthMultiplier = 1.2f;
    public float endEnemyHealthMultiplier = 1.35f;

    [Header("Single Player (1 Oyuncu) vs Co-op (2 Oyuncu) Ayarları")]
    [Tooltip("Tek oyuncuda Swarmer: 11 hi-hat / 3.4 sn CD / Max 5")]
    public int soloSwarmerBeatsRequired = 11;
    public float soloSwarmerStartCooldown = 3.4f;
    public int soloSwarmerMaxActive = 5;

    [Tooltip("Tek oyuncuda Default: 4.5 sn aralık / Max 3")]
    public float soloDefaultStartInterval = 4.5f;
    public int soloDefaultMaxActive = 3;

    [Tooltip("Tek oyuncuda Ağır/Charger: 20 bass / 12.0 sn CD / Max 1 / 90 Can")]
    public int soloChargerBeatsRequired = 20;
    public float soloChargerStartCooldown = 12.0f;
    public int soloChargerMaxActive = 1;
    public int soloChargerBaseHealth = 90;
    public int coopChargerBaseHealth = 115;

    [Header("FFT (Müzik) Algılama Ayarları")]
    [Tooltip("Kapalıyken klasik (Timer) düşmanlar tamamen şarkı ilerleme oranına bağlı kalır, anlık Sub-Bass dalgasından etkilenmez.")]
    public bool affectTimerBySubBass = false;
    public float fftMultiplier = 1f;
    [Tooltip("Müziğin anlık ritmi hızlandıkça eklenen hafif vuruş yoğunluğu bonusu")]
    [Range(0f, 0.35f)] public float maxTempoDensityBonus = 0.12f;
    public float tempoSampleWindow = 4f;

    [Tooltip("Sub-Bass (20-60Hz) şiddeti bu değeri aştığında bas darbesi olarak sayılır (Kick vuruşlarına ek olarak)")]
    public float subBassTriggerThreshold = 22f;

    [Tooltip("Uzun süren kesintisiz Sub-Bass uğultularında kaç saniyede bir bas vuruşu üretileceği")]
    public float sustainedSubBassPulseInterval = 0.5f;

    [Tooltip("Kick ve Sub-Bass aynı anda vurduğunda çift sayımı önleyen minimum aralık (sn)")]
    public float bassBeatDebounce = 0.22f;

    [Tooltip("Çok hızlı hi-hat sekanslarında aynı vuruşun üst üste çift sayılmasını önleyen aralık (sn)")]
    public float trebleBeatDebounce = 0.12f;

    private float nextSpawnTime;
    private float nextBassBeatAllowedTime;
    private float nextTrebleBeatAllowedTime;
    private float nextSustainedSubPulseTime;
    private bool wasSubBassAboveThreshold;
    private Camera mainCam;

    private readonly List<int> validSpawnEdges = new List<int>(4);
    private readonly List<EnemySpawnOption> candidateBuffer = new List<EnemySpawnOption>();
    private readonly Queue<float> recentBeatTimestamps = new Queue<float>();

    public float CurrentFftSpawnRateMultiplier { get; private set; } = 1f;
    public float CurrentEnemyHealthMultiplier { get; private set; } = 1f;

    void OnValidate()
    {
        AutoConfigureLegacyOptions();
    }

    void Awake()
    {
        AutoConfigureLegacyOptions();
        ResetRuntimeCounters();
    }

    void OnEnable()
    {
        GameEvents.OnHiHatHit += HandleTrebleBeat;
        GameEvents.OnKickHit += HandleKickBassBeat;
        GameEvents.OnSubIntensity += HandleSubBassIntensity;
    }

    void OnDisable()
    {
        GameEvents.OnHiHatHit -= HandleTrebleBeat;
        GameEvents.OnKickHit -= HandleKickBassBeat;
        GameEvents.OnSubIntensity -= HandleSubBassIntensity;
    }

    void Start()
    {
        mainCam = Camera.main;
        nextSpawnTime = Time.time + GetCurrentSpawnInterval();
        CollectibleManager.EnsureInstance();
    }

    void Update()
    {
        if (!IsSpawningAllowed()) return;

        // Klasik (Timer / Default) düşmanlar şarkı ilerleme oranına göre (2.8 sn -> 2.0 sn -> 1.5 sn) doğar
        if (Time.time >= nextSpawnTime)
        {
            SpawnTimerEnemy();
            nextSpawnTime = Time.time + GetCurrentSpawnInterval();
        }
    }

    private bool IsSpawningAllowed()
    {
        return GameManager.Instance != null && GameManager.Instance.currentState == GameManager.GameState.Playing;
    }

    /// <summary>
    /// Mevcut sahne verisindeki düşman prefab'larını referans kaybı yaşatmadan tek seferlik FFT kanallarına eşler.
    /// Eşleme yapıldıktan sonra (triggerInitialized = true) Inspector üzerinden yapılan manuel ayarlara dokunmaz.
    /// </summary>
    private void AutoConfigureLegacyOptions()
    {
        if (enemyTypes == null) return;

        foreach (EnemySpawnOption option in enemyTypes)
        {
            if (option == null || option.triggerInitialized || option.prefab == null)
                continue;

            if (option.prefab.GetComponent<SwarmerAI>() != null)
            {
                // Küçük ve 5'li sürü düşmanı -> Tiz (Hi-Hat): Her 6-8 vuruşta bir, 2.0s min cooldown, aynı anda max 8
                option.triggerType = SpawnTriggerType.TrebleHiHat;
                option.minGroupCount = 5;
                option.maxGroupCount = 5;
                option.spawnCooldown = 2.0f;
                option.beatsRequired = 7;
                option.maxActiveCount = 8;
            }
            else if (option.prefab.GetComponent<ChargerAI>() != null)
            {
                // Ağır hücum düşmanı -> Bas (Kick + Sub-Bass): Her 12-16 bas vuruşunda bir, 8.0s min cooldown, aynı anda max 2
                option.triggerType = SpawnTriggerType.Bass;
                option.minGroupCount = 1;
                option.maxGroupCount = 1;
                option.spawnCooldown = 8.0f;
                option.beatsRequired = 14;
                option.maxActiveCount = 2;
            }
            else
            {
                // Klasik / Default düşmanlar -> Süre tabanlı (2.8s -> 1.5s), aynı anda max 5
                option.triggerType = SpawnTriggerType.Timer;
                option.spawnCooldown = 0f;
                option.beatsRequired = 1;
                option.maxActiveCount = 5;
            }

            option.triggerInitialized = true;
        }
    }

    private void ResetRuntimeCounters()
    {
        if (enemyTypes == null) return;

        foreach (EnemySpawnOption option in enemyTypes)
        {
            if (option == null) continue;
            option.nextAllowedSpawnTime = 0f;
            option.currentBeatCount = 0;
            option.activeInstances = new List<GameObject>();
        }
    }

    // --- 1. TİZ FREKANS (HI-HAT) -> KÜÇÜK 5'Lİ DÜŞMANLAR ---
    private void HandleTrebleBeat()
    {
        if (!IsSpawningAllowed()) return;
        if (Time.time < nextTrebleBeatAllowedTime) return;

        nextTrebleBeatAllowedTime = Time.time + trebleBeatDebounce;
        RecordMusicalBeatSample();
        ProcessBeatTriggeredGroup(SpawnTriggerType.TrebleHiHat);
    }

    // --- 2. BAS FREKANS (KICK + SUB-BASS) -> AĞIR SALDIRGAN DÜŞMANLAR ---
    private void HandleKickBassBeat()
    {
        RegisterBassBeat();
    }

    private void HandleSubBassIntensity(float intensity)
    {
        if (affectTimerBySubBass)
        {
            fftMultiplier = Mathf.Clamp(1f - (intensity / 100f), 0.2f, 1f);
        }
        else
        {
            fftMultiplier = 1f;
        }

        if (!IsSpawningAllowed())
        {
            wasSubBassAboveThreshold = false;
            return;
        }

        bool isAbove = intensity >= subBassTriggerThreshold;
        if (isAbove)
        {
            // Sub-Bass yeni patladığında (rising edge) veya güçlü bas uğultusu devam ederken ritmik bas vuruşu üret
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
        RecordMusicalBeatSample();
        ProcessBeatTriggeredGroup(SpawnTriggerType.Bass);
    }

    private void RecordMusicalBeatSample()
    {
        float now = Time.time;
        recentBeatTimestamps.Enqueue(now);

        float window = Mathf.Max(1f, tempoSampleWindow);
        while (recentBeatTimestamps.Count > 0 && now - recentBeatTimestamps.Peek() > window)
        {
            recentBeatTimestamps.Dequeue();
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

        switch (option.triggerType)
        {
            case SpawnTriggerType.TrebleHiHat: return soloSwarmerMaxActive;
            case SpawnTriggerType.Timer:       return soloDefaultMaxActive;
            case SpawnTriggerType.Bass:        return soloChargerMaxActive;
            default:                           return option.maxActiveCount;
        }
    }

    private int GetEffectiveBaseBeatsRequired(EnemySpawnOption option)
    {
        if (option == null) return 1;
        if (IsCoopMode()) return option.beatsRequired;

        switch (option.triggerType)
        {
            case SpawnTriggerType.TrebleHiHat: return soloSwarmerBeatsRequired;
            case SpawnTriggerType.Bass:        return soloChargerBeatsRequired;
            default:                           return option.beatsRequired;
        }
    }

    private float GetCurrentTrackProgress01()
    {
        if (MusicManager.Instance != null && MusicManager.Instance.IsWatchingArenaTrack)
        {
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

    private float GetScaledCooldownForTrigger(SpawnTriggerType triggerType, float baseOptionCooldown, float progress01, out float cooldownAccelerationRatio)
    {
        bool isCoop = IsCoopMode();

        if (triggerType == SpawnTriggerType.TrebleHiHat)
        {
            float baseRef = Mathf.Max(0.1f, swarmerStartCooldown);
            float ratio = scaleFftWithMusicProgression
                ? EvaluateThreeStageProgress(progress01, swarmerStartCooldown, swarmerMidCooldown, swarmerEndCooldown) / baseRef
                : 1f;
            cooldownAccelerationRatio = 1f / Mathf.Max(0.2f, ratio);
            float modeStartCd = isCoop ? (baseOptionCooldown > 0f ? baseOptionCooldown : swarmerStartCooldown) : soloSwarmerStartCooldown;
            return modeStartCd * ratio;
        }

        if (triggerType == SpawnTriggerType.Bass)
        {
            float baseRef = Mathf.Max(0.1f, chargerStartCooldown);
            float ratio = scaleFftWithMusicProgression
                ? EvaluateThreeStageProgress(progress01, chargerStartCooldown, chargerMidCooldown, chargerEndCooldown) / baseRef
                : 1f;
            cooldownAccelerationRatio = 1f / Mathf.Max(0.2f, ratio);
            float modeStartCd = isCoop ? (baseOptionCooldown > 0f ? baseOptionCooldown : chargerStartCooldown) : soloChargerStartCooldown;
            return modeStartCd * ratio;
        }

        cooldownAccelerationRatio = 1f;
        return baseOptionCooldown;
    }

    private float ComputeTempoBonusMultiplier()
    {
        if (!scaleFftWithMusicProgression || maxTempoDensityBonus <= 0f) return 1f;

        float now = Time.time;
        float window = Mathf.Max(1f, tempoSampleWindow);
        while (recentBeatTimestamps.Count > 0 && now - recentBeatTimestamps.Peek() > window)
        {
            recentBeatTimestamps.Dequeue();
        }

        float beatsPerSec = recentBeatTimestamps.Count / window;
        float tempoFactor = Mathf.Clamp01((beatsPerSec - 2.5f) / 6.5f);
        return 1f + (tempoFactor * maxTempoDensityBonus);
    }

    private void ProcessBeatTriggeredGroup(SpawnTriggerType targetTrigger)
    {
        if (enemyTypes == null || enemyTypes.Count == 0) return;

        float trackProgress = GetCurrentTrackProgress01();
        float tempoBonus = ComputeTempoBonusMultiplier();
        candidateBuffer.Clear();

        foreach (EnemySpawnOption option in enemyTypes)
        {
            if (option == null || option.prefab == null || option.triggerType != targetTrigger)
                continue;

            int effectiveCap = GetEffectiveMaxActive(option);
            if (!option.IsOffCooldown() || !option.HasCapacityForGroup(effectiveCap))
                continue;

            GetScaledCooldownForTrigger(targetTrigger, option.spawnCooldown, trackProgress, out float accelRatio);
            float liveRate = accelRatio * tempoBonus;
            CurrentFftSpawnRateMultiplier = liveRate;

            int baseBeats = GetEffectiveBaseBeatsRequired(option);
            int effectiveBeatsReq = Mathf.Max(1, Mathf.RoundToInt(baseBeats / Mathf.Max(0.25f, liveRate)));
            option.currentBeatCount++;
            if (option.currentBeatCount >= effectiveBeatsReq)
            {
                candidateBuffer.Add(option);
            }
        }

        if (candidateBuffer.Count == 0) return;

        EnemySpawnOption selected = GetWeightedRandomFromList(candidateBuffer);
        if (selected != null)
        {
            SpawnOptionOutsideCamera(selected, GetEffectiveMaxActive(selected));
            selected.currentBeatCount = 0;

            float scaledCooldown = GetScaledCooldownForTrigger(targetTrigger, selected.spawnCooldown, trackProgress, out _);
            selected.nextAllowedSpawnTime = Time.time + Mathf.Max(0.2f, scaledCooldown / tempoBonus);
        }
    }

    // --- 3. SÜREYE BAĞLI (TIMER / DEFAULT) -> KLASİK DÜŞMANLAR ---
    private void SpawnTimerEnemy()
    {
        if (enemyTypes == null || enemyTypes.Count == 0) return;

        candidateBuffer.Clear();

        foreach (EnemySpawnOption option in enemyTypes)
        {
            if (option == null || option.prefab == null || option.triggerType != SpawnTriggerType.Timer)
                continue;

            int effectiveCap = GetEffectiveMaxActive(option);
            if (option.IsOffCooldown() && option.HasCapacityForGroup(effectiveCap))
            {
                candidateBuffer.Add(option);
            }
        }

        if (candidateBuffer.Count == 0) return;

        EnemySpawnOption selected = GetWeightedRandomFromList(candidateBuffer);
        if (selected != null)
        {
            SpawnOptionOutsideCamera(selected, GetEffectiveMaxActive(selected));
            if (selected.spawnCooldown > 0f)
            {
                selected.nextAllowedSpawnTime = Time.time + selected.spawnCooldown;
            }
        }
    }

    public float GetCurrentSpawnInterval()
    {
        float trackProgress = GetCurrentTrackProgress01();
        float baseCoopStart = Mathf.Max(0.1f, startDefaultSpawnInterval);
        float progressRatio = scaleFftWithMusicProgression
            ? EvaluateThreeStageProgress(trackProgress, startDefaultSpawnInterval, midDefaultSpawnInterval, endDefaultSpawnInterval) / baseCoopStart
            : 1f;

        float modeStartInterval = IsCoopMode() ? startDefaultSpawnInterval : soloDefaultStartInterval;
        float interval = modeStartInterval * progressRatio;

        float multiplier = affectTimerBySubBass ? fftMultiplier : 1f;
        return Mathf.Max(0.5f, interval * multiplier);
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

        // Aktif limit varsa grup sayısını kalan kapasiteyi aşmayacak şekilde kırp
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
                // 5'li sürülerin collider'larının üst üste binip patlamaması için düzenli halka + hafif sapma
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
                if (!IsCoopMode() && selected.triggerType == SpawnTriggerType.Bass && coopChargerBaseHealth > 0)
                {
                    modeHpRatio = (float)soloChargerBaseHealth / coopChargerBaseHealth; // 90 / 115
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
            if (camPos.y + camHeight + spawnOffset <= b.max.y - arenaWallMargin) validSpawnEdges.Add(0); // Üst
            if (camPos.y - camHeight - spawnOffset >= b.min.y + arenaWallMargin) validSpawnEdges.Add(1); // Alt
            if (camPos.x + camWidth + spawnOffset <= b.max.x - arenaWallMargin) validSpawnEdges.Add(2);  // Sağ
            if (camPos.x - camWidth - spawnOffset >= b.min.x + arenaWallMargin) validSpawnEdges.Add(3);  // Sol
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
