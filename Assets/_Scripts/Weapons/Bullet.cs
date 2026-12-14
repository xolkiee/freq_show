using System.Collections.Generic;
using UnityEngine;

public class Bullet : MonoBehaviour
{
    public float baseSpeed = 12.5f;
    public float lifeTime = 2.2f;
    public GameObject magmaPoolPrefab;
    public float maxRicochetRange = 14f;

    [Header("Temel Mermi Geri İtme (Hafif Knockback)")]
    public float baseKnockbackForce = 2.6f;
    public float baseKnockbackDuration = 0.08f;

    [HideInInspector] public bool destroyOnDeactivate = false;

    private Rigidbody2D rb;
    private Vector3 originalScale;

    private int currentPierceCount;
    private int currentRicochetCount;
    private int currentDamage;
    private float exactDamage;
    private float currentPierceDamageMult = 1f;
    private float currentSpeed;

    private UpgradeLevelData currentCannonData;
    private UpgradeLevelData currentShrapnelData;
    private UpgradeLevelData currentMagmaData;
    private UpgradeLevelData currentLightningData;

    private readonly HashSet<int> hitEnemies = new HashSet<int>();

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        originalScale = transform.localScale;
    }

    public void Fire(
        Vector2 direction,
        int pierceCount,
        int ricochetCount,
        UpgradeLevelData cannonData,
        UpgradeLevelData shrapnelData,
        UpgradeLevelData magmaData,
        UpgradeLevelData lightningData,
        bool isShrapnel = false,
        int bulletDamage = 10,
        float sizeMultiplier = 1f,
        float pierceDamageMultiplier = 1f,
        float characterSpeedMultiplier = 1f)
    {
        if (rb == null) rb = GetComponent<Rigidbody2D>();

        currentPierceCount = pierceCount;
        currentRicochetCount = ricochetCount;
        currentCannonData = cannonData;
        currentShrapnelData = shrapnelData;
        currentMagmaData = magmaData;
        currentLightningData = lightningData;
        currentPierceDamageMult = pierceDamageMultiplier > 0f ? pierceDamageMultiplier : 1f;

        int cannonBonus = currentCannonData != null ? (int)currentCannonData.primaryValue : 0;
        exactDamage = bulletDamage + cannonBonus;
        currentDamage = Mathf.Max(1, Mathf.RoundToInt(exactDamage));

        hitEnemies.Clear();

        float cannonSpeedMult = (currentCannonData != null && currentCannonData.speedMultiplier > 0f)
            ? currentCannonData.speedMultiplier
            : 1f;
        float charSpeedMult = characterSpeedMultiplier > 0f ? characterSpeedMultiplier : 1f;
        currentSpeed = baseSpeed * cannonSpeedMult * charSpeedMult;

        if (isShrapnel)
        {
            transform.localScale = originalScale * sizeMultiplier;
        }
        else
        {
            float cannonSizeMult = (currentCannonData != null && currentCannonData.sizeMultiplier > 0f)
                ? currentCannonData.sizeMultiplier
                : 1f;
            transform.localScale = originalScale * cannonSizeMult * sizeMultiplier;
        }

        rb.velocity = direction * currentSpeed;
        transform.up = direction;

        CancelInvoke(nameof(Deactivate));
        Invoke(nameof(Deactivate), lifeTime);
    }

    void Deactivate()
    {
        if (destroyOnDeactivate)
        {
            Destroy(gameObject);
        }
        else
        {
            gameObject.SetActive(false);
        }
    }

    void OnTriggerEnter2D(Collider2D hitInfo)
    {
        if (!gameObject.activeInHierarchy) return;

        if (hitInfo.CompareTag("Enemy"))
        {
            int enemyId = hitInfo.gameObject.GetInstanceID();
            if (hitEnemies.Contains(enemyId)) return;
            hitEnemies.Add(enemyId);

            EnemyHealth enemy = hitInfo.GetComponent<EnemyHealth>();
            if (enemy != null)
            {
                enemy.TakeDamage(currentDamage);
            }

            if (currentLightningData != null)
            {
                TriggerLightningArc(hitInfo.transform, currentLightningData);
            }

            EnemyAI enemyAI = hitInfo.GetComponent<EnemyAI>();
            if (enemyAI != null && rb.velocity.sqrMagnitude > 0.01f)
            {
                if (currentCannonData != null && currentCannonData.knockbackForce > 0f)
                {
                    Vector2 knockbackVelocity = rb.velocity.normalized * currentCannonData.knockbackForce;
                    enemyAI.ApplyKnockback(knockbackVelocity, 0.2f);
                }
                else if (baseKnockbackForce > 0f)
                {
                    Vector2 lightKb = rb.velocity.normalized * baseKnockbackForce;
                    enemyAI.ApplyKnockback(lightKb, baseKnockbackDuration);
                }
            }

            ProcessImpact(hitInfo.transform.position, hitWall: false);
        }
        else if (hitInfo.CompareTag("Environment"))
        {
            ProcessImpact(transform.position, hitWall: true);
        }
    }

    void ProcessImpact(Vector3 impactPosition, bool hitWall)
    {
        if (currentMagmaData != null && magmaPoolPrefab != null)
        {
            GameObject pool = Instantiate(magmaPoolPrefab, impactPosition, Quaternion.identity);
            float poolSize = currentMagmaData.sizeMultiplier > 0f ? currentMagmaData.sizeMultiplier : 1f;
            pool.GetComponent<MagmaPool>().Setup(
                (int)currentMagmaData.primaryValue,
                currentMagmaData.secondaryValue,
                poolSize
            );
        }

        // Duvara çarptığında duvarın arkasına delip geçmez; şarapnel varsa patlatıp kapanır
        if (hitWall)
        {
            if (currentShrapnelData != null)
            {
                ExplodeIntoShrapnel();
            }
            Deactivate();
            return;
        }

        if (currentPierceCount > 0)
        {
            currentPierceCount--;
            exactDamage *= currentPierceDamageMult;
            currentDamage = Mathf.Max(1, Mathf.RoundToInt(exactDamage));
        }
        else if (currentRicochetCount > 0)
        {
            BounceToNearestEnemy(impactPosition);
        }
        else
        {
            if (currentShrapnelData != null)
            {
                ExplodeIntoShrapnel();
            }
            Deactivate();
        }
    }

    void ExplodeIntoShrapnel()
    {
        int shrapnelCount = currentShrapnelData.extraCount > 0
            ? currentShrapnelData.extraCount
            : Mathf.Max(3, (int)currentShrapnelData.primaryValue);

        float damageRatio = currentShrapnelData.secondaryValue > 0f ? currentShrapnelData.secondaryValue : 0.45f;
        float shrapnelSize = currentShrapnelData.sizeMultiplier > 0f ? currentShrapnelData.sizeMultiplier : 0.55f;
        int shrapnelDamage = Mathf.Max(1, Mathf.RoundToInt(currentDamage * damageRatio));

        float angleStep = 360f / shrapnelCount;
        float randomOffset = Random.Range(0f, angleStep);

        for (int i = 0; i < shrapnelCount; i++)
        {
            float angle = randomOffset + (i * angleStep);
            Vector2 dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
            Vector3 spawnPos = transform.position + (Vector3)(dir * 0.45f);

            GameObject shrapnel = Instantiate(gameObject, spawnPos, Quaternion.identity);
            shrapnel.SetActive(true);

            Bullet shrapnelBullet = shrapnel.GetComponent<Bullet>();
            shrapnelBullet.destroyOnDeactivate = true; // Havuz dışı klonların sahnede çöp olarak birikmesini önler
            shrapnelBullet.originalScale = originalScale;
            shrapnelBullet.baseSpeed = baseSpeed * 0.78f;
            shrapnelBullet.lifeTime = 0.55f;
            shrapnelBullet.Fire(dir, 0, 0, null, null, null, null, true, shrapnelDamage, shrapnelSize);
        }
    }

    void BounceToNearestEnemy(Vector3 currentPos)
    {
        currentRicochetCount--;

        GameObject[] enemies = GameObject.FindGameObjectsWithTag("Enemy");
        GameObject closestEnemy = null;
        float minDistance = maxRicochetRange;

        foreach (GameObject enemy in enemies)
        {
            if (enemy == null || !enemy.activeInHierarchy) continue;

            // Zaten vurulmuş düşmana tekrar sekip mermiyi boşa harcama
            if (hitEnemies.Contains(enemy.GetInstanceID())) continue;

            float distance = Vector2.Distance(currentPos, enemy.transform.position);
            if (distance < minDistance)
            {
                minDistance = distance;
                closestEnemy = enemy;
            }
        }

        if (closestEnemy != null)
        {
            Vector2 newDirection = (closestEnemy.transform.position - currentPos).normalized;
            rb.velocity = newDirection * currentSpeed;
            transform.up = newDirection;

            CancelInvoke(nameof(Deactivate));
            Invoke(nameof(Deactivate), lifeTime);
        }
        else
        {
            if (currentShrapnelData != null) ExplodeIntoShrapnel();
            Deactivate();
        }
    }

    void TriggerLightningArc(Transform hitEnemyTransform, UpgradeLevelData arcData)
    {
        float chainRadius = arcData.secondaryValue;
        int maxChainTargets = Mathf.Max(1, arcData.extraCount);
        int arcDamage = Mathf.Max(1, (int)arcData.primaryValue);

        HashSet<Transform> chainedSet = new HashSet<Transform> { hitEnemyTransform };
        Transform currentOrigin = hitEnemyTransform;

        // Gerçek zincirleme şimşek: Her sıçramada son vurulan hedeften en yakındaki yeni hedefe atlar
        for (int step = 0; step < maxChainTargets; step++)
        {
            if (currentOrigin == null) break;

            Collider2D[] nearby = Physics2D.OverlapCircleAll(currentOrigin.position, chainRadius);
            Transform bestNext = null;
            EnemyHealth bestNextHealth = null;
            float closestDist = Mathf.Infinity;

            foreach (Collider2D col in nearby)
            {
                if (col == null || !col.CompareTag("Enemy")) continue;
                if (chainedSet.Contains(col.transform)) continue;

                EnemyHealth eh = col.GetComponent<EnemyHealth>();
                if (eh == null) continue;

                float d = Vector2.Distance(currentOrigin.position, col.transform.position);
                if (d < closestDist)
                {
                    closestDist = d;
                    bestNext = col.transform;
                    bestNextHealth = eh;
                }
            }

            if (bestNext == null || bestNextHealth == null)
                break;

            Vector3 fromPos = currentOrigin.position;
            Vector3 toPos = bestNext.position;

            chainedSet.Add(bestNext);
            bestNextHealth.TakeDamage(arcDamage);
            CombatVfxHelper.SpawnLightningBolt(fromPos, toPos);

            currentOrigin = bestNext;
        }
    }

    void OnDisable()
    {
        CancelInvoke(nameof(Deactivate));
    }
}
