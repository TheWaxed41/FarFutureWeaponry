using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// The Optical Tracking Camera's target, marked red in BDArmory's targeting camera view: the TargetHighlight shader
    /// over every part of the target (an <see cref="OverlaySet"/>), shown only to the targeting camera's own cameras
    /// ("TGP Near Camera", "TGP Far Camera": the overlays are switched on just before they cull, and off before any
    /// other camera does), so the main view never shows it. One target at a time (the active craft's camera's).
    /// Without the shader bundle, no highlight.
    /// </summary>
    internal static class CameraHighlight
    {
        static readonly OverlaySet set = new OverlaySet();
        static Vessel target;
        static float lastWanted = -10;
        static bool hooked;
        static readonly Color Red = new Color(1, 0.08f, 0.06f, 0.3f);
        static readonly int ColorId = Shader.PropertyToID("_Color");

        /// <summary>Mark this vessel (null: none). Called every frame by the camera that wants it; it lapses a moment
        /// after the calls stop.</summary>
        public static void Mark(Vessel v)
        {
            FfwShaders.Load();
            if (FfwShaders.Highlight == null) return;
            if (!hooked) { Camera.onPreCull += PreCull; hooked = true; }
            lastWanted = Time.time;
            if (v != target) { set.Clear(); target = v; }
            if (target == null) return;
            set.Sync(target, FfwShaders.Highlight, "FFW target highlight", true);
            foreach (PartOverlay o in set.Overlays) { o.Block.SetColor(ColorId, Red); o.Apply(); }
        }

        static void PreCull(Camera cam)
        {
            if (target == null && set.Count == 0) return;
            if (Time.time - lastWanted > 0.5f || target == null || !target.loaded) { set.Clear(); target = null; return; }
            bool tgp = cam != null && cam.name != null && cam.name.StartsWith("TGP ");
            foreach (PartOverlay o in set.Overlays) if (o != null && !o.Destroyed) o.SetVisible(tgp);
        }
    }
}
