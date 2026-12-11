using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using TMPro;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    public enum GameState { Lobby, Playing, LevelUp, GameOver, Victory }
    public GameState currentState;

    private int alivePlayers = 0;

    [Header("UI Panelleri")]
    public GameObject gameOverUI;

    [Tooltip("GameOver panelindeki 'Yeniden Başlat' butonunun GameObject'ini buraya sürükleyin")]
    public GameObject restartButtonObj;

    [Header("Zafer (Demo Bitiş) UI (Opsiyonel)")]
    [Tooltip("Özel zafer paneli varsa atayın; boş bırakılırsa GameOver paneli 'DEMO TAMAMLANDI' başlığıyla kullanılır")]
    public GameObject victoryUI;
    public GameObject victoryButtonObj;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    void Start()
    {
        if (gameOverUI != null)
        {
            gameOverUI.SetActive(false);
        }

        if (victoryUI != null)
        {
            victoryUI.SetActive(false);
        }

        ArenaHudController.EnsureInstance();
        ChangeState(GameState.Lobby);
    }

    public void ChangeState(GameState newState)
    {
        currentState = newState;

        switch (currentState)
        {
            case GameState.Lobby:
                Time.timeScale = 1f;
                break;

            case GameState.Playing:
                Time.timeScale = 1f;
                if (MusicManager.Instance != null)
                {
                    MusicManager.Instance.SwitchToArenaMusic();
                }
                break;

            case GameState.LevelUp:
                break;

            case GameState.GameOver:
                ShowEndScreen(isVictory: false);
                break;

            case GameState.Victory:
                ShowEndScreen(isVictory: true);
                break;
        }
    }

    private void ShowEndScreen(bool isVictory)
    {
        Time.timeScale = 0f;

        GameObject panelToOpen = (isVictory && victoryUI != null) ? victoryUI : gameOverUI;
        GameObject buttonToFocus = (isVictory && victoryUI != null && victoryButtonObj != null) ? victoryButtonObj : restartButtonObj;

        if (panelToOpen == null)
        {
            panelToOpen = GameObject.Find("GameOverPanel");
        }

        if (panelToOpen != null)
        {
            // Eğer özel bir victoryUI yoksa ve ortak panel kullanılıyorsa başlık metnini duruma göre güncelle
            if (victoryUI == null)
            {
                TMP_Text[] texts = panelToOpen.GetComponentsInChildren<TMP_Text>(true);
                foreach (TMP_Text t in texts)
                {
                    // Buton içindeki yazıyı ("Yeniden Başlat" vb.) değiştirmemek için üzerinde Button olan hiyerarşiyi atla
                    if (t.GetComponentInParent<Button>() != null) continue;
                    t.text = isVictory ? "TEBRIKLER! DEMO TAMAMLANDI." : "OYUN BITTI.";
                    break;
                }
            }

            panelToOpen.SetActive(true);
        }

        // 1. Tüm aktif oyuncuları "UI" kontrol haritasına geçir
        foreach (var playerInput in PlayerInput.all)
        {
            if (playerInput != null)
            {
                playerInput.SwitchCurrentActionMap("UI");
            }
        }

        // 2. Tüm MultiplayerEventSystem'lerin odağını Yeniden Başlat butonuna kilitle
        if (buttonToFocus != null)
        {
            var multiEventSystems = FindObjectsByType<MultiplayerEventSystem>(FindObjectsSortMode.None);
            foreach (var mes in multiEventSystems)
            {
                mes.SetSelectedGameObject(null);
                mes.SetSelectedGameObject(buttonToFocus);
            }

            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
                EventSystem.current.SetSelectedGameObject(buttonToFocus);
            }
        }
    }

    public int GetAlivePlayerCount()
    {
        return alivePlayers;
    }

    public void RegisterPlayer()
    {
        alivePlayers++;
        Debug.Log("Oyuncu kaydedildi. Toplam Canlı Oyuncu: " + alivePlayers);
    }

    public void PlayerRevived()
    {
        alivePlayers++;
        Debug.Log("Takım arkadaşı uyandırıldı! Toplam Canlı Oyuncu: " + alivePlayers);
    }

    public void PlayerDied()
    {
        alivePlayers = Mathf.Max(0, alivePlayers - 1);
        Debug.Log("Bir oyuncu devre dışı kaldı! Kalan canlı oyuncu: " + alivePlayers);

        if (alivePlayers <= 0 && currentState != GameState.Victory)
        {
            Debug.Log("Tüm oyuncular düştü, Game Over tetikleniyor!");
            ChangeState(GameState.GameOver);
        }
        else
        {
            Debug.Log("Hâlâ savaşan oyuncular var (takım arkadaşını kaldırabilir).");
        }
    }

    public void RestartGame()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}