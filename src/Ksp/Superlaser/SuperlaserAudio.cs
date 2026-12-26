using System.Collections.Generic;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>The superlaser's own volume (Settings → Difficulty Options → Far Future Weaponry → Superlaser).</summary>
    public class FfwSuperlaserSettings : GameParameters.CustomParameterNode
    {
        public override string Title => "Superlaser";
        public override string DisplaySection => "Far Future Weaponry";
        public override string Section => "Far Future Weaponry";
        public override int SectionOrder => 2;
        public override GameParameters.GameMode GameMode => GameParameters.GameMode.ANY;
        public override bool HasPresets => false;

        [GameParameters.CustomFloatParameterUI("Superlaser volume", toolTip = "How loud the superlaser's firing sounds are (the beams meeting, the bang, the main beam's roar and the impact frames), on top of the Master volume. Over 100% they're played several times over, together.",
            minValue = 0, maxValue = 4, stepCount = 17, displayFormat = "P0")]
        public float volume = 2f;

        /// <summary>The setting (1 = as loud as one sound can play).</summary>
        public static float Volume
        {
            get
            {
                var s = HighLogic.CurrentGame?.Parameters?.CustomParams<FfwSuperlaserSettings>();
                return s != null ? Mathf.Clamp(s.volume, 0, 4) : 2f;
            }
        }
    }

    /// <summary>
    /// A sound of the superlaser's, as loud as <see cref="FfwSuperlaserSettings.Volume"/> asks: over 1 it's played by
    /// several sources at once, started on the same audio sample (scheduled a moment ahead), so they add up rather than
    /// blur. Not under KSP's Ship volume: only Master and the superlaser's own setting.
    /// </summary>
    public sealed class SuperlaserVoice
    {
        const int Most = 4;
        readonly List<AudioSource> sources = new List<AudioSource>();
        readonly GameObject go; readonly Hold hold;

        // KSP pauses its own sounds with the game, not other mods': ours are held here, and go on from there.
        sealed class Hold : MonoBehaviour
        {
            internal List<AudioSource> Of; internal bool On;
            void Update()
            {
                bool stopped = Time.timeScale == 0;
                if (stopped == On) return;
                if (stopped) { bool any = false; foreach (AudioSource a in Of) if (a.isPlaying) { a.Pause(); any = true; } On = any; }
                else { On = false; foreach (AudioSource a in Of) a.UnPause(); }
            }
        }
        float fade = 1, level = 1;

        public SuperlaserVoice(string name, Transform parent = null, float spatial = 0, float minDistance = 600, float maxDistance = 50000)
        {
            go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            for (int i = 0; i < Most; i++)
            {
                var a = go.AddComponent<AudioSource>();
                a.playOnAwake = false; a.loop = false; a.dopplerLevel = 0; a.spatialBlend = spatial;
                a.rolloffMode = AudioRolloffMode.Logarithmic; a.minDistance = minDistance; a.maxDistance = maxDistance;
                sources.Add(a);
            }
            hold = go.AddComponent<Hold>(); hold.Of = sources;
        }

        public Vector3 Position { set { if (go != null) go.transform.position = value; } }

        /// <summary>Its object still exists (a scene change destroys it).</summary>
        public bool Alive => go != null;

        bool Held => hold != null && hold.On;       // (paused with the game: still playing, as far as anyone asking goes)

        /// <summary>How far into its clip it is (s), as heard: real time, whatever speed the game runs at.</summary>
        public float Elapsed { get { foreach (AudioSource a in sources) if (a != null && (a.isPlaying || Held)) return a.time; return -1; } }
        /// <summary>Its clip's length (s), or 0.</summary>
        public float Length { get { foreach (AudioSource a in sources) if (a != null && a.clip != null) return a.clip.length; return 0; } }
        public bool Playing { get { if (Held) return true; foreach (AudioSource a in sources) if (a != null && a.isPlaying) return true; return false; } }

        /// <summary>Plays a clip from FarFutureWeaponry/Sounds (looped or not), <paramref name="gain"/> times the setting.</summary>
        public void Play(string clip, bool loop = false, float gain = 1, float pitch = 1)
        {
            AudioClip c = GameDatabase.Instance.GetAudioClip("FarFutureWeaponry/Sounds/" + clip);
            if (c == null || go == null) return;
            level = gain; fade = 1; hold.On = false;
            double at = AudioSettings.dspTime + 0.03;
            foreach (AudioSource a in sources) { a.Stop(); a.clip = c; a.loop = loop; a.pitch = pitch; }
            Apply();
            foreach (AudioSource a in sources) a.PlayScheduled(at);    // (all of them, the silent ones too: a loop turned up stays in step)
        }

        /// <summary>Its loudness now, 0-1 of what it plays at (for fading a loop in and out).</summary>
        public float Fade { set { fade = Mathf.Clamp01(value); Apply(); } }

        // (the loudness spread over as many sources as it takes, each at most 1)
        void Apply()
        {
            float want = FfwSuperlaserSettings.Volume * level * fade;
            int n = Mathf.Clamp(Mathf.CeilToInt(want - 1e-4f), 1, Most);
            for (int i = 0; i < sources.Count; i++) if (sources[i] != null) sources[i].volume = i < n ? Mathf.Min(1, want / n) : 0;
        }

        public void Stop() { if (hold != null) hold.On = false; foreach (AudioSource a in sources) if (a != null) a.Stop(); }
        public void Destroy() { if (go != null) Object.Destroy(go); }
    }
}
