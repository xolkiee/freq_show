using System.Collections;
using UnityEngine;

public class BossAI : EnemyAI
{
    [Header("Hareket, Mesafe Koruma ve Hedefleme")]
    public float chaseSpeed = 3.2f;              // Yavaş karakterden (Heavy: 4.4) bir tık yavaş
    public float stopDistance = 6.5f;            // Oyuncunun üzerine yürümek yerine bu mesafede durur
    public float retreatDistance = 4.5f;         // Oyuncu bundan fazla yaklaşırsa hafif geri açılır
    [Tooltip("2 kişilik oyunda diğer oyuncunun ne kadar daha yakın olması gerektiğini belirler")]
    public float targetSwitchMargin = 0.75f;

    [Header("Yakın Dövüş Vuruşu (Çok Yaklaşan Oyuncuyu Geri İter)")]
    public float meleeTriggerRadius = 2.6f;      // Herhangi bir oyuncu bu mesafeye girerse yakın dövüş vurur
    public float meleeCooldown = 1.8f;           // İki yakın dövüş vuruşu arası bekleme
    public float meleePushbackDistance = 3.6f;   // Oyuncuyu geriye itme mesafesi
    public float meleePushbackDuration = 0.18f;  // Geri itme süresi

    [Header("1. Üst Üste Hasar Alınca Yok Olma ve Işınlanma")]
    [Tooltip("Bu pencere içinde belirli sayıda üst üste hasar alırsa yok olup uzağa ışınlanır")]
    public float rapidDamageWindow = 2.0f;
    public int hitsToTriggerTeleport = 5;
    public float teleportCooldown = 6.5f;
    public float minVanishDuration = 1.2f;
    public float maxVanishDuration = 1.8f;
    public float minTeleportDistance = 6.5f;
    public float maxTeleportDistance = 10.5f;
    public float arenaWallMargin = 2.0f;

    [Header("2. Faz 1 (Hızlı Yaylım Ateşi) ve Faz 2 (5'li Öngörülü Yelpaze) Ateş")]
    public GameObject bossBulletPrefab;
    public float phase1FireInterval = 0.36f;     // Faz 1: Çok hızlı tekli yaylım atışı aralığı
    public float phase1ScatterAngle = 14f;       // Oyuncunun mevcut yeri ile gideceği yer arasına eklenen yaylım sapması
    public float fireInterval = 0.68f;           // Faz 2: 5'li yelpaze atış aralığı
    public float bulletSpeed = 7.4f;             // Boss mermisinin hızı
    public float bulletLifeTime = 5.0f;          // Boss mermisinin havada kalma süresi
    public int bulletDamage = 20;                // Boss mermisinin vereceği yüksek hasar
    public int phase2BurstCount = 5;             // Faz 2: 5'li yelpaze
    public float aimedSpreadAngle = 12f;         // Mermiler arası açı (derece)
    [Range(0f, 1.2f)]
    public float predictionWeight = 0.78f;
    public float maxPredictionTime = 0.85f;

    [Header("3. FFT (Müzik) Destekli Frekans Halkası Saldırısı")]
    [Tooltip("Açıkken belirli sayıda Kick/Bas vuruşunda bir 360 derece ritmik mermi halkası yayar")]
    public bool enableFftRadialBurst = true;
    [Min(1)] public int kicksPerRadialBurst = 5;
    public int radialBurstBulletCount = 14;
    public float radialBulletSpeed = 5.4f;
    public float radialBulletLifeTime = 5.2f;
    public int radialBulletDamage = 15;
    public float radialBurstMinCooldown = 2.6f;
    [Tooltip("Sub-Bass yoğunluğunda Boss hareket hızının maksimum artış oranı (0.15 = +%15 hız)")]
    [Range(0f, 0.5f)]
    public float maxSubBassSpeedBonus = 0.15f;

    [Header("Temas Hasarı")]
    public int contactDamage = 16;
    public float contactDamageInterval = 0.7f;

    private BossHealth bossHealth;
    private bool isPhase2 = false;
    private bool isVanished = false;
    private int consecutiveHitCount = 0;
    private float lastHitTime = -99f;
    private float nextTeleportAllowedTime = 0f;

    private SpriteRenderer[] cachedRenderers;
    private Collider2D[] cachedColliders;

    private float nextFireTime;
    private float nextMeleeTime;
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
        nextTeleportAllowedTime = Time.time + 2.5f;

        cachedRenderers = GetComponentsInChildren<SpriteRenderer>(true);
        cachedColliders = GetComponentsInChildren<Collider2D>(true);

        bossHealth = GetComponent<BossHealth>();
        if (bossHealth != null)
        {
            bossHealth.OnPhase2Started += HandlePhase2;
            bossHealth.OnBossDamaged += HandleBossDamaged;
        }
    }

    private void OnDestroy()
    {
        if (bossHealth != null)
        {
            bossHealth.OnPhase2Started -= HandlePhase2;
            bossHealth.OnBossDamaged -= HandleBossDamaged;
        }
    }

    private void HandleBossDamaged(int damage)
    {
        if (isVanished || Time.time < nextTeleportAllowedTime) return;

        if (Time.time - lastHitTime > rapidDamageWindow)
        {
            consecutiveHitCount = 0;
        }

        lastHitTime = Time.time;
        consecutiveHitCount++;

        if (consecutiveHitCount >= Mathf.Max(1, hitsToTriggerTeleport))
        {
            consecutiveHitCount = 0;
            StartCoroutine(VanishAndTeleportRoutine());
        }
    }

    private IEnumerator VanishAndTeleportRoutine()
    {
        isVanished = true;
        rb.velocity = Vector2.zero;

        // 1. Yok olma efekti ve görsel/collider gizleme
        CombatVfxHelper.SpawnExpandingRing(transform.position, 2.8f, new Color(0.75f, 0.2f, 1f, 0.9f), 0.25f, 0.16f);
        SetBossPresence(false);

        float vanishTime = Random.Range(minVanishDuration, maxVanishDuration);
        float warnDuration = Mathf.Min(0.45f, vanishTime * 0.4f);
        float silentWait = Mathf.Max(0.1f, vanishTime - warnDuration);

        yield return new WaitForSeconds(silentWait);

        // 2. Ortaya çıkacağı noktayı seç (oyuncudan belirli mesafe uzakta, arena içinde) ve uyarı halkası göster
        Vector2 targetPos = PickTeleportDestination();
        CombatVfxHelper.SpawnExpandingRing(targetPos, 2.4f, new Color(1f, 0.25f, 0.45f, 0.9f), warnDuration, 0.14f);

        yield return new WaitForSeconds(warnDuration);

        // 3. Işınlan ve tekrar belir
        transform.position = new Vector3(targetPos.x, targetPos.y, transform.position.z);
        SetBossPresence(true);
        CombatVfxHelper.SpawnExpandingRing(targetPos, 3.2f, new Color(0.9f, 0.25f, 1f, 0.95f), 0.25f, 0.18f);

        if (GameFeelManager.Instance != null)
        {
            GameFeelManager.Instance.ShakeCamera(0.15f, 0.12f);
        }

        nextFireTime = Time.time + 0.35f;
        nextTeleportAllowedTime = Time.time + teleportCooldown;
        isVanished = false;
    }

    private void SetBossPresence(bool visible)
    {
        if (cachedRenderers != null)
        {
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                if (cachedRenderers[i] != null) cachedRenderers[i].enabled = visible;
            }
        }
        if (cachedColliders != null)
        {
            for (int i = 0; i < cachedColliders.Length; i++)
            {
                if (cachedColliders[i] != null) cachedColliders[i].enabled = visible;
            }
        }
    }

    private Vector2 PickTeleportDestination()
    {
        Vector2 anchor = playerTarget != null ? (Vector2)playerTarget.position : (Vector2)transform.position;

        for (int attempt = 0; attempt < 16; attempt++)
        {
            float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            float dist = Random.Range(minTeleportDistance, maxTeleportDistance);
            Vector2 candidate = anchor + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * dist;
            Vector2 clamped = ClampInsideArenaBounds(candidate);

            if (Vector2.Distance(clamped, anchor) >= minTeleportDistance * 0.7f)
            {
                return clamped;
            }
        }

        return ClampInsideArenaBounds(anchor + Random.insideUnitCircle.normalized * minTeleportDistance);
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

        if (minX > maxX || minY > maxY) return position;

        return new Vector2(Mathf.Clamp(position.x, minX, maxX), Mathf.Clamp(position.y, minY, maxY));
    }

    private void HandlePhase2()
    {
        isPhase2 = true;
        bulletSpeed *= 1.08f;
        chaseSpeed *= 1.15f;

        kicksPerRadialBurst = Mathf.Max(3, Mathf.RoundToInt(kicksPerRadialBurst * 0.6f));
        radialBurstBulletCount += 6;
        radialBurstMinCooldown *= 0.75f;
        radialBulletSpeed *= 1.12f;

        // Faz 2'ye girerken anında bir 360 derece şok mermi halkası patlat
        if (!isVanished)
        {
            FireRadialFrequencyBurst();
        }
    }

    private void HandleSubIntensity(float intensity)
    {
        float normalized = Mathf.Clamp01(intensity / 55f);
        targetSubSpeedBonus = normalized * maxSubBassSpeedBonus;
    }

    private void HandleKickHit()
    {
        if (isVanished || !enableFftRadialBurst || bossBulletPrefab == null) return;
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
        if (isVanished)
        {
            rb.velocity = Vector2.zero;
            return;
        }

        UpdateClosestPlayerTarget();

        if (playerTarget == null && !EnsureValidTarget())
        {
            rb.velocity = Vector2.zero;
            return;
        }

        currentSubSpeedBonus = Mathf.Lerp(currentSubSpeedBonus, targetSubSpeedBonus, Time.fixedDeltaTime * 8f);

        UpdatePlayerVelocity();
        MoveWithSpacing();
        TryMeleeKnockbackNearbyPlayer();

        // Yüzünü her zaman aktif en yakın oyuncuya kilitli tut
        Vector2 toPlayer = (playerTarget.position - transform.position).normalized;
        rb.rotation = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg - 90f;

        // Faz 1: Çok hızlı tekli rastgele yönlere ateş | Faz 2: 5'li öngörülü yelpaze
        if (Time.time >= nextFireTime && bossBulletPrefab != null)
        {
            if (isPhase2)
            {
                ShootPredictedFan();
                nextFireTime = Time.time + fireInterval;
            }
            else
            {
                ShootRandomSingle();
                nextFireTime = Time.time + phase1FireInterval;
            }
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

    private void MoveWithSpacing()
    {
        float dist = Vector2.Distance(transform.position, playerTarget.position);
        Vector2 dir = (playerTarget.position - transform.position).normalized;
        float effectiveSpeed = chaseSpeed * (1f + currentSubSpeedBonus);

        if (dist > stopDistance)
        {
            // İdeal mesafeden uzaksa sakin şekilde yaklaş
            rb.velocity = dir * effectiveSpeed;
        }
        else if (dist < retreatDistance)
        {
            // Oyuncu fazla yaklaşırsa yavaşça geri açılıp mesafesini koru
            rb.velocity = -dir * (effectiveSpeed * 0.65f);
        }
        else
        {
            // İdeal mesafede (4.5m - 6.5m) yan süzülme ile baskı kur
            Vector2 strafeDir = new Vector2(-dir.y, dir.x);
            rb.velocity = strafeDir * (effectiveSpeed * 0.55f);
        }
    }

    private void TryMeleeKnockbackNearbyPlayer()
    {
        if (Time.time < nextMeleeTime) return;

        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        Vector2 bossPos = transform.position;
        float radiusSqr = meleeTriggerRadius * meleeTriggerRadius;

        for (int i = 0; i < players.Length; i++)
        {
            GameObject p = players[i];
            if (p == null || !p.activeInHierarchy) continue;

            Vector2 diff = (Vector2)p.transform.position - bossPos;
            if (diff.sqrMagnitude <= radiusSqr)
            {
                nextMeleeTime = Time.time + meleeCooldown;
                Vector2 pushDir = diff.sqrMagnitude > 0.001f ? diff.normalized : Vector2.right;

                // Yakın dövüş hasarı bir Boss mermisiyle aynı (bulletDamage)
                if (p.TryGetComponent<PlayerHealth>(out PlayerHealth ph))
                {
                    ph.TakeDamage(bulletDamage);
                }

                // Oyuncuyu geriye it
                StartCoroutine(PushPlayerBackRoutine(p.transform, pushDir));

                // Görsel şok halkası ve sarsıntı
                CombatVfxHelper.SpawnExpandingRing(bossPos, meleeTriggerRadius * 1.15f, new Color(1f, 0.28f, 0.22f, 0.95f), 0.22f, 0.22f);
                if (GameFeelManager.Instance != null)
                {
                    GameFeelManager.Instance.ShakeCamera(0.18f, 0.14f);
                }
                break;
            }
        }
    }

    private IEnumerator PushPlayerBackRoutine(Transform targetTr, Vector2 pushDir)
    {
        if (targetTr == null) yield break;
        Rigidbody2D targetRb = targetTr.GetComponent<Rigidbody2D>();
        float elapsed = 0f;
        float speed = meleePushbackDistance / Mathf.Max(0.05f, meleePushbackDuration);

        while (elapsed < meleePushbackDuration && targetTr != null)
        {
            float dt = Time.fixedDeltaTime;
            float step = speed * dt;
            Vector2 currentPos = targetTr.position;

            // Duvarın içine itmeyi engelle
            bool blocked = false;
            RaycastHit2D[] hits = Physics2D.RaycastAll(currentPos, pushDir, step + 0.35f);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider != null && hits[i].collider.CompareTag("Environment"))
                {
                    blocked = true;
                    break;
                }
            }
            if (blocked) break;

            Vector2 nextPos = currentPos + pushDir * step;
            if (targetRb != null)
                targetRb.MovePosition(nextPos);
            else
                targetTr.position = new Vector3(nextPos.x, nextPos.y, targetTr.position.z);

            elapsed += dt;
            yield return new WaitForFixedUpdate();
        }
    }

    // --- 2A. FAZ 1: OYUNCUNUN MEVCUT YERİ İLE GİDEBİLECEĞİ YER ARASINDA HIZLI YAYLIM ATEŞİ ---
    private void ShootRandomSingle()
    {
        if (EnemyBulletPool.Instance == null || bossBulletPrefab == null) return;

        GameObject bulletObj = EnemyBulletPool.Instance.GetBullet(bossBulletPrefab);
        if (bulletObj == null) return;

        Vector2 bossPos = transform.position;
        Vector2 currentPos = playerTarget.position;
        Vector2 predictedPos = CalculateInterceptPoint(bossPos, currentPos, smoothedPlayerVelocity, bulletSpeed);

        // Oyuncunun mevcut konumu ile gidebileceği konum arasında rastgele bir nokta seç
        Vector2 aimedPoint = Vector2.Lerp(currentPos, predictedPos, Random.Range(0f, 1.15f));
        Vector2 baseDir = (aimedPoint - bossPos).normalized;
        if (baseDir.sqrMagnitude < 0.001f)
            baseDir = (currentPos - bossPos).normalized;

        // Yaylım ateşi hissi için hafif rastgele açı sapması ekle
        float baseDeg = Mathf.Atan2(baseDir.y, baseDir.x) * Mathf.Rad2Deg;
        float deg = baseDeg + Random.Range(-phase1ScatterAngle, phase1ScatterAngle);
        float rad = deg * Mathf.Deg2Rad;
        Vector2 shootDir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));

        bulletObj.transform.position = bossPos;
        bulletObj.transform.rotation = Quaternion.Euler(0f, 0f, deg - 90f);
        bulletObj.SetActive(true);

        if (bulletObj.TryGetComponent<EnemyBullet>(out EnemyBullet bullet))
        {
            bullet.Fire(shootDir, bulletSpeed, bulletDamage, bulletLifeTime);
        }
    }

    // --- 2B. FAZ 2: KUADRATİK KESİŞİM HESAPLI 5'Lİ ÖNGÖRÜLÜ YELPAZE ATEŞİ ---
    private void ShootPredictedFan()
    {
        if (EnemyBulletPool.Instance == null || bossBulletPrefab == null) return;

        Vector2 bossPos = transform.position;
        Vector2 targetPos = playerTarget.position;
        Vector2 predictedPos = CalculateInterceptPoint(bossPos, targetPos, smoothedPlayerVelocity, bulletSpeed);

        Vector2 baseDir = (predictedPos - bossPos).normalized;
        if (baseDir.sqrMagnitude < 0.001f)
            baseDir = (targetPos - bossPos).normalized;

        int count = Mathf.Max(1, phase2BurstCount);
        float baseAngle = Mathf.Atan2(baseDir.y, baseDir.x) * Mathf.Rad2Deg;
        float startOffset = -((count - 1) * aimedSpreadAngle) * 0.5f;

        for (int i = 0; i < count; i++)
        {
            GameObject bulletObj = EnemyBulletPool.Instance.GetBullet(bossBulletPrefab);
            if (bulletObj == null) break;

            float deg = baseAngle + startOffset + (i * aimedSpreadAngle);
            float rad = deg * Mathf.Deg2Rad;
            Vector2 shootDir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));

            bulletObj.transform.position = bossPos;
            bulletObj.transform.rotation = Quaternion.Euler(0f, 0f, deg - 90f);
            bulletObj.SetActive(true);

            if (bulletObj.TryGetComponent<EnemyBullet>(out EnemyBullet bullet))
            {
                bullet.Fire(shootDir, bulletSpeed, bulletDamage, bulletLifeTime);
            }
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
                bullet.Fire(dir, radialBulletSpeed, radialBulletDamage, radialBulletLifeTime);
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