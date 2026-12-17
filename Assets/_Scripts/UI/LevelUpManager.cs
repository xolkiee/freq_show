using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

public class LevelUpManager : MonoBehaviour
{
    public static LevelUpManager Instance;
    public static bool isGamePausedForLevelUp = false;

    private struct LevelUpRequest
    {
        public bool p1Leveled;
        public bool p2Leveled;
    }

    [Header("Ana Paneller")]
    public GameObject levelUpPanel;
    public GameObject singlePlayerContainer;
    public GameObject coopContainer;

    [Header("Buton Yazıları")]
    public TMP_Text[] singleButtonTexts;
    public TMP_Text[] p1ButtonTexts;
    public TMP_Text[] p2ButtonTexts;

    [Header("Gamepad ve Klavye İlk Odak Butonları")]
    public GameObject firstSingleButton;
    public GameObject firstCoopP1Button;
    public GameObject firstCoopP2Button;

    [Header("Kart Boyut ve Yüksek Kontrast Görünüm Ayarları")]
    public Vector2 singleCardSize = new Vector2(430f, 92f);
    public Vector2 coopCardSize = new Vector2(350f, 88f);
    public Color cardNormalColor = new Color(0.10f, 0.13f, 0.22f, 0.98f);
    public Color cardHighlightedColor = new Color(0.18f, 0.28f, 0.48f, 1f);
    public Color cardSelectedColor = new Color(0.20f, 0.34f, 0.58f, 1f);
    public Color cardPressedColor = new Color(0.12f, 0.19f, 0.34f, 1f);
    public Color cardConfirmedDisabledColor = new Color(0.12f, 0.42f, 0.28f, 0.98f);
    public Color cardDimmedDisabledColor = new Color(0.07f, 0.08f, 0.13f, 0.38f);

    [Header("Müzik Akışı Ayarı")]
    [Tooltip("Kapalıyken (varsayılan) son 15 saniyedeki seviye seçimleri sırasında müzik durmaz, arkada akmaya devam eder")]
    public bool pauseMusicDuringLevelUp = false;

    private bool isCoopSelectionActive = false;
    private bool currentReqHasP1 = false;
    private bool currentReqHasP2 = false;
    private bool p1HasChosen = false;
    private bool p2HasChosen = false;

    private readonly Queue<LevelUpRequest> pendingRequests = new Queue<LevelUpRequest>();

    private UpgradeData[] p1Choices = new UpgradeData[3];
    private UpgradeData[] p2Choices = new UpgradeData[3];

    private PlayerUpgradeManager p1Manager;
    private PlayerUpgradeManager p2Manager;

    private MultiplayerEventSystem p1EventSystem;
    private MultiplayerEventSystem p2EventSystem;

    private PlayerInput p1Input;
    private PlayerInput p2Input;

    // Kimin seviye atladığını ekranın üstünde net gösteren başlık
    private TextMeshProUGUI headerBannerText;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        StyleCardGroup(singleButtonTexts, singleCardSize);
        StyleCardGroup(p1ButtonTexts, coopCardSize);
        StyleCardGroup(p2ButtonTexts, coopCardSize);
        EnsureHeaderBanner();

        if (levelUpPanel != null) levelUpPanel.SetActive(false);
        isGamePausedForLevelUp = false;
        pendingRequests.Clear();
    }

    void Update()
    {
        if (isGamePausedForLevelUp && Time.timeScale != 0f)
        {
            Time.timeScale = 0f;
        }
    }

    private void EnsureHeaderBanner()
    {
        if (levelUpPanel == null || headerBannerText != null) return;

        GameObject bannerObj = new GameObject("LevelUpHeaderBanner");
        bannerObj.transform.SetParent(levelUpPanel.transform, false);

        RectTransform rt = bannerObj.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -68f);
        rt.sizeDelta = new Vector2(780f, 54f);

        headerBannerText = bannerObj.AddComponent<TextMeshProUGUI>();
        headerBannerText.alignment = TextAlignmentOptions.Center;
        headerBannerText.fontSize = 26f;
        headerBannerText.fontStyle = FontStyles.Bold;
        headerBannerText.color = Color.white;
        headerBannerText.raycastTarget = false;
        if (TMP_Settings.defaultFontAsset != null)
        {
            headerBannerText.font = TMP_Settings.defaultFontAsset;
        }
    }

    private void StyleCardGroup(TMP_Text[] buttonTexts, Vector2 targetCardSize)
    {
        if (buttonTexts == null) return;

        foreach (TMP_Text txt in buttonTexts)
        {
            if (txt == null) continue;

            Button btn = txt.GetComponentInParent<Button>();
            if (btn != null)
            {
                RectTransform btnRt = btn.GetComponent<RectTransform>();
                if (btnRt != null)
                {
                    btnRt.localScale = Vector3.one;
                    btnRt.sizeDelta = targetCardSize;
                }

                Image btnImg = btn.GetComponent<Image>();
                if (btnImg != null)
                {
                    btnImg.color = Color.white;
                }

                ResetButtonColorBlock(btn);
            }

            RectTransform txtRt = txt.GetComponent<RectTransform>();
            if (txtRt != null)
            {
                txtRt.anchorMin = Vector2.zero;
                txtRt.anchorMax = Vector2.one;
                txtRt.offsetMin = new Vector2(14f, 7f);
                txtRt.offsetMax = new Vector2(-14f, -7f);
            }

            txt.color = new Color(0.96f, 0.98f, 1f, 1f);
            txt.alignment = TextAlignmentOptions.Center;
            txt.enableWordWrapping = true;
            txt.overflowMode = TextOverflowModes.Ellipsis;
            txt.enableAutoSizing = true;
            txt.fontSizeMin = 11.5f;
            txt.fontSizeMax = 18.5f;
            txt.lineSpacing = 4f;
        }
    }

    private void ResetButtonColorBlock(Button btn)
    {
        if (btn == null) return;
        ColorBlock cb = btn.colors;
        cb.normalColor = cardNormalColor;
        cb.highlightedColor = cardHighlightedColor;
        cb.selectedColor = cardSelectedColor;
        cb.pressedColor = cardPressedColor;
        cb.disabledColor = cardDimmedDisabledColor;
        cb.colorMultiplier = 1f;
        btn.colors = cb;
    }

    /// <summary>
    /// Bir oyuncu seçimini yaptığı an o tarafın tüm butonlarını kilitler, odağı kaldırır ve
    /// diğer seçenekler arasında yukarı-aşağı gezinilmesini tamamen engeller.
    /// </summary>
    private void LockCardGroupAfterSelection(TMP_Text[] buttonTexts, int selectedIndex, MultiplayerEventSystem playerES)
    {
        if (playerES != null)
        {
            playerES.SetSelectedGameObject(null);
            playerES.sendNavigationEvents = false;
        }

        if (buttonTexts == null) return;

        for (int i = 0; i < buttonTexts.Length; i++)
        {
            if (buttonTexts[i] == null) continue;
            Button btn = buttonTexts[i].GetComponentInParent<Button>();
            if (btn == null) continue;

            ColorBlock cb = btn.colors;
            cb.disabledColor = (i == selectedIndex) ? cardConfirmedDisabledColor : cardDimmedDisabledColor;
            btn.colors = cb;
            btn.interactable = false;

            if (i == selectedIndex)
            {
                buttonTexts[i].text = "<b><color=#7DFF9B>SEÇİLDİ — HAZIR!</color></b>";
            }
        }
    }

    public int GetPendingSelectionCountForPlayer(int playerIndex)
    {
        int count = 0;
        if (isGamePausedForLevelUp)
        {
            if (playerIndex == 0 && currentReqHasP1 && !p1HasChosen) count++;
            if (playerIndex == 1 && currentReqHasP2 && !p2HasChosen) count++;
        }

        foreach (LevelUpRequest r in pendingRequests)
        {
            if (playerIndex == 0 && r.p1Leveled) count++;
            if (playerIndex == 1 && r.p2Leveled) count++;
        }
        return count;
    }

    public void EnqueuePlayerLevelUps(bool p1Leveled, bool p2Leveled)
    {
        if (!p1Leveled && !p2Leveled) return;

        LevelUpRequest req = new LevelUpRequest { p1Leveled = p1Leveled, p2Leveled = p2Leveled };
        if (isGamePausedForLevelUp)
        {
            pendingRequests.Enqueue(req);
            if (TeamExperienceManager.Instance != null)
            {
                TeamExperienceManager.Instance.RefreshStackedLevelBadge(0);
                TeamExperienceManager.Instance.RefreshStackedLevelBadge(1);
            }
            return;
        }

        OpenLevelUpForRequest(req);
    }

    // Geriye dönük uyumluluk
    public void EnqueueOrShowLevelUp(int playerCount)
    {
        EnqueuePlayerLevelUps(true, playerCount > 1);
    }

    public void ShowDynamicLevelUpScreen(int playerCount)
    {
        EnqueuePlayerLevelUps(true, playerCount > 1);
    }

    private void OpenLevelUpForRequest(LevelUpRequest req)
    {
        if (GameManager.Instance != null &&
            (GameManager.Instance.currentState == GameManager.GameState.GameOver ||
             GameManager.Instance.currentState == GameManager.GameState.Victory))
        {
            pendingRequests.Clear();
            return;
        }

        bool p1Alive = TryGetAlivePlayerBySlot(0, out PlayerInput slot0Input, out PlayerUpgradeManager slot0Mgr, out MultiplayerEventSystem slot0ES);
        bool p2Alive = TryGetAlivePlayerBySlot(1, out PlayerInput slot1Input, out PlayerUpgradeManager slot1Mgr, out MultiplayerEventSystem slot1ES);

        bool showP1 = req.p1Leveled && p1Alive;
        bool showP2 = req.p2Leveled && p2Alive;

        // Seviye atlayan oyuncu bu sırada düştüyse sıradaki isteğe geç
        if (!showP1 && !showP2)
        {
            if (pendingRequests.Count > 0)
            {
                OpenLevelUpForRequest(pendingRequests.Dequeue());
            }
            return;
        }

        isGamePausedForLevelUp = true;
        currentReqHasP1 = showP1;
        currentReqHasP2 = showP2;
        Time.timeScale = 0f;

        if (pauseMusicDuringLevelUp && MusicManager.Instance != null)
        {
            MusicManager.Instance.SetLevelUpPause(true);
        }

        levelUpPanel.SetActive(true);
        p1HasChosen = false;
        p2HasChosen = false;

        if (TeamExperienceManager.Instance != null)
        {
            TeamExperienceManager.Instance.RefreshStackedLevelBadge(0);
            TeamExperienceManager.Instance.RefreshStackedLevelBadge(1);
        }

        isCoopSelectionActive = (showP1 && showP2);

        if (!isCoopSelectionActive)
        {
            // Yalnızca TEK bir oyuncu (P1 veya P2) seviye atladı
            int activeSlot = showP1 ? 0 : 1;
            p1Input = showP1 ? slot0Input : slot1Input;
            p1Manager = showP1 ? slot0Mgr : slot1Mgr;
            p1EventSystem = showP1 ? slot0ES : slot1ES;

            // Diğer oyuncu hayattaysa bile onun EventSystem'ini geçici kapat ki arkadaşının seçim odağını bozmasın
            MultiplayerEventSystem inactiveOtherES = showP1 ? slot1ES : slot0ES;
            if (inactiveOtherES != null)
            {
                inactiveOtherES.SetSelectedGameObject(null);
                inactiveOtherES.sendNavigationEvents = false;
            }
            p2Input = null;
            p2Manager = null;
            p2EventSystem = inactiveOtherES;

            singlePlayerContainer.SetActive(true);
            coopContainer.SetActive(false);

            UpdateHeaderBanner(isCoopBoth: false, soloPlayerSlot: activeSlot);

            if (p1Input != null) p1Input.SwitchCurrentActionMap("UI");

            if (p1Manager != null)
            {
                p1Choices = GetRandomThreeUpgrades(p1Manager);
                DisplayUpgrades(p1Choices, singleButtonTexts, p1Manager);
            }

            if (p1EventSystem != null)
            {
                p1EventSystem.sendNavigationEvents = true;
                if (firstSingleButton != null)
                {
                    p1EventSystem.playerRoot = singlePlayerContainer;
                    p1EventSystem.SetSelectedGameObject(null);
                    p1EventSystem.SetSelectedGameObject(firstSingleButton);
                }
            }
        }
        else
        {
            // İKİ OYUNCU DA aynı anda seviye atladı
            p1Input = slot0Input;
            p1Manager = slot0Mgr;
            p1EventSystem = slot0ES;

            p2Input = slot1Input;
            p2Manager = slot1Mgr;
            p2EventSystem = slot1ES;

            singlePlayerContainer.SetActive(false);
            coopContainer.SetActive(true);

            UpdateHeaderBanner(isCoopBoth: true, soloPlayerSlot: -1);

            if (p1Input != null) p1Input.SwitchCurrentActionMap("UI");
            if (p2Input != null) p2Input.SwitchCurrentActionMap("UI");

            if (p1Manager != null)
            {
                p1Choices = GetRandomThreeUpgrades(p1Manager);
                DisplayUpgrades(p1Choices, p1ButtonTexts, p1Manager);
            }

            if (p2Manager != null)
            {
                p2Choices = GetRandomThreeUpgrades(p2Manager);
                DisplayUpgrades(p2Choices, p2ButtonTexts, p2Manager);
            }

            if (p1EventSystem != null)
            {
                p1EventSystem.sendNavigationEvents = true;
                if (firstCoopP1Button != null)
                {
                    p1EventSystem.playerRoot = coopContainer;
                    p1EventSystem.SetSelectedGameObject(null);
                    p1EventSystem.SetSelectedGameObject(firstCoopP1Button);
                }
            }

            if (p2EventSystem != null)
            {
                p2EventSystem.sendNavigationEvents = true;
                if (firstCoopP2Button != null)
                {
                    p2EventSystem.playerRoot = coopContainer;
                    p2EventSystem.SetSelectedGameObject(null);
                    p2EventSystem.SetSelectedGameObject(firstCoopP2Button);
                }
            }
        }
    }

    private void UpdateHeaderBanner(bool isCoopBoth, int soloPlayerSlot)
    {
        if (headerBannerText == null) return;

        int rem1 = GetPendingSelectionCountForPlayer(0);
        int rem2 = GetPendingSelectionCountForPlayer(1);

        if (isCoopBoth)
        {
            headerBannerText.text = $"<color=#FFE066>BİRİKEN YETENEK SEÇİMİ!</color>   <size=76%>(<color=#4DFF91>P1 KALAN: {rem1}</color>  •  <color=#5CEBFF>P2 KALAN: {rem2}</color>)</size>";
        }
        else if (PlayerInput.all.Count > 1)
        {
            if (soloPlayerSlot == 0)
                headerBannerText.text = $"<color=#4DFF91>OYUNCU 1 YETENEK SEÇİMİ! (KALAN: {rem1})</color>";
            else
                headerBannerText.text = $"<color=#5CEBFF>OYUNCU 2 YETENEK SEÇİMİ! (KALAN: {rem2})</color>";
        }
        else
        {
            headerBannerText.text = $"<color=#FFE066>YETENEK SEÇİMİ! (KALAN: {rem1})</color>";
        }
    }

    private bool TryGetAlivePlayerBySlot(int targetPlayerIndex, out PlayerInput foundInput,
        out PlayerUpgradeManager foundManager, out MultiplayerEventSystem foundES)
    {
        foundInput = null;
        foundManager = null;
        foundES = null;

        foreach (var pi in PlayerInput.all)
        {
            if (pi == null || !pi.gameObject.activeInHierarchy) continue;
            if (pi.playerIndex != targetPlayerIndex) continue;
            if (!pi.CompareTag("Player")) return false;

            PlayerHealth health = pi.GetComponentInChildren<PlayerHealth>();
            if (health != null && health.isDead) return false;

            foundInput = pi;
            foundManager = pi.GetComponent<PlayerUpgradeManager>();
            foundES = pi.GetComponent<MultiplayerEventSystem>();
            return true;
        }

        return false;
    }

    UpgradeData[] GetRandomThreeUpgrades(PlayerUpgradeManager manager)
    {
        UpgradeData[] result = new UpgradeData[3];

        if (manager == null || manager.availableUpgrades == null)
            return result;

        List<UpgradeData> validPool = new List<UpgradeData>();
        foreach (UpgradeData upgrade in manager.availableUpgrades)
        {
            if (upgrade != null && manager.CanSelectUpgrade(upgrade))
            {
                validPool.Add(upgrade);
            }
        }

        List<UpgradeData> tempPool = new List<UpgradeData>(validPool);
        for (int i = 0; i < 3; i++)
        {
            if (tempPool.Count > 0)
            {
                int randomIndex = Random.Range(0, tempPool.Count);
                result[i] = tempPool[randomIndex];
                tempPool.RemoveAt(randomIndex);
            }
        }

        return result;
    }

    void DisplayUpgrades(UpgradeData[] choices, TMP_Text[] buttonTexts, PlayerUpgradeManager ownerManager)
    {
        bool hasAnyChoice = false;
        for (int i = 0; i < choices.Length; i++)
        {
            if (choices[i] != null) hasAnyChoice = true;
        }

        for (int i = 0; i < buttonTexts.Length; i++)
        {
            if (buttonTexts[i] == null) continue;

            Button btn = buttonTexts[i].GetComponentInParent<Button>();
            ResetButtonColorBlock(btn);

            if (!hasAnyChoice)
            {
                if (i == 0)
                {
                    buttonTexts[i].text = "<b><color=#FFFFFF>MAKSİMUM SEVİYE</color></b>\n<color=#D6E2F5>Tüm yetenekler tamamlandı (Devam)</color>";
                    if (btn != null) btn.interactable = true;
                }
                else
                {
                    buttonTexts[i].text = "-";
                    if (btn != null) btn.interactable = false;
                }
            }
            else if (i < choices.Length && choices[i] != null)
            {
                buttonTexts[i].text = FormatUpgradeCardText(choices[i], ownerManager);
                if (btn != null) btn.interactable = true;
            }
            else
            {
                buttonTexts[i].text = "-";
                if (btn != null) btn.interactable = false;
            }
        }
    }

    private string FormatUpgradeCardText(UpgradeData data, PlayerUpgradeManager manager)
    {
        int currentLv = manager != null ? manager.GetUpgradeLevel(data.id) : 0;
        int nextLv = currentLv + 1;

        string badge;
        if (currentLv <= 0)
        {
            badge = "<color=#5CEBFF>[YENİ]</color>";
        }
        else if (nextLv >= data.maxLevel)
        {
            badge = "<color=#FFD24C>[MAKS]</color>";
        }
        else
        {
            badge = $"<color=#7DFF9B>[LV.{nextLv}]</color>";
        }

        string conciseEffect = BuildConciseCardLine(data, nextLv);
        return $"<b><color=#FFFFFF>{data.upgradeName}</color></b>  {badge}\n<size=84%><color=#DCE6F7>{conciseEffect}</color></size>";
    }

    private string BuildConciseCardLine(UpgradeData data, int targetLevel)
    {
        UpgradeLevelData lv = data.GetLevelData(targetLevel);
        if (lv == null) return data.description;

        switch (data.id)
        {
            case UpgradeID.PiercingBullet:
                return $"{(int)lv.primaryValue} düşman deler (%{Mathf.RoundToInt(lv.secondaryValue * 100f)} hasar korur)";
            case UpgradeID.RicochetBullet:
                return $"Vurduğu hedeften {(int)lv.primaryValue} yeni düşmana seker";
            case UpgradeID.FireDash:
                return $"Dash arkasında alev izi ({(int)lv.primaryValue} hasar, {lv.secondaryValue:0.0} sn)";
            case UpgradeID.DashKnives:
                return $"Her {lv.dashInterval} dash'te {lv.extraCount} bıçak fırlatır ({(int)lv.primaryValue} hasar)";
            case UpgradeID.LightningArc:
                return $"{lv.extraCount} yakındaki hedefe {(int)lv.primaryValue} şimşek hasarı";
            case UpgradeID.Shrapnel:
                int count = lv.extraCount > 0 ? lv.extraCount : (int)lv.primaryValue;
                return $"Çarpınca {count} şarapnele bölünür (%{Mathf.RoundToInt(lv.secondaryValue * 100f)} hasar)";
            case UpgradeID.Cannonball:
                return $"Ağır gülle: +{(int)lv.primaryValue} hasar ve yüksek geri itme";
            case UpgradeID.MagmaPool:
                return $"Çarptığı yerde lav alanı ({(int)lv.primaryValue} hasar, {lv.secondaryValue:0.0} sn)";
            case UpgradeID.GroundSmash:
                return $"Dash sonunda deprem: {(int)lv.primaryValue} alan hasarı ({lv.secondaryValue:0.0}m)";
            case UpgradeID.Shield:
                string intervalTxt = lv.dashInterval <= 1 ? "Her dash'te" : $"Her {lv.dashInterval} dash'te";
                return $"{intervalTxt} {lv.secondaryValue:0.1} sn mermi silen kalkan";
            case UpgradeID.MaxHealth:
                return $"Maksimum can kapasitesini +{(int)lv.primaryValue} kalıcı artırır";
            case UpgradeID.MoveSpeed:
                return $"Hareket hızını +{lv.primaryValue:0.00} kalıcı artırır";
            case UpgradeID.FireRate:
                return $"Atış hızını +%{Mathf.RoundToInt(lv.primaryValue * 100f)} kalıcı artırır";
            case UpgradeID.DamageIncrease:
                return $"Temel mermi hasarını +{(int)lv.primaryValue} kalıcı artırır";
            case UpgradeID.MultiShot:
                return $"+{(int)lv.primaryValue} ekstra mermi (x{lv.secondaryValue:0.00} mermi hasarı)";
            case UpgradeID.Magnet:
                return $"EXP çekim menzilini +{lv.primaryValue:0.0}m büyütür";
            case UpgradeID.DamageAura:
                return $"Ses dalgası aurası ({(int)lv.primaryValue} hasar, basla genişler)";
            default:
                return data.description;
        }
    }

    public void SinglePlayerSelectBuff(int index)
    {
        if (p1HasChosen) return;

        if (p1Manager != null && index >= 0 && index < p1Choices.Length && p1Choices[index] != null)
        {
            p1Manager.AddOrUpdateUpgrade(p1Choices[index]);
        }

        p1HasChosen = true;
        int chosenSlot = currentReqHasP1 ? 0 : 1;
        if (TeamExperienceManager.Instance != null)
        {
            TeamExperienceManager.Instance.RefreshStackedLevelBadge(chosenSlot);
        }
        LockCardGroupAfterSelection(singleButtonTexts, index, p1EventSystem);
        CheckReady();
    }

    public void SelectP1Buff(int index)
    {
        if (p1HasChosen) return;

        if (p1Manager != null && index >= 0 && index < p1Choices.Length && p1Choices[index] != null)
        {
            p1Manager.AddOrUpdateUpgrade(p1Choices[index]);
        }

        p1HasChosen = true;
        if (TeamExperienceManager.Instance != null)
        {
            TeamExperienceManager.Instance.RefreshStackedLevelBadge(0);
        }
        LockCardGroupAfterSelection(p1ButtonTexts, index, p1EventSystem);
        CheckReady();
    }

    public void SelectP2Buff(int index)
    {
        if (p2HasChosen) return;

        if (p2Manager != null && index >= 0 && index < p2Choices.Length && p2Choices[index] != null)
        {
            p2Manager.AddOrUpdateUpgrade(p2Choices[index]);
        }

        p2HasChosen = true;
        if (TeamExperienceManager.Instance != null)
        {
            TeamExperienceManager.Instance.RefreshStackedLevelBadge(1);
        }
        LockCardGroupAfterSelection(p2ButtonTexts, index, p2EventSystem);
        CheckReady();
    }

    void CheckReady()
    {
        if (!isCoopSelectionActive)
        {
            if (p1HasChosen) ResumeGame();
        }
        else
        {
            if (p1HasChosen && p2HasChosen) ResumeGame();
        }
    }

    void ResumeGame()
    {
        levelUpPanel.SetActive(false);
        isGamePausedForLevelUp = false;
        currentReqHasP1 = false;
        currentReqHasP2 = false;

        // Tüm oyuncuların EventSystem navigasyonlarını ve oyun kontrol haritalarını temizce geri aç
        foreach (var pi in PlayerInput.all)
        {
            if (pi == null) continue;
            if (pi.TryGetComponent<MultiplayerEventSystem>(out MultiplayerEventSystem mes))
            {
                mes.SetSelectedGameObject(null);
                mes.sendNavigationEvents = true;
            }
            pi.SwitchCurrentActionMap("Player");
        }

        if (pendingRequests.Count > 0 && GameManager.Instance != null &&
            GameManager.Instance.currentState == GameManager.GameState.Playing)
        {
            OpenLevelUpForRequest(pendingRequests.Dequeue());
            return;
        }

        if (TeamExperienceManager.Instance != null)
        {
            TeamExperienceManager.Instance.RefreshStackedLevelBadge(0);
            TeamExperienceManager.Instance.RefreshStackedLevelBadge(1);
        }

        Time.timeScale = 1f;

        if (pauseMusicDuringLevelUp && MusicManager.Instance != null)
        {
            MusicManager.Instance.SetLevelUpPause(false);
        }
    }

    void OnDisable()
    {
        if (isGamePausedForLevelUp)
        {
            isGamePausedForLevelUp = false;
            Time.timeScale = 1f;
            if (MusicManager.Instance != null)
            {
                MusicManager.Instance.SetLevelUpPause(false);
            }
        }
    }
}
