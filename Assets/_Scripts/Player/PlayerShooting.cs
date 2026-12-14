using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerShooting : MonoBehaviour
{
    [Header("Silah Ayarları")]
    public GameObject bulletPrefab;
    public Transform firePoint;
    public int baseDamage = 12;
    public float fireRate = 0.35f;
    public float multiShotSpreadAngle = 12f;
    private float nextFireTime;

    [Header("Havuz (Pool) Ayarları")]
    public int poolSize = 60;
    private List<GameObject> bulletPool;

    private PlayerController playerController;
    private PlayerUpgradeManager upgradeManager;
    private PlayerInput playerInput;
    private InputAction shootAction;

    [Header("Pasif Statlar")]
    public int extraDamage = 0;
    public float bulletSizeMultiplier = 1f;
    [Tooltip("Karakterin mermi çıkış hızı çarpanı (Örn: Agile = 1.0, Heavy = 0.85)")]
    public float bulletSpeedMultiplier = 1f;

    void Start()
    {
        playerController = GetComponent<PlayerController>();
        upgradeManager = GetComponent<PlayerUpgradeManager>();
        playerInput = GetComponent<PlayerInput>();

        if (playerInput != null)
        {
            shootAction = playerInput.actions["Shoot"];
        }

        InitializePool();
    }

    void InitializePool()
    {
        bulletPool = new List<GameObject>();
        for (int i = 0; i < poolSize; i++)
        {
            GameObject obj = Instantiate(bulletPrefab);
            obj.SetActive(false);
            bulletPool.Add(obj);
        }
    }

    void Update()
    {
        if (Time.timeScale == 0f) return;

        if (GameManager.Instance != null &&
            (GameManager.Instance.currentState == GameManager.GameState.LevelUp ||
             GameManager.Instance.currentState == GameManager.GameState.GameOver ||
             GameManager.Instance.currentState == GameManager.GameState.Victory))
        {
            return;
        }

        bool isPressingShoot = shootAction != null && shootAction.IsPressed();

        if (isPressingShoot && Time.time >= nextFireTime && !playerController.isDashing)
        {
            nextFireTime = Time.time + fireRate;
            Shoot();
        }
    }

    void Shoot()
    {
        UpgradeLevelData pierceData = upgradeManager.GetUpgradeLevelData(UpgradeID.PiercingBullet);
        int pierceCount = pierceData != null ? (int)pierceData.primaryValue : 0;
        float pierceDamageMult = (pierceData != null && pierceData.secondaryValue > 0f)
            ? pierceData.secondaryValue
            : 1f;

        int ricochetCount = (int)upgradeManager.GetUpgradeValue(UpgradeID.RicochetBullet);

        UpgradeLevelData multiShotData = upgradeManager.GetUpgradeLevelData(UpgradeID.MultiShot);
        int extraBullets = multiShotData != null ? (int)multiShotData.primaryValue : 0;
        float multiShotDamageMult = (multiShotData != null && multiShotData.secondaryValue > 0f)
            ? multiShotData.secondaryValue
            : 1f;

        int finalDamage = Mathf.Max(1, Mathf.RoundToInt((baseDamage + extraDamage) * multiShotDamageMult));

        UpgradeLevelData cannonData = upgradeManager.GetUpgradeLevelData(UpgradeID.Cannonball);
        UpgradeLevelData shrapnelData = upgradeManager.GetUpgradeLevelData(UpgradeID.Shrapnel);
        UpgradeLevelData magmaData = upgradeManager.GetUpgradeLevelData(UpgradeID.MagmaPool);
        UpgradeLevelData lightningData = upgradeManager.GetUpgradeLevelData(UpgradeID.LightningArc);

        int totalBullets = 1 + extraBullets;
        float startAngle = -((totalBullets - 1) * multiShotSpreadAngle) / 2f;

        for (int i = 0; i < totalBullets; i++)
        {
            GameObject bullet = GetPooledBullet();
            if (bullet == null) continue;

            float currentAngle = startAngle + (i * multiShotSpreadAngle);
            Vector2 fireDirection = Quaternion.Euler(0, 0, currentAngle) * transform.up;

            bullet.transform.position = firePoint.position;
            bullet.SetActive(true);

            bullet.GetComponent<Bullet>().Fire(
                fireDirection,
                pierceCount,
                ricochetCount,
                cannonData,
                shrapnelData,
                magmaData,
                lightningData,
                false,
                finalDamage,
                bulletSizeMultiplier,
                pierceDamageMult,
                bulletSpeedMultiplier
            );
        }
    }

    GameObject GetPooledBullet()
    {
        for (int i = 0; i < bulletPool.Count; i++)
        {
            if (!bulletPool[i].activeInHierarchy) return bulletPool[i];
        }

        GameObject extraObj = Instantiate(bulletPrefab);
        extraObj.SetActive(false);
        bulletPool.Add(extraObj);
        return extraObj;
    }
}