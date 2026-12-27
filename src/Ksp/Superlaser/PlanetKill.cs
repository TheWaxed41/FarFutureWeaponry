using System;
using System.Collections.Generic;
using System.Reflection;
using FarFutureWeaponry.Core;
using UnityEngine;
using Random = System.Random;

namespace FarFutureWeaponry
{
    /// <summary>
    /// Planets and moons destroyed by the superlaser (stock ones, Kerbin too, not the Sun).
    /// <para>The main beam reaches a body it has the power to destroy (<see cref="Hit"/>): for <see cref="GlowSeconds"/>
    /// darkness sweeps over its surface from the strike, then an orange glow full of fine cracks spreads after it, with big
    /// jagged trenches splitting outwards evenly all round at its front, molten in their depths; then the body explodes, even if the shot has ended.
    /// What carries that look over into the explosion: <see cref="BreakLook"/>.</para>
    /// <para>It breaks into pieces, bodies of their own (<see cref="ChunkBodies"/>), and its own goes. Its gravity goes (its sphere of influence shrinks to nothing, so craft round it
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
    /// <para>Kerbin breaks the same way, but leaves a fragment, about a tenth of it, with the KSC on it
    /// (<see cref="KerbinChunk"/>): its gravity drops to the fragment's, its moons are flung into orbit round the Sun,
    /// craft on it or flying low over it die unless they're on the fragment, and craft in orbit stay round it.</para>
    /// <para>Within the cloud, for those days, a ship heats up, the closer to where the body was the faster (like flying
    /// too close to the Sun), until it breaks.</para>
    /// <para>Kept in the save (<see cref="PlanetKillScenario"/>); reverting a flight to before the shot brings it back.</para>
    /// </summary>
    [KSPAddon(KSPAddon.Startup.AllGameScenes, false)]
    public class PlanetKill : MonoBehaviour
    {
        public const float GlowSeconds = 10;      // darkness, then glow and cracks, spreading across the surface before it blows
        public const double CloudDays = 10;
        const double Day = 6 * 3600;                // a Kerbin day
        internal const string Home = "Kerbin";      // (broken, not destroyed: a fragment's left)
        internal const double FragmentMass = 0.1;   // of Kerbin's

        /// <summary>What can be destroyed now: stock planets and moons, and Outer Planets Mod's and Minor Planets Expansion's (Kerbin is broken, leaving a fragment), not the Sun.</summary>
        public static bool CanDestroy(CelestialBody b, out string why)
        {
            why = null;
            if (b == null) return false;
            if (IsDestroyed(b)) { why = "already destroyed"; return false; }
            if (b == FlightGlobals.GetHomeBody() && b.bodyName != Home) { why = "only stock Kerbin can be broken"; return false; }
            if (b.orbit == null || b.referenceBody == null || b.referenceBody == b) { why = "a star can't be destroyed"; return false; }
            if (PlanetFacts.Of(b.bodyName) != null && !Planets.Fine(b.bodyName)) { why = "changed by another mod"; return false; }
            if (b.bodyName == Home && !Planets.KscThere(b)) { why = "the KSC isn't where it was"; return false; }
            if (PlanetFacts.Of(b.bodyName) == null) { why = "only the stock planets and moons, Outer Planets Mod's and Minor Planets Expansion's can be destroyed (for now)"; return false; }
            return true;
        }

        // ---- What's been destroyed (kept in the save) ----

        internal sealed class Wreck
        {
            public string Name; public double At;           // its explosion (UT)
            public bool Fragment => Name == Home;            // (Kerbin: a fragment's left)
            public bool Broken => Fragment || Pieces.Count > 0;   // (into pieces, not to nothing)
            public bool Core => GasGiant.Is(Name);             // (Jool: its core's left, in a nebula)
            public GasGiant.Left Look;                         // (them drawn)
            public double Seconds => Core ? GasBurst.NebulaSeconds : CloudDays * Day;   // (how long its cloud lasts)
            public ConfigNode OldOrbit, NewOrbit;              // (Kerbin: where its debris carries on, and where the fragment was flung)
            public Vector3d? Kick;                             // (Kerbin: the way it's flung, in the orbits' axes)
            public double KickAt;                              // (when it was: UT; 0 before)
            public Orbit End; public bool Landed; public int Waited;   // (the orbit it ends on; whether it's there yet)
            public Vector3 HitLocal = Vector3.up;            // where the beam struck it, body-local
            public readonly List<ConfigNode> Moons = new List<ConfigNode>();   // the orbits its moons were put on
            public readonly List<ChunkBodies.State> Pieces = new List<ChunkBodies.State>();   // (its pieces; Kerbin: but its own)
            public int Asteroids;                             // still to be left round it
            public bool Bomb;                                 // (by a bomb, not the beam)
        }
        internal static readonly List<Wreck> wrecks = new List<Wreck>();
        static readonly Dictionary<string, double> pending = new Dictionary<string, double>();   // body -> UT it explodes
        static readonly Dictionary<string, Vector3> pendingHit = new Dictionary<string, Vector3>();
        static readonly HashSet<string> bombed = new HashSet<string>();      // (those of them hit by a bomb)
        static bool exploding;      // (one's blowing now: what goes off with the craft on it is no new bomb)

        public static bool IsDestroyed(CelestialBody b) { if (b == null) return false; foreach (Wreck w in wrecks) if (w.Name == b.bodyName) return true; return false; }
        /// <summary>Where a destroyed body's debris cloud is (world): where the body is, but for Kerbin, whose fragment was
        /// flung off it: the cloud carries on along Kerbin's old orbit.</summary>
        internal static Vector3d CloudCentre(CelestialBody b)
        {
            if (b != null && cloudOrbits.TryGetValue(b.bodyName, out Orbit o) && o.referenceBody != null)
                return o.referenceBody.position + o.getRelativePositionAtUT(UT).xzy;
            return b != null ? b.position : Vector3d.zero;
        }
        static readonly Dictionary<string, Orbit> cloudOrbits = new Dictionary<string, Orbit>();
        // Kerbin's fragment flung out by the blast, towards the KSC's side. It ends up on the orbit KickSpeed gives it, but
        // it leaves far faster: LaunchSpeed until it's well clear of the debris, slowing to KickSpeed by the end. The extra
        // is only in where it is: its velocity as KSP knows it is KickSpeed's all along, so a craft going in or out of its
        // sphere of influence on the way isn't flung off with it. Craft within CarryRadii go with it; others stay behind.
        internal const double KickSpeed = 3000, LaunchSpeed = 30000;      // m/s
        internal const double LaunchFast = ChunkLaunch.Fast, LaunchSlow = ChunkLaunch.Slow;         // s at full speed, then slowing
        const double CarryRadii = 2;                  // its sphere of influence on the way (Kerbin's radii)

        /// <summary>How far ahead (m) of the KickSpeed orbit from where it blew it is, this long (s) after it's flung.</summary>
        internal static double LaunchLead(double t) => ChunkLaunch.Lead(t, LaunchSpeed, KickSpeed);

        // Where it is on its way: the orbit it'll end on, less the lead it hasn't gained yet.
        void Launch()
        {
            if (wrecks.Count == 0) return;
            double now = UT;
            ChunkBodies.Launch(now);
            foreach (Wreck w in wrecks)
            {
                if (!w.Fragment) continue;
                CelestialBody b = FlightGlobals.GetBodyByName(w.Name);
                if (w.Landed)
                {
                    // (back on its way, if a save from then was loaded)
                    if (b == null || w.KickAt <= 0 || now >= w.KickAt + LaunchFast + LaunchSlow || w.End == null) continue;
                    w.Landed = false;
                    b.sphereOfInfluence = Bubble(b, w);
                    Orbit e = w.End;
                    b.orbitDriver.orbit = new Orbit(e.inclination, e.eccentricity, e.semiMajorAxis, e.LAN, e.argumentOfPeriapsis, e.meanAnomalyAtEpoch, e.epoch, b.referenceBody);
                }
                if (b == null || b.orbitDriver == null || b.orbit == null || b.referenceBody == null) continue;
                CelestialBody parent = b.referenceBody;
                if (w.NewOrbit == null)
                {
                    if (w.Kick == null) continue;
                    // (at once: craft too far off to go with it were let go of as it broke. If KSP still has one round it, a
                    // step or two for it to change over: else it'd be given the fragment's new speed)
                    if (w.Waited < 5 && Holding(b)) { w.Waited++; continue; }
                    Vector3d dir = Turned(w.Kick.Value);
                    Vector3d pos = b.orbit.getRelativePositionAtUT(now), vel = b.orbit.getOrbitalVelocityAtUT(now) + dir * KickSpeed;
                    var end = new Orbit(); end.UpdateFromStateVectors(pos + dir * LaunchLead(1e9), vel, parent, now);
                    w.NewOrbit = OrbitNode(b.bodyName, end); w.NewOrbit.name = "NEW_ORBIT";
                    w.End = end; w.KickAt = now;
                    b.orbitDriver.orbit = new Orbit(end.inclination, end.eccentricity, end.semiMajorAxis, end.LAN, end.argumentOfPeriapsis, end.meanAnomalyAtEpoch, end.epoch, parent);
                    Log.Info($"superlaser: {b.bodyName}'s fragment flung out at {LaunchSpeed / 1000:0} km/s, for a {end.semiMajorAxis:N0} m, e {end.eccentricity:0.###} orbit");
                }
                if (w.Kick == null || w.KickAt <= 0) { w.Landed = true; continue; }     // (broken before 3.20: on its orbit already)
                if (w.End == null) w.End = OrbitFrom(w.NewOrbit, parent);
                if (w.End == null) { w.Landed = true; continue; }
                double t = now - w.KickAt;
                if (t >= LaunchFast + LaunchSlow)
                {
                    w.Landed = true;
                    b.orbitDriver.orbit = w.End; b.orbitDriver.updateFromParameters();
                    Reach(b, parent);
                    Log.Info($"superlaser: {b.bodyName}'s fragment is on its new orbit");
                    continue;
                }
                Vector3d p = w.End.getRelativePositionAtUT(now) - Turned(w.Kick.Value) * (LaunchLead(1e9) - LaunchLead(t));
                b.orbitDriver.orbit.UpdateFromStateVectors(p, w.End.getOrbitalVelocityAtUT(now), parent, now);
                b.sphereOfInfluence = Bubble(b, w);
            }
            if (Time.time >= nextReach) { nextReach = Time.time + 1; Reaches(); }
            SkyCheck();
        }
        static float nextReach;

        /// <summary>A direction as the orbits have it now, kept against the stars and back. The axes KSP gives orbits' positions
        /// in turn with whichever body the ship's low over: a direction kept in them is wrong once they've turned.</summary>
        internal static Vector3d Still(Vector3d d) => Planetarium.Zup.LocalToWorld(d);
        internal static Vector3d Turned(Vector3d d) => Planetarium.Zup.WorldToLocal(d);

        // How far the fragment holds craft on its way: just far enough for those round it (else it'd sweep up any it passes).
        static double Bubble(CelestialBody b, Wreck w)
        {
            double r = originals.TryGetValue(w.Name, out Original o) ? o.Radius : b.Radius;
            return Held(b, r, settled.TryGetValue(b.bodyName, out double far) ? Math.Max(far, r * CarryRadii) : r * CarryRadii);
        }
        /// <summary>Far enough to hold the craft round it (at least and at most so far, m).</summary>
        internal static double Held(CelestialBody b, double least, double most)
        {
            double far = least;
            foreach (Vessel v in FlightGlobals.Vessels)
                if (v != null && v.orbitDriver != null && v.orbit != null && v.orbit.referenceBody == b)
                {
                    // (its orbit's furthest point, if it has one: it may still be on its way there)
                    double top = v.orbit.eccentricity < 1 ? v.orbit.ApR : 0; if (double.IsNaN(top) || double.IsInfinity(top)) top = 0;
                    far = Math.Max(far, Math.Max((v.GetWorldPos3D() - b.position).magnitude, top) * 1.1 + 20000);
                }
            return Math.Min(far, most);
        }

        // ---- KSP's Set Orbit cheat ----

        // It allows no orbit further out than the body's reach. A piece still flying out has next to none, so a ship set round
        // it was put in the middle of it. For that moment it has the reach it'll have in the end; from then on it holds the ship.
        static readonly Dictionary<string, double> settled = new Dictionary<string, double>();
        internal static void InstallPatch()
        {
            HarmonyBridge.Prefix(typeof(FlightGlobals).GetMethod("SetShipOrbit"), typeof(PlanetKill).GetMethod(nameof(BeforeSetOrbit), BindingFlags.Static | BindingFlags.NonPublic));
            HarmonyBridge.Prefix(typeof(OrbitRenderer).GetMethod("DrawOrbit", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public), typeof(PlanetKill).GetMethod(nameof(BeforeDrawOrbit), BindingFlags.Static | BindingFlags.NonPublic));
        }

        // A body that's gone has no orbit line. (Turning it off once isn't enough: KSP turns them all on again each time the map
        // opens, and makes new ones for each scene.)
        static void BeforeDrawOrbit(OrbitRenderer __instance, ref OrbitRendererBase.DrawMode mode)
        {
            if (wrecks.Count == 0 || __instance.celestialBody is null || !IsGone(__instance.celestialBody)) return;
            mode = OrbitRendererBase.DrawMode.OFF; __instance.drawIcons = OrbitRendererBase.DrawIcons.NONE;
        }

        static void BeforeSetOrbit(int selBodyIndex, double ecc, double sma)
        {
            try
            {
                if (selBodyIndex < 0 || selBodyIndex >= FlightGlobals.Bodies.Count) return;
                CelestialBody b = FlightGlobals.Bodies[selBodyIndex];
                bool flying = ChunkBodies.Flying(b); foreach (Wreck w in wrecks) flying |= w.Fragment && !w.Landed && w.Name == b.bodyName;
                if (!flying || b.referenceBody == null || b.orbit == null) return;
                double reach = Full(b, b.referenceBody); if (double.IsNaN(reach) || reach <= b.sphereOfInfluence) return;
                b.sphereOfInfluence = b.hillSphere = settled[b.bodyName] = reach;
                Log.Info($"superlaser: an orbit set round {b.bodyName} as it flies out ({sma / 1000:N0} km, e {ecc:0.###}): its reach is {reach / 1000:N0} km for it");
            }
            catch (Exception e) { Log.Warn($"superlaser: before an orbit is set: {e.Message}"); }
        }

        // The moons let go, the fragment and the pieces: near each other at first, so each one's gravity only reaches its share of
        // the way to the others (KSP's own reckoning, for bodies far apart, had the Mun's over everything there).
        static void Reaches() { foreach (Wreck w in wrecks) Reaches(w); }
        static void Reaches(Wreck w)
        {
            if (!originals.TryGetValue(w.Name, out Original o)) return;
            CelestialBody own = FlightGlobals.GetBodyByName(w.Name);
            if (own == null) return;
            var all = new List<CelestialBody>(); var least = new List<double>();        // (least: 0 if it's not to be set)
            foreach (var kv in o.MoonSoi)
            {
                CelestialBody m = FlightGlobals.GetBodyByName(kv.Key);
                if (m != null && !originals.ContainsKey(kv.Key) && m.referenceBody == own.referenceBody) { all.Add(m); least.Add(kv.Value.Key); }
            }
            if (w.Fragment)
            {
                all.Add(own); least.Add(w.Landed ? own.Radius * 3 : 0);
            }
            foreach (ChunkBodies.State p in w.Pieces) if (ChunkBodies.BodyOf(p.Name) is CelestialBody pb && pb.referenceBody == own.referenceBody) { all.Add(pb); least.Add(p.Landed ? pb.Radius * 3 : 0); }
            if (w.Core) { all.Add(own); least.Add(own.Radius * 3); }
            for (int i = 0; i < all.Count; i++)
            {
                if (least[i] <= 0) continue;
                CelestialBody m = all[i];
                double reach = Full(m, m.referenceBody);
                for (int j = 0; j < all.Count; j++)
                    if (j != i) reach = Math.Min(reach, LooseReach.Share(m.Mass, all[j].Mass, (m.position - all[j].position).magnitude));
                m.sphereOfInfluence = m.hillSphere = Math.Max(reach, least[i]);
            }
        }

        static double Full(CelestialBody b, CelestialBody parent) => b.orbit.semiMajorAxis * (1 - b.orbit.eccentricity) * Math.Pow(b.Mass / parent.Mass, 0.4);

        // Whether the solar system turned round the ship as Kerbin broke (it did in 3.22): said in the log.
        static double skyAt = double.NaN; static float skyUntil;
        static void SkyMark() { skyAt = Planetarium.InverseRotAngle; skyUntil = Time.time + 5; }
        static void SkyCheck()
        {
            if (double.IsNaN(skyAt) || Time.time < skyUntil) return;
            double turned = Math.Abs(Math.IEEERemainder(Planetarium.InverseRotAngle - skyAt, 360));
            skyAt = double.NaN;
            var by = new List<string>(); foreach (CelestialBody b in FlightGlobals.Bodies) if (b.inverseRotation) by.Add(b.bodyName);
            Log.Info($"superlaser: since Kerbin broke the sky has turned {turned:0.###} degrees round the ship{(by.Count > 0 ? " (with " + string.Join(", ", by) + ")" : "")}");
        }

        static bool Holding(CelestialBody b)
        {
            foreach (Vessel v in FlightGlobals.VesselsLoaded)
                if (v != null && v.orbitDriver != null && v.orbitDriver.referenceBody == b && (v.GetWorldPos3D() - b.position).magnitude > b.sphereOfInfluence) return true;
            return false;
        }

        // Craft round Kerbin too far off to go with its fragment: round its parent now, as they were going, before it moves.
        static void LetGo(CelestialBody b, Vector3d centre, double reach)
        {
            CelestialBody parent = b.referenceBody;
            double now = UT; bool active = false;
            foreach (Vessel v in new List<Vessel>(FlightGlobals.Vessels))
            {
                if (v == null || v.orbitDriver == null || v.orbit == null || v.orbit.referenceBody != b || v.LandedOrSplashed || v.situation == Vessel.Situations.PRELAUNCH) continue;
                if ((v.GetWorldPos3D() - centre).magnitude <= reach) continue;
                try
                {
                    if (v.loaded && !v.packed) v.orbitDriver.RecalculateOrbit(parent);
                    else
                    {
                        v.orbit.UpdateFromStateVectors(v.orbit.getRelativePositionAtUT(now) + b.orbit.getRelativePositionAtUT(now), v.orbit.getOrbitalVelocityAtUT(now) + b.orbit.getOrbitalVelocityAtUT(now), parent, now);
                        v.orbitDriver.updateFromParameters();
                        if (v.loaded) GameEvents.onVesselSOIChanged.Fire(new GameEvents.HostedFromToAction<Vessel, CelestialBody>(v, b, parent));
                    }
                    active |= v == FlightGlobals.ActiveVessel;
                }
                catch (Exception e) { Log.Warn($"superlaser: {v.vesselName} letting go of Kerbin: {e.Message}"); }
            }
            if (active) OrbitPhysicsManager.CheckReferenceFrame();
        }

        /// <summary>Kerbin's radius (m) and gravity (g) before it broke.</summary>
        internal static void HomeWas(CelestialBody b, out double radius, out double gee)
        {
            bool broken = originals.TryGetValue(b.bodyName, out Original o) && o.Fragment;
            radius = broken ? o.Radius : b.Radius; gee = broken ? o.Gee : b.GeeASL;
        }

        // Its sphere of influence, from its mass and orbit.
        internal static void Reach(CelestialBody b, CelestialBody parent)
        {
            b.sphereOfInfluence = b.hillSphere = Full(b, parent);
            nextReach = 0;      // (less, with others near: Reaches)
        }

        /// <summary>Destroyed with nothing left of it (not Kerbin's fragment, or Jool's core).</summary>
        public static bool IsGone(CelestialBody b) => IsDestroyed(b) && b.bodyName != Home && !GasGiant.Is(b);
        static double UT => Planetarium.GetUniversalTime();

        /// <summary>The main beam is on this body (it has the power to destroy it), striking it here (world).</summary>
        public static void Hit(CelestialBody b, Vector3d point, Vessel by)
        {
            if (b == null || pending.ContainsKey(b.bodyName)) return;
            if (!CanDestroy(b, out string why))
            {
                if (by != null && by.isActiveVessel && why != null && Time.time - lastWhy > 5)
                { lastWhy = Time.time; ScreenMessages.PostScreenMessage($"{b.displayName.LocalizeRemoveGender()} can't be destroyed", 5, ScreenMessageStyle.UPPER_CENTER); }
                return;
            }
            Begin(b, point, false);
            Log.Info($"superlaser: {b.bodyName} hit by {by?.vesselName}'s beam: it explodes in {GlowSeconds} s");
        }

        /// <summary>An accumulator goes off here (world), with this much in it (power x seconds). On (or just over) the ground of a
        /// body, or low in a gas giant's air, with enough to have kept up for 5 s a beam that destroys it: it does. True if so.</summary>
        public static bool Bomb(CelestialBody b, Vector3d at, double stored)
        {
            if (b == null || exploding || IsDestroyed(b)) return false;
            double needs = BombBurst.Needs(Superlaser.PowerToDestroy(b.Mass));
            b.GetLatLonAlt(at, out double lat, out double lon, out double alt);
            bool gas = GasGiant.Is(b);
            double ground = gas || b.pqsController == null ? 0 : Math.Max(b.TerrainAltitude(lat, lon, true), b.ocean ? 0 : double.MinValue);
            if (!BombBurst.Placed(gas, alt, ground) || pending.ContainsKey(b.bodyName)) return false;
            if (stored < needs || !CanDestroy(b, out string why))
            {
                Log.Info($"superlaser: a bomb on {b.bodyName}, {stored:N0} power-seconds of the {needs:N0} it takes to destroy it");
                return false;
            }
            Begin(b, at, true);
            // (the flash where it went off, on the screen)
            ScreenFx.Blaze(at, ChunkPlan.Size(b.bodyName, b.Radius) * 0.35, 1);
            Log.Info($"superlaser: {b.bodyName} struck by a bomb of {stored:N0} power-seconds (it takes {needs:N0}), {alt - ground:N0} m up at {lat:0.00}, {lon:0.00}: it explodes in {GlowSeconds} s");
            return true;
        }

        /// <summary>One's about to explode, or is just now.</summary>
        internal static bool Breaking => exploding || pending.Count > 0;
        /// <summary>It's been struck hard enough and is about to explode (or is just now).</summary>
        internal static bool Ending(CelestialBody b) => b != null && (exploding || pending.ContainsKey(b.bodyName));

        static void Begin(CelestialBody b, Vector3d point, bool bomb)
        {
            pending[b.bodyName] = UT + GlowSeconds;
            pendingHit[b.bodyName] = ((Vector3)b.transform.InverseTransformDirection((Vector3)(point - b.position))).normalized;
            if (bomb) bombed.Add(b.bodyName); else bombed.Remove(b.bodyName);
            if (b.bodyName == Home) KerbinChunk.Prepare(b);     // (its fragment's look, made while it breaks)
            else ChunkBodies.Struck(b);
            GasGiant.Quiet();
            if (!Boils(b)) AirHoles.Pierce(b, pendingHit[b.bodyName], 1, GlowSeconds, true);
        }
        // Jool: its clouds bored through and lit from below, not cracked (its look does without the hole in the air).
        static bool Boils(CelestialBody b) => GasGiant.Is(b) && GasGiant.CanStrike;
        /// <summary>Which way the Sun is from here (world).</summary>
        internal static Vector3 SunFrom(Vector3d at) =>
            Planetarium.fetch != null && Planetarium.fetch.Sun != null ? (Vector3)(Planetarium.fetch.Sun.position - at).normalized : Vector3.up;

        static readonly HashSet<string> flashed = new HashSet<string>();
        static float splitting;      // (real s: how long Kerbin has been splitting)
        static float lastWhy = -10;

        static readonly Guard every = new Guard("superlaser: planets"), step = new Guard("superlaser: planets, each step"), drawing = new Guard("superlaser: drawing planets"),
            launching = new Guard("superlaser: flinging the fragment out"), wreckage = new Guard("superlaser: drawing destroyed planets");
        void Update() { if (every.On) try { Tick(); every.Ok(); } catch (Exception e) { every.Failed(e); } }

        void Tick()
        {
            if (HighLogic.LoadedSceneIsEditor && KerbinChunk.Active) KscOutside.Editor();
            if (HighLogic.LoadedScene != GameScenes.FLIGHT && HighLogic.LoadedScene != GameScenes.TRACKSTATION && HighLogic.LoadedScene != GameScenes.SPACECENTER) return;
            KscOutside.Quiet(HighLogic.LoadedScene == GameScenes.SPACECENTER && KerbinChunk.Active);
            if (KerbinChunk.Active && HighLogic.LoadedScene != GameScenes.TRACKSTATION) KscOutside.TakeStars();
            double now = UT;
            Frames();
            own.Reset(); own.Start();
            // the strikes glowing, and the ones due to blow
            if (pending.Count > 0)
            {
                var due = new List<string>();
                foreach (var kv in pending) if (now >= kv.Value) due.Add(kv.Key);
                foreach (string n in due)
                {
                    CelestialBody b = FlightGlobals.GetBodyByName(n);
                    Vector3 hit = pendingHit.TryGetValue(n, out Vector3 h) ? h : Vector3.up;
                    // one that breaks into pieces splits first; it blows as soon as its gaps have been drawn full of light
                    if (b != null && BreakLook.Ready(n) && splitting < BreakLook.SplitSeconds)
                    {
                        if (Time.timeScale > 0) splitting = Mathf.Min(splitting + Mathf.Min(Time.unscaledDeltaTime, 0.1f), BreakLook.SplitSeconds);
                        continue;
                    }
                    // the flash first, a frame before: taking a planet away stops the game for a moment, and that's what stays on
                    // the screen meanwhile (not the gaps)
                    if (b != null && flashed.Add(n)) { ScreenFx.Blaze(b.position, ChunkPlan.Size(b.bodyName, b.Radius), GasGiant.Is(b) ? 0.4f : 1); continue; }
                    flashed.Remove(n);
                    splitting = 0;
                    pending.Remove(n); pendingHit.Remove(n);
                    bool bomb = bombed.Remove(n);
                    if (b == null) continue;
                    exploding = true;
                    try { Explode(b, hit, now, bomb); }
                    catch (Exception e)
                    {
                        // (left half done, it would be in the save: put back)
                        Log.Error($"superlaser: destroying {n}: {e}");
                        wrecks.RemoveAll(w => w.Name == n); PutBack(b);
                    }
                    finally { exploding = false; }
                }
            }
            // (its air all pushed off it: nothing need draw it any more)
            foreach (string n in pending.Keys) if (!OtherMods.Airless(n) && AirHoles.Covered(n)) OtherMods.AirOff(FlightGlobals.GetBodyByName(n));
            OtherMods.AirTick();
            foreach (var kv in pending)
            {
                CelestialBody b = FlightGlobals.GetBodyByName(kv.Key);
                if (GasGiant.Is(b)) GasGiant.Roar(b, GlowSeconds - (kv.Value - now));
                if (!Boils(b)) Blast.LocalGlow(b, pendingHit[kv.Key], 1 - (float)((kv.Value - now) / GlowSeconds));
            }
            KerbinChunk.Update();
            ChunkBodies.Update();
            Craters.Sync(false);
            Ground();
            Asteroids(now);
            drewFrame = -1;
            own.Stop();
        }

        // The pieces of what's destroyed.
        static HashSet<string> PiecesOut() { var names = new HashSet<string>(); foreach (Wreck w in wrecks) foreach (ChunkBodies.State p in w.Pieces) names.Add(p.Name); return names; }

        // How long frames take in the three minutes after a planet's broken, to the log: what a stutter is, and whether it's ours.
        readonly System.Diagnostics.Stopwatch own = new System.Diagnostics.Stopwatch();
        FrameTally tally; string tallyOf; double tallyAt = double.NaN; float tallyFrom, tallyNext; int tallyGc;
        void Frames()
        {
            if (!HighLogic.LoadedSceneIsFlight) { tally = null; return; }
            float t = Time.realtimeSinceStartup;
            Wreck last = null;
            foreach (Wreck x in wrecks) if (last == null || x.At > last.At) last = x;
            if (last != null && last.At != tallyAt && UT >= last.At && UT - last.At < 60)
            {
                tallyAt = last.At; tallyOf = last.Name; tally = new FrameTally();
                tallyFrom = t; tallyNext = t + 30; tallyGc = GC.CollectionCount(0);
                return;
            }
            if (tally == null) return;
            // (this frame's length is the last one's, and so is what we took of it)
            tally.Add(t - tallyFrom, Time.unscaledDeltaTime * 1000, own.Elapsed.TotalMilliseconds);
            if (t < tallyNext) return;
            int gc = GC.CollectionCount(0);
            Log.Info($"superlaser: frames after {tallyOf} broke, to {t - tallyFrom:0} s: {tally.Report()}; {gc - tallyGc} garbage collections");
            tallyGc = gc; tallyNext = t + 30;
            tally = t - tallyFrom > 175 ? null : new FrameTally();
        }

        // A planet's ground mapped for its pieces, a little each frame while there's a superlaser that could need it: Kerbin's, and
        // that of the body the ship's at or has as its target. Once one's struck: faster, and everything that can be ready is.
        float nextAhead;
        Vessel groundFor; int groundParts; bool groundWanted;
        readonly HashSet<string> mapped = new HashSet<string>();      // (all there already, or can't be)
        void Ground()
        {
            if (!HighLogic.LoadedSceneIsFlight) return;
            Vessel v = FlightGlobals.ActiveVessel;
            if (v != null && v.loaded && (v != groundFor || v.parts.Count != groundParts))
            {
                groundFor = v; groundParts = v.parts.Count; mapped.Clear();
                groundWanted = v.FindPartModuleImplementing<ModuleFFWBeamGenerator>() != null;
                if (groundWanted) GasGiant.Ahead();
            }
            foreach (string n in pending.Keys)
                if (n == Home || ChunkBodies.Breaks(n))
                    try { Ready(FlightGlobals.GetBodyByName(n), n, 15); return; }       // (one at a time: the first struck)
                    catch (Exception e) { Failed(n, e); }
            if (!groundWanted || v == null) return;
            ITargetable aim = FlightGlobals.fetch != null ? FlightGlobals.fetch.VesselTarget : null;
            foreach (CelestialBody b in new[] { FlightGlobals.GetBodyByName(Home), v.mainBody, aim as CelestialBody ?? aim?.GetVessel()?.mainBody })
            {
                if (b == null || mapped.Contains(b.bodyName) || IsDestroyed(b) || (b.bodyName != Home && !ChunkBodies.Breaks(b.bodyName))) continue;
                try { if (Mapped(b, 2, false)) mapped.Add(b.bodyName); }
                catch (Exception e) { Failed(b.bodyName, e); }
                return;
            }
        }
        void Failed(string n, Exception e) { if (mapped.Add(n)) Log.Warn($"superlaser: mapping {n}'s ground: {e}"); }

        // Goes on with it for this long (ms): true once it's all there.
        static bool Mapped(CelestialBody b, double ms, bool hit)
        {
            if (b.bodyName != Home) return ChunkBodies.Gather(b, ms, hit);
            if (KerbinChunk.Active) return true;
            if (KerbinChunk.GroundReady) return ChunkBodies.Gather(b, ms, hit);
            KerbinChunk.Gather(b, ms); return false;
        }

        void Ready(CelestialBody b, string n, double ms)
        {
            if (b == null || IsDestroyed(b)) return;
            bool there = Mapped(b, ms, true);
            if (n == Home) KerbinChunk.PreScale(b);
            if (there)
            {
                List<ChunkField> shapes = ChunkBodies.Fields(n);
                if (n == Home) shapes.Insert(0, KerbinChunk.FieldFor(b));
                BreakLook.Prepare(n, shapes);
            }
            // everything that can be ready is, before it blows: a piece of it at a time
            if (Time.time >= nextAhead && !ScreenFx.Busy && (BreakLook.Ahead() || (n == Home && KerbinChunk.Ahead()) || ChunkBodies.Ahead(n))) nextAhead = Time.time + 0.2f;
        }

        // ---- Asteroids left round it ----

        // Each is a craft to KSP and to every mod that looks at craft: about a tenth of a second. Nobody's tracking them, so they
        // show on the map and nowhere else: they're made as it's opened (or in the tracking station or at the space centre), all
        // at once. While the explosion was being watched, one after another, they were five seconds of stutter.
        void Asteroids(double now)
        {
            if (HighLogic.LoadedSceneIsFlight && !MapView.MapIsEnabled) return;
            foreach (Wreck w in wrecks)
            {
                if (w.Asteroids <= 0 || now < w.At + 3) continue;
                int n = w.Asteroids; w.Asteroids = 0;
                var took = System.Diagnostics.Stopwatch.StartNew();
                try { for (int i = 0; i < n; i++) Asteroid(w, now); }
                catch (Exception e) { Log.Warn($"superlaser: asteroids round {w.Name}: {e}"); }
                Log.Info($"superlaser: {n} asteroids left round {w.Name}, in {took.ElapsedMilliseconds} ms");
            }
        }

        static readonly Random rocks = new Random();
        static void Asteroid(Wreck w, double now)
        {
            CelestialBody b = FlightGlobals.GetBodyByName(w.Name);
            if (b == null || b.orbit == null || HighLogic.CurrentGame == null || !originals.TryGetValue(w.Name, out Original o)) return;
            // (Kerbin: where its debris is, not its fragment)
            Orbit at = cloudOrbits.TryGetValue(w.Name, out Orbit c) ? c : b.orbit;
            CelestialBody parent = at.referenceBody;
            Vector3d centre = at.getRelativePositionAtUT(now), vel = at.getOrbitalVelocityAtUT(now);
            for (int tries = 0; tries < 60; tries++)
            {
                double z = rocks.NextDouble() * 2 - 1, a = rocks.NextDouble() * 2 * Math.PI, s = Math.Sqrt(1 - z * z);
                var d = new Vector3d(s * Math.Cos(a), s * Math.Sin(a), z);
                // (out of the way of the pieces, which would sweep it up)
                bool clear = w.Kick == null || Vector3d.Dot(d, Turned(w.Kick.Value)) < 0.75;
                foreach (ChunkBodies.State p in w.Pieces) clear &= Vector3d.Dot(d, Turned(p.Kick)) < 0.75;
                Vector3d rel = d * (o.Size * (2.3 + 3.5 * rocks.NextDouble()));
                Vector3d world = parent.position + (centre + rel).xzy;
                foreach (Vessel v in FlightGlobals.VesselsLoaded) clear &= v == null || (v.GetWorldPos3D() - world).magnitude > 50000;
                if (!clear) continue;
                var orbit = new Orbit();
                // drifting slowly outwards
                orbit.UpdateFromStateVectors(centre + rel, vel + d * (10 + 90 * rocks.NextDouble()), parent, now);
                ConfigNode node = ProtoVessel.CreateVesselNode(DiscoverableObjectsUtil.GenerateAsteroidName(), VesselType.SpaceObject, orbit, 0,
                    new[] { ProtoVessel.CreatePartNode("PotatoRoid", (uint)rocks.Next()) }, new ConfigNode("ACTIONGROUPS"),
                    ProtoVessel.CreateDiscoveryNode(DiscoveryLevels.Unowned, UntrackedObjectClass.I, AsteroidLife, AsteroidLife));
                ProtoVessel made = HighLogic.CurrentGame.AddVessel(node);
                if (made != null && made.vesselRef != null) GameEvents.onAsteroidSpawned.Fire(made.vesselRef);
                return;
            }
        }
        const double AsteroidLife = 2e8;        // s it can go untracked before KSP forgets it (about 20 years)

        // What's drawn in scaled space is placed just before the scaled-space camera draws: placed in Update, it lagged a
        // frame behind the map camera and jittered as the view moved.
        int drewFrame = -1;
        void LateUpdate() { KerbinChunk.Keep(); BreakView.Tick(); }      // (before other mods look at it, and again before it's drawn)
        void OnEnable() { Camera.onPreCull += PreCull; }
        void OnDisable() { Camera.onPreCull -= PreCull; }

        // (an error thrown out of here would keep other mods' drawing from being done)
        void PreCull(Camera cam) { if (drawing.On) try { Drawn(cam); drawing.Ok(); } catch (Exception e) { drawing.Failed(e); } }

        void Drawn(Camera cam)
        {
            if (cam == null) return;
            KerbinChunk.BeforeDraw();
            ChunkBodies.BeforeDraw();
            if (FlightCamera.fetch != null && cam == FlightCamera.fetch.mainCamera) { AirHoles.DrawNear(cam); GasGiant.DrawNear(cam); Craters.Draw(cam); Litter.Draw(cam); }
            if (drewFrame == Time.frameCount) return;
            Camera scaled = ScaledCamera.Instance != null ? ScaledCamera.Instance.cam : null;
            if (cam != scaled && (PlanetariumCamera.Camera == null || cam != PlanetariumCamera.Camera)) return;
            drewFrame = Time.frameCount;
            BreakView.Show();
            if (wreckage.On) try { DrawScaled(cam); wreckage.Ok(); } catch (Exception e) { wreckage.Failed(e); }
        }

        void DrawScaled(Camera cam)
        {
            if (HighLogic.LoadedScene != GameScenes.FLIGHT && HighLogic.LoadedScene != GameScenes.TRACKSTATION && HighLogic.LoadedScene != GameScenes.SPACECENTER) return;
            double now = UT;
            foreach (var kv in pending)
            {
                CelestialBody b = FlightGlobals.GetBodyByName(kv.Key); float left = (float)(kv.Value - now);
                if (Boils(b)) GasGiant.Draw(b, pendingHit[kv.Key], 1 - left / (float)GlowSeconds, (float)GlowSeconds - left, cam, bombed.Contains(kv.Key));
                else Blast.Glow(b, pendingHit[kv.Key], 1 - left / (float)GlowSeconds, bombed.Contains(kv.Key));
            }
            GasGiant.EndStrikes();
            // the explosions and clouds
            foreach (Wreck w in wrecks)
            {
                double t = now - w.At;
                if (w.Core && FlightGlobals.GetBodyByName(w.Name) is CelestialBody cored && originals.TryGetValue(w.Name, out Original whole))
                {
                    if (w.Look == null) w.Look = new GasGiant.Left(cored, w, whole.Radius);
                    w.Look.Draw(Math.Max(0, t), cam);
                }
                if (t > (w.Core && GasGiant.Left.HasGas ? 7200 : w.Seconds)) { if (blasts.TryGetValue(w.Name, out Blast old)) { old.Kill(); blasts.Remove(w.Name); } continue; }
                CelestialBody b = FlightGlobals.GetBodyByName(w.Name);
                if (b == null) continue;
                if (!blasts.TryGetValue(w.Name, out Blast bl)) blasts[w.Name] = bl = new Blast(b, w);
                bl.Draw(t);
            }
            foreach (Wreck w in wrecks) if (w.Broken) BreakLook.Update(w.Name, Math.Max(0, now - w.At));
            Blast.EndGlows();
            Blasts.DrawFar();
            AirHoles.Draw();
        }

        System.Collections.IEnumerator Start()
        {
            // other mods (and KSP) set Kerbin up again in each scene: take it back to the fragment, now and once they're done
            KerbinChunk.Refresh();
            yield return new WaitForSeconds(2);
            Resets.Say();
            KerbinChunk.Refresh();
            yield return new WaitForSeconds(8);
            KerbinChunk.Refresh();
        }

        void FixedUpdate() { if (step.On) try { Step(); step.Ok(); } catch (Exception e) { step.Failed(e); } }

        void Step()
        {
            launching.Run(Launch);
            if (!HighLogic.LoadedSceneIsFlight || wrecks.Count == 0) return;
            double now = UT;
            foreach (Wreck w in wrecks)
            {
                double t = now - w.At;
                CelestialBody b = FlightGlobals.GetBodyByName(w.Name);
                if (w.Core && b != null && originals.ContainsKey(w.Name)) { GasGiant.Touch(b); w.Look?.Feel(); }
                if (t < 0 || t > CloudDays * Day) continue;
                if (b == null || !originals.TryGetValue(w.Name, out Original o)) continue;
                double cloud = CloudRadius(o, t), fade = Math.Pow(1 - t / (CloudDays * Day), 2);
                foreach (Vessel v in FlightGlobals.VesselsLoaded)
                {
                    if (v == null || v.packed || v.vesselType == VesselType.SpaceObject) continue;
                    double d = (v.CoMD - CloudCentre(b)).magnitude;
                    if (d > cloud) continue;
                    // like sunlight far too close to the Sun: kW per m², falling off with the square of the distance
                    double flux = HeatAtSurface * o.HeatShare * fade * Math.Pow(o.Size / Math.Max(d, o.Size), 2);
                    if (flux < 0.5) continue;
                    foreach (Part p in v.parts) p.AddThermalFlux(flux * p.radiativeArea * 0.5);
                    if (v.isActiveVessel && Time.time - lastHeatMsg > 30 && flux > 20)
                    {
                        lastHeatMsg = Time.time;
                        ScreenMessages.PostScreenMessage($"Debris heat: {flux:N0} kW/m²", 5, ScreenMessageStyle.UPPER_CENTER);
                    }
                }
            }
        }
        const double HeatAtSurface = 3000;    // kW/m² where its surface was, just after (a ship there cooks in seconds)
        const double KerbinHeat = 25;         // kW/m² (Kerbin's: weaker, so a quick launch through it can be survived)
        static float lastHeatMsg = -100;

        /// <summary>How far the cloud has spread (m) this long after the explosion: out to its sphere of influence's edge.</summary>
        internal static double CloudRadius(Original o, double t)
        {
            if (o.Core) return GasBurst.CloudRadius(o.Radius, t);
            return DebrisSpeed.Haze(o.Mu, o.Size, o.Soi, t, CloudDays * Day);
        }

        // ---- Taking it away ----

        internal sealed class Original
        {
            public double Soi, Hill, Mu, Mass, Radius, Gee, GMag, HeatShare = 1, Girth = 1;
            /// <summary>Its radius on average: more than KSP's for a lump (<see cref="ChunkPlan.Girth"/>).</summary>
            public double Size => Radius * Girth;
            public bool Atmosphere, Ocean, Fragment, Core; public double AirDepth;
            public Orbit OwnOrbit;
            public bool PqsOn, ScaledOn; public OrbitRendererBase.DrawMode Draw = OrbitRendererBase.DrawMode.REDRAW_AND_RECALCULATE; public OrbitRendererBase.DrawIcons Icons = OrbitRendererBase.DrawIcons.OBJ;
            public readonly Dictionary<string, KeyValuePair<Orbit, CelestialBody>> MoonOrbits = new Dictionary<string, KeyValuePair<Orbit, CelestialBody>>();
            public readonly Dictionary<string, KeyValuePair<double, double>> MoonSoi = new Dictionary<string, KeyValuePair<double, double>>();
        }
        internal static readonly Dictionary<string, Original> originals = new Dictionary<string, Original>();

        static void Explode(CelestialBody b, Vector3 hitLocal, double at, bool bomb)
        {
            if (IsDestroyed(b)) return;
            Log.Info($"superlaser: {b.bodyName} destroyed at UT {at:0.0}");
            var w = new Wreck { Name = b.bodyName, At = at, HitLocal = hitLocal, Bomb = bomb, Asteroids = FfwOptions.Asteroids && !GasGiant.Is(b) ? DebrisAsteroids.Count(b.Radius) : 0 };     // (Jool: no rock in it)
            if (w.Asteroids > 0) Log.Info($"superlaser: {w.Asteroids} asteroids to be left round {b.bodyName}");
            if (w.Fragment)
            {
                var took = System.Diagnostics.Stopwatch.StartNew();
                Break(b, w);
                Blast.Carry(b);
                Log.Info($"superlaser: breaking Kerbin took {took.ElapsedMilliseconds} ms");
                wrecks.Add(w);
                Blast.Boom(b);
                return;
            }
            // what's on it or right by it goes with it
            double reach = Math.Max(ChunkPlan.Size(b.bodyName, b.Radius) * 1.5, ChunkPlan.Top(b.bodyName, b.Radius) * 1.1) + (b.atmosphere ? b.atmosphereDepth : 0);
            foreach (Vessel v in new List<Vessel>(FlightGlobals.Vessels))
            {
                if (v == null || v.vesselType == VesselType.SpaceObject && v.mainBody != b) continue;
                if ((v.GetWorldPos3D() - b.position).magnitude <= reach || (v.mainBody == b && (v.LandedOrSplashed || v.situation == Vessel.Situations.PRELAUNCH)))
                {
                    Log.Info($"superlaser: {v.vesselName} destroyed with {b.bodyName}");
                    try { v.Die(); } catch (Exception e) { Log.Warn($"superlaser: couldn't destroy {v.vesselName}: {e.Message}"); }
                }
            }
            var spent = System.Diagnostics.Stopwatch.StartNew();
            Remove(b, w, true);
            if (w.Pieces.Count > 0) { Blast.Carry(b); Log.Info($"superlaser: breaking {b.bodyName} into {w.Pieces.Count} took {spent.ElapsedMilliseconds} ms"); }
            wrecks.Add(w);
            Blast.Boom(b);
        }

        /// <summary>Kerbin breaking: craft on it or flying low over it die unless they're over the fragment's KSC face (those
        /// landed there are set down on its new ground), and it becomes the fragment.</summary>
        static void Break(CelestialBody b, Wreck w)
        {
            ChunkField f = KerbinChunk.FieldFor(b);
            var settle = new List<KeyValuePair<Vessel, double>>();      // landed on the fragment, on rails: (its height above the ground)
            var where = new Dictionary<Vessel, Vector3d>();             // (and where from Kerbin's centre)
            foreach (Vessel v in new List<Vessel>(FlightGlobals.Vessels))
            {
                if (v == null || v.mainBody != b) continue;
                bool down = v.LandedOrSplashed || v.situation == Vessel.Situations.PRELAUNCH;
                bool low = down || v.situation == Vessel.Situations.FLYING || (v.situation == Vessel.Situations.SUB_ORBITAL && v.altitude < b.atmosphereDepth);
                if (!low) continue;
                bool held = !v.loaded || v.packed;
                Vector3d pos = down && held ? b.GetWorldSurfacePosition(v.latitude, v.longitude, v.altitude) : v.GetWorldPos3D();
                if (KerbinChunk.OverCap(b, f, pos))
                {
                    if (down && held)
                    {
                        settle.Add(new KeyValuePair<Vessel, double>(v, v.Splashed ? 2 : Math.Max(0.5, v.altitude - b.TerrainAltitude(v.latitude, v.longitude, true))));
                        where[v] = pos - b.position;
                    }
                    continue;
                }
                Log.Info($"superlaser: {v.vesselName} destroyed with Kerbin");
                try { v.Die(); } catch (Exception e) { Log.Warn($"superlaser: couldn't destroy {v.vesselName}: {e.Message}"); }
            }
            Vector3d shift = KerbinChunk.ShiftOf(b);
            SkyMark();
            LetGo(b, b.position + shift, b.Radius * CarryRadii);
            Remove(b, w, true);
            foreach (var kv in settle)
            {
                Vessel v = kv.Key;
                if (v == null) continue;
                try
                {
                    // (the same place, as KSP reckons it from the new centre)
                    Vector3d at = b.position + where[v] - shift;
                    v.latitude = b.GetLatitude(at); v.longitude = b.GetLongitude(at);
                    double alt = KerbinChunk.GroundAltitude(b, v.latitude, v.longitude) + kv.Value;
                    v.altitude = alt;
                    if (v.protoVessel != null) { v.protoVessel.latitude = v.latitude; v.protoVessel.longitude = v.longitude; v.protoVessel.altitude = alt; v.protoVessel.splashed = false; v.protoVessel.landed = true; }
                    if (v.Splashed) { v.Splashed = false; v.Landed = true; v.situation = Vessel.Situations.LANDED; }
                }
                catch (Exception e) { Log.Warn($"superlaser: setting {v.vesselName} down on the fragment: {e.Message}"); }
            }
        }

        /// <summary>Takes the body away: gravity, terrain, its look, its moons (fresh: from where they are now; else from
        /// the orbits kept in the save). Kerbin: leaves the fragment (<see cref="KerbinChunk"/>).</summary>
        internal static void Remove(CelestialBody b, Wreck w, bool fresh)
        {
            if (originals.ContainsKey(b.bodyName)) return;
            if (w.Fragment) { Fragment(b, w, fresh); return; }
            if (w.Core) { Core(b, w, fresh); return; }
            CelestialBody parent = b.referenceBody;
            var o = new Original { Soi = b.sphereOfInfluence, Hill = b.hillSphere, Mu = b.gravParameter, Mass = b.Mass, Radius = b.Radius, Girth = ChunkPlan.Size(b.bodyName, 1), Atmosphere = b.atmosphere, Ocean = b.ocean };
            originals[b.bodyName] = o;
            double now = UT;
            // craft round it on rails: where and how fast they're going, round its parent (while it still has its pull). Those with physics
            // on change over the way KSP changes spheres of influence.
            var states = new List<KeyValuePair<Vessel, Vector3d[]>>();
            foreach (Vessel v in FlightGlobals.Vessels)
                if (v != null && v.orbitDriver != null && v.orbit != null && v.orbit.referenceBody == b && !(v.loaded && !v.packed))
                    states.Add(new KeyValuePair<Vessel, Vector3d[]>(v, new[] { v.orbit.getRelativePositionAtUT(now) + b.orbit.getRelativePositionAtUT(now), v.orbit.getOrbitalVelocityAtUT(now) + b.orbit.getOrbitalVelocityAtUT(now) }));
            // its pieces, where they break off (while its ground's still there, should any of it have to be read yet)
            try
            {
                if (fresh && ChunkBodies.Breaks(b.bodyName)) w.Pieces.AddRange(ChunkBodies.Fling(b, parent, b.orbit.getRelativePositionAtUT(now), b.orbit.getOrbitalVelocityAtUT(now), now));
                foreach (ChunkBodies.State p in w.Pieces) ChunkBodies.Show(p);
            }
            catch (Exception e) { Log.Warn($"superlaser: {b.bodyName}'s pieces: {e}"); }
            // (its pieces fly through its debris: no hotter than Kerbin's)
            if (w.Pieces.Count > 0) o.HeatShare = KerbinHeat / HeatAtSurface;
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
                if (o.Atmosphere || PlanetFacts.Of(b.bodyName)?.Coma == true) OtherMods.AirOff(b);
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
            bool active = false;
            foreach (var kv in states)
            {
                Vessel v = kv.Key;
                try
                {
                    v.orbit.UpdateFromStateVectors(kv.Value[0], kv.Value[1], parent, now);
                    v.orbitDriver.updateFromParameters();
                    if (v.loaded) GameEvents.onVesselSOIChanged.Fire(new GameEvents.HostedFromToAction<Vessel, CelestialBody>(v, b, parent));
                    active |= v == FlightGlobals.ActiveVessel;
                }
                catch (Exception e) { Log.Warn($"superlaser: moving {v.vesselName} off {b.bodyName}: {e.Message}"); }
            }
            if (active) OrbitPhysicsManager.CheckReferenceFrame();
        }

        // Jool: its gas blown off, its core left on its orbit, too light to hold its moons: they go round the Sun, as fast as they
        // were going (faster than the core could keep them).
        static void Core(CelestialBody b, Wreck w, bool fresh)
        {
            CelestialBody parent = b.referenceBody;
            var o = new Original
            {
                Soi = b.sphereOfInfluence, Hill = b.hillSphere, Mu = b.gravParameter, Mass = b.Mass, Radius = b.Radius,
                Atmosphere = b.atmosphere, Ocean = b.ocean, Core = true, HeatShare = KerbinHeat / HeatAtSurface
            };
            originals[b.bodyName] = o;
            double now = UT;
            // craft round it on rails: where and how fast they are now (its pull changes under them)
            var states = new List<KeyValuePair<Vessel, Vector3d[]>>();
            foreach (Vessel v in FlightGlobals.Vessels)
            {
                if (v == null || v.orbitDriver == null || v.orbit == null || v.orbit.referenceBody != b || (v.loaded && !v.packed)) continue;
                states.Add(new KeyValuePair<Vessel, Vector3d[]>(v, fresh ? new[] { v.orbit.getRelativePositionAtUT(now), v.orbit.getOrbitalVelocityAtUT(now) } : null));
            }
            try
            {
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
                GasGiant.Shrink(b);
                Reach(b, parent);
                Reaches(w);
                OtherMods.AirOff(b);
            }
            catch (Exception e) { Log.Warn($"superlaser: leaving {b.bodyName}'s core: {e}"); }
            foreach (var kv in states)
            {
                Vessel v = kv.Key;
                try
                {
                    if (kv.Value == null) v.orbit.Init();       // (loaded with it: worked out again with its pull as it is)
                    else if (kv.Value[0].magnitude < b.sphereOfInfluence) v.orbit.UpdateFromStateVectors(kv.Value[0], kv.Value[1], b, now);
                    else v.orbit.UpdateFromStateVectors(kv.Value[0] + b.orbit.getRelativePositionAtUT(now), kv.Value[1] + b.orbit.getOrbitalVelocityAtUT(now), parent, now);
                    v.orbitDriver.updateFromParameters();
                }
                catch (Exception e) { Log.Warn($"superlaser: {v.vesselName}'s orbit round {b.bodyName}'s core: {e.Message}"); }
            }
        }

        // Kerbin's fragment: its moons flung round the Sun, its pull a tenth, its water and air gone, the fragment's look.
        static void Fragment(CelestialBody b, Wreck w, bool fresh)
        {
            CelestialBody parent = b.referenceBody;
            var o = new Original
            {
                Soi = b.sphereOfInfluence, Hill = b.hillSphere, Mu = b.gravParameter, Mass = b.Mass, Radius = b.Radius, Gee = b.GeeASL,
                GMag = b.gMagnitudeAtCenter, Atmosphere = b.atmosphere, Ocean = b.ocean, AirDepth = b.atmosphereDepth, Fragment = true, HeatShare = KerbinHeat / HeatAtSurface
            };
            originals[b.bodyName] = o;
            double now = UT;
            // its centre moves out to the fragment's own middle, going round with the ground there as Kerbin turned
            Vector3d shift = KerbinChunk.ShiftOf(b), going = fresh ? b.getRFrmVel(b.position + shift) : Vector3d.zero;
            // craft round it on rails: where and how fast they are now (its pull changes under them)
            var states = new List<KeyValuePair<Vessel, Vector3d[]>>();
            if (fresh)
                foreach (Vessel v in FlightGlobals.Vessels)
                {
                    if (v == null || v.orbitDriver == null || v.orbit == null || v.orbit.referenceBody != b || (v.loaded && !v.packed) || v.LandedOrSplashed || v.situation == Vessel.Situations.PRELAUNCH) continue;
                    states.Add(new KeyValuePair<Vessel, Vector3d[]>(v, new[] { v.orbit.getRelativePositionAtUT(now) - shift.xzy, v.orbit.getOrbitalVelocityAtUT(now) - going.xzy }));
                }
            try
            {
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
                        // (flung out by the blast: a little faster, outwards)
                        vel += m.orbit.getOrbitalVelocityAtUT(now).normalized * 120;
                        no = new Orbit(); no.UpdateFromStateVectors(pos, vel, parent, now);
                        w.Moons.Add(OrbitNode(m.bodyName, no));
                    }
                    Reparent(m, b, parent, no);
                    Log.Info($"superlaser: {m.bodyName} now orbits {parent.bodyName} (a {no.semiMajorAxis:N0} m, e {no.eccentricity:0.###})");
                }
                // (KSP works its mass out from its pull at its radius, the KSC's level from the new centre: stronger, that near it)
                double near = Math.Pow(o.Radius / KerbinChunk.FieldFor(b).Base, 2);
                b.Mass = o.Mass * FragmentMass; b.gravParameter = o.Mu * FragmentMass;
                b.gMagnitudeAtCenter = o.GMag * FragmentMass; b.GeeASL = o.Gee * FragmentMass * near;
                Log.Info($"superlaser: Kerbin's fragment: {FragmentMass * 100:0}% of its mass, {b.GeeASL:0.00} g at the KSC");
                // flung out by the blast, its debris carrying on where it was
                if (b.orbit != null && b.orbitDriver != null)
                {
                    o.OwnOrbit = b.orbitDriver.orbit;
                    Orbit old = null, flung = null;
                    if (!fresh && w.OldOrbit != null) old = OrbitFrom(w.OldOrbit, parent);
                    if (!fresh && w.NewOrbit != null) flung = OrbitFrom(w.NewOrbit, parent);
                    if (old == null) old = new Orbit(o.OwnOrbit.inclination, o.OwnOrbit.eccentricity, o.OwnOrbit.semiMajorAxis, o.OwnOrbit.LAN, o.OwnOrbit.argumentOfPeriapsis, o.OwnOrbit.meanAnomalyAtEpoch, o.OwnOrbit.epoch, parent);
                    if (fresh)
                    {
                        // (flung a moment later: Launch)
                        Vector3d out_ = b.pqsController != null ? (Vector3d)(b.pqsController.transform.rotation * (Vector3)KerbinChunk.KscDirection(b)) : (Vector3d)b.transform.up;
                        w.Kick = Still(out_.normalized.xzy);
                        // its centre, there: KSP keeps whichever body a ship's round still, and moves the rest
                        Vector3d pos = o.OwnOrbit.getRelativePositionAtUT(now) + shift.xzy, vel = o.OwnOrbit.getOrbitalVelocityAtUT(now) + going.xzy;
                        w.Pieces.AddRange(ChunkBodies.Fling(b, parent, o.OwnOrbit.getRelativePositionAtUT(now), o.OwnOrbit.getOrbitalVelocityAtUT(now), now));
                        var own = new Orbit(); own.UpdateFromStateVectors(pos, vel, parent, now);
                        b.position += shift;
                        b.orbitDriver.orbit = own; b.orbitDriver.updateFromParameters();
                    }
                    w.OldOrbit = OrbitNode(b.bodyName, old); w.OldOrbit.name = "OLD_ORBIT";
                    cloudOrbits[b.bodyName] = old;
                    if (!fresh) b.position += shift;      // (the KSC stays where it is)
                    if (flung != null)
                    {
                        b.orbitDriver.orbit = flung; b.orbitDriver.updateFromParameters();
                    }
                }
                if (b.orbit != null)
                {
                    Reach(b, parent);
                    bool away = w.Kick != null && (w.NewOrbit == null || UT < w.KickAt + LaunchFast + LaunchSlow);
                    if (away) b.sphereOfInfluence = Math.Min(b.sphereOfInfluence, o.Radius * CarryRadii);
                }
                foreach (ChunkBodies.State p in w.Pieces) ChunkBodies.Show(p);      // (while Kerbin's terrain is still its own)
                KerbinChunk.Apply(b);
            }
            catch (Exception e) { Log.Warn($"superlaser: breaking {b.bodyName}: {e}"); }
            // (flying ones: KSP has their speed over the ground low down, but from the centre higher up)
            if (fresh && !b.inverseRotation)
                foreach (Vessel v in FlightGlobals.VesselsLoaded)
                    if (v != null && !v.packed && v.mainBody == b) try { v.ChangeWorldVelocity(-going); } catch (Exception e) { Log.Warn($"superlaser: {v.vesselName}'s speed: {e.Message}"); }
            foreach (var kv in states)
            {
                Vessel v = kv.Key;
                try { v.orbit.UpdateFromStateVectors(kv.Value[0], kv.Value[1], b, now); v.orbitDriver.updateFromParameters(); }
                catch (Exception e) { Log.Warn($"superlaser: {v.vesselName}'s orbit round the fragment: {e.Message}"); }
            }
        }

        static void Reparent(CelestialBody m, CelestialBody from, CelestialBody to, Orbit o)
        {
            from.orbitingBodies.Remove(m);
            if (!to.orbitingBodies.Contains(m)) to.orbitingBodies.Add(m);
            m.orbitDriver.orbit = o;
            m.orbitDriver.referenceBody = to;
            m.orbitDriver.updateFromParameters();
            ChunkBodies.Moved(m, to, o);      // (a moon's piece: it's that orbit it's on now)
            nextReach = 0;      // (its reach: Reaches)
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
                w.Look?.Kill(); w.Look = null;
            }
            GasGiant.Quiet();
            pending.Clear(); pendingHit.Clear(); bombed.Clear(); splitting = 0; flashed.Clear();
            OtherMods.AirOnUnlessGone();
            if (!wrecks.Exists(x => x.Broken)) BreakLook.Clear();
        }

        /// <summary>One that couldn't be taken away properly: whole again, its pieces put away.</summary>
        internal static void PutBack(CelestialBody b) { Restore(b); ChunkBodies.HideAllBut(PiecesOut()); }

        static void Restore(CelestialBody b)
        {
            if (!originals.TryGetValue(b.bodyName, out Original o)) return;
            Log.Info($"superlaser: {b.bodyName} restored");
            try
            {
                b.sphereOfInfluence = o.Soi; b.hillSphere = o.Hill; b.gravParameter = o.Mu; b.Mass = o.Mass; b.atmosphere = o.Atmosphere; b.ocean = o.Ocean;
                if (o.Fragment)
                {
                    b.GeeASL = o.Gee; b.gMagnitudeAtCenter = o.GMag; b.atmosphereDepth = o.AirDepth;
                    Vector3d shift = KerbinChunk.ShiftOf(b);
                    KerbinChunk.Restore(b);
                    b.position -= shift;
                    if (o.OwnOrbit != null && b.orbitDriver != null) { b.orbitDriver.orbit = o.OwnOrbit; b.orbitDriver.updateFromParameters(); }
                    cloudOrbits.Remove(b.bodyName);
                }
                else if (o.Core) { b.Radius = o.Radius; GasGiant.Whole(b); OtherMods.AirOn(b.bodyName); }
                else
                {
                    if (b.pqsController != null) b.pqsController.gameObject.SetActive(o.PqsOn);
                    if (b.scaledBody != null) b.scaledBody.SetActive(o.ScaledOn);
                    OtherMods.AirOn(b.bodyName);
                    OrbitRendererBase r = b.orbitDriver != null ? b.orbitDriver.Renderer : null;
                    if (r != null) { r.drawMode = o.Draw; r.drawIcons = o.Icons; }
                }
                if (PlanetariumCamera.fetch != null && b.MapObject != null && !PlanetariumCamera.fetch.targets.Contains(b.MapObject)) PlanetariumCamera.fetch.targets.Add(b.MapObject);
                foreach (var kv in o.MoonOrbits)
                {
                    CelestialBody m = FlightGlobals.GetBodyByName(kv.Key);
                    if (m == null) continue;
                    Reparent(m, m.referenceBody, kv.Value.Value, kv.Value.Key);
                    if (!o.MoonSoi.TryGetValue(kv.Key, out var soi)) continue;
                    // (one that's destroyed itself, and stays so: it has none, till it's put back)
                    if (originals.TryGetValue(kv.Key, out Original gone)) { if (soi.Key > 1) { gone.Soi = soi.Key; gone.Hill = soi.Value; } }
                    else { m.sphereOfInfluence = soi.Key; m.hillSphere = soi.Value; }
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

        internal static Orbit OrbitFrom(ConfigNode n, CelestialBody parent)
        {
            double D(string k) => double.Parse(n.GetValue(k), System.Globalization.CultureInfo.InvariantCulture);
            try { return new Orbit(D("inc"), D("ecc"), D("sma"), D("lan"), D("argPe"), D("mEp"), D("epoch"), parent); }
            catch { return null; }
        }

        // ---- The look ----

        static readonly Dictionary<string, Blast> blasts = new Dictionary<string, Blast>();

        void OnDestroy()
        {
            BreakView.Restore();
            KscOutside.Quiet(false);        // (KSP plays the editor's and the main menu's music through the same sources)
            foreach (Blast b in blasts.Values) b.Kill();
            blasts.Clear();
            foreach (Wreck w in wrecks) { w.Look?.Kill(); w.Look = null; }
            GasGiant.EndStrikes(true);
            Blast.KillGlows();
            BreakLook.Clear();
            AirHoles.Clear();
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
            BreakLook.Core core;
            readonly bool gas;      // (Jool: burning gas, green and orange, not rock)

            public Blast(CelestialBody b, Wreck w)
            {
                body = b; wreck = w; originals.TryGetValue(b.bodyName, out orig);
                frame = Quaternion.Inverse(Planetarium.Rotation) * b.transform.rotation;      // (against the stars)
                if (w.Broken && UT - w.At < 1) core = new BreakLook.Core();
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
                gas = GasGiant.Is(b);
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
                        d = Sphere(rnd); d.y *= 0.75f; d.Normalize(); k = 0.15f + 1.1f * Mathf.Pow((float)rnd.NextDouble(), 0.5f);
                    }
                    // (a bomb's: out of its crater)
                    else if (i < Streaks + Jet) { d = Cone(rnd, w.Bomb ? hit : -hit, w.Bomb ? 38 : 22); k = R(rnd, 1.4f, 2.4f); }    // out of the far side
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
                float Rw = (float)orig.Size, sc = (float)ScaledSpace.InverseScaleFactor;
                Vector3d mid = CloudCentre(body);
                Vector3 c = ScaledSpace.LocalToScaledSpace(mid);
                Quaternion rot = (Quaternion)Planetarium.Rotation * frame;     // (as it was when it blew: the debris doesn't turn with where the body was)
                Vector3 sun = SunFrom(mid);
                float tf = (float)t;
                float Rs = Rw * sc;
                if (core != null && !core.Draw(c, orig.Girth > 1 ? Rs * 0.6f : Rs, tf)) { core.Kill(); core = null; }
                // (it starts as the last moment before looked, no bigger and no brighter, and grows from that)
                float grown = Mathf.SmoothStep(0, 1, tf / 1.5f);

                // the explosion: the debris and its streaks, the jets, the ring (minutes). Each bit goes straight out at its own
                // speed and never slows. (E: how far, in the body's radii, one at the usual speed is: Kerbin's do one in 19 s)
                float E = (float)(t / (gas ? GasBurst.Pace : DebrisSpeed.Time(orig.Mu, orig.Size))), Er = 1.6f * E;
                float streakLife = Mathf.Exp(-E / (gas ? 1.2f : 10)), ringLife = Mathf.Exp(-E / 6);
                int live = 0;
                if (streakLife > 0.01f)
                    for (int i = 0; i < sp.Length; i++)
                    {
                        bool ring = i >= Streaks + Jet + Back;
                        if (gas && !ring && i % 5 != 0) continue;       // (Jool: few, thin and faint, or what comes out of it can't be seen)
                        float k = speed[i], r = (ring ? 1 + Er * k : 0.6f + 0.35f * Mathf.Min(k, 1) + E * k) + (gas ? (float)GasBurst.Swollen - 1 : 0);
                        Vector3 d = rot * dir[i];
                        // white-hot rock vapour cooling to a dull red; the ring hotter and shorter-lived
                        float temp = Mathf.Lerp(1300, ring ? 9000 : 6500, Mathf.Exp(-E / ((ring ? 1.2f : 2.5f) * heat[i])));
                        float bright = (ring ? ringLife * 1.3f : streakLife) * Mathf.Clamp01(0.1f + tf / 0.6f);
                        if (bright < 0.01f) continue;
                        Color col = (gas ? Burning(E * 5 / heat[i], ring || i % 25 < 20) * (ring ? 0.25f : 0.18f) : Blackbody(temp)) * bright;
                        var p = new ParticleSystem.Particle
                        {
                            position = c + d * (r * Rs),
                            velocity = d * (Rs * (ring ? 0.25f : gas ? 0.2f : 0.3f) * k * (0.3f + 0.7f * Mathf.Exp(-E / 3)) * (0.25f + 0.75f * grown)),   // (stretched along it: a streak)
                            startSize = Rs * (ring ? 0.035f : gas ? 0.03f : 0.05f) * size[i] * (1 + Mathf.Min(E, 8) * 0.1f),
                            startColor = new Color(col.r, col.g, col.b, Mathf.Clamp01(bright)),
                            remainingLifetime = 1e6f, startLifetime = 1e6f
                        };
                        sp[live++] = p;
                    }
                streaks.SetParticles(sp, live);

                // the flash and the fireball's glow
                int g = 0;
                // (a body with pieces left shows them through it; one with none is gone under it, so it's bright at once)
                float first = wreck.Broken ? 0.2f : 0.6f, peak = wreck.Broken ? 0.6f : 0.15f;
                float flash = tf < peak ? Mathf.Lerp(first, 1, tf / peak) : Mathf.Exp(-(tf - peak) / (gas ? 0.3f : 1.3f));      // (Jool: what was in it must be seen)
                if (gas) flash *= 0.35f;
                if (flash > 0.01f)
                {
                    // (Jool's own flash fills it: GasBody.cginc. This is only the glare round it)
                    gp[g++] = Glow(c, Rs * ((gas ? 5.5f : 2) + 1.6f * (1 - Mathf.Exp(-tf / 1.2f))), new Color(1, 0.97f, 0.92f, 1) * flash);
                    gp[g++] = Glow(c, Rs * Mathf.Lerp(2, 9, grown), new Color(1, 0.9f, 0.8f, 1) * flash * (0.1f + 0.3f * grown));
                }
                float fire = (gas ? 0.12f * Mathf.Exp(-tf / 1.5f) : Mathf.Exp(-E / 6)) * Mathf.Clamp01(0.1f + tf / 0.8f);
                if (fire > 0.01f)
                {
                    Color fc = (gas ? Burning(E * 5, true) * 0.6f : Blackbody(Mathf.Lerp(1500, 5500, Mathf.Exp(-E / 1.8f)))) * fire;
                    gp[g++] = Glow(c, Rs * (2 + 0.6f * grown + 1.1f * Mathf.Min(E, 6)), fc * 0.9f);
                }
                // the glare where the beam struck, as it was, dying away
                float glare = Mathf.Exp(-tf / 0.5f);
                if (glare > 0.01f)
                {
                    Vector3 at = c + rot * wreck.HitLocal.normalized * (Rs * 1.012f);
                    gp[g++] = Glow(at, Rs * 0.3f, Blackbody(4200) * (0.8f * glare));
                    gp[g++] = Glow(at, Rs * 0.9f, Blackbody(2200) * (0.3f * glare));
                }
                glows.SetParticles(gp, g);

                // the cloud: glowing dust and gas spreading to where its sphere of influence was, a smooth haze (layers of soft
                // glow, nested, the inner ones brighter, shifted a little towards the Sun: its lit side), dimming as it
                // spreads thinner and fading out; a faint scatter of specks in it
                double cloudR = CloudRadius(orig, t);
                float u = (float)(t / wreck.Seconds), fade = Mathf.Pow(1 - Mathf.Clamp01(u), 1.5f) * Mathf.Clamp01((tf - 1) / 6);
                float thin = Mathf.Sqrt(Mathf.Clamp01((float)(orig.Size * 3.5 / cloudR)));   // (the same dust over more room)
                float glowShare = Mathf.Exp(-tf / 3600);           // (its own heat's glow, for the first hours; then only sunlight)
                Color hot = Blackbody(Mathf.Lerp(1200, 2600, glowShare)), dusty = gas ? GasGiant.Toned(body.bodyName, new Color(0.15f, 0.60f, 0.25f)) : new Color(0.62f, 0.42f, 0.30f);
                if (gas) hot = Color.Lerp(dusty, new Color(1, 0.5f, 0.15f), (float)GasBurst.Heat(t));
                if (gas && GasGiant.Left.HasGas) fade = 0;          // (its nebula's drawn whole: GasGiant)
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
                            position = c + d * (pdist[i] * Rc), startSize = Rs * 0.025f * psize[i] * Mathf.Sqrt((float)(cloudR / orig.Size)),
                            startColor = new Color(col.r, col.g, col.b, 1), remainingLifetime = 1e6f, startLifetime = 1e6f
                        };
                    }
                }
                puffs.SetParticles(pp, q);

                Light(t, flash, fire);
            }

            // Jool's gas: white-hot, then orange or green.
            Color Burning(float e, bool green) =>
                Color.Lerp(new Color(1, 0.93f, 0.75f), green ? GasGiant.Toned(body.bodyName, new Color(0.25f, 1, 0.32f)) : new Color(1, 0.45f, 0.10f), 1 - Mathf.Exp(-Mathf.Max(e, 0) / 0.5f));

            internal static Texture2D HazeTexture => Haze;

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
                    double d = (FlightGlobals.ActiveVessel.CoMD - CloudCentre(body)).magnitude;
                    near = Mathf.Clamp01((float)Math.Pow(20 * orig.Size / Math.Max(d, 1), 2));
                    want = near > 0.01f && flash + fire > 0.01f;
                }
                if (!want) { if (light != null) light.enabled = false; return; }
                if (light == null)
                {
                    var lgo = new GameObject("FFW planet blast light"); lgo.transform.SetParent(go.transform, false);
                    light = lgo.AddComponent<Light>(); light.type = LightType.Directional; light.shadows = LightShadows.None;
                    light.cullingMask = ~((1 << 9) | (1 << 10));     // (the ship and the ground near it, not the planets in scaled space)
                }
                Vector3 from = ((Vector3)(FlightGlobals.ActiveVessel.CoMD - CloudCentre(body))).normalized;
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
                core?.Kill(); core = null;
                if (go != null) UnityEngine.Object.Destroy(go);
                foreach (Material m in new[] { streakMat, glowMat, puffMat }) if (m != null) UnityEngine.Object.Destroy(m);
            }

            // ---- The strike, before it blows ----
            // Darkness sweeps over the whole surface from the strike (the crust scorched and fracturing); behind it an orange
            // glow spreads, a mesh of fine glowing cracks (molten rock showing through), hottest round the strike, until the
            // whole body glows; ahead of the glow, big jagged cracks split outwards, molten. All of it on
            // shells just above the scaled body, in its frame (it turns with it).

            sealed class Strike
            {
                public GameObject Go, Shell;
                public ParticleSystem Glow;
                public Mesh Dark, Hot, Molten, Skin;
                public Material SkinMat;
                public Vector3[] V;                          // the shells' vertices (unit sphere)
                public float[] Ang;                          // each one's angle from the strike
                public Color32[] DarkC, HotC;
                public List<float> TFromM = new List<float>();   // the big cracks' vertices: how far from the strike
                public Color32[] MoltenC;
                public float Seed, HitLift = 1;
                public bool Bomb;                            // (no big cracks, but a crater, and rock flung out of it)
                public ParticleSystem Spray; public Vector3[] Out; public float[] Fast; public ParticleSystem.Particle[] Bits;
            }
            static readonly Dictionary<string, Strike> strikes = new Dictionary<string, Strike>();
            static readonly HashSet<string> drawn = new HashSet<string>();
            static Material strikeMat, darkMat, hotMat, moltenMat, skinMat;
            static Texture2D crackTex, moltenTex;
            const int Face = 40;               // the shells' grid: Face x Face quads on each face of a cube, puffed into a sphere
            const float DarkBy = 0.4f, Lead = 0.10f;   // darkness covers it all by 40% of the way; trenches split this far (rad) ahead of the glow
            // All of it is drawn with the ground, before 2500: Scatterer keeps a copy of the picture then, and later draws its air
            // over that copy, so anything drawn in between is lost (but where the beam has pushed the air aside).
            internal const int Under = 2480;

            static ParticleSystem Small(GameObject g, string name, ParticleSystemRenderMode mode, int max)
            {
                var c = new GameObject(name) { layer = 10 }; c.transform.SetParent(g.transform, false);
                var ps = c.AddComponent<ParticleSystem>();
                var main = ps.main; main.maxParticles = max; main.simulationSpace = ParticleSystemSimulationSpace.World; main.simulationSpeed = 0; main.playOnAwake = false;
                var em = ps.emission; em.enabled = false;
                var r = c.GetComponent<ParticleSystemRenderer>();
                if (strikeMat == null) { strikeMat = Visuals.Additive(Visuals.Glow, Color.white); strikeMat.renderQueue = Under + 4; }
                r.sharedMaterial = strikeMat; r.maxParticleSize = 50; r.renderMode = mode;
                ps.Play(); ps.Pause();
                return ps;
            }

            static Mesh Part(GameObject shell, string name, Material m)
            {
                var g = new GameObject(name) { layer = 10 }; g.transform.SetParent(shell.transform, false);
                var mesh = new Mesh { name = "FFW strike " + name }; mesh.MarkDynamic();
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                return mesh;
            }

            static void Materials()
            {
                if (darkMat != null) return;
                darkMat = Visuals.AlphaBlended(Texture2D.whiteTexture, new Color(0.5f, 0.5f, 0.5f, 0.5f)); darkMat.renderQueue = Under;
                hotMat = Visuals.Additive(CrackTex, Color.white); hotMat.renderQueue = Under + 1;
                moltenMat = Visuals.Additive(MoltenTex, Color.white); moltenMat.renderQueue = Under + 3;
            }

            static Strike Make(CelestialBody b, Vector3 hitLocal, bool bomb)
            {
                Materials();
                bool skin = FfwShaders.Strike != null;     // (its own shader: darkness and glow worked out per pixel)
                if (skin && skinMat == null) { skinMat = new Material(FfwShaders.Strike) { renderQueue = Under }; skinMat.SetTexture("_Cracks", WebTex); }
                var s = new Strike { Go = new GameObject("FFW strike " + b.bodyName), Bomb = bomb };
                s.Shell = new GameObject("shell") { layer = 10 }; s.Shell.transform.SetParent(s.Go.transform, false);
                s.Glow = Small(s.Go, "glow", ParticleSystemRenderMode.Billboard, 3);
                if (skin) { s.SkinMat = new Material(skinMat); s.Skin = Part(s.Shell, "skin", s.SkinMat); s.SkinMat.SetVector("_Hit", hitLocal.normalized); }
                else { s.Dark = Part(s.Shell, "dark", darkMat); s.Hot = Part(s.Shell, "hot", hotMat); }
                s.Molten = Part(s.Shell, "molten", moltenMat);
                Vector3 h = hitLocal.normalized;

                // the shells: a cube puffed into a sphere, each face tiled twice with the crack texture
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
                Vector3[] fn = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
                foreach (Vector3 n in fn)
                {
                    Vector3 ax = new Vector3(n.y, n.z, n.x), ay = Vector3.Cross(n, ax);
                    int b0 = v.Count;
                    for (int j = 0; j <= Face; j++)
                        for (int i = 0; i <= Face; i++)
                        {
                            float x = 2f * i / Face - 1, y = 2f * j / Face - 1;
                            v.Add((n + ax * x + ay * y).normalized);
                            uv.Add(new Vector2(i * 2f / Face, j * 2f / Face));
                        }
                    for (int j = 0; j < Face; j++)
                        for (int i = 0; i < Face; i++)
                        {
                            int q = b0 + j * (Face + 1) + i;
                            tri.AddRange(new[] { q, q + 1, q + Face + 1, q + 1, q + Face + 2, q + Face + 1 });   // (outward)
                        }
                }
                s.V = v.ToArray(); s.Ang = new float[s.V.Length];
                for (int i = 0; i < s.V.Length; i++) s.Ang[i] = Mathf.Acos(Mathf.Clamp(Vector3.Dot(s.V[i], h), -1, 1));
                // just above the ground under each (the highest of it and its neighbours': over a mountain, not through it)
                var ground = new Ground(b);
                float[] lift = new float[s.V.Length];
                for (int i = 0; i < lift.Length; i++) lift[i] = ground.Lift(s.V[i]);
                var lifted = new Vector3[s.V.Length];
                int per = (Face + 1) * (Face + 1);
                for (int i = 0; i < lifted.Length; i++)
                {
                    int f0 = i / per * per, q = i - f0, gi = q % (Face + 1), gj = q / (Face + 1);
                    float m = lift[i];
                    for (int dj = -1; dj <= 1; dj++)
                        for (int di = -1; di <= 1; di++)
                        {
                            int ni = gi + di, nj = gj + dj;
                            if (ni < 0 || nj < 0 || ni > Face || nj > Face) continue;
                            m = Mathf.Max(m, lift[f0 + nj * (Face + 1) + ni]);
                        }
                    lifted[i] = s.V[i] * (m + 0.003f);
                }
                s.HitLift = ground.Lift(h) + 0.004f;
                s.DarkC = new Color32[s.V.Length]; s.HotC = new Color32[s.V.Length];
                foreach (Mesh m in new[] { s.Dark, s.Hot, s.Skin })
                {
                    if (m == null) continue;
                    m.vertices = lifted; m.uv = uv.ToArray(); m.colors32 = new Color32[s.V.Length];
                    m.SetTriangles(tri, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 2.6f);
                }

                // the big cracks: jagged lines from the strike, forking, ribbons of molten rock (glow only: the web shows behind them)
                var rnd = new Random(b.bodyName.GetHashCode() ^ 7919);
                s.Seed = (float)rnd.NextDouble() * 100;
                var lines = new List<List<Vector3>>(); var froms = new List<List<float>>();
                Vector3 t0 = Vector3.Cross(h, Mathf.Abs(h.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                Vector3 t1 = Vector3.Cross(h, t0);
                if (!bomb) CrackLines.Lay(rnd.Next(), (r, f) => h * Mathf.Cos(r) + (t0 * Mathf.Cos(f) + t1 * Mathf.Sin(f)) * Mathf.Sin(r), lines, froms);
                var lifts = new List<List<float>>();
                foreach (List<Vector3> l in lines) { var lf = new List<float>(); foreach (Vector3 p in l) lf.Add(ground.Lift(p) + 0.004f); lifts.Add(lf); }
                Ribbons(s, lines, froms, lifts, s.Molten, s.TFromM, 1f, out s.MoltenC);
                if (bomb)
                {
                    s.Spray = Small(s.Go, "spray", ParticleSystemRenderMode.Stretch, SprayN);
                    var sr = s.Spray.GetComponent<ParticleSystemRenderer>(); sr.lengthScale = 1.5f; sr.velocityScale = 1;
                    s.Out = new Vector3[SprayN]; s.Fast = new float[SprayN]; s.Bits = new ParticleSystem.Particle[SprayN];
                    for (int i = 0; i < SprayN; i++)
                    {
                        // (a curtain of it, most at 45 degrees, a few straight up)
                        float f = R(rnd, 0, Mathf.PI * 2), up = (i % 6 == 0 ? R(rnd, 60, 88) : R(rnd, 28, 58)) * Mathf.Deg2Rad;
                        s.Out[i] = h * Mathf.Sin(up) + (t0 * Mathf.Cos(f) + t1 * Mathf.Sin(f)) * Mathf.Cos(up);
                        s.Fast[i] = 0.25f + 0.75f * Mathf.Pow((float)rnd.NextDouble(), 1.6f);
                    }
                }
                return s;
            }

            const int SprayN = 700;

            // Ribbons lying on the sphere along each line, wide at the strike and narrowing to a point at the end.
            static void Ribbons(Strike s, List<List<Vector3>> lines, List<List<float>> froms, List<List<float>> lifts, Mesh mesh, List<float> from, float widen, out Color32[] cols)
            {
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
                for (int l = 0; l < lines.Count; l++)
                {
                    List<Vector3> pts = lines[l]; List<float> fr = froms[l];
                    if (pts.Count < 2) continue;
                    float end = fr[fr.Count - 1], start = fr[0];
                    int b0 = v.Count;
                    for (int i = 0; i < pts.Count; i++)
                    {
                        Vector3 p = pts[i], along = pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)];
                        Vector3 side = Vector3.Cross(p, along).normalized;
                        float w = widen * Mathf.Lerp(0.012f, 0.004f, Mathf.Clamp01(fr[i] / 2)) * (1 - 0.85f * Mathf.Pow((fr[i] - start) / Mathf.Max(end - start, 1e-3f), 2));
                        if (fr[0] > 0) w *= 0.65f;
                        float up = lifts[l][i];
                        v.Add((p + side * w).normalized * up); v.Add((p - side * w).normalized * up);
                        uv.Add(new Vector2(0, fr[i] * 12)); uv.Add(new Vector2(1, fr[i] * 12));
                        from.Add(fr[i]); from.Add(fr[i]);
                        if (i > 0) { int q = b0 + 2 * (i - 1); tri.AddRange(new[] { q, q + 1, q + 2, q + 1, q + 3, q + 2 }); }   // (outward)
                    }
                }
                mesh.SetVertices(v); mesh.SetUVs(0, uv); cols = new Color32[v.Count]; mesh.colors32 = cols;
                mesh.SetTriangles(tri, 0); mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2.2f);
            }

            // How high (in body radii) the ground is in a direction (the body's own frame), from its terrain; the sea's surface
            // over a sea floor. Without its terrain running: its highest ground.
            internal sealed class Ground
            {
                readonly CelestialBody b; readonly PQS pqs; readonly Quaternion toPqs; readonly float top; bool failed;
                public Ground(CelestialBody body)
                {
                    b = body; pqs = body.pqsController;
                    top = Math.Max(1 + (pqs != null ? (float)(Math.Max(0, pqs.mapMaxHeight) / body.Radius) : 0), (float)ChunkPlan.Size(body.bodyName, 1));
                    toPqs = pqs != null ? Quaternion.Inverse(pqs.transform.rotation) * body.transform.rotation : Quaternion.identity;
                }
                public float Lift(Vector3 dir) => Lift(dir, out _);
                /// <summary>(land: 1 on it, 0 on the sea)</summary>
                public float Lift(Vector3 dir, out float land)
                {
                    land = 1;
                    if (pqs == null || failed) return top;
                    try
                    {
                        double h;
                        // (from afar its ground is as it was: no craters dug in that)
                        PQSMod_FFWCrater.Off = true;
                        try { h = pqs.GetSurfaceHeight((Vector3d)(toPqs * dir.normalized)); } finally { PQSMod_FFWCrater.Off = false; }
                        if (double.IsNaN(h) || h <= 0) return top;
                        if (b.ocean) { land = Mathf.Clamp01((float)(h - pqs.radius) / 20); h = Math.Max(h, pqs.radius); }
                        return (float)(h / b.Radius);
                    }
                    catch { failed = true; return top; }
                }
            }

            static Color32 C(Color c, float a = 1) => new Color32((byte)(Mathf.Clamp01(c.r) * 255), (byte)(Mathf.Clamp01(c.g) * 255), (byte)(Mathf.Clamp01(c.b) * 255), (byte)(Mathf.Clamp01(a) * 255));

            public static void Glow(CelestialBody b, Vector3 hitLocal, float k, bool bomb)
            {
                if (b == null) return;
                drawn.Add(b.bodyName);
                if (!strikes.TryGetValue(b.bodyName, out Strike s)) strikes[b.bodyName] = s = Make(b, hitLocal, bomb);
                k = Mathf.Clamp01(k);
                float sc = (float)ScaledSpace.InverseScaleFactor, Rs = (float)b.Radius * sc, Rz = Rs * (float)ChunkPlan.Size(b.bodyName, 1);     // (Rz: a lump's own size)
                Quaternion rot = b.transform.rotation;
                Vector3 centre = ScaledSpace.LocalToScaledSpace(b.position), n0 = rot * hitLocal.normalized;
                s.Shell.transform.SetPositionAndRotation(centre, rot);
                s.Shell.transform.localScale = Vector3.one * Rs;

                // how far each has spread (radians from the strike)
                float dark = Mathf.PI * 1.2f * Mathf.SmoothStep(0, 1, k / DarkBy);
                float glow = Mathf.PI * 1.15f * Mathf.Pow(Mathf.Clamp01((k - 0.12f) / 0.85f), 1.35f);
                float crack = Mathf.Min(glow + Lead * Mathf.Clamp01(k / 0.15f), Mathf.PI * 1.1f);
                float flick = 0.92f + 0.08f * Mathf.Sin(Time.time * 37 + s.Seed);
                float rise = 0.55f + 0.45f * k;
                if (s.SkinMat != null)
                {
                    BreakLook.Split(b, s.SkinMat, splitting / BreakLook.SplitSeconds);
                    s.SkinMat.SetVector("_Sun", s.Shell.transform.InverseTransformDirection(SunFrom(b.position)));
                    s.SkinMat.SetFloat("_Bare", AirHoles.Bare(b.bodyName));
                    float now = k * GlowSeconds;
                    if (s.Bomb) s.SkinMat.SetVector("_Crater", new Vector4((float)BombBurst.Crater(now), (float)BombBurst.CraterDepth(now), (float)BombBurst.Front(now), 1.6f * (float)BombBurst.FrontBright(now)));
                    s.SkinMat.SetFloat("_Dark", dark); s.SkinMat.SetFloat("_Glow", glow); s.SkinMat.SetFloat("_Bright", rise * flick);
                }
                else for (int i = 0; i < s.V.Length; i++)
                {
                    float a = s.Ang[i];
                    s.DarkC[i] = new Color32(0, 0, 0, (byte)(Mathf.Clamp01((dark - a) / 0.5f) * 0.72f * 255));
                    float g = Mathf.Clamp01((glow - a) / 0.45f);
                    if (g <= 0) { s.HotC[i] = default; continue; }
                    float near = Mathf.Exp(-a / 0.5f);
                    Color c = Blackbody(Mathf.Lerp(1500, 2600, near)) * (g * rise * (1.1f + 0.6f * near) * flick);
                    s.HotC[i] = C(c);
                }
                if (s.SkinMat == null) { s.Dark.colors32 = s.DarkC; s.Hot.colors32 = s.HotC; }
                for (int i = 0; i < s.TFromM.Count; i++)
                {
                    float d = crack - s.TFromM[i];
                    float on = Mathf.Clamp01(d / 0.06f);
                    float tip = Mathf.Exp(-d / 0.25f);           // (fresh splits glow brighter)
                    Color c = Blackbody(Mathf.Lerp(1800, 2900, Mathf.Max(tip, Mathf.Exp(-s.TFromM[i] / 0.6f)))) * (on * (0.8f + 0.2f * k) * (1 + 0.4f * tip) * flick);
                    s.MoltenC[i] = C(c);
                }
                s.Molten.colors32 = s.MoltenC;

                // the strike itself: a yellow-orange glare, growing (not a white blot)
                Vector3 at = centre + n0 * Rs * (s.HitLift + 0.006f);
                float spread = k * k * (3 - 2 * k);
                if (s.Bomb) { Bombed(s, k * GlowSeconds, centre, rot, at, Rs * s.HitLift, Rz, flick); return; }
                var gl = new[]
                {
                    Glow(at, Rz * Mathf.Lerp(0.05f, 0.3f, spread), Blackbody(Mathf.Lerp(3200, 4200, k)) * (0.8f * flick)),
                    Glow(at, Rz * Mathf.Lerp(0.15f, 0.9f, spread), Blackbody(2200) * (0.3f * k)),
                };
                s.Glow.SetParticles(gl, gl.Length);
            }

            // A bomb's: a blinding flash, a glow left over the crater, and molten rock flung out of it, falling back.
            static void Bombed(Strike s, float life, Vector3 centre, Quaternion rot, Vector3 at, float ground, float Rs, float flick)
            {
                float flash = (float)BombBurst.Flash(life), wide = (float)BombBurst.Crater(life), cool = Mathf.Exp(-life / 5);
                s.Glow.SetParticles(new[]
                {
                    Glow(at, Rs * (0.12f + 2.4f * flash), Color.white * flash),
                    Glow(at, Rs * (0.3f + 0.9f * flash), new Color(1, 0.9f, 0.7f) * flash),
                    Glow(at, Rs * (0.1f + 3.4f * wide), Blackbody(2300) * (0.32f * flick)),
                }, 3);
                int n = 0;
                Vector3 up = (at - centre).normalized;
                for (int i = 0; i < s.Out.Length; i++)
                {
                    // (out and back down: some still climbing as the planet goes)
                    float v = 0.16f * s.Fast[i], g = 0.012f;
                    Vector3 d = rot * s.Out[i], p = at + (d * (v * life) - up * (0.5f * g * life * life)) * Rs, vel = (d * v - up * (g * life)) * Rs;
                    if ((p - centre).sqrMagnitude < ground * ground) continue;
                    Color c = Blackbody(Mathf.Lerp(1350, 4200, Mathf.Exp(-life / (2.2f + 2 * s.Fast[i])))) * (0.35f + 0.65f * cool);
                    s.Bits[n++] = new ParticleSystem.Particle
                    {
                        position = p, velocity = vel * 0.35f, startSize = Rs * 0.011f * (0.6f + 0.8f * ((i * 7919) % 97) / 97f),
                        startColor = new Color(c.r, c.g, c.b, 1), remainingLifetime = 1e6f, startLifetime = 1e6f
                    };
                }
                s.Spray.SetParticles(s.Bits, n);
            }

            /// <summary>Close by, in the flight scene: a glow at the strike too (VFX Reconfigured's, drawn this frame).</summary>
            public static void LocalGlow(CelestialBody b, Vector3 hitLocal, float k)
            {
                if (b == null) return;
                k = Mathf.Clamp01(k);
                float spread = k * k * (3 - 2 * k);
                Vector3 n0 = b.transform.rotation * hitLocal.normalized;
                float lift = strikes.TryGetValue(b.bodyName, out Strike s) ? s.HitLift : 1;
                Vfxr.Glow(b.position + (Vector3d)(n0 * (float)b.Radius * lift), (float)ChunkPlan.Size(b.bodyName, b.Radius) * Mathf.Lerp(0.02f, 0.2f, spread), 2f, 0.4f, Blackbody(3200), Color.white);
            }

            // Fine cracks: a tiling crackle, cell edges (warped, so jagged) in two sizes, molten orange, cells faintly lit.
            static Texture2D CrackTex
            {
                get
                {
                    if (crackTex != null) return crackTex;
                    const int N = 512;      // (without the strike shader)
                    var rnd = new Random(4242);
                    float[] big = Cells(rnd, N, 9, 0.055f), small = Cells(rnd, N, 23, 0.09f);
                    var px = new Color32[N * N];
                    for (int i = 0; i < px.Length; i++)
                    {
                        float c = Mathf.Max(big[i], small[i] * 0.55f);
                        float fill = 0.16f;
                        Color col = new Color(1, 0.62f, 0.22f) * c + new Color(1, 0.3f, 0.05f) * fill;
                        px[i] = C(col, Mathf.Max(c, fill));
                    }
                    crackTex = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "FFW cracks", hideFlags = HideFlags.HideAndDontSave, anisoLevel = 4 };
                    crackTex.SetPixels32(px); crackTex.Apply(true, true);
                    return crackTex;
                }
            }

            // For the strike shader: a big crackle (r), a small one (g), soft noise (b); tiles.
            static Texture2D webTex;
            static Texture2D WebTex
            {
                get
                {
                    if (webTex != null) return webTex;
                    const int N = 1024;
                    var px = new Color32[N * N];
                    float[] big = Cells(new Random(4242), N, 7, 0.05f), small = Cells(new Random(977), N, 17, 0.09f);
                    var ph = new Random(31); var w = new float[24]; for (int i = 0; i < w.Length; i++) w[i] = (float)ph.NextDouble() * 6.283f;
                    global::System.Threading.Tasks.Parallel.For(0, N, y =>
                    {
                        for (int x = 0; x < N; x++)
                        {
                            float u = (x + 0.5f) / N * 6.2831853f, v = (y + 0.5f) / N * 6.2831853f;
                            float n = Mathf.Sin(3 * u + 2 * v + w[0] + Mathf.Sin(2 * v + w[1])) + Mathf.Sin(4 * v - 2 * u + w[2] + Mathf.Sin(3 * u + w[3])) + 0.6f * Mathf.Sin(9 * u + 5 * v + w[4]) + 0.6f * Mathf.Sin(8 * v - 7 * u + w[5]) + 0.35f * Mathf.Sin(17 * u - 13 * v + w[6]) + 0.35f * Mathf.Sin(19 * v + 11 * u + w[7]);
                            int k = y * N + x;
                            px[k] = new Color32((byte)(big[k] * 255), (byte)(small[k] * 255), (byte)(Mathf.Clamp01(0.5f + n / 5) * 255), 255);
                        }
                    });
                    webTex = new Texture2D(N, N, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat, name = "FFW crackle", hideFlags = HideFlags.HideAndDontSave, anisoLevel = 8 };
                    webTex.SetPixels32(px); webTex.Apply(true, true);
                    return webTex;
                }
            }

            // How near each pixel is to a cell edge (1 on it), cells on a G x G jittered grid that tiles; the lookup point
            // wobbled by a tiling noise so the edges zigzag.
            static float[] Cells(Random rnd, int N, int G, float width)
            {
                var pt = new Vector2[G * G];
                for (int i = 0; i < pt.Length; i++) pt[i] = new Vector2((float)rnd.NextDouble(), (float)rnd.NextDouble());
                var ph = new float[8]; for (int i = 0; i < 8; i++) ph[i] = (float)rnd.NextDouble() * 6.283f;
                var o = new float[N * N];
                global::System.Threading.Tasks.Parallel.For(0, N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        float u = (x + 0.5f) / N, w = (y + 0.5f) / N, tp = 6.2831853f;
                        // (integer frequencies, so it tiles)
                        float du = 0.5f * Mathf.Sin(tp * (G * 2 * u + G * w) + ph[0]) + 0.3f * Mathf.Sin(tp * (G * 5 * w - G * 3 * u) + ph[1]) + 0.2f * Mathf.Sin(tp * (G * 9 * u + G * 7 * w) + ph[2]);
                        float dv = 0.5f * Mathf.Sin(tp * (G * 2 * w - G * u) + ph[3]) + 0.3f * Mathf.Sin(tp * (G * 5 * u + G * 4 * w) + ph[4]) + 0.2f * Mathf.Sin(tp * (G * 8 * w - G * 7 * u) + ph[5]);
                        float gx = u * G + du * 0.12f, gy = w * G + dv * 0.12f;
                        int cx = Mathf.FloorToInt(gx), cy = Mathf.FloorToInt(gy);
                        float f1 = 9, f2 = 9;
                        for (int j = -1; j <= 1; j++)
                            for (int i = -1; i <= 1; i++)
                            {
                                int px = cx + i, py = cy + j;
                                Vector2 q = pt[((py % G + G) % G) * G + ((px % G + G) % G)];
                                float dx = px + q.x - gx, dy = py + q.y - gy, d = Mathf.Sqrt(dx * dx + dy * dy);
                                if (d < f1) { f2 = f1; f1 = d; } else if (d < f2) f2 = d;
                            }
                        float e = f2 - f1;
                        o[y * N + x] = Mathf.Clamp01(1 - e / width) * (0.75f + 0.25f * Mathf.Sin(tp * (u * 3 + w * 2) + ph[6]));
                    }
                });
                return o;
            }

            // Along and across the molten rock in a trench: a bright yellow-orange thread, an orange glow round it, broken
            // into irregular lengths along it (v).
            static Texture2D MoltenTex
            {
                get
                {
                    if (moltenTex != null) return moltenTex;
                    const int W = 128, H = 256;
                    var px = new Color32[W * H];
                    for (int y = 0; y < H; y++)
                    {
                        float v = (y + 0.5f) / H, wob = 0.18f * Mathf.Sin(v * 6.283f * 3) + 0.1f * Mathf.Sin(v * 6.283f * 7 + 1) + 0.12f * (Mathf.PingPong(v * 22, 1) - 0.5f) + 0.10f * (Mathf.PingPong(v * 58, 1) - 0.5f);
                        float pulse = 0.75f + 0.25f * Mathf.Sin(v * 6.283f * 5 + 2);
                        for (int x = 0; x < W; x++)
                        {
                            float u = (x + 0.5f) / W * 2 - 1 - wob * 0.5f;
                            float core = Mathf.Exp(-u * u / 0.09f), halo = Mathf.Exp(-u * u / 0.45f) * 0.5f;
                            Color c = (new Color(1, 0.78f, 0.38f) * core + new Color(1, 0.38f, 0.07f) * halo) * pulse;
                            px[y * W + x] = C(c, Mathf.Max(core, halo));
                        }
                    }
                    moltenTex = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "FFW molten", hideFlags = HideFlags.HideAndDontSave };
                    moltenTex.SetPixels32(px); moltenTex.Apply(true, true);
                    return moltenTex;
                }
            }

            static void Drop(Strike s)
            {
                foreach (Mesh m in new[] { s.Dark, s.Hot, s.Molten, s.Skin }) if (m != null) UnityEngine.Object.Destroy(m);
                if (s.SkinMat != null) UnityEngine.Object.Destroy(s.SkinMat);
                // (Unity takes it away at the end of the frame: it'd be drawn once more, over the pieces)
                if (s.Go != null) { s.Go.SetActive(false); UnityEngine.Object.Destroy(s.Go); }
            }

            /// <summary>A planet has broken: its strike's skin and cracks go on on its pieces.</summary>
            public static void Carry(CelestialBody b)
            {
                if (!strikes.TryGetValue(b.bodyName, out Strike s)) return;
                try { BreakLook.Carry(b, s.Skin, s.SkinMat, s.Molten, s.MoltenC, moltenMat); }
                catch (Exception e) { Log.Warn($"superlaser: the strike's glow on the pieces: {e}"); }
            }

            public static void EndGlows()
            {
                if (strikes.Count == 0) { drawn.Clear(); return; }
                var gone = new List<string>();
                foreach (var kv in strikes) if (!drawn.Contains(kv.Key)) gone.Add(kv.Key);
                foreach (string n in gone) { Drop(strikes[n]); strikes.Remove(n); }
                drawn.Clear();
            }

            public static void KillGlows()
            {
                foreach (var kv in strikes) Drop(kv.Value);
                strikes.Clear();
            }

            // ---- The boom ----

            static SuperlaserVoice boom, rumble;
            public static void Boom(CelestialBody b)
            {
                float g = 1;
                if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null)
                {
                    double R = originals.TryGetValue(b.bodyName, out Original was) ? was.Size : b.Radius;
                    ScreenFx.Blaze(CloudCentre(b), R, GasGiant.Is(b) ? 0.4f : 1);
                    double d = (FlightGlobals.ActiveVessel.CoMD - b.position).magnitude;
                    g = Mathf.Clamp(1.3f - 0.25f * (float)Math.Log10(Math.Max(1, d / R)), 0.35f, 1.4f);
                }
                // (again after a scene change, which destroyed the old ones: before, it went silent after the first)
                if (boom == null || !boom.Alive) boom = new SuperlaserVoice("FFW planet boom");
                if (rumble == null || !rumble.Alive) rumble = new SuperlaserVoice("FFW planet rumble");
                boom.Play("superlaserFire", false, g, 0.55f);
                rumble.Play("superlaserMainLoop", false, g * 0.8f, 0.5f);
            }
        }
    }

    /// <summary>The destroyed planets and moons, in the save (reverting to before brings them back).</summary>
    [KSPScenario(ScenarioCreationOptions.AddToAllGames | ScenarioCreationOptions.AddToAllMissionGames, GameScenes.FLIGHT, GameScenes.TRACKSTATION, GameScenes.SPACECENTER, GameScenes.EDITOR)]
    public class PlanetKillScenario : ScenarioModule
    {
        // What a save has of planets that can't be destroyed now (missing, or changed by another mod): kept as it is, for when they can.
        static readonly List<ConfigNode> kept = new List<ConfigNode>();
        static ConfigNode last;      // (what was last saved or loaded: if saving fails, that rather than nothing)

        public override void OnSave(ConfigNode node)
        {
            var made = new ConfigNode();
            try { Save(made); last = made.CreateCopy(); }
            catch (Exception e) { Log.Error($"superlaser: saving what's destroyed: {e}"); made = last != null ? last.CreateCopy() : made; }
            foreach (ConfigNode.Value v in made.values) node.AddValue(v.name, v.value);
            foreach (ConfigNode n in made.nodes) node.AddNode(n);
        }

        public override void OnLoad(ConfigNode node)
        {
            last = new ConfigNode();
            foreach (ConfigNode n in node.nodes) last.AddNode(n.CreateCopy());
            kept.Clear();
            try { Load(node); }
            catch (Exception e) { Log.Error($"superlaser: loading what's destroyed: {e}"); }
        }

        static void Save(ConfigNode node)
        {
            foreach (PlanetKill.Wreck w in PlanetKill.wrecks)
            {
                ConfigNode n = node.AddNode("DESTROYED");
                n.AddValue("name", w.Name);
                n.AddValue("at", w.At.ToString("R"));
                n.AddValue("hit", $"{w.HitLocal.x:R},{w.HitLocal.y:R},{w.HitLocal.z:R}");
                foreach (ConfigNode m in w.Moons) n.AddNode(m);
                if (w.Kick != null) { n.AddValue("kick", $"{w.Kick.Value.x:R},{w.Kick.Value.y:R},{w.Kick.Value.z:R}"); n.AddValue("kickAt", w.KickAt.ToString("R")); }
                if (w.Asteroids > 0) n.AddValue("asteroids", w.Asteroids);
                if (w.Bomb) n.AddValue("bomb", true);
                foreach (ChunkBodies.State p in w.Pieces) n.AddNode(p.Save());
                if (w.OldOrbit != null) n.AddNode(w.OldOrbit);
                if (w.NewOrbit != null) n.AddNode(w.NewOrbit);
            }
            foreach (ConfigNode n in kept) node.AddNode(n.CreateCopy());
            Blasts.Save(node);
        }

        static void Load(ConfigNode node)
        {
            try { Blasts.Load(node); } catch (Exception e) { Log.Error($"superlaser: loading craters: {e}"); }
            var saved = new List<PlanetKill.Wreck>();
            foreach (ConfigNode n in node.GetNodes("DESTROYED"))
            {
                string called = n.GetValue("name");
                if (string.IsNullOrEmpty(called)) continue;
                if (!Planets.Fine(called) || FlightGlobals.GetBodyByName(called) == null)
                {
                    kept.Add(n.CreateCopy());
                    Log.Warn($"superlaser: {called} is destroyed in this save, but is missing or changed now: left whole");
                    continue;
                }
                var w = new PlanetKill.Wreck { Name = called };
                double.TryParse(n.GetValue("at"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out w.At);
                string[] h = (n.GetValue("hit") ?? "").Split(',');
                if (h.Length == 3 && float.TryParse(h[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float x)
                    && float.TryParse(h[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float y)
                    && float.TryParse(h[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float z))
                    w.HitLocal = new Vector3(x, y, z);
                string[] q = (n.GetValue("kick") ?? "").Split(',');
                double D(string s) => double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double r) ? r : 0;
                if (q.Length == 3) { w.Kick = new Vector3d(D(q[0]), D(q[1]), D(q[2])); w.KickAt = D(n.GetValue("kickAt") ?? ""); }
                w.Moons.AddRange(n.GetNodes("MOON"));
                int.TryParse(n.GetValue("asteroids"), out w.Asteroids); bool.TryParse(n.GetValue("bomb"), out w.Bomb);
                CelestialBody sun = FlightGlobals.GetBodyByName(w.Name)?.referenceBody;
                if (sun != null) foreach (ConfigNode p in n.GetNodes("PIECE")) { ChunkBodies.State st = ChunkBodies.State.Load(p, sun); if (st != null) w.Pieces.Add(st); }
                w.OldOrbit = n.GetNode("OLD_ORBIT"); w.NewOrbit = n.GetNode("NEW_ORBIT");
                saved.Add(w);
            }
            // (one that broke at another time is put back first, then broken as this save has it)
            var keep = new HashSet<string>();
            foreach (var w in saved) if (!PlanetKill.wrecks.Exists(x => x.Name == w.Name && Math.Abs(x.At - w.At) > 1)) keep.Add(w.Name);
            var pieces = new HashSet<string>(); foreach (var w in saved) foreach (var p in w.Pieces) pieces.Add(p.Name);
            ChunkBodies.HideAllBut(pieces);
            // a body destroyed in this session but not in this save: put back
            PlanetKill.RestoreAllBut(keep);
            foreach (PlanetKill.Wreck w in saved)
            {
                PlanetKill.Wreck have = PlanetKill.wrecks.Find(x => x.Name == w.Name);
                if (have != null)
                {
                    // (still destroyed: its pieces and asteroids as this save has them)
                    have.Asteroids = w.Asteroids; have.Pieces.Clear(); have.Pieces.AddRange(w.Pieces);
                    foreach (var p in have.Pieces) ChunkBodies.Show(p);
                    continue;
                }
                CelestialBody b = FlightGlobals.GetBodyByName(w.Name);
                if (b == null) continue;
                try { PlanetKill.Remove(b, w, false); PlanetKill.wrecks.Add(w); }
                catch (Exception e)
                {
                    Log.Error($"superlaser: {w.Name}, destroyed in this save: {e}");
                    PlanetKill.PutBack(b);
                    foreach (ConfigNode n in node.GetNodes("DESTROYED")) if (n.GetValue("name") == w.Name) kept.Add(n.CreateCopy());
                }
            }
            // (in the order this save has them: its pieces' numbers go by it)
            PlanetKill.wrecks.Sort((x, y) => saved.FindIndex(w => w.Name == x.Name).CompareTo(saved.FindIndex(w => w.Name == y.Name)));
            Craters.Sync(true);
        }
    }
}
