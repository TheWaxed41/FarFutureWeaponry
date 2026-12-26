using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// Orbital Kinetic Rod: a GPS-guided BDArmory bomb (no warhead, no drag) that steers itself. Once released it keeps
    /// pointed along its flight and its small attitude thrusters nudge its path towards the GPS target (up to
    /// <see cref="correctionAccel"/>, <see cref="correctionDv"/> in all). The thrust version's antimatter boosters burn
    /// at release (BDArmory's boost, <see cref="burnSeconds"/>) and are aimed so the rod ends up flying at the target;
    /// their plumes tear up anything within <see cref="plumeLength"/> m behind it (not the craft that fired it).
    /// <para>The burn's delta-v (<see cref="burnDv"/>) is applied by this module itself, step by step, so it doesn't
    /// depend on BDArmory's thrust, fuel mass or timing (the part's own BDArmory thrust is a token one, for the
    /// plume and sound). With no GPS target the boosted rod flies perfectly straight along the way it was pointing
    /// when released: gravity cancelled, sideways speed (relative to the ground) removed.</para>
    /// <para>It hits as a mass of <see cref="virtualTons"/> tonnes would: the blast is the kinetic energy of that mass at
    /// its speed relative to what it hits (12 kt at 10 km/s), found by looking ahead each physics step (at these speeds
    /// it would pass through anything between two steps). Below <see cref="minSpeed"/> there's no blast at all: it
    /// buries itself, a harmless dud. It can't be armed or set off by hand. Destroyed before its boosters are spent, the
    /// thrust version goes up in a small antimatter blast.</para>
    /// </summary>
    public class ModuleFFWRod : PartModule
    {
        [KSPField] public float virtualTons = 1000;
        [KSPField] public float minSpeed = 200;             // m/s relative to what it hits: below this, a dud
        [KSPField] public float correctionAccel = 5;        // m/s^2 from the attitude thrusters
        [KSPField] public float correctionDv = 250;         // m/s of corrections in all
        [KSPField] public float burnSeconds = 0;            // the antimatter boosters (0: none)
        [KSPField] public float burnDv = 0;                 // m/s of delta-v they give in all (0: 3000 m/s per second)
        [KSPField] public float plumeLength = 50;
        [KSPField] public float plumeDamage = 4000;         // per second, to each part in the plume
        [KSPField] public float boosterTnt = 400;           // kg: the antimatter blast if it's destroyed before they're spent
        [KSPField] public string blastModelPath = "FarFutureWeaponry/FX/Hits/rodBlast";
        [KSPField] public string blastSoundPath = "FarFutureWeaponry/Sounds/explode1";
        [KSPField(guiActive = true, guiName = "Rod")] public string status = "";
        [KSPField] public string rcsPortName = "rcsPort";   // the attitude thrusters' ports: white puffs as it corrects
        [KSPField] public bool heatImmune = false;          // no heating at all (re-entry at 15 km/s): its temperatures held down every step
        [KSPField] public string boosterTransformName = "boosterTransform";   // BDArmory's dropped boosters (its boostTransformName)
        [KSPField] public float boosterDrag = 20;           // m/s^2 slowing them once dropped, so they fall behind (they have no drag of their own)
        [KSPField] public float boosterEject = 8;           // m/s pushing each dropped booster out sideways, away from the rod

        PartModule missile;
        FieldInfo gpsField;
        float firedAt = -1, dvLeft, dvBurned, reachPad = 3;
        Vector3 launchDir;
        bool done, quiet;
        Vessel source;
        const int Mask = (1 << 0) | (1 << 15) | (1 << 17) | (1 << 19) | (1 << 23);

        public override void OnStart(StartState state)
        {
            if (!HighLogic.LoadedSceneIsFlight) return;
            Bda.Init(); Vfxr.Init();
            missile = Bda.FindMissile(part);
            gpsField = missile?.GetType().GetField("targetGPSCoords", BindingFlags.Instance | BindingFlags.Public);
            dvLeft = correctionDv;
            if (burnSeconds > 0 && burnDv <= 0) burnDv = 3000 * burnSeconds;
            Bounds b = new Bounds(part.transform.position, Vector3.zero);
            foreach (Renderer r in part.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            reachPad = Mathf.Max(3, b.extents.magnitude + 2);
            part.OnJustAboutToBeDestroyed += Destroyed;
            status = burnSeconds > 0 ? "boosters full" : "ready";
            MakePuffs();
            if (burnSeconds > 0 && boosterDrag > 0 && !string.IsNullOrEmpty(boosterTransformName))
                boosters.AddRange(part.FindModelTransforms(boosterTransformName));
            if (heatImmune) { part.maxTemp = part.skinMaxTemp = 1e7; part.heatConvectiveConstant = 0; }
        }

        public override string GetInfo() =>
            $"<b>Kinetic rod:</b> hits like {virtualTons:0} t: about {Yield(10000) / 1e6:0.#} kt at 10 km/s (it grows with the square of the speed it hits at). " +
            $"Below {minSpeed:0} m/s it buries itself as a dud. No drag; steers towards its GPS target with small thrusters ({correctionDv:0} m/s)." +
            (burnSeconds > 0 ? $" Antimatter boosters burn for {burnSeconds:0} s at release ({burnDv:0} m/s of delta-v); their plumes wreck anything within {plumeLength:0} m behind it. With no GPS target it flies perfectly straight." : "");

        /// <summary>The blast, in kg of TNT, at a speed: the kinetic energy of the virtual mass (4.184 MJ a kg of TNT).</summary>
        public double Yield(double speed) => Core.Kinetics.RodTntKg(virtualTons, speed, 0);

        bool Burning => burnSeconds > 0 && firedAt >= 0 && dvBurned < burnDv - 0.01f;
        bool BoostersLeft => burnSeconds > 0 && dvBurned < burnDv - 0.01f;

        Vector3? Target()
        {
            if (missile == null) return null;
            // Only a real GPS target counts: BDArmory's own target position holds an arbitrary point when there is none.
            if (gpsField != null && gpsField.GetValue(missile) is Vector3d gps && gps != Vector3d.zero && vessel != null)
                return vessel.mainBody.GetWorldSurfacePosition(gps.x, gps.y, gps.z);
            return null;
        }

        readonly List<Transform> boosters = new List<Transform>();

        /// <summary>Its boosters, once BDArmory has dropped them (unparented, each given a rigidbody of its own): pushed out
        /// sideways (<see cref="boosterEject"/>) and slowed by <see cref="boosterDrag"/>, so they fall away from the rod.</summary>
        void Update()
        {
            for (int i = boosters.Count - 1; i >= 0; i--)
            {
                Transform b = boosters[i];
                if (b == null) { boosters.RemoveAt(i); continue; }
                if (b.parent != null) continue;
                Rigidbody brb = b.GetComponent<Rigidbody>();
                if (brb == null) continue;
                // Out to the side, away from the rod's axis, tumbling a little (BDArmory throws them only along their own
                // forward, so they kept pace beside it).
                Vector3 axis = part.transform.forward;
                Vector3 outward = Vector3.ProjectOnPlane(b.position - part.transform.position, axis);
                if (outward.sqrMagnitude > 1e-4f)
                {
                    outward.Normalize();
                    brb.velocity += outward * boosterEject;
                    brb.angularVelocity += Vector3.Cross(axis, outward) * 0.8f;
                }
                b.gameObject.AddComponent<DroppedBoosterDrag>().Decel = boosterDrag;
                boosters.RemoveAt(i);
            }
        }

        void KeepCool()
        {
            // (KSP's heating can't be turned off per part: hold its temperatures down every step instead, under a
            // maximum it could never reach in one step)
            if (part.maxTemp < 1e7) { part.maxTemp = part.skinMaxTemp = 1e7; part.heatConvectiveConstant = 0; }
            const double cool = 250;
            if (part.temperature > cool) part.temperature = cool;
            if (part.skinTemperature > cool) part.skinTemperature = cool;
            if (part.skinUnexposedTemperature > cool) part.skinUnexposedTemperature = cool;
        }

        public void FixedUpdate()
        {
            if (heatImmune && HighLogic.LoadedSceneIsFlight && part != null) KeepCool();
            if (!HighLogic.LoadedSceneIsFlight || done || missile == null || vessel == null || part.Rigidbody == null) return;
            if (firedAt < 0)
            {
                if (!Bda.MissileFired(missile)) return;
                firedAt = Time.time; source = Bda.MissileSource(missile);
                launchDir = part.transform.forward;
                part.crashTolerance = 1e9f;       // (KSP's own crash must not break it first: LookAhead decides what a hit is)
            }
            Rigidbody rb = part.Rigidbody;
            if (vessel.packed) return;        // (on rails: nothing it does would move it)
            float dt = TimeWarp.fixedDeltaTime;
            // (over the ground, as its targets are: rb.velocity leaves out the active craft's own once that's fast)
            Vector3 v = vessel.srf_velocity;
            if (LookAhead(v, rb.velocity, dt)) return;
            Vector3 pos = part.transform.position, g = FlightGlobals.getGeeForceAtPosition(pos);
            Vector3? target = Target();
            Vector3 forward = v.sqrMagnitude > 1 ? v.normalized : part.transform.forward;     // (a BDArmory missile's axis is its +z)
            bool straight = burnSeconds > 0 && target == null;
            if (straight)
            {
                // No target: perfectly straight along the way it was pointing. Gravity cancelled; speed across that line
                // (relative to the ground) removed, so nothing bends it.
                forward = launchDir;
                rb.AddForce(-g, ForceMode.Acceleration);
                Vector3 srf = vessel.srf_velocity;
                rb.velocity -= srf - launchDir * Vector3.Dot(srf, launchDir);
            }
            if (Burning)
            {
                // The boosters push the same delta-v each step whatever BDArmory does: along the launch line with no
                // target, otherwise along the velocity it should have minus the velocity it has, so the burn leaves it
                // flying at the target (dropping under gravity on the way).
                float accel = burnDv / burnSeconds;
                float left = (burnDv - dvBurned) / accel;
                Vector3 dir = forward;
                if (target is Vector3 t)
                {
                    Vector3 to = t - pos;
                    float speed = v.magnitude + (burnDv - dvBurned);
                    float tGo = to.magnitude / Mathf.Max(500, speed);
                    Vector3 aim = (to - 0.5f * g * tGo * tGo).normalized;
                    Vector3 want = aim * speed - v;
                    if (want.sqrMagnitude > 1) dir = want.normalized;
                    forward = dir;
                }
                float step = Mathf.Min(accel * dt, burnDv - dvBurned);
                rb.AddForce(dir * step, ForceMode.VelocityChange);
                dvBurned += step;
                Plume(pos, -dir, dt);
                status = $"burning ({left:0.0} s)";
                if (dvBurned >= burnDv - 0.01f)
                    Log.Info($"{part.partInfo.title}: burn done: {burnDv:0} m/s applied, now {(rb.velocity + (Vector3)Krakensbane.GetFrameVelocity()).magnitude:0} m/s (relative to the planet's centre), {vessel.srf_velocity.magnitude:0} m/s over the surface.");
            }
            else if (target is Vector3 t && dvLeft > 0)
            {
                // Coasting: small sideways nudges to null the predicted miss (constant gravity over the time to go).
                Vector3 to = t - pos;
                float closing = Mathf.Max(50, Vector3.Dot(v, to.normalized));
                float tGo = Mathf.Clamp(to.magnitude / closing, 0.5f, 600);
                Vector3 miss = to - v * tGo - 0.5f * g * tGo * tGo;
                Vector3 a = Vector3.ClampMagnitude(3 * miss / (tGo * tGo), correctionAccel);
                if (a.sqrMagnitude > 0.0001f)
                {
                    rb.AddForce(a, ForceMode.Acceleration);
                    dvLeft -= a.magnitude * dt;
                    Puff(a, dt);
                }
                status = $"{v.magnitude:0} m/s, {to.magnitude / 1000:0.0} km to go";
            }
            else status = $"{v.magnitude:0} m/s";
            // Attitude: held along its flight (or the burn).
            Quaternion want2 = Quaternion.FromToRotation(part.transform.forward, forward) * rb.rotation;
            rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, want2, (Burning ? 720 : 360) * dt));
            rb.angularVelocity = Vector3.zero;
        }

        /// <summary>Will it hit something before the next step? Ground, sea, or a craft: then it hits there.</summary>
        /// <param name="v">its velocity over the ground</param>
        /// <param name="among">and among the loaded craft (what their own rigidbodies' are measured against)</param>
        bool LookAhead(Vector3 v, Vector3 among, float dt)
        {
            Vector3 pos = part.transform.position;
            float reach = v.magnitude * dt * 2 + reachPad;
            if (v.sqrMagnitude < 1) return false;
            Vector3 dir = v.normalized;
            float best = float.MaxValue; RaycastHit? first = null; Part firstPart = null;
            void Look(Vector3 along, float far, bool craft)
            {
                foreach (RaycastHit h in Physics.RaycastAll(pos - along * 1, along, far + 1, Mask, QueryTriggerInteraction.Ignore))
                {
                    Part p = h.collider != null ? h.collider.GetComponentInParent<Part>() : null;
                    if ((p != null) != craft || p != null && (p.vessel == vessel || (p.vessel == source && Time.time - firedAt < 2))) continue;
                    if (h.distance < best) { best = h.distance; first = h; firstPart = p; }
                }
            }
            Look(dir, reach, false);
            if (among.sqrMagnitude >= 1) Look(among.normalized, among.magnitude * dt * 2 + reachPad, true);
            // The ground, from the terrain's own heights: its colliders only exist near the active craft (and are built
            // too late for something this fast), so a rod falling where they aren't went through the surface and was
            // deleted under it: no blast, no dud.
            if (GroundAhead(pos, dir, first.HasValue ? best : reach, out Vector3 ground))
            {
                Impact(ground, dir, (float)vessel.srf_velocity.magnitude, null);
                return true;
            }
            if (first is RaycastHit hit)
            {
                // Speed relative to what it hits: a craft's velocity, or the ground's.
                float speed = firstPart != null ? (among - (firstPart.Rigidbody != null ? firstPart.Rigidbody.velocity : Vector3.zero)).magnitude : (float)vessel.srf_velocity.magnitude;
                if (firstPart != null && speed < minSpeed) return false;      // (a slow bump into a craft: physics has it)
                Impact(hit.point, dir, speed, firstPart);
                return true;
            }
            // The sea has no collider.
            CelestialBody body = vessel.mainBody;
            if (body != null && body.ocean && body.GetAltitude(pos + v * dt * 2) < 0)
            {
                Impact(pos, dir, (float)vessel.srf_velocity.magnitude, null);
                return true;
            }
            return false;
        }

        /// <summary>Height above the terrain (PQS) at a world point; over the sea, above the sea surface (Impact tells
        /// the two apart: no dud in the sea).</summary>
        double AboveGround(CelestialBody body, Vector3 p)
        {
            body.GetLatLonAlt(p, out double lat, out double lon, out double alt);
            double ground = body.TerrainAltitude(lat, lon, true);
            if (body.ocean && ground < 0) ground = 0;
            return alt - ground;
        }

        /// <summary>Does its path cross the terrain within <paramref name="reach"/> m? If so, where (to about a metre).</summary>
        bool GroundAhead(Vector3 pos, Vector3 dir, float reach, out Vector3 at)
        {
            at = pos;
            CelestialBody body = vessel.mainBody;
            if (body == null || body.pqsController == null) return false;
            if (vessel.altitude - reach > body.pqsController.mapMaxHeight + 200) return false;   // (far above the highest peak)
            double h0 = AboveGround(body, pos);
            if (h0 <= 0) { at = pos; return true; }                                                // (already under it)
            int n = Mathf.Clamp(Mathf.CeilToInt(reach / 10), 2, 64);
            float lo = 0;
            for (int i = 1; i <= n; i++)
            {
                float d = reach * i / n;
                if (AboveGround(body, pos + dir * d) > 0) { lo = d; continue; }
                float hi = d;
                for (int k = 0; k < 10 && hi - lo > 0.5f; k++)
                {
                    float mid = (lo + hi) * 0.5f;
                    if (AboveGround(body, pos + dir * mid) > 0) lo = mid; else hi = mid;
                }
                at = pos + dir * hi;
                return true;
            }
            return false;
        }

        void Impact(Vector3 at, Vector3 dir, float speed, Part hit)
        {
            if (done) return;
            done = true;
            string who = source != null ? source.vesselName : vessel.vesselName;
            if (speed < minSpeed)
            {
                Log.Info($"{part.partInfo.title}: hit at {speed:0} m/s, under {minSpeed:0}: a dud.");
                CelestialBody body = vessel.mainBody;
                bool sea = hit == null && body != null && body.ocean && body.GetAltitude(at) < 1;
                if (hit == null && !sea) RodDud.Bury(part, at, dir);
                RemoveQuietly();
                return;
            }
            float tnt = (float)Yield(speed);
            Log.Info($"{part.partInfo.title}: hit {(hit != null ? hit.vessel?.vesselName : "the ground")} at {speed:0} m/s: {tnt / 1000:0.#} t of TNT.");
            Bda.CreateExplosion(at, tnt, blastModelPath, blastSoundPath, who, part.partInfo.title);
            part.Die();
        }

        /// <summary>
        /// A dud goes without a sound: no part-death event (VFX Reconfigured would draw the part breaking up). The rod is a
        /// craft of its own, so its vessel is removed whole; if the player is flying it, they're moved to the craft that
        /// fired it first.
        /// </summary>
        void RemoveQuietly()
        {
            quiet = true;
            Vessel v = vessel;
            if (v != null && v.parts.Count == 1)
            {
                if (v == FlightGlobals.ActiveVessel && source != null && source != v && source.loaded) FlightGlobals.ForceSetActiveVessel(source);
                if (v != FlightGlobals.ActiveVessel) { v.Die(); return; }
            }
            part.Die();
        }

        /// <summary>The boosters' plumes: anything just behind the rod is torn up (and heated).</summary>
        void Plume(Vector3 from, Vector3 back, float dt)
        {
            foreach (Vessel v in FlightGlobals.VesselsLoaded)
            {
                if (v == null || v == vessel || v == source || v.packed) continue;
                if ((v.CoM - from).sqrMagnitude > (plumeLength + 50) * (plumeLength + 50)) continue;
                foreach (Part p in v.parts)
                {
                    if (p == null) continue;
                    Vector3 d = p.transform.position - from;
                    float along = Vector3.Dot(d, back);
                    if (along < 0 || along > plumeLength) continue;
                    float width = 1 + along * 0.15f;                      // (the plume spreads: 1 m wide at the nozzles, 8.5 m at 50 m)
                    if ((d - back * along).sqrMagnitude > width * width) continue;
                    float k = 1 - along / plumeLength;
                    Bda.AddDamage(p, plumeDamage * k * dt);
                    p.AddThermalFlux(800 * k * p.thermalMass);
                }
            }
        }

        void Destroyed()
        {
            if (quiet || FieldManager.SceneChanging || !HighLogic.LoadedSceneIsFlight || !BoostersLeft) return;
            float share = firedAt < 0 ? 1 : Mathf.Clamp01(1 - dvBurned / burnDv);
            Vector3 at = part.transform.position;
            Log.Info($"{part.partInfo.title}: destroyed with its boosters {share * 100:0}% full: antimatter blast.");
            Vfxr.SetLookAt(at, 40, "antimatter", 2);
            Bda.CreateExplosion(at, boosterTnt * Mathf.Max(0.2f, share), "FarFutureWeaponry/FX/Hits/antimatterHit", blastSoundPath,
                                source != null ? source.vesselName : vessel?.vesselName, part.partInfo.title);
        }

        void OnDestroy()
        {
            if (part != null) part.OnJustAboutToBeDestroyed -= Destroyed;
        }

        // ---- The attitude thrusters' puffs ----

        readonly List<(Transform port, ParticleSystem ps)> puffs = new List<(Transform, ParticleSystem)>();
        float[] puffDue;
        static Material puffMat;

        /// <summary>A small particle system on each thruster port, pointing out of it (in the rod's own space, so the puffs
        /// keep up with it as they would in vacuum).</summary>
        void MakePuffs()
        {
            if (puffMat == null) puffMat = Visuals.AlphaBlended(Visuals.Glow, new Color(0.5f, 0.5f, 0.5f, 0.5f));
            foreach (Transform t in part.FindModelTransforms(rcsPortName))
            {
                var go = new GameObject("FFW rcs puff");
                go.transform.SetParent(t, false);
                Vector3 outward = Vector3.ProjectOnPlane(t.position - part.transform.position, part.transform.forward);
                if (outward.sqrMagnitude < 1e-6f) continue;
                go.transform.rotation = Quaternion.LookRotation(outward.normalized, part.transform.forward);
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.playOnAwake = false; main.loop = true; main.duration = 1;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(3, 6);
                main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
                main.startColor = new Color(0.95f, 0.96f, 1, 0.55f);
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.maxParticles = 60;
                var em = ps.emission; em.rateOverTime = 0;
                var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 12; shape.radius = 0.01f;
                var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 3.5f));
                var col = ps.colorOverLifetime; col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                          new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.5f, 0.3f), new GradientAlphaKey(0, 1) });
                col.color = g;
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = puffMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                ps.Play();
                puffs.Add((t, ps));
            }
            puffDue = new float[puffs.Count];
        }

        /// <summary>The thrusters pushing the rod along a: puffs from the ports facing the other way, more the harder they push.</summary>
        void Puff(Vector3 a, float dt)
        {
            float mag = a.magnitude;
            if (puffs.Count == 0 || mag < 0.15f) return;
            Vector3 dir = a / mag;
            float strength = Mathf.Clamp01(2 * mag / Mathf.Max(0.1f, correctionAccel));
            for (int i = 0; i < puffs.Count; i++)
            {
                var (port, ps) = puffs[i];
                if (port == null || ps == null) continue;
                Vector3 outward = Vector3.ProjectOnPlane(port.position - part.transform.position, part.transform.forward).normalized;
                float w = -Vector3.Dot(outward, dir);
                if (w < 0.35f) continue;
                puffDue[i] += 30 * w * strength * dt;
                int n = (int)puffDue[i];
                if (n > 0) { ps.Emit(n); puffDue[i] -= n; }
            }
        }
    }

    /// <summary>A dropped booster slowing down (as drag would, by a set deceleration against its true velocity), so it
    /// falls behind the rod. BDArmory destroys it 5 s after the drop.</summary>
    internal sealed class DroppedBoosterDrag : MonoBehaviour
    {
        public float Decel = 20;
        Rigidbody rb;

        void FixedUpdate()
        {
            if (rb == null) rb = GetComponent<Rigidbody>();
            if (rb == null) return;
            Vector3 v = rb.velocity + (Vector3)Krakensbane.GetFrameVelocity();   // (its velocity in the world, not the floating frame)
            float speed = v.magnitude;
            if (speed < 0.01f) return;
            rb.AddForce(-v / speed * Mathf.Min(Decel * Time.fixedDeltaTime, speed), ForceMode.VelocityChange);
        }
    }

    /// <summary>A rod that came down too slowly: a copy of its model buried a third of its length in the ground, for a while.</summary>
    internal sealed class RodDud : MonoBehaviour
    {
        const float Lifetime = 300;
        float until;
        readonly System.Collections.Generic.List<Material> mats = new System.Collections.Generic.List<Material>();

        public static void Bury(Part part, Vector3 at, Vector3 dir)
        {
            Transform model = part.transform.Find("model");
            CelestialBody body = FlightGlobals.currentMainBody;
            if (model == null || body == null) return;
            GameObject copy = Instantiate(model.gameObject);
            foreach (ParticleSystem ps in copy.GetComponentsInChildren<ParticleSystem>(true)) DestroyImmediate(ps);   // (first: their renderers depend on them)
            foreach (Component c in copy.GetComponentsInChildren<Component>(true))
                if (c != null && !(c is Transform) && !(c is MeshFilter) && !(c is MeshRenderer)) DestroyImmediate(c);
            var dud = copy.AddComponent<RodDud>();
            foreach (MeshRenderer r in copy.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material[] ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++) if (ms[i] != null) { ms[i] = new Material(ms[i]); dud.mats.Add(ms[i]); }
                r.sharedMaterials = ms;
            }
            // Point first, a third of its length into the ground; fixed to the planet from then on.
            Bounds b = new Bounds(part.transform.position, Vector3.zero);
            foreach (Renderer r in part.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            float length = Mathf.Max(1, b.size.magnitude);
            Quaternion turn = Quaternion.FromToRotation(part.transform.forward, dir);
            copy.transform.SetPositionAndRotation(at + dir * length * 0.3f + (turn * (model.position - part.transform.position)), turn * model.rotation);
            copy.transform.SetParent(body.transform, true);
            dud.until = Time.time + Lifetime;
            GameEvents.onGameSceneLoadRequested.Add(dud.Leaving);
        }

        void Leaving(GameScenes s) { if (this != null) Destroy(gameObject); }

        void Update()
        {
            if (Time.time > until || !HighLogic.LoadedSceneIsFlight) Destroy(gameObject);
        }

        void OnDestroy()
        {
            GameEvents.onGameSceneLoadRequested.Remove(Leaving);
            foreach (Material m in mats) if (m != null) Destroy(m);
        }
    }
}
