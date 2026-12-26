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
    ///  - an expanding glow that slowly fades, as an exploding planet's;
    ///  - its light on the ship;
    ///  - a deep boom;
    ///  - the impact frames, as a burst.
    /// A surface blast also glows in scaled space (from orbit and on the map, never under 10 px), and leaves a crater in the
    /// ground for good (<see cref="Craters"/>; kept in the save), and a dark scar where that's seen from afar (only from there).
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class Blasts : MonoBehaviour
    {
        public const double UnalignedTntPerPower = 10000;     // kg (10 t) per power
        public const double SurfaceTntPerPower = 100000;      // kg (100 t) per power
        public const float DamageRadius = 10000;              // m: BDArmory's damage only out to here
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
            instance.Add(b, v, at, power);
        }

        // ---- A beam accumulator going off ----

        /// <summary>Everything an accumulator held (power x seconds) at once: a blast as big as the beam it could have kept up for
        /// BeamStore.BlastSeconds would make, unaligned. Near the ground, it's on the ground: it leaves a scar.</summary>
        public static void Stored(Vessel v, Vector3 at, Vector3 axis, double stored, BeamLook look)
        {
            double power = Core.BeamStore.Worth(stored), tnt = power * UnalignedTntPerPower;
            CelestialBody body = v != null ? v.mainBody : FlightGlobals.currentMainBody;
            // (enough to destroy the planet, or it's being destroyed: that's all there is to see, and none of a lesser blast's own)
            if (PlanetKill.Bomb(body, at, stored) || PlanetKill.Ending(body))
            {
                Log.Info($"superlaser: an accumulator went off on {v?.vesselName} ({stored:N0} power-seconds), and {body.bodyName} goes with it");
                Visuals.Sparkle(at, 120, look.Colour, 6, 90);
                BurnUp(body, at, Math.Min(FireballRadius(tnt), 2500));
                if (instance != null) Sound(at, FireballRadius(tnt));
                return;
            }
            Log.Info($"superlaser: an accumulator went off on {v?.vesselName}: {stored:N0} power-seconds, a {tnt / 1e9:N3} Mt blast");
            if (v == FlightGlobals.ActiveVessel)
                ScreenMessages.PostScreenMessage($"A beam accumulator goes off: {(tnt >= 1e8 ? $"a {tnt / 1e9:N1} megaton" : tnt >= 1e6 ? $"a {tnt / 1e6:N1} kiloton" : $"a {tnt / 1e3:N1} ton")} blast!", 6, ScreenMessageStyle.UPPER_CENTER);
            Visuals.Sparkle(at, 120, look.Colour, 6, 90);
            Damage(at, tnt, v != null ? v.vesselName : "", "beam accumulator");
            if (instance == null || body == null) return;
            float R = FireballRadius(tnt);
            body.GetLatLonAlt(at, out double lat, out double lon, out double alt);
            double ground = body.pqsController != null ? Math.Max(body.TerrainAltitude(lat, lon), body.ocean ? 0 : double.MinValue) : 0;
            if (alt - ground < R)
            {
                AddScar(body, lat, lon, R * 8);
                if (R > 50) fars.Add(new Far(body, lat, lon, alt, R));
                if (body.atmosphere && R > 50 && !GasGiant.Is(body)) AirHoles.Pierce(body, ((Vector3)body.transform.InverseTransformDirection((Vector3)((Vector3d)at - body.position))).normalized, ScreenFx.Intensity(power), 3, false, R);
                instance.Add(new Boom(body, tnt, Vector3.zero) { Surface = true, Lat = lat, Lon = lon, Alt = alt }, v, at, power);
                return;
            }
            Vector3d vel = v != null ? (FlightGlobals.RefFrameIsRotating ? v.srf_velocity : v.obt_velocity) : Vector3d.zero;
            instance.Add(new Boom(body, tnt, axis) { Rel = (Vector3d)at - body.position, Vel = vel }, v, at, power);
        }

        // ---- The main beam on a body it can't destroy ----

        sealed class Strike { public float First, Last; public bool Done; }
        static readonly Dictionary<Vessel, Strike> striking = new Dictionary<Vessel, Strike>();
        const float StrikeDelay = 0.8f;     // s on the surface before it blows (after the main beam's own impact frames)

        /// <summary>The main beam is on this body's surface here (world), every frame it is.</summary>
        public static void SurfaceHit(CelestialBody body, Vector3d point, Vessel by, double power)
        {
            if (body == null || by == null || PlanetKill.Ending(body)) return;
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
            AddScar(body, lat, lon, R * 8);
            fars.Add(new Far(body, lat, lon, alt, R));
            AirHoles.Pierce(body, ((Vector3)body.transform.InverseTransformDirection((Vector3)(point - body.position))).normalized, ScreenFx.Intensity(power), 3, false, R);
            // close enough to see it in the loaded scene: the full blast there too
            if (instance != null && FlightGlobals.ActiveVessel != null && (FlightGlobals.ActiveVessel.CoMD - point).magnitude < 3e5)
                instance.Add(new Boom(body, tnt, Vector3.zero) { Surface = true, Lat = lat, Lon = lon, Alt = alt }, by, (Vector3)point, power);
        }

        // On screen, from the flight camera.
        static bool Watching(Vector3 at)
        {
            Camera c = FlightCamera.fetch != null ? FlightCamera.fetch.mainCamera : null;
            if (c == null || MapView.MapIsEnabled) return false;
            Vector3 p = c.WorldToViewportPoint(at);
            return p.z > 0 && p.x > -0.05f && p.x < 1.05f && p.y > -0.05f && p.y < 1.05f;
        }

        const double SurfaceFramesWithin = 100000;      // m from where the beam hits a body it can't destroy: impact frames

        static void Frames(Vessel v, Renderer core, Vector3 at, float radius, double power)
        {
            if (v == null || !v.isActiveVessel) return;
            ScreenFx.Impact(v, () => core != null ? new[] { core } : new Renderer[0], at, Vector3.up, radius * 2, power, burst: true);
        }

        // Damage waits until the impact frames are over (BDArmory's blast is heavy: the frames would stutter), at most 3 s;
        // its place is kept in the body's frame (the floating origin moves).
        sealed class Due { public CelestialBody Body; public Vector3d Rel; public double Tnt; public string Source, Weapon; public float From; }
        static readonly List<Due> due = new List<Due>();

        static void Damage(Vector3 at, double tnt, string source, string weapon)
        {
            CelestialBody b = FlightGlobals.currentMainBody;
            if (b == null) { Hurt(at, tnt, source, weapon); return; }
            due.Add(new Due { Body = b, Rel = (Vector3d)at - b.position, Tnt = tnt, Source = source, Weapon = weapon, From = Time.time });
        }

        // Craft in the middle of a blast that's destroying the planet: gone with the flash, without hundreds of parts and buildings
        // blowing up one by one.
        static readonly List<KeyValuePair<Due, double>> burning = new List<KeyValuePair<Due, double>>();
        static void BurnUp(CelestialBody b, Vector3 at, double within)
        {
            if (burning.Count == 0) burning.Add(new KeyValuePair<Due, double>(new Due { Body = b, Rel = (Vector3d)at - b.position, From = Time.time }, within));
        }
        static void BurnDue()
        {
            if (burning.Count == 0 || Time.time - burning[0].Key.From < 0.1f) return;
            Due d = burning[0].Key; double within = burning[0].Value;
            foreach (Vessel v in new List<Vessel>(FlightGlobals.VesselsLoaded))
            {
                if (v == null || d.Body == null || (v.GetWorldPos3D() - (d.Body.position + d.Rel)).magnitude > within) continue;
                Log.Info($"superlaser: {v.vesselName} burnt up in the blast");
                try { v.Die(); } catch (Exception e) { Log.Warn($"superlaser: couldn't destroy {v.vesselName}: {e.Message}"); }
            }
            burning.Clear();
        }

        static void DamageDue()
        {
            for (int i = due.Count - 1; i >= 0; i--)
            {
                Due d = due[i];
                float age = Time.time - d.From;
                if (age < 0.1f || (ScreenFx.Busy && age < 3)) continue;
                due.RemoveAt(i);
                if (d.Body != null) Hurt((Vector3)(d.Body.position + d.Rel), d.Tnt, d.Source, d.Weapon);
            }
        }

        static void Hurt(Vector3 at, double tnt, string source, string weapon)
        {
            float t = (float)Math.Min(tnt, MaxDamageTnt);
            Bda.CreateExplosion(at, t, "FarFutureWeaponry/FX/Hits/rodBlast", "FarFutureWeaponry/Sounds/superlaserImpact", source, weapon);
        }

        void Add(Boom b, Vessel by, Vector3 at, double power)
        {
            booms.Add(b);
            b.Build();
            // (on the ground: only for those near where it hit)
            double far = by != null ? (by.CoMD - (Vector3d)at).magnitude : 0;
            if (by != null && by.isActiveVessel && (b.Surface ? far < SurfaceFramesWithin : Watching(at) || far < b.R * 20)) Frames(by, b.Core, at, b.R, power);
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
            BurnDue(); DamageDue();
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
            public Renderer Core => null;
            const float Life = 45;
            // A surface blast is drawn with the solid scene (blending all the same), before the air is: Scatterer's haze and
            // sky and EVE's clouds then lie over it.
            const int UnderAir = 2490;
            GameObject go; ParticleSystem glows, streaks, ring, haze; Light light; readonly List<Material> mats = new List<Material>();
            Vector3[] sd, rd; float[] ss;
            const int Layers = 10, Streaks = 1400, RingN = 900;     // the glow's nested layers; debris; the shock ring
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
                streaks = Ps(go, "streaks", Visuals.Glow, ParticleSystemRenderMode.Stretch, Streaks, false);
                ring = Ps(go, "ring", Visuals.Glow, ParticleSystemRenderMode.Billboard, RingN, false);
                haze = Ps(go, "haze", PlanetKill.Blast.HazeTexture, ParticleSystemRenderMode.Billboard, Layers, false);
                var lg = new GameObject("light"); lg.transform.SetParent(go.transform, false);
                light = lg.AddComponent<Light>(); light.type = LightType.Point; light.shadows = LightShadows.None;
                foreach (ParticleSystemRenderer r in go.GetComponentsInChildren<ParticleSystemRenderer>())
                { mats.Add(r.sharedMaterial); if (Surface && Body.atmosphere) r.sharedMaterial.renderQueue = UnderAir; }
                Vector3 up = Up();
                sd = new Vector3[Streaks]; ss = new float[Streaks];
                for (int i = 0; i < sd.Length; i++)
                {
                    Vector3 d = Dir(rnd);
                    if (Surface && Vector3.Dot(d, up) < -0.05f) d = Vector3.Reflect(d, up);       // (not into the ground)
                    sd[i] = d; ss[i] = (float)(0.35 + 0.65 * Math.Pow(rnd.NextDouble(), 0.5));
                }
                Vector3 n = Surface || axis == Vector3.zero ? up : axis.normalized;
                Vector3 t0 = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                rd = new Vector3[RingN];
                for (int i = 0; i < rd.Length; i++) rd[i] = Quaternion.AngleAxis(360f * i / rd.Length + (float)rnd.NextDouble() * 2, n) * t0;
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

            ParticleSystem.Particle[] gp = new ParticleSystem.Particle[4], sp = new ParticleSystem.Particle[Streaks], rp = new ParticleSystem.Particle[RingN], hp = new ParticleSystem.Particle[Layers];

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
                // the fireball: a white-hot glow, cooling as it grows
                Vector3 mid = c + (Surface ? up * r * 0.3f * Mathf.Clamp01(t / 8) : Vector3.zero);    // (rising, on a surface)
                int g = 0;
                gp[g++] = P(c, R * 9 * flash + 1, Color.white * flash);
                gp[g++] = P(mid, r * 2.8f + 1, hot * bright);
                gp[g++] = P(mid, r * 6 + 1, PlanetKill.Blast.Blackbody(2200) * (0.3f * bright));
                glows.SetParticles(gp, g);
                // debris flung out
                float fling = R * 4 * (1 - Mathf.Exp(-t / 2.5f)), sfade = Mathf.Exp(-t / 9);
                Color sc = PlanetKill.Blast.Blackbody(1300 + 5000 * Mathf.Exp(-t / 2.5f)) * sfade;
                for (int i = 0; i < sp.Length; i++)
                    sp[i] = P(c + sd[i] * (fling * ss[i]), R * (0.016f + 0.034f * ((i * 7919) % 101) / 101f), sc * (0.6f + 0.8f * ((i * 6151) % 89) / 89f), sd[i] * (R * 0.35f * ss[i] * Mathf.Exp(-t / 4)));
                streaks.SetParticles(sp, sp.Length);
                // the shock ring
                float rr = R * 8 * (1 - Mathf.Exp(-t / 3)), rfade = Mathf.Exp(-t / 5);
                Color rc = Color.Lerp(PlanetKill.Blast.Blackbody(2400), new Color(0.85f, 0.9f, 1), Mathf.Exp(-t / 1.5f)) * (0.6f * rfade);
                for (int i = 0; i < rp.Length; i++) rp[i] = P(c + rd[i] * (rr * (0.975f + 0.05f * ((i * 5077) % 97) / 97f)), R * (0.12f + 0.12f * ((i * 3571) % 83) / 83f) * (1 + t * 0.05f), rc * 0.6f);
                ring.SetParticles(rp, rfade > 0.01f ? rp.Length : 0);
                // then a glow, expanding and slowly fading (as a planet's debris cloud): nested soft layers, the inner ones
                // hotter, each spreading out at its own pace, cooling from yellow to a dull red
                for (int i = 0; i < Layers; i++)
                {
                    float k = (i + 1f) / Layers;                       // (0: innermost)
                    float size = R * (2 + 14 * k) * (1 - Mathf.Exp(-t / (2 + 5 * k))) + 1;
                    float fade = Mathf.Clamp01(t / 0.4f) * Mathf.Exp(-t / (12 + 10 * k)) * (1 - t / Life);
                    Color hc = PlanetKill.Blast.Blackbody(1100 + 2600 * Mathf.Exp(-t / (4 + 4 * k)) * (1.2f - 0.5f * k)) * (0.32f * 6 / Layers * fade * (1.15f - 0.6f * k));
                    hp[i] = P(mid + (Surface ? up * R * 0.04f * t * k : Vector3.zero), size, hc);
                }
                haze.SetParticles(hp, Layers);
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
                foreach (Material m in mats) if (m != null) UnityEngine.Object.Destroy(m);
                mats.Clear(); go = null;
            }
        }

        // ---- Seen from afar (scaled space): a surface blast's glow, and its scar ----

        sealed class Far
        {
            readonly string body; readonly double lat, lon, alt; readonly float R, born;
            GameObject go; ParticleSystem ps;
            const int Sparks = 260, Ring = 220, Glows = 6;
            readonly ParticleSystem.Particle[] p = new ParticleSystem.Particle[Glows + Sparks + Ring];
            readonly Vector3[] fly = new Vector3[Sparks + Ring]; readonly float[] far = new float[Sparks + Ring], big = new float[Sparks + Ring];
            Material mat;
            public Far(CelestialBody b, double lat, double lon, double alt, float R)
            {
                body = b.bodyName; this.lat = lat; this.lon = lon; this.alt = alt; this.R = R; born = Time.time;
                var rnd = new Random((int)(lat * 1000 + lon * 77));
                float F() => (float)rnd.NextDouble();
                for (int i = 0; i < fly.Length; i++)
                {
                    float a = F() * 6.2831853f, up = i < Sparks ? 0.15f + 0.85f * F() : 0.02f;     // (y: up)
                    float s = Mathf.Sqrt(Mathf.Max(0, 1 - up * up));
                    fly[i] = new Vector3(s * Mathf.Cos(a), up, s * Mathf.Sin(a));
                    far[i] = i < Sparks ? 0.25f + 0.75f * F() : 0.95f + 0.1f * F(); big[i] = 0.5f + F();
                }
            }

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
                    var main = ps.main; main.maxParticles = p.Length; main.simulationSpace = ParticleSystemSimulationSpace.World; main.simulationSpeed = 0; main.playOnAwake = false;
                    var em = ps.emission; em.enabled = false;
                    var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat = Visuals.Additive(Visuals.Glow, Color.white); r.maxParticleSize = 50;
                    mat.renderQueue = PlanetKill.Blast.Under + 6;     // (under the air: see there)
                    ps.Play(); ps.Pause();
                }
                float sc = (float)ScaledSpace.InverseScaleFactor;
                Vector3 at = ScaledSpace.LocalToScaledSpace(b.GetWorldSurfacePosition(lat, lon, alt + R * 0.5));
                float seen = Seen(b);
                if (seen <= 0) { ps.Clear(); return true; }
                float px = PixelSize(at);
                float flash = t < 0.3f ? 1 : Mathf.Exp(-(t - 0.3f) / 0.8f), glow = Mathf.Exp(-t / 25) * seen;
                Color hot = PlanetKill.Blast.Blackbody(1400 + 6000 * Mathf.Exp(-t / 4));
                int n = 0;
                p[n++] = Particle(at, Mathf.Max(R * 10 * sc, px * 30) * flash, Color.white * flash * seen);
                p[n++] = Particle(at, Mathf.Max(R * 3 * sc, px * 10), hot * glow);
                for (int i = 0; i < 4; i++)       // (nested, each cooler and slower to spread)
                    p[n++] = Particle(at, Mathf.Max(R * (4 + 3.5f * i) * (1 - Mathf.Exp(-t / (1 + 1.5f * i))) * sc, px * (12 + 3 * i)), PlanetKill.Blast.Blackbody(2600 - 350 * i) * (0.16f * glow));
                // debris thrown out and falling back, and the shock running out over the ground; once they're over a pixel or so
                float wide = R * 7 * sc / Mathf.Max(px, 1e-9f);
                if (wide > 6 && t < 40)
                {
                    Vector3 mid = ScaledSpace.LocalToScaledSpace(b.position), u = (at - mid).normalized;
                    Quaternion q = Quaternion.FromToRotation(Vector3.up, u);
                    float fling = 1 - Mathf.Exp(-t / 5), high = Mathf.Exp(-t / 14);
                    Color ember = PlanetKill.Blast.Blackbody(1300 + 4200 * Mathf.Exp(-t / 5)) * (Mathf.Exp(-t / 11) * seen);
                    Color shock = PlanetKill.Blast.Blackbody(2600) * (0.45f * seen * Mathf.Exp(-t / 6)) * Mathf.Clamp01(t / 0.3f);
                    float ground = Vector3.Distance(at, mid);
                    for (int i = 0; i < fly.Length; i++)
                    {
                        bool ring = i >= Sparks;
                        Vector3 d = fly[i]; if (!ring) d.y *= high;
                        Vector3 w = at + q * d * ((ring ? 8 : 6) * R * sc * far[i] * (ring ? 1 - Mathf.Exp(-t / 4) : fling));
                        // (round the planet's curve, not through it)
                        Vector3 o = w - mid; if (o.magnitude < ground) w = mid + o.normalized * ground;
                        p[n++] = Particle(w, Mathf.Max(R * (ring ? 0.45f : 0.22f) * big[i] * sc, px * 1.5f), ring ? shock : ember);
                    }
                }
                ps.SetParticles(p, n);
                return true;
            }

            static ParticleSystem.Particle Particle(Vector3 at, float size, Color c) => new ParticleSystem.Particle
            { position = at, startSize = size, startColor = new Color(c.r, c.g, c.b, 1), remainingLifetime = 1e6f, startLifetime = 1e6f };

            public void Kill() { if (go != null) UnityEngine.Object.Destroy(go); if (mat != null) UnityEngine.Object.Destroy(mat); go = null; }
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

        /// <summary>How much of what's drawn on this body for afar is to be seen (0-1): none of it once its own terrain's there
        /// instead, or it'd hang in the air over it. (It comes and goes as KSP fades the body's own look from afar.)</summary>
        static float Seen(CelestialBody b)
        {
            PQS pqs = b.pqsController;
            if (pqs == null || b.scaledBody == null || MapView.MapIsEnabled || HighLogic.LoadedScene == GameScenes.TRACKSTATION || FlightGlobals.currentMainBody != b) return 1;
            ScaledSpaceFader f = b.scaledBody.GetComponent<ScaledSpaceFader>();
            if (f == null) return pqs.isActive ? 0 : 1;
            bool fine = GameSettings.TERRAIN_SHADER_QUALITY >= 2;
            float from = fine && f.highQualityShaderFadeStart > 0 ? f.highQualityShaderFadeStart : f.fadeStart, to = fine && f.highQualityShaderFadeEnd > 0 ? f.highQualityShaderFadeEnd : f.fadeEnd;
            return Mathf.Clamp01(((float)pqs.visibleAltitude - from) / Mathf.Max(to - from, 1));
        }

        internal sealed class Scar { public string Body; public double Lat, Lon, At; public float Radius, Made = Time.time; public GameObject Go, Hot; public Material Mat, HotMat; }
        internal static readonly List<Scar> scars = new List<Scar>();
        static Texture2D scarTex;

        /// <summary>A blast's mark, for good. One in the middle of another as big only makes that one molten again; a bigger one
        /// takes the place of what it's dug away.</summary>
        static void AddScar(CelestialBody b, double lat, double lon, float radius)
        {
            if (PlanetKill.IsDestroyed(b)) return;       // (it isn't drawn on a fragment)
            double now = Planetarium.GetUniversalTime(); Vector3d at = b.GetRelSurfaceNVector(lat, lon);
            for (int i = scars.Count - 1; i >= 0; i--)
            {
                Scar s = scars[i];
                if (s.Body != b.bodyName) continue;
                double off = Vector3d.Angle(at, b.GetRelSurfaceNVector(s.Lat, s.Lon)) * Math.PI / 180 * b.Radius;
                if (off > 0.05 * Math.Max(radius, s.Radius)) continue;
                if (s.Radius >= radius * 0.97f) { s.At = now; return; }
                DropScar(s); scars.RemoveAt(i);
            }
            scars.Add(new Scar { Body = b.bodyName, Lat = lat, Lon = lon, Radius = radius, At = now });
        }

        /// <summary>Drawn every frame (PlanetKill, in every scene that shows the planets): the far glows and the scars.</summary>
        internal static void DrawFar()
        {
            for (int i = fars.Count - 1; i >= 0; i--) if (!fars[i].Draw()) { fars[i].Kill(); fars.RemoveAt(i); }
            double now = Planetarium.GetUniversalTime();
            for (int i = scars.Count - 1; i >= 0; i--)
            {
                Scar s = scars[i];
                double age = Math.Max(0, now - s.At);
                CelestialBody b = FlightGlobals.GetBodyByName(s.Body);
                if (b == null || PlanetKill.IsDestroyed(b)) { DropScar(s); continue; }
                float seen = Seen(b);
                if (seen <= 0) { if (s.Go != null) s.Go.SetActive(false); continue; }
                if (s.Go == null) MakeScar(s, b);
                s.Go.SetActive(true);
                s.Mat.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f * seen));
                Vector3 up = (Vector3)(b.GetWorldSurfacePosition(s.Lat, s.Lon, 0) - b.position).normalized;
                Vector3 north = Vector3.ProjectOnPlane(b.transform.up, up); if (north.sqrMagnitude < 1e-4f) north = Vector3.ProjectOnPlane(b.transform.right, up);
                s.Go.transform.SetPositionAndRotation(ScaledSpace.LocalToScaledSpace(b.position), Quaternion.LookRotation(north, up));
                s.Go.transform.localScale = Vector3.one * (float)(b.Radius * ScaledSpace.InverseScaleFactor);
                // (its middle glows for a while: molten rock)
                float molten = (float)Math.Exp(-age / 900);
                s.HotMat.SetColor("_TintColor", PlanetKill.Blast.Blackbody(1200 + 1500 * molten) * (0.5f * molten * seen));
                s.Hot.SetActive(molten > 0.01f);
            }
        }

        // A round patch lying on the ground, following it (in the body's radii, from its middle; y up at the scar).
        static void MakeScar(Scar s, CelestialBody b)
        {
            s.Go = new GameObject("FFW scar") { layer = 10 };
            const int Rings = 40, Round = 96;
            float across = Mathf.Min((float)(s.Radius / b.Radius), 1.2f);
            Vector3 up = (Vector3)(b.GetWorldSurfacePosition(s.Lat, s.Lon, 0) - b.position).normalized;
            Vector3 north = Vector3.ProjectOnPlane(b.transform.up, up); if (north.sqrMagnitude < 1e-4f) north = Vector3.ProjectOnPlane(b.transform.right, up);
            Quaternion toBody = Quaternion.Inverse(b.transform.rotation) * Quaternion.LookRotation(north, up);
            var ground = new PlanetKill.Blast.Ground(b);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); var high = new List<float>(); var cols = new List<Color32>();
            for (int i = 0; i <= Rings; i++)
                for (int j = 0; j <= Round; j++)
                {
                    float a = across * i / Rings, f = 2 * Mathf.PI * j / Round, k = 0.5f * i / Rings;
                    Vector3 d = new Vector3(Mathf.Sin(a) * Mathf.Cos(f), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(f));
                    v.Add(d); high.Add(ground.Lift(toBody * d, out float land));
                    cols.Add(new Color32(255, 255, 255, (byte)(255 * land)));      // (none on the sea)
                    uv.Add(new Vector2(0.5f + k * Mathf.Cos(f), 0.5f + k * Mathf.Sin(f)));
                    if (i > 0 && j > 0) { int q = i * (Round + 1) + j, p = q - Round - 1; tri.AddRange(new[] { p - 1, p, q, p - 1, q, q - 1 }); }
                }
            // (over the highest ground next to each point, so hills don't come through)
            var w = new Vector3[v.Count];
            for (int i = 0; i <= Rings; i++)
                for (int j = 0; j <= Round; j++)
                {
                    float m = 0;
                    for (int di = -1; di <= 1; di++) for (int dj = -1; dj <= 1; dj++) m = Mathf.Max(m, high[Mathf.Clamp(i + di, 0, Rings) * (Round + 1) + (j + dj + Round) % Round]);
                    int k = i * (Round + 1) + j; w[k] = v[k] * (m + 0.003f);
                }
            var mesh = new Mesh { name = "FFW scar" };
            mesh.vertices = w; mesh.SetUVs(0, uv); mesh.SetColors(cols);
            // (whichever way round: both sides)
            int n = tri.Count; for (int i = 0; i < n; i += 3) tri.AddRange(new[] { tri[i], tri[i + 2], tri[i + 1] });
            mesh.triangles = tri.ToArray(); mesh.RecalculateBounds();
            s.Mat = Visuals.AlphaBlended(ScarTex, new Color(0.5f, 0.5f, 0.5f, 0.5f)); s.Mat.renderQueue = PlanetKill.Blast.Under + 4;
            s.HotMat = Visuals.Additive(ScarHotTex, Color.black); s.HotMat.renderQueue = PlanetKill.Blast.Under + 5;
            s.Go.AddComponent<MeshFilter>().sharedMesh = mesh;
            s.Hot = new GameObject("FFW scar glow") { layer = 10 }; s.Hot.transform.SetParent(s.Go.transform, false);
            s.Hot.AddComponent<MeshFilter>().sharedMesh = mesh;
            foreach (var e in new[] { (s.Go, s.Mat), (s.Hot, s.HotMat) })
            {
                var r = e.Item1.AddComponent<MeshRenderer>(); r.sharedMaterial = e.Item2;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            }
        }

        static void DropScar(Scar s)
        {
            if (s.Go != null) { UnityEngine.Object.Destroy(s.Go.GetComponent<MeshFilter>().sharedMesh); UnityEngine.Object.Destroy(s.Go); }
            if (s.Mat != null) UnityEngine.Object.Destroy(s.Mat);
            if (s.HotMat != null) UnityEngine.Object.Destroy(s.HotMat);
            s.Go = s.Hot = null; s.Mat = s.HotMat = null;
        }

        internal static void ClearScars() { foreach (Scar s in scars) DropScar(s); scars.Clear(); }
        /// <summary>One body's.</summary>
        internal static void ClearScars(string body) { foreach (Scar s in scars) if (s.Body == body) DropScar(s); scars.RemoveAll(s => s.Body == body); }

        // The scar: a pit of black glass with a paler rim, scorched ground breaking up outwards into rays of thrown-out rock
        //; and its glow: molten cracks and pools in the pit.
        static Texture2D ScarTex { get { if (scarTex == null) ScarTextures(); return scarTex; } }
        static Texture2D ScarHotTex { get { if (scarHotTex == null) ScarTextures(); return scarHotTex; } }
        static Texture2D scarHotTex;

        static void ScarTextures()
        {
            const int N = 1024;
            var px = new Color32[N * N]; var hot = new Color32[N * N];
            var f = new Core.ChunkField(600000, 0, 0, 1);      // (for its noise)
            System.Threading.Tasks.Parallel.For(0, N, y =>
            {
                for (int x = 0; x < N; x++)
                {
                    double dx = (x + 0.5) / N * 2 - 1, dy = (y + 0.5) / N * 2 - 1, r = Math.Sqrt(dx * dx + dy * dy);
                    if (r >= 1) { px[y * N + x] = default; hot[y * N + x] = default; continue; }
                    double ux = dx / Math.Max(r, 1e-4), uy = dy / Math.Max(r, 1e-4);
                    double lump = f.Fbm(dx * 5, dy * 5, 3.1, 5, 71) - 0.5, grain = f.Fbm(dx * 34, dy * 34, 1.7, 3, 72) - 0.5;
                    // rays: noise round the circle, stretched outwards
                    double ray = f.Fbm(ux * 6, uy * 6, r * 0.7, 3, 73) * 0.6 + f.Fbm(ux * 19, uy * 19, r * 1.2, 2, 74) * 0.4;
                    double rays = Math.Max(0, (ray - 0.50) * 4) * Math.Max(0, 1 - r) * 1.5;
                    double edge = 0.42 + 0.30 * lump, burnt = Step(edge + 0.26, edge - 0.06, r + 0.10 * grain);
                    double a = Math.Min(1, burnt + rays * (0.8 + grain)) * Step(1, 0.75, r) * 0.93;
                    double pit = Step(0.16, 0.12, r + 0.06 * lump), rim = Step(0.10, 0.15, r + 0.06 * lump) * Step(0.21, 0.16, r + 0.06 * lump);
                    double g = 0.055 + 0.05 * (1 - burnt) + 0.05 * (lump + grain) + 0.10 * rim * (0.7 + grain * 2) - 0.03 * pit;
                    byte B(double v) => (byte)Math.Max(0, Math.Min(255, v * 255));
                    px[y * N + x] = new Color32(B(g * 1.15), B(g), B(g * 0.86), B(a));
                    double crack = 1 - Math.Abs(2 * f.Fbm(dx * 16, dy * 16, 7.7, 4, 75) - 1), c = Math.Max(0, (crack - 0.90) * 10) * Step(0.40, 0.10, r);
                    double h = Math.Min(1, c + pit * (0.55 + 0.9 * grain));
                    hot[y * N + x] = new Color32(B(h), B(h), B(h), B(h));
                }
            });
            Texture2D Make(Color32[] c, string name)
            {
                var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = name, hideFlags = HideFlags.HideAndDontSave, anisoLevel = 8 };
                t.SetPixels32(c); t.Apply(true, true); return t;
            }
            scarTex = Make(px, "FFW scar"); scarHotTex = Make(hot, "FFW scar glow");
        }

        static double Step(double from, double to, double v) { double k = Math.Max(0, Math.Min(1, (v - from) / (to - from))); return k * k * (3 - 2 * k); }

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
