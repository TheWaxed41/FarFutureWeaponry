using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// The ground the KSC's buildings stand on, and other mods' bases there, while Kerbin's a fragment: its grass is the
    /// fragment's own ground (the ChunkGround shader), its roads and tarmac stay. Each one's own materials are kept and put back.
    /// Everything else there is dimmed a little, as if under a thin layer of ash (<see cref="Ash"/>).
    /// Looked for again now and then: buildings are upgraded, and Kerbal Konstructs makes its bases as a ship comes near.
    /// </summary>
    internal static class BaseGround
    {
        sealed class Had { public Material[] Own, Ours; }
        static readonly Dictionary<Renderer, bool> gone = new Dictionary<Renderer, bool>();      // (put out of sight, and whether it was in it)
        static readonly Dictionary<Renderer, Had> had = new Dictionary<Renderer, Had>();
        static readonly Dictionary<KeyValuePair<Material, bool>, Material> made = new Dictionary<KeyValuePair<Material, bool>, Material>();
        static readonly HashSet<string> others = new HashSet<string>();
        static readonly HashSet<Material> plain = new HashSet<Material>();       // (looked at already: not ground)
        static readonly List<Material> now = new List<Material>();
        static float next; static bool failed;

        internal static void Tick(CelestialBody b, Action<Material> dress)
        {
            if (Time.realtimeSinceStartup < next) return;
            Look(b, dress);
        }

        internal static void Look(CelestialBody b, Action<Material> dress)
        {
            next = Time.realtimeSinceStartup + 5;
            if (FfwShaders.ChunkGround == null || failed || b == null || b.pqsController == null) return;
            try
            {
                int changed = 0, told = others.Count;
                foreach (Renderer r in b.pqsController.GetComponentsInChildren<Renderer>(false))
                {
                    if (!(r is MeshRenderer || r is SkinnedMeshRenderer) || r.GetComponent<PQ>() != null) continue;
                    now.Clear(); r.GetSharedMaterials(now);
                    if (r is SkinnedMeshRenderer) { foreach (Material m in now) Ash(m); continue; }
                    if (had.TryGetValue(r, out Had h) && Same(now, h.Ours)) continue;
                    Material[] own = now.ToArray();
                    // (KSP or a mod asked for a material of its own: that's a copy of ours, that nobody would keep in step)
                    if (h != null && own.Length == h.Own.Length) for (int i = 0; i < own.Length; i++) if (own[i] != null && own[i].shader == FfwShaders.ChunkGround) own[i] = h.Own[i];
                    Material[] ours = null; bool plants = own.Length > 0;
                    for (int i = 0; i < own.Length; i++)
                    {
                        int kind = own[i] != null && plain.Contains(own[i]) ? 0 : Kind(own[i]);
                        if (kind == 0 && own[i] != null) plain.Add(own[i]);
                        plants &= kind == Plants;
                        if (kind == 0) { Ash(own[i]); continue; }
                        (ours ?? (ours = (Material[])own.Clone()))[i] = Make(own[i], kind != 1, Laid(r), dress);
                    }
                    if (plants) { if (!gone.ContainsKey(r)) gone[r] = r.enabled; r.enabled = false; continue; }
                    if (ours == null) { had.Remove(r); continue; }
                    had[r] = new Had { Own = own, Ours = ours };
                    r.sharedMaterials = ours; changed++;
                }
                if (changed > 0) Log.Info($"superlaser: the ground under {changed} parts of the KSC and other bases is the fragment's now ({made.Count} materials)");
                if (others.Count > told && told < 200)
                {
                    var s = new StringBuilder(); foreach (string o in others) s.Append(o).Append("; ");
                    Log.Info($"superlaser: materials there left as they are: {s}");
                }
            }
            catch (Exception e) { failed = true; Log.Warn($"superlaser: the ground under the KSC: {e}"); }
        }

        static bool Same(List<Material> a, Material[] b)
        {
            if (a.Count != b.Length) return false;
            for (int i = 0; i < b.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        // ---- Ash over the rest ----

        // (the materials' own colour, not a property block: KSP drives the buildings' lights at night, and their glow under the
        // mouse, with blocks of its own, which would undo ours or be undone by it)
        static readonly Color ash = new Color(0.64f, 0.62f, 0.60f);
        static readonly Dictionary<Material, Color> ashed = new Dictionary<Material, Color>();        // (what each was)
        static readonly Dictionary<string, Color> ashedAs = new Dictionary<string, Color>();          // (the same, by name)
        static readonly int Tint = Shader.PropertyToID("_Color");

        /// <summary>Dims it, once, till Kerbin's whole again.</summary>
        internal static void Ash(Material m)
        {
            if (m == null || ashed.ContainsKey(m) || !m.HasProperty(Tint) || m.shader.name.StartsWith("FarFutureWeaponry/")) return;
            Color own = m.GetColor(Tint); string name = m.name.Replace(" (Instance)", "");
            // (a copy KSP or a mod has made of one that's dimmed already)
            if (ashedAs.TryGetValue(name, out Color was) && Near(own, Dim(was))) { ashed[m] = was; return; }
            ashed[m] = own; ashedAs[name] = own;
            m.SetColor(Tint, Dim(own));
        }
        static Color Dim(Color c) => new Color(c.r * ash.r, c.g * ash.g, c.b * ash.b, c.a);
        static bool Near(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.01f;

        internal const int Plants = 4;
        // 0: not ground; 1: tarmac and grass by a mask (KSP's own ground shaders, and Parallax's in their place); 2: grass alone;
        // 3: the water in the pools (dried up: burnt ground where it was); 4: what grew in it (gone).
        internal static int Kind(Material m)
        {
            if (m == null || m.shader == null) return 0;
            string shader = m.shader.name;
            if (shader == FfwShaders.ChunkGround.name) return 0;
            if (shader == "KSP/Scenery/Reflective Water" || m.name.StartsWith("PoolWater", StringComparison.OrdinalIgnoreCase)) return 3;
            if (m.name.StartsWith("lilypads", StringComparison.OrdinalIgnoreCase) || m.name.IndexOf("_reeds", StringComparison.OrdinalIgnoreCase) >= 0) return Plants;
            if (shader.IndexOf("Ground KSC", StringComparison.OrdinalIgnoreCase) >= 0 || shader.IndexOf("ParallaxKSCTerrain", StringComparison.OrdinalIgnoreCase) >= 0) return 1;
            Texture t = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
            string name = m.name + " " + (t != null ? t.name : "");
            bool grass = name.IndexOf("grass", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("gras_", StringComparison.OrdinalIgnoreCase) >= 0;
            // (blades of it, cut out of a flat picture, aren't ground)
            if (grass && m.renderQueue < 2400 && shader.IndexOf("Cut", StringComparison.OrdinalIgnoreCase) < 0 && shader.IndexOf("Trans", StringComparison.OrdinalIgnoreCase) < 0) return 2;
            if (others.Count < 200) others.Add($"{m.name} [{shader}]");
            return 0;
        }

        // Its mask is laid out by its mesh's second set of coordinates, if it has one.
        internal static bool Laid(Renderer r) { MeshFilter f = r.GetComponent<MeshFilter>(); return f == null || f.sharedMesh == null || f.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1); }

        static Material Make(Material own, bool grass, bool second, Action<Material> dress)
        {
            var key = new KeyValuePair<Material, bool>(own, second);
            if (made.TryGetValue(key, out Material m) && m != null) return m;
            return made[key] = New(own, grass, second, dress);
        }

        internal static Material New(Material own, bool grass, bool second, Action<Material> dress)
        {
            var m = new Material(FfwShaders.ChunkGround) { name = own.name + " (FFW)" };
            foreach (string t in new[] { "_TarmacTexture", "_BlendMaskTexture" })
                if (own.HasProperty(t)) { m.SetTexture(t, own.GetTexture(t)); m.SetTextureScale(t, own.GetTextureScale(t)); m.SetTextureOffset(t, own.GetTextureOffset(t)); }
            m.SetColor("_TarmacColor", Dim(own.HasProperty("_TarmacColor") ? own.GetColor("_TarmacColor") : Color.white));
            m.SetFloat("_BlendMaskUsesUV0", second ? 0 : 1);
            m.SetFloat("_AllGround", grass || !own.HasProperty("_BlendMaskTexture") || own.GetTexture("_BlendMaskTexture") == null ? 1 : 0);
            dress(m);
            return m;
        }

        internal static void Dress(Action<Material> dress) { foreach (Material m in made.Values) if (m != null) dress(m); }
        internal static void Frames(Action<Material> frame) { foreach (Material m in made.Values) if (m != null) frame(m); }

        internal static void Restore()
        {
            foreach (var kv in had)
            {
                if (kv.Key == null) continue;
                now.Clear(); kv.Key.GetSharedMaterials(now);
                bool ours = false; foreach (Material m in now) ours |= m != null && m.shader == FfwShaders.ChunkGround;
                if (ours) kv.Key.sharedMaterials = kv.Value.Own;
            }
            foreach (Material m in made.Values) if (m != null) UnityEngine.Object.Destroy(m);
            foreach (var kv in gone) if (kv.Key != null) kv.Key.enabled = kv.Value;
            foreach (var kv in ashed) if (kv.Key != null) kv.Key.SetColor(Tint, kv.Value);
            ashed.Clear(); ashedAs.Clear(); plain.Clear();
            gone.Clear(); had.Clear(); made.Clear(); others.Clear(); failed = false; next = 0;
        }
    }
}
