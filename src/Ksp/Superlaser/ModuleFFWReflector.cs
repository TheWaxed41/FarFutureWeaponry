using System.Collections.Generic;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// A beam reflector: a mirror that turns a beam by reflecting it, at any angle and however strong (guide coils turn it at
    /// most 45 degrees, and only under 5 million power). Square on, the beam goes back the way it came and destroys what it
    /// came from (the beam model: Core/Superlaser.cs; ModuleFFWBeamGenerator.Backfire).
    /// Over <see cref="safePower"/> it heats up: the thermal port on its back carries that off through thermal conduits to
    /// ionization chambers. Full of heat, it melts. A beam over <see cref="hardMax"/> destroys it at once.
    /// </summary>
    public class ModuleFFWReflector : PartModule, IFFWHeatLevel, IFFWActivity
    {
        [KSPField] public float safePower = 500000;
        [KSPField] public float hardMax = 1e7f;
        [KSPField] public float kwPerPower = 0.1f;         // kW of heat for each unit of power over safePower
        [KSPField] public float capacityMJ = 2000;         // the heat it melts at
        [KSPField] public float passiveKW = 1000;
        [KSPField] public string mirrorMaterial = "SuperlaserReflectorMirror";
        [KSPField(isPersistant = true)] public float heatMJ;
        [KSPField(guiActive = true, guiName = "Mirror")] public string state = "";

        List<ModuleFFWIonizer> chambers = new List<ModuleFFWIonizer>();
        float nextLook, lastHit = -10, inKW; double lastPower;
        bool gone;

        public float HeatShare => capacityMJ > 0 ? heatMJ / capacityMJ : 0;
        public float HeatLevel => Mathf.Clamp01((HeatShare - 0.05f) / 0.95f);
        public float Activity => Time.time - lastHit < 0.3f ? 1 : 0;
        public float LastEvent => -1;

        public float HeatKW(double power) => Mathf.Max(0, (float)power - safePower) * kwPerPower;
        /// <summary>What its thermal port reaches (and what it sheds itself) can take the heat of a beam this strong.</summary>
        public bool Cooled(double power)
        {
            Look();
            float kw = passiveKW; foreach (ModuleFFWIonizer c in chambers) if (c != null) kw += c.intakeKW;
            return kw >= HeatKW(power);
        }
        void Look() { if (Time.time < nextLook) return; nextLook = Time.time + 1; chambers = PowerLinks.Reached<ModuleFFWIonizer>(part, "thermal"); }

        public override string GetInfo() =>
            $"Reflects a beam off its polished face, up to 80 degrees off square, whatever its power up to {hardMax:N0} (more destroys it).\n" +
            "Square on, the beam goes back the way it came and DESTROYS what it came from.\n" +
            $"Over {safePower:N0} power it heats up: {kwPerPower * 10:0.##} MW for each 10,000 over. Its thermal port carries that to ionization chambers; at {capacityMJ:N0} MJ it melts.";

        /// <summary>A beam this strong on its face for dt.</summary>
        public void Struck(double power, float dt)
        {
            if (gone) return;
            lastHit = Time.time; lastPower = power;
            if (power > hardMax) { Break($"it can't take {power:N0} power: it shatters!"); return; }
            inKW = HeatKW(power);
            heatMJ += inKW * dt / 1000;
            if (heatMJ >= capacityMJ) Break("it's too hot: it melts!");
        }

        void Break(string why)
        {
            gone = true;
            Log.Info($"superlaser: a reflector on {vessel?.vesselName} is destroyed: {lastPower:N0} power, {heatMJ:0} MJ");
            if (vessel != null && vessel.isActiveVessel) ScreenMessages.PostScreenMessage($"{part.partInfo.title}: {why}", 5, ScreenMessageStyle.UPPER_CENTER);
            Visuals.Sparkle(part.transform.position, 60, Color.white, 2, 40);
            AudioClip clip = GameDatabase.Instance.GetAudioClip("FarFutureWeaponry/Sounds/superlaserShatter");
            if (clip != null) AudioSource.PlayClipAtPoint(clip, part.transform.position, GameSettings.SHIP_VOLUME);
            part.explode();
        }

        public void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || vessel == null || heatMJ <= 0) return;
            float dt = TimeWarp.fixedDeltaTime;
            Look();
            heatMJ = Mathf.Max(0, heatMJ - passiveKW * dt / 1000f);
            ThermalOut.Send(ref heatMJ, chambers, vessel, dt);
            heatMJ = Mathf.Max(0, heatMJ);
        }

        // ---- Its face: a real mirror, one side of its surroundings redrawn a frame ----

        MirrorSet mirror; Transform face;

        public override void OnStart(StartState st)
        {
            face = part.FindModelTransform("mirror");
            mirror = new MirrorSet("superlaser reflector");
            mirror.Apply(part.FindModelComponents<Renderer>(), mirrorMaterial);
        }

        void Update()
        {
            if (mirror != null && face != null && Time.frameCount % (HighLogic.LoadedSceneIsEditor ? 4 : 2) == 0 && mirror.Seen(face.position))
                mirror.Render(face.position + part.transform.up * 0.2f, vessel != null ? vessel.mainBody : null, null, 5);
            if (Time.frameCount % 10 != 0 || !HighLogic.LoadedSceneIsFlight) return;
            bool on = Time.time - lastHit < 0.5f;
            state = on ? $"{lastPower:N0} power" + (inKW > 0 ? $", +{inKW / 1000:N1} MW" : "") + $", heat {HeatShare:P0}" : $"heat {HeatShare:P0}";
        }

        public void OnDestroy() { mirror?.Dispose(); mirror = null; }
    }
}
