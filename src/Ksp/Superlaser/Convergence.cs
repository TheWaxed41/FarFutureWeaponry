using System;
using System.Collections.Generic;
using UnityEngine;
using FarFutureWeaponry.Core;
using Random = UnityEngine.Random;

namespace FarFutureWeaponry
{
    /// <summary>
    /// A superlaser's focusing dish: the tributary beams leaving the ship's tributary targeting arrays all aim at its
    /// focus (<see cref="focalPoint"/>, part-local), and there, if every one of them is aligned, they combine into one
    /// beam that fires along the dish's axis (+Y).
    /// </summary>
    public class ModuleFFWDish : PartModule, IFFWActivity
    {
        [KSPField] public Vector3 focalPoint = new Vector3(0, 8, 0);
        // its shape, part-local (scaled), for the tributary beams it would be in the way of: the paraboloid face (focus at
        // focalPoint) out to dishRadius, the rim to rimRadius and rimTop high, its back down to back (hubBack inside hubRadius)
        [KSPField] public float dishRadius = 10, rimRadius = 12, rimTop = 2.2f, back = -0.4f, hubRadius = 3.6f, hubBack = -2.2f;
        [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Focus")] public string focusState = "";
        // The most power its main beam can carry: over it, it heats up (faster the further over: at twice the limit it
        // melts within one shot), and at its maximum temperature it breaks.
        [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Power limit", guiFormat = "N0")] public double maxPower = 5e7;
        [KSPField] public float overheatShare = 0.6f;      // of its max temperature per second, per 100% over the limit
        float lastOverTold = -10;

        /// <summary>Its main beam carries this much power for dt: over its limit, it heats up.</summary>
        public void Carry(double power, float dt)
        {
            if (power <= maxPower || maxPower <= 0) return;
            double over = power / maxPower - 1;
            part.temperature += part.maxTemp * overheatShare * over * dt;
            if (vessel != null && vessel.isActiveVessel && Time.time - lastOverTold > 4)
            {
                lastOverTold = Time.time;
                ScreenMessages.PostScreenMessage($"Dish overheating: {part.temperature / part.maxTemp:P0}", 3, ScreenMessageStyle.UPPER_CENTER);
            }
        }

        public float Activity => HighLogic.LoadedSceneIsFlight ? Convergence.Lit(vessel) : 0;
        public float LastEvent => -1;
        public Vector3 Focus => part.transform.TransformPoint(focalPoint);
        public Vector3 Axis => part.transform.up;

        /// <summary>The line from a to b goes through the dish (its face, rim or back).</summary>
        public bool Blocks(Vector3 a, Vector3 b)
        {
            Transform t = part.transform;
            Vector3 la = t.InverseTransformPoint(a), lb = t.InverseTransformPoint(b);
            float f = Mathf.Max(focalPoint.magnitude, 0.1f), len = Vector3.Distance(la, lb);
            int n = Mathf.Clamp(Mathf.CeilToInt(len / 0.1f), 8, 2000);
            for (int i = 1; i < n; i++)
            {
                Vector3 q = Vector3.Lerp(la, lb, i / (float)n);
                float r = Mathf.Sqrt(q.x * q.x + q.z * q.z);
                if (r > rimRadius) continue;
                float top = r <= dishRadius ? r * r / (4 * f) : rimTop, bottom = r <= hubRadius ? hubBack : back;
                if (q.y < top - 0.02f && q.y > bottom) return true;
            }
            return false;
        }

        // ---- The firing console (every tributary beam is switched on there, and the superlaser fired) ----

        [KSPEvent(guiActive = true, guiName = "Firing console")]
        public void OpenConsole() => SuperlaserConsole.Toggle(vessel);
        [KSPAction("Toggle firing console")] public void ActConsole(KSPActionParam p) => SuperlaserConsole.Toggle(vessel);

        public override string GetInfo() =>
            $"The tributary beams of the ship's tributary targeting arrays meet at its focus, {focalPoint.magnitude:0.#} m in front of it.\n" +
            "If every one is aligned (a Resonance Alignment Lens after its crystal) they combine into one beam along its axis; if not, they explode.\n" +
"An array whose beam would cross the dish can't aim at it.\n" +
            $"Power limit: {maxPower:N0}. Over it, it overheats (at twice the limit it melts within one shot) and breaks.\n" +
            "Its \"Firing console\" button (and action group) opens the superlaser's firing console: switch each tributary beam on there, then fire.";

        void Update()
        {
            if (Time.frameCount % 20 != 0) return;
            List<Part> parts = HighLogic.LoadedSceneIsEditor ? EditorLogic.fetch?.ship?.parts : vessel?.parts;
            if (parts == null) return;
            int n = 0, aim = 0, far = 0, blocked = 0;
            foreach (Part p in ShipIndex.Of(parts).Tributaries)
            {
                if (!Convergence.TributaryArray(p, out _, out _)) continue;
                n++;
                switch (Convergence.Aim(p, Focus, parts, out _, out _))
                {
                    case Convergence.Reach.Ok: aim++; break;
                    case Convergence.Reach.Dish: blocked++; break;
                    default: far++; break;
                }
            }
            focusState = n == 0 ? "no tributary arrays"
                : $"{aim} / {n} arrays aimed" + (far > 0 ? $", {far} too far off" : "") + (blocked > 0 ? $", {blocked} blocked" : "");
        }
    }

    /// <summary>
    /// Where a ship's tributary beams meet, and what happens there. Each generator whose beam leaves a tributary
    /// targeting array aims it at the meeting point (the dish's focus, or with no dish a set distance straight out from
    /// the arrays) and reports it each physics step; here they meet in a glowing sphere, building up for
    /// <see cref="ChargeSeconds"/> (with its sound) before (at a dish, only once the console's fire button is pressed: until
    /// then they meet in a small sphere, on standby):
    ///  - any of them not aligned (no Resonance Alignment Lens after its crystal): at once a huge blast there, and every
    ///    tributary shut down;
    ///  - all aligned but no dish: they scatter into many thinner beams in random directions;
    ///  - all aligned at a dish's focus (or only one, there): one beam with all their power, along the dish's axis, for
    ///    <see cref="ShotSeconds"/>; then it thins away and the sphere shrinks, and then every tributary is shut down;
    ///  - only one, with no dish: it carries on straight.
    /// </summary>
    public class Convergence : MonoBehaviour
    {
        public const float AimDeg = 60;           // how far a tributary array can turn its beam towards the meeting point
        public const float ChargeSeconds = 1.05f; // from the fire button to the main beam firing (the meeting sound's build-up)
        public const float ShotSeconds = 2;       // the main beam fires this long (or until a tributary runs out of charge or overheats)
        const float Grace = 0.25f;                // s a tributary can miss reporting and still count (a hitch, a ship switch)
        const float ScatterRange = 2000;
        const int ScatterMin = 12, ScatterMax = 20;
        const int Mask = (1 << 0) | (1 << 15) | (1 << 17);

        // ---- The meeting point ----

        /// <summary>A part's tributary targeting array: its mouth and the way it faces.</summary>
        public static bool TributaryArray(Part p, out Vector3 mouth, out Vector3 dir)
        {
            mouth = dir = default;
            ModuleFFWBeamPart bp = p != null ? p.FindModuleImplementing<ModuleFFWBeamPart>() : null;
            if (bp == null || bp.Kind != BeamPartKind.TributaryArray) return false;
            dir = p.transform.TransformDirection(bp.boreAxis).normalized;
            mouth = p.transform.TransformPoint(bp.boreCentre) + dir * (0.5f * bp.boreLength);
            return true;
        }

        static List<Part> cachedFor; static int cachedFrame = -1; static float cachedAt = -1;
        static bool cachedOk, cachedDish; static Vector3 cachedPoint, cachedAxis;

        public enum Reach { Ok, NotArray, TooFar, TooClose, Dish }

        /// <summary>
        /// How a tributary array aims at this meeting point: the mouth of its head turned that way, and the way it points;
        /// not Ok (too far off its axis, too close, or its beam would cross a dish): its head at rest.
        /// </summary>
        public static Reach Aim(Part p, Vector3 meet, List<Part> parts, out Vector3 mouth, out Vector3 dir)
        {
            if (!TributaryArray(p, out mouth, out dir)) return Reach.NotArray;
            ModuleFFWTributaryHead h = p.FindModuleImplementing<ModuleFFWTributaryHead>();
            Vector3 pivot = h != null && h.Pivot.HasValue ? h.Pivot.Value : mouth;
            float out_ = h != null ? h.MuzzleDistance : 0;
            Vector3 axis = dir, to = meet - pivot;
            mouth = pivot + axis * out_;
            if (to.magnitude < out_ + 0.5f) return Reach.TooClose;
            if (Vector3.Angle(axis, to) > AimDeg) return Reach.TooFar;
            Vector3 m = pivot + to.normalized * out_;
            ShipIndex ix = ShipIndex.Of(parts);
            if (ix != null)
                foreach (ModuleFFWDish d in ix.Dishes)
                    if (d != null && d.Blocks(m, meet)) return Reach.Dish;
            mouth = m; dir = to.normalized;
            return Reach.Ok;
        }

        /// <summary>Where these parts' tributary beams meet: a dish's focus, or the arrays' meeting distance straight out
        /// from between them.</summary>
        public static bool Point(List<Part> parts, out Vector3 point, out Vector3 axis, out bool dish)
        {
            if (parts == cachedFor && Time.frameCount == cachedFrame && Time.time == cachedAt)     // (Time.time: a physics step's own, in one: a frame can have several)
                { point = cachedPoint; axis = cachedAxis; dish = cachedDish; return cachedOk; }
            point = axis = default; dish = false;
            bool ok = false;
            ShipIndex ix = ShipIndex.Of(parts);
            if (ix != null)
            {
                foreach (ModuleFFWDish d in ix.Dishes)
                {
                    if (d == null) continue;
                    point = d.Focus; axis = d.Axis; dish = ok = true;
                    break;
                }
                if (!ok)
                {
                    Vector3 centre = Vector3.zero, way = Vector3.zero; float dist = 0; int n = 0;
                    foreach (Part p in ix.Tributaries)
                    {
                        if (!TributaryArray(p, out Vector3 m, out Vector3 dd)) continue;
                        ModuleFFWTributaryHead h = p.FindModuleImplementing<ModuleFFWTributaryHead>();
                        centre += m; way += dd; dist += h != null ? h.meetDistance : 30; n++;
                    }
                    if (n > 0 && way.magnitude > 1e-3f) { point = centre / n + way.normalized * (dist / n); axis = way.normalized; ok = true; }
                }
            }
            cachedFor = parts; cachedFrame = Time.frameCount; cachedAt = Time.time; cachedOk = ok; cachedPoint = point; cachedAxis = axis; cachedDish = dish;
            return ok;
        }

        // ---- What the generators bring ----

        sealed class Rep { public ModuleFFWBeamGenerator Gen; public Vector3 From, Dir; public double Power; public bool Aligned; public BeamLook Look; public float At; public bool Last; }      // (Last: shut off, the last of it still coming in)

        sealed class Shot
        {
            public Vector3 Dir; public float Until, NextBlast; public Strip Inner, Outer;
            public Vector3 A, B; public bool On; public float Width; public Color Colour; public BeamLook Look; public Strip Flame;
            public Strip Far;                    // past the near scene: drawn in scaled space (the planets' view)
            public Vector3 B0;                          // where it reached as it shut off (it pulls back from there)
            public float BodyAt = -10; public CelestialBody Body; public double BodyDist; public Vector3d BodyPoint;
            public CelestialBody Told;                  // the body it last said it could destroy
        }

        sealed class Meet
        {
            public readonly Dictionary<object, Rep> Reps = new Dictionary<object, Rep>();
            public readonly List<Shot> Shots = new List<Shot>();
            public float LitAt = -10, Since = -1;      // Since: when they started meeting (-1: not meeting)
            public bool Blown;                          // they exploded (until they stop arriving)
            public bool Fired;                          // the main beam has fired (its sound and impact frames played)
            public bool FireAsked;                      // the console's fire button: charge up and fire
            public float Charge;                        // s into the build-up: following its sound as it's heard (real time), so the
                                                        // beam fires as the sound ends however slowly the game runs
            public float FiredAt = -1, EndAt = -1;      // the main beam fired; its shot is over (thinning away, then the tributaries shut down)
            public bool Done;                           // the shot is over and its tributaries shut down: nothing more until they've stopped
            public int Beams; public Superlaser.MeetOutcome Now = Superlaser.MeetOutcome.None;   // the last physics step's
            public float SmallRadius, DoneAt; public float CollapseAt = -1, CollapseRadius; // shut off: its beam pulls back into the meeting point, then the sphere shrinks away
            public Superlaser.MeetOutcome Last = Superlaser.MeetOutcome.None;
            public BeamLook Look = BeamLook.Plain(Color.white);
            public Transform Ship; public Vector3 ShipAt; public Quaternion ShipTurn;      // the part it keeps to, and where that was (Carry)
            public Vector3 At; public float Radius; public Color Colour; public bool Show;
            public GameObject Ball, Core; public Material BallMat, CoreMat; public SuperlaserVoice Sound, FireSound, Roar; public float RoarLevel, RoarAt = -10;
        }

        static Convergence instance;
        readonly Dictionary<Vessel, Meet> meets = new Dictionary<Vessel, Meet>();
        Material mat;

        /// <summary>A generator's beam has got from a tributary array to the meeting point this physics step.</summary>
        public static void Report(Vessel v, object key, ModuleFFWBeamGenerator gen, Vector3 from, Vector3 dir, double power, bool aligned, BeamLook look, bool last = false)
        {
            if (v == null || !HighLogic.LoadedSceneIsFlight) return;
            if (instance == null)
            {
                instance = new GameObject("FFW superlaser convergence").AddComponent<Convergence>();
                GameEvents.onGameSceneLoadRequested.Add(instance.OnScene);       // (KSP takes no static method)
            }
            if (!instance.meets.TryGetValue(v, out Meet m)) instance.meets[v] = m = new Meet();
            if (!m.Reps.TryGetValue(key, out Rep r)) m.Reps[key] = r = new Rep();
            r.Gen = gen; r.From = from; r.Dir = dir; r.Power = power; r.Aligned = aligned; r.Look = look; r.At = Time.fixedTime; r.Last = last;
        }

        /// <summary>1 while the ship's tributaries are meeting (its dish glows), else 0.</summary>
        public static float Lit(Vessel v) => instance != null && v != null && instance.meets.TryGetValue(v, out Meet m) && Time.time - m.LitAt < 0.3f ? 1 : 0;

        void OnScene(GameScenes s)
        {
            GameEvents.onGameSceneLoadRequested.Remove(OnScene);
            Destroy(gameObject);
            if (instance == this) instance = null;
        }

        static readonly Guard stepsGuard = new Guard("superlaser: where the beams meet");
        void FixedUpdate() { if (stepsGuard.On) try { Steps(); stepsGuard.Ok(); } catch (Exception e) { stepsGuard.Failed(e); } }

        void Steps()
        {
            float dt = TimeWarp.fixedDeltaTime;
            var gone = new List<Vessel>();
            foreach (var kv in meets)
            {
                Vessel v = kv.Key; Meet m = kv.Value;
                if (v == null || v.state == Vessel.State.DEAD) { Hide(m); gone.Add(v); continue; }
                var live = new List<Rep>();
                // (one that missed a step or two is still there: a hitch, or switching ships, used to start it all over)
                foreach (Rep r in m.Reps.Values) if (r.Gen != null && Time.fixedTime - r.At <= Mathf.Max(dt * 1.5f, Grace)) live.Add(r);
                m.Beams = live.Count;
                if (live.Count == 0 || !Point(v.parts, out Vector3 at, out Vector3 axis, out bool dish))
                {
                    m.Now = Superlaser.MeetOutcome.None; m.Done = false; m.FireAsked = false;
                    if (m.EndAt >= 0) { Ended(m); continue; }
                    Off(m); continue;
                }
                Keep(m, v);
                double total = 0; bool aligned = true; var mix = new BeamLook.Mix();
                foreach (Rep r in live) { total += r.Power; aligned &= r.Aligned; mix.Add(r.Look, r.Power); }
                BeamLook look = m.Look = mix.Any ? mix.Of() : live[0].Look; Color c = look.Colour; c.a = 1;
                ModuleFFWBeamGenerator g = live[0].Gen;
                Superlaser.MeetOutcome o = Superlaser.Meet(live.Count, aligned, dish);
                if (dish && live.Count == 1) o = Superlaser.MeetOutcome.Combine;     // (one tributary at a dish is a superlaser too)
                m.Now = o;
                m.LitAt = Time.time;
                if (m.Blown) { Shots(m, 0, false); continue; }
                if (o == Superlaser.MeetOutcome.Combine) { Combined(v, m, live, at, axis, total, look, g, dt); continue; }
                m.CollapseAt = -1;
                if (m.Since < 0)
                {
                    m.Since = Time.time;
                    PlayMeet(m, at);
                }
                // the glowing sphere where they meet: growing as it builds up, then pulsing
                float t = Time.time - m.Since, full = Mathf.Max(Full(total), Cover(live) * 1.9f);
                m.At = at; m.Colour = c; m.Show = true;
                m.Radius = full * (t < ChargeSeconds ? Mathf.SmoothStep(0.05f, 1, t / ChargeSeconds) * (1 + 0.08f * Mathf.Sin(t * 30)) : 0.85f + 0.1f * Mathf.Sin(Time.time * 23));
                if (o == Superlaser.MeetOutcome.Explode) { Blow(v, m, live, at, total, c); continue; }
                if (t < ChargeSeconds) { Shots(m, 0, false); continue; }
                if (o != m.Last)
                {
                    m.Last = o;
                    if (v.isActiveVessel && o == Superlaser.MeetOutcome.Scatter) ScreenMessages.PostScreenMessage("No focusing dish", 5, ScreenMessageStyle.UPPER_CENTER);
                }
                switch (o)
                {
                    case Superlaser.MeetOutcome.None:
                        // one beam: on straight, past the meeting point
                        Shots(m, 1, false);
                        Fire(v, m.Shots[0], g, at, live[0].Dir, total, c, g.range, true, dt);
                        break;
                    case Superlaser.MeetOutcome.Scatter:
                        Shots(m, Random.Range(ScatterMin, ScatterMax + 1), true);
                        foreach (Shot s in m.Shots)
                        {
                            if (Time.time >= s.Until) { s.Dir = Random.onUnitSphere; s.Until = Time.time + Random.Range(0.3f, 0.8f); }
                            Fire(v, s, g, at, s.Dir, total / m.Shots.Count, c, ScatterRange, false, dt);
                        }
                        break;
                }
            }
            foreach (Vessel v in gone) meets.Remove(v);
        }

        float Full(double total) => Mathf.Clamp(0.6f + Mathf.Pow((float)total, 1 / 3f) * 0.03f, 1, 5);
        // How far out the widest burning tributary's flames show (0: none burn).
        static float Cover(List<Rep> live)
        {
            float most = 0;
            foreach (Rep r in live)
                if (BeamFire.Shows(r.Look))
                    most = Mathf.Max(most, Mathf.Min(Mathf.Clamp((float)r.Power * r.Gen.widthPerPower, 0.3f, r.Gen.maxWidth) * r.Look.Width * BeamFire.Wider, BeamFire.Tributary) * 0.36f);
            return most;
        }
        const float Standby = 0.3f;     // the sphere's size on standby, of its full size
        float Small(List<Rep> live, double total) { float cover = Cover(live), full = Mathf.Max(Full(total), cover * 1.9f); return full * Mathf.Max(Standby, cover * 1.25f / full); }

        // Combining at a dish: a small sphere on standby until the console's fire button; then it builds up, the main
        // beam fires for ShotSeconds, it thins away as the sphere shrinks, and only then are the tributaries shut down.
        void Combined(Vessel v, Meet m, List<Rep> live, Vector3 at, Vector3 axis, double total, BeamLook look, ModuleFFWBeamGenerator g, float dt)
        {
            Color c = look.Colour; c.a = 1;
            m.CollapseAt = -1;
            // (one switched on again while the rest of them are still coming in)
            if (m.Done && Time.time - m.DoneAt > 0.3f && live.Exists(r => !r.Last && r.At > m.DoneAt + 0.2f)) m.Done = false;
            if (m.Done)
            {
                // (shut down: small again, till the last of the tributaries has come in)
                m.At = at; m.Colour = c; m.Show = true; m.FireAsked = false; Shots(m, 0, false);
                m.Radius = Small(live, total) * (1 + 0.06f * Mathf.Sin(Time.time * 9));
                return;
            }
            if (m.Since < 0 && live.TrueForAll(r => r.Last)) m.FireAsked = false;      // (all being shut off: too late)
            if (m.EndAt >= 0)
            {
                // the shot is over: the beam thins and the sphere shrinks (Update), then every tributary is shut down
                if (Time.time - m.EndAt >= CollapseAll) Ended(m);
                return;
            }
            // (wide enough to hide where burning tributaries run into it, on standby too)
            m.SmallRadius = Small(live, total);
            float cover = Cover(live), full = Mathf.Max(Full(total), cover * 1.9f), standby = Mathf.Max(Standby, cover * 1.25f / full);
            m.At = at; m.Colour = c; m.Show = true;
            if (m.Last != Superlaser.MeetOutcome.Combine)
            {
                m.Last = Superlaser.MeetOutcome.Combine;
            }
            if (m.Since < 0)
            {
                // on standby: small, gently pulsing
                m.Radius = full * standby * (1 + 0.06f * Mathf.Sin(Time.time * 9));
                Shots(m, 0, false);
                if (!m.FireAsked) return;
                m.FireAsked = false; m.Since = Time.time; m.Charge = 0;
                PlayMeet(m, at);
            }
            float t = ChargeAt(m);
            m.Radius = full * (t < ChargeSeconds ? Mathf.Lerp(standby, 1, Mathf.SmoothStep(0, 1, t / ChargeSeconds)) * (1 + 0.08f * Mathf.Sin(t * 30)) : 0.85f + 0.1f * Mathf.Sin(Time.time * 23));
            if (t < ChargeSeconds) { Shots(m, 0, false); return; }
            float width = Mathf.Clamp((float)total * g.widthPerPower, 0.4f, g.maxWidth * 2);
            if (!m.Fired)
            {
                // the main beam fires: the bang, and the impact frames
                m.Fired = true; m.FiredAt = Time.time;
                if (!ScreenFx.Shows(v)) PlayFire(m);     // (with the impact frames, they play its sounds in step with them)
                AirFx.Fired(at, axis, (float)Superlaser.MainRange, width, total);
                var gens = new List<ModuleFFWBeamGenerator>();
                foreach (Rep r in live) if (r.Gen != null && !gens.Contains(r.Gen)) gens.Add(r.Gen);
                ScreenFx.Impact(v, () => BeamRenderers(m, gens), at, axis, width, total, fringe: look.Fringe, shake: Mathf.Lerp(1, look.Shake, 0.5f));
            }
            m.RoarAt = Time.time;
            Shots(m, 1, false);
            Fire(v, m.Shots[0], g, at, axis, total, c, (float)Superlaser.MainRange, true, dt, true);
            // the dish carries it: over its limit it heats up
            foreach (ModuleFFWDish d in ShipIndex.Of(v).Dishes) if (d != null) { d.Carry(total, dt); break; }
            if (Time.time - m.FiredAt >= ShotSeconds) End(m);
        }

        // How far into the build-up it is: where its sound has got to (it's heard in real time; the game's clock runs slow
        // when the frame rate drops, and the sound used to end well before the beam fired). With no sound (or once it has
        // played out), the game's clock; never going back.
        float ChargeAt(Meet m)
        {
            float heard = m.Sound != null ? m.Sound.Elapsed : -1, game = Time.time - m.Since;
            float len = m.Sound != null ? m.Sound.Length : 0;
            if (heard >= 0 && len > 0) m.Charge = Mathf.Max(m.Charge, heard / len * ChargeSeconds);     // (playing; 0 while it's scheduled to start)
            else if (len > 0 && game > 0.2f) m.Charge = ChargeSeconds;                                // (played out: done)
            else m.Charge = Mathf.Max(m.Charge, game);                                                // (no sound)
            if (game > ChargeSeconds * 6) m.Charge = ChargeSeconds;                                     // (never stuck)
            return m.Charge;
        }

        // The shot ends: the beam starts thinning away and the sphere shrinking.
        void End(Meet m)
        {
            if (m.EndAt >= 0) return;
            m.EndAt = Time.time; m.CollapseRadius = m.Radius;
            if (!m.Fired) m.Sound?.Stop();
        }

        // ... and once they've gone, every tributary shuts down (from their generators on: Off, once the last of them is in).
        const float Recent = 2;      // s: longer since its beam was here, and it may be another ship's by now (undocked)
        void Ended(Meet m)
        {
            var stopped = new HashSet<ModuleFFWBeamGenerator>();
            foreach (Rep r in m.Reps.Values) if (r.Gen != null && Time.fixedTime - r.At < Recent && stopped.Add(r.Gen)) r.Gen.Shutdown("");
            foreach (Shot s in m.Shots) Kill(s);
            m.Shots.Clear();
            m.EndAt = -1; m.Since = -1; m.Fired = false; m.FiredAt = -1; m.FireAsked = false;
            m.Last = Superlaser.MeetOutcome.None; m.Done = true; m.DoneAt = Time.time;
        }

        /// <summary>What a ship's superlaser is doing, for its firing console.</summary>
        public enum Phase { Off, Standby, Charging, Firing, Ending, Exploded, Scattering, Straight }

        public static Phase State(Vessel v, out int beams, out float left)
        {
            beams = 0; left = 0;
            if (instance == null || v == null || !instance.meets.TryGetValue(v, out Meet m)) return Phase.Off;
            beams = Time.time - m.LitAt < Grace ? m.Beams : 0;
            if (m.Blown) return Phase.Exploded;
            if (m.EndAt >= 0) return Phase.Ending;
            if (beams == 0 || m.Done) return Phase.Off;
            switch (m.Now)
            {
                case Superlaser.MeetOutcome.Combine:
                    if (m.Since < 0) return m.FireAsked ? Phase.Charging : Phase.Standby;
                    if (!m.Fired) { left = ChargeSeconds - m.Charge; return Phase.Charging; }
                    left = Mathf.Max(0, ShotSeconds - (Time.time - m.FiredAt));
                    return Phase.Firing;
                case Superlaser.MeetOutcome.Scatter: return Phase.Scattering;
                case Superlaser.MeetOutcome.Explode: return Phase.Exploded;
                default: return Phase.Straight;
            }
        }

        /// <summary>The fire button: the sphere on standby builds up and the main beam fires. False if it isn't on standby.</summary>
        public static bool AskFire(Vessel v)
        {
            if (instance == null || v == null || !instance.meets.TryGetValue(v, out Meet m)) return false;
            if (m.Now != Superlaser.MeetOutcome.Combine || m.Since >= 0 || m.EndAt >= 0 || m.Done || m.Blown || Time.time - m.LitAt > Grace) return false;
            m.FireAsked = true;
            return true;
        }

        /// <summary>The ship's tributaries meet on standby (they draw a little: see ModuleFFWBeamGenerator.StandbyLoad).</summary>
        public static bool OnStandby(Vessel v) =>
            instance != null && v != null && instance.meets.TryGetValue(v, out Meet m) && m.Now == Superlaser.MeetOutcome.Combine
            && m.Since < 0 && !m.FireAsked && m.EndAt < 0 && !m.Done && Time.time - m.LitAt < Grace;

        /// <summary>
        /// A tributary can't go on (out of charge, overheated): if the superlaser is building up or firing, its shot ends
        /// the proper way (the beam thins away and the sphere shrinks first, then every tributary shuts down) and this
        /// returns true; the tributary keeps its beam there till then, drawing nothing.
        /// </summary>
        public static bool EndShot(Vessel v)
        {
            if (instance == null || v == null || !instance.meets.TryGetValue(v, out Meet m)) return false;
            if (m.EndAt >= 0) return true;
            if (m.Now != Superlaser.MeetOutcome.Combine || m.Since < 0 || m.Done || Time.time - m.LitAt > Grace) return false;
            instance.End(m);
            return true;
        }

        // Unaligned: one huge blast where they meet, and every tributary shut down at once.
        void Blow(Vessel v, Meet m, List<Rep> live, Vector3 at, double total, Color c)
        {
            m.Blown = true; m.Show = false;
            Shots(m, 0, false);
            m.Sound?.Stop();
            // (10 t of TNT per unit of their power: megatons; Blasts caps its damage radius, and draws it at full size)
            Log.Info($"superlaser: unaligned tributaries met on {v.vesselName}: {total:N0} power, a {total * Blasts.UnalignedTntPerPower / 1e9:N2} Mt blast");
            Point(v.parts, out _, out Vector3 axis, out _);
            Blasts.Unaligned(v, at, axis, total);
            Visuals.Sparkle(at, 120, c, 6, 90);
            var stopped = new HashSet<ModuleFFWBeamGenerator>();
            foreach (Rep r in m.Reps.Values) if (r.Gen != null && Time.fixedTime - r.At < Recent && stopped.Add(r.Gen)) r.Gen.Shutdown("");
            if (v.isActiveVessel)
                ScreenMessages.PostScreenMessage("Tributaries not aligned", 6, ScreenMessageStyle.UPPER_CENTER);
        }

        void PlayMeet(Meet m, Vector3 at)
        {
            // (half heard as if at the camera: loud however far away it's watched from)
            if (m.Sound == null) m.Sound = new SuperlaserVoice("FFW superlaser meeting sound", null, 0.5f);
            m.Sound.Position = at;
            m.Sound.Play("superlaserMeet");
        }

        // The main beam firing, with no impact frames to play its bang (another ship's): the bang, heard at the camera.
        void PlayFire(Meet m)
        {
            if (m.FireSound == null) m.FireSound = new SuperlaserVoice("FFW superlaser fire sound");
            m.FireSound.Play("superlaserFire");
        }

        // The main beam's roar while it's on: in at once with the bang, out over the collapse.
        void Roar(Meet m, Vector3 at, bool on)
        {
            if (on && m.Roar == null) m.Roar = new SuperlaserVoice("FFW superlaser main beam", null, 0.6f, 800, 60000);
            if (m.Roar == null) return;
            m.Roar.Position = at;
            if (on && !m.Roar.Playing) { m.Roar.Play("superlaserMainLoop", true); m.RoarLevel = 1; }
            m.RoarLevel = on ? 1 : Mathf.MoveTowards(m.RoarLevel, 0, Time.deltaTime / CollapseAll);
            m.Roar.Fade = m.RoarLevel;
            if (m.RoarLevel <= 0 && m.Roar.Playing) m.Roar.Stop();
        }

        // What draws the ship's beams: the meeting glow, the main beam and every tributary feeding it (for the impact frames).
        static IEnumerable<Renderer> BeamRenderers(Meet m, List<ModuleFFWBeamGenerator> gens)
        {
            if (m.Ball != null) foreach (Renderer r in m.Ball.GetComponentsInChildren<Renderer>()) yield return r;
            if (m.Core != null) foreach (Renderer r in m.Core.GetComponentsInChildren<Renderer>()) yield return r;
            foreach (Shot s in m.Shots) { if (s.Inner != null) yield return s.Inner.Look; if (s.Outer != null) yield return s.Outer.Look; }
            foreach (ModuleFFWBeamGenerator g in gens) if (g != null) foreach (Renderer r in g.BeamRenderers()) yield return r;
        }

        /// <summary>The first planet or moon (or star) on the line from <paramref name="from"/> along <paramref name="dir"/>
        /// within <paramref name="max"/> m, and where it meets its surface (terrain and sea), or null.</summary>
        public static CelestialBody BodyAlong(Vector3d from, Vector3d dir, double max, out double dist, out Vector3d point)
        {
            dist = double.MaxValue; point = from; CelestialBody best = null;
            if (FlightGlobals.Bodies == null) return null;
            dir = dir.normalized;
            foreach (CelestialBody b in FlightGlobals.Bodies)
            {
                if (b == null || PlanetKill.IsGone(b)) continue;     // (nothing left of it to hit)
                double top = Math.Max(b.Radius + (b.pqsController != null ? Math.Max(0, b.pqsController.mapMaxHeight) : 0), Core.ChunkPlan.Top(b.bodyName, b.Radius)) + 10;
                // the line's way through the sphere the body's highest ground reaches
                Vector3d oc = from - b.position;
                double bb = Vector3d.Dot(oc, dir), cc = oc.sqrMagnitude - top * top, disc = bb * bb - cc;
                if (disc < 0) continue;
                double root = Math.Sqrt(disc), t0 = Math.Max(0, -bb - root), t1 = -bb + root;
                if (t1 < 0 || t0 >= dist || t0 > max) continue;
                if (Surface(b, from, dir, t0, Math.Min(t1, Math.Min(max, dist)), out double t))
                {
                    dist = t; point = from + dir * t; best = b;
                }
            }
            return best;
        }

        // Where between t0 and t1 the line first goes under the body's surface: stepped along, then halved down to a metre.
        static bool Surface(CelestialBody b, Vector3d from, Vector3d dir, double t0, double t1, out double t)
        {
            t = t1;
            if (t1 <= t0) return false;
            int steps = 400;
            double step = (t1 - t0) / steps, prev = t0;
            if (Below(b, from + dir * t0) < 0) { t = t0; return true; }
            for (int i = 1; i <= steps; i++)
            {
                double at = t0 + step * i;
                if (Below(b, from + dir * at) < 0)
                {
                    double lo = prev, hi = at;
                    for (int k = 0; k < 40 && hi - lo > 1; k++) { double mid = (lo + hi) / 2; if (Below(b, from + dir * mid) < 0) hi = mid; else lo = mid; }
                    t = hi; return true;
                }
                prev = at;
            }
            return false;
        }

        // How far a point is above the body's surface (its ground, or the sea over it); under 0, inside it.
        static double Below(CelestialBody b, Vector3d p)
        {
            double r = (p - b.position).magnitude;
            if (b.pqsController == null) return r - b.Radius;
            double h = b.TerrainAltitude(b.GetLatitude(p), b.GetLongitude(p), true);
            if (b.ocean && h < 0) h = 0;
            return r - (b.Radius + h);
        }

        // Keeps this many shots (new ones scattered at random; once scattering, the count stays until it stops).
        void Shots(Meet m, int n, bool scatter)
        {
            if (scatter && m.Shots.Count >= ScatterMin) return;
            while (m.Shots.Count > n) { Shot s = m.Shots[m.Shots.Count - 1]; Kill(s); m.Shots.RemoveAt(m.Shots.Count - 1); }
            while (m.Shots.Count < n) m.Shots.Add(new Shot { Dir = Random.onUnitSphere, Until = Time.time + Random.Range(0.3f, 0.8f), NextBlast = Time.time + Random.Range(0, 1f) });
        }

        // One beam out of the meeting point: what it hits burns, blasts and scorches the ground.
        void Fire(Vessel v, Shot s, ModuleFFWBeamGenerator g, Vector3 from, Vector3 dir, double power, Color c, float range, bool full, float dt, bool main = false)
        {
            dir = dir.normalized;
            s.A = from; s.B = from + dir * range; s.On = true; s.Colour = c; s.Look = instance != null && v != null && instance.meets.TryGetValue(v, out Meet by) ? by.Look : BeamLook.Plain(c);
            s.Width = Mathf.Clamp((float)power * g.widthPerPower, full ? 0.4f : 0.12f, full ? g.maxWidth * 2 : 0.8f) * s.Look.Width;
            double reach = range;
            if (main)
            {
                // the main beam: out to MainRange, and on to whatever planet or moon is in its way if it has the power to
                // destroy it (worked out against the bodies themselves, as they're far past the loaded scene)
                if (Time.time - s.BodyAt > 0.25f)
                {
                    s.BodyAt = Time.time;
                    s.Body = BodyAlong(from, dir, double.MaxValue, out s.BodyDist, out s.BodyPoint);
                }
                if (s.Body != null)
                {
                    double need = Superlaser.PowerToDestroy(s.Body.Mass);
                    if (power >= need && PlanetKill.CanDestroy(s.Body, out _))
                    {
                        reach = s.BodyDist;
                        if (s.Told != s.Body)
                        {
                            s.Told = s.Body;
                            Log.Info($"superlaser: {v.vesselName}'s beam ({power:N0} power) can destroy {s.Body.bodyName} (needs {need:N0})");
                        }
                        PlanetKill.Hit(s.Body, s.BodyPoint, v);     // (it glows where it's struck, then explodes)
                        reach += GasGiant.Deep(s.Body);             // (Jool: on down the hole it bores)
                    }
                    else
                    {
                        // one it can't destroy (too little power, or Kerbin or the Sun): it reaches it all the same, and
                        // blows a crater in its surface (100 t of TNT per unit of power)
                        reach = s.BodyDist;
                        Blasts.SurfaceHit(s.Body, s.BodyPoint, v, power);
                    }
                }
                s.B = (Vector3)(from + (Vector3d)dir * reach);
            }
            float rayReach = (float)Math.Min(reach, 2e6);
            RaycastHit[] hits = Physics.RaycastAll(from, dir, rayReach, Mask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; RaycastHit hit = default; bool any = false;
            foreach (RaycastHit h in hits)
            {
                // (the combined beam and a lone tributary go out past the ship; scattered beams can hit it)
                Part hp = h.collider != null ? h.collider.GetComponentInParent<Part>() : null;
                if (full && hp != null && hp.vessel == v) continue;
                if (h.distance < best) { best = h.distance; hit = h; any = true; }
            }
            if (!any)
            {
                if (main) AirFx.Beam(s, s.A, s.B, power);   // (the clouds part along it)
                // nothing loaded in the way: a body's surface out of the loaded scene gets blasts only near enough to matter
                if (main && s.Body != null && reach >= s.BodyDist - 1 && s.BodyDist < 100000 && Time.time >= s.NextBlast)
                {
                    s.NextBlast = Time.time + g.impactSeconds * Random.Range(0.8f, 1.2f);
                    Vector3 p = s.B, n = (p - s.Body.position).normalized;
                    if (!Bda.CreateExplosion(p + n * 0.3f, Mathf.Max(0.1f, (float)power * g.impactTntPerPower), "FarFutureWeaponry/FX/Hits/droneBlast", "FarFutureWeaponry/Sounds/superlaserImpact", v.vesselName, "superlaser"))
                        Visuals.Sparkle(p, 20, c, 1, 25);
                }
                return;
            }
            s.B = hit.point;
            Part target = hit.collider.GetComponentInParent<Part>();
            if (target != null)
            {
                Bda.AddDamage(target, (float)(power * g.damagePerPower * dt));
                target.temperature += target.maxTemp * dt / Mathf.Max(g.burnSeconds * 3, 0.1f);
            }
            if (Time.time >= s.NextBlast)
            {
                s.NextBlast = Time.time + (full ? g.impactSeconds : 1) * Random.Range(0.8f, 1.2f);
                float tnt = Mathf.Max(0.1f, (float)power * g.impactTntPerPower);
                if (!Bda.CreateExplosion(hit.point + hit.normal * 0.3f, tnt, "FarFutureWeaponry/FX/Hits/droneBlast", "FarFutureWeaponry/Sounds/superlaserImpact", v.vesselName, "superlaser"))
                    Visuals.Sparkle(hit.point, 20, c, 1, 25);
            }
            if (target == null)
                Scorches.Burn(s, hit.point, hit.normal, Mathf.Clamp(Mathf.Sqrt((float)power) * g.scorchPerRootPower, 0.8f, 15), c, FlightGlobals.currentMainBody);
            if (Random.value < 0.4f) Visuals.Sparkle(hit.point, 3, c, 0.5f, 15);
            if (main) AirFx.Beam(s, s.A, s.B, power);
        }

        public const float CollapseBeam = 0.45f, CollapseAll = 0.9f;  // s: the beam thinned away by the first, the sphere gone by the second

        void Off(Meet m)
        {
            // (shutting off: the beam pulls back into the meeting point and the sphere shrinks away first)
            if (m.CollapseAt < 0 && !m.Blown && m.Show)
            {
                m.CollapseAt = Time.time; m.CollapseRadius = m.Radius;
                foreach (Shot s in m.Shots) s.B0 = s.B;
                if (!m.Fired) m.Sound?.Stop();   // (cut off before it fired)
                m.Since = -1; m.Fired = false; m.Last = Superlaser.MeetOutcome.None;
                return;
            }
            if (m.CollapseAt >= 0 && Time.time - m.CollapseAt < CollapseAll) return;
            m.CollapseAt = -1;
            m.Last = Superlaser.MeetOutcome.None;
            m.Since = -1; m.Blown = false; m.Show = false;
            m.Fired = false;      // (the meeting sound plays out: it ends on the boom's tail)
            foreach (Shot s in m.Shots) Kill(s);
            m.Shots.Clear();
        }

        void Hide(Meet m)
        {
            foreach (Shot s in m.Shots) Kill(s);
            m.Shots.Clear();
            if (m.Ball != null) Destroy(m.Ball);
            if (m.Core != null) Destroy(m.Core);
            if (m.BallMat != null) Destroy(m.BallMat);
            if (m.CoreMat != null) Destroy(m.CoreMat);
            m.Sound?.Destroy(); m.FireSound?.Destroy(); m.Roar?.Destroy();
        }

        // The glowing sphere where they meet: VFX Reconfigured's glow if it can, else an additive shell round a white core.
        void DrawBall(Meet m)
        {
            bool vfx = m.Show && Vfxr.Glow(m.At, m.Radius * 1.6f, BeamFire.Shows(m.Look) ? 3.5f : 2.5f, 0.35f, m.Colour, Color.white);
            if (m.Ball == null && m.Show)
            {
                m.BallMat = Visuals.Additive(Visuals.Glow, Color.white);
                m.CoreMat = Visuals.Additive(Visuals.Glow, Color.white);
                m.Ball = Sphere("FFW superlaser meeting glow", m.BallMat);
                m.Core = Sphere("FFW superlaser meeting core", m.CoreMat);
            }
            if (m.Ball == null) return;
            m.Ball.SetActive(m.Show); m.Core.SetActive(m.Show);
            if (!m.Show) return;
            float flick = 0.9f + 0.1f * Mathf.Sin(Time.time * 41);
            m.Ball.transform.position = m.Core.transform.position = m.At;
            m.Ball.transform.localScale = Vector3.one * m.Radius * 2;
            m.Core.transform.localScale = Vector3.one * m.Radius * (BeamFire.Shows(m.Look) ? 1.3f : 0.9f);     // (against flames, more of it white)
            float a = vfx ? 0.35f : 0.8f;
            m.BallMat.SetColor("_TintColor", new Color(m.Colour.r * a * flick, m.Colour.g * a * flick, m.Colour.b * a * flick, 0.6f));
            m.CoreMat.SetColor("_TintColor", new Color(flick, flick, flick, 0.8f));
        }

        static GameObject Sphere(string name, Material mat)
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = sphere != null ? sphere : (sphere = Visuals.Sphere(32, 16));
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            return go;
        }
        static Mesh sphere;

        void Kill(Shot s)
        {
            s.Inner?.Kill(); s.Outer?.Kill(); s.Far?.Kill(); s.Flame?.Kill();
            s.Inner = s.Outer = null; s.Far = null; s.Flame = null;
        }

        // What it's doing is worked out in physics steps, and drawn every frame: carried along with the ship in between, however
        // that moves (Meet.Ship: its dish, or its root part).
        static void Keep(Meet m, Vessel v)
        {
            Carry(m);      // (what isn't worked out again this step comes along)
            Part p = null;
            foreach (ModuleFFWDish d in ShipIndex.Of(v).Dishes) if (d != null) { p = d.part; break; }
            if (p == null) p = v.rootPart;
            m.Ship = p != null ? p.transform : null;
            if (m.Ship != null) { m.ShipAt = m.Ship.position; m.ShipTurn = m.Ship.rotation; }
        }

        static void Carry(Meet m)
        {
            if (m.Ship == null) return;
            Vector3 was = m.ShipAt, now = m.Ship.position; Quaternion turn = m.Ship.rotation * Quaternion.Inverse(m.ShipTurn);
            m.ShipAt = now; m.ShipTurn = m.Ship.rotation;
            bool turns = Quaternion.Angle(turn, Quaternion.identity) > 0.01f;
            if (now == was && !turns) return;
            Vector3 To(Vector3 p) => now + (turns ? turn * (p - was) : p - was);
            m.At = To(m.At);
            foreach (Shot s in m.Shots)
            {
                Vector3 along = s.B - s.A;
                s.A = To(s.A); s.B = s.A + (turns ? turn * along : along);
            }
            foreach (Rep r in m.Reps.Values) r.From = To(r.From);
        }

        static readonly Guard eachGuard = new Guard("superlaser: drawing the main beam");
        void LateUpdate() { if (eachGuard.On) try { Each(); eachGuard.Ok(); } catch (Exception e) { eachGuard.Failed(e); } }

        void Each()
        {
            foreach (Meet m in meets.Values) Carry(m);
            foreach (Meet m in meets.Values)
            {
                bool on = Time.time - m.RoarAt < 0.15f;
                if (on || m.Roar != null) Roar(m, m.At, on);
            }
            foreach (Meet m in meets.Values)
                if (m.EndAt >= 0)
                {
                    float k = Mathf.Clamp01((Time.time - m.EndAt) / CollapseAll);
                    // (down to its size on standby: it goes when the last of the tributaries has come in)
                    m.Radius = Mathf.Lerp(m.CollapseRadius, Mathf.Min(m.SmallRadius, m.CollapseRadius), Mathf.SmoothStep(0, 1, k)) * (1 + 0.12f * (1 - k) * Mathf.Sin(Time.time * 40));
                }
                else if (m.CollapseAt >= 0)
                {
                    float k = Mathf.Clamp01((Time.time - m.CollapseAt - CollapseBeam * 0.6f) / (CollapseAll - CollapseBeam * 0.6f));
                    m.Radius = m.CollapseRadius * (1 - Mathf.SmoothStep(0, 1, k)) * (1 + 0.15f * Mathf.Sin(Time.time * 40));
                    if (k >= 1) m.Show = false;
                }
            foreach (Meet m in meets.Values) DrawBall(m);
            foreach (Meet m in meets.Values) Warp(m);
            foreach (Meet m in meets.Values)
                foreach (Shot s in m.Shots)
                {
                    if (!s.On) continue;
                    if (s.Inner == null)
                    {
                        if (mat == null) mat = Visuals.Additive(Visuals.Ribbon, Color.white);
                        s.Inner = new Strip("FFW superlaser meeting core", mat, 0); s.Outer = new Strip("FFW superlaser meeting beam", mat, 0);
                    }
                    // (shutting off: it thins away, all along it at once)
                    float thin = 1;
                    if (m.EndAt >= 0) thin = 1 - Mathf.SmoothStep(0, 1, (Time.time - m.EndAt) / (CollapseAll * 0.8f));
                    else if (m.CollapseAt >= 0) thin = 1 - Mathf.SmoothStep(0, 1, (Time.time - m.CollapseAt) / CollapseBeam);
                    if (thin <= 0.001f) { s.Inner.On = s.Outer.On = false; if (s.Far != null) s.Far.On = false; if (s.Flame != null) s.Flame.On = false; continue; }
                    s.Inner.Is(s.A, s.B, s.Width * 0.35f, MinPixels * 0.35f, thin, Color.Lerp(s.Colour, Color.white, 0.6f));
                    s.Outer.Is(s.A, s.B, s.Width * 0.9f * s.Look.Flicker(), MinPixels, thin, new Color(s.Colour.r, s.Colour.g, s.Colour.b, 0.8f));
                    DrawFar(s, thin);
                    // a violent one's flames round it
                    if (BeamFire.Shows(s.Look))
                    {
                        if (s.Flame == null) s.Flame = new Strip("FFW superlaser beam fire", BeamFire.Mat, 0, true);
                        s.Flame.Is(s.A, s.B, s.Width * BeamFire.Wider, MinPixels * BeamFire.Wider, thin, Color.white);
                        s.Flame.Burn(s.Look, thin);
                    }
                    else if (s.Flame != null) s.Flame.On = false;
                }
        }

        // ---- Bent space round it ----

        const float MainWarp = 0.2f, SphereWarp = 0.35f, TributaryWarp = 0.12f;   // how much space bends: the sphere's lens (VFX Reconfigured), the beams' (as a share of MainWarp)
        const float StandbyShare = 0.5f;          // the sphere and tributaries on standby: this much of it

        // Round the main beam, the sphere and the tributaries: space bent a little (a lens on the sphere; the beams bent
        // round their length, on screen: ScreenFx) and
        // their colours drawn slightly apart; close to the main beam, the view trembles a very little.
        void Warp(Meet m)
        {
            if (!m.Show && m.EndAt < 0) return;
            Camera cam = FlightCamera.fetch != null ? FlightCamera.fetch.mainCamera : Camera.main;
            if (cam == null) return;
            Vector3 eye = cam.transform.position;
            bool firing = m.Fired && m.Since >= 0;
            float ending = m.EndAt >= 0 ? 1 - Mathf.Clamp01((Time.time - m.EndAt) / CollapseAll) : 1;
            float k = (firing || m.EndAt >= 0 ? 1 : m.Since >= 0 ? Mathf.Lerp(StandbyShare, 1, Mathf.Clamp01(m.Charge / ChargeSeconds)) : StandbyShare) * ending;
            if (k <= 0.01f) return;
            // the sphere
            if (m.Show && m.Radius > 0.05f)
            {
                Vfxr.LensCore(m.At, m.Radius * 3.2f, SphereWarp * k, 0, 0, 0);
                ScreenFx.AuraAt(m.At, m.At, m.Radius * 2.4f, 0.8f * k * m.Look.Fringe);
            }
            // the tributaries, from their arrays to the sphere (while they're still there)
            if (m.EndAt < 0 || ending > 0.05f)
                foreach (Rep r in m.Reps.Values)
                {
                    if (r.Gen == null || Time.fixedTime - r.At > Grace) continue;
                    float w = Mathf.Clamp((float)r.Power * r.Gen.widthPerPower, 0.15f, r.Gen.maxWidth);
                    ScreenFx.AuraAt(r.From, m.At, w, 0.5f * k * r.Look.Fringe, TributaryWarp * k / MainWarp);
                }
            // the main beam
            foreach (Shot s in m.Shots)
            {
                if (!s.On || m.Now != Superlaser.MeetOutcome.Combine && m.EndAt < 0 || s.Inner == null || !s.Inner.On) continue;
                float thin = m.EndAt >= 0 ? 1 - Mathf.SmoothStep(0, 1, (Time.time - m.EndAt) / (CollapseAll * 0.8f)) : 1;
                if (thin <= 0.01f) continue;
                float w = s.Width * thin;
                ScreenFx.AuraAt(s.A, s.B, w, thin * s.Look.Fringe, thin);     // (bent round its length, not lenses along it: they made beads)
                // close to it: a slight tremble (out to about 40 beam widths and 150 m more)
                float d = Mathf.Min(Distance(eye, s.A, s.B), Vector3.Distance(eye, m.At) - m.Radius);
                float reach = w * 40 + 150;
                ScreenFx.Near(Mathf.Pow(Mathf.Clamp01(1 - d / reach), 2) * thin * s.Look.Shake);
            }
        }

        internal static float Distance(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a; float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0;
            return Vector3.Distance(p, a + ab * t);
        }

        // A beam reaching far past the loaded scene (out to a planet or moon) is drawn again in scaled space, where the
        // planets are drawn, a few pixels wide however far it reaches.
        void DrawFar(Shot s, float thin)
        {
            if ((s.B - s.A).magnitude <= 50000 || ScaledCamera.Instance == null || ScaledCamera.Instance.cam == null) { if (s.Far != null) s.Far.On = false; return; }
            if (s.Far == null) s.Far = new Strip("FFW superlaser beam (scaled space)", mat, 10);     // (10: scaled scenery)
            s.Far.Is(s.A, s.B, s.Width, MinPixels, thin, new Color(s.Colour.r, s.Colour.g, s.Colour.b, 0.9f));
        }
        const float MinPixels = 10;       // the main beam is never drawn thinner than this on screen, however far off (but it is as it thins away)

        void OnEnable() { Camera.onPreCull += Shape; }
        void OnDisable() { Camera.onPreCull -= Shape; }
        // Just before a camera draws, so where it is now: worked out any earlier, the beam lagged behind a moving camera and
        // shook.
        static readonly Guard shapingGuard = new Guard("superlaser: the main beam, as it's drawn");
        void Shape(Camera c) { if (shapingGuard.On) try { Shaping(c); shapingGuard.Ok(); } catch (Exception e) { shapingGuard.Failed(e); } }

        void Shaping(Camera c)
        {
            bool far = ScaledCamera.Instance != null && c == ScaledCamera.Instance.cam;
            if (!far && (FlightCamera.fetch == null || Array.IndexOf(FlightCamera.fetch.cameras, c) < 0)) return;
            foreach (Meet m in meets.Values)
                foreach (Shot s in m.Shots) { if (far) s.Far?.Shape(c, true); else { s.Outer?.Shape(c, false); s.Flame?.Shape(c, false); s.Inner?.Shape(c, false); } }
        }

        // One straight glowing strip, turned to face the camera.
        sealed class Strip
        {
            public readonly MeshRenderer Look; readonly Mesh mesh; readonly GameObject go;
            Vector3 a, b; float wide, pixels, thin; Color colour;
            static readonly V3[] at = new V3[BeamRibbon.Most * 2]; static readonly Vector2[] uv = Uvs(); static readonly int[] tris = Tris();
            readonly Vector3[] v = new Vector3[BeamRibbon.Most * 2]; readonly Color[] c = new Color[BeamRibbon.Most * 2];

            readonly bool along; readonly Vector2[] uvs; MaterialPropertyBlock block;      // along: its texture runs along it in metres
            public Strip(string name, Material mat, int layer, bool along = false)
            {
                this.along = along; if (along) uvs = new Vector2[BeamRibbon.Most * 2];
                go = new GameObject(name) { layer = layer }; mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave }; mesh.MarkDynamic();
                mesh.vertices = v; mesh.uv = uv; mesh.triangles = tris;
                go.AddComponent<MeshFilter>().sharedMesh = mesh; Look = go.AddComponent<MeshRenderer>(); Look.sharedMaterial = mat;
                Look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; Look.receiveShadows = false;
            }
            static Vector2[] Uvs() { var q = new Vector2[BeamRibbon.Most * 2]; for (int i = 0; i < q.Length; i++) q[i] = new Vector2(0.5f, i % 2); return q; }
            static int[] Tris()
            {
                var q = new int[(BeamRibbon.Most - 1) * 12];     // (both sides)
                for (int i = 0; i < BeamRibbon.Most - 1; i++) { int k = i * 2, o = i * 12; int[] t = { k, k + 1, k + 2, k + 1, k + 3, k + 2, k, k + 2, k + 1, k + 1, k + 2, k + 3 }; Array.Copy(t, 0, q, o, 12); }
                return q;
            }
            public bool On { get => Look != null && Look.enabled; set { if (Look != null) Look.enabled = value; } }
            public void Is(Vector3 from, Vector3 to, float width, float least, float thinned, Color col) { a = from; b = to; wide = width; pixels = least; thin = thinned; colour = col; On = true; }

            static V3 From(Vector3d p) => new V3(p.x, p.y, p.z);
            public void Shape(Camera cam, bool scaled)
            {
                if (!On) return;
                Vector3 eye = cam.transform.position; double size = scaled ? ScaledSpace.InverseScaleFactor : 1;
                V3 p = From(scaled ? ScaledSpace.LocalToScaledSpace((Vector3d)a) - (Vector3d)eye : (Vector3d)a - eye), q = From(scaled ? ScaledSpace.LocalToScaledSpace((Vector3d)b) - (Vector3d)eye : (Vector3d)b - eye);
                int n = BeamRibbon.Corners(p, q, wide * size, pixels * GasGiant.PixelOf(cam), thin, scaled ? 1e12 : cam.farClipPlane * 1.5, at);
                // (measured from the camera: exact however far the beam goes)
                go.transform.position = eye;
                Vector3 last = n > 0 ? To(at[n * 2 - 1]) : Vector3.zero;
                for (int i = 0; i < v.Length; i++) { v[i] = i < n * 2 ? To(at[i]) : last; c[i] = colour; }
                mesh.vertices = v; mesh.colors = c;
                if (along && n > 0)
                {
                    // (in metres from where it starts, a whole number of its texture's repeats left out: exact near the eye however far that is)
                    V3 d = (q - p).Normalized; double skip = Math.Floor(-V3.Dot(p, d) / 4096) * 4096;
                    for (int i = 0; i < v.Length; i++) uvs[i] = new Vector2((float)(V3.Dot(at[Math.Min(i, n * 2 - 1)] - p, d) - skip), i % 2);
                    mesh.uv = uvs;
                }
                mesh.RecalculateBounds();
            }
            public void Burn(BeamLook l, float level)
            {
                if (block == null) block = new MaterialPropertyBlock();
                BeamFire.Set(block, l, 1, wide, level); Look.SetPropertyBlock(block);
            }
            static Vector3 To(V3 w) => new Vector3((float)w.X, (float)w.Y, (float)w.Z);
            public void Kill() { if (go != null) Destroy(go); if (mesh != null) Destroy(mesh); }
        }

        void OnDestroy()
        {
            foreach (Meet m in meets.Values) Hide(m);
            if (mat != null) Destroy(mat);
        }
    }

    /// <summary>
    /// A tributary targeting array's gimballed head: it turns (yaw round the stack axis, pitch on its trunnions) to point
    /// at where the ship's tributary beams meet, when it can (<see cref="Convergence.Aim"/>), and back to rest when it
    /// can't. With no focusing dish, the arrays meet <see cref="meetDistance"/> straight out from between them.
    /// </summary>
    public class ModuleFFWTributaryHead : PartModule
    {
        [KSPField] public string yawTransform = "yawTransform";
        [KSPField] public string pitchTransform = "pitchTransform";
        [KSPField] public string muzzleTransform = "fireTransform";
        [KSPField] public float slewDegPerSecond = 40;
        [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "Meeting distance", guiUnits = " m"),
         UI_FloatRange(minValue = 10, maxValue = 500, stepIncrement = 5, scene = UI_Scene.All)]
        public float meetDistance = 30;
        [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Aim")] public string aimState = "";

        Transform yawT, pitchT, muzzle;
        Quaternion yawRest, pitchRest;
        Vector3 yawAxis, trunnionPart;       // the yaw's axis in its own space; the trunnion axis at rest, part-local
        float yaw, pitch;                     // where it is now, degrees
        float muzzleOut;

        /// <summary>Where the head turns the beam (it comes up the stack axis to here), or null with no head.</summary>
        public Vector3? Pivot => pitchT != null ? pitchT.position : (Vector3?)null;
        /// <summary>How far the head's mouth is from its pivot.</summary>
        public float MuzzleDistance => muzzleOut;

        public override void OnStart(StartState state)
        {
            yawT = part.FindModelTransform(yawTransform);
            pitchT = part.FindModelTransform(pitchTransform);
            muzzle = part.FindModelTransform(muzzleTransform);
            if (yawT != null && pitchT != null)
            {
                yawRest = yawT.localRotation; pitchRest = pitchT.localRotation;
                yawAxis = yawT.InverseTransformDirection(part.transform.up).normalized;
                trunnionPart = part.transform.InverseTransformDirection(pitchT.TransformDirection(Vector3.right)).normalized;
                if (muzzle != null) muzzleOut = Vector3.Distance(muzzle.position, pitchT.position);
            }
            Fields[nameof(meetDistance)].uiControlEditor.onFieldChanged = Fields[nameof(meetDistance)].uiControlFlight.onFieldChanged = (f, o) => Spread();
        }

        // (every tributary array on the ship takes the same distance: they meet at one point)
        void Spread()
        {
            List<Part> parts = HighLogic.LoadedSceneIsEditor ? EditorLogic.fetch?.ship?.parts : vessel?.parts;
            if (parts == null) return;
            foreach (Part p in parts)
            {
                ModuleFFWTributaryHead h = p != null && p != part ? p.FindModuleImplementing<ModuleFFWTributaryHead>() : null;
                if (h != null) h.meetDistance = meetDistance;
            }
        }

        public override string GetInfo() =>
            $"Its head turns up to {Convergence.AimDeg:0} degrees off its axis to aim its beam at where the tributary beams meet: " +
            "a focusing dish's focus, or with no dish a set distance (10-500 m) straight out from between the arrays.";

        void Update()
        {
            if (yawT == null || pitchT == null) return;
            if (!HighLogic.LoadedSceneIsFlight && !HighLogic.LoadedSceneIsEditor) return;
            if (HighLogic.LoadedSceneIsFlight && (vessel == null || vessel.packed)) return;
            // (where to turn to: worked out a few times a second, it's costly (the dish's shape in the way); turning to it every frame)
            if (Time.time >= nextAim) { nextAim = Time.time + (HighLogic.LoadedSceneIsEditor ? 0.1f : 0.2f); Target(); }
            float step = HighLogic.LoadedSceneIsEditor ? 360 : slewDegPerSecond * Time.deltaTime;
            yaw = Mathf.MoveTowardsAngle(yaw, wantYaw, step);
            pitch = Mathf.MoveTowardsAngle(pitch, wantPitch, step);
            yawT.localRotation = yawRest * Quaternion.AngleAxis(yaw, yawAxis);
            pitchT.localRotation = pitchRest * Quaternion.AngleAxis(pitch, Vector3.right);
        }
        float nextAim, wantYaw, wantPitch;

        void Target()
        {
            List<Part> parts = HighLogic.LoadedSceneIsEditor ? EditorLogic.fetch?.ship?.parts : vessel?.parts;
            wantYaw = yaw; wantPitch = 0;
            Convergence.Reach r = Convergence.Reach.NotArray;
            // (with a dish they meet at its focus, whatever this says)
            bool free = parts == null || !ShipIndex.Of(parts).Dishes.Exists(d => d != null);
            BaseField set = Fields[nameof(meetDistance)]; if (set.guiActive != free) set.guiActive = set.guiActiveEditor = free;
            if (parts != null && Convergence.Point(parts, out Vector3 meet, out _, out bool dish))
            {
                r = Convergence.Aim(part, meet, parts, out _, out _);
                if (r == Convergence.Reach.Ok)
                {
                    // yaw so the trunnions lie across the way to it, then pitch up the stack axis onto it (of the two ways
                    // to do that, the one nearer where it is now)
                    Vector3 up = part.transform.up, to = (meet - pitchT.position).normalized, across = Vector3.Cross(up, to);
                    if (across.magnitude > 1e-4f)
                    {
                        Vector3 rest = part.transform.TransformDirection(trunnionPart);
                        float y = Vector3.SignedAngle(rest, across.normalized, up), p = Vector3.SignedAngle(up, to, across.normalized);
                        float y2 = y + 180;
                        if (Mathf.Abs(Mathf.DeltaAngle(yaw, y2)) < Mathf.Abs(Mathf.DeltaAngle(yaw, y))) { y = y2; p = -p; }
                        wantYaw = y; wantPitch = p;
                    }
                }
                if (part.PartActionWindow != null || HighLogic.LoadedSceneIsEditor)
                    aimState = r == Convergence.Reach.Ok ? (dish ? "at the dish" : $"{Vector3.Distance(part.transform.position, meet):0} m")
                             : r == Convergence.Reach.TooFar ? "too far off"
                             : r == Convergence.Reach.Dish ? "blocked by the dish"
                             : r == Convergence.Reach.TooClose ? "too close" : "";
            }
            else aimState = "no meeting point";
        }
    }
}

namespace FarFutureWeaponry
{
    /// <summary>The TB-C Superlaser Firing Computer: opens the firing console from anywhere on the ship, with or without a
    /// dish (its screen glows while the console is open for its ship).</summary>
    public class ModuleFFWFiringComputer : PartModule, IFFWActivity
    {
        [KSPEvent(guiActive = true, guiName = "Firing console")]
        public void OpenConsole() => SuperlaserConsole.Toggle(vessel);
        [KSPAction("Toggle firing console")] public void ActConsole(KSPActionParam p) => SuperlaserConsole.Toggle(vessel);

        public float Activity => SuperlaserConsole.IsOpenFor(vessel) ? 1 : 0;
        public float LastEvent => -1;

        public override string GetInfo() =>
            "Its \"Firing console\" button (and action group) opens the superlaser's firing console: switch each tributary beam " +
            "on there, then fire. The console warns of anything that would go wrong, and its info button gives the power needed " +
            "to destroy each planet and moon.";
    }
}
