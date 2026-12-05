using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// A Kerbal possessed by the Living Flesh, made to look it: on their IVA model (which their portrait films too) and
    /// on their EVA model. Their skin goes a sickly raw red, their pupils glow red, their eyes go bloodshot, and lumps of
    /// flesh (and a third eye) grow on their head and body, throbbing; each lump rides the bone nearest it, so it moves
    /// with them. Added by <see cref="FleshScenario"/>'s scan; the copies of the materials it tints are its own.
    /// </summary>
    internal sealed class FleshKerbal : MonoBehaviour
    {
        static readonly Color Skin = new Color(0.95f, 0.42f, 0.4f, 1);
        static readonly Color Bloodshot = new Color(1, 0.62f, 0.6f, 1);
        static readonly Color Pupil = new Color(0.9f, 0.05f, 0.04f, 1);
        static readonly int EmissiveId = Shader.PropertyToID("_EmissiveColor");

        sealed class Lump { public Transform T; public Vector3 Size; public float Phase, Rate; }
        readonly List<Lump> lumps = new List<Lump>();
        readonly List<Material> owned = new List<Material>();
        readonly List<Material> pupils = new List<Material>();
        readonly List<GameObject> added = new List<GameObject>();

        /// <summary>Make this model (a Kerbal's IVA model, or an EVA Kerbal's part) look possessed, once.</summary>
        public static void Mark(GameObject model, string name, Kerbal kerbal)
        {
            if (model == null || model.GetComponent<FleshKerbal>() != null) return;
            try { model.AddComponent<FleshKerbal>().Build(name, kerbal); }
            catch (Exception e) { Bda.WarnOnce("fleshkerbal", "Living Flesh: couldn't change a possessed Kerbal's look: " + e.Message); }
        }

        static bool Skip(string n) =>
            n.Contains("helmet") || n.Contains("visor") || n.Contains("flag") || n.Contains("jetpack") || n.Contains("chute") ||
            n.Contains("light") || n.Contains("flare") || n.Contains("backpack") || n.Contains("cargo") || n.Contains("tank");

        static bool IsSkin(string n) => n.Contains("head") || n.Contains("hand") || n.Contains("polysurface");

        void Build(string name, Kerbal kerbal)
        {
            FleshGrowth.Prepare();
            var rng = new System.Random(name != null ? name.GetHashCode() : 1);
            var heads = new HashSet<Renderer>();
            if (kerbal != null && kerbal.HeadRenderers != null) foreach (Renderer r in kerbal.HeadRenderers) if (r != null) heads.Add(r);

            Bounds head = default, body = default; bool haveHead = false, haveBody = false;
            int layer = gameObject.layer;
            var bones = new List<Transform>();
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r is ParticleSystemRenderer || r.GetComponentInParent<FleshGrowth>() != null) continue;
                string n = r.name.ToLowerInvariant();
                if (Skip(n)) continue;
                if (r is SkinnedMeshRenderer sk && sk.bones != null) foreach (Transform b in sk.bones) if (b != null) bones.Add(b);
                layer = r.gameObject.layer;
                bool isHead = heads.Contains(r) || n.Contains("head");
                if (isHead) { if (!haveHead) { head = r.bounds; haveHead = true; } else head.Encapsulate(r.bounds); }
                else if (!n.Contains("eye") && !n.Contains("pupil") && !n.Contains("teeth") && !n.Contains("tongue"))
                { if (!haveBody) { body = r.bounds; haveBody = true; } else body.Encapsulate(r.bounds); }

                Material[] ms = r.materials;
                owned.AddRange(ms);
                foreach (Material m in ms)
                {
                    if (m == null || !m.HasProperty("_Color")) continue;
                    if (n.Contains("pupil"))
                    {
                        m.color = Pupil;
                        if (m.HasProperty(EmissiveId)) pupils.Add(m);
                    }
                    else if (n.Contains("eye")) m.color = Bloodshot;
                    else if (n.Contains("teeth") || n.Contains("tongue")) m.color *= new Color(0.8f, 0.55f, 0.5f, 1);
                    else if (isHead || IsSkin(n)) m.color *= Skin;
                    else m.color *= new Color(0.85f, 0.7f, 0.7f, 1);     // (the suit, stained)
                }
            }

            // Flesh on the head (round the back, top and sides, clear of the face) and on the body.
            if (haveHead)
            {
                float r = head.extents.magnitude * 0.6f;
                Vector3 fwd = kerbal != null && kerbal.headTransform != null ? kerbal.headTransform.forward : transform.forward;
                Vector3 up = transform.up;
                for (int i = 0; i < 5; i++)
                {
                    Vector3 d = Rand(rng);
                    if (Vector3.Dot(d, fwd) > 0.3f) d = Vector3.Reflect(d, fwd);           // (not over the face)
                    d = (d + up * 0.4f).normalized;
                    AddLump(rng, head.center + d * r * 0.85f, d, r * (float)Lerp(rng, 0.28f, 0.48f), bones, layer);
                }
                // A third eye, high on the forehead, staring out.
                Vector3 brow = (fwd * 0.8f + up * 0.6f).normalized;
                AddEye(head.center + brow * r * 0.9f, brow, r * 0.32f, bones, layer);
            }
            if (haveBody)
            {
                float r = Mathf.Min(body.extents.x, body.extents.z) * 0.9f + 0.01f;
                for (int i = 0; i < 6; i++)
                {
                    Vector3 d = Rand(rng); d.y *= 0.4f; d.Normalize();
                    Vector3 at = body.center + new Vector3(0, body.extents.y * (float)Lerp(rng, -0.1f, 0.6f), 0) + d * r * 0.8f;
                    AddLump(rng, at, d, Mathf.Max(0.02f, r * (float)Lerp(rng, 0.3f, 0.55f)), bones, layer);
                }
            }
            Log.Info($"{name}: possessed look applied ({lumps.Count} lumps{(haveHead ? ", third eye" : "")}).");
        }

        static Vector3 Rand(System.Random rng)
        {
            double z = rng.NextDouble() * 2 - 1, a = rng.NextDouble() * Math.PI * 2, s = Math.Sqrt(1 - z * z);
            return new Vector3((float)(s * Math.Cos(a)), (float)z, (float)(s * Math.Sin(a)));
        }

        static double Lerp(System.Random rng, float lo, float hi) => lo + rng.NextDouble() * (hi - lo);

        Transform Nearest(List<Transform> bones, Vector3 at)
        {
            Transform best = transform; float d = float.MaxValue;
            foreach (Transform b in bones)
            {
                float e = (b.position - at).sqrMagnitude;
                if (e < d) { d = e; best = b; }
            }
            return best;
        }

        GameObject Piece(string n, Mesh mesh, Material mat, int layer)
        {
            var g = new GameObject(n);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.layer = layer;
            added.Add(g);
            return g;
        }

        void AddLump(System.Random rng, Vector3 at, Vector3 normal, float size, List<Transform> bones, int layer)
        {
            GameObject g = Piece("FFW flesh lump", FleshGrowth.blobs[rng.Next(FleshGrowth.blobs.Length)], FleshGrowth.material, layer);
            g.transform.position = at;
            g.transform.rotation = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0, (float)rng.NextDouble() * 360, 0);
            g.transform.SetParent(Nearest(bones, at), true);
            var size3 = new Vector3(size * (float)Lerp(rng, 0.8f, 1.4f), size * (float)Lerp(rng, 0.5f, 0.9f), size * (float)Lerp(rng, 0.8f, 1.4f));
            SetWorldScale(g.transform, size3);
            lumps.Add(new Lump { T = g.transform, Size = g.transform.localScale, Phase = (float)Lerp(rng, 0, 6.3f), Rate = (float)Lerp(rng, 1.5f, 3.5f) });
        }

        void AddEye(Vector3 at, Vector3 normal, float size, List<Transform> bones, int layer)
        {
            if (FleshGrowth.eyeball == null || FleshGrowth.eyeMaterial == null) return;
            GameObject sock = Piece("FFW flesh socket", FleshGrowth.blobs[0], FleshGrowth.material, layer);
            sock.transform.position = at - normal * size * 0.2f;
            sock.transform.rotation = Quaternion.FromToRotation(Vector3.up, normal);
            Transform bone = Nearest(bones, at);
            sock.transform.SetParent(bone, true);
            SetWorldScale(sock.transform, new Vector3(size * 1.6f, size * 0.8f, size * 1.6f));
            GameObject eye = Piece("FFW flesh eye", FleshGrowth.eyeball, FleshGrowth.eyeMaterial, layer);
            eye.transform.position = at;
            eye.transform.rotation = Quaternion.LookRotation(normal);        // (the ball's pupil is its +z)
            eye.transform.SetParent(bone, true);
            SetWorldScale(eye.transform, Vector3.one * size);
        }

        static void SetWorldScale(Transform t, Vector3 world)
        {
            Vector3 p = t.parent != null ? t.parent.lossyScale : Vector3.one;
            t.localScale = new Vector3(world.x / Mathf.Max(1e-5f, Mathf.Abs(p.x)), world.y / Mathf.Max(1e-5f, Mathf.Abs(p.y)), world.z / Mathf.Max(1e-5f, Mathf.Abs(p.z)));
        }

        void Update()
        {
            float t = Time.time;
            foreach (Lump l in lumps)
                if (l.T != null) l.T.localScale = l.Size * (1 + 0.08f * Mathf.Sin(t * l.Rate + l.Phase));
            Color glow = Pupil * (0.9f + 0.4f * Mathf.Sin(t * 2.3f)); glow.a = 1;
            foreach (Material m in pupils) if (m != null) m.SetColor(EmissiveId, glow);
        }

        void OnDestroy()
        {
            foreach (GameObject g in added) if (g != null) Destroy(g);
            foreach (Material m in owned) if (m != null) Destroy(m);
        }
    }

    /// <summary>
    /// Nobody sees through a possessed Kerbal's eyes: a prefix on KSP's CameraManager.SetCameraIVA(Kerbal, bool) (the
    /// portraits, the IVA key and cycling through the crew all go through it) moves the view on to the next Kerbal aboard
    /// who isn't possessed, or refuses when there is none.
    /// </summary>
    internal static class FleshEyes
    {
        static bool patched;
        static float nextSay;

        public static void Patch()
        {
            if (patched) return;
            patched = true;
            MethodInfo m = typeof(CameraManager).GetMethod("SetCameraIVA", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(Kerbal), typeof(bool) }, null);
            if (m == null || !HarmonyBridge.Prefix(m, typeof(FleshEyes).GetMethod(nameof(Prefix), BindingFlags.Static | BindingFlags.NonPublic)))
                Log.Warn("Living Flesh: couldn't patch CameraManager.SetCameraIVA: possessed Kerbals' IVA views stay open.");
        }

        static bool Possessed(Kerbal k) => k != null && k.protoCrewMember != null && FleshScenario.Possessed(k.protoCrewMember.name);

        /// <summary>The next Kerbal aboard (after <paramref name="from"/>, in crew order) who isn't possessed, or null.</summary>
        public static Kerbal Healthy(Vessel v, Kerbal from)
        {
            if (v == null) return null;
            List<ProtoCrewMember> crew = v.GetVesselCrew();
            int start = from != null ? crew.IndexOf(from.protoCrewMember) : -1;
            for (int i = 1; i <= crew.Count; i++)
            {
                ProtoCrewMember c = crew[((start + i) % crew.Count + crew.Count) % crew.Count];
                if (c?.KerbalRef != null && c.KerbalRef.state == Kerbal.States.ALIVE && !FleshScenario.Possessed(c.name)) return c.KerbalRef;
            }
            return null;
        }

        static void Say(string text)
        {
            if (Time.unscaledTime < nextSay) return;
            nextSay = Time.unscaledTime + 3;
            ScreenMessages.PostScreenMessage($"<color=#ff5040>{text}</color>", 3, ScreenMessageStyle.UPPER_CENTER);
        }

        static bool Prefix(CameraManager __instance, ref Kerbal kerbal, ref bool __result)
        {
            try
            {
                if (!Possessed(kerbal)) return true;
                Kerbal other = Healthy(FlightGlobals.ActiveVessel, kerbal);
                string who = kerbal.protoCrewMember.name;
                if (other == null)
                {
                    Say($"{who} is possessed by the Living Flesh: you can't see through their eyes.");
                    __result = false;
                    return false;
                }
                if (other == __instance.IVACameraActiveKerbal && __instance.currentCameraMode == CameraManager.CameraMode.IVA)
                {
                    Say($"{who} is possessed by the Living Flesh: you can't see through their eyes.");
                    __result = true;        // (stay with the one already looked through: KSP would take this for "leave IVA")
                    return false;
                }
                Say($"{who} is possessed: looking through {other.protoCrewMember.name}'s eyes instead.");
                kerbal = other;
                return true;
            }
            catch (Exception e) { Bda.WarnOnce("flesheyes", "Living Flesh: " + e.Message); return true; }
        }

        /// <summary>The Kerbal being looked through has just been possessed: move on (or back to the outside view).</summary>
        public static void Check()
        {
            CameraManager cm = CameraManager.Instance;
            if (cm == null || cm.currentCameraMode != CameraManager.CameraMode.IVA || !Possessed(cm.IVACameraActiveKerbal)) return;
            Kerbal other = Healthy(FlightGlobals.ActiveVessel, cm.IVACameraActiveKerbal);
            if (other != null) cm.SetCameraIVA(other, true);
            else { Say("The Living Flesh has your Kerbal's eyes."); cm.SetCameraFlight(); }
        }
    }
}
