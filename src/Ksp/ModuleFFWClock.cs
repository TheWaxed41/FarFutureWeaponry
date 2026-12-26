using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// A clock face on a model (the Tachyon Bomb's alarm clock): its hands keep time on the rail (the second hand ticks),
    /// then, once the bomb is dropped, they run faster and faster, as if time round it were already coming loose.
    /// The hands turn round their own up axis (in the model: built pointing at twelve, turned so their up is the face's
    /// normal); <see cref="direction"/> flips which way that is.
    /// </summary>
    public class ModuleFFWClock : PartModule
    {
        [KSPField] public string hourHand = "hourHand";
        [KSPField] public string minuteHand = "minuteHand";
        [KSPField] public string secondHand = "secondHand";
        [KSPField] public float direction = 1;
        [KSPField] public float spinUp = 1.3f;          // after release, the clock runs exp(spinUp x seconds) times fast...
        [KSPField] public float maxRate = 3000;         // ...up to this many times

        Transform hour, minute, second;
        Quaternion h0, m0, s0;
        PartModule missile;
        double clock;                                   // seconds on the face
        float firedAt = -1;

        public override void OnStart(StartState state)
        {
            hour = part.FindModelTransform(hourHand); minute = part.FindModelTransform(minuteHand); second = part.FindModelTransform(secondHand);
            if (hour != null) h0 = Visuals.AsMade(part, hour).localRotation;
            if (minute != null) m0 = Visuals.AsMade(part, minute).localRotation;
            if (second != null) s0 = Visuals.AsMade(part, second).localRotation;
            clock = (Planetarium.GetUniversalTime() + part.flightID % 3600) % 43200;     // (some time of day)
            if (HighLogic.LoadedSceneIsFlight) { Bda.Init(); missile = Bda.FindMissile(part); }
        }

        void Update()
        {
            if (hour == null && minute == null && second == null) return;
            float rate = 1;
            if (missile != null && firedAt < 0 && Bda.MissileFired(missile)) firedAt = Time.time;
            if (firedAt >= 0) rate = Mathf.Min(maxRate, Mathf.Exp(spinUp * (Time.time - firedAt)));
            clock += Time.deltaTime * rate;
            // On the rail the second hand ticks; running fast, everything sweeps.
            double secs = rate > 1.5f ? clock % 60 : System.Math.Floor(clock % 60);
            Set(second, s0, (float)(secs * 6));
            Set(minute, m0, (float)(clock % 3600 / 10));
            Set(hour, h0, (float)(clock % 43200 / 120));
        }

        void Set(Transform t, Quaternion rest, float degrees)
        {
            if (t != null) t.localRotation = rest * Quaternion.AngleAxis(direction * degrees, Vector3.up);
        }
    }
}
