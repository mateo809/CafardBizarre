using System;

namespace Cafard.Rules
{
    public enum LootKind { Apple, Banana, Sandwich, Shrimp, Fish, Puffer, Octopus, Shark }

    /// <summary>Tables de butin : le plus rare apparaît surtout au fond du bureau.</summary>
    public static class Loot
    {
        public const float GoldenMultiplier = 3f;

        static readonly int[] Prices = { 10, 25, 50, 20, 30, 55, 65, 300 };
        static readonly int[] NearWeights = { 26, 18, 8, 26, 18, 3, 1, 0 };
        static readonly int[] FarWeights = { 4, 8, 14, 14, 26, 16, 15, 3 };

        public static int Price(LootKind kind) => Prices[(int)kind];
        public static bool IsSeafood(LootKind kind) => kind >= LootKind.Shrimp;

        /// <param name="depth">0 = près de la sortie, 1 = au fond du bureau.</param>
        public static float Weight(LootKind kind, float depth)
        {
            depth = Math.Max(0f, Math.Min(1f, depth));
            return NearWeights[(int)kind] * (1f - depth) + FarWeights[(int)kind] * depth;
        }

        public static LootKind Pick(float depth, double roll01)
        {
            float total = 0f;
            for (int i = 0; i < Prices.Length; i++) total += Weight((LootKind)i, depth);
            double cursor = roll01 * total;
            for (int i = 0; i < Prices.Length; i++)
            {
                cursor -= Weight((LootKind)i, depth);
                if (cursor < 0) return (LootKind)i;
            }
            return LootKind.Fish;
        }

        public static float ExpectedPrice(float depth)
        {
            float total = 0f, sum = 0f;
            for (int i = 0; i < Prices.Length; i++)
            {
                float w = Weight((LootKind)i, depth);
                total += w;
                sum += w * Prices[i];
            }
            return sum / total;
        }

        public static float GoldenChance(int night) => Math.Min(0.12f, 0.03f + 0.015f * Math.Max(1, night));

        /// <summary>Prix payé au conteneur.</summary>
        public static int SalePrice(int basePrice, bool golden, bool seafood, NightEvent evt, int comboSteps, float haggle)
        {
            double value = Math.Max(0, basePrice);
            if (golden) value *= GoldenMultiplier;
            if (seafood && evt == NightEvent.FreshTide) value *= 1.25;
            value *= Combo.Multiplier(comboSteps) * (1.0 + haggle);
            return (int)Math.Round(value);
        }
    }
}
