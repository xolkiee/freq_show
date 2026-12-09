using UnityEngine;

public class PlayerDamageAura : MonoBehaviour
{
    [Header("Aura Ayarları")]
    [Tooltip("Temel hasar verme aralığı (saniye). speedMultiplier ile hızlanabilir.")]
    public float baseTickInterval = 0.5f;

    [Tooltip("Aura görseli olacak çocuk obje (ör. halka / ses dalgası)")]
    public GameObject auraVisualObj;

    [Header("FFT (Müzik & Bas) Rezonansı")]
    [Tooltip("Bas yoğunluğu (Sub-Bass) yükseldiğinde aura menzilinin en fazla ne kadar genişleyeceği (0.25 = +%25 yarıçap)")]
    [Range(0f, 0.6f)]
    public float maxSubBassRadiusBonus = 0.25f;

    [Tooltip("Kick vurduğunda görsel halkanın anlık ses dalgası sıçrama çarpanı")]
    [Range(0f, 0.35f)]
    public float kickPulseBonus = 0.14f;

    public float pulseDecaySpeed = 8f;

    private PlayerUpgradeManager upgradeManager;
    private PlayerHealth playerHealth;
    private float tickTimer = 0f;

    private float targetSubBonusRatio = 0f;
    private float currentSubBonusRatio = 0f;
    private float currentKickPulse = 0f;
    private float lastActiveRadius = 2f;

    void OnEnable()
    {
        GameEvents.OnSubIntensity += HandleSubIntensity;
        GameEvents.OnKickHit += HandleKickPulse;
    }

    void OnDisable()
    {
        GameEvents.OnSubIntensity -= HandleSubIntensity;
        GameEvents.OnKickHit -= HandleKickPulse;
    }

    void Start()
    {
        upgradeManager = GetComponent<PlayerUpgradeManager>();
        playerHealth = GetComponent<PlayerHealth>();

        if (auraVisualObj != null)
        {
            // Görsel alt objede yanlışlıkla fiziksel/trigger Collider2D varsa kapat (oyuncunun Rigidbody2D'sine birleşip XP toplamasını önler)
            Collider2D[] childColliders = auraVisualObj.GetComponentsInChildren<Collider2D>(true);
            foreach (Collider2D col in childColliders)
            {
                col.enabled = false;
            }

            auraVisualObj.SetActive(false);
        }
    }

    private void HandleSubIntensity(float intensity)
    {
        // intensity genelde 0 - 60+ aralığında gelir; normalize edip maksimum bonus oranına eşle
        float normalized = Mathf.Clamp01(intensity / 55f);
        targetSubBonusRatio = normalized * maxSubBassRadiusBonus;
    }

    private void HandleKickPulse()
    {
        currentKickPulse = kickPulseBonus;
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

        currentSubBonusRatio = Mathf.Lerp(currentSubBonusRatio, targetSubBonusRatio, Time.deltaTime * 10f);
        currentKickPulse = Mathf.MoveTowards(currentKickPulse, 0f, Time.deltaTime * pulseDecaySpeed * 0.2f);

        float baseRadius = auraData.secondaryValue > 0f ? auraData.secondaryValue : 2f;
        // Bas frekansı yükseldiğinde hem görsel hem gerçek hasar yarıçapı genişler
        float effectiveDamageRadius = baseRadius * (1f + currentSubBonusRatio);
        float visualRadius = baseRadius * (1f + currentSubBonusRatio + currentKickPulse);
        lastActiveRadius = effectiveDamageRadius;

        if (auraVisualObj != null)
        {
            if (!auraVisualObj.activeSelf) auraVisualObj.SetActive(true);
            float diameter = visualRadius * 2f;
            auraVisualObj.transform.localScale = new Vector3(diameter, diameter, 1f);
        }

        // Hasar zamanlayıcısı
        float speedMult = auraData.speedMultiplier > 0f ? auraData.speedMultiplier : 1f;
        float currentInterval = baseTickInterval / speedMult;

        tickTimer -= Time.deltaTime;
        if (tickTimer <= 0f)
        {
            tickTimer = currentInterval;
            DealAuraDamage(auraData, effectiveDamageRadius);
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

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, lastActiveRadius);
    }
}