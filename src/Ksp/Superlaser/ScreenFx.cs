using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarFutureWeaponry
{
    /// <summary>
    /// The superlaser's screen effects:
    ///  - <see cref="Rumble"/>: the view shakes while a beam fires with too few flux dampeners, harder the more are
    ///    missing. The overlay copies the finished picture and draws it again shaken (KSP's camera, the ship and physics
    ///    are never moved; KSP's UI, drawn after, stays still).
    ///  - <see cref="Impact"/>: impact frames as the main beam fires, with a strong shake all through: 3 frames of the scene's
    ///    colours inverted; 4 of the ship and beams black on white, sharp black spikes in from the screen's edges and
    ///    shards along the beam; 2 the other way round; 2 back; a white flash fading in 0.3 s; then a heavy chromatic
    ///    aberration (the screen's red and blue drawn apart) fading over 20 frames. An overlay camera draws it over the
    ///    flight cameras, under KSP's UI. No shader of FFW's own: the inversion is a blend, the aberration the screen
    ///    copied and redrawn a channel at a time (the UI shader's colour mask).
    ///    Full from <see cref="FullPower"/> up; below it, weaker with the power: less shake, fewer inverted frames, some
    ///    of the scene's own colours showing through the black and white, a fainter flash and aberration.
    /// </summary>
    public class ScreenFx : MonoBehaviour
    {
        public const float MaxShakeDeg = 1.6f;      // the view's shake with all of its dampeners missing
        public const float NearShakeDeg = 0.35f;     // a very slight tremble with the camera close to the main beam
        public const float ImpactShakeDeg = 8f;     // and through the impact frames (more for a moment at each change)

        public const double FullPower = 1e6;
        /// <summary>How strong the impact frames are for this much power (0-1): with its square root, full at a million.</summary>
        public static float Intensity(double power) => Mathf.Clamp(Mathf.Sqrt((float)Math.Max(0, power / FullPower)), 0.1f, 1);
        float intensity = 1;
        float Through => (1 - intensity) * 0.75f;     // the scene's own colours' share of the black and white frames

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
        Vector3 shake;      // this frame's shake: pitch, yaw, roll (degrees)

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

        void OnEnable() { Camera.onPreCull += Before; }
        void OnDisable() { Camera.onPreCull -= Before; }

        Vector3 Compute()
        {
            shakeLevel = Mathf.MoveTowards(shakeLevel, Time.time < shakeUntil ? shakeWant : 0, Time.deltaTime * 4);
            float hit = ImpactShake();
            float shock = quake * quake * quakeMost;
            // (the roar's: up fast, then as the roar dies away)
            shock = Mathf.Max(shock, roarMost * Mathf.Clamp01((1 - roar) * 14) * Mathf.Pow(roar, 1.3f) * RoarDeg / QuakeDeg);
            shock = Mathf.Max(shock, joltMost * Mathf.Clamp01((1 - jolt) * 25) * jolt * JoltDeg / QuakeDeg);
            if (shakeLevel <= 0 && hit <= 0 && shock <= 0.01f && !(nearFrame >= Time.frameCount - 1 && nearLevel > 0)) return Vector3.zero;
            shakeTime += Time.deltaTime;
            float near = nearFrame >= Time.frameCount - 1 ? nearLevel : 0;
            float e = Mathf.Max(Mathf.Max(shakeLevel * MaxShakeDeg, Mathf.Max(hit * ImpactShakeDeg, shock * QuakeDeg)), near * NearShakeDeg), u = shakeTime;
            // a rumble of a few unrelated sines per axis (no repeating pattern), mostly pitch and yaw
            float pitch = e * (0.6f * Mathf.Sin(u * 67.3f) + 0.4f * Mathf.Sin(u * 109.7f + 1.3f));
            float yaw = e * (0.6f * Mathf.Sin(u * 79.9f + 0.4f) + 0.4f * Mathf.Sin(u * 127.1f + 2.2f));
            float roll = e * 0.3f * Mathf.Sin(u * 93.1f + 0.9f);
            return new Vector3(pitch, yaw, roll);
        }

        // ---- A planet blowing up: a white flash, and a long shake dying away ----

        const float BlazeSeconds = 0.8f, QuakeSeconds = 3, QuakeDeg = 5;
        float blaze, quake, blazeMost, quakeMost; int blazeFrame;
        const float RoarSeconds = 6.5f, RoarDeg = 3.5f;
        float roar, roarMost;
        const float JoltSeconds = 2.8f, JoltDeg = 2 * MaxShakeDeg;     // (twice as hard as the Kraken's passing at its closest)
        float jolt, joltMost;

        /// <summary>One hard shake, dying away: the Kraken jumping (0-1: how hard).</summary>
        public static void Jolt(float level)
        {
            ScreenFx s = Get(); if (s == null || !HighLogic.LoadedSceneIsFlight || MapView.MapIsEnabled) return;
            s.jolt = 1; s.joltMost = Mathf.Clamp01(level);
        }

        /// <summary>The view shakes for as long as the roar out of Jool lasts (0-1: how hard).</summary>
        public static void Roar(float level)
        {
            ScreenFx s = Get(); if (s == null || !HighLogic.LoadedSceneIsFlight || MapView.MapIsEnabled) return;
            s.roar = 1; s.roarMost = Mathf.Clamp01(level);
        }

        /// <summary>A planet of this radius (m) blows up here (world): bright and hard near it, less further off, and a fainter
        /// flash looking away from it. White: how much of the flash.</summary>
        public static void Blaze(Vector3d at, double radius, float white = 1)
        {
            bool map = MapView.MapIsEnabled;
            ScreenFx s = Get(); Camera c = map ? PlanetariumCamera.Camera : FlightCamera.fetch != null ? FlightCamera.fetch.mainCamera : null;
            if (s == null || c == null) return;
            if (s.blaze > 0 && Time.frameCount <= s.blazeFrame + 2) return;      // (it has just started)
            Vector3 to = (Vector3)((map ? (Vector3d)ScaledSpace.LocalToScaledSpace(at) : at) - (Vector3d)c.transform.position);
            if (map) radius *= ScaledSpace.InverseScaleFactor;
            float near = Mathf.Clamp01((float)(8 * radius) / Mathf.Max(to.magnitude, 1));       // (full within 8 radii)
            float facing = Mathf.Clamp01(Vector3.Dot(to.normalized, c.transform.forward) * 1.5f);
            s.blazeMost = white * Mathf.Sqrt(near) * Mathf.Lerp(0.35f, 0.95f, facing); s.quakeMost = map ? 0 : Mathf.Sqrt(near);
            s.blaze = s.quake = 1; s.blazeFrame = Time.frameCount;
        }

        // (real time, but a slow frame counts for little: the frames just after it blows are the slowest there are)
        void Fade()
        {
            if (Time.timeScale <= 0 || Time.frameCount <= blazeFrame + 1) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.06f);
            blaze = Mathf.Max(0, blaze - dt / BlazeSeconds); quake = Mathf.Max(0, quake - dt / QuakeSeconds); roar = Mathf.Max(0, roar - dt / RoarSeconds); jolt = Mathf.Max(0, jolt - dt / JoltSeconds);
        }
        bool Blazing => blaze > 0 && blazeMost > 0.01f;

        void DrawBlaze(float w, float h, Matrix4x4 screen)
        {
            if (ink == null || flashMesh == null) return;
            pen.Begin(); pen.Quad(new Vector2(-10, -10), new Vector2(w + 10, -10), new Vector2(w + 10, h + 10), new Vector2(-10, h + 10), new Color(1, 0.97f, 0.92f, blazeMost * blaze * blaze)); pen.To(flashMesh);
            cmd.SetViewProjectionMatrices(Matrix4x4.identity, screen);
            cmd.DrawMesh(flashMesh, Matrix4x4.identity, ink);
        }

        bool Shaking => shake.sqrMagnitude > 1e-4f;

        // (3.10.2) The shake is drawn by the overlay: the finished picture copied and drawn again moved, turned and a
        // little enlarged (so no edge shows). Turning the flight cameras' view matrices, as before, showed nothing in
        // game: something else sets them.
        void Before(Camera c)
        {
            if (c == null || overlay == null || c != overlay) return;
            Follow();
            if (Playing || Shaking || Blazing) Build(c);
        }

        // ---- Round the beams: a little chromatic aberration, and a tremble close by ----

        struct Aura { public Vector3 A, B; public float Width, Strength, Bend; }
        readonly List<Aura> auras = new List<Aura>();
        int auraFrame = -1, nearFrame = -10; float nearLevel;
        bool Auras => auraFrame == Time.frameCount && auras.Count > 0;

        /// <summary>For this frame: the colours drawn slightly apart in a soft band round this stretch of beam (a == b:
        /// a disc round a point, width across), strength 0-1.</summary>
        public static void AuraAt(Vector3 a, Vector3 b, float width, float strength, float bend = 0)
        {
            if (strength <= 0.01f && bend <= 0.01f || width <= 0) return;
            ScreenFx s = Get(); if (s == null) return;
            if (s.auraFrame != Time.frameCount) { s.auras.Clear(); s.auraFrame = Time.frameCount; }
            if (s.auras.Count < 64) s.auras.Add(new Aura { A = a, B = b, Width = width, Strength = Mathf.Clamp01(strength), Bend = Mathf.Clamp01(bend) });
        }

        /// <summary>For this frame: the camera is this close to the main beam (0-1): the view trembles a very little.</summary>
        public static void Near(float level)
        {
            if (level <= 0) return;
            ScreenFx s = Get(); if (s == null) return;
            level = Mathf.Min(level, 6);      // (over 1: a violent beam's)
            s.nearLevel = s.nearFrame == Time.frameCount ? Mathf.Max(s.nearLevel, level) : level;
            s.nearFrame = Time.frameCount;
        }

        // Each aura: the screen's red and blue under a soft band (or disc) redrawn shifted apart across the beam (or out
        // from the point), fading to nothing at its edges.
        // The flight camera is what's seen (not the map, nor from inside the cockpit): the bending and colour fringes round
        // the beams are worked out from its view, so they'd be in the wrong place on any other.
        static bool Outside => !MapView.MapIsEnabled && CameraManager.Instance != null && CameraManager.Instance.currentCameraMode == CameraManager.CameraMode.Flight;

        void DrawAuras(Camera c, float w, float h, Matrix4x4 screen)
        {
            if (!Outside) return;
            Bend(c, w, h, screen);
            if (red == null || blue == null) return;
            var vr = new List<Vector3>(); var vb = new List<Vector3>(); var uvr = new List<Vector2>(); var uvb = new List<Vector2>();
            var col = new List<Color>(); var tri = new List<int>();
            float px = h / (2 * Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad));   // pixels per unit at 1 m
            Vector2 size = new Vector2(w, h);
            foreach (Aura a in auras)
            {
                if (a.Strength <= 0.01f) continue;
                float shift = 0.0045f * h * a.Strength;      // pixels apart, each way
                if (a.A == a.B)
                {
                    Vector3 cp = c.transform.InverseTransformPoint(a.A);
                    if (cp.z < c.nearClipPlane + 0.1f) continue;
                    Vector2 m = c.WorldToScreenPoint(a.A);
                    float r = Mathf.Max(a.Width * px / cp.z, 14);
                    if (r > 4 * h) continue;
                    int at = vr.Count, n = 24;
                    vr.Add(m); vb.Add(m); uvr.Add(Div(m, size)); uvb.Add(Div(m, size)); col.Add(Color.white);
                    for (int k = 0; k <= n; k++)
                    {
                        float t = 2 * Mathf.PI * k / n; Vector2 d = new Vector2(Mathf.Cos(t), Mathf.Sin(t));
                        Vector2 q = m + d * r;
                        vr.Add(q); vb.Add(q);
                        uvr.Add(Div(q - d * shift, size)); uvb.Add(Div(q + d * shift, size));
                        col.Add(new Color(1, 1, 1, 0));
                        if (k > 0) tri.AddRange(new[] { at, at + k, at + k + 1 });
                    }
                    continue;
                }
                // the stretch in front of the camera only
                Vector3 pa = c.transform.InverseTransformPoint(a.A), pb = c.transform.InverseTransformPoint(a.B);
                float zn = c.nearClipPlane + 0.5f;
                if (pa.z < zn && pb.z < zn) continue;
                if (pa.z < zn) pa = Vector3.Lerp(pa, pb, (zn - pa.z) / (pb.z - pa.z));
                if (pb.z < zn) pb = Vector3.Lerp(pb, pa, (zn - pb.z) / (pa.z - pb.z));
                Vector2 sa = c.WorldToScreenPoint(c.transform.TransformPoint(pa)), sb = c.WorldToScreenPoint(c.transform.TransformPoint(pb));
                Vector2 dir = sb - sa;
                if (dir.sqrMagnitude < 1) continue;
                Vector2 nrm = new Vector2(-dir.y, dir.x).normalized;
                float ha = Mathf.Clamp(a.Width * 3 * px / pa.z, 10, h), hb = Mathf.Clamp(a.Width * 3 * px / pb.z, 10, h);
                // three rows: an edge (clear), the middle (full), the other edge (clear)
                int b0 = vr.Count;
                foreach (var e in new[] { (sa, ha), (sb, hb) })
                    for (int row = -1; row <= 1; row++)
                    {
                        Vector2 q = e.Item1 + nrm * (row * e.Item2);
                        vr.Add(q); vb.Add(q);
                        uvr.Add(Div(q + nrm * shift, size)); uvb.Add(Div(q - nrm * shift, size));
                        col.Add(new Color(1, 1, 1, row == 0 ? 1 : 0));
                    }
                tri.AddRange(new[] { b0, b0 + 3, b0 + 4, b0, b0 + 4, b0 + 1, b0 + 1, b0 + 4, b0 + 5, b0 + 1, b0 + 5, b0 + 2 });
            }
            if (tri.Count == 0) return;
            for (int i = 0; i < vr.Count; i++) { vr[i] = new Vector3(vr[i].x, vr[i].y, -0.5f); vb[i] = vr[i]; }
            // (both ways round: never culled)
            int tc = tri.Count; for (int i = 0; i < tc; i += 3) tri.AddRange(new[] { tri[i], tri[i + 2], tri[i + 1] });
            Fill(auraR, vr, uvr, col, tri); Fill(auraB, vb, uvb, col, tri);
            Grab(w, h);
            cmd.Blit(BuiltinRenderTextureType.CurrentActive, grab);
            cmd.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
            red.mainTexture = grab; blue.mainTexture = grab;
            cmd.SetViewProjectionMatrices(Matrix4x4.identity, screen);
            cmd.DrawMesh(auraR, Matrix4x4.identity, red);
            cmd.DrawMesh(auraB, Matrix4x4.identity, blue);
        }

        // Space bent round each beam, the way light bends round a long, heavy cylinder: across a band either side of it,
        // what's seen is drawn from a little further out (pulled in towards it), most just outside the beam and smoothly
        // to nothing at the band's edges; never across the beam itself. One smooth band along its length (lenses dotted
        // along it, before, bent the light round each one: a row of beads).
        void Bend(Camera c, float w, float h, Matrix4x4 screen)
        {
            if (bendMat == null) return;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var col = new List<Color>(); var tri = new List<int>();
            float px = h / (2 * Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad));
            Vector2 size = new Vector2(w, h);
            const int Rows = 16;
            foreach (Aura a in auras)
            {
                if (a.Bend <= 0.01f || a.A == a.B) continue;
                Vector3 pa = c.transform.InverseTransformPoint(a.A), pb = c.transform.InverseTransformPoint(a.B);
                float zn = c.nearClipPlane + 0.5f;
                if (pa.z < zn && pb.z < zn) continue;
                if (pa.z < zn) pa = Vector3.Lerp(pa, pb, (zn - pa.z) / (pb.z - pa.z));
                if (pb.z < zn) pb = Vector3.Lerp(pb, pa, (zn - pb.z) / (pa.z - pb.z));
                Vector2 sa = c.WorldToScreenPoint(c.transform.TransformPoint(pa)), sb = c.WorldToScreenPoint(c.transform.TransformPoint(pb));
                Vector2 dir = sb - sa;
                if (dir.sqrMagnitude < 1) continue;
                Vector2 nrm = new Vector2(-dir.y, dir.x).normalized;
                int b0 = v.Count;
                foreach (var e in new[] { (sa, pa.z), (sb, pb.z) })
                {
                    float beam = Mathf.Max(a.Width * 0.5f * px / e.Item2, 5);   // (drawn 10 px wide at least)              // the beam's half width (pixels)
                    float band = Mathf.Clamp(beam * 7, 30, h * 0.6f);                     // the bent band's half width
                    float most = band * 0.09f * a.Bend;                                    // the furthest it pulls from
                    for (int r = 0; r <= Rows; r++)
                    {
                        float x = -1 + 2f * r / Rows, ax = Mathf.Abs(x), at = ax * band;
                        // (none over the beam, rising just outside it, gone at the band's edge)
                        float inside = Mathf.SmoothStep(0, 1, (at - beam) / Mathf.Max(beam, 1));
                        float pull = most * inside * Mathf.Pow(1 - ax, 2) * 2.4f;
                        Vector2 q = e.Item1 + nrm * (x * band);
                        v.Add(new Vector3(q.x, q.y, -0.5f));
                        uv.Add(Div(q + nrm * (Mathf.Sign(x) * pull), size));
                        col.Add(Color.white);
                    }
                }
                for (int r = 0; r < Rows; r++)
                {
                    int i0 = b0 + r, i1 = b0 + Rows + 1 + r;
                    tri.AddRange(new[] { i0, i1, i1 + 1, i0, i1 + 1, i0 + 1, i0, i1 + 1, i1, i0, i0 + 1, i1 + 1 });
                }
            }
            if (tri.Count == 0) return;
            Fill(bendMesh, v, uv, col, tri);
            Grab(w, h);
            cmd.Blit(BuiltinRenderTextureType.CurrentActive, grab);
            cmd.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
            bendMat.mainTexture = grab;
            cmd.SetViewProjectionMatrices(Matrix4x4.identity, screen);
            cmd.DrawMesh(bendMesh, Matrix4x4.identity, bendMat);
        }

        static Vector2 Div(Vector2 a, Vector2 b) => new Vector2(a.x / b.x, a.y / b.y);

        static void Fill(Mesh m, List<Vector3> v, List<Vector2> uv, List<Color> c, List<int> t)
        {
            m.Clear(); m.SetVertices(v); m.SetUVs(0, uv); m.SetColors(c); m.SetTriangles(t, 0);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);
        }

        void Grab(float w, float h)
        {
            int iw = Mathf.Max(1, (int)w), ih = Mathf.Max(1, (int)h);
            if (grab == null || grab.width != iw || grab.height != ih)
            {
                if (grab != null) { grab.Release(); Destroy(grab); }
                grab = new RenderTexture(iw, ih, 0, RenderTextureFormat.ARGB32) { name = "FFW impact aberration" };
            }
        }

        // ---- Impact frames ----

        enum Stage { None, Invert, Ink, Swap, Flash, Aberration }
        // the frames, in order
        static readonly Stage[] Frames = { Stage.Invert, Stage.Invert, Stage.Invert, Stage.Ink, Stage.Ink, Stage.Ink, Stage.Ink, Stage.Swap, Stage.Swap, Stage.Ink, Stage.Ink };
        const float FlashSeconds = 0.3f;
        const int AberrationFrames = 20;
        const float AberrationShare = 0.03f;          // how far apart red and blue start, as a share of the screen's width
        Camera overlay;
        CommandBuffer cmd;
        Material fill, ink, invert, red, blue, whole; // fill, whole: KSP/Unlit; ink, invert: GL's coloured shader; red, blue: the UI shader
        Stage stage = Stage.None;
        int step, lastFrame = -1;
        float flashAt;
        RenderTexture grab, grabShake;
        readonly List<Renderer> shipShapes = new List<Renderer>(), beamShapes = new List<Renderer>();
        Vessel ship;
        Func<IEnumerable<Renderer>> beam;
        Vector3 root, rootDir; float beamWidth;      // where the main beam fires from, which way, how wide (world)
        bool burst;                                  // a blast, not a beam: an ink disc there, spikes bursting out of it
        Material mix;         // the UI shader: the scene's own picture over the ink
        Mesh art, flashMesh, quadM, quadR, quadB, quadS, auraR, auraB, bendMesh;
        Material bendMat;     // the UI shader, every channel: the picture bent round a beam
        readonly Ink pen = new Ink();

        bool Playing => stage != Stage.None;
        int kickFrame = -100;
        SuperlaserVoice bang, snap, whoomp;

        // Its sounds, played on the frames they go with: the bang as it starts, a snap at each change of the ink frames,
        // a whoomp with the flash (each its own voice: one doesn't cut another off).
        void Sound(ref SuperlaserVoice voice, string clip)
        {
            if (voice == null) voice = new SuperlaserVoice("FFW impact sound " + clip, transform);
            voice.Play(clip);
        }

        void Changed(Stage from, Stage to)
        {
            kickFrame = Time.frameCount;
            switch (to)
            {
                case Stage.Invert: Sound(ref bang, "superlaserFire"); break;
                case Stage.Ink: case Stage.Swap: Sound(ref snap, "superlaserCrack"); break;
                case Stage.Flash: Sound(ref whoomp, "superlaserFlash"); break;
            }
        }

        // How hard the impact shakes the view: full through the frames and the flash, easing out over the aberration.
        float fringe = 1, shakeBy = 1;
        float ImpactShake()
        {
            switch (stage)
            {
                case Stage.None: return 0;
                case Stage.Aberration: float k = step / (float)AberrationFrames; return (1 - k) * (1 - k) * 0.8f * intensity * shakeBy;
                default: return (Time.frameCount - kickFrame < 2 ? 1.6f : 1) * intensity * shakeBy;     // (a jolt at each change)
            }
        }

        /// <summary>Play the impact frames: the ship (its parts) and the renderers <paramref name="beamRenderers"/> gives
        /// (asked again each frame, as its lines may be made after this) in ink, and the main beam from
        /// <paramref name="from"/> along <paramref name="dir"/> (<paramref name="width"/> m) as a bold band with shards
        /// along it.</summary>
        public static void Impact(Vessel v, Func<IEnumerable<Renderer>> beamRenderers, Vector3 from, Vector3 dir, float width, double power, bool burst = false, float fringe = 1, float shake = 1)
        {
            if (v == null || !v.isActiveVessel) return;
            ScreenFx s = Get(); if (s == null) return;
            s.ship = v; s.beam = beamRenderers; s.root = from; s.rootDir = dir.normalized; s.beamWidth = Mathf.Max(width, 0.5f); s.burst = burst; s.fringe = fringe; s.shakeBy = shake;
            s.intensity = Intensity(power);
            // (less power: the first inverted frames left out)
            s.step = 3 - Mathf.Clamp(Mathf.RoundToInt(3 * s.intensity), 0, 3);
            s.stage = Frames[s.step]; s.lastFrame = -1;
            if (s.stage != Stage.Invert) s.Sound(ref s.bang, "superlaserFire");
            s.Changed(Stage.None, s.stage);
        }

        /// <summary>Impact frames are playing (or their flash and aberration).</summary>
        public static bool Busy { get { ScreenFx s = instance; return s != null && s.Playing; } }

        public static bool Shows(Vessel v) => v != null && v.isActiveVessel && HighLogic.LoadedSceneIsFlight;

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
            fill = new Material(Shader.Find("KSP/Unlit") ?? Shader.Find("Unlit/Color"));
            whole = new Material(fill.shader) { color = Color.white };
            Shader gl = Shader.Find("Hidden/Internal-Colored");
            if (gl != null)
            {
                ink = Gl(gl, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha);
                invert = Gl(gl, BlendMode.OneMinusDstColor, BlendMode.Zero);    // (white x (1 - what's there): the negative)
            }
            else Log.Warn("superlaser impact frames: no Hidden/Internal-Colored shader: no inverted frames, spikes or flash");
            Shader ui = Shader.Find("UI/Default");
            if (ui != null) { red = Ui(ui, (int)ColorWriteMask.Red); blue = Ui(ui, (int)ColorWriteMask.Blue); }
            else Log.Warn("superlaser impact frames: no UI/Default shader: no chromatic aberration");
            var go = new GameObject("FFW impact frame");
            overlay = go.AddComponent<Camera>();
            overlay.cullingMask = 0;               // (it draws nothing of its own: only its command buffer)
            overlay.allowHDR = false; overlay.allowMSAA = false; overlay.useOcclusionCulling = false;
            overlay.enabled = false;
            cmd = new CommandBuffer { name = "FFW impact frame" };
            overlay.AddCommandBuffer(CameraEvent.AfterForwardAlpha, cmd);
            art = new Mesh { name = "FFW impact art" }; art.MarkDynamic(); flashMesh = new Mesh { name = "FFW flash" }; flashMesh.MarkDynamic();
            quadR = new Mesh { name = "FFW impact red" }; quadB = new Mesh { name = "FFW impact blue" }; quadS = new Mesh { name = "FFW shake" };
            auraR = new Mesh { name = "FFW aura red" }; auraB = new Mesh { name = "FFW aura blue" }; auraR.MarkDynamic(); auraB.MarkDynamic();
            bendMesh = new Mesh { name = "FFW beam bend" }; bendMesh.MarkDynamic();
            if (ui != null) { bendMat = Ui(ui, (int)ColorWriteMask.All); mix = Ui(ui, (int)ColorWriteMask.All); }
            quadM = new Mesh { name = "FFW impact scene" };
            return true;
        }

        static Material Gl(Shader gl, BlendMode src, BlendMode dst)
        {
            var m = new Material(gl) { hideFlags = HideFlags.HideAndDontSave };
            m.SetInt("_SrcBlend", (int)src); m.SetInt("_DstBlend", (int)dst);
            m.SetInt("_Cull", (int)CullMode.Off); m.SetInt("_ZWrite", 0); m.SetInt("_ZTest", (int)CompareFunction.Always);
            m.SetColor("_Color", Color.white);
            return m;
        }

        static Material Ui(Shader ui, int colorMask)
        {
            var m = new Material(ui) { hideFlags = HideFlags.HideAndDontSave };
            m.SetInt("_ColorMask", colorMask);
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
            Fade();
            shake = Time.timeScale > 0 ? Compute() : Vector3.zero;
            if (!Playing)
            {
                // shaking alone (too few dampeners): the overlay draws only the shake, over the scene
                if ((Shaking || Blazing || (Auras && Outside)) && Ready()) { Follow(); overlay.clearFlags = CameraClearFlags.Depth; overlay.enabled = true; }
                else if (overlay != null && overlay.enabled) overlay.enabled = false;
                return;
            }
            if (!Ready()) { stage = Stage.None; return; }
            Stage was = stage;
            if (stage == Stage.Flash)
            {
                if (Time.unscaledTime - flashAt >= FlashSeconds) { stage = Stage.Aberration; step = 0; lastFrame = Time.frameCount; }
            }
            else if (Time.frameCount != lastFrame)
            {
                if (lastFrame >= 0) step++;
                lastFrame = Time.frameCount;
                if (stage == Stage.Aberration) { if (step >= AberrationFrames) { stage = Stage.None; overlay.enabled = false; return; } }
                else if (step >= Frames.Length) { stage = Stage.Flash; flashAt = Time.unscaledTime; }
                else stage = Frames[step];
            }
            if (stage != was && stage != Stage.Aberration) Changed(was, stage);
            Follow();
            if (stage == Stage.Ink || stage == Stage.Swap)
            {
                Collect();
                // (with some of the scene to show through, it's kept first and the paper laid down after: Stages)
                overlay.clearFlags = Through > 0.01f && mix != null ? CameraClearFlags.Depth : CameraClearFlags.SolidColor;
                overlay.backgroundColor = stage == Stage.Ink ? Color.white : Color.black;
            }
            else overlay.clearFlags = CameraClearFlags.Depth;     // (over the scene, not instead of it)
            overlay.enabled = true;
        }

        // The frame's drawing, built as the overlay renders (after the camera and its shake are set).
        void Build(Camera c)
        {
            cmd.Clear();
            float w = c.pixelWidth, h = c.pixelHeight;
            Matrix4x4 screen = Matrix4x4.Ortho(0, w, 0, h, 0, 1);
            if (Playing) Stages(c, w, h, screen);
            else if (Auras) DrawAuras(c, w, h, screen);
            if (Blazing) DrawBlaze(w, h, screen);
            if (Shaking) Shake(c, w, h, screen);
        }

        // The whole picture moved by this frame's shake: the yaw and pitch as a shift (as far as they'd turn the view),
        // the roll as a turn, enlarged enough to cover the screen.
        void Shake(Camera c, float w, float h, Matrix4x4 screen)
        {
            int iw = Mathf.Max(1, (int)w), ih = Mathf.Max(1, (int)h);
            if (grabShake == null || grabShake.width != iw || grabShake.height != ih)
            {
                if (grabShake != null) { grabShake.Release(); Destroy(grabShake); }
                grabShake = new RenderTexture(iw, ih, 0, RenderTextureFormat.ARGB32) { name = "FFW screen shake" };
            }
            float perDeg = h / (2 * Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad)) * Mathf.Deg2Rad;
            Vector2 off = new Vector2(shake.y, shake.x) * perDeg;
            float roll = shake.z * Mathf.Deg2Rad, cos = Mathf.Cos(roll), sin = Mathf.Sin(roll);
            float scale = 1 + 2 * Mathf.Max(Mathf.Abs(off.x) / w, Mathf.Abs(off.y) / h) + Mathf.Abs(sin) * 1.2f + 0.01f;
            Vector2 mid = new Vector2(w / 2 + off.x, h / 2 + off.y);
            Vector2 ax = new Vector2(cos, sin) * (w / 2 * scale), ay = new Vector2(-sin, cos) * (h / 2 * scale);
            Vector2[] corner = { mid - ax - ay, mid + ax - ay, mid + ax + ay, mid - ax + ay };
            quadS.vertices = new[] { (Vector3)corner[0] + Vector3.forward * -0.5f, (Vector3)corner[1] + Vector3.forward * -0.5f, (Vector3)corner[2] + Vector3.forward * -0.5f, (Vector3)corner[3] + Vector3.forward * -0.5f };
            quadS.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            quadS.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            quadS.triangles = new[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 };     // (both ways round: never culled)
            quadS.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);
            cmd.Blit(BuiltinRenderTextureType.CurrentActive, grabShake);
            cmd.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
            cmd.ClearRenderTarget(true, false, Color.clear);
            whole.mainTexture = grabShake;
            cmd.SetViewProjectionMatrices(Matrix4x4.identity, screen);
            cmd.DrawMesh(quadS, Matrix4x4.identity, whole);
        }

        void Stages(Camera c, float w, float h, Matrix4x4 screen)
        {
            switch (stage)
            {
                case Stage.Invert:
                    if (invert == null) return;
                    pen.Begin(); pen.Quad(new Vector2(-10, -10), new Vector2(w + 10, -10), new Vector2(w + 10, h + 10), new Vector2(-10, h + 10), Color.white); pen.To(art);
                    cmd.SetViewProjectionMatrices(Matrix4x4.identity, screen);
                    cmd.DrawMesh(art, Matrix4x4.identity, invert);
                    return;
                case Stage.Flash:
                    if (ink == null) return;
                    float k = Mathf.Clamp01((Time.unscaledTime - flashAt) / FlashSeconds), a = (1 - k) * (1 - k) * Mathf.Lerp(0.25f, 1, intensity);
                    pen.Begin(); pen.Quad(new Vector2(-10, -10), new Vector2(w + 10, -10), new Vector2(w + 10, h + 10), new Vector2(-10, h + 10), new Color(1, 1, 1, a)); pen.To(art);
                    cmd.SetViewProjectionMatrices(Matrix4x4.identity, screen);
                    cmd.DrawMesh(art, Matrix4x4.identity, ink);
                    return;
                case Stage.Aberration:
                    Aberration(c, w, h, screen);
                    return;
            }
            // Ink or Swap: the ship and beams in one ink over the paper, sharp spikes in from the screen's edges, shards
            // along the beam
            Color inkC = stage == Stage.Ink ? Color.black : Color.white;
            bool through = Through > 0.01f && mix != null;
            if (through)
            {
                Grab(w, h);
                cmd.Blit(BuiltinRenderTextureType.CurrentActive, grab);
                cmd.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
                cmd.ClearRenderTarget(true, true, stage == Stage.Ink ? Color.white : Color.black);
            }
            cmd.SetViewProjectionMatrices(c.worldToCameraMatrix, c.projectionMatrix);
            fill.color = inkC;
            foreach (Renderer r in shipShapes) Draw(r, fill);
            foreach (Renderer r in beamShapes) Draw(r, fill);
            if (ink == null) { if (through) Mix(w, h, screen); return; }
            var rnd = new System.Random(step * 7919 + Time.frameCount * 31);
            float diag = Mathf.Sqrt(w * w + h * h);
            Vector3 sp = c.WorldToScreenPoint(root);
            Vector2 p = sp.z > 0 ? new Vector2(sp.x, sp.y) : new Vector2(w / 2, h / 2);
            Vector3 sq = c.WorldToScreenPoint(root + rootDir * 100);
            Vector2 d = sq.z > 0 && sp.z > 0 ? new Vector2(sq.x - sp.x, sq.y - sp.y) : Vector2.up;
            d = d.sqrMagnitude > 1 ? d.normalized : Vector2.up;
            float px = sp.z > 0 ? beamWidth / (2 * sp.z * Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad)) * h : 8;
            px = Mathf.Clamp(px, 6, diag * 0.12f);
            pen.Begin();
            if (burst)
            {
                // a blast: a disc where it is (off screen: in the middle), a few thin spikes out of it
                float rad = Mathf.Clamp(px * 0.5f, 10, diag * 0.15f);
                const int Sides = 28;
                for (int i = 0; i < Sides; i++)
                {
                    float a0 = 2 * Mathf.PI * i / Sides, a1 = 2 * Mathf.PI * (i + 1) / Sides;
                    pen.Quad(p, p, p + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * rad, p + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * rad, inkC);
                }
                for (int i = 0; i < 6; i++)
                {
                    float a = (float)rnd.NextDouble() * 2 * Mathf.PI;
                    Vector2 dd = new Vector2(Mathf.Cos(a), Mathf.Sin(a)), tip = p + dd * (rad + diag * (0.05f + 0.15f * (float)rnd.NextDouble()));
                    float wid = rad * (0.05f + 0.09f * (float)rnd.NextDouble());
                    pen.Quad(p - Side(dd) * wid, p + Side(dd) * wid, tip, tip, inkC);
                }
                EdgeSpikes(pen, rnd, p, w, h, diag, inkC);
            }
            else
            {
                // the main beam, bold
                Vector2 far = p + d * diag * 1.5f;
                pen.Quad(p - Side(d) * px * 0.5f, p + Side(d) * px * 0.5f, far + Side(d) * px * 0.2f, far - Side(d) * px * 0.2f, inkC);
                EdgeSpikes(pen, rnd, p, w, h, diag, inkC);
                Shards(pen, rnd, p, d, px, diag, inkC);
            }
            pen.To(art);
            cmd.SetViewProjectionMatrices(Matrix4x4.identity, screen);
            cmd.DrawMesh(art, Matrix4x4.identity, ink);
            if (through) Mix(w, h, screen);
        }

        // The scene as it was, laid faintly over the ink.
        void Mix(float w, float h, Matrix4x4 screen)
        {
            mix.mainTexture = grab;
            mix.SetColor("_Color", new Color(1, 1, 1, Through));
            Screen(quadM, w, h, 1);
            cmd.SetViewProjectionMatrices(Matrix4x4.identity, screen);
            cmd.DrawMesh(quadM, Matrix4x4.identity, mix);
        }

        // The screen copied, and its red drawn a little bigger and its blue a little smaller (about the middle): the colours
        // pulled apart towards the edges, less each frame.
        void Aberration(Camera c, float w, float h, Matrix4x4 screen)
        {
            if (red == null || blue == null) return;
            int iw = Mathf.Max(1, (int)w), ih = Mathf.Max(1, (int)h);
            if (grab == null || grab.width != iw || grab.height != ih)
            {
                if (grab != null) { grab.Release(); Destroy(grab); }
                grab = new RenderTexture(iw, ih, 0, RenderTextureFormat.ARGB32) { name = "FFW impact aberration" };
            }
            float k = step / (float)AberrationFrames, s = AberrationShare * intensity * fringe * (1 - k) * (1 - k);
            if (s < 0.0005f) return;
            cmd.Blit(BuiltinRenderTextureType.CurrentActive, grab);
            cmd.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
            red.mainTexture = grab; blue.mainTexture = grab;
            cmd.SetViewProjectionMatrices(Matrix4x4.identity, screen);
            Screen(quadR, w, h, 1 + s * 2); cmd.DrawMesh(quadR, Matrix4x4.identity, red);
            Screen(quadB, w, h, 1 - s * 2); cmd.DrawMesh(quadB, Matrix4x4.identity, blue);
        }

        // (a quad over the screen, its picture scaled about the middle; each channel has its own, as meshes are drawn
        // only when the buffer runs)
        static void Screen(Mesh m, float w, float h, float scale)
        {
            float cx = w / 2, cy = h / 2, hw = w / 2 * scale, hh = h / 2 * scale;
            m.vertices = new[] { new Vector3(cx - hw, cy - hh, -0.5f), new Vector3(cx + hw, cy - hh, -0.5f), new Vector3(cx + hw, cy + hh, -0.5f), new Vector3(cx - hw, cy + hh, -0.5f) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);
        }

        void Draw(Renderer r, Material m)
        {
            if (r == null || !r.enabled) return;
            int n = r is LineRenderer || r is TrailRenderer ? 1 : Mathf.Max(1, r.sharedMaterials.Length);
            for (int i = 0; i < n; i++) cmd.DrawRenderer(r, m, i);
        }

        static Vector2 Side(Vector2 d) => new Vector2(-d.y, d.x);
        static float R(System.Random rnd, float a, float b) => a + (float)rnd.NextDouble() * (b - a);

        // Sharp black spikes in from the screen's edges towards where the beam fires, the middle left clear.
        static void EdgeSpikes(Ink pen, System.Random rnd, Vector2 p, float w, float h, float diag, Color inkC)
        {
            for (int i = 0; i < 110; i++)
            {
                float a = R(rnd, 0, Mathf.PI * 2);
                Vector2 u = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                // how far out the screen's edge is that way, so every spike starts off the screen
                float tx = Mathf.Abs(u.x) > 1e-4f ? Mathf.Max((-p.x) / u.x, (w - p.x) / u.x) : float.MaxValue;
                float ty = Mathf.Abs(u.y) > 1e-4f ? Mathf.Max((-p.y) / u.y, (h - p.y) / u.y) : float.MaxValue;
                float edge = Mathf.Min(tx, ty);
                float inner = edge * R(rnd, 0.45f, 0.85f), outer = edge + 40;
                float wid = rnd.NextDouble() < 0.25f ? R(rnd, 8, 22) : R(rnd, 2, 7);
                pen.Tri(p + u * inner, p + u * outer + Side(u) * wid, p + u * outer - Side(u) * wid, inkC);
            }
        }

        // Dark shards streaming along both edges of the beam, thin and pointed, longest near where it leaves (but none
        // over the ball of light there), and a few short spikes round that.
        static void Shards(Ink pen, System.Random rnd, Vector2 p, Vector2 d, float px, float diag, Color inkC)
        {
            Vector2 side = Side(d);
            for (int i = 0; i < 26; i++)
            {
                float sgn = i % 2 == 0 ? 1 : -1;
                float start = R(rnd, px * 1.5f, px * 1.5f + diag * 0.5f), len = R(rnd, diag * 0.06f, diag * 0.3f) * (1 - 0.5f * Mathf.Clamp01(start / (diag * 0.5f)));
                float taper = 1 - 0.6f * Mathf.Clamp01(start / diag);    // (the beam narrows away)
                float off = (px * 0.5f * taper + R(rnd, 1, 10)) * sgn, wid = R(rnd, 2, 7);
                Vector2 a = p + d * start + side * off, b = a + d * len + side * sgn * R(rnd, -3, 8);
                Vector2 m = Vector2.Lerp(a, b, R(rnd, 0.3f, 0.6f)) + side * sgn * wid;
                pen.Tri(a, m, b, new Color(inkC.r, inkC.g, inkC.b, 0.95f));
                pen.Tri(a, b, m - side * sgn * wid * 0.6f, new Color(inkC.r, inkC.g, inkC.b, 0.95f));
            }
            for (int i = 0; i < 5; i++)
            {
                float sgn = i % 2 == 0 ? 1 : -1;
                Vector2 u = (side * sgn * R(rnd, 0.4f, 1) - d * R(rnd, 0.1f, 0.9f)).normalized;
                Vector2 a = p + side * sgn * px * 0.6f, b = a + u * R(rnd, px * 0.6f, px * 1.5f + 14);
                pen.Tri(a - d * 2, a + d * 2, b, new Color(inkC.r, inkC.g, inkC.b, 0.9f));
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
            if (grab != null) { grab.Release(); Destroy(grab); }
            if (grabShake != null) { grabShake.Release(); Destroy(grabShake); }
            foreach (UnityEngine.Object o in new UnityEngine.Object[] { fill, whole, ink, invert, red, blue, art, flashMesh, quadR, quadB, quadS, auraR, auraB, bendMesh, bendMat, mix, quadM }) if (o != null) Destroy(o);
            if (instance == this) instance = null;
        }

        void Awake() { GameEvents.onGameSceneLoadRequested.Add(OnScene); }
        void OnScene(GameScenes s) { GameEvents.onGameSceneLoadRequested.Remove(OnScene); Destroy(gameObject); }
    }
}
