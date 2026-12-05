using System.Collections.Generic;
using FarFutureWeaponry.Core;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// A tracking sensor (optical camera, CommNet signal tracker, consciousness field sensor). An FFW-guided missile can
    /// only lock on if the craft firing it carries a working sensor of the same kind (ModuleFFWSeeker). The sensor follows
    /// the craft's target (its KSP target, or the weapon manager's) and shows what it makes of it in its part menu; a
    /// camera turns its head (<see cref="pivotTransform"/>) to follow it and tilts its ball (<see cref="tiltTransform"/>)
    /// up and down, a dish (<see cref="spinTransform"/>) keeps turning while it runs. A sensor with emissive parts (the
    /// consciousness sensor's brain) glows <see cref="glowColor"/>: faint while it stands by, brighter while it sees its
    /// target, pulsing slowly; <see cref="pulseTransform"/> swells and shrinks a little with the pulse.
    /// </summary>
    public class ModuleFFWSensor : PartModule
    {
        [KSPField] public string tracker = "optical";
        [KSPField] public float ecPerSecond = 0.5f;
        [KSPField] public string pivotTransform = "";
        [KSPField] public float gimbalLimit = 180;       // degrees either side of the pivot's resting direction
        [KSPField] public float traverseRate = 180;      // degrees per second
        [KSPField] public string spinTransform = "";
        [KSPField] public float spinRate = 60;           // degrees per second, round the transform's own up axis
        [KSPField] public string tiltTransform = "";     // a child of the pivot: pitches round its own x to look up/down
        [KSPField] public float tiltMin = -15;           // degrees (up: away from the mount)
        [KSPField] public float tiltMax = 90;
        [KSPField] public string glowColor = "";         // empty: no glow
        [KSPField] public float idleGlow = 0.25f;        // share of the colour while powered but not seeing the target
        [KSPField] public float seeingGlow = 1;
        [KSPField] public float pulseRate = 0.4f;        // Hz
        [KSPField] public float pulseDepth = 0.35f;
        [KSPField] public string pulseTransform = "";
        [KSPField] public float pulseScale = 0.04f;      // how much it swells

        [KSPField(guiActive = true, guiActiveEditor = false, guiName = "Sensor")] public string status = "";

        TrackerKind kind;
        bool powered = true;
        Transform pivot, spin, tilt, swell;
        Quaternion pivotRest, tiltRest;
        Vector3 swellRest;
        readonly List<Material> glowMats = new List<Material>();
        Color glow;
        float glowLevel;
        static readonly int EmissiveId = Shader.PropertyToID("_EmissiveColor");
        Vessel target;
        bool seeing;
        float nextLook;

        static readonly List<ModuleFFWSensor> all = new List<ModuleFFWSensor>();

        /// <summary>Whether the craft carries a working (powered) sensor of this kind.</summary>
        public static bool Has(Vessel v, TrackerKind k)
        {
            if (v == null) return false;
            foreach (ModuleFFWSensor s in all)
                if (s != null && s.vessel == v && s.kind == k && s.powered && s.part.State != PartStates.DEAD) return true;
            return false;
        }

        public override void OnStart(StartState state)
        {
            kind = Core.Tracking.Parse(tracker);
            status = Core.Tracking.Name(kind) + ", standing by";
            if (!string.IsNullOrEmpty(pivotTransform)) pivot = part.FindModelTransform(pivotTransform);
            if (pivot != null) pivotRest = pivot.localRotation;
            if (!string.IsNullOrEmpty(spinTransform)) spin = part.FindModelTransform(spinTransform);
            if (!string.IsNullOrEmpty(tiltTransform)) tilt = part.FindModelTransform(tiltTransform);
            if (tilt != null) tiltRest = tilt.localRotation;
            if (!string.IsNullOrEmpty(pulseTransform)) swell = part.FindModelTransform(pulseTransform);
            if (swell != null) swellRest = swell.localScale;
            if (!string.IsNullOrEmpty(glowColor))
            {
                glow = Core.Rgba.Parse(glowColor, new Core.Rgba(0.4f, 1, 0.5f, 1)).ToColor();
                foreach (Renderer r in part.FindModelComponents<Renderer>())
                    foreach (Material m in r.materials)          // (instances: only this part glows; destroyed with it)
                        if (m != null && m.HasProperty(EmissiveId)) glowMats.Add(m);
                glowLevel = idleGlow;
                SetGlow(idleGlow);
            }
            if (HighLogic.LoadedSceneIsFlight) all.Add(this);
        }

        void OnDestroy()
        {
            all.Remove(this);
            foreach (Material m in glowMats) if (m != null) Destroy(m);
        }

        void SetGlow(float k)
        {
            Color c = glow * k; c.a = 1;
            foreach (Material m in glowMats) if (m != null) m.SetColor(EmissiveId, c);
        }

        /// <summary>The glow and the swelling: a slow pulse, brighter while it sees its target (and in the editor, faint).</summary>
        void Pulse()
        {
            if (glowMats.Count == 0 && swell == null) return;
            bool flight = HighLogic.LoadedSceneIsFlight;
            float want = flight && !powered ? 0 : flight && seeing ? seeingGlow : idleGlow;
            glowLevel = Mathf.MoveTowards(glowLevel, want, Time.deltaTime * 0.8f);
            float rate = pulseRate * (flight && seeing ? 2 : 1);
            float w = Mathf.Sin(Time.time * 2 * Mathf.PI * rate);
            if (glowMats.Count > 0) SetGlow(glowLevel * (1 - pulseDepth + pulseDepth * (0.5f + 0.5f * w)));
            if (swell != null) swell.localScale = swellRest * (1 + pulseScale * w * Mathf.Clamp01(glowLevel * 2));
        }

        public override string GetInfo()
        {
            string what;
            switch (Core.Tracking.Parse(tracker))
            {
                case TrackerKind.Optical: what = "Optical tracking: sees the target out to 20 km unless it's cloaked. The camera turns to follow it."; break;
                case TrackerKind.CommNet: what = "CommNet signal tracking: follows the target's radio link, anywhere it's connected."; break;
                case TrackerKind.Consciousness: what = "Consciousness field sensing: finds Kerbal minds within 5 km."; break;
                default: what = ""; break;
            }
            return $"<b>Tracking sensor.</b> {what} FFW missiles with this kind of tracking can only lock on when fired from a craft carrying one. {ecPerSecond:0.##} EC/s.";
        }

        public void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || vessel == null) return;
            if (ecPerSecond > 0)
            {
                double need = ecPerSecond * TimeWarp.fixedDeltaTime;
                powered = part.RequestResource("ElectricCharge", need, ResourceFlowMode.ALL_VESSEL) >= need * 0.99;
            }
            string name = Core.Tracking.Name(kind);
            if (!powered) { status = name + ": NO POWER"; target = null; seeing = false; return; }
            if (Time.time < nextLook) return;       // (5 times a second is plenty for the display and the camera head)
            nextLook = Time.time + 0.2f;
            target = Targets.Choose(vessel);
            seeing = target != null && Targets.CanSee(kind, part.transform.position, target);
            if (target == null) status = name + ": no target";
            else if (!seeing) status = $"{name}: can't see {target.vesselName}";
            else status = $"{name}: tracking {target.vesselName} ({Vector3.Distance(part.transform.position, target.CoM) / 1000:0.0} km)";
        }

        void LateUpdate()
        {
            Pulse();
            if (!HighLogic.LoadedSceneIsFlight || vessel == null) return;
            if (spin != null && powered) spin.Rotate(Vector3.up, spinRate * Time.deltaTime, Space.Self);
            if (pivot == null) return;
            // The head turns round its mount's up axis (like BDArmory's targeting ball), to face the target.
            Transform mount = pivot.parent != null ? pivot.parent : part.transform;
            Quaternion rest = mount.rotation * pivotRest;
            Quaternion want = rest;
            if (seeing && target != null)
            {
                Vector3 flat = Vector3.ProjectOnPlane(target.CoM - pivot.position, mount.up);
                if (flat.sqrMagnitude > 1 && Vector3.Angle(rest * Vector3.forward, flat) <= gimbalLimit)
                    want = Quaternion.LookRotation(flat, mount.up);
            }
            pivot.rotation = Quaternion.RotateTowards(pivot.rotation, want, traverseRate * Time.deltaTime);
            if (tilt == null) return;
            // The ball pitches round its own x (in the pivot's frame) to look up or down at the target.
            Quaternion tiltWant = tiltRest;
            if (seeing && target != null && tilt.parent != null)
            {
                Vector3 to = tilt.parent.InverseTransformDirection(target.CoM - tilt.position);
                Vector3 restFwd = tiltRest * Vector3.forward;
                float flat = new Vector2(to.x, to.z).magnitude;
                if (to.sqrMagnitude > 1 && Vector3.Dot(new Vector3(to.x, 0, to.z), new Vector3(restFwd.x, 0, restFwd.z)) > 0)
                {
                    float up = Mathf.Clamp(Mathf.Atan2(to.y, flat) * Mathf.Rad2Deg, tiltMin, tiltMax);
                    tiltWant = Quaternion.Euler(-up, 0, 0) * tiltRest;
                }
            }
            tilt.localRotation = Quaternion.RotateTowards(tilt.localRotation, tiltWant, traverseRate * Time.deltaTime);
        }
    }
}
