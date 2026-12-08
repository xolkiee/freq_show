using System;
using System.Collections.Generic;
using UnityEngine;

public class EnemyBulletPool : MonoBehaviour
{
    [Serializable]
    public class BulletPoolEntry
    {
        public string label;              // Örn: Ranged Mermisi, Boss Mermisi
        public GameObject bulletPrefab;   // İlgili mermi prefab'ı
        public int poolSize = 50;         // Oyun başında kaç adet klonlanacağı
    }

    public static EnemyBulletPool Instance;

    [Header("Tüm Mermi Havuzları (Ranged, Boss ve Diğerleri)")]
    [Tooltip("İlk sıraya (Element 0) varsayılan Ranged mermisini koy")]
    public List<BulletPoolEntry> bulletPools = new List<BulletPoolEntry>();

    private Dictionary<GameObject, List<GameObject>> poolDictionary = new Dictionary<GameObject, List<GameObject>>();
    private GameObject defaultPrefab;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    void Start()
    {
        for (int i = 0; i < bulletPools.Count; i++)
        {
            BulletPoolEntry entry = bulletPools[i];
            if (entry.bulletPrefab == null) continue;

            if (i == 0)
                defaultPrefab = entry.bulletPrefab;

            CreatePoolGroup(entry.bulletPrefab, entry.poolSize);
        }
    }

    private List<GameObject> CreatePoolGroup(GameObject prefab, int count)
    {
        GameObject groupFolder = new GameObject("Pool_" + prefab.name);
        groupFolder.transform.SetParent(transform);

        List<GameObject> list = new List<GameObject>();
        for (int i = 0; i < count; i++)
        {
            GameObject obj = Instantiate(prefab, groupFolder.transform);
            obj.SetActive(false);
            list.Add(obj);
        }

        poolDictionary[prefab] = list;
        return list;
    }

    public GameObject GetBullet()
    {
        return GetBullet(defaultPrefab);
    }

    public GameObject GetBullet(GameObject prefab)
    {
        if (prefab == null) prefab = defaultPrefab;
        if (prefab == null) return null;

        if (!poolDictionary.TryGetValue(prefab, out List<GameObject> targetList))
        {
            targetList = CreatePoolGroup(prefab, 30);
        }

        Transform parentFolder = transform.Find("Pool_" + prefab.name);
        Transform targetParent = parentFolder != null ? parentFolder : transform;

        for (int i = 0; i < targetList.Count; i++)
        {
            // Yanlışlıkla silinen slot varsa kendini onarır
            if (targetList[i] == null)
            {
                GameObject replacement = Instantiate(prefab, targetParent);
                replacement.SetActive(false);
                targetList[i] = replacement;
                return replacement;
            }

            if (!targetList[i].activeInHierarchy)
            {
                return targetList[i];
            }
        }

        // Havuzdaki tüm mermiler aynı anda ekrandaysa dinamik olarak genişletir
        GameObject extra = Instantiate(prefab, targetParent);
        extra.SetActive(false);
        targetList.Add(extra);
        return extra;
    }

    /// <summary>
    /// Boss doğduğunda veya öldüğünde ekrandaki tüm aktif düşman mermilerini havuza geri çeker.
    /// </summary>
    public void DeactivateAllBullets()
    {
        foreach (var list in poolDictionary.Values)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].activeInHierarchy)
                {
                    list[i].SetActive(false);
                }
            }
        }
    }
}