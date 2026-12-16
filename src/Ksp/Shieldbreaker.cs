using System;
using System.Reflection;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// CE-96 Shieldbreaker (1.4.0): a bolt from this gun that hits a craft behind an FFW force field knocks the field out
    /// for <see cref="knockoutSeconds"/> and sets off a <see cref="blastTnt"/> kg blast of penetration level
    /// <see cref="blastPenetration"/> where it hit (the field is already down, so the blast gets through).
    ///
    /// How the field knows: a Harmony prefix on BDArmory's PooledBullet.BulletHitAnalysis (the hit, where every bit of
    /// the bullet's damage is dealt) marks the bullet as a Shieldbreaker bolt while it runs (its sourceWeapon carries this
    /// module); the force field's damage prefixes check <see cref="Current"/>.
    /// </summary>
    public class ModuleFFWShieldbreaker : PartModule
    {
        [KSPField] public float knockoutSeconds = 15;
        [KSPField] public float blastTnt = 8;
        [KSPField] public int blastPenetration = 4;
        [KSPField] public string blastModelPath = "FarFutureWeaponry/FX/Hits/neutronHit";
        [KSPField] public string blastSoundPath = "FarFutureWeaponry/Sounds/explode1";

        /// <summary>The Shieldbreaker whose bolt is hitting right now (inside BulletHitAnalysis), else null.</summary>
        internal static ModuleFFWShieldbreaker Current { get; private set; }
        /// <summary>Where that bolt is.</summary>
        internal static Vector3 CurrentAt { get; private set; }

        public override string GetInfo() =>
            $"<b>Shieldbreaker:</b> a bolt that hits a force field sets off a {blastTnt:0.#} kg blast (penetration level {blastPenetration}) and knocks the field out for {knockoutSeconds:0} s.";

        public override void OnStart(StartState state)
        {
            if (!HighLogic.LoadedSceneIsFlight) return;
            InstallPatches();
            ModuleFFWForceField.InstallPatches();
        }

        static bool patched;
        static FieldInfo sourceWeapon;
        static PropertyInfo position, hitOf;

        /// <summary>The bullet-hit patch (also used by the minefields: bullets striking a mine).</summary>
        internal static void InstallPatches()
        {
            if (patched) return;
            patched = true;
            Bda.Init();
            Type bullet = Bda.FindType("BDArmory.Bullets.PooledBullet");
            const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            MethodInfo hit = null;
            if (bullet != null)
                foreach (MethodInfo m in bullet.GetMethods(Any))
                    if (m.Name == "BulletHitAnalysis") { hit = m; break; }
            sourceWeapon = bullet?.GetField("sourceWeapon", Any);
            position = bullet?.GetProperty("currentPosition", Any);
            hitOf = Bda.FindType("BDArmory.Bullets.BulletHit")?.GetProperty("hit", Any);
            const BindingFlags S = BindingFlags.Static | BindingFlags.NonPublic;
            if (hit == null || sourceWeapon == null ||
                !HarmonyBridge.Patch(hit, typeof(ModuleFFWShieldbreaker).GetMethod(nameof(HitPrefix), S), typeof(ModuleFFWShieldbreaker).GetMethod(nameof(HitPostfix), S)))
                Log.Warn("Shieldbreaker: couldn't patch BDArmory's bullet hits: its bolts won't knock out force fields.");
        }

        static void HitPrefix(Component __instance, object bulletHit)
        {
            Current = null;
            try
            {
                RaycastHit rh = default;
                bool hasHit = hitOf != null && bulletHit != null && hitOf.GetValue(bulletHit, null) is RaycastHit h && (rh = h).collider != null;
                if (hasHit && (Mines.BulletStruck(rh.collider) || Swarm.BulletStruck(rh.collider))) return;
                if (!(sourceWeapon.GetValue(__instance) is Part w) || w == null) return;
                var m = w.FindModuleImplementing<ModuleFFWShieldbreaker>();
                if (m == null) return;
                CurrentAt = position != null && position.GetValue(__instance, null) is Vector3 v ? v : __instance.transform.position;
                Current = m;
                // Knock the field out right here, from the part struck: before BDArmory's armour (BDArmory Lite's levels)
                // can stop the bolt's damage, so it works on any hull. (The damage prefixes catch it otherwise.)
                if (hasHit)
                {
                    Part struck = rh.collider.GetComponentInParent<Part>();
                    if (struck != null && struck.vessel != w.vessel) { CurrentAt = rh.point; ModuleFFWForceField.ShieldbreakerHit(struck, m); }
                }
            }
            catch (Exception) { Current = null; }
        }

        static void HitPostfix() => Current = null;
    }
}
