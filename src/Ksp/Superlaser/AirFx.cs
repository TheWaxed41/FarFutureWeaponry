using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace FarFutureWeaponry
{
    /// <summary>
    /// What a superlaser beam does to the air it goes through (3.8.0):
    ///  - rings of disturbed air pushed out along it from where it leaves the ship (or the dish's focus), growing and
    ///    fading as they go, more of them and brighter in thicker air and with more power. They're kept in the body's
    ///    frame: the air stays where it is as the ship moves.
    ///  - with BDNukes, the clouds part along it (BDNukes' own cloud clearing, asked at points along its way through the
    ///    air every few seconds). (BDNukes' radiation fronts don't run in air, and its radiation there is fallout, so
    ///    the beam leaves none.)
    /// Call <see cref="Beam"/> every physics step a beam is out in the open.
    /// </summary>
    public class AirFx : MonoBehaviour
    {
        const float RingLife = 1.6f;
        const int MaxRings = 160;
        const float CloudEvery = 2.5f;
        const float CloudSpacing = 1800;     // m between cloud-clearing points along it
        const int MaxCloudPoints = 10;

        sealed class Ring
        {
            public GameObject Go; public Material Mat;
            public Transform Frame; public Vector3 Local, Dir;   // where it started and which way it goes, in the body's frame
            public float Born, Speed, R0, R1, Len, Bright; public Color Colour;
        }
        sealed class Source { public float NextRing, NextCloud; public float Seen; }

        static AirFx instance;
        readonly List<Ring> rings = new List<Ring>(), spare = new List<Ring>();
        readonly Dictionary<object, Source> sources = new Dictionary<object, Source>();
        static Mesh torus;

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

        /// <summary>A beam out in the open this step, from <paramref name="from"/> to <paramref name="to"/>
        /// (<paramref name="hit"/>: it ends on something there).</summary>
        public static void Beam(object key, Vector3 from, Vector3 to, float width, double power, Color colour, bool hit, bool main)
        {
            CelestialBody body = FlightGlobals.currentMainBody;
            if (key == null || body == null || !body.atmosphere) return;
            float air = Air(from, body);
            float airEnd = Air(to, body);
            if (air < 0.003f && airEnd < 0.003f) return;
            AirFx fx = Get(); if (fx == null) return;
            if (!fx.sources.TryGetValue(key, out Source src)) fx.sources[key] = src = new Source();
            src.Seen = Time.time;
            float len = Vector3.Distance(from, to);
            if (len < 1) return;
            Vector3 dir = (to - from) / len;
            float strength = Mathf.Clamp01(Mathf.Log10(Mathf.Max((float)power, 10)) / 6);   // 1 at a million power
            // rings, out of its source along it
            if (air > 0.003f && Time.time >= src.NextRing)
            {
                src.NextRing = Time.time + Mathf.Lerp(0.45f, 0.07f, Mathf.Sqrt(air) * strength) * Random.Range(0.85f, 1.15f);
                float speed = Mathf.Clamp(len / 1.2f, 40, main ? 900 : 250);
                float r0 = Mathf.Max(width * 1.2f, 0.6f), r1 = r0 * Mathf.Lerp(3, 7, strength) + (main ? 6 : 1);
                fx.AddRing(body, from + dir * Mathf.Min(len * 0.03f, r0), dir, speed, r0, r1, len, Mathf.Lerp(0.25f, 0.9f, Mathf.Sqrt(air)) * Mathf.Lerp(0.5f, 1, strength), colour);
            }
            if (!BdNukes.Present) return;
            // the clouds part along its way through the air
            if (Time.time >= src.NextCloud)
            {
                src.NextCloud = Time.time + CloudEvery;
                float radius = Mathf.Clamp(400 + Mathf.Sqrt((float)power) * (main ? 3 : 1), 400, main ? 6000 : 1500);
                int n = Mathf.Clamp(Mathf.CeilToInt(len / CloudSpacing), 1, MaxCloudPoints);
                for (int i = 0; i <= n; i++)
                {
                    Vector3 p = from + dir * (len * i / n);
                    if (Air(p, body) < 0.003f) continue;
                    BdNukes.ClearAt(body, p, radius, Mathf.Lerp(90, 240, strength));
                }
            }
        }

        void AddRing(CelestialBody body, Vector3 at, Vector3 dir, float speed, float r0, float r1, float len, float bright, Color c)
        {
            if (rings.Count >= MaxRings) Free(rings[0], 0);
            Ring r = spare.Count > 0 ? spare[spare.Count - 1] : null;
            if (r != null) spare.RemoveAt(spare.Count - 1);
            else
            {
                r = new Ring();
                r.Mat = Visuals.Additive(Texture2D.whiteTexture, Color.white);
                r.Go = new GameObject("FFW superlaser air ring");
                r.Go.AddComponent<MeshFilter>().sharedMesh = torus != null ? torus : (torus = Torus(40, 10, 0.16f));
                var mr = r.Go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = r.Mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            }
            r.Frame = body.transform;
            r.Local = r.Frame.InverseTransformPoint(at); r.Dir = r.Frame.InverseTransformDirection(dir);
            r.Born = Time.time; r.Speed = speed; r.R0 = r0; r.R1 = r1; r.Len = len; r.Bright = bright;
            // (the air's light, a little of the beam's colour)
            r.Colour = Color.Lerp(new Color(0.85f, 0.9f, 1f), c, 0.3f);
            r.Go.SetActive(true);
            rings.Add(r);
        }

        void Free(Ring r, int i)
        {
            rings.RemoveAt(i);
            if (r.Go != null) { r.Go.SetActive(false); spare.Add(r); }
        }

        void LateUpdate()
        {
            for (int i = rings.Count - 1; i >= 0; i--)
            {
                Ring r = rings[i];
                float t = Time.time - r.Born, k = t / RingLife;
                if (r.Go == null || r.Frame == null || k >= 1 || r.Speed * t > r.Len) { Free(r, i); continue; }
                Vector3 dir = r.Frame.TransformDirection(r.Dir);
                r.Go.transform.position = r.Frame.TransformPoint(r.Local) + dir * (r.Speed * t);
                r.Go.transform.rotation = Quaternion.FromToRotation(Vector3.up, dir);
                float e = 1 - Mathf.Pow(1 - k, 3);      // fast out, then slowing
                r.Go.transform.localScale = Vector3.one * Mathf.Lerp(r.R0, r.R1, e);
                float a = r.Bright * Mathf.SmoothStep(0, 1, Mathf.Min(1, k * 8)) * (1 - k) * (1 - k);
                // (and fading as it nears the end of the beam)
                a *= Mathf.Clamp01((r.Len - r.Speed * t) / Mathf.Max(r.Len * 0.15f, 1));
                r.Mat.SetColor("_TintColor", new Color(r.Colour.r * a, r.Colour.g * a, r.Colour.b * a, a * 0.5f));
            }
            // forget beams not seen for a while
            if (Time.frameCount % 120 == 0)
            {
                var gone = new List<object>();
                foreach (var kv in sources) if (Time.time - kv.Value.Seen > 30) gone.Add(kv.Key);
                foreach (object o in gone) sources.Remove(o);
            }
        }

        // A torus round Y (major radius 1): brightest on its outer side, soft towards its inner edge, so seen from any
        // side it reads as a ring of disturbed air rather than a solid hoop.
        static Mesh Torus(int major, int minor, float tube)
        {
            var v = new List<Vector3>(); var col = new List<Color>(); var tri = new List<int>();
            for (int i = 0; i <= major; i++)
            {
                float a = i * Mathf.PI * 2 / major;
                Vector3 c = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                for (int j = 0; j <= minor; j++)
                {
                    float b = j * Mathf.PI * 2 / minor;
                    Vector3 n = c * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                    v.Add(c + n * tube);
                    float w = 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Cos(b));
                    col.Add(new Color(w, w, w, w));
                }
            }
            for (int i = 0; i < major; i++)
                for (int j = 0; j < minor; j++)
                {
                    int a0 = i * (minor + 1) + j, a1 = a0 + minor + 1;
                    tri.AddRange(new[] { a0, a1, a0 + 1, a0 + 1, a1, a1 + 1 });
                }
            var m = new Mesh { name = "FFW air ring" };
            m.SetVertices(v); m.SetColors(col); m.SetTriangles(tri, 0); m.RecalculateBounds();
            return m;
        }

        void Awake() { GameEvents.onGameSceneLoadRequested.Add(OnScene); }
        void OnScene(GameScenes s) { GameEvents.onGameSceneLoadRequested.Remove(OnScene); Destroy(gameObject); }
        void OnDestroy()
        {
            foreach (Ring r in rings) { if (r.Go != null) Destroy(r.Go); if (r.Mat != null) Destroy(r.Mat); }
            foreach (Ring r in spare) { if (r.Go != null) Destroy(r.Go); if (r.Mat != null) Destroy(r.Mat); }
            if (instance == this) instance = null;
        }
    }
}
