using FarFutureWeaponry.Core;
using UnityEngine;
using Random = UnityEngine.Random;

namespace FarFutureWeaponry
{
    /// <summary>
    /// Guidance for a BDArmory missile by one of FFW's trackers (optical, CommNet, consciousness). The missile is set up
    /// with targetingType = none (BDArmory then leaves its target point alone) and a homing type that flies to that point;
    /// this module picks the target at launch (Targets.Choose: optical, the firing craft's KSP target; CommNet and
    /// consciousness, the one picked in that tracker's view; in guard mode, the weapon manager's) and
    /// every physics step, while the tracker can see it, points the missile at where it will meet it. Flares, chaff and
    /// radar jamming do nothing to it. When the tracker loses the target the missile flies on to where it last saw it.
    /// </summary>
    public class ModuleFFWSeeker : PartModule
    {
        [KSPField] public string tracker = "optical";
        [KSPField] public float leadSeconds = 30;     // the furthest ahead it aims
        [KSPField] public bool steer = true;          // false: only finds and follows the target (another module flies the missile)

        [KSPField(guiActive = true, guiName = "Seeker")] public string status = "";

        PartModule missile;
        TrackerKind kind;
        Vector3d lastSeen;            // where it last saw the target (main body frame)
        bool picked, seen, decoyRolled, noSensor;

        static string SensorName(TrackerKind k) =>
            k == TrackerKind.Optical ? "BW-41 Optical Tracking Camera" : k == TrackerKind.CommNet ? "BW-77 CommNet Signal Tracker" : "PSY-2 Psionic Target Sensor";
        float pickedAt;
        int decoy = -1;                 // the hologram it's fooled into following (optical), or -1
        [KSPField] public float decoyChance = 0.85f;
        public Vessel Target { get; private set; }
        public bool Tracking { get; private set; }

        public override void OnStart(StartState state)
        {
            kind = Core.Tracking.Parse(tracker);
            status = Core.Tracking.Name(kind) + ", ready";
            if (!HighLogic.LoadedSceneIsFlight) return;
            Bda.Init();
            missile = Bda.FindMissile(part);
            if (missile == null) Log.Warn($"{part.partInfo.title}: ModuleFFWSeeker needs a BDArmory missile on the part.");
        }

        public override string GetInfo()
        {
            switch (Core.Tracking.Parse(tracker))
            {
                case TrackerKind.Optical: return "<b>Optical tracking:</b> follows the target it was fired at (your KSP target, or the weapon manager's) out to 20 km. Needs an optical tracking camera on the launching craft. Ignores flares, chaff and jamming; fooled by cloaks.";
                case TrackerKind.CommNet: return "<b>CommNet tracking:</b> rides the target's own radio link, at any distance. Lost if the target drops off the CommNet. Needs a CommNet signal tracker on the launching craft: pick the target on its CommNet Signal Map (weapon manager, Modules tab; craft within 500 km). In guard mode the AI picks.";
                case TrackerKind.Consciousness: return "<b>Consciousness field detection:</b> senses Kerbal minds within 5 km. Uncrewed craft can't be found. Needs a consciousness field sensor on the launching craft: pick the target on its Consciousness Readout (weapon manager, Modules tab). In guard mode the AI picks. A Kerbal who bails out of the target draws the missile to them.";
            }
            return "";
        }

        public void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || missile == null || kind == TrackerKind.None) return;
            if (!Bda.MissileFired(missile)) return;
            if (!picked)
            {
                picked = true;
                Vessel source = Bda.MissileSource(missile);
                Target = Targets.Choose(source, kind);
                pickedAt = Time.time;
                // No lock without a matching sensor aboard the craft that fired it.
                if (Target != null && !ModuleFFWSensor.Has(source, kind))
                {
                    Log.Info($"{part.partInfo.title}: no {Core.Tracking.Name(kind)} sensor aboard {(source != null ? source.vesselName : "the launcher")}: no lock.");
                    if (source != null && source.isActiveVessel)
                        ScreenMessages.PostScreenMessage($"{part.partInfo.title}: no lock. The craft needs a {SensorName(kind)}.", 4, ScreenMessageStyle.UPPER_CENTER);
                    Target = null;
                    noSensor = true;
                }
                if (Target == null && !noSensor && kind != TrackerKind.Optical && source != null && source.isActiveVessel)
                    ScreenMessages.PostScreenMessage($"{part.partInfo.title}: no target. Pick one on the {TrackerLocks.ViewName(kind)} (weapon manager, Modules tab).", 5, ScreenMessageStyle.UPPER_CENTER);
                Log.Info($"{part.partInfo.title}: {Core.Tracking.Name(kind)} seeker on {(Target != null ? Target.vesselName : "nothing (no target set)")}.");
            }
            Vector3 me = part.transform.position;
            // The target jumped away (micro-hop drive): every lock on it is broken.
            if (Target != null && Targets.LockBrokenAt(Target) > pickedAt)
            {
                Log.Info($"{part.partInfo.title}: lost {Target.vesselName} (its locks were broken).");
                Target = null;
            }
            // A Kerbal bailed out of the target: a loose Kerbal's mind is far louder than a crew behind a hull.
            if (kind == TrackerKind.Consciousness && Target != null)
            {
                Vessel kerbal = TrackerLocks.BailedOut(Target, pickedAt);
                if (kerbal != null)
                {
                    Log.Info($"{part.partInfo.title}: a Kerbal left {Target.vesselName}: going for {kerbal.vesselName}.");
                    Target = kerbal;
                    pickedAt = Time.time;
                }
            }
            Tracking = Target != null && Targets.CanSee(kind, me, Target);
            // A cloaked craft's holograms still show: optical tracking can't see the craft, only them, and goes for one.
            if (!Tracking && kind == TrackerKind.Optical && Target != null && Target.loaded && Targets.Hologram(Target, 0) != null &&
                Vector3.Distance(me, Target.CoM) < Core.Tracking.OpticalRange)
            {
                if (decoy < 0) { decoy = Random.Range(0, 6); decoyRolled = true; Log.Info($"{part.partInfo.title}: {Target.vesselName} is cloaked; going for one of its holograms."); }
                Tracking = true;
            }
            // Holograms: optical tracking is likely to take one for the real craft (decided once, when it first sees them).
            Vector3 aimAt = Tracking ? Targets.Position(Target) : Vector3.zero;
            if (Tracking && kind == TrackerKind.Optical)
            {
                Vector3? h0 = Targets.Hologram(Target, 0);
                if (h0 != null && !decoyRolled)
                {
                    decoyRolled = true;
                    if (Random.value < decoyChance) decoy = Random.Range(0, 6);
                    if (decoy >= 0) Log.Info($"{part.partInfo.title}: fooled by a hologram of {Target.vesselName}.");
                }
                Vector3? h = decoy >= 0 ? Targets.Hologram(Target, decoy) : null;
                if (h != null) aimAt = h.Value;
            }
            if (Tracking)
            {
                // Aim where it will be: relative motion over the surface, at the missile's own speed (at least 200 m/s).
                Vector3 rel = aimAt - me;
                Vector3 tv = Target.srf_velocity, mv = vessel.srf_velocity;
                double speed = Mathf.Max(200, mv.magnitude);
                Core.Tracking.Lead(rel.x, rel.y, rel.z, tv.x, tv.y, tv.z, speed, leadSeconds, out double ax, out double ay, out double az);
                Vector3 aim = me + new Vector3((float)ax, (float)ay, (float)az);
                lastSeen = Visuals.ToFrame(aim);
                seen = true;
                if (steer) Bda.SteerMissile(missile, aim, Vector3.zero, true);
                status = Core.Tracking.Name(kind) + ": tracking " + Target.vesselName;
            }
            else if (seen)
            {
                if (steer) Bda.SteerMissile(missile, Visuals.FromFrame(lastSeen), Vector3.zero, true);
                status = Core.Tracking.Name(kind) + ": lost, last known position";
            }
            else status = Core.Tracking.Name(kind) + (noSensor ? ": no lock (no sensor aboard)" : ": no target");
        }
    }
}
