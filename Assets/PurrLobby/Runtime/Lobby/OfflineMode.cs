using System;

namespace PurrLobby
{
    /// <summary>État de la session, lisible par le jeu comme par le salon.</summary>
    public static class OfflineMode
    {
        /// <summary>Vrai pour une partie solo : ni Steam ni salon, tout reste sur la machine.</summary>
        public static bool Active;

        /// <summary>Vrai tant que la scène de jeu est chargée.</summary>
        public static bool InMatch;

        /// <summary>L'hôte est injoignable ou la connexion est tombée. L'argument est vrai si l'on avait déjà joué.</summary>
        public static event Action<bool> ConnectionLost;

        public static void RaiseConnectionLost(bool wasConnected) => ConnectionLost?.Invoke(wasConnected);
    }
}
