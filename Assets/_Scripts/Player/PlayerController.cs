using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    [Header("Hareket Ayarları")]
    public float moveSpeed = 4.2f;
    private Vector2 moveInput;

    [Header("Dodge (Dash) Ayarları")]
    public float dashSpeed = 10.5f;
    public float dashDuration = 0.2f;
    public float dashCooldown = 1.4f;
    public bool showDashCooldownArc = true;
    [HideInInspector] public bool isDashing;
    private float dashTimer;

    [Header("Nişan (Aim) Ayarları")]
    private Vector2 aimInput;
    private bool isGamepad;

    [Header("Yetenek (Upgrade) Ayarları")]
    public GameObject fireTrailPrefab;
    [Tooltip("Üzerinde Bullet scripti bulunan bıçak/mermi prefabı")]
    public GameObject dashKnifePrefab;
    private PlayerUpgradeManager upgradeManager;

    [Header("Kalkan (Shield) Ayarları")]
    [Tooltip("Kalkanın çevredeki düşman mermilerini temizleme yarıçapı")]
    public float shieldRadius = 1.9f;
    [Tooltip("İsteğe bağlı: Kalkan aktifken görünecek çocuk obje (atanmazsa otomatik neon kalkan halkası çizilir)")]
    public GameObject shieldVisualObj;
    private float shieldActiveTimer = 0f;
    private UpgradeLevelData currentShieldData;
    private readonly HashSet<EnemyAI> shieldedEnemiesThisActivation = new HashSet<EnemyAI>();

    // Dash Sayaçları
    private int knifeDashCounter = 0;
    private int shieldDashCounter = 0;

    [Header("Bileşenler")]
    private Rigidbody2D rb;
    private Camera mainCamera;
    private PlayerInput playerInput;
    private int originalLayer;
    private int enemyBulletLayer;

    // Fiziksel Collider2D içermeyen saf görsel halkalar (Kural #6 uyumlu)
    private Material indicatorMaterial;
    private LineRenderer proceduralShieldRing;
    private LineRenderer dashCooldownArc;
    private float dashReadyFlashTimer = 0f;
    private bool wasCoolingDownDash = false;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        mainCamera = Camera.main;
        playerInput = GetComponent<PlayerInput>();
        upgradeManager = GetComponent<PlayerUpgradeManager>();
        originalLayer = gameObject.layer;
        enemyBulletLayer = LayerMask.NameToLayer("EnemyBullet");

        if (shieldVisualObj != null)
        {
            // Çocuk kalkan görselinde olası Collider2D varsa XP toplama alanını büyütmemesi için kapat
            foreach (Collider2D c in shieldVisualObj.GetComponentsInChildren<Collider2D>(true))
            {
                c.enabled = false;
            }
            shieldVisualObj.SetActive(false);
        }

        CreateProceduralIndicators();
    }

    void OnDestroy()
    {
        if (indicatorMaterial != null)
        {
            Destroy(indicatorMaterial);
        }
    }

    void OnDisable()
    {
        if (proceduralShieldRing != null) proceduralShieldRing.enabled = false;
        if (dashCooldownArc != null) dashCooldownArc.enabled = false;
    }

    private void CreateProceduralIndicators()
    {
        Shader s = Shader.Find("Sprites/Default");
        indicatorMaterial = new Material(s != null ? s : Shader.Find("Unlit/Color"));

        if (shieldVisualObj == null)
        {
            GameObject shieldObj = new GameObject("ProceduralShieldRing");
            shieldObj.transform.SetParent(transform, false);
            proceduralShieldRing = shieldObj.AddComponent<LineRenderer>();
            proceduralShieldRing.useWorldSpace = true;
            proceduralShieldRing.loop = true;
            proceduralShieldRing.material = indicatorMaterial;
            proceduralShieldRing.startWidth = 0.11f;
            proceduralShieldRing.endWidth = 0.11f;
            proceduralShieldRing.sortingOrder = 15;
            proceduralShieldRing.enabled = false;
        }

        if (showDashCooldownArc)
        {
            GameObject arcObj = new GameObject("DashCooldownArc");
            arcObj.transform.SetParent(transform, false);
            dashCooldownArc = arcObj.AddComponent<LineRenderer>();
            dashCooldownArc.useWorldSpace = true;
            dashCooldownArc.loop = false;
            dashCooldownArc.material = indicatorMaterial;
            dashCooldownArc.startWidth = 0.055f;
            dashCooldownArc.endWidth = 0.055f;
            dashCooldownArc.sortingOrder = 14;
            dashCooldownArc.numCapVertices = 3;
            dashCooldownArc.enabled = false;
        }
    }

    void Update()
    {
        if (playerInput != null)
        {
            isGamepad = playerInput.currentControlScheme == "Gamepad";
        }

        if (dashTimer > 0f)
        {
            wasCoolingDownDash = true;
            dashTimer -= Time.deltaTime;
            if (dashTimer <= 0f)
            {
                dashTimer = 0f;
                dashReadyFlashTimer = 0.18f;
            }
        }
        else if (dashReadyFlashTimer > 0f)
        {
            dashReadyFlashTimer -= Time.deltaTime;
        }

        UpdateDashIndicator();
        UpdateActiveShield();
    }

    private void UpdateDashIndicator()
    {
        if (dashCooldownArc == null || !showDashCooldownArc) return;

        if (dashTimer > 0f && dashCooldown > 0.01f)
        {
            dashCooldownArc.enabled = true;
            float fill = Mathf.Clamp01(1f - (dashTimer / dashCooldown));
            DrawUnderFootArc(fill, new Color(0.85f, 0.95f, 1f, 0.55f));
        }
        else if (wasCoolingDownDash && dashReadyFlashTimer > 0f)
        {
            dashCooldownArc.enabled = true;
            float alpha = Mathf.Clamp01(dashReadyFlashTimer / 0.18f);
            DrawUnderFootArc(1f, new Color(0.3f, 1f, 0.8f, alpha));
        }
        else
        {
            wasCoolingDownDash = false;
            dashCooldownArc.enabled = false;
        }
    }

    private void DrawUnderFootArc(float fill01, Color col)
    {
        const int maxPts = 18;
        int pts = Mathf.Max(2, Mathf.CeilToInt(maxPts * fill01));
        dashCooldownArc.positionCount = pts;
        dashCooldownArc.startColor = col;
        dashCooldownArc.endColor = col;

        Vector3 center = transform.position + new Vector3(0f, -0.52f, 0f);
        float radius = 0.42f;
        float startDeg = 200f;
        float totalSweep = 140f * fill01;

        for (int i = 0; i < pts; i++)
        {
            float t = (float)i / (pts - 1);
            float rad = (startDeg + totalSweep * t) * Mathf.Deg2Rad;
            dashCooldownArc.SetPosition(i, new Vector3(
                center.x + Mathf.Cos(rad) * radius,
                center.y + Mathf.Sin(rad) * (radius * 0.55f),
                0f
            ));
        }
    }

    private void UpdateActiveShield()
    {
        if (shieldActiveTimer > 0f)
        {
            shieldActiveTimer -= Time.deltaTime;
            ClearNearbyEnemyBullets();

            if (currentShieldData != null && (currentShieldData.primaryValue > 0f || currentShieldData.knockbackForce > 0f))
            {
                ApplyShieldEffectsToNearbyEnemies(currentShieldData);
            }

            UpdateProceduralShieldRing();

            if (shieldActiveTimer <= 0f)
            {
                shieldActiveTimer = 0f;
                currentShieldData = null;
                shieldedEnemiesThisActivation.Clear();

                if (shieldVisualObj != null) shieldVisualObj.SetActive(false);
                if (proceduralShieldRing != null) proceduralShieldRing.enabled = false;
            }
        }
    }

    private void UpdateProceduralShieldRing()
    {
        if (proceduralShieldRing == null) return;

        proceduralShieldRing.enabled = true;
        const int segs = 36;
        proceduralShieldRing.positionCount = segs;
        Vector3 c = transform.position;
        float pulse = 1f + Mathf.Sin(Time.time * 14f) * 0.03f;
        float r = shieldRadius * pulse;

        // Kalkan bitmeye son 0.4 sn kala yanıp sönerek uyarır
        float alpha = (shieldActiveTimer < 0.4f)
            ? Mathf.Lerp(0.25f, 0.95f, (Mathf.Sin(Time.time * 24f) + 1f) * 0.5f)
            : 0.85f;

        Color col = new Color(0.2f, 0.9f, 1f, alpha);
        proceduralShieldRing.startColor = col;
        proceduralShieldRing.endColor = col;

        float step = 360f / segs;
        for (int i = 0; i < segs; i++)
        {
            float rad = (i * step) * Mathf.Deg2Rad;
            proceduralShieldRing.SetPosition(i, new Vector3(c.x + Mathf.Cos(rad) * r, c.y + Mathf.Sin(rad) * r, 0f));
        }
    }

    private void ClearNearbyEnemyBullets()
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, shieldRadius);

        foreach (Collider2D col in hits)
        {
            if (col == null) continue;

            // Boss mermileri dahil (Untagged olsa bile EnemyBullet bileşeni veya katmanı taşıyan) tüm düşman mermilerini temizle
            bool isEnemyProjectile = col.TryGetComponent<EnemyBullet>(out _) ||
                                     col.gameObject.CompareTag("EnemyBullet") ||
                                     (enemyBulletLayer >= 0 && col.gameObject.layer == enemyBulletLayer);

            if (isEnemyProjectile)
            {
                col.gameObject.SetActive(false);
            }
        }
    }

    private void ApplyShieldEffectsToNearbyEnemies(UpgradeLevelData shieldData)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, shieldRadius);

        foreach (Collider2D col in hits)
        {
            if (col == null || !col.gameObject.CompareTag("Enemy")) continue;

            EnemyAI enemyAI = col.GetComponent<EnemyAI>();
            if (enemyAI != null && !shieldedEnemiesThisActivation.Contains(enemyAI))
            {
                shieldedEnemiesThisActivation.Add(enemyAI);

                if (shieldData.primaryValue > 0f)
                {
                    EnemyHealth health = col.GetComponent<EnemyHealth>();
                    if (health != null) health.TakeDamage((int)shieldData.primaryValue);
                }

                if (shieldData.knockbackForce > 0f)
                {
                    Vector2 pushDir = (col.transform.position - transform.position).normalized;
                    enemyAI.ApplyKnockback(pushDir * shieldData.knockbackForce, 0.2f);
                }
            }
        }
    }

    void FixedUpdate()
    {
        rb.angularVelocity = 0f;
        if (isDashing) return;

        rb.velocity = moveInput * moveSpeed;

        if (isGamepad)
        {
            if (aimInput.sqrMagnitude > 0.06f)
            {
                float aimAngle = Mathf.Atan2(aimInput.y, aimInput.x) * Mathf.Rad2Deg - 90f;
                rb.rotation = aimAngle;
            }
        }
        else if (mainCamera != null)
        {
            Vector2 mouseWorldPosition = mainCamera.ScreenToWorldPoint(aimInput);
            Vector2 aimDirection = mouseWorldPosition - rb.position;
            float aimAngle = Mathf.Atan2(aimDirection.y, aimDirection.x) * Mathf.Rad2Deg - 90f;
            rb.rotation = aimAngle;
        }
    }

    void OnMove(InputValue value)
    {
        moveInput = value.Get<Vector2>();
    }

    void OnAim(InputValue value)
    {
        aimInput = value.Get<Vector2>();
    }

    void OnDash(InputValue value)
    {
        if (Time.timeScale == 0f) return;

        if (value.isPressed && dashTimer <= 0f && !isDashing)
        {
            StartCoroutine(DashRoutine());
        }
    }

    private IEnumerator DashRoutine()
    {
        isDashing = true;
        dashTimer = dashCooldown;
        gameObject.layer = LayerMask.NameToLayer("PlayerDodge");

        Vector2 dashDir = moveInput != Vector2.zero ? moveInput.normalized : (Vector2)transform.up;
        rb.velocity = dashDir * dashSpeed;

        UpgradeLevelData fireDashData = upgradeManager != null ? upgradeManager.GetUpgradeLevelData(UpgradeID.FireDash) : null;
        UpgradeLevelData knifeData = upgradeManager != null ? upgradeManager.GetUpgradeLevelData(UpgradeID.DashKnives) : null;
        UpgradeLevelData smashData = upgradeManager != null ? upgradeManager.GetUpgradeLevelData(UpgradeID.GroundSmash) : null;
        UpgradeLevelData shieldData = upgradeManager != null ? upgradeManager.GetUpgradeLevelData(UpgradeID.Shield) : null;

        // 1. DashKnives: Belirlenen dash aralığına ulaşıldığında etrafa bıçak savur
        if (knifeData != null && dashKnifePrefab != null)
        {
            knifeDashCounter++;
            int requiredDashes = Mathf.Max(1, knifeData.dashInterval);

            if (knifeDashCounter >= requiredDashes)
            {
                knifeDashCounter = 0;
                SpawnDashKnives(knifeData);
            }
        }

        // 2. Shield: Belirlenen dash aralığına ulaşıldığında kalkanı aktif et
        if (shieldData != null)
        {
            shieldDashCounter++;
            int requiredDashes = Mathf.Max(1, shieldData.dashInterval);

            if (shieldDashCounter >= requiredDashes)
            {
                shieldDashCounter = 0;
                currentShieldData = shieldData;
                shieldActiveTimer = shieldData.secondaryValue > 0f ? shieldData.secondaryValue : 2f;
                shieldedEnemiesThisActivation.Clear();

                if (shieldVisualObj != null)
                {
                    shieldVisualObj.SetActive(true);
                }

                CombatVfxHelper.SpawnExpandingRing(transform.position, shieldRadius, new Color(0.25f, 0.95f, 1f, 0.85f), 0.2f, 0.14f);
            }
        }

        float timePassed = 0f;
        float fireSpawnInterval = 0.08f;
        float nextFireSpawnTime = 0f;

        while (timePassed < dashDuration)
        {
            if (fireDashData != null && fireTrailPrefab != null && timePassed >= nextFireSpawnTime)
            {
                GameObject fire = Instantiate(fireTrailPrefab, transform.position, Quaternion.identity);
                float trailSize = fireDashData.sizeMultiplier > 0f ? fireDashData.sizeMultiplier : 1f;
                fire.GetComponent<FireTrail>().Setup(
                    (int)fireDashData.primaryValue,
                    fireDashData.secondaryValue,
                    trailSize
                );
                nextFireSpawnTime += fireSpawnInterval;
            }

            timePassed += Time.deltaTime;
            yield return null;
        }

        if (smashData != null)
        {
            PerformGroundSmash(smashData);
        }

        gameObject.layer = originalLayer;
        isDashing = false;
    }

    private void SpawnDashKnives(UpgradeLevelData knifeData)
    {
        int knifeCount = Mathf.Max(1, knifeData.extraCount);
        int knifeDamage = Mathf.Max(1, (int)knifeData.primaryValue);
        float knifeSize = knifeData.sizeMultiplier > 0f ? knifeData.sizeMultiplier : 1f;

        float angleStep = 360f / knifeCount;

        for (int i = 0; i < knifeCount; i++)
        {
            float angle = i * angleStep;
            Vector2 dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
            Vector3 spawnPos = transform.position + (Vector3)(dir * 0.5f);

            GameObject knife = Instantiate(dashKnifePrefab, spawnPos, Quaternion.identity);
            Bullet bulletScript = knife.GetComponent<Bullet>();

            if (bulletScript != null)
            {
                bulletScript.destroyOnDeactivate = true;
                bulletScript.Fire(dir, 0, 0, null, null, null, null, true, knifeDamage, knifeSize);
            }
            else
            {
                Destroy(knife, 2f);
            }
        }
    }

    private void PerformGroundSmash(UpgradeLevelData smashData)
    {
        float radius = smashData.secondaryValue > 0f ? smashData.secondaryValue : 2.6f;
        int smashDamage = (int)smashData.primaryValue;
        float knockback = smashData.knockbackForce;

        CombatVfxHelper.SpawnExpandingRing(transform.position, radius, new Color(1f, 0.6f, 0.15f, 0.9f), 0.25f, 0.18f);
        if (GameFeelManager.Instance != null)
        {
            GameFeelManager.Instance.ShakeCamera(0.12f, 0.14f);
        }

        Collider2D[] hitEnemies = Physics2D.OverlapCircleAll(transform.position, radius);

        foreach (Collider2D col in hitEnemies)
        {
            if (col.CompareTag("Enemy"))
            {
                EnemyHealth health = col.GetComponent<EnemyHealth>();
                if (health != null) health.TakeDamage(smashDamage);

                EnemyAI enemyAI = col.GetComponent<EnemyAI>();
                if (enemyAI != null && knockback > 0f)
                {
                    Vector2 pushDirection = (col.transform.position - transform.position).normalized;
                    enemyAI.ApplyKnockback(pushDirection * knockback, 0.25f);
                }
            }
        }
    }
}