using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class ChargerAI : EnemyAI
{
    private enum ChargerState
    {
        Chasing,
        Telegraphing,
        Dashing,
        Recovering
    }

    [Header("Tank / Ağır Gövde Ayarları")]
    [Tooltip("Geri itme (knockback) direnci: 0.25 = normal düşmanın %25'i kadar savrulur")]
    [Range(0f, 1f)]
    public float knockbackMultiplier = 0.25f;
    public int contactDamage = 10;
    public float contactDamageInterval = 0.8f;

    [Header("Hücum (Dash) Mesafe ve Hız Ayarları")]
    public float triggerDistance = 7.5f;   // Bu mesafeye girince hücum hazırlığına başlar
    public float dashSpeed = 16f;          // Atılma hızı
    public float dashDuration = 0.45f;     // Atılma süresi
    public int dashDamage = 20;            // Hücum sırasında çarparsa vereceği yüksek hasar
    public float chargeCooldown = 3f;      // İki hücum arası bekleme süresi

    [Header("Uyarı Çizgisi (Telegraph) ve Toparlanma")]
    public float telegraphDuration = 1.1f; // Uyarı çizgisinin yerde kalma süresi
    public float lockDirectionTime = 0.25f;// Atılmadan kaç saniye önce yönün kilitleneceği
    public float recoveryDuration = 1.2f;  // Hücum sonrası yorgun bekleme süresi

    [Header("Uyarı Çizgisi Görünümü")]
    public float lineWidth = 0.22f;
    public Color aimLineColor = new Color(0.65f, 0.05f, 0.1f, 0.65f);   // Koyu kızıl
    public Color lockedLineColor = new Color(1f, 0.15f, 0.2f, 0.95f);    // Kilitlenme anı parlak kızıl

    private ChargerState currentState = ChargerState.Chasing;
    private LineRenderer lineRenderer;
    private Vector2 lockedDirection;
    private float nextChargeTime;
    private float nextContactDamageTime;

    // Aynı dash sırasında tek oyuncuya kare başına 60 kez hasar vermeyi önler
    private HashSet<GameObject> hitPlayersThisDash = new HashSet<GameObject>();

    protected override void Start()
    {
        base.Start();
        stoppingDistance = 0f;
        nextChargeTime = Time.time + 1.5f;

        lineRenderer = GetComponent<LineRenderer>();
        lineRenderer.useWorldSpace = true;
        lineRenderer.positionCount = 2;
        lineRenderer.startWidth = lineWidth;
        lineRenderer.endWidth = lineWidth;
        lineRenderer.enabled = false;
    }

    protected override void FixedUpdate()
    {
        // Sadece normal takip veya yorgunluk anında geri itme etkilesin (hücumu bozmasın)
        if (knockbackTimer > 0)
        {
            knockbackTimer -= Time.fixedDeltaTime;
            return;
        }

        if (playerTarget == null)
        {
            if (currentState == ChargerState.Chasing)
                rb.velocity = Vector2.zero;
            return;
        }

        switch (currentState)
        {
            case ChargerState.Chasing:
                HandleChasing();
                break;

            case ChargerState.Telegraphing:
                rb.velocity = Vector2.zero;
                break;

            case ChargerState.Dashing:
                rb.velocity = lockedDirection * dashSpeed;
                break;

            case ChargerState.Recovering:
                rb.velocity = Vector2.zero;
                break;
        }
    }

    private void HandleChasing()
    {
        Vector2 toPlayer = (playerTarget.position - transform.position).normalized;
        float distance = Vector2.Distance(transform.position, playerTarget.position);

        // Ağır gövde dönüşü
        float targetAngle = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg - 90f;
        rb.rotation = Mathf.LerpAngle(rb.rotation, targetAngle, Time.fixedDeltaTime * 5f);

        rb.velocity = toPlayer * moveSpeed;

        if (distance <= triggerDistance && Time.time >= nextChargeTime)
        {
            StartCoroutine(ChargeRoutine());
        }
    }

    private IEnumerator ChargeRoutine()
    {
        // 1. AŞAMA: TELEGRAPH (UYARI ÇİZGİSİ)
        currentState = ChargerState.Telegraphing;
        rb.velocity = Vector2.zero;
        lineRenderer.enabled = true;
        lineRenderer.startColor = aimLineColor;
        lineRenderer.endColor = aimLineColor;

        float elapsed = 0f;
        float aimPhaseDuration = Mathf.Max(0.1f, telegraphDuration - lockDirectionTime);
        float maxDashDistance = dashSpeed * dashDuration;

        while (elapsed < telegraphDuration)
        {
            elapsed += Time.deltaTime;

            // Son lockDirectionTime saniyeye kadar oyuncuyu takip et, sonra yönü kilitle
            if (elapsed <= aimPhaseDuration && playerTarget != null)
            {
                lockedDirection = (playerTarget.position - transform.position).normalized;
                float angle = Mathf.Atan2(lockedDirection.y, lockedDirection.x) * Mathf.Rad2Deg - 90f;
                rb.rotation = angle;
            }
            else
            {
                // Yön kilitlendi, çizgiyi parlat
                lineRenderer.startColor = lockedLineColor;
                lineRenderer.endColor = lockedLineColor;
            }

            UpdateTelegraphLine(maxDashDistance);
            yield return null;
        }

        // 2. AŞAMA: DASH (HÜCUM)
        lineRenderer.enabled = false;
        hitPlayersThisDash.Clear();
        currentState = ChargerState.Dashing;

        float dashElapsed = 0f;
        while (dashElapsed < dashDuration && currentState == ChargerState.Dashing)
        {
            dashElapsed += Time.deltaTime;
            yield return null;
        }

        // 3. AŞAMA: RECOVERY (TOPARLANMA)
        currentState = ChargerState.Recovering;
        rb.velocity = Vector2.zero;

        yield return new WaitForSeconds(recoveryDuration);

        nextChargeTime = Time.time + chargeCooldown;
        currentState = ChargerState.Chasing;
    }

    private void UpdateTelegraphLine(float maxDistance)
    {
        Vector2 startPos = transform.position;
        Vector2 endPos = startPos + lockedDirection * maxDistance;

        // Çizginin arena duvarlarının (Environment) içinden geçmemesi için ışın kontrolü
        RaycastHit2D[] hits = Physics2D.RaycastAll(startPos, lockedDirection, maxDistance);
        foreach (RaycastHit2D hit in hits)
        {
            if (hit.collider != null && hit.collider.CompareTag("Environment"))
            {
                endPos = hit.point;
                break;
            }
        }

        lineRenderer.SetPosition(0, new Vector3(startPos.x, startPos.y, 0f));
        lineRenderer.SetPosition(1, new Vector3(endPos.x, endPos.y, 0f));
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        // Hücum sırasında duvara çarparsa atılmayı anında kes
        if (currentState == ChargerState.Dashing && collision.gameObject.CompareTag("Environment"))
        {
            rb.velocity = Vector2.zero;
            currentState = ChargerState.Recovering;
            return;
        }

        // Hücum sırasında oyuncuya çarparsa ağır dash hasarı ver
        if (currentState == ChargerState.Dashing && collision.gameObject.CompareTag("Player"))
        {
            if (!hitPlayersThisDash.Contains(collision.gameObject))
            {
                hitPlayersThisDash.Add(collision.gameObject);
                DealDamageToPlayer(collision.gameObject, dashDamage);
            }
        }
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        // Normal yürüyüş sırasında oyuncuya değerse standart temas hasarı ver
        if (currentState != ChargerState.Dashing && collision.gameObject.CompareTag("Player"))
        {
            if (Time.time >= nextContactDamageTime)
            {
                DealDamageToPlayer(collision.gameObject, contactDamage);
                nextContactDamageTime = Time.time + contactDamageInterval;
            }
        }
    }

    private void DealDamageToPlayer(GameObject playerObj, int amount)
    {
        if (playerObj.TryGetComponent<PlayerHealth>(out PlayerHealth playerHealth))
        {
            playerHealth.TakeDamage(amount);
        }
    }

    public override void ApplyKnockback(Vector2 force, float duration)
    {
        // Uyarı veya hücum anındayken dev gövde sarsılmaz; diğer anlarda da dirençli savrulur
        if (currentState == ChargerState.Telegraphing || currentState == ChargerState.Dashing)
            return;

        knockbackTimer = duration * knockbackMultiplier;
        rb.velocity = force * knockbackMultiplier;
    }
}