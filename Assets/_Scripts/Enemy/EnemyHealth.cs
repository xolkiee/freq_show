using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EnemyHealth : MonoBehaviour
{
    [Serializable]
    public class ExpDropOption
    {
        public string label;
        public GameObject expPrefab;

        [Range(0f, 100f)]
        [Tooltip("Düşme ağırlığı / oranı (Örn: 70, 20, 10)")]
        public float dropWeight = 50f;
    }

    [Header("Can Ayarları")]
    public int maxHealth = 3;
    protected int currentHealth;

    [Header("Vuruş Geri Bildirimi (Hit Flash - Hitstop Yok)")]
    public Color enemyHitFlashColor = new Color(1f, 0.92f, 0.92f, 1f);
    public float enemyHitFlashDuration = 0.065f;

    [Header("EXP Düşürme Ayarları")]
    [Range(0f, 1f)]
    [Tooltip("Düşmandan herhangi bir EXP taşı düşme ihtimali (1 = kesin düşer, 0.5 = %50 ihtimal)")]
    public float overallDropChance = 1f;

    [Tooltip("Aynı anda kaç adet EXP taşı saçılacağı (Normal düşmanlar için 1-1, Tank/Boss için 3-5 yapabilirsin)")]
    public int minDropCount = 1;
    public int maxDropCount = 1;

    [Tooltip("Düşebilecek tüm EXP türlerini ve düşme oranlarını buraya ekle")]
    public List<ExpDropOption> expDropTable = new List<ExpDropOption>();

    [Header("Collectible (Can / Mıknatıs) Düşürme")]
    public bool canDropCollectibles = true;
    [Range(0f, 1f)]
    [Tooltip("Düşman öldüğünde Can (Heal) düşürme olasılığı (0.01 = %1, Mıknatıstan bağımsız hesaplanır)")]
    public float healDropChance = 0.01f;
    [Range(0f, 1f)]
    [Tooltip("Düşman öldüğünde Mıknatıs (Magnet) düşürme olasılığı (0.006 = %0.6, Candan bağımsız hesaplanır)")]
    public float magnetDropChance = 0.006f;
    [Tooltip("İsteğe bağlı özel prefab'lar (boş bırakılırsa CollectibleManager varsayılanını kullanır)")]
    public GameObject customHealPrefab;
    public GameObject customMagnetPrefab;

    protected bool isDead = false;

    private SpriteRenderer cachedEnemySprite;
    private Color cachedOriginalColor;
    private Coroutine enemyFlashRoutine;

    protected virtual void Start()
    {
        currentHealth = maxHealth;

        cachedEnemySprite = GetComponent<SpriteRenderer>();
        if (cachedEnemySprite == null)
        {
            cachedEnemySprite = GetComponentInChildren<SpriteRenderer>();
        }

        if (cachedEnemySprite != null)
        {
            cachedOriginalColor = cachedEnemySprite.color;
        }
    }

    public virtual void ApplyHealthMultiplier(float multiplier)
    {
        if (multiplier <= 0f || Mathf.Approximately(multiplier, 1f)) return;
        maxHealth = Mathf.Max(1, Mathf.RoundToInt(maxHealth * multiplier));
        currentHealth = maxHealth;
    }

    public virtual void TakeDamage(int damage)
    {
        if (isDead) return;

        currentHealth -= damage;

        if (currentHealth <= 0)
        {
            Die();
        }
        else if (cachedEnemySprite != null && gameObject.activeInHierarchy)
        {
            if (enemyFlashRoutine != null)
            {
                StopCoroutine(enemyFlashRoutine);
            }
            enemyFlashRoutine = StartCoroutine(EnemyHitFlashCoroutine());
        }
    }

    private IEnumerator EnemyHitFlashCoroutine()
    {
        cachedEnemySprite.color = enemyHitFlashColor;
        yield return new WaitForSeconds(enemyHitFlashDuration);
        if (cachedEnemySprite != null)
        {
            cachedEnemySprite.color = cachedOriginalColor;
        }
        enemyFlashRoutine = null;
    }

    protected virtual void Die()
    {
        isDead = true;
        SpawnExpGems();
        TrySpawnCollectibleDrop();
        Destroy(gameObject);
    }

    protected void TrySpawnCollectibleDrop()
    {
        if (!canDropCollectibles || this is BossHealth) return;

        // Can ve Mıknatıs olasılıkları birbirinden tamamen bağımsız olarak kontrol edilir
        if (UnityEngine.Random.value < healDropChance)
        {
            Vector2 healOffset = UnityEngine.Random.insideUnitCircle * 0.35f;
            CollectibleManager.SpawnCollectible(CollectibleType.Heal, (Vector2)transform.position + healOffset, customHealPrefab);
        }

        if (UnityEngine.Random.value < magnetDropChance)
        {
            Vector2 magnetOffset = UnityEngine.Random.insideUnitCircle * 0.45f;
            CollectibleManager.SpawnCollectible(CollectibleType.Magnet, (Vector2)transform.position + magnetOffset, customMagnetPrefab);
        }
    }

    protected void SpawnExpGems()
    {
        if (expDropTable == null || expDropTable.Count == 0) return;
        if (UnityEngine.Random.value > overallDropChance) return;

        float totalWeight = 0f;
        for (int i = 0; i < expDropTable.Count; i++)
        {
            if (expDropTable[i].expPrefab != null && expDropTable[i].dropWeight > 0f)
            {
                totalWeight += expDropTable[i].dropWeight;
            }
        }

        if (totalWeight <= 0f) return;

        int count = UnityEngine.Random.Range(Mathf.Max(1, minDropCount), Mathf.Max(minDropCount, maxDropCount) + 1);

        for (int c = 0; c < count; c++)
        {
            GameObject selectedPrefab = PickWeightedExp(totalWeight);
            if (selectedPrefab != null)
            {
                Vector2 scatter = (count > 1) ? UnityEngine.Random.insideUnitCircle * 0.45f : Vector2.zero;
                Instantiate(selectedPrefab, (Vector2)transform.position + scatter, Quaternion.identity);
            }
        }
    }

    private GameObject PickWeightedExp(float totalWeight)
    {
        float roll = UnityEngine.Random.Range(0f, totalWeight);
        float cumulative = 0f;

        for (int i = 0; i < expDropTable.Count; i++)
        {
            ExpDropOption option = expDropTable[i];
            if (option.expPrefab == null || option.dropWeight <= 0f) continue;

            cumulative += option.dropWeight;
            if (roll <= cumulative)
            {
                return option.expPrefab;
            }
        }

        return null;
    }
}
