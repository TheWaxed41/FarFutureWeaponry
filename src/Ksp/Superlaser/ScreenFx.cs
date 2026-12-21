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
    ///    flight cameras (under KSP's UI): a white clear, manga focus lines, jagged shockwave rings and streaks along the
    ///    beam, then the ship's and beam's renderers, all in black.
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
            if (c == null) return;
            bool ov = overlay != null && c == overlay;
            if (ov) Follow();
            if (Time.timeScale > 0 && Shakes(c))
            {
                if (Time.frameCount != shakeFrame) { shakeFrame = Time.frameCount; current = Compute(); shaking = Quaternion.Angle(current, Quaternion.identity) > 0.001f; }
                if (shaking) { c.worldToCameraMatrix = Matrix4x4.Rotate(current) * c.worldToCameraMatrix; shaken.Add(c); }
            }
            if (ov && step >= 0) Build(c);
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
        Vector3 root, rootDir;      // where the beam fires from, and which way (world): the art centres on it
        Mesh art;
        readonly List<Vector3> artV = new List<Vector3>(); readonly List<int> artT = new List<int>();

        /// <summary>Play the impact frames: the ship (its parts) and the renderers <paramref name="beamRenderers"/> gives
        /// (the beam: asked again each frame, as its lines may be made after this) black on white.</summary>
        public static void Impact(Vessel v, Func<IEnumerable<Renderer>> beamRenderers, Vector3 from, Vector3 dir)
        {
            if (v == null || !v.isActiveVessel) return;
            ScreenFx s = Get(); if (s == null) return;
            s.ship = v; s.beam = beamRenderers; s.root = from; s.rootDir = dir.normalized;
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
            overlay.backgroundColor = Pattern[Mathf.Clamp(step, 0, Pattern.Length - 1)] ? Color.white : Color.black;
            overlay.enabled = true;
        }

        // The frame's drawing, built as the overlay renders (after the camera and its shake are set): the manga art in
        // screen space first, then the ship and beams over it, all in the one ink.
        void Build(Camera c)
        {
            bool dark = Pattern[Mathf.Clamp(step, 0, Pattern.Length - 1)];
            Material m = dark ? black : white;
            cmd.Clear();
            Art(c);
            cmd.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(0, c.pixelWidth, 0, c.pixelHeight, -1, 1));
            cmd.DrawMesh(art, Matrix4x4.identity, m);
            cmd.ClearRenderTarget(true, false, Color.clear);
            cmd.SetViewProjectionMatrices(c.worldToCameraMatrix, c.projectionMatrix);
            foreach (Renderer r in shapes)
            {
                if (r == null || !r.enabled) continue;
                int n = r is LineRenderer || r is TrailRenderer ? 1 : Mathf.Max(1, r.sharedMaterials.Length);
                for (int i = 0; i < n; i++) cmd.DrawRenderer(r, m, i);
            }
        }

        // The manga art round where the beam fires, new each frame (it jitters, as drawn frames do):
        //  - focus lines: spikes from the screen's edges in towards it, thin and thick, with gaps;
        //  - two jagged shockwave rings round it, bigger each frame;
        //  - streaks alongside the beam, out from it.
        void Art(Camera c)
        {
            if (art == null) art = new Mesh { name = "FFW impact art" };
            artV.Clear(); artT.Clear();
            float w = c.pixelWidth, h = c.pixelHeight, diag = Mathf.Sqrt(w * w + h * h);
            var rnd = new System.Random(step * 7919 + Time.frameCount);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            Vector3 sp = c.WorldToScreenPoint(root);
            Vector2 p = sp.z > 0 ? new Vector2(sp.x, sp.y) : new Vector2(w / 2, h / 2);
            Vector3 sq = c.WorldToScreenPoint(root + rootDir * 200);
            Vector2 d = sq.z > 0 && sp.z > 0 ? new Vector2(sq.x - sp.x, sq.y - sp.y) : Vector2.up;
            d = d.sqrMagnitude > 1 ? d.normalized : Vector2.up;
            Vector2 side = new Vector2(-d.y, d.x);
            // focus lines
            int spikes = 90;
            for (int i = 0; i < spikes; i++)
            {
                if (rnd.NextDouble() < 0.18) continue;
                float a = (i + R(-0.4f, 0.4f)) * Mathf.PI * 2 / spikes;
                Vector2 u = new Vector2(Mathf.Cos(a), Mathf.Sin(a)), n = new Vector2(-u.y, u.x);
                float inner = diag * R(0.16f, 0.34f), outer = diag * 1.3f, width = rnd.NextDouble() < 0.2 ? R(18, 40) : R(3, 12);
                Tri(p + u * inner, p + u * outer + n * width, p + u * outer - n * width);
            }
            // jagged shockwave rings
            for (int ring = 0; ring < 2; ring++)
            {
                float r0 = diag * (0.05f + 0.035f * step + 0.05f * ring), band = diag * (0.006f + 0.004f * ring);
                int teeth = 30 + 8 * ring;
                Vector2 prevIn = default, prevOut = default, firstIn = default, firstOut = default;
                for (int i = 0; i <= teeth; i++)
                {
                    Vector2 inP, outP;
                    if (i < teeth)
                    {
                        float a = i * Mathf.PI * 2 / teeth, jag = (i % 2 == 0 ? 1.12f : 0.9f) * R(0.94f, 1.06f);
                        Vector2 u = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        inP = p + u * (r0 * jag); outP = p + u * (r0 * jag + band * R(0.6f, 1.6f));
                        if (i == 0) { firstIn = inP; firstOut = outP; }
                    }
                    else { inP = firstIn; outP = firstOut; }
                    if (i > 0) { Tri(prevIn, prevOut, outP); Tri(prevIn, outP, inP); }
                    prevIn = inP; prevOut = outP;
                }
            }
            // streaks alongside the beam
            for (int i = 0; i < 16; i++)
            {
                float off = R(diag * 0.02f, diag * 0.16f) * (i % 2 == 0 ? 1 : -1), start = R(diag * 0.04f, diag * 0.4f), len = R(diag * 0.08f, diag * 0.35f), t = R(1.5f, 5);
                Vector2 a0 = p + side * off + d * start, a1 = a0 + d * len;
                Tri(a0 - side * t * 0.3f, a0 + side * t * 0.3f, a1 + side * t);
                Tri(a0 - side * t * 0.3f, a1 + side * t, a1 - side * t);
            }
            art.Clear();
            art.SetVertices(artV); art.SetTriangles(artT, 0); art.RecalculateBounds();
        }

        // (both ways round: nothing is culled whichever way the screen is flipped)
        void Tri(Vector2 a, Vector2 b, Vector2 c)
        {
            int i = artV.Count;
            artV.Add(a); artV.Add(b); artV.Add(c);
            artT.Add(i); artT.Add(i + 1); artT.Add(i + 2);
            artT.Add(i); artT.Add(i + 2); artT.Add(i + 1);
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
            if (art != null) Destroy(art);
            if (instance == this) instance = null;
        }

        void Awake() { GameEvents.onGameSceneLoadRequested.Add(OnScene); }
        void OnScene(GameScenes s) { GameEvents.onGameSceneLoadRequested.Remove(OnScene); Destroy(gameObject); }
    }
}
