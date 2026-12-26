using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// A planet's air pushed aside where the superlaser's beam goes through it: a hole in the haze and clouds, the ground
    /// (or space) clear through it. On a planet the beam can't destroy it spreads while the beam's on, then closes. On one
    /// it can, it goes on spreading until there's no air left to see; then what draws the air is switched off
    /// (<see cref="Covered"/>, <see cref="OtherMods.AirOff"/>).
    /// <para>It works whatever draws the air (KSP, Scatterer, EVE): one pass, drawn just before any atmosphere, keeps the
    /// picture without it; a second, drawn after them all over the whole screen, puts that back by as much of the air along
    /// each line of sight as is in the hole (AirHole.shader). In scaled space while the planet is drawn there, in the flight
    /// scene once its terrain is.</para>
    /// <para>EVE's volumetric clouds are drawn by the ship's own camera, however far off the planet is, over the finished
    /// picture of it from scaled space. So there's another pair for that camera.</para>
    /// Without the shaders (the bundle): no hole.
    /// </summary>
    internal static class AirHoles
    {
        // Scaled space: Scatterer's atmospheres start at 2899, its and EVE's last at about 2999. In the flight scene
        // Scatterer's haze and EVE's volumetric clouds are laid on once everything up to 2500 is drawn, the sky and the clouds
        // at 2998. (There, put back at once after those: the beam, plumes and glows come later.)
        const int BeforeFar = 2890, BeforeNear = 2500, After = 3060, AfterNear = 2999;
        const float CloseSeconds = 25, CoverSeconds = 9.5f, Rim = 0.32f;      // (CoverSeconds: a doomed planet's air is all gone by then)

        sealed class Pair { public GameObject Go; public MeshRenderer Take, Put; public Material TakeMat, Mat; }
        sealed class Hole
        {
            public string Body; public Vector3 Local; public float Strength, Hold, Born, Widest, LookAgain; public bool Doomed;
            public Pair Main, Clouds;
        }
        static readonly List<Hole> holes = new List<Hole>();

        /// <summary>The beam goes through this body's air to its surface here (body-local direction): a hole opening for
        /// <paramref name="hold"/> s, then closing (<paramref name="doomed"/>: the planet blows then, its air gone before).
        /// <paramref name="fireball"/>: the blast's (m), if it's one: a small one makes a small hole.</summary>
        public static void Pierce(CelestialBody b, Vector3 local, float strength, float hold, bool doomed, float fireball = 0)
        {
            if (b == null || !b.atmosphere || FfwShaders.AirHole == null || FfwShaders.AirHoleTake == null) return;
            Make(new Hole { Body = b.bodyName, Local = local.normalized, Strength = strength, Hold = hold, Born = Time.time, Doomed = doomed }, b, fireball);
        }

        static Mesh box;
        // (a box round the camera: AirHole.shader; never out of sight)
        static Mesh Box
        {
            get
            {
                if (box != null) return box;
                var v = new Vector3[8]; for (int i = 0; i < 8; i++) v[i] = new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1);
                box = new Mesh { name = "FFW air hole", hideFlags = HideFlags.HideAndDontSave, vertices = v, bounds = new Bounds(Vector3.zero, Vector3.one * 1e4f) };
                box.SetTriangles(new[] { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 }, 0);
                box.bounds = new Bounds(Vector3.zero, Vector3.one * 1e4f);
                return box;
            }
        }

        static void Make(Hole h, CelestialBody b, float fireball)
        {
            h.Widest = h.Doomed ? Mathf.PI * 1.15f : Core.AirGap.Widest(h.Strength, fireball, b.Radius);
            float seed = UnityEngine.Random.Range(0, 50f);
            h.Main = MakePair(h, "FFW air hole", FfwShaders.AirHoleTake, seed, After, false, b);
            if (FfwShaders.AirHoleTakeNear != null)
            {
                h.Clouds = MakePair(h, "FFW cloud hole", FfwShaders.AirHoleTakeNear, seed, AfterNear, true, b);
                h.Clouds.TakeMat.renderQueue = BeforeNear;
                h.Clouds.Take.gameObject.layer = h.Clouds.Put.gameObject.layer = 1;      // (not the ground's, which BreakView hides)
                h.Clouds.Go.SetActive(false);
            }
            holes.Add(h);
        }

        static Pair MakePair(Hole h, string name, Shader take, float seed, int after, bool near, CelestialBody b)
        {
            var p = new Pair { Go = new GameObject(name), TakeMat = new Material(take), Mat = new Material(FfwShaders.AirHole) { renderQueue = after } };
            p.Mat.SetFloat("_Seed", seed); p.Mat.SetFloat("_Near", near ? 1 : 0);
            // (what draws the air may have it a little higher than KSP does)
            p.Mat.SetFloat("_Top", 1 + (float)(b.atmosphereDepth * 1.25 / b.Radius)); p.Mat.SetFloat("_Height", (float)(b.atmosphereDepth / 11 / b.Radius));
            p.Mat.SetFloat("_Floor", b.ocean ? 1 - (float)(2 / b.Radius) : 0.985f);
            p.Take = Renderer(p.Go, "before the air", p.TakeMat); p.Put = Renderer(p.Go, "after it", p.Mat);
            return p;
        }

        static MeshRenderer Renderer(GameObject on, string name, Material m)
        {
            var g = new GameObject(name); g.transform.SetParent(on.transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = Box;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return r;
        }

        // The planet's terrain is what's seen (flying low over it, not on the map): the hole goes there with it.
        static bool Near(CelestialBody b) => HighLogic.LoadedSceneIsFlight && !MapView.MapIsEnabled && b.pqsController != null && b.pqsController.isActive && FlightGlobals.currentMainBody == b && !BreakView.Hiding;

        /// <summary>Before the planets are drawn, each frame.</summary>
        public static void Draw()
        {
            for (int i = holes.Count - 1; i >= 0; i--)
            {
                Hole h = holes[i];
                CelestialBody b = FlightGlobals.GetBodyByName(h.Body);
                float t = Time.time - h.Born;
                // (a doomed one: a moment after what draws the air is off)
                if (b == null || h.Main.Go == null || !b.atmosphere || PlanetKill.IsDestroyed(b) || t > (h.Doomed ? CoverSeconds + 0.5f : h.Hold + CloseSeconds)) { Kill(h); holes.RemoveAt(i); continue; }
                bool near = Near(b);
                int layer = near ? 15 : 10;
                Pair m = h.Main;
                m.Take.gameObject.layer = m.Put.gameObject.layer = layer;
                m.TakeMat.renderQueue = near ? BeforeNear : BeforeFar; m.Mat.renderQueue = near ? AfterNear : After;
                if (!near) m.Mat.SetFloat("_HasDepth", 0);
                m.Go.transform.SetPositionAndRotation(near ? (Vector3)b.position : ScaledSpace.LocalToScaledSpace(b.position), Turn(h, b));
                m.Go.transform.localScale = Vector3.one * (float)(near ? b.Radius : b.Radius * ScaledSpace.InverseScaleFactor);
                float shut = h.Doomed ? 0 : Mathf.Clamp01((t - h.Hold) / CloseSeconds);
                // (its white edge drawn once: over the clouds, where they have their own hole)
                bool clouds = h.Clouds != null && !near && !MapView.MapIsEnabled && HighLogic.LoadedSceneIsFlight;
                Vector3 sun = PlanetKill.SunFrom(b.position);
                Shadows(b, 1 - Mathf.Clamp01(t) * (1 - shut));
                if (near) ShadowsNear(b, h, 1 - Mathf.Clamp01(t) * (1 - shut));
                foreach (Pair p in new[] { h.Main, h.Clouds })
                {
                    if (p == null) continue;
                    p.Mat.SetFloat("_Rim", (p == h.Clouds) == clouds ? Rim : 0);
                    p.Mat.SetVector("_Sun", h.Main.Go.transform.InverseTransformDirection(sun));
                    // (the air comes back from all round: it closes in as its edge spreads out and what's in it thickens)
                    p.Mat.SetFloat("_Hole", h.Widest * Spread(h, t) * Core.AirGap.Width(shut));
                    p.Mat.SetFloat("_Open", Mathf.Clamp01(t / 0.2f) * Core.AirGap.Empty(shut));
                    p.Mat.SetFloat("_Soft", Core.AirGap.Soft(shut));
                    p.Mat.SetFloat("_Life", t);
                }
            }
        }

        // EVE's flat clouds (all there are, from far off) throw their shadows on the planet by projectors, drawn after FFW's
        // cracks and before the picture without the air is kept: the hole put them back, black, with no clouds over them.
        // They can't be cut to the hole: they fade out all over the planet while there's one (mostly hidden under their clouds).
        sealed class Shade { public string Body; public Projector By; public Material Mat; public float Was; public bool Ground; }
        static readonly List<Shade> shades = new List<Shade>();
        static void Shadows(CelestialBody b, float left)
        {
            if (b.scaledBody == null) return;
            foreach (Projector p in b.scaledBody.GetComponentsInChildren<Projector>(true))
            {
                if (p.name != "EVE ShadowProjector" || p.material == null) continue;
                Shade s = shades.Find(x => x.By == p && x.Mat == p.material);
                if (s == null)
                {
                    shades.Add(s = new Shade { Body = b.bodyName, By = p, Mat = p.material, Was = p.material.HasProperty("_ShadowFactor") ? p.material.GetFloat("_ShadowFactor") : -1 });
                    Log.Info($"superlaser: EVE's cloud shadows on {b.bodyName} fade ({(s.Was < 0 ? "switched off" : $"strength {s.Was:0.##}")})");
                }
                if (s.Was >= 0) s.Mat.SetFloat("_ShadowFactor", s.Was * left);
                else p.enabled = left > 0.5f;
            }
        }

        // Over the ground itself EVE 3 lays them on the finished picture of it, over the whole screen, last of all that's drawn before
        // the haze (queue 2500): as the picture without the air is kept. That's to be kept first (what has a higher sorting
        // order is drawn after what hasn't): so they're gone in the hole and stay outside it. And in case this EVE does it
        // some other way, they fade out altogether round a hole that fills the view.
        sealed class Laid { public string Body; public Renderer By; public int Was; }
        static readonly List<Laid> laid = new List<Laid>();
        static readonly string[] LaidBy = { "EVE/ScreenSpaceCloudShadow", "EVE/LightVolumeShadow" };
        static void ShadowsNear(CelestialBody b, Hole h, float left)
        {
            if (Time.time >= h.LookAgain)
            {
                bool first = h.LookAgain == 0; h.LookAgain = Time.time + 1;
                foreach (Transform c in b.transform)
                {
                    if (c.name != "EVE ScreenSpaceShadow") continue;
                    Renderer r = c.GetComponent<Renderer>();
                    if (r == null || laid.Exists(x => x.By == r)) continue;
                    laid.Add(new Laid { Body = b.bodyName, By = r, Was = r.sortingOrder });
                    r.sortingOrder = 1;
                    Log.Info($"superlaser: EVE's cloud shadows on {b.bodyName}'s ground are drawn after the hole's picture is kept (queue {(r.sharedMaterial != null ? r.sharedMaterial.renderQueue : -1)})");
                }
                if (first)
                    foreach (Material m in Resources.FindObjectsOfTypeAll<Material>())
                    {
                        if (m == null || m.shader == null || Array.IndexOf(LaidBy, m.shader.name) < 0 || shades.Exists(x => x.Mat == m)) continue;
                        bool can = m.HasProperty("_ShadowFactor");
                        Log.Info($"superlaser: cloud shadows by {m.shader.name}{(can ? $", strength {m.GetFloat("_ShadowFactor"):0.##}" : ": can't be faded")}");
                        if (can) shades.Add(new Shade { Body = b.bodyName, Mat = m, Was = m.GetFloat("_ShadowFactor"), Ground = true });
                    }
            }
            float fills = Mathf.InverseLerp(15000, 50000, h.Widest * (float)b.Radius);
            foreach (Shade s in shades) if (s.Ground && s.Body == b.bodyName && s.Mat != null) s.Mat.SetFloat("_ShadowFactor", s.Was * Mathf.Lerp(1, left, fills));
        }

        static void ShadowsBack(string body)
        {
            foreach (Laid l in laid) if (l.Body == body && l.By != null) l.By.sortingOrder = l.Was;
            laid.RemoveAll(l => l.Body == body);
            for (int i = shades.Count - 1; i >= 0; i--)
            {
                Shade s = shades[i];
                if (s.Body != body) continue;
                if (s.Mat != null && s.Was >= 0) s.Mat.SetFloat("_ShadowFactor", s.Was);
                else if (s.By != null) s.By.enabled = true;
                shades.RemoveAt(i);
            }
        }

        /// <summary>Just before the ship's own camera draws: the hole in the clouds it lays over a planet far off.</summary>
        public static void DrawNear(Camera cam)
        {
            foreach (Hole h in holes)
            {
                // (over its own terrain: up to what's seen there, whatever it is)
                if (h.Main.Go != null && FlightGlobals.GetBodyByName(h.Body) is CelestialBody own && Near(own))
                {
                    if (cam.actualRenderingPath != RenderingPath.DeferredShading) cam.depthTextureMode |= DepthTextureMode.Depth;
                    h.Main.Mat.SetFloat("_HasDepth", 1);
                }
                if (h.Clouds == null || h.Clouds.Go == null) continue;
                CelestialBody b = FlightGlobals.GetBodyByName(h.Body);
                bool on = b != null && !MapView.MapIsEnabled && !Near(b);
                if (h.Clouds.Go.activeSelf != on) h.Clouds.Go.SetActive(on);
                if (!on) continue;
                Vector3d eye = cam.transform.position, to = b.position - eye;
                // (all of it within what the camera draws, and well past the ship)
                double s = Math.Min(1, 0.8 * cam.farClipPlane / (to.magnitude + b.Radius * 1.3));
                h.Clouds.Go.transform.SetPositionAndRotation((Vector3)(eye + to * s), Turn(h, b));
                h.Clouds.Go.transform.localScale = Vector3.one * (float)(b.Radius * s);
            }
        }

        static Quaternion Turn(Hole h, CelestialBody b) => b.transform.rotation * Quaternion.FromToRotation(Vector3.up, h.Local);

        // How much of its widest it is: from almost nothing as the beam hits, slower and slower.
        static float Spread(Hole h, float t)
        {
            if (h.Doomed) return Mathf.Max(0.004f, (1 - Mathf.Exp(-0.8f * Mathf.Clamp01(t / CoverSeconds))) / (1 - Mathf.Exp(-0.8f)));
            return Mathf.Max(0.01f, (1 - Mathf.Exp(-t / (h.Hold * 0.55f))) / (1 - Mathf.Exp(-1 / 0.55f)));
        }

        /// <summary>How far round from the strike (rad) this body has no air over it any more: 0 if it never had any.</summary>
        internal static float Bare(string body)
        {
            if (OtherMods.Airless(body)) return 10;
            Hole h = holes.Find(x => x.Doomed && x.Body == body);
            return h != null ? h.Widest * Spread(h, Time.time - h.Born) : 0;
        }

        /// <summary>None of this doomed body's air can be seen any more.</summary>
        internal static bool Covered(string body) => holes.Exists(h => h.Doomed && h.Body == body && Time.time - h.Born >= CoverSeconds);

        static void Kill(Hole h)
        {
            foreach (Pair p in new[] { h.Main, h.Clouds })
            {
                if (p == null) continue;
                if (p.Go != null) { p.Go.SetActive(false); UnityEngine.Object.Destroy(p.Go); }
                foreach (UnityEngine.Object o in new UnityEngine.Object[] { p.Mat, p.TakeMat }) if (o != null) UnityEngine.Object.Destroy(o);
                p.Go = null;
            }
            ShadowsBack(h.Body);      // (another hole there takes them away again as it's drawn)
            foreach (Hole o in holes) if (o != h && o.Body == h.Body) o.LookAgain = 0;
        }

        public static void Clear() { foreach (Hole h in holes) Kill(h); holes.Clear(); }
    }
}
