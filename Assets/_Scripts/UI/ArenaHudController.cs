using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

public class ArenaHudController : MonoBehaviour
{
    public static ArenaHudController Instance;

    public bool IsPaused => isPaused;

    private Canvas overlayCanvas;

    // 1. Üst Ekran Frekans / Şarkı İlerleme Barı
    private GameObject trackBarRoot;
    private Image trackFillImage;
    private Image trackBorderImage;
    private TextMeshProUGUI trackStatusText;

    // 2. Ekran Kenarı Hasar & Düşük Can Kızıl Uyarı Çerçevesi
    private GameObject dangerFrameRoot;
    private readonly List<Image> dangerEdgeImages = new List<Image>();
    private readonly Dictionary<int, float> playerHealthRatios = new Dictionary<int, float>();
    private float damageFlashAlpha = 0f;

    // 3. Duraklatma (Pause) Ekranı
    private GameObject pauseRoot;
    private bool isPaused = false;
    private float kickFlash = 0f;

    public static ArenaHudController EnsureInstance()
    {
        if (Instance == null)
        {
            Instance = FindFirstObjectByType<ArenaHudController>();
            if (Instance == null)
            {
                GameObject go = new GameObject("ArenaHudController");
                Instance = go.AddComponent<ArenaHudController>();
            }
        }
        return Instance;
    }

    void Awake()
    {
        if (Instance == null) Instance = this;
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        BuildHudAndPauseUI();
    }

    void OnEnable()
    {
        GameEvents.OnKickHit += HandleKickHit;
        GameEvents.OnHealthChanged += HandleHealthChanged;
        GameEvents.OnPlayerDamaged += HandlePlayerDamaged;
        GameEvents.OnPlayerDowned += HandlePlayerInactive;
        GameEvents.OnPlayerDied += HandlePlayerInactive;
    }

    void OnDisable()
    {
        GameEvents.OnKickHit -= HandleKickHit;
        GameEvents.OnHealthChanged -= HandleHealthChanged;
        GameEvents.OnPlayerDamaged -= HandlePlayerDamaged;
        GameEvents.OnPlayerDowned -= HandlePlayerInactive;
        GameEvents.OnPlayerDied -= HandlePlayerInactive;

        if (isPaused)
        {
            SetPaused(false);
        }
    }

    private void HandleKickHit()
    {
        kickFlash = 1f;
    }

    private void HandleHealthChanged(int playerIndex, int currentHealth, int maxHealth)
    {
        float ratio = maxHealth > 0 ? Mathf.Clamp01((float)currentHealth / maxHealth) : 1f;
        playerHealthRatios[playerIndex] = currentHealth > 0 ? ratio : 1f;
    }

    private void HandlePlayerDamaged(int playerIndex, int damage)
    {
        damageFlashAlpha = 0.55f;
    }

    private void HandlePlayerInactive(int playerIndex)
    {
        // Baygın veya ölü oyuncunun düşük can uyarısını temizle (hayattaki diğer oyuncuya göre çalışsın)
        playerHealthRatios[playerIndex] = 1f;
    }

    void Update()
    {
        HandlePauseInputs();
        UpdateTrackProgressHud();
        UpdateLowHealthDangerFrame();
    }

    private void UpdateLowHealthDangerFrame()
    {
        if (dangerFrameRoot == null) return;

        bool isPlaying = GameManager.Instance != null &&
                         GameManager.Instance.currentState == GameManager.GameState.Playing;

        if (!isPlaying)
        {
            if (dangerFrameRoot.activeSelf) dangerFrameRoot.SetActive(false);
            return;
        }

        damageFlashAlpha = Mathf.MoveTowards(damageFlashAlpha, 0f, Time.unscaledDeltaTime * 2.2f);

        float lowestAliveRatio = 1f;
        foreach (var kvp in playerHealthRatios)
        {
            if (kvp.Value < lowestAliveRatio)
            {
                lowestAliveRatio = kvp.Value;
            }
        }

        float lowHealthPulseAlpha = 0f;
        if (lowestAliveRatio <= 0.30f)
        {
            float urgencySpeed = lowestAliveRatio <= 0.15f ? 10f : 6f;
            float wave = (Mathf.Sin(Time.unscaledTime * urgencySpeed) + 1f) * 0.5f;
            float maxAlpha = lowestAliveRatio <= 0.15f ? 0.48f : 0.34f;
            lowHealthPulseAlpha = Mathf.Lerp(0.10f, maxAlpha, wave);
        }

        float finalAlpha = Mathf.Max(damageFlashAlpha, lowHealthPulseAlpha);
        bool showFrame = finalAlpha > 0.01f;

        if (dangerFrameRoot.activeSelf != showFrame)
        {
            dangerFrameRoot.SetActive(showFrame);
        }

        if (showFrame)
        {
            Color edgeCol = new Color(0.95f, 0.08f, 0.14f, finalAlpha);
            for (int i = 0; i < dangerEdgeImages.Count; i++)
            {
                if (dangerEdgeImages[i] != null)
                {
                    dangerEdgeImages[i].color = edgeCol;
                }
            }
        }
    }

    private void HandlePauseInputs()
    {
        if (GameManager.Instance == null) return;

        if (GameManager.Instance.currentState != GameManager.GameState.Playing ||
            LevelUpManager.isGamePausedForLevelUp)
        {
            if (isPaused)
            {
                SetPaused(false);
            }
            return;
        }

        bool togglePressed = false;
        bool restartPressed = false;

        if (Keyboard.current != null)
        {
            if (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.pKey.wasPressedThisFrame)
                togglePressed = true;

            if (isPaused && Keyboard.current.rKey.wasPressedThisFrame)
                restartPressed = true;
        }

        foreach (Gamepad gp in Gamepad.all)
        {
            if (gp == null) continue;
            if (gp.startButton.wasPressedThisFrame)
                togglePressed = true;

            if (isPaused && gp.selectButton.wasPressedThisFrame)
                restartPressed = true;
        }

        if (togglePressed)
        {
            SetPaused(!isPaused);
        }
        else if (isPaused && restartPressed)
        {
            OnRestartClicked();
        }
    }

    public void SetPaused(bool pauseState)
    {
        isPaused = pauseState;

        if (pauseRoot != null)
        {
            pauseRoot.SetActive(isPaused);
        }

        if (MusicManager.Instance != null)
        {
            MusicManager.Instance.SetMenuPause(isPaused);
        }

        if (isPaused)
        {
            Time.timeScale = 0f;
        }
        else if (!LevelUpManager.isGamePausedForLevelUp &&
                 GameManager.Instance != null &&
                 GameManager.Instance.currentState == GameManager.GameState.Playing)
        {
            Time.timeScale = 1f;
        }
    }

    private void OnResumeClicked()
    {
        SetPaused(false);
    }

    private void OnRestartClicked()
    {
        SetPaused(false);
        if (GameManager.Instance != null)
        {
            GameManager.Instance.RestartGame();
        }
    }

    private void UpdateTrackProgressHud()
    {
        if (trackBarRoot == null) return;

        bool shouldShow = MusicManager.Instance != null &&
                          MusicManager.Instance.IsWatchingArenaTrack &&
                          GameManager.Instance != null &&
                          GameManager.Instance.currentState == GameManager.GameState.Playing;

        if (trackBarRoot.activeSelf != shouldShow)
        {
            trackBarRoot.SetActive(shouldShow);
        }

        if (!shouldShow) return;

        kickFlash = Mathf.MoveTowards(kickFlash, 0f, Time.unscaledDeltaTime * 4.5f);

        float progress = MusicManager.Instance.TrackProgress01;
        float remainingSec = MusicManager.Instance.GetRemainingArenaSeconds();

        if (trackFillImage != null)
        {
            trackFillImage.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
        }

        int mins = Mathf.FloorToInt(remainingSec / 60f);
        int secs = Mathf.CeilToInt(remainingSec % 60f);
        if (secs == 60) { mins++; secs = 0; }

        string lvSummary = TeamExperienceManager.Instance != null
            ? TeamExperienceManager.Instance.GetHudLevelSummary()
            : "LV.1";

        if (remainingSec <= 6f && remainingSec > 0f)
        {
            float blink = (Mathf.Sin(Time.unscaledTime * 12f) + 1f) * 0.5f;
            Color warnCol = Color.Lerp(new Color(1f, 0.25f, 0.25f, 1f), new Color(1f, 0.85f, 0.2f, 1f), blink);

            if (trackFillImage != null) trackFillImage.color = warnCol;
            if (trackStatusText != null)
            {
                trackStatusText.color = warnCol;
                trackStatusText.text = $"YÜKSEK FREKANS ZİRVESİ — BOSS YAKLAŞIYOR! ({Mathf.CeilToInt(remainingSec)}s)";
            }
        }
        else
        {
            Color baseFill = Color.Lerp(new Color(0.18f, 0.85f, 1f, 0.92f), new Color(0.85f, 0.3f, 1f, 0.95f), progress);
            if (trackFillImage != null)
            {
                trackFillImage.color = Color.Lerp(baseFill, Color.white, kickFlash * 0.32f);
            }

            if (trackBorderImage != null)
            {
                trackBorderImage.color = Color.Lerp(
                    new Color(0.25f, 0.7f, 0.95f, 0.4f),
                    new Color(0.55f, 0.95f, 1f, 0.85f),
                    kickFlash
                );
            }

            if (trackStatusText != null)
            {
                trackStatusText.color = new Color(0.92f, 0.97f, 1f, 0.95f);
                int pct = Mathf.RoundToInt(progress * 100f);
                trackStatusText.text = $"FREKANS SENKRONU %{pct}   •   BOSS: {mins:00}:{secs:00}   •   {lvSummary}";
            }
        }
    }

    private void BuildHudAndPauseUI()
    {
        GameObject canvasObj = new GameObject("ArenaDynamicOverlayCanvas");
        canvasObj.transform.SetParent(transform, false);

        overlayCanvas = canvasObj.AddComponent<Canvas>();
        overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        overlayCanvas.sortingOrder = 60;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();

        BuildDangerEdgeFrame(canvasObj.transform);
        BuildTopTrackBar(canvasObj.transform);
        BuildPauseOverlay(canvasObj.transform);
    }

    private void BuildDangerEdgeFrame(Transform canvasTransform)
    {
        dangerFrameRoot = new GameObject("LowHealthDangerFrame");
        dangerFrameRoot.transform.SetParent(canvasTransform, false);

        RectTransform rootRt = dangerFrameRoot.AddComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = Vector2.zero;
        rootRt.offsetMax = Vector2.zero;

        const float thickness = 22f;
        // Üst, Alt, Sol ve Sağ kenar şeritleri (orta oyun alanını asla kapatmaz)
        dangerEdgeImages.Add(CreateDangerEdge(dangerFrameRoot.transform, "TopEdge",
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -thickness), Vector2.zero));
        dangerEdgeImages.Add(CreateDangerEdge(dangerFrameRoot.transform, "BottomEdge",
            new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, thickness)));
        dangerEdgeImages.Add(CreateDangerEdge(dangerFrameRoot.transform, "LeftEdge",
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, thickness), new Vector2(thickness, -thickness)));
        dangerEdgeImages.Add(CreateDangerEdge(dangerFrameRoot.transform, "RightEdge",
            new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-thickness, thickness), new Vector2(0f, -thickness)));

        dangerFrameRoot.SetActive(false);
    }

    private Image CreateDangerEdge(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        GameObject edgeObj = new GameObject(name);
        edgeObj.transform.SetParent(parent, false);

        RectTransform rt = edgeObj.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;

        Image img = edgeObj.AddComponent<Image>();
        img.color = new Color(0.95f, 0.08f, 0.14f, 0f);
        img.raycastTarget = false;
        return img;
    }

    private void BuildTopTrackBar(Transform canvasTransform)
    {
        trackBarRoot = new GameObject("ArenaTrackProgressHUD");
        trackBarRoot.transform.SetParent(canvasTransform, false);

        RectTransform rootRt = trackBarRoot.AddComponent<RectTransform>();
        rootRt.anchorMin = new Vector2(0.5f, 1f);
        rootRt.anchorMax = new Vector2(0.5f, 1f);
        rootRt.pivot = new Vector2(0.5f, 1f);
        rootRt.anchoredPosition = new Vector2(0f, -16f);
        rootRt.sizeDelta = new Vector2(520f, 46f);

        GameObject txtObj = new GameObject("StatusLabel");
        txtObj.transform.SetParent(trackBarRoot.transform, false);
        RectTransform txtRt = txtObj.AddComponent<RectTransform>();
        txtRt.anchorMin = new Vector2(0f, 0.42f);
        txtRt.anchorMax = new Vector2(1f, 1f);
        txtRt.offsetMin = Vector2.zero;
        txtRt.offsetMax = Vector2.zero;

        trackStatusText = txtObj.AddComponent<TextMeshProUGUI>();
        trackStatusText.alignment = TextAlignmentOptions.Center;
        trackStatusText.fontSize = 18f;
        trackStatusText.fontStyle = FontStyles.Bold;
        trackStatusText.raycastTarget = false;
        if (TMP_Settings.defaultFontAsset != null)
        {
            trackStatusText.font = TMP_Settings.defaultFontAsset;
        }

        GameObject borderObj = new GameObject("BarBorder");
        borderObj.transform.SetParent(trackBarRoot.transform, false);
        RectTransform borderRt = borderObj.AddComponent<RectTransform>();
        borderRt.anchorMin = new Vector2(0f, 0f);
        borderRt.anchorMax = new Vector2(1f, 0.36f);
        borderRt.offsetMin = Vector2.zero;
        borderRt.offsetMax = Vector2.zero;
        trackBorderImage = borderObj.AddComponent<Image>();
        trackBorderImage.color = new Color(0.25f, 0.7f, 0.95f, 0.45f);
        trackBorderImage.raycastTarget = false;

        GameObject bgObj = new GameObject("BarBg");
        bgObj.transform.SetParent(borderObj.transform, false);
        RectTransform bgRt = bgObj.AddComponent<RectTransform>();
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = new Vector2(2f, 2f);
        bgRt.offsetMax = new Vector2(-2f, -2f);
        Image bgImg = bgObj.AddComponent<Image>();
        bgImg.color = new Color(0.05f, 0.06f, 0.11f, 0.82f);
        bgImg.raycastTarget = false;

        GameObject fillObj = new GameObject("BarFill");
        fillObj.transform.SetParent(bgObj.transform, false);
        RectTransform fillRt = fillObj.AddComponent<RectTransform>();
        fillRt.anchorMin = new Vector2(0f, 0f);
        fillRt.anchorMax = new Vector2(0f, 1f);
        fillRt.offsetMin = Vector2.zero;
        fillRt.offsetMax = Vector2.zero;
        trackFillImage = fillObj.AddComponent<Image>();
        trackFillImage.color = new Color(0.2f, 0.85f, 1f, 0.95f);
        trackFillImage.raycastTarget = false;

        trackBarRoot.SetActive(false);
    }

    private void BuildPauseOverlay(Transform canvasTransform)
    {
        pauseRoot = new GameObject("PauseMenuOverlay");
        pauseRoot.transform.SetParent(canvasTransform, false);

        RectTransform rootRt = pauseRoot.AddComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = Vector2.zero;
        rootRt.offsetMax = Vector2.zero;

        Image dimImg = pauseRoot.AddComponent<Image>();
        dimImg.color = new Color(0.03f, 0.04f, 0.08f, 0.78f);

        GameObject cardObj = new GameObject("PauseCard");
        cardObj.transform.SetParent(pauseRoot.transform, false);
        RectTransform cardRt = cardObj.AddComponent<RectTransform>();
        cardRt.anchorMin = new Vector2(0.5f, 0.5f);
        cardRt.anchorMax = new Vector2(0.5f, 0.5f);
        cardRt.sizeDelta = new Vector2(520f, 300f);

        Image cardBg = cardObj.AddComponent<Image>();
        cardBg.color = new Color(0.09f, 0.11f, 0.18f, 0.95f);

        CreatePauseLabel(cardObj.transform, "Title", "OYUN DURAKLATILDI", 34f, FontStyles.Bold,
            new Vector2(0f, 82f), new Vector2(460f, 54f), new Color(0.4f, 0.95f, 1f, 1f));

        CreatePauseLabel(cardObj.transform, "Hint", "Klavye: [ESC / P] Devam  •  [R] Yeniden Başlat\nGamepad: [START] Devam  •  [SELECT] Yeniden Başlat",
            17f, FontStyles.Normal, new Vector2(0f, 22f), new Vector2(480f, 56f), new Color(0.8f, 0.86f, 0.95f, 0.9f));

        CreatePauseButton(cardObj.transform, "ResumeBtn", "DEVAM ET", new Vector2(-115f, -72f),
            new Color(0.15f, 0.65f, 0.5f, 1f), OnResumeClicked);

        CreatePauseButton(cardObj.transform, "RestartBtn", "YENİDEN BAŞLAT", new Vector2(115f, -72f),
            new Color(0.7f, 0.22f, 0.28f, 1f), OnRestartClicked);

        pauseRoot.SetActive(false);
    }

    private void CreatePauseLabel(Transform parent, string name, string text, float fontSize, FontStyles style,
        Vector2 anchoredPos, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        if (TMP_Settings.defaultFontAsset != null)
        {
            tmp.font = TMP_Settings.defaultFontAsset;
        }
    }

    private void CreatePauseButton(Transform parent, string name, string label, Vector2 anchoredPos,
        Color bgColor, UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnObj = new GameObject(name);
        btnObj.transform.SetParent(parent, false);

        RectTransform rt = btnObj.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = new Vector2(205f, 52f);

        Image img = btnObj.AddComponent<Image>();
        img.color = bgColor;

        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(onClick);

        CreatePauseLabel(btnObj.transform, "BtnText", label, 19f, FontStyles.Bold,
            Vector2.zero, new Vector2(195f, 46f), Color.white);
    }
}
