using UnityEngine;

public class PlayerReviveZone : MonoBehaviour
{
    [Header("Canlandırma (Revive) Alanı Ayarları")]
    [Tooltip("Karakterin yaklaşık 3.5 - 4 katı çapında canlandırma aurası yarıçapı")]
    public float reviveRadius = 1.6f;

    [Tooltip("Takım arkadaşı alanın içinde kesintisiz kaç saniye durursa oyuncu uyanır")]
    public float reviveDuration = 3.5f;

    [Tooltip("Takım arkadaşı alandan çıktığında canlandırma barının azalma hız çarpanı (0.5 = 0.5x hız)")]
    [Range(0.05f, 2f)]
    public float reviveDecayMultiplier = 0.5f;

    [Header("Kan Kaybı (Kalıcı Ölüm) Sayacı")]
    [Tooltip("Alanın içinde kimse yokken oyuncunun tamamen ölmesi için gereken süre (sn)")]
    public float bleedOutDuration = 25f;

    [Tooltip("İsteğe bağlı: Her tekrar düşüşte sürenin kaç saniye kısalacağı (0 = sabit süre)")]
    public float bleedOutPenaltyPerDown = 0f;
    public float minBleedOutDuration = 10f;

    [Header("Görsel Ayarlar (Kodla Otomatik Oluşturulur)")]
    public int ringSegments = 48;
    public float auraLineWidth = 0.08f;
    public float progressArcWidth = 0.14f;
    public float bleedOutArcWidth = 0.11f;
    public bool showOffScreenPointer = true;

    public Color idleAuraColor = new Color(1f, 0.35f, 0.25f, 0.55f);
    public Color revivingAuraColor = new Color(0.2f, 1f, 0.65f, 0.85f);
    public Color reviveProgressColor = new Color(0.15f, 1f, 0.5f, 0.95f);
    public Color bleedOutColor = new Color(1f, 0.2f, 0.15f, 0.9f);
    public Color bleedOutPausedColor = new Color(0.4f, 0.9f, 1f, 0.7f);

    public bool IsZoneActive => isActive;
    public float ReviveProgress01 => reviveProgress;
    public float BleedOutRatio01 => currentMaxBleedOut > 0f ? Mathf.Clamp01(bleedOutTimer / currentMaxBleedOut) : 0f;
    public bool IsBeingRevived => teammateInside;

    private PlayerHealth ownerHealth;
    private bool isActive = false;
    private bool teammateInside = false;

    private float reviveProgress = 0f;
    private float bleedOutTimer = 25f;
    private float currentMaxBleedOut = 25f;
    private float kickPulseBonus = 0f;

    private GameObject visualsRoot;
    private LineRenderer outerAuraLine;
    private LineRenderer reviveProgressArc;
    private LineRenderer bleedOutArc;
    private LineRenderer offScreenPointer;
    private Material sharedLineMaterial;
    private Camera mainCam;

    void Awake()
    {
        ownerHealth = GetComponent<PlayerHealth>();
    }

    void OnEnable()
    {
        GameEvents.OnKickHit += HandleKickPulse;
    }

    void OnDisable()
    {
        GameEvents.OnKickHit -= HandleKickPulse;
    }

    void OnDestroy()
    {
        if (visualsRoot != null)
            Destroy(visualsRoot);

        if (sharedLineMaterial != null)
            Destroy(sharedLineMaterial);
    }

    private void HandleKickPulse()
    {
        if (isActive)
        {
            kickPulseBonus = 0.08f;
        }
    }

    public void ActivateZone(int downCount)
    {
        EnsureVisualsCreated();

        currentMaxBleedOut = Mathf.Max(
            minBleedOutDuration,
            bleedOutDuration - Mathf.Max(0, downCount - 1) * bleedOutPenaltyPerDown
        );

        bleedOutTimer = currentMaxBleedOut;
        reviveProgress = 0f;
        teammateInside = false;
        isActive = true;

        if (visualsRoot != null)
            visualsRoot.SetActive(true);

        UpdateVisuals();
    }

    public void DeactivateZone()
    {
        isActive = false;
        teammateInside = false;
        reviveProgress = 0f;

        if (visualsRoot != null)
            visualsRoot.SetActive(false);
    }

    void Update()
    {
        if (!isActive || ownerHealth == null) return;

        // Oyun durduysa (LevelUp, GameOver, Victory) sayaçları dondur
        if (Time.timeScale == 0f || GameManager.Instance == null ||
            GameManager.Instance.currentState != GameManager.GameState.Playing)
        {
            if (offScreenPointer != null) offScreenPointer.enabled = false;
            return;
        }

        kickPulseBonus = Mathf.MoveTowards(kickPulseBonus, 0f, Time.deltaTime * 0.45f);
        teammateInside = IsAliveTeammateInside();

        if (teammateInside)
        {
            // Takım arkadaşı alanın içinde: canlandırma barı dolar, ölüm sayacı duraklatılır
            reviveProgress += Time.deltaTime / Mathf.Max(0.1f, reviveDuration);

            if (reviveProgress >= 1f)
            {
                reviveProgress = 1f;
                DeactivateZone();
                ownerHealth.Revive();
                return;
            }
        }
        else
        {
            // Alan boş: canlandırma barı 0.5x hızla geri iner, ölüm sayacı geri sayar
            if (reviveProgress > 0f)
            {
                reviveProgress = Mathf.Max(
                    0f,
                    reviveProgress - (Time.deltaTime * reviveDecayMultiplier) / Mathf.Max(0.1f, reviveDuration)
                );
            }

            bleedOutTimer -= Time.deltaTime;
            if (bleedOutTimer <= 0f)
            {
                bleedOutTimer = 0f;
                DeactivateZone();
                ownerHealth.FinalizePermanentDeath();
                return;
            }
        }

        UpdateVisuals();
    }

    private bool IsAliveTeammateInside()
    {
        GameObject[] activePlayers = GameObject.FindGameObjectsWithTag("Player");
        Vector2 center = transform.position;
        float radiusSqr = reviveRadius * reviveRadius;

        foreach (GameObject p in activePlayers)
        {
            if (p == null || p == gameObject || !p.activeInHierarchy) continue;

            if (p.TryGetComponent<PlayerHealth>(out PlayerHealth otherHealth) && otherHealth.isDead)
                continue;

            Vector2 diff = (Vector2)p.transform.position - center;
            if (diff.sqrMagnitude <= radiusSqr)
            {
                return true;
            }
        }

        return false;
    }

    private void EnsureVisualsCreated()
    {
        if (visualsRoot != null) return;

        Shader spriteShader = Shader.Find("Sprites/Default");
        sharedLineMaterial = new Material(spriteShader != null ? spriteShader : Shader.Find("Unlit/Color"));

        visualsRoot = new GameObject($"ReviveZoneVisuals_P{(ownerHealth != null ? ownerHealth.myPlayerIndex + 1 : 0)}");

        outerAuraLine = CreateLineRenderer("OuterAuraRing", visualsRoot.transform, auraLineWidth, 12, loop: true);
        reviveProgressArc = CreateLineRenderer("ReviveProgressArc", visualsRoot.transform, progressArcWidth, 13, loop: false);
        bleedOutArc = CreateLineRenderer("BleedOutCountdownArc", visualsRoot.transform, bleedOutArcWidth, 14, loop: false);
        offScreenPointer = CreateLineRenderer("OffScreenPointer", visualsRoot.transform, 0.1f, 20, loop: true);
        offScreenPointer.enabled = false;
    }

    private LineRenderer CreateLineRenderer(string objName, Transform parent, float width, int sortingOrder, bool loop)
    {
        GameObject go = new GameObject(objName);
        go.transform.SetParent(parent, false);

        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.loop = loop;
        lr.material = sharedLineMaterial;
        lr.startWidth = width;
        lr.endWidth = width;
        lr.sortingOrder = sortingOrder;
        lr.numCapVertices = 4;
        lr.numCornerVertices = 4;
        return lr;
    }

    private void UpdateVisuals()
    {
        if (visualsRoot == null) return;

        Vector3 center = new Vector3(transform.position.x, transform.position.y, 0f);
        float bleedRatio = BleedOutRatio01;

        // 1. Dış Canlandırma Aurası Halkası
        float urgencyPulseSpeed = (bleedRatio < 0.25f && !teammateInside) ? 10f : 3.5f;
        float breathe = Mathf.Sin(Time.time * urgencyPulseSpeed) * 0.04f;
        float displayRadius = reviveRadius * (1f + breathe + kickPulseBonus);

        Color auraCol = teammateInside ? revivingAuraColor : idleAuraColor;
        if (!teammateInside && bleedRatio < 0.25f)
        {
            auraCol.a = Mathf.Lerp(0.35f, 0.95f, (Mathf.Sin(Time.time * 12f) + 1f) * 0.5f);
        }

        outerAuraLine.startColor = auraCol;
        outerAuraLine.endColor = auraCol;
        DrawCircle(outerAuraLine, center, displayRadius, ringSegments);

        // 2. Canlandırma İlerleme Yayı (Yeşil, saat yönünde 0 -> 360 derece dolar)
        if (reviveProgress > 0.005f)
        {
            reviveProgressArc.enabled = true;
            reviveProgressArc.startColor = reviveProgressColor;
            reviveProgressArc.endColor = reviveProgressColor;
            DrawArc(reviveProgressArc, center, reviveRadius * 0.92f, reviveProgress);
        }
        else
        {
            reviveProgressArc.enabled = false;
        }

        // 3. Kan Kaybı (Kalan Süre) Yayı (Cesedin etrafında kırmızı/turuncu geri sayar, içerideyken donar)
        if (bleedRatio > 0.005f)
        {
            bleedOutArc.enabled = true;
            Color bleedCol = teammateInside ? bleedOutPausedColor : Color.Lerp(Color.red, bleedOutColor, bleedRatio);
            bleedOutArc.startColor = bleedCol;
            bleedOutArc.endColor = bleedCol;
            DrawArc(bleedOutArc, center, 0.65f, bleedRatio);
        }
        else
        {
            bleedOutArc.enabled = false;
        }

        // 4. Ekran Dışı Yön Oku (Canlı oyuncu haritanın başka köşesindeyken düşen arkadaşını kaybetmesin)
        UpdateOffScreenPointer(center, bleedRatio);
    }

    private void DrawCircle(LineRenderer lr, Vector3 center, float radius, int segments)
    {
        lr.positionCount = segments;
        float step = 360f / segments;

        for (int i = 0; i < segments; i++)
        {
            float rad = (i * step) * Mathf.Deg2Rad;
            lr.SetPosition(i, new Vector3(
                center.x + Mathf.Cos(rad) * radius,
                center.y + Mathf.Sin(rad) * radius,
                center.z
            ));
        }
    }

    private void DrawArc(LineRenderer lr, Vector3 center, float radius, float fillRatio01)
    {
        fillRatio01 = Mathf.Clamp01(fillRatio01);
        int points = Mathf.Max(2, Mathf.CeilToInt(ringSegments * fillRatio01) + 1);
        lr.positionCount = points;

        float totalAngle = 360f * fillRatio01;
        // 12 yönünden (üstten) başlayıp saat yönünde çiz
        for (int i = 0; i < points; i++)
        {
            float t = (float)i / (points - 1);
            float deg = 90f - (totalAngle * t);
            float rad = deg * Mathf.Deg2Rad;

            lr.SetPosition(i, new Vector3(
                center.x + Mathf.Cos(rad) * radius,
                center.y + Mathf.Sin(rad) * radius,
                center.z
            ));
        }
    }

    private void UpdateOffScreenPointer(Vector3 targetPos, float bleedRatio)
    {
        if (!showOffScreenPointer || offScreenPointer == null) return;

        if (mainCam == null) mainCam = Camera.main;
        if (mainCam == null)
        {
            offScreenPointer.enabled = false;
            return;
        }

        Vector3 vp = mainCam.WorldToViewportPoint(targetPos);
        bool isOffScreen = vp.x < 0.04f || vp.x > 0.96f || vp.y < 0.04f || vp.y > 0.96f;

        if (!isOffScreen)
        {
            offScreenPointer.enabled = false;
            return;
        }

        offScreenPointer.enabled = true;

        float camHeight = mainCam.orthographicSize;
        float camWidth = camHeight * mainCam.aspect;
        Vector2 camPos = mainCam.transform.position;

        Vector2 dir = ((Vector2)targetPos - camPos).normalized;
        float padX = camWidth - 0.9f;
        float padY = camHeight - 0.9f;

        float scaleX = Mathf.Abs(dir.x) > 0.001f ? padX / Mathf.Abs(dir.x) : float.MaxValue;
        float scaleY = Mathf.Abs(dir.y) > 0.001f ? padY / Mathf.Abs(dir.y) : float.MaxValue;
        float distToEdge = Mathf.Min(scaleX, scaleY);

        Vector2 edgeCenter = camPos + dir * distToEdge;
        Vector2 perp = new Vector2(-dir.y, dir.x);

        float arrowSize = 0.42f;
        Vector3 tip = new Vector3(edgeCenter.x + dir.x * arrowSize, edgeCenter.y + dir.y * arrowSize, 0f);
        Vector3 left = new Vector3(edgeCenter.x - dir.x * (arrowSize * 0.6f) + perp.x * (arrowSize * 0.65f),
                                   edgeCenter.y - dir.y * (arrowSize * 0.6f) + perp.y * (arrowSize * 0.65f), 0f);
        Vector3 right = new Vector3(edgeCenter.x - dir.x * (arrowSize * 0.6f) - perp.x * (arrowSize * 0.65f),
                                    edgeCenter.y - dir.y * (arrowSize * 0.6f) - perp.y * (arrowSize * 0.65f), 0f);

        offScreenPointer.positionCount = 3;
        offScreenPointer.SetPosition(0, tip);
        offScreenPointer.SetPosition(1, left);
        offScreenPointer.SetPosition(2, right);

        Color arrowCol = bleedRatio < 0.25f
            ? new Color(1f, 0.15f, 0.15f, Mathf.Lerp(0.4f, 1f, (Mathf.Sin(Time.time * 14f) + 1f) * 0.5f))
            : new Color(1f, 0.55f, 0.15f, 0.95f);

        offScreenPointer.startColor = arrowCol;
        offScreenPointer.endColor = arrowCol;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 1f, 0.65f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, reviveRadius);
    }
}
