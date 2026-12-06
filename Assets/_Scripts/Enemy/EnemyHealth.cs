using UnityEngine;

public class EnemyHealth : MonoBehaviour
{
    [Header("Can Ayarları")]
    public int maxHealth = 3;
    private int currentHealth;

    [Header("EXP Düşürme Ayarları")]
    [Tooltip("Bu düşmana özel hazırlanan EXP taşı prefab'ını sürükle")]
    public GameObject expGemPrefab;

    [Range(0f, 1f)]
    [Tooltip("0 = hiç düşmez, 0.35 = %35 ihtimalle düşer, 1 = kesin düşer")]
    public float expDropChance = 0.5f;

    private bool isDead = false;

    void Start()
    {
        currentHealth = maxHealth;
    }

    public void TakeDamage(int damage)
    {
        if (isDead) return;

        currentHealth -= damage;

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    void Die()
    {
        isDead = true;

        if (expGemPrefab != null && Random.value <= expDropChance)
        {
            Instantiate(expGemPrefab, transform.position, Quaternion.identity);
        }

        Destroy(gameObject);
    }
}