using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// Where time runs slow or stopped: the tachyon fields, as spheres with their time speed (1 normal, 0 stopped),
    /// refreshed by FieldManager each step. Everything else that runs on a clock asks here:
    /// - FFW's own effects (other bombs' fields, flashes, waves, arcs, darts, trails) run their clocks at the speed
    ///   where they are, so they slow and hang with everything else;
    /// - BDArmory's bullets and rockets inside a stopped field stop where they are (Harmony prefixes skip their
    ///   updates; their lifetimes are moved on by the pause), and carry on when time does;
    /// - a craft held stopped takes no damage at all (BDArmory's damage calls are skipped for its parts): whatever
    ///   was coming for it waits, frozen, and lands once time runs again.
    /// BDArmory's explosions are paused by FieldManager (PauseBlasts); craft by TimeStop.
    /// </summary>
    internal static class Chrono
    {
        sealed class Zone { public object Owner; public Vector3d Where; public double R2; public float Speed; }
        static readonly List<Zone> zones = new List<Zone>();
        const float StopBelow = 0.05f;

        public static bool Active => zones.Count > 0;

        /// <summary>Set (or add) a field's zone.</summary>
        public static void Set(object owner, Vector3d where, double radius, float speed)
        {
            foreach (Zone z in zones)
                if (z.Owner == owner) { z.Where = where; z.R2 = radius * radius; z.Speed = speed; return; }
            zones.Add(new Zone { Owner = owner, Where = where, R2 = radius * radius, Speed = speed });
            InstallPatches();
        }

        public static void Remove(object owner) => zones.RemoveAll(z => z.Owner == owner);
        public static void Clear() { zones.Clear(); frozenRockets.Clear(); }

        /// <summary>The time speed at a point (the slowest field it's in; 1 outside them all). except: a field not to count (its own).</summary>
        public static float SpeedAt(Vector3 world, object except = null)
        {
            if (zones.Count == 0) return 1;
            Vector3d p = Visuals.ToFrame(world);
            float s = 1;
            foreach (Zone z in zones)
                if (z.Owner != except && z.Speed < s && (p - z.Where).sqrMagnitude <= z.R2) s = z.Speed;
            return s;
        }

        public static bool StoppedAt(Vector3 world) => zones.Count > 0 && SpeedAt(world) < StopBelow;

        // ---- BDArmory's bullets and rockets ----

        static bool patched;
        static FieldInfo bulletStart, bulletTtl, rocketStart, rocketRb;
        static PropertyInfo bulletPos;      // (a property: setting it moves the bullet's transform too)
        static PropertyInfo kbActive, kbOffset;
        static readonly Dictionary<Component, Vector3> frozenRockets = new Dictionary<Component, Vector3>();
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        const BindingFlags S = BindingFlags.Static | BindingFlags.NonPublic;

        internal static void InstallPatches()
        {
            if (patched) return;
            patched = true;
            Assembly bda = null;
            foreach (var la in AssemblyLoader.loadedAssemblies)
                if (la.name == "BDArmory") { bda = la.assembly; break; }
            if (bda == null) return;
            InstallDamagePatches(bda.GetType("BDArmory.Damage.HitpointTracker"));
            Type bullet = bda.GetType("BDArmory.Bullets.PooledBullet"), rocket = bda.GetType("BDArmory.Bullets.PooledRocket");
            Type kb = bda.GetType("BDArmory.Utils.BDKrakensbane");
            kbActive = kb?.GetProperty("IsActive", BindingFlags.Static | BindingFlags.Public);
            kbOffset = kb?.GetProperty("FloatingOriginOffsetNonKrakensbane", BindingFlags.Static | BindingFlags.Public);
            int ok = 0;
            if (bullet != null)
            {
                bulletPos = bullet.GetProperty("currentPosition", Any);
                bulletStart = bullet.GetField("startPosition", Any);
                bulletTtl = bullet.GetField("timeToLiveUntil", Any);
                foreach (string m in new[] { "PreCollisions", "DoCollisions", "PostCollisions" })
                    if (HarmonyBridge.Prefix(bullet.GetMethod(m, Any, null, Type.EmptyTypes, null),
                                             typeof(Chrono).GetMethod(m == "PreCollisions" ? nameof(BulletPrePrefix) : nameof(BulletPrefix), S))) ok++;
            }
            if (rocket != null)
            {
                rocketStart = rocket.GetField("startTime", Any);
                rocketRb = rocket.GetField("rb", Any);
                // (only its FixedUpdate: BetterLateThanNever just applies Krakensbane, which a held rocket still needs)
                if (HarmonyBridge.Prefix(rocket.GetMethod("FixedUpdate", Any, null, Type.EmptyTypes, null), typeof(Chrono).GetMethod(nameof(RocketPrefix), S))) ok++;
            }
            if (ok < 4) Log.Warn($"Tachyon fields: only {ok} of BDArmory's 4 bullet and rocket updates could be patched: some projectiles fly on through stopped time.");
        }

        static Vector3 BulletAt(Component b) => bulletPos != null && bulletPos.GetValue(b) is Vector3 v ? v : b.transform.position;

        /// <summary>
        /// A stopped bullet's first update of each step: skipped, its time to live moved on by the step, and kept where
        /// it is through floating-origin shifts (BDArmory does that here, and the skip would lose it).
        /// </summary>
        static bool BulletPrePrefix(Component __instance)
        {
            if (zones.Count == 0 || __instance == null) return true;
            Vector3 at = BulletAt(__instance);
            if (SpeedAt(at) >= StopBelow) return true;
            try
            {
                if (bulletTtl != null) bulletTtl.SetValue(__instance, (float)bulletTtl.GetValue(__instance) + Time.fixedDeltaTime);
                if (kbActive != null && kbOffset != null && (bool)kbActive.GetValue(null) && kbOffset.GetValue(null) is Vector3d o)
                {
                    Vector3 off = o;
                    if (bulletPos != null) bulletPos.SetValue(__instance, at - off); else __instance.transform.position = at - off;
                    if (bulletStart?.GetValue(__instance) is Vector3 st) bulletStart.SetValue(__instance, st - off);
                }
            }
            catch { }
            return false;
        }

        static bool BulletPrefix(Component __instance) => zones.Count == 0 || __instance == null || SpeedAt(BulletAt(__instance)) >= StopBelow;

        /// <summary>A rocket in stopped time: held still (kinematic, its velocity kept), its clock moved on, until time runs again.</summary>
        static bool RocketPrefix(Component __instance)
        {
            if (__instance == null || (zones.Count == 0 && frozenRockets.Count == 0)) return true;
            Rigidbody rb = rocketRb?.GetValue(__instance) as Rigidbody;
            bool stop = zones.Count > 0 && SpeedAt(__instance.transform.position) < StopBelow;
            if (stop)
            {
                if (!frozenRockets.ContainsKey(__instance) && rb != null && !rb.isKinematic)
                {
                    frozenRockets[__instance] = rb.velocity;
                    rb.velocity = Vector3.zero; rb.isKinematic = true;
                }
                try { if (rocketStart != null) rocketStart.SetValue(__instance, (float)rocketStart.GetValue(__instance) + Time.fixedDeltaTime); } catch { }
                return false;
            }
            if (frozenRockets.TryGetValue(__instance, out Vector3 v))
            {
                frozenRockets.Remove(__instance);
                if (rb != null) { rb.isKinematic = false; rb.velocity = v; }
            }
            return true;
        }

        // ---- No damage to a stopped craft (prefixes on BDArmory's damage calls, beside the force field's) ----

        static bool damagePatched;
        internal static void InstallDamagePatches(Type hitpoints)
        {
            if (damagePatched || hitpoints == null) return;
            damagePatched = true;
            HarmonyBridge.Prefix(hitpoints.GetMethod("AddDamage", new[] { typeof(float), typeof(bool) }), typeof(Chrono).GetMethod(nameof(DamagePrefix), S));
            HarmonyBridge.Prefix(hitpoints.GetMethod("ReduceArmor", new[] { typeof(float) }), typeof(Chrono).GetMethod(nameof(DamagePrefix), S));
            HarmonyBridge.Prefix(hitpoints.GetMethod("AddDamageToKerbal", new[] { typeof(KerbalEVA), typeof(float) }), typeof(Chrono).GetMethod(nameof(KerbalDamagePrefix), S));
        }

        static bool DamagePrefix(Component __instance)
        {
            Part p = (__instance as PartModule)?.part;
            return !TimeStop.Stopped(p?.vessel) && !KrakenGlitch.Invincible(p);     // (K.R.A.K.E.N.: glitching parts can't be hurt)
        }
        static bool KerbalDamagePrefix(KerbalEVA kerbal) => kerbal == null || !TimeStop.Stopped(kerbal.vessel);
    }
}
