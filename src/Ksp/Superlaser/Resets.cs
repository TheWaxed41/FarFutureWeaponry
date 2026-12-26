using System;
using System.Collections.Generic;
using System.Globalization;
using FarFutureWeaponry.Core;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// Putting planets back one at a time (FFW's toolbar window). Craters alone are filled in at once. A destroyed body is put
    /// back by saving the game without its destruction and loading that, the way KSP's own quickload does: so it goes the very way a
    /// revert does, whatever other mods have made of it. Craft at what was left of it are seen to in that save:
    ///  - landed on the KSC's piece of Kerbin: they stay where they are;
    ///  - in an orbit that misses the whole planet: they keep it;
    ///  - at its pieces, or anywhere else: in a round orbit of it.
    /// The game as it was is kept first, in a save called <see cref="Before"/>.
    /// </summary>
    internal static class Resets
    {
        internal const string Before = "FFW before reset", After = "FFW after reset";

        internal static bool Here => HighLogic.CurrentGame != null && (HighLogic.LoadedSceneIsFlight || HighLogic.LoadedScene == GameScenes.TRACKSTATION || HighLogic.LoadedScene == GameScenes.SPACECENTER);

        /// <summary>The bodies there's anything to put back on: destroyed (true) or only with craters.</summary>
        internal static List<KeyValuePair<string, bool>> List()
        {
            var l = new List<KeyValuePair<string, bool>>();
            foreach (PlanetKill.Wreck w in PlanetKill.wrecks) l.Add(new KeyValuePair<string, bool>(w.Name, true));
            foreach (Blasts.Scar s in Blasts.scars) if (!l.Exists(x => x.Key == s.Body)) l.Add(new KeyValuePair<string, bool>(s.Body, false));
            return l;
        }
        internal static int Marks(string body) { int n = 0; foreach (Blasts.Scar s in Blasts.scars) if (s.Body == body) n++; return n; }

        /// <summary>Why it can't be done just now; null if it can.</summary>
        internal static string Not() => !Here ? "In flight, at the space centre or in the tracking station." : PlanetKill.Breaking ? "Not while a planet's breaking apart." : null;

        internal static void Do(string body)
        {
            if (Not() != null) return;
            if (!PlanetKill.wrecks.Exists(w => w.Name == body))
            {
                int n = Marks(body);
                Blasts.ClearScars(body);        // (its ground's made again at the next frame: Craters.Sync)
                Log.Info($"superlaser: {body}'s {n} craters and marks taken away");
                ScreenMessages.PostScreenMessage($"{body}'s craters are gone.", 5, ScreenMessageStyle.UPPER_CENTER);
                return;
            }
            try { Whole(body); }
            catch (Exception e)
            {
                Log.Warn($"superlaser: putting {body} back: {e}");
                ScreenMessages.PostScreenMessage($"{body} couldn't be put back (see KSP.log).", 6, ScreenMessageStyle.UPPER_CENTER);
            }
        }

        static void Whole(string name)
        {
            CelestialBody b = FlightGlobals.GetBodyByName(name);
            PlanetKill.Wreck wreck = PlanetKill.wrecks.Find(w => w.Name == name);
            if (b == null || !PlanetKill.originals.TryGetValue(name, out PlanetKill.Original was)) throw new InvalidOperationException("not known");
            GameScenes scene = HighLogic.LoadedScene;
            string folder = HighLogic.SaveFolder;
            Game now = HighLogic.CurrentGame.Updated();
            GamePersistence.SaveGame(now, Before, folder, SaveMode.OVERWRITE);
            var root = new ConfigNode(); now.Save(root);
            ConfigNode game = root.GetNode("GAME") ?? throw new InvalidOperationException("the save has no GAME in it");

            // the pieces that are out (last in KSP's list), and which of them go
            int own = FlightGlobals.Bodies.FindIndex(x => ChunkBodies.IsPiece(x)); if (own < 0) own = FlightGlobals.Bodies.Count;
            var gone = new List<bool>();
            for (int i = own; i < FlightGlobals.Bodies.Count; i++) { string n = FlightGlobals.Bodies[i].bodyName; gone.Add(wreck.Pieces.Exists(p => p.Name == n)); }
            foreach (ConfigNode sc in game.GetNodes("SCENARIO"))
            {
                if (sc.GetValue("name") != nameof(PlanetKillScenario)) continue;
                foreach (ConfigNode w in sc.GetNodes("DESTROYED"))
                    foreach (ConfigNode p in w.GetNodes("PIECE"))
                    {
                        string n = p.GetValue("name");
                        // (another body's pieces, flung from this one as it broke: round it again)
                        if (w.GetValue("name") != name && was.MoonOrbits.TryGetValue(n, out var old)) Back(p, n, old.Key, old.Value);
                    }
                Drop(sc, "DESTROYED", "name", name); Drop(sc, "SCAR", "body", name);
            }

            double air = was.Atmosphere ? was.Fragment ? was.AirDepth : b.atmosphereDepth : 0;
            int at = FlightGlobals.Bodies.IndexOf(b), moved = 0, down = 0;
            ConfigNode flight = game.GetNode("FLIGHTSTATE");
            if (flight != null)
                foreach (ConfigNode v in flight.GetNodes("VESSEL"))
                {
                    ConfigNode o = v.GetNode("ORBIT");
                    if (o == null || !int.TryParse(o.GetValue("REF"), out int r)) continue;
                    int to = ResetPlan.Index(r, own, gone);
                    if (to != at && to >= 0) { o.SetValue("REF", to); continue; }
                    bool landed = Is(v, "landed") || Is(v, "splashed") || v.GetValue("sit") == "PRELAUNCH";
                    if (to == at && landed && was.Fragment)
                    {
                        KerbinChunk.WholeAgain(b, D(v, "lat"), D(v, "lon"), D(v, "alt"), out double lat, out double lon, out double alt, out bool wet);
                        Set(v, "lat", lat); Set(v, "lon", lon); Set(v, "alt", alt);
                        if (wet) { v.SetValue("sit", "SPLASHED", true); v.SetValue("landed", "False", true); v.SetValue("splashed", "True", true); }
                        Set(o, "SMA", was.Radius * 0.51); Set(o, "ECC", 0.97);      // (KSP works it out again from where it stands)
                        down++; continue;
                    }
                    if (to == at && !landed && ResetPlan.Clears(D(o, "SMA"), D(o, "ECC"), was.Radius, air, was.Soi)) continue;
                    Set(o, "SMA", ResetPlan.Parking(was.Radius, air, was.Soi, moved)); Set(o, "ECC", 0); Set(o, "INC", 0); Set(o, "LPE", 0); Set(o, "LAN", 0);
                    Set(o, "MNA", moved * 0.05); Set(o, "EPH", Planetarium.GetUniversalTime()); o.SetValue("REF", at, true);
                    v.SetValue("sit", "ORBITING", true); v.SetValue("landed", "False", true); v.SetValue("splashed", "False", true); v.SetValue("landedAt", "", true); v.SetValue("displaylandedAt", "", true);
                    moved++;
                }

            string file = $"{KSPUtil.ApplicationRootPath}saves/{folder}/{After}.sfs";
            root.Save(file);
            Game made = GamePersistence.LoadGame(After, folder, true, false);
            try { System.IO.File.Delete(file); } catch (Exception e) { Log.Info($"superlaser: {After}.sfs stays: {e.Message}"); }
            if (made == null) throw new InvalidOperationException("KSP wouldn't load the save made for it");
            said = $"{name} is whole again." + (moved > 0 ? $" {moved} craft that were at what was left of it are in orbit round it." : "");
            Log.Info($"superlaser: {name} put back: {down} craft still landed, {moved} put in orbit; the game as it was is kept as \"{Before}\"");
            if (scene == GameScenes.FLIGHT) { FlightDriver.StartAndFocusVessel(made, made.flightState.activeVesselIdx); return; }
            GamePersistence.SaveGame(made, "persistent", folder, SaveMode.OVERWRITE);
            made.startScene = scene;
            HighLogic.CurrentGame = made;
            made.Start();
        }

        static string said;
        /// <summary>Once the scene's there again.</summary>
        internal static void Say() { if (said != null) ScreenMessages.PostScreenMessage(said, 8, ScreenMessageStyle.UPPER_CENTER); said = null; }

        static void Back(ConfigNode piece, string name, Orbit o, CelestialBody round)
        {
            foreach (ConfigNode.Value x in PlanetKill.OrbitNode(name, o).values) piece.SetValue(x.name, x.value, true);
            piece.SetValue("round", round.bodyName, true);
        }

        static void Drop(ConfigNode from, string node, string key, string value)
        {
            var keep = new List<ConfigNode>(); foreach (ConfigNode n in from.GetNodes(node)) if (n.GetValue(key) != value) keep.Add(n);
            from.RemoveNodes(node); foreach (ConfigNode n in keep) from.AddNode(n);
        }

        static bool Is(ConfigNode n, string k) => bool.TryParse(n.GetValue(k), out bool b) && b;
        static double D(ConfigNode n, string k) => double.TryParse(n.GetValue(k), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;
        static void Set(ConfigNode n, string k, double v) => n.SetValue(k, v.ToString("R", CultureInfo.InvariantCulture), true);
    }
}
