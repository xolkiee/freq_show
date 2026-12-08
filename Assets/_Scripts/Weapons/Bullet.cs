using UnityEngine;

public class Bullet : MonoBehaviour
{
    public float baseSpeed = 20f;
    public float lifeTime = 2f;
    public GameObject magmaPoolPrefab;

    private Rigidbody2D rb;
    private Vector3 originalScale;

    private int currentPierceCount;
    private int currentRicochetCount;
    private int currentDamage;
    private float currentSpeed;

    private UpgradeLevelData currentCannonData;
    private UpgradeLevelData currentShrapnelData;
    private UpgradeLevelData currentMagmaData;
    private UpgradeLevelData currentLightningData;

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
        float sizeMultiplier = 1f)
    {
        // Güvenlik: Awake henüz çalışmadıysa Rigidbody2D referansını al
        if (rb == null) rb = GetComponent<Rigidbody2D>();

        currentPierceCount = pierceCount;
        currentRicochetCount = ricochetCount;
        currentCannonData = cannonData;
        currentShrapnelData = shrapnelData;
        currentMagmaData = magmaData;
        currentLightningData = lightningData;
        currentDamage = bulletDamage;

        // Hız hesabı
        float speedMult = (currentCannonData != null && currentCannonData.speedMultiplier > 0f)
            ? currentCannonData.speedMultiplier
            : 1f;
        currentSpeed = baseSpeed * speedMult;

        // Boyut hesabı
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

        CancelInvoke("Deactivate");
        Invoke("Deactivate", lifeTime);
    }

    void Deactivate()
    {
        gameObject.SetActive(false);
    }

    void OnTriggerEnter2D(Collider2D hitInfo)
    {
        // Aynı karede üst üste binen ikinci çarpışmada pasif merminin tekrar tetiklenmesini engelle
        if (!gameObject.activeInHierarchy) return;

        if (hitInfo.CompareTag("Enemy"))
        {
            EnemyHealth enemy = hitInfo.GetComponent<EnemyHealth>();
            if (enemy != null)
            {
                int cannonBonus = currentCannonData != null ? (int)currentCannonData.primaryValue : 0;
                enemy.TakeDamage(currentDamage + cannonBonus);
            }

            if (currentLightningData != null)
            {
                TriggerLightningArc(hitInfo.transform, currentLightningData);
            }

            if (currentCannonData != null && currentCannonData.knockbackForce > 0f)
            {
                EnemyAI enemyAI = hitInfo.GetComponent<EnemyAI>();
                if (enemyAI != null)
                {
                    Vector2 knockbackVelocity = rb.velocity.normalized * currentCannonData.knockbackForce;
                    enemyAI.ApplyKnockback(knockbackVelocity, 0.2f);
                }
            }

            ProcessImpact(hitInfo.transform.position);
        }
        else if (hitInfo.CompareTag("Environment"))
        {
            ProcessImpact(transform.position);
        }
    }

    void ProcessImpact(Vector3 impactPosition)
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

        if (currentPierceCount > 0)
        {
            currentPierceCount--;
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
        int shrapnelCount = Mathf.Max(1, currentShrapnelData.extraCount);
        float damageRatio = currentShrapnelData.secondaryValue > 0f ? currentShrapnelData.secondaryValue : 0.5f;
        float shrapnelSize = currentShrapnelData.sizeMultiplier > 0f ? currentShrapnelData.sizeMultiplier : 0.5f;
        int shrapnelDamage = Mathf.Max(1, Mathf.RoundToInt(currentDamage * damageRatio));

        float angleStep = 360f / shrapnelCount;

        for (int i = 0; i < shrapnelCount; i++)
        {
            float angle = i * angleStep;
            Vector2 dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
            Vector3 spawnPos = transform.position + (Vector3)(dir * 0.5f);

            GameObject shrapnel = Instantiate(gameObject, spawnPos, Quaternion.identity);
            shrapnel.SetActive(true); // Şarapnelin kesinlikle aktif başlamasını sağla

            Bullet shrapnelBullet = shrapnel.GetComponent<Bullet>();
            shrapnelBullet.originalScale = originalScale;
            shrapnelBullet.baseSpeed = baseSpeed * 0.8f;
            shrapnelBullet.Fire(dir, 0, 0, null, null, null, null, true, shrapnelDamage, shrapnelSize);
        }
    }

    void BounceToNearestEnemy(Vector3 currentPos)
    {
        currentRicochetCount--;

        GameObject[] enemies = GameObject.FindGameObjectsWithTag("Enemy");
        GameObject closestEnemy = null;
        float minDistance = Mathf.Infinity;

        foreach (GameObject enemy in enemies)
        {
            float distance = Vector2.Distance(currentPos, enemy.transform.position);
            if (distance < minDistance && distance > 0.1f)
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

            CancelInvoke("Deactivate");
            Invoke("Deactivate", lifeTime);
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
        int maxChainTargets = arcData.extraCount;
        int arcDamage = (int)arcData.primaryValue;

        Collider2D[] nearbyEnemies = Physics2D.OverlapCircleAll(hitEnemyTransform.position, chainRadius);
        int chainedCount = 0;

        foreach (Collider2D col in nearbyEnemies)
        {
            if (chainedCount >= maxChainTargets) break;

            if (col.CompareTag("Enemy") && col.transform != hitEnemyTransform)
            {
                EnemyHealth enemy = col.GetComponent<EnemyHealth>();
                if (enemy != null)
                {
                    enemy.TakeDamage(arcDamage);
                    chainedCount++;
                    Debug.DrawLine(hitEnemyTransform.position, col.transform.position, Color.yellow, 0.25f);
                }
            }
        }
    }

    void OnDisable()
    {
        CancelInvoke("Deactivate");
    }
}