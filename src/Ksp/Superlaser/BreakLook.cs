using System;
using System.Collections.Generic;
using System.Threading;
using FarFutureWeaponry.Core;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// What carries the look of a planet across the moment it blows, so that the last picture before and the first one after
    /// are of the same thing:
    /// <list type="bullet">
    /// <item>the edges of Kerbin's pieces, laid out before it breaks (<see cref="Prepare"/>): in the last
    /// <see cref="SplitSeconds"/> s the strike's skin splits open along them;</item>
    /// <item>the strike's skin and big cracks go on on the pieces (<see cref="Carry"/>), in the same places, and cool over
    /// <see cref="CoolSeconds"/> s; the pieces' broken sides cool with them, and their own craters and cracks come through;</item>
    /// <item>the air is blown off as a glowing shell (<see cref="Shell"/>), from where the atmosphere was, with the hole the
    /// beam had made in it.</item>
    /// </list>
    /// </summary>
    internal static class BreakLook
    {
        public const float CoolSeconds = 15, SplitSeconds = 2, ShellSeconds = 5, RockSeconds = 12;

        // ---- The edges of the pieces ----

        const int W = 1024, H = 512;
        static ChunkField edgesFor; static float[] edgeData; static Texture2D edges;
        sealed class Made { public ChunkField For; public float[] Data; }
        static volatile Made made;

        /// <summary>Starts laying them out, in the background (once the pieces' shapes are known).</summary>
        internal static void Prepare(ChunkField first, List<ChunkField> others)
        {
            if (first == null || edgesFor == first || FfwShaders.Strike == null) return;
            edgesFor = first; edgeData = null;
            if (edges != null) { UnityEngine.Object.Destroy(edges); edges = null; }
            var of = new List<ChunkField> { first }; of.AddRange(others);
            ChunkField[] all = of.ToArray();
            new Thread(() =>
            {
                try { made = new Made { For = first, Data = ChunkField.Edges(all, W, H, Math.Max(1, Math.Min(6, Environment.ProcessorCount - 2))) }; }
                catch (Exception e) { Log.Warn($"superlaser: the edges of Kerbin's pieces: {e}"); }
            }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal }.Start();
        }

        /// <summary>They're made: onto the graphics card. True if it did that now.</summary>
        internal static bool Ahead()
        {
            Made m = made;
            if (m == null) return false;
            made = null;
            if (m.For != edgesFor) return false;
            edgeData = m.Data;
            edges = new Texture2D(W, H, TextureFormat.RGBAFloat, false, true) { wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "FFW pieces' edges" };
            var raw = new byte[m.Data.Length * 4]; Buffer.BlockCopy(m.Data, 0, raw, 0, raw.Length);
            edges.LoadRawTextureData(raw); edges.Apply(false, true);
            return true;
        }

        // The body's own frame from its terrain's (the pieces' shapes are in that one).
        static Quaternion FromField(CelestialBody b) => Quaternion.Inverse(b.transform.rotation) * b.pqsController.transform.rotation;

        /// <summary>The strike's skin, each frame till Kerbin blows (<paramref name="left"/> s from now).</summary>
        internal static void Split(CelestialBody b, Material skin, float left)
        {
            if (skin == null || edges == null || b.bodyName != PlanetKill.Home || b.pqsController == null) return;
            skin.SetTexture("_Edges", edges); skin.SetFloat("_HasEdges", 1);
            skin.SetMatrix("_ToField", Matrix4x4.Rotate(Quaternion.Inverse(FromField(b))));
            skin.SetFloat("_Split", Mathf.Clamp01(1 - left / SplitSeconds));
        }

        // How far inside a piece's face a direction (its terrain's frame) is.
        static float Inside(int piece, Vector3 d)
        {
            int i = Mathf.Clamp((int)((Mathf.Atan2(d.z, d.x) / (2 * Mathf.PI) + 0.5f) * W), 0, W - 1);
            int j = Mathf.Clamp((int)((Mathf.Asin(Mathf.Clamp(d.y, -1, 1)) / Mathf.PI + 0.5f) * H), 0, H - 1);
            return edgeData[(j * W + i) * 4 + piece];
        }

        // ---- The strike's look, on the pieces ----

        sealed class Burn { public GameObject Go; public Renderer Over; public MeshRenderer[] Parts; public Material Skin, Molten; public Mesh MoltenMesh; }
        static readonly List<Burn> burns = new List<Burn>();
        static Mesh skinMesh;

        /// <summary>Kerbin has just broken: its skin as it was, shared out to the pieces.</summary>
        internal static void Carry(CelestialBody b, Mesh skin, Material skinMat, Mesh molten, Color32[] moltenCols, Material moltenMat)
        {
            DropBurns();
            if (skin == null || skinMat == null || edges == null || edgeData == null || !skinMat.HasProperty("_Piece") || b.pqsController == null) return;
            Quaternion fromField = FromField(b), toField = Quaternion.Inverse(fromField);
            skinMesh = UnityEngine.Object.Instantiate(skin); skinMesh.name = "FFW burnt skin";
            Vector3[] mv = molten != null ? molten.vertices : new Vector3[0];
            var at = new Vector3[mv.Length]; for (int i = 0; i < mv.Length; i++) at[i] = toField * mv[i].normalized;
            for (int k = 0; k < 3; k++)
            {
                if (!Frame(k, out Transform far, out ChunkField f, out Quaternion turn, out float unit)) continue;
                var u = new double[3]; var v = new double[3]; var c = new double[3]; f.Axes(u, v, c);
                var x = new Burn { Go = new GameObject("FFW burnt skin") { layer = 10 }, Over = far.GetComponent<Renderer>() };
                // (round Kerbin's old centre, a unit its radius, turned as Kerbin's body was)
                x.Go.transform.SetParent(far, false);
                x.Go.transform.localPosition = turn * (new Vector3((float)c[0], (float)c[1], (float)c[2]) * (float)(-f.Shift / f.Radius * unit));
                x.Go.transform.localRotation = turn * toField;
                x.Go.transform.localScale = Vector3.one * unit;
                x.Skin = new Material(skinMat);
                x.Skin.SetVector("_Piece", new Vector4(k == 0 ? 1 : 0, k == 1 ? 1 : 0, k == 2 ? 1 : 0, 1));
                x.Skin.SetTexture("_Edges", edges); x.Skin.SetFloat("_HasEdges", 1); x.Skin.SetMatrix("_ToField", Matrix4x4.Rotate(toField));
                x.Skin.SetFloat("_Split", 1); x.Skin.SetFloat("_Cool", 0);
                var parts = new List<MeshRenderer> { Part(x.Go, "skin", skinMesh, x.Skin) };
                if (mv.Length > 0 && moltenCols != null && moltenCols.Length == mv.Length)
                {
                    var cols = (Color32[])moltenCols.Clone();
                    for (int i = 0; i < cols.Length; i++) if (Inside(k, at[i]) <= 0) cols[i] = default;
                    x.MoltenMesh = UnityEngine.Object.Instantiate(molten); x.MoltenMesh.colors32 = cols;
                    x.Molten = new Material(moltenMat);
                    parts.Add(Part(x.Go, "molten", x.MoltenMesh, x.Molten));
                }
                x.Parts = parts.ToArray();
                burns.Add(x);
            }
            Log.Info($"superlaser: the strike's glow goes on on {burns.Count} pieces");
        }

        static bool Frame(int piece, out Transform far, out ChunkField f, out Quaternion turn, out float unit) =>
            piece == 0 ? KerbinChunk.FarFrame(out far, out f, out turn, out unit) : ChunkBodies.FarFrame(piece - 1, out far, out f, out turn, out unit);

        static MeshRenderer Part(GameObject on, string name, Mesh mesh, Material m)
        {
            var g = new GameObject("FFW " + name) { layer = 10 }; g.transform.SetParent(on.transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return r;
        }

        static float heat; static float spread = 1;

        /// <summary>Before the scaled planets are drawn, <paramref name="t"/> s after Kerbin broke (below 0: it hasn't).</summary>
        internal static void Update(double t)
        {
            float cool = t < 0 ? 1 : Mathf.Clamp01((float)t / CoolSeconds);
            float now = t < 0 ? 0 : (1 - cool) * (1 - cool);
            if (now > 0 || heat > 0) { heat = now; KerbinChunk.Heat(heat); ChunkBodies.Heat(heat); }
            // the rocks come out from behind the pieces
            float out_ = t < 0 ? 1 : Mathf.SmoothStep(0.3f, 1, (float)t / RockSeconds);
            if (out_ < 1 || spread < 1) { spread = out_; KerbinChunk.RocksOut(spread); }
            if (burns.Count == 0) return;
            if (cool >= 1) { DropBurns(); return; }
            foreach (Burn x in burns)
            {
                if (x.Go == null) continue;
                x.Skin.SetFloat("_Cool", cool);
                if (x.Molten != null) x.Molten.SetColor("_TintColor", Color.white * Mathf.Pow(1 - cool, 1.5f));
                // (only while the piece itself is what's drawn, not its terrain close up)
                bool seen = x.Over != null && x.Over.enabled;
                foreach (MeshRenderer r in x.Parts) if (r != null && r.enabled != seen) r.enabled = seen;
            }
        }

        static void DropBurns()
        {
            foreach (Burn x in burns)
            {
                if (x.Go != null) { x.Go.SetActive(false); UnityEngine.Object.Destroy(x.Go); }
                foreach (UnityEngine.Object o in new UnityEngine.Object[] { x.Skin, x.Molten, x.MoltenMesh }) if (o != null) UnityEngine.Object.Destroy(o);
            }
            burns.Clear();
            if (skinMesh != null) { UnityEngine.Object.Destroy(skinMesh); skinMesh = null; }
        }

        internal static void Clear() { DropBurns(); Update(-1); }

        // ---- The air, blown off ----

        // (as each one's looks from space)
        static readonly Dictionary<string, Color> airs = new Dictionary<string, Color>
        {
            { "Kerbin", new Color(0.45f, 0.65f, 1f) }, { "Laythe", new Color(0.48f, 0.68f, 1f) }, { "Eve", new Color(0.62f, 0.45f, 0.86f) },
            { "Duna", new Color(0.95f, 0.62f, 0.42f) }, { "Jool", new Color(0.52f, 0.78f, 0.36f) }
        };

        internal sealed class Shell
        {
            readonly GameObject go; readonly Material mat; readonly Mesh mesh; readonly float deep, hole; readonly Vector3 hit;

            /// <summary>Null if it had no air, or it's long gone.</summary>
            public static Shell Of(string body, double radius, double airDepth, Vector3 hitLocal, double t) =>
                airDepth > 0 && t < ShellSeconds && FfwShaders.AirShell != null ? new Shell(body, (float)(airDepth / radius), hitLocal) : null;

            Shell(string body, float depth, Vector3 hitLocal)
            {
                // (as far up as it's seen)
                deep = Mathf.Clamp(0.6f * depth, 0.03f, 0.12f); hit = hitLocal.normalized;
                hole = AirHoles.RadiusOn(body);
                go = new GameObject("FFW air blown off " + body) { layer = 10 };
                mesh = Ball();
                mat = new Material(FfwShaders.AirShell) { renderQueue = 3055 };
                mat.SetColor("_Air", airs.TryGetValue(body, out Color c) ? c : new Color(0.6f, 0.7f, 1f));
                Part(go, "air", mesh, mat);
            }

            /// <summary>At its body's old middle (scaled space); false once it's gone.</summary>
            public bool Draw(Vector3 centre, Quaternion turn, float radius, Vector3 sun, float t)
            {
                float u = t / ShellSeconds;
                if (u >= 1 || go == null) return false;
                go.transform.position = centre; go.transform.localScale = Vector3.one * radius;
                // the same air spread over more and more room: thinner as it swells
                float inner = 1.002f + 0.5f * u, thick = deep + 0.35f * u;
                mat.SetFloat("_Inner", inner); mat.SetFloat("_Top", inner + thick);
                mat.SetFloat("_Dense", 2.6f * Mathf.Pow(deep / thick, 0.6f) / (inner * inner));
                mat.SetFloat("_Fade", Mathf.Pow(1 - u, 1.4f));
                mat.SetFloat("_Hot", 0.8f * Mathf.SmoothStep(0, 1, t / 0.4f) * Mathf.Exp(-t / 3));
                mat.SetFloat("_Solid", 1 - Mathf.SmoothStep(0, 1, t / 3));
                mat.SetFloat("_Hole", hole > 0 ? hole + 0.35f * u : 0);
                mat.SetFloat("_Life", t);
                mat.SetVector("_Hit", turn * hit); mat.SetVector("_Sun", sun);
                return true;
            }

            public void Kill()
            {
                if (go != null) { go.SetActive(false); UnityEngine.Object.Destroy(go); }
                if (mat != null) UnityEngine.Object.Destroy(mat);
                if (mesh != null) UnityEngine.Object.Destroy(mesh);
            }

            static Mesh Ball()
            {
                const int Around = 64, Up = 32;
                var v = new List<Vector3>(); var tri = new List<int>();
                for (int j = 0; j <= Up; j++)
                    for (int i = 0; i <= Around; i++)
                    {
                        float a = Mathf.PI * j / Up, f = 2 * Mathf.PI * i / Around;
                        v.Add(new Vector3(Mathf.Sin(a) * Mathf.Cos(f), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(f)));
                        if (i == 0 || j == 0) continue;
                        int q = j * (Around + 1) + i, p = q - Around - 1;
                        tri.AddRange(new[] { p - 1, p, q, p - 1, q, q - 1 });
                    }
                // (facing outwards: Unity's front is the way Cross(b - a, c - a) points)
                for (int i = 0; i < tri.Count; i += 3)
                {
                    Vector3 a = v[tri[i]], b = v[tri[i + 1]], c = v[tri[i + 2]];
                    if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) < 0) { int s = tri[i + 1]; tri[i + 1] = tri[i + 2]; tri[i + 2] = s; }
                }
                var m = new Mesh { name = "FFW air shell" };
                m.SetVertices(v); m.SetTriangles(tri, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 5);
                return m;
            }
        }
    }
}
