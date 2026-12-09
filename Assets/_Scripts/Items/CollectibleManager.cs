using System.Collections.Generic;
using UnityEngine;

public class CollectibleManager : MonoBehaviour
{
    public static CollectibleManager Instance;

    [Header("Opsiyonel Özel Prefab'lar (Boşsa Otomatik İkonlu Oluşturulur)")]
    public GameObject healPickupPrefab;
    public GameObject magnetPickupPrefab;

    [Header("Can (Heal) Bağımsız Alan Doğma Ayarları")]
    public bool enablePeriodicHealSpawns = true;
    public float healMinSpawnInterval = 65f;
    public float healMaxSpawnInterval = 95f;
    [Min(1)] public int maxActiveHeals = 3;

    [Header("Mıknatıs (Magnet) Bağımsız Alan Doğma Ayarları")]
    public bool enablePeriodicMagnetSpawns = true;
    public float magnetMinSpawnInterval = 75f;
    public float magnetMaxSpawnInterval = 110f;
    [Min(1)] public int maxActiveMagnets = 2;

    [Header("Doğma Mesafesi (Oyuncuların Yakınında, Arena İçinde)")]
    public float minSpawnDistanceFromPlayer = 4.5f;
    public float maxSpawnDistanceFromPlayer = 10.5f;
    public float arenaWallMargin = 2f;

    [Header("Varsayılan Etki Değerleri")]
    public int defaultHealAmount = 25;
    public float defaultMagnetPullSpeed = 22f;
    public float defaultLifetime = 45f;

    private float nextHealSpawnTime = 0f;
    private float nextMagnetSpawnTime = 0f;
    private bool hasScheduledFirstSpawns = false;

    private readonly List<GameObject> activeHeals = new List<GameObject>();
    private readonly List<GameObject> activeMagnets = new List<GameObject>();

    public static CollectibleManager EnsureInstance()
    {
        if (Instance == null)
        {
            Instance = FindFirstObjectByType<CollectibleManager>();
            if (Instance == null)
            {
                GameObject go = new GameObject("CollectibleManager");
                Instance = go.AddComponent<CollectibleManager>();
            }
        }
        return Instance;
    }

    void Awake()
    {
        if (Instance == null) Instance = this;
        else if (Instance != this) Destroy(gameObject);
    }

    void Update()
    {
        if (GameManager.Instance == null || GameManager.Instance.currentState != GameManager.GameState.Playing)
            return;

        if (!hasScheduledFirstSpawns)
        {
            hasScheduledFirstSpawns = true;
            // İki collectible türü birbirinden tamamen bağımsız zamanlayıcılarla başlar
            nextHealSpawnTime = Time.time + Random.Range(healMinSpawnInterval * 0.7f, healMaxSpawnInterval * 0.85f);
            nextMagnetSpawnTime = Time.time + Random.Range(magnetMinSpawnInterval * 0.7f, magnetMaxSpawnInterval * 0.85f);
            return;
        }

        if (enablePeriodicHealSpawns && Time.time >= nextHealSpawnTime)
        {
            TrySpawnPeriodic(CollectibleType.Heal);
            nextHealSpawnTime = Time.time + Random.Range(healMinSpawnInterval, Mathf.Max(healMinSpawnInterval, healMaxSpawnInterval));
        }

        if (enablePeriodicMagnetSpawns && Time.time >= nextMagnetSpawnTime)
        {
            TrySpawnPeriodic(CollectibleType.Magnet);
            nextMagnetSpawnTime = Time.time + Random.Range(magnetMinSpawnInterval, Mathf.Max(magnetMinSpawnInterval, magnetMaxSpawnInterval));
        }
    }

    private void TrySpawnPeriodic(CollectibleType type)
    {
        if (!HasCapacityFor(type)) return;

        Vector2 spawnPos = GetSafeSpawnPositionNearPlayers();
        SpawnCollectible(type, spawnPos);
    }

    public static GameObject SpawnCollectible(CollectibleType type, Vector2 position, GameObject overridePrefab = null)
    {
        CollectibleManager manager = EnsureInstance();
        return manager.SpawnCollectibleInternal(type, position, overridePrefab);
    }

    private GameObject SpawnCollectibleInternal(CollectibleType type, Vector2 position, GameObject overridePrefab)
    {
        if (!HasCapacityFor(type)) return null;

        Vector2 safePos = ClampInsideArenaBounds(position);
        GameObject prefabToUse = overridePrefab;

        if (prefabToUse == null)
        {
            prefabToUse = (type == CollectibleType.Heal) ? healPickupPrefab : magnetPickupPrefab;
        }

        GameObject spawned;
        if (prefabToUse != null)
        {
            spawned = Instantiate(prefabToUse, safePos, Quaternion.identity);
            if (!spawned.TryGetComponent<ArenaCollectible>(out ArenaCollectible existingComp))
            {
                existingComp = spawned.AddComponent<ArenaCollectible>();
            }
            existingComp.Initialize(type);
        }
        else
        {
            string objName = (type == CollectibleType.Heal) ? "HealCollectible" : "MagnetCollectible";
            spawned = new GameObject(objName);
            spawned.transform.position = new Vector3(safePos.x, safePos.y, 0f);

            ArenaCollectible col = spawned.AddComponent<ArenaCollectible>();
            col.healAmount = defaultHealAmount;
            col.magnetPullSpeed = defaultMagnetPullSpeed;
            col.lifetime = defaultLifetime;
            col.Initialize(type);
        }

        List<GameObject> targetList = (type == CollectibleType.Heal) ? activeHeals : activeMagnets;
        targetList.Add(spawned);
        return spawned;
    }

    private bool HasCapacityFor(CollectibleType type)
    {
        if (type == CollectibleType.Heal)
        {
            CleanupList(activeHeals);
            return activeHeals.Count < maxActiveHeals;
        }
        else
        {
            CleanupList(activeMagnets);
            return activeMagnets.Count < maxActiveMagnets;
        }
    }

    private Vector2 GetSafeSpawnPositionNearPlayers()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        Vector2 referenceCenter = Vector2.zero;
        int count = 0;

        foreach (GameObject p in players)
        {
            if (p != null && p.activeInHierarchy)
            {
                referenceCenter += (Vector2)p.transform.position;
                count++;
            }
        }

        if (count > 0)
        {
            referenceCenter /= count;
        }
        else if (Camera.main != null)
        {
            referenceCenter = Camera.main.transform.position;
        }

        for (int attempt = 0; attempt < 8; attempt++)
        {
            float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            float dist = Random.Range(minSpawnDistanceFromPlayer, maxSpawnDistanceFromPlayer);
            Vector2 candidate = ClampInsideArenaBounds(referenceCenter + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * dist);

            Collider2D wallHit = Physics2D.OverlapCircle(candidate, 0.5f);
            if (wallHit == null || !wallHit.CompareTag("Environment"))
            {
                return candidate;
            }
        }

        return ClampInsideArenaBounds(referenceCenter + Random.insideUnitCircle.normalized * minSpawnDistanceFromPlayer);
    }

    private Vector2 ClampInsideArenaBounds(Vector2 pos)
    {
        if (DynamicCamera.Instance != null && DynamicCamera.Instance.enableBounds && DynamicCamera.Instance.currentBounds != null)
        {
            Bounds b = DynamicCamera.Instance.currentBounds.bounds;
            if (b.size.x > arenaWallMargin * 2f && b.size.y > arenaWallMargin * 2f)
            {
                pos.x = Mathf.Clamp(pos.x, b.min.x + arenaWallMargin, b.max.x - arenaWallMargin);
                pos.y = Mathf.Clamp(pos.y, b.min.y + arenaWallMargin, b.max.y - arenaWallMargin);
            }
        }
        return pos;
    }

    private void CleanupList(List<GameObject> list)
    {
        for (int i = list.Count - 1; i >= 0; i--)
        {
            if (list[i] == null)
            {
                list.RemoveAt(i);
            }
        }
    }
}
