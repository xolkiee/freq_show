using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class BossHealth : EnemyHealth
{
    [Header("Boss Faz ve Görsel Geri Bildirim")]
    [Range(0.1f, 0.9f)]
    public float phase2HealthRatio = 0.5f; // Can %50'ye düşünce 2. faz başlar
    public SpriteRenderer bossSprite;
    public Color hitFlashColor = new Color(1f, 0.4f, 0.8f, 1f);
    public float flashDuration = 0.08f;

    [Header("UI Bağlantısı (Opsiyonel)")]
    public Slider healthSlider;

    public event Action OnPhase2Started;
    public event Action<int, int> OnBossHealthChanged;

    private bool isPhase2 = false;
    private Color originalColor;
    private Coroutine flashCoroutine;

    protected override void Start()
    {
        base.Start();

        if (bossSprite == null)
            bossSprite = GetComponentInChildren<SpriteRenderer>();

        if (bossSprite != null)
            originalColor = bossSprite.color;

        UpdateHealthUI();
    }

    public override void TakeDamage(int damage)
    {
        if (isDead) return;

        base.TakeDamage(damage);
        UpdateHealthUI();
        TriggerHitFlash();

        // Can %50'nin altına düştüyse 2. Fazı bir kez tetikle
        if (!isPhase2 && !isDead && (float)currentHealth / maxHealth <= phase2HealthRatio)
        {
            isPhase2 = true;
            Debug.Log(">>> BOSS 2. FAZA GEÇTİ! (Şüphe Silüeti Hızlandı)");
            OnPhase2Started?.Invoke();
        }
    }

    private void UpdateHealthUI()
    {
        OnBossHealthChanged?.Invoke(Mathf.Max(0, currentHealth), maxHealth);

        if (healthSlider != null)
        {
            healthSlider.maxValue = maxHealth;
            healthSlider.value = Mathf.Max(0, currentHealth);
        }
    }

    private void TriggerHitFlash()
    {
        if (bossSprite == null) return;

        if (flashCoroutine != null)
            StopCoroutine(flashCoroutine);

        flashCoroutine = StartCoroutine(HitFlashRoutine());
    }

    private IEnumerator HitFlashRoutine()
    {
        bossSprite.color = hitFlashColor;
        yield return new WaitForSeconds(flashDuration);
        if (bossSprite != null)
            bossSprite.color = originalColor;
    }

    protected override void Die()
    {
        if (BossEncounterManager.Instance != null)
        {
            BossEncounterManager.Instance.OnBossDefeated();
        }

        base.Die();
    }
}