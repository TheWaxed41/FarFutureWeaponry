using System;
using System.IO;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// A planet's own colours, for its pieces' old faces: its picture from afar (whatever a texture mod has made of it), so
    /// that its light and dark areas and landmarks can still be told, burnt. Copied as it's struck, when it's sure to be loaded, and
    /// kept in PluginData for saves where it's long gone.
    /// </summary>
    internal sealed class OwnLook
    {
        const int W = 2048, H = 1024;
        static readonly string[] Names = { "_MainTex", "_ColorMap", "_ColorTex" };
        readonly string planet;
        Texture2D picture; bool fresh, tried;
        Vector4 onto; Matrix4x4 turn; bool fits, looked;       // (from a direction to a place on it)

        public OwnLook(string planet) { this.planet = planet; }
        string PathOf => Path.Combine(GroundSource.Files, planet + "-colours-1.bin");

        /// <summary>Copies it from the planet as it's now. (A moment's work: once each time it's struck.)</summary>
        public void Take(CelestialBody b)
        {
            Fit(b);
            if (fresh || !fits) return;
            fresh = true;
            Texture from = null;
            Renderer r = b.scaledBody != null ? b.scaledBody.GetComponent<Renderer>() : null;
            if (r != null)
                foreach (Material m in r.sharedMaterials)
                    foreach (string n in Names)
                        if (from == null && m != null && m.HasProperty(n) && m.GetTexture(n) is Texture t && t != null && t.width >= 256) from = t;
            if (from == null) { Log.Info($"superlaser: no picture of {planet} to colour its pieces from: the last one kept, if there is one"); return; }
            RenderTexture was = RenderTexture.active, rt = RenderTexture.GetTemporary(W, H, 0, RenderTextureFormat.ARGB32);
            try
            {
                Graphics.Blit(from, rt);
                RenderTexture.active = rt;
                var t = new Texture2D(W, H, TextureFormat.RGB24, true);
                t.ReadPixels(new Rect(0, 0, W, H), 0, 0); t.Apply(true, false);
                t.Compress(false);
                byte[] raw = t.GetRawTextureData();
                t.Apply(false, true);
                Use(t);
                string path = PathOf;
                System.Threading.ThreadPool.QueueUserWorkItem(_ =>
                {
                    try { Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllBytes(path, raw); }
                    catch (Exception e) { Log.Warn($"superlaser: keeping {planet}'s colours: {e.Message}"); }
                });
                Log.Info($"superlaser: {planet}'s colours taken for its pieces (from {from.name}, {from.width} x {from.height})");
            }
            finally { RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt); }
        }
        /// <summary>It's whole again: next time it's struck, look again.</summary>
        public void Forget() => fresh = false;

        void Use(Texture2D t)
        {
            if (picture != null) UnityEngine.Object.Destroy(picture);
            picture = t; t.wrapModeU = TextureWrapMode.Repeat; t.wrapModeV = TextureWrapMode.Clamp; t.filterMode = FilterMode.Trilinear; t.anisoLevel = 8; t.name = "FFW " + planet + "'s colours";
        }

        void Kept()
        {
            if (picture != null || tried) return;
            tried = true;
            try
            {
                if (!File.Exists(PathOf)) return;
                byte[] raw = File.ReadAllBytes(PathOf);
                var t = new Texture2D(W, H, TextureFormat.DXT1, true);
                if (t.GetRawTextureData().Length != raw.Length) { UnityEngine.Object.Destroy(t); return; }
                t.LoadRawTextureData(raw); t.Apply(false, true); Use(t);
            }
            catch (Exception e) { Log.Warn($"superlaser: {planet}'s colours, kept: {e.Message}"); }
        }

        // How its picture lies on it, from its mesh's own corners: how far round it starts, which way it goes, and up.
        void Fit(CelestialBody b)
        {
            if (looked || b.scaledBody == null || b.pqsController == null) return;
            Mesh m = b.scaledBody.GetComponent<MeshFilter>()?.sharedMesh;
            if (m == null) return;
            looked = true;
            turn = Matrix4x4.Rotate(Quaternion.Inverse(b.transform.rotation) * b.pqsController.transform.rotation);
            Vector3[] at = m.vertices; Vector2[] uv = m.uv;
            if (at.Length == 0 || uv.Length != at.Length) { Log.Info($"superlaser: {planet}'s mesh from afar can't be read: its pieces are plain rock"); return; }
            double best = 9;
            for (int way = -1; way <= 1; way += 2)
            {
                double s = 0, c = 0; int n = 0; double[] v = new double[4];      // (v against latitude: least squares)
                int step = Math.Max(1, at.Length / 3000);
                for (int i = 0; i < at.Length; i += step)
                {
                    Vector3 d = at[i].normalized; if (Math.Abs(d.y) > 0.9f) continue;
                    double off = (uv[i].x - way * Math.Atan2(d.z, d.x) / (2 * Math.PI)) * 2 * Math.PI, lat = Math.Asin(d.y) / Math.PI;
                    s += Math.Sin(off); c += Math.Cos(off); n++;
                    v[0] += lat; v[1] += uv[i].y; v[2] += lat * lat; v[3] += lat * uv[i].y;
                }
                if (n < 20) continue;
                double wrong = 1 - Math.Sqrt(s * s + c * c) / n, slope = (n * v[3] - v[0] * v[1]) / Math.Max(1e-9, n * v[2] - v[0] * v[0]);
                if (wrong >= best) continue;
                best = wrong; onto = new Vector4(way, (float)(Math.Atan2(s, c) / (2 * Math.PI)), (float)slope, (float)((v[1] - slope * v[0]) / n));
            }
            fits = best < 0.02 && Math.Abs(Math.Abs(onto.z) - 1) < 0.1;
            if (!fits) Log.Info($"superlaser: {planet}'s picture doesn't lie on it as a map ({best:0.000}, {onto}): its pieces are plain rock");
        }

        /// <summary>Its colours onto a piece's material.</summary>
        public void Dress(Material m, CelestialBody b)
        {
            Fit(b); Kept();
            bool on = picture != null && fits;
            m.SetFloat("_HasOwn", on ? 1 : 0);
            if (!on) return;
            m.SetTexture("_Own", picture); m.SetVector("_OwnOnto", onto); m.SetMatrix("_OwnTurn", turn);
        }
    }
}
