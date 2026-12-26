using System.Collections.Generic;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// Bubbles rising through a model's fluid (the Consciousness Field Sensor's jar): every <see cref="transformName"/>
    /// rises along its parent's up from <see cref="bottom"/> to <see cref="top"/> (heights in its parent's frame), each
    /// at its own speed, wobbling a little from side to side and growing slightly as it goes; at the top it pops (shrinks
    /// away) and starts again from the bottom. Its place across the jar is the model's own. Visual only; in the editor too.
    /// </summary>
    public class ModuleFFWBubbles : PartModule
    {
        [KSPField] public string transformName = "bubble";
        [KSPField] public float bottom = 0.13f;      // m
        [KSPField] public float top = 0.39f;
        [KSPField] public float minSpeed = 0.03f;   // m/s
        [KSPField] public float maxSpeed = 0.07f;
        [KSPField] public float wobble = 0.003f;    // m

        sealed class Bubble { public Transform T; public Vector3 Rest, Scale; public float Speed, Phase, Rate; }
        readonly List<Bubble> bubbles = new List<Bubble>();

        public override void OnStart(StartState state)
        {
            foreach (Transform t in part.FindModelTransforms(transformName))
            {
                float span = Mathf.Max(0.01f, top - bottom);
                Transform rest = Visuals.AsMade(part, t);
                bubbles.Add(new Bubble
                {
                    T = t, Rest = rest.localPosition, Scale = rest.localScale, Speed = Random.Range(minSpeed, maxSpeed),
                    Phase = Mathf.Clamp01((rest.localPosition.y - bottom) / span) * span, Rate = Random.Range(3f, 7f)
                });
            }
        }

        void Update()
        {
            float span = Mathf.Max(0.01f, top - bottom), now = Time.time;
            foreach (Bubble b in bubbles)
            {
                if (b.T == null) continue;
                float h = Mathf.Repeat(b.Phase + now * b.Speed, span);
                float w = now * b.Rate + b.Phase * 40;
                b.T.localPosition = new Vector3(b.Rest.x + Mathf.Sin(w) * wobble, bottom + h, b.Rest.z + Mathf.Cos(w * 0.7f) * wobble);
                float grow = Mathf.Lerp(0.7f, 1.15f, h / span);
                float pop = Mathf.Clamp01((span - h) / 0.015f) * Mathf.Clamp01(h / 0.01f);
                b.T.localScale = b.Scale * (grow * pop);
            }
        }
    }
}
