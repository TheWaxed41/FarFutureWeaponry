using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace FarFutureWeaponry
{
    /// <summary>
    /// What a superlaser's combined beam does to the air it goes through (3.8.0, reworked in 3.9.0):
    ///  - <see cref="Fired"/>: as it fires, a few rings of cloud form round it at points along its way through the air,
    ///    and stay where they are (in the body's frame), slowly spreading outwards as they fade, like the cloud rings
    ///    blown out round a beam in a manga panel. Once per firing. Bigger in thicker air and with more power. Each is a
    ///    lumpy torus of cloud puffs (camera-facing, lit from the sun's side, drawn back to front), so it has depth.
    ///  - <see cref="Beam"/>, every step it's on: with BDNukes, the clouds part along its path (BDNukes' own cloud
    ///    clearing, asked at points along its way through the air every few seconds). BDNukes' radiation fronts don't run
    ///    in air, and its radiation there is fallout, so the beam leaves none.
    /// Tributary beams do neither.
    /// </summary>
    public class AirFx : MonoBehaviour
    {
        const float RingLife = 7f, RingFadeIn = 0.25f;
        const int MaxRings = 40;
        const float CloudEvery = 2.5f;
        const float CloudSpacing = 1800;     // m between cloud-clearing points along it
        const int MaxCloudPoints = 10;

        sealed class Puff { public float Angle, Out, Up, Size, Shade, Turn; }
        sealed class Ring
        {
            public GameObject Go; public Material Mat; public Mesh Mesh;
            public Transform Frame; public Vector3 Local; public Quaternion Rot;    // where it is and how it lies, in the body's frame
            public float Born, R0, Grow, Bright, Spin;
            public readonly List<Puff> Puffs = new List<Puff>();
        }
        sealed class Source { public float NextCloud; public float Seen; }

        static AirFx instance;
        readonly List<Ring> rings = new List<Ring>();
        readonly Dictionary<object, Source> sources = new Dictionary<object, Source>();
        static Texture2D puffTex;
        readonly List<Vector3> mv = new List<Vector3>(); readonly List<Vector2> muv = new List<Vector2>(); readonly List<Color> mc = new List<Color>(); readonly List<int> mt = new List<int>();
        readonly List<int> order = new List<int>(); readonly List<float> dist = new List<float>();

        static AirFx Get()
        {
            if (instance != null) return instance;
            if (!HighLogic.LoadedSceneIsFlight) return null;
            instance = new GameObject("FFW superlaser air effects").AddComponent<AirFx>();
            return instance;
        }

        /// <summary>How thick the air is at a point, as a share of sea level on Kerbin (0 in vacuum).</summary>
        public static float Air(Vector3 at, CelestialBody body)
        {
            if (body == null || !body.atmosphere) return 0;
            if (body.GetAltitude(at) >= body.atmosphereDepth) return 0;
            double rho = FlightGlobals.getAtmDensity(FlightGlobals.getStaticPressure(at, body), FlightGlobals.getExternalTemperature(at, body), body);
            return Mathf.Clamp01((float)(rho / 1.225));
        }

        static float Strength(double power) => Mathf.Clamp01(Mathf.Log10(Mathf.Max((float)power, 10)) / 6);   // 1 at a million power

        /// <summary>The combined beam has just fired from <paramref name="from"/> along <paramref name="dir"/>: cloud rings
        /// round it, once.</summary>
        public static void Fired(Vector3 from, Vector3 dir, float length, float width, double power)
        {
            CelestialBody body = FlightGlobals.currentMainBody;
            if (body == null || !body.atmosphere || length < 1) return;
            AirFx fx = Get(); if (fx == null) return;
            dir = dir.normalized;
            float strength = Strength(power);
            // a ring near the focus, then further out, each further and bigger (25, 75, 225, 675, 2025 m), in the air
            for (int i = 0; i < 5; i++)
            {
                float d = 25 * Mathf.Pow(3, i) * Random.Range(0.85f, 1.15f);
                if (d > length) break;
                Vector3 at = from + dir * d;
                float air = Air(at, body);
                if (air < 0.003f) continue;
                float r0 = (width * 2.5f + 10 + d * 0.12f) * Mathf.Lerp(0.6f, 1.3f, strength);
                fx.AddRing(body, at, dir, r0, Mathf.Lerp(0.35f, 0.95f, Mathf.Sqrt(air)));
            }
        }

        /// <summary>The combined beam on this step, from <paramref name="from"/> to <paramref name="to"/>.</summary>
        public static void Beam(object key, Vector3 from, Vector3 to, double power)
        {
            if (!BdNukes.Present) return;
            CelestialBody body = FlightGlobals.currentMainBody;
            if (key == null || body == null || !body.atmosphere) return;
            if (Air(from, body) < 0.003f && Air(to, body) < 0.003f) return;
            AirFx fx = Get(); if (fx == null) return;
            if (!fx.sources.TryGetValue(key, out Source src)) fx.sources[key] = src = new Source();
            src.Seen = Time.time;
            float len = Vector3.Distance(from, to);
            if (len < 1 || Time.time < src.NextCloud) return;
            src.NextCloud = Time.time + CloudEvery;
            Vector3 dir = (to - from) / len;
            float strength = Strength(power);
            // the clouds part along its way through the air
            float radius = Mathf.Clamp(400 + Mathf.Sqrt((float)power) * 3, 400, 6000);
            int n = Mathf.Clamp(Mathf.CeilToInt(len / CloudSpacing), 1, MaxCloudPoints);
            for (int i = 0; i <= n; i++)
            {
                Vector3 p = from + dir * (len * i / n);
                if (Air(p, body) < 0.003f) continue;
                BdNukes.ClearAt(body, p, radius, Mathf.Lerp(90, 240, strength));
            }
        }

        void AddRing(CelestialBody body, Vector3 at, Vector3 dir, float r0, float bright)
        {
            if (rings.Count >= MaxRings) { Kill(rings[0]); rings.RemoveAt(0); }
            if (puffTex == null) puffTex = PuffTexture();
            var r = new Ring();
            r.Mat = Visuals.AlphaBlended(puffTex, new Color(0.5f, 0.5f, 0.5f, 0.5f));
            r.Go = new GameObject("FFW superlaser cloud ring");
            r.Mesh = new Mesh { name = "FFW cloud ring" }; r.Mesh.MarkDynamic();
            r.Go.AddComponent<MeshFilter>().sharedMesh = r.Mesh;
            var mr = r.Go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = r.Mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            r.Frame = body.transform;
            r.Local = r.Frame.InverseTransformPoint(at);
            r.Rot = Quaternion.Inverse(r.Frame.rotation) * Quaternion.FromToRotation(Vector3.forward, dir) * Quaternion.AngleAxis(Random.Range(0, 360f), Vector3.forward);
            r.Born = Time.time; r.R0 = r0; r.Grow = Random.Range(1.6f, 2.1f); r.Bright = bright; r.Spin = Random.Range(-3f, 3f);
            // puffs of cloud round a torus: a lumpy tube, thicker in places, with gaps here and there
            int n = Mathf.Clamp((int)(60 + r0 * 0.6f), 60, 140);
            float lump = Random.Range(0, 100f);
            for (int i = 0; i < n; i++)
            {
                float ang = (i + Random.Range(-0.4f, 0.4f)) * Mathf.PI * 2 / n;
                float thick = 0.55f + 0.9f * Fbm(Mathf.Cos(ang) * 1.8f + lump, Mathf.Sin(ang) * 1.8f + lump, 3);
                if (thick < 0.62f && Random.value < 0.6f) continue;      // (a gap)
                int layers = thick > 0.95f ? 3 : 2;
                for (int k = 0; k < layers; k++)
                {
                    Vector2 off = Random.insideUnitCircle * 0.16f * thick;
                    r.Puffs.Add(new Puff { Angle = ang + Random.Range(-0.03f, 0.03f), Out = off.x, Up = off.y * 0.7f, Size = Random.Range(0.13f, 0.24f) * thick, Shade = Random.Range(0.85f, 1.05f), Turn = Random.Range(0, 360f) });
                }
            }
            rings.Add(r);
        }

        void Kill(Ring r)
        {
            if (r.Go != null) Destroy(r.Go);
            if (r.Mat != null) Destroy(r.Mat);
            if (r.Mesh != null) Destroy(r.Mesh);
        }

        static readonly Guard eachGuard = new Guard("superlaser: the air round the beam");
        void LateUpdate() { if (eachGuard.On) try { Each(); eachGuard.Ok(); } catch (Exception e) { eachGuard.Failed(e); } }

        void Each()
        {
            Camera cam = FlightCamera.fetch != null ? FlightCamera.fetch.mainCamera : Camera.main;
            Vector3 sunAt = FlightGlobals.Bodies != null && FlightGlobals.Bodies.Count > 0 ? (Vector3)FlightGlobals.Bodies[0].position : Vector3.up * 1e12f;
            for (int i = rings.Count - 1; i >= 0; i--)
            {
                Ring r = rings[i];
                float t = Time.time - r.Born, k = t / RingLife;
                if (r.Go == null || r.Frame == null || cam == null || k >= 1) { Kill(r); rings.RemoveAt(i); continue; }
                Vector3 at = r.Frame.TransformPoint(r.Local);
                Quaternion rot = r.Frame.rotation * r.Rot * Quaternion.AngleAxis(r.Spin * t, Vector3.forward);
                // spreading slowly outwards (fast at first, then hardly), fading as it goes, the puffs swelling a little
                float size = r.R0 * (1 + (r.Grow - 1) * (1 - Mathf.Exp(-t / 2.2f)));
                float a = r.Bright * Mathf.Clamp01(t / RingFadeIn) * Mathf.Pow(1 - k, 1.6f);
                Vector3 sun = (sunAt - at).normalized, right = cam.transform.right, up = cam.transform.up, eye = cam.transform.position;
                Vector3 ax = rot * Vector3.right, ay = rot * Vector3.up, az = rot * Vector3.forward;
                // each puff a quad facing the camera, lit from the sun's side, drawn back to front
                int n = r.Puffs.Count;
                var pos = new Vector3[n];
                order.Clear(); dist.Clear();
                for (int j = 0; j < n; j++)
                {
                    Puff p = r.Puffs[j];
                    Vector3 radial = ax * Mathf.Cos(p.Angle) + ay * Mathf.Sin(p.Angle);
                    pos[j] = at + radial * size * (1 + p.Out) + az * size * p.Up;
                    order.Add(j); dist.Add((pos[j] - eye).sqrMagnitude);
                }
                order.Sort((x, y) => dist[y].CompareTo(dist[x]));
                mv.Clear(); muv.Clear(); mc.Clear(); mt.Clear();
                foreach (int j in order)
                {
                    Puff p = r.Puffs[j];
                    Vector3 radial = ax * Mathf.Cos(p.Angle) + ay * Mathf.Sin(p.Angle);
                    Vector3 lump = (radial * (1 + p.Out) + az * p.Up).normalized;
                    float lit = Mathf.Lerp(0.55f, 1.05f, 0.5f + 0.5f * Vector3.Dot(lump, sun)) * p.Shade;
                    float s = p.Size * size * (1 + 0.35f * k);
                    Quaternion spin = Quaternion.AngleAxis(p.Turn + t * 6, cam.transform.forward);
                    Vector3 rx = spin * right * s, ry = spin * up * s;
                    int v0 = mv.Count;
                    mv.Add(pos[j] - rx - ry); mv.Add(pos[j] + rx - ry); mv.Add(pos[j] + rx + ry); mv.Add(pos[j] - rx + ry);
                    muv.Add(new Vector2(0, 0)); muv.Add(new Vector2(1, 0)); muv.Add(new Vector2(1, 1)); muv.Add(new Vector2(0, 1));
                    var col = new Color(lit, lit, Mathf.Min(1, lit * 1.03f), a);
                    mc.Add(col); mc.Add(col); mc.Add(col); mc.Add(col);
                    mt.Add(v0); mt.Add(v0 + 1); mt.Add(v0 + 2); mt.Add(v0); mt.Add(v0 + 2); mt.Add(v0 + 3);
                }
                r.Mesh.Clear();
                r.Mesh.SetVertices(mv); r.Mesh.SetUVs(0, muv); r.Mesh.SetColors(mc); r.Mesh.SetTriangles(mt, 0, false);
                r.Mesh.bounds = new Bounds(at, Vector3.one * size * 4);
                r.Go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            }
            if (Time.frameCount % 120 == 0)
            {
                var gone = new List<object>();
                foreach (var kv in sources) if (Time.time - kv.Value.Seen > 30) gone.Add(kv.Key);
                foreach (object o in gone) sources.Remove(o);
            }
        }

        /// <summary>The soft, billowy puff texture (shared, made once).</summary>
        internal static Texture2D PuffTex => puffTex != null ? puffTex : (puffTex = PuffTexture());

        // A puff of cloud: a soft round blob with a billowy, torn edge, white.
        static Texture2D PuffTexture()
        {
            const int N = 128;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "FFW cloud puff" };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2 - 1, v = (y + 0.5f) / N * 2 - 1, rho = Mathf.Sqrt(u * u + v * v);
                    float n = Fbm(u * 2.6f + 5.3f, v * 2.6f + 1.7f, 5);
                    float edge = 0.62f + (n - 0.5f) * 0.55f;
                    float a = Mathf.Clamp01((edge - rho) / 0.28f);
                    a = Mathf.SmoothStep(0, 1, a) * Mathf.Lerp(0.7f, 1, n);
                    // a little darker low on it: shading inside the puff
                    float shade = Mathf.Lerp(0.82f, 1, Mathf.Clamp01(0.5f + v * 0.5f + (n - 0.5f)));
                    byte g = (byte)(shade * 255);
                    px[y * N + x] = new Color32(g, g, g, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        static float Fbm(float x, float y, int octaves)
        {
            float sum = 0, amp = 0.5f, norm = 0;
            for (int i = 0; i < octaves; i++) { sum += Noise(x, y) * amp; norm += amp; x *= 2.03f; y *= 2.03f; amp *= 0.5f; }
            return sum / norm;
        }

        static float Noise(float x, float y)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            float a = Hash(xi, yi), b = Hash(xi + 1, yi), c = Hash(xi, yi + 1), d = Hash(xi + 1, yi + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffffff) / (float)0xffffff;
            }
        }

        void Awake() { GameEvents.onGameSceneLoadRequested.Add(OnScene); }
        void OnScene(GameScenes s) { GameEvents.onGameSceneLoadRequested.Remove(OnScene); Destroy(gameObject); }
        void OnDestroy()
        {
            foreach (Ring r in rings) Kill(r);
            rings.Clear();
            if (instance == this) instance = null;
        }
    }
}
