using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using FarFutureWeaponry.Core;
using MT = FarFutureWeaponry.Core.MissileTube;

namespace FarFutureWeaponry
{
    /// <summary>
    /// The LT-12 Adjustable Missile Tube (1.8.0). Its mesh is built in code (Core.MissileTube) to the bore radius, length,
    /// round or square section, body style and hatch style set in the editor. Any BDArmory missile attached to it is seated
    /// in the bore, nose up the tube, tail on the floor. Firing that missile opens the hatch first (BDArmory's FireMissile
    /// is held until it's open), then the tube pushes the missile out at the eject speed (a cold launch: its engine stays
    /// off), and it ignites the ignition delay after clearing the mouth. The hatch closes again behind it; a blow-out cap
    /// is blown off instead and is gone for good.
    /// </summary>
    public class ModuleFFWMissileTube : PartModule, IPartMassModifier, IPartCostModifier
    {
        static readonly string[] Bodies = { "Plain", "Ribbed", "Armoured", "Canister" };
        static readonly string[] Hatches = { "Hinged lid", "Sliding shutter", "Iris", "Blow-out cap" };

        [KSPField(isPersistant = true, guiActiveEditor = true, guiName = "Bore radius", guiUnits = " m", guiFormat = "0.000"),
         UI_FloatEdit(minValue = 0.1f, maxValue = 5f, incrementLarge = 0.5f, incrementSmall = 0.05f, incrementSlide = 0.005f, sigFigs = 3, unit = " m")]
        public float radius = 0.35f;

        [KSPField(isPersistant = true, guiActiveEditor = true, guiName = "Length", guiUnits = " m", guiFormat = "0.00"),
         UI_FloatEdit(minValue = 0.5f, maxValue = 30f, incrementLarge = 1f, incrementSmall = 0.1f, incrementSlide = 0.01f, sigFigs = 2, unit = " m")]
        public float length = 3f;

        [KSPField(isPersistant = true, guiActiveEditor = true, guiName = "Section"), UI_Toggle(disabledText = "Round", enabledText = "Square")]
        public bool square;

        [KSPField(isPersistant = true, guiActiveEditor = true, guiName = "Body"), UI_ChooseOption(options = new[] { "Plain", "Ribbed", "Armoured", "Canister" })]
        public string body = "Plain";

        [KSPField(isPersistant = true, guiActiveEditor = true, guiName = "Hatch"), UI_ChooseOption(options = new[] { "Hinged lid", "Sliding shutter", "Iris", "Blow-out cap" })]
        public string hatch = "Hinged lid";

        [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "Eject speed", guiUnits = " m/s", guiFormat = "0.0"),
         UI_FloatRange(minValue = 2f, maxValue = 30f, stepIncrement = 0.5f)]
        public float ejectSpeed = 10f;

        [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "Ignition delay", guiUnits = " s", guiFormat = "0.0"),
         UI_FloatRange(minValue = 0f, maxValue = 3f, stepIncrement = 0.1f)]
        public float ignitionDelay = 0.5f;

        [KSPField(guiActiveEditor = true, guiName = "Missile")]
        public string fitText = "none attached";

        [KSPField(isPersistant = true)] public bool hatchOpen;
        [KSPField(isPersistant = true)] public bool capGone;

        TubeModel model;
        string builtKey;
        GameObject root;
        readonly List<(Transform pivot, TubePiece spec)> pieces = new List<(Transform, TubePiece)>();
        readonly List<Collider> colliders = new List<Collider>();
        Material material;
        float openness;          // 0 shut .. 1 open
        bool preview;            // the editor's hatch preview
        PartModule pending, releasing;
        float nextFit;
        readonly Dictionary<Part, Shape> shapes = new Dictionary<Part, Shape>();
        readonly List<Flying> flying = new List<Flying>();

        struct Shape { public Vector3 Tail, Forward; public float Radius, Length; }
        class Flying { public Transform T; public Vector3d Pos; public Vector3 Vel, Spin; public float Born; }

        TubeBody Body => (TubeBody)Math.Max(0, Array.IndexOf(Bodies, body));
        TubeHatch HatchKind => (TubeHatch)Math.Max(0, Array.IndexOf(Hatches, hatch));
        string Key => $"{radius:0.0000}|{length:0.0000}|{square}|{body}|{hatch}";

        public override string GetInfo() =>
            "A launch tube for any BDArmory missile or torpedo: attach the missile to it and it's seated in the bore, nose out. " +
            "Bore radius 0.1-5 m, length 0.5-30 m, round or square, four body styles and four hatches (set in the editor; " +
            "\"Fit tube to missile\" sizes it for you). Firing opens the hatch, pushes the missile out (cold launch, eject speed " +
            "2-30 m/s) and it ignites after the ignition delay.";

        // ------------------------------------------------------------------ set-up

        public override void OnStart(StartState state)
        {
            Transform ph = part.FindModelTransform("placeholder");
            if (ph != null)
            {
                Renderer r = ph.GetComponent<Renderer>();
                if (r != null) material = r.sharedMaterial;
                ph.gameObject.SetActive(false);
            }
            Transform pc = part.FindModelTransform("collider");
            if (pc != null) pc.gameObject.SetActive(false);
            if (material == null) material = new Material(Shader.Find("KSP/Specular"));
            if (HighLogic.LoadedSceneIsFlight) InstallPatches();
            Rebuild();
            openness = (HighLogic.LoadedSceneIsFlight && hatchOpen) ? 1 : 0;
            if (capGone) HideCap();
            Pose();
            UpdateEventNames();
        }

        void Rebuild()
        {
            builtKey = Key;
            model = MT.Build(radius, length, square, Body, HatchKind);
            if (root != null) Destroy(root); else Visuals.DropCopies(part, "Tube");
            DropMeshes();
            pieces.Clear(); colliders.Clear();
            Transform modelRoot = part.transform.Find("model") ?? part.transform;
            root = new GameObject("Tube");       // (not "FFW ...": that's for effects, which the cloak and overlays leave be)
            root.layer = part.gameObject.layer;
            root.transform.SetParent(modelRoot, false);
            MeshObject("body", model.Body, root.transform, Vector3.zero);
            foreach (TubePiece p in model.Hatch)
            {
                var pv = new GameObject("Tube " + p.Name).transform;
                pv.gameObject.layer = root.layer;
                pv.SetParent(root.transform, false);
                Vector3 pivot = V(p.Pivot);
                pv.localPosition = pivot;
                MeshObject(p.Name, p.Mesh, pv, -pivot);
                pieces.Add((pv, p));
            }
            foreach (TubeBox b in model.Colliders)
            {
                var go = new GameObject("Tube collider") { layer = 0 };
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = V(b.Centre);
                go.transform.localRotation = Quaternion.Euler(0, (float)b.Yaw, 0);
                var bc = go.AddComponent<BoxCollider>();
                bc.size = V(b.Size);
                colliders.Add(bc);
            }
            if (colliders.Count > 0) part.collider = colliders[0];
            part.CoMOffset = new Vector3(0, length * 0.45f, 0);
            if (capGone) HideCap();
            IgnoreSeated();
            StartCoroutine(DragCubes());
            if (HighLogic.LoadedSceneIsEditor && EditorLogic.fetch != null && EditorLogic.fetch.ship != null)
                GameEvents.onEditorShipModified.Fire(EditorLogic.fetch.ship);
        }

        void MeshObject(string name, MeshData d, Transform parent, Vector3 offset)
        {
            var go = new GameObject("Tube " + name) { layer = parent.gameObject.layer };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = offset;
            var mesh = new Mesh { name = "Tube " + name };
            meshes.Add(mesh);
            if (d.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            var vs = new List<Vector3>(d.Count); var ns = new List<Vector3>(d.Count); var uv = new List<Vector2>(d.Count);
            for (int i = 0; i < d.Count; i++)
            {
                vs.Add(new Vector3(d.V[3 * i], d.V[3 * i + 1], d.V[3 * i + 2]));
                ns.Add(new Vector3(d.N[3 * i], d.N[3 * i + 1], d.N[3 * i + 2]));
                uv.Add(new Vector2(d.UV[2 * i], d.UV[2 * i + 1]));
            }
            mesh.SetVertices(vs); mesh.SetNormals(ns); mesh.SetUVs(0, uv);
            mesh.SetTriangles(d.T, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        // (its meshes: destroyed with the old model on every rebuild, as the size sliders move; before, they piled up)
        readonly List<Mesh> meshes = new List<Mesh>();
        void DropMeshes() { foreach (Mesh m in meshes) if (m != null) Destroy(m); meshes.Clear(); }

        static Vector3 V(double[] a) => new Vector3((float)a[0], (float)a[1], (float)a[2]);

        IEnumerator DragCubes()
        {
            yield return null;
            try
            {
                if (DragCubeSystem.Instance == null) yield break;
                DragCube dc = DragCubeSystem.Instance.RenderProceduralDragCube(part);
                part.DragCubes.ClearCubes();
                part.DragCubes.Cubes.Add(dc);
                part.DragCubes.ResetCubeWeights();
                part.DragCubes.ForceUpdate(true, true, false);
                part.DragCubes.SetDragWeights();
            }
            catch (Exception e) { Log.Warn("Missile tube: drag cube not updated: " + e.Message); }
        }

        public float GetModuleMass(float defaultMass, ModifierStagingSituation sit) =>
            Mathf.Max(-defaultMass * 0.9f, (float)MT.Mass(radius, length, square, Body) - defaultMass);
        public ModifierChangeWhen GetModuleMassChangeWhen() => ModifierChangeWhen.FIXED;
        public float GetModuleCost(float defaultCost, ModifierStagingSituation sit) => (float)MT.Cost(radius, length, square, Body) - defaultCost;
        public ModifierChangeWhen GetModuleCostChangeWhen() => ModifierChangeWhen.FIXED;

        // ------------------------------------------------------------------ the hatch

        [KSPEvent(guiActive = true, guiActiveEditor = true, guiName = "Open hatch")]
        public void ToggleHatch()
        {
            if (HighLogic.LoadedSceneIsEditor) preview = !preview;
            else if (!(capGone && HatchKind == TubeHatch.Cap)) hatchOpen = !hatchOpen;
            UpdateEventNames();
        }

        [KSPAction("Toggle hatch")]
        public void ToggleHatchAction(KSPActionParam p) => ToggleHatch();

        void UpdateEventNames()
        {
            bool open = HighLogic.LoadedSceneIsEditor ? preview : hatchOpen;
            Events[nameof(ToggleHatch)].guiName = HatchKind == TubeHatch.Cap ? (open ? "Show cap" : "Hide cap") : (open ? "Close hatch" : "Open hatch");
            if (HighLogic.LoadedSceneIsFlight && HatchKind == TubeHatch.Cap)
            {
                Events[nameof(ToggleHatch)].guiName = "Blow cap";
                Events[nameof(ToggleHatch)].guiActive = !capGone;
            }
        }

        bool Open => HighLogic.LoadedSceneIsEditor ? preview : hatchOpen;
        bool FullyOpen => openness >= 0.999f || (HatchKind == TubeHatch.Cap && capGone);

        void Pose()
        {
            float e = Mathf.SmoothStep(0, 1, openness);
            foreach (var (pv, p) in pieces)
            {
                if (pv == null) continue;
                if (p.BlowsOff) { if (HighLogic.LoadedSceneIsEditor) pv.gameObject.SetActive(openness < 0.5f); continue; }
                pv.localRotation = Quaternion.AngleAxis((float)p.Angle * e, V(p.Axis));
                pv.localPosition = V(p.Pivot) + V(p.Slide) * e;
            }
        }

        void HideCap()
        {
            foreach (var (pv, p) in pieces) if (p.BlowsOff && pv != null) pv.gameObject.SetActive(false);
        }

        void BlowCap()
        {
            if (capGone) return;
            capGone = true;
            foreach (var (pv, p) in pieces)
            {
                if (!p.BlowsOff || pv == null || !pv.gameObject.activeSelf) continue;
                var copy = Instantiate(pv.gameObject, pv.position, pv.rotation);
                copy.transform.localScale = pv.lossyScale;
                pv.gameObject.SetActive(false);
                Vector3 up = part.transform.up;
                flying.Add(new Flying
                {
                    T = copy.transform, Pos = Visuals.ToFrame(copy.transform.position), Born = Time.time,
                    Vel = (Vector3)vessel.srf_velocity + up * (8 + 4 * UnityEngine.Random.value) + UnityEngine.Random.insideUnitSphere * 2,
                    Spin = UnityEngine.Random.onUnitSphere * (200 + 300 * UnityEngine.Random.value),
                });
                Visuals.Sparkle(pv.position, 14, new Color(1f, 0.7f, 0.4f), 0.06f + 0.05f * (float)model.Outer, 4);
                Puff(pv.position, 0.6f);
            }
            UpdateEventNames();
        }

        void Puff(Vector3 at, float volume)
        {
            Visuals.Sparkle(at, 18, new Color(0.85f, 0.85f, 0.88f), 0.1f + 0.25f * (float)model.Outer, 2 + (float)model.Outer);
            AudioClip c = GameDatabase.Instance.GetAudioClip("FarFutureWeaponry/Sounds/subExplode");
            if (c != null) AudioSource.PlayClipAtPoint(c, at, volume * GameSettings.SHIP_VOLUME);
        }

        public void Update()
        {
            if (model == null) return;
            if (HighLogic.LoadedSceneIsEditor)
            {
                if (Key != builtKey) { Rebuild(); UpdateEventNames(); }
                SeatAll();
                if (Time.time >= nextFit) { nextFit = Time.time + 0.4f; fitText = FitText(); }
            }
            float target = Open ? 1 : 0;
            if (openness != target)
            {
                if (HighLogic.LoadedSceneIsFlight && target > 0 && HatchKind == TubeHatch.Cap) { BlowCap(); openness = 1; }
                else openness = Mathf.MoveTowards(openness, target, Time.deltaTime / (float)Math.Max(0.05, model.OpenSeconds));
                Pose();
            }
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                Flying f = flying[i];
                if (f.T == null || Time.time - f.Born > 6) { if (f.T != null) Destroy(f.T.gameObject); flying.RemoveAt(i); continue; }
                float dt = Time.deltaTime;
                Vector3 w = Visuals.FromFrame(f.Pos);
                f.Vel += (Vector3)FlightGlobals.getGeeForceAtPosition(w) * dt;
                f.Vel *= 1 - Mathf.Min(0.5f, (float)(vessel != null ? vessel.atmDensity : 0) * 0.3f * dt);
                w += f.Vel * dt;
                f.Pos = Visuals.ToFrame(w);
                f.T.position = w;
                f.T.rotation = Quaternion.AngleAxis(f.Spin.magnitude * dt, f.Spin.normalized) * f.T.rotation;
            }
        }

        public void OnDestroy()
        {
            foreach (Flying f in flying) if (f.T != null) Destroy(f.T.gameObject);
            flying.Clear();
            DropMeshes();
        }

        // ------------------------------------------------------------------ the missile in the bore

        /// <summary>The missile's size about its flight axis (its MissileReferenceTransform's forward), from its meshes.</summary>
        Shape ShapeOf(Part p, PartModule ml)
        {
            if (shapes.TryGetValue(p, out Shape s)) return s;
            Transform refT = MissileRef(ml) ?? p.transform;
            float zmin = float.MaxValue, zmax = float.MinValue;
            var pts = new List<Vector3>();
            foreach (MeshFilter mf in p.FindModelComponents<MeshFilter>())
            {
                if (mf == null || mf.sharedMesh == null || !mf.gameObject.activeInHierarchy) continue;
                Renderer r = mf.GetComponent<Renderer>();
                if (r == null || !r.enabled) continue;
                Vector3[] vs;
                if (mf.sharedMesh.isReadable) vs = mf.sharedMesh.vertices;
                else
                {
                    Bounds b = mf.sharedMesh.bounds; vs = new Vector3[8];
                    for (int i = 0; i < 8; i++) vs[i] = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                }
                foreach (Vector3 v in vs) pts.Add(refT.InverseTransformPoint(mf.transform.TransformPoint(v)));
            }
            if (pts.Count == 0) pts.Add(Vector3.zero);
            float xmin = float.MaxValue, xmax = float.MinValue, ymin = float.MaxValue, ymax = float.MinValue;
            foreach (Vector3 q in pts)
            {
                zmin = Mathf.Min(zmin, q.z); zmax = Mathf.Max(zmax, q.z);
                xmin = Mathf.Min(xmin, q.x); xmax = Mathf.Max(xmax, q.x); ymin = Mathf.Min(ymin, q.y); ymax = Mathf.Max(ymax, q.y);
            }
            float cx = (xmin + xmax) / 2, cy = (ymin + ymax) / 2, rad = 0;
            foreach (Vector3 q in pts) rad = Mathf.Max(rad, Mathf.Sqrt((q.x - cx) * (q.x - cx) + (q.y - cy) * (q.y - cy)));
            s = new Shape
            {
                Tail = p.transform.InverseTransformPoint(refT.TransformPoint(new Vector3(cx, cy, zmin))),
                Forward = p.transform.InverseTransformDirection(refT.forward),
                Radius = rad, Length = zmax - zmin,
            };
            shapes[p] = s;
            return s;
        }

        static FieldInfo refField;
        static Transform MissileRef(PartModule ml)
        {
            if (ml == null) return null;
            if (refField == null || !refField.DeclaringType.IsInstanceOfType(ml))
                refField = ml.GetType().GetField("MissileReferenceTransform", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return refField?.GetValue(ml) as Transform;
        }

        IEnumerable<(Part p, PartModule ml)> Seated()
        {
            foreach (Part c in part.children)
            {
                if (c == null) continue;
                PartModule ml = Bda.FindMissile(c);
                if (ml != null) yield return (c, ml);
            }
        }

        void SeatAll()
        {
            foreach (var (c, ml) in Seated())
            {
                if (EditorLogic.SelectedPart == c) continue;
                Shape s = ShapeOf(c, ml);
                Quaternion q = Quaternion.FromToRotation(c.transform.rotation * s.Forward, part.transform.up) * c.transform.rotation;
                Vector3 floor = part.transform.TransformPoint(0, (float)model.Floor + 0.005f, 0);
                Vector3 pos = floor - q * s.Tail;
                if ((pos - c.transform.position).sqrMagnitude < 1e-8f && Quaternion.Angle(q, c.transform.rotation) < 0.01f) continue;
                c.transform.SetPositionAndRotation(pos, q);
                c.attPos = c.transform.localPosition - c.attPos0;
                c.attRotation = Quaternion.Inverse(c.attRotation0) * c.transform.localRotation;
            }
        }

        string FitText()
        {
            foreach (var (c, ml) in Seated())
            {
                Shape s = ShapeOf(c, ml);
                double room = length - model.Floor;
                if (s.Radius > radius + 1e-3) return $"too wide: needs a {s.Radius + 0.01f:0.00} m bore";
                if (s.Length > room + 1e-3) return $"too long: needs {MT.FitTo(s.Radius, s.Length)[1]:0.00} m";
                return "fits";
            }
            return "none attached";
        }

        [KSPEvent(guiActiveEditor = true, guiName = "Fit tube to missile")]
        public void FitToMissile()
        {
            foreach (var (c, ml) in Seated())
            {
                Shape s = ShapeOf(c, ml);
                double[] f = MT.FitTo(s.Radius, s.Length);
                radius = (float)f[0]; length = (float)f[1];
                foreach (Part sym in part.symmetryCounterparts)
                {
                    var m = sym.FindModuleImplementing<ModuleFFWMissileTube>();
                    if (m != null) { m.radius = radius; m.length = length; }
                }
                return;
            }
            ScreenMessages.PostScreenMessage("Attach a missile to the tube first.", 3);
        }

        void IgnoreSeated()
        {
            if (!HighLogic.LoadedSceneIsFlight) return;
            foreach (var (c, _) in Seated()) IgnoreWith(c);
        }

        void IgnoreWith(Part c)
        {
            foreach (Collider a in c.GetComponentsInChildren<Collider>(true))
                foreach (Collider b in colliders)
                    if (a != null && b != null) Physics.IgnoreCollision(a, b, true);
        }

        // ------------------------------------------------------------------ launching

        /// <summary>BDArmory wants to fire a missile held in this tube: let it go now (hatch open), or open up and hold it.</summary>
        internal bool Release(PartModule ml)
        {
            if (releasing == ml) return true;
            if (FullyOpen)
            {
                Prepare(ml);
                releasing = ml;
                StartCoroutine(Eject(ml));
                return true;
            }
            pending = ml;
            if (!hatchOpen) { hatchOpen = true; UpdateEventNames(); }
            return false;
        }

        public void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || pending == null) return;
            if (pending.part == null || pending.part.parent != part) { pending = null; return; }
            if (!FullyOpen) return;
            PartModule ml = pending;
            pending = null;
            Prepare(ml);
            releasing = ml;
            StartCoroutine(Eject(ml));
            try { ml.GetType().GetMethod("FireMissile", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null)?.Invoke(ml, null); }
            catch (Exception e) { Log.Error("Missile tube: couldn't fire the missile: " + e); releasing = null; }
        }

        /// <summary>A cold launch: no push from BDArmory (the tube does it), and the engine waits until it's clear.</summary>
        void Prepare(PartModule ml)
        {
            float clear = (float)MT.ClearTime(radius, length, ejectSpeed);
            Set(ml, "decoupleForward", true);
            Set(ml, "decoupleSpeed", 0f);
            Set(ml, "rndAngVel", 0f);
            Set(ml, "dropTime", clear + ignitionDelay);
        }

        static void Set(object o, string name, object value)
        {
            FieldInfo f = o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (f != null && f.FieldType == value.GetType()) f.SetValue(o, value);
        }

        IEnumerator Eject(PartModule ml)
        {
            Part mp = ml.part;
            float t0 = Time.time;
            while (mp != null && mp.vessel == vessel && Time.time - t0 < 1) yield return new WaitForFixedUpdate();
            if (mp == null || mp.vessel == vessel) { releasing = null; yield break; }
            IgnoreWith(mp);
            shapes.Remove(mp);
            Puff(part.transform.TransformPoint(0, length, 0), 0.4f);
            float clear = (float)MT.ClearTime(radius, length, ejectSpeed), start = Time.time;
            while (mp != null && mp.Rigidbody != null && Time.time - start < clear)
            {
                Vector3 baseV = part.Rigidbody != null ? part.Rigidbody.velocity : Vector3.zero;
                mp.Rigidbody.velocity = baseV + part.transform.up * ejectSpeed;
                if (part.Rigidbody != null) mp.Rigidbody.angularVelocity = part.Rigidbody.angularVelocity;
                yield return new WaitForFixedUpdate();
            }
            releasing = null;
            yield return new WaitForSeconds(0.6f);
            if (HatchKind != TubeHatch.Cap && pending == null) { hatchOpen = false; UpdateEventNames(); }
        }

        // ------------------------------------------------------------------ the BDArmory patches

        static bool patched;

        static void InstallPatches()
        {
            if (patched) return;
            patched = true;
            Bda.Init();
            const BindingFlags I = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, S = BindingFlags.Static | BindingFlags.NonPublic;
            MethodInfo fire = Bda.FindType("BDArmory.Weapons.Missiles.MissileLauncher")?.GetMethod("FireMissile", I, null, Type.EmptyTypes, null);
            MethodInfo clear = Bda.FindType("BDArmory.Control.MissileFire")?.GetMethod("CheckBombClearance", I);
            if (fire == null || !HarmonyBridge.Patch(fire, typeof(ModuleFFWMissileTube).GetMethod(nameof(FirePrefix), S), null))
                Log.Warn("Missile tube: couldn't patch BDArmory's missile firing: missiles will leave without waiting for the hatch.");
            if (clear == null || !HarmonyBridge.Patch(clear, typeof(ModuleFFWMissileTube).GetMethod(nameof(ClearancePrefix), S), null))
                Log.Warn("Missile tube: couldn't patch BDArmory's clearance check: the weapon manager may refuse to fire from a tube.");
        }

        static ModuleFFWMissileTube Holding(PartModule ml)
        {
            Part p = ml?.part, t = p?.parent;
            if (t == null || t.vessel != p.vessel) return null;
            return t.FindModuleImplementing<ModuleFFWMissileTube>();
        }

        static bool FirePrefix(PartModule __instance)
        {
            try
            {
                ModuleFFWMissileTube tube = Holding(__instance);
                return tube == null || tube.Release(__instance);
            }
            catch (Exception e) { Log.Error("Missile tube: " + e); return true; }
        }

        static bool ClearancePrefix(PartModule ml, ref bool __result)
        {
            try
            {
                if (Holding(ml) == null) return true;
                __result = true;        // the bore is the way out; the tube's own walls aren't in the way
                return false;
            }
            catch { return true; }
        }
    }
}
