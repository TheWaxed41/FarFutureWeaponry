using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// A power modulator: an in-line beam part placed after the focusing coils that holds what the next amplification
    /// crystal puts out to its setting (<see cref="maxPower"/>, 0 for no limit), to spare the crystal. What it holds back
    /// becomes heat in it (<see cref="kwPerPower"/> kW for each unit of power held back), carried off through its
    /// thermal ports and thermal conduits to ionization chambers. Heat they can't take builds up; when it is full the
    /// beam stops until it has cooled to half. It never breaks: it only glows.
    /// </summary>
    public class ModuleFFWModulator : PartModule, IFFWHeatLevel, IFFWActivity
    {
        [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "Max beam power", guiFormat = "N0"),
         UI_FloatRange(minValue = 0, maxValue = 2000000, stepIncrement = 10000, scene = UI_Scene.All)]
        public float maxPower = 0;                         // (set in its menu: the console never changes it, and can only go lower)
        [KSPField(isPersistant = true)] public float consolePower = 0;    // the firing console's fader (0: all the way up)
        float seen = -1;
        [KSPField] public float kwPerPower = 1;            // kW of heat per unit of power held back
        [KSPField] public float capacityMJ = 2000;         // heat it holds before the beam stops
        [KSPField] public float passiveKW = 1000;          // what it sheds by itself
        [KSPField(isPersistant = true)] public float heatMJ;
        [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Modulator")] public string state = "";

        bool locked;
        float lastHeld = -10, heldKW, outKW;
        List<ModuleFFWIonizer> chambers = new List<ModuleFFWIonizer>();
        float nextLook;

        /// <summary>Its limit (0: none): its menu's, or the console's if that's lower.</summary>
        public double Cap => maxPower <= 0 ? consolePower : consolePower <= 0 ? maxPower : Math.Min(maxPower, consolePower);
        /// <summary>The limit set in its menu (0: none).</summary>
        public double MenuCap => maxPower;
        public float HeatShare => capacityMJ > 0 ? heatMJ / capacityMJ : 0;
        public bool Overheated => locked;
        public float HeatLevel => Mathf.Clamp01((HeatShare - 0.05f) / 0.95f);
        public float Activity => Time.time - lastHeld < 0.3f ? 1 : 0;
        public float LastEvent => -1;

        public override string GetInfo() =>
            "Holds the beam out of the next amplification crystal to its setting, to spare the crystal.\n" +
            $"What it holds back turns to heat: {kwPerPower * 1000:N0} kW per 1000 power. Its thermal ports carry it through thermal conduits " +
            $"to ionization chambers. It holds {capacityMJ:N0} MJ; full, the beam stops until it cools to half.";

        /// <summary>The beam held back by this much power for dt seconds.</summary>
        public void AddHeat(double held, float dt)
        {
            float kw = (float)held * kwPerPower;
            heatMJ += kw * dt / 1000f;
            heldKW = kw; lastHeld = Time.time;
            if (heatMJ >= capacityMJ) { heatMJ = capacityMJ; locked = true; }
        }

        public void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || vessel == null) return;
            float dt = TimeWarp.fixedDeltaTime;
            if (Time.time >= nextLook) { nextLook = Time.time + 1; chambers = PowerLinks.Reached<ModuleFFWIonizer>(part, "thermal"); }
            float before = heatMJ;
            heatMJ = Mathf.Max(0, heatMJ - passiveKW * dt / 1000f);
            ThermalOut.Send(ref heatMJ, chambers, vessel, dt);
            heatMJ = Mathf.Max(0, heatMJ);
            outKW = (before - heatMJ) * 1000f / Mathf.Max(dt, 1e-4f);
            if (locked && heatMJ <= capacityMJ * 0.5f) { locked = false; if (vessel.isActiveVessel) ScreenMessages.PostScreenMessage($"{part.partInfo.title}: has cooled down", 3, ScreenMessageStyle.UPPER_CENTER); }
            if (Time.time - lastHeld > 0.3f) heldKW = 0;
        }

        void Update()
        {
            // (its slider moved: that's its limit now, whatever the console's fader was at)
            if (maxPower != seen) { if (seen >= 0) consolePower = 0; seen = maxPower; }
            if (Time.frameCount % 10 != 0) return;
            string limit = Cap <= 0 ? "no limit" : $"limit {Cap:N0}" + (consolePower > 0 && Cap < (maxPower > 0 ? maxPower : float.MaxValue) ? " (console fader)" : "");
            if (!HighLogic.LoadedSceneIsFlight) { state = limit; return; }
            int n = 0; foreach (ModuleFFWIonizer c in chambers) if (c != null) n++;
            state = $"{limit}; heat {HeatShare:P0}" + (heldKW > 0 ? $", +{heldKW / 1000:N1} MW" : "") + $", -{outKW / 1000:N1} MW ({n} chamber{(n == 1 ? "" : "s")})" + (locked ? " OVERHEATED" : "");
        }
    }

    /// <summary>Heat out of a part to the ionization chambers its thermal conduits reach.</summary>
    static class ThermalOut
    {
        public static void Send(ref float heatMJ, List<ModuleFFWIonizer> chambers, Vessel vessel, float dt)
        {
            // shared evenly between its chambers (each glows and vents the same); what one can't take (full, or at its
            // intake) goes round the others again
            var open = new List<ModuleFFWIonizer>();
            foreach (ModuleFFWIonizer c in chambers) if (c != null && c.part != null && c.vessel == vessel) open.Add(c);
            for (int pass = 0; pass < 4 && open.Count > 0 && heatMJ > 1e-6f; pass++)
            {
                float share = heatMJ / open.Count;
                for (int i = open.Count - 1; i >= 0; i--)
                {
                    float took = open[i].Take(share, dt);
                    heatMJ -= took;
                    if (took < share * 0.999f) open.RemoveAt(i);     // (it's taken all it can this step)
                }
            }
        }
    }

    /// <summary>
    /// An ionization chamber: takes heat from power modulators through thermal conduits (up to <see cref="intakeKW"/>)
    /// and with xenon makes plasma (<see cref="plasmaResource"/>, Blueshift's ElectroPlasma), which it holds. Full of
    /// plasma, it explodes. A thermal vent on it lets the plasma out.
    /// </summary>
    public class ModuleFFWIonizer : PartModule, IFFWActivity
    {
        [KSPField] public float intakeKW = 50000;
        [KSPField] public float plasmaPerMJ = 0.2f;
        [KSPField] public float xenonPerPlasma = 0.2f;
        [KSPField] public string plasmaResource = "wbiElectroPlasma";
        [KSPField] public string xenonResource = "XenonGas";
        [KSPField] public float blastTnt = 5000;
        [KSPField] public string plasmaNode = "plasma";     // the port a thermal vent goes on
        [KSPField] public string glassTransform = "chamberGlass";
        [KSPField] public float glassOpacity = 0.75f;       // its glass (0: clear, 1: solid)
        [KSPField] public string plasmaTransform = "plasma";
        [KSPField] public Vector3 plasmaFrom = new Vector3(-1.05f, 0, 0), plasmaTo = new Vector3(1.05f, 0, 0);   // part-local: the plasma's length
        [KSPField] public float plasmaRadius = 0.75f;
        [KSPField] public Color plasmaColor = new Color(0.62f, 0.5f, 1, 1);
        [KSPField] public float plasmaBrightness = 2.4f;    // its glowing volume inside the glass (VFX Reconfigured)
        [KSPField(guiActive = true, guiName = "Chamber")] public string state = "";

        float lastTook = -10, tookKW, making;   // making: how hard it's making plasma (0..1, eased)
        bool warned, blown;

        // (its plasma glows with how fast it's making it and how much it holds: dark only when empty and idle)
        // (a little making shows well: the square root of how hard it's making)
        public float Activity => Mathf.Clamp01(0.8f * Mathf.Sqrt(making) + 0.7f * Fill);
        public float LastEvent => -1;

        PartResource Plasma => part.Resources.Get(plasmaResource);

        /// <summary>This part is on its plasma port: attached there, or its free node against it.</summary>
        public bool OnPlasmaPort(Part p)
        {
            AttachNode n = part.FindAttachNode(plasmaNode);
            if (n == null || p == null) return false;
            if (n.attachedPart != null) return n.attachedPart == p;
            if (p.parent == part || part.parent == p)
            {
                // (attached by this node, as KSP records it on either side)
                foreach (AttachNode m in p.attachNodes) if (m.attachedPart == part && (p.transform.TransformPoint(m.position) - part.transform.TransformPoint(n.position)).sqrMagnitude < 0.1f) return true;
            }
            Vector3 at = part.transform.TransformPoint(n.position);
            foreach (AttachNode m in p.attachNodes)
                if (m.attachedPart == null && (p.transform.TransformPoint(m.position) - at).sqrMagnitude < PowerLinks.Reach * PowerLinks.Reach) return true;
            return false;
        }
        public float Fill { get { PartResource r = Plasma; return r != null && r.maxAmount > 0 ? (float)(r.amount / r.maxAmount) : 0; } }

        public override string GetInfo() =>
            $"Takes up to {intakeKW / 1000:N0} MW of heat from power modulators through thermal conduits, and with xenon " +
            $"({xenonPerPlasma * plasmaPerMJ * intakeKW / 1000:0.#} XenonGas/s at full) makes plasma ({plasmaPerMJ * intakeKW / 1000:0.#}/s). " +
            "Full of plasma, it explodes: a thermal vent on it lets the plasma out.";

        /// <summary>Takes up to this much heat (MJ) for dt seconds; returns what it took.</summary>
        public float Take(float availableMJ, float dt)
        {
            PartResource pl = Plasma;
            if (blown || pl == null || pl.amount >= pl.maxAmount) return 0;
            float take = Mathf.Min(availableMJ, intakeKW * dt / 1000f);
            double plasma = take * plasmaPerMJ, xenon = plasma * xenonPerPlasma;
            if (xenon > 0)
            {
                double got = part.RequestResource(xenonResource, xenon);
                if (got < xenon * 0.999) { take *= (float)(got / xenon); plasma = got / xenonPerPlasma; }
            }
            if (take <= 0) return 0;
            pl.amount = Math.Min(pl.maxAmount, pl.amount + plasma);
            tookKW = take * 1000 / Mathf.Max(dt, 1e-4f); lastTook = Time.time;
            if (!warned && pl.amount >= 0.8 * pl.maxAmount && vessel.isActiveVessel)
            {
                warned = true;
                ScreenMessages.PostScreenMessage($"{part.partInfo.title}: 80% full of plasma! Vent it, or it explodes.", 5, ScreenMessageStyle.UPPER_CENTER);
            }
            if (pl.amount < 0.7 * pl.maxAmount) warned = false;
            if (pl.amount >= pl.maxAmount - 1e-6) Blow();
            return take;
        }

        void Blow()
        {
            blown = true;
            Log.Info($"superlaser: an ionization chamber filled with plasma on {vessel?.vesselName}: a {blastTnt:N0} kg blast");
            if (vessel != null && vessel.isActiveVessel)
                ScreenMessages.PostScreenMessage($"{part.partInfo.title}: full of plasma: it explodes!", 5, ScreenMessageStyle.UPPER_CENTER);
            Vector3 at = part.transform.position;
            if (!Bda.CreateExplosion(at, blastTnt, "FarFutureWeaponry/FX/Hits/rodBlast", "FarFutureWeaponry/Sounds/superlaserImpact", vessel?.vesselName ?? "", part.partInfo.title))
                Visuals.Sparkle(at, 150, new Color(0.6f, 0.5f, 1), 6, 80);
            Visuals.Sparkle(at, 80, new Color(0.6f, 0.5f, 1), 4, 60);
            part.explode();
        }

        public override void OnStart(StartState st)
        {
            // its glass see-through: the opacity set here (the specular's alpha kept low, as it would add to it)
            Transform g = part.FindModelTransform(glassTransform);
            if (g != null)
                foreach (Renderer r in g.GetComponentsInChildren<Renderer>())
                    foreach (Material m in r.materials)
                    {
                        if (m.HasProperty("_Color")) { Color c = m.GetColor("_Color"); c.a = glassOpacity; m.SetColor("_Color", c); }
                        if (m.HasProperty("_SpecColor")) { Color c = m.GetColor("_SpecColor"); c.a = 0.1f; m.SetColor("_SpecColor", c); }
                        m.renderQueue = 3000;
                    }
            // and the plasma drawn after the glass, at its full brightness (it would show through only a quarter as bright)
            Transform pl = part.FindModelTransform(plasmaTransform);
            if (pl != null)
                foreach (Renderer r in pl.GetComponentsInChildren<Renderer>())
                    foreach (Material m in r.materials) m.renderQueue = 3010;
        }

        void Update()
        {
            if (!HighLogic.LoadedSceneIsFlight) return;
            float want = Time.time - lastTook < 0.3f ? Mathf.Clamp01(tookKW / Mathf.Max(intakeKW, 1)) : 0;
            making = Mathf.MoveTowards(making, want, Time.deltaTime * 2);
            // a glowing volume of plasma filling the bulb, swirling (VFX Reconfigured)
            float act = Activity;
            if (act > 0.01f)
            {
                float flick = 0.85f + 0.1f * Mathf.Sin(Time.time * 23) + 0.05f * Mathf.Sin(Time.time * 61);
                Vfxr.GlowVolume(part.transform.TransformPoint(plasmaFrom), part.transform.TransformPoint(plasmaTo), plasmaRadius * (0.8f + 0.2f * act),
                                plasmaRadius * (0.8f + 0.2f * act), plasmaColor, plasmaBrightness * act * flick, Color.Lerp(plasmaColor, Color.white, 0.6f), 0.3f);
            }
            if (Time.frameCount % 10 != 0) return;
            bool taking = Time.time - lastTook < 0.5f;
            state = $"plasma {Fill:P0}" + (taking ? $", taking {tookKW / 1000:N1} MW" : "");
        }
    }

    /// <summary>
    /// A thermal vent: on an ionization chamber's plasma port (attached there, or its node against it), it lets
    /// the chamber's plasma out into space (<see cref="ventRate"/> a second) as a jet out of its mouth. Venting, it heats
    /// up like a beam shaft, brightest in its middle where the plasma comes out; it never breaks.
    /// </summary>
    public class ModuleFFWVent : PartModule, IFFWHeatLevel, IFFWActivity
    {
        [KSPField] public float ventRate = 25;
        [KSPField] public string jetTransform = "jetTransform";
        [KSPField] public float jetLength = 7, jetRadius = 0.45f;
        [KSPField] public Color jetColor = new Color(0.55f, 0.45f, 1, 1);
        [KSPField] public float heatUpSeconds = 4, coolSeconds = 12;
        [KSPField(isPersistant = true)] public bool open = true;
        [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Vent")] public string state = "";

        float level, flow;      // how hot it looks (0..1); how hard it's venting now (0..1)
        Transform jet;
        GameObject jetGo; Material jetMat; static Mesh jetMesh;
        AudioSource hiss;
        ModuleFFWIonizer chamber; float nextLook;

        public float HeatLevel => level;
        public float Activity => flow;
        public float LastEvent => -1;

        [KSPEvent(guiActive = true, guiActiveEditor = true, guiName = "Close vent")]
        public void Toggle() { open = !open; Label(); }
        [KSPAction("Toggle vent")] public void ActToggle(KSPActionParam p) => Toggle();
        [KSPAction("Open vent")] public void ActOpen(KSPActionParam p) { open = true; Label(); }
        [KSPAction("Close vent")] public void ActClose(KSPActionParam p) { open = false; Label(); }
        void Label() => Events[nameof(Toggle)].guiName = open ? "Close vent" : "Open vent";

        public override string GetInfo() =>
            $"On an ionization chamber, lets its plasma out into space: up to {ventRate:0.#}/s, as a jet. It glows hot while venting, but never breaks.";

        public override void OnStart(StartState state)
        {
            jet = part.FindModelTransform(jetTransform);
            Label();
        }

        ModuleFFWIonizer FindChamber()
        {
            foreach (Part n in PowerLinks.Neighbours(part, "thermal"))
            {
                ModuleFFWIonizer c = n != null ? n.FindModuleImplementing<ModuleFFWIonizer>() : null;
                if (c != null && c.OnPlasmaPort(part)) return c;
            }
            return null;
        }

        public void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || vessel == null) return;
            float dt = TimeWarp.fixedDeltaTime;
            if (Time.time >= nextLook) { nextLook = Time.time + 1; chamber = FindChamber(); }
            float vented = 0;
            if (open && chamber != null && chamber.part != null)
            {
                PartResource r = chamber.part.Resources.Get(chamber.plasmaResource);
                if (r != null && r.amount > 0)
                {
                    double take = Math.Min(r.amount, ventRate * dt);
                    r.amount -= take;
                    vented = (float)(take / Mathf.Max(ventRate * dt, 1e-6f));
                }
            }
            flow = Mathf.MoveTowards(flow, vented, dt * 3);
            level = vented > 0.01f ? Mathf.MoveTowards(level, Mathf.Max(level, 0.35f + 0.65f * vented), dt / heatUpSeconds)
                                   : Mathf.MoveTowards(level, 0, dt / coolSeconds);
        }

        void Update()
        {
            if (HighLogic.LoadedSceneIsEditor) { state = open ? "open" : "closed"; return; }
            if (!HighLogic.LoadedSceneIsFlight) return;
            if (Time.frameCount % 10 == 0)
                state = !open ? "closed" : chamber == null ? "not on an ionization chamber's plasma port" : flow > 0.01f ? $"venting {flow * ventRate:0.#} plasma/s" : "open (no plasma)";
            DrawJet();
            Sound();
        }

        void DrawJet()
        {
            bool on = flow > 0.01f && jet != null;
            if (!on) { if (jetGo != null) jetGo.SetActive(false); return; }
            float flick = 0.85f + 0.15f * Mathf.Sin(Time.time * 53) * Mathf.Sin(Time.time * 17);
            float len = jetLength * (0.4f + 0.6f * flow) * flick;
            Vector3 a = jet.position, b = a + jet.forward * len;
            Color core = Color.Lerp(jetColor, Color.white, 0.7f);
            if (Vfxr.GlowVolume(a, b, jetRadius, jetRadius * 0.25f, jetColor, 2.2f * flow, core, 0.35f)) { if (jetGo != null) jetGo.SetActive(false); return; }
            if (jetGo == null)
            {
                if (jetMesh == null) jetMesh = JetMesh();
                jetGo = new GameObject("FFW thermal vent jet");
                jetGo.AddComponent<MeshFilter>().sharedMesh = jetMesh;
                var mr = jetGo.AddComponent<MeshRenderer>();
                jetMat = Visuals.Additive(Visuals.White, Color.white);
                mr.sharedMaterial = jetMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            }
            jetGo.SetActive(true);
            jetGo.transform.position = a;
            jetGo.transform.rotation = Quaternion.LookRotation(jet.forward);
            jetGo.transform.localScale = new Vector3(jetRadius, jetRadius, len);
            float k = 0.9f * flow;
            jetMat.SetColor("_TintColor", new Color(jetColor.r * k, jetColor.g * k, jetColor.b * k, 0.6f));
        }

        // A tapering jet: unit radius at its mouth (z = 0) to a quarter at z = 1, bright at the mouth, fading out.
        static Mesh JetMesh()
        {
            const int Around = 24, Rings = 12;
            var verts = new List<Vector3>(); var cols = new List<Color>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            for (int i = 0; i <= Rings; i++)
            {
                float z = i / (float)Rings, r = Mathf.Lerp(1, 0.25f, z) * (1 + 0.3f * Mathf.Sin(z * Mathf.PI));
                for (int j = 0; j <= Around; j++)
                {
                    float a = j / (float)Around * Mathf.PI * 2;
                    verts.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z));
                    cols.Add(new Color(1, 1, 1, Mathf.Pow(1 - z, 1.2f)));
                    uvs.Add(new Vector2(j / (float)Around, z));
                }
            }
            for (int i = 0; i < Rings; i++)
                for (int j = 0; j < Around; j++)
                {
                    int a = i * (Around + 1) + j, b = a + Around + 1;
                    tris.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            var m = new Mesh { name = "FFW thermal vent jet" };
            m.SetVertices(verts); m.SetColors(cols); m.SetUVs(0, uvs); m.SetTriangles(tris, 0); m.RecalculateBounds();
            return m;
        }

        void Sound()
        {
            if (hiss == null)
            {
                if (flow <= 0.01f) return;
                hiss = part.gameObject.AddComponent<AudioSource>();
                hiss.clip = GameDatabase.Instance.GetAudioClip("FarFutureWeaponry/Sounds/thermalVent");     // (a plasma jet's roar; was the beam's sizzle, which bubbled)
                hiss.loop = true; hiss.playOnAwake = false; hiss.spatialBlend = 1; hiss.dopplerLevel = 0;
                hiss.rolloffMode = AudioRolloffMode.Logarithmic; hiss.minDistance = 20; hiss.maxDistance = 3000; hiss.pitch = 1;
            }
            hiss.volume = flow * 0.7f * GameSettings.SHIP_VOLUME;
            if (hiss.volume > 0 && !hiss.isPlaying && hiss.clip != null) hiss.Play();
            if (hiss.volume <= 0 && hiss.isPlaying) hiss.Stop();
        }

        void OnDestroy()
        {
            if (jetGo != null) Destroy(jetGo);
            if (jetMat != null) Destroy(jetMat);
        }
    }
}
