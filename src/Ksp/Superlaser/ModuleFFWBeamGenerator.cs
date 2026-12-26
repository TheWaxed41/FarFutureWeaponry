using System;
using System.Collections.Generic;
using UnityEngine;
using FarFutureWeaponry.Core;
using Random = UnityEngine.Random;

namespace FarFutureWeaponry
{
    /// <summary>
    /// Mergers that more than one generator's beams go into: what each brings (its power and colour into the merger,
    /// whether its beam has got there). The generator with the lowest id among those that have got there carries the
    /// merged beam on (with the others' power added); the rest stop drawing it at the merger.
    /// </summary>
    static class MergerHub
    {
        sealed class Entry { public double Power; public BeamLook Look; public bool Arrived, Aligned; public float At; }
        static readonly Dictionary<Part, Dictionary<ModuleFFWBeamGenerator, Entry>> into = new Dictionary<Part, Dictionary<ModuleFFWBeamGenerator, Entry>>();

        static long Key(ModuleFFWBeamGenerator g) => HighLogic.LoadedSceneIsFlight && g.part.flightID != 0 ? g.part.flightID : g.part.GetInstanceID();
        static bool Fresh(ModuleFFWBeamGenerator g, Entry e) => g != null && g.part != null && Time.time - e.At < 0.6f;

        public static void Post(Part merger, ModuleFFWBeamGenerator g, double power, BeamLook look, bool arrived, bool aligned)
        {
            if (merger == null) return;
            if (!into.TryGetValue(merger, out var m)) into[merger] = m = new Dictionary<ModuleFFWBeamGenerator, Entry>();
            if (!m.TryGetValue(g, out Entry e)) m[g] = e = new Entry();
            e.Power = power; e.Look = look; e.Arrived = arrived; e.Aligned = aligned; e.At = Time.time;
            if (m.Count > 1)
            {
                var dead = new List<ModuleFFWBeamGenerator>();
                foreach (var kv in m) if (!Fresh(kv.Key, kv.Value)) dead.Add(kv.Key);
                foreach (var d in dead) m.Remove(d);
            }
            if (into.Count > 64) { var gone = new List<Part>(); foreach (var kv in into) if (kv.Key == null) gone.Add(kv.Key); foreach (var p in gone) into.Remove(p); }
        }

        /// <summary>The other generators that have got their beams into it: (power, look).</summary>
        public static IEnumerable<KeyValuePair<double, BeamLook>> Others(Part merger, ModuleFFWBeamGenerator g)
        {
            if (merger == null || !into.TryGetValue(merger, out var m)) yield break;
            foreach (var kv in m)
                if (kv.Key != g && kv.Value.Arrived && Fresh(kv.Key, kv.Value)) yield return new KeyValuePair<double, BeamLook>(kv.Value.Power, kv.Value.Look);
        }

        /// <summary>Every other generator's beam that has got into it is aligned.</summary>
        public static bool OthersAligned(Part merger, ModuleFFWBeamGenerator g)
        {
            if (merger == null || !into.TryGetValue(merger, out var m)) return true;
            foreach (var kv in m) if (kv.Key != g && kv.Value.Arrived && Fresh(kv.Key, kv.Value) && !kv.Value.Aligned) return false;
            return true;
        }

        public static double Extra(Part merger, ModuleFFWBeamGenerator g) { double s = 0; foreach (var e in Others(merger, g)) s += e.Key; return s; }

        /// <summary>This generator carries the merged beam on.</summary>
        public static bool Leads(Part merger, ModuleFFWBeamGenerator g)
        {
            if (merger == null || !into.TryGetValue(merger, out var m)) return true;
            bool mine = m.TryGetValue(g, out Entry me) && me.Arrived;
            foreach (var kv in m)
            {
                if (kv.Key == g || !kv.Value.Arrived || !Fresh(kv.Key, kv.Value)) continue;
                if (!mine || Key(kv.Key) < Key(g)) return false;
            }
            return true;
        }
    }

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
        [KSPField] public float beamSpeed = 25;            // m/s through the ship (and back, as it shuts off)
        [KSPField] public float tributarySpeed = 60;       // m/s out of a tributary array to where the tributaries meet
        [KSPField] public float maxFireSeconds = 40;
        [KSPField] public float cooldownSeconds = 100;       // with no radiators: each radiatorKW of working radiators cools it that much faster again
        [KSPField] public float radiatorKW = 500;
        // With SystemHeat (its ModuleSystemHeat on the part, moduleID systemHeatModuleID): firing puts heat into the
        // part's loop (heatKWPerPower kW per unit of power) at outletTemperature, with no time limit; it shuts down when
        // the loop reaches shutdownTemperature, and can fire again once it's down to restartTemperature.
        [KSPField] public string systemHeatModuleID = "superlaser";
        [KSPField] public float heatKWPerPower = 0.0625f;     // (1.25 MW at the base 20,000 power, 12.5 MW at 200,000)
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
        // (beams leaving a tributary targeting array turn, up to Convergence.AimDeg, to where the ship's tributaries meet)

        [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Beam")] public string beamState = "";
        [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Power")] public string powerState = "";
        [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Dampeners")] public string dampState = "";
        [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Charge")] public string chargeState = "";
        [KSPField(guiActive = true, guiName = "Heat")] public string heatState = "";
        [KSPField(isPersistant = true)] public float heat;
        [KSPField(isPersistant = true)] public bool overheated;

        protected readonly BeamTuning tu = new BeamTuning();
        protected BeamTrace trace;
        readonly List<Part> idPart = new List<Part>();
        readonly List<BeamPart> models = new List<BeamPart>();
        readonly Dictionary<int, ModuleFFWCrystalChamber> chambers = new Dictionary<int, ModuleFFWCrystalChamber>();
        ModuleFFWBeamPart self;
        protected bool manual, active; bool tornApart, toldShort;
        float tornUntil = -1;           // torn apart: it won't start again (from an array's trigger) till then
        bool coasting; float coastUntil;   // its charge ran out (or it overheated) mid-shot: holding its beam, drawing nothing, while the main beam thins away
        float lastMeet = -10;
        public const float StandbyLoad = 0.2f;   // on standby (meeting in the small sphere), it draws this share of its charge and makes this share of its heat
        protected float front; float nextShakeBreak, nextEditorTrace;
        bool collapsing;        // shut off: its beams end at it first, and last where they get to (tail, how far their ends have got)
        float tail;
        readonly HashSet<int> broken = new HashSet<int>();
        readonly Dictionary<Part, float> burning = new Dictionary<Part, float>();
        readonly List<LineRenderer> inners = new List<LineRenderer>(), outers = new List<LineRenderer>(), paths = new List<LineRenderer>();
        Material beamMat, pathMat;
        protected Color colour;
        BeamLook Own => OwnLook;
        /// <summary>How its beam looks as it leaves it (before any crystal).</summary>
        protected virtual BeamLook OwnLook => BeamLook.Plain(colour);

        public virtual float Activity => active ? 1 : 0;
        public float LastEvent => -1;

        // ---- What makes the beam: a generator's charge and cooling here, an accumulator's store in ModuleFFWAccumulator ----

        /// <summary>The power its beam starts with, and what else the beam model needs to know of it.</summary>
        protected virtual void Source(BeamPart m) { m.BasePower = basePower; }
        /// <summary>It fires with the ship's targeting array even if its beam doesn't get to one.</summary>
        protected virtual bool FiresAnyway => true;
        /// <summary>Its glowing parts' colour with no crystal on its beam.</summary>
        protected virtual Color Unlit => SuperlaserTint.Idle;

        public override void OnStart(StartState state)
        {
            tu.BeamSpeed = beamSpeed; tu.MaxFireSeconds = maxFireSeconds; tu.CooldownSeconds = cooldownSeconds;
            tu.RadiatorKW = radiatorKW; tu.HeatKWPerPower = heatKWPerPower;
            self = part.FindModuleImplementing<ModuleFFWBeamPart>();
            Fields[nameof(heatState)].guiActive = HighLogic.LoadedSceneIsFlight;
            if (HighLogic.LoadedSceneIsFlight)
            {
                Bda.Init();
                int n = ShipIndex.Of(vessel)?.BeamParts.Count ?? 0;
                Log.Info($"superlaser: generator on {vessel?.vesselName}: {n} beam part(s) in {vessel?.parts.Count}");
            }
            colour = Rgba.Parse(defaultColor, new Rgba(0.8f, 0.92f, 1, 1)).ToColor();
            heatLoop = SystemHeatLink.Find(part, systemHeatModuleID);
            // (saved with SystemHeat and loaded without it, or the other way round: neither would ever have cooled)
            if (heatLoop != null) heat = 0; else if (heat <= 0) overheated = false;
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

        protected void Play(string clip, float volume = 1)
        {
            if (shots == null) return;
            AudioClip c = GameDatabase.Instance.GetAudioClip("FarFutureWeaponry/Sounds/" + clip);
            if (c != null) shots.PlayOneShot(c, volume * soundVolume * GameSettings.SHIP_VOLUME);
        }

        void Sounds()
        {
            if (hum == null) return;
            if (Time.timeScale == 0) { hum.Pause(); if (sizzle != null) sizzle.Pause(); return; }      // (KSP's paused; Play goes on from here)
            humLevel = Mathf.MoveTowards(humLevel, active ? 1 : 0, Time.deltaTime * (active ? 1.5f : 2.5f));
            hum.volume = humLevel * 0.8f * soundVolume * GameSettings.SHIP_VOLUME;
            hum.pitch = 0.85f + 0.2f * humLevel + Mathf.Clamp01((float)(trace?.Power ?? 0) / 400000f) * -0.15f;
            if (humLevel > 0 && !hum.isPlaying && hum.clip != null) hum.Play();
            if (humLevel <= 0 && hum.isPlaying) hum.Stop();
            if (shots != null) shots.volume = 1;
            Vector3 at = default; bool hitting = false;
            if (active || collapsing) foreach (Fx f in fx) if (f.Hit) { hitting = true; at = f.To; break; }
            if (hitting && sizzle == null)
            {
                sizzleGo = new GameObject("FFW superlaser impact sound");
                sizzle = Sound("superlaserSizzle", true, 60, sizzleGo);
            }
            if (sizzle != null)
            {
                if (hitting) sizzleGo.transform.position = at;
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
        public void ToggleFire()
        {
            if (EndsAtTributaryArray && !manual && !(this is ModuleFFWAccumulator)) { Msg("Use the firing console"); return; }
            Toggle();
        }
        protected void Toggle() { manual = !manual; Events[nameof(ToggleFire)].guiName = manual ? "Stop beam" : "Fire beam"; }

        /// <summary>Starts or stops it by hand (a focusing dish fires every tributary at once).</summary>
        public void SetManual(bool on) { if (manual != on) Toggle(); }

        /// <summary>One of its beams leaves a tributary targeting array.</summary>
        public bool EndsAtTributaryArray
        {
            get { if (trace != null) foreach (BeamTrace l in trace.Leaves()) if (l.End == BeamEnd.TributaryArray) return true; return false; }
        }
        /// <summary>The accumulator one of its beams is stored in, or null.</summary>
        public ModuleFFWAccumulator Fills
        {
            get { if (trace != null) foreach (BeamTrace l in trace.Leaves()) if (l.End == BeamEnd.Stored) return PartOf(l.EndPart)?.FindModuleImplementing<ModuleFFWAccumulator>(); return null; }
        }
        [KSPAction("Fire beam (toggle)")] public void ActToggle(KSPActionParam p) => ToggleFire();
        [KSPAction("Start beam")] public void ActStart(KSPActionParam p) { if (!manual) ToggleFire(); }
        [KSPAction("Stop beam")] public void ActStop(KSPActionParam p) { if (manual) ToggleFire(); }

        // ---- For the firing console ----

        /// <summary>Switched on (its console switch).</summary>
        public bool On => manual;
        public bool Firing => active;
        /// <summary>Its beam has got to where the tributaries meet.</summary>
        public bool Meeting => active && Time.time - lastMeet < 0.3f;
        public bool IsOverheated => overheated;
        public bool PullingBack => !active && collapsing;
        public double OwnPower => ownPower;
        public virtual double ChargePerSecond => ownPower * chargePerPower;
        public virtual double HeatMW => Superlaser.HeatKW(ownPower, 1, tu) / 1000;
        public string HeatText => heatState;
        public BeamTrace Trace => trace;
        /// <summary>The mergers its beams go into (generators sharing one feed one tributary beam).</summary>
        public IEnumerable<Part> Mergers() { if (trace != null) foreach (BeamTrace n in trace.All()) if (n.End == BeamEnd.Merge && PartOf(n.EndPart) != null) yield return PartOf(n.EndPart); }
        /// <summary>The crystals its beams go through, in order.</summary>
        public IEnumerable<ModuleFFWCrystal> Crystals()
        {
            if (trace == null) yield break;
            var seen = new HashSet<int>();
            foreach (BeamTrace n in trace.All())
                foreach (int id in n.Through)
                    if (seen.Add(id) && chambers.TryGetValue(id, out ModuleFFWCrystalChamber ch) && ch.Holds != null) yield return ch.Holds;
        }
        public List<ModuleFFWModulator> PowerModulators() => Modulators();
        /// <summary>It heats a SystemHeat loop (not its own limit).</summary>
        public bool HeatsLoop => heatLoop != null;
        /// <summary>The capacitor banks it's connected to.</summary>
        public List<ModuleFFWCapacitor> Banks => Linked(out _);
        /// <summary>The beams it ends as (not one another generator carries on), each with the part it ends at.</summary>
        public IEnumerable<KeyValuePair<BeamTrace, Part>> Beams()
        {
            if (trace != null) foreach (BeamTrace l in trace.Leaves()) if (!ghost.Contains(l)) yield return new KeyValuePair<BeamTrace, Part>(l, PartOf(l.EndPart));
        }

        /// <summary>The first thing wrong along its beam as it's built, from what feeds it on (null: nothing), and how far along (m).</summary>
        public string FirstIssue(bool meets, out double at)
        {
            at = -1;
            if (trace == null) return null;
            if (!(this is ModuleFFWAccumulator))
            {
                List<ModuleFFWCapacitor> linked = Linked(out List<ModuleFFWCapacitor> all);
                if (all.Count == 0) return "No capacitor bank";
                if (linked.Count == 0) return "Capacitors not connected";
            }
            BeamFault f = BeamPlan.First(trace, tu, meets, out at, out int id,
                (r, p) => PartOf(r)?.FindModuleImplementing<ModuleFFWReflector>() is ModuleFFWReflector m && (p > m.hardMax || p > m.safePower && !m.Cooled(p)),
                a => PartOf(a)?.FindModuleImplementing<ModuleFFWAccumulator>()?.GivesAsItGot == true);
            switch (f)
            {
                case BeamFault.None: return null;
                case BeamFault.NoFocus: return "No primary focusing coil";
                case BeamFault.EmptyChamber: return "No crystal in the amplification chamber";
                case BeamFault.Overloaded: return "Too much power for the crystal";
                case BeamFault.Shaft: return "Not enough containment coils on the shaft";
                case BeamFault.GuideWeak: return "Too much power for a guide coil";
                case BeamFault.Reflector: return "Reflector needs more cooling or less power";
                case BeamFault.Returned: return "Reflector sends the beam straight back";
                case BeamFault.Struck: return $"Beam hits {PartOf(id)?.partInfo?.title ?? "a part"}";
                case BeamFault.OpenAir: return "Needs a guide coil";
                case BeamFault.NoCrystal: return "No amplification crystal";
                case BeamFault.NoLens: return "No alignment lens";
                default: return "No targeting array";
            }
        }

        /// <summary>What would go wrong with this beam as it's built and set now (for the firing console's warnings), and
        /// the share of its present power that would be safe for its crystals (1: they're within their limits).</summary>
        public List<string> Problems(out double crystalSafe)
        {
            var list = new List<string>(); crystalSafe = 1;
            if (trace == null) return list;
            double worstShaft = 1; bool unaligned = false, fills = false, cone = false, open = false;
            foreach (BeamTrace n in trace.All())
            {
                foreach (var kv in n.CrystalOver)
                {
                    BeamPart c = n.Parts?.Find(q => q.Id == kv.Key);
                    if (c != null && c.CrystalMaxPower > 0) crystalSafe = Math.Min(crystalSafe, c.CrystalMaxPower / (c.CrystalMaxPower + kv.Value));
                }
                foreach (int id in n.Shafts) worstShaft = Math.Min(worstShaft, n.Containment(id, tu));
            }
            foreach (BeamTrace l in trace.Leaves())
            {
                if (l.End == BeamEnd.TributaryArray && !l.Aligned) unaligned = true;
                if (l.End == BeamEnd.Stored && !l.Aligned && PartOf(l.EndPart)?.FindModuleImplementing<ModuleFFWAccumulator>()?.GivesAsItGot == true) fills = true;
                if (l.Unfocused) cone = true;
                if (l.Unguided) open = true;
            }
            if (unaligned) list.Add("not aligned");
            if (fills) list.Add("stored beam not aligned");
            if (cone) list.Add("no focusing coil");
            if (open) list.Add("needs a guide coil");
            if (worstShaft < 0.999) list.Add($"shaft {worstShaft * 100:0}% contained");
            double have = DampeningFitted();
            if (Superlaser.Damping(have, ownPower) != DampingState.Enough)
                list.Add($"flux dampening {have:N0} of {ownPower:N0}");
            foreach (BeamTrace n in trace.All())
            {
                foreach (int id in n.TooStrong) { list.Add("too strong for guide coil"); break; }
                if (n.End == BeamEnd.Returned) list.Add("reflected back at generator");
                foreach (int id in n.Through)
                {
                    ModuleFFWReflector m = PartOf(id)?.FindModuleImplementing<ModuleFFWReflector>();
                    if (m == null || !n.PowerAt.TryGetValue(id, out double p)) continue;
                    if (p > m.hardMax) list.Add("reflector over limit");
                    else if (p > m.safePower && !m.Cooled(p)) list.Add($"reflector needs {(m.HeatKW(p) - m.passiveKW) / 1000:N0} MW cooling");
                }
            }
            SourceProblems(list);
            return list;
        }

        /// <summary>The beam power the ship's flux dampeners can handle between them (fuelled or not).</summary>
        double DampeningFitted()
        {
            double have = 0;
            ShipIndex ix = ShipIndex.Of(ShipParts());
            if (ix != null) foreach (ModuleFFWDampener d in ix.Dampeners) if (d != null) have += d.handles;
            return have;
        }

        protected virtual void SourceProblems(List<string> list)
        {
            Linked(out List<ModuleFFWCapacitor> all);
            if (all.Count == 0) list.Add("no capacitor bank");
            else if (Linked(out _).Count == 0) list.Add("capacitors not connected");
        }

        /// <summary>
        /// Its power with the console's faders all the way up (power modulators still hold it to the limits in their menus),
        /// and for each modulator on its path what the crystal after it would put out then (the fader sets each to a share of that).
        /// </summary>
        public double Unheld(Dictionary<ModuleFFWModulator, double> each)
        {
            if (trace == null || models.Count == 0) return ownPower;
            int me = idPart.IndexOf(part);
            if (me < 0) return ownPower;
            var caps = new double[models.Count];
            var mult = new double[models.Count];
            for (int i = 0; i < models.Count; i++) { caps[i] = models[i].CapPower; mult[i] = models[i].CrystalMultiplier; }
            foreach (var kv in chambers) if (kv.Value.Holds != null) models[kv.Key].CrystalMultiplier = kv.Value.Holds.Most;     // (a cracked one, at its most)
            try
            {
                var menu = new double[models.Count];
                for (int i = 0; i < models.Count; i++) models[i].CapPower = menu[i] = models[i].Kind == BeamPartKind.Modulator ? PartOf(i)?.FindModuleImplementing<ModuleFFWModulator>()?.MenuCap ?? 0 : 0;
                BeamTrace open = Superlaser.Trace(models[me], models, tu);
                double all = open != null ? open.TotalPower : ownPower;
                if (each != null)
                    for (int i = 0; i < models.Count; i++)
                    {
                        if (models[i].Kind != BeamPartKind.Modulator) continue;
                        ModuleFFWModulator m = PartOf(i)?.FindModuleImplementing<ModuleFFWModulator>();
                        if (m == null) continue;
                        models[i].CapPower = 1;
                        BeamTrace t = Superlaser.Trace(models[me], models, tu);
                        models[i].CapPower = menu[i];
                        double held = 0;
                        if (t != null) foreach (BeamTrace n in t.All()) if (n.Throttled.TryGetValue(i, out double h)) held += h;
                        if (held > 0) each[m] = menu[i] > 0 ? Math.Min(held + 1, menu[i]) : held + 1;
                    }
                return all;
            }
            finally { for (int i = 0; i < models.Count; i++) { models[i].CapPower = caps[i]; models[i].CrystalMultiplier = mult[i]; } }
        }

        // ---- The trace ----

        protected List<Part> ShipParts()
        {
            if (HighLogic.LoadedSceneIsEditor) return EditorLogic.fetch != null && EditorLogic.fetch.ship != null ? EditorLogic.fetch.ship.parts : null;
            return vessel != null ? vessel.parts : null;
        }

        BeamTrace Retrace()
        {
            idPart.Clear(); models.Clear(); chambers.Clear();
            ShipIndex ix = ShipIndex.Of(ShipParts());
            if (ix == null || self == null) return null;
            BeamPart gen = null;
            for (int k = 0; k < ix.BeamParts.Count; k++)
            {
                Part p = ix.BeamParts[k]; ModuleFFWBeamPart bp = ix.Beam[k];
                if (p == null || bp == null) continue;
                int id = idPart.Count;
                BeamPart m = bp.Model(id);
                if (p == part) { Source(m); gen = m; }
                ModuleFFWCrystalChamber ch = bp.Kind == BeamPartKind.Chamber ? p.FindModuleImplementing<ModuleFFWCrystalChamber>() : null;
                if (ch != null)
                {
                    chambers[id] = ch;
                    ModuleFFWCrystal c = ch.Holds;
                    if (c != null) { m.CrystalMultiplier = c.Now; m.CrystalMaxPower = c.maxPower; }
                }
                idPart.Add(p); models.Add(m);
            }
            BeamTrace t = gen != null ? Superlaser.Trace(gen, models, tu) : null;
            ghost.Clear();
            if (t != null)
            {
                // its own power (what it draws charge, dampeners and heat for); then, if it goes into a merger, with the
                // power other generators' beams bring into it, and which merged beams another generator carries on
                ownPower = t.TotalPower;
                bool merges = false;
                foreach (BeamTrace n in t.All()) if (n.End == BeamEnd.Merge) { merges = true; break; }
                if (merges)
                {
                    Superlaser.Repower(t, gen.BasePower, tu, id => MergerHub.Extra(PartOf(id), this));
                    // (with them it may be too strong for a guide coil past the merger: followed again, with their power in it)
                    if (Superlaser.Overpowered(t, tu) >= 0) t = Superlaser.Trace(gen, models, tu, id => MergerHub.Extra(PartOf(id), this));
                    Superlaser.Align(t, id => MergerHub.OthersAligned(PartOf(id), this));
                    Post(t);
                    foreach (BeamTrace n in t.All())
                        if ((n.Parent != null && ghost.Contains(n.Parent)) || (n.FromMerger >= 0 && !MergerHub.Leads(PartOf(n.FromMerger), this))) ghost.Add(n);
                }
            }
            if (t != null && Time.time >= nextClaim)
            {
                // (its own parts take its crystal's colour)
                nextClaim = Time.time + 0.5f;
                trace = t;
                Color c = CrystalColour(Unlit);
                SuperlaserTint.Claim(part, c);
                foreach (BeamTrace n in t.All()) { Color nc = NodeColour(n, Unlit); foreach (int id in n.Through) SuperlaserTint.Claim(PartOf(id), nc); }
                foreach (ModuleFFWCapacitor cap in Linked(out _, claim: c)) SuperlaserTint.Claim(cap.part, c);
            }
            Pin(t);
            return t;
        }
        float nextClaim;

        // ---- Its beams' points, fixed to the parts they're at ----
        // The path is followed in a physics step, but drawn every frame: by then the ship may have moved (flying, or picked up
        // and carried by another mod), so each point is kept from the part it's at, and drawn where that is now.

        sealed class Pins { public Transform[] Part; public Vector3[] At; public bool[] Mirror; public Vector3 Way; }
        readonly Dictionary<BeamTrace, Pins> pins = new Dictionary<BeamTrace, Pins>();

        void Pin(BeamTrace t)
        {
            pins.Clear();
            if (t == null) return;
            foreach (BeamTrace n in t.All())
            {
                // (its path's points, then where it leaves)
                int count = n.Path.Count + 1;
                var p = new Pins { Part = new Transform[count], At = new Vector3[count], Mirror = new bool[count] };
                for (int i = 0; i < count; i++)
                {
                    V3 at = i < n.Path.Count ? n.Path[i] : n.ExitPoint;
                    int near = Superlaser.Nearest(models, at);
                    Part on = PartOf(near);
                    Vector3 w = PointOf(at);
                    p.Part[i] = on != null ? on.transform : null;
                    p.At[i] = on != null ? on.transform.InverseTransformPoint(w) : w;
                    p.Mirror[i] = on != null && i > 0 && models[near].Kind == BeamPartKind.Reflector;
                    if (i == count - 1) p.Way = on != null ? on.transform.InverseTransformDirection(DirOf(n.ExitDir)) : DirOf(n.ExitDir);
                }
                pins[n] = p;
            }
        }

        static Vector3 Now(Pins p, int i) => p.Part[i] != null ? p.Part[i].TransformPoint(p.At[i]) : p.At[i];
        Vector3 ExitNow(BeamTrace n) => pins.TryGetValue(n, out Pins p) ? Now(p, p.At.Length - 1) : PointOf(n.ExitPoint);
        Vector3 WayNow(BeamTrace n)
        {
            if (!pins.TryGetValue(n, out Pins p)) return DirOf(n.ExitDir);
            Transform t = p.Part[p.Part.Length - 1];
            return t != null ? t.TransformDirection(p.Way) : p.Way;
        }

        protected double ownPower;
        readonly HashSet<BeamTrace> ghost = new HashSet<BeamTrace>();   // merged into a beam another generator carries on

        /// <summary>Tells the mergers its beams go into what it brings them (power, colour, whether it has got there).</summary>
        void Post(BeamTrace t)
        {
            var legs = new Dictionary<int, KeyValuePair<double, BeamLook>>();
            var arrived = new HashSet<int>(); var unaligned = new HashSet<int>();
            foreach (BeamTrace n in t.All())
            {
                if (n.End != BeamEnd.Merge) continue;
                legs.TryGetValue(n.EndPart, out var had);
                BeamLook c = NodeLook(n, Own);
                double pw = had.Key + n.Power;
                var mix = new BeamLook.Mix(); mix.Add(had.Value, had.Key); mix.Add(c, n.Power);
                legs[n.EndPart] = new KeyValuePair<double, BeamLook>(pw, mix.Any ? mix.Of() : c);
                if (HighLogic.LoadedSceneIsEditor || (active && front >= n.EndAt)) arrived.Add(n.EndPart);
                if (!n.Aligned) unaligned.Add(n.EndPart);
            }
            foreach (var kv in legs) MergerHub.Post(PartOf(kv.Key), this, kv.Value.Key, kv.Value.Value, arrived.Contains(kv.Key), !unaligned.Contains(kv.Key));
        }

        /// <summary>Its beams' power together, leaving out any merged into a beam another generator carries on.</summary>
        double LivePower { get { double s = 0; if (trace != null) foreach (BeamTrace l in trace.Leaves()) if (!ghost.Contains(l)) s += l.Power; return s; } }

        /// <summary>The colour of the crystal on its beam's path (one that won't break), or this.</summary>
        Color CrystalColour(Color none) => trace != null ? NodeColour(trace, none) : none;

        /// <summary>The colour of one of its beams: the last working crystal it, or the beam it was split from, went through.</summary>
        protected Color NodeColour(BeamTrace n, Color none) => NodeLook(n, BeamLook.Plain(none)).Colour;

        /// <summary>How one of its beams looks: as the last crystal it, or the beam it was split from, went through makes it.</summary>
        protected BeamLook NodeLook(BeamTrace n, BeamLook none)
        {
            for (BeamTrace t = n; t != null; t = t.Parent)
            {
                for (int i = t.Through.Count - 1; i >= 0; i--)
                {
                    int id = t.Through[i];
                    if (!chambers.TryGetValue(id, out ModuleFFWCrystalChamber ch)) continue;
                    ModuleFFWCrystal c = ch.Holds;
                    if (c != null) return c.Look;
                }
                if (t.FromMerger >= 0) return MergeLook(t, none);
            }
            return none;
        }

        // A merged beam: its beams' looks, blended by their power.
        BeamLook MergeLook(BeamTrace t, BeamLook none)
        {
            var mix = new BeamLook.Mix();
            if (t.Parent != null) mix.Add(NodeLook(t.Parent, none), t.Parent.Power);
            foreach (BeamTrace j in t.Joined) mix.Add(NodeLook(j, none), j.Power);
            foreach (var e in MergerHub.Others(PartOf(t.FromMerger), this)) mix.Add(e.Value, e.Key);
            return mix.Any ? mix.Of() : none;
        }

        protected Part PartOf(int id) => id >= 0 && id < idPart.Count ? idPart[id] : null;


        // ---- Capacitors: linked through conduits (attached end to end), banks chained to banks ----

        List<ModuleFFWCapacitor> Linked(out List<ModuleFFWCapacitor> all, Color? claim = null)
        {
            all = new List<ModuleFFWCapacitor>();
            var linked = new List<ModuleFFWCapacitor>();
            ShipIndex ix = ShipIndex.Of(ShipParts());
            if (ix == null) return linked;
            foreach (ModuleFFWCapacitor c in ix.Capacitors) if (c != null) all.Add(c);
            var seen = new HashSet<Part> { part };
            var queue = new Queue<Part>();
            foreach (Part n in PowerLinks.Neighbours(part)) if (n.FindModuleImplementing<ModuleFFWConduit>()?.network == "power" && seen.Add(n)) queue.Enqueue(n);
            while (queue.Count > 0)
            {
                Part p = queue.Dequeue();
                if (claim.HasValue) SuperlaserTint.Claim(p, claim.Value);
                foreach (Part n in PowerLinks.Neighbours(p))
                {
                    if (!seen.Add(n)) continue;
                    ModuleFFWCapacitor c = n.FindModuleImplementing<ModuleFFWCapacitor>();
                    if (c != null) { linked.Add(c); queue.Enqueue(n); }
                    else if (n.FindModuleImplementing<ModuleFFWConduit>()?.network == "power") queue.Enqueue(n);
                }
            }
            return linked;
        }


        // ---- Every frame ----

        public virtual void Update()
        {
            if (HighLogic.LoadedSceneIsEditor)
            {
                if (Time.time >= nextEditorTrace) { nextEditorTrace = Time.time + 0.25f; trace = Retrace(); ShowState(); }
                DrawPath();
                return;
            }
            if (HighLogic.LoadedSceneIsFlight) Sounds();
        }

        // The gravitational flux with too few dampeners: a faint warp round each part of its beam (VFX Reconfigured).
        float warpUntil, warpLevel;
        readonly List<Part> warpParts = new List<Part>();

        void LateUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight) return;
            Draw();       // (once everything has moved this frame)
            float k = Time.time < warpUntil ? 1 : warpLevel;
            if (k <= 0) return;
            if (Time.time >= warpUntil && trace != null && active) WarpOnBeam();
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
        void WarpOnBeam()
        {
            warpParts.Clear(); warpParts.Add(part);
            foreach (BeamTrace n in trace.All()) foreach (int id in n.Through) { Part p = PartOf(id); if (p != null && !warpParts.Contains(p)) warpParts.Add(p); }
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

        // Idle (not firing, pulling back, holding, switched on or hot), it looks at its beam's path four times a second,
        // not every physics step: tracing the beam through the ship is the costly part, and idle nothing needs it fresher.
        float nextIdleTrace, nextShow;
        const float IdleTrace = 0.25f;

        bool Idle => !active && !collapsing && !coasting && !manual && heat <= 0;

        public virtual void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || vessel == null) return;
            if (Gone) { active = collapsing = coasting = manual = false; front = tail = 0; return; }
            float dt = TimeWarp.fixedDeltaTime;
            bool idle = Idle, still = !active && !collapsing && !coasting && !manual;       // (still: only cooling, at most)
            if (idle && vessel.packed) return;
            if (!still || Time.time >= nextIdleTrace || trace == null) { trace = Retrace(); nextIdleTrace = Time.time + IdleTrace; }
            bool want = (manual || (Time.time >= tornUntil && ArrayTrigger())) && !vessel.packed;
            if (!active && want && still) { trace = Retrace(); nextIdleTrace = Time.time + IdleTrace; }   // (starting: a fresh one)
            if (active && !want && !coasting) Stop("");     // (coasting: held on, switched off, till the superlaser shuts it down)
            if (!active && want) TryStart();
            if (active) { Run(dt); if (part.State == PartStates.DEAD) return; }     // (its own beam can come back and destroy it)
            else if (collapsing) { Fade(dt); if (part == null || part.State == PartStates.DEAD) return; }
            if (heatLoop != null)
            {
                bool hot = active && !coasting;
                bool tell = hot || heatWasOn;        // (nothing to tell SystemHeat, idle, once it's told it's off: a reflection call each step)
                heatWasOn = hot;
                if (tell) {
                float share = hot && EndsAtTributaryArray && Convergence.OnStandby(vessel) ? StandbyLoad : 1;
                heatLoop.AddFlux(hot ? outletTemperature : 0, hot ? (float)Superlaser.HeatKW(trace != null ? ownPower : 0, 1, tu) * share : 0, hot); }
                if (overheated && heatLoop.Temperature <= restartTemperature) overheated = false;
            }
            else if (!active && heat > 0)
            {
                heat = Mathf.Max(0, heat - dt * maxFireSeconds / Mathf.Max(cooldownSeconds, 1) * (float)Superlaser.CoolingFactor(RadiatorKW(), tu));
                if (heat <= 0) overheated = false;
            }
            if (!active) warpLevel = 0;
            // (its part window's lines: while firing or with the window open, often; else every couple of seconds)
            if (Time.time >= nextShow) { nextShow = Time.time + (!idle || part.PartActionWindow != null ? 0.2f : 2); ShowState(); }
        }
        bool heatWasOn = true;

        /// <summary>The power modulators its beams go through.</summary>
        List<ModuleFFWModulator> Modulators()
        {
            var found = new List<ModuleFFWModulator>();
            if (trace == null) return found;
            foreach (BeamTrace n in trace.All())
                foreach (int id in n.Through)
                {
                    ModuleFFWModulator m = PartOf(id)?.FindModuleImplementing<ModuleFFWModulator>();
                    if (m != null && !found.Contains(m)) found.Add(m);
                }
            return found;
        }

        /// <summary>One of its beams goes out through this targeting array.</summary>
        public bool Reaches(Part array)
        {
            if (trace == null || array == null) return false;
            foreach (BeamTrace l in trace.Leaves()) if (l.End == BeamEnd.TargetingArray && PartOf(l.EndPart) == array) return true;
            return false;
        }

        bool ArrayTrigger()
        {
            if (trace == null) return false;
            // (a tributary fires only from the firing console)
            // (nor does one filling an accumulator: it's switched on there, or by its own button)
            foreach (BeamTrace l in trace.Leaves()) if (l.End == BeamEnd.TributaryArray || l.End == BeamEnd.Stored) return false;
            // its beams that go out through a targeting array fire with it (any of them)
            bool reaches = false;
            foreach (BeamTrace l in trace.Leaves())
            {
                if (l.End != BeamEnd.TargetingArray) continue;
                reaches = true;
                ModuleFFWTargetingArray a = PartOf(l.EndPart)?.FindModuleImplementing<ModuleFFWTargetingArray>();
                if (a != null && a.Trigger) return true;
            }
            if (reaches || !FiresAnyway) return false;
            // its beam doesn't get to an array (unfocused, struck, or straight out): it still fires with the ship's
            // targeting array, if no other generator's beam goes out through that one
            ShipIndex ix = ShipIndex.Of(vessel);
            foreach (ModuleFFWTargetingArray a in ix.Arrays)
            {
                if (a == null || !a.Trigger) continue;
                bool other = false;
                foreach (ModuleFFWBeamGenerator g in ix.Generators)
                    if (g != null && g != this && g.Reaches(a.part)) { other = true; break; }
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

        float CoolsIn => heat / maxFireSeconds * cooldownSeconds / (float)Superlaser.CoolingFactor(RadiatorKW(), tu);

        /// <summary>It can fire: not too hot, and with charge enough. If not, says why (<see cref="NoFire"/>).</summary>
        protected virtual bool Ready()
        {
            if (overheated) { NoFire(heatLoop != null ? $"Overheated: {heatLoop.Temperature:0} K" : $"Overheated: {CoolsIn:0} s"); return false; }
            List<ModuleFFWCapacitor> linked = Linked(out List<ModuleFFWCapacitor> all);
            if (all.Count == 0) { NoFire("No capacitor bank"); return false; }
            if (linked.Count == 0)
            {
                // nothing to carry the banks' charge to it: the charged ones overload (not those that feed another generator)
                var others = new HashSet<ModuleFFWCapacitor>();
                foreach (ModuleFFWBeamGenerator g in ShipIndex.Of(vessel).Generators) if (g != null && g != this) others.UnionWith(g.Linked(out _));
                foreach (ModuleFFWCapacitor c in all) if (c.Amount > 0.01 * c.Max && !others.Contains(c)) c.Overload();
                NoFire("Capacitors not connected");
                return false;
            }
            double have = 0; foreach (ModuleFFWCapacitor c in linked) have += c.Amount;
            if (have < ownPower * chargePerPower * 0.5) { NoFire("Not enough charge"); return false; }
            return true;
        }

        void TryStart()
        {
            if (trace == null) return;
            foreach (ModuleFFWModulator m in Modulators()) if (m.Overheated) { NoFire("Modulator overheated"); return; }
            if (!Ready()) return;
            active = true; front = tail = 0; collapsing = false; tornApart = false; toldShort = false; coasting = false; broken.Clear(); burning.Clear();
            foreach (Fx f in fx) f.NextImpact = 0;
            Play("superlaserStart");
            int beams = trace.BeamCount;
            Log.Info($"superlaser: firing ({(manual ? "its button" : "its targeting array")}): {ownPower:N0} power, {beams} beam(s), ends {trace.End} {trace.EndAt:0.#} m along");
        }

        float lastNoFire = -10;
        protected void NoFire(string why)
        {
            manual = false; Events[nameof(ToggleFire)].guiName = "Fire beam";
            if (Time.time - lastNoFire > 3) { lastNoFire = Time.time; Msg(why); }
        }

        /// <summary>Stops it at once and puts its button back to "Fire beam" (the tributaries exploding where they meet).</summary>
        public void Shutdown(string why) { manual = false; Events[nameof(ToggleFire)].guiName = "Fire beam"; if (active) Stop(why); }

        void Stop(string why)
        {
            if (active)
            {
                Play("superlaserStop", 0.9f);
                collapsing = front > 0; tail = 0;
            }
            else front = tail = 0;
            active = coasting = false;
            if (!collapsing) foreach (Fx f in fx) f.Hit = f.Out = false;
            if (!string.IsNullOrEmpty(why)) Msg(why);
        }

        protected void Msg(string s) { if (vessel != null && vessel.isActiveVessel) ScreenMessages.PostScreenMessage(s, 4, ScreenMessageStyle.UPPER_CENTER); }

        // It can't go on: if the superlaser is mid-shot, it holds its beam (drawing nothing) while the main beam thins away
        // and the sphere shrinks; the superlaser then shuts every tributary down. Else it stops now.
        protected void CantGoOn(string why)
        {
            manual = false; Events[nameof(ToggleFire)].guiName = "Fire beam";
            if (!coasting && EndsAtTributaryArray && Convergence.EndShot(vessel)) { coasting = true; coastUntil = Time.time + Convergence.CollapseAll + 1; if (!string.IsNullOrEmpty(why)) Msg(why); return; }
            Stop(why);
        }

        /// <summary>Its charge and heat for this step (load: the share of it it runs at). If it can't go on, stops it
        /// (<see cref="CantGoOn"/>) and returns false.</summary>
        protected virtual bool Supply(float dt, float load)
        {
            if (heatLoop != null)
            {
                if (heatLoop.Temperature >= shutdownTemperature)
                {
                    overheated = true;
                    Play("superlaserOverheat");
                    CantGoOn("Overheated");
                    return false;
                }
            }
            else
            {
                heat += dt * load;
                if (heat >= maxFireSeconds)
                {
                    overheated = true;
                    Play("superlaserOverheat");
                    CantGoOn("Overheated");
                    return false;
                }
            }
            // its charge
            List<ModuleFFWCapacitor> linked = Linked(out _);
            double need = ownPower * chargePerPower * dt * load, got = 0;
            foreach (ModuleFFWCapacitor c in linked) { if (got >= need) break; got += c.Drain(need - got); }
            if (got < need * 0.95) { CantGoOn("Out of charge"); return false; }
            return true;
        }

        void Run(float dt)
        {
            if (trace == null) { Stop(""); return; }
            if (coasting)
            {
                front += beamSpeed * dt;
                if (Time.time > coastUntil) { coasting = false; Stop(""); return; }
                Ends(dt);
                return;
            }
            float load = EndsAtTributaryArray && Convergence.OnStandby(vessel) ? StandbyLoad : 1;
            if (!Supply(dt, load)) return;
            front += beamSpeed * dt;
            if (load >= 1) Dampen(dt);      // (on standby its flux is small: no dampeners needed)
            else warpLevel = 0;
            if (!active) return;
            // what its power modulators hold back turns to heat in them; one too hot stops it
            foreach (BeamTrace n in trace.All())
            {
                if (ghost.Contains(n)) continue;
                foreach (var kv in n.Throttled)
                {
                    int at = n.Through.IndexOf(kv.Key);
                    if (at >= 0 && n.ThroughAt[at] > front) continue;
                    ModuleFFWModulator m = PartOf(kv.Key)?.FindModuleImplementing<ModuleFFWModulator>();
                    if (m == null) continue;
                    m.AddHeat(kv.Value, dt);
                    if (m.Overheated)
                    {
                        Play("superlaserOverheat");
                        CantGoOn("Modulator overheated");
                        return;
                    }
                }
            }
            shareNow = load;
            // what its beams have reached in the ship
            foreach (BeamTrace n in trace.All())
            if (!ghost.Contains(n))
            for (int i = 0; i < n.Through.Count; i++)
            {
                if (n.ThroughAt[i] > front) break;
                int id = n.Through[i];
                Part p = PartOf(id);
                if (p == null) continue;
                ModuleFFWBeamPart bp = p.FindModuleImplementing<ModuleFFWBeamPart>();
                if (bp != null) bp.Lit = 1;
                if (bp != null && bp.Kind == BeamPartKind.Reflector && n.PowerAt.TryGetValue(id, out double onto))
                {
                    p.FindModuleImplementing<ModuleFFWReflector>()?.Struck(onto * load, dt);
                    if (p.State == PartStates.DEAD || !active) return;      // (the mirror gave way: the beam is followed afresh next step)
                }
                if (chambers.TryGetValue(id, out ModuleFFWCrystalChamber ch))
                {
                    ch.Lit = 1;
                    ModuleFFWCrystal c = ch.Holds;
                    if (c != null) c.Lit = 1;
                    if (c != null && n.CrystalOver.TryGetValue(id, out double over)) c.Overload(over, dt);
                }
                if (bp != null && bp.Kind == BeamPartKind.Shaft)
                {
                    double c = n.Containment(id, tu);
                    if (c < 0.999) p.temperature += (1 - c) * p.maxTemp / Mathf.Max(shaftMeltSeconds, 0.1f) * dt;
                }
            }
            Ends(dt);
        }

        // Where each of its beams ends, once its front gets there.
        void Ends(float dt)
        {
            int k = 0;
            foreach (BeamTrace l in trace.Leaves())
            {
                Fx f = FxOf(k++);
                if (front < l.EndAt || ghost.Contains(l) || tail > 0 && tail >= l.EndAt + OutFor(l, f)) { f.Hit = f.Out = false; continue; }
                switch (l.End)
                {
                    case BeamEnd.Struck: f.Hit = f.Out = false; Burn(l, PartOf(l.EndPart), dt); break;
                    case BeamEnd.Cone: f.Hit = f.Out = false; Cone(l, dt); break;
                    case BeamEnd.Stored:
                        f.Hit = f.Out = false; lastMeet = Time.time;
                        PartOf(l.EndPart)?.FindModuleImplementing<ModuleFFWAccumulator>()?.Store(l.Power * shareNow * dt, NodeLook(l, Own), l.Aligned, l.Crystal);
                        break;
                    case BeamEnd.Returned:
                        f.Hit = f.Out = false;
                        if (active && front >= 2 * l.EndAt) { Backfire(l); return; }     // (there, and all the way back)
                        break;
                    default:
                        Outside(l, f, dt);
                        break;
                }
            }
        }

        float shareNow = 1;

        // Its beam has come back to it off a reflector: it's destroyed, in a blast as big as the beam was strong.
        void Backfire(BeamTrace l)
        {
            double power = l.Power;
            Log.Info($"superlaser: {part.partInfo?.name}'s own beam ({power:N0} power) came back to it off a reflector");
            Shutdown("");
            Vector3 at = part.transform.position;
            Visuals.Sparkle(at, 100, NodeColour(l, colour), 4, 60);
            Bda.CreateExplosion(at, Mathf.Clamp((float)power * BackfireTntPerPower, 50, 2e6f), "FarFutureWeaponry/FX/Hits/rodBlast", "FarFutureWeaponry/Sounds/superlaserImpact", vessel.vesselName, part.partInfo.title);
            part.explode();
        }
        const float BackfireTntPerPower = 0.02f;      // kg: 2 t for a 100,000-power beam

        void Dampen(float dt)
        {
            double need = ownPower, have = 0; int working = 0, fitted = 0;
            foreach (ModuleFFWDampener d in ShipIndex.Of(vessel).Dampeners)
            {
                if (d == null) continue;
                fitted++;
                if (d.Burn(dt)) { have += d.handles; working++; }
            }
            DampingState s = Superlaser.Damping(have, need);
            if (s == DampingState.None)
            {
                if (tornApart) return;
                tornApart = true;
                string why = fitted == 0 ? "No flux dampeners" : "Dampeners out of Graviolium";
                ScreenMessages.PostScreenMessage(why, 6, ScreenMessageStyle.UPPER_CENTER);
                Log.Info($"superlaser: {vessel.vesselName} torn apart: {fitted} dampener(s) fitted, {working} fuelled, handling {have:N0} of {ownPower:N0} power");
                // (a hard, fast shake: at most 5 degrees and 5 cm off, a new pose every 12-30 ms, moved each drawn frame; no colour ghosts,
                // only a faint warp round the beam's own parts)
                var how = new KrakenGlitch.Shaking { Angle = 5, CapAngle = true, Shift = 0.05f, ShiftShare = 1, KickMin = 0.012f, KickMax = 0.03f,
                                                     Follow = 0.85f, EveryFrame = true, Push = 0.3f, Ghosts = false, Screen = false };
                WarpOnBeam();
                warpUntil = Time.time + 4.5f;
                KrakenGlitch.Start(vessel, part.transform.position, 0, 2.5f, 0.3f, 35, 0.8f, how);
                // (and stays off: before, its button stayed on, so it fired again the next step and tore the ship again,
                // every step, till the charge ran out)
                manual = false; Events[nameof(ToggleFire)].guiName = "Fire beam";
                tornUntil = Time.time + 6;
                Stop("");
                return;
            }
            if (s != DampingState.Short) { warpLevel = 0; return; }
            // too few: the ship shakes, harder the fewer it has, and small parts break off
            float short_ = 1 - (float)(have / need);
            if (!toldShort)
            {
                toldShort = true;
                ScreenMessages.PostScreenMessage("Not enough flux dampeners", 6, ScreenMessageStyle.UPPER_CENTER);
            }
            warpLevel = 0.6f * short_;
            ScreenFx.Rumble(vessel, short_);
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
                    || m is ModuleFFWDampener || m is ModuleFFWTargetingArray || m is ModuleFFWPorts || m is ModuleFFWTributaryHead
                    || m is ModuleFFWDish || m is ModuleFFWModulator || m is ModuleFFWIonizer || m is ModuleFFWVent
                    || m is ModuleFFWReflector) return false;
            return true;
        }

        // A part in its way: burned through (then the beam goes on past where it was).
        void Burn(BeamTrace l, Part p, float dt)
        {
            if (p == null || p == part) return;
            burning.TryGetValue(p, out float t);
            t += dt; burning[p] = t;
            p.temperature += p.maxTemp * dt / Mathf.Max(burnSeconds, 0.05f);
            Bda.AddDamage(p, (float)(l.Power * damagePerPower * dt));
            if (Random.value < 0.4f) Visuals.Sparkle(PointOf(l.ExitPoint), 3, NodeColour(l, colour), 0.3f, 10);
            if (t > burnSeconds * 1.5f && p.vessel != null) { Log.Info($"superlaser: the beam burned through {p.partInfo?.name}"); p.explode(); }
        }

        // Unfocused (or unguided across too much open air): everything in the cone in front of where it sprays out, out to
        // its front, burns.
        void Cone(BeamTrace l, float dt)
        {
            Vector3 mouth = PointOf(l.ExitPoint), axis = DirOf(l.ExitDir);
            float reach = Mathf.Min(front - (float)l.EndAt + 2, coneRange), cos = Mathf.Cos(coneAngle * Mathf.Deg2Rad);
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
                    Bda.AddDamage(p, (float)(l.Power * damagePerPower * 0.3f * dt));
                }
            }
        }

        // Shut off: what's already on its way goes on to where it's going, and does there what it does, till the last of it's there.
        void Fade(float dt)
        {
            front += beamSpeed * dt; tail += beamSpeed * dt;
            bool left = false; int k = 0;
            if (trace != null)
                foreach (BeamTrace l in trace.Leaves())
                    if (tail < l.EndAt + OutFor(l, FxOf(k++))) left = true;
            if (left) Ends(dt);
            else { collapsing = false; front = tail = 0; foreach (Fx f in fx) f.Had = f.Hit = f.Out = false; }
        }

        // How much further its end has to get (as the beam moves in the ship) to be gone from outside it too.
        const float OutSeconds = 0.25f;
        float OutFor(BeamTrace l, Fx f) =>
            l.End == BeamEnd.TributaryArray ? f.Had ? f.Len * beamSpeed / Mathf.Max(tributarySpeed, 0.01f) : 0
            : l.End == BeamEnd.TargetingArray || l.End == BeamEnd.Open ? f.Had ? OutSeconds * beamSpeed : 0 : 0;

        // Out of the ship: through its targeting array's aim, or straight on; at once to whatever it hits. One of these
        // for each of its beams (they split), in the order of trace.Leaves().
        sealed class Fx { public Vector3 From, To; public bool Out, Hit, Had; public float NextImpact, Len, Far; public Transform On; public Vector3 FromOn, ToOn; }

        // How far out of its tributary array a beam has got (front past the array, at tributarySpeed); any other beam
        // out of the ship is out all at once.
        float OutLen(BeamTrace l) => l.End == BeamEnd.TributaryArray
            ? Mathf.Max(0, (front - (float)l.EndAt) * tributarySpeed / Mathf.Max(beamSpeed, 0.01f)) : float.MaxValue;
        readonly List<Fx> fx = new List<Fx>();
        Fx FxOf(int k) { while (fx.Count <= k) fx.Add(new Fx()); return fx[k]; }

        // Where it hits: a blast every so often, and on the ground a burn that glows and then stays dark, both bigger
        // the stronger it is.
        void Impact(BeamTrace l, Fx f, RaycastHit hit, Part target)
        {
            float power = (float)l.Power;
            Color c = NodeColour(l, colour);
            if (Time.time >= f.NextImpact)
            {
                f.NextImpact = Time.time + impactSeconds * Random.Range(0.8f, 1.2f);
                float tnt = Mathf.Max(0.1f, power * impactTntPerPower);
                if (!Bda.CreateExplosion(hit.point + hit.normal * 0.3f, tnt, "FarFutureWeaponry/FX/Hits/droneBlast", "FarFutureWeaponry/Sounds/superlaserImpact",
                                         vessel.vesselName, part.partInfo.title))
                    Visuals.Sparkle(hit.point, 25, c, 1.2f, 30);
            }
            if (target == null)
                Scorches.Burn(f, hit.point, hit.normal, Mathf.Clamp(Mathf.Sqrt(power) * scorchPerRootPower, 0.8f, 15), c, FlightGlobals.currentMainBody);
        }

        void Outside(BeamTrace l, Fx f, float dt)
        {
            f.Out = true;
            Vector3 from = PointOf(l.ExitPoint), dir = DirOf(l.ExitDir);
            if (l.End == BeamEnd.TargetingArray)
            {
                ModuleFFWTargetingArray a = PartOf(l.EndPart)?.FindModuleImplementing<ModuleFFWTargetingArray>();
                if (a != null) { from = a.Mouth; dir = a.Forward; }
            }
            // out of a tributary array: towards where the ship's tributaries meet, and only that far (they meet there)
            float reach = range; bool meeting = false;
            if (l.End == BeamEnd.TributaryArray)
            {
                // (not able to aim there: straight out of the head at rest)
                bool has = Convergence.Point(vessel.parts, out Vector3 meet, out _, out _);
                Convergence.Reach r = Convergence.Aim(PartOf(l.EndPart), has ? meet : from + dir * 100, vessel.parts, out Vector3 mouth, out Vector3 aim);
                from = mouth; dir = aim;
                if (has && r == Convergence.Reach.Ok) { reach = Vector3.Distance(mouth, meet); meeting = true; }
                // (it grows out to there at tributarySpeed: it meets the others once it gets there)
                float got = OutLen(l);
                if (got < reach) { reach = got; meeting = false; }
            }
            f.From = from; f.To = from + dir * reach; f.Had = true; f.Len = reach;
            const int mask = (1 << 0) | (1 << 15) | (1 << 17);
            RaycastHit[] hits = Physics.RaycastAll(from, dir, reach, mask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; RaycastHit hit = default; bool any = false;
            foreach (RaycastHit h in hits)
            {
                Part hp = h.collider != null ? h.collider.GetComponentInParent<Part>() : null;
                if (hp != null && hp.vessel == vessel) continue;
                if (h.distance < best) { best = h.distance; hit = h; any = true; }
            }
            if (!any)
            {
                f.Hit = false; Hold(l, f);
                if (meeting) { lastMeet = Time.time; Convergence.Report(vessel, f, this, from, dir, l.Power, l.Aligned, NodeLook(l, Own), !active); }
                return;
            }
            f.To = hit.point;
            f.Hit = true; Hold(l, f);
            Part target = hit.collider.GetComponentInParent<Part>();
            Impact(l, f, hit, target);
            if (target != null)
            {
                Bda.AddDamage(target, (float)(l.Power * damagePerPower * dt));
                target.temperature += target.maxTemp * dt / Mathf.Max(burnSeconds * 3, 0.1f);
            }
            if (Random.value < 0.5f) Visuals.Sparkle(hit.point, 4, NodeColour(l, colour), 0.6f, 20);
        }

        // Where it leaves, and which way, from the part it leaves by (Follow).
        void Hold(BeamTrace l, Fx f)
        {
            Part by = PartOf(l.EndPart); f.On = by != null ? by.transform : part.transform;
            f.FromOn = f.On.InverseTransformPoint(f.From);
            Vector3 d = f.To - f.From; f.Far = d.magnitude;
            f.ToOn = f.Far > 1e-4f ? f.On.InverseTransformDirection(d / f.Far) : Vector3.zero;
        }

        static Vector3 PointOf(V3 v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z);
        static Vector3 DirOf(V3 v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z).normalized;

        // ---- State ----

        void ShowState()
        {
            // (a tributary is switched on from the dish's firing console, not here)
            if (HighLogic.LoadedSceneIsFlight) Events[nameof(ToggleFire)].guiActive = !EndsAtTributaryArray;
            if (trace == null) { beamState = "—"; return; }
            int beams = trace.BeamCount; bool weak = false, over = trace.AnyCrystalOver;
            var ends = new List<string>();
            foreach (BeamTrace l in trace.Leaves()) { string end = ghost.Contains(l) ? "merges with another" : EndText(l); if (!ends.Contains(end)) ends.Add(end); }
            foreach (BeamTrace n in trace.All()) weak |= n.TooStrong.Count > 0;
            beamState = (beams > 1 ? $"{beams} beams: " : "") + string.Join(", ", ends) + (weak ? ", too strong for a guide coil" : "");
            foreach (BeamTrace n in trace.All())
                foreach (int id in n.Shafts) if (n.Containment(id, tu) is double c && c < 0.999) { beamState += $", shaft {c * 100:0}% contained"; break; }
            powerState = $"{LivePower:N0}" + (over ? ", crystal overloaded" : "");
            dampState = $"{DampeningFitted():N0} / {ownPower:N0}";
            ShowSource();
        }

        /// <summary>Its charge and heat, for its menu.</summary>
        protected virtual void ShowSource()
        {
            List<ModuleFFWCapacitor> linked = Linked(out List<ModuleFFWCapacitor> all);
            double amt = 0, max = 0; foreach (ModuleFFWCapacitor c in linked) { amt += c.Amount; max += c.Max; }
            chargeState = all.Count == 0 ? "no capacitor bank" : linked.Count == 0 ? "not connected" :
                $"{amt:0} / {max:0} ({(ownPower > 0 ? amt / (ownPower * chargePerPower) : 0):0.#} s)";
            if (heatLoop != null)
                heatState = $"{heatLoop.Temperature:0} / {shutdownTemperature:0} K" + (overheated ? ", OVERHEATED" : "");
            else
                heatState = overheated ? $"OVERHEATED ({CoolsIn:0} s)" : $"{heat:0} / {maxFireSeconds:0} s";
        }

        // What a beam ends at, or what's wrong with it.
        string EndText(BeamTrace l)
        {
            switch (l.End)
            {
                case BeamEnd.TargetingArray: return "targeting array";
                case BeamEnd.TributaryArray: return l.Aligned ? "tributary array" : "tributary array, NOT ALIGNED";
                case BeamEnd.Cone: return l.Unguided ? "NEEDS A GUIDE COIL" : "NO FOCUSING COIL";
                case BeamEnd.Stored: return "accumulator";
                case BeamEnd.Returned: return "REFLECTED STRAIGHT BACK";
                case BeamEnd.Struck: return $"HITS {PartOf(l.EndPart)?.partInfo?.title ?? "a part"}";
                default: return "no targeting array";
            }
        }

        // ---- Drawing ----

        /// <summary>
        /// One of its beams' line through the ship: its traced path (a split beam's from the splitter); ending in a
        /// targeting array, it goes up the array's axis to the head's pivot, where the head turns it, and out of its mouth.
        /// </summary>
        List<Vector3> Route(BeamTrace n)
        {
            var pts = new List<Vector3>();
            if (pins.TryGetValue(n, out Pins p)) for (int i = 0; i < n.Path.Count; i++) pts.Add(Now(p, i));
            else foreach (V3 v in n.Path) pts.Add(PointOf(v));
            if (n.End == BeamEnd.TargetingArray && pts.Count > 0)
            {
                ModuleFFWTargetingArray a = PartOf(n.EndPart)?.FindModuleImplementing<ModuleFFWTargetingArray>();
                if (a != null) { pts[pts.Count - 1] = a.Pivot; pts.Add(a.Mouth); }
            }
            else if (n.End == BeamEnd.TributaryArray && pts.Count > 0)
            {
                ModuleFFWTributaryHead h = PartOf(n.EndPart)?.FindModuleImplementing<ModuleFFWTributaryHead>();
                if (h != null && h.Pivot.HasValue) pts[pts.Count - 1] = h.Pivot.Value;
            }
            return pts;
        }

        // One stretch of a beam in the ship, that looks the same all along: to a mirror's face, or a part that changes it, or its end.
        sealed class Piece { public readonly List<Vector3> Pts = new List<Vector3>(); public BeamLook Look; public double Power; public bool Tip; public Vector4 CutA, CutB; }

        // A beam's stretches between these two places along it (m from the muzzle), on this route. As it comes out of its source it
        // looks plain; each crystal it goes through gives it its look from there on. A mirror's face ends one stretch and
        // starts the next, so it runs onto the face and off it, not round a bend in front of it.
        List<Piece> Pieces(BeamTrace n, List<Vector3> route, double from, double to)
        {
            var found = new List<Piece>();
            if (route.Count < 2) return found;
            pins.TryGetValue(n, out Pins pin);
            List<BeamPlan.Change> changes = BeamPlan.Changes(n, tu);
            BeamLook look = StartLook(n, Own); double power = changes[0].Power; int next = 1;
            Piece now = null; double at = n.StartAt; Vector4 off = Vector4.zero;      // (off: the face of the mirror it comes off)
            void Put(Vector3 p) { if (now.Pts.Count == 0 || (now.Pts[now.Pts.Count - 1] - p).sqrMagnitude > 1e-6f) now.Pts.Add(p); }
            void End() { if (now != null && now.Pts.Count > 1) found.Add(now); now = null; }
            for (int i = 1; i < route.Count; i++)
            {
                Vector3 a = route[i - 1], b = route[i]; double len = Vector3.Distance(a, b), end = at + len;
                if (len < 1e-4) continue;
                double s = at;
                while (true)
                {
                    double e = next < changes.Count && changes[next].At <= end ? Math.Max(s, changes[next].At) : end;
                    double x = Math.Max(s, from), y = Math.Min(e, to);
                    if (y > x)
                    {
                        if (now == null) { now = new Piece { Look = look, Power = power, CutA = off }; off = Vector4.zero; }
                        Put(Vector3.Lerp(a, b, (float)((x - at) / len))); Put(Vector3.Lerp(a, b, (float)((y - at) / len)));
                    }
                    if (next < changes.Count && changes[next].At <= end)
                    {
                        End(); power = changes[next].Power;
                        if (changes[next].Crystal >= 0 && chambers.TryGetValue(changes[next].Crystal, out ModuleFFWCrystalChamber ch) && ch.Holds != null) look = ch.Holds.Look;
                        next++; s = e;
                        continue;
                    }
                    break;
                }
                at = end;
                if (pin != null && i < n.Path.Count && pin.Mirror[i])
                {
                    // (cut along its face, on the side the beam's on)
                    Vector3 face = pin.Part[i].up; if (Vector3.Dot(face, a - b) < 0) face = -face;
                    var plane = new Vector4(face.x, face.y, face.z, -Vector3.Dot(face, b));
                    if (now != null && to >= at - 1e-3) now.CutB = plane;
                    End();
                    off = from <= at ? plane : Vector4.zero;
                }
            }
            End();
            // (round where it's still on its way; flat where it runs into something, or on into its next stretch)
            if (found.Count > 0) found[found.Count - 1].Tip = to < at - 1e-3;
            return found;
        }

        /// <summary>How one of its beams looks where it starts: as its source makes it, or as the beams before it were.</summary>
        BeamLook StartLook(BeamTrace n, BeamLook own) => n.Parent == null ? own : n.FromMerger >= 0 ? MergeLook(n, own) : NodeLook(n.Parent, own);

        float WidthOf(double power, BeamLook look) => Mathf.Clamp((float)power * widthPerPower, 0.3f, maxWidth) * look.Width;

        // Where it leaves the ship and what it reaches, as the ship is now. (One that hits something keeps to what it hits.)
        void Follow(BeamTrace n, Fx f)
        {
            if (!f.Had || f.On == null) return;
            f.From = f.On.TransformPoint(f.FromOn);
            if (!f.Hit) f.To = f.From + f.On.TransformDirection(f.ToOn) * f.Far;
        }

        void HideLines(int from)
        {
            for (int i = from; i < inners.Count; i++)
            {
                if (inners[i] != null) inners[i].enabled = false;
                if (outers[i] != null) outers[i].enabled = false;
                if (flames[i] != null) flames[i].enabled = false;
            }
        }

        /// <summary>It, or its craft, is destroyed (KSP keeps the craft being flown, and its last part, in the scene).</summary>
        protected bool Gone => part == null || part.State == PartStates.DEAD || vessel == null || vessel.state == Vessel.State.DEAD;

        // Its part switched off, as KSP does with one that's destroyed: no more frames to put its beams away in (they're drawn in the
        // world, not on the part, and a stretch of beam used to stay where a craft had blown up).
        public virtual void OnDisable()
        {
            HideLines(0); HideCones(0);
            foreach (LineRenderer l in paths) if (l != null) l.enabled = false;
            if (sizzle != null) sizzle.Stop();
        }

        void Draw()
        {
            if ((!active && !collapsing) || trace == null || Gone) { HideLines(0); HideCones(0); foreach (Fx f in fx) f.Out = false; return; }
            // each of its beams through the ship, as far as its front has got, and out to what it hits; one sprayed out
            // (unfocused, or across too much open air) a wide cone from where it sprays out, growing as its front moves out
            int k = 0, leaf = 0, cones = 0;
            foreach (BeamTrace n in trace.All())
            {
                Fx f = n.Branches.Count == 0 && n.End != BeamEnd.Merge ? FxOf(leaf++) : null;
                if (front <= n.StartAt || ghost.Contains(n)) continue;
                bool past = tail > 0 && tail >= n.EndAt;      // (shut off, and all of it has left the ship)
                if (n.End == BeamEnd.Cone && n.Branches.Count == 0 && front >= n.EndAt && !past)
                    ShowCone(cones++, ExitNow(n), WayNow(n), Mathf.Min(front - (float)n.EndAt + 2, coneRange), n.Unfocused ? colour : NodeColour(n, colour), 1.2f + 0.3f * Mathf.Sin(Time.time * 29));
                if (n.Unfocused) continue;      // (no beam: only the cone out of the generator)
                bool all = front >= n.EndAt;
                BeamLook look = NodeLook(n, Own);
                float w = WidthOf(n.Power, look);
                var pts = new List<Vector3>();
                if (!past)
                    foreach (Piece p in Pieces(n, Route(n), tail, all ? double.MaxValue : front))
                    {
                        float wide = WidthOf(p.Power, p.Look) * (n.End == BeamEnd.Returned && front > n.EndAt ? 1.7f : 1);      // (coming back on itself)
                        bool fire = BeamFire.Shows(p.Look);
                        // (a violent one's flames, wider than it is: kept within the rings while it's in the ship)
                        float slim = fire ? Mathf.Min(wide, BeamFire.BeamInShip) : wide, flames = Mathf.Min(wide * BeamFire.Wider, BeamFire.InShip);
                        if (beamMat != null && FfwShaders.BeamLine != null) Onto(p, fire ? Mathf.Max(slim, flames) : slim);
                        cutA = p.CutA; cutB = p.CutB;
                        Strand(k++, p.Pts, p.Look, slim, slim, flames, flames, 0, 1, p.Tip);
                        cutA = cutB = Vector4.zero;
                        pts.AddRange(p.Pts);
                    }
                if (f != null) Follow(n, f);
                if (f != null && f.Out && all && f.Had)
                {
                    // out of the ship: from where it leaves, or as far on as the end of it has got
                    Vector3 from = f.From, to = f.To; float len = Vector3.Distance(from, to), gone = 0;
                    if (past) { gone = Mathf.Clamp01((float)(tail - n.EndAt) / Mathf.Max(OutFor(n, f), 1e-3f)); from = Vector3.Lerp(f.From, to, gone); len *= 1 - gone; }
                    if (len > 0.05f)
                    {
                        bool burns = BeamFire.Shows(look), meets = n.End == BeamEnd.TributaryArray;
                        float fire = w * BeamFire.Wider, full = w;
                        if (burns && meets) { fire = Mathf.Min(fire, BeamFire.Tributary); full = Mathf.Min(w, fire * 0.6f); }
                        if (burns && fire > BeamFire.InShip)
                        {
                            // (widening from what it was in the ship; into the sphere where the tributaries meet, it draws in again)
                            float at = Mathf.Min(BeamFire.WidensOver, len * 0.5f), draws = meets ? 1 - Mathf.Min(6, len * 0.35f) / len : 1;
                            float slim = past ? full : Mathf.Min(w, BeamFire.BeamInShip), start = past ? fire : BeamFire.InShip;
                            var o = new List<Vector3> { from, Vector3.Lerp(from, to, at / len) };
                            if (draws < 1) o.Add(Vector3.Lerp(from, to, draws));
                            o.Add(to);
                            Strand(k++, o, look, slim, full, start, fire, at / len, draws);
                        }
                        else Strand(k++, new List<Vector3> { from, to }, look, w, w, fire, fire, 0, 1, !meets);
                        pts.Add(from); pts.Add(to);
                    }
                }
                if (pts.Count < 2) continue;
                if (look.Shake > 1.01f && FlightCamera.fetch != null && FlightCamera.fetch.mainCamera != null)
                {
                    Vector3 eye = FlightCamera.fetch.mainCamera.transform.position; float near = float.MaxValue;
                    for (int i = 1; i < pts.Count; i++) near = Mathf.Min(near, Convergence.Distance(eye, pts[i - 1], pts[i]));
                    ScreenFx.Near(Mathf.Pow(Mathf.Clamp01(1 - near / (w * 40 + 60)), 2) * 0.35f * (look.Shake - 1));
                }
            }
            HideLines(k);
            HideCones(cones);
        }

        // A stretch that ends at a mirror's face carried on through it, far enough for both its edges to reach it: what's behind is cut off.
        static void Onto(Piece p, float wide)
        {
            int n = p.Pts.Count;
            float More(Vector3 way, Vector4 plane) { float c = Mathf.Abs(Vector3.Dot(way, plane)); return wide * 0.5f * Mathf.Sqrt(Mathf.Max(0, 1 - c * c)) / Mathf.Max(c, 0.17f); }
            if (p.CutB != Vector4.zero) { Vector3 way = (p.Pts[n - 1] - p.Pts[n - 2]).normalized; p.Pts[n - 1] += way * More(way, p.CutB); }
            if (p.CutA != Vector4.zero) { Vector3 way = (p.Pts[0] - p.Pts[1]).normalized; p.Pts[0] += way * More(way, p.CutA); }
        }
        Vector4 cutA, cutB; MaterialPropertyBlock lines;
        static readonly int CutA = Shader.PropertyToID("_CutA"), CutB = Shader.PropertyToID("_CutB");

        // One stretch of a beam: its core, its glow, and a violent one's flames; as wide as the first of each pair where it starts,
        // the second from so far along it on (0-1; 0: all along it), and drawing in from so far along to its end (1: it doesn't).
        void Strand(int i, List<Vector3> pts, BeamLook look, float w0, float w1, float fire0, float fire1, float widens, float draws = 1, bool round = false)
        {
            while (i >= inners.Count) MakeLines();
            LineRenderer inner = inners[i], outer = outers[i], flame = flames[i];
            Color c = look.Colour;
            inner.numCapVertices = outer.numCapVertices = round ? 4 : 0;
            Vector3[] at = pts.ToArray();
            inner.positionCount = at.Length; inner.SetPositions(at);
            Wide(inner, w0, w1, widens, 0.35f, draws);
            inner.startColor = inner.endColor = Color.Lerp(c, Color.white, 0.6f);
            inner.enabled = true;
            outer.positionCount = at.Length; outer.SetPositions(at);
            Wide(outer, w0, w1, widens, 0.9f * look.Flicker(i), draws);
            outer.startColor = outer.endColor = new Color(c.r, c.g, c.b, 0.8f);
            outer.enabled = true;
            if (lines == null) lines = new MaterialPropertyBlock();
            lines.SetVector(CutA, cutA); lines.SetVector(CutB, cutB); inner.SetPropertyBlock(lines); outer.SetPropertyBlock(lines);
            flame.enabled = BeamFire.Shows(look);
            if (!flame.enabled) return;
            float len = 0; for (int j = 1; j < at.Length; j++) len += Vector3.Distance(at[j - 1], at[j]);
            flame.sharedMaterial = BeamFire.Mat;
            flame.positionCount = at.Length; flame.SetPositions(at);
            Wide(flame, fire0, fire1, widens, 1, draws);
            if (block == null) block = new MaterialPropertyBlock();
            BeamFire.Set(block, look, len, fire1, 1); block.SetVector(CutA, cutA); block.SetVector(CutB, cutB);
            flame.SetPropertyBlock(block);
        }
        static readonly AnimationCurve even = AnimationCurve.Constant(0, 1, 1);
        static void Wide(LineRenderer l, float w0, float w1, float widens, float times, float draws)
        {
            l.widthCurve = widens <= 0 ? even : draws < 1 ? new AnimationCurve(new Keyframe(0, w0 / w1), new Keyframe(widens, 1), new Keyframe(draws, 1), new Keyframe(1, 0.3f)) : new AnimationCurve(new Keyframe(0, w0 / w1), new Keyframe(widens, 1), new Keyframe(1, 1));
            l.widthMultiplier = w1 * times;
        }

        void MakeLines()
        {
            if (beamMat == null)
            {
                beamMat = Visuals.Additive(Visuals.Ribbon, Color.white);
                if (FfwShaders.BeamLine != null) beamMat.shader = FfwShaders.BeamLine;
            }
            inners.Add(Line("FFW superlaser core", beamMat));
            outers.Add(Line("FFW superlaser beam", beamMat));
            flames.Add(Line("FFW superlaser beam fire", beamMat));
        }
        readonly List<LineRenderer> flames = new List<LineRenderer>();
        MaterialPropertyBlock block;

        /// <summary>What draws its beam (for the impact frames).</summary>
        public IEnumerable<Renderer> BeamRenderers()
        {
            foreach (LineRenderer l in inners) if (l != null) yield return l;
            foreach (LineRenderer l in outers) if (l != null) yield return l;
            foreach (LineRenderer l in paths) if (l != null) yield return l;
            foreach (GameObject g in coneGOs) if (g != null) foreach (Renderer r in g.GetComponentsInChildren<Renderer>()) yield return r;
        }

        static LineRenderer Line(string name, Material m)
        {
            var lr = new GameObject(name).AddComponent<LineRenderer>();
            lr.useWorldSpace = true; lr.material = m; lr.numCapVertices = 4; lr.numCornerVertices = 4;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        // The sprayed-out cones: hollow, see-through cones (unit length along +Z, scaled), bright at the mouth, fading out.
        readonly List<GameObject> coneGOs = new List<GameObject>();
        readonly List<Material> coneMats = new List<Material>();
        Mesh coneMesh;

        void ShowCone(int i, Vector3 mouth, Vector3 axis, float length, Color c, float bright)
        {
            while (coneGOs.Count <= i) MakeCone();
            GameObject go = coneGOs[i];
            go.transform.position = mouth;
            go.transform.rotation = Quaternion.LookRotation(axis);
            go.transform.localScale = new Vector3(length, length, length);
            coneMats[i].SetColor("_TintColor", new Color(c.r * 0.5f * bright, c.g * 0.5f * bright, c.b * 0.5f * bright, 0.5f));
            go.SetActive(true);
        }

        void HideCones(int from) { for (int i = from; i < coneGOs.Count; i++) if (coneGOs[i] != null) coneGOs[i].SetActive(false); }

        void MakeCone()
        {
            if (coneMesh == null) coneMesh = ConeMesh();
            var go = new GameObject("FFW superlaser cone");
            go.AddComponent<MeshFilter>().sharedMesh = coneMesh;
            var mr = go.AddComponent<MeshRenderer>();
            Material m = Visuals.Additive(Visuals.White, Color.white);
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            go.SetActive(false);
            coneGOs.Add(go); coneMats.Add(m);
        }

        Mesh ConeMesh()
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
            return mesh;
        }

        // In the editor: a thin line along each of its beams' paths (its colour where it gets out, red where it strikes a
        // part), or the cone it would spray out in, unfocused (red).
        readonly List<KeyValuePair<Vector3, Vector3>> miss = new List<KeyValuePair<Vector3, Vector3>>();

        void DrawPath()
        {
            int k = 0, cones = 0;
            miss.Clear();
            {
                if (trace != null)
                    foreach (BeamTrace n in trace.All())
                    {
                        if (n.End == BeamEnd.Cone && n.Branches.Count == 0)
                            ShowCone(cones++, ExitNow(n), WayNow(n), 10, new Color(1, 0.2f, 0.15f), 0.8f);
                        if (n.Unfocused) continue;
                        List<Vector3> pts = Route(n);
                        // (through the ship in the colours it has there; the rest in the one it ends with)
                        bool bad = n.End == BeamEnd.Struck || n.End == BeamEnd.Returned;
                        foreach (Piece p in Pieces(n, pts, 0, double.MaxValue)) ShowPath(k++, p.Pts, bad ? new Color(1, 0.25f, 0.2f) : p.Look.Colour, 0.9f, 0.12f);
                        if (pts.Count > 1) pts.RemoveRange(0, pts.Count - 1);
                        if (n.End == BeamEnd.TargetingArray)
                        {
                            ModuleFFWTargetingArray a = PartOf(n.EndPart)?.FindModuleImplementing<ModuleFFWTargetingArray>();
                            pts.Add((a != null ? a.Mouth : pts[pts.Count - 1]) + (a != null ? a.Forward : WayNow(n)) * 6);
                        }
                        else if (n.End == BeamEnd.TributaryArray && Convergence.Point(ShipParts(), out Vector3 meet, out Vector3 axis, out bool dish)
                                 && Convergence.Aim(PartOf(n.EndPart), meet, ShipParts(), out Vector3 mouth, out _) == Convergence.Reach.Ok)
                        {
                            // to where the tributaries meet, and on along the dish's axis
                            pts.Add(mouth); pts.Add(meet);
                            if (dish) pts.Add(meet + axis * 15);
                        }
                        else if (n.End == BeamEnd.Open || n.End == BeamEnd.TributaryArray)
                        {
                            pts.Add(ExitNow(n) + WayNow(n) * 6);
                            // (a tributary array that can't aim at its meeting point: a faint red line to where it should aim)
                            if (n.End == BeamEnd.TributaryArray && Convergence.TributaryArray(PartOf(n.EndPart), out Vector3 m0, out _)
                                && Convergence.Point(ShipParts(), out Vector3 meet0, out _, out _))
                                miss.Add(new KeyValuePair<Vector3, Vector3>(m0, meet0));
                        }
                        if (pts.Count < 2) continue;
                        ShowPath(k++, pts, bad ? new Color(1, 0.25f, 0.2f) : NodeColour(n, colour), 0.9f, 0.12f);
                    }
            }
            foreach (var mm in miss)
            {
                ShowPath(k++, new List<Vector3> { mm.Key, mm.Value }, new Color(1, 0.2f, 0.15f), 0.5f, 0.05f);
            }
            for (int i = k; i < paths.Count; i++) paths[i].enabled = false;
            HideCones(cones);
        }

        void ShowPath(int i, List<Vector3> pts, Color c, float alpha, float width)
        {
            if (pathMat == null) pathMat = Visuals.Additive(Visuals.White, Color.white);
            while (i >= paths.Count) paths.Add(Line("FFW superlaser path", pathMat));
            LineRenderer path = paths[i];
            path.positionCount = pts.Count; path.SetPositions(pts.ToArray());
            c.a = alpha; path.startColor = path.endColor = c;
            path.startWidth = path.endWidth = width;
            path.enabled = true;
        }

        public virtual void OnDestroy()
        {
            foreach (LineRenderer l in inners) if (l != null) Destroy(l.gameObject);
            foreach (LineRenderer l in outers) if (l != null) Destroy(l.gameObject);
            foreach (LineRenderer l in flames) if (l != null) Destroy(l.gameObject);
            foreach (LineRenderer l in paths) if (l != null) Destroy(l.gameObject);
            foreach (GameObject g in coneGOs) if (g != null) Destroy(g);
            foreach (Material m in coneMats) if (m != null) Destroy(m);
            if (coneMesh != null) Destroy(coneMesh);
            if (sizzleGo != null) Destroy(sizzleGo);
            heatLoop?.AddFlux(0, 0, false);
            if (beamMat != null) Destroy(beamMat);
            if (pathMat != null) Destroy(pathMat);
        }
    }
}
