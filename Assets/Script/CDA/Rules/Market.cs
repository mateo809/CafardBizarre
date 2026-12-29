using System;
using System.Collections.Generic;
using System.Globalization;

namespace Cafard.Rules
{
    public enum Upgrade { Legs, Lungs, Shell, Jaws, Bag, Antennae, Wings, Haggle }
    public enum Gadget { StinkBomb, Buzzer, Molt, Soda }

    /// <summary>Le marché noir de la Cafaïa, ouvert entre deux nuits.</summary>
    public static class Market
    {
        public const int UpgradeCount = 8;
        public const int GadgetCount = 4;
        public const int MaxStock = 9;

        static readonly int[] UpgradeCost = { 60, 50, 70, 60, 160, 80, 60, 90 };
        static readonly int[] UpgradeMax = { 2, 3, 3, 2, 1, 1, 2, 3 };
        static readonly int[] GadgetCost = { 45, 30, 50, 25 };

        public static int MaxLevel(Upgrade u) => UpgradeMax[(int)u];

        /// <summary>Prix du niveau suivant, ou -1 si l'amélioration est au maximum.</summary>
        public static int Cost(Upgrade u, int level)
            => level >= MaxLevel(u) ? -1 : (int)Math.Round(UpgradeCost[(int)u] * (1.0 + 0.6 * level) / 5.0) * 5;

        public static int Cost(Gadget g) => GadgetCost[(int)g];

        public static float NoiseFactor(int legs) => 1f - 0.25f * legs;
        public static float MaxStamina(int lungs) => 100f + 25f * lungs;
        public static float MaxHealth(int shell) => 100f + 25f * shell;
        public static float WeightFactor(int jaws) => 1f - 0.3f * jaws;
        public static int CarrySlots(int bag) => 1 + bag;
        public static float DashCost(int wings) => 30f - 6f * wings;
        public static float HaggleBonus(int haggle) => 0.08f * haggle;

        /// <summary>Encodage compact pour la synchro réseau et la sauvegarde.</summary>
        public static string Encode(int[] values)
        {
            var parts = new string[values.Length];
            for (int i = 0; i < values.Length; i++) parts[i] = values[i].ToString(CultureInfo.InvariantCulture);
            return string.Join(",", parts);
        }

        public static int[] Decode(string text, int length)
        {
            var values = new int[length];
            if (string.IsNullOrEmpty(text)) return values;
            string[] parts = text.Split(',');
            for (int i = 0; i < length && i < parts.Length; i++)
                if (int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out int v))
                    values[i] = Math.Max(0, v);
            return values;
        }
    }

    public enum ContractKind { SellAny, SellSeafood, SellFruit, SellBig, ComboMax, NoDowns, SellGolden }

    [Serializable]
    public struct Contract
    {
        public ContractKind kind;
        public int target;
        public int progress;
        public int reward;

        public bool Failed => kind == ContractKind.NoDowns && progress > 0;
        public bool Done => kind != ContractKind.NoDowns && progress >= target;
    }

    /// <summary>Petits boulots de la nuit, payés en plus.</summary>
    public static class Contracts
    {
        public const int PerNight = 2;

        public static Contract Make(ContractKind kind, int night, int players)
        {
            int n = Math.Max(1, Math.Min(night, 6));
            int p = Math.Max(1, Math.Min(4, players));
            var c = new Contract { kind = kind, reward = (int)Math.Round((30 + 12 * n) * (0.6 + 0.1 * p) / 5.0) * 5 };
            switch (kind)
            {
                case ContractKind.SellAny: c.target = 4 + p + n; break;
                case ContractKind.SellSeafood: c.target = 2 + p; break;
                case ContractKind.SellFruit: c.target = 2 + (p + 1) / 2; break;
                case ContractKind.SellBig: c.target = 1 + p / 2; break;
                case ContractKind.ComboMax: c.target = p == 1 ? 2 : 4; break;
                case ContractKind.NoDowns: c.target = 1; break;
                case ContractKind.SellGolden: c.target = 1; c.reward += 25; break;
            }
            return c;
        }

        public static List<Contract> Pick(int night, int players, Random random)
        {
            var kinds = new List<ContractKind>((ContractKind[])Enum.GetValues(typeof(ContractKind)));
            var result = new List<Contract>();
            for (int i = 0; i < PerNight; i++)
            {
                int k = random.Next(kinds.Count);
                result.Add(Make(kinds[k], night, players));
                kinds.RemoveAt(k);
            }
            return result;
        }

        public static Contract OnSale(Contract c, LootKind kind, bool golden, int comboSteps)
        {
            switch (c.kind)
            {
                case ContractKind.SellAny: c.progress++; break;
                case ContractKind.SellSeafood: if (Loot.IsSeafood(kind)) c.progress++; break;
                case ContractKind.SellFruit: if (kind == LootKind.Apple || kind == LootKind.Banana) c.progress++; break;
                case ContractKind.SellBig: if (Loot.Price(kind) >= 50) c.progress++; break;
                case ContractKind.ComboMax: c.progress = Math.Max(c.progress, comboSteps); break;
                case ContractKind.SellGolden: if (golden) c.progress++; break;
            }
            if (c.kind != ContractKind.NoDowns) c.progress = Math.Min(c.progress, c.target);
            return c;
        }

        public static Contract OnDowned(Contract c)
        {
            if (c.kind == ContractKind.NoDowns) c.progress++;
            return c;
        }

        /// <summary>Le contrat est-il payé à la fin de la nuit ?</summary>
        public static bool Paid(Contract c) => c.kind == ContractKind.NoDowns ? !c.Failed : c.Done;

        public static string Encode(IList<Contract> list)
        {
            var values = new int[list.Count * 4];
            for (int i = 0; i < list.Count; i++)
            {
                values[i * 4] = (int)list[i].kind;
                values[i * 4 + 1] = list[i].target;
                values[i * 4 + 2] = list[i].progress;
                values[i * 4 + 3] = list[i].reward;
            }
            return Market.Encode(values);
        }

        public static List<Contract> Decode(string text)
        {
            var list = new List<Contract>();
            if (string.IsNullOrEmpty(text)) return list;
            int count = text.Split(',').Length / 4;
            int[] v = Market.Decode(text, count * 4);
            for (int i = 0; i < count; i++)
                list.Add(new Contract { kind = (ContractKind)v[i * 4], target = v[i * 4 + 1], progress = v[i * 4 + 2], reward = v[i * 4 + 3] });
            return list;
        }
    }
}
