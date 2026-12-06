using UnityEngine;

public class SwarmerAI : EnemyAI
{
    [Header("Tereddüt Gölgesi (Swarmer) Ayarları")]
    public float jitterStrength = 1.8f;
    public float jitterFrequency = 8f;

    [Header("Sürü Ayrışması")]
    public float separationRadius = 0.8f;
    public float separationForce = 2.5f;
    public LayerMask enemyLayer;

    [Header("Temas Hasarı")]
    public int contactDamage = 1;
    public float damageInterval = 0.6f;
    private float nextDamageTime = 0f;

    [Header("Seyrek Menzilli Saldırı")]
    public GameObject enemyBulletPrefab;
    public Transform firePoint;
    public float fireInterval = 3.5f;      // Kaç saniyede bir ateş edeceği (yüksek tut = seyrek atış)
    public float minShootDistance = 2.5f;  // Çok dibe girdiyse ateş etmeyi bırakıp temas hasarına odaklanır
    public float maxShootDistance = 12f;   // Ekran dışındayken kör atış yapmasını engeller
    private float nextFireTime;

    private float noiseSeed;

    protected override void Start()
    {
        base.Start();
        stoppingDistance = 0f;
        noiseSeed = Random.Range(0f, 100f);

        // Sürüdeki tüm düşmanlar aynı anda ateş etmesin diye ilk atışı rastgele dağıt
        nextFireTime = Time.time + Random.Range(1f, fireInterval);
    }

    protected override void FixedUpdate()
    {
        if (knockbackTimer > 0)
        {
            knockbackTimer -= Time.fixedDeltaTime;
            return;
        }

        if (playerTarget == null)
        {
            rb.velocity = Vector2.zero;
            return;
        }

        Vector2 toPlayer = (playerTarget.position - transform.position).normalized;
        float distanceToPlayer = Vector2.Distance(transform.position, playerTarget.position);

        // 1. Titreme (analog karıncalanma)
        Vector2 perpendicular = new Vector2(-toPlayer.y, toPlayer.x);
        float noise = (Mathf.PerlinNoise(Time.time * jitterFrequency, noiseSeed) - 0.5f) * 2f;
        Vector2 jitter = perpendicular * (noise * jitterStrength);

        // 2. Sürü ayrışması
        Vector2 separation = CalculateSeparation();

        // 3. Durmadan oyuncuya koş
        Vector2 finalVelocity = (toPlayer * moveSpeed) + jitter + separation;
        rb.velocity = finalVelocity;

        // Yüzünü oyuncuya dönük tut (hem koşarken hem nişan alırken)
        float aimAngle = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg - 90f;
        rb.rotation = aimAngle;

        // 4. Uygun mesafedeyse hareket hâlindeyken seyrek ateş et
        if (enemyBulletPrefab != null && Time.time >= nextFireTime)
        {
            if (distanceToPlayer >= minShootDistance && distanceToPlayer <= maxShootDistance)
            {
                ShootAtPlayer(toPlayer, aimAngle);
            }
            nextFireTime = Time.time + fireInterval + Random.Range(-0.5f, 0.5f);
        }
    }

private void ShootAtPlayer(Vector2 direction, float aimAngle)
{
    Vector3 spawnPos = (firePoint != null) ? firePoint.position : transform.position;
    GameObject bulletObj = Instantiate(enemyBulletPrefab, spawnPos, Quaternion.Euler(0f, 0f, aimAngle));

    if (bulletObj.TryGetComponent<EnemyBullet>(out EnemyBullet bullet))
    {
        bullet.Fire(direction);
    }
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
            player.SendMessage("TakeDamage", contactDamage, SendMessageOptions.DontRequireReceiver);
            nextDamageTime = Time.time + damageInterval;
        }
    }
}