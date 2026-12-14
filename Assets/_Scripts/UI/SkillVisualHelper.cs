using UnityEngine;

/// <summary>
/// Yetenek slotları ve Duraklatma (Pause) menüsü için her UpgradeID'ye özel renk,
/// kısa rozet kodu ve detaylı seviye açıklaması üreten yardımcı sınıf.
/// </summary>
public static class SkillVisualHelper
{
    public static Color GetAccentColor(UpgradeID id)
    {
        switch (id)
        {
            case UpgradeID.PiercingBullet: return new Color(0.24f, 0.78f, 1.00f, 1f);
            case UpgradeID.RicochetBullet: return new Color(0.20f, 0.92f, 0.78f, 1f);
            case UpgradeID.FireDash:       return new Color(1.00f, 0.44f, 0.16f, 1f);
            case UpgradeID.DashKnives:     return new Color(0.82f, 0.88f, 0.96f, 1f);
            case UpgradeID.LightningArc:   return new Color(1.00f, 0.88f, 0.22f, 1f);

            case UpgradeID.Shrapnel:       return new Color(1.00f, 0.62f, 0.20f, 1f);
            case UpgradeID.Cannonball:     return new Color(0.95f, 0.32f, 0.28f, 1f);
            case UpgradeID.MagmaPool:      return new Color(1.00f, 0.34f, 0.12f, 1f);
            case UpgradeID.GroundSmash:    return new Color(0.82f, 0.56f, 0.28f, 1f);
            case UpgradeID.Shield:         return new Color(0.28f, 0.72f, 1.00f, 1f);

            case UpgradeID.MaxHealth:      return new Color(0.22f, 0.88f, 0.44f, 1f);
            case UpgradeID.MoveSpeed:      return new Color(0.32f, 0.92f, 0.88f, 1f);
            case UpgradeID.FireRate:       return new Color(1.00f, 0.74f, 0.20f, 1f);
            case UpgradeID.DamageIncrease: return new Color(1.00f, 0.26f, 0.36f, 1f);

            case UpgradeID.MultiShot:      return new Color(0.76f, 0.44f, 1.00f, 1f);
            case UpgradeID.Magnet:         return new Color(0.96f, 0.36f, 0.82f, 1f);
            case UpgradeID.DamageAura:     return new Color(0.92f, 0.28f, 0.62f, 1f);
            default:                       return new Color(0.65f, 0.75f, 0.90f, 1f);
        }
    }

    public static string GetShortBadgeCode(UpgradeID id)
    {
        switch (id)
        {
            case UpgradeID.PiercingBullet: return "DEL";
            case UpgradeID.RicochetBullet: return "SEK";
            case UpgradeID.FireDash:       return "ALV";
            case UpgradeID.DashKnives:     return "BÇK";
            case UpgradeID.LightningArc:   return "ŞİM";

            case UpgradeID.Shrapnel:       return "ŞRP";
            case UpgradeID.Cannonball:     return "GÜL";
            case UpgradeID.MagmaPool:      return "LAV";
            case UpgradeID.GroundSmash:    return "DPR";
            case UpgradeID.Shield:         return "KLK";

            case UpgradeID.MaxHealth:      return "CAN";
            case UpgradeID.MoveSpeed:      return "HIZ";
            case UpgradeID.FireRate:       return "ATŞ";
            case UpgradeID.DamageIncrease: return "HSR";

            case UpgradeID.MultiShot:      return "ÇOK";
            case UpgradeID.Magnet:         return "MIK";
            case UpgradeID.DamageAura:     return "AUR";
            default:                       return "SKL";
        }
    }

    public static string GetCurrentStatsSummary(UpgradeData data, int currentLevel)
    {
        if (data == null) return string.Empty;
        UpgradeLevelData lvl = data.GetLevelData(currentLevel);
        if (lvl == null) return string.Empty;

        switch (data.id)
        {
            case UpgradeID.PiercingBullet:
                return $"Mermiler {Mathf.RoundToInt(lvl.primaryValue)} düşmanı delip geçer.";
            case UpgradeID.RicochetBullet:
                return $"Mermiler yakındaki {Mathf.RoundToInt(lvl.primaryValue)} düşmana seker.";
            case UpgradeID.FireDash:
                return $"Her {Mathf.Max(1, lvl.dashInterval)} dash'te {Mathf.RoundToInt(lvl.primaryValue)} hasarlı alev izi bırakır ({lvl.secondaryValue:0.0} sn).";
            case UpgradeID.DashKnives:
                return $"Her {Mathf.Max(1, lvl.dashInterval)} dash'te çevreye {lvl.extraCount} bıçak fırlatır ({Mathf.RoundToInt(lvl.primaryValue)} hasar).";
            case UpgradeID.LightningArc:
                return $"Vuruşlarda {lvl.extraCount} ek hedefe sıçrayan {Mathf.RoundToInt(lvl.primaryValue)} hasarlı şimşek zinciri.";
            case UpgradeID.MultiShot:
                int pct = Mathf.RoundToInt(lvl.secondaryValue * 100f);
                return $"Tek atışta +{Mathf.RoundToInt(lvl.primaryValue)} ekstra mermi (mermi başı %{pct} hasar).";

            case UpgradeID.Shrapnel:
                return $"Mermi çarpınca {lvl.extraCount} şarapnel parçasına ayrılır ({Mathf.RoundToInt(lvl.primaryValue)} hasar).";
            case UpgradeID.Cannonball:
                return $"Mermilere +{Mathf.RoundToInt(lvl.primaryValue)} gülle hasarı ve {lvl.knockbackForce:0.0} itme gücü ekler.";
            case UpgradeID.MagmaPool:
                return $"Çarpma noktasında {lvl.secondaryValue:0.0} sn boyunca {Mathf.RoundToInt(lvl.primaryValue)} hasar/tik vuran lav havuzu.";
            case UpgradeID.GroundSmash:
                return $"Her {Mathf.Max(1, lvl.dashInterval)} dash sonunda {lvl.secondaryValue:0.0}m alanda {Mathf.RoundToInt(lvl.primaryValue)} deprem hasarı.";
            case UpgradeID.Shield:
                return $"Her {Mathf.Max(1, lvl.dashInterval)} dash'te {lvl.secondaryValue:0.0} sn boyunca düşman ve Boss mermilerini silen kalkan.";
            case UpgradeID.DamageAura:
                return $"{lvl.secondaryValue:0.0}m yarıçapta {Mathf.RoundToInt(lvl.primaryValue)} alan hasarı (Sub-Bass ile +%25 genişler).";

            case UpgradeID.MoveSpeed:
                return $"Hareket hızı bonusu (son seviye katkısı: +{lvl.primaryValue:0.00}).";
            case UpgradeID.FireRate:
                return $"Atış hızı bonusu (son seviye katkısı: +%{Mathf.RoundToInt(lvl.primaryValue * 100f)} daha seri ateş).";
            case UpgradeID.MaxHealth:
                return $"Maksimum can artışı (son seviye katkısı: +{Mathf.RoundToInt(lvl.primaryValue)} Maks Can).";
            case UpgradeID.DamageIncrease:
                return $"Temel silah hasarı artışı (son seviye katkısı: +{Mathf.RoundToInt(lvl.primaryValue)} Hasar).";
            case UpgradeID.Magnet:
                return $"EXP taşlarını çekme menzili +{lvl.primaryValue:0.0}m genişler.";
            default:
                return string.Empty;
        }
    }
}
