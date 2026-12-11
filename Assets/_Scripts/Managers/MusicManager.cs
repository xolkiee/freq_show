using UnityEngine;

public class MusicManager : MonoBehaviour
{
    public static MusicManager Instance;

    [Header("Ses Kaynakları")]
    public AudioSource musicSource; // FFT scriptinin dinleyeceği ana kaynak

    [Header("Müzik Parçaları")]
    public AudioClip lobbyMusic;
    public AudioClip arena1Music;

    [Tooltip("İleride özel Boss müziği eklendiğinde buraya sürükleyin. Boş bırakılırsa Boss savaşında Arena müziği döngüde çalmaya devam eder.")]
    public AudioClip bossMusic;

    public float TrackProgress01 { get; private set; }
    public bool IsWatchingArenaTrack => watchingArenaTrack;
    public bool IsMusicPaused => isMenuPaused || isLevelUpPaused;

    private bool watchingArenaTrack = false;
    private bool arenaSessionStarted = false;
    private bool pendingFinishTrigger = false;
    private bool isMenuPaused = false;
    private bool isLevelUpPaused = false;
    private float highestProgressReached = 0f;

    public float GetRemainingArenaSeconds()
    {
        if (!watchingArenaTrack || musicSource == null || musicSource.clip == null) return 0f;
        return Mathf.Max(0f, musicSource.clip.length * (1f - TrackProgress01));
    }

    public void SetMenuPause(bool paused)
    {
        isMenuPaused = paused;
        RefreshPauseState();
    }

    public void SetLevelUpPause(bool paused)
    {
        isLevelUpPaused = paused;
        RefreshPauseState();
    }

    private void RefreshPauseState()
    {
        if (musicSource == null) return;

        if (IsMusicPaused)
        {
            if (musicSource.isPlaying) musicSource.Pause();
        }
        else
        {
            musicSource.UnPause();
        }
    }

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    void Start()
    {
        // Lobi müziği döngüde (loop) çalar
        PlayMusic(lobbyMusic, true);
    }

    void Update()
    {
        if (IsMusicPaused || !watchingArenaTrack || musicSource == null || musicSource.clip == null)
            return;

        if (musicSource.isPlaying && musicSource.clip.samples > 0)
        {
            TrackProgress01 = Mathf.Clamp01((float)musicSource.timeSamples / musicSource.clip.samples);
            if (TrackProgress01 > highestProgressReached)
            {
                highestProgressReached = TrackProgress01;
            }

            GameEvents.TriggerArenaTrackProgress(TrackProgress01);

            if (musicSource.timeSamples >= musicSource.clip.samples - 1024)
            {
                pendingFinishTrigger = true;
            }
        }
        else if (!AudioListener.pause && highestProgressReached >= 0.97f)
        {
            // Şarkı sonuna ulaşıp doğal olarak durdu (Alt-Tab duraklamalarını yanlış tetiklemez)
            pendingFinishTrigger = true;
        }

        // Eğer oyuncu tam şarkı bittiğinde LevelUp ekranındaysa (Time.timeScale == 0), seçim bitip oyuna dönülünce Boss'u başlat
        if (pendingFinishTrigger && Time.timeScale > 0f &&
            GameManager.Instance != null && GameManager.Instance.currentState == GameManager.GameState.Playing)
        {
            watchingArenaTrack = false;
            pendingFinishTrigger = false;
            TrackProgress01 = 1f;
            GameEvents.TriggerArenaTrackProgress(1f);

            Debug.Log(">>> Arena müziği tamamlandı! Boss savaşına geçiliyor...");
            GameEvents.TriggerArenaTrackFinished();
        }
    }

    public void PlayMusic(AudioClip newClip, bool shouldLoop = true)
    {
        if (musicSource == null || newClip == null) return;

        musicSource.loop = shouldLoop;

        if (musicSource.clip == newClip && musicSource.isPlaying)
            return;

        musicSource.Stop();
        musicSource.clip = newClip;
        musicSource.time = 0f;
        musicSource.Play();
    }

    public void SwitchToArenaMusic()
    {
        // Oyun içi başka bir state dönüşünde (ör. LevelUp sonrası) Arena şarkısını baştan başlatma
        if (arenaSessionStarted) return;
        arenaSessionStarted = true;

        if (arena1Music == null) return;

        highestProgressReached = 0f;
        TrackProgress01 = 0f;
        pendingFinishTrigger = false;
        watchingArenaTrack = true;

        // Arena şarkısı bitince Boss çıkacağı için Loop kapalı çalar
        musicSource.Stop();
        musicSource.clip = arena1Music;
        musicSource.loop = false;
        musicSource.time = 0f;
        musicSource.Play();
    }

    public void SwitchToBossMusic()
    {
        watchingArenaTrack = false;
        pendingFinishTrigger = false;

        // Özel Boss müziği varsa onu çal; henüz yoksa FFT sistemlerinin ve atmosferin kesilmemesi için Arena müziğini döngüde devam ettir
        AudioClip targetClip = (bossMusic != null) ? bossMusic : arena1Music;
        if (targetClip == null || musicSource == null) return;

        musicSource.loop = true;
        if (musicSource.clip != targetClip || !musicSource.isPlaying)
        {
            musicSource.Stop();
            musicSource.clip = targetClip;
            musicSource.time = 0f;
            musicSource.Play();
        }
    }
}