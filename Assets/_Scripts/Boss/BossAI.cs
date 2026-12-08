using UnityEngine;

public class BossAI : EnemyAI
{
    [Header("Agresif Hareket Ayarları")]
    public float chaseSpeed = 4.8f;          // Üstüne yürüme hızı
    public float stopDistance = 2.2f;        // Oyuncunun dibinde duracağı mesafe

    [Header("1. Gelişmiş Mermiden Kaçma (Dodge)")]
    public float dodgeDetectRadius = 6f;     // Yaklaşan mermiyi algılama menzili
    public float dodgeDangerRadius = 2.3f;   // Mermi boss'un merkezine bu mesafeden yakın geçecekse kaçar (köşeler dahil)
    public float dodgeSpeed = 11.5f;         // Yan kaçış hızı
    public float dodgeDuration = 0.22f;      // Kaçış hamlesinin süresi
    public float dodgeCooldown = 0.45f;      // İki kaçış arası bekleme (düşük = daha sık kaçar)

    [Header("2. Hızlı ve Öngörülü Ateş Etme")]
    public GameObject bossBulletPrefab;
    public float fireInterval = 0.65f;       // Ateş etme sıklığı
    public float bulletSpeed = 13f;          // Boss mermisinin hızı
    public int bulletDamage = 15;            // Boss mermisinin vereceği hasar
    [Range(0f, 1.2f)]
    public float predictionWeight = 1f;      // 1 = tam yön tahmini

    [Header("Temas Hasarı")]
    public int contactDamage = 10;
    public float contactDamageInterval = 0.8f;

    private BossHealth bossHealth;
    private bool isDodging = false;
    private Vector2 dodgeDirection;
    private float dodgeEndTime;
    private float nextDodgeTime;
    private float nextFireTime;
    private float nextContactDamageTime;

    private Transform trackedPlayer;
    private Vector2 lastPlayerPos;
    private Vector2 estimatedPlayerVelocity;

    private int enemyBulletLayer;

    protected override void Start()
    {
        base.Start();
        stoppingDistance = stopDistance;
        nextFireTime = Time.time + 0.6f;
        enemyBulletLayer = LayerMask.NameToLayer("EnemyBullet");

        bossHealth = GetComponent<BossHealth>();
        if (bossHealth != null)
        {
            bossHealth.OnPhase2Started += HandlePhase2;
        }
    }

    private void OnDestroy()
    {
        if (bossHealth != null)
        {
            bossHealth.OnPhase2Started -= HandlePhase2;
        }
    }

    private void HandlePhase2()
    {
        // Can %50 altına inince daha da agresifleşir
        fireInterval *= 0.72f;
        bulletSpeed *= 1.15f;
        chaseSpeed *= 1.15f;
        dodgeCooldown *= 0.75f;
    }

    protected override void FixedUpdate()
    {
        if (playerTarget == null)
        {
            rb.velocity = Vector2.zero;
            return;
        }

        UpdatePlayerVelocity();

        // 1. Mermi Algılama ve Yan Kaçış Kontrolü
        if (!isDodging && Time.time >= nextDodgeTime)
        {
            TryStartDodge();
        }

        if (isDodging)
        {
            rb.velocity = dodgeDirection * dodgeSpeed;
            if (Time.time >= dodgeEndTime)
            {
                isDodging = false;
            }
        }
        else
        {
            MoveAggressively();
        }

        // Yüzünü her zaman oyuncuya dönük tut
        Vector2 toPlayer = (playerTarget.position - transform.position).normalized;
        rb.rotation = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg - 90f;

        // 2. Seri ve Öngörülü Ateş Etme
        if (Time.time >= nextFireTime && bossBulletPrefab != null)
        {
            ShootPredicted();
            nextFireTime = Time.time + fireInterval;
        }
    }

    private void UpdatePlayerVelocity()
    {
        if (trackedPlayer != playerTarget)
        {
            trackedPlayer = playerTarget;
            lastPlayerPos = playerTarget.position;
            estimatedPlayerVelocity = Vector2.zero;
            return;
        }

        Vector2 currentPos = playerTarget.position;
        estimatedPlayerVelocity = (currentPos - lastPlayerPos) / Time.fixedDeltaTime;
        lastPlayerPos = currentPos;
    }

    private void MoveAggressively()
    {
        float dist = Vector2.Distance(transform.position, playerTarget.position);
        Vector2 dir = (playerTarget.position - transform.position).normalized;

        if (dist > stopDistance)
        {
            rb.velocity = dir * chaseSpeed;
        }
        else
        {
            Vector2 strafeDir = new Vector2(-dir.y, dir.x);
            rb.velocity = strafeDir * (chaseSpeed * 0.55f);
        }
    }

    // --- 1. KÖŞE VE ROTA HESAPLI MERMİDEN KAÇMA ---
    private void TryStartDodge()
    {
        Vector2 bossPos = transform.position;
        Collider2D[] nearby = Physics2D.OverlapCircleAll(bossPos, dodgeDetectRadius);

        foreach (Collider2D col in nearby)
        {
            if (col.gameObject == gameObject) continue;
            if (col.gameObject.layer == enemyBulletLayer) continue;
            if (col.CompareTag("Player") || col.CompareTag("Enemy") || col.CompareTag("Environment") || col.CompareTag("ExpGem"))
                continue;

            if (!col.TryGetComponent<Rigidbody2D>(out Rigidbody2D bulletRb)) continue;
            if (bulletRb.velocity.sqrMagnitude < 1f) continue;

            Vector2 bulletPos = col.transform.position;
            Vector2 bulletDir = bulletRb.velocity.normalized;
            Vector2 toBoss = bossPos - bulletPos;

            // Merminin boss hizasına gelene kadar kat edeceği ileri mesafe
            float forwardDist = Vector2.Dot(toBoss, bulletDir);

            // Mermi boss'u çoktan geçtiyse yok say
            if (forwardDist < -0.2f) continue;

            // Mermi bu rotayla devam ederse boss'a en yakın geçeceği nokta
            Vector2 closestPoint = bulletPos + bulletDir * forwardDist;
            float perpDist = Vector2.Distance(bossPos, closestPoint);

            // Mermi boss'un merkezine veya köşelerine tehlikeli derecede yakınsa kaç
            if (perpDist <= dodgeDangerRadius)
            {
                Vector2 perpRight = new Vector2(-bulletDir.y, bulletDir.x);
                Vector2 perpLeft = -perpRight;

                // Merminin geçeceği noktanın tersi yönünü seç (merminin üstüne atlamasın)
                Vector2 awayFromLine = bossPos - closestPoint;
                Vector2 preferredDir;

                if (awayFromLine.sqrMagnitude < 0.02f)
                {
                    // Tam ortasına geliyorsa rastgele sağ veya sol seç
                    preferredDir = (Random.value > 0.5f) ? perpRight : perpLeft;
                }
                else
                {
                    preferredDir = (Vector2.Dot(awayFromLine, perpRight) >= 0f) ? perpRight : perpLeft;
                }

                Vector2 alternateDir = -preferredDir;

                // Seçilen yönde duvar (Environment) varsa diğer tarafa kaç
                if (IsDirectionBlockedByWall(bossPos, preferredDir, 1.8f) && !IsDirectionBlockedByWall(bossPos, alternateDir, 1.8f))
                {
                    dodgeDirection = alternateDir;
                }
                else
                {
                    dodgeDirection = preferredDir;
                }

                isDodging = true;
                dodgeEndTime = Time.time + dodgeDuration;
                nextDodgeTime = Time.time + dodgeCooldown;
                break;
            }
        }
    }

    private bool IsDirectionBlockedByWall(Vector2 origin, Vector2 dir, float distance)
    {
        RaycastHit2D[] hits = Physics2D.RaycastAll(origin, dir, distance);
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i].collider != null && hits[i].collider.CompareTag("Environment"))
            {
                return true;
            }
        }
        return false;
    }

    // --- 2. ÖNGÖRÜLÜ HIZLI ATEŞ ---
    private void ShootPredicted()
    {
        if (EnemyBulletPool.Instance == null || bossBulletPrefab == null) return;

        GameObject bulletObj = EnemyBulletPool.Instance.GetBullet(bossBulletPrefab);
        if (bulletObj == null) return;

        Vector2 bossPos = transform.position;
        Vector2 targetPos = playerTarget.position;

        float distance = Vector2.Distance(bossPos, targetPos);
        float travelTime = distance / Mathf.Max(1f, bulletSpeed);

        Vector2 predictedPos = targetPos + (estimatedPlayerVelocity * travelTime * predictionWeight);
        Vector2 shootDir = (predictedPos - bossPos).normalized;

        float angle = Mathf.Atan2(shootDir.y, shootDir.x) * Mathf.Rad2Deg - 90f;
        bulletObj.transform.position = bossPos;
        bulletObj.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        bulletObj.SetActive(true);

        if (bulletObj.TryGetComponent<EnemyBullet>(out EnemyBullet bullet))
        {
            bullet.Fire(shootDir, bulletSpeed, bulletDamage);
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

    public override void ApplyKnockback(Vector2 force, float duration)
    {
        // Boss mermilerle geri savrulmaz
    }
}