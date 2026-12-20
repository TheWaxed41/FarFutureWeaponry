using System;
using System.Collections.Generic;
using UnityEngine;
using FarFutureWeaponry.Core;

namespace FarFutureWeaponry
{
    /// <summary>
    /// A superlaser part as the beam sees it (Core/Superlaser.cs): what it is, and the cylinder the beam goes through or
    /// strikes (part-local: its middle, the way the beam runs through it, its length and outer radius). Its glow
    /// (ModuleFFWStateGlow) follows the beam: lit while the beam passes through it.
    /// </summary>
    public class ModuleFFWBeamPart : PartModule, IFFWActivity
    {
        [KSPField] public string kind = "Other";
        [KSPField] public Vector3 boreCentre = Vector3.zero;
        [KSPField] public Vector3 boreAxis = Vector3.up;
        [KSPField] public float boreLength = 1;
        [KSPField] public float boreRadius = 1;

        public BeamPartKind Kind { get; private set; } = BeamPartKind.Other;
        public float Lit;                       // 0..1, set by the generator whose beam passes through it
        public float Activity => Lit;
        public float LastEvent => -1;

        public override void OnAwake() => Parse();
        public override void OnLoad(ConfigNode node) => Parse();
        public override void OnStart(StartState state) => Parse();
        void Parse() { if (Enum.TryParse(kind, true, out BeamPartKind k)) Kind = k; }

        /// <summary>This part for the beam model, in world space.</summary>
        public BeamPart Model(int id)
        {
            Transform t = part.transform;
            Vector3 c = t.TransformPoint(boreCentre), a = t.TransformDirection(boreAxis).normalized;
            return new BeamPart { Id = id, Kind = Kind, Pos = new V3(c.x, c.y, c.z), Axis = new V3(a.x, a.y, a.z), Length = boreLength, Radius = boreRadius };
        }

        void Update() { if (Lit > 0) Lit = Mathf.Max(0, Lit - Time.deltaTime * 2); }
    }

    /// <summary>
    /// A capacitor bank: holds one shot's charge (<see cref="resourceName"/>, an internal resource), charged from the
    /// ship's ElectricCharge at <see cref="chargeRate"/> a second (<see cref="ecPerUnit"/> EC each). A beam generator
    /// draws on the banks a power conduit links it to; a bank with nothing to carry its charge away explodes when the
    /// generator tries to fire.
    /// </summary>
    public class ModuleFFWCapacitor : PartModule, IFFWActivity
    {
        [KSPField] public string resourceName = "BeamCharge";
        [KSPField] public float chargeRate = 20;
        [KSPField] public float ecPerUnit = 5;
        [KSPField(isPersistant = true, guiActive = true, guiName = "Charging"),
         UI_Toggle(disabledText = "Off", enabledText = "On", scene = UI_Scene.All)]
        public bool charging = true;
        [KSPField(guiActive = true, guiName = "Charge")] public string status = "";

        PartResource res;
        public float Activity => res != null && res.maxAmount > 0 ? (float)(res.amount / res.maxAmount) : 0;
        public float LastEvent => -1;
        public double Amount => res != null ? res.amount : 0;
        public double Max => res != null ? res.maxAmount : 0;

        public override void OnStart(StartState state) { res = part.Resources.Get(resourceName); }

        public override string GetInfo() =>
            $"Stores a superlaser's firing charge.\nCharges at {chargeRate:0.#} units/s from {chargeRate * ecPerUnit:0} EC/s.\nNeeds a power conduit to a beam generator, or it explodes when the generator fires.";

        public void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || res == null) return;
            if (charging && res.amount < res.maxAmount - 1e-6)
            {
                double want = Math.Min(chargeRate * TimeWarp.fixedDeltaTime, res.maxAmount - res.amount);
                double ec = part.RequestResource("ElectricCharge", want * ecPerUnit);
                res.amount = Math.Min(res.maxAmount, res.amount + ec / ecPerUnit);
            }
            status = $"{res.amount:0}/{res.maxAmount:0}";
        }

        /// <summary>Takes up to this much charge; returns what it gave.</summary>
        public double Drain(double want)
        {
            if (res == null || want <= 0) return 0;
            double got = Math.Min(want, res.amount);
            res.amount -= got;
            return got;
        }

        public void Overload()
        {
            ScreenMessages.PostScreenMessage($"{part.partInfo.title}: no power conduit to carry its charge — it overloads!", 5, ScreenMessageStyle.UPPER_CENTER);
            part.explode();
        }
    }

    /// <summary>
    /// A power conduit: carries the capacitor banks' charge to a beam generator (they must be linked through conduits,
    /// attached end to end). It bends at its knuckle, 0 to 90 degrees in 5 degree steps: <see cref="bendTransform"/>
    /// turns about its own <see cref="bendAxis"/>, and the top node (and whatever is attached to it, in the editor) turns
    /// with it.
    /// </summary>
    public class ModuleFFWConduit : PartModule
    {
        [KSPField] public string bendTransform = "bendTransform";
        [KSPField] public Vector3 bendAxis = Vector3.right;
        [KSPField] public string bentNode = "top";
        [KSPField(isPersistant = true, guiActiveEditor = true, guiName = "Bend", guiUnits = "°"),
         UI_FloatRange(minValue = 0, maxValue = 90, stepIncrement = 5, scene = UI_Scene.Editor)]
        public float bend = 0;

        Transform bendT;
        AttachNode node;
        Vector3 nodePos0, nodeDir0, pivot, axisPart;
        bool ready;
        float applied = -1;

        public override void OnStart(StartState state)
        {
            bendT = part.FindModelTransform(bendTransform);
            node = part.FindAttachNode(bentNode);
            if (bendT == null || node == null) { Log.Warn($"{part.partInfo?.name}: conduit without {bendTransform} or node {bentNode}"); return; }
            nodePos0 = node.originalPosition; nodeDir0 = node.originalOrientation;
            // (the knuckle and the bend's axis, in the part's own space; bendTransform rests at identity in its parent)
            pivot = part.transform.InverseTransformPoint(bendT.position);
            axisPart = part.transform.InverseTransformDirection((bendT.parent != null ? bendT.parent : bendT).TransformDirection(bendAxis)).normalized;
            ready = true;
            Apply(false);
            if (HighLogic.LoadedSceneIsEditor) Fields[nameof(bend)].uiControlEditor.onFieldChanged = (f, o) => Apply(true);
        }

        public override string GetInfo() => "Carries a capacitor bank's charge to a beam generator.\nBends 0–90° in 5° steps (set in the editor).";

        void Apply(bool moveChild)
        {
            if (!ready) return;
            bend = Mathf.Clamp(Mathf.Round(bend / 5) * 5, 0, 90);
            if (Mathf.Approximately(applied, bend)) return;
            Quaternion r = Quaternion.AngleAxis(bend, axisPart);
            Vector3 oldPos = node.position, oldDir = node.orientation;
            bendT.localRotation = Quaternion.AngleAxis(bend, bendAxis);
            node.position = pivot + r * (nodePos0 - pivot);
            node.orientation = r * nodeDir0;
            applied = bend;
            if (!moveChild) return;
            // (in the editor: carry whatever hangs on the node round with it)
            Part child = node.attachedPart;
            if (child == null || child.parent != part) return;
            Transform t = part.transform;
            Quaternion delta = Quaternion.FromToRotation(t.TransformDirection(oldDir), t.TransformDirection(node.orientation));
            Vector3 from = t.TransformPoint(oldPos), to = t.TransformPoint(node.position);
            child.transform.position = to + delta * (child.transform.position - from);
            child.transform.rotation = delta * child.transform.rotation;
            child.attPos0 = child.transform.localPosition; child.attRotation0 = child.transform.localRotation;
            if (EditorLogic.fetch != null) GameEvents.onEditorShipModified.Fire(EditorLogic.fetch.ship);
        }
    }

    /// <summary>
    /// A gravitational flux dampener: holds the beam's gravitational flux down so the ship holds together. Burns
    /// <see cref="resourceName"/> (Graviolium) at a fixed rate while a beam is on; one without it doesn't count.
    /// </summary>
    public class ModuleFFWDampener : PartModule, IFFWActivity
    {
        [KSPField] public string resourceName = "Graviolium";
        [KSPField] public float perSecond = 0.05f;
        [KSPField] public string ringA = "ringA";      // its gimbal rings: spin while it works (A about its X, B within A about its Y)
        [KSPField] public string ringB = "ringB";
        [KSPField] public float spinDegrees = 240;
        float lastBurn = -10, spin;
        Transform ra, rb;
        public float Activity => Time.time - lastBurn < 0.25f ? 1 : 0;

        public override void OnStart(StartState state) { ra = part.FindModelTransform(ringA); rb = part.FindModelTransform(ringB); }

        void Update()
        {
            spin = Mathf.MoveTowards(spin, Activity * spinDegrees, spinDegrees * 0.5f * Time.deltaTime);
            if (spin <= 0) return;
            if (ra != null) ra.localRotation *= Quaternion.AngleAxis(spin * Time.deltaTime, Vector3.right);
            if (rb != null) rb.localRotation *= Quaternion.AngleAxis(spin * 1.37f * Time.deltaTime, Vector3.up);
        }
        public float LastEvent => -1;

        public override string GetInfo() => $"Dampens a superlaser's gravitational flux: each handles {new BeamTuning().PowerPerDampener:N0} beam power.\nBurns {perSecond:0.###} {resourceName}/s while a beam is on.";

        /// <summary>Burns this step's share; whether it had enough to work.</summary>
        public bool Burn(double dt)
        {
            double want = perSecond * dt;
            double got = part.RequestResource(resourceName, want);
            if (got < want * 0.95) return false;
            lastBurn = Time.time;
            return true;
        }
    }

    /// <summary>A crystal that can sit in an amplification chamber (an FFW_CRYSTAL config node, named for its resource).</summary>
    public sealed class CrystalType
    {
        public string Name, Title;
        public double Multiplier = 4, MaxPower = 1e6;
        public Color Colour = new Color(0.35f, 1, 0.45f, 1);
        static List<CrystalType> all;
        public static List<CrystalType> All
        {
            get
            {
                if (all != null) return all;
                all = new List<CrystalType>();
                foreach (ConfigNode n in GameDatabase.Instance.GetConfigNodes("FFW_CRYSTAL"))
                {
                    var c = new CrystalType { Name = n.GetValue("name"), Title = n.GetValue("title") ?? n.GetValue("name") };
                    if (string.IsNullOrEmpty(c.Name)) continue;
                    double.TryParse(n.GetValue("multiplier"), out c.Multiplier);
                    double.TryParse(n.GetValue("maxPower"), out c.MaxPower);
                    c.Colour = Rgba.Parse(n.GetValue("color"), new Rgba(0.35f, 1, 0.45f, 1)).ToColor();
                    all.Add(c);
                }
                return all;
            }
        }
    }

    /// <summary>
    /// An amplification chamber: whichever crystal it holds (a crystal resource, 1 unit) multiplies the beam's power and
    /// colours it; a beam stronger than the crystal can put out breaks it. Empty, the beam goes through unamplified.
    /// </summary>
    public class ModuleFFWCrystalChamber : PartModule, IFFWActivity
    {
        [KSPField] public string crystalTransform = "crystal";
        [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Crystal")] public string crystalName = "";

        Transform crystalT;
        Renderer[] crystalRenderers;
        CrystalType shown;
        bool shownSet;
        public float Lit;
        public float Activity => Lit;
        public float LastEvent => -1;

        float glow;
        List<Material> mats;
        List<Material> Mats()
        {
            if (mats != null) return mats;
            mats = new List<Material>();
            foreach (Renderer rd in crystalRenderers) mats.AddRange(rd.materials);
            return mats;
        }

        public override void OnStart(StartState state)
        {
            crystalT = part.FindModelTransform(crystalTransform);
            crystalRenderers = crystalT != null ? crystalT.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
        }

        public override string GetInfo()
        {
            var sb = new System.Text.StringBuilder("Holds an amplification crystal, which multiplies a superlaser beam's power. Empty, the beam passes through much weaker.\n");
            foreach (CrystalType c in CrystalType.All) sb.Append($"\n<b>{c.Title}</b>: x{c.Multiplier:0.##}, breaks above {c.MaxPower:N0} power");
            return sb.ToString();
        }

        public CrystalType Installed
        {
            get
            {
                foreach (CrystalType c in CrystalType.All)
                {
                    PartResource r = part.Resources.Get(c.Name);
                    if (r != null && r.amount >= 0.5) return c;
                }
                return null;
            }
        }

        public void Break(CrystalType c)
        {
            if (c == null) return;
            PartResource r = part.Resources.Get(c.Name);
            if (r != null) r.amount = 0;
            Visuals.Sparkle(crystalT != null ? crystalT.position : part.transform.position, 40, c.Colour, 0.5f, 25);
            ScreenMessages.PostScreenMessage($"{part.partInfo.title}: the beam is too strong for its {c.Title} — it shatters!", 5, ScreenMessageStyle.UPPER_CENTER);
        }

        void Update()
        {
            if (Lit > 0) Lit = Mathf.Max(0, Lit - Time.deltaTime * 2);
            CrystalType c = Installed;
            // (its glow: its own colour, blazing while the beam goes through it)
            if (c != null)
            {
                glow = Mathf.MoveTowards(glow, 0.5f + 2.5f * Lit, Time.deltaTime * 4);
                Color e = c.Colour * (glow * (1 + 0.15f * Mathf.Sin(Time.time * 31)));
                foreach (Material m in Mats()) if (m.HasProperty("_EmissiveColor")) m.SetColor("_EmissiveColor", e);
            }
            if (shownSet && c == shown) return;
            shown = c; shownSet = true;
            crystalName = c != null ? c.Title : "None";
            if (crystalT != null) crystalT.gameObject.SetActive(c != null);
            if (c == null) return;
            foreach (Material m in Mats())
                {
                    if (m.HasProperty("_Color")) m.color = new Color(c.Colour.r, c.Colour.g, c.Colour.b, m.color.a);
                }
        }
    }

    /// <summary>
    /// A targeting coil array: the end of a tributary, where the beam leaves the ship along its turret's aim. Its turret
    /// is a BDArmory laser that does no damage and draws no beam of its own: it aims and fires as any BDArmory weapon
    /// (by hand, or the weapon manager), and while it fires the beam generator feeding it fires.
    /// </summary>
    public class ModuleFFWTargetingArray : PartModule
    {
        [KSPField] public string muzzleTransform = "fireTransform";
        PartModule weapon;
        Transform muzzle;

        public override void OnStart(StartState state)
        {
            if (!HighLogic.LoadedSceneIsFlight) return;
            Bda.Init();
            weapon = Bda.FindWeapon(part);
            muzzle = part.FindModelTransform(muzzleTransform);
        }

        public bool Trigger => weapon != null && Bda.LaserBeam(weapon, out _, out _);
        public Vector3 Mouth => muzzle != null ? muzzle.position : part.transform.position;
        public Vector3 Forward => muzzle != null ? muzzle.forward : part.transform.up;
    }
}
