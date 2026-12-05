using System.Collections.Generic;
using FarFutureWeaponry.Core;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>Far Future Weaponry's game settings (Settings → Difficulty Options).</summary>
    public class FfwSettings : GameParameters.CustomParameterNode
    {
        public override string Title => "Living Flesh";
        public override string DisplaySection => "Far Future Weaponry";
        public override string Section => "Far Future Weaponry";
        public override int SectionOrder => 1;
        public override GameParameters.GameMode GameMode => GameParameters.GameMode.ANY;
        public override bool HasPresets => false;

        [GameParameters.CustomFloatParameterUI("Possession chance", toolTip = "The chance that each Kerbal aboard a craft hit by a Living Flesh Missile is taken over",
            minValue = 0, maxValue = 1, stepCount = 21, asPercentage = true)]
        public float possessionChance = 0.25f;

        public static float PossessionChance
        {
            get
            {
                var s = HighLogic.CurrentGame?.Parameters?.CustomParams<FfwSettings>();
                return s != null ? Mathf.Clamp01(s.possessionChance) : 0.25f;
            }
        }
    }

    /// <summary>
    /// The Living Flesh: red growths and tentacles on the parts of craft hit by a Living Flesh Missile, and the Kerbals
    /// it has taken over. Kept in the save (a scenario, so reverting a flight undoes it).
    /// <para>Growths spread from the hit over <see cref="SpreadSeconds"/> and stay. Each grown part has extra drag; some
    /// engines are choked (thrust limit 0–25%), some control surfaces seize, some tanks leak (1% a second; not
    /// ElectricCharge). Each Kerbal aboard may be possessed (<see cref="FfwSettings.PossessionChance"/>); while one sits in
    /// the part the craft is controlled from, the flesh flies it into the nearest water (<see cref="FleshPilot"/>).</para>
    /// </summary>
    [KSPScenario(ScenarioCreationOptions.AddToAllGames, GameScenes.FLIGHT)]
    public class FleshScenario : ScenarioModule
    {
        public const float SpreadSeconds = 20;
        const float GrowSeconds = 3;

        internal sealed class Growth
        {
            public uint Id; public int Seed; public double Born; public float Strength;
            public bool Applied; public string Leak = "";
            public Part P; public FleshGrowth Visual;
        }

        public static FleshScenario Instance { get; private set; }

        readonly Dictionary<uint, Growth> growths = new Dictionary<uint, Growth>();
        readonly HashSet<string> possessed = new HashSet<string>();
        readonly List<Growth> active = new List<Growth>();
        readonly Dictionary<Vessel, FleshPilot> pilots = new Dictionary<Vessel, FleshPilot>();
        float nextScan;

        public static bool Possessed(string kerbal) => Instance != null && kerbal != null && Instance.possessed.Contains(kerbal);

        public override void OnAwake() { Instance = this; }

        public override void OnLoad(ConfigNode node)
        {
            growths.Clear(); possessed.Clear();
            foreach (ConfigNode g in node.GetNodes("GROWTH"))
            {
                var x = new Growth();
                if (!uint.TryParse(g.GetValue("part"), out x.Id)) continue;
                int.TryParse(g.GetValue("seed"), out x.Seed);
                double.TryParse(g.GetValue("born"), out x.Born);
                if (!float.TryParse(g.GetValue("strength"), out x.Strength)) x.Strength = 1;
                bool.TryParse(g.GetValue("applied"), out x.Applied);
                x.Leak = g.GetValue("leak") ?? "";
                growths[x.Id] = x;
            }
            foreach (string n in node.GetValues("possessed")) possessed.Add(n);
            nextScan = 0;
        }

        public override void OnSave(ConfigNode node)
        {
            Prune();
            foreach (Growth x in growths.Values)
            {
                ConfigNode g = node.AddNode("GROWTH");
                g.AddValue("part", x.Id); g.AddValue("seed", x.Seed); g.AddValue("born", x.Born.ToString("R"));
                g.AddValue("strength", x.Strength.ToString("0.###")); g.AddValue("applied", x.Applied); g.AddValue("leak", x.Leak);
            }
            foreach (string n in possessed) node.AddValue("possessed", n);
        }

        /// <summary>Growths whose part no longer exists anywhere are forgotten, and so are Kerbals who have died.</summary>
        void Prune()
        {
            if (FlightGlobals.Vessels == null || FlightGlobals.Vessels.Count == 0) return;
            var alive = new HashSet<uint>();
            foreach (Vessel v in FlightGlobals.Vessels)
            {
                if (v == null) continue;
                if (v.loaded) { foreach (Part p in v.parts) if (p != null) alive.Add(p.flightID); }
                else if (v.protoVessel != null) foreach (ProtoPartSnapshot pp in v.protoVessel.protoPartSnapshots) alive.Add(pp.flightID);
            }
            var gone = new List<uint>();
            foreach (uint id in growths.Keys) if (!alive.Contains(id)) gone.Add(id);
            foreach (uint id in gone) growths.Remove(id);
            var roster = HighLogic.CurrentGame?.CrewRoster;
            if (roster != null) possessed.RemoveWhere(n => { var k = roster[n]; return k == null || k.rosterStatus == ProtoCrewMember.RosterStatus.Dead || k.rosterStatus == ProtoCrewMember.RosterStatus.Missing; });
        }

        /// <summary>
        /// A Living Flesh hit at <paramref name="at"/>: every part of the craft starts growing flesh, the nearest first and
        /// the furthest <see cref="SpreadSeconds"/> later, and each Kerbal aboard may be taken over.
        /// </summary>
        public static void Infect(Vessel v, Vector3 at)
        {
            if (Instance == null || v == null || v.packed) return;
            double now = Planetarium.GetUniversalTime();
            float far = 1;
            foreach (Part p in v.parts) if (p != null) far = Mathf.Max(far, Vector3.Distance(p.transform.position, at));
            int added = 0;
            foreach (Part p in v.parts)
            {
                if (p == null || Instance.growths.ContainsKey(p.flightID)) continue;
                float k = Vector3.Distance(p.transform.position, at) / far;
                Instance.growths[p.flightID] = new Growth
                {
                    Id = p.flightID, Seed = Random.Range(1, int.MaxValue), Born = now + k * SpreadSeconds,
                    Strength = Mathf.Lerp(1, 0.5f, k)
                };
                added++;
            }
            float chance = FfwSettings.PossessionChance;
            var taken = new List<string>();
            foreach (ProtoCrewMember c in v.GetVesselCrew())
                if (c != null && !Instance.possessed.Contains(c.name) && Random.value < chance) { Instance.possessed.Add(c.name); taken.Add(c.name); }
            if (taken.Count > 0 && v == FlightGlobals.ActiveVessel)
                ScreenMessages.PostScreenMessage($"<color=#ff5040>{string.Join(", ", taken.ToArray())} {(taken.Count == 1 ? "has" : "have")} been taken over by the Living Flesh.</color>", 6, ScreenMessageStyle.UPPER_CENTER);
            Instance.nextScan = 0;
            Log.Info($"{v.vesselName}: Living Flesh ({added} part(s); possessed: {(taken.Count > 0 ? string.Join(", ", taken.ToArray()) : "none")}).");
        }

        void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight) return;
            if (Time.time >= nextScan) { nextScan = Time.time + 0.5f; Scan(); }
            double now = Planetarium.GetUniversalTime();
            float dt = TimeWarp.fixedDeltaTime;
            foreach (Growth g in active)
            {
                Part p = g.P;
                if (p == null || p.vessel == null || now < g.Born) continue;
                float grown = Mathf.Clamp01((float)(now - g.Born) / GrowSeconds);
                if (g.Visual == null) g.Visual = FleshGrowth.Make(p, g.Seed, g.Strength);
                if (g.Visual != null) g.Visual.Grown = grown;
                if (!g.Applied) Apply(g);
                if (p.vessel.packed) continue;
                // Drag: the growths' frontal area against the air (kPa × m² = kN, KSP's force unit).
                if (g.Visual != null && p.Rigidbody != null && p.vessel.dynamicPressurekPa > 0)
                {
                    Vector3 vel = p.vessel.srf_velocity;
                    if (vel.sqrMagnitude > 1)
                        p.Rigidbody.AddForce(-vel.normalized * (float)(p.vessel.dynamicPressurekPa * 1.1 * g.Visual.Area * grown), ForceMode.Force);
                }
                if (g.Leak.Length > 0)
                {
                    PartResource r = p.Resources.Get(g.Leak);
                    if (r != null && r.amount > 0) r.amount = System.Math.Max(0, r.amount - r.maxAmount * 0.01 * dt);
                }
            }
            foreach (var kv in pilots) kv.Value.Hold();
        }

        /// <summary>The growths of loaded parts, and which loaded craft are flown by the flesh.</summary>
        void Scan()
        {
            active.Clear();
            var flown = new HashSet<Vessel>();
            foreach (Vessel v in FlightGlobals.VesselsLoaded)
            {
                if (v == null) continue;
                if (growths.Count > 0)
                    foreach (Part p in v.parts)
                        if (p != null && growths.TryGetValue(p.flightID, out Growth g)) { g.P = p; active.Add(g); }
                if (possessed.Count > 0 && !v.isEVA && PossessedPilot(v)) flown.Add(v);
            }
            var stop = new List<Vessel>();
            foreach (var kv in pilots) if (kv.Key == null || !flown.Contains(kv.Key)) stop.Add(kv.Key);
            foreach (Vessel v in stop) { pilots[v].Release(); pilots.Remove(v); }
            foreach (Vessel v in flown)
                if (!pilots.ContainsKey(v))
                {
                    pilots[v] = new FleshPilot(v);
                    if (v == FlightGlobals.ActiveVessel)
                        ScreenMessages.PostScreenMessage("<color=#ff5040>The Living Flesh has taken the controls.</color>", 6, ScreenMessageStyle.UPPER_CENTER);
                    Log.Info($"{v.vesselName}: flown by the Living Flesh.");
                }
        }

        /// <summary>A possessed Kerbal sits in the part the craft is controlled from.</summary>
        bool PossessedPilot(Vessel v)
        {
            Part control = v.GetReferenceTransformPart();
            if (control == null || control.protoModuleCrew == null) return false;
            foreach (ProtoCrewMember c in control.protoModuleCrew) if (c != null && possessed.Contains(c.name)) return true;
            return false;
        }

        /// <summary>What the flesh does to the part once it has grown there (rolled once, kept by the part's own saved fields).</summary>
        void Apply(Growth g)
        {
            g.Applied = true;
            Part p = g.P;
            var rng = new System.Random(g.Seed ^ 0x5f3759df);
            foreach (ModuleEngines e in p.FindModulesImplementing<ModuleEngines>())
                if (rng.NextDouble() < 0.5) e.thrustPercentage = (float)(rng.NextDouble() * 25);
            foreach (ModuleControlSurface s in p.FindModulesImplementing<ModuleControlSurface>())
                if (rng.NextDouble() < 0.5) { s.ignorePitch = s.ignoreYaw = s.ignoreRoll = true; }
            if (rng.NextDouble() < 0.35)
            {
                var candidates = new List<string>();
                foreach (PartResource r in p.Resources)
                    if (r != null && r.resourceName != "ElectricCharge" && r.maxAmount > 0 && r.info != null && r.info.resourceFlowMode != ResourceFlowMode.NO_FLOW)
                        candidates.Add(r.resourceName);
                if (candidates.Count > 0) g.Leak = candidates[rng.Next(candidates.Count)];
            }
        }

        void OnDestroy()
        {
            foreach (var kv in pilots) kv.Value.Release();
            pilots.Clear();
            if (Instance == this) Instance = null;
        }
    }

    /// <summary>
    /// The flesh flying a craft (its controls, every physics frame, after the player and BDArmory's AI pilot): full
    /// throttle for the nearest water. Over a sea, the closest sea; on an icy world (Duna, Vall, Eeloo, Minmus), the
    /// nearest pole; anywhere else, straight down. In air it cruises about 1500 m over the ground until the goal is
    /// near, then dives at it.
    /// </summary>
    internal sealed class FleshPilot
    {
        const double Cruise = 1500;
        readonly Vessel v;
        readonly FlightInputCallback fly;
        bool attached;
        double goalLat, goalLon; bool haveGoal; FleshGoal kind;
        float nextGoal;
        Vector3 lastErr; float lastTime = -1;

        public FleshPilot(Vessel v)
        {
            this.v = v;
            fly = Fly;
            if (v.ActionGroups != null) v.ActionGroups.SetGroup(KSPActionGroup.SAS, false);
            if (v.Autopilot != null) v.Autopilot.Disable();
        }

        /// <summary>Re-added each frame so it runs last in the craft's fly-by-wire.</summary>
        public void Hold()
        {
            if (v == null) return;
            if (attached) v.OnFlyByWire -= fly;
            v.OnFlyByWire += fly; attached = true;
        }

        public void Release()
        {
            if (v != null && attached) v.OnFlyByWire -= fly;
            attached = false;
        }

        void Goal()
        {
            if (Time.time < nextGoal) return;
            nextGoal = Time.time + 30;
            CelestialBody b = v.mainBody;
            kind = Flesh.GoalFor(b.bodyName, b.ocean && b.pqsController != null);
            haveGoal = false;
            if (kind == FleshGoal.Ocean)
            {
                haveGoal = Flesh.NearestWater(v.latitude, v.longitude, b.Radius, (la, lo) => b.TerrainAltitude(la, lo, true) < 0, out goalLat, out goalLon);
                if (!haveGoal) kind = FleshGoal.Ground;
            }
            else if (kind == FleshGoal.Pole)
            {
                goalLat = v.latitude >= 0 ? 90 : -90; goalLon = v.longitude; haveGoal = true;
            }
        }

        void Fly(FlightCtrlState st)
        {
            if (v == null || v.packed || v.mainBody == null) return;
            Goal();
            Transform refT = v.ReferenceTransform;
            if (refT == null) return;
            Vector3 pos = v.CoM;
            Vector3 up = (pos - v.mainBody.position).normalized;
            Vector3 want;
            if (!haveGoal || kind == FleshGoal.Ground) want = -up;
            else
            {
                CelestialBody b = v.mainBody;
                double alt = kind == FleshGoal.Ocean ? 0 : (b.pqsController != null ? b.TerrainAltitude(goalLat, goalLon) : 0);
                Vector3 goal = b.GetWorldSurfacePosition(goalLat, goalLon, alt);
                Vector3 to = goal - pos;
                Vector3 flat = Vector3.ProjectOnPlane(to, up);
                double height = v.heightFromTerrain > 0 ? v.heightFromTerrain : v.altitude;
                if (!b.atmosphere || flat.magnitude < 10 * Mathf.Max(200, (float)height)) want = to.normalized;
                else
                {
                    float climb = Mathf.Clamp((float)((Cruise - height) / 2000), -0.5f, 0.5f);
                    want = (flat.normalized + up * climb).normalized;
                }
            }

            // Errors in the craft's own frame (x: yaw, + right; y: pitch, + nose up), as BDArmory steers.
            Quaternion frame = Quaternion.LookRotation(refT.up, -refT.forward);
            Vector3 local = Quaternion.Inverse(frame) * want;
            float yaw = Mathf.Atan2(local.x, local.z), pitch = Mathf.Atan2(local.y, local.z);
            // Wings level, banked into the turn.
            Vector3 right = frame * Vector3.right;
            Vector3 wantUp = (up + right * Mathf.Clamp(yaw * 1.5f, -1, 1)).normalized;
            Vector3 lu = Quaternion.Inverse(frame) * wantUp;
            float roll = Mathf.Atan2(lu.x, lu.y);

            var err = new Vector3(pitch, yaw, roll);
            float now = Time.time;
            Vector3 d = lastTime > 0 && now > lastTime ? (err - lastErr) / (now - lastTime) : Vector3.zero;
            lastErr = err; lastTime = now;
            st.pitch = Mathf.Clamp(2.0f * err.x + 0.6f * d.x, -1, 1);
            st.yaw = Mathf.Clamp(1.5f * err.y + 0.5f * d.y, -1, 1);
            st.roll = Mathf.Clamp(1.2f * err.z + 0.3f * d.z, -1, 1);
            st.mainThrottle = 1;
            st.wheelThrottle = 0; st.wheelSteer = 0;
        }
    }

    /// <summary>
    /// The flesh on one part: lumpy blobs and swaying tentacles on its surface (placed from the growth's seed, so the
    /// same each time it's loaded), swelling in as it grows and throbbing.
    /// </summary>
    internal sealed class FleshGrowth : MonoBehaviour
    {
        static Material material;
        static Mesh[] blobs;
        static Mesh segment;
        static readonly int EmissiveId = Shader.PropertyToID("_EmissiveColor");

        public float Grown;
        public float Area;          // frontal area at full growth, m²

        sealed class Tentacle { public Transform[] Joints; public float Phase, Speed, Swing; }
        readonly List<Transform> lumps = new List<Transform>();
        readonly List<Vector3> lumpSizes = new List<Vector3>();
        readonly List<float> lumpPhase = new List<float>();
        readonly List<Tentacle> tentacles = new List<Tentacle>();
        Transform root;

        public static FleshGrowth Make(Part p, int seed, float strength)
        {
            if (p == null) return null;
            Prepare();
            var rng = new System.Random(seed);
            var cols = new List<Collider>();
            foreach (Collider c in p.GetComponentsInChildren<Collider>()) if (c != null && c.enabled && !c.isTrigger) cols.Add(c);
            Bounds bounds = new Bounds(p.transform.position, Vector3.one * 0.5f); bool any = false;
            foreach (Collider c in cols) { if (!any) { bounds = c.bounds; any = true; } else bounds.Encapsulate(c.bounds); }
            float radius = Mathf.Max(0.25f, bounds.extents.magnitude);
            float size = Mathf.Clamp(radius * 0.3f, 0.12f, 1.2f) * strength;

            var go = new GameObject("FFW Living Flesh");
            go.transform.SetParent(p.transform, false);
            var f = go.AddComponent<FleshGrowth>();
            f.root = go.transform;
            Vector3 centreLocal = p.transform.InverseTransformPoint(bounds.center);

            int nBlobs = 1 + rng.Next(3), nTent = rng.Next(4);
            for (int i = 0; i < nBlobs + nTent; i++)
            {
                Vector3 dirLocal = RandomDir(rng);
                Vector3 dir = p.transform.TransformDirection(dirLocal);
                Vector3 centre = p.transform.TransformPoint(centreLocal);
                Vector3 point = centre + dir * radius * 0.5f, normal = dir;
                var ray = new Ray(centre + dir * (radius * 2 + 1), -dir);
                float best = float.MaxValue;
                foreach (Collider c in cols)
                    if (c.Raycast(ray, out RaycastHit hit, radius * 2 + 1) && hit.distance < best) { best = hit.distance; point = hit.point; normal = hit.normal; }
                Vector3 lp = go.transform.InverseTransformPoint(point);
                Quaternion lr = Quaternion.Inverse(go.transform.rotation) * Quaternion.FromToRotation(Vector3.up, normal);
                if (i < nBlobs) f.AddBlob(rng, lp, lr, size);
                else f.AddTentacle(rng, lp, lr, size);
            }
            f.Grown = 0;
            f.Update();
            return f;
        }

        static Vector3 RandomDir(System.Random rng)
        {
            double z = rng.NextDouble() * 2 - 1, a = rng.NextDouble() * System.Math.PI * 2, r = System.Math.Sqrt(1 - z * z);
            return new Vector3((float)(r * System.Math.Cos(a)), (float)(r * System.Math.Sin(a)), (float)z);
        }

        GameObject Piece(string name, Mesh mesh, Transform parent)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.layer = 0;
            return g;
        }

        void AddBlob(System.Random rng, Vector3 at, Quaternion rot, float size)
        {
            GameObject g = Piece("blob", blobs[rng.Next(blobs.Length)], root);
            g.transform.localPosition = at;
            g.transform.localRotation = rot * Quaternion.Euler(0, (float)rng.NextDouble() * 360, 0);
            float s = size * (0.7f + (float)rng.NextDouble() * 0.6f);
            var scale = new Vector3(s * 1.2f, s * 0.6f, s);
            lumps.Add(g.transform); lumpSizes.Add(scale); lumpPhase.Add((float)rng.NextDouble() * 6.3f);
            Area += Mathf.PI * scale.x * scale.z * 0.25f;
        }

        void AddTentacle(System.Random rng, Vector3 at, Quaternion rot, float size)
        {
            int n = 6 + rng.Next(4);
            float len = size * (0.25f + (float)rng.NextDouble() * 0.2f), r = size * 0.32f;
            var t = new Tentacle { Joints = new Transform[n], Phase = (float)rng.NextDouble() * 6.3f, Speed = 0.8f + (float)rng.NextDouble() * 0.8f, Swing = 12 + (float)rng.NextDouble() * 14 };
            Transform parent = root;
            // a lump at the root
            GameObject b = Piece("base", blobs[0], root);
            b.transform.localPosition = at; b.transform.localRotation = rot;
            lumps.Add(b.transform); lumpSizes.Add(new Vector3(r * 2.2f, r * 1.2f, r * 2.2f)); lumpPhase.Add(t.Phase);
            for (int i = 0; i < n; i++)
            {
                var j = new GameObject("joint" + i).transform;
                j.SetParent(parent, false);
                if (i == 0) { j.localPosition = at; j.localRotation = rot; }
                else j.localPosition = new Vector3(0, len, 0);
                GameObject m = Piece("seg", segment, j);
                float taper = Mathf.Lerp(1, 0.25f, i / (float)(n - 1));
                m.transform.localScale = new Vector3(r * taper * 2, len, r * taper * 2);
                t.Joints[i] = j;
                parent = j;
                len *= 0.93f;
            }
            tentacles.Add(t);
            Area += r * 2 * size * 1.5f * 0.5f;
        }

        void Update()
        {
            if (root == null) return;
            float t = Time.time;
            float g = Mathf.SmoothStep(0, 1, Grown);
            for (int i = 0; i < lumps.Count; i++)
            {
                if (lumps[i] == null) continue;
                float beat = 1 + 0.08f * Mathf.Sin(t * 2.4f + lumpPhase[i]) + 0.04f * Mathf.Sin(t * 5.1f + lumpPhase[i] * 2);
                lumps[i].localScale = lumpSizes[i] * (g * beat);
            }
            foreach (Tentacle te in tentacles)
            {
                if (te.Joints[0] == null) continue;
                te.Joints[0].localScale = Vector3.one * Mathf.Max(0.001f, g);
                for (int i = 1; i < te.Joints.Length; i++)
                {
                    float w = t * te.Speed + te.Phase + i * 0.6f;
                    te.Joints[i].localRotation = Quaternion.Euler(Mathf.Sin(w) * te.Swing, 0, Mathf.Cos(w * 0.8f) * te.Swing);
                }
            }
            if (material != null && material.HasProperty(EmissiveId))
                material.SetColor(EmissiveId, new Color(0.35f, 0.03f, 0.04f, 1) * (0.5f + 0.5f * Mathf.Sin(t * 2.4f)));
        }

        static void Prepare()
        {
            if (material == null)
            {
                Shader sh = Shader.Find("KSP/Emissive/Bumped Specular") ?? Shader.Find("KSP/Bumped Specular") ?? Shader.Find("KSP/Diffuse");
                material = new Material(sh) { name = "FFW Living Flesh" };
                Texture2D tex = GameDatabase.Instance.GetTexture("FarFutureWeaponry/Parts/LivingFleshMissile/LivingFlesh", false);
                Texture2D nrm = GameDatabase.Instance.GetTexture("FarFutureWeaponry/Parts/LivingFleshMissile/LivingFlesh_NRM", true);
                if (tex != null) material.mainTexture = tex; else material.color = new Color(0.55f, 0.08f, 0.1f);
                if (nrm != null && material.HasProperty("_BumpMap")) material.SetTexture("_BumpMap", nrm);
                if (material.HasProperty("_Shininess")) material.SetFloat("_Shininess", 0.6f);
                if (material.HasProperty("_SpecColor")) material.SetColor("_SpecColor", new Color(0.6f, 0.4f, 0.4f));
            }
            if (blobs == null)
            {
                var rng = new System.Random(1234);
                blobs = new Mesh[4];
                for (int i = 0; i < blobs.Length; i++) blobs[i] = BlobMesh(rng);
            }
            if (segment == null) segment = SegmentMesh();
        }

        /// <summary>A lumpy ball (radius about 0.5), squashed flat underneath so it sits on the hull.</summary>
        static Mesh BlobMesh(System.Random rng)
        {
            const int rings = 10, sides = 14;
            var lobes = new Vector4[5];
            for (int i = 0; i < lobes.Length; i++) { Vector3 d = RandomDir(rng); lobes[i] = new Vector4(d.x, d.y, d.z, 0.08f + (float)rng.NextDouble() * 0.15f); }
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float th = Mathf.PI * r / rings;
                for (int s = 0; s <= sides; s++)
                {
                    float ph = 2 * Mathf.PI * s / sides;
                    var d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    float rad = 0.5f;
                    foreach (Vector4 l in lobes) rad += l.w * Mathf.Pow(Mathf.Max(0, Vector3.Dot(d, l)), 3);
                    Vector3 p = d * rad;
                    if (p.y < 0) p.y *= 0.3f;
                    verts.Add(p); uvs.Add(new Vector2(s / (float)sides * 2, r / (float)rings));
                }
            }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    int a = r * (sides + 1) + s, b = a + sides + 1;
                    tris.Add(a); tris.Add(a + 1); tris.Add(b);
                    tris.Add(b); tris.Add(a + 1); tris.Add(b + 1);
                }
            var m = new Mesh { name = "FFW flesh blob" };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        /// <summary>A tentacle segment: a cylinder from y 0 to 1 (diameter 1) with a rounded top joining the next.</summary>
        static Mesh SegmentMesh()
        {
            const int sides = 10, rows = 4;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            for (int r = 0; r <= rows; r++)
            {
                float y = r / (float)rows * 1.15f;
                float rad = r == rows ? 0.3f : 0.5f;
                for (int s = 0; s <= sides; s++)
                {
                    float a = 2 * Mathf.PI * s / sides;
                    verts.Add(new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad));
                    uvs.Add(new Vector2(s / (float)sides, y));
                }
            }
            for (int r = 0; r < rows; r++)
                for (int s = 0; s < sides; s++)
                {
                    int a = r * (sides + 1) + s, b = a + sides + 1;
                    tris.Add(a); tris.Add(b); tris.Add(a + 1);
                    tris.Add(b); tris.Add(b + 1); tris.Add(a + 1);
                }
            var m = new Mesh { name = "FFW flesh segment" };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }
    }
}
