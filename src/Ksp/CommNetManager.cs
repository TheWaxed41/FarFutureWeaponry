using CommNet;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// CommNet Manager: shows the craft's CommNet link (where it goes, how many hops, how strong) and switches it on and
    /// off (PAW or action groups; remembered in the save). Switched off, the craft's antennas give KSP's CommNet nothing,
    /// so it can't be followed by CommNet tracking (Telemetry Leech, CommNet Tracker) or reached at all: no science
    /// transmissions, and a craft with no Kerbals aboard can't be flown (its controls are held neutral, throttle cut, as
    /// if out of signal; that includes BDArmory's AI pilot).
    /// </summary>
    public class ModuleFFWCommNetManager : PartModule, IFFWActivity
    {
        [KSPField(isPersistant = true)] public bool commsOn = true;
        [KSPField(guiActive = true, guiName = "CommNet")] public string state = "on";
        [KSPField(guiActive = true, guiName = "Link")] public string link = "";
        [KSPField(guiActive = true, guiName = "Signal")] public string signal = "";

        public float Activity => commsOn ? 1 : 0;
        public float LastEvent => -10;

        Vessel held;
        FlightInputCallback hold;
        float nextStatus;

        public override void OnStart(StartState state)
        {
            if (!HighLogic.LoadedSceneIsFlight) return;
            Targets.InstallCommPatch();
            hold = st => st.Neutralize();
            Apply(false);
        }

        [KSPEvent(guiActive = true, guiName = "Switch CommNet off")]
        public void Toggle() => Set(!commsOn);

        [KSPAction("Toggle CommNet")] public void ToggleAction(KSPActionParam p) => Set(!commsOn);
        [KSPAction("Switch CommNet on")] public void OnAction(KSPActionParam p) => Set(true);
        [KSPAction("Switch CommNet off")] public void OffAction(KSPActionParam p) => Set(false);

        public void Set(bool on)
        {
            if (on == commsOn) return;
            commsOn = on;
            Apply(true);
        }

        void Apply(bool say)
        {
            Targets.SwitchOff(this, !commsOn);
            Events[nameof(Toggle)].guiName = commsOn ? "Switch CommNet off" : "Switch CommNet on";
            state = commsOn ? "on" : "off";
            nextStatus = 0;
            if (say && vessel != null && vessel.isActiveVessel)
                ScreenMessages.PostScreenMessage(commsOn ? "CommNet on." : "CommNet off: hidden from CommNet, no remote control.", 3, ScreenMessageStyle.UPPER_CENTER);
            if (say) Log.Info($"{vessel?.vesselName}: CommNet switched {(commsOn ? "on" : "off")}.");
        }

        public override string GetInfo() =>
            "<b>CommNet Manager:</b> shows the craft's CommNet link and switches it on and off (PAW or action groups). Off, the craft drops off CommNet: " +
            "it can't be CommNet-tracked, transmit science or be flown without Kerbals aboard.";

        public void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || vessel == null) return;
            // No remote control: the hold goes last in the craft's fly-by-wire (after BDArmory's AI), each frame.
            Vessel want = !commsOn && vessel.GetCrewCount() == 0 && !vessel.isEVA ? vessel : null;
            if (held != null) held.OnFlyByWire -= hold;
            held = want;
            if (held != null) held.OnFlyByWire += hold;
            if (Time.time >= nextStatus) { nextStatus = Time.time + 0.5f; Status(); }
        }

        void Status()
        {
            signal = "";
            if (!commsOn) { link = "switched off"; return; }
            if (Targets.BlackedOut(vessel)) { link = "blacked out"; return; }
            if (!CommNetScenario.CommNetEnabled) { link = Targets.Connected(vessel) ? "on (CommNet is off in the difficulty settings)" : "no antenna"; return; }
            CommNetVessel c = vessel.connection;
            if (c == null) { link = "none"; return; }
            if (!c.IsConnected) { link = c.InPlasma ? "no signal (plasma blackout)" : "no signal"; return; }
            CommPath path = c.ControlPath;
            string to = path != null && path.Count > 0 ? path[path.Count - 1].end?.displayName : null;
            int hops = path?.Count ?? 0;
            link = to != null ? $"{to} ({hops} hop{(hops == 1 ? "" : "s")})" : "connected";
            signal = $"{c.SignalStrength * 100:0}%";
        }

        void OnDestroy()
        {
            if (held != null && hold != null) held.OnFlyByWire -= hold;
            held = null;
            Targets.SwitchOff(this, false);
        }
    }
}
