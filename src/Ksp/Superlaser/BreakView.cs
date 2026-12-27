using System;
using System.Collections.Generic;
using FarFutureWeaponry.Core;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// While a planet's being destroyed (struck, and for a while after it blows) it's shown as it's seen from afar, however near the
    /// camera comes: the strike, the cracks and the glow are drawn on that. KSP fades it out as the camera comes down, and its
    /// ground in over it, which hid them. Only right down by the ground is it the ground that's seen.
    /// </summary>
    internal static class BreakView
    {
        const double After = 120;       // s after it blows
        const int Scenery = 1 << 15;    // KSP's layer for the ground, and what's built on it
        static readonly List<Camera> off = new List<Camera>();
        static bool failed;
        /// <summary>The ground's hidden now, and the planet seen as from afar.</summary>
        internal static bool Hiding => off.Count > 0;

        // The body the camera's at, if it's being destroyed and the camera isn't down by its ground.
        static CelestialBody Now()
        {
            if (!HighLogic.LoadedSceneIsFlight || MapView.MapIsEnabled || ScaledCamera.Instance == null || ScaledCamera.Instance.cam == null || FlightCamera.fetch == null) return null;
            CelestialBody b = FlightGlobals.currentMainBody;
            if (b == null || b.scaledBody == null || !b.scaledBody.activeInHierarchy) return null;
            // (a gas giant has no ground to hide and is never faded; its strike is drawn on the ground's layer)
            if (b.pqsController == null) return null;
            bool on = PlanetKill.Ending(b);
            if (!on)
            {
                double now = Planetarium.GetUniversalTime(); string of = ChunkPiece.PlanetOf(b.bodyName);
                foreach (PlanetKill.Wreck w in PlanetKill.wrecks) on |= (w.Name == b.bodyName || w.Name == of) && now >= w.At && now - w.At < After;
            }
            if (!on) return null;
            double up = ((Vector3d)FlightCamera.fetch.transform.position - b.position).magnitude - Core.ChunkPlan.Size(b.bodyName, b.Radius);
            if (FlightCamera.fetch.mainCamera != null) up = ((Vector3d)FlightCamera.fetch.mainCamera.transform.position - b.position).magnitude - Core.ChunkPlan.Size(b.bodyName, b.Radius);
            // (nearer than this the camera that draws it from afar can't show it)
            double least = Math.Max(5000, 1.5 * ScaledCamera.Instance.cam.nearClipPlane * ScaledSpace.ScaleFactor);
            return up > least ? b : null;
        }

        /// <summary>After everything's moved, each frame.</summary>
        internal static void Tick()
        {
            if (failed) return;
            try
            {
                bool on = Now() != null;
                if (!on) { Restore(); return; }
                foreach (Camera c in FlightCamera.fetch.cameras)
                    if (c != null && (c.cullingMask & Scenery) != 0) { c.cullingMask &= ~Scenery; if (!off.Contains(c)) off.Add(c); }
            }
            catch (Exception e) { failed = true; Restore(); Log.Warn($"superlaser: showing a planet being destroyed from near by: {e}"); }
        }

        /// <summary>Just before what's far off is drawn: KSP has faded it by now.</summary>
        internal static void Show()
        {
            if (off.Count == 0) return;
            CelestialBody b = Now(); if (b == null) return;
            ScaledSpaceFader f = b.scaledBody.GetComponent<ScaledSpaceFader>();
            if (f == null || f.r == null) return;
            f.r.enabled = true;
            if (f.r.sharedMaterial != null) f.r.sharedMaterial.SetFloat(f.floatName, 1);
        }

        internal static void Restore()
        {
            foreach (Camera c in off) if (c != null) c.cullingMask |= Scenery;
            off.Clear();
        }
    }
}
