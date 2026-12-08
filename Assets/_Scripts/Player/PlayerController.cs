using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    [Header("Hareket Ayarları")]
    public float moveSpeed = 6f;
    private Vector2 moveInput;

    [Header("Dodge (Dash) Ayarları")]
    public float dashSpeed = 20f;
    public float dashDuration = 0.15f;
    public float dashCooldown = 1f;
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
    public float shieldRadius = 1.8f;
    [Tooltip("İsteğe bağlı: Kalkan aktifken görünecek çocuk obje (ör. halka/aura)")]
    public GameObject shieldVisualObj;
    private float shieldActiveTimer = 0f;
    private UpgradeLevelData currentShieldData;
    private HashSet<EnemyAI> shieldedEnemiesThisActivation = new HashSet<EnemyAI>();

    // Dash Sayaçları
    private int knifeDashCounter = 0;
    private int shieldDashCounter = 0;

    [Header("Bileşenler")]
    private Rigidbody2D rb;
    private Camera mainCamera;
    private PlayerInput playerInput;
    private int originalLayer;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        mainCamera = Camera.main;
        playerInput = GetComponent<PlayerInput>();
        upgradeManager = GetComponent<PlayerUpgradeManager>();
        originalLayer = gameObject.layer;

        if (shieldVisualObj != null)
        {
            shieldVisualObj.SetActive(false);
        }
    }

    void Update()
    {
        isGamepad = playerInput.currentControlScheme == "Gamepad";
        if (dashTimer > 0) dashTimer -= Time.deltaTime;

        UpdateActiveShield();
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

            if (shieldActiveTimer <= 0f)
            {
                shieldActiveTimer = 0f;
                currentShieldData = null;
                shieldedEnemiesThisActivation.Clear();

                if (shieldVisualObj != null)
                {
                    shieldVisualObj.SetActive(false);
                }
            }
        }
    }

    private void ClearNearbyEnemyBullets()
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, shieldRadius);

        foreach (Collider2D col in hits)
        {
            if (col == null) continue;

            if (col.gameObject.CompareTag("EnemyBullet"))
            {
                col.gameObject.SendMessage("Deactivate", SendMessageOptions.DontRequireReceiver);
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
        else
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
        if (value.isPressed && dashTimer <= 0 && !isDashing)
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

        UpgradeLevelData fireDashData = upgradeManager.GetUpgradeLevelData(UpgradeID.FireDash);
        UpgradeLevelData knifeData = upgradeManager.GetUpgradeLevelData(UpgradeID.DashKnives);
        UpgradeLevelData smashData = upgradeManager.GetUpgradeLevelData(UpgradeID.GroundSmash);
        UpgradeLevelData shieldData = upgradeManager.GetUpgradeLevelData(UpgradeID.Shield);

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
            }
        }

        float timePassed = 0f;
        float fireSpawnInterval = 0.1f;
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
                bulletScript.Fire(dir, 0, 0, null, null, null, null, true, knifeDamage, knifeSize);
                Destroy(knife, bulletScript.lifeTime + 0.1f);
            }
        }
    }

    private void PerformGroundSmash(UpgradeLevelData smashData)
    {
        float radius = smashData.secondaryValue;
        int smashDamage = (int)smashData.primaryValue;
        float knockback = smashData.knockbackForce;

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