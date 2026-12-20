using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace FarFutureWeaponry
{
    /// <summary>
    /// Power links made by touching ends: a free stack node of a power conduit, a capacitor bank (its ports, ends) or a
    /// beam generator (its sockets) that sits against another power part's free stack node (within
    /// <see cref="Reach"/> m, facing it) is linked to it as if attached. So more than one conduit can run between the same
    /// two parts, which KSP's tree of attachments can't do.
    /// </summary>
    internal static class PowerLinks
    {
        public const float Reach = 0.25f;           // m between the two nodes
        const float Facing = -0.94f;                // they must face each other within about 20 degrees

        public static bool IsPowerPart(Part p) =>
            p != null && (p.FindModuleImplementing<ModuleFFWConduit>() != null || p.FindModuleImplementing<ModuleFFWCapacitor>() != null
                          || p.FindModuleImplementing<ModuleFFWBeamGenerator>() != null);

        public static List<Part> ShipParts(Part p)
        {
            if (HighLogic.LoadedSceneIsEditor) return EditorLogic.fetch != null && EditorLogic.fetch.ship != null ? EditorLogic.fetch.ship.parts : null;
            return p != null && p.vessel != null ? p.vessel.parts : null;
        }

        static object cacheShip;
        static int cacheFrame = -1;
        static readonly List<Part> cache = new List<Part>();

        /// <summary>The ship's power parts (worked out once a frame).</summary>
        static List<Part> PowerParts(Part p)
        {
            List<Part> parts = ShipParts(p);
            if (parts == null) return null;
            if (!ReferenceEquals(parts, cacheShip) || cacheFrame != Time.frameCount)
            {
                cache.Clear();
                foreach (Part q in parts) if (IsPowerPart(q)) cache.Add(q);
                cacheShip = parts; cacheFrame = Time.frameCount;
            }
            return cache;
        }

        /// <summary>The power part whose free stack node touches this free node of p, or null.</summary>
        public static Part Touching(Part p, AttachNode n)
        {
            if (p == null || n == null || n.attachedPart != null || n.nodeType != AttachNode.NodeType.Stack) return null;
            List<Part> parts = PowerParts(p);
            if (parts == null) return null;
            Vector3 at = p.transform.TransformPoint(n.position), dir = p.transform.TransformDirection(n.orientation).normalized;
            foreach (Part q in parts)
            {
                if (q == null || q == p) continue;
                if ((q.transform.position - at).sqrMagnitude > 100) continue;       // (nowhere near: its nodes are within a few m of it)
                foreach (AttachNode m in q.attachNodes)
                {
                    if (m.nodeType != AttachNode.NodeType.Stack || m.attachedPart != null) continue;
                    if ((q.transform.TransformPoint(m.position) - at).sqrMagnitude > Reach * Reach) continue;
                    if (Vector3.Dot(q.transform.TransformDirection(m.orientation).normalized, dir) > Facing) continue;
                    return q;
                }
            }
            return null;
        }

        /// <summary>The parts p is linked to: attached (parent and children) or touching.</summary>
        public static IEnumerable<Part> Neighbours(Part p)
        {
            if (p.parent != null) yield return p.parent;
            foreach (Part c in p.children) yield return c;
            foreach (AttachNode n in p.attachNodes)
            {
                Part t = Touching(p, n);
                if (t != null) yield return t;
            }
        }
    }

    /// <summary>
    /// The colour the superlaser's glowing strips take: the colour of the amplification crystal in it. A generator
    /// claims the parts its beam runs through and the conduits and banks that feed it, for its own crystal's colour;
    /// any other superlaser part takes the colour of the first crystal sitting in a chamber on the ship. With no crystal
    /// in a chamber, they're a pale grey.
    /// </summary>
    internal static class SuperlaserTint
    {
        public static readonly Color Idle = new Color(0.74f, 0.76f, 0.8f, 1);
        static readonly Dictionary<Part, KeyValuePair<Color, float>> claims = new Dictionary<Part, KeyValuePair<Color, float>>();
        static object cacheShip;
        static int cacheFrame = -1;
        static Color cacheColour;

        public static void Claim(Part p, Color c) { if (p != null) claims[p] = new KeyValuePair<Color, float>(c, Time.time + 1.5f); }

        public static Color Of(Part p)
        {
            if (p == null) return Idle;
            if (claims.TryGetValue(p, out var k))
            {
                if (k.Value >= Time.time) return k.Key;
                claims.Remove(p);
            }
            return ShipColour(p);
        }

        static Color ShipColour(Part p)
        {
            List<Part> parts = PowerLinks.ShipParts(p);
            if (parts == null) return Idle;
            if (ReferenceEquals(parts, cacheShip) && cacheFrame == Time.frameCount) return cacheColour;
            Color c = Idle;
            foreach (Part q in parts)
            {
                ModuleFFWCrystalChamber ch = q != null ? q.FindModuleImplementing<ModuleFFWCrystalChamber>() : null;
                ModuleFFWCrystal x = ch != null ? ch.Holds : null;
                if (x != null) { c = x.Colour; break; }
            }
            cacheShip = parts; cacheFrame = Time.frameCount; cacheColour = c;
            return c;
        }

        public static void Forget(Part p) => claims.Remove(p);
    }

    /// <summary>
    /// A part glowing with heat from the inside out (the beam shaft): its hull drawn over again, additive, each vertex
    /// coloured by how hot it is there. As the part's temperature climbs past <see cref="startShare"/> of its maximum,
    /// the bore (nearest the beam's axis, <see cref="ModuleFFWBeamPart"/>'s bore) heats first, dull red, and the heat
    /// works outwards through the structure, hottest along the middle and patchy, turning orange, yellow and nearly
    /// white at the bore as it nears melting.
    /// </summary>
    public class ModuleFFWHeatGlow : PartModule
    {
        [KSPField] public float startShare = 0.3f;        // of maxTemp: no glow below this
        [KSPField] public float inward = 1.3f;            // how much cooler the outside stays than the bore
        [KSPField] public float brightness = 1.4f;

        readonly List<Mesh> meshes = new List<Mesh>();
        readonly List<float[]> depth = new List<float[]>();
        readonly List<Color[]> colours = new List<Color[]>();
        readonly List<MeshRenderer> renderers = new List<MeshRenderer>();
        Material mat;
        float shown = -1, next;

        public override void OnStart(StartState state)
        {
            if (!HighLogic.LoadedSceneIsFlight) return;
            ModuleFFWBeamPart bp = part.FindModuleImplementing<ModuleFFWBeamPart>();
            Vector3 c = bp != null ? bp.boreCentre : Vector3.zero, axis = bp != null ? bp.boreAxis.normalized : Vector3.up;
            float half = bp != null ? bp.boreLength * 0.5f : 1;
            mat = Visuals.Additive(Visuals.White, new Color(0.5f, 0.5f, 0.5f, 1));
            var all = new List<KeyValuePair<MeshFilter, Vector3[]>>();
            float rMin = float.MaxValue, rMax = 0;
            foreach (MeshFilter mf in part.FindModelComponents<MeshFilter>())
            {
                MeshRenderer src = mf != null ? mf.GetComponent<MeshRenderer>() : null;
                if (src == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable || mf.name.StartsWith("FFW ") || mf.name.StartsWith("collider")) continue;
                Vector3[] v = mf.sharedMesh.vertices;
                var local = new Vector3[v.Length];
                for (int i = 0; i < v.Length; i++)
                {
                    local[i] = part.transform.InverseTransformPoint(mf.transform.TransformPoint(v[i])) - c;
                    float r = (local[i] - axis * Vector3.Dot(local[i], axis)).magnitude;
                    rMin = Mathf.Min(rMin, r); rMax = Mathf.Max(rMax, r);
                }
                all.Add(new KeyValuePair<MeshFilter, Vector3[]>(mf, local));
            }
            foreach (var kv in all)
            {
                MeshFilter mf = kv.Key; Mesh src = mf.sharedMesh; Vector3[] local = kv.Value;
                Vector3[] v = src.vertices, n = src.normals;
                var d = new float[v.Length];
                for (int i = 0; i < v.Length; i++)
                {
                    float r = (local[i] - axis * Vector3.Dot(local[i], axis)).magnitude;
                    float radial = rMax > rMin ? (r - rMin) / (rMax - rMin) : 0;
                    float along = Mathf.Clamp01(Mathf.Abs(Vector3.Dot(local[i], axis)) / Mathf.Max(half, 0.1f));
                    // (patchy: a smooth noise over the part, so it doesn't heat in perfect rings)
                    Vector3 q = local[i] * 1.7f;
                    float patch = Mathf.PerlinNoise(q.x + q.z * 0.6f + 11, q.y + 3) * 0.6f + Mathf.PerlinNoise(q.y * 2.3f + 5, q.z * 2.3f - q.x) * 0.4f;
                    d[i] = radial * inward + along * along * 0.35f + (patch - 0.5f) * 0.45f;
                    if (n != null && n.Length == v.Length) v[i] += n[i] * 0.004f;      // (just off its surface)
                }
                var m = new Mesh { name = "FFW heat glow" };
                m.vertices = v;
                if (n != null && n.Length == v.Length) m.normals = n;
                var tris = new List<int>();
                for (int s = 0; s < src.subMeshCount; s++) tris.AddRange(src.GetTriangles(s));
                m.SetTriangles(tris, 0);
                var cols = new Color[v.Length];
                m.colors = cols;
                m.RecalculateBounds();
                var go = new GameObject("FFW heat glow");
                go.transform.SetParent(mf.transform, false);
                go.layer = mf.gameObject.layer;
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
                mr.enabled = false;
                meshes.Add(m); depth.Add(d); colours.Add(cols); renderers.Add(mr);
            }
        }

        void Update()
        {
            if (meshes.Count == 0 || Time.time < next) return;
            next = Time.time + 0.1f;
            float level = Mathf.Clamp01(((float)(part.temperature / Math.Max(part.maxTemp, 1)) - startShare) / Mathf.Max(1 - startShare, 0.01f));
            if (Mathf.Abs(level - shown) < 0.004f) return;
            shown = level;
            bool on = level > 0;
            float flicker = 1 + 0.04f * Mathf.Sin(Time.time * 13);
            for (int k = 0; k < meshes.Count; k++)
            {
                renderers[k].enabled = on;
                if (!on) continue;
                float[] d = depth[k]; Color[] cols = colours[k];
                for (int i = 0; i < d.Length; i++) cols[i] = Blackbody(level * 2.1f - d[i]) * (brightness * flicker);
                meshes[k].colors = cols;
            }
        }

        /// <summary>Glowing metal by heat (0: not glowing; 1: nearly white).</summary>
        public static Color Blackbody(float h)
        {
            if (h <= 0) return Color.clear;
            h = Mathf.Min(h, 1.2f);
            Color c;
            if (h < 0.3f) c = Color.Lerp(new Color(0, 0, 0), new Color(0.45f, 0.03f, 0), h / 0.3f);
            else if (h < 0.6f) c = Color.Lerp(new Color(0.45f, 0.03f, 0), new Color(1, 0.3f, 0.03f), (h - 0.3f) / 0.3f);
            else if (h < 0.9f) c = Color.Lerp(new Color(1, 0.3f, 0.03f), new Color(1, 0.72f, 0.28f), (h - 0.6f) / 0.3f);
            else c = Color.Lerp(new Color(1, 0.72f, 0.28f), new Color(1, 0.95f, 0.82f), (h - 0.9f) / 0.3f);
            c.a = 1;
            return c;
        }

        void OnDestroy()
        {
            foreach (Mesh m in meshes) if (m != null) Destroy(m);
            if (mat != null) Destroy(mat);
        }
    }
}

namespace FarFutureWeaponry
{
    /// <summary>
    /// A part's SystemHeat module (ModuleSystemHeat, by reflection: SystemHeat is optional): heat put into its loop, and
    /// the loop's temperature.
    /// </summary>
    internal sealed class SystemHeatLink
    {
        static System.Reflection.MethodInfo addFlux;
        static System.Reflection.FieldInfo loopTemperature, moduleIdField;
        readonly PartModule module;
        readonly string id;

        SystemHeatLink(PartModule m, string fluxId) { module = m; id = fluxId; }

        public static SystemHeatLink Find(Part p, string moduleID)
        {
            foreach (PartModule m in p.Modules)
            {
                Type t = m.GetType();
                if (t.Name != "ModuleSystemHeat") continue;
                if (addFlux == null)
                {
                    addFlux = t.GetMethod("AddFlux", new[] { typeof(string), typeof(float), typeof(float), typeof(bool) });
                    loopTemperature = t.GetField("currentLoopTemperature");
                    moduleIdField = t.GetField("moduleID");
                    if (addFlux == null || loopTemperature == null) { Log.Warn("SystemHeat's ModuleSystemHeat has no AddFlux/currentLoopTemperature: the superlaser uses its own heat."); addFlux = null; return null; }
                }
                if (moduleIdField != null && !string.IsNullOrEmpty(moduleID) && moduleIdField.GetValue(m) as string != moduleID) continue;
                return new SystemHeatLink(m, "ffwSuperlaser" + p.flightID);
            }
            return null;
        }

        public float Temperature => module != null ? (float)loopTemperature.GetValue(module) : 0;

        public void AddFlux(float outletK, float kw, bool nominal)
        {
            if (module == null) return;
            try { addFlux.Invoke(module, new object[] { id, outletK, kw, nominal }); }
            catch (Exception e) { Log.Warn("SystemHeat AddFlux failed: " + (e.InnerException ?? e).Message); }
        }
    }

    /// <summary>
    /// Burns the superlaser leaves on the ground: a dark scorch that stays a few minutes, and over it a glow (white-hot
    /// at first, tinted by the beam, then orange and dull red) that cools over several seconds. A burn close to the last
    /// one just keeps that one hot; moving, the beam leaves a trail. Kept on the body (they move and turn with it).
    /// </summary>
    internal sealed class Scorches : MonoBehaviour
    {
        const int Max = 400;
        const float GlowSeconds = 8, DarkSeconds = 180, FadeSeconds = 40;

        sealed class Burnt { public GameObject Go; public MeshRenderer Dark, Hot; public float Born, Heated, Size; public Color Tint; }

        static Scorches instance;
        static Material darkMat, hotMat;
        static Texture2D tex;
        static Mesh quad;
        readonly List<Burnt> burns = new List<Burnt>();
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        static readonly int TintId = Shader.PropertyToID("_TintColor");

        public static void Burn(Vector3 at, Vector3 normal, float size, Color tint, CelestialBody body)
        {
            if (instance == null)
            {
                instance = new GameObject("FFW superlaser scorches").AddComponent<Scorches>();
                GameEvents.onGameSceneLoadRequested.Add(OnScene);
            }
            instance.Add(at, normal, size, tint, body);
        }

        static void OnScene(GameScenes s) { if (instance != null) instance.Clear(); }

        static Texture2D Tex()
        {
            if (tex != null) return tex;
            // a ragged round burn: dense in the middle, broken up towards its edge
            const int N = 128;
            tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "FFW scorch" };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2 - 1, v = (y + 0.5f) / N * 2 - 1, r = Mathf.Sqrt(u * u + v * v);
                    float ang = Mathf.Atan2(v, u);
                    float edge = 0.78f + 0.12f * Mathf.PerlinNoise(Mathf.Cos(ang) * 2 + 5, Mathf.Sin(ang) * 2 + 9) + 0.06f * Mathf.PerlinNoise(x * 0.15f, y * 0.15f);
                    float a = Mathf.Clamp01((edge - r) / 0.35f);
                    a *= 0.75f + 0.25f * Mathf.PerlinNoise(x * 0.09f + 3, y * 0.09f + 7);
                    px[y * N + x] = new Color(1, 1, 1, a);
                }
            tex.SetPixels(px); tex.Apply(true);
            return tex;
        }

        void Add(Vector3 at, Vector3 normal, float size, Color tint, CelestialBody body)
        {
            // close to a fresh one: keep that one hot (and let it grow a little)
            foreach (Burnt b in burns)
                if (b.Go != null && Time.time - b.Heated < 0.6f && (b.Go.transform.position - at).sqrMagnitude < (size * 0.35f) * (size * 0.35f))
                {
                    b.Heated = Time.time; b.Tint = tint;
                    b.Size = Mathf.Min(b.Size * 1.004f, size * 1.6f);
                    b.Go.transform.localScale = new Vector3(b.Size, b.Size, 1);
                    return;
                }
            if (darkMat == null)
            {
                darkMat = Visuals.AlphaBlended(Tex(), new Color(0.02f, 0.015f, 0.01f, 0.5f));
                hotMat = Visuals.Additive(Tex(), Color.white);
            }
            Burnt n = burns.Count >= Max ? burns[0] : null;
            if (n != null) burns.RemoveAt(0);
            if (n == null || n.Go == null)
            {
                n = new Burnt { Go = new GameObject("FFW scorch") };
                n.Dark = Quad(n.Go, "dark", darkMat, 0.05f);
                n.Hot = Quad(n.Go, "hot", hotMat, 0.1f);
            }
            if (body != null) n.Go.transform.SetParent(body.transform, true);
            n.Go.transform.position = at;
            n.Go.transform.rotation = Quaternion.LookRotation(normal) * Quaternion.AngleAxis(Random.Range(0, 360f), Vector3.forward);
            n.Size = size * Random.Range(0.85f, 1.15f);
            n.Go.transform.localScale = new Vector3(n.Size, n.Size, 1);
            n.Born = n.Heated = Time.time; n.Tint = tint;
            n.Go.SetActive(true);
            burns.Add(n);
        }

        static MeshRenderer Quad(GameObject parent, string name, Material m, float lift)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = new Vector3(0, 0, lift);     // (just off the ground, along its normal)
            if (quad == null) quad = Visuals.Quad();
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            return mr;
        }

        void Update()
        {
            float now = Time.time;
            for (int i = burns.Count - 1; i >= 0; i--)
            {
                Burnt b = burns[i];
                if (b.Go == null) { burns.RemoveAt(i); continue; }
                float age = now - b.Born, cool = now - b.Heated;
                float dark = Mathf.Clamp01((age) / 1.5f) * (1 - Mathf.Clamp01((age - DarkSeconds) / FadeSeconds));
                if (age > DarkSeconds + FadeSeconds) { Destroy(b.Go); burns.RemoveAt(i); continue; }
                block.SetColor(TintId, new Color(0.02f, 0.015f, 0.01f, 0.5f * dark));
                b.Dark.SetPropertyBlock(block);
                float h = 1 - Mathf.Clamp01(cool / GlowSeconds);
                b.Hot.enabled = h > 0;
                if (h > 0)
                {
                    // white-hot (with the beam's tint) -> orange -> dull red -> gone
                    Color c = ModuleFFWHeatGlow.Blackbody(h * 1.1f);
                    if (h > 0.8f) c = Color.Lerp(c, Color.Lerp(Color.white, b.Tint, 0.5f), (h - 0.8f) / 0.2f);
                    c *= 0.5f * h;
                    c.a = 1;
                    block.SetColor(TintId, c);
                    b.Hot.SetPropertyBlock(block);
                }
            }
        }

        void Clear()
        {
            foreach (Burnt b in burns) if (b.Go != null) Destroy(b.Go);
            burns.Clear();
        }

        void OnDestroy() => Clear();
    }
}
