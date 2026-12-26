using System.Collections.Generic;
using FarFutureWeaponry.Core;
using UnityEngine;
using Random = UnityEngine.Random;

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
            minValue = 0, maxValue = 1, stepCount = 21, displayFormat = "P0")]
        // (KSP rounds a float setting through displayFormat on every change: its default "N0" left only 0 or 1. "P0" keeps
        // whole percents and shows "25 %"; asPercentage would multiply by 100 again.)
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
        const float MaxDragArea = 0.12f;        // m² of drag (Cd × A) a part at most: about 3 kN at 25 kPa

        internal sealed class Growth
        {
            public uint Id; public int Seed; public double Born; public float Strength;
            public bool Applied; public string Leak = "";
            // The slime's front: the hit (UT; -1 for growths saved before 0.25.0, which get the settled film), where it
            // was in this part's frame, and how fast the front spreads (m/s).
            public double Hit = -1; public Vector3 From; public float Speed;
            public Part P; public FleshGrowth Visual;
            public PartOverlay Slime; public Part SlimeOn; public float SlimeReach; public bool SlimeDone;
        }

        public static FleshScenario Instance { get; private set; }

        readonly Dictionary<uint, Growth> growths = new Dictionary<uint, Growth>();
        readonly HashSet<string> possessed = new HashSet<string>();
        readonly List<Growth> active = new List<Growth>();
        readonly Dictionary<Vessel, FleshPilot> pilots = new Dictionary<Vessel, FleshPilot>();
        float nextScan;

        public static bool Possessed(string kerbal) => Instance != null && kerbal != null && Instance.possessed.Contains(kerbal);

        public override void OnAwake() { Instance = this; if (HighLogic.LoadedSceneIsFlight) FleshEyes.Patch(); }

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
                if (!double.TryParse(g.GetValue("hit"), out x.Hit)) x.Hit = -1;
                if (g.HasValue("from")) x.From = ConfigNode.ParseVector3(g.GetValue("from"));
                float.TryParse(g.GetValue("speed"), out x.Speed);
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
                if (x.Hit >= 0) { g.AddValue("hit", x.Hit.ToString("R")); g.AddValue("from", ConfigNode.WriteVector(x.From)); g.AddValue("speed", x.Speed.ToString("R")); }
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
                    Strength = Mathf.Lerp(1, 0.5f, k),
                    Hit = now, From = p.transform.InverseTransformPoint(at), Speed = far / SpreadSeconds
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
                // Drag: the growths' drag area against the air (kPa × m² = kN, KSP's force unit), at most MaxDragArea a part.
                if (g.Visual != null && p.Rigidbody != null && p.vessel.dynamicPressurekPa > 0)
                {
                    Vector3 vel = p.vessel.srf_velocity;
                    if (vel.sqrMagnitude > 1)
                        p.Rigidbody.AddForce(-vel.normalized * (float)(p.vessel.dynamicPressurekPa * Mathf.Min(MaxDragArea, 0.3f * g.Visual.Area) * grown), ForceMode.Force);
                }
                if (g.Leak.Length > 0)
                {
                    PartResource r = p.Resources.Get(g.Leak);
                    if (r != null && r.amount > 0) r.amount = System.Math.Max(0, r.amount - r.maxAmount * 0.01 * dt);
                }
            }
            foreach (var kv in pilots) kv.Value.Hold();
        }

        // ---- The slime ----

        const int SlimesPerFrame = 20;
        static readonly int FrontId = Shader.PropertyToID("_Front"), SlimeId = Shader.PropertyToID("_Slime");
        const float EdgeBand = 0.9f, FingerDepth = 1.2f, VeinLead = 0.8f;

        /// <summary>
        /// The slime film over each infected part (with the plugin's shaders): its front spreads from the hit at the speed
        /// that brings it to each part as that part's flesh is born, then a faint film stays. Overlays are built a few
        /// dozen a frame; the front is moved on every frame until it has passed the whole part.
        /// </summary>
        void LateUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || active.Count == 0) return;
            if (FfwShaders.Slime == null) return;
            double now = Planetarium.GetUniversalTime();
            int built = 0;
            foreach (Growth g in active)
            {
                Part p = g.P;
                if (p == null || p.vessel == null) continue;
                if (g.Slime == null || g.SlimeOn != p || g.Slime.Destroyed)
                {
                    if (built++ >= SlimesPerFrame) continue;
                    g.Slime = new PartOverlay(p, FfwShaders.Slime, "FFW slime");
                    g.SlimeOn = p; g.SlimeDone = false;
                    g.SlimeReach = Vector3.Distance(p.transform.position, p.transform.TransformPoint(g.From)) + PartRadius(p) + FingerDepth + VeinLead + 1;
                    g.Slime.Block.SetVector(SlimeId, new Vector4((g.Seed % 997) * 0.37f, EdgeBand, FingerDepth, VeinLead));
                }
                if (g.SlimeDone) continue;
                float r = g.Hit < 0 ? float.MaxValue : (float)(now - g.Hit) * g.Speed;
                Vector3 from = p.transform.TransformPoint(g.From);
                if (r > g.SlimeReach) { r = 1e6f; g.SlimeDone = true; }       // (settled: nothing more to move)
                g.Slime.Block.SetVector(FrontId, new Vector4(from.x, from.y, from.z, Mathf.Max(0, r)));
                g.Slime.Apply();
            }
        }

        static float PartRadius(Part p)
        {
            Bounds b = new Bounds(p.transform.position, Vector3.zero); bool any = false;
            foreach (Collider c in p.FindModelComponents<Collider>())   // (its own: not the parts attached below it)
            {
                if (c == null || !c.enabled || c.isTrigger || Visuals.OnCamera(c)) continue;
                if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
            }
            return any ? Vector3.Distance(p.transform.position, b.center) + b.extents.magnitude : 1;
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
                if (possessed.Count == 0) continue;
                Looks(v);
                if (!v.isEVA && PossessedPilot(v) && !TakeOver(v)) flown.Add(v);
            }
            if (possessed.Count > 0) FleshEyes.Check();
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

        /// <summary>Possessed Kerbals aboard look it (their IVA model, which their portrait films, or their EVA model).</summary>
        void Looks(Vessel v)
        {
            if (v.isEVA)
            {
                ProtoCrewMember c = v.GetVesselCrew().Count > 0 ? v.GetVesselCrew()[0] : null;
                if (c != null && possessed.Contains(c.name) && v.rootPart != null) FleshKerbal.Mark(v.rootPart.gameObject, c.name, null);
                return;
            }
            foreach (ProtoCrewMember c in v.GetVesselCrew())
                if (c != null && c.KerbalRef != null && possessed.Contains(c.name)) FleshKerbal.Mark(c.KerbalRef.gameObject, c.name, c.KerbalRef);
        }

        /// <summary>
        /// The possessed Kerbal is flying it: if a probe core aboard can take control (or else a command part crewed by
        /// Kerbals who aren't possessed), it's made the control point, and the flesh doesn't get the controls. Done on
        /// every scan, so switching control back to the possessed Kerbal's part doesn't stick.
        /// </summary>
        bool TakeOver(Vessel v)
        {
            Part best = null; int bestRank = 0;
            foreach (Part p in v.parts)
            {
                if (p == null) continue;
                ModuleCommand cmd = p.FindModuleImplementing<ModuleCommand>();
                if (cmd == null) continue;
                bool tainted = false;
                if (p.protoModuleCrew != null) foreach (ProtoCrewMember c in p.protoModuleCrew) if (c != null && possessed.Contains(c.name)) tainted = true;
                if (tainted) continue;
                var st = cmd.ModuleState;
                int rank = 0;
                if (cmd.minimumCrew == 0)
                    rank = st == ModuleCommand.ModuleControlState.Nominal ? 4 : st == ModuleCommand.ModuleControlState.PartialProbe ? 3 : 0;
                else
                    rank = st == ModuleCommand.ModuleControlState.Nominal ? 2 : st == ModuleCommand.ModuleControlState.PartialManned ? 1 : 0;
                if (rank > bestRank) { bestRank = rank; best = p; }
            }
            if (best == null) return false;
            v.SetReferenceTransform(best);
            if (!handedOver.Contains(v))
            {
                handedOver.Add(v);
                if (v == FlightGlobals.ActiveVessel)
                    ScreenMessages.PostScreenMessage($"<color=#ff5040>The pilot has been taken over by the Living Flesh.</color> {best.partInfo?.title ?? "Another part"} has taken control.", 6, ScreenMessageStyle.UPPER_CENTER);
                Log.Info($"{v.vesselName}: control handed to {best.partInfo?.title} (its pilot is possessed).");
            }
            return true;
        }

        readonly HashSet<Vessel> handedOver = new HashSet<Vessel>();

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
                if (rng.NextDouble() < 0.3) e.thrustPercentage = (float)(rng.NextDouble() * 25);
            foreach (ModuleControlSurface s in p.FindModulesImplementing<ModuleControlSurface>())
                if (rng.NextDouble() < 0.3) { s.ignorePitch = s.ignoreYaw = s.ignoreRoll = true; }
            if (rng.NextDouble() < 0.25)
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
    /// The flesh on one part, placed from the growth's seed (the same each time it's loaded): lumps, clusters of
    /// smaller lumps, cords lying along the hull, tentacles and now and then an eye. Each lump throbs to its own beat;
    /// tentacles sway, and trail in the airflow and against the craft's acceleration (hanging down under gravity at
    /// rest). Eyes blink every few seconds and follow the camera.
    /// <para>The part at the middle of the craft also grows a few giant tendrils, as long as the craft is big (1.5 x its
    /// radius): they reach out segment by segment as they grow, then writhe (two waves running down them), search slowly
    /// about, coil and uncoil their tips, lash now and then (a fast kink whipping out to the tip), swallow (a bulge
    /// with a brighter glow creeping out along them) and stream in the airflow.</para>
    /// </summary>
    internal sealed class FleshGrowth : MonoBehaviour
    {
        internal static Material material;         // (shared with ModuleFFWTendrils, as are blobs, segment and Prepare)
        internal static Material eyeMaterial;
        internal static Mesh[] blobs;
        internal static Mesh segment;
        internal static Mesh eyeball, lid, knuckle;
        static readonly int EmissiveId = Shader.PropertyToID("_EmissiveColor");
        static readonly Color Glow = new Color(0.4f, 0.03f, 0.05f, 1);

        public float Grown;
        public float Area;          // frontal area at full growth, m²

        sealed class Lump { public Transform T; public Renderer R; public Vector3 Size; public float Phase, Rate, Depth; }
        sealed class Tentacle
        {
            public Transform[] Joints; public Renderer[] Rs; public Quaternion[] Curl;
            public float Phase, Speed, Swing, Rate, Flop, Bend;
        }
        sealed class Eye
        {
            public Transform Socket, Ball, Upper, Lower; public float NextBlink, BlinkStart = -10, Open = 55;
        }
        sealed class Giant
        {
            public Transform[] Joints, Segs, Knuckles; public Renderer[] Rs, KRs; public float[] Len; public float Radius;
            public Quaternion Root; public float Phase, Speed, Swing, Coil, NextLash, LashStart = -100, LashSign = 1, Swallow;
        }
        readonly List<Giant> giants = new List<Giant>();
        readonly List<Lump> lumps = new List<Lump>();
        readonly List<Tentacle> tentacles = new List<Tentacle>();
        readonly List<Eye> eyes = new List<Eye>();
        MaterialPropertyBlock mpb;
        Transform root;
        Part part;

        public static FleshGrowth Make(Part p, int seed, float strength)
        {
            if (p == null) return null;
            Prepare();
            var rng = new System.Random(seed);
            var cols = new List<Collider>();
            foreach (Collider c in p.FindModelComponents<Collider>()) if (c != null && c.enabled && !c.isTrigger && !Visuals.OnCamera(c)) cols.Add(c);   // (its own: not the parts attached below it)
            Bounds bounds = new Bounds(p.transform.position, Vector3.one * 0.5f); bool any = false;
            foreach (Collider c in cols) { if (!any) { bounds = c.bounds; any = true; } else bounds.Encapsulate(c.bounds); }
            float radius = Mathf.Max(0.25f, bounds.extents.magnitude);
            float size = Mathf.Clamp(radius * 0.3f, 0.12f, 1.2f) * strength;

            var go = new GameObject("FFW Living Flesh");
            go.transform.SetParent(p.transform, false);
            var f = go.AddComponent<FleshGrowth>();
            f.root = go.transform; f.part = p; f.mpb = new MaterialPropertyBlock();
            Vector3 centreLocal = p.transform.InverseTransformPoint(bounds.center);

            int count = p.vessel != null ? Mathf.Max(1, p.vessel.parts.Count) : 1;
            bool eye = rng.NextDouble() < Mathf.Clamp(5.5f / count, 0.09f, 0.6f);
            int n = 2 + rng.Next(5);
            for (int i = 0; i < n + (eye ? 1 : 0); i++)
            {
                Vector3 dir = p.transform.TransformDirection(RandomDir(rng));
                Vector3 centre = p.transform.TransformPoint(centreLocal);
                Vector3 point = centre + dir * radius * 0.5f, normal = dir;
                var ray = new Ray(centre + dir * (radius * 2 + 1), -dir);
                float best = float.MaxValue;
                foreach (Collider c in cols)
                    if (c.Raycast(ray, out RaycastHit hit, radius * 2 + 1) && hit.distance < best) { best = hit.distance; point = hit.point; normal = hit.normal; }
                Vector3 lp = go.transform.InverseTransformPoint(point);
                Quaternion lr = Quaternion.Inverse(go.transform.rotation) * Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0, (float)rng.NextDouble() * 360, 0);
                if (i == n) { f.AddEye(rng, lp, lr, size); continue; }
                double kind = rng.NextDouble();
                if (kind < 0.3) f.AddBlob(rng, lp, lr, size);
                else if (kind < 0.45) f.AddCluster(rng, lp, lr, size);
                else if (kind < 0.6) f.AddCord(rng, lp, lr, size);
                else f.AddTentacle(rng, lp, lr, size);
            }
            if (Central(p, out float shipRadius))
            {
                // (their own numbers, so the rest of the growth stays where it was)
                var grng = new System.Random(seed ^ 0x5bd1e995);
                int k = 3 + grng.Next(2);
                var dirs = new List<Vector3>();
                for (int i = 0, tries = 0; i < k && tries < 40; tries++)
                {
                    Vector3 local = RandomDir(grng);
                    bool near = false;
                    foreach (Vector3 d in dirs) if (Vector3.Dot(d, local) > 0.4f) near = true;
                    if (near && tries < 30) continue;
                    dirs.Add(local); i++;
                    Vector3 dir = p.transform.TransformDirection(local);
                    Vector3 centre = p.transform.TransformPoint(centreLocal);
                    Vector3 point = centre + dir * radius * 0.5f, normal = dir;
                    var ray = new Ray(centre + dir * (radius * 2 + 1), -dir);
                    float best = float.MaxValue;
                    foreach (Collider c in cols)
                        if (c.Raycast(ray, out RaycastHit hit, radius * 2 + 1) && hit.distance < best) { best = hit.distance; point = hit.point; normal = hit.normal; }
                    Vector3 lp = go.transform.InverseTransformPoint(point);
                    Quaternion lr = Quaternion.Inverse(go.transform.rotation) * Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(normal, dir, 0.5f)) * Quaternion.Euler(0, Range(grng, 0, 360), 0);
                    f.AddGiant(grng, lp, lr, Mathf.Clamp(shipRadius * 1.5f, 3, 60));
                }
            }
            f.Grown = 0;
            f.Update();
            return f;
        }

        static Vessel centralOf; static int centralFrame = -1; static Part central; static float centralRadius;

        /// <summary>Whether <paramref name="p"/> is the part nearest the middle of its craft (the mean of its parts'
        /// positions), and the craft's radius about there.</summary>
        static bool Central(Part p, out float shipRadius)
        {
            shipRadius = 0;
            Vessel v = p.vessel;
            if (v == null || v.parts.Count == 0) return false;
            if (v != centralOf || Time.frameCount != centralFrame)
            {
                centralOf = v; centralFrame = Time.frameCount; central = null; centralRadius = 0;
                Vector3 mid = Vector3.zero; int n = 0;
                foreach (Part q in v.parts) if (q != null) { mid += q.transform.position; n++; }
                if (n == 0) return false;
                mid /= n;
                float best = float.MaxValue;
                foreach (Part q in v.parts)
                {
                    if (q == null) continue;
                    float d = (q.transform.position - mid).sqrMagnitude;
                    if (d < best) { best = d; central = q; }
                    centralRadius = Mathf.Max(centralRadius, Mathf.Sqrt(d) + 1);
                }
            }
            shipRadius = centralRadius;
            return central == p;
        }

        static Vector3 RandomDir(System.Random rng)
        {
            double z = rng.NextDouble() * 2 - 1, a = rng.NextDouble() * System.Math.PI * 2, r = System.Math.Sqrt(1 - z * z);
            return new Vector3((float)(r * System.Math.Cos(a)), (float)(r * System.Math.Sin(a)), (float)z);
        }

        static float Range(System.Random rng, float lo, float hi) => lo + (float)rng.NextDouble() * (hi - lo);

        GameObject Piece(string name, Mesh mesh, Transform parent, Material mat = null)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat ?? material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.layer = 0;
            return g;
        }

        void Lumped(GameObject g, Vector3 scale, System.Random rng)
        {
            lumps.Add(new Lump { T = g.transform, R = g.GetComponent<Renderer>(), Size = scale, Phase = Range(rng, 0, 6.3f), Rate = Range(rng, 1.4f, 4.2f), Depth = Range(rng, 0.04f, 0.13f) });
        }

        /// <summary>A lump: any of the shapes, squashed and stretched its own way.</summary>
        void AddBlob(System.Random rng, Vector3 at, Quaternion rot, float size)
        {
            GameObject g = Piece("blob", blobs[rng.Next(blobs.Length)], root);
            g.transform.localPosition = at; g.transform.localRotation = rot;
            float s = size * Range(rng, 0.6f, 1.4f);
            var scale = new Vector3(s * Range(rng, 0.7f, 1.6f), s * Range(rng, 0.35f, 1.0f), s * Range(rng, 0.7f, 1.6f));
            Lumped(g, scale, rng);
            Area += Mathf.PI * scale.x * scale.z * 0.25f;
        }

        /// <summary>A bigger lump with smaller ones bubbling round it.</summary>
        void AddCluster(System.Random rng, Vector3 at, Quaternion rot, float size)
        {
            AddBlob(rng, at, rot, size * 1.1f);
            int k = 3 + rng.Next(5);
            for (int i = 0; i < k; i++)
            {
                float a = Range(rng, 0, Mathf.PI * 2), d = size * Range(rng, 0.45f, 0.9f);
                Vector3 off = rot * new Vector3(Mathf.Cos(a) * d, Range(rng, -0.05f, 0.15f) * size, Mathf.Sin(a) * d);
                AddBlob(rng, at + off, rot * Quaternion.Euler(Range(rng, -25, 25), Range(rng, 0, 360), Range(rng, -25, 25)), size * Range(rng, 0.25f, 0.5f));
            }
        }

        /// <summary>A cord: a long thin ridge lying along the hull, like a swollen vein.</summary>
        void AddCord(System.Random rng, Vector3 at, Quaternion rot, float size)
        {
            int k = 2 + rng.Next(3);
            Vector3 p = at; Quaternion r = rot;
            for (int i = 0; i < k; i++)
            {
                GameObject g = Piece("cord", blobs[rng.Next(blobs.Length)], root);
                float len = size * Range(rng, 1.2f, 2.4f), w = size * Range(rng, 0.16f, 0.3f);
                g.transform.localPosition = p; g.transform.localRotation = r;
                Lumped(g, new Vector3(len, w * 0.8f, w), rng);
                p += r * Vector3.right * len * 0.42f;
                r = r * Quaternion.Euler(0, Range(rng, -35, 35), 0);
                Area += len * w * 0.2f;
            }
        }

        void AddTentacle(System.Random rng, Vector3 at, Quaternion rot, float size)
        {
            int n = 5 + rng.Next(8);
            float len = size * Range(rng, 0.18f, 0.45f), r = size * Range(rng, 0.18f, 0.42f);
            var t = new Tentacle
            {
                Joints = new Transform[n], Rs = new Renderer[n], Curl = new Quaternion[n], Phase = Range(rng, 0, 6.3f), Speed = Range(rng, 0.5f, 1.8f),
                Swing = Range(rng, 8, 28), Rate = Range(rng, 1.2f, 3.5f), Flop = Range(rng, 0.6f, 1.2f)
            };
            // a lump at the root
            GameObject b = Piece("base", blobs[rng.Next(blobs.Length)], root);
            b.transform.localPosition = at; b.transform.localRotation = rot;
            Lumped(b, new Vector3(r * Range(rng, 2, 3), r * Range(rng, 1, 1.6f), r * Range(rng, 2, 3)), rng);
            Transform parent = root;
            Vector3 curl = new Vector3(Range(rng, -14, 14), 0, Range(rng, -14, 14));
            for (int i = 0; i < n; i++)
            {
                var j = new GameObject("joint" + i).transform;
                j.SetParent(parent, false);
                if (i == 0) { j.localPosition = at; j.localRotation = rot * Quaternion.Euler(Range(rng, -30, 30), 0, Range(rng, -30, 30)); }
                else j.localPosition = new Vector3(0, len, 0);
                t.Curl[i] = i == 0 ? j.localRotation : Quaternion.Euler(curl * Range(rng, 0.4f, 1.3f));
                GameObject m = Piece("seg", segment, j);
                float taper = Mathf.Lerp(1, 0.2f, i / (float)(n - 1));
                m.transform.localScale = new Vector3(r * taper * 2, len, r * taper * 2);
                t.Joints[i] = j; t.Rs[i] = m.GetComponent<Renderer>();
                parent = j;
                len *= Range(rng, 0.88f, 0.98f);
            }
            tentacles.Add(t);
            Area += r * 2 * size * 1.5f * 0.5f;
        }

        /// <summary>A giant tendril <paramref name="length"/> m long, 24 segments, on a big root lump.</summary>
        void AddGiant(System.Random rng, Vector3 at, Quaternion rot, float length)
        {
            const int n = 24;
            float r = Mathf.Clamp(length * 0.035f, 0.12f, 1.6f);
            var g = new Giant
            {
                Joints = new Transform[n], Segs = new Transform[n], Rs = new Renderer[n], Knuckles = new Transform[n + 1], KRs = new Renderer[n + 1],
                Len = new float[n], Radius = r, Root = rot,
                Phase = Range(rng, 0, 6.3f), Speed = Range(rng, 0.7f, 1.1f), Swing = Range(rng, 5, 8), Coil = Range(rng, 0.25f, 0.45f),
                NextLash = Time.time + Range(rng, 3, 9), Swallow = Range(rng, 0, 1)
            };
            GameObject b = Piece("giant base", blobs[rng.Next(blobs.Length)], root);
            b.transform.localPosition = at; b.transform.localRotation = rot;
            Lumped(b, new Vector3(r * 3.2f, r * 1.8f, r * 3.2f), rng);
            float sum = 0, l = 1;
            for (int i = 0; i < n; i++) { g.Len[i] = l; sum += l; l *= 0.965f; }
            Transform parent = root;
            for (int i = 0; i < n; i++)
            {
                g.Len[i] *= length / sum;
                var j = new GameObject("giant joint" + i).transform;
                j.SetParent(parent, false);
                if (i == 0) { j.localPosition = at; j.localRotation = rot; }
                g.Joints[i] = j;
                g.Segs[i] = Piece("giant seg", segment, j).transform;
                g.Rs[i] = g.Segs[i].GetComponent<Renderer>();
                // A ball at each joint closing the segment before it (no gaps on the outside of a bend, no open end
                // to see into while it grows), and one at the tip.
                if (i > 0) { g.Knuckles[i] = Piece("giant knuckle", knuckle, j).transform; g.KRs[i] = g.Knuckles[i].GetComponent<Renderer>(); }
                parent = j;
            }
            g.Knuckles[n] = Piece("giant tip", knuckle, g.Joints[n - 1]).transform; g.KRs[n] = g.Knuckles[n].GetComponent<Renderer>();
            giants.Add(g);
            Area += r * length * 0.3f;
        }

        void Writhe(Giant gt, float t, float grown, Vector3 flow)
        {
            int n = gt.Joints.Length;
            if (gt.Joints[0] == null) return;
            if (t >= gt.NextLash) { gt.LashStart = t; gt.LashSign = Random.value < 0.5f ? -1 : 1; gt.NextLash = t + Random.Range(4f, 12f); }
            float reach = grown * (n + 1);                                  // how many segments have grown out
            float lash = (t - gt.LashStart) * 18;                           // the kink's place along it, segments
            float swallow = Mathf.Repeat(t * 0.12f + gt.Swallow, 1.3f) * n;  // the bulge's place
            float coil = 0.5f + 0.5f * Mathf.Sin(t * 0.3f + gt.Phase * 2);
            Vector3 dir = flow.sqrMagnitude > 1e-6f ? flow.normalized : Vector3.zero;
            float bend = Mathf.Clamp01(flow.magnitude * 0.8f);
            // the root searches slowly about
            gt.Joints[0].localRotation = gt.Root * Quaternion.Euler((Mathf.PerlinNoise(t * 0.08f, gt.Phase) - 0.5f) * 70, 0, (Mathf.PerlinNoise(gt.Phase, t * 0.08f) - 0.5f) * 70);
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)(n - 1);
                float vis = Mathf.Clamp01(reach - i);
                float prev = i == 0 ? 1 : Mathf.Clamp01(reach - (i - 1));
                if (i > 0)
                {
                    float w1 = t * gt.Speed * 1.7f - i * 0.38f + gt.Phase, w2 = t * gt.Speed * 1.13f - i * 0.29f + gt.Phase * 1.7f;
                    float amp = gt.Swing * (0.35f + 0.9f * u);
                    float curl = coil * gt.Coil * 60 * Mathf.SmoothStep(0, 1, (u - 0.55f) / 0.45f);
                    float d = i - lash;
                    float kink = 28 * gt.LashSign * Mathf.Exp(-d * d / 3) * Mathf.Clamp01(1 - (t - gt.LashStart) / 2.5f);
                    Quaternion rest = Quaternion.Euler(Mathf.Sin(w1) * amp + curl + kink, 0, Mathf.Cos(w2) * amp * 0.8f + kink * 0.3f);
                    if (bend > 0.01f && dir != Vector3.zero)
                    {
                        Transform up = gt.Joints[i].parent;
                        Quaternion toward = Quaternion.FromToRotation(Vector3.up, Quaternion.Inverse(up.rotation) * dir);
                        rest = Quaternion.Slerp(rest, toward, bend * 0.25f);
                    }
                    gt.Joints[i].localRotation = rest;
                    gt.Joints[i].localPosition = new Vector3(0, gt.Len[i - 1] * prev, 0);
                }
                float sw = i - swallow;
                float bulge = Mathf.Exp(-sw * sw / 2);
                float taper = Mathf.Lerp(1, 0.12f, u) * (1 + 0.45f * bulge) * Mathf.Sqrt(vis);
                float width = gt.Radius * taper * 2;
                gt.Segs[i].localScale = new Vector3(width, Mathf.Max(0.001f, gt.Len[i] * vis), width);
                // the ball that closes this segment's far end: the next joint's, or the tip
                Transform k = gt.Knuckles[i + 1];
                if (i == n - 1 && k != null) k.localPosition = new Vector3(0, gt.Len[i] * vis, 0);
                if (k != null) k.localScale = Vector3.one * Mathf.Max(0.001f, width * (i == n - 1 ? 0.9f : 1));
                float glow = 0.3f + 0.35f * Mathf.Max(0, Mathf.Sin(t * 2.2f - i * 0.5f + gt.Phase)) + 1.2f * bulge;
                mpb.SetColor(EmissiveId, Glow * glow);
                if (gt.Rs[i] != null) { gt.Rs[i].enabled = vis > 0.001f; gt.Rs[i].SetPropertyBlock(mpb); }
                Renderer kr = gt.KRs[i + 1];
                if (kr != null) { kr.enabled = vis > 0.001f; kr.SetPropertyBlock(mpb); }
            }
        }

        /// <summary>An eye in a fleshy socket, with two lids.</summary>
        void AddEye(System.Random rng, Vector3 at, Quaternion rot, float size)
        {
            float s = Mathf.Clamp(size * Range(rng, 0.6f, 1.0f), 0.1f, 0.8f);
            GameObject sock = Piece("socket", blobs[rng.Next(blobs.Length)], root);
            sock.transform.localPosition = at; sock.transform.localRotation = rot;
            Lumped(sock, new Vector3(s * 1.8f, s * 0.9f, s * 1.8f), rng);
            var e = new Eye { Open = Range(rng, 45, 65), NextBlink = Time.time + Range(rng, 1, 5) };
            e.Socket = new GameObject("eye").transform;
            e.Socket.SetParent(root, false);
            e.Socket.localPosition = at + rot * Vector3.up * s * 0.32f;
            e.Socket.localRotation = rot * Quaternion.Euler(-90, 0, 0);       // its +z out of the hull
            e.Ball = Piece("ball", eyeball, e.Socket, eyeMaterial).transform;
            e.Ball.localScale = Vector3.one * s;
            e.Upper = Piece("lid", lid, e.Socket).transform;
            e.Lower = Piece("lid", lid, e.Socket).transform;
            e.Upper.localScale = e.Lower.localScale = Vector3.one * s * 1.12f;
            eyes.Add(e);
        }

        void Update()
        {
            if (root == null) return;
            float t = Time.time;
            float g = Mathf.SmoothStep(0, 1, Grown);
            // (grown, and too far off to see it move: left as it is)
            if (settled && Visuals.Camera is Camera eye && (eye.transform.position - part.transform.position).sqrMagnitude > 1500f * 1500) return;
            settled = g >= 1;
            foreach (Lump l in lumps)
            {
                if (l.T == null) continue;
                float w = t * l.Rate + l.Phase;
                float beat = Mathf.Pow(Mathf.Max(0, Mathf.Sin(w)), 3) + 0.4f * Mathf.Pow(Mathf.Max(0, Mathf.Sin(w - 0.7f)), 3);   // lub-dub
                l.T.localScale = l.Size * (g * (1 + l.Depth * beat));
                if (l.R != null) { mpb.SetColor(EmissiveId, Glow * (0.25f + 0.9f * beat)); l.R.SetPropertyBlock(mpb); }
            }
            Vector3 flow = Flow();
            foreach (Tentacle te in tentacles)
            {
                if (te.Joints[0] == null) continue;
                te.Bend = Mathf.Lerp(te.Bend, Mathf.Clamp01(flow.magnitude * te.Flop), Mathf.Clamp01(Time.deltaTime * 3));
                te.Joints[0].localScale = Vector3.one * Mathf.Max(0.001f, g);
                Vector3 dir = flow.sqrMagnitude > 1e-6f ? flow.normalized : Vector3.zero;
                float sway = te.Swing * (1 - 0.7f * te.Bend);
                for (int i = 1; i < te.Joints.Length; i++)
                {
                    float w = t * te.Speed + te.Phase + i * 0.6f;
                    Quaternion rest = te.Curl[i] * Quaternion.Euler(Mathf.Sin(w) * sway, 0, Mathf.Cos(w * 0.8f) * sway);
                    if (te.Bend > 0.01f && dir != Vector3.zero)
                    {
                        // Each joint turns part way towards the flow, in its parent's frame: the tentacle streams out.
                        Transform up = te.Joints[i].parent;
                        Vector3 local = Quaternion.Inverse(up.rotation) * dir;
                        Quaternion toward = Quaternion.FromToRotation(Vector3.up, local);
                        rest = Quaternion.Slerp(rest, toward, te.Bend * 0.45f);
                    }
                    te.Joints[i].localRotation = rest;
                }
                float pulse = 0.3f + 0.5f * Mathf.Max(0, Mathf.Sin(t * te.Rate + te.Phase));
                mpb.SetColor(EmissiveId, Glow * pulse);
                foreach (Renderer r in te.Rs) if (r != null) r.SetPropertyBlock(mpb);
            }
            foreach (Giant gt in giants) Writhe(gt, t, g, flow);
            Camera cam = Visuals.Camera;
            foreach (Eye e in eyes) Look(e, cam, g, t);
        }
        bool settled;

        /// <summary>
        /// Which way the tentacles stream (world, length 0-1ish): downwind in air, and against the craft's felt
        /// acceleration (so at rest on the ground they hang down).
        /// </summary>
        Vector3 Flow()
        {
            Vessel v = part != null ? part.vessel : null;
            if (v == null) return Vector3.zero;
            Vector3 f = Vector3.zero;
            if (v.dynamicPressurekPa > 0.05 && v.srf_velocity.sqrMagnitude > 1)
                f += -(Vector3)v.srf_velocity.normalized * Mathf.Clamp01((float)v.dynamicPressurekPa / 4f);
            Vector3 felt = (Vector3)(v.acceleration - FlightGlobals.getGeeForceAtPosition(v.CoM));
            if (!v.packed) f += -felt / 25f;
            return Vector3.ClampMagnitude(f, 1.2f);
        }

        void Look(Eye e, Camera cam, float grown, float t)
        {
            if (e.Socket == null) return;
            e.Socket.localScale = Vector3.one * Mathf.Max(0.001f, grown);
            if (t >= e.NextBlink) { e.BlinkStart = t; e.NextBlink = t + Random.Range(1.5f, 7f); if (Random.value < 0.2f) e.NextBlink = t + 0.35f; }
            float b = (t - e.BlinkStart) / 0.22f;
            float open = b >= 0 && b < 1 ? Mathf.Abs(b * 2 - 1) : 1;          // shut halfway through
            float a = e.Open * open * Mathf.Clamp01(grown * 1.5f - 0.3f);
            // Each lid is a half-shell; at 90° from the front the two meet (shut), further back the eye shows between them.
            e.Upper.localRotation = Quaternion.Euler(-(90 + a), 0, 0);
            e.Lower.localRotation = Quaternion.Euler(90 + a, 0, 0);
            if (cam == null) return;
            Vector3 to = e.Socket.InverseTransformDirection(cam.transform.position - e.Socket.position);
            if (to.sqrMagnitude < 1e-6f) return;
            Vector3 want = Vector3.RotateTowards(Vector3.forward, to.normalized, 50 * Mathf.Deg2Rad, 0);
            e.Ball.localRotation = Quaternion.Slerp(e.Ball.localRotation, Quaternion.LookRotation(want, Vector3.up), Mathf.Clamp01(Time.deltaTime * 8));
        }

        internal static void Prepare()
        {
            if (material == null)
            {
                Shader sh = Shader.Find("KSP/Emissive/Bumped Specular") ?? Shader.Find("KSP/Bumped Specular") ?? Shader.Find("KSP/Diffuse");
                material = new Material(sh) { name = "FFW Living Flesh" };
                Texture2D tex = GameDatabase.Instance.GetTexture("FarFutureWeaponry/Parts/LivingFleshMissile/LivingFlesh", false);
                Texture2D nrm = GameDatabase.Instance.GetTexture("FarFutureWeaponry/Parts/LivingFleshMissile/LivingFlesh_NRM", true);
                Texture2D glow = GameDatabase.Instance.GetTexture("FarFutureWeaponry/Parts/LivingFleshMissile/LivingFlesh_Emissive", false);
                if (tex != null) material.mainTexture = tex; else material.color = new Color(0.55f, 0.08f, 0.1f);
                if (nrm != null && material.HasProperty("_BumpMap")) material.SetTexture("_BumpMap", nrm);
                if (glow != null && material.HasProperty("_Emissive")) material.SetTexture("_Emissive", glow);
                if (material.HasProperty("_Shininess")) material.SetFloat("_Shininess", 0.6f);
                if (material.HasProperty("_SpecColor")) material.SetColor("_SpecColor", new Color(0.6f, 0.4f, 0.4f));
            }
            if (eyeMaterial == null)
            {
                Shader sh = Shader.Find("KSP/Emissive/Specular") ?? Shader.Find("KSP/Specular") ?? Shader.Find("KSP/Diffuse");
                eyeMaterial = new Material(sh) { name = "FFW Living Flesh eye", mainTexture = EyeTexture() };
                if (eyeMaterial.HasProperty("_Shininess")) eyeMaterial.SetFloat("_Shininess", 0.9f);
                if (eyeMaterial.HasProperty("_SpecColor")) eyeMaterial.SetColor("_SpecColor", new Color(0.9f, 0.9f, 0.9f));
                if (eyeMaterial.HasProperty("_Emissive")) eyeMaterial.SetTexture("_Emissive", eyeMaterial.mainTexture);
                if (eyeMaterial.HasProperty("_EmissiveColor")) eyeMaterial.SetColor("_EmissiveColor", new Color(0.12f, 0.1f, 0.05f));
            }
            if (blobs == null)
            {
                var rng = new System.Random(1234);
                blobs = new Mesh[8];
                for (int i = 0; i < blobs.Length; i++) blobs[i] = BlobMesh(rng);
            }
            if (segment == null) segment = SegmentMesh();
            if (eyeball == null) eyeball = Ball(16, 12, 1, out _);
            if (lid == null) lid = Ball(16, 6, 0.5f, out _);
            if (knuckle == null) knuckle = Ball(12, 8, 1, out _);
        }

        /// <summary>
        /// A lumpy ball (radius about 0.5), squashed flat underneath so it sits on the hull: a random number of lobes
        /// bulging out and ripples over it, so no two look alike.
        /// </summary>
        static Mesh BlobMesh(System.Random rng)
        {
            const int rings = 12, sides = 16;
            var lobes = new Vector4[3 + rng.Next(7)];
            for (int i = 0; i < lobes.Length; i++) { Vector3 d = RandomDir(rng); lobes[i] = new Vector4(d.x, d.y, d.z, Range(rng, 0.06f, 0.34f)); }
            int ripples = rng.Next(4);
            var rip = new Vector4[ripples];
            for (int i = 0; i < ripples; i++) { Vector3 d = RandomDir(rng); rip[i] = new Vector4(d.x, d.y, d.z, Range(rng, 6, 14)); }
            float pinch = Range(rng, 0.2f, 0.45f);
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float th = Mathf.PI * r / rings;
                for (int s = 0; s <= sides; s++)
                {
                    float ph = 2 * Mathf.PI * (s % sides) / sides;
                    var d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    float rad = 0.5f;
                    foreach (Vector4 l in lobes) rad += l.w * Mathf.Pow(Mathf.Max(0, Vector3.Dot(d, l)), 3);
                    foreach (Vector4 q in rip) rad += 0.025f * Mathf.Sin(Vector3.Dot(d, q) * q.w);
                    Vector3 p = d * rad;
                    if (p.y < 0) p.y *= pinch;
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

        /// <summary>
        /// A sphere of diameter 1 about +z (u round it, v from the front pole back), <paramref name="share"/> of the way
        /// back from the front: 1 a whole ball (the eye), 0.5 a front half-shell (an eyelid, turned to cover the eye).
        /// </summary>
        static Mesh Ball(int sides, int rings, float share, out int count)
        {
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float th = Mathf.PI * share * r / rings;
                for (int s = 0; s <= sides; s++)
                {
                    float ph = 2 * Mathf.PI * s / sides;
                    verts.Add(new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Sin(th) * Mathf.Sin(ph), Mathf.Cos(th)) * 0.5f);
                    uvs.Add(new Vector2(s / (float)sides, th / Mathf.PI));
                }
            }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    int a = r * (sides + 1) + s, b = a + sides + 1;
                    tris.Add(a); tris.Add(b); tris.Add(a + 1);
                    tris.Add(b); tris.Add(b + 1); tris.Add(a + 1);
                }
            count = verts.Count;
            var m = new Mesh { name = "FFW flesh ball" };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        /// <summary>The eyeball's texture (v = angle from the front / π): pupil, a yellow slit-streaked iris, bloodshot white.</summary>
        static Texture2D EyeTexture()
        {
            const int W = 128, H = 128;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "FFW eye", wrapMode = TextureWrapMode.Clamp };
            var rng = new System.Random(99);
            var veinAt = new float[12]; for (int i = 0; i < veinAt.Length; i++) veinAt[i] = (float)rng.NextDouble();
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float v = y / (float)(H - 1), u = x / (float)(W - 1);
                    float ang = v * 180;      // degrees from the front
                    Color c;
                    if (ang < 9) c = new Color(0.02f, 0.01f, 0.01f);
                    else if (ang < 30)
                    {
                        float k = (ang - 9) / 21;
                        float streak = 0.8f + 0.2f * Mathf.Sin(u * Mathf.PI * 2 * 23) * Mathf.Sin(u * Mathf.PI * 2 * 7 + 1);
                        c = Color.Lerp(new Color(1, 0.75f, 0.1f), new Color(0.75f, 0.25f, 0.02f), k) * streak;
                        if (ang > 27) c *= 0.4f;
                    }
                    else
                    {
                        c = new Color(0.93f, 0.88f, 0.8f);
                        foreach (float va in veinAt)
                        {
                            float wob = va + 0.015f * Mathf.Sin(v * 40 + va * 20);
                            float d = Mathf.Abs(u - wob); d = Mathf.Min(d, 1 - d);
                            float vein = Mathf.Clamp01(1 - d * 260) * Mathf.Clamp01((ang - 40) / 50);
                            c = Color.Lerp(c, new Color(0.7f, 0.08f, 0.08f), vein * 0.8f);
                        }
                        c = Color.Lerp(c, new Color(0.75f, 0.35f, 0.35f), Mathf.Clamp01((ang - 70) / 60));
                    }
                    c.a = 1;
                    px[y * W + x] = c;
                }
            tex.SetPixels(px); tex.Apply(true);
            return tex;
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
