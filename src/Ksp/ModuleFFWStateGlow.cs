using System.Collections.Generic;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>A part module whose state a model can show (the countermeasures): how active it is now (0-1) and when
    /// its last one-off event happened (a hit blocked, a hop, holograms switched on; Time.time, or below 0 for none).</summary>
    public interface IFFWActivity
    {
        float Activity { get; }
        float LastEvent { get; }
    }

    /// <summary>
    /// Shows a countermeasure's state on its model, following the first <see cref="IFFWActivity"/> module on the part:
    ///  - Glow: the emissive materials of the renderers under <see cref="glowTransforms"/> (comma-separated names; empty:
    ///    every emissive material on the part) go from <see cref="idleColor"/> x <see cref="idleGlow"/> to
    ///    <see cref="color"/> x <see cref="activeGlow"/> as it becomes active (eased over <see cref="ease"/> s), pulsing
    ///    at <see cref="pulseRate"/> Hz while active, or blinking on and off at <see cref="blinkRate"/> Hz; each event
    ///    flares it to <see cref="flashGlow"/>, dying away over <see cref="flashSeconds"/>.
    ///  - Spin: <see cref="spinTransform"/> turns about its own <see cref="spinAxis"/> at <see cref="idleSpin"/> to
    ///    <see cref="activeSpin"/> degrees a second.
    ///  - Swing: <see cref="swingTransform"/> turns about its <see cref="swingAxis"/> by <see cref="swingAngle"/> degrees
    ///    when active (a switch lever).
    /// <see cref="stopAnimations"/> stops the model's own animation clips (so they don't fight the spin and glow).
    /// Several of these can sit on one part (different transforms each). <see cref="source"/> names the module to follow
    /// (its class name) when the part has more than one. Visual only; in the editor too.
    /// </summary>
    public class ModuleFFWStateGlow : PartModule
    {
        [KSPField] public string source = "";              // (empty: the first IFFWActivity module)
        [KSPField] public string glowTransforms = "";
        [KSPField] public string color = "90, 165, 255, 255";
        [KSPField] public string idleColor = "";            // (empty: the same as color)
        [KSPField] public float idleGlow = 0.15f;
        [KSPField] public float activeGlow = 1.4f;
        [KSPField] public float pulseRate = 0.6f;            // Hz, while active
        [KSPField] public float pulseDepth = 0.2f;
        [KSPField] public float blinkRate = 0;               // Hz, while active (0: steady)
        [KSPField] public float flashGlow = 3;
        [KSPField] public float flashSeconds = 0.6f;
        [KSPField] public float ease = 0.4f;                 // s

        [KSPField] public string spinTransform = "";
        [KSPField] public Vector3 spinAxis = Vector3.up;
        [KSPField] public float idleSpin = 0;                // deg/s
        [KSPField] public float activeSpin = 0;

        [KSPField] public string swingTransform = "";
        [KSPField] public Vector3 swingAxis = Vector3.right;
        [KSPField] public float swingAngle = 0;              // deg, when active

        [KSPField] public bool stopAnimations = false;       // stop the model's own clips (a borrowed model's spin)
        [KSPField] public bool crystalTint = false;          // (superlaser) its colours times the colour of the ship's crystal

        static readonly int EmissiveId = Shader.PropertyToID("_EmissiveColor");
        readonly List<Material> mats = new List<Material>();
        readonly List<Material> instances = new List<Material>();
        IFFWActivity followed;
        Color on, off;
        float level = -1, phase;
        Transform spin, swing;
        Quaternion swingRest;
        Color tint = Color.clear, tintTo = Color.white;
        float nextTint, swung = -1;
        Color shown = new Color(-1, -1, -1, -1);

        public override void OnStart(StartState state)
        {
            on = Core.Rgba.Parse(color, new Core.Rgba(0.35f, 0.65f, 1, 1)).ToColor();
            off = string.IsNullOrEmpty(idleColor) ? on : Core.Rgba.Parse(idleColor, new Core.Rgba(0.35f, 0.65f, 1, 1)).ToColor();
            foreach (PartModule m in part.Modules)
                if (m is IFFWActivity a && (string.IsNullOrEmpty(source) || m.GetType().Name == source)) { followed = a; break; }
            var renderers = new List<Renderer>();
            if (string.IsNullOrEmpty(glowTransforms)) renderers.AddRange(part.FindModelComponents<Renderer>());
            else
                foreach (string n in glowTransforms.Split(','))
                    foreach (Transform t in part.FindModelTransforms(n.Trim()))
                        renderers.AddRange(t.GetComponentsInChildren<Renderer>());
            foreach (Renderer r in renderers)
            {
                Material[] ms = r.materials;       // (instances: only this part glows)
                instances.AddRange(ms);
                foreach (Material m in ms) if (m != null && m.HasProperty(EmissiveId) && !mats.Contains(m)) mats.Add(m);
            }
            if (stopAnimations)
                foreach (Animation an in part.FindModelComponents<Animation>()) { an.playAutomatically = false; an.Stop(); an.enabled = false; }
            if (!string.IsNullOrEmpty(spinTransform)) spin = part.FindModelTransform(spinTransform);
            if (!string.IsNullOrEmpty(swingTransform)) { swing = part.FindModelTransform(swingTransform); if (swing != null) swingRest = Visuals.AsMade(part, swing).localRotation; }
            if (followed == null && warned.Add(part.partInfo?.name + source)) Log.Warn($"{part.partInfo?.title}: ModuleFFWStateGlow found no module with a state to show{(string.IsNullOrEmpty(source) ? "" : $" ({source})")}.");
        }

        static readonly HashSet<string> warned = new HashSet<string>();      // (once a kind of part)

        void Update()
        {
            float target = followed != null ? Mathf.Clamp01(followed.Activity) : 0;
            level = level < 0 ? target : Mathf.MoveTowards(level, target, Time.deltaTime / Mathf.Max(0.01f, ease));
            float rate = Mathf.Lerp(idleSpin, activeSpin, level);
            if (spin != null && rate != 0) spin.localRotation *= Quaternion.AngleAxis(rate * Time.deltaTime, spinAxis);
            if (swing != null && level != swung) { swung = level; swing.localRotation = swingRest * Quaternion.AngleAxis(swingAngle * level, swingAxis); }
            if (mats.Count == 0) return;
            phase += Time.deltaTime;
            float k = Mathf.Lerp(idleGlow, activeGlow, level);
            if (blinkRate > 0) k = Mathf.Lerp(idleGlow, k, Mathf.Repeat(phase * blinkRate, 1) < 0.5f ? 1 : 0);
            else k *= 1 - pulseDepth * level * (0.5f + 0.5f * Mathf.Sin(2 * Mathf.PI * pulseRate * phase));
            float since = followed != null && followed.LastEvent >= 0 ? Time.time - followed.LastEvent : 1e6f;
            if (since >= 0 && since < flashSeconds) k = Mathf.Max(k, flashGlow * (1 - since / flashSeconds));
            Color c = Color.Lerp(off, on, level) * k;
            if (crystalTint)
            {
                if (Time.time >= nextTint) { nextTint = Time.time + 0.3f; tintTo = SuperlaserTint.Of(part); }
                tint = tint.a <= 0 ? tintTo : Color.Lerp(tint, tintTo, Time.deltaTime * 4);
                if (Mathf.Abs(tint.r - tintTo.r) + Mathf.Abs(tint.g - tintTo.g) + Mathf.Abs(tint.b - tintTo.b) < 0.003f) tint = tintTo;   // (settled)
                c *= tint;
            }
            c.a = 1;
            // (only when it changes: most of a big ship's glowing parts sit still, and setting it is the costly part)
            if (c == shown) return;
            shown = c;
            foreach (Material m in mats) if (m != null) m.SetColor(EmissiveId, c);
        }

        void OnDestroy() { foreach (Material m in instances) if (m != null) Destroy(m); }
    }
}
