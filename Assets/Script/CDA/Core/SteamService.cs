using System.Collections.Generic;
using UnityEngine;
#if STEAMWORKS_NET
using Steamworks;
#endif

namespace Cafard
{
    /// <summary>
    /// Succès et statut Steam. Sans Steam, tout est ignoré et le jeu continue.
    /// Chaque identifiant ci-dessous doit exister à l'identique dans Steamworks (Succès).
    /// </summary>
    public static class SteamService
    {
        public const string FirstSale = "ACH_FIRST_SALE";
        public const string FirstNight = "ACH_FIRST_NIGHT";
        public const string DebtPaid = "ACH_DEBT_PAID";
        public const string Shark = "ACH_SHARK";
        public const string Golden = "ACH_GOLDEN";
        public const string MaxCombo = "ACH_MAX_COMBO";
        public const string Nurse = "ACH_NURSE";
        public const string SelfFlip = "ACH_SELF_FLIP";
        public const string Ghost = "ACH_GHOST_NIGHT";
        public const string Solo = "ACH_SOLO_WIN";
        public const string Endless = "ACH_ENDLESS_10";
        public const string Collector = "ACH_ALL_UPGRADES";

        public static readonly string[] All =
        {
            FirstSale, FirstNight, DebtPaid, Shark, Golden, MaxCombo,
            Nurse, SelfFlip, Ghost, Solo, Endless, Collector
        };

        static readonly HashSet<string> Sent = new HashSet<string>();

        public static bool Available
        {
            get
            {
#if STEAMWORKS_NET
                try { return SteamAPI.IsSteamRunning() && SteamUser.GetSteamID().IsValid(); }
                catch { return false; }
#else
                return false;
#endif
            }
        }

        public static void Unlock(string id)
        {
            if (!Sent.Add(id)) return;
#if STEAMWORKS_NET
            if (!Available) { Sent.Remove(id); return; }
            try
            {
                if (SteamUserStats.GetAchievement(id, out bool owned) && !owned)
                {
                    SteamUserStats.SetAchievement(id);
                    SteamUserStats.StoreStats();
                }
            }
            catch (System.Exception e) { Debug.LogWarning($"[Steam] Succès {id} non envoyé : {e.Message}"); }
#endif
        }

        /// <summary>Texte affiché sous le nom du joueur dans la liste d'amis.</summary>
        public static void SetPresence(string text)
        {
#if STEAMWORKS_NET
            if (!Available) return;
            try { SteamFriends.SetRichPresence("status", text); }
            catch { /* le statut n'est qu'un bonus */ }
#endif
        }

        public static string PlayerName()
        {
#if STEAMWORKS_NET
            if (Available)
            {
                try { return SteamFriends.GetPersonaName(); }
                catch { /* repli ci-dessous */ }
            }
#endif
            return Loc.T("player.default");
        }
    }
}
