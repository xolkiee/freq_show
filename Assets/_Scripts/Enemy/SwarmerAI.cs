using UnityEngine;

public class SwarmerAI : EnemyAI
{
    [Header("Tereddüt Gölgesi (Swarmer) Ayarları")]
    public float jitterStrength = 1.15f;
    public float jitterFrequency = 7f;

    [Header("Sürü Ayrışması")]
    public float separationRadius = 0.75f;
    public float separationForce = 2.2f;
    public LayerMask enemyLayer;

    [Header("Temas Hasarı (Mermi Atmaz - Yalnızca Yakın Temas Sürüsü)")]
    public int contactDamage = 10;
    public float damageInterval = 0.65f;
    private float nextDamageTime = 0f;

    private float noiseSeed;

    protected override void Start()
    {
        base.Start();
        stoppingDistance = 0f;
        noiseSeed = Random.Range(0f, 100f);
    }

    protected override void FixedUpdate()
    {
        if (knockbackTimer > 0)
        {
            knockbackTimer -= Time.fixedDeltaTime;
            return;
        }

        if (!EnsureValidTarget())
        {
            rb.velocity = Vector2.zero;
            return;
        }

        Vector2 toPlayer = (playerTarget.position - transform.position).normalized;

        // 1. Titreme (analog karıncalanma)
        Vector2 perpendicular = new Vector2(-toPlayer.y, toPlayer.x);
        float noise = (Mathf.PerlinNoise(Time.time * jitterFrequency, noiseSeed) - 0.5f) * 2f;
        Vector2 jitter = perpendicular * (noise * jitterStrength);

        // 2. Sürü ayrışması
        Vector2 separation = CalculateSeparation();

        // 3. Yakın temas sürüsü olarak oyuncuya koş (mermi atmaz)
        Vector2 finalVelocity = (toPlayer * moveSpeed) + jitter + separation;
        rb.velocity = finalVelocity;

        float aimAngle = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg - 90f;
        rb.rotation = aimAngle;
    }

    private Vector2 CalculateSeparation()
    {
        Vector2 push = Vector2.zero;
        Collider2D[] neighbors = Physics2D.OverlapCircleAll(transform.position, separationRadius, enemyLayer);

        foreach (Collider2D col in neighbors)
        {
            if (col.gameObject == gameObject) continue;

            Vector2 away = (Vector2)(transform.position - col.transform.position);
            float dist = away.magnitude;
            if (dist > 0.001f)
            {
                push += away.normalized * ((separationRadius - dist) / separationRadius);
            }
        }

        return push * separationForce;
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            TryDealContactDamage(collision.gameObject);
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            TryDealContactDamage(other.gameObject);
        }
    }

    private void TryDealContactDamage(GameObject player)
    {
        if (Time.time >= nextDamageTime)
        {
            if (player.TryGetComponent<PlayerHealth>(out PlayerHealth ph))
            {
                ph.TakeDamage(contactDamage);
            }
            nextDamageTime = Time.time + damageInterval;
        }
    }
}
