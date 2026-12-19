using Type = System.Type;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// Tractor Beam: a BDArmory turret laser that does no damage and draws no beam of its own (it aims and fires as any
    /// BDArmory weapon: by hand, or the weapon manager in guard mode). While it fires and ElectricCharge lasts
    /// (<see cref="ecPerSecond"/>), everything in its cone (<see cref="halfAngle"/>, out to <see cref="range"/>) is pulled
    /// in and held <see cref="holdDistance"/> metres in front of the muzzle: a stiff, damped spring on each craft, applied
    /// to all its parts alike (no tearing), on top of whatever the turret's own craft is doing, so a held craft stays
    /// put as the holder flies. Drawn as a thin cone that fades with distance, its bands drifting in, with space bent
    /// faintly inside it.
    /// </summary>
    public class ModuleFFWTractor : PartModule
    {
        [KSPField] public float range = 250;
        [KSPField] public float halfAngle = 5;          // degrees
        [KSPField] public float holdDistance = 5;       // m from the muzzle to the near side of what it holds
        [KSPField] public float stiffness = 1.5f;       // 1/s^2 (critically damped)
        [KSPField] public float maxAccel = 60;          // m/s^2
        [KSPField] public float ecPerSecond = 200;
        [KSPField] public string fuelResource = "";      // 2.1.0: e.g. Graviolium, used while it fires
        [KSPField] public float fuelPerSecond = 0;
        [KSPField] public string color = "140, 200, 255, 255";
        [KSPField] public float lensStrength = 0.12f;
        [KSPField] public string muzzleTransform = "fireTransform";

        PartModule weapon;
        Transform muzzle;
        GameObject cone;
        Material mat;
        Color colour;
        AudioSource hum;
        float power, scroll;
        bool firing, paid, warned;
        Vector3 ownVel, ownAcc;
        bool haveVel;
        int holding;

        static AudioClip humClip;
        const int Rings = 14, Around = 40;

        public override void OnStart(StartState state)
        {
            if (!HighLogic.LoadedSceneIsFlight) return;
            Bda.Init(); Vfxr.Init();
            weapon = Bda.FindWeapon(part);
            muzzle = part.FindModelTransform(muzzleTransform) ?? part.transform;
            colour = Core.Rgba.Parse(color, new Core.Rgba(0.55f, 0.78f, 1, 1)).ToColor();
            MakeCone();
            Unsmoke();
            hum = gameObject.AddComponent<AudioSource>();
            hum.clip = Hum(); hum.loop = true; hum.playOnAwake = false; hum.spatialBlend = 1;
            hum.rolloffMode = AudioRolloffMode.Linear; hum.minDistance = 10; hum.maxDistance = 600; hum.dopplerLevel = 0; hum.volume = 0;
        }

        public override string GetInfo() =>
            $"<b>Tractor beam:</b> pulls everything in its cone (out to {range:0} m) in and holds it {holdDistance:0} m from the muzzle. No damage. {ecPerSecond:0} ElectricCharge" +
            (fuelPerSecond > 0 ? $" and {fuelPerSecond:0.###} {fuelResource}" : "") + " a second while it fires.";

        public void FixedUpdate()
        {
            if (weapon == null || vessel == null) return;
            firing = Bda.LaserBeam(weapon, out _, out _);
            Rigidbody own = part.Rigidbody;
            // The holder's own acceleration (gravity included), from its velocity in a non-shifting frame.
            if (own != null)
            {
                Vector3 v = own.velocity + (Vector3)Krakensbane.GetFrameVelocity();
                if (haveVel) ownAcc = Vector3.Lerp(ownAcc, (v - ownVel) / Mathf.Max(1e-4f, Time.fixedDeltaTime), 0.3f);
                ownVel = v; haveVel = true;
            }
            paid = false; holding = 0;
            if (!firing) return;
            if (fuelPerSecond > 0 && !string.IsNullOrEmpty(fuelResource))
            {
                double fuel = fuelPerSecond * TimeWarp.fixedDeltaTime;
                if (part.RequestResource(fuelResource, fuel) < fuel * 0.95)
                {
                    if (!warned && vessel.isActiveVessel) ScreenMessages.PostScreenMessage($"Tractor beam: out of {fuelResource}.", 3, ScreenMessageStyle.UPPER_CENTER);
                    warned = true;
                    return;
                }
            }
            double need = ecPerSecond * TimeWarp.fixedDeltaTime;
            double got = part.RequestResource("ElectricCharge", need);
            paid = got >= need * 0.95;
            if (!paid)
            {
                if (!warned && vessel.isActiveVessel) ScreenMessages.PostScreenMessage($"Tractor beam: not enough ElectricCharge ({ecPerSecond:0}/s).", 3, ScreenMessageStyle.UPPER_CENTER);
                warned = true;
                return;
            }
            warned = false;
            Vector3 apex = muzzle.position, axis = muzzle.forward;
            float tan = Mathf.Tan(halfAngle * Mathf.Deg2Rad);
            Vector3 ownV = own != null ? own.velocity : Vector3.zero;
            float damping = 2 * Mathf.Sqrt(stiffness);
            foreach (Vessel v in FlightGlobals.VesselsLoaded)
            {
                if (v == null || v == vessel || v.packed || TimeStop.Stopped(v) || v.rootPart == null) continue;
                Vector3 d = v.CoM - apex;
                float along = Vector3.Dot(d, axis);
                float radius = 0.5f * Mathf.Max(v.vesselSize.x, Mathf.Max(v.vesselSize.y, v.vesselSize.z));
                if (along <= 0 || along - radius > range) continue;
                if ((d - axis * along).magnitude > along * tan + radius) continue;      // (any of it inside the cone)
                Vector3 hold = apex + axis * (holdDistance + radius);
                Vector3 relV = (v.rootPart.Rigidbody != null ? v.rootPart.Rigidbody.velocity : Vector3.zero) - ownV;
                Vector3 g = FlightGlobals.getGeeForceAtPosition(v.CoM);
                Vector3 a = -stiffness * (v.CoM - hold) - damping * relV + ownAcc - g;
                a = Vector3.ClampMagnitude(a, maxAccel);
                foreach (Part p in v.parts)
                    if (p != null && p.Rigidbody != null && !p.Rigidbody.isKinematic) p.Rigidbody.AddForce(a, ForceMode.Acceleration);
                holding++;
            }
        }

        // ---- No BDArmory effects ----

        /// <summary>
        /// The (placeholder) model's own smoke and flash emitters go: BDArmory puts a model's world-space emitters on its
        /// "gapless" list and puffs them on every shot, whatever muzzleTransformName says.
        /// </summary>
        void Unsmoke()
        {
            int n = 0;
            foreach (MonoBehaviour m in part.FindModelComponents<MonoBehaviour>())
                if (m != null && m.GetType().Name == "BDAGaplessParticleEmitter") { Destroy(m); n++; }     // (its OnDestroy unregisters the emitter)
            foreach (KSPParticleEmitter e in part.FindModelComponents<KSPParticleEmitter>())
                if (e != null) { e.emit = false; EffectBehaviour.RemoveParticleEmitter(e); Destroy(e); n++; }
            if (n > 0) Log.Info($"{part.partInfo.title}: removed {n} of the model's particle emitter(s).");
        }

        // BDArmory makes its bullet-hit effect (sparks, smoke, a hit sound) wherever any laser touches a part, heat rays
        // included: skipped while a tractor beam's LaserBeam runs.
        // (Remembered with the frame, so a LaserBeam that throws can't leave it set for anyone else's hits.)
        static bool inTractorBeam;
        static int tractorFrame = -1;
        static void LaserBeamPrefix(PartModule __instance)
        {
            inTractorBeam = __instance != null && __instance.part != null && __instance.part.FindModuleImplementing<ModuleFFWTractor>() != null;
            tractorFrame = Time.frameCount;
        }
        static void LaserBeamPostfix() => inTractorBeam = false;
        static bool BulletHitPrefix() => !(inTractorBeam && tractorFrame == Time.frameCount);

        static bool patched;
        internal static void InstallPatch()
        {
            if (patched) return;
            patched = true;
            const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            Type weapon = Bda.FindType("BDArmory.Weapons.ModuleWeapon"), hitFx = Bda.FindType("BDArmory.FX.BulletHitFX");
            MethodInfo beam = weapon?.GetMethod("LaserBeam", Any, null, new[] { typeof(string) }, null);
            MethodInfo hit = hitFx?.GetMethod("CreateBulletHit", Any);
            if (beam == null || hit == null) { Log.Warn("BDArmory's ModuleWeapon.LaserBeam or BulletHitFX.CreateBulletHit not found: tractor beams make hit sparks and sounds."); return; }
            const BindingFlags S = BindingFlags.Static | BindingFlags.NonPublic;
            if (HarmonyBridge.Patch(beam, typeof(ModuleFFWTractor).GetMethod(nameof(LaserBeamPrefix), S), typeof(ModuleFFWTractor).GetMethod(nameof(LaserBeamPostfix), S)))
                HarmonyBridge.Prefix(hit, typeof(ModuleFFWTractor).GetMethod(nameof(BulletHitPrefix), S));
        }

        // ---- Looks ----

        void MakeCone()
        {
            cone = new GameObject("FFW tractor cone");
            cone.layer = muzzle.gameObject.layer;
            cone.transform.SetParent(muzzle, false);
            var mesh = new Mesh { name = "FFW tractor cone" };
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var cols = new List<Color>(); var tris = new List<int>();
            float tan = Mathf.Tan(halfAngle * Mathf.Deg2Rad);
            for (int i = 0; i <= Rings; i++)
            {
                float t = i / (float)Rings, z = range * t * t;                              // (rings closer near the muzzle)
                float fade = Mathf.Pow(1 - t, 1.6f) * Mathf.Clamp01(z / 3);
                for (int j = 0; j <= Around; j++)
                {
                    float a = j / (float)Around * Mathf.PI * 2;
                    float r = Mathf.Max(0.06f, z * tan);
                    verts.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z));
                    uvs.Add(new Vector2(j / (float)Around * 3, z / 18));
                    cols.Add(new Color(1, 1, 1, fade));
                }
            }
            for (int i = 0; i < Rings; i++)
                for (int j = 0; j < Around; j++)
                {
                    int a = i * (Around + 1) + j, b = a + Around + 1;
                    tris.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetColors(cols); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            cone.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = cone.AddComponent<MeshRenderer>();
            mat = Visuals.Additive(Bands(), new Color(colour.r * 0.5f, colour.g * 0.5f, colour.b * 0.5f, 0.5f));
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            cone.SetActive(false);
        }

        static Texture2D bands;

        /// <summary>Soft bands along the beam, streaked round it.</summary>
        static Texture2D Bands()
        {
            if (bands != null) return bands;
            const int W = 64, H = 128;
            bands = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "FFW tractor bands" };
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float v = y / (float)H, u = x / (float)W;
                    float band = 0.35f + 0.65f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(v * Mathf.PI * 2 * 2), 3);
                    float streak = 0.75f + 0.25f * Mathf.PerlinNoise(u * 12, v * 3);
                    float k = band * streak;
                    px[y * W + x] = new Color(k, k, k, k);
                }
            bands.SetPixels(px); bands.Apply(true, true);
            return bands;
        }

        static AudioClip Hum()
        {
            if (humClip != null) return humClip;
            const int rate = 44100; const float seconds = 2;
            var s = new float[(int)(rate * seconds)];
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)rate;
                float wob = 1 + 0.5f * Mathf.Sin(2 * Mathf.PI * 1.5f * t);          // (whole cycles in 2 s: it loops cleanly)
                s[i] = 0.3f * (Mathf.Sin(2 * Mathf.PI * 70 * t) + 0.5f * Mathf.Sin(2 * Mathf.PI * 140 * t) * wob + 0.2f * Mathf.Sin(2 * Mathf.PI * 211 * t));
            }
            humClip = AudioClip.Create("FFW tractor hum", s.Length, 1, rate, false);
            humClip.SetData(s, 0);
            humClip.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return humClip;
        }

        void LateUpdate()
        {
            if (cone == null) return;
            bool on = firing && paid;
            power = Mathf.MoveTowards(power, on ? 1 : 0, Time.deltaTime * 4);
            if (hum != null)
            {
                hum.volume = power * 0.6f * GameSettings.SHIP_VOLUME;
                hum.pitch = 0.9f + 0.1f * power + (holding > 0 ? 0.05f : 0);
                if (power > 0 && !hum.isPlaying) hum.Play(); else if (power <= 0 && hum.isPlaying) hum.Stop();
            }
            cone.SetActive(power > 0);
            if (power <= 0) return;
            scroll = Mathf.Repeat(scroll + Time.deltaTime * 0.6f, 1);
            mat.SetTextureOffset("_MainTex", new Vector2(Time.time * 0.03f, scroll));      // (bands drift in towards the muzzle)
            float flicker = 0.9f + 0.1f * Mathf.PerlinNoise(Time.time * 7, 0.3f);
            mat.SetColor("_TintColor", new Color(colour.r * 0.5f, colour.g * 0.5f, colour.b * 0.5f, 0.5f * power * flicker));
            // Space bent faintly along the inside of the cone.
            float tan = Mathf.Tan(halfAngle * Mathf.Deg2Rad);
            foreach (float f in new[] { 0.15f, 0.4f, 0.7f })
            {
                float z = range * f;
                Vfxr.LensCore(muzzle.position + muzzle.forward * z, Mathf.Max(3, z * tan * 1.2f), lensStrength * power * (1 - f * 0.6f), 0, 0, 0);
            }
        }

        void OnDestroy()
        {
            if (cone != null) { Destroy(cone.GetComponent<MeshFilter>()?.sharedMesh); Destroy(cone); }
            if (mat != null) Destroy(mat);
        }
    }

    /// <summary>
    /// Heavy Laser Cannon: a BDArmory continuous turret laser (huge damage, BDArmory's own beam drawn with plasma
    /// textures), wrapped in a wide flickering orange halo with a white-hot core, twisting strands of plasma round it, a
    /// glare at the emitter, a big glow and sparks where it hits, and the craft it's burning slowly heating all over (<see cref="heatPerSecond"/> on every part; not through a force field).
    /// </summary>
    public class ModuleFFWHeavyLaser : PartModule
    {
        [KSPField] public float heatPerSecond = 8;      // K/s on every part of the craft being hit
        [KSPField] public string color = "255, 130, 35, 255";
        [KSPField] public int strands = 3;
        [KSPField] public float strandRadius = 0.7f;
        [KSPField] public float strandWidth = 0.3f;
        [KSPField] public float haloWidth = 0;          // m: a soft glow round the beam (0: none)
        [KSPField] public float coreWidth = 0;          // m: a white-hot line down its middle (0: none)
        [KSPField] public float muzzleGlow = 0;         // m: the glare's radius at the emitter (0: none)
        [KSPField] public float hitGlow = 5;            // m: the glow's radius where it hits

        PartModule weapon;
        readonly List<LineRenderer> lines = new List<LineRenderer>();
        Material mat, haloMat, coreMat;
        LineRenderer halo, core;
        Color colour;
        bool firing;
        Vector3 from, to;
        const int Points = 48;

        public override void OnStart(StartState state)
        {
            if (!HighLogic.LoadedSceneIsFlight) return;
            Bda.Init(); Vfxr.Init();
            weapon = Bda.FindWeapon(part);
            colour = Core.Rgba.Parse(color, new Core.Rgba(1, 0.5f, 0.14f, 1)).ToColor();
            mat = Visuals.Additive(Visuals.Glow, new Color(colour.r * 0.6f, colour.g * 0.6f, colour.b * 0.6f, 0.6f));
            for (int i = 0; i < strands; i++)
            {
                var go = new GameObject("FFW plasma strand");
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true; lr.positionCount = Points; lr.sharedMaterial = mat;
                lr.numCapVertices = 0; lr.textureMode = LineTextureMode.Stretch;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false;
                lr.enabled = false;
                lines.Add(lr);
            }
            if (haloWidth > 0) { haloMat = Visuals.Additive(Visuals.Ribbon, new Color(colour.r * 0.5f, colour.g * 0.5f, colour.b * 0.5f, 0.5f)); halo = Line("FFW heavy laser halo", haloMat); }
            if (coreWidth > 0) { coreMat = Visuals.Additive(Visuals.Ribbon, new Color(1, 0.92f, 0.75f, 0.9f)); core = Line("FFW heavy laser core", coreMat); }
        }

        static LineRenderer Line(string name, Material m)
        {
            var lr = new GameObject(name).AddComponent<LineRenderer>();
            lr.useWorldSpace = true; lr.positionCount = 2; lr.sharedMaterial = m;
            lr.numCapVertices = 4; lr.textureMode = LineTextureMode.Stretch; lr.alignment = LineAlignment.View;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        public override string GetInfo() =>
            $"<b>Heavy laser:</b> a continuous beam with huge damage and next to no splash. The craft it burns heats up all over (about {heatPerSecond:0} K/s on every part).";

        public void FixedUpdate()
        {
            if (weapon == null || vessel == null) return;
            firing = Bda.LaserBeam(weapon, out from, out to);
            if (!firing) return;
            // What the beam is on: heat every part of that craft.
            Vector3 dir = to - from;
            float len = dir.magnitude;
            if (len < 0.1f) return;
            Vector3 f = dir / len;
            if (!Physics.Raycast(to - f * Mathf.Min(3, len), f, out RaycastHit hit, Mathf.Min(3, len) + 1.5f, 1 << 0)) return;     // (just round where it hits)
            Part p = hit.collider != null ? hit.collider.GetComponentInParent<Part>() : null;
            Vessel v = p != null ? p.vessel : null;
            if (v == null || v == vessel || TimeStop.Stopped(v) || ModuleFFWForceField.Shields(v)) return;
            foreach (Part q in v.parts)
                if (q != null) q.AddThermalFlux(heatPerSecond * q.thermalMass);
        }

        void LateUpdate()
        {
            bool on = firing && weapon != null && Bda.LaserBeam(weapon, out from, out to);
            foreach (LineRenderer lr in lines) if (lr != null) lr.enabled = on;
            if (halo != null) halo.enabled = on;
            if (core != null) core.enabled = on;
            if (!on) return;
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 0.1f) return;
            Vector3 f = d / len;
            Vector3 s1 = Vector3.Cross(f, Mathf.Abs(f.y) < 0.9f ? Vector3.up : Vector3.right).normalized, s2 = Vector3.Cross(f, s1);
            float t0 = Time.time;
            for (int k = 0; k < lines.Count; k++)
            {
                LineRenderer lr = lines[k];
                float phase0 = k * Mathf.PI * 2 / lines.Count;
                for (int i = 0; i < Points; i++)
                {
                    float t = i / (float)(Points - 1);
                    float along = len * t;
                    // A twisting helix, its radius breathing and kinked by noise (plasma, not a spring).
                    float ang = phase0 + along * 0.35f - t0 * 9;
                    float r = strandRadius * (0.6f + 0.8f * Mathf.PerlinNoise(along * 0.08f + k * 3.1f, t0 * 2.3f)) * Mathf.Clamp01(along / 2);
                    Vector3 p = from + f * along + (s1 * Mathf.Cos(ang) + s2 * Mathf.Sin(ang)) * r;
                    p += Random.insideUnitSphere * strandRadius * 0.12f;
                    lr.SetPosition(i, p);
                }
                float w = strandWidth * Random.Range(0.7f, 1.2f);
                lr.startWidth = w; lr.endWidth = w * 0.7f;
                Color c = Color.Lerp(colour, new Color(1, 0.9f, 0.6f), Random.Range(0f, 0.5f));
                c.a = Random.Range(0.5f, 1f);
                lr.startColor = c; lr.endColor = c;
            }
            if (halo != null)
            {
                halo.SetPosition(0, from); halo.SetPosition(1, to);
                float w = haloWidth * (0.85f + 0.3f * Mathf.PerlinNoise(t0 * 13, 0.5f));
                halo.startWidth = w; halo.endWidth = w * 1.15f;
            }
            if (core != null)
            {
                core.SetPosition(0, from); core.SetPosition(1, to);
                core.startWidth = core.endWidth = coreWidth * Random.Range(0.85f, 1.1f);
            }
            if (muzzleGlow > 0) Vfxr.Glow(from + f * muzzleGlow * 0.3f, muzzleGlow * Random.Range(0.9f, 1.1f), 1.5f, 0.5f, colour, new Color(1, 0.95f, 0.85f));
            // Where it hits: a hot glow and a spray of sparks.
            Vfxr.Glow(to, hitGlow, 1.2f, 0.4f, colour, new Color(1, 0.92f, 0.75f));
            if (Random.value < 0.6f) Visuals.Sparkle(to, 3, colour, 0.25f, 12);
        }

        void OnDestroy()
        {
            foreach (LineRenderer lr in lines) if (lr != null) Destroy(lr.gameObject);
            if (halo != null) Destroy(halo.gameObject);
            if (core != null) Destroy(core.gameObject);
            if (mat != null) Destroy(mat);
            if (haloMat != null) Destroy(haloMat);
            if (coreMat != null) Destroy(coreMat);
        }
    }
}
