using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class EnemySpawnOption
{
    public string name;
    public GameObject prefab;
    [Range(1, 100)]
    public int spawnWeight = 50;

    [Header("Toplu Doğma (Sürü) Miktarı")]
    public int minGroupCount = 1;
    public int maxGroupCount = 1;
}

public class EnemySpawner : MonoBehaviour
{
    [Header("Çoklu Düşman Listesi")]
    public List<EnemySpawnOption> enemyTypes = new List<EnemySpawnOption>();

    [Header("Temel Üretim Ayarları")]
    public float baseSpawnInterval = 2.5f;
    public float minSpawnInterval = 0.5f;
    public float spawnOffset = 2f;
    public float groupSpreadRadius = 1.5f; // Sürü üyelerinin birbirinden ne kadar dağınık doğacağı

    [Header("Zorluk (Escalating Chaos) Ayarları")]
    public float difficultyIncreaseTimer = 10f;
    public float decreaseAmount = 0.15f;

    [Header("FFT (Müzik) Bağlantısı")]
    public float fftMultiplier = 1f;

    private float nextSpawnTime;
    private float nextDifficultyIncrease;
    private Camera mainCam;

    void OnEnable()
    {
        GameEvents.OnKickHit += HandleKickSpawn;
        GameEvents.OnSubIntensity += AdjustMultiplier;
    }

    void OnDisable()
    {
        GameEvents.OnKickHit -= HandleKickSpawn;
        GameEvents.OnSubIntensity -= AdjustMultiplier;
    }

    void Start()
    {
        mainCam = Camera.main;
        nextSpawnTime = Time.time + GetCurrentSpawnInterval();
        nextDifficultyIncrease = Time.time + difficultyIncreaseTimer;
    }

    void Update()
    {
        if (GameManager.Instance == null || GameManager.Instance.currentState != GameManager.GameState.Playing) return;

        if (Time.time >= nextDifficultyIncrease)
        {
            IncreaseDifficulty();
            nextDifficultyIncrease = Time.time + difficultyIncreaseTimer;
        }

        if (Time.time >= nextSpawnTime)
        {
            SpawnEnemyOutsideCamera();
            nextSpawnTime = Time.time + GetCurrentSpawnInterval();
        }
    }

    private void HandleKickSpawn()
    {
        if (GameManager.Instance != null && GameManager.Instance.currentState == GameManager.GameState.Playing)
        {
            SpawnEnemyOutsideCamera();
        }
    }

    private void AdjustMultiplier(float intensity)
    {
        fftMultiplier = Mathf.Clamp(1f - (intensity / 100f), 0.2f, 1f);
    }

    void IncreaseDifficulty()
    {
        if (baseSpawnInterval > minSpawnInterval)
        {
            baseSpawnInterval -= decreaseAmount;
            baseSpawnInterval = Mathf.Max(baseSpawnInterval, minSpawnInterval);
        }
    }

    public float GetCurrentSpawnInterval()
    {
        float finalInterval = baseSpawnInterval * fftMultiplier;
        return Mathf.Max(finalInterval, 0.1f);
    }

    EnemySpawnOption GetWeightedRandomOption()
    {
        if (enemyTypes == null || enemyTypes.Count == 0) return null;

        int totalWeight = 0;
        foreach (var enemy in enemyTypes)
        {
            if (enemy.prefab != null)
                totalWeight += enemy.spawnWeight;
        }

        if (totalWeight <= 0) return null;

        int randomRoll = Random.Range(0, totalWeight);
        int cumulative = 0;

        foreach (var enemy in enemyTypes)
        {
            if (enemy.prefab == null) continue;
            cumulative += enemy.spawnWeight;
            if (randomRoll < cumulative)
            {
                return enemy;
            }
        }

        return null;
    }

    void SpawnEnemyOutsideCamera()
    {
        if (mainCam == null) return;

        EnemySpawnOption selected = GetWeightedRandomOption();
        if (selected == null || selected.prefab == null) return;

        float camHeight = mainCam.orthographicSize;
        float camWidth = camHeight * mainCam.aspect;
        Vector2 camPos = mainCam.transform.position;

        int edge = Random.Range(0, 4);
        Vector2 baseSpawnPos = Vector2.zero;

        switch (edge)
        {
            case 0: baseSpawnPos = new Vector2(Random.Range(camPos.x - camWidth, camPos.x + camWidth), camPos.y + camHeight + spawnOffset); break;
            case 1: baseSpawnPos = new Vector2(Random.Range(camPos.x - camWidth, camPos.x + camWidth), camPos.y - camHeight - spawnOffset); break;
            case 2: baseSpawnPos = new Vector2(camPos.x + camWidth + spawnOffset, Random.Range(camPos.y - camHeight, camPos.y + camHeight)); break;
            case 3: baseSpawnPos = new Vector2(camPos.x - camWidth - spawnOffset, Random.Range(camPos.y - camHeight, camPos.y + camHeight)); break;
        }

        int count = Random.Range(selected.minGroupCount, selected.maxGroupCount + 1);
        for (int i = 0; i < count; i++)
        {
            Vector2 scatter = (count > 1) ? Random.insideUnitCircle * groupSpreadRadius : Vector2.zero;
            Instantiate(selected.prefab, baseSpawnPos + scatter, Quaternion.identity);
        }
    }
}