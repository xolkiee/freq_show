// FireTrail.cs
using UnityEngine;
using System.Collections.Generic;

public class FireTrail : MonoBehaviour
{
    private int damage;
    private List<GameObject> burnedEnemies = new List<GameObject>();

    public void Setup(int burnDamage, float lifeTime, float sizeMultiplier = 1f)
    {
        damage = burnDamage;
        if (sizeMultiplier > 0f) transform.localScale *= sizeMultiplier;
        Destroy(gameObject, lifeTime);
    }

    void OnTriggerEnter2D(Collider2D col)
    {
        if (col.CompareTag("Enemy"))
        {
            if (!burnedEnemies.Contains(col.gameObject))
            {
                EnemyHealth enemy = col.GetComponent<EnemyHealth>();
                if (enemy != null)
                {
                    enemy.TakeDamage(damage);
                    burnedEnemies.Add(col.gameObject);
                }
            }
        }
    }
}