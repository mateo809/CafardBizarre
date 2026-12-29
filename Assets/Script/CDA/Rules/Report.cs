using System;
using System.Collections.Generic;
using System.Globalization;

namespace Cafard.Rules
{
    /// <summary>Statistiques d'un cafard pendant la nuit.</summary>
    [Serializable]
    public class RoachStats
    {
        public string name = "Cafard";
        public int sold;        // argent rapporté
        public int items;       // objets vendus
        public int downs;       // fois sur le dos
        public int revives;     // copains retournés
        public int glued;       // pièges à colle
        public int hidden;      // secondes caché
        public int distance;    // mètres parcourus
        public int gadgets;     // gadgets utilisés

        public string Encode() => string.Join("|", new[]
        {
            (name ?? "").Replace("|", " ").Replace(";", " "),
            I(sold), I(items), I(downs), I(revives), I(glued), I(hidden), I(distance), I(gadgets)
        });

        static string I(int v) => v.ToString(CultureInfo.InvariantCulture);

        public static RoachStats Decode(string text)
        {
            var s = new RoachStats();
            string[] p = (text ?? "").Split('|');
            if (p.Length < 9) return s;
            int N(int i) => int.TryParse(p[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0;
            s.name = p[0];
            s.sold = N(1); s.items = N(2); s.downs = N(3); s.revives = N(4);
            s.glued = N(5); s.hidden = N(6); s.distance = N(7); s.gadgets = N(8);
            return s;
        }

        public void Add(RoachStats o)
        {
            sold += o.sold; items += o.items; downs += o.downs; revives += o.revives;
            glued += o.glued; hidden += o.hidden; distance += o.distance; gadgets += o.gadgets;
        }
    }

    public static class Titles
    {
        /// <summary>
        /// Donne à chacun un titre (clé de traduction) là où il a fait mieux que les autres.
        /// Un titre n'est donné qu'une fois, tout le monde repart avec quelque chose.
        /// </summary>
        public static string[] Assign(IList<RoachStats> crew)
        {
            var result = new string[crew.Count];
            var tests = new (string key, Func<RoachStats, int> value, int min)[]
            {
                ("title.baron", s => s.sold, 1),
                ("title.nurse", s => s.revives, 1),
                ("title.doormat", s => s.downs, 2),
                ("title.glue", s => s.glued, 2),
                ("title.ghost", s => s.hidden, 20),
                ("title.engineer", s => s.gadgets, 2),
                ("title.runner", s => s.distance, 150),
                ("title.porter", s => s.items, 1),
            };
            foreach (var test in tests)
            {
                int best = -1;
                for (int i = 0; i < crew.Count; i++)
                    if (result[i] == null && test.value(crew[i]) >= test.min &&
                        (best < 0 || test.value(crew[i]) > test.value(crew[best])))
                        best = i;
                if (best < 0) continue;
                bool top = true;
                for (int i = 0; i < crew.Count; i++)
                    if (test.value(crew[i]) > test.value(crew[best])) top = false;
                if (top) result[best] = test.key;
            }
            for (int i = 0; i < result.Length; i++) result[i] ??= "title.intern";
            return result;
        }
    }

    /// <summary>Campagne enregistrée par l'hôte à la fin de chaque nuit.</summary>
    [Serializable]
    public class CampaignSave
    {
        public const int CurrentVersion = 1;
        public int version = CurrentVersion;
        public int nextNight = 1;
        public int wallet;
        public string upgrades = "";
        public string gadgets = "";
        public bool endless;
        public int totalEarned;

        public bool Usable => version == CurrentVersion && nextNight > 1 && wallet >= 0;
    }
}
