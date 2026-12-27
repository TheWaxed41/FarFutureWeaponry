using System;
using System.Collections.Generic;
using FarFutureWeaponry.Core;
using KSP.Localization;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// Which planets are as they should be (<see cref="PlanetFacts"/>), looked at as KSP starts, before anything of ours touches them.
    /// One that isn't can't be destroyed, has no pieces made, and is left whole in a save where it was destroyed (which keeps that, for
    /// when it can be again).
    /// </summary>
    internal static class Planets
    {
        static readonly Dictionary<string, string> wrong = new Dictionary<string, string>();
        static bool looked; static string clash;

        /// <summary>It can be destroyed, as far as other mods go.</summary>
        internal static bool Fine(string name) { Look(); return clash == null && PlanetFacts.Of(name) != null && !wrong.ContainsKey(name); }
        /// <summary>For the player; null if there's nothing to warn of.</summary>
        internal static string Warning
        {
            get { Look(); var l = new List<KeyValuePair<string, string>>(); foreach (PlanetFacts.Fact f in PlanetFacts.All) if (wrong.TryGetValue(f.Name, out string w)) l.Add(new KeyValuePair<string, string>(f.Name, w)); return PlanetFacts.Warning(clash, l); }
        }

        internal static void Look()
        {
            if (looked || FlightGlobals.fetch == null || FlightGlobals.Bodies == null || FlightGlobals.Bodies.Count == 0) return;
            looked = true;
            try
            {
                var names = new List<string>();
                foreach (var la in AssemblyLoader.loadedAssemblies) { names.Add(la.name); names.Add(la.dllName); }
                clash = PlanetFacts.Clash(names);
                HarmonyBridge.Init();
                // (without it, craft at a planet's pieces can't be loaded)
                if (clash == null && !HarmonyBridge.Present) clash = "no Harmony installed";
                Dictionary<string, List<string>> given;
                try { given = Textures(); } catch (Exception e) { Log.Warn($"superlaser: what other mods give the planets: {e.Message}"); given = new Dictionary<string, List<string>>(); }
                bool english = Localizer.CurrentLanguage == null || Localizer.CurrentLanguage.StartsWith("en");
                var packs = new HashSet<string>(); foreach (PlanetFacts.Fact f in PlanetFacts.All) if (!f.Stock && FlightGlobals.GetBodyByName(f.Name) != null) packs.Add(f.Pack);
                foreach (PlanetFacts.Fact f in PlanetFacts.All)
                {
                    CelestialBody b = FlightGlobals.GetBodyByName(f.Name);
                    string why;
                    // (another mod's: only if some of that one's are there)
                    if (b == null) { if (!f.Stock && !packs.Contains(f.Pack)) continue; why = "Missing"; }
                    else if (b.orbit == null || b.referenceBody == null || b.referenceBody == b || b.scaledBody == null) why = "Different surface";
                    else
                    {
                        why = PlanetFacts.Wrong(f, b.Radius, b.pqsController == null, english ? Shown(b) : null, given.TryGetValue(f.Name, out var t) ? t : null);
                        if (why == null && f.Name == PlanetKill.Home && FlightGlobals.GetHomeBody() != b) why = "No KSC";
                    }
                    if (why == null) continue;
                    wrong[f.Name] = why;
                    Log.Warn($"superlaser: {f.Name}: {why.ToLowerInvariant()}{(b != null ? $" (radius {b.Radius:N0} m, shown as \"{b.bodyDisplayName}\"{(t0(f.Name) is string p ? ", with " + p : "")})" : "")}: it can't be destroyed, and has no pieces");
                }
                // (every one of them, and nothing else wrong: it's us that have it wrong)
                int there = 0, renamed = 0;
                foreach (PlanetFacts.Fact f in PlanetFacts.All) { if (FlightGlobals.GetBodyByName(f.Name) != null) there++; if (wrong.TryGetValue(f.Name, out string w) && w == "Different name") renamed++; }
                if (renamed > 0 && renamed == there) { Log.Warn("superlaser: every planet's name looks changed: names not gone by"); foreach (PlanetFacts.Fact f in PlanetFacts.All) if (wrong.TryGetValue(f.Name, out string w) && w == "Different name") wrong.Remove(f.Name); }
                string t0(string n) { if (given.TryGetValue(n, out var l)) foreach (string x in l) if (!PlanetFacts.OwnTexture(x)) return x; return null; }
                if (clash != null) Log.Warn($"superlaser: planets can't be destroyed: {clash}");
                else if (wrong.Count == 0) Log.Info("superlaser: every planet is as it should be");
            }
            catch (Exception e) { clash = "an error (see KSP.log)"; Log.Error($"superlaser: looking at the planets: {e}"); }
        }

        // The name it's shown by; null if that can't be told.
        static string Shown(CelestialBody b)
        {
            string s = b.bodyDisplayName;
            if (string.IsNullOrEmpty(s)) return null;
            if (s.StartsWith("#")) s = Localizer.Format(s);
            return string.IsNullOrEmpty(s) || s.Contains("#") ? null : s;
        }

        // The textures Kopernicus configs give each body: its look from afar, and its ground's colours and heights.
        static Dictionary<string, List<string>> Textures()
        {
            var all = new Dictionary<string, List<string>>();
            foreach (ConfigNode k in GameDatabase.Instance.GetConfigNodes("Kopernicus"))
                foreach (ConfigNode body in k.GetNodes("Body"))
                {
                    string name = body.GetValue("name");
                    if (name == null) continue;
                    if (!all.TryGetValue(name, out List<string> l)) all[name] = l = new List<string>();
                    ConfigNode far = body.GetNode("ScaledVersion");
                    foreach (string n in new[] { "Material", "OnDemand" })
                        foreach (string v in new[] { "texture", "mainTex", "_MainTex" })
                            if (far?.GetNode(n)?.GetValue(v) is string t) l.Add(t);
                    ConfigNode mods = body.GetNode("PQS")?.GetNode("Mods");
                    if (mods != null)
                        foreach (string n in new[] { "VertexColorMap", "VertexColorMapBlend", "VertexHeightMap" })
                            foreach (ConfigNode m in mods.GetNodes(n))
                                if (m.GetValue("map") is string t && m.GetValue("enabled")?.ToLowerInvariant() != "false") l.Add(t);
                }
            return all;
        }

        /// <summary>KSP's hooks that saves with destroyed planets need: without them, none can be destroyed.</summary>
        internal static void Hooks(bool ok) { Look(); if (!ok && clash == null) { clash = "this version of KSP (see KSP.log)"; Log.Warn("superlaser: KSP's saves couldn't be hooked: planets can't be destroyed"); } }

        /// <summary>At the main menu: the warning, once for each set of things wrong. (It's always in FFW's settings window.)</summary>
        internal static void Warn()
        {
            string s = Warning ?? "";
            FfwOptions.Load();
            string mark = s.Replace("\n", " ").Trim();
            if (mark == FfwOptions.Warned) return;
            FfwOptions.Warned = mark; FfwOptions.Save();
            if (s.Length == 0) return;
            PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), "FFWPlanets", "Far Future Weaponry", s, "OK", false, HighLogic.UISkin);
        }

        /// <summary>The KSC is where it is in KSP, for Kerbin's fragment to be cut out round it (another mod can move it).</summary>
        internal static bool KscThere(CelestialBody b)
        {
            SpaceCenter c = SpaceCenter.Instance;
            if (c == null || c.cb == null) return true;
            if (c.cb != b) return false;
            Vector3d at = b.GetRelSurfaceNVector(c.Latitude, c.Longitude), own = b.GetRelSurfaceNVector(-0.0972, -74.5577);
            return Vector3d.Dot(at, own) > 0.9998;       // (about a degree)
        }
    }

    /// <summary>Something run every frame that another mod (or we) could break: its errors kept from KSP and other mods, logged a few times, and after
    /// too many on end it's left off till the next scene.</summary>
    internal sealed class Guard
    {
        readonly string what; int row, told; bool off; GameScenes scene;
        const int Most = 300;
        internal Guard(string what) { this.what = what; }
        internal bool On
        {
            get { if (off && scene != HighLogic.LoadedScene) { off = false; row = 0; } return !off; }
        }
        internal void Ok() => row = 0;
        internal void Failed(Exception e)
        {
            if (told < 5) { told++; Log.Error($"{what}: {e}"); }
            if (++row < Most) return;
            off = true; scene = HighLogic.LoadedScene;
            Log.Error($"{what}: failed {Most} times on end: off till the next scene");
        }
        internal void Run(Action a) { if (!On) return; try { a(); row = 0; } catch (Exception e) { Failed(e); } }
    }
}
