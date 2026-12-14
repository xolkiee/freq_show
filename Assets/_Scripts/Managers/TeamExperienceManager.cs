using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

public class TeamExperienceManager : MonoBehaviour
{
    public static TeamExperienceManager Instance;

    [System.Serializable]
    public class PlayerExpState
    {
        public int level = 1;
        public int currentExp = 0;
        public int expToNext = 55;
        public bool hasJoined = false;
        public bool isDowned = false;
        public bool isPermanentlyDead = false;
    }

    [Header("Seviye ve XP Eğrisi Ayarları")]
    public int currentLevel = 1; // Geriye dönük uyumluluk (en yüksek oyuncu seviyesi)
    public int minStartingExpThreshold = 55;

    [Range(1.1f, 1.8f)]
    public float levelGrowthMultiplier = 1.35f;
    public int flatExpIncrement = 25;

    [Tooltip("2 oyunculu Co-op modda gereken XP çarpanı (1.75 = +%75 daha yüksek eşik)")]
    [Range(1.2f, 2.5f)]
    public float twoPlayerExpMultiplier = 1.75f;

    [Header("Ayrılmış P1 & P2 EXP Barları")]
    public Slider teamExpBar; // P1 ana EXP barı (P2 barı otomatik sağ üstte klonlanır)
    public Vector2 expBarSize = new Vector2(280f, 26f);
    public Color p1ExpFillColor = new Color(1.00f, 0.78f, 0.22f, 1f);     // P1: Parlak Altın-Kehribar
    public Color p2ExpFillColor = new Color(0.73f, 0.42f, 1.00f, 1f);     // P2: Parlak Kristal Mor-Eflatun
    public Color downedExpFillColor = new Color(0.42f, 0.45f, 0.54f, 0.7f);
    public Color expBackgroundColor = new Color(0.09f, 0.07f, 0.17f, 0.92f);

    private class SkillSlotView
    {
        public Image borderImage;
        public Image fillBgImage;
        public Image iconImage;
        public TextMeshProUGUI codeText;
        public TextMeshProUGUI levelText;
    }

    private const int HudSkillSlotCount = 6;
    private readonly SkillSlotView[,] skillSlotViews = new SkillSlotView[2, HudSkillSlotCount];
    private CanvasGroup p2SkillRowCanvasGroup;

    private readonly PlayerExpState[] playerStates = new PlayerExpState[2]
    {
        new PlayerExpState(),
        new PlayerExpState()
    };

    private Slider p2ExpBar;
    private Image p1FillImage;
    private Image p2FillImage;
    private TextMeshProUGUI p1ExpLabel;
    private TextMeshProUGUI p2ExpLabel;
    private CanvasGroup p2CanvasGroup;

    private bool coopScalingApplied = false;
    private float activeCoopMultiplier = 1f;

    void Awake()
    {
        Instance = this;

        int startExp = Mathf.Max(minStartingExpThreshold, 55);
        for (int i = 0; i < 2; i++)
        {
            playerStates[i].level = 1;
            playerStates[i].currentExp = 0;
            playerStates[i].expToNext = startExp;
        }
        playerStates[0].hasJoined = true;

        SetupDualExpBars();
    }

    void OnEnable()
    {
        GameEvents.OnHealthChanged += HandlePlayerJoinedCheck;
        GameEvents.OnPlayerDowned += HandlePlayerDowned;
        GameEvents.OnPlayerRevived += HandlePlayerRevived;
        GameEvents.OnPlayerDied += HandlePlayerDied;
        GameEvents.OnPlayerUpgradesChanged += RefreshPlayerSkillSlots;
    }

    void OnDisable()
    {
        GameEvents.OnHealthChanged -= HandlePlayerJoinedCheck;
        GameEvents.OnPlayerDowned -= HandlePlayerDowned;
        GameEvents.OnPlayerRevived -= HandlePlayerRevived;
        GameEvents.OnPlayerDied -= HandlePlayerDied;
        GameEvents.OnPlayerUpgradesChanged -= RefreshPlayerSkillSlots;
    }

    void Start()
    {
        UpdateAllExpBars();
        RefreshPlayerSkillSlots(0);
        RefreshPlayerSkillSlots(1);
    }

    void Update()
    {
        int joinedCount = PlayerInput.all.Count;
        if (joinedCount > 1 && !playerStates[1].hasJoined)
        {
            playerStates[1].hasJoined = true;
            SetP2BarVisible(true);
            UpdateAllExpBars();
        }

        if (!coopScalingApplied && joinedCount > 1)
        {
            ApplyCoopScalingOnce();
        }
    }

    private void HandlePlayerJoinedCheck(int playerIndex, int currentHp, int maxHp)
    {
        if (playerIndex >= 0 && playerIndex < 2 && !playerStates[playerIndex].hasJoined)
        {
            playerStates[playerIndex].hasJoined = true;
            if (playerIndex == 1) SetP2BarVisible(true);
            UpdateAllExpBars();
        }
    }

    private void HandlePlayerDowned(int playerIndex)
    {
        if (playerIndex >= 0 && playerIndex < 2)
        {
            playerStates[playerIndex].isDowned = true;
            UpdateAllExpBars();
        }
    }

    private void HandlePlayerRevived(int playerIndex)
    {
        if (playerIndex >= 0 && playerIndex < 2)
        {
            playerStates[playerIndex].isDowned = false;
            playerStates[playerIndex].isPermanentlyDead = false;
            UpdateAllExpBars();
        }
    }

    private void HandlePlayerDied(int playerIndex)
    {
        if (playerIndex >= 0 && playerIndex < 2)
        {
            playerStates[playerIndex].isDowned = false;
            playerStates[playerIndex].isPermanentlyDead = true;
            UpdateAllExpBars();
        }
    }

    private void ApplyCoopScalingOnce()
    {
        if (coopScalingApplied) return;
        coopScalingApplied = true;
        activeCoopMultiplier = twoPlayerExpMultiplier;

        for (int i = 0; i < 2; i++)
        {
            playerStates[i].expToNext = Mathf.RoundToInt(playerStates[i].expToNext * activeCoopMultiplier);
        }

        playerStates[1].hasJoined = true;
        SetP2BarVisible(true);
        UpdateAllExpBars();
    }

    public int GetPlayerLevel(int playerIndex)
    {
        if (playerIndex < 0 || playerIndex >= 2) return 1;
        return playerStates[playerIndex].level;
    }

    public string GetHudLevelSummary()
    {
        if (playerStates[1].hasJoined)
        {
            if (playerStates[0].level == playerStates[1].level)
                return $"LV.{playerStates[0].level}";
            return $"P1 LV.{playerStates[0].level} / P2 LV.{playerStates[1].level}";
        }
        return $"LV.{playerStates[0].level}";
    }

    /// <summary>
    /// EXP ortak kazanılır ancak YALNIZCA o an hayatta (baygın veya ölü olmayan) oyuncuların kendi barına işlenir.
    /// Baygın oyuncuya EXP gitmez; böylece ayakta kalan oyuncu tek başına daha yüksek seviyeye çıkabilir.
    /// </summary>
    public void AddExp(int amount)
    {
        if (amount <= 0) return;

        if (!coopScalingApplied && PlayerInput.all.Count > 1)
        {
            ApplyCoopScalingOnce();
        }

        int[] levelsGained = new int[2];
        int scaledFlatIncrement = Mathf.RoundToInt(flatExpIncrement * activeCoopMultiplier);

        foreach (PlayerInput pi in PlayerInput.all)
        {
            if (pi == null || !pi.gameObject.activeInHierarchy) continue;

            int idx = pi.playerIndex;
            if (idx < 0 || idx >= 2) continue;

            playerStates[idx].hasJoined = true;
            if (idx == 1) SetP2BarVisible(true);

            // Baygın ("Untagged" / isDead) veya kalıcı ölü oyuncuya EXP ekleme!
            PlayerHealth ph = pi.GetComponent<PlayerHealth>();
            if (!pi.CompareTag("Player") || (ph != null && ph.isDead))
            {
                continue;
            }

            playerStates[idx].isDowned = false;
            playerStates[idx].currentExp += amount;

            while (playerStates[idx].currentExp >= playerStates[idx].expToNext)
            {
                playerStates[idx].level++;
                playerStates[idx].currentExp -= playerStates[idx].expToNext;
                playerStates[idx].expToNext = Mathf.RoundToInt(playerStates[idx].expToNext * levelGrowthMultiplier) + scaledFlatIncrement;
                levelsGained[idx]++;
            }
        }

        currentLevel = Mathf.Max(playerStates[0].level, playerStates[1].level);
        UpdateAllExpBars();

        int maxSteps = Mathf.Max(levelsGained[0], levelsGained[1]);
        if (maxSteps > 0 && LevelUpManager.Instance != null)
        {
            for (int step = 0; step < maxSteps; step++)
            {
                bool p1Leveled = step < levelsGained[0];
                bool p2Leveled = step < levelsGained[1];
                LevelUpManager.Instance.EnqueuePlayerLevelUps(p1Leveled, p2Leveled);
            }
        }
    }

    private void SetupDualExpBars()
    {
        if (teamExpBar == null) return;

        // 1. P1 EXP Barını sol üstte Can barının hemen altına yerleştir
        StyleSingleExpSlider(teamExpBar, 0, out p1FillImage, out p1ExpLabel);
        BuildSkillSlotRow(teamExpBar.transform.parent, 0);

        // 2. P2 için sağ üstte Can barının hemen altına simetrik ikinci bir EXP barı klonla
        if (p2ExpBar == null)
        {
            GameObject p2Obj = Instantiate(teamExpBar.gameObject, teamExpBar.transform.parent);
            p2Obj.name = "Player2ExpBar";

            // Klonlanan bar içindeki eski metin objesini temizle ki yenisi temiz bağlansın
            Transform oldTxt = p2Obj.transform.Find("ExpValueText");
            if (oldTxt != null) DestroyImmediate(oldTxt.gameObject);

            p2ExpBar = p2Obj.GetComponent<Slider>();
            p2CanvasGroup = p2Obj.GetComponent<CanvasGroup>();
            if (p2CanvasGroup == null)
            {
                p2CanvasGroup = p2Obj.AddComponent<CanvasGroup>();
            }

            StyleSingleExpSlider(p2ExpBar, 1, out p2FillImage, out p2ExpLabel);
            p2SkillRowCanvasGroup = BuildSkillSlotRow(teamExpBar.transform.parent, 1);
            SetP2BarVisible(false); // 2. oyuncu katılana kadar gizli
        }
    }

    private CanvasGroup BuildSkillSlotRow(Transform canvasParent, int playerIdx)
    {
        if (canvasParent == null) return null;

        bool isRightSide = playerIdx > 0;
        float anchorX = isRightSide ? 1f : 0f;
        float xOffset = isRightSide ? -18f : 18f;

        GameObject rowObj = new GameObject($"Player{playerIdx + 1}SkillSlots");
        rowObj.transform.SetParent(canvasParent, false);

        RectTransform rowRt = rowObj.AddComponent<RectTransform>();
        rowRt.anchorMin = new Vector2(anchorX, 1f);
        rowRt.anchorMax = new Vector2(anchorX, 1f);
        rowRt.pivot = new Vector2(anchorX, 1f);
        rowRt.anchoredPosition = new Vector2(xOffset, -84f);
        rowRt.sizeDelta = new Vector2(expBarSize.x, 58f);

        CanvasGroup cg = rowObj.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = false;

        const float slotSize = 42f;
        float spacing = (expBarSize.x - (slotSize * HudSkillSlotCount)) / (HudSkillSlotCount - 1);

        for (int i = 0; i < HudSkillSlotCount; i++)
        {
            GameObject slotObj = new GameObject($"Slot_{i}");
            slotObj.transform.SetParent(rowObj.transform, false);

            RectTransform slotRt = slotObj.AddComponent<RectTransform>();
            slotRt.anchorMin = new Vector2(0f, 1f);
            slotRt.anchorMax = new Vector2(0f, 1f);
            slotRt.pivot = new Vector2(0f, 1f);
            slotRt.anchoredPosition = new Vector2(i * (slotSize + spacing), 0f);
            slotRt.sizeDelta = new Vector2(slotSize, 58f);

            // Üst kare ikon/rozet çerçevesi (42x42)
            GameObject boxObj = new GameObject("BoxBorder");
            boxObj.transform.SetParent(slotObj.transform, false);
            RectTransform boxRt = boxObj.AddComponent<RectTransform>();
            boxRt.anchorMin = new Vector2(0f, 1f);
            boxRt.anchorMax = new Vector2(0f, 1f);
            boxRt.pivot = new Vector2(0f, 1f);
            boxRt.anchoredPosition = Vector2.zero;
            boxRt.sizeDelta = new Vector2(slotSize, slotSize);

            Image borderImg = boxObj.AddComponent<Image>();
            borderImg.color = new Color(0.28f, 0.34f, 0.46f, 0.55f);
            borderImg.raycastTarget = false;

            GameObject innerObj = new GameObject("InnerFill");
            innerObj.transform.SetParent(boxObj.transform, false);
            RectTransform innerRt = innerObj.AddComponent<RectTransform>();
            innerRt.anchorMin = Vector2.zero;
            innerRt.anchorMax = Vector2.one;
            innerRt.offsetMin = new Vector2(2f, 2f);
            innerRt.offsetMax = new Vector2(-2f, -2f);

            Image innerImg = innerObj.AddComponent<Image>();
            innerImg.color = new Color(0.06f, 0.08f, 0.14f, 0.85f);
            innerImg.raycastTarget = false;

            // Özel Sprite ikonu (atanmışsa görünür)
            GameObject iconObj = new GameObject("Icon");
            iconObj.transform.SetParent(innerObj.transform, false);
            RectTransform iconRt = iconObj.AddComponent<RectTransform>();
            iconRt.anchorMin = Vector2.zero;
            iconRt.anchorMax = Vector2.one;
            iconRt.offsetMin = new Vector2(3f, 3f);
            iconRt.offsetMax = new Vector2(-3f, -3f);

            Image iconImg = iconObj.AddComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            iconImg.enabled = false;

            // Sprite yoksa crisp 3 harfli rozet kodu
            GameObject codeObj = new GameObject("BadgeCode");
            codeObj.transform.SetParent(innerObj.transform, false);
            RectTransform codeRt = codeObj.AddComponent<RectTransform>();
            codeRt.anchorMin = Vector2.zero;
            codeRt.anchorMax = Vector2.one;
            codeRt.offsetMin = Vector2.zero;
            codeRt.offsetMax = Vector2.zero;

            TextMeshProUGUI codeTmp = codeObj.AddComponent<TextMeshProUGUI>();
            codeTmp.alignment = TextAlignmentOptions.Center;
            codeTmp.fontSize = 13f;
            codeTmp.fontStyle = FontStyles.Bold;
            codeTmp.color = new Color(0.45f, 0.50f, 0.62f, 0.45f);
            codeTmp.text = string.Empty;
            codeTmp.raycastTarget = false;
            if (TMP_Settings.defaultFontAsset != null) codeTmp.font = TMP_Settings.defaultFontAsset;

            // Alt seviye yazısı (Lv.1 .. MAX)
            GameObject lvlObj = new GameObject("LevelText");
            lvlObj.transform.SetParent(slotObj.transform, false);
            RectTransform lvlRt = lvlObj.AddComponent<RectTransform>();
            lvlRt.anchorMin = new Vector2(0f, 0f);
            lvlRt.anchorMax = new Vector2(1f, 0f);
            lvlRt.pivot = new Vector2(0.5f, 0f);
            lvlRt.anchoredPosition = Vector2.zero;
            lvlRt.sizeDelta = new Vector2(0f, 16f);

            TextMeshProUGUI lvlTmp = lvlObj.AddComponent<TextMeshProUGUI>();
            lvlTmp.alignment = TextAlignmentOptions.Center;
            lvlTmp.fontSize = 11.5f;
            lvlTmp.fontStyle = FontStyles.Bold;
            lvlTmp.color = new Color(0.55f, 0.62f, 0.74f, 0.55f);
            lvlTmp.text = "";
            lvlTmp.raycastTarget = false;
            if (TMP_Settings.defaultFontAsset != null) lvlTmp.font = TMP_Settings.defaultFontAsset;

            skillSlotViews[playerIdx, i] = new SkillSlotView
            {
                borderImage = borderImg,
                fillBgImage = innerImg,
                iconImage = iconImg,
                codeText = codeTmp,
                levelText = lvlTmp
            };
        }

        return cg;
    }

    public void RefreshPlayerSkillSlots(int playerIndex)
    {
        if (playerIndex < 0 || playerIndex >= 2) return;

        PlayerUpgradeManager upgradeMgr = FindPlayerUpgradeManager(playerIndex);

        for (int i = 0; i < HudSkillSlotCount; i++)
        {
            SkillSlotView view = skillSlotViews[playerIndex, i];
            if (view == null) continue;

            if (upgradeMgr != null && i < upgradeMgr.activeUpgrades.Count && upgradeMgr.activeUpgrades[i].data != null)
            {
                ActiveUpgrade active = upgradeMgr.activeUpgrades[i];
                Color accent = SkillVisualHelper.GetAccentColor(active.data.id);

                view.borderImage.color = accent;
                view.fillBgImage.color = Color.Lerp(new Color(0.08f, 0.10f, 0.16f, 0.94f), accent, 0.24f);

                if (active.data.icon != null)
                {
                    view.iconImage.sprite = active.data.icon;
                    view.iconImage.color = Color.white;
                    view.iconImage.enabled = true;
                    view.codeText.text = string.Empty;
                }
                else
                {
                    view.iconImage.enabled = false;
                    view.codeText.text = SkillVisualHelper.GetShortBadgeCode(active.data.id);
                    view.codeText.color = Color.white;
                }

                bool isMax = active.currentLevel >= active.data.maxLevel;
                view.levelText.text = isMax ? "MAX" : $"Lv.{active.currentLevel}";
                view.levelText.color = isMax ? new Color(1f, 0.85f, 0.25f, 1f) : new Color(0.92f, 0.96f, 1f, 0.95f);
            }
            else
            {
                view.borderImage.color = new Color(0.28f, 0.34f, 0.46f, 0.45f);
                view.fillBgImage.color = new Color(0.06f, 0.08f, 0.14f, 0.72f);
                view.iconImage.enabled = false;
                view.codeText.text = string.Empty;
                view.levelText.text = string.Empty;
            }
        }
    }

    private PlayerUpgradeManager FindPlayerUpgradeManager(int playerIndex)
    {
        foreach (PlayerInput pi in PlayerInput.all)
        {
            if (pi != null && pi.playerIndex == playerIndex)
            {
                return pi.GetComponent<PlayerUpgradeManager>();
            }
        }
        return null;
    }

    private void StyleSingleExpSlider(Slider slider, int playerIdx, out Image fillImg, out TextMeshProUGUI labelTmp)
    {
        fillImg = null;
        labelTmp = null;
        if (slider == null) return;

        slider.interactable = false;
        RectTransform rt = slider.GetComponent<RectTransform>();
        if (rt != null)
        {
            bool isRightSide = playerIdx > 0;
            float anchorX = isRightSide ? 1f : 0f;
            float xOffset = isRightSide ? -18f : 18f;

            rt.anchorMin = new Vector2(anchorX, 1f);
            rt.anchorMax = new Vector2(anchorX, 1f);
            rt.pivot = new Vector2(anchorX, 1f);
            rt.localScale = Vector3.one;
            rt.sizeDelta = expBarSize;
            rt.anchoredPosition = new Vector2(xOffset, -52f);
        }

        if (slider.handleRect != null)
        {
            slider.handleRect.gameObject.SetActive(false);
        }

        Transform bgTr = slider.transform.Find("Background");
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
                bgImg.color = expBackgroundColor;
            }
        }

        if (slider.fillRect != null)
        {
            Transform fillArea = slider.fillRect.parent;
            if (fillArea != null && fillArea.TryGetComponent<RectTransform>(out RectTransform areaRt))
            {
                areaRt.anchorMin = Vector2.zero;
                areaRt.anchorMax = Vector2.one;
                areaRt.offsetMin = new Vector2(3f, 3f);
                areaRt.offsetMax = new Vector2(-3f, -3f);
            }

            slider.fillRect.offsetMin = Vector2.zero;
            slider.fillRect.offsetMax = Vector2.zero;
            fillImg = slider.fillRect.GetComponent<Image>();
            if (fillImg != null)
            {
                fillImg.color = (playerIdx == 0) ? p1ExpFillColor : p2ExpFillColor;
            }
        }

        Transform existingTxt = slider.transform.Find("ExpValueText");
        if (existingTxt != null)
        {
            labelTmp = existingTxt.GetComponent<TextMeshProUGUI>();
        }

        if (labelTmp == null)
        {
            GameObject txtObj = new GameObject("ExpValueText");
            txtObj.transform.SetParent(slider.transform, false);

            RectTransform txtRt = txtObj.AddComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(8f, 0f);
            txtRt.offsetMax = new Vector2(-8f, 0f);

            labelTmp = txtObj.AddComponent<TextMeshProUGUI>();
            labelTmp.alignment = TextAlignmentOptions.Center;
            labelTmp.fontSize = 15f;
            labelTmp.fontStyle = FontStyles.Bold;
            labelTmp.color = Color.white;
            labelTmp.raycastTarget = false;
            if (TMP_Settings.defaultFontAsset != null)
            {
                labelTmp.font = TMP_Settings.defaultFontAsset;
            }
        }
    }

    private void SetP2BarVisible(bool visible)
    {
        if (p2CanvasGroup != null)
        {
            p2CanvasGroup.alpha = visible ? 1f : 0f;
            p2CanvasGroup.blocksRaycasts = false;
        }
        if (p2SkillRowCanvasGroup != null)
        {
            p2SkillRowCanvasGroup.alpha = visible ? 1f : 0f;
            p2SkillRowCanvasGroup.blocksRaycasts = false;
        }
    }

    private void UpdateAllExpBars()
    {
        bool isCoop = playerStates[1].hasJoined;
        UpdateSingleBarVisual(teamExpBar, p1FillImage, p1ExpLabel, playerStates[0], 0, isCoop, p1ExpFillColor);

        if (isCoop && p2ExpBar != null)
        {
            UpdateSingleBarVisual(p2ExpBar, p2FillImage, p2ExpLabel, playerStates[1], 1, true, p2ExpFillColor);
        }
    }

    private void UpdateSingleBarVisual(Slider slider, Image fillImg, TextMeshProUGUI label,
        PlayerExpState state, int idx, bool showPlayerPrefix, Color normalFillColor)
    {
        if (slider != null)
        {
            slider.maxValue = Mathf.Max(1, state.expToNext);
            slider.value = Mathf.Clamp(state.currentExp, 0, state.expToNext);
        }

        if (fillImg != null)
        {
            fillImg.color = (state.isDowned || state.isPermanentlyDead) ? downedExpFillColor : normalFillColor;
        }

        if (label != null)
        {
            string prefix = showPlayerPrefix ? $"P{idx + 1} " : "";
            if (state.isPermanentlyDead)
            {
                label.text = $"{prefix}LV.{state.level}  •  ÖLDÜ";
            }
            else if (state.isDowned)
            {
                label.text = $"{prefix}LV.{state.level}  •  BAYGIN (EXP DURDU)";
            }
            else
            {
                label.text = $"{prefix}LV.{state.level}  •  {state.currentExp} / {state.expToNext} EXP";
            }
        }
    }
}
