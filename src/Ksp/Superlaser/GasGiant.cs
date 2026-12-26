using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FarFutureWeaponry.Core;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// A gas giant (Jool; Outer Planets Mod's Sarnus, Urlum and Neidon, in their own colours): struck by the superlaser it doesn't crack, it boils.
    /// <para>The strike (<see cref="Draw"/>): the finished picture of the planet, clouds and all, whatever mod drew them, is
    /// drawn again with its bands moved, torn and lit from beneath, and the beam's hole bored down through them
    /// (GasStrike.shader). In flight by the ship's own camera, after EVE's volumetric clouds; on the map, in the tracking
    /// station and at the KSC in scaled space, after everything there. (So nothing need be switched off till it's gone.)</para>
    /// <para>What's left: its core (<see cref="Shrink"/>), Jool's own body made small, with a molten look of its own, in a
    /// nebula that lasts a year (<see cref="Left"/>).</para>
    /// Without the shaders: the strike and cloud every other body has, in green.
    /// </summary>
    internal static class GasGiant
    {
        internal static bool Is(string body) => body == Jool || Is(FlightGlobals.fetch != null ? FlightGlobals.GetBodyByName(body) : null);
        internal const string Jool = "Jool";        // (the one with the Kraken in it)
        /// <summary>All gas: no ground, but air, and not a star.</summary>
        internal static bool Is(CelestialBody b) => b != null && (b.bodyName == Jool || (PlanetKill.originals.TryGetValue(b.bodyName, out PlanetKill.Original was) && was.Core) || (b.pqsController == null && b.atmosphere && !b.isStar && b.referenceBody != null && b.referenceBody != b));
        /// <summary>The shaders for its strike are there.</summary>
        internal static bool CanStrike => FfwShaders.GasStrike != null && Noise != null;

        const float Top = (float)GasBurst.Top, Mesh_ = 1.45f;       // its cloud tops, and the sphere the strike's drawn on (its radii)
        const int After = 3060, AfterClouds = 2999;     // (as AirHoles)

        // ---- Shared: the noise, a sphere ----

        static Texture3D noise; static Task<byte[]> making; const int N = 64;
        /// <summary>Starts making what's slow to make, out of the way.</summary>
        internal static void Ahead() { if (noise == null && making == null) making = Task.Run(() => GasNoise.Make(N)); }
        internal static Texture3D Noise
        {
            get
            {
                if (noise != null) return noise;
                Ahead();
                byte[] b = making.Result; var px = new Color32[N * N * N];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(b[i * 4], b[i * 4 + 1], b[i * 4 + 2], b[i * 4 + 3]);
                noise = new Texture3D(N, N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, name = "FFW gas noise", hideFlags = HideFlags.HideAndDontSave };
                noise.SetPixels32(px); noise.Apply(true);
                making = null;
                return noise;
            }
        }

        static Mesh ball;
        /// <summary>A finely made sphere of radius 1.</summary>
        static Mesh Ball
        {
            get
            {
                if (ball != null) return ball;
                const int F = 72;
                var v = new List<Vector3>(); var tri = new List<int>();
                foreach (Vector3 n in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
                {
                    Vector3 ax = new Vector3(n.y, n.z, n.x), ay = Vector3.Cross(n, ax); int b0 = v.Count;
                    for (int j = 0; j <= F; j++)
                        for (int i = 0; i <= F; i++)
                            v.Add((n + ax * Mathf.Tan((2f * i / F - 1) * Mathf.PI / 4) + ay * Mathf.Tan((2f * j / F - 1) * Mathf.PI / 4)).normalized);
                    for (int j = 0; j < F; j++)
                        for (int i = 0; i < F; i++) { int q = b0 + j * (F + 1) + i; tri.AddRange(new[] { q, q + 1, q + F + 1, q + 1, q + F + 2, q + F + 1 }); }
                }
                ball = new Mesh { name = "FFW ball", hideFlags = HideFlags.HideAndDontSave };
                ball.SetVertices(v); ball.SetTriangles(tri, 0); ball.RecalculateBounds();
                return ball;
            }
        }

        static Mesh bigBall;
        // (as big as the strike's drawn on, for a body of radius 1)
        static Mesh BigBall
        {
            get
            {
                if (bigBall != null) return bigBall;
                Vector3[] v = Ball.vertices; for (int i = 0; i < v.Length; i++) v[i] *= Mesh_;
                bigBall = new Mesh { name = "FFW big ball", hideFlags = HideFlags.HideAndDontSave, vertices = v, triangles = Ball.triangles };
                bigBall.RecalculateBounds();
                return bigBall;
            }
        }

        internal static GameObject Sphere(string name, int layer, Material m, Mesh mesh = null)
        {
            var g = new GameObject(name) { layer = layer };
            g.AddComponent<MeshFilter>().sharedMesh = mesh ?? Ball;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return g;
        }

        // How big a pixel is, this far off (as a share of the distance).
        internal static float PixelOf(Camera c) => 2 * Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(c.pixelHeight, 1);

        // The other bodies that may be in front, for shaders that can't tell by depth: in the frame of what's drawn.
        static readonly Vector4[] balls = new Vector4[8];
        internal static void Balls(Material m, CelestialBody self, bool selfToo, Vector3d centre, Quaternion rot, double radius, Vector3d eye)
        {
            int n = 0;
            Quaternion back = Quaternion.Inverse(rot);
            if (selfToo) { Vector3 q = back * (Vector3)((self.position - centre) / radius); balls[n++] = new Vector4(q.x, q.y, q.z, (float)(self.Radius / radius)); }
            Vector3d to = centre - eye; double far = to.magnitude;
            foreach (CelestialBody b in FlightGlobals.Bodies)
            {
                if (n >= balls.Length) break;
                if (b == null || b == self || PlanetKill.IsDestroyed(b)) continue;
                Vector3d t = b.position - eye; double d = t.magnitude;
                if (d - b.Radius > far + radius) continue;             // (behind it all)
                // (nowhere near it, as seen from here)
                if (d > b.Radius && far > radius && Vector3d.Angle(t, to) > (Math.Asin(b.Radius / d) + Math.Asin(radius / far)) * Mathf.Rad2Deg) continue;
                Vector3 p = back * (Vector3)((b.position - centre) / radius);
                balls[n++] = new Vector4(p.x, p.y, p.z, (float)(b.Radius / radius));
            }
            m.SetVectorArray("_Ball", balls); m.SetFloat("_Balls", n);
        }

        // ---- The strike ----

        sealed class Strike
        {
            public GameObject PlumeNear, PlumeFar; public Material PlumeNearMat, PlumeFarMat;      // (a bomb's: its air thrown out)
            public bool Bomb;
            public GameObject Near, Far; public Material NearMat, FarMat; public Vector3 Hit; public float K, Life; public int Frame;
        }
        static readonly Dictionary<string, Strike> strikes = new Dictionary<string, Strike>();
        static readonly Vector4[] waves = new Vector4[GasBurst.Waves];
        static readonly SuperlaserVoice[] voices = new SuperlaserVoice[6]; static readonly HashSet<string> roared = new HashSet<string>();
        /// <summary>It's no longer struck (it has burst, or the game went back).</summary>
        internal static void Quiet() { roared.Clear(); Kraken.Quiet(); }

        /// <summary>How far past its cloud tops (m) the beam goes, down its hole.</summary>
        internal static double Deep(CelestialBody b) => Is(b) && strikes.TryGetValue(b.bodyName, out Strike s) && !s.Bomb ? GasBurst.Depth(s.K) * b.Radius : 0;

        /// <summary>One of the Kraken's sounds, from there (quieter further off, but never lost), and the view shaking with it
        /// (voice: 0 its roars, 1 its calls, 2 its strokes, 3 its winding up, 4 its going, 5 the choir; each only cuts short its own).</summary>
        internal static void Sound(string clip, Vector3d at, double size, float gain, float pitch, float shake, int voice = 0)
        {
            SuperlaserVoice roar = voices[voice];
            if (roar == null || !roar.Alive) roar = voices[voice] = new SuperlaserVoice("FFW voice in Jool " + voice);
            float near = Nearness(at, size);
            roar.Play(clip, false, gain * near, pitch);
            if (shake > 0) ScreenFx.Roar(near * shake);
        }

        static float Nearness(Vector3d at, double size) => !HighLogic.LoadedSceneIsFlight || FlightGlobals.ActiveVessel == null ? 1 :
            Mathf.Clamp(1.4f - 0.3f * (float)Math.Log10(Math.Max(1, (FlightGlobals.ActiveVessel.CoMD - at).magnitude / size)), 0.6f, 1);

        // A low choir, very quiet, between its other sounds: under a call or a roar there's next to none of it.
        internal const int Winding = 3; const int Choir = 5;
        const float HumGain = 0.30f, Under = 0.3f;
        static float hum, cut = 1;
        /// <summary>Every frame: how much of the choir there should be (0-1); and what's been cut short dies away.</summary>
        internal static void Hum(float want, Vector3d at, double size)
        {
            float dt = Time.unscaledDeltaTime; SuperlaserVoice v = voices[Choir];
            if (cut < 1 && voices[Winding] != null)
            {
                cut = Mathf.Max(0, cut - dt / 0.15f); voices[Winding].Fade = cut;
                if (cut <= 0) { voices[Winding].Stop(); cut = 1; }
            }
            if (Time.timeScale <= 0) want = 0;       // (paused)
            if (want > 0) { want *= Nearness(at, size); foreach (int i in new[] { 0, 1, Winding, 4 }) if (Loud(voices[i])) { want *= Under; break; } }
            hum = Mathf.MoveTowards(hum, want, dt / (want > hum ? 1.8f : 0.7f));
            if (hum <= 0) { if (v != null && v.Alive && v.Playing) v.Stop(); return; }
            if (v == null || !v.Alive) v = voices[Choir] = new SuperlaserVoice("FFW voice in Jool " + Choir);
            if (!v.Playing) v.Play("krakenDrone", true, HumGain);
            v.Fade = hum;
        }
        // (not as it dies away: the choir comes up under that)
        static bool Loud(SuperlaserVoice v) { if (v == null || !v.Alive) return false; float at = v.Elapsed; return at >= 0 && at < v.Length - 2.2f; }
        /// <summary>The winding up is over: it's gone.</summary>
        internal static void Cut() { if (voices[Winding] != null && voices[Winding].Alive && voices[Winding].Playing) cut = 0.999f; }
        /// <summary>The Kraken's no more (the game went back): none of its sounds.</summary>
        internal static void Hush() { hum = 0; cut = 1; foreach (SuperlaserVoice v in voices) if (v != null && v.Alive) v.Stop(); }

        const double RoarAt = 2;        // s after the hit: the glow has just begun to spread
        /// <summary>Every frame while it's struck: something in there is woken.</summary>
        internal static void Roar(CelestialBody b, double life)
        {
            if (!Is(b)) return;
            if (b.bodyName != Jool) return;      // (nothing lives in the others)
            Kraken.Ahead();
            if (life < RoarAt || !roared.Add(b.bodyName)) return;
            Sound("joolRoar", b.position, b.Radius, 1.6f, 1, 1);
            Log.Info("superlaser: something roars in Jool");
        }

        /// <summary>Before scaled space is drawn, each frame it's struck: k from 0 (the hit) to 1 (it bursts), life in s.</summary>
        internal static void Draw(CelestialBody b, Vector3 hit, float k, float life, Camera cam, bool bomb = false)
        {
            if (b == null) return;
            if (!strikes.TryGetValue(b.bodyName, out Strike s))
            {
                strikes[b.bodyName] = s = new Strike { Hit = hit.normalized, Bomb = bomb };
                s.FarMat = StrikeMat(s.Hit, After); s.NearMat = StrikeMat(s.Hit, AfterClouds);
                try { Rings(b, s.FarMat, s.NearMat); } catch (Exception e) { Log.Warn($"superlaser: {b.bodyName}'s rings: {e.Message}"); }
                s.Far = Sphere("FFW gas strike", 10, s.FarMat, BigBall); s.Near = Sphere("FFW gas strike (near)", 15, s.NearMat, BigBall);
                if (bomb && FfwShaders.GasPlume != null)
                {
                    s.PlumeFarMat = PlumeMat(s.Hit, After + 1, UnityEngine.Rendering.CompareFunction.Always); s.PlumeNearMat = PlumeMat(s.Hit, AfterClouds + 2, UnityEngine.Rendering.CompareFunction.LessEqual);
                    s.PlumeFarMat.SetVector("_Tone", Tone(b.bodyName)); s.PlumeNearMat.SetVector("_Tone", Tone(b.bodyName));
                    s.PlumeFar = Sphere("FFW gas thrown out", 10, s.PlumeFarMat); s.PlumeNear = Sphere("FFW gas thrown out (near)", 15, s.PlumeNearMat);
                }
            }
            s.K = Mathf.Clamp01(k); s.Life = life; s.Frame = Time.frameCount;
            bool near = HighLogic.LoadedSceneIsFlight && !MapView.MapIsEnabled;
            s.Far.SetActive(!near); s.Near.SetActive(false);        // (the near one: as that camera draws)
            if (s.PlumeFar != null) { s.PlumeFar.SetActive(!near); s.PlumeNear.SetActive(false); }
            if (near) return;
            float sc = (float)(b.Radius * ScaledSpace.InverseScaleFactor);
            Vector3 at = ScaledSpace.LocalToScaledSpace(b.position);
            s.Far.transform.SetPositionAndRotation(at, b.transform.rotation); s.Far.transform.localScale = Vector3.one * sc;
            Set(s, s.FarMat, b, cam, ScaledSpace.ScaledToLocalSpace(cam.transform.position), (cam.transform.position - at).magnitude / sc, false);
            if (s.PlumeFar == null) return;
            s.PlumeFar.transform.SetPositionAndRotation(at, b.transform.rotation); s.PlumeFar.transform.localScale = Vector3.one * (sc * PlumeBall);
            Plume(s, s.PlumeFarMat, b, cam, ScaledSpace.ScaledToLocalSpace(cam.transform.position), (cam.transform.position - at).magnitude / sc);
        }

        // What its shader needs to leave its rings alone (Kopernicus's, on its scaled body); and its own colour.
        static void Rings(CelestialBody b, params Material[] onto)
        {
            foreach (Material m in onto) m.SetVector("_Tone", Tone(b.bodyName));
            if (b.scaledBody == null) return;
            foreach (MeshRenderer r in b.scaledBody.GetComponentsInChildren<MeshRenderer>())
            {
                bool ring = Array.Exists(r.GetComponents<MonoBehaviour>(), c => c != null && c.GetType().FullName == "Kopernicus.Components.Ring"); MeshFilter f = r.GetComponent<MeshFilter>();
                if (!ring || f == null || f.sharedMesh == null || !f.sharedMesh.isReadable || r.sharedMaterial == null || r.sharedMaterial.mainTexture == null) continue;
                Vector3[] v = f.sharedMesh.vertices; Vector2[] uv = f.sharedMesh.uv;
                if (v.Length == 0 || uv.Length != v.Length) continue;
                float unit = (float)(b.Radius * ScaledSpace.InverseScaleFactor), least = float.MaxValue, most = 0, from = 0, to = 0;
                for (int i = 0; i < v.Length; i++)
                {
                    float d = r.transform.TransformVector(v[i]).magnitude / unit;
                    if (d < least) { least = d; from = uv[i].x; }
                    if (d > most) { most = d; to = uv[i].x; }
                }
                Vector3 up = Quaternion.Inverse(b.scaledBody.transform.rotation) * r.transform.up;
                foreach (Material m in onto) { m.SetTexture("_RingTex", r.sharedMaterial.mainTexture); m.SetVector("_RingUp", up); m.SetVector("_Ring", new Vector4(least, most, from, to)); }
                Log.Info($"superlaser: {b.bodyName}'s rings, {least:0.00} to {most:0.00} radii out, are left as they are while it's struck");
                return;
            }
        }

        /// <summary>The colour of its gas as it's blown off (w: 1); nothing for Jool's green.</summary>
        internal static Vector4 Tone(string body)
        {
            float[] t = GasBurst.Tone(body);
            return t == null ? Vector4.zero : new Vector4(t[0], t[1], t[2], 1);
        }
        /// <summary>One of Jool's greens in that colour (as Gas.cginc does it).</summary>
        internal static Color Toned(string body, Color green)
        {
            float[] t = GasBurst.Tone(body);
            if (t == null) return green;
            float most = green.maxColorComponent, s = (most - Mathf.Min(green.r, Mathf.Min(green.g, green.b))) / Mathf.Max(most, 1e-4f);
            return new Color(most * Mathf.Lerp(1, t[0], s), most * Mathf.Lerp(1, t[1], s), most * Mathf.Lerp(1, t[2], s), green.a);
        }

        const float PlumeBall = 2.6f;      // (the ball it's drawn on, round the planet: its radii)
        static Material PlumeMat(Vector3 hit, int queue, UnityEngine.Rendering.CompareFunction z)
        {
            var m = new Material(FfwShaders.GasPlume) { renderQueue = queue };
            m.SetTexture("_Noise", Noise); m.SetVector("_Hit", hit); m.SetFloat("_ZTest", (float)z);
            return m;
        }

        static void Plume(Strike s, Material m, CelestialBody b, Camera cam, Vector3d eye, float away)
        {
            m.SetFloat("_Unit", PlumeBall);
            m.SetFloat("_Top", Top * (1 + (float)GasBurst.Swell(s.K))); m.SetFloat("_Reach", (float)BombBurst.Plume(s.Life)); m.SetFloat("_Heat", (float)BombBurst.PlumeHeat(s.Life));
            m.SetFloat("_Thick", Mathf.Clamp01(s.Life / 0.4f)); m.SetFloat("_Flash", (float)BombBurst.Flash(s.Life)); m.SetFloat("_Life", s.Life);
            m.SetVector("_Sun", Quaternion.Inverse(b.transform.rotation) * PlanetKill.SunFrom(b.position));
            m.SetFloat("_Pixel", PixelOf(cam) * away);
            Balls(m, b, false, b.position, b.transform.rotation, b.Radius, eye);
        }

        /// <summary>Just before the ship's own camera draws: drawn small and near, within its reach.</summary>
        internal static void DrawNear(Camera cam)
        {
            foreach (var kv in strikes)
            {
                Strike s = kv.Value; CelestialBody b = FlightGlobals.GetBodyByName(kv.Key);
                bool on = b != null && !MapView.MapIsEnabled && s.Frame >= Time.frameCount - 1 && s.Near != null;
                if (s.Near != null) s.Near.SetActive(on);
                if (s.PlumeNear != null) s.PlumeNear.SetActive(on);
                if (!on) continue;
                Vector3d eye = cam.transform.position, to = b.position - eye;
                double small = Math.Min(1, 0.8 * cam.farClipPlane / (to.magnitude + b.Radius * Mesh_));
                s.Near.transform.SetPositionAndRotation((Vector3)(eye + to * small), b.transform.rotation);
                s.Near.transform.localScale = Vector3.one * (float)(b.Radius * small);
                Set(s, s.NearMat, b, cam, eye, (float)(to.magnitude / b.Radius), true);
                if (s.PlumeNear == null) continue;
                small = Math.Min(1, 0.8 * cam.farClipPlane / (to.magnitude + b.Radius * PlumeBall));
                s.PlumeNear.transform.SetPositionAndRotation((Vector3)(eye + to * small), b.transform.rotation);
                s.PlumeNear.transform.localScale = Vector3.one * (float)(b.Radius * small * PlumeBall);
                Plume(s, s.PlumeNearMat, b, cam, eye, (float)(to.magnitude / b.Radius));
            }
        }

        static Material StrikeMat(Vector3 hit, int queue)
        {
            var m = new Material(FfwShaders.GasStrike) { renderQueue = queue };
            Vector3 x = Vector3.Cross(hit, Mathf.Abs(hit.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            m.SetTexture("_Noise", Noise); m.SetVector("_Hit", hit); m.SetVector("_AxisX", x); m.SetVector("_AxisY", Vector3.Cross(hit, x));
            m.SetFloat("_Top", Top);
            return m;
        }

        static void Set(Strike s, Material m, CelestialBody b, Camera cam, Vector3d eye, float away, bool near)
        {
            for (int i = 0; i < waves.Length; i++)
            {
                GasBurst.Wave(i, s.Life, out double at, out double push, out double width);
                waves[i] = new Vector4((float)at, (float)push, (float)width, 0);
            }
            m.SetVectorArray("_Wave", waves);
            m.SetFloat("_Hole", s.Bomb ? 0 : (float)GasBurst.Hole(s.K)); m.SetFloat("_Depth", s.Bomb ? 0 : (float)GasBurst.Depth(s.K)); m.SetFloat("_Wound", s.Bomb ? (float)BombBurst.Wound(s.Life) : 0); m.SetFloat("_Glow", (float)GasBurst.Glow(s.K));
            m.SetFloat("_Swell", (float)GasBurst.Swell(s.K)); m.SetFloat("_Flare", (float)GasBurst.Flare(s.K)); m.SetFloat("_Life", s.Life);
            m.SetVector("_Sun", Quaternion.Inverse(b.transform.rotation) * PlanetKill.SunFrom(b.position));
            m.SetFloat("_Pixel", PixelOf(cam) * away);
            // (from inside the sphere it's drawn on: its far side; in scaled space the planet itself would hide that)
            bool within = away < Mesh_ * 1.02f;
            m.SetFloat("_Cull", (float)(within ? UnityEngine.Rendering.CullMode.Front : UnityEngine.Rendering.CullMode.Back));
            m.SetFloat("_ZTest", (float)(within && !near ? UnityEngine.Rendering.CompareFunction.Always : UnityEngine.Rendering.CompareFunction.LessEqual));
            m.SetFloat("_HasDepth", near && ((cam.depthTextureMode & DepthTextureMode.Depth) != 0 || cam.actualRenderingPath == RenderingPath.DeferredShading) ? 1 : 0);
            Balls(m, b, false, b.position, b.transform.rotation, b.Radius, eye);
        }

        /// <summary>The strikes not drawn this time are over.</summary>
        internal static void EndStrikes(bool all = false)
        {
            List<string> gone = null;
            foreach (var kv in strikes) if (all || kv.Value.Frame != Time.frameCount) (gone = gone ?? new List<string>()).Add(kv.Key);
            if (gone == null) return;
            foreach (string n in gone)
            {
                Strike s = strikes[n]; strikes.Remove(n);
                foreach (GameObject g in new[] { s.Near, s.Far, s.PlumeNear, s.PlumeFar }) if (g != null) { g.SetActive(false); UnityEngine.Object.Destroy(g); }
                foreach (Material m in new[] { s.NearMat, s.FarMat, s.PlumeNearMat, s.PlumeFarMat }) if (m != null) UnityEngine.Object.Destroy(m);
            }
        }

        // ---- What's left ----

        /// <summary>Its core and its nebula, drawn in scaled space.</summary>
        internal sealed class Left
        {
            readonly CelestialBody body; readonly PlanetKill.Wreck wreck; readonly double radius;
            readonly Quaternion frame; readonly GameObject core, cloud; readonly Material coreMat, cloudMat;
            float nextHide; readonly Kraken kraken;

            public Left(CelestialBody b, PlanetKill.Wreck w, double was)
            {
                body = b; wreck = w; radius = was;
                frame = Quaternion.Inverse(Planetarium.Rotation) * b.transform.rotation;      // (against the stars)
                if (FfwShaders.MoltenCore != null && Noise != null) { coreMat = new Material(FfwShaders.MoltenCore) { renderQueue = 2000 }; coreMat.SetTexture("_Noise", Noise); }
                else coreMat = Visuals.AlphaBlended(Texture2D.whiteTexture, new Color(0.5f, 0.2f, 0.05f, 0.5f));
                core = Sphere("FFW core of " + b.bodyName, 10, coreMat);
                if (FfwShaders.GasCloud == null || Noise == null) return;
                cloudMat = new Material(FfwShaders.GasCloud) { renderQueue = 2995 }; cloudMat.SetTexture("_Noise", Noise);
                cloudMat.SetVector("_Tone", Tone(b.bodyName));
                cloudMat.SetVector("_Axis", w.HitLocal.normalized);
                cloud = Sphere("FFW nebula of " + b.bodyName, 10, cloudMat);
                if (Kraken.Ready && b.bodyName == Jool) { kraken = new Kraken(b, frame, w.HitLocal); kraken.Gas.SetTexture("_Noise", Noise); kraken.Gas.SetVector("_Axis", w.HitLocal.normalized); }
            }

            /// <summary>It draws the gas (else the particles must).</summary>
            public static bool HasGas => FfwShaders.GasCloud != null;

            public void Draw(double t, Camera cam)
            {
                if (core == null) return;
                if (Time.time >= nextHide) { nextHide = Time.time + 1; HideOld(body); }
                Vector3 at = ScaledSpace.LocalToScaledSpace(body.position), sun = PlanetKill.SunFrom(body.position);
                float sc = (float)ScaledSpace.InverseScaleFactor, away = (cam.transform.position - at).magnitude, r = (float)body.Radius * sc, heat = (float)GasBurst.Heat(t);
                core.transform.SetPositionAndRotation(at, body.transform.rotation); core.transform.localScale = Vector3.one * r;
                coreMat.SetVector("_Sun", Quaternion.Inverse(body.transform.rotation) * sun); coreMat.SetFloat("_Heat", heat); coreMat.SetFloat("_Life", (float)(t % 100000));
                coreMat.SetFloat("_Pixel", PixelOf(cam) * Mathf.Max(away - r, r * 0.01f) / r);
                if (cloud == null) return;
                float bright = (float)GasBurst.Nebula(t);
                double big = GasBurst.CloudRadius(radius, t); Quaternion rot = (Quaternion)Planetarium.Rotation * frame;
                cloud.SetActive(bright > 0.003f);
                if (cloud.activeSelf)
                {
                    cloud.transform.SetPositionAndRotation(at, rot); cloud.transform.localScale = Vector3.one * (float)(big * sc);
                    Gas(cloudMat); if (kraken != null) Gas(kraken.Gas);
                    Balls(cloudMat, body, true, body.position, rot, big, ScaledSpace.ScaledToLocalSpace(cam.transform.position));
                }
                kraken?.Draw(t, cam, rot, big, cloud.activeSelf);

                void Gas(Material m)
                {
                    m.SetVector("_Sun", Quaternion.Inverse(rot) * sun);
                    m.SetFloat("_Burst", (float)GasBurst.Burst(t)); m.SetFloat("_Heat", heat);
                    m.SetFloat("_Flash", (float)GasBurst.Flash(t)); m.SetFloat("_Green", (float)GasBurst.Green(t));
                    m.SetVector("_First", new Vector4((float)GasBurst.Least(t), (float)GasBurst.Fresh(t), 0, 0));
                    m.SetFloat("_Thick", 2.2f + 1.6f * Mathf.Exp(-(float)Math.Min(t, 1e6) / 200)); m.SetFloat("_Bright", bright * (0.7f + 0.3f * heat));
                    m.SetFloat("_Life", (float)Math.Min(t / 60, 1e4));      // (it drifts too slowly to see, but not on fast time)
                    m.SetFloat("_Pixel", PixelOf(cam) * Mathf.Max(away / (float)(big * sc), 0.2f));
                }
            }

            /// <summary>Each physics step in flight: what swims in it may come close to a ship.</summary>
            public void Feel() { kraken?.Feel(); }

            public void Kill()
            {
                kraken?.Kill();
                foreach (GameObject g in new[] { core, cloud }) if (g != null) { g.SetActive(false); UnityEngine.Object.Destroy(g); }
                foreach (Material m in new[] { coreMat, cloudMat }) if (m != null) UnityEngine.Object.Destroy(m);
            }
        }

        // Its old look: not drawn, though its object stays (the map's marker and camera are on it).
        static readonly Dictionary<string, List<Renderer>> hidden = new Dictionary<string, List<Renderer>>();
        static void HideOld(CelestialBody b)
        {
            if (b.scaledBody == null) return;
            if (!hidden.TryGetValue(b.bodyName, out List<Renderer> mine)) hidden[b.bodyName] = mine = new List<Renderer>();
            foreach (Renderer r in b.scaledBody.GetComponentsInChildren<Renderer>(true))
                if (!r.forceRenderingOff) { r.forceRenderingOff = true; mine.Add(r); }
        }

        // ---- Its body: made small, and put back ----

        sealed class Was
        {
            public double Gee, GMag, Least; public float Spin; public float[] Warp; public string Name, Adjective;
            public readonly List<KeyValuePair<SphereCollider, float>> Colliders = new List<KeyValuePair<SphereCollider, float>>();
        }
        static readonly Dictionary<string, Was> was = new Dictionary<string, Was>();

        /// <summary>The body becomes its core (its mass, pull and size; the caller keeps those it had, and its reach).</summary>
        internal static void Shrink(CelestialBody b)
        {
            var o = new Was { Gee = b.GeeASL, GMag = b.gMagnitudeAtCenter, Least = b.minOrbitalDistance, Spin = b.inverseRotThresholdAltitude, Warp = b.timeWarpAltitudeLimits, Name = b.bodyDisplayName, Adjective = b.bodyAdjectiveDisplayName };
            was[b.bodyName] = o;
            double pull = GasBurst.CorePull(b.gravParameter, b.Radius);
            b.Mass *= GasBurst.CoreMass; b.gravParameter *= GasBurst.CoreMass; b.gMagnitudeAtCenter *= GasBurst.CoreMass;
            b.Radius *= GasBurst.CoreRadius;
            b.GeeASL = pull / PhysicsGlobals.GravitationalAcceleration;     // (KSP works its mass out from this)
            b.atmosphere = false; b.ocean = false;
            b.inverseRotThresholdAltitude = 20000;
            b.minOrbitalDistance = b.Radius + 10000;
            if (o.Warp != null) { b.timeWarpAltitudeLimits = new float[o.Warp.Length]; for (int i = 0; i < o.Warp.Length; i++) b.timeWarpAltitudeLimits[i] = o.Warp[i] * (float)GasBurst.CoreRadius; }
            // (its place in scaled space, big, would go on hiding the Sun from solar panels)
            if (b.scaledBody != null)
                foreach (SphereCollider c in b.scaledBody.GetComponents<SphereCollider>()) { o.Colliders.Add(new KeyValuePair<SphereCollider, float>(c, c.radius)); c.radius *= (float)GasBurst.CoreRadius; }
            HideOld(b);
            string name = b.displayName.LocalizeRemoveGender() + "'s Core";
            b.bodyDisplayName = name + "^N"; b.bodyAdjectiveDisplayName = name;
            Log.Info($"superlaser: {b.bodyName}'s core: {b.Radius / 1000:N0} km in radius, {b.GeeASL:0.0} g at its surface, {GasBurst.CoreMass * 100:0}% of its mass");
        }

        /// <summary>As it was (its mass, pull, size, air and reach: the caller).</summary>
        internal static void Whole(CelestialBody b)
        {
            if (!was.TryGetValue(b.bodyName, out Was o)) return;
            was.Remove(b.bodyName);
            b.GeeASL = o.Gee; b.gMagnitudeAtCenter = o.GMag; b.minOrbitalDistance = o.Least; b.inverseRotThresholdAltitude = o.Spin; b.timeWarpAltitudeLimits = o.Warp;
            b.bodyDisplayName = o.Name; b.bodyAdjectiveDisplayName = o.Adjective;
            foreach (var kv in o.Colliders) if (kv.Key != null) kv.Key.radius = kv.Value;
            if (hidden.TryGetValue(b.bodyName, out List<Renderer> mine)) foreach (Renderer r in mine) if (r != null) r.forceRenderingOff = false;
            hidden.Remove(b.bodyName);
        }

        /// <summary>Each physics step: what touches the core is gone (it has no ground for KSP to crash into).</summary>
        internal static void Touch(CelestialBody b)
        {
            foreach (Vessel v in FlightGlobals.VesselsLoaded)
            {
                if (v == null || v.packed || v.mainBody != b || (v.CoMD - b.position).magnitude > b.Radius) continue;
                Log.Info($"superlaser: {v.vesselName} fell into {b.bodyName}'s core");
                foreach (Part p in new List<Part>(v.parts)) if (p != null) p.explode();
                return;        // (the list has changed)
            }
        }
    }
}
