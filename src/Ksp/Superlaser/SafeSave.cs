using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using FarFutureWeaponry.Core;

namespace FarFutureWeaponry
{
    /// <summary>
    /// Craft at what's left of a destroyed planet, in the save. KSP can't load a save at all if a craft is round a body that isn't there, and
    /// planets' pieces are only there with FFW. So what's written is an orbit that's good without it: where the piece would be; round the whole
    /// planet for Kerbin's fragment or a gas giant's core, or on Kerbin's ground. How it really is goes beside that, and is put back as the
    /// craft is read, if its planet can still be destroyed. (Only the numbers in the file: the game itself doesn't change.)
    /// </summary>
    internal static class SafeSave
    {
        const string AsIs = "FFW_ASIS";
        static readonly string[] Kept = { "sit", "landed", "splashed", "landedAt", "displaylandedAt", "lat", "lon", "alt" };

        internal static bool InstallPatch()
        {
            const BindingFlags S = BindingFlags.Static | BindingFlags.NonPublic;
            // (reading first: nothing's written that couldn't be read back)
            return HarmonyBridge.Prefix(typeof(ProtoVessel).GetConstructor(new[] { typeof(ConfigNode), typeof(Game) }), typeof(SafeSave).GetMethod(nameof(BeforeRead), S))
                && HarmonyBridge.Patch(typeof(ProtoVessel).GetMethod("Save", new[] { typeof(ConfigNode) }), null, typeof(SafeSave).GetMethod(nameof(AfterWrite), S));
        }

        static void BeforeRead(ConfigNode node)
        {
            try { AsItIs(node); } catch (Exception e) { Log.Warn($"superlaser: reading {node?.GetValue("name")}: {e.Message}"); }
        }

        static void AfterWrite(ConfigNode node)
        {
            if (PlanetKill.wrecks.Count == 0) return;
            ConfigNode was = null;
            try { was = node.CreateCopy(); Good(node); }
            catch (Exception e)
            {
                Log.Warn($"superlaser: writing {node?.GetValue("name")}: {e.Message}");
                if (was == null) return;
                node.ClearData(); was.CopyTo(node);      // (as KSP wrote it)
            }
        }

        // ---- Written ----

        static void Good(ConfigNode v)
        {
            ConfigNode o = v.GetNode("ORBIT");
            if (o == null || v.HasNode(AsIs) || !int.TryParse(o.GetValue("REF"), out int r) || r < 0 || r >= FlightGlobals.Bodies.Count) return;
            int own = ChunkBodies.OwnCount, nth = Math.Abs((v.GetValue("pid") ?? "").GetHashCode() % 97);
            CelestialBody b = FlightGlobals.Bodies[r];
            if (r >= own)
            {
                ChunkBodies.State s = ChunkBodies.StateOf(b);
                int round = s?.End?.referenceBody != null ? FlightGlobals.Bodies.IndexOf(s.End.referenceBody) : -1;
                if (round < 0 || round >= own) return;
                Keep(v, o).AddValue("piece", r - own); v.GetNode(AsIs).AddValue("of", s.Name);
                Orbit e = s.End;
                Set(o, "SMA", e.semiMajorAxis); Set(o, "ECC", e.eccentricity); Set(o, "INC", e.inclination); Set(o, "LPE", e.argumentOfPeriapsis); Set(o, "LAN", e.LAN);
                Set(o, "MNA", e.meanAnomalyAtEpoch + 2e-6 * (nth + 1)); Set(o, "EPH", e.epoch); o.SetValue("REF", round.ToString());
                o.RemoveValue("IDENT");      // (Kopernicus's: which body it's round)
                Orbiting(v);
                return;
            }
            if (!PlanetKill.originals.TryGetValue(b.bodyName, out PlanetKill.Original was) || !(was.Fragment || was.Core)) return;
            ConfigNode copy = v.CreateCopy(); int moved = nth, down = 0;
            if (!Whole(copy, copy.GetNode("ORBIT"), b, r, was, ref moved, ref down)) return;
            Keep(v, o).AddValue("at", b.bodyName);
            foreach (string k in Kept) if (copy.HasValue(k)) v.SetValue(k, copy.GetValue(k), true);
            o.ClearValues(); foreach (ConfigNode.Value x in copy.GetNode("ORBIT").values) o.AddValue(x.name, x.value);
        }

        static ConfigNode Keep(ConfigNode v, ConfigNode o)
        {
            ConfigNode k = v.AddNode(AsIs);
            foreach (string n in Kept) if (v.HasValue(n)) k.AddValue(n, v.GetValue(n));
            ConfigNode orbit = k.AddNode("ORBIT"); foreach (ConfigNode.Value x in o.values) orbit.AddValue(x.name, x.value);
            return k;
        }

        internal static void Orbiting(ConfigNode v)
        {
            v.SetValue("sit", "ORBITING", true); v.SetValue("landed", "False", true); v.SetValue("splashed", "False", true); v.SetValue("landedAt", "", true); v.SetValue("displaylandedAt", "", true);
        }

        /// <summary>A craft at what's left of this planet, as it is at the whole one: landed on the KSC's piece, still there; its orbit kept if it
        /// clears the planet, else a round one. False: nothing to change.</summary>
        internal static bool Whole(ConfigNode v, ConfigNode o, CelestialBody b, int at, PlanetKill.Original was, ref int moved, ref int down)
        {
            int.TryParse(o.GetValue("REF"), out int r);
            double air = was.Atmosphere ? was.Fragment ? was.AirDepth : b.atmosphereDepth : 0;
            bool landed = Is(v, "landed") || Is(v, "splashed") || v.GetValue("sit") == "PRELAUNCH";
            if (r == at && landed && was.Fragment)
            {
                KerbinChunk.WholeAgain(b, D(v, "lat"), D(v, "lon"), D(v, "alt"), out double lat, out double lon, out double alt, out bool wet);
                Set(v, "lat", lat); Set(v, "lon", lon); Set(v, "alt", alt);
                if (wet) { v.SetValue("sit", "SPLASHED", true); v.SetValue("landed", "False", true); v.SetValue("splashed", "True", true); }
                Set(o, "SMA", was.Radius * 0.51); Set(o, "ECC", 0.97);      // (KSP works it out again from where it stands)
                down++; return true;
            }
            double top = Core.ChunkPlan.Top(b.bodyName, was.Radius);
            if (r == at && !landed && ResetPlan.Clears(D(o, "SMA"), D(o, "ECC"), top, air, was.Soi)) return false;
            Set(o, "SMA", ResetPlan.Parking(top, air, was.Soi, moved)); Set(o, "ECC", 0); Set(o, "INC", 0); Set(o, "LPE", 0); Set(o, "LAN", 0);
            Set(o, "MNA", moved * 0.05); Set(o, "EPH", Planetarium.GetUniversalTime()); o.SetValue("REF", at.ToString(), true);
            if (r != at) o.RemoveValue("IDENT");
            Orbiting(v);
            moved++;
            return true;
        }

        // ---- Read ----

        /// <summary>A craft from a save, as it was when it was saved.</summary>
        internal static void AsItIs(ConfigNode v)
        {
            if (v == null) return;
            ConfigNode k = v.GetNode(AsIs), o = v.GetNode("ORBIT");
            if (k == null)
            {
                // (saved before 3.46: Kopernicus isn't to look for a piece by name)
                if (o != null && o.HasValue("IDENT") && int.TryParse(o.GetValue("REF"), out int r) && ChunkBodies.Loaded && r >= ChunkBodies.OwnCount) o.RemoveValue("IDENT");
                return;
            }
            ConfigNode orbit = k.GetNode("ORBIT"); string of = k.GetValue("of"), at = k.GetValue("at");
            bool can = o != null && orbit != null && (of != null ? ChunkBodies.Made(of) : at != null && Planets.Fine(at));
            int piece = -1; if (of != null) can &= int.TryParse(k.GetValue("piece"), out piece) && piece >= 0;
            if (can)
            {
                foreach (string n in Kept) if (k.HasValue(n)) v.SetValue(n, k.GetValue(n), true);
                o.ClearValues(); foreach (ConfigNode.Value x in orbit.values) o.AddValue(x.name, x.value);
                if (of != null) { o.SetValue("REF", (ChunkBodies.OwnCount + piece).ToString(), true); o.RemoveValue("IDENT"); }
            }
            else Log.Info($"superlaser: {v.GetValue("name")} was at {of ?? "what was left of " + at}, which isn't there now: where it would be");
            v.RemoveNodes(AsIs);
        }

        internal static bool Is(ConfigNode n, string k) => bool.TryParse(n.GetValue(k), out bool b) && b;
        internal static double D(ConfigNode n, string k) => double.TryParse(n.GetValue(k), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;
        internal static void Set(ConfigNode n, string k, double v) => n.SetValue(k, v.ToString("R", CultureInfo.InvariantCulture), true);
    }
}
