using UnityEngine;

public enum UpgradeGroup { Bullet1, Bullet2, Dash, Passive, Other }

public enum UpgradeID
{
    // Hızlı Karakter (Agile)
    PiercingBullet, RicochetBullet, FireDash, CuttingWind, MoveSpeed, FireRate, LightningArc, ToxicCloud,

    // Güçlü Karakter (Heavy)
    Shrapnel, Cannonball, MagmaPool, SeismicShock, GroundSmash, Shield, BulletSize, DamageIncrease,

    // Ortak (Shared)
    MaxHealth,

    // Yeni Eklenenler
    MultiShot
}

[System.Serializable]
public class UpgradeLevelData
{
    [Tooltip("Ana Değer: Hasar, Can, Hız, Mermi/Delme/Sekme Adedi, Boyut Artışı vb.")]
    public float primaryValue;

    [Tooltip("İkincil Değer: Süre (sn), Etki Yarıçapı veya Hasar Oranı (0.5 = %50)")]
    public float secondaryValue;

    [Tooltip("Ekstra Adet: Şimşek sıçrama hedefi veya Şarapnel parça sayısı gibi")]
    public int extraCount;

    [Tooltip("Boyut Çarpanı (1 = normal, 1.25 = %25 büyük, 0.5 = yarı boyut)")]
    public float sizeMultiplier = 1f;

    [Tooltip("Hız Çarpanı (1 = normal, 0.75 = %25 yavaş, 1.2 = %20 hızlı)")]
    public float speedMultiplier = 1f;

    [Tooltip("İtme / Savurma Gücü (Cannonball, GroundSmash, Shield)")]
    public float knockbackForce;
}

[CreateAssetMenu(fileName = "Yeni Yetenek", menuName = "Oyun/Yetenek")]
public class UpgradeData : ScriptableObject
{
    [Header("Temel Bilgiler")]
    public string upgradeName;
    [TextArea] public string description;

    public UpgradeGroup group;
    public UpgradeID id;

    [Header("Çakışan / Kilitlenen Yetenekler")]
    public UpgradeData[] mutuallyExclusiveWith;

    [Header("Seviye Bazlı Değerler (Liste uzunluğu = Max Level)")]
    public UpgradeLevelData[] levels;

    public int maxLevel => levels != null ? levels.Length : 0;

    // 1'den başlayan seviye numarasına göre o seviyenin tüm verilerini döner
    public UpgradeLevelData GetLevelData(int level)
    {
        if (levels == null || levels.Length == 0) return null;
        int index = Mathf.Clamp(level - 1, 0, levels.Length - 1);
        return levels[index];
    }
}