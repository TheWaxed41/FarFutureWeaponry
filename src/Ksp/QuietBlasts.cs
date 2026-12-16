using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// Explosions FFW draws itself (VFX Reconfigured's "none" look): the gravity well's closing pulse and the trigger charges
    /// of the Blue Rinse, gravity and tachyon bombs. BDArmory still sets them off (they do its damage), but nothing of its
    /// picture of them is wanted.
    ///
    /// Each has its own model path, naming EMP (FX/Hits/gravityPulseEMP, FX/Hits/triggerEMP): Ishiaki's Volumetric
    /// Explosions leaves an explosion from a pool whose path names EMP to BDArmory (as its EMPs' blue flashes), so it does
    /// not draw a fireball of its own over FFW's effect. With VFX Reconfigured installed (it draws FFW's effects), this
    /// hides BDArmory's renderers and lights of them, before each frame is drawn; without it, BDArmory's own explosion
    /// shows, as before. BDArmory's damage and sound are untouched.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class QuietBlasts : MonoBehaviour
    {
        public const string GravityPulse = "FarFutureWeaponry/FX/Hits/gravityPulseEMP";
        public const string Trigger = "FarFutureWeaponry/FX/Hits/triggerEMP";
        public const string Plasma = "FarFutureWeaponry/FX/Hits/plasmaBlastEMP";
        static readonly string[] Paths = { GravityPulse, Trigger };
        // Always hidden, with or without VFX Reconfigured (1.6.0): the Plasma Cannon's blast is smokeless, FFW's flashes only.
        static readonly string[] Always = { Plasma };
        bool vfxr;

        readonly List<Renderer> renderers = new List<Renderer>();
        readonly List<Light> lights = new List<Light>();
        int lastFrame = -1, hidden;

        void Start()
        {
            Bda.Init();
            Vfxr.Init();
            vfxr = Vfxr.Present;
            if (!Bda.ExplosionsReadable) { enabled = false; return; }
            Camera.onPreCull += BeforeDrawing;
        }

        void OnDestroy()
        {
            Camera.onPreCull -= BeforeDrawing;
            if (hidden > 0) Log.Info($"BDArmory's picture hidden: {hidden} renderer(s) of explosions FFW draws itself.");
        }

        void BeforeDrawing(Camera cam)
        {
            if (Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            int count = (vfxr ? Paths.Length : 0) + Always.Length;
            for (int p = 0; p < count; p++)
            {
                IList pool = Bda.ExplosionPool(p < Always.Length ? Always[p] : Paths[p - Always.Length]);
                if (pool == null) continue;
                for (int i = 0; i < pool.Count; i++)
                {
                    var go = pool[i] as GameObject;
                    if (go == null || !go.activeInHierarchy) continue;
                    go.GetComponentsInChildren(true, renderers);
                    for (int k = 0; k < renderers.Count; k++)
                        if (renderers[k] != null && renderers[k].enabled) { renderers[k].enabled = false; hidden++; }
                    go.GetComponentsInChildren(true, lights);
                    for (int k = 0; k < lights.Count; k++)
                        if (lights[k] != null) lights[k].enabled = false;
                }
            }
        }
    }
}
