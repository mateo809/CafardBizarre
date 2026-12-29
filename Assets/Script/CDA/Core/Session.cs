using PurrNet;
using PurrNet.Transports;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Cafard
{
    /// <summary>Quitter proprement une partie : le réseau s'arrête avant le changement de scène.</summary>
    public static class Session
    {
        public const string MenuScene = "LobbySample";
        public const string GameScene = "MainMap";
        public const string WinScene = "Win";
        public const string LoseScene = "Loose";

        /// <summary>Vrai pendant un départ voulu, pour ne pas l'annoncer comme une coupure.</summary>
        public static bool Leaving { get; private set; }

        /// <summary>Clé d'un message à montrer au prochain passage au menu (connexion perdue…).</summary>
        public static string PendingNotice = "";

        public static void GoTo(string scene)
        {
            if (Leaving) return;
            Leaving = true;
            Time.timeScale = 1f;
            CafardInput.Blocked = false;
            if (AudioController.Instance != null) AudioController.Instance.StopAllLoops();

            NetworkManager network = NetworkManager.main;
            if (network != null)
            {
                if (network.clientState != ConnectionState.Disconnected) network.StopClient();
                if (network.serverState != ConnectionState.Disconnected) network.StopServer();
            }
            SceneManager.LoadScene(scene);
        }

        public static void Arrived() => Leaving = false;
    }
}
