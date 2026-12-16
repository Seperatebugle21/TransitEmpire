using System.Collections.Generic;
using System.Text;

namespace TransitEmpire.Simulation
{
    /// <summary>
    /// Syllable-based fallback name generator. The curated name database is always used first;
    /// this only kicks in when a save has discovered more cities than the database holds, so the
    /// game can keep expanding indefinitely without ever repeating a name.
    /// </summary>
    public static class NameGenerator
    {
        private static readonly string[] Starts =
        {
            "Al", "Bel", "Cor", "Dra", "El", "Fen", "Gal", "Hal", "Ir", "Jor", "Kal", "Lor", "Mar", "Nor", "Or",
            "Pel", "Quel", "Ros", "Sel", "Tor", "Ul", "Val", "Wyn", "Ys", "Zar", "Ast", "Bran", "Cael", "Dun", "Esk",
            "Fal", "Gry", "Hel", "Ith", "Kes", "Lun", "Mor", "Nev", "Ost", "Pra", "Riv", "Sol", "Tal", "Ves", "Wel",
        };
        private static readonly string[] Middles =
        {
            "a", "e", "i", "o", "u", "ae", "ia", "io", "ar", "en", "or", "el", "an", "ir", "ul", "ev", "am", "is",
        };
        private static readonly string[] Ends =
        {
            "ria", "mont", "dale", "vik", "holm", "wick", "ford", "gard", "ton", "mere", "stad", "port", "haven",
            "ora", "elle", "is", "an", "en", "ar", "oth", "ium", "ova", "ence", "burg", "crest", "fall", "ridge",
        };
        private static readonly string[] ContinentEnds = { "ia", "ara", "ora", "esia", "andis", "eth", "aris", "onia", "umbra" };

        public static string CityName(Rng rng)
        {
            var sb = new StringBuilder();
            sb.Append(rng.Pick(Starts));
            if (rng.Chance(0.55f)) sb.Append(rng.Pick(Middles));
            sb.Append(rng.Pick(Ends));
            return Capitalise(sb.ToString());
        }

        public static string ContinentName(Rng rng)
        {
            var sb = new StringBuilder();
            sb.Append(rng.Pick(Starts));
            sb.Append(rng.Pick(Middles));
            sb.Append(rng.Pick(ContinentEnds));
            return Capitalise(sb.ToString());
        }

        /// <summary>Generates a name not contained in <paramref name="used"/>.</summary>
        public static string UniqueCityName(Rng rng, ICollection<string> used)
        {
            for (int attempt = 0; attempt < 200; attempt++)
            {
                string name = CityName(rng);
                if (!used.Contains(name)) return name;
            }
            // Extremely unlikely: fall back to a numbered name that is guaranteed unique.
            int n = used.Count + 1;
            string fallback;
            do { fallback = CityName(rng) + " " + ToRoman(n++); } while (used.Contains(fallback));
            return fallback;
        }

        private static string Capitalise(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            string lower = s.ToLowerInvariant();
            return char.ToUpperInvariant(lower[0]) + lower.Substring(1);
        }

        private static string ToRoman(int n)
        {
            int[] values = { 1000, 900, 500, 400, 100, 90, 50, 40, 10, 9, 5, 4, 1 };
            string[] numerals = { "M", "CM", "D", "CD", "C", "XC", "L", "XL", "X", "IX", "V", "IV", "I" };
            var sb = new StringBuilder();
            for (int i = 0; i < values.Length; i++)
                while (n >= values[i]) { sb.Append(numerals[i]); n -= values[i]; }
            return sb.ToString();
        }
    }
}
