using UnityEngine;

public class ExpGem : MonoBehaviour
{
    public int expValue = 1;

    [Header("Mıknatıs Ayarları")]
    [Tooltip("Mıknatıs yeteneği yokken taşın oyuncuya çekileceği minimum mesafe")]
    public float basePickupRadius = 1f;
    public float moveSpeed = 8f;

    private Transform targetPlayer;

    void Update()
    {
        // Hedef oyuncu öldüyse (etiketi Untagged olduysa) hedefi bırak
        if (targetPlayer != null && (!targetPlayer.gameObject.activeInHierarchy || !targetPlayer.CompareTag("Player")))
        {
            targetPlayer = null;
        }

        if (targetPlayer == null)
        {
            FindClosestPlayer();
        }
        else
        {
            transform.position = Vector3.MoveTowards(transform.position, targetPlayer.position, moveSpeed * Time.deltaTime);
        }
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
            }
        }
    }
}