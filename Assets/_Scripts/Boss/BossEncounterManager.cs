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

    [Header("Sahne Referansları")]
    public EnemySpawner enemySpawner;
    public bool clearSmallEnemiesOnSpawn = true;

    [Header("Test Tetikleyicileri")]
    [Tooltip("Oyun içindeyken B tuşuna basınca boss savaşını başlatır")]
    public bool allowKeyboardTestTrigger = true;

    [Header("Boss UI (Opsiyonel)")]
    public GameObject bossHealthBarPanel;
    public Slider bossHealthSlider;

    private bool bossActive = false;
    private GameObject currentBossInstance;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    void Start()
    {
        if (bossHealthBarPanel != null)
            bossHealthBarPanel.SetActive(false);
    }

    void Update()
    {
        if (!allowKeyboardTestTrigger || bossActive) return;

        if (GameManager.Instance != null && GameManager.Instance.currentState == GameManager.GameState.Playing)
        {
            if (Keyboard.current != null && Keyboard.current.bKey.wasPressedThisFrame)
            {
                StartBossEncounter();
            }
        }
    }

    public void StartBossEncounter()
    {
        if (bossActive || bossPrefab == null) return;

        bossActive = true;
        Debug.Log(">>> BOSS SAVAŞI BAŞLIYOR: Boss uyanıyor!");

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

        // 3. Boss'u oyuncudan belli bir mesafe uzakta oluştur
        Vector3 spawnPos = GetSafeSpawnPositionNearPlayer();
        currentBossInstance = Instantiate(bossPrefab, spawnPos, Quaternion.identity);

        // 4. Boss Can Barı UI varsa aç ve bağla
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
        // 1. Havuzdaki (EnemyBulletPool) tüm mermileri pasife çek
        if (EnemyBulletPool.Instance != null)
        {
            EnemyBulletPool.Instance.DeactivateAllBullets();
        }

        // 2. Havuz dışında Instantiate ile atılmış aktif mermi varsa onları da kapat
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

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null)
            return Vector3.zero;

        Vector2 playerPos = player.transform.position;
        float startAngle = Random.Range(0f, 360f);

        for (int i = 0; i < 8; i++)
        {
            float angle = (startAngle + i * 45f) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

            RaycastHit2D hit = Physics2D.Raycast(playerPos, dir, spawnDistanceFromPlayer + 1f);
            if (hit.collider == null || !hit.collider.CompareTag("Environment"))
            {
                Vector2 targetPos = playerPos + dir * spawnDistanceFromPlayer;
                return new Vector3(targetPos.x, targetPos.y, 0f);
            }
        }

        return new Vector3(playerPos.x, playerPos.y + 2.5f, 0f);
    }

    public void OnBossDefeated()
    {
        bossActive = false;
        ClearAllEnemyBullets(); // Boss öldüğünde havada kalan son mermileri de temizle
        Debug.Log(">>> BOSS YENİLDİ!");

        if (bossHealthBarPanel != null)
        {
            bossHealthBarPanel.SetActive(false);
        }
    }
}