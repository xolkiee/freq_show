using System.Collections.Generic;
using UnityEngine;

public class ExpGem : MonoBehaviour
{
    private static readonly List<ExpGem> activeGems = new List<ExpGem>();

    public int expValue = 1;

    [Header("Mıknatıs Ayarları")]
    [Tooltip("Mıknatıs yeteneği yokken taşın oyuncuya çekileceği minimum mesafe")]
    public float basePickupRadius = 1f;
    public float moveSpeed = 8f;

    private Transform targetPlayer;
    private bool isGloballyMagnetized = false;
    private float currentMoveSpeed;

    void OnEnable()
    {
        currentMoveSpeed = moveSpeed;
        if (!activeGems.Contains(this))
        {
            activeGems.Add(this);
        }
    }

    void OnDisable()
    {
        activeGems.Remove(this);
    }

    /// <summary>
    /// Oyun alanındaki tüm aktif EXP taşlarını belirtilen oyuncuya yüksek hızla çeker (Magnet Collectible).
    /// </summary>
    public static int PullAllGemsTo(Transform target, float pullSpeed = 22f)
    {
        if (target == null) return 0;

        int pulledCount = 0;
        for (int i = activeGems.Count - 1; i >= 0; i--)
        {
            ExpGem gem = activeGems[i];
            if (gem == null)
            {
                activeGems.RemoveAt(i);
                continue;
            }

            gem.ForceMagnetPull(target, pullSpeed);
            pulledCount++;
        }

        return pulledCount;
    }

    public void ForceMagnetPull(Transform target, float pullSpeed)
    {
        if (target == null) return;
        targetPlayer = target;
        isGloballyMagnetized = true;
        currentMoveSpeed = Mathf.Max(moveSpeed, pullSpeed);
    }

    void Update()
    {
        // Hedef oyuncu öldüyse / bayıldıysa (etiketi Untagged olduysa) hedefi bırak veya hayattaki diğer oyuncuya yönel
        if (targetPlayer != null && (!targetPlayer.gameObject.activeInHierarchy || !targetPlayer.CompareTag("Player")))
        {
            targetPlayer = null;
            if (isGloballyMagnetized)
            {
                targetPlayer = FindAnyAlivePlayer();
                if (targetPlayer == null)
                {
                    isGloballyMagnetized = false;
                    currentMoveSpeed = moveSpeed;
                }
            }
        }

        if (targetPlayer == null)
        {
            FindClosestPlayer();
        }
        else
        {
            transform.position = Vector3.MoveTowards(transform.position, targetPlayer.position, currentMoveSpeed * Time.deltaTime);
        }
    }

    private Transform FindAnyAlivePlayer()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        Transform closest = null;
        float closestDist = Mathf.Infinity;

        foreach (GameObject p in players)
        {
            if (p == null || !p.activeInHierarchy) continue;
            float dist = Vector2.Distance(transform.position, p.transform.position);
            if (dist < closestDist)
            {
                closestDist = dist;
                closest = p.transform;
            }
        }

        return closest;
    }

    void FindClosestPlayer()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        float closestDistance = Mathf.Infinity;

        foreach (GameObject player in players)
        {
            if (player == null) continue;

            float bonusRadius = 0f;
            PlayerUpgradeManager upgradeManager = player.GetComponent<PlayerUpgradeManager>();
            if (upgradeManager != null)
            {
                bonusRadius = upgradeManager.GetUpgradeValue(UpgradeID.Magnet);
            }

            float totalRadius = basePickupRadius + bonusRadius;
            float distance = Vector2.Distance(transform.position, player.transform.position);

            if (distance <= totalRadius && distance < closestDistance)
            {
                closestDistance = distance;
                targetPlayer = player.transform;
                currentMoveSpeed = moveSpeed;
            }
        }
    }
}