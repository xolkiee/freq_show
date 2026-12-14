using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerHealth : MonoBehaviour
{
    public int maxHealth = 100;
    public int currentHealth;

    [Header("Co-op Canlandırma (Revive) Ayarları")]
    [Tooltip("2 oyunculu modda ilk düşen oyuncu direkt ölmek yerine canlandırma aurasıyla yere düşer")]
    public bool enableCoopRevive = true;

    [Tooltip("Oyuncu uyandırıldığında maksimum canının yüzde kaçıyla kalkacağı (0.5 = %50)")]
    [Range(0.1f, 1f)]
    public float reviveHealthRatio = 0.5f;

    [Tooltip("Uyandıktan hemen sonra mermi ortasında tekrar ölmemek için kısa dokunulmazlık süresi (sn)")]
    public float postReviveInvulnerabilityDuration = 2f;

    [Tooltip("Yerde baygın beklerken cesedin görüneceği soluk renk")]
    public Color downedTintColor = new Color(0.55f, 0.55f, 0.65f, 0.65f);

    [Header("Hasar Sonrası Ölümsüzlük (i-frames)")]
    [Tooltip("Hasar aldıktan sonra tekrar hasar alınmayan dokunulmazlık süresi (0.6 - 1.0 sn)")]
    public float damageInvulnerabilityDuration = 0.75f;

    [Header("Düşük Can Görsel Uyarısı")]
    [Range(0.1f, 0.5f)]
    public float lowHealthWarningRatio = 0.30f;
    public Color lowHealthBlinkColor = new Color(1f, 0.22f, 0.25f, 1f);

    [HideInInspector]
    public int myPlayerIndex; // 0 = Player 1, 1 = Player 2

    [HideInInspector] public bool isDead = false;
    [HideInInspector] public bool isDowned = false;
    [HideInInspector] public bool isPermanentlyDead = false;

    private bool isInvulnerable = false;
    private Coroutine invulnerabilityCoroutine;
    private int downCount = 0;

    private PlayerController playerController;
    private PlayerShooting playerShooting;
    private Rigidbody2D rb;
    private PlayerReviveZone reviveZone;

    private readonly List<Collider2D> collidersToRestore = new List<Collider2D>();
    private readonly List<(SpriteRenderer renderer, Color originalColor)> downedBodySprites = new List<(SpriteRenderer, Color)>();
    private readonly List<(SpriteRenderer renderer, Color originalColor)> bodySpritesForWarning = new List<(SpriteRenderer, Color)>();
    private bool isShowingLowHealthWarning = false;

    void Start()
    {
        currentHealth = maxHealth;
        playerController = GetComponent<PlayerController>();
        playerShooting = GetComponent<PlayerShooting>();
        rb = GetComponent<Rigidbody2D>();
        reviveZone = GetComponent<PlayerReviveZone>();

        CacheBodySprites();

        PlayerInput pi = GetComponent<PlayerInput>();
        if (pi != null)
        {
            myPlayerIndex = pi.playerIndex;
        }

        GameEvents.TriggerHealthChanged(myPlayerIndex, currentHealth, maxHealth);
    }

    private void CacheBodySprites()
    {
        bodySpritesForWarning.Clear();
        PlayerDamageAura damageAura = GetComponent<PlayerDamageAura>();
        GameObject auraObj = damageAura != null ? damageAura.auraVisualObj : null;
        GameObject shieldObj = playerController != null ? playerController.shieldVisualObj : null;

        foreach (var sr in GetComponentsInChildren<SpriteRenderer>(false))
        {
            if (sr == null || !sr.enabled) continue;
            if (auraObj != null && (sr.gameObject == auraObj || sr.transform.IsChildOf(auraObj.transform))) continue;
            if (shieldObj != null && (sr.gameObject == shieldObj || sr.transform.IsChildOf(shieldObj.transform))) continue;

            bodySpritesForWarning.Add((sr, sr.color));
        }
    }

    void Update()
    {
        if (isDead || isInvulnerable || maxHealth <= 0)
        {
            isShowingLowHealthWarning = false;
            return;
        }

        float hpRatio = (float)currentHealth / maxHealth;
        if (hpRatio <= lowHealthWarningRatio && currentHealth > 0)
        {
            isShowingLowHealthWarning = true;
            float speed = hpRatio <= 0.15f ? 13f : 8f;
            float t = (Mathf.Sin(Time.time * speed) + 1f) * 0.5f;

            foreach (var entry in bodySpritesForWarning)
            {
                if (entry.renderer != null)
                {
                    entry.renderer.color = Color.Lerp(entry.originalColor, lowHealthBlinkColor, t * 0.85f);
                }
            }
        }
        else if (isShowingLowHealthWarning)
        {
            isShowingLowHealthWarning = false;
            RestoreWarningSpriteColors();
        }
    }

    private void RestoreWarningSpriteColors()
    {
        foreach (var entry in bodySpritesForWarning)
        {
            if (entry.renderer != null)
            {
                entry.renderer.color = entry.originalColor;
            }
        }
    }

    public void TakeDamage(int damageAmount)
    {
        if (isDead || isInvulnerable) return;

        if (playerController != null && playerController.isDashing)
        {
            Debug.Log($"Player {myPlayerIndex + 1} Dodge attı, hasardan kaçınıldı!");
            return;
        }

        currentHealth -= damageAmount;

        GameEvents.TriggerPlayerDamaged(myPlayerIndex, damageAmount);
        GameEvents.TriggerHealthChanged(myPlayerIndex, Mathf.Max(0, currentHealth), maxHealth);

        if (currentHealth <= 0)
        {
            currentHealth = 0;
            HandleZeroHealth();
        }
        else if (damageInvulnerabilityDuration > 0f)
        {
            if (invulnerabilityCoroutine != null)
            {
                StopCoroutine(invulnerabilityCoroutine);
            }
            invulnerabilityCoroutine = StartCoroutine(DamageInvulnerabilityRoutine(damageInvulnerabilityDuration));
        }
    }

    private IEnumerator DamageInvulnerabilityRoutine(float duration)
    {
        isInvulnerable = true;
        float elapsed = 0f;
        bool blinkToggle = false;
        const float blinkStep = 0.08f;

        while (elapsed < duration && !isDead)
        {
            blinkToggle = !blinkToggle;
            foreach (var entry in bodySpritesForWarning)
            {
                if (entry.renderer != null)
                {
                    Color c = entry.originalColor;
                    entry.renderer.color = blinkToggle
                        ? new Color(1f, 1f, 1f, 0.35f)
                        : c;
                }
            }

            yield return new WaitForSeconds(blinkStep);
            elapsed += blinkStep;
        }

        if (!isDead)
        {
            RestoreWarningSpriteColors();
        }
        isInvulnerable = false;
        invulnerabilityCoroutine = null;
    }

    public bool CanHeal()
    {
        return !isDead && currentHealth < maxHealth;
    }

    public int Heal(int amount)
    {
        if (isDead || amount <= 0 || currentHealth >= maxHealth) return 0;

        int previousHealth = currentHealth;
        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        int healed = currentHealth - previousHealth;

        if (healed > 0)
        {
            GameEvents.TriggerHealthChanged(myPlayerIndex, currentHealth, maxHealth);
            Debug.Log($"Player {myPlayerIndex + 1} +{healed} can kazandı! ({currentHealth}/{maxHealth})");
        }

        return healed;
    }

    private void HandleZeroHealth()
    {
        if (isDead) return;

        // Sahnede hâlâ ayakta başka bir takım arkadaşı varsa "Downed" (kaldırılabilir) durumuna geç
        bool hasAliveTeammate = enableCoopRevive &&
                                GameManager.Instance != null &&
                                GameManager.Instance.GetAlivePlayerCount() > 1;

        if (hasAliveTeammate)
        {
            EnterDownedState();
        }
        else
        {
            FinalizePermanentDeath(wasAlreadyDowned: false);
        }
    }

    private void EnterDownedState()
    {
        isDead = true;
        isDowned = true;
        downCount++;

        Debug.Log($"Player {myPlayerIndex + 1} yere düştü! Takım arkadaşı canlandırma aurasında bekleyerek uyandırabilir.");

        // 0. Etiketi kaldır: düşmanlar, EXP taşları, LevelUp ve kamera artık hayattaki oyuncuya odaklanır
        gameObject.tag = "Untagged";

        // 1. Vücut görselini tamamen gizleme; yerde baygın olduğu belli olacak şekilde soluklaştır
        RestoreWarningSpriteColors();
        downedBodySprites.Clear();
        PlayerDamageAura damageAura = GetComponent<PlayerDamageAura>();
        GameObject auraObj = damageAura != null ? damageAura.auraVisualObj : null;
        GameObject shieldObj = playerController != null ? playerController.shieldVisualObj : null;

        foreach (var sr in GetComponentsInChildren<SpriteRenderer>(false))
        {
            if (sr == null || !sr.enabled) continue;
            if (auraObj != null && (sr.gameObject == auraObj || sr.transform.IsChildOf(auraObj.transform))) continue;
            if (shieldObj != null && (sr.gameObject == shieldObj || sr.transform.IsChildOf(shieldObj.transform))) continue;

            downedBodySprites.Add((sr, sr.color));
            sr.color = downedTintColor;
        }

        if (auraObj != null) auraObj.SetActive(false);
        if (shieldObj != null) shieldObj.SetActive(false);

        // 2. Yalnızca şu an aktif olan çarpışmaları kaydet ve kapat (DamageAura vb. kapalı collider'lar sonradan açılmasın)
        collidersToRestore.Clear();
        foreach (var col in GetComponentsInChildren<Collider2D>(false))
        {
            if (col != null && col.enabled)
            {
                collidersToRestore.Add(col);
                col.enabled = false;
            }
        }

        // 3. Fiziği, hareketi ve ateş etmeyi durdur
        if (rb != null)
        {
            rb.velocity = Vector2.zero;
            rb.simulated = false;
        }

        if (playerController != null) playerController.enabled = false;
        if (playerShooting != null) playerShooting.enabled = false;

        // 4. Canlı oyuncu sayısını 1 azalt ve olayı duyur
        GameEvents.TriggerPlayerDowned(myPlayerIndex);
        if (GameManager.Instance != null)
        {
            GameManager.Instance.PlayerDied();
        }

        // 5. Canlandırma aurasını ve çift sayacı başlat (prefab'da bileşen yoksa otomatik ekler)
        if (reviveZone == null)
        {
            reviveZone = gameObject.AddComponent<PlayerReviveZone>();
        }
        reviveZone.ActivateZone(downCount);
    }

    public void Revive()
    {
        if (!isDowned || isPermanentlyDead) return;

        isDowned = false;
        isDead = false;

        // 1. Etiketi geri ver
        gameObject.tag = "Player";

        // 2. Canı yenile ve UI'ı güncelle
        currentHealth = Mathf.Max(1, Mathf.RoundToInt(maxHealth * reviveHealthRatio));
        GameEvents.TriggerHealthChanged(myPlayerIndex, currentHealth, maxHealth);

        // 3. Görsel ve collider'ları eski durumuna döndür
        foreach (var entry in downedBodySprites)
        {
            if (entry.renderer != null)
            {
                entry.renderer.enabled = true;
                entry.renderer.color = entry.originalColor;
            }
        }

        foreach (var col in collidersToRestore)
        {
            if (col != null)
            {
                col.enabled = true;
            }
        }

        // 4. Fizik ve kontrolleri geri aç
        if (rb != null)
        {
            rb.simulated = true;
            rb.velocity = Vector2.zero;
        }

        if (playerController != null) playerController.enabled = true;
        if (playerShooting != null) playerShooting.enabled = true;

        // 5. GameManager'a ve sisteme bildir
        if (GameManager.Instance != null)
        {
            GameManager.Instance.PlayerRevived();
        }
        GameEvents.TriggerPlayerRevived(myPlayerIndex);

        if (GameFeelManager.Instance != null)
        {
            GameFeelManager.Instance.ShakeCamera(0.18f, 0.15f);
        }

        TriggerReviveShockwave();

        Debug.Log($"Player {myPlayerIndex + 1} uyandırıldı! Can: {currentHealth}/{maxHealth}");

        // 6. Uyandıktan sonra kısa süreli dokunulmazlık (mermi ortasında anında geri düşmemesi için)
        if (postReviveInvulnerabilityDuration > 0f)
        {
            StartCoroutine(PostReviveInvulnerabilityRoutine());
        }
    }

    private void TriggerReviveShockwave()
    {
        const float waveRadius = 2.6f;
        CombatVfxHelper.SpawnExpandingRing(transform.position, waveRadius, new Color(0.2f, 1f, 0.65f, 0.95f), 0.28f, 0.18f);

        int bulletLayer = LayerMask.NameToLayer("EnemyBullet");
        Collider2D[] nearby = Physics2D.OverlapCircleAll(transform.position, waveRadius);
        foreach (Collider2D col in nearby)
        {
            if (col == null) continue;

            if (col.TryGetComponent<EnemyBullet>(out _) || col.CompareTag("EnemyBullet") ||
                (bulletLayer >= 0 && col.gameObject.layer == bulletLayer))
            {
                col.gameObject.SetActive(false);
            }
            else if (col.CompareTag("Enemy") && col.TryGetComponent<EnemyAI>(out EnemyAI ai))
            {
                Vector2 pushDir = ((Vector2)col.transform.position - (Vector2)transform.position).normalized;
                ai.ApplyKnockback(pushDir * 10f, 0.22f);
            }
        }
    }

    public void FinalizePermanentDeath(bool wasAlreadyDowned = true)
    {
        if (isPermanentlyDead) return;

        isDowned = false;
        isDead = true;
        isPermanentlyDead = true;

        Debug.Log($"Player {myPlayerIndex + 1} kalıcı olarak öldü!");
        GameEvents.TriggerPlayerDied(myPlayerIndex);

        if (reviveZone != null)
        {
            reviveZone.DeactivateZone();
        }

        gameObject.tag = "Untagged";

        // Tüm görselleri kapat
        foreach (var sr in GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sr != null) sr.enabled = false;
        }

        // Tüm çarpışmaları kapat
        foreach (var col in GetComponentsInChildren<Collider2D>(true))
        {
            if (col != null) col.enabled = false;
        }

        if (rb != null)
        {
            rb.velocity = Vector2.zero;
            rb.simulated = false;
        }

        if (playerController != null) playerController.enabled = false;
        if (playerShooting != null) playerShooting.enabled = false;

        // Eğer oyuncu zaten Downed durumundayken süresi dolduysa alivePlayers daha önce düşürülmüştü, ikinci kez düşürme
        if (!wasAlreadyDowned && GameManager.Instance != null)
        {
            GameManager.Instance.PlayerDied();
        }
    }

    private IEnumerator PostReviveInvulnerabilityRoutine()
    {
        isInvulnerable = true;
        float elapsed = 0f;
        bool dim = false;

        while (elapsed < postReviveInvulnerabilityDuration && !isDead)
        {
            dim = !dim;
            foreach (var entry in downedBodySprites)
            {
                if (entry.renderer != null)
                {
                    Color c = entry.originalColor;
                    c.a = dim ? 0.45f : entry.originalColor.a;
                    entry.renderer.color = c;
                }
            }

            yield return new WaitForSeconds(0.12f);
            elapsed += 0.12f;
        }

        foreach (var entry in downedBodySprites)
        {
            if (entry.renderer != null && !isDead)
            {
                entry.renderer.color = entry.originalColor;
            }
        }

        isInvulnerable = false;
    }
}