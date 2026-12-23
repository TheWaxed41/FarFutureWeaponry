using System.Linq;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>How a beam looks and feels: set by the last crystal it went through. Beams that meet blend theirs by power.</summary>
    public struct BeamLook
    {
        public Color Colour;
        public float Width;       // times as wide
        public float Violence;    // how hard it flickers and lashes (0: as the green crystal's; -1: perfectly steady)
        public float Fire;        // flames along it (0-1)
        public float Shake;       // how hard it shakes the view (1: as the green crystal's)
        public float Fringe;      // the colours drawn apart round it (1: as the green crystal's; 0: none)

        public static BeamLook Plain(Color c) => new BeamLook { Colour = c, Width = 1, Violence = 0, Fire = 0, Shake = 1, Fringe = 1 };
        public BeamLook In(Color c) { BeamLook l = this; l.Colour = c; return l; }

        /// <summary>Its width now, times: flickering a little, harder the more violent.</summary>
        public float Flicker(float phase = 0)
        {
            float v = 1 + Violence, t = Time.time;
            if (v <= 0) return 1;
            float f = 0.15f * v * Mathf.Sin(t * 37 + phase);
            if (Violence > 0) f += 0.22f * Violence * (Mathf.PerlinNoise(t * 24, phase) - 0.5f) * 2;
            return Mathf.Max(0.3f, 1 + f);
        }

        /// <summary>A blend of looks, each by its weight.</summary>
        public struct Mix
        {
            Color c; float w, v, f, s, a, sum;
            public void Add(BeamLook l, double weight)
            {
                float k = (float)weight; if (k <= 0) return;
                c += l.Colour * k; w += l.Width * k; v += l.Violence * k; f += l.Fire * k; s += l.Shake * k; a += l.Fringe * k; sum += k;
            }
            public bool Any => sum > 0;
            public BeamLook Of()
            {
                if (sum <= 0) return Plain(Color.white);
                Color m = c / sum; m.a = 1;
                return new BeamLook { Colour = m, Width = w / sum, Violence = v / sum, Fire = f / sum, Shake = s / sum, Fringe = a / sum };
            }
        }

        public void Save(ConfigNode n)
        {
            n.AddValue("look", string.Join(",", new[] { Colour.r, Colour.g, Colour.b, Width, Violence, Fire, Shake, Fringe }
                .Select(x => x.ToString("R", System.Globalization.CultureInfo.InvariantCulture))));
        }
        public static BeamLook Load(ConfigNode n, BeamLook none)
        {
            string s = n.GetValue("look"); if (s == null) return none;
            string[] q = s.Split(','); var v = new float[8];
            if (q.Length != 8) return none;
            for (int i = 0; i < 8; i++) if (!float.TryParse(q[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v[i])) return none;
            return new BeamLook { Colour = new Color(v[0], v[1], v[2], 1), Width = v[3], Violence = v[4], Fire = v[5], Shake = v[6], Fringe = v[7] };
        }
    }

    /// <summary>
    /// The flames round a violent beam (the red and cracked crystals'): the material they're drawn with, along any strip
    /// whose texture runs 0-1 across it and in metres (times _Len) along it.
    /// </summary>
    static class BeamFire
    {
        public const float Wider = 3.4f;        // their strip: this many times as wide as the beam
        // ... but in the ship they and the beam keep within the rings it goes through (their opening's 2.4 m across; the strip
        // fades out before its edges)
        public const float InShip = 2.9f, BeamInShip = 2.1f;
        public const float Tributary = 6.5f;    // ... and a tributary's, from its array to the sphere, at most this wide
        public const float WidensOver = 15;     // m from where it leaves the ship to its full width
        static readonly int Tint = Shader.PropertyToID("_Tint"), Fire = Shader.PropertyToID("_Fire"), Wild = Shader.PropertyToID("_Wild"),
                            Len = Shader.PropertyToID("_Len"), Across = Shader.PropertyToID("_Across"), Level = Shader.PropertyToID("_Level");
        static Material mat;
        /// <summary>What they're drawn with (null: no shader bundle, so no flames).</summary>
        public static Material Mat => mat != null ? mat : FfwShaders.BeamFire == null ? null : (mat = new Material(FfwShaders.BeamFire) { name = "FFW beam fire (FFW)", hideFlags = HideFlags.HideAndDontSave });
        public static bool Shows(BeamLook l) => (l.Fire > 0.01f || l.Violence > 0.01f) && Mat != null;

        /// <summary>Sets a strip's flames: how long one unit of its texture is (m), how wide the strip is (m).</summary>
        public static void Set(MaterialPropertyBlock b, BeamLook l, float len, float across, float level)
        {
            b.SetColor(Tint, l.Colour); b.SetFloat(Fire, Mathf.Clamp01(l.Fire)); b.SetFloat(Wild, Mathf.Clamp01(l.Violence / 2.5f));
            b.SetFloat(Len, len); b.SetFloat(Across, Mathf.Max(across, 0.01f)); b.SetFloat(Level, level);
        }
    }
}
