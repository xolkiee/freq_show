using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public class CharacterSelectManager : MonoBehaviour
{
    [Header("Karakter Prefablar�")]
    public GameObject heavyPrefab;
    public GameObject agilePrefab;

    [Header("Lobide Bekleyen �nizleme Objeleri")]
    public GameObject heavyPreviewObj;
    public GameObject agilePreviewObj;

    [Header("�nizleme Renkleri")]
    public Color defaultColor = new Color(0.45f, 0.45f, 0.45f, 1f); // Kimse se�miyorken soluk
    public Color player1HoverColor = Color.cyan;                     // �lk basan (P1)
    public Color player2HoverColor = Color.yellow;                   // �kinci basan (P2)
    public Color bothHoverColor = Color.white;                       // �kisi de ayn� karakterdeyken

    [Header("UI ve Y�netim")]
    public GameObject selectionUI;
    private PlayerInputManager inputManager;
    public int currentPlayers = 0;
    public bool HasPendingSelectingPlayer => deviceHoverIndex != null && deviceHoverIndex.Count > 0;
    private bool isGameStarted = false;

    // Index 0: Heavy, Index 1: Agile
    private GameObject[] selectablePrefabs;
    private GameObject[] previewObjects;
    private SpriteRenderer[] previewRenderers;
    private bool[] isCharacterTaken = new bool[2];

    private Dictionary<InputDevice, int> deviceHoverIndex = new Dictionary<InputDevice, int>();
    private Dictionary<InputDevice, int> devicePlayerSlot = new Dictionary<InputDevice, int>(); // 0 = P1, 1 = P2
    private int nextSlotIndex = 0;

    void Start()
    {
        inputManager = GetComponent<PlayerInputManager>();
        Time.timeScale = 1f;

        selectablePrefabs = new GameObject[] { heavyPrefab, agilePrefab };
        previewObjects = new GameObject[] { heavyPreviewObj, agilePreviewObj };
        previewRenderers = new SpriteRenderer[]
        {
            heavyPreviewObj != null ? heavyPreviewObj.GetComponentInChildren<SpriteRenderer>() : null,
            agilePreviewObj != null ? agilePreviewObj.GetComponentInChildren<SpriteRenderer>() : null
        };

        UpdatePreviewVisuals();
    }

    void Update()
    {
        if (isGameStarted || currentPlayers >= 2) return;

        // --- KLAVYE KONTROLLER� ---
        if (Keyboard.current != null)
        {
            HandleDeviceInput(
                Keyboard.current,
                Keyboard.current.digit1Key,
                Keyboard.current.digit2Key,
                Keyboard.current.enterKey,
                "KeyboardMouse"
            );
        }

        // --- GAMEPAD KONTROLLER� ---
        foreach (var gamepad in Gamepad.all)
        {
            HandleDeviceInput(
                gamepad,
                gamepad.dpad.left,
                gamepad.dpad.right,
                gamepad.buttonSouth,
                "Gamepad"
            );
        }
    }

    private void HandleDeviceInput(
        InputDevice device,
        UnityEngine.InputSystem.Controls.ButtonControl selectHeavyBtn,
        UnityEngine.InputSystem.Controls.ButtonControl selectAgileBtn,
        UnityEngine.InputSystem.Controls.ButtonControl readyBtn,
        string scheme)
    {
        if (IsDeviceAlreadySpawned(device)) return;

        // Cihaz ilk defa bir tu�a bast���nda s�raya g�re P1 (0) veya P2 (1) olarak kaydet
        if (!deviceHoverIndex.ContainsKey(device))
        {
            if (selectHeavyBtn.wasPressedThisFrame || selectAgileBtn.wasPressedThisFrame || readyBtn.wasPressedThisFrame)
            {
                if (nextSlotIndex >= 2) return; // En fazla 2 oyuncu

                devicePlayerSlot[device] = nextSlotIndex;
                nextSlotIndex++;

                int firstFree = !isCharacterTaken[0] ? 0 : 1;
                deviceHoverIndex[device] = firstFree;
                UpdatePreviewVisuals();
            }
            else
            {
                return;
            }
        }

        bool visualChanged = false;

        if (selectHeavyBtn.wasPressedThisFrame && !isCharacterTaken[0])
        {
            deviceHoverIndex[device] = 0;
            visualChanged = true;
        }
        else if (selectAgileBtn.wasPressedThisFrame && !isCharacterTaken[1])
        {
            deviceHoverIndex[device] = 1;
            visualChanged = true;
        }

        if (readyBtn.wasPressedThisFrame)
        {
            int selectedIndex = deviceHoverIndex[device];

            if (!isCharacterTaken[selectedIndex])
            {
                isCharacterTaken[selectedIndex] = true;
                deviceHoverIndex.Remove(device);

                Vector3 spawnPos = previewObjects[selectedIndex] != null
                    ? previewObjects[selectedIndex].transform.position
                    : transform.position;

                if (previewObjects[selectedIndex] != null)
                {
                    previewObjects[selectedIndex].SetActive(false);
                }

                SpawnPlayer(selectablePrefabs[selectedIndex], scheme, device, spawnPos);

                // Di�er bekleyen oyuncu ayn� karakterdeyse otomatik bo�ta olana kayd�r
                int remainingIndex = 1 - selectedIndex;
                List<InputDevice> waitingDevices = new List<InputDevice>(deviceHoverIndex.Keys);
                foreach (var d in waitingDevices)
                {
                    if (deviceHoverIndex[d] == selectedIndex)
                    {
                        deviceHoverIndex[d] = remainingIndex;
                    }
                }

                visualChanged = true;
            }
        }

        if (visualChanged)
        {
            UpdatePreviewVisuals();
        }
    }

    private void UpdatePreviewVisuals()
    {
        for (int i = 0; i < 2; i++)
        {
            if (previewRenderers[i] == null || isCharacterTaken[i]) continue;

            bool hoveredByP1 = false;
            bool hoveredByP2 = false;

            foreach (var kvp in deviceHoverIndex)
            {
                if (kvp.Value == i && devicePlayerSlot.TryGetValue(kvp.Key, out int slot))
                {
                    if (slot == 0) hoveredByP1 = true;
                    else if (slot == 1) hoveredByP2 = true;
                }
            }

            if (hoveredByP1 && hoveredByP2)
                previewRenderers[i].color = bothHoverColor;
            else if (hoveredByP1)
                previewRenderers[i].color = player1HoverColor;
            else if (hoveredByP2)
                previewRenderers[i].color = player2HoverColor;
            else
                previewRenderers[i].color = defaultColor;
        }
    }

    private bool IsDeviceAlreadySpawned(InputDevice device)
    {
        foreach (var player in PlayerInput.all)
        {
            foreach (var d in player.devices)
            {
                if (d == device) return true;
            }
        }
        return false;
    }

    void SpawnPlayer(GameObject prefabToSpawn, string scheme, InputDevice device, Vector3 spawnPosition)
    {
        inputManager.playerPrefab = prefabToSpawn;
        PlayerInput newPlayer = inputManager.JoinPlayer(-1, -1, scheme, device);

        if (newPlayer != null)
        {
            newPlayer.transform.position = spawnPosition;

            var uiModule = newPlayer.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            if (uiModule != null)
            {
                uiModule.actionsAsset = newPlayer.actions;
            }
        }

        currentPlayers++;
        GameManager.Instance.RegisterPlayer();
    }

    public void LockLobbyAndStart()
    {
        isGameStarted = true;
        if (selectionUI != null) selectionUI.SetActive(false);

        for (int i = 0; i < previewObjects.Length; i++)
        {
            if (previewObjects[i] != null) previewObjects[i].SetActive(false);
        }
    }
}