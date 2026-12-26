using System.Collections.Generic;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// A model caught mid-glitch (the K.R.A.K.E.N. missile's sections): now and then every <see cref="transformName"/>
    /// jerks out of its rest pose (up to <see cref="distance"/> m and <see cref="angle"/> degrees) for a frame or few, and
    /// snaps back. The rest pose is the model's own (already skewed). On the rail and in the editor the jerks are small
    /// (<see cref="idleScale"/>) and rare (<see cref="idleMinGap"/>-<see cref="idleMaxGap"/> s apart); once the missile is
    /// fired they're full size and come every <see cref="minGap"/>-<see cref="maxGap"/> s.
    /// The KrakenGlitch shader is laid over the missile's meshes too (a <see cref="PartOverlay"/>): red and cyan copies a
    /// few cm to either side, jumping in glitchy steps (chromatic aberration); faint on the rail, strong once fired.
    /// Without the shader bundle, only the jerks. Visual only: the collider doesn't move.
    /// </summary>
    public class ModuleFFWGlitch : PartModule
    {
        [KSPField] public string transformName = "glitch";
        [KSPField] public float distance = 0.03f;      // m
        [KSPField] public float angle = 6;             // degrees
        [KSPField] public float minGap = 0.04f;        // s between jerks once fired, at random between these
        [KSPField] public float maxGap = 0.35f;
        [KSPField] public float minHold = 0.03f;       // s each jerk is held
        [KSPField] public float maxHold = 0.12f;
        [KSPField] public float burst = 0.3f;          // chance that a jerk throws more than one piece (each further one: half that)
        [KSPField] public float idleScale = 0.4f;      // the jerks' size on the rail and in the editor
        [KSPField] public float idleMinGap = 0.5f;     // s between them there
        [KSPField] public float idleMaxGap = 2.5f;
        [KSPField] public float ghostDistance = 0.04f; // m: how far the colour ghosts are pushed (once fired)
        [KSPField] public float idleGhost = 0.35f;     // their strength on the rail and in the editor (fired: 1)
        [KSPField] public float ghostSteps = 7;        // jumps a second

        static readonly int GlitchId = Shader.PropertyToID("_Glitch");
        sealed class Piece { public Transform T; public Vector3 Pos; public Quaternion Rot; public float Until; }
        readonly List<Piece> pieces = new List<Piece>();
        PartModule missile;
        PartOverlay overlay;
        float next, seed, ghost;

        public override void OnStart(StartState state)
        {
            Visuals.DropCopies(part, "FFW kraken glitch");
            foreach (Transform t in part.FindModelTransforms(transformName))
            {
                Transform rest = Visuals.AsMade(part, t);
                pieces.Add(new Piece { T = t, Pos = rest.localPosition, Rot = rest.localRotation, Until = -1 });
            }
            if (pieces.Count == 0) Log.Warn($"{part.partInfo?.title}: ModuleFFWGlitch: no transform {transformName}.");
            if (!HighLogic.LoadedSceneIsFlight && !HighLogic.LoadedSceneIsEditor) return;
            next = Time.time + Random.Range(idleMinGap, idleMaxGap);
            seed = Random.value * 100;
            ghost = idleGhost;
            FfwShaders.Load();
            if (FfwShaders.Glitch != null)
            {
                overlay = new PartOverlay(part, FfwShaders.Glitch, "FFW kraken glitch");
                if (overlay.Empty) { overlay.Destroy(); overlay = null; }
            }
            if (!HighLogic.LoadedSceneIsFlight) return;
            Bda.Init();
            missile = Bda.FindMissile(part);
        }

        void Update()
        {
            bool fired = missile != null && Bda.MissileFired(missile);
            if (overlay != null)
            {
                ghost = Mathf.MoveTowards(ghost, fired ? 1 : idleGhost, Time.deltaTime * 2);
                overlay.Block.SetVector(GlitchId, new Vector4(ghost, seed, ghostDistance, ghostSteps));
                overlay.Apply();
            }
            if (pieces.Count == 0) return;
            float now = Time.time;
            foreach (Piece p in pieces)
                if (p.Until >= 0 && now >= p.Until && p.T != null) { p.T.localPosition = p.Pos; p.T.localRotation = p.Rot; p.Until = -1; }
            if (now < next) return;
            float size = fired ? 1 : idleScale;
            next = now + (fired ? Random.Range(minGap, maxGap) : Random.Range(idleMinGap, idleMaxGap));
            int count = 1;
            for (float chance = burst; count < pieces.Count && Random.value < chance; chance *= 0.5f) count++;
            for (int i = 0; i < count; i++)
            {
                Piece p = pieces[Random.Range(0, pieces.Count)];
                if (p.T == null) continue;
                float a = angle * size;
                p.T.localPosition = p.Pos + Random.insideUnitSphere * distance * size;
                p.T.localRotation = p.Rot * Quaternion.Euler(Random.Range(-a, a), Random.Range(-a, a), Random.Range(-a, a) * 2);
                p.Until = now + Random.Range(minHold, maxHold);
            }
        }

        void OnDestroy() { overlay?.Destroy(); overlay = null; }
    }
}
