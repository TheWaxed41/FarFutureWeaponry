using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// A planet's air pushed aside where the superlaser's beam goes through it: a hole in the haze and clouds, the ground
    /// (or space) clear through it, the air heaped up in a billowing ring round it, glowing hot at its edge at first. It
    /// spreads while the beam's on, then closes.
    /// <para>It works whatever draws the air (KSP, Scatterer, EVE): one patch, drawn just before any atmosphere, keeps the
    /// picture without it; a second, drawn after them all, puts that back inside the hole. In scaled space while the planet
    /// is drawn there, in the flight scene once its terrain is. Without the shaders (the bundle): no hole.</para>
    /// </summary>
    internal static class AirHoles
    {
        // Scaled space: Scatterer's atmospheres start at 2899, its and EVE's last at about 2999. In the flight scene
        // Scatterer's haze and EVE's volumetric clouds are laid on once everything up to 2500 is drawn, the sky at 2998.
        const int BeforeFar = 2890, BeforeNear = 2500, After = 3060;
        const float CloseSeconds = 25;

        sealed class Hole
        {
            public string Body; public Vector3 Local; public float Strength, Hold, Born, Widest, Patch; public bool Doomed;
            public GameObject Go; public MeshRenderer Take, Put; public Material TakeMat, Mat; public Mesh Mesh;
        }
        static readonly List<Hole> holes = new List<Hole>();

        /// <summary>The beam goes through this body's air to its surface here (body-local direction): a hole opening for
        /// <paramref name="hold"/> s, then closing (<paramref name="doomed"/>: the planet blows then, and it goes).</summary>
        public static void Pierce(CelestialBody b, Vector3 local, float strength, float hold, bool doomed)
        {
            if (b == null || !b.atmosphere || FfwShaders.AirHole == null || FfwShaders.AirHoleTake == null) return;
            Make(new Hole { Body = b.bodyName, Local = local.normalized, Strength = strength, Hold = hold, Born = Time.time, Doomed = doomed }, b);
        }

        static void Make(Hole h, CelestialBody b)
        {
            h.Widest = Mathf.Lerp(0.15f, h.Doomed ? 0.78f : 0.54f, h.Strength);          // (rad: Kerbin's at full power, about 320-470 km)
            h.Patch = h.Widest * 2.1f;
            h.Go = new GameObject("FFW air hole");
            // a round piece of the top of the air (in body radii, y up at the strike)
            const int Rings = 40, Round = 96;
            float top = 1 + (float)(b.atmosphereDepth * 0.35 / b.Radius);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i <= Rings; i++)
                for (int j = 0; j <= Round; j++)
                {
                    float k = i / (float)Rings, a = h.Patch * k, f = 2 * Mathf.PI * j / Round;
                    v.Add(new Vector3(Mathf.Sin(a) * Mathf.Cos(f), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(f)) * top);
                    uv.Add(new Vector2(k * Mathf.Cos(f), k * Mathf.Sin(f)));
                    if (i > 0 && j > 0) { int q = i * (Round + 1) + j, p = q - Round - 1; tri.AddRange(new[] { p - 1, p, q, p - 1, q, q - 1 }); }
                }
            h.Mesh = new Mesh { name = "FFW air hole" };
            h.Mesh.SetVertices(v); h.Mesh.SetUVs(0, uv); h.Mesh.SetTriangles(tri, 0); h.Mesh.RecalculateBounds();
            h.TakeMat = new Material(FfwShaders.AirHoleTake); h.Mat = new Material(FfwShaders.AirHole) { renderQueue = After };
            h.Mat.SetFloat("_Seed", UnityEngine.Random.Range(0, 50f));
            h.Take = Renderer(h, "before the air", h.TakeMat); h.Put = Renderer(h, "after it", h.Mat);
            holes.Add(h);
        }

        static MeshRenderer Renderer(Hole h, string name, Material m)
        {
            var g = new GameObject(name); g.transform.SetParent(h.Go.transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = h.Mesh;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return r;
        }

        /// <summary>Before the planets are drawn, each frame.</summary>
        public static void Draw()
        {
            for (int i = holes.Count - 1; i >= 0; i--)
            {
                Hole h = holes[i];
                CelestialBody b = FlightGlobals.GetBodyByName(h.Body);
                float t = Time.time - h.Born;
                if (b == null || h.Go == null || !b.atmosphere || PlanetKill.IsDestroyed(b) || t > h.Hold + CloseSeconds) { Kill(h); holes.RemoveAt(i); continue; }
                // the planet's terrain is what's seen (flying low over it, not on the map): the hole goes there with it
                bool near = HighLogic.LoadedSceneIsFlight && !MapView.MapIsEnabled && b.pqsController != null && b.pqsController.isActive && FlightGlobals.currentMainBody == b;
                int layer = near ? 15 : 10;
                if (h.Take.gameObject.layer != layer || h.TakeMat.renderQueue == -1) { h.Take.gameObject.layer = h.Put.gameObject.layer = layer; h.TakeMat.renderQueue = near ? BeforeNear : BeforeFar; }
                Quaternion turn = b.transform.rotation * Quaternion.FromToRotation(Vector3.up, h.Local);
                h.Go.transform.SetPositionAndRotation(near ? (Vector3)b.position : ScaledSpace.LocalToScaledSpace(b.position), turn);
                h.Go.transform.localScale = Vector3.one * (float)(near ? b.Radius : b.Radius * ScaledSpace.InverseScaleFactor);
                // from almost nothing as the beam hits, spreading while it's on, slower and slower; then the air falls back in
                float open = Spread(h, t);
                float shut = Mathf.SmoothStep(0, 1, (t - h.Hold) / CloseSeconds);
                h.Mat.SetFloat("_Hole", h.Widest / h.Patch * open * (1 - 0.55f * shut));
                h.Mat.SetFloat("_Open", Mathf.Clamp01(t / 0.2f) * (1 - shut));
                // (the heaped-up air stays a narrow, thin band however wide the hole gets)
                h.Mat.SetFloat("_Band", Mathf.Min(h.Widest / h.Patch * open, 0.10f / h.Patch));
                h.Mat.SetFloat("_Rim", 0.4f * Mathf.Lerp(1, 0.3f, open) * Mathf.Clamp01(t / 0.6f) * Mathf.Pow(1 - shut, 1.5f) * Day(b, h, turn));
                h.Mat.SetFloat("_HotPower", 0.5f * (t < h.Hold ? 1 : Mathf.Exp(-(t - h.Hold) / 4)) * Mathf.Lerp(1, 0.35f, Mathf.Clamp01(t / 6)));
                h.Mat.SetFloat("_Life", t);
            }
        }

        static float Spread(Hole h, float t) => Mathf.Max(0.01f, (1 - Mathf.Exp(-t / (h.Hold * 0.4f))) / (1 - Mathf.Exp(-2.5f)));

        /// <summary>The widest hole there is in this body's air now: its radius (rad; 0: none).</summary>
        internal static float RadiusOn(string body)
        {
            float widest = 0;
            foreach (Hole h in holes) if (h.Body == body) { float t = Time.time - h.Born; widest = Mathf.Max(widest, h.Widest * Spread(h, t) * (1 - 0.55f * Mathf.SmoothStep(0, 1, (t - h.Hold) / CloseSeconds))); }
            return widest;
        }

        // The heaped-up air is lit by the Sun: faint on the night side.
        static float Day(CelestialBody b, Hole h, Quaternion turn)
        {
            if (Planetarium.fetch == null || Planetarium.fetch.Sun == null) return 1;
            Vector3 sun = ((Vector3)(Planetarium.fetch.Sun.position - b.position)).normalized;
            return Mathf.Lerp(0.12f, 1, Mathf.Clamp01(Vector3.Dot(turn * Vector3.up, sun) * 3 + 0.4f));
        }

        static void Kill(Hole h)
        {
            if (h.Go != null) { h.Go.SetActive(false); UnityEngine.Object.Destroy(h.Go); }
            foreach (UnityEngine.Object o in new UnityEngine.Object[] { h.Mat, h.TakeMat, h.Mesh }) if (o != null) UnityEngine.Object.Destroy(o);
            h.Go = null;
        }

        public static void Clear() { foreach (Hole h in holes) Kill(h); holes.Clear(); }
    }
}
