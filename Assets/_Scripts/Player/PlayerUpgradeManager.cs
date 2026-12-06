using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class ActiveUpgrade
{
    public UpgradeData data;
    public int currentLevel;

    public UpgradeLevelData GetCurrentLevelData()
    {
        return data != null ? data.GetLevelData(currentLevel) : null;
    }

    public float GetCurrentValue()
    {
        UpgradeLevelData levelData = GetCurrentLevelData();
        return levelData != null ? levelData.primaryValue : 0f;
    }
}

public class PlayerUpgradeManager : MonoBehaviour
{
    [Header("Slot Ayarları")]
    public int maxSkillSlots = 6;

    [Header("Karaktere Özel Yetenek Havuzu")]
    public List<UpgradeData> availableUpgrades = new List<UpgradeData>();

    [Header("Aktif Yetenekler (Vampire Survivors Slotları)")]
    public List<ActiveUpgrade> activeUpgrades = new List<ActiveUpgrade>();

    public void AddOrUpdateUpgrade(UpgradeData newUpgrade)
    {
        if (newUpgrade == null) return;

        // 1. Oyuncuda bu yetenek zaten var mı? Varsa seviyesini artır
        ActiveUpgrade existing = activeUpgrades.Find(u => u.data.id == newUpgrade.id);
        if (existing != null)
        {
            if (existing.currentLevel < newUpgrade.maxLevel)
            {
                existing.currentLevel++;
                ApplyPassiveStatBuff(newUpgrade, existing.currentLevel);
                Debug.Log($"{newUpgrade.upgradeName} Seviye Atladı! (Lv. {existing.currentLevel})");
            }
            return;
        }

        // 2. Yeni yetenek ekle (Slot doluysa veya kilitliyse ekleme)
        if (!CanSelectUpgrade(newUpgrade)) return;

        ActiveUpgrade added = new ActiveUpgrade { data = newUpgrade, currentLevel = 1 };
        activeUpgrades.Add(added);
        ApplyPassiveStatBuff(newUpgrade, 1);
        Debug.Log($"Yeni Yetenek Alındı: {newUpgrade.upgradeName} ({activeUpgrades.Count}/{maxSkillSlots} Slot)");
    }

    public bool CanSelectUpgrade(UpgradeData candidate)
    {
        if (candidate == null || candidate.maxLevel <= 0) return false;

        ActiveUpgrade existing = activeUpgrades.Find(u => u.data.id == candidate.id);
        if (existing != null)
        {
            return existing.currentLevel < candidate.maxLevel;
        }

        if (activeUpgrades.Count >= maxSkillSlots)
        {
            return false;
        }

        foreach (ActiveUpgrade owned in activeUpgrades)
        {
            if (IsMutuallyExclusive(owned.data, candidate))
            {
                return false;
            }
        }

        return true;
    }

    private bool IsMutuallyExclusive(UpgradeData a, UpgradeData b)
    {
        if (a.mutuallyExclusiveWith != null)
        {
            foreach (var locked in a.mutuallyExclusiveWith)
            {
                if (locked != null && locked.id == b.id) return true;
            }
        }

        if (b.mutuallyExclusiveWith != null)
        {
            foreach (var locked in b.mutuallyExclusiveWith)
            {
                if (locked != null && locked.id == a.id) return true;
            }
        }

        return false;
    }

    private void ApplyPassiveStatBuff(UpgradeData upgrade, int newLevel)
    {
        UpgradeLevelData levelData = upgrade.GetLevelData(newLevel);
        if (levelData == null) return;

        float val = levelData.primaryValue;

        switch (upgrade.id)
        {
            case UpgradeID.MoveSpeed:
                PlayerController controller = GetComponent<PlayerController>();
                if (controller != null)
                {
                    controller.moveSpeed += val;
                    Debug.Log($"Hareket hızı arttı! Yeni Hız: {controller.moveSpeed}");
                }
                break;

            case UpgradeID.FireRate:
                PlayerShooting shooting = GetComponent<PlayerShooting>();
                if (shooting != null)
                {
                    // Yüzdelik hızlanma (Örn: 0.12 = %12 daha seri ateş)
                    shooting.fireRate *= (1f - val);
                    if (shooting.fireRate < 0.05f) shooting.fireRate = 0.05f;
                    Debug.Log($"Atış hızı arttı! Yeni FireRate: {shooting.fireRate:F3}");
                }
                break;

            case UpgradeID.MaxHealth:
                PlayerHealth health = GetComponent<PlayerHealth>();
                if (health != null)
                {
                    health.maxHealth += (int)val;
                    health.currentHealth += (int)val;
                    GameEvents.TriggerHealthChanged(health.myPlayerIndex, health.currentHealth, health.maxHealth);
                    Debug.Log($"Maksimum Can Arttı! Yeni Max: {health.maxHealth}");
                }
                break;

            case UpgradeID.DamageIncrease:
                PlayerShooting shootingDamage = GetComponent<PlayerShooting>();
                if (shootingDamage != null)
                {
                    shootingDamage.extraDamage += (int)val;
                    Debug.Log($"Hasar Arttı! Ek Hasar: +{shootingDamage.extraDamage}");
                }
                break;

            case UpgradeID.BulletSize:
                PlayerShooting shootingSize = GetComponent<PlayerShooting>();
                if (shootingSize != null)
                {
                    shootingSize.bulletSizeMultiplier += val;
                    Debug.Log($"Mermi Boyutu Arttı! Yeni Çarpan: {shootingSize.bulletSizeMultiplier:F2}");
                }
                break;
        }
    }

    // Bir yeteneğin o anki seviyesine ait TÜM değerlerini (hasar, boyut, süre, itme vb.) döner
    public UpgradeLevelData GetUpgradeLevelData(UpgradeID id)
    {
        ActiveUpgrade upgrade = activeUpgrades.Find(u => u.data.id == id);
        return upgrade != null ? upgrade.GetCurrentLevelData() : null;
    }

    // Sadece ana değeri (primaryValue) hızlıca okumak için
    public float GetUpgradeValue(UpgradeID id)
    {
        ActiveUpgrade upgrade = activeUpgrades.Find(u => u.data.id == id);
        return upgrade != null ? upgrade.GetCurrentValue() : 0f;
    }

    public int GetUpgradeLevel(UpgradeID id)
    {
        ActiveUpgrade upgrade = activeUpgrades.Find(u => u.data.id == id);
        return upgrade != null ? upgrade.currentLevel : 0;
    }
}