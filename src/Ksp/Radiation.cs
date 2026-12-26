using FarFutureWeaponry.Core;
using System.Collections.Generic;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// A lingering radiation cloud (1.9.0, the Photon Torpedo): a violet glow that stays where the warhead went off. Every
    /// Kerbal aboard a craft that comes inside it dies (unless armour above the weapon's penetration shields them), and
    /// its parts heat up, fast at the centre and hardly at all at the edge, so a craft that lingers in it cooks.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class Radiation : MonoBehaviour
    {
        sealed class Zone
        {
            public Vector3d Where; public float Radius, Seconds, Heat, Start, NextTick; public int Pen; public Color Colour;
            public Vessel Source;
            public readonly HashSet<Vessel> Killed = new HashSet<Vessel>();
            public readonly List<(Transform t, Vector3 offset, float size, float phase)> Puffs = new List<(Transform, Vector3, float, float)>();
            public Material Mat;
        }

        static readonly List<Zone> zones = new List<Zone>();
        const float Tick = 0.25f;

        internal static void Add(Vector3 at, float radius, float seconds, float heat, int pen, Color colour, Vessel source)
        {
            var z = new Zone
            {
                Where = Visuals.ToFrame(at), Radius = radius, Seconds = seconds, Heat = heat, Pen = pen, Colour = colour,
                Start = Time.time, NextTick = Time.time + 0.5f, Source = source,
                Mat = Visuals.Additive(Visuals.Glow, colour),
            };
            Mesh quad = Visuals.Quad();
            for (int i = 0; i < 14; i++)
            {
                var go = new GameObject("FFW radiation");
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = z.Mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                Vector3 off = i == 0 ? Vector3.zero : Random.insideUnitSphere * radius * 0.55f;
                z.Puffs.Add((go.transform, off, radius * (i == 0 ? 1.6f : Random.Range(0.6f, 1.1f)), Random.value * 6.28f));
            }
            zones.Add(z);
            Log.Info($"Radiation cloud: {radius:0} m for {seconds:0} s.");
        }

        void FixedUpdate()
        {
            float now = Time.time;
            for (int i = zones.Count - 1; i >= 0; i--)
            {
                Zone z = zones[i];
                if (now - z.Start > z.Seconds) { Dispose(z); zones.RemoveAt(i); continue; }
                if (now < z.NextTick) continue;
                z.NextTick = now + Tick;
                Vector3 c = Visuals.FromFrame(z.Where);
                float fade = Strength(z, now);
                foreach (Vessel v in new List<Vessel>(FlightGlobals.VesselsLoaded))       // (a kerbal on EVA killed goes from it)
                {
                    if (v == null || v.packed || TimeStop.Stopped(v)) continue;
                    if ((v.CoM - c).magnitude > z.Radius + 500) continue;
                    if (FieldManager.ClosestPart(v, c) > z.Radius) continue;
                    if (!z.Killed.Contains(v))
                    {
                        z.Killed.Add(v);
                        int killed = FieldManager.KillCrew(v, z.Pen);
                        if (killed > 0) Log.Info($"Radiation: {killed} Kerbal(s) aboard {v.vesselName} killed.");
                    }
                    foreach (Part p in v.parts)
                    {
                        if (p == null) continue;
                        float d = (p.transform.position - c).magnitude;
                        if (d > z.Radius) continue;
                        float k = 1 - d / z.Radius;
                        double dT = z.Heat * k * k * fade * Tick;
                        p.temperature += dT;
                        p.skinTemperature += dT;
                    }
                }
            }
        }

        /// <summary>Full strength for most of its life, fading over the last 30%.</summary>
        static float Strength(Zone z, float now)
        {
            float u = (now - z.Start) / z.Seconds;
            return Mathf.Clamp01(u / 0.03f) * Mathf.Clamp01((1 - u) / 0.3f);
        }

        void LateUpdate()
        {
            Camera cam = Visuals.Camera;
            if (cam == null) return;
            float now = Time.time;
            foreach (Zone z in zones)
            {
                Vector3 c = Visuals.FromFrame(z.Where);
                float s = Strength(z, now);
                Color col = z.Colour * (0.35f * s);
                col.a = 0.35f * s;
                if (z.Mat != null) z.Mat.SetColor("_TintColor", col);
                foreach (var (t, off, size, phase) in z.Puffs)
                {
                    if (t == null) continue;
                    float pulse = 1 + 0.08f * Mathf.Sin(now * 0.7f + phase);
                    Vector3 drift = off * (1 + 0.15f * (now - z.Start) / z.Seconds);
                    t.position = c + drift;
                    t.rotation = Quaternion.LookRotation(t.position - cam.transform.position, cam.transform.up);
                    t.localScale = Vector3.one * size * 2 * pulse;
                }
            }
        }

        static void Dispose(Zone z)
        {
            foreach (var (t, _, _, _) in z.Puffs) if (t != null) Destroy(t.gameObject);
            if (z.Mat != null) Destroy(z.Mat);
        }

        void OnDestroy()
        {
            foreach (Zone z in zones) Dispose(z);
            zones.Clear();
        }
    }

    /// <summary>
    /// The Photon Torpedo's steering thrusters (1.9.0): small violet jets flicker from the nozzles (thrusterNN, their +Z out
    /// of the nozzle) while it turns, and briefly as it clears its launcher. BDArmory does the steering (it has no fins).
    /// </summary>
    public class ModuleFFWThrusterPuffs : PartModule
    {
        [KSPField] public string thrusterPrefix = "thruster";
        [KSPField] public string color = "200, 160, 255, 255";
        [KSPField] public float length = 0.35f, width = 0.06f;
        [KSPField] public float fullTurnDPS = 25;      // the turn rate at which every jet fires

        readonly List<(Transform t, LineRenderer lr)> jets = new List<(Transform, LineRenderer)>();
        PartModule missile;
        float firedAt = -1;
        Quaternion lastRot;

        public override void OnStart(StartState state)
        {
            if (!HighLogic.LoadedSceneIsFlight) return;
            Bda.Init();
            missile = Bda.FindMissile(part);
            Color c = Rgba.Parse(color, new Rgba(0.8f, 0.6f, 1, 1)).ToColor();
            Material mat = Visuals.Additive(Visuals.Glow, c);
            for (int i = 0; i < 32; i++)
            {
                Transform t = part.FindModelTransform(thrusterPrefix + i.ToString("00"));
                if (t == null) break;
                var go = new GameObject("FFW jet");
                go.transform.SetParent(t, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.positionCount = 2;
                lr.SetPosition(0, Vector3.zero); lr.SetPosition(1, Vector3.forward * length);
                lr.startWidth = width; lr.endWidth = width * 0.2f;
                lr.sharedMaterial = mat;
                lr.startColor = Color.white; lr.endColor = new Color(1, 1, 1, 0);
                lr.enabled = false;
                jets.Add((t, lr));
            }
            lastRot = part.transform.rotation;
        }

        public void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || jets.Count == 0) return;
            bool flying = missile != null && Bda.MissileFired(missile);
            if (flying && firedAt < 0) firedAt = Time.time;
            float turn = Quaternion.Angle(lastRot, part.transform.rotation) / Mathf.Max(1e-4f, TimeWarp.fixedDeltaTime);
            lastRot = part.transform.rotation;
            float chance = !flying ? 0 : Time.time - firedAt < 0.6f ? 0.6f : Mathf.Clamp01(turn / fullTurnDPS) * 0.9f;
            foreach (var (_, lr) in jets)
            {
                if (lr == null) continue;
                bool on = Random.value < chance;
                lr.enabled = on;
                if (on) lr.SetPosition(1, Vector3.forward * length * Random.Range(0.6f, 1.1f));
            }
        }
    }
}
