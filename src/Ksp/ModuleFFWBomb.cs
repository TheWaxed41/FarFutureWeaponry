using FarFutureWeaponry.Core;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// What happens when a BDArmory bomb carrying this module goes off, on top of (or instead of) its warhead:
    /// - look: how VFX Reconfigured draws the warhead's explosion ("antimatter", "mushroom", or "none" when the field
    ///   below is the whole effect);
    /// - effect: a field at the detonation point ("gravity": pull, then a blast; "warp": a black hole that pulls and
    ///   destroys; "tachyon": a sphere that freezes every craft inside), run by FieldManager;
    /// - a flash (flashColor, flashRadius, flashSeconds);
    /// - shatter: the bomb breaks into fragments that hang in its own field and reassemble into a harmless dud.
    ///
    /// The bomb's BDArmory warhead (BDExplosivePart or BDModuleNuke) decides when: this fires only if it really
    /// detonated (armed and set off), not when an unarmed bomb is shot apart or the scene changes.
    /// </summary>
    public class ModuleFFWBomb : PartModule
    {
        [KSPField] public string look = "";
        [KSPField] public string effect = "none";
        [KSPField] public float radius = 300;
        [KSPField] public float innerRadius = 0;
        [KSPField] public float accelG = 6;
        [KSPField] public float duration = 3;
        [KSPField] public float blastTnt = 0;
        [KSPField] public string blastModelPath = "FarFutureWeaponry/FX/Hits/gravityPulseEMP";
        [KSPField] public string blastSoundPath = "FarFutureWeaponry/Sounds/explode1";
        [KSPField] public string flashColor = "";
        [KSPField] public float flashRadius = 0;
        [KSPField] public float flashSeconds = 1.5f;
        [KSPField] public bool shatter = false;

        // Seismic charge: the ring's speed, damage to each part it passes through, and how thick it is (m either side).
        [KSPField] public float ringSpeed = 400;
        [KSPField] public float ringDamage = 4000;
        [KSPField] public float ringThickness = 6;

        // Telemetry Leech: antennas off and ElectricCharge drained on craft within empRadius, with arcs.
        [KSPField] public float empRadius = 0;
        [KSPField] public float antennaSeconds = 30;
        [KSPField] public float ecDrain = 0;
        [KSPField] public string arcColor = "100, 230, 255, 255";
        // Kraken: every Kerbal aboard craft within killCrewRadius dies; a wave of red light passes over the craft.
        [KSPField] public float killCrewRadius = 0;
        // Photon Torpedo (1.9.0): the EMP also kills radars and control (crewed or not) for antennaSeconds; optical
        // trackers are blind into, out of and through dazzleRadius for dazzleSeconds; a radiation cloud lingers.
        [KSPField] public bool empControl = false;
        [KSPField] public float dazzleRadius = 0;
        [KSPField] public float dazzleSeconds = 30;
        [KSPField] public float radiationRadius = 0;
        [KSPField] public float radiationSeconds = 60;
        [KSPField] public float radiationHeat = 60;        // K/s at the centre, falling to nothing at the edge
        [KSPField] public string radiationColor = "170, 110, 255, 255";
        [KSPField] public string waveColor = "255, 30, 30, 255";
        // K.R.A.K.E.N.: the craft nearest the hit, within krakenRadius, gets the red wave, then glitches for
        // krakenSeconds and comes apart: krakenDetach of its parts fly off, the rest are bent (krakenAngle degrees,
        // krakenShift m per axis at most, strongest near the hit).
        [KSPField] public float krakenRadius = 0;
        [KSPField] public float krakenSeconds = 3;
        [KSPField] public float krakenDetach = 0.2f;
        [KSPField] public float krakenAngle = 180;
        [KSPField] public float krakenShift = 0.5f;
        // Living Flesh: the craft nearest the hit, within fleshRadius, gets the red wave and then the flesh grows over it
        // (FleshScenario: growths, drag, choked engines, seized control surfaces, leaks, possessed Kerbals).
        [KSPField] public float fleshRadius = 0;
        // Small parts broken at the hit (the Living Flesh's only damage; its BDArmory blast is a token): every part
        // lighter than breakMass tonnes (fuel included) and no bigger than breakSize m across (its colliders' box) within
        // breakRadius m of the hit, except the root and crewed parts. The size check keeps big parts whose reported mass is
        // tiny (procedural parts) safe.
        [KSPField] public float breakRadius = 0;
        [KSPField] public float breakMass = 0.05f;
        [KSPField] public float breakSize = 2f;
        // Chronos Rust-Dart: the craft whose part is nearest, within hitRadius, runs at timeFactor times normal time for
        // timeSeconds, rusting all over by rustAmount meanwhile; hitDamage to that part.
        [KSPField] public float hitRadius = 0;
        [KSPField] public float timeFactor = 1;
        [KSPField] public float timeSeconds = 0;
        [KSPField] public float rustAmount = 0;
        [KSPField] public float hitDamage = 0;

        // The tachyon field's length, set in the part's window (5 to 60 s).
        [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "Freeze time", guiUnits = " s"),
         UI_FloatRange(minValue = 5, maxValue = 60, stepIncrement = 1, scene = UI_Scene.All, affectSymCounterparts = UI_Scene.All)]
        public float freezeSeconds = 10;

        // 3.54.0: the field is made by tachyons and anti-tachyons annihilating: one of each per second.
        const string Tachyons = "Tachyons", AntiTachyons = "AntiTachyons";

        /// <summary>The seconds of frozen time its tachyons and anti-tachyons are good for. (A bomb on a craft saved before
        /// 3.54.0 has neither resource: it's taken as full.)</summary>
        double FreezeCharge()
        {
            double Amount(string name) { PartResource r = part != null ? part.Resources.Get(name) : null; return r != null ? r.amount : 60; }
            return System.Math.Min(Amount(Tachyons), Amount(AntiTachyons));
        }

        bool fired, subscribed;

        /// <summary>This warhead's penetration level (BDArmory Lite's armour levels; 0 = penetrates everything), read at start.</summary>
        internal int PenLevel;

        public override void OnStart(StartState state)
        {
            bool tachyon = FieldSpec.Parse(effect) == FieldKind.Tachyon;
            Fields[nameof(freezeSeconds)].guiActive = tachyon;
            Fields[nameof(freezeSeconds)].guiActiveEditor = tachyon;
            if (!HighLogic.LoadedSceneIsFlight) return;
            Bda.Init();
            PenLevel = Bda.PenetrationOf(part);
            Vfxr.Init();
            if (!string.IsNullOrEmpty(look)) Vfxr.SetPartLook(part, look);
            if (!string.IsNullOrEmpty(look) && look != "none" && HighLogic.LoadedSceneIsFlight) BdNukes.Install();   // (1.10.0) who draws it with BDNukes
            FieldManager.Prepare(Spec());   // (sounds made now, not as it goes off)
            GameEvents.onPartDie.Add(OnPartDie);
            subscribed = true;
        }

        public override string GetInfo()
        {
            var spec = Spec();
            switch (spec.Kind)
            {
                case FieldKind.Gravity:
                    return $"<b>Gravity well:</b> pulls everything within {radius:0} m at {accelG:0.#} g for {duration:0.#} s, then a {blastTnt:0} kg TNT blast.";
                case FieldKind.Warp:
                    return $"<b>Black hole:</b> pulls everything within {radius:0} m at {accelG:0.#} g for {duration:0.#} s and destroys anything within {innerRadius:0} m.";
                case FieldKind.Rinse:
                    return $"<b>Blue Rinse:</b> every Kerbal within {radius:0} m dies. No other damage.";
                case FieldKind.Seismic:
                    return $"<b>Seismic charge:</b> a flat ring of energy spreads out to {radius:0} m, doing {ringDamage:0} damage to everything it passes through, and nothing above or below it.";
                case FieldKind.Tachyon:
                    return $"<b>Tachyon field:</b> time stops for every craft within {radius:0} m for {freezeSeconds:0} s (5 to 60, set in the part's window), then gives each its speed back. Uses one unit of tachyons and one of anti-tachyons per second. Craft with an active Tachyon-B-Gone are immune.";
            }
            return "";
        }

        FieldSpec Spec() => new FieldSpec
        {
            Kind = FieldSpec.Parse(effect), Radius = radius, InnerRadius = innerRadius, AccelG = accelG,
            Duration = FieldSpec.Parse(effect) == FieldKind.Tachyon ? Mathf.Clamp(freezeSeconds, 5, 60) : duration, BlastTntKg = blastTnt,
            RingSpeed = ringSpeed
        };

        void OnPartDie(Part p)
        {
            if (p == part) Fire();
        }

        void Fire()
        {
            if (fired || part == null || !HighLogic.LoadedSceneIsFlight || FieldManager.SceneChanging) return;
            if (!Bda.Detonated(part)) return;
            fired = true;
            Vector3 where = part.transform.position;
            string source = vessel != null ? vessel.vesselName : part.partInfo.title;
            Log.Info($"{part.partInfo.title} detonated: effect {effect}, look '{look}'.");
            FieldSpec spec = Spec();
            if (spec.Kind == FieldKind.Tachyon)
            {
                double charge = FreezeCharge();
                if (charge < 2)      // (less doesn't even bring time to a stop)
                {
                    Log.Info($"{part.partInfo.title}: no tachyons or no anti-tachyons left in it: no field.");
                    ScreenMessages.PostScreenMessage($"{part.partInfo.title}: needs both tachyons and anti-tachyons. Nothing happens.", 4, ScreenMessageStyle.UPPER_CENTER);
                    return;
                }
                spec.Duration = System.Math.Min(spec.Duration, charge);
            }
            FieldManager.Instance?.Detonation(this, spec, where, source);
        }

        void OnDestroy()
        {
            if (subscribed) { GameEvents.onPartDie.Remove(OnPartDie); subscribed = false; }
            Fire();   // (destroyed without dying, e.g. Part.Destroy alone: still caught if its warhead went off)
        }
    }

    /// <summary>Tachyon-B-Gone: while on, the craft is immune to tachyon weapons (not frozen, not sped up).</summary>
    public class ModuleFFWTachyonShield : PartModule, IFFWActivity
    {
        [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "Tachyon shield"),
         UI_Toggle(disabledText = "Off", enabledText = "On", scene = UI_Scene.All, affectSymCounterparts = UI_Scene.All)]
        public bool shieldOn = true;

        public float Activity => shieldOn ? 1 : 0;
        public float LastEvent => -10;

        [KSPAction("Toggle tachyon shield")]
        public void ToggleAction(KSPActionParam param) => shieldOn = !shieldOn;

        public override string GetInfo() => "While on, the craft is not frozen or sped up by tachyon weapons. No power needed.";

        public static bool Protects(Vessel v)
        {
            if (v == null) return false;
            for (int i = 0; i < v.parts.Count; i++)
            {
                var m = v.parts[i].FindModuleImplementing<ModuleFFWTachyonShield>();
                if (m != null && m.shieldOn) return true;
            }
            return false;
        }
    }
}
