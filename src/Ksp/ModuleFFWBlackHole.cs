using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// The Gravity Bomb's core as a tiny black hole: puts the BlackHole shader (gravitational lensing, a photon ring and a
    /// swirling accretion) on the model's <see cref="coreTransform"/> sphere. Listed before ModuleFFWArmGlow in the part, so
    /// ArmGlow finds the new material and drives its _EmissiveColor (dim on the rail, bright once armed). Without the
    /// shader bundle the core keeps its plain glowing violet material.
    /// </summary>
    public class ModuleFFWBlackHole : PartModule
    {
        [KSPField] public string coreTransform = "core";
        [KSPField] public float meshRadius = 0.18f;     // the core sphere's radius in the model (m)
        [KSPField] public float horizon = 0.36f;        // the black disc, as a share of meshRadius
        [KSPField] public float ring = 0.42f;           // the photon ring
        [KSPField] public float lens = 0.35f;           // how strongly the background bends round it
        [KSPField] public float spin = 1.2f;            // the accretion's turning speed
        [KSPField] public float twist = 2.5f;           // how tightly it spirals

        static readonly int EmissiveId = Shader.PropertyToID("_EmissiveColor");
        static readonly int ShapeId = Shader.PropertyToID("_Shape");
        static readonly int SwirlId = Shader.PropertyToID("_Swirl");
        Material mat;

        public override void OnStart(StartState state)
        {
            FfwShaders.Load();
            if (FfwShaders.BlackHole == null) return;
            Transform t = part.FindModelTransform(coreTransform);
            Renderer r = t != null ? t.GetComponent<Renderer>() : null;
            if (r == null) { Log.Warn($"{part.partInfo?.name}: no core renderer \"{coreTransform}\" for the black hole."); return; }
            mat = new Material(FfwShaders.BlackHole);
            Material old = r.sharedMaterial;
            if (old != null && old.HasProperty(EmissiveId)) mat.SetColor(EmissiveId, old.GetColor(EmissiveId));
            mat.SetVector(ShapeId, new Vector4(meshRadius, horizon, ring, lens));
            mat.SetVector(SwirlId, new Vector4(spin, twist, 0, 0));
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void OnDestroy() { if (mat != null) Destroy(mat); }
    }
}
