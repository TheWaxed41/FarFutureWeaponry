using System.Collections.Generic;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// The Satellite Intercept Missile: a direct-ascent anti-satellite weapon on a BDArmory missile part. It flies
    /// itself, as the kinetic rods do (BDArmory's own guidance is off; its boost and thrust are token ones, for the plume,
    /// sound and the booster drop):
    ///  - At launch it picks a meeting time with the target (ModuleFFWSeeker's, CommNet-tracked: it follows the target's
    ///    orbit even beyond physics range) that its booster can reach: for each time ahead, the velocity that coasts
    ///    from here to where the target will be then (a two-body coast: KSP's own orbit maths, iterated), the cheapest.
    ///  - Booster (<see cref="boostSeconds"/>, <see cref="boostDv"/>): each step it pushes along "velocity to be gained"
    ///    (the velocity it needs for that meeting minus the velocity it has), so the burn ends on the coast that meets
    ///    the target. BDArmory drops the booster when its boost ends; the fairing halves are thrown off just after.
    ///  - Kill vehicle: coasting; its divert thrusters (<see cref="divertAccel"/>, <see cref="divertDv"/>) null the
    ///    predicted miss (zero-effort-miss guidance, from the orbits again), with puffs from the ports pushing.
    ///  - The hit, checked ahead each physics step (closing at km/s, it would pass through anything between two steps):
    ///    contact (a raycast against the target's colliders, or, while the target isn't physically there, its rough
    ///    size) is a kinetic blast: the kill vehicle's mass (<see cref="kvTons"/>) at the closing speed. A miss by less
    ///    than <see cref="proximity"/> m sets off its small fragmentation charge (<see cref="fragTnt"/>) at the closest
    ///    point.
    ///  - Range: while it flies, KSP's load and unpack ranges for it and its target are raised to <see cref="rangeKm"/>
    ///    km (put back after), so both stay physical however far from the active craft they get.
    /// It's immune to heat, has no drag, and can't be armed or set off by hand.
    /// </summary>
    public class ModuleFFWInterceptor : PartModule
    {
        [KSPField] public float boostSeconds = 40;      // = the MissileLauncher's boostTime
        [KSPField] public float boostDv = 6000;         // m/s the booster can give (150 m/s^2: 15 g)
        [KSPField] public float clearSeconds = 2;       // straight along the launch line first (off the pad)
        [KSPField] public float divertAccel = 30;       // m/s^2, the kill vehicle's thrusters
        [KSPField] public float divertDv = 600;         // m/s of corrections in all
        [KSPField] public float kvTons = 0.15f;         // the kill vehicle's mass, for the hit
        [KSPField] public float proximity = 5;          // m: a closer miss sets off the fragmentation charge
        [KSPField] public float fragTnt = 15;           // kg
        [KSPField] public float targetRadius = 2;       // m: a target not physically present counts as this big
        [KSPField] public float rangeKm = 450;          // km: load range for it and its target while it flies
        [KSPField] public float minMeetSeconds = 70;    // the earliest meeting it plans (after the burn)
        [KSPField] public float maxMeetSeconds = 900;
        [KSPField] public string fairingName = "fairingHalf";
        [KSPField] public string portName = "kvPort";
        [KSPField] public string killVehicleName = "killVehicle";
        [KSPField] public string blastModelPath = "FarFutureWeaponry/FX/Hits/rodBlast";
        [KSPField] public string blastSoundPath = "FarFutureWeaponry/Sounds/explode1";
        [KSPField(guiActive = true, guiName = "Interceptor")] public string status = "";

        PartModule missile;
        ModuleFFWSeeker seeker;
        Vessel target, source;
        Orbit known;                    // the target's orbit, as last tracked
        double meetUT = -1;
        Vector3 launchDir;
        Vector3d vReq;                      // the velocity it needs now (orbit frame: KSP's xzy-swizzled body-relative axes)
        float firedAt = -1, dvBoost, dvDivert;
        bool done, fairingGone, approaching, unreachable, planned;
        float missedAt = -1;
        Transform kv;
        readonly ThrusterPuffs puffs = new ThrusterPuffs();
        Vessel rangedTarget;
        float nextRanges;

        public override void OnStart(StartState state)
        {
            if (!HighLogic.LoadedSceneIsFlight) return;
            Bda.Init(); Vfxr.Init();
            missile = Bda.FindMissile(part);
            ModuleFFWRamjet.NeverMiss(missile);     // (BDArmory's ceiling check blew it up a few km up)
            seeker = part.FindModuleImplementing<ModuleFFWSeeker>();
            kv = part.FindModelTransform(killVehicleName);
            puffs.Make(part.FindModelTransforms(portName));
            part.maxTemp = part.skinMaxTemp = 1e7; part.heatConvectiveConstant = 0;
            status = "ready";
        }

        public override string GetInfo() =>
            $"<b>Satellite interceptor:</b> direct ascent. Its booster ({boostDv:0} m/s over {boostSeconds:0} s) puts it on a path that crosses the target's orbit " +
            $"as the target gets there: satellites up to about 300 km. The kill vehicle's thrusters ({divertDv:0} m/s) correct the last of it. " +
            $"Hit-to-kill: a {kvTons * 1000:0} kg impact at the closing speed; misses within {proximity:0} m set off a {fragTnt:0} kg fragmentation charge. " +
            $"CommNet-tracked: it follows the target's orbit beyond physics range, and keeps itself and its target loaded out to {rangeKm:0} km.";

        // ---- Frames: guidance works in KSP's orbit frame (body-relative, xzy-swizzled world axes); .xzy back to world. ----

        static double Now => Planetarium.GetUniversalTime();
        Vector3d MyPos() => (vessel.CoMD - vessel.mainBody.position).xzy;
        Vector3d MyVel() => vessel.obt_velocity.xzy;

        /// <summary>The target's orbit now: from its physics state while it's physically here, else its own orbit
        /// (unloaded craft move on rails); the last one tracked when the seeker has lost it.</summary>
        Orbit TargetOrbit()
        {
            if (target == null || target.mainBody != vessel.mainBody) return known;
            if (seeker != null && !seeker.Tracking && known != null) return known;
            Orbit o = new Orbit();
            if (target.loaded && !target.packed)
                o.UpdateFromStateVectors((target.CoMD - target.mainBody.position).xzy, target.obt_velocity.xzy, target.mainBody, Now);
            else
                o = new Orbit(target.orbit);
            known = o;
            return o;
        }

        /// <summary>The velocity that coasts from r0 now to point rT at time t (s from now): KSP's two-body orbit, the
        /// aim corrected by the miss each time.</summary>
        Vector3d Lambert(Vector3d r0, Vector3d rT, double t, Vector3d guess, out double miss)
        {
            CelestialBody body = vessel.mainBody;
            double now = Now;
            Vector3d v = guess;
            if (v == Vector3d.zero) v = (rT - r0) / t + 0.5 * body.gravParameter * r0 / System.Math.Pow(r0.magnitude, 3) * t;
            miss = double.MaxValue;
            var o = new Orbit();
            for (int i = 0; i < 12; i++)
            {
                o.UpdateFromStateVectors(r0, v, body, now);
                Vector3d err = rT - o.getRelativePositionAtUT(now + t);
                miss = err.magnitude;
                if (miss < 1 || double.IsNaN(miss)) break;
                v += err / t;
            }
            return v;
        }

        /// <summary>The cheapest meeting time it can make, and the velocity it needs for it.</summary>
        bool Plan()
        {
            Orbit to = TargetOrbit();
            if (to == null) return false;
            CelestialBody body = vessel.mainBody;
            double now = Now, bestDv = double.MaxValue, bestT = -1;
            Vector3d r0 = MyPos(), v0 = MyVel(), bestV = Vector3d.zero, guess = Vector3d.zero;
            for (double t = minMeetSeconds; t <= maxMeetSeconds; t += 10)
            {
                Vector3d rT = to.getRelativePositionAtUT(now + t);
                Vector3d v = Lambert(r0, rT, t, guess, out double miss);
                if (miss > 50 || double.IsNaN(v.x)) { guess = Vector3d.zero; continue; }
                guess = v;
                if (!Clear(r0, v, t)) continue;
                double dv = (v - v0).magnitude;
                if (dv < bestDv) { bestDv = dv; bestT = t; bestV = v; }
            }
            if (bestT < 0) return false;
            meetUT = now + bestT; vReq = bestV;
            unreachable = bestDv > boostDv * 0.95;
            Log.Info($"{part.partInfo.title}: meeting {target.vesselName} in {bestT:0} s, {bestDv:0} m/s from the booster ({boostDv:0} available){(unreachable ? ": out of reach" : "")}.");
            return true;
        }

        /// <summary>Does the coast stay above the ground (after the first few seconds)?</summary>
        bool Clear(Vector3d r0, Vector3d v, double t)
        {
            CelestialBody body = vessel.mainBody;
            var o = new Orbit(); o.UpdateFromStateVectors(r0, v, body, Now);
            double floor = body.Radius + System.Math.Max(5000, body.atmosphere ? body.atmosphereDepth * 0.3 : 5000);
            for (int i = 2; i <= 10; i++)
                if (o.getRelativePositionAtUT(Now + t * i / 10).magnitude < floor) return false;
            return true;
        }

        public void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || part == null) return;
            if (vessel != null && firedAt >= 0) KeepCool();
            if (done || missile == null || vessel == null || part.Rigidbody == null) return;
            if (firedAt < 0)
            {
                if (!Bda.MissileFired(missile)) return;
                firedAt = Time.time;
                source = Bda.MissileSource(missile);
                launchDir = part.transform.forward;
            }
            if (!planned && (seeker == null || seeker.Target != null || Time.time - firedAt > 0.25f))
            {
                // (the seeker picks the target, and needs a CommNet tracker aboard the launcher, in its own first step)
                planned = true;
                target = seeker != null ? seeker.Target : Targets.Choose(source);
                string why = null;
                if (target == null) why = "no target";
                else if (target.mainBody != vessel.mainBody) why = $"{target.vesselName} isn't orbiting {vessel.mainBody.bodyName}";
                else if (seeker != null && !seeker.Tracking) why = $"no CommNet link to {target.vesselName}";
                else
                {
                    bool ok = false;
                    try { ok = Plan(); }
                    catch (System.Exception e) { Log.Warn($"{part.partInfo.title}: intercept planning failed: {e.Message}"); }
                    if (!ok) why = $"no intercept found for {target.vesselName}";
                }
                if (why != null)
                {
                    status = why;
                    Log.Info($"{part.partInfo.title}: {why}; flying straight up the launch line.");
                    if (source != null && source.isActiveVessel) ScreenMessages.PostScreenMessage($"{part.partInfo.title}: {why}. Flying unguided.", 4, ScreenMessageStyle.UPPER_CENTER);
                }
                else if (unreachable && source != null && source.isActiveVessel)
                    ScreenMessages.PostScreenMessage($"{part.partInfo.title}: {target.vesselName} is out of reach; it will fall short.", 4, ScreenMessageStyle.UPPER_CENTER);
            }
            KeepRanges();
            Rigidbody rb = part.Rigidbody;
            float dt = TimeWarp.fixedDeltaTime, t = Time.time - firedAt;
            if (vessel.packed && t < boostSeconds) { firedAt += Time.fixedDeltaTime; return; }      // (on rails: the burn waits)
            Vector3 face = part.transform.forward;
            if (meetUT > 0 && t < boostSeconds)
            {
                // The burn: along the velocity it still needs (straight off the pad first).
                Vector3d need = vReq = Lambert(MyPos(), TargetOrbit().getRelativePositionAtUT(meetUT), System.Math.Max(1, meetUT - Now), vReq, out _);
                Vector3d vg = need - MyVel();
                if (double.IsNaN(vg.x) || double.IsInfinity(vg.x)) { vg = Vector3d.zero; vReq = Vector3d.zero; }   // (no solution this step: hold the burn's line)
                Vector3 dir = t < clearSeconds || vg.sqrMagnitude < 1e-6 ? face : (Vector3)vg.xzy.normalized;
                float step = Mathf.Min(boostDv / boostSeconds * dt, boostDv - dvBoost, t < clearSeconds ? float.MaxValue : (float)vg.magnitude);
                if (step > 0) { rb.AddForce(dir * step, ForceMode.VelocityChange); dvBoost += step; }
                face = dir;
                status = $"boosting, {meetUT - Now:0} s to target";
            }
            else if (t < boostSeconds)
            {
                // No plan (yet, or at all): the booster still burns, straight along the launch line.
                float step = Mathf.Min(boostDv / boostSeconds * dt, boostDv - dvBoost);
                if (step > 0) { rb.AddForce(launchDir * step, ForceMode.VelocityChange); dvBoost += step; }
                face = launchDir;
                if (planned) status = "boosting, unguided";
            }
            else if (meetUT > 0)
            {
                if (!fairingGone && t > boostSeconds + 0.5f) DropFairing();
                if (Terminal(rb, dt, ref face)) return;
            }
            if (t >= boostSeconds && missedAt < 0 && (target == null || meetUT <= 0)) missedAt = Time.time;       // (nothing to hit)
            // Attitude: along the burn, then nose to the target.
            Quaternion want = Quaternion.FromToRotation(part.transform.forward, face) * rb.rotation;
            rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, want, (t < boostSeconds ? 60 : 180) * dt));
            rb.angularVelocity = Vector3.zero;
            if (missedAt > 0 && Time.time - missedAt > 5) { Log.Info($"{part.partInfo.title}: missed; self-destructing."); Frag(KvPos()); }
        }

        Vector3 KvPos() => kv != null ? kv.position : part.transform.position;

        /// <summary>The kill vehicle's run in: divert to null the predicted miss, and look for the hit. True when it's over.</summary>
        bool Terminal(Rigidbody rb, float dt, ref Vector3 face)
        {
            Orbit to = TargetOrbit();
            if (to == null || target == null) { status = "no target"; return false; }
            double now = Now;
            Vector3d rT = to.getRelativePositionAtUT(now), vT = to.getOrbitalVelocityAtUT(now);
            Vector3d r = rT - MyPos(), w = vT - MyVel();          // (target relative to it)
            double closing = -Vector3d.Dot(r, w) / System.Math.Max(1e-6, w.sqrMagnitude);
            Vector3 relWorld = (Vector3)w.xzy;                       // (the target's velocity relative to it, world axes)
            face = ((Vector3)r.xzy).normalized;
            // The hit, this step.
            if (Check(dt, relWorld)) return true;
            if (closing <= 0)
            {
                if (approaching && missedAt < 0)
                {
                    missedAt = Time.time;
                    Log.Info($"{part.partInfo.title}: passed {target.vesselName} at {r.magnitude:0} m.");
                }
                approaching = false;
                status = $"missed by {r.magnitude:0} m";
                return false;
            }
            approaching = true;
            // Zero-effort miss: where the target will be at closest approach minus where it will be itself (coasting), across the line of approach.
            double tgo = System.Math.Max(0.5, closing);
            var me = new Orbit(); me.UpdateFromStateVectors(MyPos(), MyVel(), vessel.mainBody, now);
            Vector3d zem = to.getRelativePositionAtUT(now + tgo) - me.getRelativePositionAtUT(now + tgo);
            Vector3d wh = w.normalized;
            zem -= wh * Vector3d.Dot(zem, wh);
            Vector3 a = Vector3.ClampMagnitude((Vector3)(3 * zem / (tgo * tgo)).xzy, divertAccel);
            if (dvDivert >= divertDv) a = Vector3.zero;
            if (a.sqrMagnitude > 0.0025f && !vessel.packed)
            {
                rb.AddForce(a * dt, ForceMode.VelocityChange);
                dvDivert += a.magnitude * dt;
                puffs.Push(a, divertAccel, dt);
            }
            status = $"{r.magnitude / 1000:0.0} km, {tgo:0} s to target";
            return false;
        }

        /// <summary>Contact or a near miss within the next step (relative motion: the target moves by relWorld).</summary>
        bool Check(float dt, Vector3 relWorld)
        {
            Vector3 me = KvPos(), tp = Targets.Position(target);
            Vector3 d = tp - me;
            float span = relWorld.magnitude * dt * 1.5f + 2;
            if (d.magnitude > span + 200) return false;
            Vector3 u = -relWorld;                                   // (its own motion, seen from the target)
            float speed = u.magnitude;
            if (speed < 1) return false;
            Vector3 dir = u / speed;
            // Contact: its path (relative to the target) against the target's colliders.
            bool present = target.loaded && !target.packed;
            if (present)
                foreach (RaycastHit h in Physics.RaycastAll(me - dir * 2, dir, speed * dt * 1.5f + 4, (1 << 0) | (1 << 19) | (1 << 23) | (1 << 26), QueryTriggerInteraction.Ignore))
                {
                    Part p = h.collider != null ? h.collider.GetComponentInParent<Part>() : null;
                    if (p == null || p.vessel != target) continue;
                    Hit(h.point, speed, p);
                    return true;
                }
            // Closest approach this step.
            float tc = Mathf.Clamp(Vector3.Dot(d, dir) / speed, 0, dt * 1.5f);
            float miss = (d - u * tc).magnitude;
            Vector3 at = me + u * tc;
            if (!present && miss < targetRadius) { Hit(at, speed, null); return true; }
            if (miss < proximity && Vector3.Dot(d, dir) / speed < dt * 1.5f) { Frag(at); return true; }
            return false;
        }

        void Hit(Vector3 at, float speed, Part p)
        {
            done = true;
            float tnt = (float)Core.Kinetics.RodTntKg(kvTons, speed, 0);
            Log.Info($"{part.partInfo.title}: hit {target.vesselName}{(p != null ? $" ({p.partInfo.title})" : "")} at {speed:0} m/s: {tnt:0} kg of TNT.");
            if (p != null && speed > 500) p.explode();
            Bda.CreateExplosion(at, Mathf.Max(fragTnt, tnt), blastModelPath, blastSoundPath, source != null ? source.vesselName : vessel.vesselName, part.partInfo.title);
            Finish();
        }

        void Frag(Vector3 at)
        {
            done = true;
            Log.Info($"{part.partInfo.title}: fragmentation charge{(target != null ? $" near {target.vesselName}" : "")}.");
            Bda.CreateExplosion(at, fragTnt, FragModel, blastSoundPath, source != null ? source.vesselName : vessel.vesselName, part.partInfo.title);
            Finish();
        }

        static string FragModel =>
            GameDatabase.Instance.ExistsModel("BDArmoryLite/Models/explosion/explosion") ? "BDArmoryLite/Models/explosion/explosion" : "BDArmory/Models/explosion/explosion";

        void Finish()
        {
            RestoreRanges();
            part.Die();
        }

        // ---- Stages ----

        void DropFairing()
        {
            fairingGone = true;
            Vector3 axis = part.transform.forward, v = part.Rigidbody.velocity;
            foreach (Transform half in part.FindModelTransforms(fairingName))
            {
                if (half == null) continue;
                Vector3 outward = Vector3.ProjectOnPlane(half.position - part.transform.position, axis);
                outward = outward.sqrMagnitude > 1e-4f ? outward.normalized : part.transform.right;
                foreach (Collider c in half.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                var obj = physicalObject.ConvertToPhysicalObject(part, half.gameObject);
                obj.maxDistance = 20000;
                Rigidbody hb = obj.rb;
                hb.useGravity = false; hb.mass = 0.05f; hb.drag = 0; hb.angularDrag = 0;
                hb.velocity = v + outward * 6;
                hb.angularVelocity = Vector3.Cross(axis, outward) * 1.2f;
                half.gameObject.AddComponent<FallingPiece>().Seconds = 20;
            }
            part.ResetModelRenderersCache();
            Log.Info($"{part.partInfo.title}: fairing off.");
        }

        // ---- Heat, range ----

        void KeepCool()
        {
            if (part.temperature > 250) part.temperature = 250;
            if (part.skinTemperature > 250) part.skinTemperature = 250;
            if (part.skinUnexposedTemperature > 250) part.skinUnexposedTemperature = 250;
        }

        void KeepRanges()
        {
            if (Time.time < nextRanges) return;
            nextRanges = Time.time + 2;      // (Physics Range Extender may set them back: re-applied every 2 s)
            float r = rangeKm * 1000;
            Widen(vessel, r);
            if (target != null)
            {
                if (rangedTarget != target) { RestoreRanges(); rangedTarget = target; TakeRanges(target); }
                Widen(target, r);
            }
        }

        static void Widen(Vessel v, float r)
        {
            if (v == null || v.vesselRanges == null) return;
            var s = new VesselRanges.Situation(r, r + 20000, r + 10000, r - 10000);
            VesselRanges vr = v.vesselRanges;
            vr.prelaunch = vr.landed = vr.splashed = vr.flying = vr.subOrbital = vr.orbit = vr.escaping = s;
        }

        void RestoreRanges()
        {
            if (!(rangedTarget is null) && widened.TryGetValue(rangedTarget, out Ranged r) && --r.Users <= 0)
            {
                widened.Remove(rangedTarget);
                if (rangedTarget != null) rangedTarget.vesselRanges = r.Own;
            }
            rangedTarget = null;
        }

        // (several may be after one target: its own ranges are kept by the first and put back by the last)
        sealed class Ranged { public VesselRanges Own; public int Users; }
        static readonly Dictionary<Vessel, Ranged> widened = new Dictionary<Vessel, Ranged>();
        static void TakeRanges(Vessel v)
        {
            if (!widened.TryGetValue(v, out Ranged r)) widened[v] = r = new Ranged { Own = new VesselRanges(v.vesselRanges) };
            r.Users++;
        }

        void OnDestroy() { RestoreRanges(); ModuleFFWRamjet.ForgetMiss(missile); }
    }

    /// <summary>A loose piece (a fairing half) falling under gravity until it's removed.</summary>
    internal sealed class FallingPiece : MonoBehaviour
    {
        public float Seconds = 20;
        Rigidbody rb;
        float until;

        void Start() { until = Time.time + Seconds; rb = GetComponent<Rigidbody>(); }

        void FixedUpdate()
        {
            if (Time.time > until) { Destroy(gameObject); return; }
            if (rb != null) rb.AddForce(FlightGlobals.getGeeForceAtPosition(transform.position), ForceMode.Acceleration);
        }
    }

    /// <summary>
    /// Small thruster puffs: a particle system on each port, blowing along the port's own up (its exhaust: the model's
    /// ports have Blender +Z out of the nozzle, Unity +Y), in the
    /// port's space (so the puffs keep up with the craft as they would in vacuum). <see cref="Push"/> fires the ports
    /// facing away from an acceleration, more the harder it pushes.
    /// </summary>
    internal sealed class ThrusterPuffs
    {
        readonly List<(Transform port, ParticleSystem ps)> ports = new List<(Transform, ParticleSystem)>();
        float[] due;
        static Material mat;

        public void Make(IEnumerable<Transform> transforms)
        {
            if (mat == null) mat = Visuals.AlphaBlended(Visuals.Glow, new Color(0.5f, 0.5f, 0.5f, 0.5f));
            foreach (Transform t in transforms)
            {
                if (t == null) continue;
                var go = new GameObject("FFW thruster puff");
                go.transform.SetParent(t, false);
                go.transform.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);   // (the cone blows along its forward: the port's up)
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.playOnAwake = false; main.loop = true; main.duration = 1;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(4, 8);
                main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.12f);
                main.startColor = new Color(0.95f, 0.96f, 1, 0.6f);
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.maxParticles = 60;
                var em = ps.emission; em.rateOverTime = 0;
                var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 10; shape.radius = 0.01f;
                var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 4));
                var col = ps.colorOverLifetime; col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                          new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.5f, 0.3f), new GradientAlphaKey(0, 1) });
                col.color = g;
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                ps.Play();
                ports.Add((t, ps));
            }
            due = new float[ports.Count];
        }

        /// <summary>The thrusters pushing the craft along a (world, m/s^2; full is <paramref name="max"/>).</summary>
        public void Push(Vector3 a, float max, float dt)
        {
            float mag = a.magnitude;
            if (ports.Count == 0 || mag < 0.05f) return;
            Vector3 dir = a / mag;
            float strength = Mathf.Clamp01(mag / Mathf.Max(0.1f, max) * 2);
            for (int i = 0; i < ports.Count; i++)
            {
                var (port, ps) = ports[i];
                if (port == null || ps == null) continue;
                float w = -Vector3.Dot(port.up, dir);
                if (w < 0.35f) continue;
                due[i] += 40 * w * strength * dt;
                int n = (int)due[i];
                if (n > 0) { ps.Emit(n); due[i] -= n; }
            }
        }
    }
}
