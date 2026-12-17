using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

public class ArenaHudController : MonoBehaviour
{
    public static ArenaHudController Instance;

    public bool IsPaused => isPaused || isResumeCountdownActive;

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

    // 3. Duraklatma (Pause) Ekranı, Sadece Durduran Oyuncu Kontrolü & 3-2-1 Geri Sayım
    private GameObject pauseRoot;
    private TextMeshProUGUI pausePlayerHeaderText;
    private Transform pauseSkillsContainer;
    private TextMeshProUGUI pauseEmptySkillsText;
    private int activePausePlayerIndex = 0;
    private InputDevice activePauseDevice;
    private int selectedPauseButtonIndex = 0; // 0: Devam Et, 1: Yeniden Başlat
    private bool prevStickLeft = false;
    private bool prevStickRight = false;

    private readonly Image[] pauseButtonBorders = new Image[2];
    private readonly Image[] pauseButtonFills = new Image[2];
    private readonly RectTransform[] pauseButtonRects = new RectTransform[2];
    private readonly Color[] pauseButtonBaseColors = new Color[2]
    {
        new Color(0.15f, 0.65f, 0.50f, 1f),
        new Color(0.70f, 0.22f, 0.28f, 1f)
    };

    private GameObject countdownRoot;
    private TextMeshProUGUI countdownNumberText;
    private bool isResumeCountdownActive = false;
    private float countdownRemaining = 0f;
    private const float CountdownStepDuration = 0.45f; // 3 x 0.45s = 1.35s hızlı geri sayım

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
        UpdateResumeCountdown();
        HandlePauseInputs();
        UpdateTrackProgressHud();
        UpdateLowHealthDangerFrame();
    }

    private void UpdateResumeCountdown()
    {
        if (!isResumeCountdownActive) return;

        countdownRemaining -= Time.unscaledDeltaTime;
        if (countdownRemaining <= 0f)
        {
            FinishUnpause();
            return;
        }

        int displayNum = Mathf.Clamp(Mathf.CeilToInt(countdownRemaining / CountdownStepDuration), 1, 3);
        float stepProgress = (countdownRemaining % CountdownStepDuration) / CountdownStepDuration;
        if (stepProgress <= 0.001f) stepProgress = 1f;

        if (countdownNumberText != null)
        {
            countdownNumberText.text = displayNum.ToString();
            float scale = Mathf.Lerp(0.88f, 1.32f, stepProgress);
            countdownNumberText.rectTransform.localScale = new Vector3(scale, scale, 1f);
            countdownNumberText.color = displayNum == 1
                ? new Color(0.32f, 1f, 0.62f, 1f)
                : new Color(0.42f, 0.94f, 1f, 1f);
        }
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
            if (isPaused || isResumeCountdownActive)
            {
                SetPaused(false);
            }
            return;
        }

        // Geri sayım oynarken yeni girdi alma
        if (isResumeCountdownActive) return;

        // 1. Oyun akıyorken herhangi bir cihaz duraklatabilir
        if (!isPaused)
        {
            if (Keyboard.current != null &&
                (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.pKey.wasPressedThisFrame))
            {
                int idx = FindPlayerIndexByDevice(Keyboard.current);
                SetPaused(true, idx, Keyboard.current);
                return;
            }

            foreach (Gamepad gp in Gamepad.all)
            {
                if (gp != null && gp.startButton.wasPressedThisFrame)
                {
                    int idx = FindPlayerIndexByDevice(gp);
                    SetPaused(true, idx, gp);
                    return;
                }
            }
            return;
        }

        // 2. Oyun duraklatılmışken YALNIZCA oyunu durduran cihaz işlem yapabilir!
        if (activePauseDevice is Keyboard kb)
        {
            if (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame)
            {
                StartResumeCountdown();
                return;
            }

            if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)
            {
                SetSelectedPauseButton(0);
            }
            else if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)
            {
                SetSelectedPauseButton(1);
            }
            else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
            {
                ExecuteSelectedPauseButton();
            }
            else if (kb.rKey.wasPressedThisFrame)
            {
                OnRestartClicked();
            }
        }
        else if (activePauseDevice is Gamepad gp)
        {
            if (gp.startButton.wasPressedThisFrame || gp.buttonEast.wasPressedThisFrame)
            {
                StartResumeCountdown();
                return;
            }

            float stickX = gp.leftStick.x.ReadValue();
            bool stickLeftNow = stickX < -0.55f;
            bool stickRightNow = stickX > 0.55f;

            if (gp.dpad.left.wasPressedThisFrame || (stickLeftNow && !prevStickLeft))
            {
                SetSelectedPauseButton(0);
            }
            else if (gp.dpad.right.wasPressedThisFrame || (stickRightNow && !prevStickRight))
            {
                SetSelectedPauseButton(1);
            }

            prevStickLeft = stickLeftNow;
            prevStickRight = stickRightNow;

            if (gp.buttonSouth.wasPressedThisFrame)
            {
                ExecuteSelectedPauseButton();
            }
            else if (gp.selectButton.wasPressedThisFrame)
            {
                OnRestartClicked();
            }
        }
    }

    private void SetSelectedPauseButton(int index)
    {
        selectedPauseButtonIndex = Mathf.Clamp(index, 0, 1);
        UpdatePauseButtonVisuals();
    }

    private void ExecuteSelectedPauseButton()
    {
        if (selectedPauseButtonIndex == 0)
        {
            StartResumeCountdown();
        }
        else
        {
            OnRestartClicked();
        }
    }

    private void UpdatePauseButtonVisuals()
    {
        for (int i = 0; i < 2; i++)
        {
            bool isSelected = (i == selectedPauseButtonIndex);
            if (pauseButtonBorders[i] != null)
            {
                pauseButtonBorders[i].color = isSelected
                    ? new Color(1f, 1f, 1f, 0.98f)
                    : new Color(0.35f, 0.42f, 0.55f, 0.35f);
            }
            if (pauseButtonFills[i] != null)
            {
                Color baseCol = pauseButtonBaseColors[i];
                pauseButtonFills[i].color = isSelected
                    ? Color.Lerp(baseCol, Color.white, 0.14f)
                    : new Color(baseCol.r * 0.45f, baseCol.g * 0.45f, baseCol.b * 0.45f, 0.85f);
            }
            if (pauseButtonRects[i] != null)
            {
                float s = isSelected ? 1.06f : 0.96f;
                pauseButtonRects[i].localScale = new Vector3(s, s, 1f);
            }
        }
    }

    private void StartResumeCountdown()
    {
        if (!isPaused || isResumeCountdownActive) return;

        isResumeCountdownActive = true;
        countdownRemaining = CountdownStepDuration * 3f;

        if (pauseRoot != null) pauseRoot.SetActive(false);
        if (countdownRoot != null) countdownRoot.SetActive(true);
    }

    private void FinishUnpause()
    {
        isResumeCountdownActive = false;
        isPaused = false;
        activePauseDevice = null;

        if (countdownRoot != null) countdownRoot.SetActive(false);
        if (pauseRoot != null) pauseRoot.SetActive(false);

        if (MusicManager.Instance != null)
        {
            MusicManager.Instance.SetMenuPause(false);
        }

        if (!LevelUpManager.isGamePausedForLevelUp &&
            GameManager.Instance != null &&
            GameManager.Instance.currentState == GameManager.GameState.Playing)
        {
            Time.timeScale = 1f;
        }
    }

    private int FindPlayerIndexByDevice(InputDevice device)
    {
        if (device != null)
        {
            foreach (PlayerInput pi in PlayerInput.all)
            {
                if (pi == null) continue;
                foreach (InputDevice d in pi.devices)
                {
                    if (d == device)
                    {
                        return pi.playerIndex;
                    }
                }
            }
        }
        return 0;
    }

    public void SetPaused(bool pauseState, int pausingPlayerIndex = 0, InputDevice pausingDevice = null)
    {
        isPaused = pauseState;
        isResumeCountdownActive = false;

        if (countdownRoot != null) countdownRoot.SetActive(false);

        if (isPaused)
        {
            activePausePlayerIndex = Mathf.Clamp(pausingPlayerIndex, 0, 1);
            activePauseDevice = pausingDevice ?? Keyboard.current;
            prevStickLeft = false;
            prevStickRight = false;
            SetSelectedPauseButton(0);
            RefreshPauseSkillsPanel(activePausePlayerIndex);
        }
        else
        {
            activePauseDevice = null;
        }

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

    private void RefreshPauseSkillsPanel(int playerIndex)
    {
        if (pauseSkillsContainer == null) return;

        for (int i = pauseSkillsContainer.childCount - 1; i >= 0; i--)
        {
            Destroy(pauseSkillsContainer.GetChild(i).gameObject);
        }

        PlayerUpgradeManager upgradeMgr = null;
        foreach (PlayerInput pi in PlayerInput.all)
        {
            if (pi != null && pi.playerIndex == playerIndex)
            {
                upgradeMgr = pi.GetComponent<PlayerUpgradeManager>();
                break;
            }
        }

        int ownedCount = upgradeMgr != null ? upgradeMgr.activeUpgrades.Count : 0;
        int maxSlots = upgradeMgr != null ? upgradeMgr.maxSkillSlots : 6;

        if (pausePlayerHeaderText != null)
        {
            Color pColor = playerIndex == 0
                ? new Color(0.24f, 0.94f, 0.56f, 1f)
                : new Color(0.28f, 0.80f, 1.00f, 1f);
            pausePlayerHeaderText.color = pColor;
            pausePlayerHeaderText.text = $"OYUNCU {playerIndex + 1}  —  AKTİF YETENEKLER ({ownedCount} / {maxSlots})";
        }

        if (pauseEmptySkillsText != null)
        {
            pauseEmptySkillsText.gameObject.SetActive(ownedCount == 0);
        }

        if (upgradeMgr == null || ownedCount == 0) return;

        // 2 sütun x 3 satır grid yerleşimi (toplam 800x380 alan içinde)
        const float cardW = 388f;
        const float cardH = 114f;
        const float gapX = 20f;
        const float gapY = 14f;

        for (int i = 0; i < upgradeMgr.activeUpgrades.Count; i++)
        {
            ActiveUpgrade active = upgradeMgr.activeUpgrades[i];
            if (active == null || active.data == null) continue;

            int col = i % 2;
            int row = i / 2;

            float x = col * (cardW + gapX);
            float y = -row * (cardH + gapY);

            CreatePauseSkillCard(pauseSkillsContainer, active, new Vector2(x, y), new Vector2(cardW, cardH));
        }
    }

    private void CreatePauseSkillCard(Transform parent, ActiveUpgrade active, Vector2 topLeftPos, Vector2 size)
    {
        Color accent = SkillVisualHelper.GetAccentColor(active.data.id);

        GameObject cardObj = new GameObject($"PauseSkill_{active.data.id}");
        cardObj.transform.SetParent(parent, false);

        RectTransform cardRt = cardObj.AddComponent<RectTransform>();
        cardRt.anchorMin = new Vector2(0f, 1f);
        cardRt.anchorMax = new Vector2(0f, 1f);
        cardRt.pivot = new Vector2(0f, 1f);
        cardRt.anchoredPosition = topLeftPos;
        cardRt.sizeDelta = size;

        Image borderImg = cardObj.AddComponent<Image>();
        borderImg.color = new Color(accent.r, accent.g, accent.b, 0.55f);
        borderImg.raycastTarget = false;

        GameObject innerObj = new GameObject("InnerBg");
        innerObj.transform.SetParent(cardObj.transform, false);
        RectTransform innerRt = innerObj.AddComponent<RectTransform>();
        innerRt.anchorMin = Vector2.zero;
        innerRt.anchorMax = Vector2.one;
        innerRt.offsetMin = new Vector2(2f, 2f);
        innerRt.offsetMax = new Vector2(-2f, -2f);
        Image innerImg = innerObj.AddComponent<Image>();
        innerImg.color = new Color(0.08f, 0.10f, 0.17f, 0.96f);
        innerImg.raycastTarget = false;

        // Sol İkon / Rozet Kutusu (50x50)
        GameObject iconBox = new GameObject("BadgeBox");
        iconBox.transform.SetParent(innerObj.transform, false);
        RectTransform iconBoxRt = iconBox.AddComponent<RectTransform>();
        iconBoxRt.anchorMin = new Vector2(0f, 0.5f);
        iconBoxRt.anchorMax = new Vector2(0f, 0.5f);
        iconBoxRt.pivot = new Vector2(0f, 0.5f);
        iconBoxRt.anchoredPosition = new Vector2(12f, 0f);
        iconBoxRt.sizeDelta = new Vector2(50f, 50f);

        Image iconBoxBg = iconBox.AddComponent<Image>();
        iconBoxBg.color = Color.Lerp(new Color(0.10f, 0.12f, 0.20f, 1f), accent, 0.28f);
        iconBoxBg.raycastTarget = false;

        if (active.data.icon != null)
        {
            GameObject spObj = new GameObject("Sprite");
            spObj.transform.SetParent(iconBox.transform, false);
            RectTransform spRt = spObj.AddComponent<RectTransform>();
            spRt.anchorMin = Vector2.zero;
            spRt.anchorMax = Vector2.one;
            spRt.offsetMin = new Vector2(4f, 4f);
            spRt.offsetMax = new Vector2(-4f, -4f);
            Image spImg = spObj.AddComponent<Image>();
            spImg.sprite = active.data.icon;
            spImg.preserveAspect = true;
            spImg.raycastTarget = false;
        }
        else
        {
            GameObject codeObj = new GameObject("Code");
            codeObj.transform.SetParent(iconBox.transform, false);
            RectTransform codeRt = codeObj.AddComponent<RectTransform>();
            codeRt.anchorMin = Vector2.zero;
            codeRt.anchorMax = Vector2.one;
            codeRt.offsetMin = Vector2.zero;
            codeRt.offsetMax = Vector2.zero;
            TextMeshProUGUI codeTmp = codeObj.AddComponent<TextMeshProUGUI>();
            codeTmp.alignment = TextAlignmentOptions.Center;
            codeTmp.fontSize = 15f;
            codeTmp.fontStyle = FontStyles.Bold;
            codeTmp.color = Color.white;
            codeTmp.text = SkillVisualHelper.GetShortBadgeCode(active.data.id);
            codeTmp.raycastTarget = false;
            if (TMP_Settings.defaultFontAsset != null) codeTmp.font = TMP_Settings.defaultFontAsset;
        }

        // Başlık: Yetenek Adı + Seviye
        bool isMax = active.currentLevel >= active.data.maxLevel;
        string lvlTag = isMax ? "MAX" : $"Lv.{active.currentLevel}/{active.data.maxLevel}";
        string hexAccent = ColorUtility.ToHtmlStringRGB(accent);
        string hexLvl = isMax ? "FFD840" : "CFE8FF";

        GameObject textObj = new GameObject("SkillDetails");
        textObj.transform.SetParent(innerObj.transform, false);
        RectTransform textRt = textObj.AddComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = new Vector2(74f, 8f);
        textRt.offsetMax = new Vector2(-10f, -8f);

        TextMeshProUGUI detailsTmp = textObj.AddComponent<TextMeshProUGUI>();
        detailsTmp.alignment = TextAlignmentOptions.TopLeft;
        detailsTmp.fontSize = 13.5f;
        detailsTmp.enableWordWrapping = true;
        detailsTmp.overflowMode = TextOverflowModes.Ellipsis;
        detailsTmp.color = new Color(0.86f, 0.91f, 0.98f, 0.96f);
        detailsTmp.raycastTarget = false;
        if (TMP_Settings.defaultFontAsset != null) detailsTmp.font = TMP_Settings.defaultFontAsset;

        string statSummary = SkillVisualHelper.GetCurrentStatsSummary(active.data, active.currentLevel);
        string baseDesc = string.IsNullOrWhiteSpace(active.data.description) ? "" : active.data.description.Trim();
        string bodyText = !string.IsNullOrEmpty(statSummary)
            ? (string.IsNullOrEmpty(baseDesc) ? statSummary : $"{baseDesc}\n<color=#9BE7FF>{statSummary}</color>")
            : baseDesc;

        detailsTmp.text = $"<b><size=16><color=#{hexAccent}>{active.data.upgradeName}</color></size></b>  <color=#{hexLvl}><b>[{lvlTag}]</b></color>\n{bodyText}";
    }

    private void OnResumeClicked()
    {
        // Mouse tıklaması yalnızca klavye oyuncusu durdurduysa geçerli olsun
        if (activePauseDevice != null && !(activePauseDevice is Keyboard)) return;
        StartResumeCountdown();
    }

    private void OnRestartClicked()
    {
        if (isPaused && activePauseDevice != null && !(activePauseDevice is Keyboard) && !(activePauseDevice is Gamepad)) return;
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

        if (remainingSec <= 15f && remainingSec > 0f)
        {
            float blink = (Mathf.Sin(Time.unscaledTime * 11f) + 1f) * 0.5f;
            Color warnCol = Color.Lerp(new Color(1f, 0.28f, 0.28f, 1f), new Color(1f, 0.86f, 0.22f, 1f), blink);

            if (trackFillImage != null) trackFillImage.color = warnCol;
            if (trackStatusText != null)
            {
                trackStatusText.color = warnCol;
                trackStatusText.text = $"FİNAL YETENEK SEÇİMİ — BOSS YAKLAŞIYOR! ({Mathf.CeilToInt(remainingSec)}s)";
            }
        }
        else if (remainingSec <= 30f && remainingSec > 15f)
        {
            Color calmGold = Color.Lerp(new Color(0.25f, 0.92f, 0.72f, 1f), new Color(1f, 0.84f, 0.28f, 1f), 0.55f);
            if (trackFillImage != null) trackFillImage.color = calmGold;
            if (trackStatusText != null)
            {
                trackStatusText.color = calmGold;
                trackStatusText.text = $"SPAWN KESİLDİ — SON DALGAYI TEMİZLE! ({Mathf.CeilToInt(remainingSec)}s)";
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
        BuildResumeCountdownOverlay(canvasObj.transform);
    }

    private void BuildResumeCountdownOverlay(Transform canvasTransform)
    {
        countdownRoot = new GameObject("ResumeCountdownOverlay");
        countdownRoot.transform.SetParent(canvasTransform, false);

        RectTransform rootRt = countdownRoot.AddComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = Vector2.zero;
        rootRt.offsetMax = Vector2.zero;

        Image dimImg = countdownRoot.AddComponent<Image>();
        dimImg.color = new Color(0.02f, 0.03f, 0.07f, 0.42f);
        dimImg.raycastTarget = false;

        countdownNumberText = CreatePauseLabel(countdownRoot.transform, "CountdownNumber", "3", 128f, FontStyles.Bold,
            Vector2.zero, new Vector2(320f, 180f), new Color(0.42f, 0.94f, 1f, 1f));

        countdownRoot.SetActive(false);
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
        cardRt.sizeDelta = new Vector2(860f, 640f);

        Image cardBg = cardObj.AddComponent<Image>();
        cardBg.color = new Color(0.07f, 0.09f, 0.15f, 0.96f);

        CreatePauseLabel(cardObj.transform, "Title", "OYUN DURAKLATILDI", 32f, FontStyles.Bold,
            new Vector2(0f, 276f), new Vector2(780f, 44f), new Color(0.4f, 0.95f, 1f, 1f));

        pausePlayerHeaderText = CreatePauseLabel(cardObj.transform, "PlayerSkillsHeader", "OYUNCU 1  —  AKTİF YETENEKLER (0 / 6)",
            20f, FontStyles.Bold, new Vector2(0f, 232f), new Vector2(780f, 34f), new Color(0.24f, 0.94f, 0.56f, 1f));

        // Yetenek Kartları Konteyneri (800 x 380)
        GameObject skillsArea = new GameObject("PauseSkillsContainer");
        skillsArea.transform.SetParent(cardObj.transform, false);
        RectTransform skillsRt = skillsArea.AddComponent<RectTransform>();
        skillsRt.anchorMin = new Vector2(0.5f, 0.5f);
        skillsRt.anchorMax = new Vector2(0.5f, 0.5f);
        skillsRt.anchoredPosition = new Vector2(0f, 18f);
        skillsRt.sizeDelta = new Vector2(796f, 376f);
        pauseSkillsContainer = skillsArea.transform;

        pauseEmptySkillsText = CreatePauseLabel(cardObj.transform, "EmptySkillsHint",
            "Henüz bir yetenek kazanılmadı.\nSeviye atladıkça kazandığın yetenekler ve detaylı açıklamaları burada görünecek.",
            18f, FontStyles.Italic, new Vector2(0f, 18f), new Vector2(680f, 90f), new Color(0.65f, 0.72f, 0.84f, 0.85f));

        CreatePauseLabel(cardObj.transform, "Hint",
            "Seçim: [A/D veya Sol/Sağ]  •  Onay: [ENTER / SPACE / Gamepad A]  •  Hızlı Devam: [ESC / START]",
            15f, FontStyles.Normal, new Vector2(0f, -206f), new Vector2(820f, 32f), new Color(0.78f, 0.84f, 0.94f, 0.88f));

        CreatePauseButton(cardObj.transform, 0, "ResumeBtn", "DEVAM ET", new Vector2(-120f, -264f),
            pauseButtonBaseColors[0], OnResumeClicked);

        CreatePauseButton(cardObj.transform, 1, "RestartBtn", "YENİDEN BAŞLAT", new Vector2(120f, -264f),
            pauseButtonBaseColors[1], OnRestartClicked);

        UpdatePauseButtonVisuals();
        pauseRoot.SetActive(false);
    }

    private TextMeshProUGUI CreatePauseLabel(Transform parent, string name, string text, float fontSize, FontStyles style,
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
        return tmp;
    }

    private void CreatePauseButton(Transform parent, int buttonIdx, string name, string label, Vector2 anchoredPos,
        Color bgColor, UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnObj = new GameObject(name);
        btnObj.transform.SetParent(parent, false);

        RectTransform rt = btnObj.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = new Vector2(214f, 54f);

        Image borderImg = btnObj.AddComponent<Image>();
        borderImg.color = Color.white;

        GameObject fillObj = new GameObject("Fill");
        fillObj.transform.SetParent(btnObj.transform, false);
        RectTransform fillRt = fillObj.AddComponent<RectTransform>();
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = Vector2.one;
        fillRt.offsetMin = new Vector2(3f, 3f);
        fillRt.offsetMax = new Vector2(-3f, -3f);

        Image fillImg = fillObj.AddComponent<Image>();
        fillImg.color = bgColor;

        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = fillImg;
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        btn.onClick.AddListener(onClick);

        CreatePauseLabel(fillObj.transform, "BtnText", label, 19f, FontStyles.Bold,
            Vector2.zero, new Vector2(198f, 46f), Color.white);

        if (buttonIdx >= 0 && buttonIdx < 2)
        {
            pauseButtonBorders[buttonIdx] = borderImg;
            pauseButtonFills[buttonIdx] = fillImg;
            pauseButtonRects[buttonIdx] = rt;
        }
    }
}
