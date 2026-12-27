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
    /// <item>the edges of the planet's pieces, laid out before it breaks (<see cref="Prepare"/>): in the last
    /// <see cref="SplitSeconds"/> s the strike's skin splits open along them;</item>
    /// <item>the strike's skin and big cracks go on on the pieces (<see cref="Carry"/>), in the same places, and cool over
    /// <see cref="CoolSeconds"/> s; the pieces' broken sides cool with them, and their own craters and cracks come through;</item>
    /// <item>the light in the gaps goes on between the pieces (<see cref="Core"/>), then sinks and dims.</item>
    /// </list>
    /// </summary>
    internal static class BreakLook
    {
        public const float CoolSeconds = 60, RockSeconds = 12;
        public const float SplitSeconds = 0.3f;     // (real seconds: a superlaser's physics can run the game at a third of its speed)

        // ---- The edges of the pieces ----

        const int W = 1024, H = 512;
        static string edgesOf; static ChunkField edgesFor; static float[] edgeData; static Texture2D edges;
        sealed class Made { public ChunkField For; public float[] Data; }
        static volatile Made made;

        /// <summary>Starts laying them out, in the background (once the pieces' shapes are known).</summary>
        internal static void Prepare(string planet, List<ChunkField> of)
        {
            ChunkField first = of.Count > 0 ? of[0] : null;
            if (first == null || edgesFor == first || FfwShaders.Strike == null) return;
            edgesFor = first; edgesOf = planet; edgeData = null;
            if (edges != null) { UnityEngine.Object.Destroy(edges); edges = null; }
            ChunkField[] all = of.ToArray();
            new Thread(() =>
            {
                try { made = new Made { For = first, Data = ChunkField.Edges(all, W, H, Math.Max(1, Math.Min(6, Environment.ProcessorCount - 2))) }; }
                catch (Exception e) { Log.Warn($"superlaser: the edges of {planet}'s pieces: {e}"); }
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

        /// <summary>This planet can split along its pieces' edges: they're known.</summary>
        internal static bool Ready(string planet) => edges != null && edgesOf == planet && FfwShaders.Strike != null;

        // The body's own frame from its terrain's (the pieces' shapes are in that one).
        static Quaternion FromField(CelestialBody b) => Quaternion.Inverse(b.transform.rotation) * b.pqsController.transform.rotation;

        /// <summary>The strike's skin, each frame till Kerbin blows (<paramref name="split"/>: how far its gaps are open, 0-1).</summary>
        internal static void Split(CelestialBody b, Material skin, float split)
        {
            if (skin == null || edges == null || b.bodyName != edgesOf || b.pqsController == null) return;
            skin.SetTexture("_Edges", edges); skin.SetFloat("_HasEdges", 1);
            skin.SetMatrix("_ToField", Matrix4x4.Rotate(Quaternion.Inverse(FromField(b))));
            skin.SetFloat("_Split", Mathf.Clamp01(split));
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
        static readonly List<Burn> burns = new List<Burn>(); static string burnsOf;
        static Mesh skinMesh;

        /// <summary>The planet has just broken: its skin as it was, shared out to the pieces.</summary>
        internal static void Carry(CelestialBody b, Mesh skin, Material skinMat, Mesh molten, Color32[] moltenCols, Material moltenMat)
        {
            DropBurns();
            if (skin == null || skinMat == null || edges == null || edgeData == null || b.bodyName != edgesOf || !skinMat.HasProperty("_Piece") || b.pqsController == null) return;
            burnsOf = b.bodyName;
            Quaternion fromField = FromField(b), toField = Quaternion.Inverse(fromField);
            skinMesh = UnityEngine.Object.Instantiate(skin); skinMesh.name = "FFW burnt skin";
            Vector3[] mv = molten != null ? molten.vertices : new Vector3[0];
            var at = new Vector3[mv.Length]; for (int i = 0; i < mv.Length; i++) at[i] = toField * mv[i].normalized;
            for (int k = 0; k < 4; k++)
            {
                if (!Frame(burnsOf, k, out Transform far, out ChunkField f, out Quaternion turn, out float unit)) continue;
                var u = new double[3]; var v = new double[3]; var c = new double[3]; f.Axes(u, v, c);
                var x = new Burn { Go = new GameObject("FFW burnt skin") { layer = 10 }, Over = far.GetComponent<Renderer>() };
                // (round its planet's old centre, a unit its radius as KSP had it, turned as Kerbin's body was)
                x.Go.transform.SetParent(far, false);
                x.Go.transform.localPosition = turn * (new Vector3((float)c[0], (float)c[1], (float)c[2]) * (float)(-f.Shift / f.Radius * unit));
                x.Go.transform.localRotation = turn * toField;
                x.Go.transform.localScale = Vector3.one * (unit / (float)ChunkPlan.Size(burnsOf, 1));
                x.Skin = new Material(skinMat);
                x.Skin.SetVector("_Piece", new Vector4(k == 0 ? 1 : 0, k == 1 ? 1 : 0, k == 2 ? 1 : 0, k == 3 ? 1 : 0)); x.Skin.SetFloat("_One", 1);
                x.Skin.SetTexture("_Edges", edges); x.Skin.SetFloat("_HasEdges", 1); x.Skin.SetMatrix("_ToField", Matrix4x4.Rotate(toField));
                x.Skin.SetFloat("_Split", 1); x.Skin.SetFloat("_Cool", 0); x.Skin.SetFloat("_Bare", 0);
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

        // (Kerbin's first is its own body)
        static bool Frame(string planet, int piece, out Transform far, out ChunkField f, out Quaternion turn, out float unit) =>
            planet == PlanetKill.Home && piece == 0 ? KerbinChunk.FarFrame(out far, out f, out turn, out unit) : ChunkBodies.FarFrame(planet, planet == PlanetKill.Home ? piece - 1 : piece, out far, out f, out turn, out unit);

        static MeshRenderer Part(GameObject on, string name, Mesh mesh, Material m)
        {
            var g = new GameObject("FFW " + name) { layer = 10 }; g.transform.SetParent(on.transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return r;
        }

        static readonly Dictionary<string, Vector2> states = new Dictionary<string, Vector2>();      // (each planet's: how hot, and how far out its rocks are)

        /// <summary>Before the scaled planets are drawn, <paramref name="t"/> s after this planet broke (below 0: it hasn't).</summary>
        internal static void Update(string planet, double t)
        {
            Vector2 was = states.TryGetValue(planet, out Vector2 w) ? w : new Vector2(0, 1);
            float cool = t < 0 ? 1 : Mathf.Clamp01((float)t / CoolSeconds);
            float now = t < 0 ? 0 : (1 - cool) * (1 - cool);
            if (now > 0 || was.x > 0) { if (planet == PlanetKill.Home) KerbinChunk.Heat(now); ChunkBodies.Heat(planet, now); }
            // the rocks come out from behind the pieces
            float out_ = t < 0 ? 1 : Mathf.SmoothStep(0.3f, 1, (float)t / RockSeconds);
            if (out_ < 1 || was.y < 1) KerbinChunk.RocksOut(planet, out_);
            states[planet] = new Vector2(now, out_);
            if (burns.Count == 0 || burnsOf != planet) return;
            if (cool >= 1) { DropBurns(); return; }
            foreach (Burn x in burns)
            {
                if (x.Go == null) continue;
                x.Skin.SetFloat("_Cool", cool);
                x.Skin.SetVector("_Sun", x.Go.transform.InverseTransformDirection(PlanetKill.SunFrom(ScaledSpace.ScaledToLocalSpace(x.Go.transform.position))));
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

        internal static void Clear() { DropBurns(); foreach (string p in new List<string>(states.Keys)) Update(p, -1); }

        // ---- The light between the pieces ----

        /// <summary>A ball of light just under the planet's old surface: what's seen in the gaps the moment it blows, as bright as
        /// they were just before; then sinking and dimming, the pieces' broken sides coming out of it.</summary>
        internal sealed class Core
        {
            const float Seconds = 1.6f;
            readonly GameObject go; readonly Material mat; readonly Mesh mesh;

            public Core()
            {
                go = new GameObject("FFW light between the pieces") { layer = 10 };
                mesh = Ball(); mat = Visuals.Additive(Texture2D.whiteTexture, Color.white);
                Part(go, "light", mesh, mat);
            }

            /// <summary>At its old middle (scaled space); false once it's gone.</summary>
            public bool Draw(Vector3 centre, float radius, float t)
            {
                float u = t / Seconds;
                if (u >= 1 || go == null) return false;
                go.transform.position = centre; go.transform.localScale = Vector3.one * (radius * Mathf.Lerp(0.985f, 0.72f, u));
                float k = (1 - u) * (1 - u);
                mat.SetColor("_TintColor", new Color(0.75f * k, 0.66f * k, 0.52f * k * k, 0.5f));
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
                var m = new Mesh { name = "FFW ball of light" };
                m.SetVertices(v); m.SetTriangles(tri, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 5);
                return m;
            }
        }
    }
}
