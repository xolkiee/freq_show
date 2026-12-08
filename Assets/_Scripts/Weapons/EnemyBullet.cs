using UnityEngine;

public class EnemyBullet : MonoBehaviour
{
    public float speed = 7f;
    public float lifeTime = 3f;
    public int damageAmount = 10;

    private Rigidbody2D rb;
    private TrailRenderer trail;
    private float defaultSpeed;
    private int defaultDamage;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        trail = GetComponent<TrailRenderer>();
        defaultSpeed = speed;
        defaultDamage = damageAmount;
    }

    // Merminin kendi prefab ayarlarıyla ateşleme
    public void Fire(Vector2 direction)
    {
        Fire(direction, defaultSpeed, defaultDamage);
    }

    // Boss gibi dışarıdan özel hız/hasar vermek isteyenler için
    public void Fire(Vector2 direction, float customSpeed, int customDamage)
    {
        speed = customSpeed;
        damageAmount = customDamage;

        if (trail != null)
        {
            trail.Clear();
        }

        CancelInvoke("Deactivate");
        rb.velocity = direction * speed;
        Invoke("Deactivate", lifeTime);
    }

    void Deactivate()
    {
        gameObject.SetActive(false);
    }

    void OnTriggerEnter2D(Collider2D hitInfo)
    {
        if (hitInfo.CompareTag("Player"))
        {
            PlayerHealth hitPlayer = hitInfo.GetComponent<PlayerHealth>();
            if (hitPlayer != null)
            {
                hitPlayer.TakeDamage(damageAmount);
            }
        }

        if (hitInfo.CompareTag("Player") || hitInfo.CompareTag("Environment"))
        {
            CancelInvoke("Deactivate");
            Deactivate();
        }
    }
    void OnDisable()
    {
        CancelInvoke();
    }
}