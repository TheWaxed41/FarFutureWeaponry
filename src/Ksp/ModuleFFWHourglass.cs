using System.Collections.Generic;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// An hourglass in a model (the Chronos Rust-Dart's): its sand glows, and once the missile is fired it runs from
    /// <see cref="topTransform"/> (scaled down towards its origin, the neck) into <see cref="bottomTransform"/> (scaled up
    /// from its origin, the floor of the other bulb) through <see cref="streamTransform"/>, emptying over
    /// <see cref="runSeconds"/>. On the rail it stands still, partly run. The sand's volume goes as the cube of its
    /// scale, so the scales are cube roots of what's left and what's fallen.
    /// </summary>
    public class ModuleFFWHourglass : PartModule
    {
        [KSPField] public string topTransform = "sandTop";
        [KSPField] public string bottomTransform = "sandBottom";
        [KSPField] public string streamTransform = "sandStream";
        [KSPField] public float runSeconds = 40;
        [KSPField] public float startFull = 0.85f;      // share of the sand in the top bulb before it's fired
        [KSPField] public string color = "80, 255, 110, 255";
        [KSPField] public float idleGlow = 0.6f;
        [KSPField] public float firedGlow = 1.4f;

        static readonly int EmissiveId = Shader.PropertyToID("_EmissiveColor");
        Transform top, bottom, stream;
        Vector3 topScale, bottomScale, streamScale;
        readonly List<Material> mats = new List<Material>();
        readonly List<Material> instances = new List<Material>();
        PartModule missile;
        float firedAt = -1;
        Color colour;

        public override void OnStart(StartState state)
        {
            colour = Core.Rgba.Parse(color, new Core.Rgba(0.3f, 1, 0.45f, 1)).ToColor();
            top = part.FindModelTransform(topTransform);
            bottom = part.FindModelTransform(bottomTransform);
            stream = part.FindModelTransform(streamTransform);
            if (top == null || bottom == null) { Log.Warn($"{part.partInfo?.title}: ModuleFFWHourglass: no {topTransform} or {bottomTransform}."); return; }
            topScale = top.localScale; bottomScale = bottom.localScale;
            if (stream != null) streamScale = stream.localScale;
            foreach (Transform t in new[] { top, bottom, stream })
                if (t != null)
                    foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
                    {
                        Material[] ms = r.materials;       // (instances: only this part's sand glows as it does)
                        instances.AddRange(ms);
                        foreach (Material m in ms) if (m != null && m.HasProperty(EmissiveId)) mats.Add(m);
                    }
            if (HighLogic.LoadedSceneIsFlight) { Bda.Init(); missile = Bda.FindMissile(part); }
            Show(startFull, false, idleGlow);
        }

        void Update()
        {
            if (top == null || missile == null) return;
            if (firedAt < 0) { if (Bda.MissileFired(missile)) firedAt = Time.time; else return; }
            float left = Mathf.Clamp01(startFull - (Time.time - firedAt) / Mathf.Max(0.1f, runSeconds));
            float flicker = 0.85f + 0.15f * Mathf.PerlinNoise(Time.time * 6, 0.37f);
            Show(left, left > 0, firedGlow * flicker);
        }

        void Show(float left, bool running, float glow)
        {
            top.localScale = topScale * Mathf.Max(1e-3f, Mathf.Pow(left, 1 / 3f));
            bottom.localScale = bottomScale * Mathf.Max(1e-3f, Mathf.Pow(1 - left, 1 / 3f));
            if (stream != null)
            {
                float w = running ? 0.8f + 0.4f * Mathf.PerlinNoise(Time.time * 20, 0.71f) : 0;
                w = Mathf.Max(1e-3f, w);     // (the stream runs along its local z: thinned across it)
                stream.localScale = new Vector3(streamScale.x * w, streamScale.y * w, streamScale.z);
            }
            Color c = colour * glow; c.a = 1;
            foreach (Material m in mats) if (m != null) m.SetColor(EmissiveId, c);
        }

        void OnDestroy() { foreach (Material m in instances) if (m != null) Destroy(m); }
    }
}
