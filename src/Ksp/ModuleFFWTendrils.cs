using System.Collections.Generic;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// Long fleshy tendrils trailing off a model (the Living Flesh Missile): one from every <see cref="transformName"/>,
    /// <see cref="minLength"/>-<see cref="maxLength"/> m long, made of the flesh growths' own pieces (a lump at the root,
    /// tapering segments; <see cref="FleshGrowth"/>'s material and meshes). On the rail and in the editor they hang under
    /// gravity and sway slowly; once the missile is fired they stream back along its flight and writhe, the tips lagging
    /// like a whip. The veins beat a dark red heartbeat, faint until it's fired. Visual only: no colliders, no drag.
    /// </summary>
    public class ModuleFFWTendrils : PartModule
    {
        [KSPField] public string transformName = "tendril";
        [KSPField] public float minLength = 1.5f;       // m
        [KSPField] public float maxLength = 2.5f;
        [KSPField] public float radius = 0.05f;         // m at the root
        [KSPField] public int segments = 10;
        [KSPField] public string color = "200, 25, 30, 255";
        [KSPField] public float idleGlow = 0.25f;

        static readonly int EmissiveId = Shader.PropertyToID("_EmissiveColor");

        sealed class Tendril
        {
            public Transform Root; public Transform[] Joints; public Vector3[] Dirs; public Renderer[] Rs;
            public float Phase, Speed, Swing;
        }
        readonly List<Tendril> tendrils = new List<Tendril>();
        readonly List<GameObject> made = new List<GameObject>();
        MaterialPropertyBlock mpb;
        PartModule missile;
        float firedAt = -1;
        Color glow;

        public override void OnStart(StartState state)
        {
            FleshGrowth.Prepare();
            if (FleshGrowth.material == null || FleshGrowth.segment == null) return;
            Visuals.DropCopies(part, "tendril lump", "tendril joint0");
            mpb = new MaterialPropertyBlock();
            glow = Core.Rgba.Parse(color, new Core.Rgba(0.8f, 0.1f, 0.12f, 1)).ToColor();
            var rng = new System.Random(part.partInfo != null ? part.partInfo.name.GetHashCode() : 7);
            foreach (Transform at in part.FindModelTransforms(transformName)) Grow(at, rng);
            if (tendrils.Count == 0) { Log.Warn($"{part.partInfo?.title}: ModuleFFWTendrils: no transform {transformName}."); return; }
            if (HighLogic.LoadedSceneIsFlight) { Bda.Init(); missile = Bda.FindMissile(part); }
            Vector3 target = Target(false);
            foreach (Tendril te in tendrils) for (int i = 0; i < te.Dirs.Length; i++) te.Dirs[i] = target;
            Pose(0);
        }

        GameObject Piece(string name, Mesh mesh, Transform parent)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = FleshGrowth.material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.layer = part.gameObject.layer;
            return g;
        }

        void Grow(Transform at, System.Random rng)
        {
            float length = Mathf.Lerp(minLength, maxLength, (float)rng.NextDouble());
            float seg = length / Mathf.Max(2, segments);
            var te = new Tendril
            {
                Root = at, Joints = new Transform[segments], Dirs = new Vector3[segments], Rs = new Renderer[segments + 1],
                Phase = (float)rng.NextDouble() * 6.3f, Speed = 0.8f + (float)rng.NextDouble() * 0.6f, Swing = 0.7f + (float)rng.NextDouble() * 0.6f
            };
            // A lump where it grows out of the hull.
            if (FleshGrowth.blobs != null && FleshGrowth.blobs.Length > 0)
            {
                GameObject b = Piece("tendril lump", FleshGrowth.blobs[rng.Next(FleshGrowth.blobs.Length)], at);
                b.transform.localScale = new Vector3(radius * 3.2f, radius * 2, radius * 3.2f);
                te.Rs[segments] = b.GetComponent<Renderer>(); made.Add(b);
            }
            Transform parent = at;
            for (int i = 0; i < segments; i++)
            {
                var j = new GameObject("tendril joint" + i).transform;
                j.SetParent(parent, false);
                j.localPosition = i == 0 ? Vector3.zero : new Vector3(0, seg, 0);
                if (i == 0) made.Add(j.gameObject);
                float taper = Mathf.Lerp(1, 0.28f, i / (float)(segments - 1));
                GameObject m = Piece("tendril segment", FleshGrowth.segment, j);
                m.transform.localScale = new Vector3(radius * 2 * taper, seg, radius * 2 * taper);
                te.Joints[i] = j; te.Rs[i] = m.GetComponent<Renderer>();
                parent = j;
            }
            tendrils.Add(te);
        }

        bool Fired()
        {
            if (firedAt < 0 && missile != null && Bda.MissileFired(missile)) firedAt = Time.time;
            return firedAt >= 0;
        }

        /// <summary>Which way they trail (world): down on the rail and in the editor, back along the flight once fired.</summary>
        Vector3 Target(bool fired)
        {
            Vector3 back = -part.transform.forward;
            if (HighLogic.LoadedSceneIsEditor) return Vector3.down;
            Vessel v = part.vessel;
            if (fired)
            {
                if (v != null && v.srf_velocity.sqrMagnitude > 25 && v.atmDensity > 1e-4)
                    back = Vector3.Slerp(back, -(Vector3)v.srf_velocity.normalized, 0.7f);
                return back;
            }
            if (v == null) return back;
            // On the rail: hanging under what the craft feels (gravity less its acceleration), blown back by the airflow.
            Vector3 g = (Vector3)FlightGlobals.getGeeForceAtPosition(part.transform.position);
            if (!v.packed) g -= (Vector3)v.acceleration;
            Vector3 f = g.sqrMagnitude > 0.01f ? g.normalized : Vector3.zero;
            if (v.dynamicPressurekPa > 0.05 && v.srf_velocity.sqrMagnitude > 1)
                f += -(Vector3)v.srf_velocity.normalized * Mathf.Clamp((float)v.dynamicPressurekPa / 2f, 0, 4);
            return f.sqrMagnitude > 1e-4f ? f.normalized : back;
        }

        void LateUpdate()
        {
            if (tendrils.Count == 0) return;
            Pose(Time.deltaTime);
        }

        void Pose(float dt)
        {
            bool fired = HighLogic.LoadedSceneIsFlight && Fired();
            float since = fired ? Time.time - firedAt : 0, t = Time.time;
            Vector3 target = Target(fired);
            // Stiffer and wilder once fired (it writhes); slow and limp on the rail.
            float amp = fired ? 0.55f : 0.18f, rate = fired ? 5.5f : 1.3f, follow = fired ? 9 : 3;
            float beat = 0;
            if (fired)
            {
                float w = t * 2 * Mathf.PI * 1.2f;
                beat = Mathf.Pow(Mathf.Max(0, Mathf.Sin(w)), 3) + 0.4f * Mathf.Pow(Mathf.Max(0, Mathf.Sin(w - 0.7f)), 3);
            }
            float k = fired ? Mathf.Lerp(idleGlow, 0.45f + 0.7f * beat, Mathf.Clamp01(since)) : idleGlow;
            Color c = glow * k; c.a = 1;
            mpb.SetColor(EmissiveId, c);
            foreach (Tendril te in tendrils)
            {
                if (te.Root == null) continue;
                Vector3 side = Vector3.Cross(target, te.Root.up); if (side.sqrMagnitude < 1e-4f) side = Vector3.Cross(target, Vector3.right);
                side.Normalize();
                Vector3 side2 = Vector3.Cross(target, side);
                Vector3 prev = target;
                int n = te.Joints.Length;
                for (int i = 0; i < n; i++)
                {
                    float share = i / (float)(n - 1);
                    // A wave running down it, wider towards the tip.
                    float ph = t * rate * te.Speed - i * 0.75f + te.Phase;
                    Vector3 wave = (side * Mathf.Sin(ph) + side2 * 0.6f * Mathf.Cos(ph * 0.83f + 1.1f)) * amp * te.Swing * (0.3f + share);
                    Vector3 want = (target + wave).normalized;
                    if (i > 0) want = Vector3.Slerp(prev, want, 0.55f);          // (no sharp kinks)
                    // The tips lag behind the root.
                    float lag = dt > 0 ? 1 - Mathf.Exp(-follow * (1 - 0.6f * share) * dt) : 1;
                    te.Dirs[i] = Vector3.Slerp(te.Dirs[i], want, lag).normalized;
                    te.Joints[i].rotation = Quaternion.FromToRotation(Vector3.up, te.Dirs[i]);
                    prev = te.Dirs[i];
                }
                foreach (Renderer r in te.Rs) if (r != null) r.SetPropertyBlock(mpb);
            }
        }

        void OnDestroy()
        {
            foreach (GameObject g in made) if (g != null) Destroy(g);
        }
    }
}
