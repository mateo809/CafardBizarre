using PurrNet;
using TMPro;
using UnityEngine;

public class PseudoManager : NetworkBehaviour
{
    [Header("UI Settings")]
    [SerializeField] private GameObject pseudoPrefab;
    [SerializeField] private Vector3 offset = Vector3.up * 2f;
    [SerializeField] private float distanceThreshold = 50f;

    private TextMeshProUGUI _pseudoText;
    private Canvas _pseudoCanvas;
    private Camera _mainCamera;

    public SyncVar<string> playerPseudo = new SyncVar<string>("Player");

    protected override void OnSpawned()
    {
        base.OnSpawned();
        _mainCamera = Camera.main;

        if (isOwner)
        {
            SendPseudoToServerRPC(Cafard.SteamService.PlayerName());
        }
    }

    private void Start()
    {
        if (pseudoPrefab != null)
        {
            GameObject pseudoUI = Instantiate(pseudoPrefab);
            _pseudoCanvas = pseudoUI.GetComponent<Canvas>();
            _pseudoText = pseudoUI.GetComponentInChildren<TextMeshProUGUI>();

            if (_pseudoCanvas != null)
            {
                _pseudoCanvas.renderMode = RenderMode.WorldSpace;
                _pseudoCanvas.transform.SetParent(transform);
                _pseudoCanvas.transform.localPosition = offset;
                _pseudoCanvas.transform.localRotation = Quaternion.identity;
            }
        }
    }

    private void LateUpdate()
    {
        if (_pseudoText != null && !string.IsNullOrEmpty(playerPseudo.value))
        {
            _pseudoText.text = playerPseudo.value;
        }

        // La caméra du joueur n'existe pas encore au moment du spawn.
        if (_mainCamera == null || !_mainCamera.isActiveAndEnabled) _mainCamera = Camera.main;
        if (_pseudoCanvas == null || _mainCamera == null) return;

        if (isOwner)
        {
            _pseudoCanvas.gameObject.SetActive(false);
            return;
        }

        float distanceToPlayer = Vector3.Distance(_mainCamera.transform.position, transform.position);
        if (distanceToPlayer > distanceThreshold)
        {
            _pseudoCanvas.gameObject.SetActive(false);
            return;
        }

        _pseudoCanvas.gameObject.SetActive(true);

        // Faire regarder le texte vers la caméra
        Vector3 directionToCamera = _mainCamera.transform.position - _pseudoCanvas.transform.position;
        _pseudoCanvas.transform.rotation = Quaternion.LookRotation(directionToCamera);

        // Ajouter une rotation de 180° sur l'axe Y pour que le texte soit dans le bon sens
        _pseudoCanvas.transform.Rotate(0, 180f, 0, Space.Self);
    }

    [ServerRpc]
    private void SendPseudoToServerRPC(string pseudo)
    {
        // Une SyncVar n'est écrite que par le serveur ; elle arrive ensuite chez tout le monde, retardataires compris.
        string clean = (pseudo ?? "").Replace("|", " ").Replace(";", " ").Replace("<", " ").Trim();
        playerPseudo.value = clean.Length == 0 ? "Cafard" : clean.Length > 24 ? clean.Substring(0, 24) : clean;
    }

    private void OnDestroy()
    {
        if (_pseudoCanvas != null)
        {
            Destroy(_pseudoCanvas.gameObject);
        }
    }
}