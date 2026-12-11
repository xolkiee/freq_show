using System.Collections.Generic;
using UnityEngine;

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

    public bool HasCapacityForGroup()
    {
        if (maxActiveCount <= 0) return true;
        CleanupActiveList();
        return activeInstances.Count < maxActiveCount;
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

    [Header("Klasik (Timer) Üretim Ayarları")]
    public float baseSpawnInterval = 2.5f;
    public float minSpawnInterval = 0.5f;
    public float spawnOffset = 2f;
    public float groupSpreadRadius = 1.5f;

    [Tooltip("Arena duvarlarının dışına düşman doğmasını önlemek için sınırdan bırakılacak iç pay")]
    public float arenaWallMargin = 1.5f;

    [Header("Zorluk (Escalating Chaos) Ayarları")]
    public float difficultyIncreaseTimer = 10f;
    public float decreaseAmount = 0.15f;

    [Header("FFT (Müzik) Algılama Ayarları")]
    [Tooltip("Kapalıyken klasik (Timer) düşmanlar tamamen sabit/süre bazlı kalır, müziğin basından etkilenmez.")]
    public bool affectTimerBySubBass = false;
    public float fftMultiplier = 1f;

    [Tooltip("Sub-Bass (20-60Hz) şiddeti bu değeri aştığında bas darbesi olarak sayılır (Kick vuruşlarına ek olarak)")]
    public float subBassTriggerThreshold = 22f;

    [Tooltip("Uzun süren kesintisiz Sub-Bass uğultularında kaç saniyede bir bas vuruşu üretileceği")]
    public float sustainedSubBassPulseInterval = 0.5f;

    [Tooltip("Kick ve Sub-Bass aynı anda vurduğunda çift sayımı önleyen minimum aralık (sn)")]
    public float bassBeatDebounce = 0.22f;

    [Tooltip("Çok hızlı hi-hat sekanslarında aynı vuruşun üst üste çift sayılmasını önleyen aralık (sn)")]
    public float trebleBeatDebounce = 0.12f;

    private float nextSpawnTime;
    private float nextDifficultyIncrease;
    private float nextBassBeatAllowedTime;
    private float nextTrebleBeatAllowedTime;
    private float nextSustainedSubPulseTime;
    private bool wasSubBassAboveThreshold;
    private Camera mainCam;

    private readonly List<int> validSpawnEdges = new List<int>(4);
    private readonly List<EnemySpawnOption> candidateBuffer = new List<EnemySpawnOption>();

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
        nextDifficultyIncrease = Time.time + difficultyIncreaseTimer;
        CollectibleManager.EnsureInstance();
    }

    void Update()
    {
        if (!IsSpawningAllowed()) return;

        if (Time.time >= nextDifficultyIncrease)
        {
            IncreaseDifficulty();
            nextDifficultyIncrease = Time.time + difficultyIncreaseTimer;
        }

        // Klasik (Timer) düşmanlar yalnızca süreye bağlı olarak doğar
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
                // Küçük ve 5'li sürü düşmanı -> Tiz (Hi-Hat) vuruşları
                option.triggerType = SpawnTriggerType.TrebleHiHat;
                option.minGroupCount = 5;
                option.maxGroupCount = 5;
                option.spawnCooldown = 3.0f;
                option.beatsRequired = 4;
                option.maxActiveCount = 25;
            }
            else if (option.prefab.GetComponent<ChargerAI>() != null)
            {
                // Üzerimize saldıran ağır düşman -> Bas (Kick + Sub-Bass) frekansı
                option.triggerType = SpawnTriggerType.Bass;
                option.minGroupCount = 1;
                option.maxGroupCount = 1;
                option.spawnCooldown = 5.5f;
                option.beatsRequired = 4;
                option.maxActiveCount = 4;
            }
            else
            {
                // Klasik / menzilli düşmanlar -> Şimdilik süreye bağlı (Timer)
                option.triggerType = SpawnTriggerType.Timer;
                option.spawnCooldown = 0f;
                option.beatsRequired = 1;
                option.maxActiveCount = 15;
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
        ProcessBeatTriggeredGroup(SpawnTriggerType.Bass);
    }

    private void ProcessBeatTriggeredGroup(SpawnTriggerType targetTrigger)
    {
        if (enemyTypes == null || enemyTypes.Count == 0) return;

        candidateBuffer.Clear();

        foreach (EnemySpawnOption option in enemyTypes)
        {
            if (option == null || option.prefab == null || option.triggerType != targetTrigger)
                continue;

            // Cooldown bitmeden veya sahnedeki maksimum kapasite doluyken vuruş sayacını beklet
            if (!option.IsOffCooldown() || !option.HasCapacityForGroup())
                continue;

            option.currentBeatCount++;
            if (option.currentBeatCount >= Mathf.Max(1, option.beatsRequired))
            {
                candidateBuffer.Add(option);
            }
        }

        if (candidateBuffer.Count == 0) return;

        EnemySpawnOption selected = GetWeightedRandomFromList(candidateBuffer);
        if (selected != null)
        {
            SpawnOptionOutsideCamera(selected);
            selected.currentBeatCount = 0;
            selected.nextAllowedSpawnTime = Time.time + selected.spawnCooldown;
        }
    }

    // --- 3. SÜREYE BAĞLI (TIMER) -> KLASİK DÜŞMANLAR ---
    private void SpawnTimerEnemy()
    {
        if (enemyTypes == null || enemyTypes.Count == 0) return;

        candidateBuffer.Clear();

        foreach (EnemySpawnOption option in enemyTypes)
        {
            if (option == null || option.prefab == null || option.triggerType != SpawnTriggerType.Timer)
                continue;

            if (option.IsOffCooldown() && option.HasCapacityForGroup())
            {
                candidateBuffer.Add(option);
            }
        }

        if (candidateBuffer.Count == 0) return;

        EnemySpawnOption selected = GetWeightedRandomFromList(candidateBuffer);
        if (selected != null)
        {
            SpawnOptionOutsideCamera(selected);
            if (selected.spawnCooldown > 0f)
            {
                selected.nextAllowedSpawnTime = Time.time + selected.spawnCooldown;
            }
        }
    }

    private void IncreaseDifficulty()
    {
        if (baseSpawnInterval > minSpawnInterval)
        {
            baseSpawnInterval -= decreaseAmount;
            baseSpawnInterval = Mathf.Max(baseSpawnInterval, minSpawnInterval);
        }
    }

    public float GetCurrentSpawnInterval()
    {
        float multiplier = affectTimerBySubBass ? fftMultiplier : 1f;
        float safeFloor = Mathf.Max(minSpawnInterval, 0.55f);
        float finalInterval = Mathf.Max(baseSpawnInterval, safeFloor) * multiplier;
        return Mathf.Max(finalInterval, 0.25f);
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

    private void SpawnOptionOutsideCamera(EnemySpawnOption selected)
    {
        if (mainCam == null) mainCam = Camera.main;
        if (mainCam == null || selected == null || selected.prefab == null) return;

        Vector2 baseSpawnPos = GetSafeSpawnPositionOutsideCamera();

        int minCount = Mathf.Max(1, selected.minGroupCount);
        int maxCount = Mathf.Max(minCount, selected.maxGroupCount);
        int count = Random.Range(minCount, maxCount + 1);

        // Aktif limit varsa grup sayısını kalan kapasiteyi aşmayacak şekilde kırp (Swarmer 5'li doğacağı için en az 1 doğar)
        if (selected.maxActiveCount > 0)
        {
            selected.CleanupActiveList();
            int remainingCapacity = selected.maxActiveCount - selected.activeInstances.Count;
            if (remainingCapacity <= 0) return;
            count = Mathf.Min(count, remainingCapacity);
        }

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
