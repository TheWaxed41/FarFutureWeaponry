using System.Collections;
using System.Collections.Generic;
using FarFutureWeaponry.Core;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// A glowing ball riding on every projectile of certain BULLET types (FFW_BULLET_GLOW nodes), 1.6.0: the Plasma
    /// Cannon's plasma ball. A small white-hot core, a larger halo that churns between two colours, a flickering outer haze
    /// and a point light, all camera-facing quads on the bullet. BDArmory's live bullets are read by reflection each
    /// frame, as BulletTrails does.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class BulletGlows : MonoBehaviour
    {
        sealed class GlowDef
        {
            public string Bullet;
            public Color Core = Color.white, A = new Color(0.4f, 0.6f, 1), B = new Color(0.7f, 0.4f, 1);
            public float Size = 2, LightRange = 30, LightIntensity = 3, Flicker = 0.25f;
        }

        sealed class Glow
        {
            public GameObject Go;
            public Transform Core, Halo, Haze;
            public Material CoreMat, HaloMat, HazeMat;
            public Light Light;
            public GlowDef Def;
            public object Bullet;
            public int SeenFrame;
            public float Seed;
        }

        readonly Dictionary<string, GlowDef> defs = new Dictionary<string, GlowDef>();
        readonly Dictionary<object, GlowDef> defByInfo = new Dictionary<object, GlowDef>();
        readonly Dictionary<object, Glow> byBullet = new Dictionary<object, Glow>();
        readonly List<Glow> glows = new List<Glow>();
        readonly List<object> ended = new List<object>();
        Mesh quad;

        void Start()
        {
            Bda.Init();
            foreach (ConfigNode n in GameDatabase.Instance.GetConfigNodes("FFW_BULLET_GLOW"))
            {
                var d = new GlowDef { Bullet = n.GetValue("bullet") };
                if (string.IsNullOrEmpty(d.Bullet)) continue;
                d.Core = Rgba.Parse(n.GetValue("core"), new Rgba(1, 1, 1, 1)).ToColor();
                d.A = Rgba.Parse(n.GetValue("color"), new Rgba(0.4f, 0.6f, 1, 1)).ToColor();
                d.B = Rgba.Parse(n.GetValue("color2"), new Rgba(0.7f, 0.4f, 1, 1)).ToColor();
                n.TryGetValue("size", ref d.Size);
                n.TryGetValue("flicker", ref d.Flicker);
                n.TryGetValue("lightRange", ref d.LightRange);
                n.TryGetValue("lightIntensity", ref d.LightIntensity);
                defs[d.Bullet] = d;
            }
            if (defs.Count > 0 && !Bda.BulletsReadable)
            {
                Log.Warn("Projectile glows are off: BDArmory's bullets couldn't be read.");
                defs.Clear();
            }
        }

        void LateUpdate()
        {
            if (defs.Count == 0) return;
            int frame = Time.frameCount;
            float now = Time.time;
            IEnumerable bullets = Bda.ActiveBullets();
            if (bullets != null)
                foreach (object b in bullets)
                {
                    if (!(b is Component c) || c == null || !c.gameObject.activeInHierarchy) continue;
                    object info = Bda.BulletInfoOf(b);
                    if (info == null) continue;
                    if (!defByInfo.TryGetValue(info, out GlowDef d))
                    {
                        string name = Bda.BulletInfoName(info);
                        defByInfo[info] = d = name != null && defs.TryGetValue(name, out GlowDef found) ? found : null;
                    }
                    if (d == null) continue;
                    if (!byBullet.TryGetValue(b, out Glow g) || g.Def != d)
                    {
                        g = Take(d);
                        g.Bullet = b;
                        byBullet[b] = g;
                    }
                    g.SeenFrame = frame;
                    Place(g, c.transform.position, now);
                }
            ended.Clear();
            foreach (var kv in byBullet) if (kv.Value.SeenFrame != frame) ended.Add(kv.Key);
            foreach (object b in ended)
            {
                Glow g = byBullet[b];
                g.Bullet = null;
                g.Go.SetActive(false);
                byBullet.Remove(b);
            }
        }

        void Place(Glow g, Vector3 at, float now)
        {
            GlowDef d = g.Def;
            g.Go.transform.position = at;
            Camera cam = Visuals.Camera;
            Quaternion face = cam != null ? cam.transform.rotation : Quaternion.identity;
            float t = now + g.Seed;
            // Churning colour and size: two slow waves and a fast flicker.
            float mix = 0.5f + 0.5f * Mathf.Sin(t * 5.3f) * Mathf.Cos(t * 2.1f);
            float flick = 1 + d.Flicker * (Mathf.PerlinNoise(t * 9, g.Seed) * 2 - 1);
            Color halo = Color.Lerp(d.A, d.B, mix);
            g.Core.rotation = face; g.Halo.rotation = face * Quaternion.Euler(0, 0, t * 90); g.Haze.rotation = face * Quaternion.Euler(0, 0, -t * 40);
            g.Core.localScale = Vector3.one * d.Size * 0.45f * flick;
            g.Halo.localScale = Vector3.one * d.Size * (1 + 0.1f * Mathf.Sin(t * 13)) * flick;
            g.Haze.localScale = Vector3.one * d.Size * 2.2f * (1 + 0.15f * Mathf.Sin(t * 3.7f));
            // (additive particles double the tint)
            g.CoreMat.SetColor("_TintColor", new Color(d.Core.r, d.Core.g, d.Core.b, 0.5f));
            g.HaloMat.SetColor("_TintColor", new Color(halo.r, halo.g, halo.b, 0.45f * flick));
            Color haze = Color.Lerp(d.B, d.A, mix);
            g.HazeMat.SetColor("_TintColor", new Color(haze.r, haze.g, haze.b, 0.16f));
            g.Light.color = halo;
            g.Light.intensity = d.LightIntensity * flick;
        }

        Glow Take(GlowDef d)
        {
            Glow g = null;
            foreach (Glow x in glows) if (x.Bullet == null) { g = x; break; }
            if (g == null)
            {
                if (quad == null) quad = Visuals.Quad();
                g = new Glow { Go = new GameObject("FFW bullet glow") };
                g.Core = Layer(g.Go, "core", out g.CoreMat);
                g.Halo = Layer(g.Go, "halo", out g.HaloMat);
                g.Haze = Layer(g.Go, "haze", out g.HazeMat);
                g.Light = g.Go.AddComponent<Light>();
                g.Light.type = LightType.Point;
                g.Light.shadows = LightShadows.None;
                glows.Add(g);
            }
            g.Def = d;
            g.Seed = Random.value * 100;
            g.Light.range = d.LightRange;
            g.Go.SetActive(true);
            return g;
        }

        Transform Layer(GameObject parent, string name, out Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            var mr = go.AddComponent<MeshRenderer>();
            mat = Visuals.Additive(Visuals.Glow, Color.white);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go.transform;
        }

        void OnDestroy()
        {
            foreach (Glow g in glows)
            {
                if (g.Go != null) Destroy(g.Go);
                foreach (Material m in new[] { g.CoreMat, g.HaloMat, g.HazeMat }) if (m != null) Destroy(m);
            }
            glows.Clear();
            byBullet.Clear();
            if (quad != null) Destroy(quad);
        }
    }
}
