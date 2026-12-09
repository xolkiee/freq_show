using UnityEngine;

public class PlayerExpCollector : MonoBehaviour
{
    private Collider2D bodyCollider;

    void Awake()
    {
        // Yalnızca ana oyuncu gövdesindeki collider ile temas eden EXP taşlarını topla
        // (Alt objelerdeki aura, kalkan vb. trigger collider'ların XP toplama alanını büyütmesini engeller)
        bodyCollider = GetComponent<Collider2D>();
    }

    void OnTriggerEnter2D(Collider2D col)
    {
        if (!col.CompareTag("ExpGem")) return;

        if (bodyCollider != null && !col.IsTouching(bodyCollider))
            return;

        TryCollectGem(col);
    }

    void OnTriggerStay2D(Collider2D col)
    {
        // Taş önce dış bir alt-collider'a değip sonra oyuncu gövdesine ulaştıysa gövdeye değdiği an toplansın
        if (!col.CompareTag("ExpGem")) return;

        if (bodyCollider != null && !col.IsTouching(bodyCollider))
            return;

        TryCollectGem(col);
    }

    private void TryCollectGem(Collider2D col)
    {
        if (col.TryGetComponent<ExpGem>(out ExpGem gem))
        {
            if (TeamExperienceManager.Instance != null)
            {
                TeamExperienceManager.Instance.AddExp(gem.expValue);
            }

            Destroy(col.gameObject);
        }
    }
}