using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace FarFutureWeaponry
{
    /// <summary>
    /// The superlaser's huge blasts, scaled to their yield:
    ///  - unaligned tributaries meeting: <see cref="UnalignedTntPerPower"/> kg of TNT per unit of their power together;
    ///  - the main beam striking a body it can't destroy: <see cref="SurfaceTntPerPower"/> per unit, on its surface.
    /// Damage goes through BDArmory, but only out to <see cref="DamageRadius"/> (BDArmory's blast reaches
    /// 14.8 m x (kg TNT)^(1/3): a few megatons would reach tens of km, and freeze the game working it out).
    /// The look is its own, at the full yield:
    ///  - a flash;
    ///  - a fireball (max radius about 66 m x kilotons^0.4, as a nuclear one) cooling from white through orange to red;
    ///  - streaks of debris flung out;
    ///  - a shock ring;
    ///  - a glowing cloud;
    ///  - its light on the ship;
    ///  - a deep boom;
    ///  - the impact frames, as a burst.
    /// A surface blast also glows in scaled space (from orbit and on the map, never under 10 px), and leaves a dark scar
    /// that fades over <see cref="ScarDays"/> days (kept in the save).
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class Blasts : MonoBehaviour
    {
        public const double UnalignedTntPerPower = 10000;     // kg (10 t) per power
        public const double SurfaceTntPerPower = 100000;      // kg (100 t) per power
        public const float DamageRadius = 10000;              // m: BDArmory's damage only out to here
        public const double ScarDays = 3;
        const double Day = 6 * 3600;
        static double MaxDamageTnt => Math.Pow(DamageRadius / 14.8, 3);

        static Blasts instance;
        readonly List<Boom> booms = new List<Boom>();

        void Awake() { instance = this; }
        void OnDestroy()
        {
            foreach (Boom b in booms) b.Kill();
            booms.Clear();
            foreach (Far f in fars) f.Kill();
            fars.Clear();
            if (instance == this) instance = null;
        }

        /// <summary>Fireball radius (m) for a yield in kg of TNT.</summary>
        public static float FireballRadius(double kgTnt) => (float)(66 * Math.Pow(Math.Max(kgTnt, 1) / 1e6, 0.4));

        // ---- Unaligned tributaries ----

        /// <summary>The tributaries met unaligned at <paramref name="at"/> (world): the blast, its damage and look.</summary>
        public static void Unaligned(Vessel v, Vector3 at, Vector3 axis, double power)
        {
            double tnt = power * UnalignedTntPerPower;
            Damage(at, tnt, v != null ? v.vesselName : "", "superlaser tributaries");
            CelestialBody body = v != null ? v.mainBody : FlightGlobals.currentMainBody;
            if (instance == null || body == null) return;
            // (it drifts on as the ship was going: its middle moves with the ship's own velocity at the moment)
            Vector3d vel = v != null ? (FlightGlobals.RefFrameIsRotating ? v.srf_velocity : v.obt_velocity) : Vector3d.zero;
            var b = new Boom(body, tnt, axis) { Rel = (Vector3d)at - body.position, Vel = vel };
            instance.Add(b, v, at);
        }

        // ---- The main beam on a body it can't destroy ----

        sealed class Strike { public float First, Last; public bool Done; }
        static readonly Dictionary<Vessel, Strike> striking = new Dictionary<Vessel, Strike>();
        const float StrikeDelay = 0.8f;     // s on the surface before it blows (after the main beam's own impact frames)

        /// <summary>The main beam is on this body's surface here (world), every frame it is.</summary>
        public static void SurfaceHit(CelestialBody body, Vector3d point, Vessel by, double power)
        {
            if (body == null || by == null) return;
            if (!striking.TryGetValue(by, out Strike s) || Time.time - s.Last > 1) striking[by] = s = new Strike { First = Time.time };
            s.Last = Time.time;
            if (s.Done || Time.time - s.First < StrikeDelay) return;
            s.Done = true;
            double tnt = power * SurfaceTntPerPower;
            body.GetLatLonAlt(point, out double lat, out double lon, out double alt);
            Log.Info($"superlaser: {by.vesselName}'s beam ({power:N0} power) struck {body.bodyName} at {lat:0.00}, {lon:0.00}: a {tnt / 1e9:N1} Mt blast");
            if (by.isActiveVessel)
                ScreenMessages.PostScreenMessage($"The superlaser strikes {body.displayName.LocalizeRemoveGender()}: a {tnt / 1e9:N1} megaton blast", 4, ScreenMessageStyle.UPPER_CENTER);
            // damage: only if a loaded craft is near enough to be hurt
            foreach (Vessel v in FlightGlobals.VesselsLoaded)
                if (v != null && (v.CoMD - point).magnitude < DamageRadius + 500) { Damage((Vector3)point, tnt, by.vesselName, "superlaser"); break; }
            float R = FireballRadius(tnt);
            // the scar, and the glow seen from afar
            scars.Add(new Scar { Body = body.bodyName, Lat = lat, Lon = lon, Radius = R * 8, At = Planetarium.GetUniversalTime() });
            fars.Add(new Far(body, lat, lon, alt, R));
            // close enough to see it in the loaded scene: the full blast there too
            if (instance != null && FlightGlobals.ActiveVessel != null && (FlightGlobals.ActiveVessel.CoMD - point).magnitude < 3e5)
                instance.Add(new Boom(body, tnt, Vector3.zero) { Surface = true, Lat = lat, Lon = lon, Alt = alt }, by, (Vector3)point);
            else if (Watching((Vector3)point)) Frames(by, null, (Vector3)point, R);
        }

        // On screen, from the flight camera.
        static bool Watching(Vector3 at)
        {
            Camera c = FlightCamera.fetch != null ? FlightCamera.fetch.mainCamera : null;
            if (c == null || MapView.MapIsEnabled) return false;
            Vector3 p = c.WorldToViewportPoint(at);
            return p.z > 0 && p.x > -0.05f && p.x < 1.05f && p.y > -0.05f && p.y < 1.05f;
        }

        static void Frames(Vessel v, Renderer core, Vector3 at, float radius)
        {
            if (v == null || !v.isActiveVessel) return;
            ScreenFx.Impact(v, () => core != null ? new[] { core } : new Renderer[0], at, Vector3.up, radius * 2, burst: true);
        }

        static void Damage(Vector3 at, double tnt, string source, string weapon)
        {
            float t = (float)Math.Min(tnt, MaxDamageTnt);
            Bda.CreateExplosion(at, t, "FarFutureWeaponry/FX/Hits/rodBlast", "FarFutureWeaponry/Sounds/superlaserImpact", source, weapon);
        }

        void Add(Boom b, Vessel by, Vector3 at)
        {
            booms.Add(b);
            b.Build();
            if (by != null && by.isActiveVessel && (Watching(at) || (by.CoMD - (Vector3d)at).magnitude < b.R * 20)) Frames(by, b.Core, at, b.R);
            Sound(at, b.R);
        }

        static SuperlaserVoice bang, roll;
        static void Sound(Vector3 at, float R)
        {
            float g = 1;
            Vessel a = FlightGlobals.ActiveVessel;
            if (a != null) g = Mathf.Clamp(1.4f - 0.35f * Mathf.Log10(Mathf.Max(1, (float)(a.CoMD - (Vector3d)at).magnitude / R)), 0.15f, 1.4f);
            if (bang == null || !bang.Alive) bang = new SuperlaserVoice("FFW blast bang");
            if (roll == null || !roll.Alive) roll = new SuperlaserVoice("FFW blast roll");
            bang.Play("superlaserFire", false, g, 0.6f);
            roll.Play("superlaserMainLoop", false, g * 0.7f, 0.55f);
        }

        void LateUpdate()
        {
            for (int i = booms.Count - 1; i >= 0; i--)
                if (!booms[i].Draw(Time.deltaTime)) { booms[i].Kill(); booms.RemoveAt(i); }
        }

        // ---- The blast, in the loaded scene ----

        sealed class Boom
        {
            public readonly CelestialBody Body;
            public bool Surface; public double Lat, Lon, Alt;     // on a surface: fixed to it
            public Vector3d Rel, Vel;                             // else: from the body's middle, drifting
            public readonly float R, Born; readonly Vector3 axis;
            public Renderer Core => core;
            const float Life = 45;
            GameObject go; ParticleSystem glows, streaks, ring, cloud; MeshRenderer core; Material coreMat; Light light; Mesh sphere;
            Vector3[] sd, rd, cd; float[] ss, cs;
            readonly int seed;

            public Boom(CelestialBody body, double tnt, Vector3 axis)
            {
                Body = body; R = FireballRadius(tnt); Born = Time.time; this.axis = axis; seed = Environment.TickCount;
            }

            Vector3 Where => Surface ? (Vector3)Body.GetWorldSurfacePosition(Lat, Lon, Alt) : (Vector3)(Body.position + Rel);

            public void Build()
            {
                var rnd = new Random(seed);
                go = new GameObject("FFW superlaser blast");
                glows = Ps(go, "glows", Visuals.Glow, ParticleSystemRenderMode.Billboard, 4, false);
                streaks = Ps(go, "streaks", Visuals.Glow, ParticleSystemRenderMode.Stretch, 600, false);
                ring = Ps(go, "ring", Visuals.Glow, ParticleSystemRenderMode.Billboard, 400, false);
                cloud = Ps(go, "cloud", AirFx.PuffTex, ParticleSystemRenderMode.Billboard, 90, false);
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                UnityEngine.Object.Destroy(s.GetComponent<Collider>());
                s.name = "core"; s.transform.SetParent(go.transform, false);
                core = s.GetComponent<MeshRenderer>();
                // (its own copy of the sphere, coloured white: the particle shaders multiply by the vertex colour, and the
                // built-in sphere has none)
                MeshFilter mf = s.GetComponent<MeshFilter>();
                sphere = UnityEngine.Object.Instantiate(mf.sharedMesh);
                var white = new Color32[sphere.vertexCount]; for (int i = 0; i < white.Length; i++) white[i] = new Color32(255, 255, 255, 255);
                sphere.colors32 = white; mf.sharedMesh = sphere;
                coreMat = Visuals.Additive(Visuals.Glow, Color.white);
                coreMat.mainTexture = Texture2D.whiteTexture;
                core.sharedMaterial = coreMat;
                core.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; core.receiveShadows = false;
                var lg = new GameObject("light"); lg.transform.SetParent(go.transform, false);
                light = lg.AddComponent<Light>(); light.type = LightType.Point; light.shadows = LightShadows.None;
                Vector3 up = Up();
                sd = new Vector3[600]; ss = new float[600];
                for (int i = 0; i < sd.Length; i++)
                {
                    Vector3 d = Dir(rnd);
                    if (Surface && Vector3.Dot(d, up) < -0.05f) d = Vector3.Reflect(d, up);       // (not into the ground)
                    sd[i] = d; ss[i] = (float)(0.35 + 0.65 * Math.Pow(rnd.NextDouble(), 0.5));
                }
                Vector3 n = Surface || axis == Vector3.zero ? up : axis.normalized;
                Vector3 t0 = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                rd = new Vector3[400];
                for (int i = 0; i < rd.Length; i++) rd[i] = Quaternion.AngleAxis(360f * i / rd.Length + (float)rnd.NextDouble() * 2, n) * t0;
                cd = new Vector3[90]; cs = new float[90];
                for (int i = 0; i < cd.Length; i++)
                {
                    Vector3 d = Dir(rnd);
                    if (Surface && Vector3.Dot(d, up) < 0) d = Vector3.Reflect(d, up);
                    cd[i] = d; cs[i] = (float)(0.6 + 0.8 * rnd.NextDouble());
                }
            }

            Vector3 Up() { Vector3 u = Where - (Vector3)Body.position; return u.sqrMagnitude > 1 ? u.normalized : Vector3.up; }

            static Vector3 Dir(Random r)
            {
                double z = 2 * r.NextDouble() - 1, a = 2 * Math.PI * r.NextDouble(), s = Math.Sqrt(1 - z * z);
                return new Vector3((float)(s * Math.Cos(a)), (float)(s * Math.Sin(a)), (float)z);
            }

            static ParticleSystem Ps(GameObject g, string name, Texture tex, ParticleSystemRenderMode mode, int max, bool alpha)
            {
                var c = new GameObject(name); c.transform.SetParent(g.transform, false);
                var ps = c.AddComponent<ParticleSystem>();
                var main = ps.main; main.maxParticles = max; main.simulationSpace = ParticleSystemSimulationSpace.World; main.simulationSpeed = 0; main.playOnAwake = false;
                var em = ps.emission; em.enabled = false;
                var r = c.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = alpha ? Visuals.AlphaBlended(tex, new Color(0.5f, 0.5f, 0.5f, 0.5f)) : Visuals.Additive(tex, Color.white);
                r.maxParticleSize = 50; r.renderMode = mode;
                if (mode == ParticleSystemRenderMode.Stretch) { r.lengthScale = 1; r.velocityScale = 1; }
                ps.Play(); ps.Pause();
                return ps;
            }

            static ParticleSystem.Particle P(Vector3 at, float size, Color c, Vector3 vel = default) => new ParticleSystem.Particle
            {
                position = at, startSize = size, velocity = vel, startColor = new Color(c.r, c.g, c.b, 1), remainingLifetime = 1e6f, startLifetime = 1e6f
            };

            ParticleSystem.Particle[] gp = new ParticleSystem.Particle[4], sp = new ParticleSystem.Particle[600], rp = new ParticleSystem.Particle[400], cp = new ParticleSystem.Particle[90];

            public bool Draw(float dt)
            {
                if (go == null || Body == null) return false;
                float t = Time.time - Born;
                if (t > Life) return false;
                if (!Surface) Rel += Vel * dt;
                Vector3 c = Where, up = Up();
                float grow = 1 - Mathf.Exp(-t / 0.6f), r = R * grow;
                float T = 1500 + 8500 * Mathf.Exp(-t / 1.6f), bright = Mathf.Exp(-t / 7);
                float flash = t < 0.25f ? 1 : Mathf.Exp(-(t - 0.25f) / 0.45f);
                Color hot = PlanetKill.Blast.Blackbody(T);
                // the fireball
                core.transform.position = c + (Surface ? up * r * 0.3f * Mathf.Clamp01(t / 8) : Vector3.zero);    // (rising, on a surface)
                core.transform.localScale = Vector3.one * (r * 1.6f + 1);
                coreMat.SetColor("_TintColor", hot * (0.5f * bright));
                int g = 0;
                gp[g++] = P(c, R * 9 * flash + 1, Color.white * flash);
                gp[g++] = P(core.transform.position, r * 2.8f + 1, hot * bright);
                gp[g++] = P(core.transform.position, r * 6 + 1, PlanetKill.Blast.Blackbody(2200) * (0.3f * bright));
                glows.SetParticles(gp, g);
                // debris flung out
                float fling = R * 4 * (1 - Mathf.Exp(-t / 2.5f)), sfade = Mathf.Exp(-t / 9);
                Color sc = PlanetKill.Blast.Blackbody(1300 + 5000 * Mathf.Exp(-t / 2.5f)) * sfade;
                for (int i = 0; i < sp.Length; i++)
                    sp[i] = P(c + sd[i] * (fling * ss[i]), R * 0.05f, sc, sd[i] * (R * 0.35f * ss[i] * Mathf.Exp(-t / 4)));
                streaks.SetParticles(sp, sp.Length);
                // the shock ring
                float rr = R * 8 * (1 - Mathf.Exp(-t / 3)), rfade = Mathf.Exp(-t / 5);
                Color rc = Color.Lerp(PlanetKill.Blast.Blackbody(2400), new Color(0.85f, 0.9f, 1), Mathf.Exp(-t / 1.5f)) * (0.6f * rfade);
                for (int i = 0; i < rp.Length; i++) rp[i] = P(c + rd[i] * rr, R * 0.2f * (1 + t * 0.05f), rc);
                ring.SetParticles(rp, rfade > 0.01f ? rp.Length : 0);
                // the glowing cloud
                float cfade = Mathf.Clamp01(t / 0.6f) * Mathf.Exp(-t / 14);
                Color cc = PlanetKill.Blast.Blackbody(1200 + 3000 * Mathf.Exp(-t / 3)) * (0.12f * cfade);
                float spread = R * 1.8f * (1 - Mathf.Exp(-t / 4));
                for (int i = 0; i < cp.Length; i++) cp[i] = P(c + cd[i] * (spread * cs[i]) + (Surface ? up * R * 0.05f * t : Vector3.zero), R * cs[i] * (0.9f + t / 12), cc);
                cloud.SetParticles(cp, cp.Length);
                // its light
                light.transform.position = c;
                light.color = hot; light.range = R * 40; light.intensity = 6 * Mathf.Exp(-t / 1.2f) + 2 * flash;
                light.enabled = light.intensity > 0.02f;
                if (t < 3) Vfxr.Glow(c, R * 3 * (0.4f + flash), 2.5f * flash + bright, 0.3f, hot, Color.white);
                return true;
            }

            public void Kill()
            {
                if (go != null) UnityEngine.Object.Destroy(go);
                if (coreMat != null) UnityEngine.Object.Destroy(coreMat);
                if (sphere != null) UnityEngine.Object.Destroy(sphere);
                go = null;
            }
        }

        // ---- Seen from afar (scaled space): a surface blast's glow, and its scar ----

        sealed class Far
        {
            readonly string body; readonly double lat, lon, alt; readonly float R, born;
            GameObject go; ParticleSystem ps;
            readonly ParticleSystem.Particle[] p = new ParticleSystem.Particle[3];
            public Far(CelestialBody b, double lat, double lon, double alt, float R) { body = b.bodyName; this.lat = lat; this.lon = lon; this.alt = alt; this.R = R; born = Time.time; }

            public bool Draw()
            {
                float t = Time.time - born;
                if (t > 120) return false;
                CelestialBody b = FlightGlobals.GetBodyByName(body);
                if (b == null) return false;
                if (go == null)
                {
                    go = new GameObject("FFW blast far") { layer = 10 };
                    ps = go.AddComponent<ParticleSystem>();
                    var main = ps.main; main.maxParticles = 3; main.simulationSpace = ParticleSystemSimulationSpace.World; main.simulationSpeed = 0; main.playOnAwake = false;
                    var em = ps.emission; em.enabled = false;
                    var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = Visuals.Additive(Visuals.Glow, Color.white); r.maxParticleSize = 50;
                    ps.Play(); ps.Pause();
                }
                float sc = (float)ScaledSpace.InverseScaleFactor;
                Vector3 at = ScaledSpace.LocalToScaledSpace(b.GetWorldSurfacePosition(lat, lon, alt + R * 0.5));
                float px = PixelSize(at);
                float flash = t < 0.3f ? 1 : Mathf.Exp(-(t - 0.3f) / 0.8f), glow = Mathf.Exp(-t / 25);
                Color hot = PlanetKill.Blast.Blackbody(1400 + 6000 * Mathf.Exp(-t / 4));
                p[0] = Particle(at, Mathf.Max(R * 10 * sc, px * 30) * flash, Color.white * flash);
                p[1] = Particle(at, Mathf.Max(R * 3 * sc, px * 10), hot * glow);
                p[2] = Particle(at, Mathf.Max(R * 9 * sc, px * 18), PlanetKill.Blast.Blackbody(2000) * (0.35f * glow));
                ps.SetParticles(p, 3);
                return true;
            }

            static ParticleSystem.Particle Particle(Vector3 at, float size, Color c) => new ParticleSystem.Particle
            { position = at, startSize = size, startColor = new Color(c.r, c.g, c.b, 1), remainingLifetime = 1e6f, startLifetime = 1e6f };

            public void Kill() { if (go != null) UnityEngine.Object.Destroy(go); go = null; }
        }
        static readonly List<Far> fars = new List<Far>();

        /// <summary>The scaled-space size of one pixel at this (scaled-space) point, for the camera drawing scaled space.</summary>
        static float PixelSize(Vector3 at)
        {
            Camera c = MapView.MapIsEnabled || HighLogic.LoadedScene == GameScenes.TRACKSTATION ? PlanetariumCamera.Camera
                     : ScaledCamera.Instance != null ? ScaledCamera.Instance.cam : null;
            if (c == null) return 0;
            float d = Vector3.Distance(c.transform.position, at);
            return 2 * d * Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(Screen.height, 1);
        }

        internal sealed class Scar { public string Body; public double Lat, Lon, At, Ground = double.NaN; public float Radius; public GameObject Go; public Material Mat; }
        internal static readonly List<Scar> scars = new List<Scar>();
        static Texture2D scarTex;

        /// <summary>Drawn every frame (PlanetKill, in every scene that shows the planets): the far glows and the scars.</summary>
        internal static void DrawFar()
        {
            for (int i = fars.Count - 1; i >= 0; i--) if (!fars[i].Draw()) { fars[i].Kill(); fars.RemoveAt(i); }
            double now = Planetarium.GetUniversalTime();
            for (int i = scars.Count - 1; i >= 0; i--)
            {
                Scar s = scars[i];
                double age = now - s.At;
                if (age > ScarDays * Day) { DropScar(s); scars.RemoveAt(i); continue; }
                CelestialBody b = FlightGlobals.GetBodyByName(s.Body);
                if (b == null || PlanetKill.IsDestroyed(b)) { DropScar(s); continue; }
                if (s.Go == null) MakeScar(s);
                if (double.IsNaN(s.Ground)) s.Ground = b.pqsController != null ? Math.Max(0, b.TerrainAltitude(s.Lat, s.Lon, true)) : 0;   // (once)
                Vector3d w = b.GetWorldSurfacePosition(s.Lat, s.Lon, s.Ground + b.Radius * 0.004);
                Vector3 at = ScaledSpace.LocalToScaledSpace(w), up = (w - b.position).normalized;
                s.Go.transform.SetPositionAndRotation(at, Quaternion.FromToRotation(Vector3.up, up));
                s.Go.transform.localScale = Vector3.one * (s.Radius * 2 * (float)ScaledSpace.InverseScaleFactor);
                float fade = (float)Math.Pow(1 - age / (ScarDays * Day), 1.3);
                s.Mat.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f * fade));
            }
        }

        static void MakeScar(Scar s)
        {
            s.Go = new GameObject("FFW scar") { layer = 10 };
            var mesh = new Mesh { name = "FFW scar" };
            mesh.vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(0.5f, 0, -0.5f) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            s.Go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = s.Go.AddComponent<MeshRenderer>();
            s.Mat = Visuals.AlphaBlended(ScarTex, new Color(0.5f, 0.5f, 0.5f, 0.5f));
            r.sharedMaterial = s.Mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        }

        static void DropScar(Scar s)
        {
            if (s.Go != null) { UnityEngine.Object.Destroy(s.Go.GetComponent<MeshFilter>().sharedMesh); UnityEngine.Object.Destroy(s.Go); }
            if (s.Mat != null) UnityEngine.Object.Destroy(s.Mat);
            s.Go = null; s.Mat = null;
        }

        internal static void ClearScars() { foreach (Scar s in scars) DropScar(s); scars.Clear(); }

        // A ragged dark blot: black in the middle, browner and patchy towards its edge, with rays.
        static Texture2D ScarTex
        {
            get
            {
                if (scarTex != null) return scarTex;
                const int N = 256;
                var rnd = new Random(77);
                var ph = new float[6]; for (int i = 0; i < 6; i++) ph[i] = (float)rnd.NextDouble() * 6.283f;
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = (x + 0.5f) / N * 2 - 1, dy = (y + 0.5f) / N * 2 - 1, r = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx);
                        float edge = 0.62f + 0.08f * Mathf.Sin(a * 5 + ph[0]) + 0.05f * Mathf.Sin(a * 11 + ph[1]) + 0.03f * Mathf.Sin(a * 23 + ph[2]);
                        float rays = Mathf.Pow(Mathf.Abs(Mathf.Sin(a * 9 + ph[3]) * Mathf.Sin(a * 4 + ph[4])), 6) * 0.35f;
                        float k = Mathf.Clamp01((edge + rays - r) / 0.25f);
                        float dark = Mathf.Lerp(0.16f, 0.02f, Mathf.Clamp01(1 - r / edge));
                        px[y * N + x] = new Color32((byte)(dark * 255 * 1.2f), (byte)(dark * 255), (byte)(dark * 255 * 0.85f), (byte)(k * k * 235));
                    }
                scarTex = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "FFW scar", hideFlags = HideFlags.HideAndDontSave };
                scarTex.SetPixels32(px); scarTex.Apply(true, true);
                return scarTex;
            }
        }

        internal static void Save(ConfigNode node)
        {
            foreach (Scar s in scars)
            {
                ConfigNode n = node.AddNode("SCAR");
                n.AddValue("body", s.Body);
                n.AddValue("lat", s.Lat.ToString("R")); n.AddValue("lon", s.Lon.ToString("R"));
                n.AddValue("radius", s.Radius.ToString("R")); n.AddValue("at", s.At.ToString("R"));
            }
        }

        internal static void Load(ConfigNode node)
        {
            ClearScars();
            var inv = System.Globalization.CultureInfo.InvariantCulture; var f = System.Globalization.NumberStyles.Float;
            foreach (ConfigNode n in node.GetNodes("SCAR"))
            {
                var s = new Scar { Body = n.GetValue("body") };
                double.TryParse(n.GetValue("lat"), f, inv, out s.Lat); double.TryParse(n.GetValue("lon"), f, inv, out s.Lon);
                double.TryParse(n.GetValue("at"), f, inv, out s.At); float.TryParse(n.GetValue("radius"), f, inv, out s.Radius);
                if (!string.IsNullOrEmpty(s.Body) && s.Radius > 0) scars.Add(s);
            }
        }
    }
}
