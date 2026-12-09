using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class BossEncounterManager : MonoBehaviour
{
    public static BossEncounterManager Instance;

    [Header("Boss ve Doğma Ayarları")]
    public GameObject bossPrefab;
    [Tooltip("Oyuncudan kaç birim uzakta doğacağını belirler")]
    public float spawnDistanceFromPlayer = 6f;
    [Tooltip("Boş bırakırsan oyuncudan belli bir mesafe uzakta doğar")]
    public Transform bossSpawnPoint;

    [Header("Müzik Bitişi & İlerleme Bağlantısı")]
    [Tooltip("Arena müziği bittiğinde otomatik olarak Boss savaşını başlatır")]
    public bool triggerBossWhenMusicEnds = true;
    [Tooltip("Boss yenildikten kaç saniye sonra Demo Tamamlandı ekranının açılacağı")]
    public float victoryScreenDelay = 1.2f;
    [Tooltip("Opsiyonel: Arena şarkısının ilerleyişini (Boss'a kalan süreyi) gösteren UI Slider")]
    public Slider arenaTrackProgressSlider;

    [Header("Sahne Referansları")]
    public EnemySpawner enemySpawner;
    public bool clearSmallEnemiesOnSpawn = true;

    [Header("Test Tetikleyicileri")]
    [Tooltip("Oyun içindeyken B tuşuna basınca boss savaşını erken başlatır")]
    public bool allowKeyboardTestTrigger = true;

    [Header("Boss UI (Opsiyonel)")]
    public GameObject bossHealthBarPanel;
    public Slider bossHealthSlider;

    private bool bossActive = false;
    private bool encounterCompleted = false;
    private GameObject currentBossInstance;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    void OnEnable()
    {
        GameEvents.OnArenaTrackFinished += HandleArenaTrackFinished;
        GameEvents.OnArenaTrackProgress += HandleArenaTrackProgress;
    }

    void OnDisable()
    {
        GameEvents.OnArenaTrackFinished -= HandleArenaTrackFinished;
        GameEvents.OnArenaTrackProgress -= HandleArenaTrackProgress;
    }

    void Start()
    {
        if (bossHealthBarPanel != null)
            bossHealthBarPanel.SetActive(false);

        if (arenaTrackProgressSlider != null)
        {
            arenaTrackProgressSlider.minValue = 0f;
            arenaTrackProgressSlider.maxValue = 1f;
            arenaTrackProgressSlider.value = 0f;
        }
    }

    void Update()
    {
        if (!allowKeyboardTestTrigger || bossActive || encounterCompleted) return;

        if (GameManager.Instance != null && GameManager.Instance.currentState == GameManager.GameState.Playing)
        {
            if (Keyboard.current != null && Keyboard.current.bKey.wasPressedThisFrame)
            {
                StartBossEncounter();
            }
        }
    }

    private void HandleArenaTrackProgress(float progress01)
    {
        if (arenaTrackProgressSlider != null && !bossActive)
        {
            arenaTrackProgressSlider.value = progress01;
        }
    }

    private void HandleArenaTrackFinished()
    {
        if (!triggerBossWhenMusicEnds || bossActive || encounterCompleted) return;
        StartBossEncounter();
    }

    public void StartBossEncounter()
    {
        if (bossActive || encounterCompleted || bossPrefab == null) return;

        bossActive = true;
        Debug.Log(">>> BOSS SAVAŞI BAŞLIYOR: Arena müziği tamamlandı, Boss uyanıyor!");

        // 0. Boss müziğine (veya henüz yoksa döngüdeki Arena müziğine) geç
        if (MusicManager.Instance != null)
        {
            MusicManager.Instance.SwitchToBossMusic();
        }

        if (arenaTrackProgressSlider != null)
        {
            arenaTrackProgressSlider.gameObject.SetActive(false);
        }

        // 1. Normal dalga düşman üretimini durdur
        if (enemySpawner != null)
        {
            enemySpawner.enabled = false;
        }

        // 2. Sahnedeki mevcut normal düşmanları ve tüm düşman mermilerini temizle
        if (clearSmallEnemiesOnSpawn)
        {
            GameObject[] activeEnemies = GameObject.FindGameObjectsWithTag("Enemy");
            foreach (GameObject enemy in activeEnemies)
            {
                Destroy(enemy);
            }

            ClearAllEnemyBullets();
        }

        // 3. Boss'u oyunculardan güvenli bir mesafe uzakta oluştur
        Vector3 spawnPos = GetSafeSpawnPositionNearPlayer();
        currentBossInstance = Instantiate(bossPrefab, spawnPos, Quaternion.identity);

        // 4. Boss doğuşunda hafif kamera sarsıntısı (Hitstop yok, sadece screen shake)
        if (GameFeelManager.Instance != null)
        {
            GameFeelManager.Instance.ShakeCamera(0.35f, 0.25f);
        }

        // 5. Boss Can Barı UI varsa aç ve bağla
        if (bossHealthBarPanel != null)
        {
            bossHealthBarPanel.SetActive(true);
        }

        if (currentBossInstance.TryGetComponent<BossHealth>(out BossHealth bh) && bossHealthSlider != null)
        {
            bh.healthSlider = bossHealthSlider;
            bossHealthSlider.maxValue = bh.maxHealth;
            bossHealthSlider.value = bh.maxHealth;
        }
    }

    private void ClearAllEnemyBullets()
    {
        if (EnemyBulletPool.Instance != null)
        {
            EnemyBulletPool.Instance.DeactivateAllBullets();
        }

        EnemyBullet[] remainingBullets = FindObjectsByType<EnemyBullet>(FindObjectsSortMode.None);
        foreach (EnemyBullet bullet in remainingBullets)
        {
            if (bullet != null && bullet.gameObject.activeInHierarchy)
            {
                bullet.gameObject.SetActive(false);
            }
        }
    }

    private Vector3 GetSafeSpawnPositionNearPlayer()
    {
        if (bossSpawnPoint != null)
            return bossSpawnPoint.position;

        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        if (players == null || players.Length == 0)
            return Vector3.zero;

        // Co-op'ta hayattaki oyuncuların orta noktasını referans al
        Vector2 centerPos = Vector2.zero;
        int validCount = 0;
        foreach (GameObject p in players)
        {
            if (p != null && p.activeInHierarchy)
            {
                centerPos += (Vector2)p.transform.position;
                validCount++;
            }
        }

        if (validCount == 0) return Vector3.zero;
        centerPos /= validCount;

        float startAngle = Random.Range(0f, 360f);

        for (int i = 0; i < 8; i++)
        {
            float angle = (startAngle + i * 45f) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

            RaycastHit2D hit = Physics2D.Raycast(centerPos, dir, spawnDistanceFromPlayer + 1.5f);
            if (hit.collider == null || !hit.collider.CompareTag("Environment"))
            {
                Vector2 targetPos = ClampInsideArena(centerPos + dir * spawnDistanceFromPlayer);
                return new Vector3(targetPos.x, targetPos.y, 0f);
            }
        }

        Vector2 fallback = ClampInsideArena(centerPos + Vector2.up * 3f);
        return new Vector3(fallback.x, fallback.y, 0f);
    }

    private Vector2 ClampInsideArena(Vector2 pos)
    {
        if (DynamicCamera.Instance != null && DynamicCamera.Instance.enableBounds && DynamicCamera.Instance.currentBounds != null)
        {
            Bounds b = DynamicCamera.Instance.currentBounds.bounds;
            float margin = 2f;
            if (b.size.x > margin * 2f && b.size.y > margin * 2f)
            {
                pos.x = Mathf.Clamp(pos.x, b.min.x + margin, b.max.x - margin);
                pos.y = Mathf.Clamp(pos.y, b.min.y + margin, b.max.y - margin);
            }
        }
        return pos;
    }

    public void OnBossDefeated()
    {
        bossActive = false;
        encounterCompleted = true;
        ClearAllEnemyBullets();
        Debug.Log(">>> BOSS YENİLDİ! Demo tamamlandı!");

        if (bossHealthBarPanel != null)
        {
            bossHealthBarPanel.SetActive(false);
        }

        StartCoroutine(VictorySequenceRoutine());
    }

    private IEnumerator VictorySequenceRoutine()
    {
        if (victoryScreenDelay > 0f)
        {
            yield return new WaitForSeconds(victoryScreenDelay);
        }

        if (GameManager.Instance != null && GameManager.Instance.currentState == GameManager.GameState.Playing)
        {
            GameManager.Instance.ChangeState(GameManager.GameState.Victory);
        }
    }
}
