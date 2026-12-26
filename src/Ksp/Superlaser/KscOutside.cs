using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// The KSC once Kerbin's a fragment, besides its ground: its birds and wind quiet, and what's seen out of the VAB's and SPH's
    /// doors as it is out there. (Those stand in a scene of their own: a piece of KSC ground, KSP's "ksc_terrain", under a
    /// skybox. So the ground gets the fragment's look, the sky the stars.)
    /// </summary>
    internal static class KscOutside
    {
        // ---- What's heard at the KSC ----

        static readonly List<AudioSource> muted = new List<AudioSource>();

        /// <summary>Every frame at the KSC: its own day and night sounds, and only those (the buildings' and music are left be).</summary>
        internal static void Quiet(bool on)
        {
            if (!on && muted.Count == 0) return;
            MusicLogic m = MusicLogic.fetch;
            if (m == null) return;
            foreach (AudioSource a in new[] { m.audio1, m.audio2 })
            {
                if (a == null) continue;
                bool birds = on && a.clip != null && (a.clip == m.spaceCenterAmbienceDay || a.clip == m.spaceCenterAmbienceNight);
                if (birds && !a.mute) { a.mute = true; if (!muted.Contains(a)) muted.Add(a); }
                else if (!birds && muted.Remove(a)) a.mute = false;
            }
        }

        // ---- The stars ----

        static RenderTexture stars; static Quaternion starsTurn = Quaternion.identity;
        static float starsAt;

        /// <summary>Takes a picture of the stars all round, for the editor, which has none: at the KSC or in flight, now and then.</summary>
        internal static void TakeStars()
        {
            if (Time.realtimeSinceStartup < starsAt || FfwShaders.OutsideSky == null || GalaxyCubeControl.Instance == null) return;
            starsAt = Time.realtimeSinceStartup + (stars == null ? 2 : 60);
            const int Layer = 1 << 18;       // (the stars' own)
            Camera of = null;
            foreach (Camera c in Camera.allCameras) if (c.cullingMask == Layer) { of = c; break; }
            if (of == null) return;
            CelestialBody b = FlightGlobals.GetHomeBody();
            if (b == null || b.pqsController == null) return;
            var go = new GameObject("FFW stars camera");
            try
            {
                Camera cam = go.AddComponent<Camera>();
                cam.enabled = false; cam.cullingMask = Layer; cam.nearClipPlane = of.nearClipPlane; cam.farClipPlane = of.farClipPlane;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.allowHDR = false; cam.allowMSAA = false;
                go.transform.position = of.transform.position;
                if (stars == null) stars = new RenderTexture(1024, 1024, 0, RenderTextureFormat.ARGB32) { name = "FFW stars", dimension = UnityEngine.Rendering.TextureDimension.Cube, hideFlags = HideFlags.HideAndDontSave };
                if (!cam.RenderToCubemap(stars)) { UnityEngine.Object.Destroy(stars); stars = null; return; }
                starsTurn = Quaternion.FromToRotation(Vector3.up, b.pqsController.transform.TransformDirection((Vector3)KerbinChunk.KscDirection(b)));
            }
            finally { UnityEngine.Object.Destroy(go); }
        }

        // ---- Out of the VAB's and SPH's doors ----

        static Material sky; static float next; static GameObject done; static bool failed;
        static readonly List<Material> ours = new List<Material>();

        /// <summary>Every frame in the editor while Kerbin's a fragment.</summary>
        internal static void Editor()
        {
            if (failed || Time.realtimeSinceStartup < next) return;
            next = Time.realtimeSinceStartup + 0.25f;
            try
            {
                if (FfwShaders.OutsideSky != null && RenderSettings.skybox != sky | sky == null)
                {
                    if (sky == null) sky = new Material(FfwShaders.OutsideSky) { name = "FFW outside sky", hideFlags = HideFlags.HideAndDontSave };
                    sky.SetFloat("_HasStars", stars != null && stars.IsCreated() ? 1 : 0);
                    if (stars != null) sky.SetTexture("_Stars", stars);
                    sky.SetMatrix("_Turn", Matrix4x4.Rotate(starsTurn));
                    RenderSettings.skybox = sky;
                }
                RenderSettings.fog = false;
                GameObject root = GameObject.Find("SPHscenery") ?? GameObject.Find("VABscenery");
                if (root == null || root == done) return;
                done = root;
                Ground(root);
            }
            catch (Exception e) { failed = true; Log.Warn($"superlaser: the view out of the editor: {e}"); }
        }

        static void Ground(GameObject root)
        {
            foreach (Material m in ours) if (m != null) UnityEngine.Object.Destroy(m);
            ours.Clear();
            if (FfwShaders.ChunkGround == null || KerbinChunk.Field == null) return;
            var left = new StringBuilder(); int changed = 0;
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material[] mats = r.sharedMaterials; bool any = false, hide = mats.Length > 0;
                bool land = r.name.IndexOf("ksc_terrain", StringComparison.OrdinalIgnoreCase) >= 0;
                for (int i = 0; i < mats.Length; i++)
                {
                    int kind = BaseGround.Kind(mats[i]);
                    hide &= kind == BaseGround.Plants;
                    // (that one's ground, whatever its shader: with a mask, its roads stay)
                    if (kind == 0 && land && mats[i] != null) kind = mats[i].HasProperty("_BlendMaskTexture") ? 1 : 0;
                    if (kind == 0) { BaseGround.Ash(mats[i]); if (left.Length < 3000) left.Append(r.name).Append(": ").Append(mats[i] != null ? $"{mats[i].name} [{mats[i].shader.name}]" : "none").Append("; "); continue; }
                    Material m = BaseGround.New(mats[i], kind != 1, BaseGround.Laid(r), KerbinChunk.DressFace);
                    Frame(m); ours.Add(m); mats[i] = m; any = true;
                }
                if (hide) r.enabled = false;
                else if (any) { r.sharedMaterials = mats; changed++; }
            }
            Log.Info($"superlaser: outside the {root.name.Substring(0, 3)}, {changed} parts of the ground are the fragment's; left as they are: {left}");
        }

        // As if the editor stood at the KSC: up is up, and it's as far from Kerbin's old centre.
        static void Frame(Material m)
        {
            Vector3 up = (Vector3)KerbinChunk.KscDirection(FlightGlobals.GetHomeBody());
            Quaternion turn = Quaternion.FromToRotation(Vector3.up, up);
            m.SetMatrix("_ToPlanet", KerbinChunk.FromOldCentre(KerbinChunk.Field) * Matrix4x4.TRS(up * (float)KerbinChunk.Field.Base, turn, Vector3.one));
            m.SetMatrix("_FineTurn", Matrix4x4.Rotate(turn));
            m.SetVector("_FineAt", new Vector4(4096, 4096, 4096, 0));
        }

        /// <summary>Kerbin's whole again.</summary>
        internal static void Restore() { Quiet(false); done = null; failed = false; }
    }
}
