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
        [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Focus")] public string focusState = "";

        public float Activity => HighLogic.LoadedSceneIsFlight ? Convergence.Lit(vessel) : 0;
        public float LastEvent => -1;
        public Vector3 Focus => part.transform.TransformPoint(focalPoint);
        public Vector3 Axis => part.transform.up;

        // ---- Firing every tributary at once ----

        bool firing;

        [KSPEvent(guiActive = true, guiName = "Fire superlaser")]
        public void ToggleFire() => SetFiring(!firing);
        [KSPAction("Fire superlaser (toggle)")] public void ActToggle(KSPActionParam p) => SetFiring(!firing);
        [KSPAction("Start superlaser")] public void ActStart(KSPActionParam p) => SetFiring(true);
        [KSPAction("Stop superlaser")] public void ActStop(KSPActionParam p) => SetFiring(false);

        /// <summary>Starts or stops every generator on the ship whose beam leaves a tributary targeting array.</summary>
        void SetFiring(bool on)
        {
            firing = on;
            Events[nameof(ToggleFire)].guiName = on ? "Stop superlaser" : "Fire superlaser";
            int n = 0;
            if (vessel != null)
                foreach (Part p in vessel.parts)
                {
                    ModuleFFWBeamGenerator g = p.FindModuleImplementing<ModuleFFWBeamGenerator>();
                    if (g != null && g.EndsAtTributaryArray) { g.SetManual(on); n++; }
                }
            if (on && n == 0) ScreenMessages.PostScreenMessage("No tributary beams to fire: no generator's beam leaves a tributary targeting array.", 4, ScreenMessageStyle.UPPER_CENTER);
        }

        public override string GetInfo() =>
            $"The tributary beams of the ship's tributary targeting arrays meet at its focus, {focalPoint.magnitude:0.#} m in front of it.\n" +
            "If every one is aligned (a Resonance Alignment Lens after its crystal) they combine into one beam along its axis; if not, they explode.\n" +
            "Its \"Fire superlaser\" button and action groups fire every tributary at once.";

        void Update()
        {
            if (Time.frameCount % 20 != 0) return;
            List<Part> parts = HighLogic.LoadedSceneIsEditor ? EditorLogic.fetch?.ship?.parts : vessel?.parts;
            if (parts == null) return;
            int n = 0, aim = 0;
            foreach (Part p in parts)
            {
                if (!Convergence.TributaryArray(p, out Vector3 mouth, out Vector3 dir)) continue;
                n++;
                if (Vector3.Angle(dir, Focus - mouth) <= Convergence.AimDeg) aim++;
            }
            focusState = n == 0 ? "no tributary targeting arrays" : $"{aim} of {n} tributary arrays can aim at it (within {Convergence.AimDeg:0} degrees)";
        }
    }

    /// <summary>
    /// Where a ship's tributary beams meet, and what happens there. Each generator whose beam leaves a tributary
    /// targeting array aims it at the meeting point (the dish's focus, or with no dish where the arrays' lines cross) and
    /// reports it each physics step; here they meet:
    ///  - any of them not aligned (no Resonance Alignment Lens after its crystal): a huge blast there, again and again;
    ///  - all aligned but no dish: they scatter into many thinner beams in random directions;
    ///  - all aligned at a dish's focus: one beam with all their power, along the dish's axis;
    ///  - only one: it carries on straight.
    /// </summary>
    public class Convergence : MonoBehaviour
    {
        public const float AimDeg = 60;           // how far a tributary array can turn its beam towards the meeting point
        public const float MeetRange = 5000;      // arrays' lines crossing further off than this don't meet
        const float BlastTntPerPower = 0.0005f;   // the blast: kg of TNT per unit of the beams' power together ...
        const float BlastSeconds = 0.5f;          // ... every this often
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

        static List<Part> cachedFor; static int cachedFrame = -1;
        static bool cachedOk, cachedDish; static Vector3 cachedPoint, cachedAxis;

        /// <summary>Where these parts' tributary beams meet: a dish's focus, or where the tributary arrays' lines cross.</summary>
        public static bool Point(List<Part> parts, out Vector3 point, out Vector3 axis, out bool dish)
        {
            if (parts == cachedFor && Time.frameCount == cachedFrame) { point = cachedPoint; axis = cachedAxis; dish = cachedDish; return cachedOk; }
            point = axis = default; dish = false;
            bool ok = false;
            if (parts != null)
            {
                foreach (Part p in parts)
                {
                    ModuleFFWDish d = p != null ? p.FindModuleImplementing<ModuleFFWDish>() : null;
                    if (d == null) continue;
                    point = d.Focus; axis = d.Axis; dish = ok = true;
                    break;
                }
                if (!ok)
                {
                    var from = new List<V3>(); var dirs = new List<V3>();
                    foreach (Part p in parts)
                        if (TributaryArray(p, out Vector3 m, out Vector3 dd)) { from.Add(new V3(m.x, m.y, m.z)); dirs.Add(new V3(dd.x, dd.y, dd.z)); }
                    if (Superlaser.Crossing(from, dirs, MeetRange, out V3 c)) { point = new Vector3((float)c.X, (float)c.Y, (float)c.Z); ok = true; }
                }
            }
            cachedFor = parts; cachedFrame = Time.frameCount; cachedOk = ok; cachedPoint = point; cachedAxis = axis; cachedDish = dish;
            return ok;
        }

        // ---- What the generators bring ----

        sealed class Rep { public ModuleFFWBeamGenerator Gen; public Vector3 From, Dir; public double Power; public bool Aligned; public Color Colour; public float At; }

        sealed class Shot
        {
            public Vector3 Dir; public float Until, NextBlast; public LineRenderer Inner, Outer;
            public Vector3 A, B; public bool On; public float Width; public Color Colour;
        }

        sealed class Meet
        {
            public readonly Dictionary<object, Rep> Reps = new Dictionary<object, Rep>();
            public readonly List<Shot> Shots = new List<Shot>();
            public float NextBlast, LitAt = -10;
            public Superlaser.MeetOutcome Last = Superlaser.MeetOutcome.None;
        }

        static Convergence instance;
        readonly Dictionary<Vessel, Meet> meets = new Dictionary<Vessel, Meet>();
        Material mat;

        /// <summary>A generator's beam has got from a tributary array to the meeting point this physics step.</summary>
        public static void Report(Vessel v, object key, ModuleFFWBeamGenerator gen, Vector3 from, Vector3 dir, double power, bool aligned, Color colour)
        {
            if (v == null || !HighLogic.LoadedSceneIsFlight) return;
            if (instance == null)
            {
                instance = new GameObject("FFW superlaser convergence").AddComponent<Convergence>();
                GameEvents.onGameSceneLoadRequested.Add(OnScene);
            }
            if (!instance.meets.TryGetValue(v, out Meet m)) instance.meets[v] = m = new Meet();
            if (!m.Reps.TryGetValue(key, out Rep r)) m.Reps[key] = r = new Rep();
            r.Gen = gen; r.From = from; r.Dir = dir; r.Power = power; r.Aligned = aligned; r.Colour = colour; r.At = Time.fixedTime;
        }

        /// <summary>1 while the ship's tributaries are meeting (its dish glows), else 0.</summary>
        public static float Lit(Vessel v) => instance != null && v != null && instance.meets.TryGetValue(v, out Meet m) && Time.time - m.LitAt < 0.3f ? 1 : 0;

        static void OnScene(GameScenes s)
        {
            GameEvents.onGameSceneLoadRequested.Remove(OnScene);
            if (instance != null) Destroy(instance.gameObject);
            instance = null;
        }

        void FixedUpdate()
        {
            float dt = TimeWarp.fixedDeltaTime;
            var gone = new List<Vessel>();
            foreach (var kv in meets)
            {
                Vessel v = kv.Key; Meet m = kv.Value;
                if (v == null) { Hide(m); gone.Add(v); continue; }
                var live = new List<Rep>();
                foreach (Rep r in m.Reps.Values) if (r.Gen != null && Time.fixedTime - r.At <= dt * 1.5f) live.Add(r);
                if (live.Count == 0 || !Point(v.parts, out Vector3 at, out Vector3 axis, out bool dish)) { Off(m); continue; }
                double total = 0; bool aligned = true; Color c = Color.black;
                foreach (Rep r in live) { total += r.Power; aligned &= r.Aligned; c += r.Colour * (float)r.Power; }
                c = total > 0 ? c / (float)total : live[0].Colour; c.a = 1;
                ModuleFFWBeamGenerator g = live[0].Gen;
                Superlaser.MeetOutcome o = Superlaser.Meet(live.Count, aligned, dish);
                m.LitAt = Time.time;
                if (o != m.Last)
                {
                    m.Last = o;
                    if (v.isActiveVessel && o != Superlaser.MeetOutcome.None)
                        ScreenMessages.PostScreenMessage(
                            o == Superlaser.MeetOutcome.Explode ? "The tributary beams aren't aligned: they explode where they meet! (each needs a Resonance Alignment Lens after its crystal)"
                            : o == Superlaser.MeetOutcome.Scatter ? "The tributary beams meet with no focusing dish: they scatter in every direction!"
                            : $"The tributary beams combine at the dish's focus: {total:N0} power", 5, ScreenMessageStyle.UPPER_CENTER);
                }
                switch (o)
                {
                    case Superlaser.MeetOutcome.None:
                        // one beam: on straight, past the meeting point
                        Shots(m, 1, false);
                        Fire(v, m.Shots[0], g, at, live[0].Dir, total, c, g.range, true, dt);
                        break;
                    case Superlaser.MeetOutcome.Combine:
                        Shots(m, 1, false);
                        Fire(v, m.Shots[0], g, at, axis, total, c, g.range, true, dt);
                        break;
                    case Superlaser.MeetOutcome.Scatter:
                        Shots(m, Random.Range(ScatterMin, ScatterMax + 1), true);
                        foreach (Shot s in m.Shots)
                        {
                            if (Time.time >= s.Until) { s.Dir = Random.onUnitSphere; s.Until = Time.time + Random.Range(0.3f, 0.8f); }
                            Fire(v, s, g, at, s.Dir, total / m.Shots.Count, c, ScatterRange, false, dt);
                        }
                        break;
                    case Superlaser.MeetOutcome.Explode:
                        Shots(m, 0, false);
                        if (Time.time >= m.NextBlast)
                        {
                            m.NextBlast = Time.time + BlastSeconds;
                            float tnt = Mathf.Max(1, (float)total * BlastTntPerPower);
                            if (!Bda.CreateExplosion(at, tnt, "FarFutureWeaponry/FX/Hits/rodBlast", "FarFutureWeaponry/Sounds/superlaserImpact", v.vesselName, "superlaser tributaries"))
                                Visuals.Sparkle(at, 80, c, 3, 60);
                            Visuals.Sparkle(at, 30, c, 2, 40);
                        }
                        break;
                }
            }
            foreach (Vessel v in gone) meets.Remove(v);
        }

        // Keeps this many shots (new ones scattered at random; once scattering, the count stays until it stops).
        void Shots(Meet m, int n, bool scatter)
        {
            if (scatter && m.Shots.Count >= ScatterMin) return;
            while (m.Shots.Count > n) { Shot s = m.Shots[m.Shots.Count - 1]; Kill(s); m.Shots.RemoveAt(m.Shots.Count - 1); }
            while (m.Shots.Count < n) m.Shots.Add(new Shot { Dir = Random.onUnitSphere, Until = Time.time + Random.Range(0.3f, 0.8f), NextBlast = Time.time + Random.Range(0, 1f) });
        }

        // One beam out of the meeting point: what it hits burns, blasts and scorches the ground.
        void Fire(Vessel v, Shot s, ModuleFFWBeamGenerator g, Vector3 from, Vector3 dir, double power, Color c, float range, bool full, float dt)
        {
            dir = dir.normalized;
            s.A = from; s.B = from + dir * range; s.On = true; s.Colour = c;
            s.Width = Mathf.Clamp((float)power * g.widthPerPower, full ? 0.4f : 0.12f, full ? g.maxWidth * 2 : 0.8f);
            RaycastHit[] hits = Physics.RaycastAll(from, dir, range, Mask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; RaycastHit hit = default; bool any = false;
            foreach (RaycastHit h in hits)
            {
                // (the combined beam and a lone tributary go out past the ship; scattered beams can hit it)
                Part hp = h.collider != null ? h.collider.GetComponentInParent<Part>() : null;
                if (full && hp != null && hp.vessel == v) continue;
                if (h.distance < best) { best = h.distance; hit = h; any = true; }
            }
            if (!any) return;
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
        }

        void Off(Meet m)
        {
            m.Last = Superlaser.MeetOutcome.None;
            foreach (Shot s in m.Shots) Kill(s);
            m.Shots.Clear();
        }

        void Hide(Meet m) { foreach (Shot s in m.Shots) Kill(s); m.Shots.Clear(); }

        void Kill(Shot s)
        {
            if (s.Inner != null) Destroy(s.Inner.gameObject);
            if (s.Outer != null) Destroy(s.Outer.gameObject);
            s.Inner = s.Outer = null;
        }

        void Update()
        {
            foreach (Meet m in meets.Values)
                foreach (Shot s in m.Shots)
                {
                    if (!s.On) continue;
                    if (s.Inner == null)
                    {
                        if (mat == null) mat = Visuals.Additive(Visuals.Ribbon, Color.white);
                        s.Inner = Line("FFW superlaser meeting core"); s.Outer = Line("FFW superlaser meeting beam");
                    }
                    var pts = new[] { s.A, s.B };
                    s.Inner.SetPositions(pts); s.Outer.SetPositions(pts);
                    s.Inner.startWidth = s.Inner.endWidth = s.Width * 0.35f;
                    s.Inner.startColor = s.Inner.endColor = Color.Lerp(s.Colour, Color.white, 0.6f);
                    s.Outer.startWidth = s.Outer.endWidth = s.Width * (0.9f + 0.15f * Mathf.Sin(Time.time * 37));
                    s.Outer.startColor = s.Outer.endColor = new Color(s.Colour.r, s.Colour.g, s.Colour.b, 0.8f);
                    s.Inner.enabled = s.Outer.enabled = true;
                }
        }

        LineRenderer Line(string name)
        {
            var lr = new GameObject(name).AddComponent<LineRenderer>();
            lr.useWorldSpace = true; lr.material = mat; lr.numCapVertices = 4; lr.positionCount = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false;
            return lr;
        }

        void OnDestroy()
        {
            foreach (Meet m in meets.Values) Hide(m);
            if (mat != null) Destroy(mat);
        }
    }
}
