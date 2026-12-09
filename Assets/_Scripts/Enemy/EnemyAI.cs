using UnityEngine;

public class EnemyAI : MonoBehaviour
{
    public float moveSpeed = 3f;
    public float stoppingDistance = 10f;

    public Transform playerTarget;
    protected Rigidbody2D rb;
    protected float knockbackTimer = 0f;

    protected virtual void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        InvokeRepeating(nameof(FindNearestPlayer), 0f, 0.5f);
    }

    protected void FindNearestPlayer()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");

        float minDistance = Mathf.Infinity;
        Transform nearest = null;

        foreach (GameObject p in players)
        {
            if (!p.activeInHierarchy) continue;

            float dist = Vector2.Distance(transform.position, p.transform.position);
            if (dist < minDistance)
            {
                minDistance = dist;
                nearest = p.transform;
            }
        }

        playerTarget = nearest;
    }

    protected bool EnsureValidTarget()
    {
        if (playerTarget != null && (!playerTarget.gameObject.activeInHierarchy || !playerTarget.CompareTag("Player")))
        {
            FindNearestPlayer();
        }

        return playerTarget != null;
    }

    protected virtual void FixedUpdate()
    {
        if (knockbackTimer > 0)
        {
            knockbackTimer -= Time.fixedDeltaTime;
            return;
        }

        if (!EnsureValidTarget())
        {
            rb.velocity = Vector2.zero;
            return;
        }

        float distance = Vector2.Distance(transform.position, playerTarget.position);
        Vector2 direction = (playerTarget.position - transform.position).normalized;

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
        rb.rotation = angle;

        if (distance > stoppingDistance)
        {
            rb.velocity = direction * moveSpeed;
        }
        else
        {
            rb.velocity = Vector2.zero;
        }
    }

    public virtual void ApplyKnockback(Vector2 force, float duration)
    {
        knockbackTimer = duration;
        rb.velocity = force;
    }
}
