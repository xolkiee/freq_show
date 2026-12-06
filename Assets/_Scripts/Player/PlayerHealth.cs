using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerHealth : MonoBehaviour
{
    public int maxHealth = 100;
    public int currentHealth;

    [HideInInspector]
    public int myPlayerIndex; // 0 = Player 1, 1 = Player 2

    private bool isDead = false;
    private PlayerController playerController;

    void Start()
    {
        currentHealth = maxHealth;
        playerController = GetComponent<PlayerController>();

        PlayerInput pi = GetComponent<PlayerInput>();
        if (pi != null)
        {
            myPlayerIndex = pi.playerIndex;
        }

        GameEvents.TriggerHealthChanged(myPlayerIndex, currentHealth, maxHealth);
    }

    public void TakeDamage(int damageAmount)
    {
        if (isDead) return;

        if (playerController != null && playerController.isDashing)
        {
            Debug.Log($"Player {myPlayerIndex + 1} Dodge attý, hasardan kaçýnýldý! Kamera sallanmayacak.");
            return;
        }

        currentHealth -= damageAmount;

        GameEvents.TriggerPlayerDamaged(myPlayerIndex, damageAmount);
        GameEvents.TriggerHealthChanged(myPlayerIndex, currentHealth, maxHealth);

        if (currentHealth <= 0)
        {
            currentHealth = 0;
            Die();
        }
    }

    private void Die()
    {
        if (isDead) return;
        isDead = true;

        Debug.Log($"Player {myPlayerIndex + 1} Öldü!");
        GameEvents.TriggerPlayerDied(myPlayerIndex);

        // 1. Görseli kapat (Alt objelerdeki sprite'lar dahil)
        foreach (var sr in GetComponentsInChildren<SpriteRenderer>())
        {
            sr.enabled = false;
        }

        // 2. Çarpýþmalarý kapat (Düþmanlar ve mermiler artýk vuramasýn)
        foreach (var col in GetComponentsInChildren<Collider2D>())
        {
            col.enabled = false;
        }

        // 3. Fiziði ve hareketi durdur
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.velocity = Vector2.zero;
            rb.simulated = false;
        }

        if (playerController != null)
        {
            playerController.enabled = false;
        }

        // NOT: Eðer ateþ etme ayrý bir scriptteyse (örneðin PlayerShooting), onu da burada kapatabilirsin:
        // var shooting = GetComponent<PlayerShooting>();
        // if (shooting != null) shooting.enabled = false;

        // 4. GameManager'a bildir (PlayerInput ve MultiplayerEventSystem açýk kaldýðý için Game Over UI çalýþacak)
        if (GameManager.Instance != null)
        {
            GameManager.Instance.PlayerDied();
        }
    }
}