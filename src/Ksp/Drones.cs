using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using DR = FarFutureWeaponry.Core.Drones;
using FarFutureWeaponry.Core;

namespace FarFutureWeaponry
{
    /// <summary>
    /// G-50 / G-60 Drone Swarm pods (1.7.0). The pod is a BDArmory gun (a fixed ModuleWeapon, no turret: it fires along its tubes
    /// like a rocket pod, firing a harmless dummy round; its ammo is the drones themselves), so the weapon manager and the AI use it like any
    /// gun. Every shot launches the next drone from its tube: it pops out with a small flash, unfolds its rotors and flies
    /// at the target (FFW optical tracking: the craft's target, else the weapon manager's), leading it, up to its top
    /// speed. It explodes within its fuse distance of the target craft, on hitting the ground, or after its flight time.
    /// If it loses its target it goes for the nearest other craft it can see (an enemy team first). It beeps faster as
    /// it closes. Drones are destroyed by gunfire and by explosions near them.
    /// </summary>
    public class ModuleFFWDronePod : PartModule
    {
        [KSPField] public string droneResource = "G50Drone";
        [KSPField] public string dronePrefix = "drone";
        [KSPField] public float topSpeed = 150, accel = 60, turnRate = 120, fuse = 5, tnt = 1.5f, lifetime = 300;
        [KSPField] public float popSpeed = 25, popSeconds = 0.6f, unfoldSeconds = 0.4f, propSpin = 3000;
        [KSPField] public Vector3 unfoldAxis = new Vector3(1, 0, 0);
        [KSPField] public float unfoldAngle = 90;
        [KSPField] public float seekRange = 8000;
        [KSPField] public string blastModel = "FarFutureWeaponry/FX/Hits/droneBlast", blastSound = "FarFutureWeaponry/Sounds/explode1";

        PartModule weapon;
        float lastFired = -1;
        int cycle;
        int pen;
        readonly List<Transform> drones = new List<Transform>();

        public override string GetInfo() =>
            $"Fires its drones one after another at the target (optical tracking). Each flies at up to {topSpeed:0} m/s and explodes " +
            $"({tnt:0.#} kg) within {fuse:0} m of the target craft, or after {lifetime / 60:0} minutes. If its target is lost it goes for the nearest other craft.";

        public override void OnStart(StartState state)
        {
            for (int i = 0; i < 100; i++)
            {
                Transform t = part.FindModelTransform(dronePrefix + i.ToString("00"));
                if (t == null) break;
                drones.Add(t);
            }
            if (drones.Count == 0) Log.Warn($"{part.partInfo.title}: no {dronePrefix}NN transforms in the model.");
            ShowStowed();
            if (!HighLogic.LoadedSceneIsFlight) return;
            Bda.Init();
            ModuleFFWShieldbreaker.InstallPatches();     // (bullets striking a drone)
            weapon = Bda.FindWeapon(part);
            if (weapon == null) Log.Warn($"{part.partInfo.title}: no BDArmory weapon on the part: it can't fire.");
            lastFired = Bda.TimeFired(weapon);
            pen = Bda.PenetrationOf(part);
        }

        int Stowed()
        {
            PartResource r = part.Resources[droneResource];
            return r == null ? drones.Count : Mathf.Clamp((int)Math.Round(r.amount), 0, drones.Count);
        }

        /// <summary>The drones still in their tubes (the last ones in the list leave first... the first ones: launched in order).</summary>
        void ShowStowed()
        {
            int have = Stowed(), gone = drones.Count - have;
            for (int i = 0; i < drones.Count; i++) if (drones[i] != null && drones[i].gameObject.activeSelf != (i >= gone)) drones[i].gameObject.SetActive(i >= gone);
        }

        public void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || vessel == null) return;
            float fired = Bda.TimeFired(weapon);
            if (fired > lastFired + 1e-4f)
            {
                lastFired = fired;
                int idx = drones.Count - Stowed() - 1;     // (BDArmory has already taken the round)
                // 1.10.2: with infinite ammo (BDArmory's cheat) the tubes never empty: it went through the tubes in turn instead of not launching
                if (idx < 0 && drones.Count > 0) idx = cycle++ % drones.Count;
                if (idx >= 0 && idx < drones.Count) Launch(drones[idx]);
                else Log.Warn($"{part.partInfo.title}: fired, but no drone to launch (stowed {Stowed()} of {drones.Count}).");
            }
            ShowStowed();
        }

        void Update() { if (HighLogic.LoadedSceneIsEditor) ShowStowed(); }

        void Launch(Transform stowed)
        {
            if (stowed == null) return;
            var copy = Instantiate(stowed.gameObject, stowed.position, stowed.rotation);
            copy.SetActive(true);
            copy.name = "FFW drone";
            Vessel target = Targets.Choose(vessel, TrackerKind.Optical);
            Vector3 up = part.transform.up;
            Swarm.Launch(this, copy.transform, up, vessel, target, pen);
        }
    }

    internal class Drone
    {
        public ModuleFFWDronePod Spec;
        public Transform T;
        public SphereCollider C;
        public Vector3d Pos;                // in the floating frame (Visuals.ToFrame)
        public Vector3 Vel;                 // world, m/s
        public Vector3 PopDir;
        public Vessel Target, Source;
        public string SourceName, Weapon;
        public float Born, NextBeep, NextLook;
        public int Pen;
        public bool Dead;
        public readonly List<(Transform t, Quaternion rest)> Hinges = new List<(Transform, Quaternion)>();
        public readonly List<Transform> Props = new List<Transform>();
        public AudioSource Audio;
        public Light Flash;
    }

    /// <summary>Every drone in flight, run each step.</summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class Swarm : MonoBehaviour
    {
        static readonly List<Drone> drones = new List<Drone>();
        static readonly Dictionary<Collider, Drone> byCollider = new Dictionary<Collider, Drone>();
        static readonly List<(Vector3 at, float t)> ownBlasts = new List<(Vector3, float)>();
        static readonly List<(Behaviour fx, System.Reflection.PropertyInfo t)> blasts = new List<(Behaviour, System.Reflection.PropertyInfo)>();

        internal static void Launch(ModuleFFWDronePod spec, Transform t, Vector3 up, Vessel source, Vessel target, int pen)
        {
            var d = new Drone
            {
                Spec = spec, T = t, Pos = Visuals.ToFrame(t.position), PopDir = up, Source = source, Target = target, Pen = pen,
                SourceName = source != null ? source.vesselName : spec.part.partInfo.title, Weapon = spec.part.partInfo.title,
                Born = Time.time, Vel = (source != null ? (Vector3)source.srf_velocity : Vector3.zero) + up * spec.popSpeed
            };
            string n = t.name;
            for (int k = 0; k < 8; k++)
            {
                Transform h = FindDeep(t, "_arm" + k);
                if (h == null) continue;
                d.Hinges.Add((h, h.localRotation));
                Transform p = FindDeep(t, "_prop" + k);
                if (p != null) d.Props.Add(p);
            }
            d.C = t.gameObject.AddComponent<SphereCollider>();
            d.C.isTrigger = true; d.C.radius = 0.3f;
            t.gameObject.layer = 0;
            byCollider[d.C] = d;
            d.Audio = t.gameObject.AddComponent<AudioSource>();
            d.Audio.spatialBlend = 1; d.Audio.rolloffMode = AudioRolloffMode.Linear; d.Audio.minDistance = 3; d.Audio.maxDistance = 50;   // (1.8.1: heard only within ~50 m)
            d.Audio.dopplerLevel = 0; d.Audio.playOnAwake = false; d.Audio.pitch = spec.tnt > 3 ? 0.8f : 1.25f;
            var lg = new GameObject("FFW drone flash");
            lg.transform.position = t.position;
            d.Flash = lg.AddComponent<Light>();
            d.Flash.type = LightType.Point; d.Flash.color = new Color(1, 0.75f, 0.45f); d.Flash.range = 8; d.Flash.intensity = 3; d.Flash.shadows = LightShadows.None;
            Visuals.Sparkle(t.position, 6, new Color(1, 0.8f, 0.5f), 0.08f, 4);
            drones.Add(d);
            Log.Info($"{d.Weapon}: drone launched at {(target != null ? target.vesselName : "no target")}.");
        }

        /// <summary>A descendant whose name ends with the suffix (e.g. drone07_arm2).</summary>
        static Transform FindDeep(Transform root, string suffix)
        {
            foreach (Transform c in root.GetComponentsInChildren<Transform>(true)) if (c != root && c.name.EndsWith(suffix)) return c;
            return null;
        }

        internal static bool BulletStruck(Collider c)
        {
            if (c == null || !byCollider.TryGetValue(c, out Drone d)) return false;
            Kill(d, true);
            return true;
        }

        static void Kill(Drone d, bool shot)
        {
            if (d.Dead) return;
            d.Dead = true;
            if (shot) Visuals.Sparkle(d.T != null ? d.T.position : Visuals.FromFrame(d.Pos), 10, new Color(1, 0.7f, 0.4f), 0.1f, 5);
            if (d.C != null) byCollider.Remove(d.C);
            if (d.T != null) Destroy(d.T.gameObject);
            if (d.Flash != null) Destroy(d.Flash.gameObject);
        }

        static void Explode(Drone d, Vector3 at)
        {
            if (d.Dead) return;
            Kill(d, false);
            ownBlasts.Add((at, Time.time));
            // (its pod may be gone: what it was is still there to read)
            float tnt = !(d.Spec is null) ? d.Spec.tnt : 1.5f;
            string model = !(d.Spec is null) ? d.Spec.blastModel : "FarFutureWeaponry/FX/Hits/droneBlast";
            string sound = !(d.Spec is null) ? d.Spec.blastSound : "FarFutureWeaponry/Sounds/explode1";
            Bda.WithPenetration(d.Pen, () => Bda.CreateExplosion(at, tnt, model, sound, d.SourceName, d.Weapon + " drone"));
        }

        void FixedUpdate()
        {
            float dt = TimeWarp.fixedDeltaTime;
            ownBlasts.RemoveAll(b => Time.time - b.t > 3);
            if (drones.Count == 0) return;
            Bda.LiveExplosions(blasts);
            for (int i = drones.Count - 1; i >= 0; i--)
            {
                Drone d = drones[i];
                try { if (!d.Dead) Step(d, dt); }
                catch (Exception e) { Log.Error("Drone step failed: " + e); Kill(d, false); }
                if (d.Dead) drones.RemoveAt(i);
            }
        }

        static void Step(Drone d, float dt)
        {
            ModuleFFWDronePod s = d.Spec;
            if (s is null || d.T == null) { Kill(d, false); return; }
            Vector3 world = Visuals.FromFrame(d.Pos);
            float age = Time.time - d.Born;
            CelestialBody body = FlightGlobals.currentMainBody;
            // Caught in a blast (not its own swarm's)?
            foreach (var (fx, _) in blasts)
            {
                if (fx == null) continue;
                float r = Bda.ExplosionRange(fx);
                if (r <= 0) continue;
                Vector3 at = fx.transform.position;
                bool own = false;
                foreach (var b in ownBlasts) if ((b.at - at).sqrMagnitude < 4) { own = true; break; }
                if (!own && (world - at).sqrMagnitude < r * r * 0.25f) { Kill(d, true); return; }
            }
            if (age > s.lifetime) { Explode(d, world); return; }
            if (age >= s.popSeconds)
            {
                // Hunt.
                if (Time.time >= d.NextLook)
                {
                    d.NextLook = Time.time + 0.5f;
                    if (!Good(d.Target, world)) d.Target = Nearest(d, world, s.seekRange);
                }
                Vector3 want;
                if (d.Target != null)
                {
                    Vector3 p = d.Target.CoM - world;
                    double[] aim = DR.AimPoint(V(p), V(d.Target.srf_velocity), Mathf.Max(d.Vel.magnitude, s.topSpeed * 0.5f));
                    want = new Vector3((float)aim[0], (float)aim[1], (float)aim[2]);
                }
                else
                {
                    // nothing to chase: circle, slowly
                    Vector3 up = body != null ? (world - (Vector3)body.position).normalized : Vector3.up;
                    want = Vector3.Cross(up, d.Vel.sqrMagnitude > 1 ? d.Vel : d.PopDir).normalized + d.Vel.normalized * 2;
                }
                double[] nv = DR.Steer(V(d.Vel), V(want), d.Target != null ? s.topSpeed : s.topSpeed * 0.4, s.turnRate, s.accel, dt);
                d.Vel = new Vector3((float)nv[0], (float)nv[1], (float)nv[2]);
            }
            Vector3 next = world + d.Vel * dt;
            // The fuse: any part of the target craft within reach during this step.
            if (d.Target != null && d.Target.loaded && age >= s.popSeconds)
            {
                Vector3 rel = (d.Vel - (Vector3)d.Target.srf_velocity) * dt;
                if ((d.Target.CoM - next).magnitude < 300 + rel.magnitude && Fused(d.Target, world, rel, s.fuse, out Vector3 at)) { Explode(d, at); return; }
            }
            // The ground.
            if (body != null && age > 0.3f)
            {
                body.GetLatLonAlt(next, out double la, out double lo, out double al);
                double ground = body.TerrainAltitude(la, lo, false);
                if (body.ocean) ground = Math.Max(ground, 0);
                if (al <= ground + 0.5) { Explode(d, next); return; }
            }
            d.Pos = Visuals.ToFrame(next);
            d.T.position = next;
            // Attitude: top towards the way it's going (a fast drone leans hard into its flight), never upside down.
            Vector3 upW = body != null ? (next - (Vector3)body.position).normalized : Vector3.up;
            Vector3 dir = d.Vel.sqrMagnitude > 1 ? d.Vel.normalized : d.PopDir;
            Vector3 top = Vector3.Slerp(upW, dir, age < s.popSeconds ? 0.2f : 0.75f);
            d.T.rotation = Quaternion.Slerp(d.T.rotation, Quaternion.FromToRotation(d.T.up, top) * d.T.rotation, Mathf.Min(1, dt * 6));
        }

        static double[] V(Vector3 v) => new double[] { v.x, v.y, v.z };
        static double[] V(Vector3d v) => new double[] { v.x, v.y, v.z };

        /// <summary>Still worth chasing: loaded, not destroyed, and in optical sight.</summary>
        static bool Good(Vessel v, Vector3 from) =>
            v != null && v.loaded && v.parts != null && v.parts.Count > 0 && Targets.CanSee(TrackerKind.Optical, from, v);

        /// <summary>The nearest craft it can see: an enemy of its launcher's team first, then anything but its launcher.</summary>
        static Vessel Nearest(Drone d, Vector3 from, float range)
        {
            Vessel best = null, any = null;
            float bestD = range, anyD = range;
            foreach (Vessel v in FlightGlobals.VesselsLoaded)
            {
                if (v == null || v == d.Source || v.parts == null || v.parts.Count == 0) continue;
                if (v.vesselType == VesselType.Debris || v.vesselType == VesselType.SpaceObject || v.vesselType == VesselType.Flag) continue;
                if (Bda.FindMissile(v.rootPart) != null) continue;       // (not other missiles and bombs)
                float dist = (v.CoM - from).magnitude;
                if (dist > range || !Targets.CanSee(TrackerKind.Optical, from, v)) continue;
                if (Bda.Enemies(d.Source, v) == true) { if (dist < bestD) { bestD = dist; best = v; } }
                else if (dist < anyD) { anyD = dist; any = v; }
            }
            return best ?? any;
        }

        /// <summary>Did any part of the craft come within the fuse distance during the step (the drone moving rel relative to it)?</summary>
        static bool Fused(Vessel v, Vector3 from, Vector3 rel, float fuse, out Vector3 at)
        {
            at = from;
            int n = Mathf.Clamp(Mathf.CeilToInt(rel.magnitude / Mathf.Max(0.5f, fuse * 0.5f)), 1, 16);
            float f2 = fuse * fuse, far = fuse + rel.magnitude + 50;
            foreach (Part p in v.parts)
            {
                if (p == null || (p.transform.position - from).sqrMagnitude > far * far) continue;
                foreach (Collider c in p.GetComponentsInChildren<Collider>())
                {
                    if (c == null || !c.enabled || c.isTrigger) continue;
                    Bounds b = c.bounds;
                    for (int s = 0; s <= n; s++)
                    {
                        Vector3 q = from + rel * ((float)s / n);
                        if ((b.ClosestPoint(q) - q).sqrMagnitude <= f2) { at = q; return true; }
                    }
                }
            }
            return false;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            foreach (Drone d in drones)
            {
                if (d.Dead || d.T == null || d.Spec is null) continue;
                float age = Time.time - d.Born;
                if (d.Flash != null)
                {
                    d.Flash.intensity = Mathf.Max(0, 3 * (1 - age / 0.15f));
                    if (age > 0.15f) { Destroy(d.Flash.gameObject); d.Flash = null; }
                }
                // Rotors unfold once it's clear of its tube, then spin.
                float k = Mathf.SmoothStep(0, 1, Mathf.Clamp01((age - d.Spec.popSeconds * 0.4f) / Mathf.Max(0.05f, d.Spec.unfoldSeconds)));
                foreach (var (h, rest) in d.Hinges) if (h != null) h.localRotation = rest * Quaternion.AngleAxis(d.Spec.unfoldAngle * k, d.Spec.unfoldAxis);
                if (k > 0.5f) foreach (Transform p in d.Props) if (p != null) p.localRotation *= Quaternion.AngleAxis(d.Spec.propSpin * dt, Vector3.up);
                // Beeping, faster as it closes.
                if (d.Target != null && Time.time >= d.NextBeep && d.Audio != null)
                {
                    float dist = (d.Target.CoM - d.T.position).magnitude;
                    d.NextBeep = Time.time + (float)DR.BeepInterval(dist);
                    d.Audio.volume = GameSettings.SHIP_VOLUME * 0.35f;
                    if (Visuals.Camera != null && (Visuals.Camera.transform.position - d.T.position).sqrMagnitude < 55 * 55)
                        d.Audio.PlayOneShot(SelfDestructRun.Beep(), 0.5f);
                }
            }
        }

        void OnDestroy()
        {
            foreach (Drone d in drones) { if (d.T != null) Destroy(d.T.gameObject); if (d.Flash != null) Destroy(d.Flash.gameObject); }
            drones.Clear(); byCollider.Clear(); ownBlasts.Clear();
        }
    }
}
