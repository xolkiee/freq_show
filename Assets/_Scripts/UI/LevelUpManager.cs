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

    private bool isCoopSelectionActive = false;
    private bool p1HasChosen = false;
    private bool p2HasChosen = false;

    private UpgradeData[] p1Choices = new UpgradeData[3];
    private UpgradeData[] p2Choices = new UpgradeData[3];

    private PlayerUpgradeManager p1Manager;
    private PlayerUpgradeManager p2Manager;

    private MultiplayerEventSystem p1EventSystem;
    private MultiplayerEventSystem p2EventSystem;

    private PlayerInput p1Input;
    private PlayerInput p2Input;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        if (levelUpPanel != null) levelUpPanel.SetActive(false);
        isGamePausedForLevelUp = false;
    }

    void Update()
    {
        // Panel açık olduğu sürece başka hiçbir scriptin Time.timeScale'i 1 yapmasına izin verme
        if (isGamePausedForLevelUp && Time.timeScale != 0f)
        {
            Time.timeScale = 0f;
        }
    }

    public void ShowDynamicLevelUpScreen(int playerCount)
    {
        if (isGamePausedForLevelUp) return;

        int aliveCount = FindAlivePlayersInOrder();
        Debug.Log($"[LevelUp] Hayatta olan oyuncu sayısı: {aliveCount}");

        if (aliveCount <= 0) return;

        isGamePausedForLevelUp = true;
        Time.timeScale = 0f;
        levelUpPanel.SetActive(true);

        p1HasChosen = false;
        p2HasChosen = false;

        // Dışarıdan gelen playerCount'a değil, SADECE hayatta olan oyuncu sayısına bak
        isCoopSelectionActive = (aliveCount > 1);

        if (!isCoopSelectionActive)
        {
            singlePlayerContainer.SetActive(true);
            coopContainer.SetActive(false);

            if (p1Input != null) p1Input.SwitchCurrentActionMap("UI");

            if (p1Manager != null)
            {
                p1Choices = GetRandomThreeUpgrades(p1Manager);
                DisplayUpgrades(p1Choices, singleButtonTexts);
            }

            if (p1EventSystem != null && firstSingleButton != null)
            {
                // Hayatta kalan P2 bile olsa tekli paneldeki butonları seçebilsin
                p1EventSystem.playerRoot = singlePlayerContainer;
                p1EventSystem.SetSelectedGameObject(null);
                p1EventSystem.SetSelectedGameObject(firstSingleButton);
            }
        }
        else
        {
            singlePlayerContainer.SetActive(false);
            coopContainer.SetActive(true);

            if (p1Input != null) p1Input.SwitchCurrentActionMap("UI");
            if (p2Input != null) p2Input.SwitchCurrentActionMap("UI");

            if (p1Manager != null)
            {
                p1Choices = GetRandomThreeUpgrades(p1Manager);
                DisplayUpgrades(p1Choices, p1ButtonTexts);
            }

            if (p2Manager != null)
            {
                p2Choices = GetRandomThreeUpgrades(p2Manager);
                DisplayUpgrades(p2Choices, p2ButtonTexts);
            }

            if (p1EventSystem != null && firstCoopP1Button != null)
            {
                p1EventSystem.playerRoot = coopContainer;
                p1EventSystem.SetSelectedGameObject(null);
                p1EventSystem.SetSelectedGameObject(firstCoopP1Button);
            }
            if (p2EventSystem != null && firstCoopP2Button != null)
            {
                p2EventSystem.playerRoot = coopContainer;
                p2EventSystem.SetSelectedGameObject(null);
                p2EventSystem.SetSelectedGameObject(firstCoopP2Button);
            }
        }
    }

    // Hayatta olan oyuncuları playerIndex sırasına göre bulur (Biri öldüyse kalan oyuncuyu P1 slotuna alır)
    private int FindAlivePlayersInOrder()
    {
        p1Manager = null;
        p2Manager = null;
        p1EventSystem = null;
        p2EventSystem = null;
        p1Input = null;
        p2Input = null;

        List<PlayerInput> alivePlayers = new List<PlayerInput>();

        foreach (var pi in PlayerInput.all)
        {
            if (pi == null || !pi.gameObject.activeInHierarchy) continue;

            // 1. Kontrol: Ölen oyuncunun etiketi "Untagged" yapıldığı için "Player" değilse atla
            if (!pi.CompareTag("Player")) continue;

            // 2. Kontrol: PlayerHealth üzerindeki isDead bayrağını kontrol et
            PlayerHealth health = pi.GetComponentInChildren<PlayerHealth>();
            if (health != null && health.isDead) continue;

            alivePlayers.Add(pi);
        }

        alivePlayers.Sort((a, b) => a.playerIndex.CompareTo(b.playerIndex));

        if (alivePlayers.Count > 0)
        {
            p1Manager = alivePlayers[0].GetComponent<PlayerUpgradeManager>();
            p1EventSystem = alivePlayers[0].GetComponent<MultiplayerEventSystem>();
            p1Input = alivePlayers[0];
        }

        if (alivePlayers.Count > 1)
        {
            p2Manager = alivePlayers[1].GetComponent<PlayerUpgradeManager>();
            p2EventSystem = alivePlayers[1].GetComponent<MultiplayerEventSystem>();
            p2Input = alivePlayers[1];
        }

        return alivePlayers.Count;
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

    void DisplayUpgrades(UpgradeData[] choices, TMP_Text[] buttonTexts)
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

            if (!hasAnyChoice)
            {
                // Tüm yetenekler son seviyeye ulaştıysa kilitlenmemesi için ilk butonu devam butonu yap
                if (i == 0)
                {
                    buttonTexts[i].text = "<b>MAKSİMUM SEVİYE</b>\n<size=80%>Tüm yetenekler son seviyede (Devam Et)</size>";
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
                buttonTexts[i].text = $"<b>{choices[i].upgradeName}</b>\n<size=80%>{choices[i].description}</size>";
                if (btn != null) btn.interactable = true;
            }
            else
            {
                buttonTexts[i].text = "-";
                if (btn != null) btn.interactable = false;
            }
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
        if (index >= 0 && index < singleButtonTexts.Length && singleButtonTexts[index] != null)
        {
            singleButtonTexts[index].text = "SEÇİLDİ!";
        }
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
        if (index >= 0 && index < p1ButtonTexts.Length && p1ButtonTexts[index] != null)
        {
            p1ButtonTexts[index].text = "HAZIR!";
        }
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
        if (index >= 0 && index < p2ButtonTexts.Length && p2ButtonTexts[index] != null)
        {
            p2ButtonTexts[index].text = "HAZIR!";
        }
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
        Time.timeScale = 1f;

        if (p1EventSystem != null) p1EventSystem.SetSelectedGameObject(null);
        if (p2EventSystem != null) p2EventSystem.SetSelectedGameObject(null);

        if (p1Input != null) p1Input.SwitchCurrentActionMap("Player");
        if (p2Input != null) p2Input.SwitchCurrentActionMap("Player");
    }

    void OnDisable()
    {
        // Sahne değişimi veya obje kapanması durumunda oyunun donuk kalmasını önle
        if (isGamePausedForLevelUp)
        {
            isGamePausedForLevelUp = false;
            Time.timeScale = 1f;
        }
    }
}