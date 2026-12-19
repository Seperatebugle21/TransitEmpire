using System;
using System.Globalization;

namespace TransitEmpire.Simulation
{
    /// <summary>
    /// Formats money and counts. Uses invariant culture so the presentation is identical on every
    /// device; amounts grow to astronomical sizes, so compact suffixes take over above 100,000.
    /// </summary>
    public static class NumberFormat
    {
        public const string Currency = "€";

        private static readonly string[] Suffixes = { "", "K", "M", "B", "T", "Qa", "Qi", "Sx", "Sp", "Oc", "No", "Dc",
            "Ud", "Dd", "Td", "Qad", "Qid", "Sxd", "Spd", "Ocd", "Nod", "Vg", "Uvg", "Dvg" };
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>€1,234 below 100k, then €123.4K, €12.35M ...</summary>
        public static string Money(double amount)
        {
            string sign = amount < 0 ? "-" : "";
            amount = Math.Abs(amount);
            if (amount < 100000d) return sign + Currency + Math.Floor(amount).ToString("#,0", Inv);
            return sign + Currency + Compact(amount);
        }

        /// <summary>Always-compact money, for small labels such as "+€1.2K".</summary>
        public static string MoneyShort(double amount)
        {
            string sign = amount < 0 ? "-" : "";
            amount = Math.Abs(amount);
            if (amount < 10000d) return sign + Currency + Math.Floor(amount).ToString("#,0", Inv);
            return sign + Currency + Compact(amount);
        }

        public static string Compact(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return "∞";
            if (value < 1000d) return Math.Floor(value).ToString("0", Inv);
            int tier = 0;
            while (value >= 1000d && tier < Suffixes.Length - 1)
            {
                value /= 1000d;
                tier++;
            }
            string format = value >= 100d ? "0" : (value >= 10d ? "0.#" : "0.##");
            return value.ToString(format, Inv) + Suffixes[tier];
        }

        public static string Count(double value) => value < 100000d ? Math.Floor(value).ToString("#,0", Inv) : Compact(value);

        public static string Percent(float fraction) => (fraction * 100f).ToString("0", Inv) + "%";

        public static string Distance(float km) => km.ToString("#,0", Inv) + " km";

        public static string Duration(float seconds)
        {
            int s = Math.Max(0, (int)Math.Ceiling(seconds));
            if (s < 60) return s + "s";
            if (s < 3600) return (s / 60) + "m " + (s % 60).ToString("00") + "s";
            return (s / 3600) + "h " + ((s % 3600) / 60).ToString("00") + "m";
        }
    }
}
