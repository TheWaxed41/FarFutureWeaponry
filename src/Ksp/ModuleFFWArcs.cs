using System.Collections.Generic;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// Electric arcs crackling off a point on a model (the Seismic Charge's node) once the weapon is dropped and armed:
    /// a few jagged, flickering lines of light leaping out from <see cref="nodeTransform"/> and snapping back.
    /// </summary>
    public class ModuleFFWArcs : PartModule
    {
        [KSPField] public string nodeTransform = "arcNode";
        [KSPField] public string color = "120, 190, 255, 255";
        [KSPField] public float armDelay = 1;
        [KSPField] public float length = 0.45f;
        [KSPField] public float width = 0.02f;
        [KSPField] public int arcs = 4;

        Transform node;
        PartModule missile;
        float firedAt = -1;
        readonly List<LineRenderer> lines = new List<LineRenderer>();
        Material mat;
        Color colour;
        const int Points = 7;

        public override void OnStart(StartState state)
        {
            if (!HighLogic.LoadedSceneIsFlight) return;
            node = part.FindModelTransform(nodeTransform);
            Bda.Init(); missile = Bda.FindMissile(part);
            colour = Core.Rgba.Parse(color, new Core.Rgba(0.5f, 0.75f, 1, 1)).ToColor();
        }

        void Build()
        {
            mat = Visuals.Additive(Visuals.White, new Color(colour.r * 0.5f, colour.g * 0.5f, colour.b * 0.5f, 0.5f));
            for (int i = 0; i < arcs; i++)
            {
                var go = new GameObject("FFW arc");
                go.transform.SetParent(node, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = false; lr.positionCount = Points; lr.sharedMaterial = mat;
                lr.widthMultiplier = width; lr.numCapVertices = 0;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false;
                lines.Add(lr);
            }
        }

        void Update()
        {
            if (node == null || missile == null) return;
            if (firedAt < 0) { if (Bda.MissileFired(missile)) firedAt = Time.time; else return; }
            if (Time.time - firedAt < armDelay) return;
            if (lines.Count == 0) Build();
            foreach (LineRenderer lr in lines)
            {
                if (lr == null) continue;
                bool on = Random.value < 0.6f;         // (flickering: each arc there most frames, not all)
                lr.enabled = on;
                if (!on) continue;
                // A jagged line out of the node, roughly away from the hull (the node's up), bending as it goes.
                Vector3 dir = (Vector3.up + Random.insideUnitSphere * 0.9f).normalized;
                Vector3 p = Vector3.zero;
                float step = length * Random.Range(0.5f, 1.2f) / (Points - 1);
                for (int k = 0; k < Points; k++)
                {
                    lr.SetPosition(k, p);
                    p += (dir + Random.insideUnitSphere * 0.7f).normalized * step;
                }
                float a = Random.Range(0.5f, 1f);
                lr.startColor = new Color(1, 1, 1, a); lr.endColor = new Color(colour.r, colour.g, colour.b, 0);
            }
        }

        void OnDestroy() { if (mat != null) Destroy(mat); }
    }
}
