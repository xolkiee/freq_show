using UnityEngine;

/// <summary>
/// 4. Düşman — Patern Atıcı (Pulse / Turret):
/// Çok yavaş hareket eder ve periyodik olarak durup kule gibi sabitlenir.
/// Default düşmanla aynı Snare/Mid frekans alışkanlığıyla (ortak vuruşlarda aynı anda)
/// etrafına 4'lü veya 6'lı halka şeklinde yavaş ama parlak mermiler saçar.
/// </summary>
public class PulseTurretAI : EnemyAI
{
    [Header("Yavaş Hareket & Dur-Kalk (Turret) Ayarları")]
    [Tooltip("Oyuncuya bu mesafeye kadar yaklaştığında tamamen durup kule moduna geçer")]
    public float anchorDistance = 6.8f;
    [Tooltip("Yürüyüş evresi süresi (sn)")]
    public float movePhaseDuration = 1.8f;
    [Tooltip("Arada durup sabitlenme süresi (sn)")]
    public float pausePhaseDuration = 1.4f;
    [Tooltip("Kendi ekseninde yavaş mekanik dönüş hızı (derece/sn)")]
    public float idleSpinSpeed = 38f;
    [Range(0f, 1f)]
    public float knockbackMultiplier = 0.45f;

    [Header("Daralan Uyarı Halkası (Telegraph)")]
    public Transform telegraphRing;
    public float ringStartScale = 2.5f;
    public float ringEndScale = 0.2f;
    public float preFireTelegraphTime = 0.35f;

    [Header("4'lü / 6'lı Parlak Halka Mermi Ayarları")]
    public GameObject pulseBulletPrefab;
    [Tooltip("Halkadaki mermi sayısı (4 veya 6 önerilir)")]
    [Range(4, 12)] public int ringBulletCount = 6;
    [Tooltip("Açıkken her atışta halka açısını yarım adım döndürerek (+ / x) zengin bullet-hell deseni oluşturur")]
    public bool rotatePatternEachVolley = true;
    public float bulletSpeed = 4.2f;
    public float bulletLifeTime = 4.5f;
    public int bulletDamage = 14;
    public float maxAttackRange = 15f;

    [Header("FFT (Snare / Mid) Ortak Senkron Ateşleme")]
    [Tooltip("Default düşmanlarla aynı küresel Snare/Mid sayacını kullanarak aynı anda ateş eder (2 veya 4)")]
    [Min(2)] public int snareBeatsPerVolley = 4;
    public float spawnWarmupTime = 0.45f;

    [Header("Temas Hasarı")]
    public int contactDamage = 12;
    public float contactDamageInterval = 0.75f;

    private float readyToFireTime;
    private float nextContactDamageTime;
    private float cycleTimer;
    private bool isInMovePhase = true;
    private bool isTelegraphing = false;
    private float telegraphElapsed = 0f;
    private float patternAngleOffset = 0f;
    private Vector3 baseLocalScale;
    private float pulseScaleBoost = 0f;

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
        baseLocalScale = transform.localScale;
        readyToFireTime = Time.time + spawnWarmupTime;
        cycleTimer = Random.Range(0f, movePhaseDuration);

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
        // Yürüyüş / Durma fazı sayacı
        cycleTimer += Time.deltaTime;
        float phaseLimit = isInMovePhase ? movePhaseDuration : pausePhaseDuration;
        if (cycleTimer >= Mathf.Max(0.2f, phaseLimit))
        {
            cycleTimer = 0f;
            isInMovePhase = !isInMovePhase;
        }

        // Vuruş sonrası hafif görsel büyüme nabzı (pulse)
        if (pulseScaleBoost > 0.001f)
        {
            pulseScaleBoost = Mathf.MoveTowards(pulseScaleBoost, 0f, Time.deltaTime * 0.65f);
            transform.localScale = baseLocalScale * (1f + pulseScaleBoost);
        }

        // Uyarı halkası daralması
        if (isTelegraphing && telegraphRing != null)
        {
            telegraphElapsed += Time.deltaTime;
            float dur = Mathf.Max(0.1f, preFireTelegraphTime);
            float t = Mathf.Clamp01(telegraphElapsed / dur);
            telegraphRing.localScale = Vector3.one * Mathf.Lerp(ringStartScale, ringEndScale, t);
        }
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

        if (phase == interval - 1)
        {
            StartTelegraphVisual();
        }
        else if (phase == 0)
        {
            StopTelegraphVisual();
            FireRadialPulseRing();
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
        if (knockbackTimer > 0f)
        {
            knockbackTimer -= Time.fixedDeltaTime;
            return;
        }

        // Mekanik kule dönüşü
        rb.rotation += idleSpinSpeed * Time.fixedDeltaTime;

        if (!EnsureValidTarget())
        {
            rb.velocity = Vector2.zero;
            return;
        }

        float distance = Vector2.Distance(transform.position, playerTarget.position);

        // Uyarı/ateş anında, durma fazında veya menzile yerleştiğinde tamamen sabit durur
        if (isTelegraphing || !isInMovePhase || distance <= anchorDistance)
        {
            rb.velocity = Vector2.zero;
        }
        else
        {
            Vector2 toPlayer = (playerTarget.position - transform.position).normalized;
            rb.velocity = toPlayer * moveSpeed;
        }
    }

    private void FireRadialPulseRing()
    {
        if (pulseBulletPrefab == null) return;

        int count = Mathf.Max(4, ringBulletCount);
        float angleStep = 360f / count;
        Vector2 origin = transform.position;

        for (int i = 0; i < count; i++)
        {
            float deg = patternAngleOffset + (i * angleStep);
            float rad = deg * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));

            GameObject bulletObj = null;
            if (EnemyBulletPool.Instance != null)
            {
                bulletObj = EnemyBulletPool.Instance.GetBullet(pulseBulletPrefab);
            }

            if (bulletObj != null)
            {
                bulletObj.transform.position = origin;
                bulletObj.transform.rotation = Quaternion.Euler(0f, 0f, deg - 90f);
                bulletObj.SetActive(true);
            }
            else
            {
                bulletObj = Instantiate(pulseBulletPrefab, origin, Quaternion.Euler(0f, 0f, deg - 90f));
            }

            if (bulletObj.TryGetComponent<EnemyBullet>(out EnemyBullet bullet))
            {
                bullet.Fire(dir, bulletSpeed, bulletDamage, bulletLifeTime);
            }
        }

        if (rotatePatternEachVolley)
        {
            patternAngleOffset = (patternAngleOffset + (angleStep * 0.5f)) % 360f;
        }

        pulseScaleBoost = 0.18f;
        transform.localScale = baseLocalScale * (1f + pulseScaleBoost);
        CombatVfxHelper.SpawnExpandingRing(origin, 1.55f, new Color(0.25f, 0.98f, 0.92f, 0.85f), 0.22f, 0.1f);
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
        knockbackTimer = duration * knockbackMultiplier;
        rb.velocity = force * knockbackMultiplier;
    }
}
