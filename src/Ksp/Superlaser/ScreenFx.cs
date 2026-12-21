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
    ///  - <see cref="Impact"/>: impact frames as the main beam fires, drawn like a manga panel by an overlay camera over
    ///    the flight cameras (under KSP's UI): ten frames (four, two inverted, four) of a hatched grey ground with focus
    ///    lines in towards where the beam fires; the ship drawn in hand-drawn ink strokes pointing away from the beam (kept
    ///    to the ship's shape by the stencil, marked with the UI shader, which has stencil settings); and the beam white, with a glare where it leaves and dark
    ///    shards streaming along its edges. Then a white flash that fades in 0.3 s.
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
            if (ov && (step >= 0 || flashAt >= 0)) Build(c);
        }

        void After(Camera c)
        {
            int i = shaken.IndexOf(c); if (i < 0) return;
            shaken.RemoveAt(i); c.ResetWorldToCameraMatrix();
        }

        // ---- Impact frames ----

        // the frames, in order: true = ink on paper, false = the other way round
        static readonly bool[] Pattern = { true, true, true, true, false, false, true, true, true, true };
        const float FlashSeconds = 0.3f;
        Camera overlay;
        CommandBuffer cmd;
        Material fill, beamFill, ink, mask, inkMasked;   // fill: KSP/Unlit; ink: GL's coloured shader, blended; mask and
                                                         // inkMasked: the UI shader, marking the ship in the stencil and
                                                         // drawing only there
        int step = -1, lastFrame = -1;
        float flashAt = -1;
        readonly List<Renderer> shipShapes = new List<Renderer>(), beamShapes = new List<Renderer>();
        Vessel ship;
        Func<IEnumerable<Renderer>> beam;
        Vector3 root, rootDir; float beamWidth;      // where the main beam fires from, which way, how wide (world)
        Mesh back, strokes, beamArt, shards, flash;
        readonly Ink pen = new Ink();

        /// <summary>Play the impact frames: the ship (its parts) drawn in ink strokes, the renderers
        /// <paramref name="beamRenderers"/> gives (asked again each frame, as its lines may be made after this) white, and
        /// the main beam from <paramref name="from"/> along <paramref name="dir"/> (<paramref name="width"/> m) white with
        /// dark shards along it.</summary>
        public static void Impact(Vessel v, Func<IEnumerable<Renderer>> beamRenderers, Vector3 from, Vector3 dir, float width)
        {
            if (v == null || !v.isActiveVessel) return;
            ScreenFx s = Get(); if (s == null) return;
            s.ship = v; s.beam = beamRenderers; s.root = from; s.rootDir = dir.normalized; s.beamWidth = Mathf.Max(width, 0.5f);
            s.step = 0; s.lastFrame = -1; s.flashAt = -1;
        }

        void Collect()
        {
            shipShapes.Clear(); beamShapes.Clear();
            if (ship != null)
                foreach (Part p in ship.parts)
                    if (p != null)
                        foreach (Renderer r in p.GetComponentsInChildren<Renderer>())
                            if (r.enabled && r.gameObject.activeInHierarchy && !(r is ParticleSystemRenderer)) shipShapes.Add(r);
            if (beam != null)
                try { foreach (Renderer r in beam()) if (r != null && r.enabled && r.gameObject.activeInHierarchy) beamShapes.Add(r); }
                catch (Exception e) { Log.Warn("superlaser impact frames: " + e.Message); beam = null; }
        }

        bool Ready()
        {
            if (overlay != null) return true;
            Camera main = FlightCamera.fetch != null ? FlightCamera.fetch.mainCamera : Camera.main;
            if (main == null) return false;
            Shader unlit = Shader.Find("KSP/Unlit") ?? Shader.Find("Unlit/Color");
            fill = new Material(unlit); beamFill = new Material(unlit);
            Shader gl = Shader.Find("Hidden/Internal-Colored");
            if (gl != null) ink = Gl(gl, CompareFunction.Always);
            else Log.Warn("superlaser impact frames: no Hidden/Internal-Colored shader: no ink art");
            Shader ui = Shader.Find("UI/Default");
            if (ui != null)
            {
                mask = Ui(ui, 0, CompareFunction.Always, StencilOp.Replace);      // (the ship's shape into the stencil, no colour)
                inkMasked = Ui(ui, 15, CompareFunction.Equal, StencilOp.Keep);   // (strokes only where the ship is)
            }
            else Log.Warn("superlaser impact frames: no UI/Default shader: the ship is drawn without its strokes");
            var go = new GameObject("FFW impact frame");
            overlay = go.AddComponent<Camera>();
            overlay.cullingMask = 0;               // (it draws nothing of its own: only its command buffer)
            overlay.allowHDR = false; overlay.allowMSAA = false; overlay.useOcclusionCulling = false;
            overlay.enabled = false;
            cmd = new CommandBuffer { name = "FFW impact frame" };
            overlay.AddCommandBuffer(CameraEvent.AfterForwardAlpha, cmd);
            back = new Mesh { name = "FFW impact back" }; strokes = new Mesh { name = "FFW impact strokes" };
            beamArt = new Mesh { name = "FFW impact beam" }; shards = new Mesh { name = "FFW impact shards" }; flash = new Mesh { name = "FFW impact flash" };
            foreach (Mesh m in new[] { back, strokes, beamArt, shards, flash }) m.MarkDynamic();
            return true;
        }

        static Material Gl(Shader gl, CompareFunction test)
        {
            var m = new Material(gl) { hideFlags = HideFlags.HideAndDontSave };
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_Cull", (int)CullMode.Off); m.SetInt("_ZWrite", 0); m.SetInt("_ZTest", (int)test);
            m.SetColor("_Color", Color.white);
            return m;
        }

        static Material Ui(Shader ui, int colorMask, CompareFunction comp, StencilOp op)
        {
            var m = new Material(ui) { hideFlags = HideFlags.HideAndDontSave };
            m.SetInt("_Stencil", 1); m.SetInt("_StencilComp", (int)comp); m.SetInt("_StencilOp", (int)op);
            m.SetInt("_StencilReadMask", 255); m.SetInt("_StencilWriteMask", 255); m.SetInt("_ColorMask", colorMask);
            m.SetColor("_Color", Color.white);
            return m;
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
            if (step < 0 && flashAt < 0) { if (overlay != null && overlay.enabled) overlay.enabled = false; return; }
            if (!Ready()) { step = -1; flashAt = -1; return; }
            if (flashAt >= 0)
            {
                if (Time.unscaledTime - flashAt >= FlashSeconds) { flashAt = -1; overlay.enabled = false; return; }
                overlay.clearFlags = CameraClearFlags.Depth;     // (over the scene, not instead of it)
                overlay.enabled = true;
                return;
            }
            if (Time.frameCount == lastFrame) return;
            if (lastFrame >= 0) step++;
            lastFrame = Time.frameCount;
            if (step >= Pattern.Length) { step = -1; flashAt = Time.unscaledTime; overlay.clearFlags = CameraClearFlags.Depth; return; }
            Follow();
            Collect();
            bool dark = Pattern[step];
            overlay.clearFlags = CameraClearFlags.SolidColor;
            overlay.backgroundColor = dark ? Paper(0.8f) : Dark(0.12f);
            overlay.enabled = true;
        }

        static Color Paper(float v) => new Color(v, v * 0.99f, v * 0.97f, 1);
        static Color Dark(float v) => new Color(v, v, v * 1.02f, 1);

        // The frame's drawing, built as the overlay renders (after the camera and its shake are set).
        void Build(Camera c)
        {
            cmd.Clear();
            Matrix4x4 screen = Matrix4x4.Ortho(0, c.pixelWidth, 0, c.pixelHeight, 0, 1);
            if (flashAt >= 0)
            {
                // the white flash after: full at once, fading out over FlashSeconds
                float k = Mathf.Clamp01((Time.unscaledTime - flashAt) / FlashSeconds), a = (1 - k) * (1 - k);
                pen.Begin(); pen.Quad(new Vector2(-10, -10), new Vector2(c.pixelWidth + 10, -10), new Vector2(c.pixelWidth + 10, c.pixelHeight + 10), new Vector2(-10, c.pixelHeight + 10), new Color(1, 1, 1, a)); pen.To(flash);
                if (ink != null) { cmd.SetViewProjectionMatrices(Matrix4x4.identity, screen); cmd.DrawMesh(flash, Matrix4x4.identity, ink); }
                return;
            }
            bool dark = Pattern[Mathf.Clamp(step, 0, Pattern.Length - 1)];
            Color paper = dark ? Paper(0.93f) : Dark(0.05f), inkC = dark ? Dark(0.05f) : Paper(0.93f);
            Color light = dark ? Color.white : Color.black;            // the beam
            var rnd = new System.Random(step * 7919 + Time.frameCount * 31);
            float w = c.pixelWidth, h = c.pixelHeight, diag = Mathf.Sqrt(w * w + h * h);
            Vector3 sp = c.WorldToScreenPoint(root);
            Vector2 p = sp.z > 0 ? new Vector2(sp.x, sp.y) : new Vector2(w / 2, h / 2);
            Vector3 sq = c.WorldToScreenPoint(root + rootDir * 100);
            Vector2 d = sq.z > 0 && sp.z > 0 ? new Vector2(sq.x - sp.x, sq.y - sp.y) : Vector2.up;
            d = d.sqrMagnitude > 1 ? d.normalized : Vector2.up;
            // the beam's width on screen where it leaves (it narrows away into the distance)
            float px = sp.z > 0 ? beamWidth / (2 * sp.z * Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad)) * h : 8;
            px = Mathf.Clamp(px, 6, diag * 0.12f);

            // 1. the ground: grey hatching and focus lines in towards where it fires
            if (ink != null)
            {
                pen.Begin();
                Background(pen, rnd, p, d, w, h, diag, inkC);
                pen.To(back);
                cmd.SetViewProjectionMatrices(Matrix4x4.identity, screen);
                cmd.DrawMesh(back, Matrix4x4.identity, ink);
            }
            // 2. the ship: a dark wash (its shape marked in the stencil), then its ink strokes over it, only there
            cmd.SetViewProjectionMatrices(c.worldToCameraMatrix, c.projectionMatrix);
            fill.color = inkMasked != null ? Color.Lerp(inkC, paper, 0.3f) : inkC;
            foreach (Renderer r in shipShapes) Draw(r, fill);
            if (mask != null) foreach (Renderer r in shipShapes) Draw(r, mask);
            if (inkMasked != null)
            {
                pen.Begin();
                ShipStrokes(pen, rnd, c, p, d, inkC, paper);
                pen.To(strokes);
                cmd.SetViewProjectionMatrices(Matrix4x4.identity, screen);
                cmd.DrawMesh(strokes, Matrix4x4.identity, inkMasked);
            }
            // 3. the beams, white (the ship's tributaries' and the meeting glow too)
            cmd.SetViewProjectionMatrices(c.worldToCameraMatrix, c.projectionMatrix);
            beamFill.color = light;
            foreach (Renderer r in beamShapes) Draw(r, beamFill);
            if (ink != null)
            {
                // the main beam, bold, with a glare where it leaves, and dark shards streaming along its edges
                pen.Begin();
                Vector2 far = p + d * diag * 1.5f;
                pen.Quad(p - Side(d) * px * 0.5f, p + Side(d) * px * 0.5f, far + Side(d) * px * 0.2f, far - Side(d) * px * 0.2f, light);
                pen.Ellipse(p, px * 2.2f, px * 1.1f, Side(d), light, 28);
                pen.To(beamArt);
                pen.Begin();
                Shards(pen, rnd, p, d, px, diag, inkC);
                pen.To(shards);
                cmd.SetViewProjectionMatrices(Matrix4x4.identity, screen);
                cmd.DrawMesh(beamArt, Matrix4x4.identity, ink);
                cmd.DrawMesh(shards, Matrix4x4.identity, ink);
            }
        }

        void Draw(Renderer r, Material m)
        {
            if (r == null || !r.enabled) return;
            int n = r is LineRenderer || r is TrailRenderer ? 1 : Mathf.Max(1, r.sharedMaterials.Length);
            for (int i = 0; i < n; i++) cmd.DrawRenderer(r, m, i);
        }

        static Vector2 Side(Vector2 d) => new Vector2(-d.y, d.x);
        static float R(System.Random rnd, float a, float b) => a + (float)rnd.NextDouble() * (b - a);

        // Grey hatching over the ground (short strokes, mostly across the beam), darker away from it, and focus lines
        // from the screen's edges in towards where it fires.
        static void Background(Ink pen, System.Random rnd, Vector2 p, Vector2 d, float w, float h, float diag, Color inkC)
        {
            Vector2 across = Side(d);
            for (int i = 0; i < 700; i++)
            {
                Vector2 q = new Vector2(R(rnd, -20, w + 20), R(rnd, -20, h + 20));
                float far = Mathf.Clamp01((q - p).magnitude / (diag * 0.6f));
                Vector2 u = (across + d * R(rnd, -0.06f, 0.06f)).normalized;
                float len = R(rnd, 40, 140);
                pen.Stroke(q - u * len * 0.5f, q + u * len * 0.5f, R(rnd, 0.8f, 1.6f), new Color(inkC.r, inkC.g, inkC.b, 0.08f + 0.25f * far), rnd);
            }
            for (int i = 0; i < 150; i++)
            {
                float a = R(rnd, 0, Mathf.PI * 2);
                Vector2 u = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float inner = diag * R(rnd, 0.12f, 0.3f), outer = diag * 1.2f, wid = rnd.NextDouble() < 0.15 ? R(rnd, 6, 14) : R(rnd, 1, 4);
                pen.Tri(p + u * inner, p + u * outer + Side(u) * wid, p + u * outer - Side(u) * wid, new Color(inkC.r, inkC.g, inkC.b, R(rnd, 0.35f, 0.8f)));
            }
        }

        // The ship in ink: hand-drawn strokes over its shape, each pointing away from the beam (out from its line, or
        // from where it leaves for what's behind that), dense and dark. Only where the ship drew is kept (inkMasked).
        void ShipStrokes(Ink pen, System.Random rnd, Camera c, Vector2 p, Vector2 d, Color inkC, Color paper)
        {
            bool any = false; Vector2 lo = new Vector2(float.MaxValue, float.MaxValue), hi = new Vector2(float.MinValue, float.MinValue);
            foreach (Renderer r in shipShapes)
            {
                if (r == null) continue;
                Bounds b = r.bounds;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
                    Vector3 s = c.WorldToScreenPoint(corner);
                    if (s.z <= 0) continue;
                    any = true; lo = Vector2.Min(lo, s); hi = Vector2.Max(hi, s);
                }
            }
            if (!any) return;
            lo = Vector2.Max(lo, new Vector2(-50, -50)); hi = Vector2.Min(hi, new Vector2(c.pixelWidth + 50, c.pixelHeight + 50));
            float area = Mathf.Max(0, hi.x - lo.x) * Mathf.Max(0, hi.y - lo.y);
            int n = Mathf.Clamp((int)(area / 45), 300, 7000);
            for (int i = 0; i < n; i++)
            {
                Vector2 q = new Vector2(R(rnd, lo.x, hi.x), R(rnd, lo.y, hi.y));
                float along = Vector2.Dot(q - p, d);
                Vector2 away = along > 0 ? q - (p + d * along) : q - p;
                away = away.sqrMagnitude > 1 ? away.normalized : Side(d);
                away = (away + Side(away) * R(rnd, -0.06f, 0.06f)).normalized;
                // mostly heavy dark strokes; one in six a light one, picking out the shape between them
                bool light = rnd.NextDouble() < 0.16;
                float len = light ? R(rnd, 12, 40) : R(rnd, 25, 90);
                Color col = light ? new Color(paper.r, paper.g, paper.b, R(rnd, 0.5f, 0.85f)) : new Color(inkC.r, inkC.g, inkC.b, R(rnd, 0.75f, 1));
                pen.Stroke(q - away * len * 0.3f, q + away * len * 0.7f, light ? R(rnd, 0.8f, 1.6f) : R(rnd, 1.6f, 4f), col, rnd);
            }
        }

        // Dark shards streaming along both edges of the beam, thin and pointed, longest near where it leaves, and a
        // spray of short spikes there.
        static void Shards(Ink pen, System.Random rnd, Vector2 p, Vector2 d, float px, float diag, Color inkC)
        {
            Vector2 side = Side(d);
            for (int i = 0; i < 26; i++)
            {
                float sgn = i % 2 == 0 ? 1 : -1;
                float start = R(rnd, -px * 0.5f, diag * 0.5f), len = R(rnd, diag * 0.06f, diag * 0.3f) * (1 - 0.5f * Mathf.Clamp01(start / (diag * 0.5f)));
                float taper = 1 - 0.6f * Mathf.Clamp01(start / diag);    // (the beam narrows away)
                float off = (px * 0.5f * taper + R(rnd, 1, 10)) * sgn, wid = R(rnd, 2, 7);
                Vector2 a = p + d * start + side * off, b = a + d * len + side * sgn * R(rnd, -3, 8);
                Vector2 m = Vector2.Lerp(a, b, R(rnd, 0.3f, 0.6f)) + side * sgn * wid;
                pen.Tri(a, m, b, new Color(inkC.r, inkC.g, inkC.b, 0.95f));
                pen.Tri(a, b, m - side * sgn * wid * 0.6f, new Color(inkC.r, inkC.g, inkC.b, 0.95f));
            }
            for (int i = 0; i < 18; i++)
            {
                float sgn = i % 2 == 0 ? 1 : -1;
                Vector2 u = (side * sgn * R(rnd, 0.4f, 1) - d * R(rnd, 0.1f, 0.9f)).normalized;
                Vector2 a = p + side * sgn * px * 0.6f, b = a + u * R(rnd, px * 1.2f, px * 4 + 40);
                pen.Tri(a - d * 3, a + d * 3, b, new Color(inkC.r, inkC.g, inkC.b, 0.9f));
            }
        }

        // A pen for screen-space art (pixels, z at the far end so the masked strokes pass only over the ship).
        sealed class Ink
        {
            const float Z = -0.999999f;
            readonly List<Vector3> v = new List<Vector3>(); readonly List<Color> c = new List<Color>(); readonly List<int> t = new List<int>();
            public void Begin() { v.Clear(); c.Clear(); t.Clear(); }
            public void Tri(Vector2 a, Vector2 b, Vector2 e, Color col)
            {
                if (v.Count > 900000) return;
                int i = v.Count;
                v.Add(new Vector3(a.x, a.y, Z)); v.Add(new Vector3(b.x, b.y, Z)); v.Add(new Vector3(e.x, e.y, Z));
                c.Add(col); c.Add(col); c.Add(col);
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
            }
            public void Quad(Vector2 a, Vector2 b, Vector2 e, Vector2 f, Color col) { Tri(a, b, e, col); Tri(a, e, f, col); }
            // A pen stroke: straight, with a very slight even curve (one way, as a hand sweeps), thickest a little after it
            // starts (where the pen presses) and tapering to a fine point at each end.
            public void Stroke(Vector2 a, Vector2 b, float width, Color col, System.Random rnd)
            {
                Vector2 dir = b - a; float len = dir.magnitude; if (len < 0.5f) return;
                Vector2 u = dir / len, n = new Vector2(-u.y, u.x);
                float bow = len * R(rnd, 0.012f, 0.035f) * (rnd.NextDouble() < 0.5 ? 1 : -1);
                const int S = 6;
                Vector2 prevL = a, prevR = a;
                for (int i = 1; i <= S; i++)
                {
                    float t = i / (float)S;
                    Vector2 c = a + dir * t + n * (bow * 4 * t * (1 - t));
                    // the stroke's width along it: rises fast, eases off to the tip
                    float wt = i == S ? 0 : width * 0.5f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.8f)), 0.7f);
                    Vector2 tan = (dir + n * (bow * 4 * (1 - 2 * t))).normalized, side = new Vector2(-tan.y, tan.x);
                    Vector2 l = c + side * wt, r = c - side * wt;
                    Tri(prevL, prevR, r, col);
                    if (i < S) Tri(prevL, r, l, col);
                    prevL = l; prevR = r;
                }
            }
            public void Ellipse(Vector2 o, float ra, float rb, Vector2 axisB, Color col, int segs)
            {
                Vector2 axisA = new Vector2(axisB.y, -axisB.x);
                for (int i = 0; i < segs; i++)
                {
                    float a0 = i * Mathf.PI * 2 / segs, a1 = (i + 1) * Mathf.PI * 2 / segs;
                    Tri(o, o + axisA * Mathf.Cos(a0) * rb + axisB * Mathf.Sin(a0) * ra, o + axisA * Mathf.Cos(a1) * rb + axisB * Mathf.Sin(a1) * ra, col);
                }
            }
            public void To(Mesh m)
            {
                m.Clear();
                m.indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0, false);
                m.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);
            }
        }

        void OnDestroy()
        {
            if (overlay != null) Destroy(overlay.gameObject);
            cmd?.Release();
            foreach (UnityEngine.Object o in new UnityEngine.Object[] { fill, beamFill, ink, mask, inkMasked, back, strokes, beamArt, shards, flash }) if (o != null) Destroy(o);
            if (instance == this) instance = null;
        }

        void Awake() { GameEvents.onGameSceneLoadRequested.Add(OnScene); }
        void OnScene(GameScenes s) { GameEvents.onGameSceneLoadRequested.Remove(OnScene); Destroy(gameObject); }
    }
}
