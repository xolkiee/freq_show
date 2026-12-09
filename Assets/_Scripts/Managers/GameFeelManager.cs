using UnityEngine;
using System.Collections;

public class GameFeelManager : MonoBehaviour
{
    public static GameFeelManager Instance;

    [Header("Kamera Sarsıntısı (Screen Shake)")]
    public float shakeDuration = 0.1f;
    public float shakeMagnitude = 0.15f;

    private DynamicCamera dynamicCam;
    private Coroutine activeShakeCoroutine;

    void Awake()
    {
        if (Instance == null) Instance = this;
        dynamicCam = GetComponent<DynamicCamera>();
    }

    void OnEnable()
    {
        GameEvents.OnPlayerDamaged += ApplyGameFeel;
    }

    void OnDisable()
    {
        GameEvents.OnPlayerDamaged -= ApplyGameFeel;
    }

    private void ApplyGameFeel(int playerIndex, int damage)
    {
        ShakeCamera(shakeDuration, shakeMagnitude);
    }

    public void ShakeCamera(float duration, float magnitude)
    {
        if (activeShakeCoroutine != null)
        {
            StopCoroutine(activeShakeCoroutine);
            if (dynamicCam != null) dynamicCam.enabled = true;
        }

        activeShakeCoroutine = StartCoroutine(ScreenShakeRoutine(duration, magnitude));
    }

    private IEnumerator ScreenShakeRoutine(float duration, float magnitude)
    {
        if (dynamicCam != null) dynamicCam.enabled = false;

        float elapsed = 0f;
        Vector3 originalPos = transform.position;

        while (elapsed < duration)
        {
            float x = Random.Range(-1f, 1f) * magnitude;
            float y = Random.Range(-1f, 1f) * magnitude;

            transform.position = new Vector3(originalPos.x + x, originalPos.y + y, originalPos.z);
            elapsed += Time.unscaledDeltaTime;

            yield return null;
        }

        transform.position = originalPos;
        if (dynamicCam != null) dynamicCam.enabled = true;
        activeShakeCoroutine = null;
    }
}