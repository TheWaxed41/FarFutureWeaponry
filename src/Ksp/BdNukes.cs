using System;
using System.Reflection;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// (1.10.0) Works alongside CRsquared64's BDNukes (MIT; github.com/CRsquared64/BDNukes), found by assembly name and
    /// reached by reflection and Harmony: nothing needed to build or to run without it.
    ///
    /// BDNukes draws BDArmory's nuclear explosions with its own cinematic cloud (in space, the antimatter-like plasma shell
    /// the user likes), and adds fallout, a radiation belt, radiation fronts and alerts. Its fireball colours are fixed in
    /// its shaders, so FFW's coloured looks (antimatter violet, the Mushroom Bomb's green) are split by where they burst:
    ///  - in space (air thinner than BDNukes' vacuumLookDensity), BDNukes draws them: the part is tagged look "none" for
    ///    VFX Reconfigured, which then leaves it alone;
    ///  - in air, VFX Reconfigured draws its look and BDNukes' cloud for that one explosion is skipped (NukeCinematic.Spawn).
    ///    BDNukes' radiation belt, fronts and alerts still run (they come before the cloud in its patch), and FFW asks it to
    ///    clear EVE's clouds as its own cloud would have (2.1.2, <see cref="ClearClouds"/>); antimatter leaves
    ///    no fission products, so there is no fallout plume.
    /// The Stone Burner has no BDArmory warhead: it hands BDNukes its radiation itself (<see cref="Radiate"/>) as a burst
    /// of radiationKilotons, with fallout from the ground under the column, and no BDNukes cloud.
    /// Every member is checked against BDNukes 2.1.0; anything missing is logged once and that piece is skipped.
    /// </summary>
    internal static class BdNukes
    {
        static bool looked, patched;
        static Assembly asm;
        static Type settingsT, paramsT, windT, falloutT, beltT, waveT, alertT, fxT;
        static PropertyInfo current, fxTime, fxInstance, windHeading;
        static MethodInfo falloutSpawn, falloutLife, beltOn, waveOn, alertOn, assetsInit, cloudClear;

        /// <summary>BDNukes is installed.</summary>
        public static bool Present { get { Look(); return asm != null; } }

        static void Look()
        {
            if (looked) return;
            looked = true;
            foreach (AssemblyLoader.LoadedAssembly a in AssemblyLoader.loadedAssemblies)
                if (a != null && a.name == "BDNukes" && a.assembly != null) { asm = a.assembly; break; }
            if (asm == null) return;
            const BindingFlags S = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, I = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            try
            {
                settingsT = asm.GetType("BDNukes.NukeSettings");
                paramsT = asm.GetType("BDNukes.NukeAftermathParams");
                windT = asm.GetType("BDNukes.NukeWind");
                falloutT = asm.GetType("BDNukes.NukeFallout");
                beltT = asm.GetType("BDNukes.NukeRadiationBelt");
                waveT = asm.GetType("BDNukes.NukeRadiationWave");
                alertT = asm.GetType("BDNukes.NukeAlert");
                fxT = asm.GetType("BDNukes.NukeFXManager");
                assetsInit = asm.GetType("BDNukes.NukeAssets")?.GetMethod("Init", S, null, Type.EmptyTypes, null);
                current = settingsT?.GetProperty("Current", S);
                fxTime = fxT?.GetProperty("FxTime", S);
                fxInstance = fxT?.GetProperty("Instance", S);
                windHeading = fxT?.GetProperty("WindHeading", I);
                falloutSpawn = paramsT != null ? falloutT?.GetMethod("Spawn", S, null, new[] { paramsT }, null) : null;
                falloutLife = settingsT != null ? falloutT?.GetMethod("Lifetime", S, null, new[] { settingsT, typeof(float) }, null) : null;
                var burst = new[] { typeof(CelestialBody), typeof(Vector3), typeof(float), typeof(float) };
                beltOn = beltT?.GetMethod("OnDetonation", S, null, burst, null);
                waveOn = waveT?.GetMethod("OnDetonation", S, null, burst, null);
                alertOn = alertT?.GetMethod("OnDetonation", S, null, burst, null);
                cloudClear = asm.GetType("BDNukes.NukeCloudClearing")?.GetMethod("Blast", S, null,
                    new[] { typeof(CelestialBody), typeof(Vector3), typeof(double), typeof(float), typeof(float), typeof(float) }, null);
                Log.Info($"BDNukes found: radiation {(beltOn != null && waveOn != null && alertOn != null ? "ok" : "partly missing")}, fallout {(falloutSpawn != null && windT != null ? "ok" : "missing")}, cloud clearing {(cloudClear != null ? "ok" : "missing")}.");
            }
            catch (Exception e) { Log.Warn("BDNukes found, but couldn't read it: " + e.Message); }
        }

        static object Settings() { try { return current?.GetValue(null, null); } catch { return null; } }

        static T Get<T>(object o, string field, T fallback)
        {
            try
            {
                FieldInfo f = o?.GetType().GetField(field, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                return f != null && f.GetValue(o) is T v ? v : fallback;
            }
            catch { return fallback; }
        }

        static void Set(object o, string field, object value)
        {
            FieldInfo f = o.GetType().GetField(field, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (f == null) throw new MissingFieldException(o.GetType().Name, field);
            f.SetValue(o, value);
        }

        /// <summary>BDNukes is installed and switched on (its own setting).</summary>
        public static bool Drawing => Present && Get(Settings(), "enabled", true);

        /// <summary>Where BDNukes shows its vacuum look: air thinner than its vacuumLookDensity (kg/m^3).</summary>
        public static bool InSpace(Vector3 pos, CelestialBody body)
        {
            if (body == null || !body.atmosphere) return true;
            double alt = body.GetAltitude(pos);
            if (alt >= body.atmosphereDepth) return true;
            double rho = FlightGlobals.getAtmDensity(FlightGlobals.getStaticPressure(pos), FlightGlobals.getExternalTemperature(pos));
            return rho < Get(Settings(), "vacuumLookDensity", 0.002f);
        }

        // ---- FFW's coloured looks ----

        /// <summary>Hooks BDNukes' explosion patch, once, when a part with an FFW look starts (no-op without BDNukes).</summary>
        public static void Install()
        {
            if (patched) return;
            patched = true;
            if (!Present) return;
            const BindingFlags S = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            MethodInfo pre = asm.GetType("BDNukes.Patch_NukeFX_CreateExplosion")?.GetMethod("Prefix", S);
            MethodInfo spawn = asm.GetType("BDNukes.NukeCinematic")?.GetMethod("Spawn", S);
            if (pre == null || spawn == null
                || !HarmonyBridge.Patch(pre, typeof(BdNukes).GetMethod(nameof(Before), S), typeof(BdNukes).GetMethod(nameof(After), S))
                || !HarmonyBridge.Patch(spawn, typeof(BdNukes).GetMethod(nameof(SpawnPrefix), S), null))
                Log.Warn("BDNukes: couldn't hook its explosions: FFW's antimatter and mushroom looks may be drawn twice in air.");
        }

        static bool skipCloud;

        /// <summary>Runs before BDNukes' own handling of a BDArmory nuke: decides who draws an FFW look.</summary>
        static void Before(Vector3 position, Part nukePart)
        {
            skipCloud = false;
            try
            {
                if (nukePart == null) return;
                var bomb = nukePart.FindModuleImplementing<ModuleFFWBomb>();
                string look = bomb != null ? bomb.look : null;
                if (string.IsNullOrEmpty(look) || look == "none") return;
                CelestialBody body = nukePart.vessel != null ? nukePart.vessel.mainBody : FlightGlobals.currentMainBody;
                if (!Drawing) return;
                if (InSpace(position, body))
                {
                    Vfxr.SetPartLook(nukePart, "none");      // BDNukes draws it; VFX Reconfigured stands back
                    Log.Info($"{nukePart.partInfo.title}: in space, drawn by BDNukes.");
                }
                else
                {
                    skipCloud = true;                         // VFX Reconfigured draws the look; BDNukes' cloud is skipped
                    Log.Info($"{nukePart.partInfo.title}: in air, look '{look}' drawn by VFX Reconfigured, BDNukes' cloud skipped.");
                }
            }
            catch (Exception e) { Log.Warn("BDNukes hook: " + e.Message); }
        }

        static void After() { skipCloud = false; }

        static bool SpawnPrefix(Vector3 worldPos, float yield)
        {
            if (!skipCloud) return true;
            skipCloud = false;
            ClearClouds(worldPos, yield);
            return false;
        }

        /// <summary>
        /// (2.1.2) BDNukes blows a hole in EVE's volumetric cloud decks from inside the cloud it spawns
        /// (NukeCinematic.Setup), which FFW skips for its looks in air; so FFW asks for the hole itself, sized as BDNukes
        /// sizes it (BDNukes 2.1.0: out to about the 1 psi ring and well past the cap, the front at the speed of sound,
        /// healing over 300 s x its yield time scale). BDNukes still checks its own "Blasts clear EVE clouds" setting and
        /// whether EVE's raymarched clouds are there.
        /// </summary>
        static void ClearClouds(Vector3 pos, float W)
        {
            if (cloudClear == null) return;
            try
            {
                CelestialBody body = FlightGlobals.currentMainBody;
                if (body == null || !body.atmosphere) return;
                object s = Settings();
                float size = Get(s, "sizeScale", 1f), heightScale = Get(s, "cloudHeightScale", 0.6f), c = Get(s, "speedOfSound", 420f);
                W = Mathf.Max(W, 1e-4f);
                float R = 70f * Mathf.Pow(W, 0.4f) * size;
                float H = 5800f * Mathf.Pow(W, 0.26f) * heightScale * size;
                float capRadius = Mathf.Max(1.6f * R, 0.28f * H, 0.45f * H * Mathf.Pow(W / 1000f, 0.15f));
                float clear = Mathf.Max(4f * Mathf.Max(3f * R, 0.45f * 650f * Mathf.Pow(W, 1f / 3f) * size), 2.2f * capRadius);
                float heal = 300f * Mathf.Max(1f, Mathf.Pow(W / 20f, 0.12f));
                cloudClear.Invoke(null, new object[] { body, pos, body.GetAltitude(pos), clear, c, heal });
                Log.Info($"BDNukes: asked it to clear EVE clouds out to {clear:0} m for FFW's look.");
            }
            catch (Exception e) { Log.Warn("BDNukes cloud clearing: " + (e.InnerException ?? e).Message); }
        }

        // ---- The superlaser's beam in air (3.8.0) ----

        /// <summary>Asks BDNukes to clear (and push back) EVE's clouds round a point out to <paramref name="radius"/> m,
        /// healing over <paramref name="healSeconds"/>.</summary>
        public static void ClearAt(CelestialBody body, Vector3 pos, float radius, float healSeconds)
        {
            if (!Present || cloudClear == null || body == null || !body.atmosphere) return;
            try
            {
                float c = Get(Settings(), "speedOfSound", 420f);
                cloudClear.Invoke(null, new object[] { body, pos, body.GetAltitude(pos), radius, c, healSeconds });
            }
            catch (Exception e) { if (!warnedClear) { warnedClear = true; Log.Warn("BDNukes cloud clearing: " + (e.InnerException ?? e).Message); } }
        }
        static bool warnedClear;

        // ---- The Stone Burner's radiation ----

        /// <summary>
        /// Hands BDNukes a burst's radiation without its cloud: the radiation belt and fronts and the alert, and fallout
        /// rising from the ground under <paramref name="pos"/> (a column that reached the ground) when in air.
        /// </summary>
        public static void Radiate(Vector3 pos, CelestialBody body, float kilotons)
        {
            if (!Present || body == null || kilotons <= 0) return;
            var args = new object[] { body, pos, kilotons, 0f };
            foreach (MethodInfo m in new[] { beltOn, waveOn, alertOn })
                if (m != null)
                    try { m.Invoke(null, args); }
                    catch (Exception e) { Log.Warn($"BDNukes {m.DeclaringType?.Name}: {(e.InnerException ?? e).Message}"); }
            if (!body.atmosphere || InSpace(pos, body)) return;
            try { Fallout(pos, body, kilotons); }
            catch (Exception e) { Log.Warn("BDNukes fallout skipped: " + (e.InnerException ?? e).Message); }
        }

        /// <summary>Fallout as BDNukes' own cloud would shed it for a surface burst of this yield (its formulas, 2.1.0).</summary>
        static void Fallout(Vector3 pos, CelestialBody body, float W)
        {
            object s = Settings();
            if (s == null || falloutSpawn == null || paramsT == null || windT == null) return;
            // (1.10.1) Its materials are made by NukeAssets.Init, which only its own cloud calls: without it the fallout
            // was drawn magenta. No Init, no fallout.
            if (assetsInit == null) { Log.Warn("BDNukes fallout skipped: NukeAssets.Init not found."); return; }
            assetsInit.Invoke(null, null);
            if (!Get(s, "falloutCloud", true) && !Get(s, "falloutRadiation", true)) return;
            double lat = body.GetLatitude(pos), lon = body.GetLongitude(pos);
            double ground = body.pqsController != null ? body.TerrainAltitude(lat, lon, true) : 0;
            bool water = body.ocean && ground < 0;
            if (water) ground = 0;
            float size = Get(s, "sizeScale", 1f);
            float R = 70f * Mathf.Pow(W, 0.4f) * size;
            float tauG = (2.5f + 2.2f * Mathf.Pow(W, 0.3f)) * Get(s, "glowTimeScale", 1f);
            float H = 5800f * Mathf.Pow(W, 0.26f) * Get(s, "cloudHeightScale", 0.6f) * size;
            float riseDelta = Mathf.Max(2f * R, H * 0.85f);
            float capRadius = Mathf.Max(1.6f * R, 0.28f * H, 0.45f * H * Mathf.Pow(W / 1000f, 0.15f));
            float yts = Mathf.Max(1f, Mathf.Pow(W / 20f, 0.12f));
            float riseTime = Get(s, "cloudRiseTime", 90f) * yts;
            float life = falloutLife != null ? (float)falloutLife.Invoke(null, new[] { s, (object)W }) : 600f;
            float shear = Get(s, "windShear", 2f);
            float heading = 0;
            object mgr = fxInstance?.GetValue(null, null);
            if (mgr != null && windHeading != null) heading = (float)windHeading.GetValue(mgr, null);
            object wind = Activator.CreateInstance(windT, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null,
                new object[] { heading, Get(s, "windSpeed", 8f), shear, UnityEngine.Random.Range(0, 100000), life + 60f }, null);
            object p = Activator.CreateInstance(paramsT, true);
            Color dust = new Color(0.24f, 0.21f, 0.18f), dark = new Color(0.14f, 0.12f, 0.11f);   // (2.2.2: dark, not pale tan)
            Set(p, "body", body); Set(p, "lat", lat); Set(p, "lon", lon); Set(p, "groundAlt", ground);
            Set(p, "W", W); Set(p, "R", R); Set(p, "hb", 0f); Set(p, "yieldTimeScale", yts);
            Set(p, "spawnTime", fxTime != null ? (double)fxTime.GetValue(null, null) : 0d); Set(p, "delay", 0f);
            Set(p, "wind", wind); Set(p, "particleScale", Get(s, "particleDensity", 1f));
            Set(p, "t0", 0.4f * tauG); Set(p, "tauRise", riseTime / 2.3f); Set(p, "riseTime", riseTime);
            Set(p, "srcTop", riseDelta); Set(p, "srcR0", R); Set(p, "srcR1", capRadius);
            Set(p, "falloutK", 1f); Set(p, "water", water);
            Set(p, "plumeCol", Color.Lerp(dust, dark, 0.35f)); Set(p, "plumeDark", dark); Set(p, "dustTint", dust);
            falloutSpawn.Invoke(null, new[] { p });
            Log.Info($"BDNukes fallout: {W:0} kt surface burst at {lat:0.000}, {lon:0.000}.");
        }
    }
}
