using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

public class BossHealth : EnemyHealth
{
    [Header("Co-op Can Ölçeklendirme")]
    [Tooltip("Açıkken 2 oyunculu Co-op modda Boss maksimum canı otomatik ölçeklenir")]
    public bool scaleWithPlayerCount = true;
    [Range(1.1f, 2.5f)]
    public float twoPlayerHealthMultiplier = 1.65f;

    [Header("Boss Faz ve Görsel Geri Bildirim")]
    public string bossDisplayName = "ŞÜPHE SİLÜETİ";
    [Range(0.1f, 0.9f)]
    public float phase2HealthRatio = 0.5f;
    public SpriteRenderer bossSprite;
    public Color hitFlashColor = new Color(1f, 0.4f, 0.8f, 1f);
    public float flashDuration = 0.08f;

    [Header("Boss Can Barı Görünüm Ayarları")]
    public Slider healthSlider;
    public Vector2 bossBarSize = new Vector2(500f, 34f);
    public Color phase1BarColor = new Color(0.75f, 0.16f, 0.55f, 1f);
    public Color phase2BarColor = new Color(0.98f, 0.18f, 0.24f, 1f);

    public event Action OnPhase2Started;
    public event Action<int, int> OnBossHealthChanged;
    public event Action<int> OnBossDamaged;

    private bool isPhase2 = false;
    private bool barStyled = false;
    private Color originalColor;
    private Coroutine flashCoroutine;
    private Image sliderFillImage;
    private TextMeshProUGUI bossBarLabel;

    void Awake()
    {
        if (scaleWithPlayerCount)
        {
            int totalPlayers = PlayerInput.all.Count;
            if (totalPlayers > 1)
            {
                maxHealth = Mathf.RoundToInt(maxHealth * twoPlayerHealthMultiplier);
            }
        }

        currentHealth = maxHealth;
    }

    protected override void Start()
    {
        currentHealth = maxHealth;

        if (bossSprite == null)
            bossSprite = GetComponentInChildren<SpriteRenderer>();

        if (bossSprite != null)
            originalColor = bossSprite.color;

        StyleBossHealthBarIfNeeded();
        UpdateHealthUI();
    }

    public override void TakeDamage(int damage)
    {
        if (isDead) return;

        currentHealth -= damage;

        if (!isPhase2 && currentHealth > 0 && (float)currentHealth / maxHealth <= phase2HealthRatio)
        {
            isPhase2 = true;
            Debug.Log(">>> BOSS 2. FAZA GEÇTİ! (Şüphe Silüeti Hızlandı)");
            if (GameFeelManager.Instance != null)
            {
                GameFeelManager.Instance.ShakeCamera(0.3f, 0.22f);
            }
            CombatVfxHelper.SpawnExpandingRing(transform.position, 4.2f, new Color(1f, 0.2f, 0.4f, 0.95f), 0.32f, 0.2f);
            OnPhase2Started?.Invoke();
        }

        StyleBossHealthBarIfNeeded();
        UpdateHealthUI();
        TriggerHitFlash();

        if (currentHealth <= 0)
        {
            Die();
        }
        else
        {
            OnBossDamaged?.Invoke(damage);
        }
    }

    private void StyleBossHealthBarIfNeeded()
    {
        if (barStyled || healthSlider == null) return;
        barStyled = true;

        healthSlider.interactable = false;
        RectTransform rt = healthSlider.GetComponent<RectTransform>();
        if (rt != null)
        {
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.localScale = Vector3.one;
            rt.sizeDelta = bossBarSize;
            rt.anchoredPosition = new Vector2(0f, -16f);
        }

        if (healthSlider.handleRect != null)
        {
            healthSlider.handleRect.gameObject.SetActive(false);
        }

        Transform bgTr = healthSlider.transform.Find("Background");
        if (bgTr != null)
        {
            if (bgTr.TryGetComponent<RectTransform>(out RectTransform bgRt))
            {
                bgRt.anchorMin = Vector2.zero;
                bgRt.anchorMax = Vector2.one;
                bgRt.offsetMin = Vector2.zero;
                bgRt.offsetMax = Vector2.zero;
            }
            if (bgTr.TryGetComponent<Image>(out Image bgImg))
            {
                bgImg.color = new Color(0.10f, 0.05f, 0.14f, 0.94f);
            }
        }

        if (healthSlider.fillRect != null)
        {
            Transform fillArea = healthSlider.fillRect.parent;
            if (fillArea != null && fillArea.TryGetComponent<RectTransform>(out RectTransform areaRt))
            {
                areaRt.anchorMin = Vector2.zero;
                areaRt.anchorMax = Vector2.one;
                areaRt.offsetMin = new Vector2(3f, 3f);
                areaRt.offsetMax = new Vector2(-3f, -3f);
            }

            healthSlider.fillRect.offsetMin = Vector2.zero;
            healthSlider.fillRect.offsetMax = Vector2.zero;
            sliderFillImage = healthSlider.fillRect.GetComponent<Image>();
        }

        Transform existingLabel = healthSlider.transform.Find("BossBarLabel");
        if (existingLabel != null)
        {
            bossBarLabel = existingLabel.GetComponent<TextMeshProUGUI>();
        }

        if (bossBarLabel == null)
        {
            GameObject txtObj = new GameObject("BossBarLabel");
            txtObj.transform.SetParent(healthSlider.transform, false);

            RectTransform txtRt = txtObj.AddComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(10f, 0f);
            txtRt.offsetMax = new Vector2(-10f, 0f);

            bossBarLabel = txtObj.AddComponent<TextMeshProUGUI>();
            bossBarLabel.alignment = TextAlignmentOptions.Center;
            bossBarLabel.fontSize = 16.5f;
            bossBarLabel.fontStyle = FontStyles.Bold;
            bossBarLabel.color = Color.white;
            bossBarLabel.raycastTarget = false;
            if (TMP_Settings.defaultFontAsset != null)
            {
                bossBarLabel.font = TMP_Settings.defaultFontAsset;
            }
        }
    }

    private void UpdateHealthUI()
    {
        int clampedHp = Mathf.Max(0, currentHealth);
        OnBossHealthChanged?.Invoke(clampedHp, maxHealth);

        if (healthSlider != null)
        {
            healthSlider.maxValue = maxHealth;
            healthSlider.value = clampedHp;
        }

        if (sliderFillImage != null)
        {
            sliderFillImage.color = isPhase2 ? phase2BarColor : phase1BarColor;
        }

        if (bossBarLabel != null)
        {
            string phaseTag = isPhase2 ? " [FAZ 2]" : "";
            bossBarLabel.text = $"{bossDisplayName}{phaseTag}  •  {clampedHp} / {maxHealth}";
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
