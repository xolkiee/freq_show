using UnityEngine;

public enum CollectibleType
{
    Magnet = 0, // Oyun alanındaki tüm EXP taşlarını oyuncuya çeker
    Heal = 1    // Oyuncuya belirli bir miktar can verir
}

public class ArenaCollectible : MonoBehaviour
{
    [Header("Collectible Ayarları")]
    public CollectibleType collectibleType = CollectibleType.Heal;

    [Tooltip("Oyuncunun eşyayı yerden alabileceği temas mesafesi")]
    public float pickupRadius = 0.85f;

    [Tooltip("Yerde dokunulmadan kalabileceği maksimum süre (0 = süresiz)")]
    public float lifetime = 45f;

    [Header("Can (Heal) Ayarları")]
    public int healAmount = 25;
    [Tooltip("Açıkken canı tam olan oyuncu can eşyasını boşa harcamaz; yaralı takım arkadaşına bırakır")]
    public bool requireMissingHealth = true;

    [Header("Mıknatıs (Magnet) Ayarları")]
    public float magnetPullSpeed = 22f;

    [Header("Görsel ve Ritim Ayarları")]
    public float bobAmplitude = 0.08f;
    public float bobSpeed = 3.2f;
    public float visualRadius = 0.42f;

    private Vector3 basePosition;
    private float spawnTime;
    private float kickPulse = 0f;
    private bool isCollected = false;
    private bool usesProceduralVisual = false;

    private Material proceduralMaterial;
    private LineRenderer outerRing;
    private LineRenderer iconLineA;
    private LineRenderer iconLineB;
    private SpriteRenderer customSprite;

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
        if (proceduralMaterial != null)
        {
            Destroy(proceduralMaterial);
        }
    }

    public void Initialize(CollectibleType type)
    {
        collectibleType = type;
        SetupVisualIfNeeded();
    }

    void Start()
    {
        basePosition = transform.position;
        spawnTime = Time.time;
        customSprite = GetComponentInChildren<SpriteRenderer>();
        SetupVisualIfNeeded();
    }

    private void HandleKickPulse()
    {
        kickPulse = 0.16f;
    }

    void Update()
    {
        if (isCollected) return;

        // Oyun durduysa bekle
        if (Time.timeScale == 0f) return;

        // Ömür kontrolü
        float age = Time.time - spawnTime;
        if (lifetime > 0f && age >= lifetime)
        {
            Destroy(gameObject);
            return;
        }

        // Havada hafif süzülme + Kick nabzı
        kickPulse = Mathf.MoveTowards(kickPulse, 0f, Time.deltaTime * 0.9f);
        float bobY = Mathf.Sin((Time.time - spawnTime) * bobSpeed) * bobAmplitude;
        transform.position = new Vector3(basePosition.x, basePosition.y + bobY, basePosition.z);

        float scale = 1f + kickPulse;
        transform.localScale = new Vector3(scale, scale, 1f);

        // Son 5 saniyede kaybolma uyarısı olarak yanıp sön
        if (lifetime > 0f && lifetime - age <= 5f)
        {
            bool visible = Mathf.Sin(Time.time * 18f) > 0f;
            SetVisualsVisible(visible);
        }

        if (usesProceduralVisual)
        {
            UpdateProceduralPositions();
        }

        // Hayattaki oyuncularla mesafe bazlı toplama kontrolü (fiziksel collider gerektirmez)
        if (GameManager.Instance != null && GameManager.Instance.currentState == GameManager.GameState.Playing)
        {
            CheckPlayerPickup();
        }
    }

    private void CheckPlayerPickup()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        float radiusSqr = pickupRadius * pickupRadius;

        foreach (GameObject player in players)
        {
            if (player == null || !player.activeInHierarchy) continue;

            if (player.TryGetComponent<PlayerHealth>(out PlayerHealth health) && health.isDead)
                continue;

            Vector2 diff = (Vector2)player.transform.position - (Vector2)basePosition;
            if (diff.sqrMagnitude <= radiusSqr)
            {
                if (TryApplyEffect(player, health))
                {
                    isCollected = true;
                    Destroy(gameObject);
                    return;
                }
            }
        }
    }

    private bool TryApplyEffect(GameObject player, PlayerHealth health)
    {
        switch (collectibleType)
        {
            case CollectibleType.Magnet:
                int pulled = ExpGem.PullAllGemsTo(player.transform, magnetPullSpeed);
                Debug.Log($"[Collectible] Mıknatıs alındı! Haritadaki {pulled} EXP taşı çekiliyor.");
                if (GameFeelManager.Instance != null)
                {
                    GameFeelManager.Instance.ShakeCamera(0.1f, 0.08f);
                }
                return true;

            case CollectibleType.Heal:
                if (health == null) return false;
                if (requireMissingHealth && !health.CanHeal())
                {
                    // Canı tam oyuncu boşa harcamasın; yaralı arkadaşı alabilsin
                    return false;
                }

                health.Heal(healAmount);
                return true;
        }

        return false;
    }

    private void SetupVisualIfNeeded()
    {
        if (customSprite == null)
        {
            customSprite = GetComponentInChildren<SpriteRenderer>();
        }

        // Özel bir SpriteRenderer atanmışsa kodla ikon üretme
        if (customSprite != null || outerRing != null)
            return;

        usesProceduralVisual = true;
        Shader shader = Shader.Find("Sprites/Default");
        proceduralMaterial = new Material(shader != null ? shader : Shader.Find("Unlit/Color"));

        Color ringColor = (collectibleType == CollectibleType.Heal)
            ? new Color(0.2f, 1f, 0.45f, 0.9f)
            : new Color(0.25f, 0.85f, 1f, 0.95f);

        Color iconColor = (collectibleType == CollectibleType.Heal)
            ? new Color(0.95f, 1f, 0.95f, 1f)
            : new Color(1f, 0.3f, 0.75f, 1f);

        outerRing = CreateLine("Ring", 0.06f, 15, loop: true, ringColor);
        iconLineA = CreateLine("IconA", 0.09f, 16, loop: false, iconColor);

        if (collectibleType == CollectibleType.Heal)
        {
            iconLineB = CreateLine("IconB", 0.09f, 16, loop: false, iconColor);
        }

        UpdateProceduralPositions();
    }

    private LineRenderer CreateLine(string objName, float width, int sortingOrder, bool loop, Color color)
    {
        GameObject child = new GameObject(objName);
        child.transform.SetParent(transform, false);

        LineRenderer lr = child.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.loop = loop;
        lr.material = proceduralMaterial;
        lr.startWidth = width;
        lr.endWidth = width;
        lr.startColor = color;
        lr.endColor = color;
        lr.sortingOrder = sortingOrder;
        lr.numCapVertices = 4;
        lr.numCornerVertices = 4;
        return lr;
    }

    private void UpdateProceduralPositions()
    {
        Vector3 c = transform.position;
        float r = visualRadius * transform.localScale.x;

        // 1. Dış parlak halka
        int segments = 28;
        outerRing.positionCount = segments;
        float step = 360f / segments;
        for (int i = 0; i < segments; i++)
        {
            float rad = (i * step) * Mathf.Deg2Rad;
            outerRing.SetPosition(i, new Vector3(c.x + Mathf.Cos(rad) * r, c.y + Mathf.Sin(rad) * r, 0f));
        }

        if (collectibleType == CollectibleType.Heal)
        {
            // 2. Can ikonu: Net "+" artı işareti
            float arm = r * 0.52f;
            iconLineA.positionCount = 2;
            iconLineA.SetPosition(0, new Vector3(c.x - arm, c.y, 0f));
            iconLineA.SetPosition(1, new Vector3(c.x + arm, c.y, 0f));

            iconLineB.positionCount = 2;
            iconLineB.SetPosition(0, new Vector3(c.x, c.y - arm, 0f));
            iconLineB.SetPosition(1, new Vector3(c.x, c.y + arm, 0f));
        }
        else
        {
            // 2. Mıknatıs ikonu: Net "U" at nalı şekli
            float w = r * 0.45f;
            float h = r * 0.48f;
            iconLineA.positionCount = 7;
            iconLineA.SetPosition(0, new Vector3(c.x - w, c.y + h, 0f));
            iconLineA.SetPosition(1, new Vector3(c.x - w, c.y - h * 0.25f, 0f));
            iconLineA.SetPosition(2, new Vector3(c.x - w * 0.65f, c.y - h * 0.85f, 0f));
            iconLineA.SetPosition(3, new Vector3(c.x, c.y - h, 0f));
            iconLineA.SetPosition(4, new Vector3(c.x + w * 0.65f, c.y - h * 0.85f, 0f));
            iconLineA.SetPosition(5, new Vector3(c.x + w, c.y - h * 0.25f, 0f));
            iconLineA.SetPosition(6, new Vector3(c.x + w, c.y + h, 0f));
        }
    }

    private void SetVisualsVisible(bool visible)
    {
        if (customSprite != null) customSprite.enabled = visible;
        if (outerRing != null) outerRing.enabled = visible;
        if (iconLineA != null) iconLineA.enabled = visible;
        if (iconLineB != null) iconLineB.enabled = visible;
    }
}
