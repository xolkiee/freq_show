using UnityEngine;
using System.Collections;

public class GameFeelManager : MonoBehaviour
{

    [Header("Kamera Sars�nt�s� (Screen Shake)")]
    public float shakeDuration = 0.1f;
    public float shakeMagnitude = 0.15f;

    private DynamicCamera dynamicCam;

    void Awake()
    {
        dynamicCam = GetComponent<DynamicCamera>();
    }

    void OnEnable()
    {
        // Radyoyu dinlemeye ba�la (Art�k kimlik ve hasar bilgisi geliyor)
        GameEvents.OnPlayerDamaged += ApplyGameFeel;
    }

    void OnDisable()
    {
        GameEvents.OnPlayerDamaged -= ApplyGameFeel;
    }

    // Radyodan gelen playerIndex'i al�yoruz ama �imdilik ekranda tek kamera oldu�u i�in
    // kim hasar yerse yesin ekran� sall�yoruz. (�leride split-screen yaparsan buras� i�ine yarar)
    private void ApplyGameFeel(int playerIndex, int damage)
    {
        
        StartCoroutine(ScreenShakeRoutine());
    }

   

    private IEnumerator ScreenShakeRoutine()
    {
        if (dynamicCam != null) dynamicCam.enabled = false;

        float elapsed = 0f;
        Vector3 originalPos = transform.position;

        while (elapsed < shakeDuration)
        {
            float x = Random.Range(-1f, 1f) * shakeMagnitude;
            float y = Random.Range(-1f, 1f) * shakeMagnitude;

            transform.position = new Vector3(originalPos.x + x, originalPos.y + y, originalPos.z);
            elapsed += Time.unscaledDeltaTime;

            yield return null;
        }

        transform.position = originalPos;
        if (dynamicCam != null) dynamicCam.enabled = true;
    }
}