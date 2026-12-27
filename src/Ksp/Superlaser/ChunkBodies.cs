using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using FarFutureWeaponry.Core;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>Makes the spare bodies once KSP (and Kopernicus) has made its own, if FFW's settings have them on.</summary>
    [KSPAddon(KSPAddon.Startup.PSystemSpawn, true)]
    public class ChunkBodySpawner : MonoBehaviour
    {
        void Awake()
        {
            DontDestroyOnLoad(this);
            FfwOptions.Load();
            if (!FfwOptions.Pieces) { Log.Info("superlaser: the pieces planets break into are off in FFW's settings: not made"); return; }
            if (PSystemManager.Instance == null) { Log.Warn("superlaser: no solar system to add the planets' pieces to"); return; }
            PSystemManager.Instance.OnPSystemReady.Add(Ready);
        }
        void Ready() { try { ChunkBodies.Make(); } catch (Exception e) { Log.Warn($"superlaser: making the planets' pieces: {e}"); } }
    }

    /// <summary>
    /// The pieces planets and moons break into (<see cref="ChunkPlan"/>), and Kerbin's other two (<see cref="ChunkPiece"/>; its
    /// first is its own body, <see cref="KerbinChunk"/>): celestial bodies in their own right, made as KSP loads and put
    /// away: switched off, and in none of KSP's lists, so neither KSP nor other mods know of them. When their planet breaks (and in
    /// every save where it has) they're brought out (<see cref="Show"/>); reverting puts them away again.
    /// <para>They go at the end of KSP's list of bodies, in the order they came out, which the save keeps
    /// (<see cref="Order"/>), so the numbers saves know bodies by don't change. A save with craft round a piece, loaded with the
    /// pieces off, has them put in orbit where the piece would be (<see cref="Mend"/>).</para>
    /// <para>A planet's go round what it went round: a moon's stay round its planet, until that breaks too (<see cref="Moved"/>).</para>
    /// </summary>
    internal static class ChunkBodies
    {
        /// <summary>What a save keeps of one: the way it was flung, when, its orbit in the end, and how it's turned.</summary>
        internal sealed class State
        {
            public string Name; public Vector3d Kick; public double At, Turn; public Orbit End; public bool Landed;
            public double Leaves = 30000, Drift = 3000;       // (how fast it was flung, and the drift that slows to, m/s)

            public ConfigNode Save()
            {
                ConfigNode n = PlanetKill.OrbitNode(Name, End); n.name = "PIECE";
                n.AddValue("kick", $"{Kick.x:R},{Kick.y:R},{Kick.z:R}"); n.AddValue("at", At.ToString("R")); n.AddValue("turn", Turn.ToString("R"));
                n.AddValue("leaves", Leaves.ToString("R")); n.AddValue("drift", Drift.ToString("R"));
                if (End.referenceBody != null) n.AddValue("round", End.referenceBody.bodyName);
                return n;
            }

            public static State Load(ConfigNode n, CelestialBody parent)
            {
                double D(string s) => double.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
                try
                {
                    string[] k = n.GetValue("kick").Split(',');
                    if (n.HasValue("round") && FlightGlobals.GetBodyByName(n.GetValue("round")) is CelestialBody round) parent = round;
                    var s = new State { Name = n.GetValue("name").Replace("Kerbinx0", "Kerbin-0"), Kick = new Vector3d(D(k[0]), D(k[1]), D(k[2])), At = D(n.GetValue("at")), Turn = D(n.GetValue("turn")), End = PlanetKill.OrbitFrom(n, parent) };
                    if (n.HasValue("leaves")) { s.Leaves = D(n.GetValue("leaves")); s.Drift = D(n.GetValue("drift")); }
                    return s.End != null ? s : null;
                }
                catch (Exception e) { Log.Warn($"superlaser: a piece in the save: {e.Message}"); return null; }
            }
        }

        // A planet with pieces: what they share.
        sealed class Broken
        {
            public string Name; public ChunkPlan Plan;                   // (no plan: Kerbin)
            public readonly List<Piece> Pieces = new List<Piece>();
            public GroundSource Ground = new GroundSource(); public OwnLook Look;
            public volatile ChunkField[] Fields; public Thread Making;     // (their shapes: worked out in the background)
            public CelestialBody Body => FlightGlobals.GetBodyByName(Name);
        }
        static readonly List<Broken> planets = new List<Broken>();
        static Broken PlanetOf(string name) => planets.Find(p => p.Name == name);
        static readonly List<Piece> none = new List<Piece>();
        static List<Piece> PiecesOf(string planet) => PlanetOf(planet)?.Pieces ?? none;

        sealed class Piece
        {
            public Broken Of; public ChunkPiece P; public CelestialBody Body; public PQS Pqs; public GameObject Far; public PQSMod_CelestialBodyTransform Link; public ScaledSpaceFader Fader;
            public bool Shown, Built; public State Now; public float WakeAt;       // (WakeAt: when its terrain is switched on; 0: it is)
            public ChunkField Field; public GroundMap Ground; public string Key;      // (Key: what its files were made from)
            public Quaternion Turn = Quaternion.identity;
            public Material Near, Loose, FarMat; public Texture2D Map; public Mesh FarMesh;
            public volatile KerbinChunk.MapData MapReady; public volatile KerbinChunk.ScaledData MeshReady; public bool MapAsked, MeshAsked;
            public readonly List<GameObject> Rocks = new List<GameObject>(); public readonly List<Mesh> RockMeshes = new List<Mesh>();
        }
        static readonly List<Piece> all = new List<Piece>();
        const float MeshRadius = 1000;

        /// <summary>It's one of them, still on its way out.</summary>
        internal static bool Flying(CelestialBody b) => all.Exists(p => p.Shown && p.Body == b && p.Now != null && !p.Now.Landed);
        /// <summary>They were made when KSP started.</summary>
        internal static bool Loaded => all.Count > 0;
        /// <summary>How many of KSP's bodies aren't pieces: they come first.</summary>
        internal static int OwnCount { get { int n = FlightGlobals.Bodies.Count; foreach (Piece x in all) if (x.Shown) n--; return n; } }
        /// <summary>This piece can be brought out.</summary>
        internal static bool Made(string name) => all.Exists(p => p.P.Name == name) && Planets.Fine(all.Find(p => p.P.Name == name).Of.Name);
        internal static State StateOf(CelestialBody b) => all.Find(p => p.Shown && ReferenceEquals(p.Body, b))?.Now;
        internal static bool IsPiece(CelestialBody b) => b != null && all.Exists(p => p.Shown && ReferenceEquals(p.Body, b));
        internal static CelestialBody BodyOf(string name) => all.Find(p => p.Shown && p.P.Name == name)?.Body;
        /// <summary>This one breaks into pieces that are all bodies of ours: its own goes (not Kerbin, whose own body is one of them).</summary>
        internal static bool Breaks(string planet) => FfwOptions.Pieces && PlanetOf(planet)?.Plan != null && PlanetOf(planet).Pieces.Count > 0;

        // ---- Made as KSP loads ----

        internal static void Make()
        {
            if (Loaded) return;
            PSystemBody like = Find(PSystemManager.Instance.systemPrefab.rootBody, b => b.celestialBody.bodyName == "Mun") ?? Find(PSystemManager.Instance.systemPrefab.rootBody, b => !b.celestialBody.atmosphere && !b.celestialBody.ocean);
            if (like == null) { Log.Warn("superlaser: no airless body to make the planets' pieces from"); return; }
            var took = System.Diagnostics.Stopwatch.StartNew();
            Make(PlanetKill.Home, null, ChunkPiece.Kerbin, like);
            foreach (ChunkPlan p in ChunkPlan.All) Make(p.Planet, p, p.Pieces(), like);
            Log.Info($"superlaser: {all.Count} spare bodies made for the pieces of {planets.Count} planets and moons in {took.ElapsedMilliseconds} ms, put away until they break");
        }

        static void Make(string name, ChunkPlan plan, ChunkPiece[] pieces, PSystemBody like)
        {
            CelestialBody home = FlightGlobals.GetBodyByName(name);
            if (!Planets.Fine(name)) return;      // (said by Planets)
            foreach (ChunkPiece p in pieces) if (FlightGlobals.GetBodyByName(p.Name) != null) { Log.Warn($"superlaser: another mod has a body called {p.Name}: {name} breaks without pieces"); return; }
            if (home == null || home.pqsController == null || home.orbit == null || home.referenceBody == null) { if (plan == null || plan.Stock) Log.Info($"superlaser: no {name} here: no pieces of it made"); return; }
            var of = new Broken { Name = name, Plan = plan, Look = plan != null ? new OwnLook(name) : null };
            foreach (ChunkPiece p in pieces)
            {
                Piece x = null;
                try { x = MakeOne(p, like, home); }
                catch (Exception e) { Log.Warn($"superlaser: making {p.Name}: {e}"); }
                if (x == null) break;
                x.Of = of; of.Pieces.Add(x);
            }
            // (all of them, or none)
            if (of.Pieces.Count < pieces.Length) { Log.Warn($"superlaser: {name}'s pieces couldn't all be made: it breaks as before"); return; }
            planets.Add(of); all.AddRange(of.Pieces);
        }

        static PSystemBody Find(PSystemBody at, Predicate<PSystemBody> yes)
        {
            if (at == null) return null;
            if (at.celestialBody != null && at.pqsVersion != null && yes(at)) return at;
            foreach (PSystemBody c in at.children) { PSystemBody f = Find(c, yes); if (f != null) return f; }
            return null;
        }

        static Piece MakeOne(ChunkPiece p, PSystemBody like, CelestialBody home)
        {
            CelestialBody parent = home.referenceBody;
            // (as KSP makes its own: PSystemManager.SpawnBody)
            OrbitDriver from = like.celestialBody.GetComponent<OrbitDriver>();
            CelestialBody was = from.orbit.referenceBody;
            CelestialBody cb;
            from.orbit.referenceBody = parent;          // (it adds itself to this one's moons as it's made)
            try { cb = UnityEngine.Object.Instantiate(like.celestialBody); }
            finally { from.orbit.referenceBody = was; }
            // (by reference: KSP's bodies are equal if their names are, and this one's still called what it was copied from. Remove(cb)
            // took the real Mun off Kerbin's moons, and KSP then had no ship stay round it)
            parent.orbitingBodies.RemoveAll(c => ReferenceEquals(c, cb));
            GameObject go = cb.gameObject;
            go.name = p.Name;
            go.transform.parent = home.transform.parent;
            OrbitRenderer line = go.GetComponent<OrbitRenderer>();
            if (line != null) UnityEngine.Object.DestroyImmediate(line);
            var x = new Piece { P = p, Body = cb };
            cb.orbitingBodies = new List<CelestialBody>();
            cb.bodyName = p.Name; cb.bodyDisplayName = p.Name + "^N"; cb.bodyAdjectiveDisplayName = p.Name;
            cb.bodyDescription = $"A piece of {p.Planet}, about {p.Mass * 100:0}% of it, broken off by a superlaser.";
            cb.isHomeWorld = false; cb.atmosphere = false; cb.atmosphereDepth = 0; cb.ocean = false; cb.BiomeMap = null;
            cb.inverseRotation = false; cb.tidallyLocked = false; cb.rotates = true; cb.solarRotationPeriod = false; cb.rotationPeriod = p.Day;
            OrbitDriver drive = cb.orbitDriver;
            drive.orbit = new Orbit(0, 0, home.orbit.semiMajorAxis, 0, 0, 0, 0, parent);
            drive.celestialBody = cb;
            LineLike(cb, home);

            // its terrain: KSP's, with none of the body's own it was made from
            PQS pqs = UnityEngine.Object.Instantiate(like.pqsVersion);
            x.Pqs = pqs;
            pqs.name = p.Name;
            pqs.transform.parent = cb.transform; pqs.transform.localPosition = Vector3.zero; pqs.transform.localRotation = Quaternion.identity;
            pqs.isAlive = false;
            var gone = new List<GameObject>();
            foreach (PQSMod m in pqs.GetComponentsInChildren<PQSMod>(true))
            {
                if (m == null || m.GetType() == typeof(PQSMod_CelestialBodyTransform) || m.GetType() == typeof(PQSMod_QuadMeshColliders)) continue;
                if (m is PQSSurfaceObject && m.gameObject != pqs.gameObject) gone.Add(m.gameObject);      // (its monuments)
                else UnityEngine.Object.DestroyImmediate(m);
            }
            // (Kopernicus's scatters: they fail without their body's land control)
            foreach (MonoBehaviour m in pqs.GetComponentsInChildren<MonoBehaviour>(true))
                if (m != null && (m.GetType().FullName ?? "").Contains("ModularScatter")) UnityEngine.Object.DestroyImmediate(m);
            foreach (GameObject g in gone) if (g != null) UnityEngine.Object.DestroyImmediate(g);
            foreach (PQS child in pqs.GetComponentsInChildren<PQS>(true)) if (child != null && child != pqs) UnityEngine.Object.DestroyImmediate(child.gameObject);
            x.Link = pqs.GetComponentInChildren<PQSMod_CelestialBodyTransform>(true);
            if (x.Link == null) { UnityEngine.Object.Destroy(go); Log.Warn($"superlaser: {p.Name}: no terrain link"); return null; }
            x.Link.secondaryFades = new PQSMod_CelestialBodyTransform.AltitudeFade[0];
            if (x.Link.planetFade != null) x.Link.planetFade.secondaryRenderers = new List<GameObject>();
            x.Link.highQualityShaderDeactivateAltitude = -1; x.Link.forceActivate = false;
            PQS kerbin = home.pqsController;
            pqs.minLevel = kerbin.minLevel; pqs.maxLevel = kerbin.maxLevel; pqs.minDetailDistance = kerbin.minDetailDistance; pqs.maxDetailDistance = kerbin.maxDetailDistance;
            pqs.mapOcean = false;
            if (FlightCamera.fetch != null) { pqs.SetTarget(FlightCamera.fetch.transform); pqs.SetSecondaryTarget(FlightCamera.fetch.transform); }
            cb.pqsController = pqs;

            // its look from far off and on the map
            var far = x.Far = new GameObject(p.Name) { layer = 10 };
            far.AddComponent<MeshFilter>();
            far.AddComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("KSP/Diffuse") ?? Shader.Find("Diffuse")) { color = new Color(0.3f, 0.3f, 0.29f) };
            far.AddComponent<SphereCollider>().radius = MeshRadius * 0.5f;
            x.Fader = far.AddComponent<ScaledSpaceFader>();
            x.Fader.celestialBody = cb; x.Fader.floatName = "_PlanetOpacity";
            cb.MapObject = ScaledMovement.Create(p.Name, cb, far);
            cb.scaledBody = far;
            // (put away before anything of it starts)
            go.SetActive(false); far.SetActive(false);
            return x;
        }

        // Its orbit line and icon in its planet's own colours, seen from as far off. (KSP takes them from here as a line's made.)
        static void LineLike(CelestialBody b, CelestialBody home)
        {
            var data = new OrbitRendererData(b) { orbitColor = Color.grey * 0.5f, lowerCamVsSmaRatio = 0.03f, upperCamVsSmaRatio = 25f };
            FieldInfo node = typeof(OrbitRendererData).GetField("nodeColor", Any);
            object its = Color.grey;
            if (PSystemManager.OrbitRendererDataCache.TryGetValue(home, out OrbitRendererData of) && of != null)
            {
                data.orbitColor = of.orbitColor; data.lowerCamVsSmaRatio = of.lowerCamVsSmaRatio; data.upperCamVsSmaRatio = of.upperCamVsSmaRatio;
                its = node?.GetValue(of) ?? its;
            }
            else Log.Info($"superlaser: {home.bodyName}'s orbit line's colour isn't known: its pieces' are grey");
            node?.SetValue(data, its);
            PSystemManager.OrbitRendererDataCache[b] = data;
        }
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        // ---- Getting ready, before a planet breaks ----

        // (its key: what its files were made from)
        static bool Shape(Piece x, CelestialBody home, bool wait)
        {
            ChunkPlan plan = x.Of.Plan;
            string key = plan == null ? KerbinChunk.KeyOf(home) : plan.Planet + " as planned, 1";
            if (x.Field != null && x.Key == key) return true;
            ChunkField f;
            if (plan == null) f = x.P.Field(KerbinChunk.FieldFor(home));
            else
            {
                Shapes(x.Of, home);
                if (x.Of.Fields == null) { if (!wait) return false; x.Of.Making.Join(); }
                if (x.Of.Fields == null) throw new InvalidOperationException("no shapes for " + plan.Planet);
                f = x.Of.Fields[x.P.Number - 1];
            }
            x.Key = key; x.Field = f;
            x.Ground = null; x.MapAsked = x.MeshAsked = x.Built = false; x.MapReady = null; x.MeshReady = null;
            if (x.Map != null) { UnityEngine.Object.Destroy(x.Map); x.Map = null; }
            return true;
        }

        static void Shapes(Broken of, CelestialBody home)
        {
            if (of.Fields != null || of.Making != null) return;
            PlanetKill.HomeWas(home, out double r, out _);
            if (home.pqsController != null) r = home.pqsController.radius;
            of.Making = new Thread(() =>
            {
                try { of.Fields = of.Plan.Fields(r); }
                catch (Exception e) { Log.Warn($"superlaser: working out {of.Name}'s pieces: {e}"); }
            }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal };
            of.Making.Start();
        }

        /// <summary>The planet's ground can be read: true if so.</summary>
        static GroundSource GroundOf(Piece x, CelestialBody home)
        {
            if (x.Of.Plan == null) { KerbinChunk.KnowGround(home); return KerbinChunk.Source; }
            return x.Of.Ground.Start(home, x.Of.Fields[0]) ? x.Of.Ground : null;
        }

        /// <summary>This planet's pieces' shapes, and its ground on their faces, for this long (ms); true once it's all there.</summary>
        internal static bool Gather(CelestialBody home, double ms, bool hit)
        {
            if (home == null || !FfwOptions.Pieces) return true;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            foreach (Piece x in PiecesOf(home.bodyName))
            {
                if (x.Shown) continue;
                if (!Shape(x, home, false)) return false;
                if (x.Ground == null || !x.Ground.Ready)
                {
                    GroundSource from = GroundOf(x, home);
                    if (from == null) return false;
                    if (x.Ground == null) { x.Ground = new GroundMap(x.Field); from.Read(x.Ground, x.P.Name); }
                    if (!KerbinChunk.Active || x.Of.Plan != null) from.Gather(x.Ground, x.Field, ms - sw.Elapsed.TotalMilliseconds, x.P.Name);
                    if (!x.Ground.Ready) return false;
                }
                if (hit) Bake(x);
            }
            return true;
        }

        /// <summary>It's been struck: its colours, while it's there to take them from.</summary>
        internal static void Struck(CelestialBody b)
        {
            if (!Breaks(b.bodyName)) return;
            Shapes(PlanetOf(b.bodyName), b);
            try { PlanetOf(b.bodyName).Look.Take(b); } catch (Exception e) { Log.Warn($"superlaser: {b.bodyName}'s colours: {e.Message}"); }
        }

        // Its map and its mesh for far off, made in the background.
        static void Bake(Piece x)
        {
            ChunkField f = x.Field;
            if (x.Ground != null && x.Ground.Ready) f.Ground = x.Ground;
            if (!x.MapAsked && FfwShaders.ChunkTerrain != null)
            {
                x.MapAsked = true;
                KerbinChunk.StartMap(f, x.P.Name, x.Key, d => { if (x.Field == f) x.MapReady = d; });
            }
            if (!x.MeshAsked)
            {
                x.MeshAsked = true;
                Quaternion turn = x.Turn;
                new Thread(() =>
                {
                    try { KerbinChunk.ScaledData d = KerbinChunk.Build(f, MeshRadius, turn); if (x.Field == f) x.MeshReady = d; }
                    catch (Exception e) { Log.Warn($"superlaser: making {x.P.Name}'s scaled body: {e}"); }
                }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal }.Start();
            }
        }

        /// <summary>The next thing one of them can have ready before its planet breaks (one at a time: each takes a while): true if
        /// it did one.</summary>
        internal static bool Ahead(string planet)
        {
            if (!FfwOptions.Pieces) return false;
            foreach (Piece x in PiecesOf(planet))
            {
                if (x.Shown || x.Field == null || x.Ground == null || !x.Ground.Ready) continue;
                if (!x.Built) { Dress(x); return true; }
                if (Arrive(x)) return true;
            }
            return false;
        }

        /// <summary>A planet's pieces' shapes, as far as they're known.</summary>
        internal static List<ChunkField> Fields(string planet)
        {
            var f = new List<ChunkField>();
            if (FfwOptions.Pieces) foreach (Piece x in PiecesOf(planet)) if (x.Field != null) f.Add(x.Field);
            return f;
        }

        /// <summary>One's look from afar, as <see cref="KerbinChunk.FarFrame"/>.</summary>
        internal static bool FarFrame(string planet, int i, out Transform far, out ChunkField f, out Quaternion turn, out float unit)
        {
            List<Piece> of = PiecesOf(planet);
            Piece x = i < of.Count ? of[i] : null;
            f = x?.Field; turn = x != null ? x.Turn : Quaternion.identity; unit = MeshRadius;
            far = x != null && x.Shown && x.FarMesh != null && x.FarMat != null ? x.Far.transform : null;
            return far != null;
        }

        internal static void Heat(string planet, float h) { foreach (Piece x in PiecesOf(planet)) if (x.FarMat != null) x.FarMat.SetFloat("_Heat", h); }

        static void Wake(Piece x) { if (x.WakeAt <= 0) return; x.WakeAt = 0; x.Pqs.gameObject.SetActive(true); }

        // ---- A planet breaks ----

        /// <summary>Where each piece goes: from where the planet's centre was (relative to its parent) and how fast it was going.</summary>
        internal static List<State> Fling(CelestialBody home, CelestialBody parent, Vector3d pos, Vector3d vel, double now)
        {
            var made = new List<State>();
            if (!FfwOptions.Pieces) return made;
            Broken of = PlanetOf(home.bodyName);
            double[][] ways = of?.Plan?.Ways();
            foreach (Piece x in PiecesOf(home.bodyName))
            {
                Shape(x, home, true);
                var u = new double[3]; var v = new double[3]; var c = new double[3]; x.Field.Axes(u, v, c);
                QuaternionD turn = home.pqsController.transform.rotation;
                Vector3d World(double[] d) => (turn * new Vector3d(d[0], d[1], d[2])).normalized.xzy;
                Vector3d from = World(c), out_;
                var s = new State { Name = x.P.Name, At = now };
                if (ways != null)
                {
                    out_ = World(ways[x.P.Number - 1]);
                    // (as fast as its debris; a moon's no further than keeps it round its planet)
                    bool moon = parent.orbit != null && parent.referenceBody != null && parent.referenceBody != parent;
                    double size = ChunkPlan.Size(home.bodyName, home.Radius);
                    ChunkOrbits.Speeds(home.gravParameter, size, vel.magnitude, moon, out s.Leaves, out s.Drift);
                    V3 In(Vector3d d) => new V3(d.x, d.y, d.z);
                    double least = Math.Min(Math.Max(parent.Radius * 1.3, ChunkPlan.Top(parent.bodyName, parent.Radius)) + parent.atmosphereDepth + size, pos.magnitude * 0.7), most = moon ? parent.sphereOfInfluence * 0.8 : pos.magnitude * 12;
                    if (!ChunkOrbits.Fit(In(pos + from * x.Field.Shift), In(vel), In(out_), parent.gravParameter, least, most, ref s.Leaves, ref s.Drift))
                        Log.Info($"superlaser: {x.P.Name}: no room for it to be flung far from {parent.bodyName}");
                }
                else
                {
                    var first = new double[3]; KerbinChunk.FieldFor(home).Axes(u, v, first);
                    Vector3d ksc = World(first);
                    // (its own third of the way round from the KSC's piece: evenly spaced, whatever side of Kerbin it's off)
                    out_ = (ksc * Math.Cos(x.P.Out) + (from - ksc * Vector3d.Dot(from, ksc)).normalized * Math.Sin(x.P.Out)).normalized;
                    s.Leaves = x.P.Leaves; s.Drift = x.P.Kick;
                }
                s.Kick = PlanetKill.Still(out_);
                var end = s.End = new Orbit();
                end.UpdateFromStateVectors(pos + from * x.Field.Shift + out_ * ChunkLaunch.Lead(1e9, s.Leaves, s.Drift), vel + out_ * s.Drift, parent, now);
                // (turned as its planet was: it's still where it broke off)
                double turned = home.rotationAngle - 360 * (now / x.P.Day % 1);
                s.Turn = (turned % 360 + 360) % 360;
                made.Add(s);
                Log.Info($"superlaser: {x.P.Name} flung out at {s.Leaves / 1000:0.0} km/s, drifting on at {s.Drift:0} m/s, for a {end.semiMajorAxis:N0} m, e {end.eccentricity:0.###} orbit round {parent.bodyName}");
            }
            return made;
        }

        /// <summary>Brings a piece out (or, if it's out, puts it where this save has it).</summary>
        internal static void Show(State s)
        {
            Piece x = all.Find(p => p.P.Name == s.Name);
            CelestialBody home = x?.Of.Body;
            if (x == null || home == null || s.End == null || s.End.referenceBody == null) return;
            try
            {
                CelestialBody b = x.Body, parent = s.End.referenceBody;
                x.Now = s; s.Landed = false;
                Shape(x, home, true);
                PlanetKill.HomeWas(home, out double r0, out double g0);
                b.Radius = x.Field.Base;
                b.GeeASL = g0 * x.P.Mass * Math.Pow(r0 / x.Field.Base, 2);
                b.gMagnitudeAtCenter = b.GeeASL * PhysicsGlobals.GravitationalAcceleration * b.Radius * b.Radius;
                b.gravParameter = b.gMagnitudeAtCenter; b.Mass = b.gravParameter / 6.67408e-11;
                b.initialRotation = s.Turn; b.rotationPeriod = x.P.Day;
                CelestialBody was = b.orbitDriver.referenceBody;
                b.orbitDriver.orbit = Same(s.End, parent); b.orbitDriver.referenceBody = parent;
                bool first = !x.Shown;
                if (first) LineLike(b, home);      // (again: other mods may have set its planet's since KSP started)
                // (round something else than where it was: another save's)
                if (!first && was != null && was != parent) { was.orbitingBodies.Remove(b); if (!parent.orbitingBodies.Contains(b)) parent.orbitingBodies.Add(b); }
                if (first)
                {
                    // KSP turns the whole solar system round the ship with a body that has this set, and the one it was copied
                    // from may have
                    if (b.inverseRotation) Log.Info($"superlaser: {s.Name} came with its rotating frame on: off");
                    b.inverseRotation = false; b.orbitDriver.reverse = false;
                    b.directRotAngle = 0;
                    // (KSP works out its reach from its mass as it starts: none, till it's on its orbit)
                    b.Mass = 1;
                    GroundFor(x, home);
                    Bake(x);
                    Dress(x);
                    while (Arrive(x)) { }
                    // (as its planet blows, its terrain's started a little later: that takes a moment, and nobody's near it)
                    if (HighLogic.LoadedSceneIsFlight && Math.Abs(Planetarium.GetUniversalTime() - s.At) < 1) { x.WakeAt = Time.time + 6 + 2 * x.Of.Pieces.IndexOf(x); x.Pqs.gameObject.SetActive(false); }
                    x.Shown = true;
                    if (!parent.orbitingBodies.Contains(b)) parent.orbitingBodies.Add(b);
                    if (!FlightGlobals.Bodies.Contains(b)) FlightGlobals.Bodies.Add(b);
                    b.flightGlobalsIndex = FlightGlobals.Bodies.IndexOf(b);
                    if (PlanetariumCamera.fetch != null && !PlanetariumCamera.fetch.targets.Contains(b.MapObject)) PlanetariumCamera.fetch.targets.Add(b.MapObject);
                    b.gameObject.SetActive(true); x.Far.SetActive(true);
                    Lists(b);
                }
                Step(x, Planetarium.GetUniversalTime());
                Line(x);
                if (first) Log.Info($"superlaser: {s.Name} is out: {b.GeeASL:0.00} g on its face, {b.Radius / 1000:0} km from its centre");
            }
            catch (Exception e) { Log.Warn($"superlaser: bringing out {s.Name}: {e}"); }
        }

        static Orbit Same(Orbit o, CelestialBody parent) => new Orbit(o.inclination, o.eccentricity, o.semiMajorAxis, o.LAN, o.argumentOfPeriapsis, o.meanAnomalyAtEpoch, o.epoch, parent);

        // What KSP keeps by body, made before this one was there.
        static void Lists(CelestialBody b)
        {
            try
            {
                var pt = ProgressTracking.Instance;
                if (pt != null && pt.celestialBodyNodes != null && pt.GetBodyTree(b) == null)
                {
                    var more = new List<KSPAchievements.CelestialBodySubtree>(pt.celestialBodyNodes) { new KSPAchievements.CelestialBodySubtree(b) };
                    pt.celestialBodyNodes = more.ToArray();
                }
            }
            catch (Exception e) { Log.Warn($"superlaser: {b.bodyName} in KSP's records: {e.Message}"); }
            try { if (Contracts.ContractSystem.ContractWeights != null) Contracts.ContractSystem.ContractWeights[b.name] = 0; }      // (no contracts to go there)
            catch (Exception e) { Log.Warn($"superlaser: {b.bodyName} and contracts: {e.Message}"); }
        }

        static void GroundFor(Piece x, CelestialBody home)
        {
            GroundSource from = GroundOf(x, home);
            if (x.Ground == null) { x.Ground = new GroundMap(x.Field); from?.Read(x.Ground, x.P.Name); }
            if (x.Ground.Ready) return;
            // (broken before it was all in: a moment more, then what's left coarsely)
            if (from != null && !(KerbinChunk.Active && x.Of.Plan == null)) { from.Gather(x.Ground, x.Field, x.Of.Plan == null ? 60000 : 100, x.P.Name); from.Hurry(x.Ground, x.Field, x.P.Name); }
            if (!x.Ground.Ready && !GroundSource.Kept(x.Ground, x.P.Name)) Log.Warn($"superlaser: {x.P.Name}'s ground couldn't be read: it's at sea level");
        }

        // Its terrain, from its shape (once: it's the same every time).
        static void Dress(Piece x)
        {
            if (x.Built) return;
            x.Built = true;
            ChunkField f = x.Field; PQS pqs = x.Pqs; CelestialBody b = x.Body;
            if (x.Ground.Ready) f.Ground = x.Ground;
            f.Extent(out double low, out double high);
            // (its terrain takes over from its look from afar this high up: less for a small one, whose terrain's all there sooner)
            float over = (float)Math.Min(60000 * Math.Min(1, 0.35 + f.Unit), 8 * f.Radius), terrain = (float)(high - f.Base) + over, far = terrain - over / 6;
            pqs.radius = f.Base; pqs.mapMaxHeight = high - f.Base;
            x.Link.deactivateAltitude = terrain; x.Fader.fadeStart = far; x.Fader.fadeEnd = terrain;
            b.inverseRotThresholdAltitude = terrain;
            var old = pqs.GetComponentInChildren<PQSMod_FFWChunk>(true);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("FFW chunk"); go.transform.SetParent(pqs.transform, false); go.layer = pqs.gameObject.layer;
            var mod = go.AddComponent<PQSMod_FFWChunk>();
            // (Kerbin's have trees; "Plan": another planet's look)
            mod.litter = new Litter(b, pqs, f, x.Of.Plan == null, () => x.Map, m_ => { KerbinChunk.Dress(m_, f, 0, x.Map); Own(x, m_); });
            mod.sphere = pqs; mod.field = f; mod.order = int.MaxValue - 10; mod.modEnabled = true;
            if (FfwShaders.ChunkTerrain != null)
            {
                x.Near = new Material(FfwShaders.ChunkTerrain); x.Near.SetFloat("_PlanetOpacity", 1);
                KerbinChunk.Dress(x.Near, f, 0, x.Map); Own(x, x.Near);
                x.Loose = new Material(x.Near); x.Loose.SetFloat("_HasMap", 0); x.Loose.SetFloat("_Loose", 1);
                mod.material = x.Near; mod.ours = true;
            }
            Material m = x.Near != null ? x.Near : new Material(Shader.Find("KSP/Diffuse") ?? Shader.Find("Diffuse")) { color = new Color(0.3f, 0.3f, 0.29f) };
            pqs.surfaceMaterial = m; pqs.lowQualitySurfaceMaterial = m; pqs.mediumQualitySurfaceMaterial = m; pqs.highQualitySurfaceMaterial = m; pqs.ultraQualitySurfaceMaterial = m;
            x.Turn = Quaternion.identity;
            x.Far.transform.localScale = Vector3.one * (float)(f.Radius * ScaledSpace.InverseScaleFactor / MeshRadius);
            x.Far.GetComponent<SphereCollider>().radius = (float)(MeshRadius * f.Base / f.Radius);
            foreach (GameObject g in x.Rocks) if (g != null) UnityEngine.Object.Destroy(g);
            foreach (Mesh g in x.RockMeshes) if (g != null) UnityEngine.Object.Destroy(g);
            x.Rocks.Clear(); x.RockMeshes.Clear();
            try { KerbinChunk.RocksRound(b, f, x.Loose ?? m, x.Loose != null, 7351 + x.P.Number, MeshRadius, x.Turn, x.Rocks, x.RockMeshes); }
            catch (Exception e) { Log.Warn($"superlaser: the rocks round {x.P.Name}: {e}"); }
            if (pqs.isStarted) { try { pqs.RebuildSphere(); } catch (Exception e) { Log.Warn($"superlaser: {x.P.Name}'s terrain: {e.Message}"); } }
        }

        // Its planet's own colours: on its old face, and its bare rock's.
        static void Own(Piece x, Material m)
        {
            ChunkPlan p = x.Of.Plan;
            if (p == null) return;
            m.SetColor("_SideTint", new Color((float)p.Rock[0], (float)p.Rock[1], (float)p.Rock[2], 1));
            m.SetColor("_LandTint", new Color((float)p.Rock[0], (float)p.Rock[1], (float)p.Rock[2], 1));
            m.SetFloat("_Ice", p.Ice ? 1 : 0);
            if (x.Of.Body != null) x.Of.Look.Dress(m, x.Of.Body);
        }

        // Its orbit's line on the map: KSP adds one to each body as a scene starts; one brought out since needs its own.
        static void Line(Piece x)
        {
            OrbitDriver d = x.Body.orbitDriver;
            if (MapView.fetch == null) return;
            OrbitRenderer[] have = x.Body.GetComponents<OrbitRenderer>();
            if (have.Length == 0)
            {
                OrbitRenderer r = x.Body.gameObject.AddComponent<OrbitRenderer>();
                r.driver = d; r.celestialBody = x.Body; d.Renderer = r;
            }
            else if (have.Length > 1) foreach (OrbitRenderer r in have) if (r != d.Renderer) UnityEngine.Object.Destroy(r);
        }

        internal static void HideAllBut(ICollection<string> keep)
        {
            foreach (Piece x in all) if (x.Shown && (keep == null || !keep.Contains(x.P.Name))) Hide(x);
        }

        static void Hide(Piece x)
        {
            CelestialBody b = x.Body;
            try
            {
                x.Shown = false; x.Now = null;
                b.referenceBody.orbitingBodies.Remove(b);
                FlightGlobals.Bodies.Remove(b);
                if (PlanetariumCamera.fetch != null)
                {
                    if (PlanetariumCamera.fetch.target == b.MapObject && x.Of.Body != null) PlanetariumCamera.fetch.SetTarget(x.Of.Body.MapObject);
                    PlanetariumCamera.fetch.targets.Remove(b.MapObject);
                }
                if (FlightGlobals.fetch != null && FlightGlobals.fetch.VesselTarget is CelestialBody t && t == b) FlightGlobals.fetch.SetVesselTarget(null);
                foreach (OrbitRenderer r in b.GetComponents<OrbitRenderer>()) UnityEngine.Object.Destroy(r);
                b.orbitDriver.Renderer = null; b.orbitDriver.reverse = false; b.inverseRotation = false;
                if (x.Pqs.isStarted) x.Pqs.ResetSphere();
            }
            catch (Exception e) { Log.Warn($"superlaser: putting {x.P.Name} away: {e}"); }
            Wake(x);
            x.Of.Look?.Forget();
            b.gameObject.SetActive(false); x.Far.SetActive(false);
            Log.Info($"superlaser: {x.P.Name} put away");
        }

        /// <summary>What it goes round has broken (or been put back): it goes on by itself, on this orbit.</summary>
        internal static void Moved(CelestialBody b, CelestialBody to, Orbit o)
        {
            Piece x = all.Find(p => p.Shown && p.Body == b);
            if (x?.Now == null) return;
            x.Now.End = Same(o, to); x.Now.At = Math.Min(x.Now.At, Planetarium.GetUniversalTime() - ChunkLaunch.Fast - ChunkLaunch.Slow - 1); x.Now.Landed = true;
        }

        /// <summary>Puts those that are out in this order at the end of KSP's list: as the save has them.</summary>
        static void Order(List<State> states)
        {
            var bodies = new List<CelestialBody>();
            foreach (State s in states) if (BodyOf(s.Name) is CelestialBody b) bodies.Add(b);
            foreach (CelestialBody b in bodies) { FlightGlobals.Bodies.Remove(b); FlightGlobals.Bodies.Add(b); }
            foreach (CelestialBody b in bodies) b.flightGlobalsIndex = FlightGlobals.Bodies.IndexOf(b);
        }

        // ---- While they're out ----

        /// <summary>Each physics step: where they are on their way out.</summary>
        internal static void Launch(double now) { foreach (Piece x in all) if (x.Shown && x.Now != null) Step(x, now); }

        static void Step(Piece x, double now)
        {
            State s = x.Now; CelestialBody b = x.Body, parent = b.referenceBody; OrbitDriver d = b.orbitDriver;
            // (only the body the ship's at may turn the world with it)
            if (b.inverseRotation && FlightGlobals.currentMainBody != b) { b.inverseRotation = false; Log.Warn($"superlaser: {x.P.Name} was turning the world with it: stopped"); }
            double t = now - s.At;
            if (t < ChunkLaunch.Fast + ChunkLaunch.Slow)
            {
                // (no reach yet: nothing's carried off by it as it goes)
                s.Landed = false; b.sphereOfInfluence = b.hillSphere = PlanetKill.Held(b, 1, 1e12);     // (but whoever's put round it goes with it)
                Vector3d p = s.End.getRelativePositionAtUT(now) - PlanetKill.Turned(s.Kick) * (ChunkLaunch.Lead(1e9, s.Leaves, s.Drift) - ChunkLaunch.Lead(t, s.Leaves, s.Drift));
                d.orbit.UpdateFromStateVectors(p, s.End.getOrbitalVelocityAtUT(now), parent, now);
                d.updateFromParameters();
                return;
            }
            if (!s.Landed)
            {
                s.Landed = true;
                d.orbit = Same(s.End, parent); d.updateFromParameters();
                PlanetKill.Reach(b, parent);
                Log.Info($"superlaser: {x.P.Name} is on its orbit");
            }
            if (b.sphereOfInfluence < 2) PlanetKill.Reach(b, parent);
        }

        internal static void Update()
        {
            foreach (Piece x in all)
            {
                if (!x.Shown) continue;
                Line(x);
                if (x.WakeAt > 0 && Time.time >= x.WakeAt) Wake(x);
                while (Arrive(x)) { }
            }
        }

        // Its map or its mesh, made in the background, put on it: true if it did one of them.
        static bool Arrive(Piece x)
        {
            if (x.MapReady != null && x.Map == null)
            {
                x.Map = KerbinChunk.Upload(x.MapReady, x.P.Name + " map"); x.MapReady = null;
                if (x.Near != null) { KerbinChunk.Dress(x.Near, x.Field, 0, x.Map); Own(x, x.Near); }
                if (x.FarMat != null) { KerbinChunk.Dress(x.FarMat, x.Field, 1, x.Map); Own(x, x.FarMat); }
                Log.Info($"superlaser: {x.P.Name}'s map is in");
                return true;
            }
            if (x.MeshReady == null) return false;
            KerbinChunk.ScaledData d = x.MeshReady; x.MeshReady = null;
            if (x.FarMesh != null) UnityEngine.Object.Destroy(x.FarMesh);
            x.FarMesh = KerbinChunk.MeshOf(d, x.P.Name);
            x.Far.GetComponent<MeshFilter>().sharedMesh = x.FarMesh;
            if (FfwShaders.ChunkTerrain != null)
            {
                var m = new Material(FfwShaders.ChunkTerrain); KerbinChunk.Dress(m, x.Field, 1, x.Map); Own(x, m);
                x.FarMat = KerbinChunk.Own(x.Far.GetComponent<MeshRenderer>(), m);
            }
            Log.Info($"superlaser: {x.P.Name} seen from afar");
            return true;
        }

        /// <summary>Just before each camera draws: where each piece's own frame is, for the shader.</summary>
        internal static void BeforeDraw()
        {
            foreach (Piece x in all)
            {
                if (!x.Shown || x.Near == null) continue;
                if (x.FarMesh != null) { MeshFilter mf = x.Far.GetComponent<MeshFilter>(); if (mf.sharedMesh != x.FarMesh) mf.sharedMesh = x.FarMesh; }
                KerbinChunk.Frame(x.Near, x.Body, x.Pqs, x.Field); KerbinChunk.Frame(x.Loose, x.Body, x.Pqs, x.Field);
                if (x.FarMat != null)
                    x.FarMat.SetMatrix("_ToPlanet", KerbinChunk.FromOldCentre(x.Field) * Matrix4x4.Scale(Vector3.one * (float)(x.Field.Radius / MeshRadius)) * x.Far.transform.worldToLocalMatrix);
            }
        }

        // ---- Loading saves ----

        internal static bool InstallPatch() =>
            HarmonyBridge.Prefix(typeof(FlightState).GetMethod("Load", Type.EmptyTypes), typeof(ChunkBodies).GetMethod(nameof(BeforeCraft), Any));

        // Just before a save's craft are put in place: the pieces it has are out, and no craft is round one that isn't.
        static void BeforeCraft(FlightState __instance)
        {
            try
            {
                var states = new List<State>(); var every = new List<State>();      // (every: null for those that can't come out)
                List<ProtoScenarioModule> mods = HighLogic.CurrentGame?.scenarios;
                if (mods == null) return;
                // (a game that keeps none of this, a scenario or training: everything whole again, as nothing else will put it back)
                if (!mods.Exists(m => m.moduleName == nameof(PlanetKillScenario)))
                {
                    PlanetKill.RestoreAllBut(new HashSet<string>());
                    Blasts.ClearScars();
                }
                foreach (ProtoScenarioModule m in mods)
                {
                    if (m.moduleName != nameof(PlanetKillScenario)) continue;
                    ConfigNode data = m.GetData();
                    if (data != null)
                        foreach (ConfigNode w in data.GetNodes("DESTROYED"))
                            foreach (ConfigNode n in w.GetNodes("PIECE"))
                                {
                                    State s = Planets.Fine(w.GetValue("name")) && FlightGlobals.GetBodyByName(w.GetValue("name"))?.referenceBody is CelestialBody round ? State.Load(n, round) : null;
                                    if (s != null && Made(s.Name)) states.Add(s);
                                    every.Add(s);
                                }
                }
                // (those another save had out first: the numbers are this one's)
                HideAllBut(states.ConvertAll(s => s.Name));
                foreach (State s in states) Show(s);
                Order(states);
                Mend(__instance, every);
            }
            catch (Exception e) { Log.Warn($"superlaser: the planets' pieces in this save: {e}"); }
        }

        static void Mend(FlightState flight, List<State> states)
        {
            int own = OwnCount, moved = 0;
            foreach (ProtoVessel v in flight.protoVessels)
            {
                int i = v?.orbitSnapShot != null ? v.orbitSnapShot.ReferenceBodyIndex : 0;
                if (i < own) continue;
                // (its place among the save's pieces: some of those may not be out)
                if (i - own < states.Count && states[i - own] is State its && BodyOf(its.Name) is CelestialBody there) { v.orbitSnapShot.ReferenceBodyIndex = FlightGlobals.Bodies.IndexOf(there); continue; }
                // (by the piece's place in the list, if the save says where it went; else on Kerbin's old orbit)
                State s = i - own >= 0 && i - own < states.Count ? states[i - own] : states.Find(x => x != null);
                CelestialBody kerbin = FlightGlobals.GetHomeBody(), round = s != null ? s.End.referenceBody : kerbin.referenceBody;
                Orbit o = Same(s != null ? s.End : kerbin.orbit, round);
                o.meanAnomalyAtEpoch += 2e-6 * ++moved;
                v.orbitSnapShot = new OrbitSnapshot(o);
                v.landed = false; v.splashed = false; v.landedAt = ""; v.displaylandedAt = ""; v.situation = Vessel.Situations.ORBITING;
                Log.Warn($"superlaser: {v.vesselName} was at a piece of a planet that isn't loaded (FFW's settings): now in orbit round {round.bodyName}, where it would be");
            }
            if (moved > 0) ScreenMessages.PostScreenMessage($"{moved} craft moved to orbit", 12, ScreenMessageStyle.UPPER_CENTER);
        }
    }
}
