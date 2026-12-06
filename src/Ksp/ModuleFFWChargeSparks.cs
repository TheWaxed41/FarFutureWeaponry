using FarFutureWeaponry.Core;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// Electric sparks crackling along a barrel while its BDArmory weapon charges (ChargeTime), building up to the
    /// shot: they start on a cylinder of <see cref="radius"/> round the barrel's axis (just outside its surface, so the
    /// gun's own geometry doesn't hide them) over <see cref="barrelLength"/> behind the transform, and fly outwards; with a flickering light and a charge-up sound made in code that lasts the whole charge (BDArmory plays
    /// its charge clip once, so a short clip goes quiet partway through; give the weapon a silent chargeSoundPath).
    /// Reads the weapon's charging state; adds nothing to the weapon itself.
    /// </summary>
    public class ModuleFFWChargeSparks : PartModule
    {
        [KSPField] public string sparkTransformName = "fireTransform";
        [KSPField] public string color = "110, 170, 255, 255";
        [KSPField] public float rate = 160;            // sparks per second just before the shot
        [KSPField] public float barrelLength = 1.5f;   // m behind the transform the sparks spread along
        [KSPField] public float radius = 0.15f;        // m round the barrel's axis: just outside the barrel
        [KSPField] public float sparkSpeed = 5;
        [KSPField] public float sparkLife = 0.22f;
        [KSPField] public float sparkSize = 0.04f;
        [KSPField] public float lightRange = 8;
        [KSPField] public float lightIntensity = 2.5f;
        [KSPField] public bool chargeSound = true;
        [KSPField] public float soundVolume = 0.8f;
        [KSPField] public float soundRange = 600;      // m the sound carries

        PartModule weapon;
        ParticleSystem sparks;
        Light glow;
        Material mat;
        bool wasCharging;
        float chargeStart, chargeTime;
        AudioSource audio;
        AudioClip clip;

        public override void OnStart(StartState state)
        {
            if (!HighLogic.LoadedSceneIsFlight) return;
            Bda.Init();
            weapon = Bda.FindWeapon(part);
            Transform tf = part.FindModelTransform(sparkTransformName);
            if (weapon == null || tf == null)
            {
                Log.Warn($"{part.partInfo?.title}: no {(weapon == null ? "BDArmory weapon" : "transform " + sparkTransformName)}; no charge sparks.");
                enabled = false;
                return;
            }
            Log.Info($"{part.partInfo?.title}: charge sparks on {tf.name} ({(chargeSound ? "with" : "no")} charge sound).");
            Color c = Rgba.Parse(color, new Rgba(0.43f, 0.67f, 1, 1)).ToColor();
            var go = new GameObject("FFW charge sparks");
            go.transform.SetParent(tf, false);
            sparks = go.AddComponent<ParticleSystem>();
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = sparks.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1;
            main.startLifetime = new ParticleSystem.MinMaxCurve(sparkLife * 0.4f, sparkLife);
            main.startSpeed = new ParticleSystem.MinMaxCurve(sparkSpeed * 0.3f, sparkSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(sparkSize * 0.5f, sparkSize);
            main.startColor = new ParticleSystem.MinMaxGradient(c, Color.Lerp(c, Color.white, 0.6f));
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 400;
            var shape = sparks.shape;
            shape.enabled = false;                 // (emitted by hand: see Emit)
            var fade = sparks.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
            fade.color = g;
            var emission = sparks.emission;
            emission.rateOverTime = 0;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.04f;
            r.lengthScale = 2;
            mat = Visuals.Additive(Visuals.Glow, new Color(c.r, c.g, c.b, 0.5f));
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            sparks.Play();

            glow = go.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = c;
            glow.range = lightRange;
            glow.intensity = 0;
            glow.shadows = LightShadows.None;
            glow.enabled = false;

            if (chargeSound)
            {
                audio = gameObject.AddComponent<AudioSource>();
                audio.playOnAwake = false;
                audio.loop = false;
                audio.spatialBlend = 1;
                audio.dopplerLevel = 0;
                audio.rolloffMode = AudioRolloffMode.Logarithmic;
                audio.minDistance = 5;
                audio.maxDistance = soundRange;
            }
        }

        void PlayCharge(float seconds)
        {
            if (audio == null || seconds <= 0) return;
            if (clip == null || Mathf.Abs(clip.length - seconds) > 0.01f)
            {
                if (clip != null) Destroy(clip);
                const int rate = 44100;
                float[] data = ChargeSound.Generate(rate, seconds, part.flightID != 0 ? (int)part.flightID : 1);
                clip = AudioClip.Create("FFW charge", data.Length, 1, rate, false);
                clip.SetData(data, 0);
            }
            audio.clip = clip;
            audio.volume = soundVolume * GameSettings.SHIP_VOLUME;
            audio.Play();
        }

        bool active;
        int logged;
        float owed;

        /// <summary>Sparks off the barrel's surface: a random point on the cylinder, flying outwards and a little along.</summary>
        void Emit(int n)
        {
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                float a = Random.value * Mathf.PI * 2;
                Vector3 radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                ep.position = radial * radius + new Vector3(0, 0, -Random.value * barrelLength);
                ep.velocity = (radial + Random.insideUnitSphere * 0.6f).normalized * sparkSpeed * Random.Range(0.3f, 1f);
                sparks.Emit(ep, 1);
            }
        }

        void Update()
        {
            if (sparks == null) return;
            bool charging = Bda.IsCharging(weapon) && !vessel.packed;
            float now = Time.time;
            if (charging && !wasCharging && !active)
            {
                chargeStart = now;
                chargeTime = Mathf.Max(0.1f, Bda.ChargeTime(weapon));
                active = true;
                PlayCharge(chargeTime);
            }
            if (!charging && wasCharging && logged < 3)
            {
                logged++;     // (diagnostics: how long BDArmory's charge flag really stayed up)
                Log.Info($"{part.partInfo?.title}: charge flag up for {now - chargeStart:0.00} s of {chargeTime:0.00} s.");
            }
            wasCharging = charging;
            // The effects run the whole charge once it starts (BDArmory's flag can drop early on some weapons, e.g.
            // turrets), ending at the shot, or when the charge time is up.
            if (active)
            {
                float fired = Bda.TimeFired(weapon);
                bool shot = fired > chargeStart + 0.05f;
                if (shot || now - chargeStart > chargeTime + 0.1f || vessel.packed)
                {
                    active = false;
                    if (!shot && audio != null && audio.isPlaying && now - chargeStart < chargeTime - 0.05f) audio.Stop();
                }
            }
            float level = active ? FxCurves.ChargeSparks(now - chargeStart, chargeTime) : 0;
            owed = active ? owed + rate * level * Time.deltaTime : 0;
            int n = Mathf.Min(50, (int)owed);
            if (n > 0) { owed -= n; Emit(n); }
            glow.enabled = active && level > 0;     // (an idle light at intensity 0 still costs in culling)
            glow.intensity = active ? lightIntensity * level * Random.Range(0.4f, 1.2f) : 0;
        }

        void OnDestroy()
        {
            if (mat != null) Destroy(mat);
            if (clip != null) Destroy(clip);
        }
    }
}
