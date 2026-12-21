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
    ///    blown out round a beam in a manga panel. Once per firing. Bigger in thicker air and with more power.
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

        sealed class Ring
        {
            public GameObject Go, Go2; public Material Mat, Mat2;
            public Transform Frame; public Vector3 Local; public Quaternion Rot;    // where it is and how it lies, in the body's frame
            public float Born, R0, Grow, Bright, Spin;
        }
        sealed class Source { public float NextCloud; public float Seen; }

        static AirFx instance;
        readonly List<Ring> rings = new List<Ring>();
        readonly Dictionary<object, Source> sources = new Dictionary<object, Source>();
        static Mesh disc;
        static Texture2D cloudTex, cloudTex2;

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
            if (cloudTex == null) { cloudTex = CloudRing(1); cloudTex2 = CloudRing(2); }
            if (disc == null) disc = Disc();
            var r = new Ring();
            r.Mat = Visuals.AlphaBlended(cloudTex, Color.white);
            r.Mat2 = Visuals.AlphaBlended(cloudTex2, Color.white);
            r.Go = Part("FFW superlaser cloud ring", r.Mat);
            r.Go2 = Part("FFW superlaser cloud ring (inner)", r.Mat2);
            r.Frame = body.transform;
            r.Local = r.Frame.InverseTransformPoint(at);
            r.Rot = Quaternion.Inverse(r.Frame.rotation) * Quaternion.FromToRotation(Vector3.forward, dir) * Quaternion.AngleAxis(Random.Range(0, 360f), Vector3.forward);
            r.Born = Time.time; r.R0 = r0; r.Grow = Random.Range(1.6f, 2.1f); r.Bright = bright; r.Spin = Random.Range(-4f, 4f);
            rings.Add(r);
        }

        static GameObject Part(string name, Material m)
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = disc;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            return go;
        }

        void Kill(Ring r)
        {
            if (r.Go != null) Destroy(r.Go); if (r.Go2 != null) Destroy(r.Go2);
            if (r.Mat != null) Destroy(r.Mat); if (r.Mat2 != null) Destroy(r.Mat2);
        }

        void LateUpdate()
        {
            for (int i = rings.Count - 1; i >= 0; i--)
            {
                Ring r = rings[i];
                float t = Time.time - r.Born, k = t / RingLife;
                if (r.Go == null || r.Frame == null || k >= 1) { Kill(r); rings.RemoveAt(i); continue; }
                Vector3 at = r.Frame.TransformPoint(r.Local);
                Quaternion rot = r.Frame.rotation * r.Rot * Quaternion.AngleAxis(r.Spin * t, Vector3.forward);
                // spreading slowly outwards (fast at first, then hardly), fading as it goes
                float size = r.R0 * (1 + (r.Grow - 1) * (1 - Mathf.Exp(-t / 2.2f)));
                float a = r.Bright * Mathf.Clamp01(t / RingFadeIn) * Mathf.Pow(1 - k, 1.6f);
                r.Go.transform.SetPositionAndRotation(at, rot);
                r.Go.transform.localScale = Vector3.one * size;
                r.Go2.transform.SetPositionAndRotation(at, rot * Quaternion.AngleAxis(37, Vector3.forward));
                r.Go2.transform.localScale = Vector3.one * size * 0.82f;
                // (the particle shader doubles its tint: 0.5 is as drawn)
                Color sun = new Color(0.48f, 0.49f, 0.5f);
                r.Mat.SetColor("_TintColor", new Color(sun.r, sun.g, sun.b, a * 0.5f));
                r.Mat2.SetColor("_TintColor", new Color(sun.r * 0.86f, sun.g * 0.87f, sun.b * 0.9f, a * 0.35f));
            }
            if (Time.frameCount % 120 == 0)
            {
                var gone = new List<object>();
                foreach (var kv in sources) if (Time.time - kv.Value.Seen > 30) gone.Add(kv.Key);
                foreach (object o in gone) sources.Remove(o);
            }
        }

        // A flat square (radius 1, in XY, facing Z), seen from both sides.
        static Mesh Disc()
        {
            var m = new Mesh { name = "FFW cloud ring" };
            m.vertices = new[] { new Vector3(-1, -1, 0), new Vector3(1, -1, 0), new Vector3(1, 1, 0), new Vector3(-1, 1, 0) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };
            m.RecalculateBounds();
            return m;
        }

        // A ring of cloud: a band round the middle, its edges torn by noise, puffy and shaded white to grey.
        static Texture2D CloudRing(int seed)
        {
            const int N = 256;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "FFW cloud ring " + seed };
            var px = new Color32[N * N];
            float off = seed * 17.3f;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2 - 1, v = (y + 0.5f) / N * 2 - 1, rho = Mathf.Sqrt(u * u + v * v);
                    float ang = Mathf.Atan2(v, u);
                    // noise round the ring (on the circle, so it joins up) and across it
                    float cx = Mathf.Cos(ang) * 2.2f + off, cy = Mathf.Sin(ang) * 2.2f + off;
                    float n1 = Fbm(cx + rho * 3.1f, cy - rho * 2.7f, 5);
                    float n2 = Fbm(cx * 2.3f - rho * 5f, cy * 2.3f + rho * 4f + 9.1f, 4);
                    float centre = 0.68f + (n1 - 0.5f) * 0.22f, half = 0.13f + n2 * 0.12f;
                    float band = 1 - Mathf.Clamp01(Mathf.Abs(rho - centre) / half);
                    band = Mathf.SmoothStep(0, 1, band);
                    float puff = Mathf.Clamp01((n2 * 1.4f - 0.25f));
                    float alpha = Mathf.Clamp01(band * (0.35f + 0.9f * puff)) * Mathf.Clamp01((0.98f - rho) * 10);
                    // lit puffs white, the gaps between them grey
                    float shade = Mathf.Lerp(0.62f, 1f, Mathf.Clamp01(puff * 1.2f + band * 0.2f));
                    byte s = (byte)(shade * 255), a = (byte)(alpha * 255);
                    px[y * N + x] = new Color32(s, s, s, a);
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
