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
            if (!FfwOptions.Pieces) { Log.Info("superlaser: the extra pieces of Kerbin are off in FFW's settings: not made"); return; }
            if (PSystemManager.Instance == null) { Log.Warn("superlaser: no solar system to add the pieces of Kerbin to"); return; }
            PSystemManager.Instance.OnPSystemReady.Add(Ready);
        }
        void Ready() { try { ChunkBodies.Make(); } catch (Exception e) { Log.Warn($"superlaser: making the pieces of Kerbin: {e}"); } }
    }

    /// <summary>
    /// Kerbin's other pieces (<see cref="ChunkPiece"/>): celestial bodies in their own right, made as KSP loads and put
    /// away: switched off, and in none of KSP's lists, so neither KSP nor other mods know of them. When Kerbin breaks (and in
    /// every save where it has) they're brought out (<see cref="Show"/>); reverting puts them away again.
    /// <para>They go at the end of KSP's list of bodies, always in the same order, so the numbers saves know the others by
    /// don't change. A save with craft round a piece, loaded with the pieces off, has them put in orbit round the Sun
    /// where the piece would be (<see cref="Mend"/>).</para>
    /// </summary>
    internal static class ChunkBodies
    {
        /// <summary>What a save keeps of one: the way it was flung, when, its orbit in the end, and how it's turned.</summary>
        internal sealed class State
        {
            public string Name; public Vector3d Kick; public double At, Turn; public Orbit End; public bool Landed;

            public ConfigNode Save()
            {
                ConfigNode n = PlanetKill.OrbitNode(Name, End); n.name = "PIECE";
                n.AddValue("kick", $"{Kick.x:R},{Kick.y:R},{Kick.z:R}"); n.AddValue("at", At.ToString("R")); n.AddValue("turn", Turn.ToString("R"));
                return n;
            }

            public static State Load(ConfigNode n, CelestialBody parent)
            {
                double D(string s) => double.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
                try
                {
                    string[] k = n.GetValue("kick").Split(',');
                    var s = new State { Name = n.GetValue("name").Replace("Kerbinx0", "Kerbin-0"), Kick = new Vector3d(D(k[0]), D(k[1]), D(k[2])), At = D(n.GetValue("at")), Turn = D(n.GetValue("turn")), End = PlanetKill.OrbitFrom(n, parent) };
                    return s.End != null ? s : null;
                }
                catch (Exception e) { Log.Warn($"superlaser: a piece in the save: {e.Message}"); return null; }
            }
        }

        sealed class Piece
        {
            public ChunkPiece P; public CelestialBody Body; public PQS Pqs; public GameObject Far; public PQSMod_CelestialBodyTransform Link; public ScaledSpaceFader Fader;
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
        internal static CelestialBody BodyOf(string name) => all.Find(p => p.Shown && p.P.Name == name)?.Body;
        static CelestialBody Kerbin => FlightGlobals.GetBodyByName(PlanetKill.Home);

        // ---- Made as KSP loads ----

        internal static void Make()
        {
            if (Loaded) return;
            CelestialBody home = Kerbin;
            if (home == null || home.pqsController == null || home.referenceBody == null) { Log.Info("superlaser: no Kerbin here: no pieces of it made"); return; }
            PSystemBody like = Find(PSystemManager.Instance.systemPrefab.rootBody, b => b.celestialBody.bodyName == "Mun") ?? Find(PSystemManager.Instance.systemPrefab.rootBody, b => !b.celestialBody.atmosphere && !b.celestialBody.ocean);
            if (like == null) { Log.Warn("superlaser: no airless body to make the pieces of Kerbin from"); return; }
            foreach (ChunkPiece p in ChunkPiece.Kerbin)
            {
                Piece x = null;
                try { x = MakeOne(p, like, home); }
                catch (Exception e) { Log.Warn($"superlaser: making {p.Name}: {e}"); }
                if (x == null) break;      // (all in order, or none after it: saves know them by number)
                all.Add(x);
            }
            Log.Info($"superlaser: {all.Count} spare bodies made for the pieces of Kerbin, put away until it breaks");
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
            parent.orbitingBodies.Remove(cb);
            GameObject go = cb.gameObject;
            go.name = p.Name;
            go.transform.parent = home.transform.parent;
            OrbitRenderer line = go.GetComponent<OrbitRenderer>();
            if (line != null) UnityEngine.Object.DestroyImmediate(line);
            var x = new Piece { P = p, Body = cb };
            cb.orbitingBodies = new List<CelestialBody>();
            cb.bodyName = p.Name; cb.bodyDisplayName = p.Name + "^N"; cb.bodyAdjectiveDisplayName = p.Name;
            cb.bodyDescription = $"A piece of Kerbin, about {p.Mass * 100:0}% of it, broken off by a superlaser.";
            cb.isHomeWorld = false; cb.atmosphere = false; cb.atmosphereDepth = 0; cb.ocean = false; cb.BiomeMap = null;
            cb.inverseRotation = false; cb.tidallyLocked = false; cb.rotates = true; cb.solarRotationPeriod = false; cb.rotationPeriod = p.Day;
            OrbitDriver drive = cb.orbitDriver;
            drive.orbit = new Orbit(0, 0, home.orbit.semiMajorAxis, 0, 0, 0, 0, parent);
            drive.celestialBody = cb;
            var rock = new Color(0.78f, 0.45f, 0.25f, 1);
            var data = new OrbitRendererData(cb) { orbitColor = rock * 0.5f, lowerCamVsSmaRatio = drive.lowerCamVsSmaRatio, upperCamVsSmaRatio = drive.upperCamVsSmaRatio };
            typeof(OrbitRendererData).GetField("nodeColor", Any)?.SetValue(data, rock);
            PSystemManager.OrbitRendererDataCache[cb] = data;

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
            Log.Info($"superlaser: {p.Name} made (from {like.celestialBody.bodyName}), put away");
            return x;
        }
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        // ---- Getting ready, before Kerbin breaks ----

        static void Shape(Piece x, CelestialBody home)
        {
            string key = KerbinChunk.KeyOf(home);
            if (x.Field != null && x.Key == key) return;
            x.Key = key; x.Field = x.P.Field(KerbinChunk.FieldFor(home));
            x.Ground = null; x.MapAsked = x.MeshAsked = x.Built = false; x.MapReady = null; x.MeshReady = null;
            if (x.Map != null) { UnityEngine.Object.Destroy(x.Map); x.Map = null; }
        }

        /// <summary>Their shapes, and Kerbin's ground on their faces, for this long (ms); true once it's all there.</summary>
        internal static bool Gather(CelestialBody home, double ms, bool hit)
        {
            if (!Loaded || !FfwOptions.Pieces) return true;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            foreach (Piece x in all)
            {
                if (x.Shown) continue;
                Shape(x, home);
                if (x.Ground == null) { x.Ground = new GroundMap(x.Field); KerbinChunk.ReadGround(x.Ground, x.P.Name); }
                if (!x.Ground.Ready)
                {
                    KerbinChunk.GatherInto(x.Ground, x.Field, home, ms - sw.Elapsed.TotalMilliseconds, x.P.Name);
                    if (!x.Ground.Ready) return false;
                }
                if (hit) Bake(x);
            }
            return true;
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

        /// <summary>The next thing one of them can have ready before Kerbin breaks (one at a time: each takes a while): true if
        /// it did one.</summary>
        internal static bool Ahead()
        {
            if (!FfwOptions.Pieces) return false;
            foreach (Piece x in all)
            {
                if (x.Shown || x.Field == null || x.Ground == null || !x.Ground.Ready) continue;
                if (!x.Built) { Dress(x); return true; }
                if (Arrive(x)) return true;
            }
            return false;
        }

        /// <summary>Their shapes, as far as they're known.</summary>
        internal static List<ChunkField> Fields()
        {
            var f = new List<ChunkField>();
            if (FfwOptions.Pieces) foreach (Piece x in all) if (x.Field != null) f.Add(x.Field);
            return f;
        }

        /// <summary>One's look from afar, as <see cref="KerbinChunk.FarFrame"/>.</summary>
        internal static bool FarFrame(int i, out Transform far, out ChunkField f, out Quaternion turn, out float unit)
        {
            Piece x = i < all.Count ? all[i] : null;
            f = x?.Field; turn = x != null ? x.Turn : Quaternion.identity; unit = MeshRadius;
            far = x != null && x.Shown && x.FarMesh != null && x.FarMat != null ? x.Far.transform : null;
            return far != null;
        }

        internal static void Heat(float h) { foreach (Piece x in all) if (x.FarMat != null) x.FarMat.SetFloat("_Heat", h); }

        static void Wake(Piece x) { if (x.WakeAt <= 0) return; x.WakeAt = 0; x.Pqs.gameObject.SetActive(true); }

        // ---- Kerbin breaks ----

        /// <summary>Where each piece goes: from where Kerbin's centre was (relative to its parent) and how fast it was going.</summary>
        internal static List<State> Fling(CelestialBody home, CelestialBody parent, Vector3d pos, Vector3d vel, double now)
        {
            var made = new List<State>();
            if (!Loaded || !FfwOptions.Pieces) return made;
            foreach (Piece x in all)
            {
                Shape(x, home);
                var u = new double[3]; var v = new double[3]; var c = new double[3]; var first = new double[3]; x.Field.Axes(u, v, c);
                KerbinChunk.FieldFor(home).Axes(u, v, first);
                QuaternionD turn = home.pqsController.transform.rotation;
                Vector3d from = (turn * new Vector3d(c[0], c[1], c[2])).normalized.xzy, ksc = (turn * new Vector3d(first[0], first[1], first[2])).normalized.xzy;
                // (its own third of the way round from the KSC's piece: evenly spaced, whatever side of Kerbin it's off)
                Vector3d out_ = (ksc * Math.Cos(x.P.Out) + (from - ksc * Vector3d.Dot(from, ksc)).normalized * Math.Sin(x.P.Out)).normalized;
                var end = new Orbit();
                end.UpdateFromStateVectors(pos + from * x.Field.Shift + out_ * ChunkLaunch.Lead(1e9, x.P.Leaves, x.P.Kick), vel + out_ * x.P.Kick, parent, now);
                // (turned as Kerbin was: it's still where it broke off)
                double turned = home.rotationAngle - 360 * (now / x.P.Day % 1);
                made.Add(new State { Name = x.P.Name, Kick = PlanetKill.Still(out_), At = now, End = end, Turn = (turned % 360 + 360) % 360 });
                Log.Info($"superlaser: {x.P.Name} flung out at {x.P.Leaves / 1000:0} km/s, for a {end.semiMajorAxis:N0} m, e {end.eccentricity:0.###} orbit");
            }
            return made;
        }

        /// <summary>Brings a piece out (or, if it's out, puts it where this save has it).</summary>
        internal static void Show(State s)
        {
            Piece x = all.Find(p => p.P.Name == s.Name);
            CelestialBody home = Kerbin;
            if (x == null || home == null || s.End == null) return;
            try
            {
                CelestialBody b = x.Body, parent = home.referenceBody;
                x.Now = s; s.Landed = false;
                Shape(x, home);
                PlanetKill.HomeWas(home, out double r0, out double g0);
                b.Radius = x.Field.Base;
                b.GeeASL = g0 * x.P.Mass * Math.Pow(r0 / x.Field.Base, 2);
                b.gMagnitudeAtCenter = b.GeeASL * PhysicsGlobals.GravitationalAcceleration * b.Radius * b.Radius;
                b.gravParameter = b.gMagnitudeAtCenter; b.Mass = b.gravParameter / 6.67408e-11;
                b.initialRotation = s.Turn; b.rotationPeriod = x.P.Day;
                b.orbitDriver.orbit = Same(s.End, parent);
                bool first = !x.Shown;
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
                    // (as Kerbin blows, its terrain's started a little later: that takes a moment, and nobody's near it)
                    if (HighLogic.LoadedSceneIsFlight && Math.Abs(Planetarium.GetUniversalTime() - s.At) < 1) { x.WakeAt = Time.time + 6 + 2 * all.IndexOf(x); x.Pqs.gameObject.SetActive(false); }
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
            KerbinChunk.KnowGround(home);
            if (x.Ground == null) { x.Ground = new GroundMap(x.Field); KerbinChunk.ReadGround(x.Ground, x.P.Name); }
            if (!x.Ground.Ready)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                KerbinChunk.GatherInto(x.Ground, x.Field, home, 60000, x.P.Name);
                if (sw.ElapsedMilliseconds > 100) Log.Info($"superlaser: the rest of {x.P.Name}'s ground took {sw.ElapsedMilliseconds} ms");
            }
            if (!x.Ground.Ready && !KerbinChunk.KeptGround(x.Ground, x.P.Name)) Log.Warn($"superlaser: {x.P.Name}'s ground couldn't be read: it's at sea level");
        }

        // Its terrain, from its shape (once: it's the same every time).
        static void Dress(Piece x)
        {
            if (x.Built) return;
            x.Built = true;
            ChunkField f = x.Field; PQS pqs = x.Pqs; CelestialBody b = x.Body;
            if (x.Ground.Ready) f.Ground = x.Ground;
            f.Extent(out double low, out double high);
            float terrain = (float)(high - f.Base) + 60000, far = terrain - 10000;
            pqs.radius = f.Base; pqs.mapMaxHeight = high - f.Base;
            x.Link.deactivateAltitude = terrain; x.Fader.fadeStart = far; x.Fader.fadeEnd = terrain;
            b.inverseRotThresholdAltitude = terrain;
            var old = pqs.GetComponentInChildren<PQSMod_FFWChunk>(true);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("FFW chunk"); go.transform.SetParent(pqs.transform, false); go.layer = pqs.gameObject.layer;
            var mod = go.AddComponent<PQSMod_FFWChunk>();
            mod.sphere = pqs; mod.field = f; mod.order = int.MaxValue - 10; mod.modEnabled = true;
            if (FfwShaders.ChunkTerrain != null)
            {
                x.Near = new Material(FfwShaders.ChunkTerrain); x.Near.SetFloat("_PlanetOpacity", 1);
                KerbinChunk.Dress(x.Near, f, 0, x.Map);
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
                    if (PlanetariumCamera.fetch.target == b.MapObject && Kerbin != null) PlanetariumCamera.fetch.SetTarget(Kerbin.MapObject);
                    PlanetariumCamera.fetch.targets.Remove(b.MapObject);
                }
                if (FlightGlobals.fetch != null && FlightGlobals.fetch.VesselTarget is CelestialBody t && t == b) FlightGlobals.fetch.SetVesselTarget(null);
                foreach (OrbitRenderer r in b.GetComponents<OrbitRenderer>()) UnityEngine.Object.Destroy(r);
                b.orbitDriver.Renderer = null; b.orbitDriver.reverse = false; b.inverseRotation = false;
                if (x.Pqs.isStarted) x.Pqs.ResetSphere();
            }
            catch (Exception e) { Log.Warn($"superlaser: putting {x.P.Name} away: {e}"); }
            Wake(x);
            b.gameObject.SetActive(false); x.Far.SetActive(false);
            Log.Info($"superlaser: {x.P.Name} put away");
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
                Vector3d p = s.End.getRelativePositionAtUT(now) - PlanetKill.Turned(s.Kick) * (ChunkLaunch.Lead(1e9, x.P.Leaves, x.P.Kick) - ChunkLaunch.Lead(t, x.P.Leaves, x.P.Kick));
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
                if (x.Near != null) KerbinChunk.Dress(x.Near, x.Field, 0, x.Map);
                if (x.FarMat != null) KerbinChunk.Dress(x.FarMat, x.Field, 1, x.Map);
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
                var m = new Material(FfwShaders.ChunkTerrain); KerbinChunk.Dress(m, x.Field, 1, x.Map);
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
                Matrix4x4 near = KerbinChunk.FromOldCentre(x.Field) * x.Pqs.transform.worldToLocalMatrix;
                x.Near.SetMatrix("_ToPlanet", near); x.Loose.SetMatrix("_ToPlanet", near);
                if (x.FarMat != null)
                    x.FarMat.SetMatrix("_ToPlanet", KerbinChunk.FromOldCentre(x.Field) * Matrix4x4.Scale(Vector3.one * (float)(x.Field.Radius / MeshRadius)) * x.Far.transform.worldToLocalMatrix);
            }
        }

        // ---- Loading saves ----

        internal static void InstallPatch() =>
            HarmonyBridge.Prefix(typeof(FlightState).GetMethod("Load", Type.EmptyTypes), typeof(ChunkBodies).GetMethod(nameof(BeforeCraft), Any));

        // Just before a save's craft are put in place: the pieces it has are out, and no craft is round one that isn't.
        static void BeforeCraft(FlightState __instance)
        {
            try
            {
                var states = new List<State>();
                List<ProtoScenarioModule> mods = HighLogic.CurrentGame?.scenarios;
                CelestialBody home = Kerbin;
                if (mods == null || home == null) return;
                foreach (ProtoScenarioModule m in mods)
                {
                    if (m.moduleName != nameof(PlanetKillScenario)) continue;
                    ConfigNode data = m.GetData();
                    if (data != null) foreach (ConfigNode w in data.GetNodes("DESTROYED")) foreach (ConfigNode n in w.GetNodes("PIECE")) { State s = State.Load(n, home.referenceBody); if (s != null) states.Add(s); }
                }
                foreach (State s in states) Show(s);
                Mend(__instance, states, home.referenceBody);
            }
            catch (Exception e) { Log.Warn($"superlaser: the pieces of Kerbin in this save: {e}"); }
        }

        static void Mend(FlightState flight, List<State> states, CelestialBody sun)
        {
            int own = FlightGlobals.Bodies.Count, moved = 0;
            foreach (Piece x in all) if (x.Shown) own--;
            foreach (ProtoVessel v in flight.protoVessels)
            {
                int i = v?.orbitSnapShot != null ? v.orbitSnapShot.ReferenceBodyIndex : 0;
                if (i < FlightGlobals.Bodies.Count) continue;
                // (by the piece's place in the list, if the save says where it went; else on Kerbin's old orbit)
                State s = i - own >= 0 && i - own < states.Count ? states[i - own] : states.Count > 0 ? states[0] : null;
                Orbit o = Same(s != null ? s.End : Kerbin.orbit, sun);
                o.meanAnomalyAtEpoch += 2e-6 * ++moved;
                v.orbitSnapShot = new OrbitSnapshot(o);
                v.landed = false; v.splashed = false; v.landedAt = ""; v.displaylandedAt = ""; v.situation = Vessel.Situations.ORBITING;
                Log.Warn($"superlaser: {v.vesselName} was at a piece of Kerbin that isn't loaded (FFW's settings): now in orbit round {sun.bodyName}, where it would be");
            }
            if (moved > 0) ScreenMessages.PostScreenMessage($"Far Future Weaponry: {moved} craft at pieces of Kerbin that aren't loaded were put in orbit round the Sun.", 12, ScreenMessageStyle.UPPER_CENTER);
        }
    }
}
