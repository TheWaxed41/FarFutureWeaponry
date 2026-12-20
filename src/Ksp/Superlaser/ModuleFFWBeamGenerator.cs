using System;
using System.Collections.Generic;
using UnityEngine;
using FarFutureWeaponry.Core;
using Random = UnityEngine.Random;

namespace FarFutureWeaponry
{
    /// <summary>
    /// A superlaser beam generator: one tributary beam. Every physics frame its beam is traced through the ship
    /// (Core/Superlaser.cs) from the generator's mouth, by where the other superlaser parts lie and which way they face.
    /// It fires while the targeting array its beam reaches is firing (a BDArmory weapon: by hand or the weapon manager),
    /// or while "Fire beam" is on (any build: to test it, or with no array). Then:
    ///  - its charge comes from the capacitor banks a power conduit links to it (a bank with no conduit overloads and
    ///    explodes; no charge, no beam);
    ///  - its front moves slowly through the ship (<see cref="beamSpeed"/>), lighting each part it passes; out of the
    ///    ship it reaches its target at once;
    ///  - flux dampeners burn Graviolium while it's on; too few and the ship shakes and small parts break off, none and
    ///    the ship is torn apart (as by a weaker K.R.A.K.E.N. missile);
    ///  - a crystal too weak for it shatters; a shaft without its containment coils overheats and breaks; a part in its
    ///    way is burned through; without focusing coils it sprays out of the generator in a wide, destructive cone;
    ///  - after <see cref="maxFireSeconds"/> on it overheats and shuts down for <see cref="cooldownSeconds"/>.
    /// In the editor its path is drawn and its state shown, so the parts can be lined up.
    /// </summary>
    public class ModuleFFWBeamGenerator : PartModule, IFFWActivity
    {
        [KSPField] public float basePower = 20000;
        [KSPField] public float beamSpeed = 10;            // m/s through the ship
        [KSPField] public float maxFireSeconds = 10;
        [KSPField] public float cooldownSeconds = 100;       // with no radiators: each radiatorKW of working radiators cools it that much faster again
        [KSPField] public float radiatorKW = 500;
        // With SystemHeat (its ModuleSystemHeat on the part, moduleID systemHeatModuleID): firing puts heat into the
        // part's loop (heatKWPerPower kW per unit of power) at outletTemperature, with no time limit; it shuts down when
        // the loop reaches shutdownTemperature, and can fire again once it's down to restartTemperature.
        [KSPField] public string systemHeatModuleID = "superlaser";
        [KSPField] public float heatKWPerPower = 0.025f;
        [KSPField] public float outletTemperature = 1000;
        [KSPField] public float shutdownTemperature = 1300;
        [KSPField] public float restartTemperature = 900;
        [KSPField] public float soundVolume = 1;
        [KSPField] public float impactSeconds = 0.15f;       // a blast where it hits every so often ...
        [KSPField] public float impactTntPerPower = 0.000007f; // ... of this much TNT (kg) per unit of power
        [KSPField] public float scorchPerRootPower = 0.012f; // the burn it leaves on the ground: m across per root of its power
        [KSPField] public float warpStrength = 0.1f;         // the gravitational warp round its parts with no dampeners (VFX Reconfigured)
        [KSPField] public float chargePerPower = 0.001f;   // BeamCharge a second per unit of power
        [KSPField] public float damagePerPower = 0.5f;     // BDArmory damage a second per unit of power
        [KSPField] public float range = 30000;
        [KSPField] public float coneAngle = 25;            // degrees, unfocused
        [KSPField] public float coneRange = 400;
        [KSPField] public float shaftMeltSeconds = 6;      // an uncontained shaft melts in this long
        [KSPField] public float burnSeconds = 0.6f;        // a part in its way burns through in this long
        [KSPField] public float shakeAccel = 6;            // m/s^2 on every part with no dampeners at all short
        [KSPField] public float smallPartMass = 0.1f;      // t: the parts that break off when it shakes
        [KSPField] public string defaultColor = "200, 235, 255, 255";
        [KSPField] public float widthPerPower = 0.00001f;  // the beam's width: m per unit of power ...
        [KSPField] public float maxWidth = 3;              // ... up to this

        [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Beam")] public string beamState = "";
        [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Power")] public string powerState = "";
        [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Dampeners")] public string dampState = "";
        [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Charge")] public string chargeState = "";
        [KSPField(guiActive = true, guiName = "Heat")] public string heatState = "";
        [KSPField(isPersistant = true)] public float heat;
        [KSPField(isPersistant = true)] public bool overheated;

        readonly BeamTuning tu = new BeamTuning();
        BeamTrace trace;
        readonly List<Part> idPart = new List<Part>();
        readonly List<BeamPart> models = new List<BeamPart>();
        readonly Dictionary<int, ModuleFFWCrystalChamber> chambers = new Dictionary<int, ModuleFFWCrystalChamber>();
        ModuleFFWBeamPart self;
        bool manual, active, tornApart, toldShort;
        float front, nextShakeBreak, nextEditorTrace;
        readonly HashSet<int> broken = new HashSet<int>();
        readonly Dictionary<Part, float> burning = new Dictionary<Part, float>();
        LineRenderer inner, outer, path;
        Material beamMat, pathMat;
        Color colour;

        public float Activity => active ? 1 : 0;
        public float LastEvent => -1;

        public override void OnStart(StartState state)
        {
            tu.BeamSpeed = beamSpeed; tu.MaxFireSeconds = maxFireSeconds; tu.CooldownSeconds = cooldownSeconds;
            tu.RadiatorKW = radiatorKW; tu.HeatKWPerPower = heatKWPerPower;
            self = part.FindModuleImplementing<ModuleFFWBeamPart>();
            Fields[nameof(heatState)].guiActive = HighLogic.LoadedSceneIsFlight;
            if (HighLogic.LoadedSceneIsFlight)
            {
                Bda.Init();
                int n = 0; if (vessel != null) foreach (Part p in vessel.parts) if (p.FindModuleImplementing<ModuleFFWBeamPart>() != null) n++;
                Log.Info($"superlaser: generator on {vessel?.vesselName}: {n} beam part(s) in {vessel?.parts.Count}");
            }
            colour = Rgba.Parse(defaultColor, new Rgba(0.8f, 0.92f, 1, 1)).ToColor();
            heatLoop = SystemHeatLink.Find(part, systemHeatModuleID);
            if (heatLoop != null) Log.Info($"superlaser: {part.partInfo?.name} heats SystemHeat loop module {systemHeatModuleID}");
            if (HighLogic.LoadedSceneIsFlight)
            {
                hum = Sound("superlaserLoop", true, 40);
                shots = Sound(null, false, 40);
            }
        }

        // ---- Sound ----

        AudioSource hum, shots, sizzle;
        GameObject sizzleGo;
        float humLevel;

        AudioSource Sound(string clip, bool loop, float near, GameObject on = null)
        {
            var a = (on ?? part.gameObject).AddComponent<AudioSource>();
            a.clip = clip != null ? GameDatabase.Instance.GetAudioClip("FarFutureWeaponry/Sounds/" + clip) : null;
            a.loop = loop; a.playOnAwake = false; a.spatialBlend = 1; a.dopplerLevel = 0;
            a.rolloffMode = AudioRolloffMode.Logarithmic; a.minDistance = near; a.maxDistance = 8000;
            a.volume = 0;
            return a;
        }

        void Play(string clip, float volume = 1)
        {
            if (shots == null) return;
            AudioClip c = GameDatabase.Instance.GetAudioClip("FarFutureWeaponry/Sounds/" + clip);
            if (c != null) shots.PlayOneShot(c, volume * soundVolume * GameSettings.SHIP_VOLUME);
        }

        void Sounds()
        {
            if (hum == null) return;
            humLevel = Mathf.MoveTowards(humLevel, active ? 1 : 0, Time.deltaTime * (active ? 1.5f : 2.5f));
            hum.volume = humLevel * 0.8f * soundVolume * GameSettings.SHIP_VOLUME;
            hum.pitch = 0.85f + 0.2f * humLevel + Mathf.Clamp01((float)(trace?.Power ?? 0) / 400000f) * -0.15f;
            if (humLevel > 0 && !hum.isPlaying && hum.clip != null) hum.Play();
            if (humLevel <= 0 && hum.isPlaying) hum.Stop();
            if (shots != null) shots.volume = 1;
            bool hitting = active && outsideHit;
            if (hitting && sizzle == null)
            {
                sizzleGo = new GameObject("FFW superlaser impact sound");
                sizzle = Sound("superlaserSizzle", true, 60, sizzleGo);
            }
            if (sizzle != null)
            {
                sizzleGo.transform.position = outTo;
                sizzle.volume = Mathf.MoveTowards(sizzle.volume, hitting ? 0.9f * soundVolume * GameSettings.SHIP_VOLUME : 0, Time.deltaTime * 3);
                if (sizzle.volume > 0 && !sizzle.isPlaying && sizzle.clip != null) sizzle.Play();
                if (sizzle.volume <= 0 && sizzle.isPlaying) sizzle.Stop();
            }
        }

        public override string GetInfo() =>
            $"Generates one tributary beam.\nBase power: {basePower:N0}\nBeam speed through the ship: {beamSpeed:0.#} m/s\n" +
            $"Fires up to {maxFireSeconds:0} s, then cools for {cooldownSeconds:0} s (faster with radiators: x2 per {radiatorKW:0} kW).\n" +
            "With SystemHeat: heats its loop instead, and fires as long as the loop keeps it under " + $"{shutdownTemperature:0} K.\nDraws {chargePerPower * 1000:0.##} BeamCharge/s per 1000 power from linked capacitor banks.";

        // ---- Control ----

        [KSPEvent(guiActive = true, guiName = "Fire beam")]
        public void ToggleFire() { manual = !manual; Events[nameof(ToggleFire)].guiName = manual ? "Stop beam" : "Fire beam"; }
        [KSPAction("Fire beam (toggle)")] public void ActToggle(KSPActionParam p) => ToggleFire();
        [KSPAction("Start beam")] public void ActStart(KSPActionParam p) { if (!manual) ToggleFire(); }
        [KSPAction("Stop beam")] public void ActStop(KSPActionParam p) { if (manual) ToggleFire(); }

        // ---- The trace ----

        List<Part> ShipParts()
        {
            if (HighLogic.LoadedSceneIsEditor) return EditorLogic.fetch != null && EditorLogic.fetch.ship != null ? EditorLogic.fetch.ship.parts : null;
            return vessel != null ? vessel.parts : null;
        }

        BeamTrace Retrace()
        {
            idPart.Clear(); models.Clear(); chambers.Clear();
            List<Part> parts = ShipParts();
            if (parts == null || self == null) return null;
            BeamPart gen = null;
            foreach (Part p in parts)
            {
                if (p == null) continue;
                ModuleFFWBeamPart bp = p.FindModuleImplementing<ModuleFFWBeamPart>();
                if (bp == null) continue;
                int id = idPart.Count;
                BeamPart m = bp.Model(id);
                if (p == part) { m.BasePower = basePower; gen = m; }
                ModuleFFWCrystalChamber ch = bp.Kind == BeamPartKind.Chamber ? p.FindModuleImplementing<ModuleFFWCrystalChamber>() : null;
                if (ch != null)
                {
                    chambers[id] = ch;
                    ModuleFFWCrystal c = ch.Holds;
                    if (c != null) { m.CrystalMultiplier = c.multiplier; m.CrystalMaxPower = c.maxPower; }
                }
                idPart.Add(p); models.Add(m);
            }
            BeamTrace t = gen != null ? Superlaser.Trace(gen, models, tu) : null;
            if (t != null && Time.time >= nextClaim)
            {
                // (its own parts take its crystal's colour)
                nextClaim = Time.time + 0.5f;
                trace = t;
                Color c = CrystalColour(SuperlaserTint.Idle);
                SuperlaserTint.Claim(part, c);
                foreach (int id in t.Through) SuperlaserTint.Claim(PartOf(id), c);
                foreach (ModuleFFWCapacitor cap in Linked(out _, claim: c)) SuperlaserTint.Claim(cap.part, c);
            }
            return t;
        }
        float nextClaim;

        /// <summary>The colour of the crystal on its beam's path (one that won't break), or this.</summary>
        Color CrystalColour(Color none)
        {
            if (trace == null) return none;
            foreach (int id in trace.Through)
                if (chambers.TryGetValue(id, out ModuleFFWCrystalChamber ch) && !trace.CrystalsBreaking.Contains(id))
                {
                    ModuleFFWCrystal c = ch.Holds;
                    if (c != null) return c.Colour;
                }
            return none;
        }

        Part PartOf(int id) => id >= 0 && id < idPart.Count ? idPart[id] : null;

        Color BeamColour() => CrystalColour(colour);

        // ---- Capacitors: linked through conduits (attached end to end), banks chained to banks ----

        List<ModuleFFWCapacitor> Linked(out List<ModuleFFWCapacitor> all, Color? claim = null)
        {
            all = new List<ModuleFFWCapacitor>();
            var linked = new List<ModuleFFWCapacitor>();
            List<Part> parts = ShipParts();
            if (parts == null) return linked;
            foreach (Part p in parts) { ModuleFFWCapacitor c = p.FindModuleImplementing<ModuleFFWCapacitor>(); if (c != null) all.Add(c); }
            var seen = new HashSet<Part> { part };
            var queue = new Queue<Part>();
            foreach (Part n in PowerLinks.Neighbours(part)) if (n.FindModuleImplementing<ModuleFFWConduit>() != null && seen.Add(n)) queue.Enqueue(n);
            while (queue.Count > 0)
            {
                Part p = queue.Dequeue();
                if (claim.HasValue) SuperlaserTint.Claim(p, claim.Value);
                foreach (Part n in PowerLinks.Neighbours(p))
                {
                    if (!seen.Add(n)) continue;
                    ModuleFFWCapacitor c = n.FindModuleImplementing<ModuleFFWCapacitor>();
                    if (c != null) { linked.Add(c); queue.Enqueue(n); }
                    else if (n.FindModuleImplementing<ModuleFFWConduit>() != null) queue.Enqueue(n);
                }
            }
            return linked;
        }


        // ---- Every frame ----

        public void Update()
        {
            if (HighLogic.LoadedSceneIsEditor)
            {
                if (Time.time >= nextEditorTrace) { nextEditorTrace = Time.time + 0.25f; trace = Retrace(); ShowState(); }
                DrawPath();
                return;
            }
            if (HighLogic.LoadedSceneIsFlight) { Draw(); Sounds(); }
        }

        // The gravitational flux with too few dampeners: a faint warp round each part of its beam (VFX Reconfigured).
        float warpUntil, warpLevel;
        readonly List<Part> warpParts = new List<Part>();

        void LateUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight) return;
            float k = Time.time < warpUntil ? 1 : warpLevel;
            if (k <= 0) return;
            if (Time.time >= warpUntil && trace != null && active) { warpParts.Clear(); warpParts.Add(part); foreach (int id in trace.Through) { Part p = PartOf(id); if (p != null) warpParts.Add(p); } }
            int n = 0;
            foreach (Part p in warpParts)
            {
                // (only while it's still on this ship: torn-off parts fly away, and a lens followed them across the ground)
                if (p == null || p.State == PartStates.DEAD || p.vessel != vessel || ++n > 16) continue;
                if (!hulls.TryGetValue(p, out var h)) hulls[p] = h = Hull(p);
                float wobble = 0.8f + 0.2f * Mathf.Sin(Time.time * 7 + n * 1.9f);
                Vfxr.LensCore(p.transform.TransformPoint(h.Key), h.Value, warpStrength * k * wobble, 0, 0, 0);
            }
        }
        readonly Dictionary<Part, KeyValuePair<Vector3, float>> hulls = new Dictionary<Part, KeyValuePair<Vector3, float>>();

        /// <summary>
        /// A part's own hull, for its warp: the middle (part-local) and radius of its mesh renderers only. (Not every
        /// renderer: the targeting array's turret has BDArmory's invisible laser line out to the target, which put a
        /// lens there.)
        /// </summary>
        static KeyValuePair<Vector3, float> Hull(Part p)
        {
            bool any = false; Bounds b = default;
            foreach (MeshRenderer r in p.FindModelComponents<MeshRenderer>())
            {
                if (r == null || !r.enabled || r.name.StartsWith("FFW ")) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (!any) return new KeyValuePair<Vector3, float>(Vector3.zero, 2);
            return new KeyValuePair<Vector3, float>(p.transform.InverseTransformPoint(b.center), Mathf.Clamp(b.extents.magnitude * 1.4f, 2, 8));
        }

        public void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || vessel == null) return;
            float dt = TimeWarp.fixedDeltaTime;
            trace = Retrace();
            bool want = (manual || ArrayTrigger()) && !vessel.packed;
            if (active && !want) Stop("");
            if (!active && want) TryStart();
            if (active) Run(dt);
            if (heatLoop != null)
            {
                heatLoop.AddFlux(active ? outletTemperature : 0, active ? (float)Superlaser.HeatKW(trace?.Power ?? 0, 1, tu) : 0, active);
                if (overheated && heatLoop.Temperature <= restartTemperature) { overheated = false; Msg("has cooled down"); }
            }
            else if (!active && heat > 0)
            {
                heat = Mathf.Max(0, heat - dt * maxFireSeconds / Mathf.Max(cooldownSeconds, 1) * (float)Superlaser.CoolingFactor(RadiatorKW(), tu));
                if (heat <= 0 && overheated) { overheated = false; Msg("has cooled down"); }
            }
            if (!active) warpLevel = 0;
            ShowState();
        }

        /// <summary>The targeting array its beam goes out through, if it does.</summary>
        public Part ReachedArray => trace != null && trace.End == BeamEnd.TargetingArray ? PartOf(trace.EndPart) : null;

        bool ArrayTrigger()
        {
            if (trace == null) return false;
            if (trace.End == BeamEnd.TargetingArray)
            {
                ModuleFFWTargetingArray a = PartOf(trace.EndPart)?.FindModuleImplementing<ModuleFFWTargetingArray>();
                return a != null && a.Trigger;
            }
            // its beam doesn't get to an array (unfocused, struck, or straight out): it still fires with the ship's
            // targeting array, if no other generator's beam goes out through that one
            foreach (Part p in vessel.parts)
            {
                ModuleFFWTargetingArray a = p.FindModuleImplementing<ModuleFFWTargetingArray>();
                if (a == null || !a.Trigger) continue;
                bool other = false;
                foreach (Part q in vessel.parts)
                {
                    ModuleFFWBeamGenerator g = q != part ? q.FindModuleImplementing<ModuleFFWBeamGenerator>() : null;
                    if (g != null && g.ReachedArray == p) { other = true; break; }
                }
                if (!other) return true;
            }
            return false;
        }

        // ---- Heat ----

        SystemHeatLink heatLoop;
        float radiatorKWCached, nextRadiators;

        /// <summary>The kW of the ship's working radiators (stock: a radiator's maxEnergyTransfer / 50 is its kW).</summary>
        float RadiatorKW()
        {
            if (Time.time < nextRadiators) return radiatorKWCached;
            nextRadiators = Time.time + 1;
            double kw = 0;
            foreach (Part p in vessel.parts)
                foreach (PartModule m in p.Modules)
                    if (m is ModuleActiveRadiator r && r.IsCooling) kw += r.maxEnergyTransfer / 50;
            return radiatorKWCached = (float)kw;
        }

        string CoolingFor() => heatLoop != null ? $"its loop is at {heatLoop.Temperature:0} K (fires again under {restartTemperature:0} K)"
            : $"cooling for {heat / maxFireSeconds * cooldownSeconds / (float)Superlaser.CoolingFactor(RadiatorKW(), tu):0} s more";

        void TryStart()
        {
            if (trace == null) return;
            if (overheated) { NoFire("overheated: " + CoolingFor()); return; }
            List<ModuleFFWCapacitor> linked = Linked(out List<ModuleFFWCapacitor> all);
            if (all.Count == 0) { NoFire("no capacitor bank: it can't fire"); return; }
            if (linked.Count == 0)
            {
                // nothing to carry the banks' charge to it: the charged ones overload
                foreach (ModuleFFWCapacitor c in all) if (c.Amount > 0.01 * c.Max) c.Overload();
                NoFire("no power conduit to the capacitor banks");
                return;
            }
            double have = 0; foreach (ModuleFFWCapacitor c in linked) have += c.Amount;
            if (have < trace.Power * chargePerPower * 0.5) { NoFire("not enough charge in its capacitor banks"); return; }
            active = true; front = 0; tornApart = false; toldShort = false; broken.Clear(); burning.Clear(); nextImpact = 0;
            Play("superlaserStart");
            Msg($"firing: {trace.Power:N0} power");
            Log.Info($"superlaser: firing ({(manual ? "its button" : "its targeting array")}): {trace.Power:N0} power, ends {trace.End} {trace.EndAt:0.#} m along");
        }

        float lastNoFire = -10;
        void NoFire(string why)
        {
            manual = false; Events[nameof(ToggleFire)].guiName = "Fire beam";
            if (Time.time - lastNoFire > 3) { lastNoFire = Time.time; Msg("won't fire: " + why); }
        }

        void Stop(string why)
        {
            if (active) Play("superlaserStop", 0.9f);
            active = false; front = 0; outsideHit = false;
            if (!string.IsNullOrEmpty(why)) Msg(why);
        }

        void Msg(string s) { if (vessel != null && vessel.isActiveVessel) ScreenMessages.PostScreenMessage($"{part.partInfo.title}: {s}", 4, ScreenMessageStyle.UPPER_CENTER); }

        void Run(float dt)
        {
            if (trace == null) { Stop(""); return; }
            if (heatLoop != null)
            {
                if (heatLoop.Temperature >= shutdownTemperature)
                {
                    overheated = true; manual = false; Events[nameof(ToggleFire)].guiName = "Fire beam";
                    Play("superlaserOverheat");
                    Stop($"overheated: its loop reached {heatLoop.Temperature:0} K");
                    return;
                }
            }
            else
            {
                heat += dt;
                if (heat >= maxFireSeconds)
                {
                    overheated = true; manual = false; Events[nameof(ToggleFire)].guiName = "Fire beam";
                    Play("superlaserOverheat");
                    Stop($"overheated after {maxFireSeconds:0} s: " + CoolingFor());
                    return;
                }
            }
            // its charge
            List<ModuleFFWCapacitor> linked = Linked(out _);
            double need = trace.Power * chargePerPower * dt, got = 0;
            foreach (ModuleFFWCapacitor c in linked) { if (got >= need) break; got += c.Drain(need - got); }
            if (got < need * 0.95) { manual = false; Events[nameof(ToggleFire)].guiName = "Fire beam"; Stop("out of charge"); return; }
            front += beamSpeed * dt;
            Dampen(dt);
            if (!active) return;
            // what it has reached in the ship
            for (int i = 0; i < trace.Through.Count; i++)
            {
                if (trace.ThroughAt[i] > front) break;
                int id = trace.Through[i];
                Part p = PartOf(id);
                if (p == null) continue;
                ModuleFFWBeamPart bp = p.FindModuleImplementing<ModuleFFWBeamPart>();
                if (bp != null) bp.Lit = 1;
                if (chambers.TryGetValue(id, out ModuleFFWCrystalChamber ch))
                {
                    ch.Lit = 1;
                    ModuleFFWCrystal c = ch.Holds;
                    if (c != null) c.Lit = 1;
                    if (c != null && trace.CrystalsBreaking.Contains(id) && broken.Add(id)) c.Shatter();
                }
                if (bp != null && bp.Kind == BeamPartKind.Shaft)
                {
                    double c = trace.Containment(id, tu);
                    if (c < 0.999) p.temperature += (1 - c) * p.maxTemp / Mathf.Max(shaftMeltSeconds, 0.1f) * dt;
                }
            }
            if (front < trace.EndAt) return;
            switch (trace.End)
            {
                case BeamEnd.Struck: outsideHit = false; Burn(PartOf(trace.EndPart), dt); break;
                case BeamEnd.Cone: outsideHit = false; Cone(dt); break;
                default: Outside(dt); break;
            }
        }

        void Dampen(float dt)
        {
            int need = Superlaser.DampenersNeeded(trace.Power, tu), have = 0;
            foreach (Part p in vessel.parts)
            {
                ModuleFFWDampener d = p.FindModuleImplementing<ModuleFFWDampener>();
                if (d != null && d.Burn(dt)) have++;
            }
            DampingState s = Superlaser.Damping(have, need);
            if (s == DampingState.None)
            {
                if (tornApart) return;
                tornApart = true;
                ScreenMessages.PostScreenMessage("No flux dampeners: the beam's gravitational flux tears the ship apart!", 5, ScreenMessageStyle.UPPER_CENTER);
                // (a hard, fast shake: at most 5 degrees and 5 cm off, a new pose every 12-30 ms, moved each drawn frame; no colour ghosts,
                // only a faint warp round the beam's own parts)
                var how = new KrakenGlitch.Shaking { Angle = 5, CapAngle = true, Shift = 0.05f, ShiftShare = 1, KickMin = 0.012f, KickMax = 0.03f,
                                                     Follow = 0.85f, EveryFrame = true, Push = 0.3f, Ghosts = false, Screen = false };
                warpParts.Clear(); warpParts.Add(part);
                foreach (int id in trace.Through) { Part p = PartOf(id); if (p != null) warpParts.Add(p); }
                warpUntil = Time.time + 4.5f;
                KrakenGlitch.Start(vessel, part.transform.position, 0, 2.5f, 0.3f, 35, 0.8f, how);
                Stop("");
                return;
            }
            if (s != DampingState.Short) { warpLevel = 0; return; }
            // too few: the ship shakes, harder the fewer it has, and small parts break off
            float short_ = 1 - (float)have / need;
            if (!toldShort)
            {
                toldShort = true;
                ScreenMessages.PostScreenMessage($"Too few flux dampeners ({have} of {need} for {trace.Power:N0} power): the ship shakes and small parts break off!", 6, ScreenMessageStyle.UPPER_CENTER);
            }
            warpLevel = 0.6f * short_;
            foreach (Part p in vessel.parts)
                if (p.rb != null) p.rb.AddForce(Random.insideUnitSphere * shakeAccel * short_, ForceMode.Acceleration);
            if (Time.time >= nextShakeBreak)
            {
                nextShakeBreak = Time.time + Mathf.Lerp(3, 0.5f, short_);
                var small = vessel.parts.FindAll(Breakable);
                if (small.Count > 0) small[Random.Range(0, small.Count)].explode();
            }
        }

        // A small part the shaking can break off: never a control part (command pods and probe cores, the weapon manager,
        // weapons) or one of the superlaser's own parts.
        bool Breakable(Part p)
        {
            if (p == part || p.mass + p.GetResourceMass() >= smallPartMass) return false;
            if (p.FindModuleImplementing<ModuleCommand>() != null || Bda.IsBdaControl(p)) return false;
            foreach (PartModule m in p.Modules)
                if (m is ModuleFFWBeamPart || m is ModuleFFWCapacitor || m is ModuleFFWConduit || m is ModuleFFWCrystal
                    || m is ModuleFFWDampener || m is ModuleFFWTargetingArray || m is ModuleFFWPorts) return false;
            return true;
        }

        // A part in its way: burned through (then the beam goes on past where it was).
        void Burn(Part p, float dt)
        {
            if (p == null || p == part) return;
            burning.TryGetValue(p, out float t);
            t += dt; burning[p] = t;
            p.temperature += p.maxTemp * dt / Mathf.Max(burnSeconds, 0.05f);
            Bda.AddDamage(p, (float)(trace.Power * damagePerPower * dt));
            if (Random.value < 0.4f) Visuals.Sparkle(PointOf(trace.ExitPoint), 3, BeamColour(), 0.3f, 10);
            if (t > burnSeconds * 1.5f && p.vessel != null) { Log.Info($"superlaser: the beam burned through {p.partInfo?.name}"); p.explode(); }
        }

        // Unfocused: everything in the cone in front of the generator, out to its front, burns.
        void Cone(float dt)
        {
            Vector3 mouth = PointOf(trace.ExitPoint), axis = DirOf(trace.ExitDir);
            float reach = Mathf.Min(front - (float)trace.EndAt + 2, coneRange), cos = Mathf.Cos(coneAngle * Mathf.Deg2Rad);
            foreach (Vessel v in FlightGlobals.VesselsLoaded)
            {
                if (v == null || v.packed) continue;
                foreach (Part p in v.parts)
                {
                    if (p == part) continue;
                    Vector3 d = p.transform.position - mouth;
                    float dist = d.magnitude;
                    if (dist > reach || dist < 0.1f || Vector3.Dot(d / dist, axis) < cos) continue;
                    p.temperature += p.maxTemp * dt / Mathf.Max(burnSeconds * 2, 0.1f);
                    Bda.AddDamage(p, (float)(trace.Power * damagePerPower * 0.3f * dt));
                }
            }
        }

        // Out of the ship: through its targeting array's aim, or straight on; at once to whatever it hits.
        Vector3 outFrom, outTo;
        bool outside, outsideHit;
        float nextImpact;

        // Where it hits: a blast every so often, and on the ground a burn that glows and then stays dark, both bigger
        // the stronger it is.
        void Impact(RaycastHit hit, Part target)
        {
            float power = (float)trace.Power;
            if (Time.time >= nextImpact)
            {
                nextImpact = Time.time + impactSeconds * Random.Range(0.8f, 1.2f);
                float tnt = Mathf.Max(0.1f, power * impactTntPerPower);
                if (!Bda.CreateExplosion(hit.point + hit.normal * 0.3f, tnt, "FarFutureWeaponry/FX/Hits/droneBlast", "FarFutureWeaponry/Sounds/superlaserImpact",
                                         vessel.vesselName, part.partInfo.title))
                    Visuals.Sparkle(hit.point, 25, BeamColour(), 1.2f, 30);
            }
            if (target == null)
                Scorches.Burn(this, hit.point, hit.normal, Mathf.Clamp(Mathf.Sqrt(power) * scorchPerRootPower, 0.8f, 15), BeamColour(), FlightGlobals.currentMainBody);
        }
        void Outside(float dt)
        {
            outside = true;
            Vector3 from = PointOf(trace.ExitPoint), dir = DirOf(trace.ExitDir);
            if (trace.End == BeamEnd.TargetingArray)
            {
                ModuleFFWTargetingArray a = PartOf(trace.EndPart)?.FindModuleImplementing<ModuleFFWTargetingArray>();
                if (a != null) { from = a.Mouth; dir = a.Forward; }
            }
            outFrom = from; outTo = from + dir * range;
            const int mask = (1 << 0) | (1 << 15) | (1 << 17);
            RaycastHit[] hits = Physics.RaycastAll(from, dir, range, mask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; RaycastHit hit = default; bool any = false;
            foreach (RaycastHit h in hits)
            {
                Part hp = h.collider != null ? h.collider.GetComponentInParent<Part>() : null;
                if (hp != null && hp.vessel == vessel) continue;
                if (h.distance < best) { best = h.distance; hit = h; any = true; }
            }
            if (!any) { outsideHit = false; return; }
            outTo = hit.point;
            outsideHit = true;
            Part target = hit.collider.GetComponentInParent<Part>();
            Impact(hit, target);
            if (target != null)
            {
                Bda.AddDamage(target, (float)(trace.Power * damagePerPower * dt));
                target.temperature += target.maxTemp * dt / Mathf.Max(burnSeconds * 3, 0.1f);
            }
            if (Random.value < 0.5f) Visuals.Sparkle(hit.point, 4, BeamColour(), 0.6f, 20);
        }

        static Vector3 PointOf(V3 v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z);
        static Vector3 DirOf(V3 v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z).normalized;

        // ---- State ----

        void ShowState()
        {
            if (trace == null) { beamState = "—"; return; }
            switch (trace.End)
            {
                case BeamEnd.TargetingArray: beamState = "out through its targeting array (aimable)"; break;
                case BeamEnd.TributaryArray: beamState = "out through a tributary targeting array"; break;
                case BeamEnd.Cone: beamState = "UNFOCUSED: no focusing coil by the generator (a wide cone)"; break;
                case BeamEnd.Struck: beamState = $"STRIKES {PartOf(trace.EndPart)?.partInfo?.title ?? "a part"} {trace.EndAt:0.#} m along"; break;
                default: beamState = "straight out of the ship (not aimable)"; break;
            }
            powerState = $"{trace.Power:N0} (focus x{trace.FocusFactor:0.##}{(trace.CrystalsBreaking.Count > 0 ? ", a crystal will break" : "")})";
            int need = Superlaser.DampenersNeeded(trace.Power, tu), have = 0;
            List<Part> parts = ShipParts();
            if (parts != null) foreach (Part p in parts) if (p.FindModuleImplementing<ModuleFFWDampener>() != null) have++;
            dampState = $"{have} of {need} needed";
            List<ModuleFFWCapacitor> linked = Linked(out List<ModuleFFWCapacitor> all);
            double amt = 0, max = 0; foreach (ModuleFFWCapacitor c in linked) { amt += c.Amount; max += c.Max; }
            chargeState = all.Count == 0 ? "no capacitor bank" : linked.Count == 0 ? "NO CONDUIT to the capacitor banks" :
                $"{amt:0}/{max:0} ({(trace.Power > 0 ? amt / (trace.Power * chargePerPower) : 0):0.#} s of beam)";
            foreach (int id in trace.Shafts)
            {
                double c = trace.Containment(id, tu);
                if (c < 0.999) chargeState += $"; a shaft is {c * 100:0}% contained";
            }
            if (heatLoop != null)
                heatState = (overheated ? "OVERHEATED: " : "") + $"loop {heatLoop.Temperature:0} K (shuts down at {shutdownTemperature:0} K)";
            else
                heatState = overheated ? "OVERHEATED: " + CoolingFor() : $"{heat:0.#} of {maxFireSeconds:0} s" + (RadiatorKW() > 0 ? $" (radiators: cools x{Superlaser.CoolingFactor(RadiatorKW(), tu):0.#})" : "");
        }

        // ---- Drawing ----

        /// <summary>
        /// The beam's line through the ship: its traced path; ending in a targeting array, it goes up the array's axis to
        /// the head's pivot, where the head turns it, and out of its mouth.
        /// </summary>
        List<Vector3> Route()
        {
            var pts = new List<Vector3>();
            foreach (V3 v in trace.Path) pts.Add(PointOf(v));
            if (trace.End == BeamEnd.TargetingArray && pts.Count > 0)
            {
                ModuleFFWTargetingArray a = PartOf(trace.EndPart)?.FindModuleImplementing<ModuleFFWTargetingArray>();
                if (a != null) { pts[pts.Count - 1] = a.Pivot; pts.Add(a.Mouth); }
            }
            return pts;
        }

        void Draw()
        {
            if (!active || trace == null) { if (inner != null) { inner.enabled = false; outer.enabled = false; } ShowCone(false); outside = false; return; }
            if (inner == null) MakeLines();
            Color c = BeamColour();
            float w = Mathf.Clamp((float)trace.Power * widthPerPower, 0.3f, maxWidth);
            bool cone = trace.End == BeamEnd.Cone;
            if (cone)
            {
                // unfocused: a wide cone out of the generator's mouth, growing as its front moves out
                inner.enabled = outer.enabled = false;
                ShowCone(true, PointOf(trace.ExitPoint), DirOf(trace.ExitDir), Mathf.Min(front + 2, coneRange), c, 1.2f + 0.3f * Mathf.Sin(Time.time * 29));
                outside = false;
                return;
            }
            ShowCone(false);
            // through the ship, as far as its front has got
            List<Vector3> route = Route();
            var pts = new List<Vector3>();
            bool all = front >= trace.EndAt;
            double walked = 0;
            for (int i = 0; i < route.Count; i++)
            {
                Vector3 p = route[i];
                if (i > 0 && !all)
                {
                    Vector3 q = pts[pts.Count - 1];
                    float seg = Vector3.Distance(q, p);
                    if (walked + seg >= front) { pts.Add(Vector3.Lerp(q, p, (float)((front - walked) / Mathf.Max(seg, 1e-3f)))); break; }
                    walked += seg;
                }
                pts.Add(p);
            }
            if (outside && all) { if ((pts[pts.Count - 1] - outFrom).sqrMagnitude > 0.01f) pts.Add(outFrom); pts.Add(outTo); }
            inner.positionCount = pts.Count; inner.SetPositions(pts.ToArray());
            inner.startWidth = inner.endWidth = w * 0.35f;
            inner.startColor = inner.endColor = Color.Lerp(c, Color.white, 0.6f);
            inner.enabled = true;
            outer.positionCount = pts.Count; outer.SetPositions(pts.ToArray());
            outer.startWidth = outer.endWidth = w * (0.9f + 0.15f * Mathf.Sin(Time.time * 37));
            outer.startColor = outer.endColor = new Color(c.r, c.g, c.b, 0.8f);
            outer.enabled = true;
            outside = false;
        }

        void MakeLines()
        {
            beamMat = Visuals.Additive(Visuals.Ribbon, Color.white);
            inner = Line("FFW superlaser core", beamMat);
            outer = Line("FFW superlaser beam", beamMat);
        }

        static LineRenderer Line(string name, Material m)
        {
            var lr = new GameObject(name).AddComponent<LineRenderer>();
            lr.useWorldSpace = true; lr.material = m; lr.numCapVertices = 4; lr.numCornerVertices = 4;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        // The unfocused cone: a hollow, see-through cone (unit length along +Z, scaled), bright at the mouth, fading out.
        GameObject coneGO;
        Material coneMat;

        void ShowCone(bool on, Vector3 mouth = default, Vector3 axis = default, float length = 0, Color c = default, float bright = 1)
        {
            if (!on) { if (coneGO != null) coneGO.SetActive(false); return; }
            if (coneGO == null) MakeCone();
            float r = Mathf.Tan(coneAngle * Mathf.Deg2Rad);
            coneGO.transform.position = mouth;
            coneGO.transform.rotation = Quaternion.LookRotation(axis);
            coneGO.transform.localScale = new Vector3(length, length, length);
            coneMat.SetColor("_TintColor", new Color(c.r * 0.5f * bright, c.g * 0.5f * bright, c.b * 0.5f * bright, 0.5f));
            coneGO.SetActive(true);
        }

        void MakeCone()
        {
            const int Around = 32, Rings = 16;
            float tan = Mathf.Tan(coneAngle * Mathf.Deg2Rad);
            var mesh = new Mesh { name = "FFW superlaser cone" };
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var cols = new List<Color>(); var tris = new List<int>();
            for (int i = 0; i <= Rings; i++)
            {
                float z = i / (float)Rings, fade = Mathf.Pow(1 - z, 1.4f);
                for (int j = 0; j <= Around; j++)
                {
                    float a = j / (float)Around * Mathf.PI * 2, r = Mathf.Max(0.02f, z * tan);
                    verts.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z));
                    uvs.Add(new Vector2(j / (float)Around, z));
                    cols.Add(new Color(1, 1, 1, fade));
                }
            }
            for (int i = 0; i < Rings; i++)
                for (int j = 0; j < Around; j++)
                {
                    int a = i * (Around + 1) + j, b = a + Around + 1;
                    tris.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetColors(cols); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            coneGO = new GameObject("FFW superlaser cone");
            coneGO.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = coneGO.AddComponent<MeshRenderer>();
            coneMat = Visuals.Additive(Visuals.White, Color.white);
            mr.sharedMaterial = coneMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            coneGO.SetActive(false);
        }

        // In the editor: a thin line along the beam's path (green where it gets out, red where it strikes a part), or the
        // cone it would spray out in, unfocused (red).
        void DrawPath()
        {
            if (trace == null) { if (path != null) path.enabled = false; ShowCone(false); return; }
            if (path == null) { pathMat = Visuals.Additive(Visuals.White, Color.white); path = Line("FFW superlaser path", pathMat); }
            if (trace.End == BeamEnd.Cone)
            {
                path.enabled = false;
                ShowCone(true, PointOf(trace.ExitPoint), DirOf(trace.ExitDir), 10, new Color(1, 0.2f, 0.15f), 0.8f);
                return;
            }
            ShowCone(false);
            List<Vector3> pts = Route();
            if (trace.End == BeamEnd.TargetingArray)
            {
                ModuleFFWTargetingArray a = PartOf(trace.EndPart)?.FindModuleImplementing<ModuleFFWTargetingArray>();
                pts.Add((a != null ? a.Mouth : pts[pts.Count - 1]) + (a != null ? a.Forward : DirOf(trace.ExitDir)) * 6);
            }
            else if (trace.End == BeamEnd.Open || trace.End == BeamEnd.TributaryArray)
                pts.Add(PointOf(trace.ExitPoint) + DirOf(trace.ExitDir) * 6);
            path.positionCount = pts.Count; path.SetPositions(pts.ToArray());
            Color bc = BeamColour();
            Color c = trace.End == BeamEnd.Struck ? new Color(1, 0.25f, 0.2f, 0.9f) : new Color(bc.r, bc.g, bc.b, 0.9f);
            path.startColor = path.endColor = c;
            path.startWidth = path.endWidth = 0.12f;
            path.enabled = true;
        }

        public void OnDestroy()
        {
            if (inner != null) Destroy(inner.gameObject);
            if (outer != null) Destroy(outer.gameObject);
            if (path != null) Destroy(path.gameObject);
            if (coneGO != null) { Destroy(coneGO.GetComponent<MeshFilter>().sharedMesh); Destroy(coneGO); }
            if (coneMat != null) Destroy(coneMat);
            if (sizzleGo != null) Destroy(sizzleGo);
            heatLoop?.AddFlux(0, 0, false);
            if (beamMat != null) Destroy(beamMat);
            if (pathMat != null) Destroy(pathMat);
        }
    }
}
