using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using SB = FarFutureWeaponry.Core.StoneBurner;

namespace FarFutureWeaponry
{
    /// <summary>
    /// PA-35 Stone Burner (1.6.0). A big box of a bomb, dropped like any BDArmory bomb (its guidance off). On release
    /// its top and bottom doors slide open on a glowing blue light in a spinning gyroscope and, if set, a drogue chute slows it. It goes off
    /// at its set height above the ground (0: on impact), or 10 s after a manual Detonate (on the carrier too). Then a
    /// 750 m electric-blue flash, and a column of blue light 250 m across reaching 50 km up and 50 km down that
    /// destroys everything inside it; every Kerbal within 2 km dies.
    /// </summary>
    public class ModuleFFWStoneBurner : PartModule, IFFWActivity
    {
        [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "Detonation height", guiUnits = " m"),
         UI_FloatRange(minValue = 0, maxValue = 20000, stepIncrement = 100, scene = UI_Scene.All)]
        public float detonationHeight = 1000;
        [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "Parachute"),
         UI_Toggle(enabledText = "On", disabledText = "Off", scene = UI_Scene.All)]
        public bool chuteOn = true;

        [KSPField] public float countdownSeconds = 10, armSeconds = 2;
        [KSPField] public float chuteDelay = 1, chuteOpenSeconds = 1.5f, chuteSpeed = 35, chuteCapG = 5;
        [KSPField] public float columnHeight = 50000, columnRadius = 250, blastRadius = 750, kerbalRadius = 2000;
        [KSPField] public float flashRadius = 1500, haloRadius = 3000;    // (1.8.1) the look: the bright sphere and the faint halo that lingers
        [KSPField] public string doors = "";              // name:x,y,z;... (each door's slide, in its parent's frame, to fully open)
        [KSPField] public float doorSeconds = 1.5f;
        [KSPField] public string coreName = "core", chuteName = "chute", hatchName = "chuteHatch";
        [KSPField] public float radiationKilotons = 5000;  // (1.10.0) what BDNukes counts it as: radiation belt, fronts, alert, fallout
        [KSPField] public float coreSpin = 180;           // degrees a second when open (three times that in the last seconds)
        [KSPField] public string color = "70, 150, 255, 255";
        [KSPField] public string blastSound = "FarFutureWeaponry/Sounds/explode1";

        [KSPField(isPersistant = true)] public bool released, opened, chuteOut;
        [KSPField(guiActive = true, guiName = "Stone Burner")] public string status = "safe";

        PartModule missile;
        float releasedAt = -1, countdownAt = -1, open, chuteK, angle, lastEvent = -1, nextBeep;
        int pen;
        bool gone;
        Transform core, chute, hatch;
        readonly Transform[] gyro = new Transform[3];
        readonly Quaternion[] gyroRest = new Quaternion[3];
        float[] gyroAngle = new float[3];
        static readonly Vector3[] GyroAxis = { Vector3.up, Vector3.right, Vector3.forward };   // (1.9.0) outer, middle, inner: each about its own pins
        static readonly float[] GyroRate = { 1.0f, 1.7f, 2.6f };
        static readonly string[] GyroNames = { "gyroOuter", "gyroMiddle", "gyroInner" };
        Quaternion coreRest;
        readonly List<(Transform t, Vector3 rest, Vector3 slide)> doorList = new List<(Transform, Vector3, Vector3)>();
        AudioSource audio;
        Color colour;
        Light coreLight;

        public float Activity => opened ? 1 : 0;
        public float LastEvent => lastEvent;

        public override string GetInfo() =>
            $"Goes off at its set height above the ground (0: on impact), or {countdownSeconds:0} s after a manual detonation.\n" +
            $"A column of light {columnRadius * 2 / 1000:0.#} km across, {columnHeight / 1000:0} km up and down, destroys everything in it.\n" +
            $"Every Kerbal within {kerbalRadius / 1000:0.#} km dies.\nDrogue parachute (switchable): about {chuteSpeed:0} m/s.";

        [KSPEvent(guiActive = true, guiName = "Detonate (10 s)")]
        public void DetonateEvent() => StartCountdown();

        [KSPAction("Detonate (10 s)")]
        public void DetonateAction(KSPActionParam p) => StartCountdown();

        void StartCountdown()
        {
            if (gone || countdownAt >= 0 || !HighLogic.LoadedSceneIsFlight) return;
            countdownAt = Time.time;
            lastEvent = Time.time;
            opened = true;
            Events["DetonateEvent"].guiActive = false;
            Log.Info($"{part.partInfo.title}: manual detonation in {countdownSeconds:0} s.");
            if (vessel != null && vessel.isActiveVessel)
                ScreenMessages.PostScreenMessage($"{part.partInfo.title}: detonation in {countdownSeconds:0} s", 3, ScreenMessageStyle.UPPER_CENTER);
        }

        public override void OnStart(StartState state)
        {
            if (HighLogic.LoadedSceneIsFlight) InstallPatch();
            colour = Core.Rgba.Parse(color, new Core.Rgba(0.27f, 0.59f, 1, 1)).ToColor();
            core = part.FindModelTransform(coreName);
            if (core != null) coreRest = core.localRotation;
            for (int i = 0; i < 3; i++) { gyro[i] = part.FindModelTransform(GyroNames[i]); if (gyro[i] != null) gyroRest[i] = gyro[i].localRotation; }
            chute = part.FindModelTransform(chuteName);
            hatch = part.FindModelTransform(hatchName);
            foreach (string item in doors.Split(';'))
            {
                string[] kv = item.Split(':');
                if (kv.Length != 2) continue;
                Transform t = part.FindModelTransform(kv[0].Trim());
                string[] xyz = kv[1].Split(',');
                if (t == null || xyz.Length != 3) { Log.Warn($"{part.partInfo.title}: door '{item}' not found or malformed."); continue; }
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                doorList.Add((t, t.localPosition, new Vector3(float.Parse(xyz[0], inv), float.Parse(xyz[1], inv), float.Parse(xyz[2], inv))));
            }
            ShowChute(chuteOut && HighLogic.LoadedSceneIsFlight);
            if (opened) open = 1;
            Doors();
            if (!HighLogic.LoadedSceneIsFlight) return;
            Bda.Init();
            missile = Bda.FindMissile(part);
            pen = Bda.PenetrationOf(part);
            if (chuteOut) chuteK = 1;
            if (released) releasedAt = Time.time - armSeconds;     // (reloaded mid-fall: already armed)
            GameEvents.onPartDie.Add(OnPartDie);
            audio = part.gameObject.AddComponent<AudioSource>();
            audio.spatialBlend = 1; audio.rolloffMode = AudioRolloffMode.Logarithmic; audio.minDistance = 10; audio.maxDistance = 3000;
            audio.dopplerLevel = 0; audio.playOnAwake = false;
        }

        void ShowChute(bool on)
        {
            if (chute != null) chute.gameObject.SetActive(on);
            if (hatch != null) hatch.gameObject.SetActive(!on);
        }

        bool Armed => released && Time.time - releasedAt >= armSeconds;

        void OnPartDie(Part p)
        {
            if (p != part) return;
            if (Armed || countdownAt >= 0) Go(false);      // (struck or crashed once armed: it still goes off)
        }

        void OnDestroy()
        {
            GameEvents.onPartDie.Remove(OnPartDie);
            // (BDArmory's impact detonation removes the part without its dying)
            if (!gone && HighLogic.LoadedSceneIsFlight && !FieldManager.SceneChanging && Bda.Detonated(part)) Go(false);
        }

        Vessel carrier;

        /// <summary>(1.9.1) Dropped from a bay: the bomb no longer collides with the craft that carried it (it kept striking
        /// the bay's walls and breaking).</summary>
        bool unbreakable;
        static bool patched;

        /// <summary>BDArmory "detonates" an armed missile on any collision, which for the Stone Burner (no BDArmory warhead)
        /// only removes the part: skipped while it is unbreakable (set to go off at a height or on its timer).</summary>
        static void InstallPatch()
        {
            if (patched) return;
            patched = true;
            Bda.Init();
            MethodInfo m = Bda.FindType("BDArmory.Weapons.Missiles.MissileBase")?.GetMethod("CollisionEnter", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (m == null || !HarmonyBridge.Patch(m, typeof(ModuleFFWStoneBurner).GetMethod(nameof(CollisionPrefix), BindingFlags.Static | BindingFlags.NonPublic), null))
                Log.Warn("Stone Burner: couldn't patch BDArmory's missile collisions: a released Stone Burner may still break when it strikes something.");
        }

        static bool CollisionPrefix(PartModule __instance)
        {
            var sb = __instance?.part?.FindModuleImplementing<ModuleFFWStoneBurner>();
            return sb == null || !sb.unbreakable;
        }

        /// <summary>(1.9.2) Set to go off at a height (or counting down), nothing breaks it once released: not knocks against the
        /// craft that dropped it or anything else, its chute's pull, air pressure or heat. (On impact it still goes off.)</summary>
        void Unbreakable()
        {
            unbreakable = true;
            part.crashTolerance = 1e9f;
            part.gTolerance = 1e9;
            part.maxPressure = 1e12;
            part.maxTemp = part.skinMaxTemp = 1e6;
            part.breakingForce = part.breakingTorque = float.PositiveInfinity;
            Log.Info($"{part.partInfo.title}: unbreakable until it goes off.");
        }

        void IgnoreCarrier()
        {
            if (carrier == null || carrier.parts == null) return;
            var mine = part.GetComponentsInChildren<Collider>(true);
            int n = 0;
            foreach (Part p in carrier.parts)
            {
                if (p == null || p == part) continue;
                foreach (Collider c in p.GetComponentsInChildren<Collider>(true))
                    foreach (Collider m in mine)
                        if (c != null && m != null) { Physics.IgnoreCollision(c, m, true); n++; }
            }
            Log.Info($"{part.partInfo.title}: collisions with {carrier.vesselName} ignored ({n} collider pairs).");
        }

        public void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || vessel == null || gone) return;
            // (1.9.2) The carrier: remembered only while the bomb is still one of its parts (by the frame BDArmory reports the
            // release the bomb is already its own vessel, so 1.9.1 "ignored" only itself), or BDArmory's source vessel.
            if (!released && vessel.parts != null && vessel.parts.Count > 1) carrier = vessel;
            if (!released && missile != null && Bda.MissileFired(missile))
            {
                Vessel src = Bda.MissileSource(missile);
                if (src != null && src != vessel) carrier = src;
                IgnoreCarrier();
                if (detonationHeight > 0 || countdownAt >= 0) Unbreakable();
                released = true; opened = true; releasedAt = Time.time; lastEvent = Time.time;
                Log.Info($"{part.partInfo.title} released: {(detonationHeight > 0 ? $"goes off at {detonationHeight:0} m" : "goes off on impact")}, chute {(chuteOn ? "on" : "off")}.");
            }
            if (released && part.crashTolerance < 1e8f && (detonationHeight > 0 || countdownAt >= 0)) Unbreakable();
            if (countdownAt >= 0)
            {
                float left = countdownSeconds - (Time.time - countdownAt);
                status = $"DETONATING in {Mathf.CeilToInt(Mathf.Max(0, left))} s";
                if (Time.time >= nextBeep && audio != null)
                {
                    nextBeep = Time.time + (left > 3 ? 1 : 0.33f);
                    audio.volume = GameSettings.SHIP_VOLUME;
                    audio.PlayOneShot(SelfDestructRun.Beep(), 1);
                }
                if (left <= 0) { Go(true); return; }
            }
            if (!released) { if (countdownAt < 0) status = "safe"; return; }
            Fall();
            if (!Armed) { if (countdownAt < 0) status = "arming"; return; }
            double radar = vessel.radarAltitude;
            if (countdownAt < 0) status = detonationHeight > 0 ? $"armed: {Math.Max(0, radar - detonationHeight):0} m to go" : "armed: on impact";
            if (SB.AtAltitude(radar, detonationHeight, vessel.verticalSpeed) || vessel.LandedOrSplashed || radar < 2) Go(true);
        }

        /// <summary>Nose along its fall; the drogue (if on) trails behind and slows it.</summary>
        void Fall()
        {
            Rigidbody rb = part.Rigidbody;
            if (rb == null) return;
            Vector3 v = vessel.srf_velocity;
            float dt = TimeWarp.fixedDeltaTime;
            if (chuteOn && !chuteOut && Time.time - releasedAt >= chuteDelay && vessel.atmDensity > 0.0005)
            {
                chuteOut = true; chuteK = 0; ShowChute(true);
                Log.Info($"{part.partInfo.title}: drogue out.");
            }
            if (chuteOut && !chuteOn) { chuteOut = false; ShowChute(false); }      // (switched off in flight: cut away)
            if (chuteOut)
            {
                chuteK = Mathf.Min(1, chuteK + dt / Mathf.Max(0.1f, chuteOpenSeconds));
                double g = FlightGlobals.getGeeForceAtPosition(vessel.CoM).magnitude;
                double a = SB.ChuteDecel(v.magnitude, chuteSpeed, g, vessel.atmDensity / 1.225, chuteCapG * 9.81) * chuteK;
                if (v.sqrMagnitude > 0.01f) rb.AddForce(-v.normalized * (float)a, ForceMode.Acceleration);
            }
            if (v.sqrMagnitude > 25)
            {
                Quaternion want = Quaternion.LookRotation(v.normalized, part.transform.up);
                rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, want, (chuteOut ? 60 : 30) * dt));
                rb.angularVelocity *= 0.9f;
            }
        }

        void Update()
        {
            if (!HighLogic.LoadedSceneIsFlight || gone) return;
            float dt = Time.deltaTime;
            if (opened && open < 1) { open = Mathf.Min(1, open + dt / Mathf.Max(0.1f, doorSeconds)); Doors(); }
            if (core != null && opened)
            {
                // A blue light in the bay, so the core lights its surroundings (brighter in the countdown's last seconds).
                if (coreLight == null)
                {
                    var lg = new GameObject("FFW Stone Burner core light");
                    lg.transform.SetParent(core, false);
                    coreLight = lg.AddComponent<Light>();
                    coreLight.type = LightType.Point; coreLight.color = colour; coreLight.range = 12; coreLight.shadows = LightShadows.None;
                }
                bool last = countdownAt >= 0 && countdownSeconds - (Time.time - countdownAt) < 3;
                coreLight.intensity = Mathf.SmoothStep(0, 1, open) * (last ? 6 : 3) * (0.9f + 0.1f * Mathf.Sin(Time.time * 7));
                bool final = countdownAt >= 0 && countdownSeconds - (Time.time - countdownAt) < 3;
                angle = Mathf.Repeat(angle + coreSpin * (final ? 3 : 1) * Mathf.SmoothStep(0, 1, open) * dt, 360);
                core.localRotation = coreRest * Quaternion.AngleAxis(angle, Vector3.up);
                // the gyroscope: each ring turning about its pins in the ring outside it, each faster than the last
                float rate = coreSpin * (final ? 3 : 1) * Mathf.SmoothStep(0, 1, open) * dt;
                for (int i = 0; i < 3; i++)
                    if (gyro[i] != null)
                    {
                        gyroAngle[i] = Mathf.Repeat(gyroAngle[i] + rate * GyroRate[i], 360);
                        gyro[i].localRotation = gyroRest[i] * Quaternion.AngleAxis(gyroAngle[i], GyroAxis[i]);
                    }
            }
            if (chute != null && chuteOut && vessel != null)
            {
                float k = Mathf.SmoothStep(0, 1, chuteK);
                chute.localScale = Vector3.one * Mathf.Max(0.01f, k * (1 + 0.06f * Mathf.Sin(Time.time * 2.3f)));
                Vector3 v = vessel.srf_velocity;
                if (v.sqrMagnitude > 1) chute.rotation = Quaternion.LookRotation(v.normalized, part.transform.up);
            }
        }

        void Doors()
        {
            float k = Mathf.SmoothStep(0, 1, open);
            foreach (var d in doorList) if (d.t != null) d.t.localPosition = d.rest + d.slide * k;
        }

        void Go(bool destroySelf)
        {
            if (gone) return;
            gone = true;
            Vector3 at = part.transform.position;
            string source = vessel != null ? vessel.vesselName : part.partInfo.title;
            Log.Info($"{part.partInfo.title} detonated at {(vessel != null ? vessel.radarAltitude : 0):0} m above the ground.");
            StoneBurnerBlast.Create(at, vessel != null ? vessel.mainBody : FlightGlobals.currentMainBody, this, pen, source);
            BdNukes.Radiate(at, vessel != null ? vessel.mainBody : FlightGlobals.currentMainBody, radiationKilotons);
            if (destroySelf) part.explode();
        }
    }

    /// <summary>The Stone Burner going off: the flash, the column (drawn and doing damage), the sound. Lives on its own.</summary>
    public class StoneBurnerBlast : MonoBehaviour
    {
        Vector3d where;                  // in the floating frame (Visuals.ToFrame)
        CelestialBody body;
        float t0, height, radius, blast, flashRadius, haloRadius;
        int pen;
        string weapon;
        Color colour;
        Mesh column, beam;
        Material columnMat, beamMat, glowMat, coreMat, ringMat;
        Transform columnT, beamT, glowT, coreT, ringT;
        Light flash;
        readonly HashSet<Part> burnt = new HashSet<Part>();
        readonly List<DestructibleBuilding> buildings = new List<DestructibleBuilding>();
        const int Rings = 64;

        internal static void Create(Vector3 at, CelestialBody body, ModuleFFWStoneBurner b, int pen, string source)
        {
            var go = new GameObject("FFW Stone Burner blast");
            go.transform.position = at;
            var s = go.AddComponent<StoneBurnerBlast>();
            s.where = Visuals.ToFrame(at); s.body = body; s.t0 = Time.time;
            s.height = b.columnHeight; s.radius = b.columnRadius; s.blast = b.blastRadius; s.pen = pen;
            s.flashRadius = b.flashRadius; s.haloRadius = b.haloRadius;
            s.weapon = b.part.partInfo.title;
            s.colour = Core.Rgba.Parse(b.color, new Core.Rgba(0.27f, 0.59f, 1, 1)).ToColor();
            s.Begin(at, b, source);
        }

        Vector3 Centre => Visuals.FromFrame(where);
        Vector3 Axis => body != null ? (Centre - (Vector3)body.position).normalized : Vector3.up;

        void Begin(Vector3 at, ModuleFFWStoneBurner b, string source)
        {
            // Every Kerbal within kerbalRadius dies (aboard or on EVA), unless armour above its level shields them.
            int killed = 0;
            foreach (Vessel v in new List<Vessel>(FlightGlobals.VesselsLoaded))
                if (v != null && !TimeStop.Stopped(v) && FieldManager.ClosestPart(v, at) <= b.kerbalRadius) killed += FieldManager.KillCrew(v, pen);
            if (killed > 0) Log.Info($"{weapon}: {killed} Kerbal(s) within {b.kerbalRadius:0} m killed.");
            Vector3 axis = Axis;
            foreach (DestructibleBuilding d in FindObjectsOfType<DestructibleBuilding>())
            {
                if (d == null) continue;
                Vector3 off = d.transform.position - at;
                float h = Vector3.Dot(off, axis);
                if ((off - axis * h).magnitude < radius + 40 && Mathf.Abs(h) < height) buildings.Add(d);
            }
            // The looks.
            Texture2D profile = Profile();
            columnMat = Visuals.Additive(profile, new Color(colour.r, colour.g, colour.b, 1) * 0.55f);
            beamMat = Visuals.Additive(profile, new Color(0.75f, 0.88f, 1, 1) * 0.6f);
            glowMat = Visuals.Additive(Visuals.Glow, new Color(colour.r, colour.g, colour.b, 1) * 0.8f);
            coreMat = Visuals.Additive(Visuals.Glow, new Color(0.85f, 0.93f, 1, 1) * 0.9f);
            ringMat = Visuals.Additive(ImpactFlashes.RingTexture(), new Color(colour.r, colour.g, colour.b, 1) * 0.5f);
            column = new Mesh { name = "FFW Stone Burner column" }; column.MarkDynamic();
            beam = new Mesh { name = "FFW Stone Burner beam" }; beam.MarkDynamic();
            columnT = Child("FFW Stone Burner column", column, columnMat);
            beamT = Child("FFW Stone Burner beam", beam, beamMat);
            glowT = Child("FFW Stone Burner flash", Visuals.Quad(), glowMat);
            coreT = Child("FFW Stone Burner flash core", Visuals.Quad(), coreMat);
            ringT = Child("FFW Stone Burner shock", Visuals.Quad(), ringMat);
            var lg = new GameObject("FFW Stone Burner light");
            lg.transform.SetParent(transform, false);
            flash = lg.AddComponent<Light>();
            flash.type = LightType.Point; flash.color = colour; flash.range = flashRadius * 5; flash.intensity = 8; flash.shadows = LightShadows.None;
            // The sound: a deep ring and a blast.
            var audio = gameObject.AddComponent<AudioSource>();
            audio.spatialBlend = 1; audio.dopplerLevel = 0; audio.rolloffMode = AudioRolloffMode.Linear;
            audio.minDistance = blast; audio.maxDistance = 40000; audio.volume = GameSettings.SHIP_VOLUME;
            audio.PlayOneShot(FieldManager.Clip("stoneburner", () => Core.FieldSound.Seismic(FieldManager.Rate, 6, 11)));
            AudioClip boom = GameDatabase.Instance.GetAudioClip(b.blastSound);
            if (boom != null) audio.PlayOneShot(boom, 1);
            LateUpdate();
        }

        Transform Child(string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return go.transform;
        }

        /// <summary>Brightness across the column: a soft-edged band, brightest down its middle (light through more of it).</summary>
        static Texture2D profile;
        static Texture2D Profile()
        {
            if (profile != null) return profile;
            const int n = 64;
            profile = new Texture2D(n, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[n * 4];
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2 - 1;
                float v = Mathf.Pow(Mathf.Clamp01(1 - u * u), 1.2f);
                byte b = (byte)(v * 255);
                for (int y = 0; y < 4; y++) px[y * n + x] = new Color32(b, b, b, b);
            }
            profile.SetPixels32(px);
            profile.Apply(false, true);
            return profile;
        }

        void FixedUpdate()
        {
            float t = Time.time - t0;
            if (SB.Strength(t) <= 0.05) return;
            Vector3 c = Centre, axis = Axis;
            foreach (Vessel v in new List<Vessel>(FlightGlobals.VesselsLoaded))
            {
                if (v == null || v.parts == null || TimeStop.Stopped(v)) continue;
                foreach (Part p in new List<Part>(v.parts))
                {
                    if (p == null || burnt.Contains(p)) continue;
                    Vector3 d = p.transform.position - c;
                    float h = Vector3.Dot(d, axis);
                    if (!SB.Inside(h, (d - axis * h).magnitude, t, height, radius) || !Bda.Penetrates(pen, p)) continue;
                    burnt.Add(p);
                    p.explode();
                }
            }
            foreach (DestructibleBuilding b in buildings)
            {
                if (b == null || b.IsDestroyed) continue;
                Vector3 d = b.transform.position - c;
                float h = Vector3.Dot(d, axis);
                if (SB.Inside(h, Mathf.Max(0, (d - axis * h).magnitude - 30), t, height, radius)) b.Demolish();
            }
        }

        readonly Vector3[] cv = new Vector3[Rings * 2], bv = new Vector3[Rings * 2];
        readonly Color[] cc = new Color[Rings * 2], bc = new Color[Rings * 2];
        Vector2[] uv;
        int[] tris;

        void LateUpdate()
        {
            float t = Time.time - t0;
            if (t > Mathf.Max((float)SB.FadeUntil, (float)SB.HaloGone) + 0.5f) { Destroy(gameObject); return; }
            Vector3 c = Centre, axis = Axis;
            transform.position = c;
            Camera cam = Visuals.Camera;
            Vector3 camPos = cam != null ? cam.transform.position : c + Vector3.forward * 1000;
            // The column: a ribbon round its axis, always facing the camera, tapering and fading towards both ends.
            Vector3 toCam = camPos - c;
            Vector3 side = Vector3.Cross(axis, toCam);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.Cross(axis, Vector3.right);
            side.Normalize();
            float s = (float)SB.Strength(t), reach = (float)SB.Reach(t, height);
            if (uv == null)
            {
                uv = new Vector2[Rings * 2];
                tris = new int[(Rings - 1) * 6];
                for (int i = 0; i < Rings; i++) { uv[i * 2] = new Vector2(0, 0.5f); uv[i * 2 + 1] = new Vector2(1, 0.5f); }
                for (int i = 0; i < Rings - 1; i++)
                {
                    int k = i * 6, a = i * 2;
                    tris[k] = a; tris[k + 1] = a + 2; tris[k + 2] = a + 1; tris[k + 3] = a + 1; tris[k + 4] = a + 2; tris[k + 5] = a + 3;
                }
            }
            for (int i = 0; i < Rings; i++)
            {
                float u = i / (float)(Rings - 1) * 2 - 1;                // -1..1, closer together near the blast
                float f = Mathf.Sign(u) * Mathf.Pow(Mathf.Abs(u), 1.8f);
                float h = f * reach;
                float frac = h / height;
                float r = (float)SB.RadiusAt(frac, radius, s);
                float fade = (float)SB.FadeAt(frac) * s;
                Vector3 p = transform.InverseTransformPoint(c + axis * h);
                Vector3 w = transform.InverseTransformVector(side * r);
                cv[i * 2] = p - w; cv[i * 2 + 1] = p + w;
                bv[i * 2] = p - w * 0.3f; bv[i * 2 + 1] = p + w * 0.3f;
                Color col = new Color(fade, fade, fade, fade);
                cc[i * 2] = cc[i * 2 + 1] = col;
                float bf = fade * Mathf.Clamp01(1.4f - Mathf.Abs(frac) * 1.6f);
                bc[i * 2] = bc[i * 2 + 1] = new Color(bf, bf, bf, bf);
            }
            Fill(column, cv, cc);
            Fill(beam, bv, bc);
            // The flash: a sphere of blue light (flashRadius, 1.5 km), swelling fast, holding 7.5 s and fading over 20 s;
            // a much fainter halo (haloRadius, 3 km) that lingers on after it; and the shock ring.
            float grow = 1 - Mathf.Pow(1 - Mathf.Clamp01(t / 0.5f), 3);
            float glow = (float)SB.Flash(t);
            float halo = (float)SB.Halo(t);
            float rt = Mathf.Clamp01(t / 6f);
            // (1.8.1) In 3D with VFX Reconfigured 0.15+: glowing volumes; otherwise the flat camera-facing look.
            bool volumes = Volumes(c, axis, t, s, reach, grow, glow, halo);
            columnT.gameObject.SetActive(!volumes); beamT.gameObject.SetActive(!volumes);
            glowT.gameObject.SetActive(!volumes); coreT.gameObject.SetActive(!volumes);
            Quaternion face = cam != null ? cam.transform.rotation : Quaternion.identity;
            glowT.rotation = coreT.rotation = ringT.rotation = face;
            glowT.localScale = Vector3.one * flashRadius * 2.6f * grow;
            coreT.localScale = Vector3.one * flashRadius * 1.3f * grow;
            ringT.localScale = Vector3.one * flashRadius * (0.4f + 2.6f * rt);
            glowMat.SetColor("_TintColor", new Color(colour.r, colour.g, colour.b, 1) * Mathf.Max(0.9f * glow, 0.15f * halo));
            coreMat.SetColor("_TintColor", new Color(0.85f, 0.93f, 1, 1) * glow * glow);
            ringMat.SetColor("_TintColor", new Color(colour.r, colour.g, colour.b, 1) * 0.6f * (1 - rt) * (1 - rt));
            flash.range = flashRadius * 5;
            Dazzle(cam, c, axis, glow, s);
            flash.intensity = 8 * Mathf.Max(Mathf.Max(glow * glow, 0.3f * s), 0.15f * halo);
        }

        // ---- (1.9.1) Looking at it whites out the view ----

        Transform dazzleT;
        Material dazzleMat;
        float dazzle;

        /// <summary>
        /// Looking towards the blast brightens the whole view: a full-screen glow just in front of the flight camera,
        /// strongest looking straight at the flash, gentler for the column, none with the ground or the planet in the way.
        /// </summary>
        void Dazzle(Camera cam, Vector3 c, Vector3 axis, float glow, float s)
        {
            if (cam == null) return;
            Vector3 eye = cam.transform.position, fwd = cam.transform.forward;
            float want = 0;
            // the flash at the centre, and the column at a few heights above and below it
            float[] hs = { 0, 3000, 12000, -3000, -12000 };
            for (int i = 0; i < hs.Length; i++)
            {
                float k = i == 0 ? Mathf.Max(glow, 0.45f * s) : 0.4f * s * (1 - Mathf.Abs(hs[i]) / height);
                if (k <= 0.01f) continue;
                Vector3 p = c + axis * hs[i];
                Vector3 to = p - eye;
                float d = to.magnitude;
                if (d < 1) { want = Mathf.Max(want, k); continue; }
                float align = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.55f, 0.97f, Vector3.Dot(fwd, to / d)));
                if (align <= 0 || !Visible(eye, p, d)) continue;
                float far = (float)SB.Glare(d);
                want = Mathf.Max(want, k * align * far);
            }
            dazzle = Mathf.MoveTowards(dazzle, want, Time.deltaTime * (want > dazzle ? 6 : 1.5f));
            if (dazzleT == null)
            {
                dazzleMat = Visuals.Additive(Visuals.White, Color.black);
                var go = new GameObject("FFW Stone Burner dazzle");
                go.AddComponent<MeshFilter>().sharedMesh = Visuals.Quad();
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = dazzleMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
                dazzleT = go.transform;
            }
            if (dazzleT.parent != cam.transform) dazzleT.SetParent(cam.transform, false);
            dazzleT.gameObject.SetActive(dazzle > 0.003f);
            float dist = cam.nearClipPlane * 2f;
            float hh = dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.3f;
            dazzleT.localPosition = new Vector3(0, 0, dist);
            dazzleT.localRotation = Quaternion.identity;
            dazzleT.localScale = new Vector3(hh * 2 * cam.aspect, hh * 2, 1);
            Color w = Color.Lerp(colour, Color.white, 0.6f) * (0.3f * dazzle);     // (1.9.3: was 0.5, too bright)
            w.a = 0.3f * dazzle;
            dazzleMat.SetColor("_TintColor", w);
        }

        /// <summary>No terrain (and not the planet itself) between the eye and the point.</summary>
        bool Visible(Vector3 eye, Vector3 p, float d)
        {
            if (body != null)
            {
                // the planet's sea-level sphere in the way?
                Vector3 o = (Vector3)body.position, dir = (p - eye) / d;
                float tc = Vector3.Dot(o - eye, dir);
                if (tc > 0 && tc < d && ((eye + dir * tc) - o).magnitude < (float)body.Radius * 0.999f) return false;
            }
            return !Physics.Raycast(eye, (p - eye) / d, d - 50, 1 << 15, QueryTriggerInteraction.Ignore);
        }

        /// <summary>The blast in 3D (VFX Reconfigured's glowing volumes): the column above and below (tapering), the bright
        /// sphere and the faint halo. False if VFX Reconfigured can't draw them.</summary>
        bool Volumes(Vector3 c, Vector3 axis, float t, float s, float reach, float grow, float glow, float halo)
        {
            Color core = new Color(0.85f, 0.93f, 1);
            bool ok = true;
            if (s > 0.003f && reach > 1)
            {
                float r0 = (float)SB.RadiusAt(0, radius, s), r1 = (float)SB.RadiusAt(reach / height, radius, s);
                ok &= Vfxr.GlowVolume(c, c + axis * reach, r0, r1, colour, 2.2f * s, core, 0.3f);
                ok &= Vfxr.GlowVolume(c, c - axis * reach, r0, r1, colour, 2.2f * s, core, 0.3f);
                // (1.9.1) Where it meets the ground or the sea: a pool of light, so it plainly goes in rather than stopping.
                if (body != null)
                {
                    body.GetLatLonAlt(c, out double la, out double lo, out double alt);
                    double ground = body.TerrainAltitude(la, lo, false);
                    if (body.ocean) ground = System.Math.Max(ground, 0);
                    float down = (float)(alt - ground);
                    if (down > 0 && down < reach)
                    {
                        float rr = (float)SB.RadiusAt(down / height, radius, s);
                        ok &= Vfxr.GlowVolume(c - axis * down, c - axis * down, rr * 2.2f, rr * 2.2f, colour, 1.6f * s, core, 0.35f);
                    }
                }
            }
            if (halo > 0.003f) ok &= Vfxr.GlowVolume(c, c, haloRadius * Mathf.Max(grow, 0.05f), haloRadius * Mathf.Max(grow, 0.05f), colour, 0.9f * halo, colour, 0.5f);
            if (glow > 0.003f) ok &= Vfxr.GlowVolume(c, c, flashRadius * Mathf.Max(grow, 0.05f), flashRadius * Mathf.Max(grow, 0.05f), colour, 4f * glow, core, 0.45f);
            return ok && (s > 0.003f || halo > 0.003f || glow > 0.003f);
        }

        void Fill(Mesh m, Vector3[] v, Color[] c)
        {
            if (m.vertexCount != v.Length) { m.Clear(); m.vertices = v; m.uv = uv; m.colors = c; m.triangles = tris; }
            else { m.vertices = v; m.colors = c; }
            m.bounds = new Bounds(Vector3.zero, Vector3.one * height * 2.2f);
        }

        void OnDestroy()
        {
            foreach (Material m in new[] { columnMat, beamMat, glowMat, coreMat, ringMat, dazzleMat }) if (m != null) Destroy(m);
            if (dazzleT != null) Destroy(dazzleT.gameObject);
            if (column != null) Destroy(column);
            if (beam != null) Destroy(beam);
        }
    }
}
