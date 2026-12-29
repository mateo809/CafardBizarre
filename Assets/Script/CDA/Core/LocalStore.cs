using System;
using System.Collections.Generic;
using System.IO;
using Cafard.Rules;
using UnityEngine;

namespace Cafard
{
    /// <summary>Progression gardée sur le disque : campagne en cours, records, chapeaux débloqués.</summary>
    [Serializable]
    public class Profile
    {
        public int gamesPlayed;
        public int wins;
        public int bestNight;
        public int bestNightMoney;
        public int totalEarned;
        public List<string> hats = new List<string>();
    }

    public static class LocalStore
    {
        static Profile _profile;

        static string CampaignPath => Path.Combine(Application.persistentDataPath, "campagne.json");
        static string ProfilePath => Path.Combine(Application.persistentDataPath, "profil.json");

        public static Profile Profile => _profile ??= Read<Profile>(ProfilePath) ?? new Profile();

        public static void SaveProfile() => Write(ProfilePath, Profile);

        public static CampaignSave LoadCampaign()
        {
            CampaignSave save = Read<CampaignSave>(CampaignPath);
            return save != null && save.Usable ? save : null;
        }

        public static void SaveCampaign(CampaignSave save) => Write(CampaignPath, save);

        public static void ClearCampaign()
        {
            try
            {
                File.Delete(CampaignPath);
                File.Delete(CampaignPath + ".bak");
            }
            catch (Exception e) { Debug.LogWarning("[Sauvegarde] " + e.Message); }
        }

        static T Read<T>(string path) where T : class
        {
            foreach (string candidate in new[] { path, path + ".bak" })
            {
                try
                {
                    if (File.Exists(candidate) && JsonUtility.FromJson<T>(File.ReadAllText(candidate)) is T value)
                        return value;
                }
                catch (Exception e) { Debug.LogWarning($"[Sauvegarde] {candidate} illisible : {e.Message}"); }
            }
            return null;
        }

        /// <summary>Écrit à côté puis remplace, pour ne jamais laisser un fichier à moitié écrit.</summary>
        static void Write(string path, object value)
        {
            try
            {
                string temp = path + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(value, true));
                if (File.Exists(path)) File.Copy(path, path + ".bak", true);
                File.Copy(temp, path, true);
                File.Delete(temp);
            }
            catch (Exception e) { Debug.LogError("[Sauvegarde] Écriture impossible : " + e.Message); }
        }
    }

    /// <summary>Ce que la partie qui commence doit faire, choisi dans le menu.</summary>
    public static class Launch
    {
        public static bool Resume;
        public static bool Endless;
    }

    /// <summary>Résultat de la dernière partie, lu par les scènes de victoire et de défaite.</summary>
    public static class MatchResult
    {
        public static bool Valid;
        public static bool Won;
        public static int Night;
        public static int Earned;
        public static int Quota;
        public static string Reason = "";
        public static string NewHat = "";
        public static List<RoachStats> Crew = new List<RoachStats>();

        public static void Clear()
        {
            Valid = false;
            NewHat = "";
            Reason = "";
            Crew.Clear();
        }
    }
}
