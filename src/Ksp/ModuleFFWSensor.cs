using System.Collections.Generic;
using FarFutureWeaponry.Core;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// A tracking sensor (optical camera, CommNet signal tracker, consciousness field sensor). An FFW-guided missile can
    /// only lock on if the craft firing it carries a working sensor of the same kind (ModuleFFWSeeker). The sensor follows
    /// the craft's target (its KSP target, or the weapon manager's) and shows what it makes of it in its part menu; a
    /// camera turns its head (<see cref="pivotTransform"/>) to follow it and points its ball (<see cref="aimTransform"/>)
    /// at it, a dish (<see cref="spinTransform"/>) keeps turning while it runs. With BDArmory's targeting camera on the same
    /// part and its window open, BDArmory turns the model instead, and this sends the camera onto the target and marks
    /// the target red in its view (<see cref="CameraHighlight"/>). A sensor with emissive parts (the consciousness
    /// sensor's brain) glows <see cref="glowColor"/>: faint while it stands by, brighter while it sees its target,
    /// pulsing slowly; <see cref="pulseTransform"/> swells and shrinks a little with the pulse.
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
        [KSPField] public string aimTransform = "";      // turned to look straight at the target (its forward), like
                                                          // BDArmory's camTransform; within aimLimit of its parent's forward
        [KSPField] public float aimLimit = 100;           // degrees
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
        Transform pivot, spin, aim, swell;
        Quaternion pivotRest;
        PartModule tgp;                    // BDArmory's targeting camera on the same part, if any
        Vessel followed;
        float nextFollow;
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

        public TrackerKind Kind => kind;
        public bool Powered => powered;

        /// <summary>The craft's sensor of this kind: a powered one if there is one, else any; null if none.</summary>
        public static ModuleFFWSensor Find(Vessel v, TrackerKind k)
        {
            ModuleFFWSensor any = null;
            if (v == null) return null;
            foreach (ModuleFFWSensor s in all)
                if (s != null && s.vessel == v && s.kind == k && s.part.State != PartStates.DEAD)
                {
                    if (s.powered) return s;
                    any = any ?? s;
                }
            return any;
        }

        public override void OnStart(StartState state)
        {
            kind = Core.Tracking.Parse(tracker);
            status = Core.Tracking.Name(kind) + ", standing by";
            if (!string.IsNullOrEmpty(pivotTransform)) pivot = part.FindModelTransform(pivotTransform);
            if (pivot != null) pivotRest = pivot.localRotation;
            if (!string.IsNullOrEmpty(spinTransform)) spin = part.FindModelTransform(spinTransform);
            if (!string.IsNullOrEmpty(aimTransform)) aim = part.FindModelTransform(aimTransform);
            if (HighLogic.LoadedSceneIsFlight) { Bda.Init(); tgp = Bda.FindTargetingCamera(part); }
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
                case TrackerKind.CommNet: what = "CommNet signal tracking: follows the target's radio link at any distance. Pick targets on its CommNet Signal Map (weapon manager, Modules tab), which shows craft within 500 km."; break;
                case TrackerKind.Consciousness: what = "Consciousness field sensing: finds Kerbal minds within 5 km, in a 120° field of view straight up out of the jar. Pick targets on its Consciousness Readout (weapon manager, Modules tab)."; break;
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
            target = Targets.Choose(vessel, kind);
            seeing = target != null && Targets.CanSee(kind, part.transform.position, target);
            if (target == null) status = name + (kind == TrackerKind.Optical ? ": no target" : ": no target (pick one: weapon manager, Modules tab)");
            else if (!seeing) status = $"{name}: can't see {target.vesselName}";
            else status = $"{name}: tracking {target.vesselName} ({Vector3.Distance(part.transform.position, Targets.Position(target)) / 1000:0.0} km)";
        }

        void LateUpdate()
        {
            Pulse();
            if (!HighLogic.LoadedSceneIsFlight || vessel == null) return;
            if (spin != null && powered) spin.Rotate(Vector3.up, spinRate * Time.deltaTime, Space.Self);
            if (Bda.CameraEnabled(tgp)) { DriveCamera(); return; }      // (BDArmory's camera turns the model itself)
            followed = null;
            if (pivot == null) return;
            // The head turns round its mount's up axis (like BDArmory's targeting ball), to face the target; the aim
            // transform (the ball) looks straight at it.
            Transform mount = pivot.parent != null ? pivot.parent : part.transform;
            Quaternion rest = mount.rotation * pivotRest;
            Quaternion want = rest;
            Vector3 look = Vector3.zero;
            if (seeing && target != null)
            {
                Vector3 to = Targets.Position(target) - pivot.position;
                Transform gimbal = aim != null ? aim.parent : null;
                bool inView = aim == null || gimbal == null || Vector3.Angle(gimbal.forward, to) <= aimLimit;
                Vector3 flat = Vector3.ProjectOnPlane(to, mount.up);
                if (inView && flat.sqrMagnitude > 1 && Vector3.Angle(rest * Vector3.forward, flat) <= gimbalLimit)
                    want = Quaternion.LookRotation(flat, mount.up);
                if (inView && aim != null) look = Targets.Position(target) - aim.position;
            }
            pivot.rotation = Quaternion.RotateTowards(pivot.rotation, want, traverseRate * Time.deltaTime);
            if (aim == null || aim.parent == null) return;
            Quaternion aimWant = look.sqrMagnitude > 1
                ? Quaternion.LookRotation(look, Vector3.Cross(look, pivot.right))         // (as BDArmory points its camera)
                : aim.parent.rotation;
            aim.rotation = Quaternion.RotateTowards(aim.rotation, aimWant, traverseRate * Time.deltaTime);
        }

        /// <summary>
        /// BDArmory's targeting camera is on (its window open): it turns the model. While this sensor sees its target, the
        /// camera is sent onto it and follows it (BDArmory's own lock then keeps it there), and the target is marked red
        /// in the camera's view. With no target the camera is the player's, as BDArmory's own (GPS lock and all).
        /// </summary>
        void DriveCamera()
        {
            if (!seeing || target == null)
            {
                if (followed != null) { Bda.CameraStopFollowing(tgp); followed = null; }
                return;
            }
            if (vessel.isActiveVessel) CameraHighlight.Mark(target);
            if (!Bda.CameraCanFollow) return;
            if (target != followed) nextFollow = 0;
            if (Bda.CameraLockedVessel(tgp) != target && !Bda.CameraSlewing(tgp) && Time.time >= nextFollow)
            {
                Bda.CameraFollow(tgp, target);
                followed = target;
                nextFollow = Time.time + 1;
            }
        }
    }
}
