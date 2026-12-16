using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using MF = FarFutureWeaponry.Core.Minefield;

namespace FarFutureWeaponry
{
    /// <summary>
    /// MD-81 Aerial Minefield and its two variants (1.5.0). Fired from a craft like a bomb (BDArmory's MissileLauncher,
    /// its guidance off), it climbs straight up on a small blue jet to the set height above the launch point, whatever the
    /// launcher's attitude, holds there, spins up and throws out the 100 mines that make up its skin (model transforms
    /// mine00..mine99). They brake to a stop 40-200 m out and hold their place.
    /// - mines (MD-81): a mine goes off when any craft (the launcher included) comes within triggerRadius of it.
    /// - cloak (MD-82-C): the same, but once armed the core and its mines vanish, leaving faint outlines.
    /// - mirror (MD-83-L): the mines turn their mirror faces to the core, which fires a laser at each of them from its
    ///   hole; each beam bounces to the nearest mine and on to the next. The beams damage what they hit; the mines don't explode.
    /// Mines are destroyed by bullets and by explosions near them. If the core is destroyed the mines fall.
    /// </summary>
    public class ModuleFFWMinefield : PartModule, IFFWActivity
    {
        [KSPField] public string variant = "mines";
        [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "Hover height", guiUnits = " m"),
         UI_FloatRange(minValue = 100, maxValue = 3000, stepIncrement = 50, scene = UI_Scene.All)]
        public float hoverHeight = 500;
        [KSPField] public float climbSpeed = 150, climbAccel = 30, brakeAccel = 40, clearSeconds = 0.5f;
        [KSPField] public float spinSeconds = 2.5f, spinRate = 540, throwSeconds = 4;
        [KSPField] public float restMin = 20, restMax = 100, triggerRadius = 5;
        [KSPField] public float mineTnt = 3;
        [KSPField] public string mineBlastModel = "FarFutureWeaponry/FX/Hits/neutronHit", mineBlastSound = "FarFutureWeaponry/Sounds/explode1";
        [KSPField] public float beamDamage = 40;      // hitpoints a second, per beam segment, to the first part in its way
        [KSPField] public float beamWidth = 0.06f;
        [KSPField] public string color = "70, 150, 255, 255";
        [KSPField] public string spinnerName = "spinner", jetName = "jetTransform", minePrefix = "mine", faceMaterial = "MineFace";
        [KSPField] public float rangeKm = 60;         // kept loaded this far out (an unloaded hovering craft would be deleted)

        [KSPField(isPersistant = true)] public int phase;       // 0 stowed, 1 climbing, 2 spinning, 3 throwing, 4 armed
        [KSPField(isPersistant = true)] public double launchAlt, hoverLat, hoverLon, hoverAlt;
        [KSPField(isPersistant = true)] public string mineSave = "";
        [KSPField(isPersistant = true)] public float spinAngle;
        [KSPField(isPersistant = true)] public string sourceName = "";
        [KSPField(guiActive = true, guiName = "Minefield")] public string status = "stowed";

        const int Stowed = 0, Climbing = 1, Spinning = 2, Throwing = 3, Armed = 4;

        PartModule missile;
        float firedAt = -1, phaseAt, rate, lastEvent = -1, nextRanges;
        internal Transform spinner, jet;
        Vector3 upLocal = Vector3.up;            // the part's up (away from the engine), in its own frame
        Quaternion spinnerRest;
        internal Field field;
        internal MirrorSet mirror;
        internal bool mirrorHandedOver;
        internal Color colour;
        internal int pen;
        bool dying;
        LineRenderer plume, plumeCore;
        Light plumeLight;
        AudioSource audio;

        public float Activity => phase == Climbing || phase == Spinning || phase == Throwing ? 1 : phase == Armed && (field == null || !field.Cloaked) ? 0.35f : 0;
        public float LastEvent => lastEvent;
        internal bool IsMirror => variant == "mirror";
        internal bool IsCloak => variant == "cloak";

        public override string GetInfo() =>
            $"Climbs straight up to its set hover height (100-3000 m above the launch point) and throws out 100 mines that stop {restMin:0}-{restMax:0} m out.\n" +
            (IsMirror ? $"Lasers from the core bounce between the mines: {beamDamage:0} hp/s per beam to whatever they cross.\n"
                      : $"A mine goes off ({mineTnt:0.#} kg) when any craft comes within {triggerRadius:0} m.\n") +
            (IsCloak ? "Once armed, the core and its mines are invisible.\n" : "") +
            "Mines are destroyed by gunfire and nearby explosions; if the core is destroyed, they fall.";

        public override void OnStart(StartState state)
        {
            colour = Core.Rgba.Parse(color, new Core.Rgba(0.27f, 0.59f, 1, 1)).ToColor();
            spinner = part.FindModelTransform(spinnerName);
            jet = part.FindModelTransform(jetName);
            if (spinner != null) spinnerRest = spinner.localRotation;
            if (spinner != null && jet != null && (spinner.position - jet.position).sqrMagnitude > 1e-6f)
                upLocal = part.transform.InverseTransformDirection((spinner.position - jet.position).normalized);
            if (IsMirror && (HighLogic.LoadedSceneIsFlight || HighLogic.LoadedSceneIsEditor))
            {
                // Mirror faces from the start: on the core, in the editor and in flight (not only once thrown).
                mirror = new MirrorSet(part.partInfo.title);
                mirror.Apply(spinner != null ? spinner.GetComponentsInChildren<Renderer>(true) : part.FindModelComponents<Renderer>().ToArray(), faceMaterial);
            }
            if (!HighLogic.LoadedSceneIsFlight) return;
            Bda.Init();
            FfwShaders.Load();
            ModuleFFWShieldbreaker.InstallPatches();     // (bullets striking a mine)
            missile = Bda.FindMissile(part);
            pen = Bda.PenetrationOf(part);
            GameEvents.onPartDie.Add(OnPartDie);
            audio = part.gameObject.AddComponent<AudioSource>();
            audio.spatialBlend = 1; audio.rolloffMode = AudioRolloffMode.Logarithmic; audio.minDistance = 8; audio.maxDistance = 2000;
            audio.dopplerLevel = 0; audio.loop = true; audio.playOnAwake = false;
            audio.clip = GameDatabase.Instance.GetAudioClip("FarFutureWeaponry/Sounds/jet");
            if (spinner != null && spinAngle != 0) spinner.localRotation = spinnerRest * Quaternion.AngleAxis(spinAngle, SpinAxisLocal());
            if (phase == Throwing) phase = Spinning;        // (a reload mid-throw: the mines are still aboard; throw again)
            if (phase == Armed && spinner != null)
            {
                var lla = new List<double[]>(); var alive = new List<bool>();
                if (MF.Unpack(mineSave, lla, alive)) { field = new Field(this); field.Restore(lla, alive); }
                else { Log.Warn($"{part.partInfo.title}: minefield save unreadable; throwing the mines again."); phase = Spinning; }
            }
            if (phase != Stowed) phaseAt = Time.time;
        }

        Vector3 SpinAxisLocal() => spinner.parent != null ? spinner.parent.InverseTransformDirection(part.transform.TransformDirection(upLocal)) : upLocal;

        void OnPartDie(Part p)
        {
            if (p != part || dying) return;
            dying = true;
            if (field != null) { field.Orphan(); field = null; }
        }

        void OnDestroy()
        {
            GameEvents.onPartDie.Remove(OnPartDie);
            if (field != null) { Mines.Remove(field); field = null; }
            if (mirror != null && !mirrorHandedOver) mirror.Dispose();    // (handed over: the minefield disposes of it)
            mirror = null;
        }

        public void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || vessel == null || part.Rigidbody == null || dying) return;
            if (phase == Stowed)
            {
                if (missile == null || !Bda.MissileFired(missile)) return;
                if (firedAt < 0)
                {
                    firedAt = Time.time;
                    launchAlt = vessel.altitude;
                    Vessel source = Bda.MissileSource(missile);
                    sourceName = source != null ? source.vesselName : vessel.vesselName;
                }
                SetPhase(Climbing);                                 // (the jet lights at once: see Fly)
                Log.Info($"{part.partInfo.title}: climbing to {launchAlt + hoverHeight:0} m.");
            }
            KeepRanges();
            Fly();
            float t = Time.time - phaseAt;
            if (phase == Spinning)
            {
                status = "spinning up";
                if (t >= spinSeconds && spinner != null)
                {
                    field = new Field(this);
                    field.Throw();
                    SetPhase(Throwing);
                    lastEvent = Time.time;
                }
                else if (spinner == null) { Log.Warn($"{part.partInfo.title}: no '{spinnerName}' in the model."); SetPhase(Armed); }
            }
            else if (phase == Throwing)
            {
                status = "throwing mines";
                if (t >= throwSeconds) { SetPhase(Armed); field?.Arm(); Save(); }
            }
            else if (phase == Armed)
                status = field == null ? "empty" : $"armed: {field.Alive} mines";
        }

        void SetPhase(int p) { phase = p; phaseAt = Time.time; }

        internal void Save() { if (field != null) mineSave = field.Pack(); }

        void Fly()
        {
            Rigidbody rb = part.Rigidbody;
            CelestialBody body = vessel.mainBody;
            float dt = TimeWarp.fixedDeltaTime;
            Vector3 pos = vessel.CoM;
            Vector3 up = (pos - (Vector3)body.position).normalized;
            Vector3 vSrf = vessel.srf_velocity;
            Vector3 want;
            if (phase == Climbing && Time.time - phaseAt < clearSeconds)
            {
                // Just fired: straight off its mount (the nozzle), along its own up, while it turns upright.
                Vector3 own = part.transform.TransformDirection(upLocal);
                rb.AddForce(own * climbAccel - (Vector3)FlightGlobals.getGeeForceAtPosition(pos), ForceMode.Acceleration);
                Upright(rb, up, dt);
                status = "launching";
                return;
            }
            if (phase == Climbing)
            {
                double remaining = launchAlt + hoverHeight - vessel.altitude;
                want = up * (float)MF.ClimbSpeed(remaining, climbSpeed, climbAccel * 0.8);
                status = $"climbing: {Math.Max(0, remaining):0} m to go";
                if (Math.Abs(remaining) < 3 && vSrf.magnitude < 3)
                {
                    hoverLat = vessel.latitude; hoverLon = vessel.longitude; hoverAlt = vessel.altitude;
                    SetPhase(Spinning);
                    lastEvent = Time.time;
                }
            }
            else
            {
                Vector3 target = body.GetWorldSurfacePosition(hoverLat, hoverLon, hoverAlt);
                want = Vector3.ClampMagnitude((target - pos) * 0.8f, 20);
            }
            Vector3 acc = (want - vSrf) / 0.4f;
            Vector3 vert = Vector3.Project(acc, up), horiz = acc - vert;
            acc = Vector3.ClampMagnitude(vert, climbAccel) + Vector3.ClampMagnitude(horiz, brakeAccel);
            acc -= (Vector3)FlightGlobals.getGeeForceAtPosition(pos);
            rb.AddForce(acc, ForceMode.Acceleration);
            Upright(rb, up, dt);
        }

        /// <summary>Upright, whatever the launcher's attitude: the engine down.</summary>
        void Upright(Rigidbody rb, Vector3 up, float dt)
        {
            Vector3 cur = part.transform.TransformDirection(upLocal);
            Quaternion q = Quaternion.FromToRotation(cur, up) * rb.rotation;
            rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, q, 240 * dt));
            rb.angularVelocity = Vector3.zero;
        }

        /// <summary>Still turning (the core winds down for a few seconds once the mines are out).</summary>
        internal bool IsSpinning => phase != Armed || rate > 0.01f;

        void KeepRanges()
        {
            if (Time.time < nextRanges || vessel.vesselRanges == null) return;
            nextRanges = Time.time + 2;      // (Physics Range Extender may set them back)
            float r = rangeKm * 1000;
            var s = new VesselRanges.Situation(r, r + 20000, r + 10000, r - 10000);
            VesselRanges vr = vessel.vesselRanges;
            vr.prelaunch = vr.landed = vr.splashed = vr.flying = vr.subOrbital = vr.orbit = vr.escaping = s;
        }

        void Update()
        {
            if (mirror != null && !dying && spinner != null && (HighLogic.LoadedSceneIsEditor || HighLogic.LoadedSceneIsFlight))
                mirror.Render(spinner.position, vessel != null ? vessel.mainBody : null, part.transform, restMax * 2 + 100);
            if (!HighLogic.LoadedSceneIsFlight || dying) return;
            float dt = Time.deltaTime;
            // The spin: up to full speed, kept while the mines fly, then winding down.
            float wantRate = phase == Spinning ? spinRate * Mathf.Clamp01((Time.time - phaseAt) / spinSeconds) : phase == Throwing ? spinRate : 0;
            rate = phase == Armed ? Mathf.MoveTowards(rate, 0, spinRate / 4 * dt) : wantRate;
            if (spinner != null && rate > 0)
            {
                spinAngle = Mathf.Repeat(spinAngle + rate * dt, 360);
                spinner.localRotation = spinnerRest * Quaternion.AngleAxis(spinAngle, SpinAxisLocal());
            }
            Plume();
            if (audio != null)
            {
                bool on = phase == Climbing || phase == Spinning || phase == Throwing;
                if (on && !audio.isPlaying && audio.clip != null) audio.Play();
                else if (!on && audio.isPlaying) audio.Stop();
                audio.volume = GameSettings.SHIP_VOLUME * (phase == Climbing ? 0.5f : 0.25f);
                audio.pitch = phase == Climbing ? 1.3f : 1 + rate / spinRate * 0.6f;
            }
        }

        void Plume()
        {
            float size = phase == Climbing ? 1 : phase == Stowed ? 0 : field != null && field.Cloaked ? 0 : 0.3f;
            if (jet == null || (size <= 0 && plume == null)) return;
            if (plume == null)
            {
                plume = MakePlume("FFW minefield jet", 0.18f, new Color(colour.r, colour.g, colour.b, 1) * 0.6f);
                plumeCore = MakePlume("FFW minefield jet core", 0.07f, new Color(0.7f, 0.85f, 1, 1) * 0.8f);
                var lg = new GameObject("FFW minefield jet light");
                lg.transform.SetParent(jet, false);
                plumeLight = lg.AddComponent<Light>();
                plumeLight.type = LightType.Point; plumeLight.color = colour; plumeLight.range = 6; plumeLight.shadows = LightShadows.None;
            }
            bool show = size > 0;
            plume.enabled = plumeCore.enabled = plumeLight.enabled = show;
            if (!show) return;
            Vector3 down = -part.transform.TransformDirection(upLocal);
            float flick = 0.85f + 0.15f * Mathf.PerlinNoise(Time.time * 18, 0.3f);
            float len = (phase == Climbing ? 1.6f : 0.6f) * flick;
            foreach (LineRenderer l in new[] { plume, plumeCore })
            {
                l.SetPosition(0, jet.position);
                l.SetPosition(1, jet.position + down * len * (l == plume ? 1 : 0.6f));
                l.widthMultiplier = size * flick;
            }
            plumeLight.intensity = 1.5f * size * flick;
        }

        LineRenderer MakePlume(string name, float width, Color tint)
        {
            var go = new GameObject(name);
            go.transform.SetParent(jet, false);
            var l = go.AddComponent<LineRenderer>();
            l.useWorldSpace = true; l.positionCount = 2;
            l.widthCurve = new AnimationCurve(new Keyframe(0, width), new Keyframe(1, 0));
            l.material = Visuals.Additive(Visuals.Glow, tint);
            l.shadowCastingMode = ShadowCastingMode.Off; l.receiveShadows = false;
            return l;
        }
    }

    internal enum MineState { Attached, Flying, Resting, Falling, Gone }

    internal class Mine
    {
        public Transform T;
        public SphereCollider C;
        public Renderer[] R;
        public Material[][] Own;
        public Vector3 Socket;               // its hole, in the spinner's frame
        public Vector3 OutLocal;             // its outward axis, in its own frame
        public double Lat, Lon, Alt, StartLat, StartLon, StartAlt;
        public Quaternion BodyRot;           // its rotation relative to the body's
        public MineState State;
        public float FallSpeed;
        public Vector3 World;                // where it is this frame
        public Transform Halo;
        public LineRenderer Beam;
        public bool Cloaked;
        public int[] Chain;
    }

    /// <summary>The mines one minefield has thrown, in the world. Outlives its core (the mines fall).</summary>
    internal class Field
    {
        readonly ModuleFFWMinefield owner;
        readonly List<Mine> mines = new List<Mine>();
        readonly CelestialBody body;
        readonly Vessel vessel;
        readonly string source, weapon, variant;
        readonly float trigger, tnt, beamDamage, beamWidth;
        readonly string model, sound;
        readonly int pen;
        readonly Color colour;
        readonly float restMin, restMax, throwSeconds;
        readonly string faceMaterial;
        float thrownAt, nextBeamTick;
        bool armed;
        internal bool Orphaned, Cloaked;
        Material cloakMat, beamMat;
        internal MirrorSet MirrorFaces;       // (the Mirrorball's mirror faces: the core keeps it up to date while it lives)
        float nextProbe;
        List<(Renderer r, Material[] m)> coreHidden;
        Vector3 lastCore;

        public int Alive { get { int n = 0; foreach (Mine m in mines) if (m.State == MineState.Resting || m.State == MineState.Flying) n++; return n; } }

        public Field(ModuleFFWMinefield o)
        {
            owner = o; vessel = o.vessel; body = o.vessel.mainBody;
            source = string.IsNullOrEmpty(o.sourceName) ? o.vessel.vesselName : o.sourceName;
            weapon = o.part.partInfo.title; variant = o.variant;
            trigger = o.triggerRadius; tnt = o.mineTnt; model = o.mineBlastModel; sound = o.mineBlastSound;
            beamDamage = o.beamDamage; beamWidth = o.beamWidth;
            pen = o.pen; colour = o.colour; restMin = o.restMin; restMax = o.restMax; throwSeconds = o.throwSeconds;
            faceMaterial = o.faceMaterial;
            MirrorFaces = o.mirror; o.mirrorHandedOver = MirrorFaces != null;
            Collect(o.part, o.minePrefix);
            Mines.Add(this);
        }

        bool Mirror => variant == "mirror";
        bool Cloak => variant == "cloak";

        Vector3 Core => !Orphaned && owner != null && owner.spinner != null ? (lastCore = owner.spinner.position) : lastCore;

        void Collect(Part p, string prefix)
        {
            for (int i = 0; i < 1000; i++)
            {
                Transform t = p.FindModelTransform(prefix + i.ToString("00"));
                if (t == null) { if (i >= 100) break; continue; }
                var m = new Mine { T = t, R = t.GetComponentsInChildren<Renderer>(), State = MineState.Attached };
                Vector3 c = owner.spinner.position;
                m.Socket = owner.spinner.InverseTransformPoint(t.position);
                Vector3 outward = (t.position - c).sqrMagnitude > 1e-8f ? (t.position - c).normalized : Vector3.up;
                m.OutLocal = t.InverseTransformDirection(outward);
                m.Own = new Material[m.R.Length][];
                for (int k = 0; k < m.R.Length; k++) m.Own[k] = m.R[k].sharedMaterials;
                mines.Add(m);
            }
            if (mines.Count == 0) Log.Warn($"{p.partInfo.title}: no {prefix}NN transforms in the model.");
        }

        /// <summary>Off the core and out into the world, each along its face's outward line.</summary>
        void Detach(Mine m)
        {
            m.T.SetParent(null, true);
            m.C = m.T.gameObject.AddComponent<SphereCollider>();
            m.C.isTrigger = true; m.C.radius = 0.25f;
            m.T.gameObject.layer = 0;
            m.BodyRot = Quaternion.Inverse(body.bodyTransform.rotation) * m.T.rotation;
            Mines.Register(m.C, this, m);
            if (!Mirror && !Cloak) MakeHalo(m);
            if (Mirror) MakeBeam(m);
        }

        public void Throw()
        {
            thrownAt = Time.time;
            var rnd = new System.Random(owner.part.flightID != 0 ? (int)owner.part.flightID : Environment.TickCount);
            Vector3 c = Core;
            foreach (Mine m in mines)
            {
                Vector3 dir = (m.T.position - c).normalized;
                Detach(m);
                body.GetLatLonAlt(m.T.position, out m.StartLat, out m.StartLon, out m.StartAlt);
                double d = MF.RestDistance(rnd.NextDouble(), restMin, restMax);
                Vector3 end = c + dir * (float)d;
                body.GetLatLonAlt(end, out double la, out double lo, out double al);
                double floor = body.TerrainAltitude(la, lo, false) + 15;
                if (al < floor)
                {
                    // (would stop in the ground: shorten its flight, or failing that hold it just above)
                    Vector3 up = (c - (Vector3)body.position).normalized;
                    float down = -Vector3.Dot(dir, up);
                    body.GetLatLonAlt(c, out _, out _, out double coreAlt);
                    if (down > 0.05f) { d = Math.Max(2, (coreAlt - floor) / down); end = c + dir * (float)d; body.GetLatLonAlt(end, out la, out lo, out al); }
                    floor = body.TerrainAltitude(la, lo, false) + 15;
                    if (al < floor) al = floor;
                }
                m.Lat = la; m.Lon = lo; m.Alt = al;
                m.State = MineState.Flying;
            }
            owner.part.ResetModelRenderersCache();
            Log.Info($"{owner.part.partInfo.title}: {mines.Count} mines out.");
        }

        public void Restore(List<double[]> lla, List<bool> alive)
        {
            for (int i = 0; i < mines.Count; i++)
            {
                Mine m = mines[i];
                Detach(m);
                if (i < lla.Count) { m.Lat = lla[i][0]; m.Lon = lla[i][1]; m.Alt = lla[i][2]; }
                m.StartLat = m.Lat; m.StartLon = m.Lon; m.StartAlt = m.Alt;
                m.State = MineState.Resting;
                if (i >= alive.Count || !alive[i]) Kill(m, false);
            }
            owner.part.ResetModelRenderersCache();
            Arm(false);
        }

        /// <summary>The mines are in place. (animate: the Cloaker's ripple plays; not when it's reloaded already cloaked.)</summary>
        public void Arm(bool animate = true)
        {
            armed = true;
            foreach (Mine m in mines) if (m.State == MineState.Flying) m.State = MineState.Resting;
            if (Cloak) SetCloak(true, animate);
            if (Mirror) Rechain();
        }

        public string Pack()
        {
            var lla = new List<double[]>(); var alive = new List<bool>();
            foreach (Mine m in mines) { lla.Add(new[] { m.Lat, m.Lon, m.Alt }); alive.Add(m.State == MineState.Resting || m.State == MineState.Flying); }
            return MF.Pack(lla, alive);
        }

        /// <summary>The core is gone: the mines drop, inert (and visible again).</summary>
        public void Orphan()
        {
            Orphaned = true;
            if (Cloaked) SetCloak(false);
            foreach (Mine m in mines)
                if (m.State == MineState.Flying || m.State == MineState.Resting)
                {
                    body.GetLatLonAlt(m.World, out m.Lat, out m.Lon, out m.Alt);
                    m.State = MineState.Falling;
                    if (m.Beam != null) m.Beam.enabled = false;
                }
            Log.Info($"{weapon}: core destroyed; its mines fall.");
        }

        // ---- Every frame ----

        public bool Done => Orphaned && Alive == 0 && !mines.Exists(m => m.State == MineState.Falling);

        static readonly List<(Behaviour fx, System.Reflection.PropertyInfo t)> blasts = new List<(Behaviour, System.Reflection.PropertyInfo)>();

        public void FixedTick(float dt)
        {
            Place();
            if (Orphaned) { Fall(dt); return; }
            // Explosions near a mine wreck it (its own neighbours' blasts excepted).
            Bda.LiveExplosions(blasts);
            foreach (var (fx, _) in blasts)
            {
                if (fx == null || !(fx is MonoBehaviour)) continue;
                float r = Bda.ExplosionRange(fx);
                if (r <= 0) continue;
                Vector3 at = fx.transform.position;
                if (Mines.OwnBlast(at)) continue;
                float r2 = r * r;
                foreach (Mine m in mines)
                    if ((m.State == MineState.Resting || m.State == MineState.Flying) && (m.World - at).sqrMagnitude < r2) Kill(m, true);
            }
            if (!armed) return;
            if (Mirror) Beams();
            else Proximity(dt);
        }

        void Place()
        {
            Quaternion br = body.bodyTransform.rotation;
            float t = Time.time - thrownAt;
            Vector3 c = Core;
            foreach (Mine m in mines)
            {
                if (m.State == MineState.Gone || m.State == MineState.Attached) continue;
                Vector3 end = body.GetWorldSurfacePosition(m.Lat, m.Lon, m.Alt);
                if (m.State == MineState.Flying)
                {
                    Vector3 start = body.GetWorldSurfacePosition(m.StartLat, m.StartLon, m.StartAlt);
                    float d = (end - start).magnitude;
                    float f = d > 0.01f ? (float)(MF.Flown(d, throwSeconds, t) / d) : 1;
                    m.World = Vector3.Lerp(start, end, f);
                    m.T.rotation = br * m.BodyRot * Quaternion.AngleAxis(t * 90, m.OutLocal);
                    if (Mirror) TurnToCore(m, c, Mathf.Clamp01(f));
                }
                else
                {
                    m.World = end;
                    m.T.rotation = br * m.BodyRot;
                    if (Mirror && m.State == MineState.Resting) TurnToCore(m, c, 1);
                }
                m.T.position = m.World;
            }
        }

        void TurnToCore(Mine m, Vector3 core, float k)
        {
            Vector3 to = core - m.World;
            if (to.sqrMagnitude < 1e-4f) return;
            Vector3 cur = m.T.TransformDirection(m.OutLocal);
            Quaternion face = Quaternion.FromToRotation(cur, to.normalized) * m.T.rotation;
            m.T.rotation = Quaternion.Slerp(m.T.rotation, face, k);
        }

        void Fall(float dt)
        {
            foreach (Mine m in mines)
            {
                if (m.State != MineState.Falling) continue;
                Vector3d g = FlightGlobals.getGeeForceAtPosition(m.World);
                m.FallSpeed = Mathf.Min(m.FallSpeed + (float)g.magnitude * dt, 60);
                m.Alt -= m.FallSpeed * dt;
                if (m.Alt <= body.TerrainAltitude(m.Lat, m.Lon, false) + 0.2) Kill(m, false);
            }
        }

        // ---- Proximity: any craft within trigger range of a mine sets it off ----

        readonly Dictionary<Vessel, float> radii = new Dictionary<Vessel, float>();

        void Proximity(float dt)
        {
            Vector3 c = Core;
            radii.Clear();
            foreach (Vessel v in FlightGlobals.VesselsLoaded)
            {
                if (v == null || v == vessel || v.packed || v.parts == null || v.parts.Count == 0) continue;
                Vector3 com = v.CoM;
                Vector3 step = (Vector3)v.srf_velocity * dt;
                float radius = 1;
                foreach (Part p in v.parts) if (p != null) radius = Mathf.Max(radius, (p.transform.position - com).magnitude + 2);
                if ((com - c).magnitude > restMax + radius + trigger + step.magnitude + 20) continue;
                double[] a = V(com - step), b = V(com);
                float reach = radius + trigger;
                foreach (Mine m in mines)
                {
                    if (m.State != MineState.Resting) continue;
                    if (MF.SegmentDist2(V(m.World), a, b, out _) > reach * reach) continue;
                    if (Touches(v, m.World, step)) { Detonate(m, v); break; }
                }
            }
        }

        bool Touches(Vessel v, Vector3 mine, Vector3 step)
        {
            int n = Mathf.Clamp(Mathf.CeilToInt(step.magnitude / 2), 1, 12);
            float t2 = trigger * trigger;
            foreach (Part p in v.parts)
            {
                if (p == null) continue;
                foreach (Collider col in p.GetComponentsInChildren<Collider>())
                {
                    if (col == null || !col.enabled || col.isTrigger) continue;
                    Bounds bd = col.bounds;
                    for (int s = 0; s <= n; s++)
                    {
                        Vector3 q = mine + step * (1 - (float)s / n);     // (the mine, in the frame of the part's position s/n of the way through this step)
                        if ((bd.ClosestPoint(q) - q).sqrMagnitude <= t2) return true;
                    }
                }
            }
            return false;
        }

        static double[] V(Vector3 v) => new double[] { v.x, v.y, v.z };

        void Detonate(Mine m, Vessel by)
        {
            Vector3 at = m.World;
            Kill(m, false);
            Mines.NoteBlast(at);
            Bda.WithPenetration(pen, () => Bda.CreateExplosion(at, tnt, model, sound, source, weapon + " mine"));
            Log.Info($"{weapon}: a mine went off by {by.vesselName}.");
        }

        public void Kill(Mine m, bool shot)
        {
            if (m.State == MineState.Gone) return;
            bool wasLive = m.State == MineState.Resting || m.State == MineState.Flying;
            m.State = MineState.Gone;
            if (shot) Visuals.Sparkle(m.World, 14, colour, 0.15f, 6);
            if (m.C != null) Mines.Unregister(m.C);
            if (m.T != null) UnityEngine.Object.Destroy(m.T.gameObject);
            if (m.Beam != null) UnityEngine.Object.Destroy(m.Beam.gameObject);
            m.T = null; m.Beam = null; m.Halo = null;
            if (wasLive && !Orphaned && owner != null)
            {
                owner.Save();
                if (Mirror && armed) Rechain();
            }
        }

        // ---- The Mirrorball's lasers ----

        void Rechain()
        {
            var live = new List<Mine>();
            foreach (Mine m in mines) if (m.State == MineState.Resting) live.Add(m);
            var pts = new List<double[]>();
            foreach (Mine m in live) pts.Add(V(body.GetWorldSurfacePosition(m.Lat, m.Lon, m.Alt)));
            int[][] ch = MF.Chains(pts);
            foreach (Mine m in mines) m.Chain = null;
            for (int i = 0; i < live.Count; i++) live[i].Chain = new[] { mines.IndexOf(live[ch[i][0]]), ch[i][1] < 0 ? -1 : mines.IndexOf(live[ch[i][1]]), ch[i][2] < 0 ? -1 : mines.IndexOf(live[ch[i][2]]) };
        }

        readonly List<Vector3> path = new List<Vector3>(4);

        void Beams()
        {
            if (owner == null || owner.IsSpinning) return;        // (the lasers come on once the core has stopped)
            bool tick = Time.time >= nextBeamTick;
            if (tick) nextBeamTick = Time.time + 0.1f;
            foreach (Mine m in mines)
            {
                if (m.State != MineState.Resting || m.Beam == null || m.Chain == null || owner == null || owner.spinner == null) continue;
                path.Clear();
                path.Add(owner.spinner.TransformPoint(m.Socket));
                foreach (int k in m.Chain) if (k >= 0 && mines[k].State == MineState.Resting) path.Add(mines[k].World); else break;
                m.Beam.positionCount = path.Count;
                for (int i = 0; i < path.Count; i++) m.Beam.SetPosition(i, path[i]);
                if (!tick) continue;
                for (int i = 0; i + 1 < path.Count; i++)
                {
                    Vector3 a = path[i], d = path[i + 1] - a;
                    float len = d.magnitude;
                    if (len < 0.5f) continue;
                    d /= len;
                    if (Physics.Raycast(a + d * 0.3f, d, out RaycastHit hit, len - 0.6f, (1 << 0) | (1 << 17), QueryTriggerInteraction.Ignore))
                    {
                        Part p = hit.collider.GetComponentInParent<Part>();
                        if (p == null || p == owner.part) continue;
                        if (Bda.Penetrates(pen, p)) Bda.AddDamage(p, beamDamage * 0.1f);
                    }
                }
            }
        }

        void MakeBeam(Mine m)
        {
            if (beamMat == null) beamMat = Visuals.Additive(Visuals.White, new Color(colour.r, colour.g, colour.b, 1) * 0.9f);
            var go = new GameObject("FFW mirrorball beam");
            var l = go.AddComponent<LineRenderer>();
            l.useWorldSpace = true; l.positionCount = 0;
            l.widthMultiplier = beamWidth; l.material = beamMat;
            l.shadowCastingMode = ShadowCastingMode.Off; l.receiveShadows = false;
            m.Beam = l;
        }

        public void Tick()
        {
            if (Cloak && Cloaked && !Orphaned) CloakStep();
            if (Mirror && armed && !Orphaned)
            {
                float w = beamWidth * (0.85f + 0.15f * Mathf.Sin(Time.time * 40));
                bool on = owner != null && !owner.IsSpinning;
                foreach (Mine m in mines) if (m.Beam != null) { m.Beam.widthMultiplier = w; m.Beam.enabled = on && m.State == MineState.Resting; }
            }
            Camera cam = Visuals.Camera;
            if (cam == null) return;
            float pulse = 1 + 0.08f * Mathf.Sin(Time.time * 3);
            foreach (Mine m in mines)
                if (m.Halo != null)
                {
                    m.Halo.rotation = cam.transform.rotation;
                    m.Halo.localScale = Vector3.one * 1.1f * pulse / Mathf.Max(1e-3f, m.T.lossyScale.x);
                }
        }

        // ---- Looks ----

        static Texture2D ring;

        /// <summary>The "gravitational distortion": a faint shimmering ring round the mine (no screen copy).</summary>
        void MakeHalo(Mine m)
        {
            if (ring == null) ring = ImpactFlashes.RingTexture();
            var go = new GameObject("FFW mine halo");
            go.transform.SetParent(m.T, false);
            go.AddComponent<MeshFilter>().sharedMesh = Mines.Quad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Mines.HaloMaterial(ring, colour);
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            m.Halo = go.transform;
        }

        // The Cloaker vanishes as the cloaking device does: a band of light ripples out from the core, across the core in
        // 0.8 s and then out through the mines; each thing it passes drops to a faint outline (CloakOverlay's sweep).
        const float CoreRipple = 0.8f, FieldRipple = 2.4f;
        static readonly int WaveId = Shader.PropertyToID("_Wave"), StateId = Shader.PropertyToID("_CloakState");
        float cloakAt = -1, cloakFar;
        List<Renderer> corePending;

        void SetCloak(bool on, bool animate = true)
        {
            if (on == Cloaked) return;
            Cloaked = on;
            ModuleFFWCloak.SetCloaked(vessel, on);
            if (on)
            {
                if (cloakMat == null && FfwShaders.Cloak != null)
                {
                    cloakMat = new Material(FfwShaders.Cloak);
                    cloakMat.SetColor("_Color", new Color(0.45f, 0.7f, 1, 1));
                    cloakMat.SetVector(StateId, new Vector4(1, 0.25f, 0, 0));
                    cloakMat.SetVector(WaveId, new Vector4(0, 0, 0, -1));
                }
                coreHidden = new List<(Renderer, Material[])>();
                corePending = new List<Renderer>();
                if (owner != null && owner.part != null)
                    foreach (Renderer r in owner.part.FindModelComponents<Renderer>()) if (r != null && !r.name.StartsWith("FFW ")) corePending.Add(r);
                Vector3 c = Core;
                cloakFar = 2;
                foreach (Mine m in mines) if (m.State == MineState.Resting) cloakFar = Mathf.Max(cloakFar, (m.World - c).magnitude + 2);
                cloakAt = animate ? Time.time : -1000;
                CloakStep();
            }
            else if (coreHidden != null)
            {
                foreach (var (r, ms) in coreHidden) if (r != null) { r.sharedMaterials = ms; r.enabled = true; }
                coreHidden = null; corePending = null;
                foreach (Mine m in mines) m.Cloaked = false;
                cloakAt = -1;
            }
        }

        float Wave(float t) => t < CoreRipple ? 1.5f * t / CoreRipple : 1.5f + (cloakFar - 1.5f) * Mathf.Clamp01((t - CoreRipple) / FieldRipple);

        /// <summary>The ripple's progress: everything it has reached is hidden behind the outline.</summary>
        void CloakStep()
        {
            if (!Cloaked || coreHidden == null) return;
            float t = Time.time - cloakAt;
            bool rippling = t < CoreRipple + FieldRipple;
            float wave = rippling ? Wave(t) : float.MaxValue;
            Vector3 c = Core;
            if (corePending != null)
                for (int i = corePending.Count - 1; i >= 0; i--)
                {
                    Renderer r = corePending[i];
                    if (r == null) { corePending.RemoveAt(i); continue; }
                    if ((r.bounds.center - c).magnitude <= wave) { Hide(r); corePending.RemoveAt(i); }
                }
            foreach (Mine m in mines)
            {
                if (m.Cloaked || m.R == null || (m.State != MineState.Resting && m.State != MineState.Flying)) continue;
                if ((m.World - c).magnitude > wave) continue;
                foreach (Renderer r in m.R) if (r != null) Hide(r);
                m.Cloaked = true;
                if (rippling) Visuals.Sparkle(m.World, 5, new Color(0.45f, 0.7f, 1, 1), 0.12f, 2);
            }
            if (cloakMat != null)
            {
                cloakMat.SetVector(WaveId, rippling ? new Vector4(c.x, c.y, c.z, wave) : new Vector4(0, 0, 0, -1));
                cloakMat.SetVector(StateId, rippling ? new Vector4(1, 0.6f, 1, 0) : new Vector4(1, 0.25f, 0, 0));
            }
        }

        void Hide(Renderer r)
        {
            coreHidden.Add((r, r.sharedMaterials));
            if (cloakMat == null) { r.enabled = false; return; }
            var ms = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < ms.Length; i++) ms[i] = cloakMat;
            r.sharedMaterials = ms;
        }

        public void Dispose()
        {
            if (Cloaked) ModuleFFWCloak.SetCloaked(vessel, false);
            foreach (Mine m in mines)
            {
                if (m.C != null) Mines.Unregister(m.C);
                if (m.State != MineState.Attached && m.T != null) UnityEngine.Object.Destroy(m.T.gameObject);
                if (m.Beam != null) UnityEngine.Object.Destroy(m.Beam.gameObject);
            }
            mines.Clear();
            MirrorFaces?.Dispose(); MirrorFaces = null;
            if (cloakMat != null) UnityEngine.Object.Destroy(cloakMat);
            if (beamMat != null) UnityEngine.Object.Destroy(beamMat);
        }
    }

    /// <summary>
    /// The Mirrorball's mirror faces and their reflections. FFW renders its own cubemap from the core: a hidden camera,
    /// one face a frame, seeing craft, the ground, the water and the other mines. FFW's mirror shader reads it directly;
    /// TexturesUnlimited's (without the FFW shader bundle) gets it through a reflection probe showing it. KSP's own probe
    /// sees only scenery, and is often off.
    /// </summary>
    internal class MirrorSet
    {
        static readonly int CubeId = Shader.PropertyToID("_Cube");
        readonly Material mat;
        readonly List<Renderer> renderers = new List<Renderer>();
        readonly string who;
        RenderTexture cube;
        Camera cam;
        ReflectionProbe probe;
        int face;

        public MirrorSet(string who)
        {
            this.who = who;
            mat = new Material(Mines.MirrorMaterial()) { name = "FFW mirror" };
            if (mat.HasProperty(CubeId)) mat.SetTexture(CubeId, Cube());
        }

        RenderTexture Cube()
        {
            if (cube != null) return cube;
            cube = new RenderTexture(256, 256, 16, RenderTextureFormat.ARGB32)
            {
                dimension = TextureDimension.Cube, useMipMap = true, autoGenerateMips = true, name = "FFW mirrorball reflections"
            };
            cube.Create();
            return cube;
        }

        /// <summary>Every material whose name starts with faceMaterial becomes the mirror.</summary>
        public void Apply(IEnumerable<Renderer> rs, string faceMaterial)
        {
            int n = 0;
            foreach (Renderer r in rs)
            {
                if (r == null) continue;
                Material[] ms = r.sharedMaterials;
                bool changed = false;
                for (int j = 0; j < ms.Length; j++)
                    if (ms[j] != null && (ms[j].name.StartsWith(faceMaterial) || ms[j].name.StartsWith("FFW mirror"))) { ms[j] = mat; changed = true; n++; }   // (a copied part: its original's mirror)
                if (!changed) continue;
                r.sharedMaterials = ms;
                r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
                renderers.Add(r);
            }
            Log.Info($"{who}: {n} mirror faces ({mat.shader.name}){(n == 0 ? $": no '{faceMaterial}' material on the model" : "")}.");
        }

        /// <summary>One more face of the cubemap, seen from <paramref name="at"/>.</summary>
        public void Render(Vector3 at, CelestialBody body, Transform holder, float size)
        {
            if (cam == null)
            {
                var go = new GameObject("FFW mirrorball camera");
                cam = go.AddComponent<Camera>();
                cam.enabled = false;
                cam.renderingPath = RenderingPath.Forward;
                cam.nearClipPlane = 0.8f;                  // (outside the core itself)
                cam.farClipPlane = 60000;
                cam.cullingMask = (1 << 0) | (1 << 4) | (1 << 15) | (1 << 17);
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.allowHDR = false; cam.allowMSAA = false;
                if (!mat.HasProperty(CubeId) && holder != null)
                {
                    var pg = new GameObject("FFW mirrorball probe");
                    pg.transform.SetParent(holder, false);
                    probe = pg.AddComponent<ReflectionProbe>();
                    probe.mode = ReflectionProbeMode.Custom;
                    probe.customBakedTexture = Cube();
                    probe.size = Vector3.one * size;
                    probe.importance = 2;
                    foreach (Renderer r in renderers) if (r != null) r.probeAnchor = probe.transform;
                }
            }
            cam.transform.position = at;
            cam.backgroundColor = Sky(at, body);
            try { cam.RenderToCubemap(Cube(), 1 << face); }
            catch (Exception e) { Log.Warn("Mirrorball reflections failed: " + e.Message); UnityEngine.Object.Destroy(cam.gameObject); cam = null; return; }
            face = (face + 1) % 6;
        }

        /// <summary>A plain sky colour behind the reflections: blue by day low in an atmosphere, darker with height and at
        /// night; a neutral grey in the editor.</summary>
        static Color Sky(Vector3 at, CelestialBody body)
        {
            if (HighLogic.LoadedSceneIsEditor) return new Color(0.45f, 0.47f, 0.5f);
            ReflectionProbe stock = FlightCamera.fetch != null && FlightCamera.fetch.reflectionProbe != null ? FlightCamera.fetch.reflectionProbe.probeComponent : null;
            if (stock != null && stock.enabled && stock.backgroundColor.maxColorComponent > 0.01f) return stock.backgroundColor;
            if (body == null || !body.atmosphere) return Color.black;
            body.GetLatLonAlt(at, out _, out _, out double alt);
            double p = body.GetPressure(alt) / body.atmospherePressureSeaLevel;
            CelestialBody sun = Planetarium.fetch != null ? Planetarium.fetch.Sun : null;
            float day = 1;
            if (sun != null) day = Mathf.Clamp01(Vector3.Dot((at - (Vector3)body.position).normalized, ((Vector3)(sun.position - body.position)).normalized) * 3 + 0.4f);
            return Color.Lerp(Color.black, new Color(0.42f, 0.6f, 0.85f), (float)Math.Sqrt(Math.Max(0, Math.Min(1, p))) * day);
        }

        public void Dispose()
        {
            if (probe != null) UnityEngine.Object.Destroy(probe.gameObject);
            if (cam != null) UnityEngine.Object.Destroy(cam.gameObject);
            if (cube != null) { cube.Release(); UnityEngine.Object.Destroy(cube); }
            if (mat != null) UnityEngine.Object.Destroy(mat);
            probe = null; cam = null; cube = null;
        }
    }

    /// <summary>Every minefield in the scene, run each step; and the shared bits (bullet hits, own blasts, materials).</summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class Mines : MonoBehaviour
    {
        static readonly List<Field> fields = new List<Field>();
        static readonly Dictionary<Collider, (Field f, Mine m)> byCollider = new Dictionary<Collider, (Field, Mine)>();
        static readonly List<(Vector3 at, float t)> ownBlasts = new List<(Vector3, float)>();
        static Mesh quad;
        static Material halo, mirror;

        internal static Mesh Quad => quad != null ? quad : (quad = Visuals.Quad());

        internal static void Add(Field f) { if (!fields.Contains(f)) fields.Add(f); }
        internal static void Remove(Field f) { fields.Remove(f); f.Dispose(); }
        internal static void Register(Collider c, Field f, Mine m) => byCollider[c] = (f, m);
        internal static void Unregister(Collider c) => byCollider.Remove(c);

        /// <summary>A bullet hit this collider: if it's a mine, it's destroyed (true).</summary>
        internal static bool BulletStruck(Collider c)
        {
            if (c == null || !byCollider.TryGetValue(c, out var fm)) return false;
            fm.f.Kill(fm.m, true);
            return true;
        }

        internal static void NoteBlast(Vector3 at) => ownBlasts.Add((at, Time.time));

        internal static bool OwnBlast(Vector3 at)
        {
            foreach (var b in ownBlasts) if (Time.time - b.t < 4 && (b.at - at).sqrMagnitude < 4) return true;
            return false;
        }

        internal static Material HaloMaterial(Texture tex, Color c)
        {
            if (halo == null) halo = Visuals.Additive(tex, new Color(c.r, c.g, c.b, 1) * 0.07f);
            return halo;
        }

        /// <summary>The Mirrorball's mirror faces: FFW's own mirror shader (in the shader bundle); without it,
        /// TexturesUnlimited's metallic shader when that's installed; polished steel otherwise.</summary>
        internal static Material MirrorMaterial()
        {
            if (mirror != null) return mirror;
            FfwShaders.Load();
            if (FfwShaders.Mirror != null)
            {
                mirror = new Material(FfwShaders.Mirror) { name = "FFW mirror (FFW)" };
                Log.Info("Mirrorball: FFW mirror shader, reflecting its own cubemap.");
                return mirror;
            }
            Shader tu = null;
            foreach (var la in AssemblyLoader.loadedAssemblies)
                if (la.name == "TexturesUnlimited")
                {
                    try
                    {
                        Type t = la.assembly.GetType("KSPShaderTools.TexturesUnlimitedLoader");
                        tu = t?.GetMethod("getShader", new[] { typeof(string) })?.Invoke(null, new object[] { "TU/Metallic" }) as Shader;
                    }
                    catch (Exception e) { Log.Warn("TexturesUnlimited's shader lookup failed: " + (e.InnerException ?? e).Message); }
                    if (tu == null) tu = GameDatabase.Instance.databaseShaders.Find(s => s != null && s.name == "TU/Metallic");
                    break;
                }
            if (tu != null && tu.isSupported)
            {
                mirror = new Material(tu) { name = "FFW mirror (TU)" };
                mirror.SetTexture("_MainTex", Texture2D.whiteTexture);
                mirror.SetTexture("_MetallicGlossMap", Texture2D.whiteTexture);
                mirror.SetColor("_Color", new Color(0.95f, 0.95f, 0.95f, 1));
                mirror.SetFloat("_Metal", 1);
                mirror.SetFloat("_Smoothness", 1);
                mirror.SetFloat("_Opacity", 1);
                mirror.SetColor("_EmissiveColor", Color.black);
                Log.Info("Mirrorball: TexturesUnlimited mirrors.");
            }
            else
            {
                Shader s = Shader.Find("KSP/Specular") ?? Shader.Find("KSP/Diffuse");
                mirror = new Material(s) { name = "FFW mirror (steel)" };
                mirror.SetColor("_Color", new Color(0.78f, 0.8f, 0.83f, 1));
                if (mirror.HasProperty("_SpecColor")) mirror.SetColor("_SpecColor", Color.white);
                if (mirror.HasProperty("_Shininess")) mirror.SetFloat("_Shininess", 0.95f);
                Log.Info("Mirrorball: no TexturesUnlimited; polished steel.");
            }
            return mirror;
        }

        void FixedUpdate()
        {
            float dt = TimeWarp.fixedDeltaTime;
            ownBlasts.RemoveAll(b => Time.time - b.t > 4);
            for (int i = fields.Count - 1; i >= 0; i--)
            {
                Field f = fields[i];
                try { f.FixedTick(dt); }
                catch (Exception e) { Log.Error("Minefield step failed: " + e); Remove(f); continue; }
                if (f.Done) Remove(f);
            }
        }

        void Update()
        {
            for (int i = fields.Count - 1; i >= 0; i--)
            {
                try { fields[i].Tick(); }
                catch (Exception e) { Log.Error("Minefield update failed: " + e); Remove(fields[i]); }
            }
        }

        void OnDestroy()
        {
            foreach (Field f in fields.ToArray()) f.Dispose();
            fields.Clear(); byCollider.Clear(); ownBlasts.Clear();
        }
    }
}
