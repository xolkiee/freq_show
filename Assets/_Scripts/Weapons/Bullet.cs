using UnityEngine;

public class Bullet : MonoBehaviour
{
    public float baseSpeed = 20f;
    public float lifeTime = 2f;

    private Rigidbody2D rb;
    private Vector3 originalScale; // Prefabın Unity Inspector'daki orijinal boyutu

    private int currentPierceCount;
    private int currentRicochetCount;
    private int currentCannonballLevel;
    private int currentShrapnelLevel;
    private int currentExtraDamage;
    private float currentSizeMultiplier = 1f;
    private int currentMagmaLevel;
    public GameObject magmaPoolPrefab;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        originalScale = transform.localScale; // Unity'de ayarladığın Scale'i hafızaya al
    }

    public void Fire(Vector2 direction, int pierceCount, int ricochetCount, int cannonLevel, int shrapnelLevel, int magmaLevel, bool isShrapnel = false, int extraDamage = 0, float sizeMultiplier = 1f)
    {
        currentPierceCount = pierceCount;
        currentRicochetCount = ricochetCount;
        currentCannonballLevel = cannonLevel;
        currentShrapnelLevel = shrapnelLevel;
        currentMagmaLevel = magmaLevel;
        currentExtraDamage = extraDamage;
        currentSizeMultiplier = sizeMultiplier;

        float actualSpeed = currentCannonballLevel > 0 ? baseSpeed * 0.5f : baseSpeed;

        // Prefabın kendi originalScale değerini baz alarak boyutlandırıyoruz
        if (isShrapnel)
        {
            transform.localScale = originalScale * 0.5f * currentSizeMultiplier;
        }
        else
        {
            float cannonMultiplier = currentCannonballLevel > 0 ? 1.5f : 1f;
            transform.localScale = originalScale * cannonMultiplier * currentSizeMultiplier;
        }

        rb.velocity = direction * actualSpeed;
        transform.up = direction;

        Invoke("Deactivate", lifeTime);
    }

    void Deactivate()
    {
        gameObject.SetActive(false);
    }

    void OnTriggerEnter2D(Collider2D hitInfo)
    {
        if (hitInfo.CompareTag("Enemy"))
        {
            EnemyHealth enemy = hitInfo.GetComponent<EnemyHealth>();
            if (enemy != null)
            {
                // Gülle ekstra hasar verebilir (örneğin seviye başına +1 hasar)
                int damage = currentCannonballLevel > 0 ? 1 + currentCannonballLevel : 1;
                int totalDamage = damage + currentExtraDamage;
                enemy.TakeDamage(totalDamage);
            }

            // YILDIRIM ARKI KONTROLÜ
            PlayerUpgradeManager um = FindObjectOfType<PlayerUpgradeManager>();
            if (um != null)
            {
                int arcLevel = (int)um.GetUpgradeValue(UpgradeID.LightningArc);
                if (arcLevel > 0)
                {
                    TriggerLightningArc(hitInfo.transform, arcLevel);
                }
            }

            // GÜLLE İTME (KNOCKBACK) MANTIĞI
            if (currentCannonballLevel > 0)
            {
                EnemyAI enemyAI = hitInfo.GetComponent<EnemyAI>();
                if (enemyAI != null)
                {
                    Vector2 knockbackVelocity = rb.velocity.normalized * (currentCannonballLevel * 10f);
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

    // Merminin çarpma sonrası karar mekanizması
    void ProcessImpact(Vector3 impactPosition)
    {
        if (currentMagmaLevel > 0 && magmaPoolPrefab != null)
        {
            GameObject pool = Instantiate(magmaPoolPrefab, impactPosition, Quaternion.identity);
            pool.GetComponent<MagmaPool>().Setup(currentMagmaLevel, 3f + currentMagmaLevel);
            Debug.Log($"Magma Test -> Seviye: {currentMagmaLevel}, Prefab Var mı?: {magmaPoolPrefab != null}");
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
            if (currentShrapnelLevel > 0)
            {
                ExplodeIntoShrapnel();
            }
            Deactivate();
        }
    }

    // ŞARAPNEL MANTIĞI: Etrafa küçük mermiler saç
    void ExplodeIntoShrapnel()
    {
        int shrapnelCount = currentShrapnelLevel * 3;
        float angleStep = 360f / shrapnelCount;

        for (int i = 0; i < shrapnelCount; i++)
        {
            float angle = i * angleStep;
            Vector2 dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));

            Vector3 spawnPos = transform.position + (Vector3)(dir * 0.5f);

            GameObject shrapnel = Instantiate(gameObject, spawnPos, Quaternion.identity);
            Bullet shrapnelBullet = shrapnel.GetComponent<Bullet>();

            shrapnelBullet.originalScale = originalScale; // Şarapnelin ana merminin o anki büyümüş halini baz almaması için
            shrapnelBullet.baseSpeed = baseSpeed * 0.8f;
            shrapnelBullet.Fire(dir, 0, 0, 0, 0, 0, true, 0, 1f);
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
            rb.velocity = newDirection * (currentCannonballLevel > 0 ? baseSpeed * 0.5f : baseSpeed);
            transform.up = newDirection;

            CancelInvoke("Deactivate");
            Invoke("Deactivate", lifeTime);
        }
        else
        {
            if (currentShrapnelLevel > 0) ExplodeIntoShrapnel();
            Deactivate();
        }
    }

    void TriggerLightningArc(Transform hitEnemyTransform, int arcLevel)
    {
        float chainRadius = 4f + arcLevel;
        int maxChainTargets = arcLevel * 2;
        int arcDamage = arcLevel;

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

                    Debug.Log($"<color=yellow>ŞİMŞEK ARKI: Elektrik {hitEnemyTransform.name} üzerinden {col.gameObject.name} isimli düşmana sıçradı!</color>");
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