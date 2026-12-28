using System;
using System.Reflection;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// BDArmory's targeting camera in colour (colorCamera = true: the Optical Tracking Camera and the Orbital
    /// Reconnaissance Camera; none of BDArmory's own parts use it). Its image effect (TGPCameraEffects.OnRenderImage) greys
    /// the picture, and in colour does nothing at all, not even hand the picture on, which Unity requires: the view can stay
    /// black. This hands it on.
    /// </summary>
    internal static class ColourCamera
    {
        const BindingFlags I = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static FieldInfo colour, night;
        static bool patched;

        public static void Patch()
        {
            if (patched) return;
            patched = true;
            Type effects = Bda.FindType("BDArmory.Targeting.TGPCameraEffects"), cam = Bda.FindType("BDArmory.Targeting.TargetingCamera");
            colour = cam?.GetField("color", I);
            night = cam?.GetField("nvMode", I);
            instance = cam?.GetField("Instance", BindingFlags.Static | BindingFlags.Public);
            if (effects == null || colour == null || night == null || instance == null)
            {
                Log.Warn("BDArmory's targeting camera has changed: the colour cameras' view may be black.");
                return;
            }
            HarmonyBridge.Prefix(effects.GetMethod("OnRenderImage", I), typeof(ColourCamera).GetMethod(nameof(Before), BindingFlags.Static | BindingFlags.NonPublic));
        }

        static FieldInfo instance;

        /// <summary>In colour and not in night vision: copy the picture across. Otherwise BDArmory's own effect does it.</summary>
        static bool Before(RenderTexture source, RenderTexture destination)
        {
            object cam = instance.GetValue(null);
            if (cam == null || !(bool)colour.GetValue(cam) || (bool)night.GetValue(cam)) return true;
            Graphics.Blit(source, destination);
            return false;
        }
    }
}
