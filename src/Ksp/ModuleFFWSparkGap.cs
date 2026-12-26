using System.Collections.Generic;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// Electric sparks jumping between points on a model (the Telemetry Leech's tooth tips): the children of
    /// <see cref="pointsTransform"/>. Each frame a few short, jagged, flickering blue lines join a point to one of its
    /// neighbours (within <see cref="reach"/>), arcing a little forward (the parent's +z) as they go. A few at a time on
    /// the rail and in the editor (<see cref="idleSparks"/>), more once fired (<see cref="firedSparks"/>).
    /// </summary>
    public class ModuleFFWSparkGap : PartModule
    {
        [KSPField] public string pointsTransform = "sparkPoints";
        [KSPField] public string color = "110, 190, 255, 255";
        [KSPField] public float reach = 0.05f;          // m: the longest gap a spark jumps
        [KSPField] public float width = 0.0035f;
        [KSPField] public int idleSparks = 2;
        [KSPField] public int firedSparks = 7;
        [KSPField] public float hold = 0.06f;           // s a spark stays on one gap before it jumps elsewhere
        [KSPField] public float burstSeconds = 0.4f;    // on a gun (1.5.0): fired sparks for this long after each shot

        Transform root;
        readonly List<Vector3> points = new List<Vector3>();
        readonly List<List<int>> near = new List<List<int>>();
        readonly List<Spark> sparks = new List<Spark>();
        Material mat;
        PartModule missile;
        IFFWActivity gun;              // (a gun's ModuleFFWWeaponState: its shots)
        Color colour;
        const int Kinks = 6;

        sealed class Spark { public LineRenderer Line; public int A, B; public float Until; }

        public override void OnStart(StartState state)
        {
            if (!HighLogic.LoadedSceneIsFlight && !HighLogic.LoadedSceneIsEditor) return;
            Visuals.DropCopies(part, "FFW spark");
            root = part.FindModelTransform(pointsTransform);
            if (root == null) { Log.Warn($"{part.partInfo?.title}: ModuleFFWSparkGap: no transform {pointsTransform}."); return; }
            foreach (Transform c in root) points.Add(c.localPosition);
            for (int i = 0; i < points.Count; i++)
            {
                var n = new List<int>();
                for (int j = 0; j < points.Count; j++)
                    if (j != i && (points[i] - points[j]).sqrMagnitude <= reach * reach) n.Add(j);
                near.Add(n);
            }
            if (points.Count < 2) { root = null; return; }
            colour = Core.Rgba.Parse(color, new Core.Rgba(0.45f, 0.75f, 1, 1)).ToColor();
            mat = Visuals.Additive(Visuals.White, new Color(colour.r * 0.6f, colour.g * 0.6f, colour.b * 0.6f, 0.6f));
            for (int i = 0; i < Mathf.Max(idleSparks, firedSparks); i++)
            {
                var go = new GameObject("FFW spark");
                go.layer = root.gameObject.layer;
                go.transform.SetParent(root, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = false; lr.positionCount = Kinks; lr.sharedMaterial = mat;
                lr.widthMultiplier = width; lr.numCapVertices = 0;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false;
                lr.enabled = false;
                sparks.Add(new Spark { Line = lr, A = -1 });
            }
            if (HighLogic.LoadedSceneIsFlight)
            {
                Bda.Init(); missile = Bda.FindMissile(part);
                if (missile == null) gun = part.FindModuleImplementing<ModuleFFWWeaponState>();
            }
        }

        void Update()
        {
            if (root == null) return;
            bool firing = missile != null ? Bda.MissileFired(missile)
                : gun != null && gun.LastEvent >= 0 && Time.time - gun.LastEvent < burstSeconds;
            int live = firing ? firedSparks : idleSparks;
            for (int i = 0; i < sparks.Count; i++)
            {
                Spark s = sparks[i];
                if (s.Line == null) continue;
                if (i >= live || Random.value < 0.25f) { s.Line.enabled = false; continue; }   // (flickering)
                if (s.A < 0 || Time.time > s.Until) Pick(s);
                if (s.A < 0) { s.Line.enabled = false; continue; }
                Draw(s);
            }
        }

        void Pick(Spark s)
        {
            s.A = -1;
            for (int tries = 0; tries < 6; tries++)
            {
                int a = Random.Range(0, points.Count);
                if (near[a].Count == 0) continue;
                s.A = a; s.B = near[a][Random.Range(0, near[a].Count)];
                s.Until = Time.time + hold * Random.Range(0.5f, 1.5f);
                return;
            }
        }

        /// <summary>A jagged line from A to B, bowed forward, jittered fresh every frame.</summary>
        void Draw(Spark s)
        {
            Vector3 a = points[s.A], b = points[s.B], d = b - a;
            float len = d.magnitude;
            Vector3 side = Vector3.Cross(d, Vector3.forward);
            if (side.sqrMagnitude < 1e-10f) side = Vector3.Cross(d, Vector3.up);
            side.Normalize();
            for (int k = 0; k < Kinks; k++)
            {
                float t = k / (float)(Kinks - 1);
                Vector3 p = a + d * t + Vector3.forward * (Mathf.Sin(t * Mathf.PI) * len * 0.35f);
                if (k > 0 && k < Kinks - 1) p += (side * Random.Range(-1f, 1f) + Random.insideUnitSphere * 0.5f) * len * 0.18f;
                s.Line.SetPosition(k, p);
            }
            float bright = Random.Range(0.6f, 1f);
            s.Line.startColor = s.Line.endColor = new Color(1, 1, 1, bright);
            s.Line.enabled = true;
        }

        void OnDestroy()
        {
            foreach (Spark s in sparks) if (s.Line != null) Destroy(s.Line.gameObject);
            if (mat != null) Destroy(mat);
        }
    }
}
