using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace FarFutureWeaponry
{
    /// <summary>
    /// Planets and moons destroyed by the superlaser (stock ones, not Kerbin or the Sun, for now).
    /// <para>The main beam reaches a body it has the power to destroy (<see cref="Hit"/>): where it strikes glows white-hot
    /// and spreads, glowing cracks branching out across the surface from it, for <see cref="GlowSeconds"/>; then the body
    /// explodes, even if the shot has ended.</para>
    /// <para>What's left of it: nothing. Its gravity goes (its sphere of influence shrinks to nothing, so craft round it
    /// fall into orbit round its parent, the way KSP changes spheres of influence; its moons are put into orbit round its
    /// parent, where they were and as fast as they were going); craft on it or within half a radius of its surface are
    /// destroyed; it's hidden everywhere (its terrain, its scaled-space body, its orbit line and map icon).</para>
    /// <para>The look (from what a planet torn apart would really look like, with a nod to the Death Star): a blinding
    /// flash, then a sphere of white-hot rock vapour and molten streaks flung out (fastest in the equator's plane, as the
    /// body's spin flings it: a thin, bright ring racing out ahead; and a jet out of the far side, where the beam's energy
    /// blows through), cooling through yellow and orange to red as it spreads; then a glowing cloud of dust and gas,
    /// lit by the Sun on one side, expanding to fill where its sphere of influence was over <see cref="CloudDays"/> days
    /// and fading out (a smooth haze, brightest in the middle and on the Sun's side). It's all drawn in scaled space (it shows from the ship and on the map), and it keeps moving along
    /// the body's old orbit (the debris keeps its momentum). There's no sound in space, but there's a deep boom anyway.</para>
    /// <para>Within the cloud, for those days, a ship heats up, the closer to where the body was the faster (like flying
    /// too close to the Sun), until it breaks.</para>
    /// <para>Kept in the save (<see cref="PlanetKillScenario"/>); reverting a flight to before the shot brings it back.</para>
    /// </summary>
    [KSPAddon(KSPAddon.Startup.AllGameScenes, false)]
    public class PlanetKill : MonoBehaviour
    {
        public const float GlowSeconds = 4;       // the strike glowing and cracking across the surface, before it blows
        public const double CloudDays = 10;
        const double Day = 6 * 3600;                // a Kerbin day
        static readonly HashSet<string> Destructible = new HashSet<string>
            { "Moho", "Eve", "Gilly", "Mun", "Minmus", "Duna", "Ike", "Dres", "Jool", "Laythe", "Vall", "Tylo", "Bop", "Pol", "Eeloo" };

        /// <summary>What can be destroyed now: stock planets and moons, not Kerbin (not yet) or the Sun.</summary>
        public static bool CanDestroy(CelestialBody b, out string why)
        {
            why = null;
            if (b == null) return false;
            if (IsDestroyed(b)) { why = "already destroyed"; return false; }
            if (b == FlightGlobals.GetHomeBody() || b.bodyName == "Kerbin") { why = "Kerbin can't be destroyed (not yet)"; return false; }
            if (b.orbit == null || b.referenceBody == null || b.referenceBody == b) { why = "a star can't be destroyed"; return false; }
            if (!Destructible.Contains(b.bodyName)) { why = "only the stock planets and moons can be destroyed (for now)"; return false; }
            return true;
        }

        // ---- What's been destroyed (kept in the save) ----

        internal sealed class Wreck
        {
            public string Name; public double At;           // its explosion (UT)
            public Vector3 HitLocal = Vector3.up;            // where the beam struck it, body-local
            public readonly List<ConfigNode> Moons = new List<ConfigNode>();   // the orbits its moons were put on
        }
        internal static readonly List<Wreck> wrecks = new List<Wreck>();
        static readonly Dictionary<string, double> pending = new Dictionary<string, double>();   // body -> UT it explodes
        static readonly Dictionary<string, Vector3> pendingHit = new Dictionary<string, Vector3>();

        public static bool IsDestroyed(CelestialBody b) { if (b == null) return false; foreach (Wreck w in wrecks) if (w.Name == b.bodyName) return true; return false; }
        static double UT => Planetarium.GetUniversalTime();

        /// <summary>The main beam is on this body (it has the power to destroy it), striking it here (world).</summary>
        public static void Hit(CelestialBody b, Vector3d point, Vessel by)
        {
            if (b == null || pending.ContainsKey(b.bodyName)) return;
            if (!CanDestroy(b, out string why))
            {
                if (by != null && by.isActiveVessel && why != null && Time.time - lastWhy > 5)
                { lastWhy = Time.time; ScreenMessages.PostScreenMessage($"The superlaser has the power, but {why}.", 5, ScreenMessageStyle.UPPER_CENTER); }
                return;
            }
            pending[b.bodyName] = UT + GlowSeconds;
            pendingHit[b.bodyName] = ((Vector3)b.transform.InverseTransformDirection((Vector3)(point - b.position))).normalized;
            Log.Info($"superlaser: {b.bodyName} hit by {by?.vesselName}'s beam: it explodes in {GlowSeconds} s");
            if (by != null && by.isActiveVessel)
                ScreenMessages.PostScreenMessage($"{b.displayName.LocalizeRemoveGender()} is breaking apart!", 3, ScreenMessageStyle.UPPER_CENTER);
        }
        static float lastWhy = -10;

        void Update()
        {
            if (HighLogic.LoadedScene != GameScenes.FLIGHT && HighLogic.LoadedScene != GameScenes.TRACKSTATION && HighLogic.LoadedScene != GameScenes.SPACECENTER) return;
            double now = UT;
            // the strikes glowing, and the ones due to blow
            if (pending.Count > 0)
            {
                var due = new List<string>();
                foreach (var kv in pending) if (now >= kv.Value) due.Add(kv.Key);
                foreach (string n in due)
                {
                    CelestialBody b = FlightGlobals.GetBodyByName(n);
                    Vector3 hit = pendingHit.TryGetValue(n, out Vector3 h) ? h : Vector3.up;
                    pending.Remove(n); pendingHit.Remove(n);
                    if (b != null) Explode(b, hit, pending.ContainsKey(n) ? pending[n] : now);
                }
            }
            foreach (var kv in pending) Blast.Glow(FlightGlobals.GetBodyByName(kv.Key), pendingHit[kv.Key], 1 - (float)((kv.Value - now) / GlowSeconds));
            // the explosions and clouds
            foreach (Wreck w in wrecks)
            {
                double t = now - w.At;
                if (t > CloudDays * Day) { if (blasts.TryGetValue(w.Name, out Blast old)) { old.Kill(); blasts.Remove(w.Name); } continue; }
                CelestialBody b = FlightGlobals.GetBodyByName(w.Name);
                if (b == null) continue;
                if (!blasts.TryGetValue(w.Name, out Blast bl)) blasts[w.Name] = bl = new Blast(b, w);
                bl.Draw(t);
            }
            Blast.EndGlows();
        }

        void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || wrecks.Count == 0) return;
            double now = UT;
            foreach (Wreck w in wrecks)
            {
                double t = now - w.At;
                if (t < 0 || t > CloudDays * Day) continue;
                CelestialBody b = FlightGlobals.GetBodyByName(w.Name);
                if (b == null || !originals.TryGetValue(w.Name, out Original o)) continue;
                double cloud = CloudRadius(o, t), fade = Math.Pow(1 - t / (CloudDays * Day), 2);
                foreach (Vessel v in FlightGlobals.VesselsLoaded)
                {
                    if (v == null || v.packed) continue;
                    double d = (v.CoMD - b.position).magnitude;
                    if (d > cloud) continue;
                    // like sunlight far too close to the Sun: kW per m², falling off with the square of the distance
                    double flux = HeatAtSurface * fade * Math.Pow(o.Radius / Math.Max(d, o.Radius), 2);
                    if (flux < 0.5) continue;
                    foreach (Part p in v.parts) p.AddThermalFlux(flux * p.radiativeArea * 0.5);
                    if (v.isActiveVessel && Time.time - lastHeatMsg > 30 && flux > 20)
                    {
                        lastHeatMsg = Time.time;
                        ScreenMessages.PostScreenMessage($"In the glowing debris of {b.displayName.LocalizeRemoveGender()}: the ship is heating up ({flux:N0} kW/m²)", 5, ScreenMessageStyle.UPPER_CENTER);
                    }
                }
            }
        }
        const double HeatAtSurface = 3000;    // kW/m² where its surface was, just after (a ship there cooks in seconds)
        static float lastHeatMsg = -100;

        /// <summary>How far the cloud has spread (m) this long after the explosion: out to its sphere of influence's edge.</summary>
        internal static double CloudRadius(Original o, double t)
        {
            double shell = o.Radius * (1 + 3.2 * (1 - Math.Exp(-t / 7)));
            double u = Math.Max(0, Math.Min(1, t / (CloudDays * Day)));
            return Math.Max(shell * 1.1, o.Radius * 3.5 + (o.Soi - o.Radius * 3.5) * Math.Sqrt(u));
        }

        // ---- Taking it away ----

        internal sealed class Original
        {
            public double Soi, Hill, Mu, Mass, Radius; public bool Atmosphere, Ocean;
            public bool PqsOn, ScaledOn; public OrbitRendererBase.DrawMode Draw; public OrbitRendererBase.DrawIcons Icons;
            public readonly Dictionary<string, KeyValuePair<Orbit, CelestialBody>> MoonOrbits = new Dictionary<string, KeyValuePair<Orbit, CelestialBody>>();
            public readonly Dictionary<string, KeyValuePair<double, double>> MoonSoi = new Dictionary<string, KeyValuePair<double, double>>();
        }
        internal static readonly Dictionary<string, Original> originals = new Dictionary<string, Original>();

        static void Explode(CelestialBody b, Vector3 hitLocal, double at)
        {
            if (IsDestroyed(b)) return;
            Log.Info($"superlaser: {b.bodyName} destroyed at UT {at:0.0}");
            var w = new Wreck { Name = b.bodyName, At = at, HitLocal = hitLocal };
            // what's on it or right by it goes with it
            double reach = b.Radius * 1.5 + (b.atmosphere ? b.atmosphereDepth : 0);
            foreach (Vessel v in new List<Vessel>(FlightGlobals.Vessels))
            {
                if (v == null || v.vesselType == VesselType.SpaceObject && v.mainBody != b) continue;
                if ((v.GetWorldPos3D() - b.position).magnitude <= reach || (v.mainBody == b && (v.LandedOrSplashed || v.situation == Vessel.Situations.PRELAUNCH)))
                {
                    Log.Info($"superlaser: {v.vesselName} destroyed with {b.bodyName}");
                    try { v.Die(); } catch (Exception e) { Log.Warn($"superlaser: couldn't destroy {v.vesselName}: {e.Message}"); }
                }
            }
            Remove(b, w, true);
            wrecks.Add(w);
            Blast.Boom(b);
            ScreenMessages.PostScreenMessage($"{b.displayName.LocalizeRemoveGender()} has been destroyed.", 8, ScreenMessageStyle.UPPER_CENTER);
        }

        /// <summary>Takes the body away: gravity, terrain, its look, its moons (fresh: from where they are now; else from
        /// the orbits kept in the save).</summary>
        internal static void Remove(CelestialBody b, Wreck w, bool fresh)
        {
            if (originals.ContainsKey(b.bodyName)) return;
            CelestialBody parent = b.referenceBody;
            var o = new Original { Soi = b.sphereOfInfluence, Hill = b.hillSphere, Mu = b.gravParameter, Mass = b.Mass, Radius = b.Radius, Atmosphere = b.atmosphere, Ocean = b.ocean };
            originals[b.bodyName] = o;
            double now = UT;
            try
            {
                // its moons: into orbit round its parent
                foreach (CelestialBody m in new List<CelestialBody>(b.orbitingBodies))
                {
                    o.MoonOrbits[m.bodyName] = new KeyValuePair<Orbit, CelestialBody>(m.orbitDriver.orbit, b);
                    o.MoonSoi[m.bodyName] = new KeyValuePair<double, double>(m.sphereOfInfluence, m.hillSphere);
                    Orbit no = null;
                    if (!fresh) foreach (ConfigNode n in w.Moons) if (n.GetValue("name") == m.bodyName) no = OrbitFrom(n, parent);
                    if (no == null)
                    {
                        Vector3d pos = m.orbit.getRelativePositionAtUT(now) + b.orbit.getRelativePositionAtUT(now);
                        Vector3d vel = m.orbit.getOrbitalVelocityAtUT(now) + b.orbit.getOrbitalVelocityAtUT(now);
                        no = new Orbit(); no.UpdateFromStateVectors(pos, vel, parent, now);
                        w.Moons.Add(OrbitNode(m.bodyName, no));
                    }
                    Reparent(m, b, parent, no);
                    Log.Info($"superlaser: {m.bodyName} now orbits {parent.bodyName} (a {no.semiMajorAxis:N0} m, e {no.eccentricity:0.###})");
                }
                // its gravity
                b.sphereOfInfluence = 1; b.hillSphere = 1;
                b.gravParameter = 1e-3; b.Mass = 1e-3 / 6.67430e-11;
                b.atmosphere = false; b.ocean = false;
                // its look
                if (b.pqsController != null) { o.PqsOn = b.pqsController.gameObject.activeSelf; b.pqsController.gameObject.SetActive(false); }
                if (b.scaledBody != null) { o.ScaledOn = b.scaledBody.activeSelf; b.scaledBody.SetActive(false); }
                OrbitRendererBase r = b.orbitDriver != null ? b.orbitDriver.Renderer : null;
                if (r != null) { o.Draw = r.drawMode; o.Icons = r.drawIcons; r.drawMode = OrbitRendererBase.DrawMode.OFF; r.drawIcons = OrbitRendererBase.DrawIcons.NONE; }
                // the map's camera off it
                if (PlanetariumCamera.fetch != null)
                {
                    if (PlanetariumCamera.fetch.target != null && PlanetariumCamera.fetch.target.celestialBody == b) PlanetariumCamera.fetch.SetTarget(parent.MapObject);
                    if (b.MapObject != null) PlanetariumCamera.fetch.targets.Remove(b.MapObject);
                }
                if (FlightGlobals.fetch != null && FlightGlobals.fetch.VesselTarget is CelestialBody tb && tb == b) FlightGlobals.fetch.SetVesselTarget(null);
            }
            catch (Exception e) { Log.Warn($"superlaser: taking {b.bodyName} away: {e}"); }
            // craft on rails round it: round its parent (loaded ones change over the way KSP changes spheres of influence)
            foreach (Vessel v in FlightGlobals.Vessels)
            {
                if (v == null || v.loaded || v.orbitDriver == null || v.orbit.referenceBody != b) continue;
                try
                {
                    Vector3d pos = v.orbit.getRelativePositionAtUT(now) + b.orbit.getRelativePositionAtUT(now);
                    Vector3d vel = v.orbit.getOrbitalVelocityAtUT(now) + b.orbit.getOrbitalVelocityAtUT(now);
                    v.orbit.UpdateFromStateVectors(pos, vel, parent, now);
                    v.orbitDriver.updateFromParameters();
                }
                catch (Exception e) { Log.Warn($"superlaser: moving {v.vesselName} off {b.bodyName}: {e.Message}"); }
            }
        }

        static void Reparent(CelestialBody m, CelestialBody from, CelestialBody to, Orbit o)
        {
            from.orbitingBodies.Remove(m);
            if (!to.orbitingBodies.Contains(m)) to.orbitingBodies.Add(m);
            m.orbitDriver.orbit = o;
            m.orbitDriver.referenceBody = to;
            m.orbitDriver.updateFromParameters();
            // its own reach, round its new parent
            m.sphereOfInfluence = o.semiMajorAxis * Math.Pow(m.Mass / to.Mass, 0.4);
            m.hillSphere = o.semiMajorAxis * (1 - o.eccentricity) * Math.Pow(m.Mass / (3 * to.Mass), 1 / 3.0);
        }

        /// <summary>Puts every destroyed body back (reverting to before, or another save).</summary>
        internal static void RestoreAllBut(HashSet<string> keep)
        {
            for (int i = wrecks.Count - 1; i >= 0; i--)
            {
                Wreck w = wrecks[i];
                if (keep.Contains(w.Name)) continue;
                CelestialBody b = FlightGlobals.GetBodyByName(w.Name);
                if (b != null) Restore(b);
                wrecks.RemoveAt(i);
                if (blasts.TryGetValue(w.Name, out Blast bl)) { bl.Kill(); blasts.Remove(w.Name); }
            }
            pending.Clear(); pendingHit.Clear();
        }

        static void Restore(CelestialBody b)
        {
            if (!originals.TryGetValue(b.bodyName, out Original o)) return;
            Log.Info($"superlaser: {b.bodyName} restored");
            try
            {
                b.sphereOfInfluence = o.Soi; b.hillSphere = o.Hill; b.gravParameter = o.Mu; b.Mass = o.Mass; b.atmosphere = o.Atmosphere; b.ocean = o.Ocean;
                if (b.pqsController != null) b.pqsController.gameObject.SetActive(o.PqsOn);
                if (b.scaledBody != null) b.scaledBody.SetActive(o.ScaledOn);
                OrbitRendererBase r = b.orbitDriver != null ? b.orbitDriver.Renderer : null;
                if (r != null) { r.drawMode = o.Draw; r.drawIcons = o.Icons; }
                if (PlanetariumCamera.fetch != null && b.MapObject != null && !PlanetariumCamera.fetch.targets.Contains(b.MapObject)) PlanetariumCamera.fetch.targets.Add(b.MapObject);
                foreach (var kv in o.MoonOrbits)
                {
                    CelestialBody m = FlightGlobals.GetBodyByName(kv.Key);
                    if (m == null) continue;
                    Reparent(m, m.referenceBody, kv.Value.Value, kv.Value.Key);
                    if (o.MoonSoi.TryGetValue(kv.Key, out var soi)) { m.sphereOfInfluence = soi.Key; m.hillSphere = soi.Value; }
                }
            }
            catch (Exception e) { Log.Warn($"superlaser: restoring {b.bodyName}: {e}"); }
            originals.Remove(b.bodyName);
        }

        internal static ConfigNode OrbitNode(string name, Orbit o)
        {
            var n = new ConfigNode("MOON");
            n.AddValue("name", name);
            n.AddValue("inc", o.inclination.ToString("R")); n.AddValue("ecc", o.eccentricity.ToString("R")); n.AddValue("sma", o.semiMajorAxis.ToString("R"));
            n.AddValue("lan", o.LAN.ToString("R")); n.AddValue("argPe", o.argumentOfPeriapsis.ToString("R")); n.AddValue("mEp", o.meanAnomalyAtEpoch.ToString("R"));
            n.AddValue("epoch", o.epoch.ToString("R"));
            return n;
        }

        static Orbit OrbitFrom(ConfigNode n, CelestialBody parent)
        {
            double D(string k) => double.Parse(n.GetValue(k), System.Globalization.CultureInfo.InvariantCulture);
            try { return new Orbit(D("inc"), D("ecc"), D("sma"), D("lan"), D("argPe"), D("mEp"), D("epoch"), parent); }
            catch { return null; }
        }

        // ---- The look ----

        static readonly Dictionary<string, Blast> blasts = new Dictionary<string, Blast>();

        void OnDestroy()
        {
            foreach (Blast b in blasts.Values) b.Kill();
            blasts.Clear();
            Blast.KillGlows();
        }

        /// <summary>One destroyed body's explosion and cloud, in scaled space.</summary>
        internal sealed class Blast
        {
            const int Streaks = 1500, Jet = 380, Back = 160, RingN = 1700, Puffs = 7, Dust = 350;   // Puffs: the haze's layers
            readonly CelestialBody body; readonly Wreck wreck; readonly Original orig;
            readonly GameObject go;
            readonly ParticleSystem streaks, glows, puffs;
            readonly ParticleSystem.Particle[] sp, gp, pp;
            readonly Vector3[] dir; readonly float[] speed, heat, size;       // per streak
            readonly Vector3[] pdir; readonly float[] pdist, psize, pspin;   // per puff/dust
            readonly Material streakMat, glowMat, puffMat;
            Light light;
            readonly Quaternion frame;

            public Blast(CelestialBody b, Wreck w)
            {
                body = b; wreck = w; originals.TryGetValue(b.bodyName, out orig);
                frame = b.transform.rotation;
                var rnd = new Random(b.bodyName.GetHashCode() ^ (int)w.At);
                go = new GameObject("FFW destroyed " + b.bodyName);
                streakMat = Visuals.Additive(Visuals.Glow, Color.white);
                glowMat = Visuals.Additive(Visuals.Glow, Color.white);
                puffMat = Visuals.Additive(Haze, Color.white);
                streaks = System("streaks", streakMat, ParticleSystemRenderMode.Stretch, Streaks + Jet + Back + RingN);
                glows = System("glow", glowMat, ParticleSystemRenderMode.Billboard, 8);
                puffs = System("cloud", puffMat, ParticleSystemRenderMode.Billboard, Puffs + Dust);
                sp = new ParticleSystem.Particle[Streaks + Jet + Back + RingN];
                gp = new ParticleSystem.Particle[8];
                pp = new ParticleSystem.Particle[Puffs + Dust];
                int n = sp.Length;
                dir = new Vector3[n]; speed = new float[n]; heat = new float[n]; size = new float[n];
                Vector3 axis = Vector3.up;              // (body-local: its spin axis)
                Vector3 hit = w.HitLocal.sqrMagnitude > 0.5f ? w.HitLocal.normalized : Vector3.right;
                for (int i = 0; i < n; i++)
                {
                    Vector3 d; float k;
                    if (i < Streaks)
                    {
                        // the shell: all round, a little flattened towards the equator (the spin)
                        d = Sphere(rnd); d.y *= 0.75f; d.Normalize(); k = R(rnd, 0.55f, 1.25f);
                    }
                    else if (i < Streaks + Jet) { d = Cone(rnd, -hit, 22); k = R(rnd, 1.4f, 2.4f); }    // out of the far side
                    else if (i < Streaks + Jet + Back) { d = Cone(rnd, hit, 35); k = R(rnd, 0.8f, 1.5f); } // blown back out of the strike
                    else
                    {
                        // the ring: thin, in the equator's plane, racing out ahead
                        float a = (float)(rnd.NextDouble() * Math.PI * 2);
                        d = new Vector3(Mathf.Cos(a), R(rnd, -0.025f, 0.025f), Mathf.Sin(a)); k = R(rnd, 0.93f, 1.07f);
                    }
                    dir[i] = d; speed[i] = k; heat[i] = R(rnd, 0.7f, 1.3f); size[i] = R(rnd, 0.6f, 1.4f);
                }
                int pn = pp.Length;
                pdir = new Vector3[pn]; pdist = new float[pn]; psize = new float[pn]; pspin = new float[pn];
                for (int i = 0; i < pn; i++)
                {
                    pdir[i] = Sphere(rnd); pdist[i] = Mathf.Pow((float)rnd.NextDouble(), i < Puffs ? 0.45f : 0.6f);
                    psize[i] = R(rnd, 0.6f, 1.3f); pspin[i] = R(rnd, 0, 360);
                }
            }

            ParticleSystem System(string name, Material mat, ParticleSystemRenderMode mode, int max)
            {
                var child = new GameObject(name); child.transform.SetParent(go.transform, false);
                child.layer = 10;                     // scaled scenery: seen from the ship's sky and on the map
                var ps = child.AddComponent<ParticleSystem>();
                var main = ps.main; main.maxParticles = max; main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.playOnAwake = false; main.loop = false; main.simulationSpeed = 0;
                var em = ps.emission; em.enabled = false;
                var r = child.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = mat; r.renderMode = mode; r.maxParticleSize = 50; r.minParticleSize = 0;
                if (mode == ParticleSystemRenderMode.Stretch) { r.lengthScale = 1.5f; r.velocityScale = 1; }
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                ps.Play(); ps.Pause();
                return ps;
            }

            static float R(Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);
            static Vector3 Sphere(Random r)
            {
                float z = R(r, -1, 1), a = R(r, 0, Mathf.PI * 2), s = Mathf.Sqrt(1 - z * z);
                return new Vector3(s * Mathf.Cos(a), z, s * Mathf.Sin(a));
            }
            static Vector3 Cone(Random r, Vector3 axis, float deg)
            {
                Vector3 d = Sphere(r);
                return Vector3.Slerp(axis.normalized, d, R(r, 0, deg) / 180f * Mathf.PI / Mathf.Max(0.01f, Vector3.Angle(axis, d) * Mathf.Deg2Rad)).normalized;
            }

            public void Draw(double t)
            {
                if (orig == null || go == null) return;
                float Rw = (float)orig.Radius, sc = (float)ScaledSpace.InverseScaleFactor;
                Vector3 c = ScaledSpace.LocalToScaledSpace(body.position);
                Quaternion rot = frame;     // (as it was when it blew: the debris doesn't turn with where the body was)
                Vector3 sun = Planetarium.fetch != null && Planetarium.fetch.Sun != null ? ((Vector3)(Planetarium.fetch.Sun.position - body.position)).normalized : Vector3.up;
                float tf = (float)t;
                float Rs = Rw * sc;

                // the explosion: the shell and its streaks, the jets, the ring (minutes)
                float E = 3.2f * (1 - Mathf.Exp(-tf / 7)) + 0.004f * Mathf.Min(tf, 3600);
                float Er = 7f * (1 - Mathf.Exp(-tf / 5)) + 0.01f * Mathf.Min(tf, 3600);
                float streakLife = Mathf.Exp(-tf / 150), ringLife = Mathf.Exp(-tf / 30);
                int live = 0;
                if (streakLife > 0.01f)
                    for (int i = 0; i < sp.Length; i++)
                    {
                        bool ring = i >= Streaks + Jet + Back;
                        float k = speed[i], r = ring ? 1 + Er * k : 0.85f + E * k;
                        Vector3 d = rot * dir[i];
                        // white-hot rock vapour cooling to a dull red; the ring hotter and shorter-lived
                        float temp = Mathf.Lerp(1300, ring ? 9000 : 6500, Mathf.Exp(-tf / ((ring ? 12 : 30) * heat[i])));
                        float bright = (ring ? ringLife * 1.3f : streakLife) * Mathf.Clamp01(0.2f + tf / 0.15f);
                        if (bright < 0.01f) continue;
                        Color col = Blackbody(temp) * bright;
                        var p = new ParticleSystem.Particle
                        {
                            position = c + d * (r * Rs),
                            velocity = d * (Rs * (ring ? 0.25f : 0.3f) * k * (0.3f + 0.7f * Mathf.Exp(-tf / 20))),   // (stretched along it: a streak)
                            startSize = Rs * (ring ? 0.035f : 0.05f) * size[i] * (1 + E * 0.15f),
                            startColor = new Color(col.r, col.g, col.b, Mathf.Clamp01(bright)),
                            remainingLifetime = 1e6f, startLifetime = 1e6f
                        };
                        sp[live++] = p;
                    }
                streaks.SetParticles(sp, live);

                // the flash and the fireball's glow
                int g = 0;
                float flash = tf < 0.15f ? 0.6f + 0.4f * tf / 0.15f : Mathf.Exp(-(tf - 0.15f) / 1.3f);   // (at once: the body is gone under it)
                if (flash > 0.01f)
                {
                    gp[g++] = Glow(c, Rs * (1.5f + 3 * (1 - Mathf.Exp(-tf / 0.8f))), new Color(1, 0.97f, 0.92f, 1) * flash);
                    gp[g++] = Glow(c, Rs * 9, new Color(1, 0.9f, 0.8f, 1) * flash * 0.4f);
                }
                float fire = Mathf.Exp(-tf / 120) * Mathf.Clamp01(tf / 0.3f);
                if (fire > 0.01f)
                {
                    Color fc = Blackbody(Mathf.Lerp(1500, 5500, Mathf.Exp(-tf / 25))) * fire;
                    gp[g++] = Glow(c, Rs * (2.2f + 2.6f * (1 - Mathf.Exp(-tf / 6))), fc * 0.9f);
                }
                glows.SetParticles(gp, g);

                // the cloud: glowing dust and gas spreading to where its sphere of influence was, a smooth haze (layers of soft
                // glow, nested, the inner ones brighter, shifted a little towards the Sun: its lit side), dimming as it
                // spreads thinner and fading out; a faint scatter of specks in it
                double cloudR = CloudRadius(orig, t);
                float u = (float)(t / (CloudDays * Day)), fade = Mathf.Pow(1 - Mathf.Clamp01(u), 1.5f) * Mathf.Clamp01((tf - 1) / 6);
                float thin = Mathf.Sqrt(Mathf.Clamp01((float)(orig.Radius * 3.5 / cloudR)));   // (the same dust over more room)
                float glowShare = Mathf.Exp(-tf / 3600);           // (its own heat's glow, for the first hours; then only sunlight)
                Color hot = Blackbody(Mathf.Lerp(1200, 2600, glowShare)), dusty = new Color(0.62f, 0.42f, 0.30f);
                float Rc = (float)cloudR * sc;
                int q = 0;
                if (fade > 0.005f)
                {
                    for (int i = 0; i < Puffs; i++)
                    {
                        float f = (i + 1f) / Puffs;                                   // (0.14 .. 1 of the cloud's radius)
                        Color col = Color.Lerp(dusty * 0.8f, hot, glowShare) * fade * (0.08f + 0.1f * thin) * (1.3f - f);
                        pp[q++] = new ParticleSystem.Particle
                        {
                            position = c + sun * (Rc * 0.18f * f), startSize = Rc * 2 * f,
                            startColor = new Color(col.r, col.g, col.b, 1), remainingLifetime = 1e6f, startLifetime = 1e6f
                        };
                    }
                    for (int i = Puffs; i < pp.Length; i++)
                    {
                        Vector3 d = rot * pdir[i];
                        float lit = 0.35f + 0.65f * Mathf.Max(0, Vector3.Dot(d, sun));
                        Color col = Color.Lerp(dusty * lit, hot, glowShare) * fade * thin * 0.18f;
                        pp[q++] = new ParticleSystem.Particle
                        {
                            position = c + d * (pdist[i] * Rc), startSize = Rs * 0.025f * psize[i] * Mathf.Sqrt((float)(cloudR / orig.Radius)),
                            startColor = new Color(col.r, col.g, col.b, 1), remainingLifetime = 1e6f, startLifetime = 1e6f
                        };
                    }
                }
                puffs.SetParticles(pp, q);

                Light(t, flash, fire);
            }

            /// <summary>A soft round haze: smooth all the way out, no hot core, fading to nothing at its edge.</summary>
            static Texture2D Haze
            {
                get
                {
                    if (haze != null) return haze;
                    const int N = 256;
                    haze = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave, name = "FFW haze" };
                    var px = new Color[N * N];
                    for (int y = 0; y < N; y++)
                        for (int x = 0; x < N; x++)
                        {
                            float dx = (x + 0.5f) / N * 2 - 1, dy = (y + 0.5f) / N * 2 - 1, r2 = dx * dx + dy * dy;
                            float v = r2 >= 1 ? 0 : Mathf.Pow(1 - r2, 2.5f);
                            px[y * N + x] = new Color(v, v, v, v);
                        }
                    haze.SetPixels(px); haze.Apply(true, true);
                    return haze;
                }
            }
            static Texture2D haze;

            static ParticleSystem.Particle Glow(Vector3 at, float size, Color c) => new ParticleSystem.Particle
            { position = at, startSize = size, startColor = new Color(c.r, c.g, c.b, 1), remainingLifetime = 1e6f, startLifetime = 1e6f };

            // In flight, its light on the ship (a second sun, for the first minutes), the nearer the brighter.
            void Light(double t, float flash, float fire)
            {
                bool want = HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null && t < 600;
                float near = 0;
                if (want)
                {
                    double d = (FlightGlobals.ActiveVessel.CoMD - body.position).magnitude;
                    near = Mathf.Clamp01((float)Math.Pow(20 * orig.Radius / Math.Max(d, 1), 2));
                    want = near > 0.01f && flash + fire > 0.01f;
                }
                if (!want) { if (light != null) light.enabled = false; return; }
                if (light == null)
                {
                    var lgo = new GameObject("FFW planet blast light"); lgo.transform.SetParent(go.transform, false);
                    light = lgo.AddComponent<Light>(); light.type = LightType.Directional; light.shadows = LightShadows.None;
                    light.cullingMask = ~((1 << 9) | (1 << 10));     // (the ship and the ground near it, not the planets in scaled space)
                }
                Vector3 from = ((Vector3)(FlightGlobals.ActiveVessel.CoMD - body.position)).normalized;
                light.transform.rotation = Quaternion.LookRotation(from);
                light.color = Color.Lerp(Blackbody(2200), Color.white, flash);
                light.intensity = (2.5f * flash + 0.8f * fire) * near;
                light.enabled = true;
            }

            /// <summary>A rough blackbody colour (1000-12000 K), brightest at 1.</summary>
            internal static Color Blackbody(float k)
            {
                float t = k / 100, r, gg, b;
                r = t <= 66 ? 1 : Mathf.Clamp01(1.2929f * Mathf.Pow(t - 60, -0.1332f));
                gg = t <= 66 ? Mathf.Clamp01(0.3901f * Mathf.Log(t) - 0.6318f) : Mathf.Clamp01(1.1298f * Mathf.Pow(t - 60, -0.0755f));
                b = t >= 66 ? 1 : t <= 19 ? 0 : Mathf.Clamp01(0.5432f * Mathf.Log(t - 10) - 1.1962f);
                return new Color(r, gg, b, 1);
            }

            public void Kill()
            {
                if (go != null) UnityEngine.Object.Destroy(go);
                foreach (Material m in new[] { streakMat, glowMat, puffMat }) if (m != null) UnityEngine.Object.Destroy(m);
            }

            // ---- The strike glowing, before it blows: the glow spreading from it, and glowing cracks branching out ----

            sealed class Strike
            {
                public GameObject Go; public ParticleSystem Glow, Cracks;
                public List<Vector3> A = new List<Vector3>(), B = new List<Vector3>();   // crack segments: body-local unit vectors
                public List<float> From = new List<float>();                            // how far from the strike each starts (radians)
                public ParticleSystem.Particle[] P;
            }
            static readonly Dictionary<string, Strike> strikes = new Dictionary<string, Strike>();
            static readonly HashSet<string> drawn = new HashSet<string>();
            static Material strikeMat;
            const float CrackReach = 1.5f;     // radians across the surface the cracks reach by the time it blows (~86 degrees)

            static ParticleSystem Small(GameObject g, string name, ParticleSystemRenderMode mode, int max)
            {
                var c = new GameObject(name) { layer = 10 }; c.transform.SetParent(g.transform, false);
                var ps = c.AddComponent<ParticleSystem>();
                var main = ps.main; main.maxParticles = max; main.simulationSpace = ParticleSystemSimulationSpace.World; main.simulationSpeed = 0; main.playOnAwake = false;
                var em = ps.emission; em.enabled = false;
                var r = c.GetComponent<ParticleSystemRenderer>();
                if (strikeMat == null) strikeMat = Visuals.Additive(Visuals.Glow, Color.white);
                r.sharedMaterial = strikeMat; r.maxParticleSize = 50; r.renderMode = mode;
                if (mode == ParticleSystemRenderMode.Stretch) { r.lengthScale = 1; r.velocityScale = 1; }
                ps.Play(); ps.Pause();
                return ps;
            }

            // The cracks: wandering lines across the sphere from the strike, forking as they go.
            static void Crack(Strike s, Random rnd, Vector3 p, Vector3 heading, float from, float length, int depth)
            {
                float step = 0.025f;
                for (float done = 0; done < length && s.A.Count < 2400; done += step)
                {
                    // turn a little, at random; then a step along the surface that way
                    heading = Quaternion.AngleAxis(R(rnd, -22, 22), p) * heading;
                    heading = (heading - p * Vector3.Dot(heading, p)).normalized;
                    Vector3 q = (Quaternion.AngleAxis(step * Mathf.Rad2Deg, Vector3.Cross(p, heading)) * p).normalized;
                    s.A.Add(p); s.B.Add(q); s.From.Add(from + done);
                    heading = (heading - q * Vector3.Dot(heading, q)).normalized;
                    p = q;
                    if (depth < 2 && rnd.NextDouble() < 0.05)
                        Crack(s, rnd, p, Quaternion.AngleAxis(R(rnd, 28, 55) * (rnd.NextDouble() < 0.5 ? -1 : 1), p) * heading, from + done, (length - done) * R(rnd, 0.35f, 0.7f), depth + 1);
                }
            }

            public static void Glow(CelestialBody b, Vector3 hitLocal, float k)
            {
                if (b == null) return;
                drawn.Add(b.bodyName);
                if (!strikes.TryGetValue(b.bodyName, out Strike s))
                {
                    s = new Strike { Go = new GameObject("FFW strike " + b.bodyName) };
                    s.Glow = Small(s.Go, "glow", ParticleSystemRenderMode.Billboard, 3);
                    s.Cracks = Small(s.Go, "cracks", ParticleSystemRenderMode.Stretch, 2500);
                    var rnd = new Random(b.bodyName.GetHashCode() ^ 7919);
                    Vector3 h = hitLocal.normalized, t0 = Vector3.Cross(h, Mathf.Abs(h.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                    int n = 14;
                    for (int i = 0; i < n; i++)
                        Crack(s, rnd, h, Quaternion.AngleAxis(360f * i / n + R(rnd, -10, 10), h) * t0, 0, CrackReach * R(rnd, 0.55f, 1), 0);
                    s.P = new ParticleSystem.Particle[s.A.Count];
                    strikes[b.bodyName] = s;
                }
                k = Mathf.Clamp01(k);
                float sc = (float)ScaledSpace.InverseScaleFactor, Rs = (float)b.Radius * sc;
                Quaternion rot = b.transform.rotation;
                Vector3 centre = ScaledSpace.LocalToScaledSpace(b.position), n0 = rot * hitLocal;
                Vector3 at = centre + n0 * Rs * 1.015f;
                float flick = 0.9f + 0.1f * Mathf.Sin(Time.time * 50);
                // the glow spreading from the strike: slowly, then faster as it builds
                float spread = k * k * (3 - 2 * k);
                var glow = new[]
                {
                    Glow(at, Rs * Mathf.Lerp(0.04f, 0.55f, spread), Blackbody(Mathf.Lerp(4500, 9000, k)) * flick),
                    Glow(at, Rs * Mathf.Lerp(0.1f, 1.5f, spread), Blackbody(3000) * (0.45f * k)),
                };
                s.Glow.SetParticles(glow, glow.Length);
                // the cracks, out as far as they've spread: white-hot at their tips, cooling to orange behind
                float reach = CrackReach * Mathf.Pow(k, 1.15f);
                int live = 0;
                for (int i = 0; i < s.A.Count; i++)
                {
                    float age = reach - s.From[i];
                    if (age < 0) continue;
                    Vector3 a = centre + rot * s.A[i] * (Rs * 1.015f), e = centre + rot * s.B[i] * (Rs * 1.015f);
                    float heat = Mathf.Exp(-age / 0.35f);
                    Color col = Blackbody(Mathf.Lerp(2200, 7000, heat)) * Mathf.Lerp(0.55f, 1.1f, heat) * (0.6f + 0.4f * k);
                    s.P[live++] = new ParticleSystem.Particle
                    {
                        position = (a + e) * 0.5f, velocity = e - a, startSize = Rs * Mathf.Lerp(0.006f, 0.011f, k),
                        startColor = new Color(col.r, col.g, col.b, 1), remainingLifetime = 1e6f, startLifetime = 1e6f
                    };
                }
                s.Cracks.SetParticles(s.P, live);
                // close by, in the flight scene: a glow there too
                Vfxr.Glow(b.position + (Vector3d)(n0 * (float)b.Radius), (float)b.Radius * Mathf.Lerp(0.02f, 0.3f, spread), 2.5f, 0.4f, Blackbody(4500), Color.white);
            }

            public static void EndGlows()
            {
                var gone = new List<string>();
                foreach (var kv in strikes) if (!drawn.Contains(kv.Key)) gone.Add(kv.Key);
                foreach (string n in gone) { UnityEngine.Object.Destroy(strikes[n].Go); strikes.Remove(n); }
                drawn.Clear();
            }

            public static void KillGlows()
            {
                foreach (var kv in strikes) if (kv.Value.Go != null) UnityEngine.Object.Destroy(kv.Value.Go);
                strikes.Clear();
            }

            // ---- The boom ----

            static SuperlaserVoice boom, rumble;
            public static void Boom(CelestialBody b)
            {
                float g = 1;
                if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null)
                {
                    double d = (FlightGlobals.ActiveVessel.CoMD - b.position).magnitude;
                    g = Mathf.Clamp(1.3f - 0.25f * (float)Math.Log10(Math.Max(1, d / b.Radius)), 0.35f, 1.4f);
                }
                if (boom == null) boom = new SuperlaserVoice("FFW planet boom");
                if (rumble == null) rumble = new SuperlaserVoice("FFW planet rumble");
                boom.Play("superlaserFire", false, g, 0.55f);
                rumble.Play("superlaserMainLoop", false, g * 0.8f, 0.5f);
            }
        }
    }

    /// <summary>The destroyed planets and moons, in the save (reverting to before brings them back).</summary>
    [KSPScenario(ScenarioCreationOptions.AddToAllGames, GameScenes.FLIGHT, GameScenes.TRACKSTATION, GameScenes.SPACECENTER, GameScenes.EDITOR)]
    public class PlanetKillScenario : ScenarioModule
    {
        public override void OnSave(ConfigNode node)
        {
            foreach (PlanetKill.Wreck w in PlanetKill.wrecks)
            {
                ConfigNode n = node.AddNode("DESTROYED");
                n.AddValue("name", w.Name);
                n.AddValue("at", w.At.ToString("R"));
                n.AddValue("hit", $"{w.HitLocal.x:R},{w.HitLocal.y:R},{w.HitLocal.z:R}");
                foreach (ConfigNode m in w.Moons) n.AddNode(m);
            }
        }

        public override void OnLoad(ConfigNode node)
        {
            var saved = new List<PlanetKill.Wreck>();
            foreach (ConfigNode n in node.GetNodes("DESTROYED"))
            {
                var w = new PlanetKill.Wreck { Name = n.GetValue("name") };
                double.TryParse(n.GetValue("at"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out w.At);
                string[] h = (n.GetValue("hit") ?? "").Split(',');
                if (h.Length == 3 && float.TryParse(h[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float x)
                    && float.TryParse(h[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float y)
                    && float.TryParse(h[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float z))
                    w.HitLocal = new Vector3(x, y, z);
                w.Moons.AddRange(n.GetNodes("MOON"));
                if (!string.IsNullOrEmpty(w.Name)) saved.Add(w);
            }
            var keep = new HashSet<string>(); foreach (var w in saved) keep.Add(w.Name);
            // a body destroyed in this session but not in this save: put back
            PlanetKill.RestoreAllBut(keep);
            foreach (PlanetKill.Wreck w in saved)
            {
                if (PlanetKill.wrecks.Exists(x => x.Name == w.Name)) continue;
                CelestialBody b = FlightGlobals.GetBodyByName(w.Name);
                if (b == null) continue;
                PlanetKill.Remove(b, w, false);
                PlanetKill.wrecks.Add(w);
            }
        }
    }
}
