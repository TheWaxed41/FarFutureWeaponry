using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// The Quantum Phase-Shift Missile never quite all in one place: the PhaseBlur shader laid over its meshes (a
    /// <see cref="PartOverlay"/>): a shimmer on the missile and faint ghost copies of its outline hopping about it.
    /// Dim on the rail (<see cref="idleStrength"/>), stronger once fired, and stronger still as it closes on its target
    /// (ModuleFFWSeeker's), peaking where ModuleFFWPhase takes it out of phase. Without the shader bundle, nothing.
    /// </summary>
    public class ModuleFFWPhaseBlur : PartModule
    {
        [KSPField] public string color = "80, 225, 255, 255";
        [KSPField] public float idleStrength = 0.3f;
        [KSPField] public float firedStrength = 0.8f;
        [KSPField] public float closeStrength = 1.6f;      // at the phase-out range
        [KSPField] public float closeFrom = 1000;          // m from the target where it starts to build
        [KSPField] public float ghostDistance = 0.45f;     // m: how far the ghosts stray

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int BlurId = Shader.PropertyToID("_Blur");
        PartOverlay overlay;
        PartModule missile;
        ModuleFFWSeeker seeker;
        ModuleFFWPhase phase;
        float seed, strength;

        public override void OnStart(StartState state)
        {
            if (!HighLogic.LoadedSceneIsFlight && !HighLogic.LoadedSceneIsEditor) return;
            FfwShaders.Load();
            if (FfwShaders.PhaseBlur == null) return;
            Visuals.DropCopies(part, "FFW phase blur");
            overlay = new PartOverlay(part, FfwShaders.PhaseBlur, "FFW phase blur");
            if (overlay.Empty) { overlay.Destroy(); overlay = null; return; }
            overlay.Block.SetColor(ColorId, Core.Rgba.Parse(color, new Core.Rgba(0.3f, 0.88f, 1, 1)).ToColor());
            seed = Random.value * 100;
            strength = idleStrength;
            if (HighLogic.LoadedSceneIsFlight)
            {
                Bda.Init();
                missile = Bda.FindMissile(part);
                seeker = part.FindModuleImplementing<ModuleFFWSeeker>();
                phase = part.FindModuleImplementing<ModuleFFWPhase>();
            }
        }

        void Update()
        {
            if (overlay == null) return;
            float want = idleStrength;
            if (missile != null && Bda.MissileFired(missile))
            {
                want = firedStrength;
                Vessel t = seeker != null ? seeker.Target : null;
                if (t != null && t.loaded)
                {
                    float near = phase != null ? phase.teleportRange : 100;
                    float d = Vector3.Distance(part.transform.position, t.CoM);
                    want = Mathf.Lerp(firedStrength, closeStrength, Mathf.Clamp01((closeFrom - d) / Mathf.Max(1, closeFrom - near)));
                }
            }
            strength = Mathf.MoveTowards(strength, want, Time.deltaTime * 1.5f);
            overlay.Block.SetVector(BlurId, new Vector4(strength, seed, ghostDistance, 0));
            overlay.Apply();
        }

        void OnDestroy() { overlay?.Destroy(); overlay = null; }
    }
}
