using System.Reflection;

namespace FarFutureWeaponry
{
    /// <summary>
    /// The gun's heat as an activity (heat / maxHeat of its BDArmory ModuleWeapon, 0..1), for ModuleFFWStateGlow
    /// (source = ModuleFFWWeaponHeat): the Shieldbreaker's heat sinks glow hotter as it nears overheating (1.4.0).
    /// LastEvent is when it last overheated, so a StateGlow flash marks that.
    /// </summary>
    public class ModuleFFWWeaponHeat : PartModule, IFFWActivity
    {
        PartModule weapon;
        FieldInfo heat, maxHeat, overheated;
        bool wasOver;
        float lastOver = -1;

        public float Activity
        {
            get
            {
                if (weapon == null || heat == null || maxHeat == null) return 0;
                float max = (float)maxHeat.GetValue(weapon);
                bool over = overheated != null && (bool)overheated.GetValue(weapon);
                if (over && !wasOver) lastOver = UnityEngine.Time.time;
                wasOver = over;
                return over ? 1 : max > 0 ? UnityEngine.Mathf.Clamp01((float)heat.GetValue(weapon) / max) : 0;
            }
        }

        public float LastEvent => lastOver;

        public override void OnStart(StartState state)
        {
            if (!HighLogic.LoadedSceneIsFlight) return;
            Bda.Init();
            foreach (PartModule m in part.Modules)
                if (m.GetType().Name == "ModuleWeapon") { weapon = m; break; }
            if (weapon == null) { Log.Warn($"{part.partInfo.title}: ModuleFFWWeaponHeat needs a BDArmory ModuleWeapon."); return; }
            const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            System.Type t = weapon.GetType();
            heat = t.GetField("heat", Any); maxHeat = t.GetField("maxHeat", Any); overheated = t.GetField("isOverheated", Any);
        }
    }
}
