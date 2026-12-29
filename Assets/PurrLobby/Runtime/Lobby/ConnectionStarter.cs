using System.Collections;
using PurrNet;
using PurrNet.Logging;
using PurrNet.Transports;
using PurrNet.Steam;
using UnityEngine;
using Steamworks;

namespace PurrLobby
{
    /// <summary>Lance le réseau à l'arrivée dans la scène de jeu : hôte, invité ou solo hors ligne.</summary>
    public class SteamConnectionStarter : MonoBehaviour
    {
        [Header("Steam Transport")]
        [SerializeField] private SteamTransport _steamTransport;

        private const int MaxAttempts = 12;
        private const float RetryDelay = 2.5f;

        private NetworkManager _networkManager;
        private LobbyDataHolder _lobbyDataHolder;
        private bool _wasConnected;
        private bool _isGuest;

        private void Awake()
        {
            OfflineMode.InMatch = true;
            if (!TryGetComponent(out _networkManager))
                PurrLogger.LogError($"Failed to get {nameof(NetworkManager)} component.", this);
            _lobbyDataHolder = FindFirstObjectByType<LobbyDataHolder>();
        }

        private void OnDestroy()
        {
            OfflineMode.InMatch = false;
            if (_networkManager != null) _networkManager.onClientConnectionState -= OnClientState;
        }

        private void Start()
        {
            if (_networkManager == null) return;

            // Sans salon (scène lancée directement dans l'éditeur, ou bouton Solo) : partie locale.
            bool hasLobby = _lobbyDataHolder != null && _lobbyDataHolder.CurrentLobby.IsValid;
            if (OfflineMode.Active || !hasLobby)
            {
                StartOffline();
                return;
            }

            if (_steamTransport == null)
            {
                PurrLogger.LogError("SteamTransport is not assigned!", this);
                return;
            }
            StartFromLobby();
        }

        private void StartOffline()
        {
            OfflineMode.Active = true;
            _networkManager.transport = gameObject.AddComponent<LocalTransport>();
            _networkManager.StartHost();
        }

        private void StartFromLobby()
        {
            _networkManager.transport = _steamTransport;

            if (!ulong.TryParse(_lobbyDataHolder.CurrentLobby.LobbyId, out ulong lobbyID))
            {
                PurrLogger.LogError("Failed to parse Steam Lobby ID from lobby data.", this);
                OfflineMode.RaiseConnectionLost(false);
                return;
            }

            _steamTransport.address = SteamMatchmaking.GetLobbyOwner(new CSteamID(lobbyID)).ToString();
            if (_lobbyDataHolder.CurrentLobby.IsOwner)
            {
                _networkManager.StartServer();
                StartCoroutine(StartLocalClient());
            }
            else
            {
                _isGuest = true;
                _networkManager.onClientConnectionState += OnClientState;
                StartCoroutine(JoinHost());
            }
        }

        private IEnumerator StartLocalClient()
        {
            float deadline = Time.realtimeSinceStartup + 5f;
            while (_networkManager.serverState != ConnectionState.Connected && Time.realtimeSinceStartup < deadline)
                yield return null;
            _networkManager.StartClient();
        }

        /// <summary>L'hôte charge peut-être encore la carte : on réessaie au lieu d'attendre une durée fixe.</summary>
        private IEnumerator JoinHost()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            for (int attempt = 0; attempt < MaxAttempts && !_wasConnected; attempt++)
            {
                if (_networkManager.clientState == ConnectionState.Disconnected) _networkManager.StartClient();
                yield return new WaitForSecondsRealtime(RetryDelay);
            }
            if (!_wasConnected) OfflineMode.RaiseConnectionLost(false);
        }

        private void OnClientState(ConnectionState state)
        {
            if (!_isGuest) return;
            if (state == ConnectionState.Connected) _wasConnected = true;
            else if (state == ConnectionState.Disconnected && _wasConnected) OfflineMode.RaiseConnectionLost(true);
        }
    }
}
