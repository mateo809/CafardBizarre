using System.Collections;
using UnityEngine;

public class UIManager : MonoBehaviour
{

    public static UIManager Instance { get; private set; }

    [Header("Canvas (laisser vide = auto-détection au démarrage)")]
    [SerializeField] private Canvas _mainCanvas;

    [Header("Délai entre chaque tentative (secondes)")]
    [SerializeField] private float _retryInterval = 0.1f;

    [Header("Nombre maximum de tentatives (gardé pour la scène, l'attente est désormais sans limite)")]
    [SerializeField] private int _maxRetries = 50;

    private bool _isReady = false;

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (_mainCanvas == null)
        {
            StartCoroutine(FindCanvasWithRetry());
        }
        else
        {
            _isReady = true;
        }
    }

    private IEnumerator FindCanvasWithRetry()
    {
        int retryCount = 0;

        while (this != null)
        {
            Canvas canvas = FindCanvas();

            if (canvas != null)
            {
                _mainCanvas = canvas;
                _isReady = true;
                yield break;
            }

            retryCount++;
            yield return new WaitForSeconds(_retryInterval);
        }
    }

    private static Canvas FindCanvas()
    {
        GameObject go = GameObject.FindWithTag("Canvas");
        if (go != null)
        {
            Canvas c = go.GetComponent<Canvas>();
            if (c != null && go.activeInHierarchy)
                return c;
        }

        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            // Ni un panneau dans le décor, ni un menu temporaire (ceux-là ont un ordre d'affichage positif).
            if (c.gameObject.activeInHierarchy && c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay && c.sortingOrder == 0)
                return c;
        }

        return null;
    }

    public Canvas MainCanvas => _mainCanvas;

    public bool IsReady => _isReady;

    public GameObject InstantiateInCanvas(GameObject prefab)
    {
        if (!_isReady || _mainCanvas == null)
        {
            Debug.LogWarning("[UIManager] InstantiateInCanvas appelé avant que le Canvas soit prêt.");
            return null;
        }

        return Instantiate(prefab, _mainCanvas.transform, false);
    }

    public T InstantiateInCanvas<T>(GameObject prefab) where T : Component
    {
        GameObject go = InstantiateInCanvas(prefab);
        return go != null ? go.GetComponentInChildren<T>() : null;
    }

    public IEnumerator WaitUntilReady(System.Action onReady)
    {
        if (_isReady)
        {
            onReady?.Invoke();
            yield break;
        }

        float elapsed = 0f;
        // Le Canvas n'apparaît qu'après l'intro : on patiente bien plus longtemps qu'elle.
        float timeout = 120f;

        while (!_isReady && elapsed < timeout)
        {
            elapsed += _retryInterval;
            yield return new WaitForSeconds(_retryInterval);
        }

        if (_isReady)
        {
            onReady?.Invoke();
        }
        else
        {
            Debug.LogError("[UIManager] WaitUntilReady : timeout atteint, UIManager jamais prêt.");
        }
    }
}