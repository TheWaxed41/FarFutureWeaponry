using System;
using System.Collections.Generic;

namespace FarFutureWeaponry.Core
{
    /// <summary>
    /// The planets and moons that can be destroyed, as they should be. Their pieces, craters and the KSC's fragment are made for just
    /// these: one another mod has resized, renamed, given another surface or taken away is left alone.
    /// </summary>
    public static class PlanetFacts
    {
        public sealed class Fact { public string Name; public double Radius; public bool Gas, Stock; }

        static Fact F(string name, double radius, bool gas = false, bool stock = true) => new Fact { Name = name, Radius = radius, Gas = gas, Stock = stock };
        public static readonly Fact[] All =
        {
            F("Moho", 250000), F("Eve", 700000), F("Gilly", 13000), F("Kerbin", 600000), F("Mun", 200000), F("Minmus", 60000), F("Duna", 320000), F("Ike", 130000),
            F("Dres", 138000), F("Jool", 6000000, true), F("Laythe", 500000), F("Vall", 300000), F("Tylo", 600000), F("Bop", 65000), F("Pol", 44000), F("Eeloo", 210000),
            // Outer Planets Mod's
            F("Sarnus", 5300000, true, false), F("Hale", 6000, false, false), F("Ovok", 26000, false, false), F("Slate", 540000, false, false), F("Tekto", 280000, false, false),
            F("Urlum", 2177000, true, false), F("Polta", 220000, false, false), F("Priax", 74000, false, false), F("Wal", 370000, false, false), F("Tal", 22000, false, false),
            F("Neidon", 2145000, true, false), F("Thatmo", 286000, false, false), F("Nissee", 30000, false, false), F("Plock", 189000, false, false), F("Karen", 85050, false, false),
        };
        public static Fact Of(string name) => Array.Find(All, f => f.Name == name);

        /// <summary>What's wrong with one as it was found; null: nothing.</summary>
        /// <param name="shown">the name it's shown by ("The Mun"); null: not to be judged (another language)</param>
        /// <param name="textures">the texture files other mods have given its surface</param>
        public static string Wrong(Fact f, double radius, bool gas, string shown, IEnumerable<string> textures)
        {
            if (!(Math.Abs(radius - f.Radius) <= f.Radius * 0.01)) return "Different size";
            if (gas != f.Gas) return "Different surface";
            if (shown != null && !SameName(f.Name, shown)) return "Different name";
            if (textures != null) foreach (string t in textures) if (!OwnTexture(t)) return "Different surface";
            return null;
        }

        /// <summary>It's shown by its own name ("The Mun^N" is the Mun).</summary>
        public static bool SameName(string name, string shown)
        {
            int cut = shown.IndexOf('^'); if (cut >= 0) shown = shown.Substring(0, cut);
            shown = shown.Trim();
            if (shown.StartsWith("the ", StringComparison.OrdinalIgnoreCase)) shown = shown.Substring(4);
            return string.Equals(shown, name, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>A texture that leaves a planet looking as it should: KSP's own, Outer Planets Mod's, and Parallax's sharper ones of the same.</summary>
        public static bool OwnTexture(string path)
        {
            path = (path ?? "").Trim().Replace('\\', '/').TrimStart('/');
            if (path.Length == 0 || path.IndexOf('/') < 0) return true;      // (none, or one that comes with KSP)
            foreach (string own in new[] { "BUILTIN/", "Squad/", "SquadExpansion/", "OPM/", "Parallax", "OuterParallax" })
                if (path.StartsWith(own, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>Mods that planets can't be destroyed with at all: Principia works out every planet's path itself (and stops the game
        /// if one goes missing); with Luna Multiplayer the other players' planets would still be there.</summary>
        public static string Clash(IEnumerable<string> assemblies)
        {
            foreach (string a in assemblies)
            {
                if (a == null) continue;
                if (a.IndexOf("principia", StringComparison.OrdinalIgnoreCase) >= 0 || a.IndexOf("ksp_plugin_adapter", StringComparison.OrdinalIgnoreCase) >= 0) return "Principia";
                if (a.Equals("LmpClient", StringComparison.OrdinalIgnoreCase)) return "Luna Multiplayer";
            }
            return null;
        }

        /// <summary>The warning: what's wrong, and with which.</summary>
        public static string Warning(string clash, IList<KeyValuePair<string, string>> wrong)
        {
            if (clash != null) return $"Planets can't be destroyed with {clash}.";
            if (wrong == null || wrong.Count == 0) return null;
            var why = new List<string>(); foreach (var kv in wrong) if (!why.Contains(kv.Value)) why.Add(kv.Value);
            string s = "These planets are missing or changed by another mod. They can't be destroyed, and their fragments aren't loaded.\n";
            foreach (string w in why)
            {
                var names = new List<string>(); foreach (var kv in wrong) if (kv.Value == w) names.Add(kv.Key);
                s += $"\n{w}: {string.Join(", ", names)}";
            }
            return s;
        }
    }
}
