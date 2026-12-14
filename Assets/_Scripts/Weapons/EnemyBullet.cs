using UnityEngine;

public class EnemyBullet : MonoBehaviour
{
    public float speed = 6.25f;
    public float lifeTime = 3f;
    public int damageAmount = 15;

    private Rigidbody2D rb;
    private TrailRenderer trail;
    private float defaultSpeed;
    private float defaultLifeTime;
    private int defaultDamage;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        trail = GetComponent<TrailRenderer>();
        defaultSpeed = speed;
        defaultLifeTime = lifeTime;
        defaultDamage = damageAmount;
    }

    // Merminin kendi prefab ayarlarıyla ateşleme
    public void Fire(Vector2 direction)
    {
        Fire(direction, defaultSpeed, defaultDamage, defaultLifeTime);
    }

    // Boss gibi dışarıdan özel hız, hasar ve havada kalma süresi vermek isteyenler için
    public void Fire(Vector2 direction, float customSpeed, int customDamage, float customLifeTime = -1f)
    {
        speed = customSpeed;
        damageAmount = customDamage;
        float activeLifeTime = customLifeTime > 0f ? customLifeTime : defaultLifeTime;

        if (trail != null)
        {
            trail.Clear();
        }

        CancelInvoke(nameof(Deactivate));
        rb.velocity = direction * speed;
        Invoke(nameof(Deactivate), activeLifeTime);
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
            CancelInvoke(nameof(Deactivate));
            Deactivate();
        }
    }

    void OnDisable()
    {
        CancelInvoke();
    }
}