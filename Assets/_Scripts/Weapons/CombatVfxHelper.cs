using System.Collections;
using UnityEngine;

public class CombatVfxHelper : MonoBehaviour
{
    private static CombatVfxHelper instance;
    private Material sharedMaterial;

    private static CombatVfxHelper EnsureInstance()
    {
        if (instance == null)
        {
            GameObject go = new GameObject("CombatVfxHelper");
            instance = go.AddComponent<CombatVfxHelper>();
        }
        return instance;
    }

    private Material GetSharedMaterial()
    {
        if (sharedMaterial == null)
        {
            Shader s = Shader.Find("Sprites/Default");
            sharedMaterial = new Material(s != null ? s : Shader.Find("Unlit/Color"));
        }
        return sharedMaterial;
    }

    void OnDestroy()
    {
        if (sharedMaterial != null)
        {
            Destroy(sharedMaterial);
        }
    }

    public static void SpawnLightningBolt(Vector3 startPos, Vector3 endPos)
    {
        CombatVfxHelper helper = EnsureInstance();
        helper.StartCoroutine(helper.LightningRoutine(startPos, endPos));
    }

    public static void SpawnExpandingRing(Vector3 center, float maxRadius, Color color, float duration = 0.24f, float lineWidth = 0.14f)
    {
        CombatVfxHelper helper = EnsureInstance();
        helper.StartCoroutine(helper.ExpandingRingRoutine(center, maxRadius, color, duration, lineWidth));
    }

    private IEnumerator LightningRoutine(Vector3 startPos, Vector3 endPos)
    {
        GameObject boltObj = new GameObject("LightningArcVFX");
        boltObj.transform.SetParent(transform, false);

        LineRenderer lr = boltObj.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.material = GetSharedMaterial();
        lr.sortingOrder = 18;
        lr.numCapVertices = 2;
        lr.numCornerVertices = 2;

        const int segments = 6;
        lr.positionCount = segments;

        Vector2 dir = (endPos - startPos);
        float dist = dir.magnitude;
        Vector2 perp = dist > 0.01f ? new Vector2(-dir.y, dir.x).normalized : Vector2.up;
        float jitterAmount = Mathf.Clamp(dist * 0.12f, 0.08f, 0.42f);

        float duration = 0.14f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float tNorm = Mathf.Clamp01(elapsed / duration);

            lr.SetPosition(0, new Vector3(startPos.x, startPos.y, 0f));
            lr.SetPosition(segments - 1, new Vector3(endPos.x, endPos.y, 0f));

            for (int i = 1; i < segments - 1; i++)
            {
                float lerpT = (float)i / (segments - 1);
                Vector2 basePt = Vector2.Lerp(startPos, endPos, lerpT);
                Vector2 offset = perp * Random.Range(-jitterAmount, jitterAmount);
                lr.SetPosition(i, new Vector3(basePt.x + offset.x, basePt.y + offset.y, 0f));
            }

            float alpha = 1f - tNorm;
            float width = Mathf.Lerp(0.13f, 0.03f, tNorm);
            lr.startWidth = width;
            lr.endWidth = width * 0.7f;

            Color c = Color.Lerp(new Color(0.75f, 0.96f, 1f, alpha), new Color(0.2f, 0.7f, 1f, alpha), tNorm);
            lr.startColor = c;
            lr.endColor = c;

            yield return null;
        }

        if (boltObj != null) Destroy(boltObj);
    }

    private IEnumerator ExpandingRingRoutine(Vector3 center, float maxRadius, Color baseColor, float duration, float startWidth)
    {
        GameObject ringObj = new GameObject("ShockwaveRingVFX");
        ringObj.transform.SetParent(transform, false);

        LineRenderer lr = ringObj.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.loop = true;
        lr.material = GetSharedMaterial();
        lr.sortingOrder = 14;
        lr.numCapVertices = 3;
        lr.numCornerVertices = 3;

        const int segments = 36;
        lr.positionCount = segments;
        float angleStep = 360f / segments;

        float elapsed = 0f;
        float startRadius = Mathf.Min(0.35f, maxRadius * 0.2f);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            // Ease-out genişleme
            float eased = 1f - Mathf.Pow(1f - t, 2.2f);
            float currentRadius = Mathf.Lerp(startRadius, maxRadius, eased);

            for (int i = 0; i < segments; i++)
            {
                float rad = (i * angleStep) * Mathf.Deg2Rad;
                lr.SetPosition(i, new Vector3(
                    center.x + Mathf.Cos(rad) * currentRadius,
                    center.y + Mathf.Sin(rad) * currentRadius,
                    0f
                ));
            }

            float alpha = baseColor.a * (1f - t);
            Color c = new Color(baseColor.r, baseColor.g, baseColor.b, alpha);
            lr.startColor = c;
            lr.endColor = c;

            float w = Mathf.Lerp(startWidth, startWidth * 0.25f, t);
            lr.startWidth = w;
            lr.endWidth = w;

            yield return null;
        }

        if (ringObj != null) Destroy(ringObj);
    }
}
