using System.Collections.Generic;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// A model caught mid-glitch (the K.R.A.K.E.N. missile's sections): once the missile is fired, every
    /// <see cref="transformName"/> jerks now and then out of its rest pose (up to <see cref="distance"/> m and
    /// <see cref="angle"/> degrees) for a frame or few, and snaps back. The rest pose is the model's own (already skewed).
    /// Visual only: the collider doesn't move.
    /// </summary>
    public class ModuleFFWGlitch : PartModule
    {
        [KSPField] public string transformName = "glitch";
        [KSPField] public float distance = 0.03f;      // m
        [KSPField] public float angle = 6;             // degrees
        [KSPField] public float minGap = 0.04f;        // s between jerks, at random between these
        [KSPField] public float maxGap = 0.35f;
        [KSPField] public float minHold = 0.03f;       // s each jerk is held
        [KSPField] public float maxHold = 0.12f;

        sealed class Piece { public Transform T; public Vector3 Pos; public Quaternion Rot; public float Until; }
        readonly List<Piece> pieces = new List<Piece>();
        PartModule missile;
        float next;

        public override void OnStart(StartState state)
        {
            foreach (Transform t in part.FindModelTransforms(transformName))
                pieces.Add(new Piece { T = t, Pos = t.localPosition, Rot = t.localRotation, Until = -1 });
            if (pieces.Count == 0) { Log.Warn($"{part.partInfo?.title}: ModuleFFWGlitch: no transform {transformName}."); return; }
            if (!HighLogic.LoadedSceneIsFlight) return;
            Bda.Init();
            missile = Bda.FindMissile(part);
        }

        void Update()
        {
            if (pieces.Count == 0 || missile == null || !Bda.MissileFired(missile)) return;
            float now = Time.time;
            foreach (Piece p in pieces)
                if (p.Until >= 0 && now >= p.Until && p.T != null) { p.T.localPosition = p.Pos; p.T.localRotation = p.Rot; p.Until = -1; }
            if (now < next) return;
            next = now + Random.Range(minGap, maxGap);
            int count = Random.value < 0.3f ? 2 : 1;
            for (int i = 0; i < count; i++)
            {
                Piece p = pieces[Random.Range(0, pieces.Count)];
                if (p.T == null) continue;
                p.T.localPosition = p.Pos + Random.insideUnitSphere * distance;
                p.T.localRotation = p.Rot * Quaternion.Euler(Random.Range(-angle, angle), Random.Range(-angle, angle), Random.Range(-angle, angle) * 2);
                p.Until = now + Random.Range(minHold, maxHold);
            }
        }
    }
}
