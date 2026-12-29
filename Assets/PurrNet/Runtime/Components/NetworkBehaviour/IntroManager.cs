using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.UI;

/// <summary>Trois plans de caméra commentés avant la première nuit. Chacun peut la passer.</summary>
public class IntroManager : MonoBehaviour
{
    [Header("Caméra Intro")]
    [SerializeField] private Transform introCameraPivot;

    [Header("Points de caméra")]
    [SerializeField] private Transform cameraPoint1;
    [SerializeField] private Transform cameraPoint2;
    [SerializeField] private Transform cameraPoint3;

    [Header("UI Texte (GameObjects)")]
    [SerializeField] private GameObject cameraText1;
    [SerializeField] private GameObject cameraText2;
    [SerializeField] private GameObject cameraText3;

    [Header("Fade Noir")]
    [SerializeField] private Image blackFadeImage;
    [Tooltip("0 = durée par défaut")]
    [SerializeField] private float blackFadeDuration = 0.6f;

    [Header("Timing")]
    [Tooltip("Durée de chaque plan. 0 = durée par défaut")]
    [SerializeField] private float cameraMoveToPointDuration = 4.5f;

    [Header("Layers à désactiver")]
    [SerializeField] private string[] layersToDisable = { "Player", "Enemy" };

    public GameObject Canvas;

    private const float DefaultShot = 4.5f, DefaultFade = 0.6f;

    private readonly List<GameObject> _disabled = new List<GameObject>();
    private bool _playing;

    public static bool IntroFinished { get; private set; }
    public static bool Skip { get; set; }

    private float Shot => cameraMoveToPointDuration > 0f ? cameraMoveToPointDuration : DefaultShot;
    private float Fade => blackFadeDuration > 0f ? blackFadeDuration : DefaultFade;

    private void Awake()
    {
        // Statiques : sans remise à zéro, la deuxième partie croyait l'intro déjà finie.
        IntroFinished = false;
        Skip = false;
    }

    private void Start()
    {
        SetBlack(1f);
        DisableGameObjects();
        HideAllTexts();
        if (Canvas != null) Canvas.SetActive(false);
        StartCoroutine(PlayIntro());
    }

    private void DisableGameObjects()
    {
        foreach (GameObject obj in FindObjectsByType<GameObject>(FindObjectsSortMode.None))
        {
            if (!obj.activeInHierarchy) continue;
            string layerName = LayerMask.LayerToName(obj.layer);
            if (System.Array.IndexOf(layersToDisable, layerName) < 0) continue;
            _disabled.Add(obj);
            obj.SetActive(false);
        }
    }

    private void HideAllTexts()
    {
        foreach (GameObject text in new[] { cameraText1, cameraText2, cameraText3 })
            if (text != null) text.SetActive(false);
    }

    private IEnumerator PlayIntro()
    {
        _playing = true;
        yield return PlayShot(cameraPoint1, cameraText1);
        yield return PlayShot(cameraPoint2, cameraText2);
        yield return PlayShot(cameraPoint3, cameraText3);
        EndIntro();
    }

    private IEnumerator PlayShot(Transform point, GameObject text)
    {
        if (Skip || point == null || introCameraPivot == null) yield break;

        // Coupe franche derrière le noir, puis lente avancée vers le point.
        Vector3 end = point.position, start = end - point.forward * 1.5f;
        introCameraPivot.rotation = point.rotation;
        if (text != null) text.SetActive(true);

        for (float elapsed = 0f; elapsed < Shot && !Skip; elapsed += Time.deltaTime)
        {
            introCameraPivot.position = Vector3.Lerp(start, end, Mathf.SmoothStep(0f, 1f, elapsed / Shot));
            SetBlack(1f - Mathf.Clamp01(Mathf.Min(elapsed, Shot - elapsed) / Fade));
            yield return null;
        }

        SetBlack(1f);
        if (text != null) text.SetActive(false);
    }

    private void SetBlack(float alpha)
    {
        if (blackFadeImage != null) blackFadeImage.color = new Color(0f, 0f, 0f, alpha);
    }

    private void EndIntro()
    {
        _playing = false;
        IntroFinished = true;
        if (Canvas != null) Canvas.SetActive(true);
        foreach (GameObject obj in _disabled)
            if (obj != null) obj.SetActive(true);
        _disabled.Clear();
        HideAllTexts();
        if (introCameraPivot != null) introCameraPivot.gameObject.SetActive(false);
        if (blackFadeImage != null) blackFadeImage.gameObject.SetActive(false);
    }

    public bool IsIntroPlaying() => _playing;
}
