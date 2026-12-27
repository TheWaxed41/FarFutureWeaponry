using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using FarFutureWeaponry.Core;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// A planet's own ground, asked of its terrain for its pieces' faces (<see cref="GroundMap"/>) a few points at a time: it's
    /// slow, and only KSP's main thread can. Kept in PluginData for the next time, by the shape of the terrain it was read from
    /// (so another terrain's isn't taken for it).
    /// </summary>
    internal sealed class GroundSource
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        /// <summary>How high (m from its centre) its ground is, this way (unit, its terrain's frame).</summary>
        public Func<Vector3d, bool, double> At { get; private set; }
        public bool Known => At != null;
        string key; int bad; bool tried;

        internal static string Files => Path.Combine(KSPUtil.ApplicationRootPath, "GameData/FarFutureWeaponry/PluginData");
        string PathOf(string piece) => Path.Combine(Files, $"{piece}-ground-1-{key}.bin");

        // (its terrain mods found: else it'd answer with a bare sphere)
        static readonly FieldInfo pqsMods = typeof(PQS).GetField("mods", Any);
        internal static bool HasMods(PQS pqs) => pqsMods == null ? pqs.isStarted : pqsMods.GetValue(pqs) is Array a && a.Length > 0;

        /// <summary>Its terrain can be asked now. One no ship's been near yet hasn't been set up: it is here, as KSP would (its mods
        /// and what they need: without the second, those read from maps answer from the wrong place on them).</summary>
        public bool Start(CelestialBody b, ChunkField f)
        {
            if (Known) return true;
            PQS pqs = b.pqsController;
            if (pqs == null) return false;
            if (!HasMods(pqs))
            {
                if (tried || b.bodyName == PlanetKill.Home) return false;
                tried = true;
                try
                {
                    typeof(PQS).GetMethod("SetupMods", Any, null, Type.EmptyTypes, null)?.Invoke(pqs, null);
                    typeof(PQS).GetMethod("SetupBuildDelegates", Any, null, new[] { typeof(bool) }, null)?.Invoke(pqs, new object[] { false });
                }
                catch (Exception e) { Log.Warn($"superlaser: {b.bodyName}'s terrain couldn't be set up to be read: {(e.InnerException ?? e).Message}"); }
                if (!HasMods(pqs)) return false;
                Log.Info($"superlaser: {b.bodyName}'s terrain set up, to read its ground");
            }
            // (KSP's own way of asking that counts flattened ground)
            var how = typeof(PQS).GetMethod("GetSurfaceHeight", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(Vector3d), typeof(bool) }, null);
            At = how != null ? (Func<Vector3d, bool, double>)Delegate.CreateDelegate(typeof(Func<Vector3d, bool, double>), pqs, how) : (d, _) => pqs.GetSurfaceHeight(d);
            // (its own ground: not the craters since dug in it)
            Func<Vector3d, bool, double> all = At;
            At = (d, x) => { PQSMod_FFWCrater.Off = true; try { return all(d, x); } finally { PQSMod_FFWCrater.Off = false; } };
            bad = 0;
            var s = new StringBuilder(f.Radius.ToString("R"));
            for (int i = 0; i < 24; i++)
            {
                double r = 0.02 + 0.02 * i, a = i * 2.4;
                f.FromMap(r * Math.Cos(a), r * Math.Sin(a), out double x, out double y, out double z);
                s.Append(' ').Append(At(new Vector3d(x, y, z), true).ToString("0"));
            }
            key = Stable(s.ToString()).ToString("X8");
            return true;
        }

        internal static uint Stable(string s) { unchecked { uint h = 2166136261; foreach (char c in s) h = (h ^ c) * 16777619; return h; } }

        /// <summary>A piece's ground, if it's been kept from this same planet.</summary>
        public void Read(GroundMap into, string piece)
        {
            if (key == null) return;
            try { if (File.Exists(PathOf(piece))) FillFrom(into, PathOf(piece)); }
            catch (Exception e) { Log.Warn($"superlaser: {piece}'s ground, kept: {e.Message}"); }
        }

        static bool FillFrom(GroundMap into, string path)
        {
            byte[] raw = File.ReadAllBytes(path);
            if (raw.Length != into.Count * 4) return false;
            var h = new float[into.Count]; Buffer.BlockCopy(raw, 0, h, 0, raw.Length);
            into.Fill(h);
            return true;
        }

        /// <summary>A piece's ground from the last time any was kept (its planet's terrain never started this session).</summary>
        public static bool Kept(GroundMap into, string piece)
        {
            try
            {
                string kept = null;
                if (Directory.Exists(Files)) foreach (string f in Directory.GetFiles(Files, piece + "-ground-1-*.bin")) if (kept == null || File.GetLastWriteTimeUtc(f) > File.GetLastWriteTimeUtc(kept)) kept = f;
                if (kept == null || !FillFrom(into, kept)) return false;
                Log.Info($"superlaser: {piece}'s ground from {Path.GetFileName(kept)}");
                return true;
            }
            catch (Exception e) { Log.Warn($"superlaser: {piece}'s ground, kept: {e.Message}"); return false; }
        }

        double Ask(ChunkField f, double a, double c)
        {
            f.FromMap(a, c, out double x, out double y, out double z);
            double h = At(new Vector3d(x, y, z), true) - f.Radius;      // (a lump's: over its size on average)
            if (double.IsNaN(h) || Math.Abs(h) > Math.Max(20000, f.Radius)) { h = 0; bad++; }
            return h;
        }

        /// <summary>Goes on asking for a piece's ground, for this long (ms); keeps it once it's all there.</summary>
        public void Gather(GroundMap ground, ChunkField f, double ms, string piece)
        {
            if (!Known || ground.Ready || ms <= 0) return;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (!ground.Ready && sw.Elapsed.TotalMilliseconds < ms)
                for (int i = 0; i < 40 && !ground.Ready; i++)
                    if (ground.Next(out double a, out double c)) ground.Put(Ask(f, a, c));
            if (!ground.Ready) return;
            Log.Info($"superlaser: {piece}'s ground mapped ({ground.Count} points{(bad > 0 ? $", {bad} unreadable" : "")})");
            if (bad > 0) return;
            float[] all = ground.H; string path = PathOf(piece);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    var raw = new byte[all.Length * 4]; Buffer.BlockCopy(all, 0, raw, 0, raw.Length);
                    Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllBytes(path, raw);
                }
                catch (Exception e) { Log.Warn($"superlaser: keeping {piece}'s ground: {e.Message}"); }
            });
        }

        /// <summary>What's missing at once, coarsely (its planet's breaking now); not kept.</summary>
        public void Hurry(GroundMap ground, ChunkField f, string piece)
        {
            if (!Known || ground.Ready) return;
            var sw = System.Diagnostics.Stopwatch.StartNew(); int left = ground.Count - ground.Done;
            ground.Hurry((a, c) => Ask(f, a, c), 4);
            Log.Info($"superlaser: {piece}'s last {left} points of ground read coarsely in {sw.ElapsedMilliseconds} ms (it broke before they were all in)");
        }
    }
}
