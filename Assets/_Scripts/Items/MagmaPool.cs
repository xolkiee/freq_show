// MagmaPool.cs
using UnityEngine;
using System.Collections.Generic;

public class MagmaPool : MonoBehaviour
{
    private int damage;
    private float tickRate = 0.4f;
    private float tickTimer = 0f;
    private HashSet<EnemyHealth> enemiesInPool = new HashSet<EnemyHealth>();

    public void Setup(int poolDamage, float duration, float sizeMultiplier = 1f)
    {
        damage = poolDamage;
        if (sizeMultiplier > 0f) transform.localScale *= sizeMultiplier;
        Destroy(gameObject, duration);
    }

    private void Update()
    {
        tickTimer += Time.deltaTime;
        if (tickTimer >= tickRate)
        {
            tickTimer = 0f;
            enemiesInPool.RemoveWhere(e => e == null || !e.gameObject.activeInHierarchy);

            // HATA ÇÖZÜMÜ: HashSet'in kopyası üzerinde dönüyoruz
            List<EnemyHealth> snapshot = new List<EnemyHealth>(enemiesInPool);
            foreach (var enemy in snapshot)
            {
                if (enemy != null && enemy.gameObject.activeInHierarchy)
                {
                    enemy.TakeDamage(damage);
                }
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Enemy"))
        {
            EnemyHealth health = other.GetComponent<EnemyHealth>();
            if (health != null && !enemiesInPool.Contains(health))
            {
                enemiesInPool.Add(health);
            }
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Enemy"))
        {
            EnemyHealth health = other.GetComponent<EnemyHealth>();
            if (health != null)
            {
                enemiesInPool.Remove(health);
            }
        }
    }
}