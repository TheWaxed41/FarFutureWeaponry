using System;
using System.Collections.Generic;
using UnityEngine;
using FarFutureWeaponry.Core;

namespace FarFutureWeaponry
{
    /// <summary>
    /// A beam accumulator: stores the beam that goes squarely into its base, as power x seconds, with no limit. Switched on
    /// (from the firing console, its menu, or the targeting array its beam leaves by) it gives a beam of its own out of its
    /// top, of the power it's set to (up to <see cref="BeamStore.MaxOutput"/>), till it's empty. It's a beam source just as a
    /// generator is (<see cref="ModuleFFWBeamGenerator"/>: its beam is traced, drawn, merged, dampened and met the same way);
    /// only what it runs on differs.
    /// Containing what it holds takes ElectricCharge, more the more it holds. Short of it, its containment fails in
    /// <see cref="failSeconds"/> seconds; it then explodes, as it does destroyed any other way, as hard as what it held.
    /// Its beam looks like what went in, and is aligned if everything that went in was.
    /// </summary>
    public class ModuleFFWAccumulator : ModuleFFWBeamGenerator
    {
        [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "Output", guiUnits = " M", guiFormat = "0.##"),
         UI_FloatRange(minValue = 0, maxValue = 50, stepIncrement = 0.05f, scene = UI_Scene.All)]
        public float output = 1;                              // millions of beam power
        [KSPField(isPersistant = true)] public double stored;    // power x seconds
        [KSPField(isPersistant = true)] public bool storedAligned, storedCrystal;
        [KSPField(isPersistant = true)] public double field = 1;    // its containment, 0-1
        [KSPField] public float ecPerMillion = 100;           // ElectricCharge a second for each million power-seconds it holds
        [KSPField] public float failSeconds = 3;
        [KSPField(guiActive = true, guiName = "Containment")] public string fieldState = "";
        // where the beam swirls inside it (part-local, along its axis)
        [KSPField] public float swirlLength = 2.6f;
        [KSPField] public float swirlRadius = 1.05f;
        [KSPField] public Vector3 swirlCentre = Vector3.zero;

        BeamLook look = BeamLook.Plain(SuperlaserTint.Idle);
        bool blown, hooked;
        float lastIn = -10, inRate, lastWarn = -100;

        public double Stored => stored;
        public double Output { get => output * 1e6; set => output = (float)(Math.Max(0, Math.Min(BeamStore.MaxOutput, value)) / 1e6); }
        public double ContainEC => BeamStore.Contain(stored, ecPerMillion);
        public double Contained => field;
        public bool Filling => Time.time - lastIn < 0.3f;
        public double FillRate => Filling ? inRate : 0;
        public BeamLook Look => look;
        /// <summary>How brightly it glows with what it holds (0-1): a little from 10,000 power-seconds up, all of it at a billion.</summary>
        public float Fullness => stored <= 0 ? 0 : Mathf.Clamp01((float)(Math.Log10(1 + stored / 1e4) / 5));

        protected override BeamLook OwnLook => look;
        protected override Color Unlit => stored > 1 ? look.Colour : SuperlaserTint.Idle;
        protected override bool FiresAnyway => false;
        public override double ChargePerSecond => 0;
        public override double HeatMW => 0;
        public override float Activity => Mathf.Max(Fullness, active ? 0.4f : 0);

        // (empty, there's nothing in it to be unaligned: what will go in is the generator's business, see Problems)
        protected override void Source(BeamPart m) { bool empty = stored < 1; m.BasePower = Output; m.Aligned = empty || storedAligned; m.Crystal = empty || storedCrystal; }
        /// <summary>One of its beams goes to where the tributaries meet with no alignment lens on the way: it has to be aligned already.</summary>
        public bool GivesAsItGot
        {
            get
            {
                if (trace == null) return false;
                foreach (BeamTrace l in trace.Leaves())
                {
                    if (l.End != BeamEnd.TributaryArray) continue;
                    bool lens = false;
                    for (BeamTrace t = l; t != null; t = t.Parent) foreach (int id in t.Through) if (t.Parts?.Find(q => q.Id == id)?.Kind == BeamPartKind.AlignLens) lens = true;
                    if (!lens) return true;
                }
                return false;
            }
        }

        public override string GetInfo() =>
            $"Stores a beam that goes into its base, with no limit, and gives it back as a beam of up to {BeamStore.MaxOutput / 1e6:0} million power out of its top.\n" +
            $"Containing it takes {ecPerMillion:0} EC/s for each million power-seconds it holds. If the charge runs out, its containment fails in {failSeconds:0} s.\n" +
            "Its containment failed, or destroyed any other way, everything it holds goes off at once.";

        public override void OnStart(StartState state)
        {
            base.OnStart(state);
            if (HighLogic.LoadedSceneIsEditor) { stored = 0; field = 1; }
            colour = look.Colour;
            Fields[nameof(heatState)].guiActive = false;
            Fields[nameof(chargeState)].guiName = "Stored"; Fields[nameof(chargeState)].guiActiveEditor = false;
            if (HighLogic.LoadedSceneIsFlight) { GameEvents.onPartWillDie.Add(OnDying); hooked = true; }
        }

        public override void OnSave(ConfigNode node) { base.OnSave(node); if (stored > 0) look.Save(node); }
        public override void OnLoad(ConfigNode node) { base.OnLoad(node); look = BeamLook.Load(node, look); }

        [KSPEvent(guiActive = true, guiName = "Firing console")]
        public void OpenConsole() => SuperlaserConsole.Toggle(vessel);

        /// <summary>Built to be set off, not fired: its beam comes straight back off a reflector, or there's nothing on its way at all.</summary>
        public bool IsBomb
        {
            get
            {
                if (Trace == null) return false;
                foreach (BeamTrace l in Trace.Leaves()) if (l.End != BeamEnd.Returned && !(l.End == BeamEnd.Open && l.Through.Count == 0)) return false;
                return true;
            }
        }

        // ---- In ----

        /// <summary>This much of a beam (power x seconds) goes into it.</summary>
        public void Store(double amount, BeamLook from, bool aligned, bool crystal)
        {
            if (blown || amount <= 0) return;
            bool empty = stored < 1;
            var mix = new BeamLook.Mix();
            if (!empty) mix.Add(look, stored);
            mix.Add(from, amount);
            look = mix.Of(); colour = look.Colour;
            storedAligned = aligned && (empty || storedAligned); storedCrystal = crystal || (!empty && storedCrystal);
            stored += amount;
            float dt = Mathf.Max(TimeWarp.fixedDeltaTime, 1e-4f);
            if (Time.fixedTime != inStep) { inStep = Time.fixedTime; inRate = inSum / dt; inSum = 0; }
            inSum += (float)amount;
            lastIn = Time.time;
        }
        float inStep = -1, inSum;

        // ---- Out ----

        protected override bool Ready()
        {
            if (stored <= 0) { NoFire("Accumulator empty"); return false; }
            if (Output <= 0) { NoFire("No output set"); return false; }
            return true;
        }

        protected override bool Supply(float dt, float load)
        {
            double want = Output * load * dt;
            if (stored < want || want <= 0) { stored = Math.Max(0, want <= 0 ? stored : 0); CantGoOn(""); return false; }
            stored -= want;
            return true;
        }

        // ---- Containing it ----

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!HighLogic.LoadedSceneIsFlight || vessel == null || blown || part.State == PartStates.DEAD) return;
            if (stored < 1) { field = 1; return; }
            double want = ContainEC * TimeWarp.fixedDeltaTime;
            double share = want > 1e-9 ? part.RequestResource("ElectricCharge", want) / want : 1;
            // (warping, a step can need more than the ship can hold at once: out of warp first, then it counts)
            if (share < 0.999 && TimeWarp.CurrentRate > 1.01f)
            {
                TimeWarp.SetRate(0, true);
                Warn("Warp stopped: not enough EC");
                return;
            }
            field = BeamStore.Field(field, share, Math.Min(TimeWarp.fixedDeltaTime, 0.05), failSeconds);
            if (share < 0.999 && field < 0.95) Warn($"Containment failing: {ContainEC:N0} EC/s");
            if (field <= 0)
            {
                Log.Info($"superlaser: an accumulator on {vessel.vesselName} ran out of ElectricCharge with {stored:N0} power-seconds in it");
                part.explode();
            }
        }

        void Warn(string s) { if (Time.time - lastWarn < 2.5f) return; lastWarn = Time.time; Msg(s); }

        // Destroyed, however: all it held at once.
        void OnDying(Part p)
        {
            if (p != part || blown) return;
            blown = true;
            double had = stored; stored = 0;
            if (had < 1 || !HighLogic.LoadedSceneIsFlight) return;
            Blasts.Stored(vessel, part.transform.position, part.transform.up, had, look);
        }

        // ---- Its menu ----

        protected override void ShowSource()
        {
            chargeState = Amount(stored) + (Filling ? $" (+{Amount(FillRate)}/s)" : stored > 0 && Output > 0 ? $" ({stored / Output:0.#} s)" : "");
            fieldState = stored < 1 ? "empty" : $"{field:P0}, {ContainEC:N0} EC/s";
        }

        protected override void SourceProblems(List<string> list)
        {
            if (stored > 0 && Output > 0 && EndsAtTributaryArray && stored < Output * BeamStore.BlastSeconds) list.Add($"under {BeamStore.BlastSeconds:0} s stored");
        }

        /// <summary>A power (or power x seconds), shortly: 950,000, 1.96 million, 2.4 billion.</summary>
        public static string Amount(double v) => v < 1e6 ? v.ToString("N0") : v < 1e9 ? $"{v / 1e6:0.##} million" : $"{v / 1e9:0.##} billion";

        // ---- The beam swirling round inside it ----

        const int Strands = 5, Points = 44;
        readonly LineRenderer[] cores = new LineRenderer[Strands], glows = new LineRenderer[Strands];
        readonly Vector3[] line = new Vector3[Points];
        Material swirlMat;
        float spin, shown;

        public override void Update()
        {
            base.Update();
            if (!HighLogic.LoadedSceneIsFlight) return;
            shown = Mathf.MoveTowards(shown, stored < 1 ? 0 : Mathf.Max(0.12f, Fullness), Time.deltaTime * 0.8f);
            if (shown <= 0.001f || Gone || MapView.MapIsEnabled) { Swirl(false); return; }
            if (swirlMat == null) MakeSwirl();
            Swirl(true);
            float bad = 1 - (float)field, t = Time.time;
            spin += Time.deltaTime * (2.5f + 7 * shown + 10 * bad);
            Color c = look.Colour, hot = Color.Lerp(c, Color.white, 0.65f);
            for (int s = 0; s < Strands; s++)
            {
                // each strand winds up the chamber's length, wide in the middle and drawn in at its ends, half of them the other way
                float way = s % 2 == 0 ? 1 : -1, off = s * 2.399f, turns = 1.6f + 0.35f * s;
                for (int i = 0; i < Points; i++)
                {
                    float u = i / (Points - 1f), a = way * (u * turns * Mathf.PI * 2 + spin * (1 + 0.13f * s)) + off;
                    float r = swirlRadius * Mathf.Sin(Mathf.PI * Mathf.Clamp(u, 0.02f, 0.98f)) * (0.45f + 0.5f * Mathf.PerlinNoise(u * 3 + s * 7.3f, t * 0.9f + s));
                    r *= 1 + bad * 0.5f * (Mathf.PerlinNoise(u * 14 + t * 11, s * 3.1f) - 0.5f) * 2;
                    line[i] = swirlCentre + new Vector3(Mathf.Cos(a) * r, (u - 0.5f) * swirlLength, Mathf.Sin(a) * r);
                }
                float flick = look.Flicker(s * 1.7f) * (1 + bad * Mathf.Sin(t * 53 + s * 2)), w = 0.05f + 0.16f * shown;
                cores[s].SetPositions(line); glows[s].SetPositions(line);
                cores[s].startWidth = cores[s].endWidth = w * 0.35f * flick;
                glows[s].startWidth = glows[s].endWidth = w * 1.5f * flick;
                cores[s].startColor = cores[s].endColor = hot * (0.45f + 0.55f * shown);
                glows[s].startColor = glows[s].endColor = c * (0.25f + 0.55f * shown);
            }
            // and the glow filling it
            Vector3 up = Vector3.up * (swirlLength * 0.42f);
            Vfxr.GlowVolume(part.transform.TransformPoint(swirlCentre - up), part.transform.TransformPoint(swirlCentre + up), swirlRadius * (0.5f + 0.4f * shown), swirlRadius * (0.5f + 0.4f * shown),
                            c, (0.3f + 2.4f * shown * shown) * look.Flicker(4), hot, 0.3f);
        }

        void Swirl(bool on) { for (int s = 0; s < Strands; s++) if (cores[s] != null) cores[s].enabled = glows[s].enabled = on; }

        void MakeSwirl()
        {
            swirlMat = Visuals.Additive(Visuals.Ribbon, Color.white);
            swirlMat.renderQueue = 3010;      // (after its glass)
            for (int s = 0; s < Strands; s++) { cores[s] = Strand("FFW accumulator core"); glows[s] = Strand("FFW accumulator glow"); }
        }
        LineRenderer Strand(string name)
        {
            var g = new GameObject(name); g.transform.SetParent(part.transform, false);
            var l = g.AddComponent<LineRenderer>();
            l.useWorldSpace = false; l.sharedMaterial = swirlMat; l.positionCount = Points; l.numCornerVertices = 2;
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; l.receiveShadows = false;
            return l;
        }

        public override void OnDestroy()
        {
            if (hooked) GameEvents.onPartWillDie.Remove(OnDying);
            if (swirlMat != null) Destroy(swirlMat);
            base.OnDestroy();
        }
    }
}
