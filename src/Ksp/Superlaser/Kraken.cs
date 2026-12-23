using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using FarFutureWeaponry.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarFutureWeaponry
{
    /// <summary>
    /// The Kraken in Jool: out of the bursting gas, curled round the core; it opens out and swims round it in wide loops; it
    /// roars, swims off straight away from Kerbol, and jumps; its trail glows for ten minutes.
    /// <para>How it moves: <see cref="KrakenSwim"/>, on another thread, a few steps ahead; what it does and when:
    /// <see cref="KrakenShow"/>. Its limbs' points go to the graphics card in a small texture, which bends the one mesh
    /// (Kraken.shader). It's drawn into a picture of its own just before scaled space is, and that is put into the nebula at
    /// its depth (KrakenGas.shader).</para>
    /// It isn't a craft or a body: nothing in the game can touch it. Close to, it shakes a ship and pushes it along.
    /// </summary>
    internal sealed class Kraken
    {
        const double Unit = KrakenShow.Length;
        internal static bool Ready => FfwShaders.Kraken != null && FfwShaders.KrakenGas != null && File_ != null;
        static string file; static bool looked;
        static string File_
        {
            get
            {
                if (looked) return file;
                looked = true;
                string plugins = Path.GetDirectoryName(typeof(Kraken).Assembly.Location), p = Path.Combine(Path.GetDirectoryName(plugins), "Kraken", "kraken.bin");
                if (File.Exists(p)) file = p; else Log.Warn("superlaser: the Kraken's model is missing (" + p + ")");
                return file;
            }
        }

        // ---- Its model, read once, out of the way ----

        sealed class Built { public KrakenModel Model; public Vector3[] At, Out; public List<Vector4> How, Rest; public List<Vector2> Mat; }
        static Task<Built> reading; static Mesh mesh; static Task<Swimmer> first;
        /// <summary>Jool is struck: get everything slow done.</summary>
        internal static void Ahead()
        {
            if (!Ready) return;
            if (reading == null) { string p = File_; reading = Task.Run(() => Read(p)); }
            if (first == null) { Task<Built> r = reading; first = Task.Run(() => { KrakenRoute.Prepare(); return new Swimmer(r.Result.Model, 0); }); }
        }
        internal static void Quiet() { first = null; }

        static Built Read(string path)
        {
            KrakenModel m = KrakenModel.Read(File.ReadAllBytes(path)); int n = m.Corners; float[] d = m.Data;
            var b = new Built { Model = m, At = new Vector3[n], Out = new Vector3[n], How = new List<Vector4>(n), Rest = new List<Vector4>(n), Mat = new List<Vector2>(n) };
            for (int i = 0; i < n; i++)
            {
                b.At[i] = new Vector3(d[i], d[n + i], d[2 * n + i]); b.Out[i] = new Vector3(d[3 * n + i], d[4 * n + i], d[5 * n + i]);
                b.How.Add(new Vector4(d[6 * n + i], d[7 * n + i], d[8 * n + i], d[9 * n + i])); b.Rest.Add(new Vector4(d[10 * n + i], d[11 * n + i], d[12 * n + i], d[13 * n + i]));
                b.Mat.Add(new Vector2(d[14 * n + i], d[15 * n + i]));
            }
            return b;
        }
        static Mesh Shape(Built b)
        {
            if (mesh != null) return mesh;
            mesh = new Mesh { name = "FFW Kraken", hideFlags = HideFlags.HideAndDontSave, indexFormat = IndexFormat.UInt32 };
            mesh.vertices = b.At; mesh.normals = b.Out; mesh.SetUVs(0, b.How); mesh.SetUVs(1, b.Rest); mesh.SetUVs(2, b.Mat);
            mesh.subMeshCount = b.Model.Parts.Length;
            for (int i = 0; i < b.Model.Parts.Length; i++) mesh.SetTriangles(b.Model.Parts[i], i, false);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4);
            mesh.UploadMeshData(true);
            b.At = b.Out = null; b.How = b.Rest = null; b.Mat = null;
            return mesh;
        }

        // ---- Its swimming, a few steps ahead of what's drawn ----

        sealed class Swimmer
        {
            const int Most = 8;
            public readonly KrakenModel Model; readonly KrakenSwim swim;
            readonly List<KrakenSwim.Shape> steps = new List<KrakenSwim.Shape>(); readonly Stack<KrakenSwim.Shape> spare = new Stack<KrakenSwim.Shape>();
            Task task; volatile bool stopped; public volatile Exception Failed;

            public void Leave(KrakenRoute r) { if (swim.Route == null) swim.Route = r; }
            public Swimmer(KrakenModel m, double t, KrakenRoute r = null)
            {
                Model = m; swim = KrakenShow.Start(m, t, r); steps.Add(swim.Now()); Fill();
            }
            public void Stop() { stopped = true; }
            void Fill()
            {
                try
                {
                    while (!stopped)
                    {
                        KrakenSwim.Shape into;
                        lock (steps) { if (steps.Count >= Most) return; into = spare.Count > 0 ? spare.Pop() : null; }
                        swim.Step(); into = swim.Now(into);
                        lock (steps) steps.Add(into);
                    }
                }
                catch (Exception e) { Failed = e; }
            }
            /// <summary>The two steps either side of this moment (its own time), and how far between them it is. Not that far yet: as
            /// far as there is (and at is moved back).</summary>
            public bool At(ref double at, out KrakenSwim.Shape a, out KrakenSwim.Shape b, out float part)
            {
                int left;
                lock (steps)
                {
                    while (steps.Count > 2 && steps[1].Time <= at) { spare.Push(steps[0]); steps.RemoveAt(0); }
                    left = steps.Count; a = b = null; part = 0;
                    if (left >= 2)
                    {
                        a = steps[0]; b = steps[1]; at = Math.Max(a.Time, Math.Min(at, b.Time)); part = (float)((at - a.Time) / Math.Max(1e-9, b.Time - a.Time));
                    }
                }
                if (left < Most - 2 && (task == null || task.IsCompleted) && Failed == null) task = Task.Run((Action)Fill);
                return a != null;
            }
        }

        // ---- One Kraken ----

        readonly CelestialBody body; readonly Quaternion turned;     // (its path's frame, against the stars)
        Task<Swimmer> coming; Swimmer swim;
        double own = double.NaN, last; float lastReal;
        Texture2D nodes; readonly Material flesh, gas; readonly GameObject shell; CommandBuffer cmd;
        RenderTexture sharp, lit, far; int shownFrame = -10; bool said, failed;
        Vector3d at; Quaternion rot; float[] now; Vector3 lookL = Vector3.forward, lookR = Vector3.forward;
        double stroke;
        KrakenRoute route; double wentAt = double.NaN; Vector3d went;       // (how it leaves; when it did (s after the burst), and from where (Krakens, its path's frame))
        bool roared, jumped, rang, snapped, gone; GameObject lens, trail; Material lensMat, trailMat;

        public Kraken(CelestialBody b, Quaternion frame, Vector3 hitLocal)
        {
            body = b;
            // (its loops lie so that whoever fired sees it curled beside the core at first, then sees it come round)
            turned = Quaternion.FromToRotation(new Vector3(1.0f, -1.6f, 0.6f).normalized, (frame * hitLocal).normalized);
            flesh = new Material(FfwShaders.Kraken); gas = new Material(FfwShaders.KrakenGas) { renderQueue = 2996 };
            shell = GasGiant.Sphere("FFW Kraken", 10, gas); shell.SetActive(false);
        }

        /// <summary>Before scaled space is drawn: t s after the burst. (The cloud: how it lies, how big it is (m), whether there's any left.)</summary>
        public void Draw(double t, Camera cam, Quaternion cloudRot, double cloudSize, bool inGas)
        {
            shell.SetActive(false);
            if (lens != null) lens.SetActive(false); if (trail != null) trail.SetActive(false);
            if (failed) { GasGiant.Hum(0, at, Unit); return; }
            try
            {
                Quaternion way = (Quaternion)Planetarium.Rotation * turned;
                if (route == null)
                {
                    route = new KrakenRoute(FromVector(Quaternion.Inverse(way) * -PlanetKill.SunFrom(body.position)));
                    if (t > KrakenShow.Left(route) - 0.5) { Gone(KrakenShow.Left(route), route.Way(KrakenShow.Gone(KrakenShow.Own(KrakenShow.Left(route)), route))); own = KrakenShow.Own(t); last = t; }
                }
                if (!gone) Show(t, cam, cloudRot, cloudSize, inGas); else { own += Math.Max(0, t - last); last = t; }
                Jump(way, cam); Trail(t, way, cam);
                GasGiant.Hum(gone || swim == null ? 0 : (float)KrakenShow.Hum(own - KrakenShow.Own(0), own - route.Jumps), at, Unit);
            }
            catch (Exception e) { failed = true; Log.Warn("superlaser: the Kraken can't be drawn: " + e); }
        }

        void Show(double t, Camera cam, Quaternion cloudRot, double cloudSize, bool inGas)
        {
            if (swim == null)
            {
                if (coming == null)
                {
                    Ahead();
                    if (t < 1 && first != null) coming = first; else { Task<Built> r = reading; double when = t; KrakenRoute leave = route; coming = Task.Run(() => new Swimmer(r.Result.Model, when, leave)); }
                    first = null; own = KrakenShow.Own(t); last = t; lastReal = Time.realtimeSinceStartup;
                }
                if (!coming.IsCompleted) return;
                if (coming.IsFaulted) { failed = true; Log.Warn("superlaser: the Kraken's model can't be used: " + coming.Exception); return; }
                swim = coming.Result; swim.Leave(route); Shape(reading.Result);
            }
            if (swim.Failed != null) { failed = true; Log.Warn("superlaser: the Kraken stopped swimming: " + swim.Failed); return; }
            // (on fast time it swims at most 4 times as fast)
            float real = Time.realtimeSinceStartup; double dt = t - last; last = t;
            own += Math.Max(0, Math.Min(dt, 4 * Math.Min(real - lastReal, 0.1f))); lastReal = real;
            if (!swim.At(ref own, out KrakenSwim.Shape a, out KrakenSwim.Shape b, out float part)) return;
            double since = own - KrakenShow.Own(0), j = own - route.Jumps; stroke = j > 0 ? 1 : KrakenShow.Stroke(own);
            Voice(since, j);
            Moments(j);

            Quaternion way = (Quaternion)Planetarium.Rotation * turned;
            V3 p = a.At + (b.At - a.At) * part, z = (a.Z + (b.Z - a.Z) * part).Normalized, y = (a.Y + (b.Y - a.Y) * part).Normalized;
            at = body.position + (Vector3d)(way * ToVector(p)) * Unit; rot = Quaternion.LookRotation(way * ToVector(z), way * ToVector(y));
            Points(a, b, part);
            if (j >= KrakenShow.Snap + 0.1) { Gone(t - (j - KrakenShow.Snap), p); return; }
            float drawn = j > 0 ? (float)KrakenShow.Stretch(j) : 1, there = j > 0 ? (float)KrakenShow.Stays(j) : 1;
            double roar = (own - route.Roars) / KrakenSwim.Burst;       // (it lights up as it roars, and as it gathers itself)
            float more = j > 0 ? (float)KrakenShow.Surge(j) : roar > 0 && roar < 1.3 ? 0.9f * (float)Math.Sin(Math.PI * roar / 1.3) : 0;

            Vector3 here = ScaledSpace.LocalToScaledSpace(at), eye = cam.transform.position; float size = (float)(Unit * ScaledSpace.InverseScaleFactor), away = (here - eye).magnitude;
            shownFrame = Time.frameCount;
            // (out of sight, or too small to see)
            if (away > 2 * drawn * size && (Vector3.Angle(here - eye, cam.transform.forward) - Mathf.Asin(Mathf.Min(1, 1.7f * drawn * size / away)) * Mathf.Rad2Deg > cam.fieldOfView * 0.5f * Mathf.Sqrt(1 + cam.aspect * cam.aspect) || size / away < GasGiant.PixelOf(cam))) return;

            Quaternion back = Quaternion.Inverse(rot); Vector3 from = back * (eye - here) / size;
            Matrix4x4 view = cam.worldToCameraMatrix, proj = cam.projectionMatrix;
            flesh.SetTexture("_Nodes", nodes); flesh.SetVector("_NodesSize", new Vector4(nodes.width, nodes.height)); flesh.SetTexture("_Noise", GasGiant.Noise);
            flesh.SetMatrix("_ToClip", GL.GetGPUProjectionMatrix(proj, true) * view * Matrix4x4.TRS(here, rot, Vector3.one * size));
            flesh.SetVector("_Body", new Vector4(Mathf.Lerp(a.Breath, b.Breath, part), Mathf.Lerp(a.BendX, b.BendX, part), Mathf.Lerp(a.BendY, b.BendY, part), b.Beat < a.Beat ? b.Beat : Mathf.Lerp(a.Beat, b.Beat, part)));
            flesh.SetVector("_Pulse", new Vector4(Mathf.Lerp(a.Heart, b.Heart, part), b.Pulse < a.Pulse ? b.Pulse : Mathf.Lerp(a.Pulse, b.Pulse, part), (float)(own % 1000), 0));
            flesh.SetVector("_From", from); flesh.SetVector("_SunDir", back * PlanetKill.SunFrom(at));
            flesh.SetFloat("_Light", 1); flesh.SetFloat("_There", there); flesh.SetVector("_Stretch", new Vector4(drawn, j > 0 ? (float)KrakenShow.Thin(j) : 1, more, 0)); flesh.SetFloat("_Eyes", 1);
            // it watches the ship (or whoever looks on)
            Vessel ship = HighLogic.LoadedSceneIsFlight ? FlightGlobals.ActiveVessel : null;
            Vector3 seen = ship != null ? back * (Vector3)((ship.CoMD - at) / Unit) : from;
            float follow = 1 - Mathf.Exp(-3 * Time.deltaTime);
            lookL = Vector3.Slerp(lookL, Look(-1, seen), follow); lookR = Vector3.Slerp(lookR, Look(1, seen), follow);
            flesh.SetVector("_LookL", lookL); flesh.SetVector("_LookR", lookR);
            GasGiant.Balls(flesh, body, true, at, rot, Unit, ScaledSpace.ScaledToLocalSpace(eye));

            Paint(cam);

            shell.transform.SetPositionAndRotation(here, Quaternion.identity); shell.transform.localScale = Vector3.one * size * 2.2f * drawn;
            gas.SetTexture("_Kraken", lit); gas.SetTexture("_KrakenFar", far); gas.SetMatrix("_ToPicture", proj * view);
            gas.SetVector("_Texel", new Vector4(1f / lit.width, 1f / lit.height, from.magnitude, 0));
            gas.SetFloat("_InGas", inGas ? 1 : 0);
            float big = Mathf.Max((float)(cloudSize * ScaledSpace.InverseScaleFactor), 1e-6f);
            gas.SetMatrix("_ToCloud", Matrix4x4.TRS(ScaledSpace.LocalToScaledSpace(body.position), cloudRot, Vector3.one * big).inverse);
            gas.SetVector("_Seen", new Vector4(eye.x, eye.y, eye.z, size / big));
            shell.SetActive(true);
            if (!said) { said = true; Log.Info($"superlaser: the Kraken is out ({t:0} s after the burst; drawn at {lit.width} x {lit.height}, x{sharp.antiAliasing})"); }
        }
        /// <summary>What its nebula's drawn with (GasGiant sets both alike).</summary>
        internal Material Gas => gas;

        // ---- It leaves ----

        // Before it leaves: it calls, long and low; and every stroke is a rush of water, louder close to.
        double heard = double.NaN;
        void Voice(double since, double j)
        {
            double from = heard; heard = since;
            if (double.IsNaN(from) || since - from > 1 || j >= 0) return;       // (nothing's caught up with)
            for (int i = 0; i < KrakenShow.Calls.Length; i++)
                if (from < KrakenShow.Calls[i] && since >= KrakenShow.Calls[i]) GasGiant.Sound("krakenCall" + (i + 1), at, Unit, 1.1f, 1, 0, 1);
            double b = KrakenSwim.Burst;
            if (Math.Floor(KrakenShow.Own(from) / b) == Math.Floor(own / b)) return;
            Vessel v = HighLogic.LoadedSceneIsFlight ? FlightGlobals.ActiveVessel : null;
            float near = v != null ? (float)KrakenShow.Rush((v.CoMD - at).magnitude / Unit) : 0.3f; int n = (int)Math.Abs(Math.Floor(own / b)) % 3;
            GasGiant.Sound("krakenStroke", at, Unit, 0.9f * near, n == 0 ? 1 : n == 1 ? 0.92f : 1.06f, 0, 2);
        }

        // What happens once each, as it comes to it (not if the game was loaded later).
        void Moments(double j)
        {
            if (!roared && own >= route.Roars) { roared = true; if (own < route.Roars + 1) { GasGiant.Sound("joolRoar", at, Unit, 1.6f, 0.86f, 1); Log.Info("superlaser: the Kraken roars and leaves Jool"); } }
            if (!jumped && j >= -KrakenShow.WindUp) { jumped = true; if (j < 0) GasGiant.Sound("krakenWindUp", at, Unit, 1.5f, 1, 0, GasGiant.Winding); }
            // (the chime's set off by its going itself, not timed from the start: they can't come apart)
            if (!rang && j >= KrakenShow.Snap - KrakenShow.Soon) { rang = true; if (j < KrakenShow.Snap + 0.5) { GasGiant.Cut(); GasGiant.Sound("krakenJump", at, Unit, 1.5f, 1, 0, 4); } }
            if (j > 0 && j < KrakenShow.Snap && HighLogic.LoadedSceneIsFlight && !MapView.MapIsEnabled && FlightGlobals.ActiveVessel is Vessel v) ScreenFx.Rumble(v, (float)KrakenShow.Tremble(j) * Near(v));
            if (!snapped && j >= KrakenShow.Snap) { snapped = true; Shake(); }
        }
        // (all of it out to 12 of its lengths, then less and less)
        float Near(Vessel v) => Mathf.Clamp01(12 / Mathf.Max(0.01f, (float)((v.CoMD - at).magnitude / Unit)));
        void Shake()
        {
            Vessel v = HighLogic.LoadedSceneIsFlight ? FlightGlobals.ActiveVessel : null; if (v == null) return;
            ScreenFx.Jolt(Near(v));
        }
        // It's gone: nothing of it is kept but the place it went from.
        void Gone(double when, V3 from)
        {
            gone = true; wentAt = when; went = new Vector3d(from.X, from.Y, from.Z);
            swim?.Stop(); swim = null; now = null; Free(); shell.SetActive(false);
            Log.Info($"superlaser: the Kraken has jumped ({when:0} s after the burst, {from.Length:0.0} of its lengths from the core)");
        }

        // Space bent round it; the flash; the ripple.
        void Jump(Quaternion way, Camera cam)
        {
            if (route == null || double.IsNaN(own) || !gone && now == null || FfwShaders.KrakenJump == null) return;
            double j = own - route.Jumps; if (j <= 0 || j >= KrakenShow.Over) return;
            Vector3d mid = gone ? body.position + Spun(way) * Unit : at; float size = (float)(Unit * ScaledSpace.InverseScaleFactor);
            Vector3 here = ScaledSpace.LocalToScaledSpace(mid);
            if (Lens * size / Mathf.Max((here - cam.transform.position).magnitude, 1e-3f) < 2 * GasGiant.PixelOf(cam)) return;
            if (lens == null) { lensMat = new Material(FfwShaders.KrakenJump) { renderQueue = 3010 }; lens = GasGiant.Sphere("FFW Kraken's jump", 10, lensMat); }
            lens.transform.SetPositionAndRotation(here, Quaternion.identity); lens.transform.localScale = Vector3.one * size * Lens;
            lensMat.SetVector("_Bend", new Vector4((float)KrakenShow.Bend(j), (float)KrakenShow.Ripple(j), (float)KrakenShow.Rippling(j), (float)KrakenShow.Flash(j)));
            lensMat.SetFloat("_Unit", size); lensMat.SetFloat("_Pixel", GasGiant.PixelOf(cam));
            lens.SetActive(true);
        }
        const float Lens = 9;                       // (Krakens: how far round it the picture's bent)
        Vector3d Spun(Quaternion way) => (Vector3d)(way * (Vector3)went);

        void Trail(double t, Quaternion way, Camera cam)
        {
            double j = own - route.Jumps, age = gone ? t - wentAt : j - KrakenShow.Snap + 0.12;
            if (double.IsNaN(age) || age <= 0 || !gone && now == null || FfwShaders.KrakenTrail == null) return;
            float bright = (float)KrakenShow.Trail(age); if (bright < 0.002f) return;
            if (trail == null) { trailMat = new Material(FfwShaders.KrakenTrail) { renderQueue = 2998 }; trail = GasGiant.Sphere("FFW Kraken's trail", 10, trailMat, Cord); }
            trail.transform.SetPositionAndRotation(ScaledSpace.LocalToScaledSpace(gone ? body.position + Spun(way) * Unit : at), Quaternion.LookRotation(way * ToVector(route.Ahead)));
            trail.transform.localScale = Vector3.one * (float)(Unit * ScaledSpace.InverseScaleFactor);
            trailMat.SetVector("_Trail", new Vector4(bright, (float)KrakenShow.TrailWhite(age), (float)KrakenShow.TrailWide(age), (float)age));
            trailMat.SetFloat("_Pixel", GasGiant.PixelOf(cam)); trailMat.SetFloat("_Length", (float)KrakenShow.TrailLength);
            trail.SetActive(true);
        }
        // A ribbon, in ever longer stretches; the shader turns it to face whoever looks.
        static Mesh cord;
        static Mesh Cord
        {
            get
            {
                if (cord != null) return cord;
                const int N = 256; var v = new Vector3[N * 2]; var q = new int[(N - 1) * 6];
                for (int i = 0; i < N; i++) { float s = (float)(0.3 * (Math.Pow(KrakenShow.TrailLength / 0.3 + 1, i / (N - 1.0)) - 1)); v[i * 2] = new Vector3(0, -1, s); v[i * 2 + 1] = new Vector3(0, 1, s); }
                for (int i = 0; i < N - 1; i++) { int o = i * 6, k = i * 2; q[o] = k; q[o + 1] = k + 1; q[o + 2] = k + 2; q[o + 3] = k + 1; q[o + 4] = k + 3; q[o + 5] = k + 2; }
                cord = new Mesh { name = "FFW Kraken's trail", hideFlags = HideFlags.HideAndDontSave, vertices = v, triangles = q };
                cord.bounds = new Bounds(new Vector3(0, 0, (float)KrakenShow.TrailLength / 2), new Vector3(2e4f, 2e4f, (float)KrakenShow.TrailLength));     // (from far off it's drawn wider than it is)
                return cord;
            }
        }

        static V3 FromVector(Vector3 v) => new V3(v.x, v.y, v.z);
        static Vector3 ToVector(V3 v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z);

        // Where an eye's pupil goes (in the eye's own frame, as it was modelled) to look there: as far round as it can.
        static Vector3 Look(int side, Vector3 there)
        {
            Vector3 z = new Vector3(side * 0.95f, -0.12f, 0.10f).normalized, x = Vector3.Cross(Vector3.forward, z).normalized, y = Vector3.Cross(z, x);
            Vector3 d = (there - new Vector3(side * 0.0475f, -0.004f, 0.015f)).normalized;
            return Vector3.RotateTowards(Vector3.forward, new Vector3(Vector3.Dot(d, x), Vector3.Dot(d, y), Vector3.Dot(d, z)), 0.6f, 0);
        }

        void Points(KrakenSwim.Shape a, KrakenSwim.Shape b, float part)
        {
            int L = swim.Model.Limbs.Length, N = swim.Model.Nodes;
            if (nodes == null)
            {
                nodes = new Texture2D(N, L * 2, TextureFormat.RGBAFloat, false, true) { name = "FFW Kraken limbs", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                now = new float[L * N * 3];
            }
            var px = nodes.GetRawTextureData<float>();
            for (int l = 0; l < L; l++)
                for (int k = 0; k < N; k++)
                {
                    int i = (l * N + k) * 3, q = (l * 2 * N + k) * 4, s = q + N * 4;
                    for (int c = 0; c < 3; c++) { now[i + c] = a.Points[i + c] + (b.Points[i + c] - a.Points[i + c]) * part; px[q + c] = now[i + c]; px[s + c] = a.Sides[i + c] + (b.Sides[i + c] - a.Sides[i + c]) * part; }
                }
            nodes.Apply(false);
        }

        // Its picture: its light, and how much shows through it; and how far off the nearest of it is.
        void Paint(Camera cam)
        {
            int w = Mathf.Max(16, cam.pixelWidth), h = Mathf.Max(16, cam.pixelHeight);
            if (sharp == null || sharp.width != w || sharp.height != h || !sharp.IsCreated())
            {
                Free();
                sharp = new RenderTexture(w, h, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { name = "FFW Kraken (sharp)", antiAliasing = h > 1500 ? 2 : 4, hideFlags = HideFlags.HideAndDontSave };
                lit = new RenderTexture(w, h, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { name = "FFW Kraken", useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave };
                far = new RenderTexture(w, h, 0, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear) { name = "FFW Kraken (how far)", filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
                sharp.Create(); lit.Create(); far.Create();
            }
            if (cmd == null) cmd = new CommandBuffer { name = "FFW Kraken" };
            cmd.Clear();
            cmd.SetRenderTarget(sharp); cmd.ClearRenderTarget(true, true, new Color(0, 0, 0, 1));
            // (the far side of its flesh, what's in it, its eyes, the near side, the glow round its eyes)
            cmd.DrawMesh(mesh, Matrix4x4.identity, flesh, 0, 0); cmd.DrawMesh(mesh, Matrix4x4.identity, flesh, 1, 1); cmd.DrawMesh(mesh, Matrix4x4.identity, flesh, 2, 2);
            cmd.DrawMesh(mesh, Matrix4x4.identity, flesh, 0, 3); cmd.DrawMesh(mesh, Matrix4x4.identity, flesh, 3, 4);
            cmd.Blit(sharp, lit); cmd.GenerateMips(lit);
            cmd.SetRenderTarget(far); cmd.ClearRenderTarget(false, true, new Color(1e9f, 0, 0, 0));
            cmd.DrawMesh(mesh, Matrix4x4.identity, flesh, 0, 5);
            RenderTexture was = RenderTexture.active;
            Graphics.ExecuteCommandBuffer(cmd);
            RenderTexture.active = was;
        }

        // ---- Close to a ship ----

        /// <summary>Each physics step: a ship it passes close to is shaken, and pushed along.</summary>
        public void Feel()
        {
            if (gone || now == null || shownFrame < Time.frameCount - 3) return;
            foreach (Vessel v in FlightGlobals.VesselsLoaded)
            {
                if (v == null || v.packed || v.vesselType == VesselType.SpaceObject) continue;
                Vector3d to = (v.CoMD - at) / Unit; if (to.sqrMagnitude > 9) continue;
                Vector3 p = Quaternion.Inverse(rot) * (Vector3)to, near = Vector3.zero; float least = float.MaxValue;
                for (int i = 0; i <= 10; i++) { var q = new Vector3(0, 0, -0.05f + 0.051f * i); float d = (p - q).magnitude - 0.06f; if (d < least) { least = d; near = q; } }
                int arms = 10 * swim.Model.Nodes * 3;       // (its arms and two long ones; its tendrils are too thin to feel)
                for (int i = 0; i < arms; i += 6) { var q = new Vector3(now[i], now[i + 1], now[i + 2]); float d = (p - q).magnitude - 0.02f; if (d < least) { least = d; near = q; } }
                float felt = (float)KrakenShow.Felt(Mathf.Max(0, least));
                if (v.isActiveVessel) Tell(least, felt);
                if (felt <= 0.001f) continue;
                float hard = felt * (0.35f + 0.65f * (float)stroke);
                if (!MapView.MapIsEnabled) ScreenFx.Rumble(v, felt * (0.5f + 0.5f * (float)stroke));
                // (away from it, and along with it, turning slowly over: the ship moves as one, so nothing breaks)
                Vector3 push = rot * ((p - near).normalized * 0.6f + Vector3.forward * 0.4f) * (float)(KrakenShow.PushMost * hard);
                Vector3 roll = Vector3.Cross(rot * Vector3.forward, push).normalized * (TurnMost * hard), mid = v.CoM;
                foreach (Part part in v.parts)
                    if (part != null && part.rb != null)
                    {
                        part.rb.AddForce(push + Vector3.Cross(roll, part.rb.worldCenterOfMass - mid), ForceMode.Acceleration);
                        part.rb.AddTorque(roll, ForceMode.Acceleration);
                    }
            }
        }

        const float TurnMost = 0.06f;       // rad/s²
        // In the log: how near it came each time it went by.
        float nearest = float.MaxValue, hardest; bool by;
        void Tell(float near, float felt)
        {
            if (felt > 0.001f) { by = true; nearest = Mathf.Min(nearest, near); hardest = Mathf.Max(hardest, felt); }
            else if (by) { by = false; Log.Info($"superlaser: the Kraken went by the ship, {Mathf.Max(0, nearest) * Unit / 1000:N0} km off at the nearest (felt {hardest * 100:0}%)"); nearest = float.MaxValue; hardest = 0; }
        }

        void Free()
        {
            foreach (RenderTexture r in new[] { sharp, lit, far }) if (r != null) { r.Release(); UnityEngine.Object.Destroy(r); }
            sharp = lit = far = null;
        }
        public void Kill()
        {
            GasGiant.Hush(); swim?.Stop(); Free(); cmd?.Release(); cmd = null;
            if (shell != null) { shell.SetActive(false); UnityEngine.Object.Destroy(shell); }
            foreach (GameObject g in new[] { lens, trail }) if (g != null) { g.SetActive(false); UnityEngine.Object.Destroy(g); }
            foreach (UnityEngine.Object o in new UnityEngine.Object[] { flesh, gas, nodes, lensMat, trailMat }) if (o != null) UnityEngine.Object.Destroy(o);
        }
    }
}
