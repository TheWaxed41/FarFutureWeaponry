using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// A gun's state for its model (<see cref="ModuleFFWStateGlow"/>): reads the part's BDArmory ModuleWeapon. Activity is
    /// 1 while it fires (and for <see cref="hold"/> s after the last shot, then easing off over <see cref="fade"/> s),
    /// <see cref="chargeLevel"/> while it charges a shot (the Gauss guns), and at least its heat x
    /// <see cref="heatShare"/> (a hot gun keeps glowing after a long burst). With <see cref="flashOnShot"/> each shot is
    /// an event (StateGlow's flare); leave it off for continuous beams, which "fire" every frame.
    /// </summary>
    public class ModuleFFWWeaponState : PartModule, IFFWActivity
    {
        [KSPField] public float hold = 0.25f;           // s at full after a shot
        [KSPField] public float fade = 0.8f;            // s from full to nothing after that
        [KSPField] public float chargeLevel = 1;
        [KSPField] public float heatShare = 0.5f;
        [KSPField] public bool flashOnShot = false;

        PartModule weapon;

        public float Activity
        {
            get
            {
                if (weapon == null) return 0;
                float a = 0;
                float fired = Bda.TimeFired(weapon);
                if (fired > 0)
                {
                    float since = Time.time - fired;
                    a = since <= hold ? 1 : Mathf.Clamp01(1 - (since - hold) / Mathf.Max(0.01f, fade));
                }
                if (Bda.IsCharging(weapon)) a = Mathf.Max(a, chargeLevel);
                return Mathf.Max(a, Bda.HeatShare(weapon) * heatShare);
            }
        }

        public float LastEvent => flashOnShot && weapon != null && Bda.TimeFired(weapon) > 0 ? Bda.TimeFired(weapon) : -1;

        public override void OnStart(StartState state)
        {
            if (!HighLogic.LoadedSceneIsFlight) return;
            Bda.Init();
            weapon = Bda.FindWeapon(part);
            if (weapon == null) Log.Warn($"{part.partInfo?.title}: ModuleFFWWeaponState found no BDArmory weapon on the part.");
        }
    }
}
