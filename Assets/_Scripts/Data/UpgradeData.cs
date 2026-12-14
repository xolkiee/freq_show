using UnityEngine;

public enum UpgradeGroup { Bullet1, Bullet2, Dash, Passive, Other }

public enum UpgradeID
{
    // Hızlı Karakter (Agile)
    PiercingBullet, RicochetBullet, FireDash, DashKnives, LightningArc,

    // Güçlü Karakter (Heavy)   
    Shrapnel, Cannonball, MagmaPool, GroundSmash, Shield,

    // Ortak (Shared)
    MaxHealth, MoveSpeed, FireRate, DamageIncrease,

    // Yeni Eklenenler
    MultiShot, Magnet, DamageAura
}

[System.Serializable]
public class UpgradeLevelData
{
    [Tooltip("Ana Değer: Hasar, Can, Hız, Mermi/Delme/Sekme Adedi vb.")]
    public float primaryValue;

    [Tooltip("İkincil Değer: Süre (sn), Etki Yarıçapı veya Hasar Oranı (0.5 = %50)")]
    public float secondaryValue;

    [Tooltip("Ekstra Adet: Şimşek sıçrama hedefi, Şarapnel veya Bıçak sayısı")]
    public int extraCount;

    [Tooltip("Dash Tetikleme Aralığı: Kaç dash'te bir çalışacağı (1 = her dash, 3 = 3 dash'te bir)")]
    public int dashInterval = 1;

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
    [Tooltip("İsteğe bağlı özel yetenek ikonu. Boş bırakılırsa HUD'da yeteneğe özel renkli rozet gösterilir.")]
    public Sprite icon;

    public UpgradeGroup group;
    public UpgradeID id;

    [Header("Çakışan / Kilitlenen Yetenekler")]
    public UpgradeData[] mutuallyExclusiveWith;

    [Header("Seviye Bazlı Değerler (Liste uzunluğu = Max Level)")]
    public UpgradeLevelData[] levels;

    public int maxLevel => levels != null ? levels.Length : 0;

    public UpgradeLevelData GetLevelData(int level)
    {
        if (levels == null || levels.Length == 0) return null;
        int index = Mathf.Clamp(level - 1, 0, levels.Length - 1);
        return levels[index];
    }
}