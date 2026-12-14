using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class HealthUI : MonoBehaviour
{
    [Header("Bu UI Kimin Canını Gösterecek?")]
    [Tooltip("Player 1 için 0, Player 2 için 1 yazın")]
    public int targetPlayerIndex = 0;

    [Header("Bar Boyut ve Renk Ayarları")]
    public Vector2 barSize = new Vector2(280f, 30f);
    public Color p1HealthyColor = new Color(0.17f, 0.90f, 0.44f, 1f);    // Canlı Zümrüt Yeşili (P1)
    public Color p2HealthyColor = new Color(0.16f, 0.78f, 1.00f, 1f);    // Canlı Elektrik Mavisi (P2)
    public Color mediumHealthColor = new Color(1.00f, 0.65f, 0.14f, 1f); // Turuncu-Kehribar (%55 altı)
    public Color lowHealthColor = new Color(1.00f, 0.18f, 0.25f, 1f);    // Parlak Kızıl (%30 altı)
    public Color barBackgroundColor = new Color(0.07f, 0.09f, 0.15f, 0.92f);

    private Slider healthSlider;
    private RectTransform sliderRect;
    private Image fillImage;
    private Image backgroundImage;
    private TextMeshProUGUI labelText;
    private CanvasGroup canvasGroup;

    private int cachedCurrentHealth = 100;
    private int cachedMaxHealth = 100;
    private bool hasPlayerJoined = false;
    private bool isLowHealth = false;

    void Awake()
    {
        healthSlider = GetComponent<Slider>();
        sliderRect = GetComponent<RectTransform>();
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null)
        {
            canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }

        StyleHealthBarLayout();
    }

    void Start()
    {
        if (targetPlayerIndex > 0 && !hasPlayerJoined)
        {
            SetBarVisible(false);
        }
    }

    void OnEnable()
    {
        GameEvents.OnHealthChanged += UpdateHealthBar;
        GameEvents.OnPlayerDowned += HandlePlayerDowned;
        GameEvents.OnPlayerDied += HandlePlayerDied;
    }

    void OnDisable()
    {
        GameEvents.OnHealthChanged -= UpdateHealthBar;
        GameEvents.OnPlayerDowned -= HandlePlayerDowned;
        GameEvents.OnPlayerDied -= HandlePlayerDied;
    }

    void Update()
    {
        if (!hasPlayerJoined || sliderRect == null) return;

        if (isLowHealth && cachedCurrentHealth > 0)
        {
            float pulse = (Mathf.Sin(Time.unscaledTime * 9f) + 1f) * 0.5f;
            float scale = Mathf.Lerp(1f, 1.055f, pulse);
            sliderRect.localScale = new Vector3(scale, scale, 1f);

            if (fillImage != null)
            {
                fillImage.color = Color.Lerp(lowHealthColor, new Color(1f, 0.55f, 0.55f, 1f), pulse * 0.55f);
            }
        }
        else if (sliderRect.localScale != Vector3.one)
        {
            sliderRect.localScale = Vector3.one;
        }
    }

    private void StyleHealthBarLayout()
    {
        if (healthSlider == null || sliderRect == null) return;

        healthSlider.interactable = false;

        bool isRightSide = targetPlayerIndex > 0;
        float anchorX = isRightSide ? 1f : 0f;
        sliderRect.anchorMin = new Vector2(anchorX, 1f);
        sliderRect.anchorMax = new Vector2(anchorX, 1f);
        sliderRect.pivot = new Vector2(anchorX, 1f);
        sliderRect.localScale = Vector3.one;
        sliderRect.sizeDelta = barSize;
        float xOffset = isRightSide ? -18f : 18f;
        sliderRect.anchoredPosition = new Vector2(xOffset, -16f);

        if (healthSlider.handleRect != null)
        {
            healthSlider.handleRect.gameObject.SetActive(false);
        }

        Transform bgTr = transform.Find("Background");
        if (bgTr != null)
        {
            if (bgTr.TryGetComponent<RectTransform>(out RectTransform bgRt))
            {
                bgRt.anchorMin = Vector2.zero;
                bgRt.anchorMax = Vector2.one;
                bgRt.offsetMin = Vector2.zero;
                bgRt.offsetMax = Vector2.zero;
            }
            backgroundImage = bgTr.GetComponent<Image>();
            if (backgroundImage != null)
            {
                backgroundImage.color = barBackgroundColor;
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
            fillImage = healthSlider.fillRect.GetComponent<Image>();
        }

        if (labelText == null)
        {
            GameObject txtObj = new GameObject("HealthValueText");
            txtObj.transform.SetParent(transform, false);

            RectTransform txtRt = txtObj.AddComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(8f, 0f);
            txtRt.offsetMax = new Vector2(-8f, 0f);

            labelText = txtObj.AddComponent<TextMeshProUGUI>();
            labelText.alignment = TextAlignmentOptions.Center;
            labelText.fontSize = 15.5f;
            labelText.fontStyle = FontStyles.Bold;
            labelText.color = Color.white;
            labelText.raycastTarget = false;
            if (TMP_Settings.defaultFontAsset != null)
            {
                labelText.font = TMP_Settings.defaultFontAsset;
            }
        }
    }

    private void SetBarVisible(bool visible)
    {
        if (canvasGroup == null) return;
        canvasGroup.alpha = visible ? 1f : 0f;
        canvasGroup.blocksRaycasts = false;
    }

    private void UpdateHealthBar(int incomingPlayerIndex, int currentHealth, int maxHealth)
    {
        if (incomingPlayerIndex != targetPlayerIndex || healthSlider == null) return;

        hasPlayerJoined = true;
        SetBarVisible(true);

        cachedCurrentHealth = Mathf.Max(0, currentHealth);
        cachedMaxHealth = Mathf.Max(1, maxHealth);

        healthSlider.maxValue = cachedMaxHealth;
        healthSlider.value = cachedCurrentHealth;

        float ratio = (float)cachedCurrentHealth / cachedMaxHealth;
        isLowHealth = ratio <= 0.30f && cachedCurrentHealth > 0;

        if (fillImage != null)
        {
            Color baseHealthy = (targetPlayerIndex == 0) ? p1HealthyColor : p2HealthyColor;
            if (ratio <= 0.30f)
                fillImage.color = lowHealthColor;
            else if (ratio <= 0.55f)
                fillImage.color = mediumHealthColor;
            else
                fillImage.color = baseHealthy;
        }

        if (labelText != null)
        {
            if (cachedCurrentHealth > 0)
            {
                string warnPrefix = isLowHealth ? "! " : "";
                labelText.text = $"{warnPrefix}P{targetPlayerIndex + 1} CAN: {cachedCurrentHealth} / {cachedMaxHealth}";
            }
            else
            {
                labelText.text = $"P{targetPlayerIndex + 1}: DÜŞTÜ";
            }
        }
    }

    private void HandlePlayerDowned(int playerIndex)
    {
        if (playerIndex == targetPlayerIndex && labelText != null)
        {
            isLowHealth = false;
            labelText.text = $"P{targetPlayerIndex + 1}: BAYGIN (KURTAR!)";
        }
    }

    private void HandlePlayerDied(int playerIndex)
    {
        if (playerIndex == targetPlayerIndex && labelText != null)
        {
            isLowHealth = false;
            labelText.text = $"P{targetPlayerIndex + 1}: ÖLDÜ";
        }
    }
}