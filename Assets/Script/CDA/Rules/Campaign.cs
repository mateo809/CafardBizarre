using System;

namespace Cafard.Rules
{
    /// <summary>Événements qui changent les règles d'une nuit.</summary>
    public enum NightEvent
    {
        None,
        PowerCut,      // Coupure de courant : tout le monde y voit moins bien
        FreshTide,     // Marée fraîche : plus de poisson, mieux payé
        Inspection,    // Inspection sanitaire : un humain de plus
        GlueNight,     // Dératisation : des pièges à colle partout
        Overtime,      // Heures sup : les humains sont à cran
        SharkDelivery  // Livraison de requin : une pièce énorme, très lourde
    }

    /// <summary>La campagne : la dette envers la Cafaïa grossit chaque nuit.</summary>
    public static class Campaign
    {
        public const int Nights = 5;
        public const float NightSeconds = 300f;
        public const float MarketSeconds = 75f;
        public const float LeaveCountdown = 10f;

        static readonly int[] BaseQuota = { 300, 450, 650, 900, 1250 };
        static readonly float[] CrewFactor = { 0.40f, 0.58f, 0.74f, 0.90f };

        static readonly NightEvent[] Pool =
        {
            NightEvent.PowerCut, NightEvent.FreshTide, NightEvent.Inspection,
            NightEvent.GlueNight, NightEvent.Overtime, NightEvent.SharkDelivery
        };

        public static float Crew(int players) => CrewFactor[Math.Max(1, Math.Min(4, players)) - 1];

        /// <summary>Somme due à la fin de la nuit, arrondie à 5.</summary>
        public static int Quota(int night, int players)
        {
            night = Math.Max(1, night);
            double quota = night <= Nights
                ? BaseQuota[night - 1]
                : BaseQuota[Nights - 1] * Math.Pow(1.15, night - Nights);
            quota *= Crew(players);
            return (int)Math.Min(1000000, Math.Round(quota / 5.0) * 5);
        }

        /// <summary>Nombre d'objets à voler cette nuit.</summary>
        public static int LootCount(int night, int players, NightEvent evt)
        {
            int count = 12 + 5 * Math.Max(1, Math.Min(4, players)) + 2 * Math.Min(Math.Max(1, night), 8);
            if (evt == NightEvent.FreshTide) count += 8;
            return Math.Min(count, 50);
        }

        public static int TrapCount(int night, NightEvent evt)
        {
            int count = Math.Min(2 + Math.Max(1, night), 8);
            return evt == NightEvent.GlueNight ? Math.Min(count + 6, 14) : count;
        }

        /// <summary>Humains supplémentaires, en plus des trois employés du bureau.</summary>
        public static int ExtraHumans(int night, NightEvent evt)
        {
            int extra = night >= 5 ? 2 : night >= 3 ? 1 : 0;
            return evt == NightEvent.Inspection ? extra + 1 : extra;
        }

        /// <summary>Les humains deviennent plus rapides et plus vigilants au fil des nuits.</summary>
        public static float HumanSpeed(int night, NightEvent evt)
        {
            float speed = 1f + 0.04f * Math.Min(Math.Max(1, night) - 1, 8);
            return evt == NightEvent.Overtime ? speed + 0.12f : speed;
        }

        public static float HumanSight(NightEvent evt) => evt == NightEvent.PowerCut ? 0.6f : 1f;

        /// <summary>La première nuit est toujours normale ; un événement ne se répète pas deux nuits de suite.</summary>
        public static NightEvent PickEvent(int night, NightEvent previous, Random random)
        {
            if (night <= 1) return NightEvent.None;
            NightEvent pick;
            do pick = Pool[random.Next(Pool.Length)];
            while (pick == previous);
            return pick;
        }
    }

    /// <summary>Ventes enchaînées : le recéleur paie mieux quand ça tombe vite.</summary>
    public static class Combo
    {
        public const float Window = 14f;
        public const int MaxSteps = 5;

        public static int Next(int current, float secondsSinceLastSale, float bonusWindow = 0f)
            => secondsSinceLastSale <= Window + bonusWindow ? Math.Min(current + 1, MaxSteps) : 0;

        /// <summary>De x1.0 à x1.5.</summary>
        public static float Multiplier(int steps) => 1f + 0.1f * Math.Max(0, Math.Min(MaxSteps, steps));
    }

    /// <summary>Niveau d'alerte des humains (0 à 100).</summary>
    public static class Alert
    {
        public const float DecayPerSecond = 1.6f;
        public const float Spotted = 14f;
        public const float Caught = 20f;
        public const float TrapTriggered = 8f;

        public static int Tier(float alert) => alert >= 75f ? 3 : alert >= 45f ? 2 : alert >= 20f ? 1 : 0;

        /// <summary>Bonus de vitesse et de vue selon le palier.</summary>
        public static float Boost(float alert) => 1f + 0.08f * Tier(alert);
    }
}
