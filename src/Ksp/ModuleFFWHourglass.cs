using System.Collections.Generic;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// An hourglass in a model (the Chronos Rust-Dart's). Its sand glows, and once the missile is fired it runs from
    /// <see cref="topTransform"/> into <see cref="bottomTransform"/> over <see cref="runSeconds"/>. On the rail it stands
    /// still, partly run (<see cref="startFull"/>).
    /// <para>The two sand meshes are built full, each from its origin (the neck; the floor of the other bulb) along its
    /// local +z. To show a level, every vertex's distance along the axis is multiplied by a fill factor and its distance
    /// out is rescaled to the glass's radius at its new place (the radius is read from <see cref="glassTransform"/>'s
    /// mesh), so the sand always fills the bulb out to the glass. The fill factors are chosen by volume: what leaves the
    /// top arrives at the bottom.</para>
    /// <para><see cref="streamTransform"/>, the falling stream (from the neck along local -z), is stretched to reach the
    /// pile's peak, and its texture scrolled so its grains fall.</para>
    /// </summary>
    public class ModuleFFWHourglass : PartModule
    {
        [KSPField] public string topTransform = "sandTop";
        [KSPField] public string bottomTransform = "sandBottom";
        [KSPField] public string streamTransform = "sandStream";
        [KSPField] public string glassTransform = "ChronosGlass";
        [KSPField] public float runSeconds = 40;
        [KSPField] public float startFull = 0.85f;      // share of the sand in the top bulb before it's fired
        [KSPField] public float streamSpeed = 2.4f;     // texture lengths a second (the stream's v runs 8 a metre)
        [KSPField] public string color = "80, 255, 110, 255";
        [KSPField] public float idleGlow = 0.6f;
        [KSPField] public float firedGlow = 1.4f;

        static readonly int EmissiveId = Shader.PropertyToID("_EmissiveColor");

        /// <summary>A sand mesh made to fill its bulb to a level.</summary>
        sealed class Sand
        {
            public Transform T; public Mesh Mesh; public Renderer Renderer;
            public Vector3[] Full; public float Base, Length;   // its vertices full; its origin and length along the glass's axis
            public float[] Volume;                              // its volume at fill k / Steps, as a share of full
            public float Fill = -1;
        }

        const int Steps = 48;
        Transform stream;
        Sand top, bottom;
        float[] glassZ, glassR;
        Vector3 streamScale;
        float streamBase, streamReach, bottomPeak;
        readonly List<Material> mats = new List<Material>();
        readonly List<Material> instances = new List<Material>();
        readonly List<Mesh> meshes = new List<Mesh>();
        Material streamMat;
        PartModule missile;
        float firedAt = -1;
        Color colour;

        public override void OnStart(StartState state)
        {
            colour = Core.Rgba.Parse(color, new Core.Rgba(0.3f, 1, 0.45f, 1)).ToColor();
            Transform glass = part.FindModelTransform(glassTransform);
            Mesh glassMesh = glass != null ? glass.GetComponent<MeshFilter>()?.sharedMesh : null;
            if (glassMesh == null || !ReadGlass(glassMesh)) { Log.Warn($"{part.partInfo?.title}: ModuleFFWHourglass: no glass mesh {glassTransform}."); return; }
            top = MakeSand(part.FindModelTransform(topTransform), glass);
            bottom = MakeSand(part.FindModelTransform(bottomTransform), glass);
            if (top == null || bottom == null) { Log.Warn($"{part.partInfo?.title}: ModuleFFWHourglass: no {topTransform} or {bottomTransform}."); top = bottom = null; return; }
            bottomPeak = bottom.Length;
            stream = part.FindModelTransform(streamTransform);
            if (stream != null)
            {
                streamScale = Visuals.AsMade(part, stream).localScale;
                streamBase = AxisAt(glass, stream);
                Mesh sm = stream.GetComponent<MeshFilter>()?.sharedMesh;
                streamReach = 0;
                if (sm != null) foreach (Vector3 v in sm.vertices) streamReach = Mathf.Min(streamReach, v.z);
            }
            foreach (Transform t in new[] { top.T, bottom.T, stream })
                if (t != null)
                    foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
                    {
                        Material[] ms = r.materials;       // (instances: only this part's sand glows and flows as it does)
                        instances.AddRange(ms);
                        foreach (Material m in ms) if (m != null && m.HasProperty(EmissiveId)) mats.Add(m);
                        if (t == stream && ms.Length > 0) streamMat = ms[0];
                    }
            if (HighLogic.LoadedSceneIsFlight) { Bda.Init(); missile = Bda.FindMissile(part); }
            Show(startFull, idleGlow);
        }

        /// <summary>The glass's radius against its axis (its local z), from its mesh: the widest vertex at each z.</summary>
        bool ReadGlass(Mesh m)
        {
            var rings = new SortedDictionary<int, float>();
            foreach (Vector3 v in m.vertices)
            {
                int k = Mathf.RoundToInt(v.z * 10000);
                float r = new Vector2(v.x, v.y).magnitude;
                if (!rings.TryGetValue(k, out float have) || r > have) rings[k] = r;
            }
            if (rings.Count < 2) return false;
            glassZ = new float[rings.Count]; glassR = new float[rings.Count];
            int i = 0;
            foreach (var kv in rings) { glassZ[i] = kv.Key / 10000f; glassR[i] = kv.Value; i++; }
            return true;
        }

        float GlassR(float z)
        {
            if (z <= glassZ[0]) return glassR[0];
            for (int i = 1; i < glassZ.Length; i++)
                if (z <= glassZ[i]) return Mathf.Lerp(glassR[i - 1], glassR[i], (z - glassZ[i - 1]) / Mathf.Max(1e-6f, glassZ[i] - glassZ[i - 1]));
            return glassR[glassR.Length - 1];
        }

        /// <summary>Where a transform's origin is along the glass's axis.</summary>
        static float AxisAt(Transform glass, Transform t) => glass.InverseTransformPoint(t.position).z;

        Sand MakeSand(Transform t, Transform glass)
        {
            MeshFilter mf = t != null ? t.GetComponent<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null) return null;
            MeshFilter made = Visuals.AsMade(part, t).GetComponent<MeshFilter>();
            mf.sharedMesh = Instantiate(made != null && made.sharedMesh != null ? made.sharedMesh : mf.sharedMesh);
            var s = new Sand { T = t, Mesh = mf.sharedMesh, Renderer = t.GetComponent<Renderer>(), Base = AxisAt(glass, t) };
            meshes.Add(s.Mesh);
            s.Full = s.Mesh.vertices;
            foreach (Vector3 v in s.Full) s.Length = Mathf.Max(s.Length, v.z);
            // Its volume against the fill (a stack of discs as wide as the glass, less the sand's gap to it).
            s.Volume = new float[Steps + 1];
            float dz = s.Length / Steps, sum = 0;
            for (int k = 1; k <= Steps; k++)
            {
                float r = GlassR(s.Base + (k - 0.5f) * dz);
                sum += r * r * dz;
                s.Volume[k] = sum;
            }
            for (int k = 0; k <= Steps; k++) s.Volume[k] /= Mathf.Max(1e-9f, sum);
            return s;
        }

        /// <summary>The fill factor that holds this share of the full volume.</summary>
        static float FillFor(Sand s, float share)
        {
            share = Mathf.Clamp01(share);
            for (int k = 1; k <= Steps; k++)
                if (s.Volume[k] >= share)
                    return (k - 1 + Mathf.InverseLerp(s.Volume[k - 1], s.Volume[k], share)) / Steps;
            return 1;
        }

        void SetFill(Sand s, float share)
        {
            bool shown = share > 0.01f;
            if (s.Renderer != null) s.Renderer.enabled = shown;
            if (!shown) return;
            float f = Mathf.Max(0.02f, FillFor(s, share));
            if (Mathf.Abs(f - s.Fill) < 0.002f) return;
            s.Fill = f;
            var v = new Vector3[s.Full.Length];
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 p = s.Full[i];
                float z = p.z * f;
                float out0 = new Vector2(p.x, p.y).magnitude;
                float k = out0 > 1e-6f ? GlassR(s.Base + z) / Mathf.Max(1e-5f, GlassR(s.Base + p.z)) : 1;
                v[i] = new Vector3(p.x * k, p.y * k, z);
            }
            s.Mesh.vertices = v;
            s.Mesh.RecalculateNormals();
            s.Mesh.RecalculateBounds();
        }

        void Update()
        {
            if (top == null) return;
            float glow = idleGlow, left = startFull;
            if (missile != null)
            {
                if (firedAt < 0 && Bda.MissileFired(missile)) firedAt = Time.time;
                if (firedAt >= 0)
                {
                    left = Mathf.Clamp01(startFull - (Time.time - firedAt) / Mathf.Max(0.1f, runSeconds));
                    glow = firedGlow * (0.85f + 0.15f * Mathf.PerlinNoise(Time.time * 6, 0.37f));
                }
            }
            Show(left, glow);
            if (streamMat != null)
            {
                var o = new Vector2(0, Mathf.Repeat(Time.time * streamSpeed, 1));
                streamMat.SetTextureOffset("_MainTex", o);
                if (streamMat.HasProperty("_Emissive")) streamMat.SetTextureOffset("_Emissive", o);
            }
        }

        void Show(float left, float glow)
        {
            SetFill(top, left);
            SetFill(bottom, 1 - left);
            if (stream != null && streamReach < 0)
            {
                bool on = left > 0.005f;
                foreach (Renderer r in stream.GetComponentsInChildren<Renderer>()) r.enabled = on;
                // Down to just inside the pile's peak (or the floor, with no pile yet).
                float peak = bottom.Base + (1 - left > 0.01f ? Mathf.Max(0.02f, bottom.Fill) * bottomPeak : 0) - 0.004f;
                float k = Mathf.Max(0.05f, (peak - streamBase) / streamReach);
                float w = 0.9f + 0.2f * Mathf.PerlinNoise(Time.time * 20, 0.71f);     // (it wavers a little)
                stream.localScale = new Vector3(streamScale.x * w, streamScale.y * w, streamScale.z * k);
            }
            Color c = colour * glow; c.a = 1;
            foreach (Material m in mats) if (m != null) m.SetColor(EmissiveId, c);
        }

        void OnDestroy()
        {
            foreach (Material m in instances) if (m != null) Destroy(m);
            foreach (Mesh m in meshes) if (m != null) Destroy(m);
        }
    }
}
