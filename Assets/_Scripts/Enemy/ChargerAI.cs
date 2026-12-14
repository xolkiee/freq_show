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
    public int contactDamage = 25;
    public float contactDamageInterval = 0.8f;

    [Header("Hücum (Dash) Mesafe ve Hız Ayarları")]
    public float triggerDistance = 8.0f;   // Bu mesafeye girince hücum hazırlığına başlar
    public float dashSpeed = 10.0f;        // Atılma hızı (Normal: 2.0 / Dash: 10.0)
    public float dashDuration = 0.65f;     // Atılma süresi (~6.5m)
    public int dashDamage = 25;            // Hücum ve temas hasarı: 25
    public float chargeCooldown = 1.5f;    // Toparlanma sonrası tekrar hücum bekleme süresi

    [Header("Uyarı Çizgisi (Telegraph) ve Toparlanma")]
    public float telegraphDuration = 0.6f; // 0.6 sn dash uyarısı
    public float lockDirectionTime = 0.18f;// Atılmadan kaç saniye önce yönün kilitleneceği
    public float recoveryDuration = 1.0f;  // 1.0 sn hücum sonrası bekleme süresi

    [Header("FFT (Bas) Senkronizasyonu")]
    [Tooltip("Açıkken uyarı süresi dolduğunda sıradaki ilk Bas/Kick vuruşunu yakalayıp tam beat üzerinde atılır")]
    public bool syncDashWithBassBeat = true;
    [Tooltip("Şarkının sakin (bassız) anlarında sonsuza kadar beklememesi için maksimum beat bekleme penceresi (sn)")]
    public float maxBassWaitWindow = 0.45f;
    [Tooltip("Bas yoğunluğuna göre uyarı çizgisinin kalınlık titreşimi")]
    public float bassLinePulseMultiplier = 0.65f;

    [Header("Uyarı Çizgisi Görünümü")]
    public float lineWidth = 0.22f;
    public Color aimLineColor = new Color(0.65f, 0.05f, 0.1f, 0.65f);   // Koyu kızıl
    public Color lockedLineColor = new Color(1f, 0.15f, 0.2f, 0.95f);    // Kilitlenme anı parlak kızıl

    private ChargerState currentState = ChargerState.Chasing;
    private LineRenderer lineRenderer;
    private Vector2 lockedDirection;
    private float nextChargeTime;
    private float nextContactDamageTime;

    private bool bassBeatSignal = false;
    private float currentSubNormalized = 0f;

    // Aynı dash sırasında tek oyuncuya kare başına 60 kez hasar vermeyi önler
    private HashSet<GameObject> hitPlayersThisDash = new HashSet<GameObject>();

    private void OnEnable()
    {
        GameEvents.OnKickHit += HandleKickHit;
        GameEvents.OnSubIntensity += HandleSubIntensity;
    }

    private void OnDisable()
    {
        GameEvents.OnKickHit -= HandleKickHit;
        GameEvents.OnSubIntensity -= HandleSubIntensity;
    }

    private void HandleKickHit()
    {
        bassBeatSignal = true;
    }

    private void HandleSubIntensity(float intensity)
    {
        currentSubNormalized = Mathf.Clamp01(intensity / 55f);
        if (intensity >= 24f)
        {
            bassBeatSignal = true;
        }
    }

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

        if (!EnsureValidTarget())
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

        if (EnsureValidTarget())
        {
            lockedDirection = (playerTarget.position - transform.position).normalized;
        }
        else
        {
            lockedDirection = transform.up;
        }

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
            if (elapsed <= aimPhaseDuration && EnsureValidTarget())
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

            ApplyBassPulseToLine();
            UpdateTelegraphLine(maxDashDistance);
            yield return null;
        }

        // 1.5 AŞAMA: BAS VURUŞUYLA SENKRON FIRLAMA PENCERESİ
        if (syncDashWithBassBeat && maxBassWaitWindow > 0f)
        {
            bassBeatSignal = false;
            float waitElapsed = 0f;

            while (!bassBeatSignal && waitElapsed < maxBassWaitWindow)
            {
                waitElapsed += Time.deltaTime;
                ApplyBassPulseToLine();
                UpdateTelegraphLine(maxDashDistance);
                yield return null;
            }
        }

        // 2. AŞAMA: DASH (HÜCUM)
        lineRenderer.enabled = false;
        lineRenderer.startWidth = lineWidth;
        lineRenderer.endWidth = lineWidth;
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

    private void ApplyBassPulseToLine()
    {
        float dynamicWidth = lineWidth * (1f + (currentSubNormalized * bassLinePulseMultiplier));
        lineRenderer.startWidth = dynamicWidth;
        lineRenderer.endWidth = dynamicWidth;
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
