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

    [Header("FFT (Beat) Senkronizasyonu")]
    [Tooltip("Açıkken uyarı halkası kapandığında mermiyi sıradaki ilk beat (Kick veya Hi-Hat) vuruşuyla ateşler")]
    public bool syncShotWithBeat = true;
    public float maxBeatWaitWindow = 0.32f;

    [Header("Temas Hasarı")]
    public int contactDamage = 12;
    public float contactDamageInterval = 0.75f;

    private float nextAttackTime;
    private float nextContactDamageTime;
    private bool isChargingAttack = false;
    private bool beatReceived = false;

    private void OnEnable()
    {
        GameEvents.OnKickHit += HandleBeatHit;
        GameEvents.OnHiHatHit += HandleBeatHit;
    }

    private void OnDisable()
    {
        GameEvents.OnKickHit -= HandleBeatHit;
        GameEvents.OnHiHatHit -= HandleBeatHit;
    }

    private void HandleBeatHit()
    {
        beatReceived = true;
    }

    protected override void Start()
    {
        base.Start();
        nextAttackTime = Time.time + Random.Range(1f, attackCooldown);

        if (telegraphRing != null)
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

        // 1. Mesafe Kontrolü (Yaklaş / Sabit Dur / Geri Süzül)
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

        // 2. Saldırı Zamanı Kontrolü
        if (!isChargingAttack && Time.time >= nextAttackTime && distance <= maxAttackRange)
        {
            StartCoroutine(TelegraphAndShoot());
        }
    }

    private IEnumerator TelegraphAndShoot()
    {
        isChargingAttack = true;

        if (telegraphRing != null)
        {
            telegraphRing.gameObject.SetActive(true);
            telegraphRing.localScale = Vector3.one * ringStartScale;
        }

        float elapsed = 0f;
        while (elapsed < telegraphDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / telegraphDuration);

            if (telegraphRing != null)
            {
                float currentScale = Mathf.Lerp(ringStartScale, ringEndScale, t);
                telegraphRing.localScale = Vector3.one * currentScale;
            }

            yield return null;
        }

        // Halka merkeze kapandıktan sonra sıradaki beat vuruşuyla senkron ateşle
        if (syncShotWithBeat && maxBeatWaitWindow > 0f)
        {
            beatReceived = false;
            float waitElapsed = 0f;

            while (!beatReceived && waitElapsed < maxBeatWaitWindow)
            {
                waitElapsed += Time.deltaTime;
                yield return null;
            }
        }

        if (telegraphRing != null)
        {
            telegraphRing.gameObject.SetActive(false);
        }

        FireBullets();

        nextAttackTime = Time.time + attackCooldown;
        isChargingAttack = false;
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
