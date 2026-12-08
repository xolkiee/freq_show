using UnityEngine;

public class PlayerDamageAura : MonoBehaviour
{
    [Header("Aura Ayarları")]
    [Tooltip("Temel hasar verme aralığı (saniye). speedMultiplier ile hızlanabilir.")]
    public float baseTickInterval = 0.5f;

    [Tooltip("İsteğe bağlı: Aura görseli olacak çocuk obje (ör. halka / ses dalgası)")]
    public GameObject auraVisualObj;

    private PlayerUpgradeManager upgradeManager;
    private PlayerHealth playerHealth;
    private float tickTimer = 0f;

    void Start()
    {
        upgradeManager = GetComponent<PlayerUpgradeManager>();
        playerHealth = GetComponent<PlayerHealth>();

        if (auraVisualObj != null)
        {
            auraVisualObj.SetActive(false);
        }
    }

    void Update()
    {
        // Oyuncu öldüyse veya yetenek yöneticisi yoksa aurayı kapat
        if (upgradeManager == null || (playerHealth != null && playerHealth.isDead))
        {
            if (auraVisualObj != null && auraVisualObj.activeSelf)
                auraVisualObj.SetActive(false);
            return;
        }

        UpgradeLevelData auraData = upgradeManager.GetUpgradeLevelData(UpgradeID.DamageAura);

        // Yetenek henüz alınmadıysa pasif kal
        if (auraData == null)
        {
            if (auraVisualObj != null && auraVisualObj.activeSelf)
                auraVisualObj.SetActive(false);
            return;
        }

        float radius = auraData.secondaryValue > 0f ? auraData.secondaryValue : 2f;

        // Görsel objeyi aktif et ve yarıçapa göre boyutlandır
        if (auraVisualObj != null)
        {
            if (!auraVisualObj.activeSelf) auraVisualObj.SetActive(true);
            float diameter = radius * 2f;
            auraVisualObj.transform.localScale = new Vector3(diameter, diameter, 1f);
        }

        // Hasar zamanlayıcısı
        float speedMult = auraData.speedMultiplier > 0f ? auraData.speedMultiplier : 1f;
        float currentInterval = baseTickInterval / speedMult;

        tickTimer -= Time.deltaTime;
        if (tickTimer <= 0f)
        {
            tickTimer = currentInterval;
            DealAuraDamage(auraData, radius);
        }
    }

    private void DealAuraDamage(UpgradeLevelData auraData, float radius)
    {
        int damage = Mathf.Max(1, (int)auraData.primaryValue);
        float knockback = auraData.knockbackForce;

        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, radius);

        foreach (Collider2D col in hits)
        {
            if (col == null || !col.CompareTag("Enemy")) continue;

            EnemyHealth enemyHealth = col.GetComponent<EnemyHealth>();
            if (enemyHealth != null)
            {
                enemyHealth.TakeDamage(damage);
            }

            if (knockback > 0f)
            {
                EnemyAI enemyAI = col.GetComponent<EnemyAI>();
                if (enemyAI != null)
                {
                    Vector2 pushDir = (col.transform.position - transform.position).normalized;
                    enemyAI.ApplyKnockback(pushDir * knockback, 0.12f);
                }
            }
        }
    }

    // Scene ekranında aura menzilini görmek için
    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, 2.5f);
    }
}