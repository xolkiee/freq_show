using System;

public static class GameEvents
{
    // --- KİMLİKLENDİRİLMİŞ (CO-OP) CAN VE HASAR KANALLARI ---
    public static event Action<int, int> OnPlayerDamaged;
    public static void TriggerPlayerDamaged(int playerIndex, int damageAmount)
    {
        OnPlayerDamaged?.Invoke(playerIndex, damageAmount);
    }

    public static event Action<int> OnPlayerDied;
    public static void TriggerPlayerDied(int playerIndex)
    {
        OnPlayerDied?.Invoke(playerIndex);
    }

    public static event Action<int> OnPlayerDowned;
    public static void TriggerPlayerDowned(int playerIndex)
    {
        OnPlayerDowned?.Invoke(playerIndex);
    }

    public static event Action<int> OnPlayerRevived;
    public static void TriggerPlayerRevived(int playerIndex)
    {
        OnPlayerRevived?.Invoke(playerIndex);
    }

    public static event Action<int, int, int> OnHealthChanged;
    public static void TriggerHealthChanged(int playerIndex, int currentHealth, int maxHealth)
    {
        OnHealthChanged?.Invoke(playerIndex, currentHealth, maxHealth);
    }

    public static event Action<int> OnPlayerUpgradesChanged;
    public static void TriggerPlayerUpgradesChanged(int playerIndex)
    {
        OnPlayerUpgradesChanged?.Invoke(playerIndex);
    }

    // --- MÜZİK, RİTİM VE ARENA İLERLEME KANALLARI ---
    public static event Action OnKickHit;
    public static void TriggerKickHit() => OnKickHit?.Invoke();

    // Snare / Mid Frekans Kanalı (250Hz - 2200Hz): Default ve Pulse/Turret düşmanların doğma ve senkron ateş kanalı
    public static int GlobalSnareMidBeatCount { get; private set; } = 0;
    public static event Action OnSnareMidHit;
    public static event Action<int> OnSnareMidBeat;
    public static void ResetSnareMidBeatCount()
    {
        GlobalSnareMidBeatCount = 0;
    }
    public static void TriggerSnareMidHit()
    {
        GlobalSnareMidBeatCount++;
        OnSnareMidHit?.Invoke();
        OnSnareMidBeat?.Invoke(GlobalSnareMidBeatCount);
    }

    public static event Action OnHiHatHit;
    public static void TriggerHiHatHit() => OnHiHatHit?.Invoke();

    public static event Action<float> OnSubIntensity;
    public static void TriggerSubIntensity(float intensity) => OnSubIntensity?.Invoke(intensity);

    // 3 Ana Frekans Bandının Canlı Normalize Yoğunluğu (0.0 -> 1.0: Bass, Mid/Snare, Treble/Hi-Hat)
    public static event Action<float, float, float> OnBandActivity;
    public static void TriggerBandActivity(float bass01, float mid01, float treble01)
    {
        OnBandActivity?.Invoke(bass01, mid01, treble01);
    }

    // Arena şarkısının ilerleme oranı (0.0 -> 1.0)
    public static event Action<float> OnArenaTrackProgress;
    public static void TriggerArenaTrackProgress(float progress01) => OnArenaTrackProgress?.Invoke(progress01);

    // Arena şarkısı tamamlandığında (Boss savaşına geçiş tetikleyicisi)
    public static event Action OnArenaTrackFinished;
    public static void TriggerArenaTrackFinished() => OnArenaTrackFinished?.Invoke();
}