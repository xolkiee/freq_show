using UnityEngine;

public class BossAI : EnemyAI
{
    [Header("Agresif Hareket ve Hedefleme")]
    public float chaseSpeed = 5.2f;              // Üstüne yürüme hızı
    public float stopDistance = 2.0f;            // Oyuncunun dibinde duracağı mesafe
    [Tooltip("2 kişilik oyunda diğer oyuncunun ne kadar daha yakın olması gerektiğini belirler")]
    public float targetSwitchMargin = 0.75f;

    [Header("1. Sadece Sağa/Sola Mermiden Kaçma")]
    public float dodgeDetectRadius = 4.6f;       // Yaklaşan mermiyi algılama menzili
    public float dodgeDangerRadius = 1.65f;      // Mermi bu mesafeden yakın geçecekse yan adım atar
    public float dodgeSpeed = 10.5f;             // Yan kaçış hızı
    public float dodgeDuration = 0.18f;          // Yan adım süresi
    public float dodgeCooldown = 1.15f;          // İki kaçış arası bekleme (sürekli kaçmayı önler)

    [Header("2. Yüksek İsabetli Öngörülü Ateş")]
    public GameObject bossBulletPrefab;
    public float fireInterval = 0.65f;           // Ateş etme sıklığı
    public float bulletSpeed = 14f;              // Boss mermisinin hızı
    public int bulletDamage = 15;                // Boss mermisinin vereceği hasar
    [Range(0f, 1.2f)]
    public float predictionWeight = 1f;          // 1 = tam kesişim tahmini
    public float maxPredictionTime = 1.1f;       // Çok uzak mesafede aşırı sapmayı önleyen üst sınır

    [Header("3. FFT (Müzik) Destekli Frekans Halkası Saldırısı")]
    [Tooltip("Açıkken belirli sayıda Kick/Bas vuruşunda bir 360 derece ritmik mermi halkası yayar")]
    public bool enableFftRadialBurst = true;
    [Min(1)] public int kicksPerRadialBurst = 8;
    public int radialBurstBulletCount = 10;
    public float radialBulletSpeed = 8.5f;
    public int radialBulletDamage = 12;
    public float radialBurstMinCooldown = 3.2f;
    [Tooltip("Sub-Bass yoğunluğunda Boss hareket hızının maksimum artış oranı (0.15 = +%15 hız)")]
    [Range(0f, 0.4f)]
    public float maxSubBassSpeedBonus = 0.15f;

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
    private float nextTargetScanTime;

    private int kickCounter = 0;
    private float nextRadialBurstAllowedTime = 0f;
    private float radialAngleStepOffset = 0f;
    private float targetSubSpeedBonus = 0f;
    private float currentSubSpeedBonus = 0f;

    private Transform trackedPlayer;
    private Vector2 lastPlayerPos;
    private Vector2 smoothedPlayerVelocity;

    private int enemyBulletLayer;

    private void OnEnable()
    {
        GameEvents.OnKickHit += HandleKickHit;
        GameEvents.OnSubIntensity += HandleSubIntensity;
    }

    private void OnDisable()
    {
        GameEvents.OnKickHit -= HandleKickHit;
        GameEvents.OnSubIntensity -= HandleSubIntensity;
    }

    protected override void Start()
    {
        base.Start();
        stoppingDistance = stopDistance;
        nextFireTime = Time.time + 0.6f;
        nextRadialBurstAllowedTime = Time.time + 2f;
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
        fireInterval *= 0.72f;
        bulletSpeed *= 1.15f;
        chaseSpeed *= 1.15f;
        dodgeCooldown *= 0.8f;

        kicksPerRadialBurst = Mathf.Max(4, Mathf.RoundToInt(kicksPerRadialBurst * 0.65f));
        radialBurstBulletCount += 4;
        radialBurstMinCooldown *= 0.8f;
    }

    private void HandleSubIntensity(float intensity)
    {
        float normalized = Mathf.Clamp01(intensity / 55f);
        targetSubSpeedBonus = normalized * maxSubBassSpeedBonus;
    }

    private void HandleKickHit()
    {
        if (!enableFftRadialBurst || bossBulletPrefab == null) return;
        if (GameManager.Instance == null || GameManager.Instance.currentState != GameManager.GameState.Playing) return;
        if (Time.time < nextRadialBurstAllowedTime) return;

        kickCounter++;
        if (kickCounter >= Mathf.Max(1, kicksPerRadialBurst))
        {
            kickCounter = 0;
            nextRadialBurstAllowedTime = Time.time + radialBurstMinCooldown;
            FireRadialFrequencyBurst();
        }
    }

    protected override void FixedUpdate()
    {
        UpdateClosestPlayerTarget();

        if (playerTarget == null && !EnsureValidTarget())
        {
            rb.velocity = Vector2.zero;
            return;
        }

        currentSubSpeedBonus = Mathf.Lerp(currentSubSpeedBonus, targetSubSpeedBonus, Time.fixedDeltaTime * 8f);

        UpdatePlayerVelocity();

        // 1. Sadece Sağa/Sola Yan Kaçış Kontrolü
        if (!isDodging && Time.time >= nextDodgeTime)
        {
            TryStartLateralDodge();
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

        // Yüzünü her zaman aktif en yakın oyuncuya kilitli tut
        Vector2 toPlayer = (playerTarget.position - transform.position).normalized;
        rb.rotation = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg - 90f;

        // 2. Tam Kesişim Hesaplı Öngörülü Ateş Etme
        if (Time.time >= nextFireTime && bossBulletPrefab != null)
        {
            ShootPredicted();
            nextFireTime = Time.time + fireInterval;
        }
    }

    // --- 2 KİŞİLİK CO-OP İÇİN EN YAKIN OYUNCUYA ODAKLANMA ---
    private void UpdateClosestPlayerTarget()
    {
        bool currentInvalid = (playerTarget == null || !playerTarget.gameObject.activeInHierarchy);
        if (!currentInvalid && Time.time < nextTargetScanTime) return;

        nextTargetScanTime = Time.time + 0.2f;

        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        Transform bestTarget = null;
        float bestDistSqr = Mathf.Infinity;
        Vector2 bossPos = transform.position;

        for (int i = 0; i < players.Length; i++)
        {
            GameObject p = players[i];
            if (p == null || !p.activeInHierarchy) continue;

            if (p.TryGetComponent<PlayerHealth>(out PlayerHealth ph) && !ph.enabled)
                continue;

            float dSqr = ((Vector2)p.transform.position - bossPos).sqrMagnitude;
            if (dSqr < bestDistSqr)
            {
                bestDistSqr = dSqr;
                bestTarget = p.transform;
            }
        }

        if (bestTarget == null) return;

        if (currentInvalid)
        {
            playerTarget = bestTarget;
        }
        else if (bestTarget != playerTarget)
        {
            float currentDist = Vector2.Distance(bossPos, playerTarget.position);
            float candidateDist = Mathf.Sqrt(bestDistSqr);

            // Yeni oyuncu belirgin şekilde daha yakınsa hedefi ona çevir
            if (candidateDist + targetSwitchMargin < currentDist)
            {
                playerTarget = bestTarget;
            }
        }
    }

    private void UpdatePlayerVelocity()
    {
        if (trackedPlayer != playerTarget)
        {
            trackedPlayer = playerTarget;
            lastPlayerPos = playerTarget.position;
            smoothedPlayerVelocity = Vector2.zero;
            return;
        }

        Vector2 currentPos = playerTarget.position;
        Vector2 rawVelocity = (currentPos - lastPlayerPos) / Time.fixedDeltaTime;
        lastPlayerPos = currentPos;

        // Dash veya ani mikro sapmaların tahmini bozmaması için hızı makul sınırda yumuşat
        if (rawVelocity.magnitude > 16f)
        {
            rawVelocity = rawVelocity.normalized * 16f;
        }

        smoothedPlayerVelocity = Vector2.Lerp(smoothedPlayerVelocity, rawVelocity, Time.fixedDeltaTime * 18f);
    }

    private void MoveAggressively()
    {
        float dist = Vector2.Distance(transform.position, playerTarget.position);
        Vector2 dir = (playerTarget.position - transform.position).normalized;
        float effectiveSpeed = chaseSpeed * (1f + currentSubSpeedBonus);

        if (dist > stopDistance)
        {
            rb.velocity = dir * effectiveSpeed;
        }
        else
        {
            // Dibine girdiğinde geri çekilmeden etrafında yan adımla baskı kurar
            Vector2 strafeDir = new Vector2(-dir.y, dir.x);
            rb.velocity = strafeDir * (effectiveSpeed * 0.6f);
        }
    }

    // --- 1. GERİYE GİTMEYEN SAF SAĞ/SOL MERMİ KAÇIŞI ---
    private void TryStartLateralDodge()
    {
        Vector2 bossPos = transform.position;
        Vector2 toPlayer = ((Vector2)playerTarget.position - bossPos).normalized;
        if (toPlayer.sqrMagnitude < 0.01f) return;

        // Oyuncuya bakış eksenine TAM DİK sağ ve sol yönler (asla geriye götürmez)
        Vector2 lateralRight = new Vector2(toPlayer.y, -toPlayer.x);
        Vector2 lateralLeft = -lateralRight;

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

            float forwardDist = Vector2.Dot(toBoss, bulletDir);
            if (forwardDist < -0.1f) continue;

            Vector2 closestPoint = bulletPos + bulletDir * forwardDist;
            float perpDist = Vector2.Distance(bossPos, closestPoint);

            if (perpDist <= dodgeDangerRadius)
            {
                // Merminin geçeceği noktadan uzaklaşan yan tarafı seç (sağ veya sol)
                Vector2 awayFromBullet = bossPos - closestPoint;
                Vector2 preferredSide;

                if (awayFromBullet.sqrMagnitude < 0.02f)
                {
                    preferredSide = (Random.value > 0.5f) ? lateralRight : lateralLeft;
                }
                else
                {
                    preferredSide = (Vector2.Dot(awayFromBullet, lateralRight) >= 0f) ? lateralRight : lateralLeft;
                }

                Vector2 otherSide = -preferredSide;

                if (IsDirectionBlockedByWall(bossPos, preferredSide, 1.6f) && !IsDirectionBlockedByWall(bossPos, otherSide, 1.6f))
                {
                    dodgeDirection = otherSide;
                }
                else
                {
                    dodgeDirection = preferredSide;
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

    // --- 2. KUADRATİK KESİŞİM HESAPLI ÖNGÖRÜLÜ ATEŞ ---
    private void ShootPredicted()
    {
        if (EnemyBulletPool.Instance == null || bossBulletPrefab == null) return;

        GameObject bulletObj = EnemyBulletPool.Instance.GetBullet(bossBulletPrefab);
        if (bulletObj == null) return;

        Vector2 bossPos = transform.position;
        Vector2 targetPos = playerTarget.position;
        Vector2 predictedPos = CalculateInterceptPoint(bossPos, targetPos, smoothedPlayerVelocity, bulletSpeed);

        Vector2 shootDir = (predictedPos - bossPos).normalized;
        if (shootDir.sqrMagnitude < 0.001f)
            shootDir = (targetPos - bossPos).normalized;

        float angle = Mathf.Atan2(shootDir.y, shootDir.x) * Mathf.Rad2Deg - 90f;
        bulletObj.transform.position = bossPos;
        bulletObj.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        bulletObj.SetActive(true);

        if (bulletObj.TryGetComponent<EnemyBullet>(out EnemyBullet bullet))
        {
            bullet.Fire(shootDir, bulletSpeed, bulletDamage);
        }
    }

    private Vector2 CalculateInterceptPoint(Vector2 shooterPos, Vector2 targetPos, Vector2 targetVel, float projectileSpeed)
    {
        Vector2 scaledVel = targetVel * predictionWeight;
        if (scaledVel.sqrMagnitude < 0.05f || projectileSpeed <= 0.1f)
            return targetPos;

        Vector2 toTarget = targetPos - shooterPos;
        float a = Vector2.Dot(scaledVel, scaledVel) - (projectileSpeed * projectileSpeed);
        float b = 2f * Vector2.Dot(toTarget, scaledVel);
        float c = Vector2.Dot(toTarget, toTarget);

        float interceptTime = -1f;

        if (Mathf.Abs(a) < 0.001f)
        {
            if (Mathf.Abs(b) > 0.001f)
                interceptTime = -c / b;
        }
        else
        {
            float discriminant = (b * b) - (4f * a * c);
            if (discriminant >= 0f)
            {
                float sqrtDisc = Mathf.Sqrt(discriminant);
                float t1 = (-b - sqrtDisc) / (2f * a);
                float t2 = (-b + sqrtDisc) / (2f * a);

                if (t1 > 0f && t2 > 0f) interceptTime = Mathf.Min(t1, t2);
                else if (t1 > 0f) interceptTime = t1;
                else if (t2 > 0f) interceptTime = t2;
            }
        }

        if (interceptTime <= 0f)
        {
            interceptTime = toTarget.magnitude / projectileSpeed;
        }

        interceptTime = Mathf.Clamp(interceptTime, 0f, maxPredictionTime);
        Vector2 predictedPos = targetPos + scaledVel * interceptTime;

        // Oyuncu duvara doğru koşuyorsa tahmin noktasını duvarın arkasında değil duvarda tut
        Vector2 moveDelta = predictedPos - targetPos;
        float moveDist = moveDelta.magnitude;
        if (moveDist > 0.1f)
        {
            RaycastHit2D[] hits = Physics2D.RaycastAll(targetPos, moveDelta.normalized, moveDist);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider != null && hits[i].collider.CompareTag("Environment"))
                {
                    predictedPos = hits[i].point - moveDelta.normalized * 0.25f;
                    break;
                }
            }
        }

        return predictedPos;
    }

    // --- 3. FFT KICK SENKRONLU 360° FREKANS HALKASI ---
    private void FireRadialFrequencyBurst()
    {
        if (EnemyBulletPool.Instance == null || bossBulletPrefab == null) return;

        int count = Mathf.Max(4, radialBurstBulletCount);
        float angleStep = 360f / count;
        Vector2 bossPos = transform.position;

        for (int i = 0; i < count; i++)
        {
            GameObject bulletObj = EnemyBulletPool.Instance.GetBullet(bossBulletPrefab);
            if (bulletObj == null) break;

            float deg = radialAngleStepOffset + (i * angleStep);
            float rad = deg * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            float rotAngle = deg - 90f;

            bulletObj.transform.position = bossPos;
            bulletObj.transform.rotation = Quaternion.Euler(0f, 0f, rotAngle);
            bulletObj.SetActive(true);

            if (bulletObj.TryGetComponent<EnemyBullet>(out EnemyBullet bullet))
            {
                bullet.Fire(dir, radialBulletSpeed, radialBulletDamage);
            }
        }

        radialAngleStepOffset = (radialAngleStepOffset + (angleStep * 0.5f)) % 360f;

        if (GameFeelManager.Instance != null)
        {
            GameFeelManager.Instance.ShakeCamera(0.12f, 0.1f);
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