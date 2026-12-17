using System.Collections;
using UnityEngine;

public class RangedEchoAI : EnemyAI
{
    [Header("Mesafe ve Süzülme Ayarları")]
    [Tooltip("Oyuncuya bu mesafeye kadar yaklaşır")]
    public float preferredDistance = 7f;
    [Tooltip("Oyuncu bu mesafeden fazla yaklaşırsa geri süzülür")]
    public float retreatDistance = 4f;
    public float retreatSpeedMultiplier = 0.6f;

    [Header("Daralan Uyarı Halkası (Telegraph)")]
    [Tooltip("Prefab içine alt obje olarak eklenen parlak halka")]
    public Transform telegraphRing;
    public float telegraphDuration = 0.8f;
    public float ringStartScale = 2.2f;
    public float ringEndScale = 0.15f;

    [Header("Kırık Yankı Mermi Ayarları")]
    [Tooltip("Bu düşmana özel hazırlanan mermi prefab'ı")]
    public GameObject rangedBulletPrefab;
    public Transform firePoint;
    public float attackCooldown = 2.5f;
    public float maxAttackRange = 13f;

    [Tooltip("Tek seferde atılacak mermi sayısı (1 = tekli keskin atış, 3 = yelpaze)")]
    public int bulletCount = 1;
    public float spreadAngle = 15f;

    [Header("FFT (Snare / Mid) Ortak Senkron Ateşleme")]
    [Tooltip("Sahadaki tüm Default düşmanlar her kaç Snare/Mid vuruşunda bir AYNI ANDA ateş eder (Örn: 2 veya 4)")]
    [Min(2)] public int snareBeatsPerVolley = 4;
    [Tooltip("Yeni doğan düşmanın doğar doğmaz anında mermi atmaması için kısa hazırlık süresi (sn)")]
    public float spawnWarmupTime = 0.45f;
    [Tooltip("Uyarı halkasının atıştan önceki daralma süresi (sn)")]
    public float preFireTelegraphTime = 0.35f;

    // Eski Inspector alanlarıyla uyumluluk için korunur
    [HideInInspector] public bool syncShotWithBeat = true;
    [HideInInspector] public float maxBeatWaitWindow = 0.32f;

    [Header("Temas Hasarı")]
    public int contactDamage = 12;
    public float contactDamageInterval = 0.75f;

    private float readyToFireTime;
    private float nextContactDamageTime;
    private bool isTelegraphing = false;
    private float telegraphElapsed = 0f;

    private void OnEnable()
    {
        GameEvents.OnSnareMidBeat += HandleSnareMidBeat;
    }

    private void OnDisable()
    {
        GameEvents.OnSnareMidBeat -= HandleSnareMidBeat;
    }

    protected override void Start()
    {
        base.Start();
        readyToFireTime = Time.time + spawnWarmupTime;

        if (telegraphRing == null)
        {
            telegraphRing = transform.Find("TelegraphRing");
        }

        if (telegraphRing != null)
        {
            telegraphRing.gameObject.SetActive(false);
        }
    }

    void Update()
    {
        if (!isTelegraphing || telegraphRing == null) return;

        telegraphElapsed += Time.deltaTime;
        float dur = Mathf.Max(0.1f, preFireTelegraphTime);
        float t = Mathf.Clamp01(telegraphElapsed / dur);
        telegraphRing.localScale = Vector3.one * Mathf.Lerp(ringStartScale, ringEndScale, t);
    }

    private void HandleSnareMidBeat(int globalBeatCount)
    {
        if (GameManager.Instance == null || GameManager.Instance.currentState != GameManager.GameState.Playing)
            return;

        if (Time.time < readyToFireTime) return;
        if (!EnsureValidTarget()) return;

        float distance = Vector2.Distance(transform.position, playerTarget.position);
        if (distance > maxAttackRange)
        {
            StopTelegraphVisual();
            return;
        }

        int interval = Mathf.Max(2, snareBeatsPerVolley);
        int phase = globalBeatCount % interval;

        // Atıştan 1 Snare vuruşu önce sahadaki tüm aktif Default düşmanlar aynı anda uyarı halkası açar
        if (phase == interval - 1)
        {
            StartTelegraphVisual();
        }
        else if (phase == 0)
        {
            // Tam ortak Snare/Mid vuruşunda sahadaki tüm Default düşmanlar AYNI ANDA ateş eder
            StopTelegraphVisual();
            FireBullets();
        }
    }

    private void StartTelegraphVisual()
    {
        isTelegraphing = true;
        telegraphElapsed = 0f;
        if (telegraphRing != null)
        {
            telegraphRing.gameObject.SetActive(true);
            telegraphRing.localScale = Vector3.one * ringStartScale;
        }
    }

    private void StopTelegraphVisual()
    {
        isTelegraphing = false;
        if (telegraphRing != null && telegraphRing.gameObject.activeSelf)
        {
            telegraphRing.gameObject.SetActive(false);
        }
    }

    protected override void FixedUpdate()
    {
        if (knockbackTimer > 0)
        {
            knockbackTimer -= Time.fixedDeltaTime;
            return;
        }

        if (!EnsureValidTarget())
        {
            rb.velocity = Vector2.zero;
            return;
        }

        Vector2 toPlayer = (playerTarget.position - transform.position).normalized;
        float distance = Vector2.Distance(transform.position, playerTarget.position);

        // Yüzünü her zaman hedef oyuncuya dönük tut
        float aimAngle = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg - 90f;
        rb.rotation = aimAngle;

        // Mesafe Kontrolü (Yaklaş / Sabit Dur / Geri Süzül)
        if (distance > preferredDistance)
        {
            rb.velocity = toPlayer * moveSpeed;
        }
        else if (distance < retreatDistance)
        {
            rb.velocity = -toPlayer * (moveSpeed * retreatSpeedMultiplier);
        }
        else
        {
            rb.velocity = Vector2.zero;
        }
    }

    private void FireBullets()
    {
        if (rangedBulletPrefab == null || !EnsureValidTarget()) return;

        Vector3 spawnPos = (firePoint != null) ? firePoint.position : transform.position;
        Vector2 dir = (playerTarget.position - spawnPos).normalized;
        float baseAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;

        if (bulletCount <= 1)
        {
            SpawnAndFire(spawnPos, dir, baseAngle);
        }
        else
        {
            float startOffset = -spreadAngle * (bulletCount - 1) / 2f;
            for (int i = 0; i < bulletCount; i++)
            {
                float angle = baseAngle + startOffset + (spreadAngle * i);
                float rad = (angle + 90f) * Mathf.Deg2Rad;
                Vector2 spreadDir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                SpawnAndFire(spawnPos, spreadDir, angle);
            }
        }
    }

    private void SpawnAndFire(Vector3 spawnPos, Vector2 direction, float angle)
    {
        GameObject bulletObj = null;
        if (EnemyBulletPool.Instance != null)
        {
            bulletObj = EnemyBulletPool.Instance.GetBullet(rangedBulletPrefab);
        }

        if (bulletObj != null)
        {
            bulletObj.transform.position = spawnPos;
            bulletObj.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            bulletObj.SetActive(true);
        }
        else
        {
            bulletObj = Instantiate(rangedBulletPrefab, spawnPos, Quaternion.Euler(0f, 0f, angle));
        }

        if (bulletObj.TryGetComponent<EnemyBullet>(out EnemyBullet bullet))
        {
            bullet.Fire(direction);
        }
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Player") && Time.time >= nextContactDamageTime)
        {
            if (collision.gameObject.TryGetComponent<PlayerHealth>(out PlayerHealth ph))
            {
                ph.TakeDamage(contactDamage);
                nextContactDamageTime = Time.time + contactDamageInterval;
            }
        }
    }
}
