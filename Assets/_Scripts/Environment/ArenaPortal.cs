using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class ArenaPortal : MonoBehaviour
{
    [Header("Hedef Arena Ayarları")]
    public Transform arenaSpawnPoint;

    [Tooltip("Arena 1'in etrafını saran BoxCollider2D objesini buraya sürükleyin.")]
    public BoxCollider2D arenaBounds;

    public GameObject lobbyObject;
    public GameObject arenaObject;

    [Header("Portal Görsel Halka Ayarları")]
    public bool showPortalRing = true;
    public Color idlePortalColor = new Color(0.25f, 0.85f, 1f, 0.65f);
    public Color waitingTeammateColor = new Color(1f, 0.78f, 0.22f, 0.9f);

    private readonly List<GameObject> playersInPortal = new List<GameObject>();
    private CharacterSelectManager selectManager;
    private bool hasTeleported = false;

    private LineRenderer portalRing;
    private Material ringMat;
    private float portalRadius = 1.2f;
    private float kickPulse = 0f;

    void Start()
    {
        selectManager = FindFirstObjectByType<CharacterSelectManager>();

        if (TryGetComponent<CircleCollider2D>(out CircleCollider2D cc))
        {
            portalRadius = cc.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.y);
        }

        if (showPortalRing)
        {
            CreatePortalRingVisual();
        }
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
        if (ringMat != null) Destroy(ringMat);
    }

    private void HandleKickPulse()
    {
        kickPulse = 0.12f;
    }

    void Update()
    {
        if (hasTeleported) return;

        // 2. oyuncu karakter seçimini tamamlayıp hazır olduğunda veya portala girdiğinde kontrolü sürdür
        if (playersInPortal.Count > 0)
        {
            CheckIfAllPlayersReady();
        }

        UpdatePortalRingVisual();
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (hasTeleported) return;

        if (other.CompareTag("Player") && !playersInPortal.Contains(other.gameObject))
        {
            playersInPortal.Add(other.gameObject);
            CheckIfAllPlayersReady();
        }
    }

    void OnTriggerExit2D(Collider2D other)
    {
        if (playersInPortal.Contains(other.gameObject))
        {
            playersInPortal.Remove(other.gameObject);
        }
    }

    void CheckIfAllPlayersReady()
    {
        if (hasTeleported || selectManager == null) return;

        // İçerideki geçersiz referansları temizle
        for (int i = playersInPortal.Count - 1; i >= 0; i--)
        {
            if (playersInPortal[i] == null || !playersInPortal[i].activeInHierarchy)
                playersInPortal.RemoveAt(i);
        }

        // 2. oyuncu lobide karakter seçme aşamasındaysa (henüz onaylamadıysa) 1. oyuncuyu tek başına ışınlayıp 2. oyuncuyu kilitleme!
        if (selectManager.HasPendingSelectingPlayer)
            return;

        if (selectManager.currentPlayers > 0 && playersInPortal.Count >= selectManager.currentPlayers)
        {
            TeleportToArena();
        }
    }

    void TeleportToArena()
    {
        hasTeleported = true;
        if (portalRing != null) portalRing.enabled = false;

        if (arenaObject != null) arenaObject.SetActive(true);

        int offset = 0;
        foreach (var player in PlayerInput.all)
        {
            if (arenaSpawnPoint != null)
            {
                player.transform.position = arenaSpawnPoint.position + new Vector3(offset * 1.5f, 0, 0);
                offset++;
            }
        }

        if (DynamicCamera.Instance != null && arenaBounds != null)
        {
            DynamicCamera.Instance.SetNewBounds(arenaBounds);
            DynamicCamera.Instance.SnapToMidpoint();
        }

        selectManager.LockLobbyAndStart();
        if (lobbyObject != null) lobbyObject.SetActive(false);

        if (GameManager.Instance != null)
        {
            GameManager.Instance.ChangeState(GameManager.GameState.Playing);
        }

        Debug.Log("Tüm oyuncular Arena 1'e ışınlandı ve kamera yeni sınırlara kilitlendi!");
    }

    private void CreatePortalRingVisual()
    {
        GameObject ringObj = new GameObject("PortalVisualRing");
        ringObj.transform.SetParent(transform, false);

        Shader s = Shader.Find("Sprites/Default");
        ringMat = new Material(s != null ? s : Shader.Find("Unlit/Color"));

        portalRing = ringObj.AddComponent<LineRenderer>();
        portalRing.useWorldSpace = true;
        portalRing.loop = true;
        portalRing.material = ringMat;
        portalRing.startWidth = 0.09f;
        portalRing.endWidth = 0.09f;
        portalRing.sortingOrder = 10;
    }

    private void UpdatePortalRingVisual()
    {
        if (portalRing == null) return;

        kickPulse = Mathf.MoveTowards(kickPulse, 0f, Time.deltaTime * 0.6f);
        bool isWaitingSecondPlayer = playersInPortal.Count > 0 &&
                                     selectManager != null &&
                                     (selectManager.HasPendingSelectingPlayer || playersInPortal.Count < selectManager.currentPlayers);

        Color targetCol = isWaitingSecondPlayer ? waitingTeammateColor : idlePortalColor;
        float breathe = Mathf.Sin(Time.time * (isWaitingSecondPlayer ? 7f : 3f)) * 0.05f;
        float r = portalRadius * (1f + breathe + kickPulse);

        portalRing.startColor = targetCol;
        portalRing.endColor = targetCol;

        const int segs = 40;
        portalRing.positionCount = segs;
        Vector3 c = transform.position;
        float step = 360f / segs;

        for (int i = 0; i < segs; i++)
        {
            float rad = (i * step) * Mathf.Deg2Rad;
            portalRing.SetPosition(i, new Vector3(c.x + Mathf.Cos(rad) * r, c.y + Mathf.Sin(rad) * r, 0f));
        }
    }
}