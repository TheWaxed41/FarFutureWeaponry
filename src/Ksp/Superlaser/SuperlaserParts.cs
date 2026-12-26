using System;
using System.Collections.Generic;
using System.Linq;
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
        [KSPField] public Vector3 boreSide = Vector3.right;   // a splitter's: the way its fork opens

        public BeamPartKind Kind { get; private set; } = BeamPartKind.Other;
        public float Lit;                       // 0..1, set by the generator whose beam passes through it
        public float Activity => Lit;
        public float LastEvent => -1;

        public override void OnAwake() => Parse();
        public override void OnLoad(ConfigNode node) => Parse();
        public override void OnStart(StartState state)
        {
            Parse();
            if (!HighLogic.LoadedSceneIsFlight) return;
            // (to find out what happens to them: logged when one dies or comes off)
            GameEvents.onPartDie.Add(OnDie);
            GameEvents.onPartJointBreak.Add(OnJointBreak);
        }

        void OnDestroy()
        {
            GameEvents.onPartDie.Remove(OnDie);
            GameEvents.onPartJointBreak.Remove(OnJointBreak);
        }

        void OnDie(Part p)
        {
            if (p != part) return;
            Log.Info($"superlaser: {part.partInfo?.name} destroyed on {vessel?.vesselName}: {part.temperature:0}/{part.maxTemp:0} K, " +
                $"{(vessel != null && vessel.situation == Vessel.Situations.PRELAUNCH ? "on the pad" : vessel?.situation.ToString())}");
        }

        void OnJointBreak(PartJoint j, float force)
        {
            // (force 0: KSP undoing the ship's joints as it's put on rails, thousands at a time)
            if (force <= 0 || j == null || (j.Host != part && j.Target != part)) return;
            Log.Info($"superlaser: {part.partInfo?.name} joint broke ({j.Host?.partInfo?.name} to {j.Target?.partInfo?.name}, force {force:0})");
        }
        void Parse() { if (Enum.TryParse(kind, true, out BeamPartKind k)) Kind = k; }

        /// <summary>This part for the beam model, in world space.</summary>
        public BeamPart Model(int id)
        {
            Transform t = part.transform;
            Vector3 c = t.TransformPoint(boreCentre), a = t.TransformDirection(boreAxis).normalized, sd = t.TransformDirection(boreSide).normalized;
            return new BeamPart { Id = id, Kind = Kind, Pos = new V3(c.x, c.y, c.z), Axis = new V3(a.x, a.y, a.z), Side = new V3(sd.x, sd.y, sd.z),
                                  Length = boreLength, Radius = boreRadius,
                                  CapPower = Kind == BeamPartKind.Modulator ? part.FindModuleImplementing<ModuleFFWModulator>()?.Cap ?? 0 : 0 };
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
        [KSPField] public float chargeRate = 500;
        [KSPField] public float ecPerUnit = 100;
        [KSPField(isPersistant = true, guiActive = true, guiName = "Charging"),
         UI_Toggle(disabledText = "Off", enabledText = "On", scene = UI_Scene.All)]
        public bool charging = true;
        [KSPField(guiActive = true, guiName = "Charge")] public string status = "";

        PartResource res;
        public float Activity => res != null && res.maxAmount > 0 ? (float)(res.amount / res.maxAmount) : 0;
        public float LastEvent => -1;
        public double Amount => res != null ? res.amount : 0;
        public double Max => res != null ? res.maxAmount : 0;

        public override void OnStart(StartState state)
        {
            res = part.Resources.Get(resourceName);
            if (res != null) res.isTweakable = true;       // (craft saved before 3.52 kept it off: KSP's slider for how full it starts)
        }

        public override string GetInfo() =>
            $"Stores a superlaser's firing charge.\nCharges at {chargeRate:0.#} units/s from {chargeRate * ecPerUnit:0} EC/s.\nNeeds a power conduit to a beam generator, or it explodes when the generator fires.";

        public void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || res == null) return;
            // (not while it's being drawn from: a bank charging as it fired kept a beam going far longer than its charge)
            if (charging && res.amount < res.maxAmount - 1e-6 && Time.fixedTime - lastDrain > 0.1f)
            {
                double want = Math.Min(chargeRate * TimeWarp.fixedDeltaTime, res.maxAmount - res.amount);
                double ec = part.RequestResource("ElectricCharge", Math.Min(want * ecPerUnit, Spare()));
                res.amount = Math.Min(res.maxAmount, res.amount + ec / ecPerUnit);
            }
            status = $"{res.amount:0} / {res.maxAmount:0}";
        }

        // The ElectricCharge it may take: with full accumulators aboard, not the last few seconds' worth of what contains them (banks
        // charging this fast would empty the ship, and the accumulators would go off).
        double Spare()
        {
            if (CheatOptions.InfiniteElectricity) return double.MaxValue;
            double keep = 0;
            foreach (ModuleFFWAccumulator a in ShipIndex.Of(vessel).Accumulators) if (a != null) keep += a.ContainEC * KeepSeconds;
            if (keep <= 0) return double.MaxValue;
            part.GetConnectedResourceTotals(PartResourceLibrary.ElectricityHashcode, out double has, out double max);
            return Math.Max(0, has - Math.Min(keep, max * 0.5));
        }
        const double KeepSeconds = 10;

        /// <summary>Takes up to this much charge; returns what it gave. (None of it goes with KSP's Infinite Electricity cheat on.)</summary>
        float lastDrain = -10;
        public double Drain(double want)
        {
            if (res == null || want <= 0) return 0;
            if (CheatOptions.InfiniteElectricity) return res.amount > 0 ? want : 0;
            double got = Math.Min(want, res.amount);
            res.amount -= got;
            lastDrain = Time.fixedTime;
            return got;
        }

        public void Overload()
        {
            ScreenMessages.PostScreenMessage("Capacitor overload", 5, ScreenMessageStyle.UPPER_CENTER);
            part.explode();
        }
    }

    /// <summary>
    /// A power conduit: carries the capacitor banks' charge to a beam generator (they must be linked through conduits,
    /// attached end to end). It bends at its knuckle, 0 to 90 degrees in 5 degree steps: <see cref="bendTransform"/>
    /// turns about its own <see cref="bendAxis"/>; the top node rides on the bent end (it's held in bendTransform's own
    /// space), and in the editor whatever is attached to it turns with it. Its symmetry counterparts bend with it.
    /// </summary>
    public class ModuleFFWConduit : PartModule
    {
        [KSPField] public string network = "power";      // "power" (capacitor banks to generators) or "thermal" (power modulators to ionization chambers)
        [KSPField] public bool bends = true;               // (false: a merger of conduits: three fixed ends)
        [KSPField] public string bendTransform = "bendTransform";
        [KSPField] public Vector3 bendAxis = Vector3.right;
        [KSPField] public string bentNode = "top";
        [KSPField(isPersistant = true, guiActiveEditor = true, guiName = "Bend", guiUnits = "°"),
         UI_FloatRange(minValue = 0, maxValue = 90, stepIncrement = 5, scene = UI_Scene.Editor)]
        public float bend = 0;
        [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Ends")] public string ends = "";

        Transform bendT;
        AttachNode node;
        Vector3 nodeLocal, dirLocal;      // the top node in bendTransform's own space (at no bend)
        Quaternion rest;
        bool ready, linksOnly;
        float applied = -1;

        public override void OnStart(StartState state)
        {
            bendT = part.FindModelTransform(bendTransform);
            node = part.FindAttachNode(bentNode);
            if (!bends)
            {
                // (a merger of conduits: nothing to bend, but its free ends link up the same way)
                Fields[nameof(bend)].guiActiveEditor = false;
                linksOnly = true;
                if (HighLogic.LoadedSceneIsFlight) StartCoroutine(JoinLater());
                return;
            }
            if (bendT == null || node == null) { Log.Warn($"{part.partInfo?.name}: conduit without {bendTransform} or node {bentNode}"); return; }
            // (its unbent pose comes from the prefab: a copy (alt-click) or a symmetry clone is made from a bent part)
            Transform pre = part.partInfo?.partPrefab != null ? part.partInfo.partPrefab.FindModelTransform(bendTransform) : null;
            rest = pre != null ? pre.localRotation : bendT.localRotation;
            bendT.localRotation = rest;
            Transform t = part.transform;
            AttachNode preNode = part.partInfo?.partPrefab != null ? part.partInfo.partPrefab.FindAttachNode(bentNode) : null;
            Vector3 p0 = preNode != null ? preNode.position : node.originalPosition, d0 = preNode != null ? preNode.orientation : node.originalOrientation;
            nodeLocal = bendT.InverseTransformPoint(t.TransformPoint(p0));
            dirLocal = bendT.InverseTransformDirection(t.TransformDirection(d0));
            ready = true;
            applied = -1;
            Apply(false);
            if (HighLogic.LoadedSceneIsEditor) Fields[nameof(bend)].uiControlEditor.onFieldChanged = (f, o) => Changed();
            if (HighLogic.LoadedSceneIsFlight) StartCoroutine(JoinLater());
        }

        // ---- Its ends: a free end touching another conduit's, a capacitor bank's port or a generator's socket links
        // there as if attached (so several conduits can run between the same two parts); in flight it's held there by a
        // joint, like a docked port. ----

        readonly List<ConfigurableJoint> joints = new List<ConfigurableJoint>();
        float nextEnds;

        void Update()
        {
            if (!ready && !linksOnly || Time.time < nextEnds) return;
            nextEnds = Time.time + 0.5f;
            int open = 0, linked = 0;
            foreach (AttachNode n in part.attachNodes)
            {
                if (n.nodeType != AttachNode.NodeType.Stack) continue;
                if (n.attachedPart != null) { linked++; continue; }
                if (PowerLinks.Touching(part, n, network) != null) linked++; else open++;
            }
            ends = open == 0 ? "connected" : linked == 0 ? "not connected" : $"{open} open";
        }

        System.Collections.IEnumerator JoinLater()
        {
            // (once the vessel is off the rails and its parts have rigidbodies)
            while (vessel == null || vessel.packed || part.Rigidbody == null) yield return new WaitForSeconds(0.5f);
            yield return new WaitForFixedUpdate();
            Join();
            GameEvents.onVesselWasModified.Add(OnModified);
            GameEvents.onPartDie.Add(OnDie);
        }

        void Join()
        {
            foreach (AttachNode n in part.attachNodes)
            {
                if (n.nodeType != AttachNode.NodeType.Stack || n.attachedPart != null) continue;
                Part other = PowerLinks.Touching(part, n, network);
                if (other == null || other.Rigidbody == null || other.vessel != vessel) continue;
                // (two conduits end to end: only one of them joins)
                if (other.FindModuleImplementing<ModuleFFWConduit>() != null && other.GetInstanceID() < part.GetInstanceID()) continue;
                var j = part.gameObject.AddComponent<ConfigurableJoint>();
                j.connectedBody = other.Rigidbody;
                j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Locked;
                j.angularXMotion = j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Locked;
                j.breakForce = j.breakTorque = float.PositiveInfinity;
                j.enableCollision = false;
                joints.Add(j);
                Log.Info($"superlaser: {part.partInfo?.name} linked by its {n.id} end to {other.partInfo?.name}");
            }
        }

        void Unjoin() { foreach (ConfigurableJoint j in joints) if (j != null) Destroy(j); joints.Clear(); }

        void OnModified(Vessel v)
        {
            // (split off, or a part gone: drop any joint now reaching another vessel or a dead part, and look again)
            if (v != vessel && !joints.Exists(j => j != null && j.connectedBody != null && j.connectedBody.GetComponent<Part>()?.vessel == v)) return;
            Unjoin();
            if (vessel != null && !vessel.packed) Join();
        }

        void OnDie(Part p)
        {
            if (p == part) return;
            if (joints.Exists(j => j != null && j.connectedBody == p.Rigidbody)) Unjoin();
        }

        void OnDestroy()
        {
            GameEvents.onVesselWasModified.Remove(OnModified);
            GameEvents.onPartDie.Remove(OnDie);
            Unjoin();
        }

        public override string GetInfo() => (network == "thermal" ? "Carries heat to ionization chambers." : "Carries a capacitor bank's charge to a beam generator.")
            + (bends ? "\nBends 0–90° in 5° steps (set in the editor)." : "\nJoins two conduits into one.");

        void Changed()
        {
            if (!bends) return;
            Apply(true);
            foreach (Part s in part.symmetryCounterparts)
            {
                ModuleFFWConduit c = s != null ? s.FindModuleImplementing<ModuleFFWConduit>() : null;
                if (c == null) continue;
                c.bend = bend;
                c.Apply(true);
            }
            if (EditorLogic.fetch != null) GameEvents.onEditorShipModified.Fire(EditorLogic.fetch.ship);
        }

        void Apply(bool moveChild)
        {
            if (!ready) return;
            bend = Mathf.Clamp(Mathf.Round(bend / 5) * 5, 0, 90);
            if (Mathf.Approximately(applied, bend)) return;
            Transform t = part.transform;
            Vector3 oldPos = node.position, oldDir = node.orientation;
            bendT.localRotation = rest * Quaternion.AngleAxis(bend, bendAxis);
            // (the original too: KSP puts a node back there as a craft loads in the editor)
            node.position = node.originalPosition = t.InverseTransformPoint(bendT.TransformPoint(nodeLocal));
            node.orientation = node.originalOrientation = t.InverseTransformDirection(bendT.TransformDirection(dirLocal)).normalized;
            if (node.icon != null) node.icon.transform.position = t.TransformPoint(node.position);
            applied = bend;
            if (!moveChild) return;
            // (in the editor: carry whatever hangs on the node round with it)
            Part child = node.attachedPart;
            if (child == null) return;
            Quaternion delta = Quaternion.FromToRotation(t.TransformDirection(oldDir), t.TransformDirection(node.orientation));
            Vector3 from = t.TransformPoint(oldPos), to = t.TransformPoint(node.position);
            if (child == part.parent)
            {
                // (it hangs by this end itself: the end stays, and the rest of it swings)
                Quaternion back = Quaternion.Inverse(delta);
                t.position = from + back * (t.position - to);
                t.rotation = back * t.rotation;
                part.attPos0 = t.localPosition; part.attRotation0 = t.localRotation;
                return;
            }
            if (child.parent != part) return;
            child.transform.position = to + delta * (child.transform.position - from);
            child.transform.rotation = delta * child.transform.rotation;
            child.attPos0 = child.transform.localPosition; child.attRotation0 = child.transform.localRotation;
        }
    }

    /// <summary>
    /// Radial ports for power conduits (the capacitor bank): 0 to <see cref="maxPorts"/>, set in the editor, evenly round
    /// the part's axis from its +X. The model has one port (<see cref="portTransform"/>, facing +X); the others are copies
    /// of it turned round the axis. Each port has a stack node (port1, port2, ... in the config), moved to its port; the
    /// nodes of ports it doesn't have are taken away. The count can't change while anything is attached to a port.
    /// </summary>
    public class ModuleFFWPorts : PartModule
    {
        [KSPField] public string portTransform = "port";
        [KSPField] public int maxPorts = 8;
        [KSPField] public float portRadius = 2.0f;     // the ports' mating faces: this far out ...
        [KSPField] public float portHeight = 0;         // ... at this height
        [KSPField(isPersistant = true, guiActiveEditor = true, guiName = "Conduit ports"),
         UI_FloatRange(minValue = 0, maxValue = 8, stepIncrement = 1, scene = UI_Scene.Editor)]
        public float ports = 2;
        public int Count => Mathf.Clamp(Mathf.RoundToInt(ports), 0, maxPorts);

        Transform portT;
        readonly List<GameObject> copies = new List<GameObject>();
        readonly List<AttachNode> nodes = new List<AttachNode>();
        int shown = -1;

        public override void OnStart(StartState state)
        {
            portT = part.FindModelTransform(portTransform);
            // (one copied in the editor comes without the ports the first had none of, and with that one's extra port models)
            Part made = part.partInfo?.partPrefab;
            if (HighLogic.LoadedSceneIsEditor && made != null)
            {
                if (made.FindModuleImplementing<ModuleFFWPorts>() is ModuleFFWPorts its) maxPorts = its.maxPorts;
                for (int i = 1; i <= maxPorts; i++)
                {
                    if (part.FindAttachNode("port" + i) != null || !(made.FindAttachNode("port" + i) is AttachNode own)) continue;
                    AttachNode n = AttachNode.Clone(own);
                    n.owner = part; n.icon = null; n.attachedPart = null;
                    part.attachNodes.Add(n);
                }
                Visuals.DropCopies(part, Enumerable.Range(1, 16).Select(i => portTransform + "Copy" + i).ToArray());
            }
            for (int i = 1; i <= maxPorts; i++) { AttachNode n = part.FindAttachNode("port" + i); if (n != null) nodes.Add(n); }
            maxPorts = Math.Min(maxPorts, nodes.Count);
            ((UI_FloatRange)Fields[nameof(ports)].uiControlEditor).maxValue = maxPorts;
            Apply();
            if (HighLogic.LoadedSceneIsEditor) Fields[nameof(ports)].uiControlEditor.onFieldChanged = (f, o) => Changed();
        }

        [KSPField] public string conduits = "power";
        public override string GetInfo() => $"Up to {maxPorts} radial ports for {conduits} conduits (set in the editor).";

        // (KSP has put the new count in every one placed in symmetry already: those that can't take it get theirs back)
        void Changed()
        {
            if (Busy() && Mathf.RoundToInt(ports) != shown)
            {
                ports = shown;
                foreach (Part s in part.symmetryCounterparts)
                    if (s != null && s.FindModuleImplementing<ModuleFFWPorts>() is ModuleFFWPorts m && m.shown >= 0) m.ports = m.shown;
                ScreenMessages.PostScreenMessage("Detach the conduits from its ports first.", 3, ScreenMessageStyle.UPPER_CENTER);
                return;
            }
            Apply();
            foreach (Part s in part.symmetryCounterparts)
            {
                ModuleFFWPorts m = s != null ? s.FindModuleImplementing<ModuleFFWPorts>() : null;
                if (m == null) continue;
                if (m.Busy()) { if (m.shown >= 0) m.ports = m.shown; continue; }
                m.ports = ports; m.Apply();
            }
            if (EditorLogic.fetch != null) GameEvents.onEditorShipModified.Fire(EditorLogic.fetch.ship);
        }

        bool Busy() { foreach (AttachNode n in nodes) if (n.attachedPart != null) return true; return false; }

        void Apply()
        {
            int n = Mathf.Clamp(Mathf.RoundToInt(ports), 0, maxPorts);
            ports = n;
            if (n == shown) return;
            shown = n;
            foreach (GameObject g in copies) if (g != null) Destroy(g);
            copies.Clear();
            Vector3 axisPart = Vector3.up;
            for (int i = 0; i < nodes.Count; i++)
            {
                AttachNode node = nodes[i];
                bool on = i < n;
                if (on)
                {
                    Quaternion r = Quaternion.AngleAxis(360f * i / Math.Max(n, 1), axisPart);
                    node.position = node.originalPosition = r * new Vector3(portRadius, portHeight, 0);
                    node.orientation = node.originalOrientation = r * Vector3.right;
                    if (!part.attachNodes.Contains(node)) part.attachNodes.Add(node);
                    if (node.icon != null) node.icon.transform.position = part.transform.TransformPoint(node.position);
                    if (portT != null && i > 0)
                    {
                        GameObject g = Instantiate(portT.gameObject, portT.parent);
                        g.name = portT.name + "Copy" + i;
                        Vector3 ax = portT.parent != null ? portT.parent.InverseTransformDirection(part.transform.TransformDirection(axisPart)) : axisPart;
                        g.transform.localPosition = portT.localPosition;
                        g.transform.localRotation = Quaternion.AngleAxis(360f * i / n, ax) * portT.localRotation;
                        copies.Add(g);
                    }
                }
                else if (node.attachedPart == null)
                {
                    part.attachNodes.Remove(node);
                    // (its editor marker would otherwise stay floating where the part was)
                    if (node.icon != null) { Destroy(node.icon); node.icon = null; }
                }
            }
            if (portT != null) portT.gameObject.SetActive(n > 0);
            // a conduit put on one port in symmetry goes on all of them (KSP's stack symmetry, as on a multi-coupler)
            part.stackSymmetry = Math.Max(0, n - 1);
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
        [KSPField] public float handles = 50000;       // the beam power it can handle
        [KSPField] public string ringA = "ringA";      // its gimbal rings: spin while it works (A about its X, B within A about its Y)
        [KSPField] public string ringB = "ringB";
        [KSPField] public float spinDegrees = 240;
        // While it works, a small blue black hole in the middle of its gimbal, growing as the rings spin up: a black
        // horizon, a swirling accretion disc, a photon ring and glow facing the camera, and (VFX Reconfigured) a lens.
        [KSPField] public float holeRadius = 0.11f;
        [KSPField] public float discRadius = 0.4f;
        [KSPField] public string holeColor = "70, 150, 255, 255";
        [KSPField] public float lensStrength = 0.35f;
        float lastBurn = -10, spin;
        Transform ra, rb;
        public float Activity => Time.time - lastBurn < 0.25f ? 1 : 0;

        Color holeTint;
        public override void OnStart(StartState state)
        {
            ra = part.FindModelTransform(ringA); rb = part.FindModelTransform(ringB);
            holeTint = Rgba.Parse(holeColor, new Rgba(0.27f, 0.6f, 1, 1)).ToColor();
        }

        void Update()
        {
            spin = Mathf.MoveTowards(spin, Activity * spinDegrees, spinDegrees * 0.5f * Time.deltaTime);
            Hole(spin / Mathf.Max(spinDegrees, 1));
            if (spin <= 0) return;
            if (ra != null) ra.localRotation *= Quaternion.AngleAxis(spin * Time.deltaTime, Vector3.right);
            if (rb != null) rb.localRotation *= Quaternion.AngleAxis(spin * 1.37f * Time.deltaTime, Vector3.up);
        }

        GameObject hole, disc, face;
        Material black, discMat, faceMat;
        Mesh discMesh, faceMesh, ballMesh;
        float discTurn;

        void Hole(float level)
        {
            if (!HighLogic.LoadedSceneIsFlight) return;
            if (level <= 0.001f) { if (hole != null) hole.SetActive(false); return; }
            if (hole == null) MakeHole();
            hole.SetActive(true);
            Vector3 centre = ra != null ? ra.position : part.transform.position;
            hole.transform.position = centre;
            // (it grows in as the rings come up to speed, and flickers a little)
            float k = Mathf.SmoothStep(0, 1, level) * (1 + 0.04f * Mathf.Sin(Time.time * 23));
            hole.transform.localScale = Vector3.one * k;
            discTurn += Time.deltaTime * (200 + 300 * level);
            disc.transform.localRotation = Quaternion.AngleAxis(18, Vector3.right) * Quaternion.AngleAxis(discTurn, Vector3.up);
            Camera cam = Visuals.Camera;
            if (cam != null) face.transform.rotation = Quaternion.LookRotation(face.transform.position - cam.transform.position, cam.transform.up);
            discMat.SetColor("_TintColor", holeTint * (0.55f + 0.1f * Mathf.Sin(Time.time * 9)) * level);
            faceMat.SetColor("_TintColor", holeTint * 0.6f * level);
        }

        void LateUpdate()
        {
            if (hole == null || !hole.activeSelf) return;
            Vfxr.LensCore(hole.transform.position, discRadius * 1.6f * hole.transform.localScale.x, lensStrength * hole.transform.localScale.x, 0, 0, 0);
        }

        void MakeHole()
        {
            hole = new GameObject("FFW dampener black hole");
            hole.transform.SetParent(part.transform, true);
            // the horizon: an opaque black ball
            var ball = new GameObject("horizon"); ball.transform.SetParent(hole.transform, false);
            ball.transform.localScale = Vector3.one * holeRadius;
            ball.AddComponent<MeshFilter>().sharedMesh = ballMesh = Visuals.Sphere(24, 12);
            Shader unlit = Shader.Find("KSP/Unlit") ?? Shader.Find("Unlit/Color");
            black = unlit != null ? new Material(unlit) { color = Color.black } : Visuals.AlphaBlended(Visuals.White, new Color(0, 0, 0, 1));
            if (black.HasProperty("_Color")) black.SetColor("_Color", Color.black);
            if (black.HasProperty("_MainTex")) black.mainTexture = Visuals.White;
            Renderer br = ball.AddComponent<MeshRenderer>(); br.sharedMaterial = black; br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; br.receiveShadows = false;
            // the accretion disc: hottest by the horizon, streaked, spinning
            disc = new GameObject("disc"); disc.transform.SetParent(hole.transform, false);
            discMesh = Annulus(holeRadius * 1.35f, discRadius, 64, 6, true);
            disc.AddComponent<MeshFilter>().sharedMesh = discMesh;
            discMat = Visuals.Additive(Visuals.White, Color.white);
            Renderer dr = disc.AddComponent<MeshRenderer>(); dr.sharedMaterial = discMat; dr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; dr.receiveShadows = false;
            // facing the camera: the photon ring round the horizon and a soft glow
            face = new GameObject("photon ring"); face.transform.SetParent(hole.transform, false);
            faceMesh = Annulus(holeRadius * 1.02f, holeRadius * 2.6f, 48, 4, false);
            face.AddComponent<MeshFilter>().sharedMesh = faceMesh;
            faceMat = Visuals.Additive(Visuals.White, Color.white);
            Renderer fr = face.AddComponent<MeshRenderer>(); fr.sharedMaterial = faceMat; fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; fr.receiveShadows = false;
        }

        // A flat ring in its X-Z plane (or X-Y, facing Z, for the camera-facing one), its vertex colours falling off
        // outwards from a bright inner edge; streaked round, for the disc.
        static Mesh Annulus(float r0, float r1, int around, int rings, bool streaks)
        {
            var v = new List<Vector3>(); var col = new List<Color>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int j = 0; j <= rings; j++)
            {
                float t = j / (float)rings, r = Mathf.Lerp(r0, r1, t);
                for (int i = 0; i <= around; i++)
                {
                    float a = i / (float)around * Mathf.PI * 2;
                    v.Add(streaks ? new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r) : new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0));
                    float b = streaks ? Mathf.Pow(1 - t, 1.6f) * (0.65f + 0.35f * Mathf.PerlinNoise(i * 0.35f, j * 0.9f)) : (j == 0 ? 0.2f : Mathf.Pow(1 - t, 3) * (j == 1 ? 1.6f : 1));
                    if (streaks && j == 0) b = 0.3f;
                    if (j == rings) b = 0;
                    col.Add(new Color(Mathf.Min(1, b * 1.3f), Mathf.Min(1, b * 1.3f), Mathf.Min(1, b * 1.3f), 1));
                    uv.Add(new Vector2(0.5f, 0.5f));
                }
            }
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < around; i++)
                {
                    int a = j * (around + 1) + i, b = a + around + 1;
                    tri.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                    tri.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });   // (both sides)
                }
            var m = new Mesh { name = "FFW annulus" };
            m.SetVertices(v); m.SetColors(col); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateBounds();
            return m;
        }

        void OnDestroy()
        {
            if (hole != null) Destroy(hole);
            if (black != null) Destroy(black);
            if (discMat != null) Destroy(discMat);
            if (faceMat != null) Destroy(faceMat);
            if (discMesh != null) Destroy(discMesh);
            if (faceMesh != null) Destroy(faceMesh);
            if (ballMesh != null) Destroy(ballMesh);
        }
        public float LastEvent => -1;

        public override string GetInfo() => $"Dampens a superlaser's gravitational flux: each handles {handles:N0} beam power.\nBurns {perSecond:0.###} {resourceName}/s while a beam is on.";

        /// <summary>Burns its Graviolium for this physics step (once a step, however many beams are on: each generator
        /// asks); false if it's run out.</summary>
        public bool Burn(double dt)
        {
            if (burnStep == Time.fixedTime) return burnOk;
            burnStep = Time.fixedTime;
            double want = perSecond * dt;
            double got = part.RequestResource(resourceName, want);
            burnOk = got >= want * 0.95;
            if (burnOk) lastBurn = Time.time;
            return burnOk;
        }
        float burnStep = -1; bool burnOk;

        /// <summary>The Graviolium it can reach (its own and the ship's tanks).</summary>
        public double Fuel(out double max)
        {
            part.GetConnectedResourceTotals(PartResourceLibrary.Instance.GetDefinition(resourceName).id, out double amount, out max);
            return amount;
        }
    }

    /// <summary>
    /// An amplification crystal (its own part): placed in an amplification chamber, on the chamber's centre node, it
    /// multiplies the beam's power by <see cref="multiplier"/> and colours it; a beam stronger than <see cref="maxPower"/>
    /// shatters it. Anywhere else it does nothing.
    /// </summary>
    public class ModuleFFWCrystal : PartModule, IFFWActivity
    {
        [KSPField] public string crystalTitle = "Amplification Crystal";
        [KSPField] public double multiplier = 4;
        [KSPField] public double maxPower = 345000;
        [KSPField] public string color = "90, 255, 115, 255";
        [KSPField] public string gemTransform = "crystal";
        [KSPField] public float maxHp = 1000;
        [KSPField] public float peakMultiplier = 0;        // over multiplier: a cracked crystal, wandering between the two all the time
        [KSPField] public float beamWidth = 1, violence = 0, fire = 0, shake = 1, fringe = 1;     // how it makes the beam look (BeamLook)
        [KSPField] public float burstTnt = 0;              // kg: it explodes when it breaks (0: it only shatters)
        [KSPField] public float overPowerPerHp = 250;      // it loses 1 HP a second for every this much power it puts out over maxPower
        [KSPField(isPersistant = true)] public float hp = -1;
        [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Crystal")] public string state = "";
        [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Crystal HP")] public string hpState = "";

        public Color Colour { get; private set; } = new Color(0.35f, 1, 0.45f, 1);
        public BeamLook Look => new BeamLook { Colour = Colour, Width = beamWidth, Violence = violence, Fire = fire, Shake = shake, Fringe = fringe };
        public bool Cracked => peakMultiplier > multiplier;
        /// <summary>What it multiplies by now, and at its most.</summary>
        public double Now => Cracked && HighLogic.LoadedSceneIsFlight ? BeamStore.Wander(multiplier, peakMultiplier, Time.time, part.flightID % 1000) : multiplier;
        public double Most => Math.Max(multiplier, peakMultiplier);
        public string Times => Cracked ? $"×{multiplier:0.##}-{peakMultiplier:0.##}" : $"×{multiplier:0.##}";
        public float Lit;
        public float Activity => Lit;
        public float LastEvent => -1;
        Renderer[] gem = new Renderer[0];
        float glow;

        public override void OnStart(StartState s)
        {
            Colour = Rgba.Parse(color, new Rgba(0.35f, 1, 0.45f, 1)).ToColor();
            if (hp < 0 || HighLogic.LoadedSceneIsEditor) hp = maxHp;
            Transform g = part.FindModelTransform(gemTransform);
            gem = g != null ? g.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            gemMats.Clear(); glowMats.Clear();
            foreach (Renderer rd in gem)
                foreach (Material m in rd.materials)      // (its own copies, made once)
                {
                    gemMats.Add(m);
                    if (m.HasProperty("_Color")) m.color = new Color(Colour.r, Colour.g, Colour.b, m.color.a);
                    if (m.HasProperty(EmissiveId)) glowMats.Add(m);
                }
        }
        readonly List<Material> gemMats = new List<Material>(), glowMats = new List<Material>();
        static readonly int EmissiveId = Shader.PropertyToID("_EmissiveColor");
        Color glowShown = new Color(-1, -1, -1, -1);
        void OnDestroy() { foreach (Material m in gemMats) if (m != null) Destroy(m); }

        public override string GetInfo() =>
            $"Multiplies a superlaser beam's power {Times}, colouring it.\n" + (Cracked ? "Cracked: its multiplier never stays still.\n" : "") + $"Putting out over {maxPower:N0} power it takes damage: {maxHp:0} HP, " +
            $"losing 1 HP/s per {overPowerPerHp:0} power over; at 0 it {(burstTnt > 0 ? "EXPLODES" : "shatters")}.\n" +
            "Place it in an amplification chamber, on its centre node; it does nothing anywhere else.";

        /// <summary>The chamber it sits in (on the chamber's crystal node), if it does.</summary>
        public ModuleFFWCrystalChamber Chamber
        {
            get
            {
                foreach (AttachNode n in part.attachNodes)
                {
                    ModuleFFWCrystalChamber c = n.attachedPart != null ? n.attachedPart.FindModuleImplementing<ModuleFFWCrystalChamber>() : null;
                    if (c != null && c.Holds == this) return c;
                }
                return null;
            }
        }

        void Update()
        {
            if (Lit > 0) Lit = Mathf.Max(0, Lit - Time.deltaTime * 2);
            if ((HighLogic.LoadedSceneIsEditor || HighLogic.LoadedSceneIsFlight) && Time.frameCount % 15 == 0)
            {
                state = Chamber != null ? $"{(HighLogic.LoadedSceneIsFlight ? $"×{Now:0.0}" : Times)}, max {maxPower:N0}" : "not in a chamber";
                hpState = $"{Mathf.Max(0, hp):0} / {maxHp:0}" + (Time.time - lastDamage < 0.5f ? ", OVERLOADED" : "");
            }
            glow = Mathf.MoveTowards(glow, 0.5f + 2.5f * Lit, Time.deltaTime * 4);
            Color e = Colour * (glow * (1 + 0.15f * Mathf.Sin(Time.time * 31) * Lit));
            // (only when it changes; before, rd.materials made new copies of its materials every frame)
            if (e == glowShown) return;
            glowShown = e;
            foreach (Material m in glowMats) if (m != null) m.SetColor(EmissiveId, e);
        }

        float lastDamage = -10, damageRate, lastTold = -100;

        /// <summary>A beam puts out this much power over its limit through it for dt: it loses HP; at 0 it shatters.</summary>
        public void Overload(double over, float dt)
        {
            if (hp <= 0 || over <= 0) return;
            damageRate = (float)(over / Mathf.Max(overPowerPerHp, 1));
            hp -= damageRate * dt;
            lastDamage = Time.time;
            if (Time.time - lastTold > 8)
            {
                lastTold = Time.time;
                ScreenMessages.PostScreenMessage($"Crystal overloaded: {Mathf.Max(0, hp):0} HP", 4, ScreenMessageStyle.UPPER_CENTER);
            }
            if (hp <= 0) Shatter();
        }

        public void Shatter()
        {
            Visuals.Sparkle(part.transform.position, 40, Colour, 0.5f, 25);
            Log.Info($"superlaser: {part.partInfo?.name} shattered (overloaded past {maxPower:N0} until its HP ran out)");
            AudioClip clip = GameDatabase.Instance.GetAudioClip("FarFutureWeaponry/Sounds/superlaserShatter");
            if (clip != null) AudioSource.PlayClipAtPoint(clip, part.transform.position, GameSettings.SHIP_VOLUME);
            if (burstTnt > 0)
            {
                // (a cracked one: everything it was holding back, at once)
                ScreenFx.Jolt(1);
                Visuals.Sparkle(part.transform.position, 120, Colour, 3, 60);
                Bda.CreateExplosion(part.transform.position, burstTnt, "FarFutureWeaponry/FX/Hits/rodBlast", "FarFutureWeaponry/Sounds/superlaserImpact", vessel?.vesselName ?? "", crystalTitle);
                part.explode();
                return;
            }
            part.Die();
        }
    }

    /// <summary>
    /// An amplification chamber: the crystal part on its centre node (<see cref="crystalNode"/>) multiplies the beam's
    /// power and colours it. Without one, the beam passes through unamplified.
    /// </summary>
    public class ModuleFFWCrystalChamber : PartModule, IFFWActivity
    {
        [KSPField] public string crystalNode = "crystal";
        [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Crystal")] public string crystalName = "";
        public float Lit;
        public float Activity => Lit;
        public float LastEvent => -1;

        public override string GetInfo() =>
            "Holds an amplification crystal (a part: place it on the chamber's centre node), which multiplies a superlaser beam's power. Empty, the beam passes through unamplified.";

        /// <summary>The crystal on its centre node, if any.</summary>
        public ModuleFFWCrystal Holds
        {
            get
            {
                AttachNode n = part.FindAttachNode(crystalNode);
                return n != null && n.attachedPart != null ? n.attachedPart.FindModuleImplementing<ModuleFFWCrystal>() : null;
            }
        }

        void Update()
        {
            if (Lit > 0) Lit = Mathf.Max(0, Lit - Time.deltaTime * 2);
            if (Time.frameCount % 15 != 0) return;
            ModuleFFWCrystal c = Holds;
            crystalName = c != null ? c.crystalTitle : "none";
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
        [KSPField] public string pivotTransform = "pitchTransform";   // where the head turns the beam (it comes up the axis to it)
        PartModule weapon;
        Transform muzzle, pivot;

        public override void OnStart(StartState state)
        {
            muzzle = part.FindModelTransform(muzzleTransform);
            pivot = part.FindModelTransform(pivotTransform);
            if (!HighLogic.LoadedSceneIsFlight) return;
            Bda.Init();
            weapon = Bda.FindWeapon(part);
        }

        /// <summary>Its laser is firing, and the ship still has a weapon manager to fire it (without one, BDArmory can
        /// leave the laser drawn: that is not a trigger, and the stale beam is put out).</summary>
        public bool Trigger
        {
            get
            {
                if (weapon == null || !Bda.LaserBeam(weapon, out _, out _)) return false;
                if (Bda.HasWeaponManager(vessel)) return true;
                Bda.HideLaser(weapon);
                return false;
            }
        }
        public Vector3 Mouth => muzzle != null ? muzzle.position : part.transform.position;
        public Vector3 Forward => muzzle != null ? muzzle.forward : part.transform.up;
        public Vector3 Pivot => pivot != null ? pivot.position : part.transform.position + part.transform.up * 2.5f;
    }
}
