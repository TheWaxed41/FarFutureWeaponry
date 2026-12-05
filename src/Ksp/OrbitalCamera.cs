using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// The Orbital Camera: a BDArmory targeting camera (ModuleTargetingCamera on the same part, with a long
    /// maxRayDistance and deep zoomFOVs) made for looking at the ground from orbit. This module adds what BDArmory's
    /// camera can't do by itself (Harmony patches, only for cameras on parts with this module):
    ///  - Ground far away: BDArmory finds what it looks at with a raycast, and terrain only has colliders near the active
    ///    craft, so from orbit it saw "nothing" (or, over an ocean world, the sea-level sphere) and couldn't hold a GPS
    ///    lock. When its raycast misses, the view ray is marched against the terrain's own heights (PQS) out to the
    ///    camera's maxRayDistance, and that point is what it sees and locks.
    ///  - A sharper picture: while its view is the one open, BDArmory's shared camera image is rendered at
    ///    <see cref="resolutionScale"/> times BDArmory's camera resolution setting (at most <see cref="maxResolution"/>),
    ///    with antialiasing; any other targeting camera opened afterwards gets the normal size back.
    /// </summary>
    public class ModuleFFWOrbitalCamera : PartModule
    {
        [KSPField] public float resolutionScale = 2;
        [KSPField] public int maxResolution = 2048;
        [KSPField] public int antiAliasing = 4;

        static readonly Dictionary<PartModule, ModuleFFWOrbitalCamera> cameras = new Dictionary<PartModule, ModuleFFWOrbitalCamera>();
        PartModule tgp;

        public override void OnStart(StartState state)
        {
            if (!HighLogic.LoadedSceneIsFlight) return;
            Bda.Init();
            tgp = Bda.FindTargetingCamera(part);
            if (tgp == null) { Log.Warn($"{part.partInfo?.title}: ModuleFFWOrbitalCamera needs a ModuleTargetingCamera on the part."); return; }
            cameras[tgp] = this;
            Patch();
        }

        void OnDestroy() { if (tgp != null) cameras.Remove(tgp); }

        public override string GetInfo() =>
            "<b>Orbital optics:</b> sees and locks the ground from orbit (no colliders needed), " +
            $"and renders its camera view at {resolutionScale:0.#}x BDArmory's camera resolution (up to {maxResolution}), antialiased.";

        // ---- Patches ----

        static bool patched;
        static FieldInfo fGroundStabilized, fGroundTarget, fTargetPoint, fSurface, fGimbalLimit, fSlewing, fCamParent, fMaxRay, fLockedVessel, fCamsArray;
        static PropertyInfo pGtp;

        static void Patch()
        {
            if (patched) return;
            patched = true;
            Type tgp = Bda.FindType("BDArmory.Targeting.ModuleTargetingCamera");
            Type tc = Bda.FindType("BDArmory.Targeting.TargetingCamera");
            if (tgp == null || tc == null) { Log.Warn("Orbital Camera: BDArmory's targeting camera types not found."); return; }
            const BindingFlags I = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            fGroundStabilized = tgp.GetField("groundStabilized", I);
            fGroundTarget = tgp.GetField("groundTargetPosition", I);
            fTargetPoint = tgp.GetField("targetPointPosition", I);
            fSurface = tgp.GetField("surfaceDetected", I);
            fGimbalLimit = tgp.GetField("gimbalLimitReached", I);
            fSlewing = tgp.GetField("slewingToPosition", I);
            fCamParent = tgp.GetField("cameraParentTransform", I);
            fMaxRay = tgp.GetField("maxRayDistance", I);
            fLockedVessel = tgp.GetField("lockedVessel", I);
            pGtp = tgp.GetProperty("bodyRelativeGTP", I);
            fCamsArray = tc.GetField("cameras", I);
            const BindingFlags S = BindingFlags.Static | BindingFlags.NonPublic;
            bool ok = HarmonyBridge.Patch(tgp.GetMethod("GetHitPoint", I), typeof(ModuleFFWOrbitalCamera).GetMethod(nameof(HitPointPrefix), S),
                                          typeof(ModuleFFWOrbitalCamera).GetMethod(nameof(HitPointPostfix), S));
            ok &= HarmonyBridge.Patch(tgp.GetMethod("GroundStabilize", I), null, typeof(ModuleFFWOrbitalCamera).GetMethod(nameof(StabilizePostfix), S));
            if (!ok) Log.Warn("Orbital Camera: couldn't patch BDArmory's targeting camera: it can't see the ground beyond the terrain colliders.");
            if (!HarmonyBridge.Patch(tc.GetMethod("EnableCamera", I, null, new[] { typeof(Transform) }, null), null,
                                     typeof(ModuleFFWOrbitalCamera).GetMethod(nameof(EnablePostfix), S)))
                Log.Warn("Orbital Camera: couldn't patch BDArmory's TargetingCamera.EnableCamera: its view stays at the normal resolution.");
        }

        static bool Mine(PartModule tgp) => tgp != null && cameras.ContainsKey(tgp);

        static void HitPointPrefix(PartModule __instance, out bool __state) =>
            __state = Mine(__instance) && fGroundStabilized != null && (bool)fGroundStabilized.GetValue(__instance);

        /// <summary>BDArmory's ray found nothing: march it over the terrain instead.</summary>
        static void HitPointPostfix(PartModule __instance, bool __state)
        {
            try
            {
                if (!Mine(__instance) || (bool)fSurface.GetValue(__instance) || __instance.vessel == null || __instance.vessel.packed) return;
                Transform cam = fCamParent.GetValue(__instance) as Transform;
                if (cam == null || RayHitsCollider(__instance, cam)) return;     // (it hit its own craft, a missile or smoke: BDArmory's call)
                if (!TerrainHit(__instance.vessel.mainBody, cam.position, cam.forward, (float)fMaxRay.GetValue(__instance), out Vector3 at)) return;
                fTargetPoint.SetValue(__instance, at);
                fSurface.SetValue(__instance, true);
                bool gimbalLimit = (bool)fGimbalLimit.GetValue(__instance);
                if (__state && !gimbalLimit)
                {
                    fGroundStabilized.SetValue(__instance, true);       // (BDArmory dropped the lock when its ray missed)
                    if (fLockedVessel.GetValue(__instance) == null)
                    {
                        fGroundTarget.SetValue(__instance, at);
                        SetGtp(__instance, at);
                    }
                }
            }
            catch (Exception e) { Bda.WarnOnce("orbitalcam-hit", "Orbital Camera: " + e.Message); }
        }

        /// <summary>A GPS lock asked for (BDArmory's GroundStabilize): if its ray found no ground (or only the sea-level
        /// sphere, over terrain that has none), lock the terrain point the view ray meets.</summary>
        static void StabilizePostfix(PartModule __instance)
        {
            try
            {
                if (!Mine(__instance) || __instance.vessel == null || __instance.vessel.packed) return;
                Transform cam = fCamParent.GetValue(__instance) as Transform;
                if (cam == null || RayHitsCollider(__instance, cam)) return;
                if (!TerrainHit(__instance.vessel.mainBody, cam.position, cam.forward, (float)fMaxRay.GetValue(__instance), out Vector3 at)) return;
                fGroundStabilized.SetValue(__instance, true);
                fGroundTarget.SetValue(__instance, at);
                fLockedVessel.SetValue(__instance, null);
                SetGtp(__instance, at);
            }
            catch (Exception e) { Bda.WarnOnce("orbitalcam-lock", "Orbital Camera: " + e.Message); }
        }

        static void SetGtp(PartModule tgp, Vector3 at)
        {
            CelestialBody body = tgp.vessel.mainBody;
            pGtp?.SetValue(tgp, new Vector3((float)body.GetLatitude(at), (float)body.GetLongitude(at), (float)body.GetAltitude(at)));
        }

        const int RayMask = (1 << 0) | (1 << 15) | (1 << 17) | (1 << 19) | (1 << 23) | (1 << 26);   // (BDArmory's own camera ray's layers)

        static bool RayHitsCollider(PartModule tgp, Transform cam) =>
            Physics.Raycast(new Ray(cam.position, cam.forward), (float)fMaxRay.GetValue(tgp), RayMask, QueryTriggerInteraction.Ignore);

        /// <summary>Where a ray first meets the terrain (PQS heights; the sea surface on a world with an ocean), within
        /// <paramref name="range"/> m. Steps scale with the height above the ground, then bisection.</summary>
        public static bool TerrainHit(CelestialBody body, Vector3 from, Vector3 dir, float range, out Vector3 at)
        {
            at = from;
            if (body == null || body.pqsController == null) return false;
            double Above(Vector3 p)
            {
                body.GetLatLonAlt(p, out double lat, out double lon, out double alt);
                double g = body.TerrainAltitude(lat, lon, true);
                if (body.ocean && g < 0) g = 0;
                return alt - g;
            }
            // (quick out: the ray misses a sphere through the highest peaks)
            Vector3 c = body.position - from;
            float along = Vector3.Dot(c, dir);
            double top = body.Radius + body.pqsController.mapMaxHeight + 100;
            if ((c - dir * along).sqrMagnitude > top * top) return false;
            float d = 0, prev = 0;
            double h = Above(from);
            if (h <= 0) return false;
            for (int i = 0; i < 600 && d < range; i++)
            {
                prev = d;
                d = Mathf.Min(range, d + Mathf.Max(5, (float)h * 0.5f));
                h = Above(from + dir * d);
                if (h > 0) continue;
                float lo = prev, hi = d;
                for (int k = 0; k < 24 && hi - lo > 0.5f; k++)
                {
                    float mid = (lo + hi) * 0.5f;
                    if (Above(from + dir * mid) > 0) lo = mid; else hi = mid;
                }
                at = from + dir * hi;
                return true;
            }
            return false;
        }

        // ---- Resolution ----

        static int normalRes = -1;

        /// <summary>BDArmory's camera resolution setting (its TARGET_CAM_RESOLUTION), else the size it first made.</summary>
        static int NormalRes(RenderTexture rt)
        {
            var f = Bda.FindType("BDArmory.Settings.BDArmorySettings")?.GetField("TARGET_CAM_RESOLUTION", BindingFlags.Static | BindingFlags.Public);
            if (f?.GetValue(null) is float r && r >= 64) return Mathf.RoundToInt(r);
            if (normalRes < 0) normalRes = rt.width;
            return normalRes;
        }

        /// <summary>BDArmory's camera switched on (for some targeting camera): size its image for that camera.</summary>
        static void EnablePostfix(object __instance, Transform parentTransform)
        {
            try
            {
                ModuleFFWOrbitalCamera mine = null;
                foreach (var kv in cameras)
                    if (kv.Key != null && parentTransform != null && parentTransform.IsChildOf(kv.Key.part.transform)) { mine = kv.Value; break; }
                FieldInfo rtField = __instance.GetType().GetField("targetCamRenderTexture");
                RenderTexture rt = rtField?.GetValue(__instance) as RenderTexture;
                if (rt == null) return;
                int normal = NormalRes(rt);
                int want = mine != null ? Mathf.Max(normal, Mathf.Min(mine.maxResolution, Mathf.RoundToInt(normal * mine.resolutionScale))) : normal;
                int aa = mine != null ? Mathf.Clamp(Mathf.ClosestPowerOfTwo(mine.antiAliasing), 1, 8) : 1;
                if (rt.width == want && rt.antiAliasing == aa) return;
                var fresh = new RenderTexture(want, want, rt.depth, rt.format) { antiAliasing = aa };
                fresh.Create();
                if (fCamsArray?.GetValue(__instance) is Camera[] cams)
                    foreach (Camera c in cams) if (c != null) c.targetTexture = fresh;
                rtField.SetValue(__instance, fresh);
                rt.Release();
                UnityEngine.Object.Destroy(rt);
                Log.Info($"Targeting camera image now {want}x{want}{(aa > 1 ? $", {aa}x antialiasing" : "")}{(mine != null ? " (Orbital Camera)" : "")}.");
            }
            catch (Exception e) { Bda.WarnOnce("orbitalcam-res", "Orbital Camera: couldn't resize the camera image: " + e.Message); }
        }
    }
}
