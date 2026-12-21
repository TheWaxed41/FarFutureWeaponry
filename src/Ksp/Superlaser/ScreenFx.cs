using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarFutureWeaponry
{
    /// <summary>
    /// The superlaser's screen effects:
    ///  - <see cref="Rumble"/>: the view shakes while a beam fires with too few flux dampeners, harder the more are
    ///    missing. It adds a small rotation to the flight cameras' view matrices just before they render and takes it off
    ///    straight after, so KSP's camera, the ship and physics are never moved (the way VFX Reconfigured shakes them).
    ///  - <see cref="Impact"/>: impact frames as the main beam fires: for a few frames everything but the ship and the beam
    ///    is white and they are black, with one frame the other way round in the middle. An overlay camera draws over the
    ///    flight cameras (under KSP's UI): a white clear, then the ship's and beam's renderers in black.
    /// </summary>
    public class ScreenFx : MonoBehaviour
    {
        public const float MaxShakeDeg = 1.6f;      // the view's shake with no dampeners at all short... (all of them missing)

        static ScreenFx instance;
        static ScreenFx Get()
        {
            if (instance != null) return instance;
            if (!HighLogic.LoadedSceneIsFlight) return null;
            instance = new GameObject("FFW superlaser screen effects").AddComponent<ScreenFx>();
            return instance;
        }

        // ---- Shake ----

        float shakeLevel, shakeWant, shakeUntil, shakeTime, wantAt = -1;
        readonly List<Camera> shaken = new List<Camera>();
        Quaternion current = Quaternion.identity; int shakeFrame = -1; bool shaking;

        /// <summary>Shake the view (0-1: how short of dampeners) for this moment: call it every physics step it lasts.
        /// Only for the ship the camera is on.</summary>
        public static void Rumble(Vessel v, float level)
        {
            if (v == null || !v.isActiveVessel || level <= 0) return;
            ScreenFx s = Get(); if (s == null) return;
            // (the hardest of the ship's generators this step)
            s.shakeWant = s.wantAt == Time.fixedTime ? Mathf.Max(s.shakeWant, Mathf.Clamp01(level)) : Mathf.Clamp01(level);
            s.wantAt = Time.fixedTime;
            s.shakeUntil = Time.time + 0.15f;
        }

        void OnEnable() { Camera.onPreCull += Before; Camera.onPostRender += After; }
        void OnDisable()
        {
            Camera.onPreCull -= Before; Camera.onPostRender -= After;
            foreach (Camera c in shaken) if (c != null) c.ResetWorldToCameraMatrix();
            shaken.Clear();
        }

        Quaternion Compute()
        {
            shakeLevel = Mathf.MoveTowards(shakeLevel, Time.time < shakeUntil ? shakeWant : 0, Time.deltaTime * 4);
            if (shakeLevel <= 0) return Quaternion.identity;
            shakeTime += Time.deltaTime;
            float e = shakeLevel * MaxShakeDeg, u = shakeTime;
            // a rumble of a few unrelated sines per axis (no repeating pattern), mostly pitch and yaw
            float pitch = e * (0.6f * Mathf.Sin(u * 67.3f) + 0.4f * Mathf.Sin(u * 109.7f + 1.3f));
            float yaw = e * (0.6f * Mathf.Sin(u * 79.9f + 0.4f) + 0.4f * Mathf.Sin(u * 127.1f + 2.2f));
            float roll = e * 0.3f * Mathf.Sin(u * 93.1f + 0.9f);
            return Quaternion.Euler(pitch, yaw, roll);
        }

        static bool Shakes(Camera c)
        {
            if (c == null || c.orthographic || c.targetTexture != null) return false;
            if (FlightCamera.fetch != null && c == FlightCamera.fetch.mainCamera) return true;
            string n = c.name;
            return n == "Camera 00" || n == "Camera 01" || n == "Camera ScaledSpace" || n == "GalaxyCamera" || n == "FFW impact frame";
        }

        void Before(Camera c)
        {
            if (c != null && c == overlay) Follow();
            if (Time.timeScale <= 0 || !Shakes(c)) return;
            if (Time.frameCount != shakeFrame) { shakeFrame = Time.frameCount; current = Compute(); shaking = Quaternion.Angle(current, Quaternion.identity) > 0.001f; }
            if (!shaking) return;
            c.worldToCameraMatrix = Matrix4x4.Rotate(current) * c.worldToCameraMatrix;
            shaken.Add(c);
        }

        void After(Camera c)
        {
            int i = shaken.IndexOf(c); if (i < 0) return;
            shaken.RemoveAt(i); c.ResetWorldToCameraMatrix();
        }

        // ---- Impact frames ----

        // the frames, in order: true = black on white, false = white on black
        static readonly bool[] Pattern = { true, true, false, true, true };
        Camera overlay;
        CommandBuffer cmd;
        Material black, white;
        int step = -1, lastFrame = -1;
        readonly List<Renderer> shapes = new List<Renderer>();
        Vessel ship;
        Func<IEnumerable<Renderer>> beam;

        /// <summary>Play the impact frames: the ship (its parts) and the renderers <paramref name="beamRenderers"/> gives
        /// (the beam: asked again each frame, as its lines may be made after this) black on white.</summary>
        public static void Impact(Vessel v, Func<IEnumerable<Renderer>> beamRenderers)
        {
            if (v == null || !v.isActiveVessel) return;
            ScreenFx s = Get(); if (s == null) return;
            s.ship = v; s.beam = beamRenderers;
            s.step = 0; s.lastFrame = -1;
        }

        void Collect()
        {
            shapes.Clear();
            if (ship != null)
                foreach (Part p in ship.parts)
                    if (p != null)
                        foreach (Renderer r in p.GetComponentsInChildren<Renderer>())
                            if (r.enabled && r.gameObject.activeInHierarchy && !(r is ParticleSystemRenderer)) shapes.Add(r);
            if (beam != null)
                try { foreach (Renderer r in beam()) if (r != null && r.enabled && r.gameObject.activeInHierarchy) shapes.Add(r); }
                catch (Exception e) { Log.Warn("superlaser impact frames: " + e.Message); beam = null; }
        }

        void Show()
        {
            Camera main = FlightCamera.fetch != null ? FlightCamera.fetch.mainCamera : Camera.main;
            if (main == null) { step = -1; return; }
            if (overlay == null)
            {
                Shader unlit = Shader.Find("KSP/Unlit") ?? Shader.Find("Unlit/Color");
                black = new Material(unlit) { color = Color.black }; black.SetColor("_Color", Color.black);
                white = new Material(unlit) { color = Color.white }; white.SetColor("_Color", Color.white);
                var go = new GameObject("FFW impact frame");
                overlay = go.AddComponent<Camera>();
                overlay.clearFlags = CameraClearFlags.SolidColor;
                overlay.cullingMask = 0;               // (it draws nothing of its own: only its command buffer)
                overlay.allowHDR = false; overlay.allowMSAA = false; overlay.useOcclusionCulling = false;
                cmd = new CommandBuffer { name = "FFW impact frame" };
                overlay.AddCommandBuffer(CameraEvent.AfterForwardAlpha, cmd);
            }
            Follow();
            Collect();
            bool dark = Pattern[Mathf.Clamp(step, 0, Pattern.Length - 1)];
            overlay.backgroundColor = dark ? Color.white : Color.black;
            cmd.Clear();
            Material m = dark ? black : white;
            foreach (Renderer r in shapes)
            {
                if (r == null || !r.enabled) continue;
                int n = r is LineRenderer || r is TrailRenderer ? 1 : Mathf.Max(1, r.sharedMaterials.Length);
                for (int i = 0; i < n; i++) cmd.DrawRenderer(r, m, i);
            }
            overlay.enabled = true;
        }

        // (the overlay sees just what the main flight camera sees: set as it renders, after KSP has moved the camera)
        void Follow()
        {
            Camera main = FlightCamera.fetch != null ? FlightCamera.fetch.mainCamera : Camera.main;
            if (main == null || overlay == null) return;
            overlay.transform.SetPositionAndRotation(main.transform.position, main.transform.rotation);
            overlay.fieldOfView = main.fieldOfView; overlay.aspect = main.aspect;
            overlay.nearClipPlane = main.nearClipPlane; overlay.farClipPlane = Mathf.Max(main.farClipPlane, 1e6f);
            float d = main.depth;
            foreach (Camera c in Camera.allCameras) if (c != overlay && (c.name == "Camera 00" || c.name == "Camera 01")) d = Mathf.Max(d, c.depth);
            overlay.depth = d + 0.1f;              // over the flight cameras, under the UI
        }

        void LateUpdate()
        {
            if (step < 0) { if (overlay != null && overlay.enabled) overlay.enabled = false; return; }
            if (Time.frameCount == lastFrame) return;
            if (lastFrame >= 0) step++;
            lastFrame = Time.frameCount;
            if (step >= Pattern.Length) { step = -1; overlay.enabled = false; return; }
            Show();
        }

        void OnDestroy()
        {
            if (overlay != null) Destroy(overlay.gameObject);
            cmd?.Release();
            if (black != null) Destroy(black);
            if (white != null) Destroy(white);
            if (instance == this) instance = null;
        }

        void Awake() { GameEvents.onGameSceneLoadRequested.Add(OnScene); }
        void OnScene(GameScenes s) { GameEvents.onGameSceneLoadRequested.Remove(OnScene); Destroy(gameObject); }
    }
}
