using System;
using System.IO;
using System.Collections.Generic;
using FarFutureWeaponry.Core;

// Tests for the pure logic (src/Core): antimatter energy, containment, effect curves, colours, trail points.
// Run: DOTNET_ROLL_FORWARD=Major dotnet run --project tests/FarFutureWeaponry.Tests.csproj -c Release
static class Program
{
    static int passed, failed;

    static void Check(bool ok, string what)
    {
        if (ok) passed++;
        else { failed++; Console.WriteLine("FAIL: " + what); }
    }

    static bool Near(double a, double b, double tol = 1e-6) => Math.Abs(a - b) <= tol * Math.Max(1, Math.Abs(b));

    static void FleshTests()
    {
        Check(Flesh.GoalFor("Kerbin", true) == FleshGoal.Ocean && Flesh.GoalFor("Laythe", true) == FleshGoal.Ocean, "seas: Kerbin, Laythe");
        Check(Flesh.GoalFor("Duna", false) == FleshGoal.Pole && Flesh.GoalFor("eeloo", false) == FleshGoal.Pole, "icy worlds: their poles");
        Check(Flesh.GoalFor("Mun", false) == FleshGoal.Ground && Flesh.GoalFor("Moho", false) == FleshGoal.Ground, "no water: the ground");
        Flesh.Destination(0, 0, 90, Math.PI / 2, out double la, out double lo);
        Check(Math.Abs(la) < 1e-9 && Math.Abs(lo - 90) < 1e-9, "a quarter of the way round, east along the equator");
        Flesh.Destination(10, 20, 0, 0.5, out la, out lo);
        Check(Math.Abs(la - (10 + 0.5 * 180 / Math.PI)) < 1e-9 && Math.Abs(lo - 20) < 1e-9, "due north keeps the longitude");
        Flesh.Destination(0, 170, 90, 20 * Math.PI / 180, out la, out lo);
        Check(Math.Abs(lo + 170) < 1e-9, "longitude wraps past 180 (" + lo + ")");
        Check(Math.Abs(Flesh.Angle(0, 0, 0, 90) - Math.PI / 2) < 1e-9, "haversine: a quarter turn");
        Check(Math.Abs(Flesh.Angle(-90, 0, 90, 0) - Math.PI) < 1e-9, "haversine: pole to pole");
        // A sea east of 5 degrees longitude: the nearest water from (0, 0) is due east, about 5 degrees off.
        bool ok = Flesh.NearestWater(0, 0, 600000, (a, o) => o > 5, out la, out lo);
        double off = Flesh.Angle(0, 0, la, lo) * 180 / Math.PI;
        Check(ok && lo > 5 && off < 8, "finds the sea to the east (" + la + ", " + lo + ", " + off + " deg)");
        Check(Flesh.NearestWater(1, 2, 600000, (a, o) => true, out la, out lo) && la == 1 && lo == 2, "already over water: right here");
        Check(!Flesh.NearestWater(0, 0, 600000, (a, o) => false, out _, out _), "no water anywhere: none");
    }

    static void KineticsTests()
    {
        double kt = Kinetics.RodTntKg(1000, 10000, 200) / 1e6;
        Check(Math.Abs(kt - 12) < 0.1, "a 1000 t rod at 10 km/s is about 12 kt (" + kt + ")");
        Check(Near(Kinetics.RodTntKg(1000, 5000, 200), Kinetics.RodTntKg(1000, 10000, 200) / 4), "yield goes with the square of the speed");
        Check(Kinetics.RodTntKg(1000, 199.9, 200) == 0, "under 200 m/s: no blast at all");
        Check(Kinetics.RodTntKg(1000, 200, 200) > 4000, "at 200 m/s: a few tonnes of TNT (the hard cut-off)");
        Check(Kinetics.RodTntKg(0, 10000, 200) == 0, "no mass, no blast");
    }

    static void AntimatterTests()
    {
        // FFT: 36,000,000 kJ per unit; 4,184 kJ per kg TNT.
        Check(Near(Antimatter.TntKgPerUnit, 36e6 / 4184), "TNT per unit");
        Check(Near(Antimatter.TntKgPerUnit, 8604.2, 1e-4), "one unit is about 8.6 t of TNT");
        Check(Near(Antimatter.TntKg(Antimatter.UnitsForTntKg(3)), 3), "units <-> TNT round trip");
        // The rifle round: 0.00035 units, about 3 kg (Bullets.cfg tntMass = 3).
        Check(Math.Abs(Antimatter.TntKg(0.00035) - 3) < 0.05, "rifle round is about 3 kg TNT (" + Antimatter.TntKg(0.00035) + ")");
        Check(Near(Antimatter.HeatKW(0.001, 0.02), 0.001 * 36e6 / 0.02), "heat flux");
        Check(Antimatter.HeatKW(1, 0) == 0, "no heat over zero time");

        Check(Antimatter.ShotsLeft(0.01, 0.00035) == 28, "rifle magazine holds 28 rounds (" + Antimatter.ShotsLeft(0.01, 0.00035) + ")");
        Check(Antimatter.ShotsLeft(0.2, 0.00035) == 571, "trap holds 571 rounds");
        Check(Antimatter.ShotsLeft(0.00035 * 0.996, 0.00035) == 1, "99.6% of a shot still fires (BDArmory's 0.995)");
        Check(Antimatter.ShotsLeft(0.00035 * 0.99, 0.00035) == 0, "99% of a shot doesn't");
        Check(Antimatter.ShotsLeft(1, 0) == 0 && Antimatter.ShotsLeft(-1, 1) == 0, "degenerate shot counts");
    }

    static void ContainmentTests()
    {
        const double dt = 0.02;
        var c = new Containment { EcPerSecond = 2, GracePeriod = 1, AnnihilationRate = 0.01 };

        Check(c.EcRequest(0, dt) == 0, "empty trap asks for nothing");
        Check(c.Step(0, 0, dt) == 0 && c.Status == ContainmentStatus.Empty, "empty trap is empty");
        Check(Near(c.EcRequest(0.1, dt), 0.04), "request is EC/s x dt");

        Check(c.Step(0.1, 0.04, dt) == 0 && c.Status == ContainmentStatus.Contained, "powered trap holds");

        // Power lost: holds for the grace period, then annihilates at the rate.
        double burnt = 0; int steps = 0;
        double first = 0;
        while (steps < 1000)
        {
            double x = c.Step(0.1, 0, dt); steps++;
            if (c.Status == ContainmentStatus.Annihilating) { first = x; break; }
            burnt += x;
        }
        Check(burnt == 0, "nothing annihilates during the grace period");
        Check(first > 0, "annihilation starts on the step the grace period runs out");
        Check(Math.Abs(steps * dt - 1) < 2 * dt, "grace period lasts about 1 s (" + steps * dt + ")");
        double b = c.Step(0.1, 0, dt);
        Check(Near(b, 0.01 * dt), "annihilates at the rate once failed");
        Check(c.Step(0.0001, 0, dt) == 0.0001, "never more than what's left");

        // Power back: contained again, grace period restarts.
        c.Step(0.1, 0.04, dt);
        Check(c.Status == ContainmentStatus.Contained && c.UnpoweredFor == 0, "power back restores containment");

        // Half power: the shortfall counts as half the time unpowered.
        var h = new Containment { EcPerSecond = 2, GracePeriod = 1 };
        for (int i = 0; i < 50; i++) h.Step(0.1, 0.02, dt);   // 1 s at half power
        Check(Near(h.UnpoweredFor, 0.5, 1e-6), "half power counts half (" + h.UnpoweredFor + ")");
        Check(h.Status == ContainmentStatus.Failing, "half power still failing, not annihilating yet");
        h.Step(0.1, 0.0399, dt);
        Check(h.Status == ContainmentStatus.Failing, "almost-full power is not full power");
        h.Step(0.1, 0.03996, dt);
        Check(h.Status == ContainmentStatus.Contained, "99.9% of the request counts as powered (rounding)");

        // Emptied while failing: resets.
        h.Step(0.1, 0, dt);
        h.Step(0, 0, dt);
        Check(h.Status == ContainmentStatus.Empty && h.UnpoweredFor == 0, "emptying resets");
    }

    static void CurveTests()
    {
        const float d = 0.5f;
        Check(FxCurves.Flash(-0.1f, d) == 0 && FxCurves.Flash(d, d) == 0 && FxCurves.Flash(1, d) == 0, "flash is dark outside its life");
        Check(Near(FxCurves.Flash(0.08f * d, d), 1, 1e-5), "flash peaks at the end of the rise");
        Check(FxCurves.Flash(0.02f, d) < FxCurves.Flash(0.04f, d), "flash rises");
        float prev = 2; bool falling = true;
        for (float t = 0.08f * d; t < d; t += 0.01f) { float v = FxCurves.Flash(t, d); if (v > prev + 1e-6f) falling = false; prev = v; }
        Check(falling, "flash only fades after the peak");
        Check(FxCurves.Flash(d - 1e-4f, d) < 0.01f, "flash reaches ~0 at the end");
        Check(FxCurves.Flash(0.1f, 0) == 0, "zero-length flash is dark");
        Check(FxCurves.FlashSize(0, d) < FxCurves.FlashSize(0.2f, d) && FxCurves.FlashSize(0.2f, d) <= FxCurves.FlashSize(d, d), "flash grows");

        Check(FxCurves.TrailAlpha(0, 3) == 1 && FxCurves.TrailAlpha(0.1f, 3) == 1, "trail holds at first");
        Check(FxCurves.TrailAlpha(3, 3) == 0 && FxCurves.TrailAlpha(5, 3) == 0, "trail gone after fade");
        Check(FxCurves.TrailAlpha(1, 3) > FxCurves.TrailAlpha(2, 3), "trail fades");
        Check(FxCurves.TrailAlpha(-1, 3) == 1, "future points are opaque");
        Check(FxCurves.TrailAlpha(0.01f, 0) == 0, "no fade time: nothing");

        Check(Near(FxCurves.ChargeSparks(0, 2), 0.15, 1e-6), "sparks start as a trickle");
        Check(Near(FxCurves.ChargeSparks(2, 2), 1, 1e-6) && Near(FxCurves.ChargeSparks(5, 2), 1, 1e-6), "full storm when charged");
        Check(FxCurves.ChargeSparks(0.5f, 2) < FxCurves.ChargeSparks(1.5f, 2), "sparks build up");
        Check(FxCurves.ChargeSparks(0, 0) == 1, "no charge time: full rate");
    }

    static void ColourTests()
    {
        var fb = new Rgba(0.1f, 0.2f, 0.3f, 0.4f);
        Rgba c = Rgba.Parse("255, 0, 51, 255", fb);
        Check(Near(c.R, 1) && Near(c.G, 0) && Near(c.B, 0.2) && Near(c.A, 1), "BDArmory 0-255 colour");
        c = Rgba.Parse(" 255,128,0 ", fb);
        Check(Near(c.G, 128 / 255.0) && c.A == 1, "three channels, spaces, default alpha");
        c = Rgba.Parse("#ff8000", fb);
        Check(Near(c.R, 1) && Near(c.G, 128 / 255.0) && c.B == 0 && c.A == 1, "hex colour");
        c = Rgba.Parse("#ff800080", fb);
        Check(Near(c.A, 128 / 255.0), "hex with alpha");
        Check(Rgba.Parse("300, -5, 0", fb).R == 1 && Rgba.Parse("300, -5, 0", fb).G == 0, "channels clamped");
        foreach (string bad in new[] { null, "", "red", "1, 2", "1,2,3,4,5", "#12345", "a, b, c" })
            Check(Rgba.Parse(bad, fb).R == fb.R, "bad colour '" + bad + "' gives the fallback");
    }

    static void TrailTests()
    {
        var t = new TrailPoints { MinSpacing = 2 };
        t.Add(0, 0, 0, 0);
        t.Add(10, 0, 0, 0.1f);
        Check(t.Count == 2, "two points");
        t.Add(11, 0, 0, 0.11f);     // 1 m past the previous stored point's successor: spacing is from point n-2 (0) = 11 m: kept
        Check(t.Count == 3, "far enough from the point before: added");
        t.Add(11.5, 0, 0, 0.12f);   // 1.5 m from point n-2 (10): replaces the head
        Check(t.Count == 3 && t.Points[2].X == 11.5 && t.Points[2].Time == 0.12f, "too close: the head moves");

        t.Prune(0.05f, 1);
        Check(t.Count == 3, "nothing old enough to prune");
        t.Prune(1.105f, 1);
        Check(t.Count == 2 && t.Points[0].X == 10, "old points pruned, keeping one before the first live point");
        Check(!t.Faded(1.105f, 1), "not faded while the head is live");
        Check(t.Faded(1.2f, 1), "faded once the newest point is older than the fade");
        t.Prune(5, 1);
        Check(t.Count == 0, "all pruned");
        Check(t.Faded(0, 1), "empty trail is faded");

        var cap = new TrailPoints { MinSpacing = 0.5, MaxPoints = 10 };
        for (int i = 0; i < 50; i++) cap.Add(i, 0, 0, i);
        Check(cap.Count == 10 && cap.Points[0].X == 40, "point cap keeps the newest");

        // Held in stopped time: points there stay young, points outside age as usual.
        var held = new TrailPoints { MinSpacing = 1 };
        held.Add(0, 0, 0, 0); held.Add(100, 0, 0, 0);
        held.Hold(p => p.X < 50 ? 0.5f : 0);
        Check(held.Points[0].Time == 0.5f && held.Points[1].Time == 0, "hold: only points in stopped time keep young");
    }

    static double Rms(float[] s, int from, int to)
    {
        double sum = 0;
        for (int i = from; i < to; i++) sum += s[i] * s[i];
        return Math.Sqrt(sum / Math.Max(1, to - from));
    }

    static void ChargeSoundTests()
    {
        float[] s = ChargeSound.Generate(44100, 2f, 7);
        Check(s.Length == 88200, "sound lasts exactly the charge time (" + s.Length + ")");
        bool inRange = true;
        foreach (float v in s) if (v < -1 || v > 1 || float.IsNaN(v)) inRange = false;
        Check(inRange, "samples within [-1, 1]");
        Check(Math.Abs(s[0]) < 1e-3 && Math.Abs(s[s.Length - 1]) < 1e-3, "starts and ends silent (no clicks)");
        double early = Rms(s, 4410, 22050), late = Rms(s, 66150, 85000);
        Check(late > early * 1.1, $"builds up towards the shot (rms {early:0.000} -> {late:0.000})");
        Check(early > 0.15 && Rms(s, 22050, 66150) > 0.15, $"loud from the start and through the middle (rms {early:0.000})");
        float[] again = ChargeSound.Generate(44100, 2f, 7), other = ChargeSound.Generate(44100, 2f, 8);
        bool same = true, differs = false;
        for (int i = 0; i < s.Length; i++) { if (s[i] != again[i]) same = false; if (s[i] != other[i]) differs = true; }
        Check(same && differs, "same seed same sound; another seed different crackles");
        Check(ChargeSound.Generate(44100, 0, 1).Length == 2205, "zero length gets a 50 ms minimum");
    }

    static void FieldTests()
    {
        Check(FieldSpec.Parse("Gravity") == FieldKind.Gravity && FieldSpec.Parse(" warp ") == FieldKind.Warp &&
              FieldSpec.Parse("tachyon") == FieldKind.Tachyon && FieldSpec.Parse(null) == FieldKind.None && FieldSpec.Parse("x") == FieldKind.None, "field kinds parse");

        // Pull: constant 20 g towards the centre inside 1 km, none outside or at the centre.
        var warp = new FieldSpec { Kind = FieldKind.Warp, Radius = 1000, InnerRadius = 250, AccelG = 20, Duration = 10 };
        Fields.Pull(warp, 600, 0, 800, out double ax, out double ay, out double az);
        double a = Math.Sqrt(ax * ax + ay * ay + az * az);
        Check(Near(a, 20 * 9.81, 1e-9) && ax < 0 && az < 0 && ay == 0 && Near(ax / az, 600.0 / 800, 1e-9), "20 g towards the centre at 1 km");
        Fields.Pull(warp, 100, 0, 0, out ax, out _, out _);
        Check(Near(-ax, 196.2, 1e-9), "the same 20 g close in");
        Fields.Pull(warp, 1001, 0, 0, out ax, out ay, out az);
        Check(ax == 0 && ay == 0 && az == 0, "no pull outside the radius");
        Fields.Pull(warp, 0.5, 0, 0, out ax, out _, out _);
        Check(ax == 0, "no pull in the last metre (no singularity)");
        Check(Fields.Inside(250, 150, 0, 200) && !Fields.Inside(250, 200, 0, 200), "inside the event horizon");

        // Warp timeline: flash, lens forms, holds, collapses at 10 s; pulling and destroying only while it lasts.
        var w0 = Fields.At(warp, 0.01); var w5 = Fields.At(warp, 5); var w99 = Fields.At(warp, 9.99); var w10 = Fields.At(warp, 10.05);
        Check(w0.Flash > 2.5 && w0.LensStrength < 0.05, "warp: blinding flash, lens not formed yet");
        Check(Near(w5.LensStrength, 1, 1e-9) && w5.LensRadius == 1000 && w5.Pulling && w5.Destroying && w5.Flash < 0.01, "warp: full black hole at 5 s, pulling and destroying");
        Check(w99.LensStrength < 0.01 && w99.Pulling, "warp: lens nearly gone at the end of its 10 s");
        Check(!w10.Pulling && !w10.Destroying && w10.Flash > 1 && w10.RingAmp > 0.5, "warp: collapse flash and ripple after 10 s, no more pull");
        Check(Fields.At(warp, Fields.End(warp) + 0.01).Over && !Fields.At(warp, Fields.End(warp) - 0.01).Over, "warp: over after its end");

        // Gravity: bubble shrinks and strengthens while pulling, then a flash.
        var grav = new FieldSpec { Kind = FieldKind.Gravity, Radius = 300, AccelG = 6, Duration = 3, BlastTntKg = 250 };
        var g1 = Fields.At(grav, 0.5); var g2 = Fields.At(grav, 2.5); var g3 = Fields.At(grav, 3.05);
        Check(g1.Pulling && g2.Pulling && !g3.Pulling, "gravity: pulls for 3 s");
        Check(g1.LensRadius > g2.LensRadius && g2.LensStrength > g1.LensStrength && g1.LensRadius <= 300, "gravity: the bubble shrinks and strengthens");
        Check(g3.Flash > 1.5 && g3.LensStrength == 0 && g1.Flash == 0, "gravity: the white flash comes at the collapse");
        Check(g2.LensStrength <= Fields.GravityLens + 1e-9 && g1.CoreShare < 0.02, "gravity: toned-down lens, only a speck of a core");
        var g4 = Fields.At(grav, 3.3); var g5 = Fields.At(grav, 3.8);
        Check(g4.RingRadius < g5.RingRadius && g4.RingAmp > g5.RingAmp && g5.SphereRadius > g4.SphereRadius && g4.SphereAlpha > g5.SphereAlpha && g5.SphereRadius > 0,
              "gravity: the closing pulse spreads out and fades");
        Check(Fields.At(grav, Fields.End(grav) + 0.01).Over && !Fields.At(grav, 3 + Fields.PulseTime).Over, "gravity: over once the pulse has spread");
        // Air drawn in: rings sweep inward while pulling.
        var a1 = Fields.At(grav, 1.0); var a2 = Fields.At(grav, 1.3);
        Check(a1.InRingAmp > 0 && a2.InRingRadius < a1.InRingRadius && a1.InRingRadius <= 300, "gravity: rings of air sweep inward");
        Check(Fields.At(grav, 3.2).InRingAmp == 0, "gravity: no inflow after the collapse");
        var w3 = Fields.At(warp, 3); var w33 = Fields.At(warp, 3.2);
        Check(w3.InRingAmp > 0 && w33.InRingRadius < w3.InRingRadius && w3.CoreShare > 0.1, "warp: air sweeps inward round a real black hole");

        // Tachyon: time slows to a stop over 1.2 s, holds, returns over 2 s; the bomb's clock runs forward, holds, plays back.
        var tach = new FieldSpec { Kind = FieldKind.Tachyon, Radius = 500, Duration = 10 };
        double D = tach.Duration;
        Check(Fields.TimeSpeed(0, D) == 1 && Fields.TimeSpeed(0.6, D) > 0.3 && Fields.TimeSpeed(0.6, D) < 0.7 && Fields.TimeSpeed(1.2, D) == 0 && Fields.TimeSpeed(5, D) == 0,
              "time slows smoothly to a stop and holds");
        Check(Fields.TimeSpeed(10, D) == 0 && Fields.TimeSpeed(11, D) > 0.3 && Fields.TimeSpeed(11, D) < 0.7 && Fields.TimeSpeed(12, D) == 1 && Fields.TimeSpeed(20, D) == 1,
              "time comes back smoothly over 2 s");
        bool monotone = true; double prevS = 2;
        for (double t = 0; t < 1.2; t += 0.01) { double v = Fields.TimeSpeed(t, D); if (v > prevS + 1e-12) monotone = false; prevS = v; }
        Check(monotone, "slowing never speeds up");
        double held = Fields.BombClock(5, D);
        Check(Near(held, Fields.SlowDown / 2, 1e-9) && Near(Fields.BombClock(1.2, D), held, 1e-9), "the bomb's clock stops at half the slow-down (" + held + ")");
        Check(Fields.BombClock(0.3, D) < Fields.BombClock(0.6, D) && Fields.BombClock(0.6, D) - Fields.BombClock(0.3, D) < 0.3, "its clock runs slower as time slows");
        Check(Fields.BombClock(10.5, D) < held && Fields.BombClock(11.5, D) < Fields.BombClock(10.5, D) && Fields.BombClock(12, D) == 0 && Fields.BombClock(13, D) == 0,
              "it plays back to the start while time returns");
        var t0 = Fields.At(tach, 0.02); var t1 = Fields.At(tach, 1); var t5 = Fields.At(tach, 5); var t9 = Fields.At(tach, 9.9);
        var t11 = Fields.At(tach, 11); var t12 = Fields.At(tach, 12.1);
        Check(t0.Freezing && t0.Flash > 2 && t0.SphereRadius < 50, "tachyon: catches craft at once, green flash, sphere starting");
        Check(Near(t1.SphereRadius, 500, 1e-9) && Near(t9.SphereRadius, 500, 1e-9) && t9.Freezing && t9.Speed == 0, "tachyon: sphere holds at full size, time stopped");
        Check(t5.Flash > 0.4 && Near(t5.Flash, t9.Flash, 1e-9) && Near(t5.Tau, held, 1e-9), "tachyon: the flash hangs, frozen, in the middle");
        Check(!t11.Freezing && t11.Slowed && t11.Speed > 0 && t11.Speed < 1 && t11.SphereRadius < 500 && t11.Flash > t5.Flash, "tachyon: time returning, flash playing back (brighter), sphere shrinking");
        Check(!t12.Slowed && t12.Speed == 1 && t12.Flash == 0 && t12.SphereRadius == 0, "tachyon: all back to normal after the speed-up");
        Check(!Fields.At(tach, Fields.End(tach) - 0.01).Over && Fields.At(tach, Fields.End(tach) + 0.01).Over, "tachyon: over after its end");
        Check(!Fields.At(tach, -1).Freezing && !Fields.At(tach, -1).Over, "nothing before the detonation");

        // Blue Rinse: the sphere spreads to 1 km in 2.5 s (killing as it goes), then fades.
        var rinse = new FieldSpec { Kind = FieldKind.Rinse, Radius = 1000 };
        Check(FieldSpec.Parse("rinse") == FieldKind.Rinse && FieldSpec.Parse("Seismic") == FieldKind.Seismic, "rinse and seismic parse");
        var r1 = Fields.At(rinse, 0.5); var r2 = Fields.At(rinse, 2.5); var r3 = Fields.At(rinse, 3);
        Check(r1.SphereRadius > 300 && r1.SphereRadius < 1000 && r1.Killing && Near(r2.SphereRadius, 1000) && r2.Killing, "rinse: spreads fast, slowing, to 1 km");
        var r4 = Fields.At(rinse, 3.49);
        Check(!r3.Killing && r3.SphereRadius > 1050 && r3.SphereAlpha < r2.SphereAlpha && r3.SphereAlpha > 0.2, "rinse: keeps spreading past the radius as it fades, killing no more");
        Check(r4.SphereAlpha < 0.01 && r4.SphereRadius > r3.SphereRadius && Fields.At(rinse, Fields.End(rinse) + 0.01).Over, "rinse: gone about a second past the radius");
        // Seismic charge: a ring at 400 m/s out to 1 km (2.5 s), fading over the last fifth.
        var seis = new FieldSpec { Kind = FieldKind.Seismic, Radius = 1000, RingSpeed = 400 };
        var s1 = Fields.At(seis, 1); var s2 = Fields.At(seis, 2.45); var s3 = Fields.At(seis, 2.55);
        Check(Near(s1.RingRadius2, 400) && s1.RingAlpha2 == 1 && s2.RingRadius2 > 950 && s2.RingAlpha2 < 0.5, "seismic: ring spreads at 400 m/s and fades near 1 km");
        Check(s3.RingRadius2 == 1000 && s3.RingAlpha2 == 0 && Fields.At(seis, 2.7).Over, "seismic: gone after reaching 1 km");
    }

    static void ShatterTests()
    {
        // Two clusters of triangles far apart, 2 fragments: every triangle near the same seed goes to the same group.
        var c = new System.Collections.Generic.List<float>();
        for (int i = 0; i < 20; i++) { c.Add(i * 0.01f); c.Add(0); c.Add(0); }
        for (int i = 0; i < 20; i++) { c.Add(100 + i * 0.01f); c.Add(0); c.Add(0); }
        int[] g = Shatter.Assign(c.ToArray(), 10, 3);
        Check(g.Length == 40, "a group for each triangle");
        bool inRange = true; foreach (int x in g) if (x < 0 || x >= 10) inRange = false;
        Check(inRange, "groups within 0..count-1");
        int[] again = Shatter.Assign(c.ToArray(), 10, 3);
        bool same = true; for (int i = 0; i < g.Length; i++) if (g[i] != again[i]) same = false;
        Check(same, "same seed, same split");
        Check(Shatter.Assign(c.ToArray(), 1, 3)[39] == 0 && Shatter.Assign(new float[0], 5, 1).Length == 0, "one fragment or no triangles");
        // Nearest seed: a triangle is never in a group whose seed is further away than another group's (spot check: the
        // two far clusters never share a group unless the seeds all landed on one side).
        var groupsLeft = new System.Collections.Generic.HashSet<int>(); var groupsRight = new System.Collections.Generic.HashSet<int>();
        for (int i = 0; i < 20; i++) groupsLeft.Add(g[i]);
        for (int i = 20; i < 40; i++) groupsRight.Add(g[i]);
        groupsLeft.IntersectWith(groupsRight);
        Check(groupsLeft.Count == 0, "fragments are spatial chunks (the two far clusters share no fragment)");

        Check(Shatter.Spread(0, 10) == 0 && Near(Shatter.Spread(Shatter.BurstTime, 10), 1, 1e-9) && Near(Shatter.Spread(5, 10), 1, 1e-9), "fragments fly out in the burst, then hang");
        Check(Shatter.Spread(0.1, 10) > 0.5, "fast burst (ease out)");
        Check(Shatter.Spread(10.1, 10) > 0.9 && Shatter.Spread(10.5, 10) < 0.5 && Shatter.Spread(10 + Shatter.ReturnTime, 10) < 1e-6, "they fly back as the field collapses, slow then snapping together");
        Check(!Shatter.Reassembled(10.5, 10) && Shatter.Reassembled(10.6, 10), "reassembled after the return");
    }

    static void FieldSoundTests()
    {
        float[] r = FieldSound.Rumble(44100, 3, true, 1);
        bool ok = r.Length == 132300;
        foreach (float v in r) if (v < -1 || v > 1 || float.IsNaN(v)) ok = false;
        Check(ok, "rumble: right length, in range");
        Check(Math.Abs(r[0]) < 1e-3 && Math.Abs(r[r.Length - 1]) < 1e-3, "rumble: no clicks at the ends");
        Check(Rms(r, 110000, 130000) > Rms(r, 20000, 40000), "rumble swells towards the collapse");
        float[] sw = FieldSound.Sweep(44100, 0.8f, 1400, 140, 2);
        ok = sw.Length == 35280;
        foreach (float v in sw) if (v < -1 || v > 1 || float.IsNaN(v)) ok = false;
        Check(ok && Math.Abs(sw[0]) < 1e-3, "sweep: right length, in range, no click");
        Check(Rms(sw, 1000, 8000) > Rms(sw, 28000, 35000), "sweep fades out");
        float[] se = FieldSound.Seismic(44100, 4, 7);
        ok = se.Length == 176400;
        foreach (float v in se) if (v < -1 || v > 1 || float.IsNaN(v)) ok = false;
        Check(ok && Math.Abs(se[se.Length - 1]) < 1e-3, "seismic sound: right length, in range, no click at the end");
        Check(Rms(se, 0, 5000) < 1e-6 && Rms(se, 6000, 20000) > 0.05, "seismic sound: a beat of silence, then the strike");
        Check(Rms(se, 6000, 20000) > Rms(se, 140000, 170000), "seismic sound rings out");
    }

    static void ExportTubes(string dir)
    {
        System.IO.Directory.CreateDirectory(dir);
        // the part's placeholder (its editor icon): the default tube, 0.35 m bore x 3 m, plain, hinged lid
        System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "placeholder.obj"), MissileTube.Obj(MissileTube.Build(0.35, 3, false, TubeBody.Plain, TubeHatch.Lid)));
        foreach (bool sq in new[] { false, true })
            foreach (TubeBody b in Enum.GetValues(typeof(TubeBody)))
            {
                TubeHatch h = (TubeHatch)(((int)b + (sq ? 2 : 0)) % 4);
                var m = MissileTube.Build(0.5, 4, sq, b, h);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, $"{(sq ? "square" : "round")}_{b}_{h}.obj"), MissileTube.Obj(m));
            }
        foreach (var (r, l, name) in new[] { (0.1, 0.5, "tiny"), (5.0, 30.0, "huge"), (0.15, 6.0, "thin"), (3.0, 3.0, "squat") })
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, $"{name}.obj"), MissileTube.Obj(MissileTube.Build(r, l, name == "squat", TubeBody.Canister, TubeHatch.Iris)));
        Console.WriteLine("exported to " + dir);
    }

    static void TubeTests()
    {
        int bad = 0, worstVerts = 0;
        string firstBad = null;
        foreach (bool sq in new[] { false, true })
            foreach (TubeBody b in Enum.GetValues(typeof(TubeBody)))
                foreach (TubeHatch h in Enum.GetValues(typeof(TubeHatch)))
                    foreach (var (r, l) in new[] { (0.1, 0.5), (0.1, 30.0), (0.35, 3.0), (5.0, 0.5), (5.0, 30.0), (1.7, 11.3) })
                    {
                        TubeModel m = MissileTube.Build(r, l, sq, b, h);
                        var meshes = new List<MeshData> { m.Body };
                        foreach (TubePiece p in m.Hatch) meshes.Add(p.Mesh);
                        foreach (MeshData d in meshes)
                        {
                            worstVerts = Math.Max(worstVerts, d.Count);
                            string why = TubeMeshProblem(d, m);
                            if (why != null) { bad++; firstBad ??= $"{(sq ? "square" : "round")} {b} {h} r {r} l {l}: {why}"; }
                        }
                        if (m.Hatch.Count == 0) { bad++; firstBad ??= $"{b} {h}: no hatch"; }
                    }
        Check(bad == 0, "every tube style, hatch and size builds a sound mesh" + (firstBad != null ? $" ({bad} bad; first: {firstBad})" : ""));
        Check(worstVerts < 200000, $"the biggest mesh is a sensible size ({worstVerts} vertices)");
        var tube = MissileTube.Build(0.3, 3, false, TubeBody.Plain, TubeHatch.Lid);
        Check(Near(tube.Bore, 0.3) && tube.Outer > 0.3 && tube.Outer < 0.4 && Near(tube.Length, 3), "sizes: bore 0.3, outer a little more, length 3");
        Check(MissileTube.Build(0.01, 100, false, TubeBody.Plain, TubeHatch.Lid).Bore == 0.1 && MissileTube.Build(0.01, 100, false, TubeBody.Plain, TubeHatch.Lid).Length == 30, "sizes clamp to 0.1-5 m and 0.5-30 m");
        Check(tube.Colliders.Count == 13 && MissileTube.Build(0.3, 3, true, TubeBody.Plain, TubeHatch.Lid).Colliders.Count == 5, "colliders: a floor and the walls (12 round, 4 square)");
        double[] fit = MissileTube.FitTo(0.2, 2.5);
        Check(fit[0] >= 0.21 && fit[0] < 0.25 && fit[1] >= 2.5 + MissileTube.FloorHeight(fit[0], 30) && fit[1] < 2.8, $"fits a 0.4 m x 2.5 m missile ({fit[0]:0.00} x {fit[1]:0.00})");
        Check(Near(MissileTube.ClearTime(0.3, 3, 10), (3 - MissileTube.FloorHeight(0.3, 3) + 0.3) / 10), "clear time = travel / eject speed");
        Check(MissileTube.Mass(0.3, 3, false, TubeBody.Plain) > 0.03 && MissileTube.Mass(0.3, 3, false, TubeBody.Plain) < 0.2, $"a small tube's mass is modest ({MissileTube.Mass(0.3, 3, false, TubeBody.Plain):0.000} t)");
        Check(MissileTube.Mass(5, 30, false, TubeBody.Armoured) < 40 && MissileTube.Mass(0.3, 3, false, TubeBody.Armoured) > MissileTube.Mass(0.3, 3, false, TubeBody.Plain), "armour weighs more; the largest stays under 40 t");
        Check(Near(MissileTube.Perimeter(true, 1), 8 * 0.82 + 4 * 0.18 * Math.Sqrt(2)), "the square section's perimeter");
        var lid = tube.Hatch[0];
        double[] tip = { 0, 3.05, -0.25 }, rel = { tip[0] - lid.Pivot[0], tip[1] - lid.Pivot[1], tip[2] - lid.Pivot[2] };
        double ang = lid.Angle * Math.PI / 180;
        double[] ax = lid.Axis, cr = { ax[1] * rel[2] - ax[2] * rel[1], ax[2] * rel[0] - ax[0] * rel[2], ax[0] * rel[1] - ax[1] * rel[0] };
        double ry = rel[1] * Math.Cos(ang) + cr[1] * Math.Sin(ang) + ax[1] * (ax[0] * rel[0] + ax[1] * rel[1] + ax[2] * rel[2]) * (1 - Math.Cos(ang));
        Check(ry + lid.Pivot[1] > 3.2, "opening the lid lifts it (the axis turns the right way)");
        var iris = MissileTube.Build(0.5, 3, false, TubeBody.Plain, TubeHatch.Iris);
        Check(iris.Hatch.Count == 6 && MissileTube.Build(0.5, 3, true, TubeBody.Plain, TubeHatch.Iris).Hatch.Count == 4, "iris: 6 petals round, 4 square");
        foreach (TubePiece p in iris.Hatch)
        {
            double[] d = { -p.Pivot[0], 0, -p.Pivot[2] };          // towards the centre
            double a2 = p.Angle * Math.PI / 180;
            double[] c2 = { p.Axis[1] * d[2] - p.Axis[2] * d[1], p.Axis[2] * d[0] - p.Axis[0] * d[2], p.Axis[0] * d[1] - p.Axis[1] * d[0] };
            if (c2[1] * Math.Sin(a2) <= 0) { Check(false, "every iris petal lifts as it opens"); break; }
        }
        Check(MissileTube.Build(0.5, 3, false, TubeBody.Plain, TubeHatch.Cap).Hatch[0].BlowsOff, "the cap blows off");
        Check(MissileTube.Build(0.5, 3, false, TubeBody.Plain, TubeHatch.Shutter).Hatch[0].Slide[0] > 1, "the shutter slides clear of the bore");
    }

    /// <summary>Null if sound: indices in range, no degenerate or NaN data, faces turned the way their normals point, UVs inside the atlas, inside the tube's size.</summary>
    static string TubeMeshProblem(MeshData d, TubeModel m)
    {
        if (d.T.Count == 0 || d.T.Count % 3 != 0) return "no triangles";
        foreach (int i in d.T) if (i < 0 || i >= d.Count) return "index out of range";
        foreach (float f in d.V) if (float.IsNaN(f) || float.IsInfinity(f)) return "NaN position";
        foreach (float f in d.UV) if (float.IsNaN(f) || f < 0 || f > 1) return "UV outside the atlas";
        double reach = m.Outer * 4 + m.Bore * 6 + 1;
        for (int i = 0; i < d.Count; i++)
            if (Math.Abs(d.V[3 * i]) > reach || Math.Abs(d.V[3 * i + 2]) > reach || d.V[3 * i + 1] < -0.01 || d.V[3 * i + 1] > m.Length + m.Outer * 2 + 0.5)
                return $"vertex {i} far outside ({d.V[3 * i]:0.##}, {d.V[3 * i + 1]:0.##}, {d.V[3 * i + 2]:0.##})";
        int flipped = 0;
        for (int k = 0; k < d.T.Count; k += 3)
        {
            int a = d.T[k], b = d.T[k + 1], c = d.T[k + 2];
            double[] pa = { d.V[3 * a], d.V[3 * a + 1], d.V[3 * a + 2] }, pb = { d.V[3 * b], d.V[3 * b + 1], d.V[3 * b + 2] }, pc = { d.V[3 * c], d.V[3 * c + 1], d.V[3 * c + 2] };
            double[] u = { pb[0] - pa[0], pb[1] - pa[1], pb[2] - pa[2] }, v = { pc[0] - pa[0], pc[1] - pa[1], pc[2] - pa[2] };
            double[] n = { u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0] };
            double area = Math.Sqrt(n[0] * n[0] + n[1] * n[1] + n[2] * n[2]);
            if (area < 1e-12) continue;
            double dot = 0;
            foreach (int q in new[] { a, b, c }) dot += n[0] * d.N[3 * q] + n[1] * d.N[3 * q + 1] + n[2] * d.N[3 * q + 2];
            if (dot <= 0) flipped++;
        }
        return flipped > 0 ? $"{flipped} triangles face away from their normals" : null;
    }

    static void DroneTests()
    {
        var sense = new TargetSense { Distance = 1000, Dazzled = true };
        Check(!Tracking.CanSee(TrackerKind.Optical, sense), "a dazzled target can't be seen optically");
        sense.Dazzled = false;
        Check(Tracking.CanSee(TrackerKind.Optical, sense), "...and can once the dazzle ends");
        Check(Tracking.LineNear(new double[] { -5000, 0, 0 }, new double[] { 5000, 0, 0 }, new double[] { 0, 2000, 0 }, 3000), "a sight line through a blind zone is blocked");
        Check(!Tracking.LineNear(new double[] { -5000, 4000, 0 }, new double[] { 5000, 4000, 0 }, new double[] { 0, 0, 0 }, 3000), "...one passing clear of it isn't");
        Check(Tracking.LineNear(new double[] { 100, 0, 0 }, new double[] { 9000, 9000, 0 }, new double[] { 0, 0, 0 }, 3000), "a tracker inside the zone is blind");
        double ti = Drones.InterceptTime(new double[] { 1000, 0, 0 }, new double[] { 0, 0, 0 }, 100);
        Check(Near(ti, 10), $"intercept a still target 1 km off at 100 m/s: 10 s ({ti:0.##})");
        ti = Drones.InterceptTime(new double[] { 1000, 0, 0 }, new double[] { -100, 0, 0 }, 100);
        Check(Near(ti, 5), "head-on, closing at 200 m/s: 5 s");
        Check(Drones.InterceptTime(new double[] { 1000, 0, 0 }, new double[] { 200, 0, 0 }, 150) < 0, "can't catch a faster target running away");
        double[] aim = Drones.AimPoint(new double[] { 1000, 0, 0 }, new double[] { 0, 50, 0 }, 150);
        Check(aim[1] > 100 && aim[1] < 500, "leads a crossing target");
        double[] chase = Drones.AimPoint(new double[] { 1000, 0, 0 }, new double[] { 200, 0, 0 }, 150);
        Check(Near(chase[0], 1000) && Near(chase[1], 0), "an uncatchable target is chased directly");
        double[] v = Drones.Steer(new double[] { 100, 0, 0 }, new double[] { 0, 1, 0 }, 150, 90, 40, 0.5);
        double ang = Math.Atan2(v[1], v[0]) * 180 / Math.PI;
        Check(Near(ang, 45, 1e-6) && Near(Drones.Len(v), 120), $"turns 45 deg in 0.5 s at 90 deg/s and speeds up 20 m/s ({ang:0.#}, {Drones.Len(v):0.#})");
        v = Drones.Steer(new double[] { 100, 0, 0 }, new double[] { 1, 0.01, 0 }, 150, 90, 40, 0.02);
        Check(Near(Math.Atan2(v[1], v[0]), 0.01, 1e-3), "small corrections are taken at once");
        v = Drones.Steer(new double[] { 100, 0, 0 }, new double[] { -1, 0, 0 }, 150, 90, 40, 0.1);
        Check(Near(Drones.Len(v), 104) && Math.Acos(v[0] / Drones.Len(v)) * 180 / Math.PI > 8, "turning right round: it starts to turn (not a flip)");
        Check(Near(Drones.BeepInterval(5000), 1.2) && Near(Drones.BeepInterval(10), 0.07) && Near(Drones.BeepInterval(600), 0.5), "beeps faster as it closes");
    }

    static void StoneBurnerTests()
    {
        Check(Near(StoneBurner.Reach(0, 50000), 0) && Near(StoneBurner.Reach(1.2, 50000), 50000) && Near(StoneBurner.Reach(5, 50000), 50000)
              && StoneBurner.Reach(0.6, 50000) > 30000, "column reaches 50 km in 1.2 s, fast at first");
        Check(Near(StoneBurner.Strength(20), 1) && StoneBurner.Strength(35) < 1 && StoneBurner.Strength(35) > 0 && Near(StoneBurner.Strength(45), 0), "column holds 25 s, then fades by 45 s");
        Check(StoneBurner.Flash(46) > 0 && StoneBurner.Flash(48.1) == 0 && Near(StoneBurner.Flash(25), 1), "the flash outlasts the column a little (gone at 48 s)");
        Check(Near(StoneBurner.Glare(0), 1) && StoneBurner.Glare(5000) < 0.5 && StoneBurner.Glare(10000) < 0.15 && StoneBurner.Glare(20000) == 0 && StoneBurner.Glare(50000) == 0, "the glare falls off fast and is gone at 20 km");
        Check(StoneBurner.Halo(50) > 0.5 && StoneBurner.Halo(64) == 0 && StoneBurner.Halo(30) == 1, "the halo lingers after the flash");
        Check(Near(StoneBurner.RadiusAt(0, 250, 1), 250) && Near(StoneBurner.RadiusAt(1, 250, 1), 75) && Near(StoneBurner.RadiusAt(-1, 250, 1), 75), "column tapers to 30% at both ends");
        Check(Near(StoneBurner.FadeAt(0), 1) && Near(StoneBurner.FadeAt(1), 0) && StoneBurner.FadeAt(0.5) < 0.5, "column fades towards its ends");
        Check(StoneBurner.Inside(0, 240, 2, 50000, 250) && !StoneBurner.Inside(0, 260, 2, 50000, 250), "250 m radius at the blast");
        Check(StoneBurner.Inside(-30000, 100, 2, 50000, 250) && StoneBurner.Inside(30000, 100, 2, 50000, 250), "reaches both up and down");
        Check(!StoneBurner.Inside(40000, 10, 0.1, 50000, 250), "not yet that far up 0.1 s in");
        Check(!StoneBurner.Inside(51000, 0, 3, 50000, 250) && !StoneBurner.Inside(0, 0, 56, 50000, 250), "nothing beyond 50 km, nothing once faded");
        Check(StoneBurner.AtAltitude(990, 1000, -30) && !StoneBurner.AtAltitude(990, 1000, 5) && !StoneBurner.AtAltitude(5, 0, -30),
              "goes off falling through its set height; 0 means on impact only");
        Check(Near(StoneBurner.ChuteDecel(35, 35, 9.81, 1, 60), 9.81) && Near(StoneBurner.ChuteDecel(300, 35, 9.81, 1, 60), 60) && Near(StoneBurner.ChuteDecel(35, 35, 9.81, 0, 60), 0),
              "drogue: holds 35 m/s at sea level, opening capped, nothing in vacuum");
    }

    static void MinefieldTests()
    {
        Check(Near(Minefield.ClimbSpeed(10000, 120, 25), 120) && Near(Minefield.ClimbSpeed(50, 120, 25), 50) && Near(Minefield.ClimbSpeed(-50, 120, 25), -50),
              "climb: full speed far off, braking to stop at the top, back down if it overshot");
        Check(Near(Minefield.ClimbSpeed(0, 120, 25), 0), "climb: stopped at the top");
        Check(Near(Minefield.RestDistance(0, 20, 100), 20) && Near(Minefield.RestDistance(1, 20, 100), 100), "rest distance spans 20-100 m");
        Check(Near(Minefield.RestDistance(0.5, 20, 100), 60), "rest distance: even by distance, so they don't bunch at the outside");
        Check(Near(Minefield.Flown(150, 3, 0), 0) && Near(Minefield.Flown(150, 3, 3), 150) && Near(Minefield.Flown(150, 3, 9), 150) && Minefield.Flown(150, 3, 1.5) > 100,
              "mines fly out fast and brake to a stop at their spot");
        var pts = new System.Collections.Generic.List<double[]> { new double[] { 0, 0, 0 }, new double[] { 10, 0, 0 }, new double[] { 25, 0, 0 }, new double[] { 100, 0, 0 } };
        int[][] ch = Minefield.Chains(pts);
        Check(ch[0][0] == 0 && ch[0][1] == 1 && ch[0][2] == 2, "chain 0: its mine, then the nearest, then the nearest to that one");
        Check(ch[3][1] == 2 && ch[3][2] == 1, "chain 3 reflects back along the line");
        Check(Minefield.Chains(new System.Collections.Generic.List<double[]> { new double[] { 0, 0, 0 } })[0][1] == -1, "a lone mine: no reflection");
        double d2 = Minefield.SegmentDist2(new double[] { 5, 3, 0 }, new double[] { 0, 0, 0 }, new double[] { 10, 0, 0 }, out double at);
        Check(Near(d2, 9) && Near(at, 0.5), "a craft passing 3 m from a mine mid-step");
        Check(Near(Minefield.SegmentDist2(new double[] { -4, 0, 0 }, new double[] { 0, 0, 0 }, new double[] { 10, 0, 0 }, out at), 16) && at == 0, "behind the path's start");
        var lla = new System.Collections.Generic.List<double[]> { new double[] { -0.0972, -74.5577, 812.3456 }, new double[] { 1.5, 2.25, 100 } };
        var alive = new System.Collections.Generic.List<bool> { true, false };
        var lla2 = new System.Collections.Generic.List<double[]>(); var alive2 = new System.Collections.Generic.List<bool>();
        Check(Minefield.Unpack(Minefield.Pack(lla, alive), lla2, alive2) && lla2.Count == 2 && lla2[0][0] == -0.0972 && Near(lla2[0][2], 812.35, 1e-3) && alive2[0] && !alive2[1],
              "mines' rest points and state survive a save");
        Check(!Minefield.Unpack("1,2;x", lla2, alive2) && lla2.Count == 0, "a damaged save gives nothing");
    }

    static void TrackerDisplayTests()
    {
        Check(Near(TrackerDisplay.RangeAt(0), 1000) && Near(TrackerDisplay.RangeAt(1), 500000), "map range slider: 1 km to 500 km");
        Check(Near(TrackerDisplay.RangeAt(TrackerDisplay.SliderOf(50000)), 50000) && TrackerDisplay.RangeAt(0.5) < 30000, "slider is logarithmic and inverts");
        Check(TrackerDisplay.MapPoint(0, 5000, 10000, out double u, out double v) && Near(u, 0) && Near(v, 0.5), "dead ahead at half range: halfway up");
        Check(!TrackerDisplay.MapPoint(8000, 8000, 10000, out _, out _), "outside the round map");
        var blobs = new[] { new HeatBlob(0.3, -0.2, 1) };
        double hot = TrackerDisplay.Heat(0.3, -0.2, blobs, 4), cold = TrackerDisplay.Heat(-0.6, 0.5, blobs, 4);
        Check(hot > 0.85 && cold < 0.3, $"red where a craft is, haze elsewhere ({hot:0.00}, {cold:0.00})");
        TrackerDisplay.HeatColour(1, out double r, out double g, out double b);
        Check(r > 0.9 && g < 0.4 && b < 0.4, "the hottest heat is red");
        TrackerDisplay.HeatColour(0, out r, out g, out b);
        Check(r < 0.1 && g < 0.1 && b < 0.1, "no heat is the dark panel");
        Check(TrackerDisplay.ContactStrength(1, 2000, 5000, true) > 3 * TrackerDisplay.ContactStrength(8, 2000, 5000, false), "a Kerbal on EVA: a massive spike");
        Check(TrackerDisplay.ContactStrength(4, 500, 5000, false) > TrackerDisplay.ContactStrength(4, 4500, 5000, false), "nearer minds read stronger");
        var minds = new[] { new EegContact(-30, 1) };
        double calmMax = 0, busyMax = 0;
        for (int i = 0; i < 400; i++)
        {
            double time = i * 0.037;
            calmMax = Math.Max(calmMax, Math.Abs(TrackerDisplay.Trace(30, time, minds)));
            busyMax = Math.Max(busyMax, Math.Abs(TrackerDisplay.Trace(-30, time, minds)));
        }
        Check(calmMax > 0.02 && calmMax < 0.35 && busyMax > 0.6, $"the trace always moves a little, a lot at a mind ({calmMax:0.00}, {busyMax:0.00})");
        Check(TrackerDisplay.Trace(10, 1, null) != TrackerDisplay.Trace(10, 1.2, null), "the trace fluctuates over time");
        var two = new[] { new EegContact(-20, 0.8), new EegContact(25, 4) };
        Check(TrackerDisplay.Pick(-18, two) == 0 && TrackerDisplay.Pick(28, two) == 1 && TrackerDisplay.Pick(0, two) == -1, "clicking picks the busy spot under it, else nothing");
        for (double x = -3; x < 3; x += 0.37) for (double y = -3; y < 3; y += 0.41)
        { double n = TrackerDisplay.Noise(x, y); if (n < 0 || n > 1) { Check(false, "noise in 0..1"); break; } }
    }

    static void TrackingTests()
    {
        Check(Tracking.Parse("Optical") == TrackerKind.Optical && Tracking.Parse("commnet") == TrackerKind.CommNet &&
              Tracking.Parse(" consciousness ") == TrackerKind.Consciousness && Tracking.Parse("radar") == TrackerKind.None, "trackers parse");
        var near = new TargetSense { Distance = 3000, Connected = true, Crew = 2 };
        Check(Tracking.CanSee(TrackerKind.Optical, near) && Tracking.CanSee(TrackerKind.CommNet, near) && Tracking.CanSee(TrackerKind.Consciousness, near), "a near crewed connected craft: all see it");
        var far = near; far.Distance = 25000;
        Check(!Tracking.CanSee(TrackerKind.Optical, far) && Tracking.CanSee(TrackerKind.CommNet, far) && !Tracking.CanSee(TrackerKind.Consciousness, far), "beyond 20 km: optical blind; consciousness only to 5 km");
        var cloaked = near; cloaked.Cloaked = true;
        Check(!Tracking.CanSee(TrackerKind.Optical, cloaked) && Tracking.CanSee(TrackerKind.Consciousness, cloaked), "a cloak fools optical only");
        var drone = near; drone.Crew = 0;
        Check(!Tracking.CanSee(TrackerKind.Consciousness, drone) && Tracking.CanSee(TrackerKind.Optical, drone), "no Kerbals: no consciousness to sense");
        var offline = near; offline.Connected = false;
        Check(!Tracking.CanSee(TrackerKind.CommNet, offline), "no link: CommNet can't follow");
        var scrambled = near; scrambled.Scrambled = true;
        Check(!Tracking.CanSee(TrackerKind.CommNet, scrambled), "scrambled: CommNet can't follow");
        Check(!Tracking.CanSee(TrackerKind.None, near), "no tracker sees nothing");
        var beyond = near; beyond.Distance = 2000000;
        Check(Tracking.CanSee(TrackerKind.CommNet, beyond), "a CommNet lock follows any distance (only the map stops at 500 km)");

        // Lead: a target 1000 m ahead crossing at 100 m/s, missile at 500 m/s.
        Tracking.Lead(0, 0, 1000, 100, 0, 0, 500, 60, out double ax, out double ay, out double az);
        double t = az / 500 > 0 ? Math.Sqrt(ax * ax + az * az) / 500 : 0;
        Check(ax > 150 && ax < 250 && Near(az, 1000, 1e-9) && Near(Math.Sqrt(ax * ax + az * az), 500 * ax / 100, 1e-6), "lead point meets the target (" + ax.ToString("0.0") + " m ahead)");
        Tracking.Lead(0, 0, 1000, 0, 0, 900, 500, 60, out ax, out ay, out az);
        Check(ax == 0 && az == 1000, "can't catch it: aim at it");
        Tracking.Lead(0, 0, 1000, 0, 0, -200, 500, 60, out ax, out ay, out az);
        Check(Near(az, 1000 - 200 * (1000.0 / 700), 1e-6), "head-on: meets it early");
        Tracking.Lead(0, 0, 1e6, 100, 0, 0, 500, 5, out ax, out ay, out az);
        Check(Near(ax, 500, 1e-9), "lead capped at maxSeconds");
    }

    static void RustDartSlowTests()
    {
        Check(Near(Rust.Add(0, 0.1), 0.1) && Near(Rust.Add(0.5, 0.1), 0.55) && Rust.Add(0.99, 0.5) <= 1 && Rust.Add(1, 1) == 1, "rust builds up, slowing near full");
        Check(Rust.Add(-1, 2) == 1 && Rust.Add(0.3, -1) == 0.3, "rust amounts clamped");
        Rust.Tint(0, out double r0, out double g0, out double b0);
        Rust.Tint(1, out double r1, out double g1, out double b1);
        Check(r0 == 1 && g0 == 1 && b0 == 1 && r1 > g1 && g1 > b1 && r1 < 1 && b1 > 0.2, "rust tints towards orange-brown, never black");
        Check(Rust.Shine(0) == 1 && Rust.Shine(1) < 0.2, "rust is matte");

        double[] cone = Darts.Cone(20, 3);
        bool unit = true, inside = true;
        for (int i = 0; i < 20; i++)
        {
            double x = cone[i * 3], y = cone[i * 3 + 1], z = cone[i * 3 + 2];
            if (Math.Abs(x * x + y * y + z * z - 1) > 1e-9) unit = false;
            if (Math.Acos(z) * 180 / Math.PI > 3 + 1e-9) inside = false;
        }
        Check(cone.Length == 60 && unit && inside, "20 unit directions inside a 3 degree cone");
        double minSep = 10;
        for (int i = 0; i < 20; i++) for (int j = i + 1; j < 20; j++)
            {
                double dot = cone[i * 3] * cone[j * 3] + cone[i * 3 + 1] * cone[j * 3 + 1] + cone[i * 3 + 2] * cone[j * 3 + 2];
                minSep = Math.Min(minSep, Math.Acos(Math.Min(1, dot)) * 180 / Math.PI);
            }
        Check(minSep > 0.3, "no two darts on the same line (" + minSep.ToString("0.00") + " degrees apart at least)");
        Check(Darts.Damage(80, false, 5) == 80 && Darts.Damage(80, true, 5) == 400, "darts shred fragile parts");

        Check(Slow.Profile(0, 0.5, 10) == 1 && Near(Slow.Profile(1, 0.5, 10), 0.5) && Near(Slow.Profile(9.9, 0.5, 10), 0.5), "Chronos: eases down to half speed and holds");
        Check(Slow.Profile(10.6, 0.5, 10) > 0.5 && Slow.Profile(10.6, 0.5, 10) < 1 && Near(Slow.Profile(Slow.End(10), 0.5, 10), 1) && Slow.End(10) == 11.2, "then eases back up to normal");
        Check(Near(Slow.Profile(0.5, 0.9, 2), 0.9) && Slow.Profile(0.2, 0.9, 2) > 0.9 && Slow.Profile(0.2, 0.9, 2) < 1, "gun: 10% slower within 0.4 s");
        Check(Near(Slow.Profile(2, 2, 5), 2) && Slow.Profile(5.6, 2, 5) > 1 && Slow.Profile(5.6, 2, 5) < 2 && Near(Slow.Profile(Slow.End(5), 2, 5), 1), "Chronos (3.54.0): eases up to double speed, holds, settles back");
        Check(Near(Slow.Profile(0.5, 1.2, 1), 1.2) && Slow.Profile(1, 99, 5) == Slow.Fastest, "gun: 20% faster within 0.4 s; never past the limit");
        Check(Slow.OwnGain(0.5) == 0.5 && Slow.OwnGain(1) == 1 && Slow.WholeGain(0.5) == 0 && Slow.WholeGain(1) == 0, "slowed or normal time: as before");
        {
            // Two parts on a joint that pulls their velocities together each step, at double time: they settle, and a steady push
            // on both comes out four times as strong (twice the time, over twice the distance).
            double s = 2, u1 = 1, u2 = -1, dt = 0.02, a = 10;
            for (int i = 0; i < 100; i++)
            {
                double v1 = u1 * s, v2 = u2 * s, mean = (v1 + v2) / 2;
                double d1 = mean - v1 + a * dt, d2 = mean - v2 + a * dt, whole = (d1 + d2) / 2 * Slow.WholeGain(s);
                u1 += d1 * Slow.OwnGain(s) + whole; u2 += d2 * Slow.OwnGain(s) + whole;
            }
            Check(Math.Abs(u1 - u2) < 1e-9 && Near(u1 * s, 4 * a * dt * 100, 1e-6), "sped up: joints settle, gravity and thrust act four times as fast");
        }
        Check(Slow.Profile(0.1, 0.5, 0.05) > 0.5, "a hold shorter than the ramp never reaches the factor");
        bool mono = true; double prev = 2;
        for (double t = 0; t < 10; t += 0.05) { double v = Slow.Profile(t, 0.5, 10); if (v > prev + 1e-12) mono = false; prev = v; }
        Check(mono, "slowing never speeds up before the hold ends");
        Check(Slow.NewSpeed(250, 1) == 249 && Slow.NewSpeed(0.5, 1) == 0 && Slow.NewSpeed(10, -3) == 10, "each hit takes 1 m/s, never past a stop");
        Check(Near(Slow.Factor(250, 1), 0.996) && Slow.Factor(0, 1) == 1 && Slow.Factor(0.5, 1) == 0, "velocity factor");
    }

    static int Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--export-tubes") { ExportTubes(args[1]); return 0; }
        TubeTests();
        Craters();
        AirGaps();
        PuttingBack();
        TrackingTests();
        TrackerDisplayTests();
        MinefieldTests();
        StoneBurnerTests();
        DroneTests();
        RustDartSlowTests();
        FieldTests();
        ShatterTests();
        FieldSoundTests();
        ChargeSoundTests();
        AntimatterTests();
        KineticsTests();
        FleshTests();
        ContainmentTests();
        CurveTests();
        ColourTests();
        TrailTests();
        SuperlaserChecks();
        Console.WriteLine($"{passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }
    // The superlaser's beam model (stage 1): one tributary beam through the ship.
    static void SuperlaserChecks()
    {
        var tu = new BeamTuning();
        BeamPart P(int id, BeamPartKind k, double x, double y, double z, V3 axis, double len, double rad) =>
            new BeamPart { Id = id, Kind = k, Pos = new V3(x, y, z), Axis = axis.Normalized, Length = len, Radius = rad };
        V3 up = new V3(0, 1, 0);
        var gen = P(0, BeamPartKind.Generator, 0, 0, 0, up, 2, 1); gen.BasePower = 20000;
        double a = 10 * Math.PI / 180; V3 bent = new V3(Math.Sin(a), Math.Cos(a), 0);
        // muzzle at y=1; two focusing coils; a chamber with a x4 crystal; a guide coil tilted 10 degrees; a shaft on the
        // new line with four coils round it; a targeting array at its end.
        var parts = new List<BeamPart> {
            gen,
            P(1, BeamPartKind.FocusCoil, 0, 1.5, 0, up, 1, 0.8), P(2, BeamPartKind.FocusCoil, 0, 2.5, 0, up, 1, 0.8),
            P(3, BeamPartKind.Chamber, 0, 4.5, 0, up, 2, 1),
            P(4, BeamPartKind.GuideCoil, 0, 7, 0, bent, 0.5, 1),
        };
        parts[3].CrystalMultiplier = 4; parts[3].CrystalMaxPower = 1e6;
        V3 shaftMid = new V3(0, 7, 0) + bent * 3;
        parts.Add(P(5, BeamPartKind.Shaft, shaftMid.X, shaftMid.Y, shaftMid.Z, bent, 4, 0.8));
        V3 side = V3.Cross(bent, new V3(0, 0, 1)).Normalized, fwd = new V3(0, 0, 1);
        int id = 6;
        foreach (V3 off in new[] { side, -side, fwd, -fwd }) { V3 c = shaftMid + off * 1.1; parts.Add(P(id++, BeamPartKind.ContainmentCoil, c.X, c.Y, c.Z, bent, 1, 0.3)); }
        V3 arr = new V3(0, 7, 0) + bent * 5.5;
        parts.Add(P(20, BeamPartKind.TargetingArray, arr.X, arr.Y, arr.Z, bent, 1, 1));
        var tr = Superlaser.Trace(gen, parts, tu);
        Check(tr.End == BeamEnd.TargetingArray && tr.EndPart == 20 && tr.Aimable, "a whole tributary leaves through its targeting array, aimable (" + tr.End + " " + tr.EndPart + ")");
        Check(tr.FocusCoils == 2 && Near(tr.FocusFactor, 3.5), "two focusing coils by the generator: x3.5 (" + tr.FocusFactor + ")");
        Check(Near(tr.Power, 20000 * 3.5 * 4), "the crystal multiplies the focused power by 4 (" + tr.Power + ")");
        Check(V3.AngleDeg(tr.ExitDir, bent) < 0.01, "the tilted guide coil turned it 10 degrees");
        Check(tr.Shafts.Count == 1 && tr.Containment(5, tu) == 1, "its shaft has its ring of four containment coils");
        Check(Superlaser.DampenersNeeded(tr.Power, tu) == 6 && Superlaser.Damping(3, 6) == DampingState.Short && Superlaser.Damping(0, 6) == DampingState.None
            && Superlaser.Damping(6, 6) == DampingState.Enough, "280,000 power needs six flux dampeners");

        var noFocus = parts.FindAll(p => p.Kind != BeamPartKind.FocusCoil);
        tr = Superlaser.Trace(gen, noFocus, tu);
        Check(tr.End == BeamEnd.Cone && Near(tr.Power, 20000), "no focusing coils: a wide cone at base power");

        var farFocus = new List<BeamPart>(parts); farFocus.RemoveAll(p => p.Id == 1 || p.Id == 2);
        farFocus.Add(P(1, BeamPartKind.FocusCoil, 0, 3.8, 0, up, 0.4, 0.8)); farFocus.Add(P(2, BeamPartKind.FocusCoil, 0, 1.5, 0, up, 1, 0.8));
        tr = Superlaser.Trace(gen, farFocus, tu);
        Check(tr.FocusCoils == 1, "a focusing coil too far from the generator doesn't add power (" + tr.FocusCoils + ")");

        var empty = parts.ConvertAll(p => p); empty[3] = P(3, BeamPartKind.Chamber, 0, 4.5, 0, up, 2, 1);
        tr = Superlaser.Trace(gen, empty, tu);
        Check(Near(tr.Power, 20000 * 3.5) && tr.End == BeamEnd.TargetingArray, "an empty chamber: through, but no x4");
        var noChamber = parts.FindAll(p => p.Kind != BeamPartKind.Chamber);
        Check(Near(Superlaser.Trace(gen, noChamber, tu).Power, 20000 * 3.5), "no chamber at all: focused base power");

        var weak = parts.ConvertAll(p => p); weak[3] = P(3, BeamPartKind.Chamber, 0, 4.5, 0, up, 2, 1); weak[3].CrystalMultiplier = 4; weak[3].CrystalMaxPower = 30000;
        tr = Superlaser.Trace(gen, weak, tu);
        Check(tr.CrystalOver.Count == 1 && Near(tr.CrystalOver[3], 280000 - 30000) && Near(tr.Power, 280000), "a crystal too weak for the beam still multiplies it, overloaded by what it puts out over its limit");

        var noGuide = parts.FindAll(p => p.Kind != BeamPartKind.GuideCoil);
        tr = Superlaser.Trace(gen, noGuide, tu);
        Check(tr.End == BeamEnd.Struck && tr.EndPart == 5, "no guide coil: it goes straight on into the bent shaft (" + tr.End + " " + tr.EndPart + ")");
        var lone = new List<BeamPart> { gen, parts[1], parts[2], parts[3] };
        tr = Superlaser.Trace(gen, lone, tu);
        Check(tr.End == BeamEnd.Open && V3.AngleDeg(tr.ExitDir, up) < 0.01 && Near(tr.Power, 280000), "nothing after the chamber: straight out of the ship");

        var steep = parts.ConvertAll(p => p); double s = 50 * Math.PI / 180;
        steep[4] = P(4, BeamPartKind.GuideCoil, 0, 7, 0, new V3(Math.Sin(s), Math.Cos(s), 0), 0.5, 1);
        tr = Superlaser.Trace(gen, steep, tu);
        Check(tr.End == BeamEnd.Struck && tr.EndPart == 4, "a guide coil tilted 50 degrees is too steep: the beam strikes it");

        var offset = parts.ConvertAll(p => p); offset[4] = P(4, BeamPartKind.GuideCoil, 0.5, 7, 0, bent, 0.5, 1);
        tr = Superlaser.Trace(gen, offset, tu);
        Check(tr.End == BeamEnd.Struck && tr.EndPart == 4, "a guide coil half its opening off the line: struck");

        var slight = parts.ConvertAll(p => p); slight[4] = P(4, BeamPartKind.GuideCoil, 0.25, 7, 0, bent, 0.5, 1);
        tr = Superlaser.Trace(gen, slight, tu);
        Check(tr.Through.Contains(4), "a quarter of its opening off: still through");

        // a guide coil between the focusing coils and the chamber bends it there; the chamber and the rest follow the new line
        {
            var early = new List<BeamPart> { gen, parts[1], parts[2], P(4, BeamPartKind.GuideCoil, 0, 3.25, 0, bent, 0.5, 1) };
            V3 g = new V3(0, 3.25, 0), ch = g + bent * 1.5, ar = g + bent * 3.0;
            var chamber = P(3, BeamPartKind.Chamber, ch.X, ch.Y, ch.Z, bent, 2, 1); chamber.CrystalMultiplier = 4; chamber.CrystalMaxPower = 1e6;
            early.Add(chamber); early.Add(P(20, BeamPartKind.TargetingArray, ar.X, ar.Y, ar.Z, bent, 1, 1));
            tr = Superlaser.Trace(gen, early, tu);
            Check(tr.End == BeamEnd.TargetingArray && Near(tr.Power, 280000) && V3.AngleDeg(tr.ExitDir, bent) < 0.01,
                "a guide coil before the chamber (after the focusing coils) bends the beam into it (" + tr.End + " " + tr.Power + ")");
            // before any focusing coil it doesn't bend it: tilted, it's struck; straight, the beam goes through it
            var first = new List<BeamPart> { gen, P(4, BeamPartKind.GuideCoil, 0, 1.25, 0, bent, 0.5, 1), P(1, BeamPartKind.FocusCoil, 0, 2.0, 0, up, 1, 0.8) };
            tr = Superlaser.Trace(gen, first, tu);
            Check(tr.End == BeamEnd.Cone, "a tilted guide coil before any focusing coil: not bent; the beam never reaches a focusing coil, so it sprays out in a cone (" + tr.End + ")");
            first[1] = P(4, BeamPartKind.GuideCoil, 0, 1.25, 0, up, 0.5, 1);
            tr = Superlaser.Trace(gen, first, tu);
            Check(tr.Through.Contains(4) && tr.FocusCoils == 1 && tr.End == BeamEnd.Open, "a straight guide coil before the focusing coil: through");
        }

        // nine focusing coils stacked on the generator are all in the run, but give no more than four; the green crystal takes that
        {
            var nine = new List<BeamPart> { gen };
            for (int i = 0; i < 9; i++) nine.Add(P(100 + i, BeamPartKind.FocusCoil, 0, 1.625 + 1.25 * i, 0, up, 1.25, 0.8));
            var c9 = P(3, BeamPartKind.Chamber, 0, 1 + 11.25 + 1.5, 0, up, 3, 1); c9.CrystalMultiplier = 4; c9.CrystalMaxPower = 345000;
            nine.Add(c9);
            tr = Superlaser.Trace(gen, nine, tu);
            Check(tr.FocusCoils == 9 && !tr.CrystalOver.ContainsKey(3) && Near(tr.FocusFactor, Superlaser.FocusFactor(4, tu)), "nine stacked focusing coils give what four do, and don't overload the 345,000 crystal (" + tr.FocusCoils + ", x" + tr.FocusFactor + ")");
            nine.RemoveAll(p => p.Id >= 104 && p.Id < 109); nine.Remove(c9);
            tr = Superlaser.Trace(gen, nine, tu);
            Check(tr.FocusCoils == 4 && 20000 * tr.FocusFactor * 4 < 345000, "nor do four (" + 20000 * tr.FocusFactor * 4 + ")");
            var afterChamber = new List<BeamPart> { gen, P(1, BeamPartKind.FocusCoil, 0, 1.5, 0, up, 1, 0.8), P(3, BeamPartKind.Chamber, 0, 3, 0, up, 2, 1), P(2, BeamPartKind.FocusCoil, 0, 4.5, 0, up, 1, 0.8) };
            Check(Superlaser.Trace(gen, afterChamber, tu).FocusCoils == 1, "a focusing coil past the chamber is out of the run: it doesn't count");
        }
        // a guide coil turned 45 degrees (and a little over, as the editor gives) still bends it; 46 doesn't
        foreach (double deg in new[] { 15.0, 45.0, 45.4, 45.9, 46.2 })
        {
            double r = deg * Math.PI / 180;
            var g = new List<BeamPart> { gen, parts[1], parts[2], P(4, BeamPartKind.GuideCoil, 0, 4, 0, new V3(Math.Sin(r), Math.Cos(r), 0), 0.5, 1) };
            tr = Superlaser.Trace(gen, g, tu);
            bool bends = deg < 46;
            Check(bends ? tr.End == BeamEnd.Open && V3.AngleDeg(tr.ExitDir, up) > deg - 0.1 : tr.End == BeamEnd.Struck, $"a guide coil at {deg} degrees {(bends ? "bends it" : "is too steep")} ({tr.End})");
        }
        Check(Near(Superlaser.CoolingFactor(0, tu), 1) && Near(Superlaser.CoolingFactor(500, tu), 2) && Near(Superlaser.CoolingFactor(-5, tu), 1), "500 kW of radiators cools it twice as fast");
        Check(Near(Superlaser.HeatKW(20000, 1, tu), 1250) && Near(Superlaser.HeatKW(200000, 1, tu), 12500) && Near(Superlaser.HeatKW(200000, 4, tu), 25000),
              "SystemHeat: the base 20,000 power is 1.25 MW, 200,000 is 12.5 MW; as one of four tributaries, twice that");

        // a splitter forks the beam: two beams of half the power, 45 degrees either side, each followed on its own
        {
            var sp = P(40, BeamPartKind.Splitter, 0, 4, 0, up, 1.5, 1); sp.Side = new V3(1, 0, 0);
            var basic = new List<BeamPart> { gen, parts[1], parts[2], sp };
            tr = Superlaser.Trace(gen, basic, tu);
            Check(tr.End == BeamEnd.Split && tr.EndPart == 40 && tr.Branches.Count == 2 && tr.BeamCount == 2, "a splitter: the beam ends in it as two (" + tr.End + ")");
            Check(Near(tr.Power, 70000) && Near(tr.Branches[0].Power, 35000) && Near(tr.Branches[1].Power, 35000) && Near(tr.TotalPower, 70000), "each has half the power");
            var d0 = tr.Branches[0].ExitDir; var d1 = tr.Branches[1].ExitDir;
            Check(Near(V3.AngleDeg(d0, up), 45, 1e-6) && Near(V3.AngleDeg(d1, up), 45, 1e-6) && Near(V3.AngleDeg(d0, d1), 90, 1e-6) && Math.Abs(d0.Z) < 1e-9 && d0.X * d1.X < 0,
                  "45 degrees either side, in the plane of its side axis (" + d0 + " " + d1 + ")");
            Check(tr.Branches[0].End == BeamEnd.Open && Near(tr.Branches[0].StartAt, tr.EndAt) && tr.Branches[0].Parent == tr, "each goes on from the splitter");
            // a guide coil on one branch, tilted 45 degrees back, turns it straight up again; a chamber on the other multiplies only it
            double q = 45 * Math.PI / 180; V3 left = new V3(-Math.Sin(q), Math.Cos(q), 0), right = new V3(Math.Sin(q), Math.Cos(q), 0);
            V3 gp = new V3(0, 4, 0) + left * 4, cp = new V3(0, 4, 0) + right * 4;
            var withGuide = new List<BeamPart>(basic) { P(41, BeamPartKind.GuideCoil, gp.X, gp.Y, gp.Z, up, 0.5, 1) };
            var c2 = P(42, BeamPartKind.Chamber, cp.X, cp.Y, cp.Z, right, 2, 1); c2.CrystalMultiplier = 4; c2.CrystalMaxPower = 1e6; withGuide.Add(c2);
            tr = Superlaser.Trace(gen, withGuide, tu);
            BeamTrace L = tr.Branches.Find(b => b.ExitDir.X < 1e-6 && b.Through.Contains(41)), R = tr.Branches.Find(b => b.Through.Contains(42));
            Check(L != null && V3.AngleDeg(L.ExitDir, up) < 0.01, "a guide coil turns a branch 45 degrees back to straight up");
            Check(R != null && Near(R.Power, 35000 * 4) && Near(tr.TotalPower, 35000 * 5), "a crystal on one branch multiplies only that one (" + (R?.Power ?? 0) + ")");
            // a splitter on a branch splits it again; tilted, or before any focusing coil, it's struck
            V3 s2 = new V3(0, 4, 0) + right * 4;
            var twice = new List<BeamPart>(basic) { P(43, BeamPartKind.Splitter, s2.X, s2.Y, s2.Z, right, 1.5, 1) };
            tr = Superlaser.Trace(gen, twice, tu);
            Check(tr.BeamCount == 3 && Near(tr.TotalPower, 70000), "a splitter on a branch: three beams, a half and two quarters (" + tr.BeamCount + ")");
            var tilted = new List<BeamPart> { gen, parts[1], parts[2], P(40, BeamPartKind.Splitter, 0, 4, 0, bent, 1.5, 1) };
            Check(Superlaser.Trace(gen, tilted, tu).End == BeamEnd.Struck, "a splitter tilted off the beam: struck");
            var noCoil = new List<BeamPart> { gen, P(40, BeamPartKind.Splitter, 0, 2, 0, up, 1.5, 1) };
            Check(Superlaser.Trace(gen, noCoil, tu).End == BeamEnd.Cone, "unfocused: still a cone");

            // a merger (a splitter turned round) above the splitter: guide coils turn each half back into its arms, and
            // they leave it straight up as one beam with the power of both
            double h = 45 * Math.PI / 180;
            V3 l1 = new V3(-Math.Sin(h), Math.Cos(h), 0), r1 = new V3(Math.Sin(h), Math.Cos(h), 0);
            // each half: a guide coil turns it straight up, a second turns it back in towards the middle, into an arm
            V3 sc = new V3(0, 4, 0), gl = sc + l1 * 4, gr = sc + r1 * 4, gl2 = gl + up * 4, gr2 = gr + up * 4;
            V3 mc = gl2 + r1 * 4;
            var rejoin = new List<BeamPart>(basic) {
                P(50, BeamPartKind.GuideCoil, gl.X, gl.Y, gl.Z, up, 0.5, 1), P(51, BeamPartKind.GuideCoil, gr.X, gr.Y, gr.Z, up, 0.5, 1),
                P(53, BeamPartKind.GuideCoil, gl2.X, gl2.Y, gl2.Z, r1, 0.5, 1), P(54, BeamPartKind.GuideCoil, gr2.X, gr2.Y, gr2.Z, l1, 0.5, 1) };
            var mg = P(52, BeamPartKind.Merger, mc.X, mc.Y, mc.Z, up, 1.5, 1.875); mg.Side = new V3(1, 0, 0); rejoin.Add(mg);
            tr = Superlaser.Trace(gen, rejoin, tu);
            Check(tr.BeamCount == 1 && Near(tr.TotalPower, 70000), "split and merged again: one beam with the whole power (" + tr.BeamCount + ", " + tr.TotalPower + ")");
            BeamTrace outBeam = null; foreach (BeamTrace l in tr.Leaves()) outBeam = l;
            Check(outBeam != null && outBeam.FromMerger == 52 && V3.AngleDeg(outBeam.ExitDir, up) < 0.01 && outBeam.Joined.Count == 1, "it leaves the merger along its axis");
            Check(Near(Superlaser.Trace(gen, rejoin, tu, id => id == 52 ? 100000 : 0).TotalPower, 170000), "another generator's beam into the merger adds its power");
            // only one beam into it: it goes through at its own power
            var half = rejoin.FindAll(p => p.Id != 54);
            tr = Superlaser.Trace(gen, half, tu);
            int outs = 0; double outP = 0; foreach (BeamTrace l in tr.Leaves()) if (l.FromMerger == 52) { outs++; outP = l.Power; }
            Check(outs == 1 && Near(outP, 35000), "one beam into a merger: through at its own power");
            // coming in straight along its axis (not into an arm): struck
            var straight = new List<BeamPart> { gen, parts[1], parts[2], P(52, BeamPartKind.Merger, 0, 5, 0, up, 1.5, 1.875) };
            Check(Superlaser.Trace(gen, straight, tu).End == BeamEnd.Struck, "a beam straight into a merger's base: struck");
        }

        // a Resonance Alignment Lens after the crystal aligns the beam; before it, or with no crystal, it doesn't
        {
            V3 u = new V3(0, 1, 0);
            var ch = P(3, BeamPartKind.Chamber, 0, 4.5, 0, u, 2, 1); ch.CrystalMultiplier = 4; ch.CrystalMaxPower = 1e6;
            var lensAfter = new List<BeamPart> { gen, parts[1], parts[2], ch, P(60, BeamPartKind.AlignLens, 0, 6.5, 0, u, 1.5, 1.875) };
            tr = Superlaser.Trace(gen, lensAfter, tu);
            Check(tr.Through.Contains(60) && tr.Aligned && tr.End == BeamEnd.Open && Near(tr.Power, 280000), "a lens after the crystal: through, and the beam is aligned");
            var lensBefore = new List<BeamPart> { gen, parts[1], parts[2], P(60, BeamPartKind.AlignLens, 0, 3.8, 0, u, 1.2, 1.875), P(3, BeamPartKind.Chamber, 0, 5.6, 0, u, 2, 1) };
            lensBefore[4].CrystalMultiplier = 4; lensBefore[4].CrystalMaxPower = 1e6;
            tr = Superlaser.Trace(gen, lensBefore, tu);
            Check(tr.Through.Contains(60) && tr.Through.Contains(3) && !tr.Aligned, "a lens before the crystal doesn't align it");
            var noCrystal = new List<BeamPart> { gen, parts[1], parts[2], P(60, BeamPartKind.AlignLens, 0, 4, 0, u, 1.5, 1.875) };
            Check(!Superlaser.Trace(gen, noCrystal, tu).Aligned, "a lens with no crystal before it doesn't either");
            var none = new List<BeamPart> { gen, parts[1], parts[2], ch };
            Check(!Superlaser.Trace(gen, none, tu).Aligned, "no lens: not aligned");
            // split after the lens: both halves aligned
            var sp = P(40, BeamPartKind.Splitter, 0, 9, 0, u, 1.5, 1); sp.Side = new V3(1, 0, 0);
            var splitAligned = new List<BeamPart>(lensAfter) { sp };
            tr = Superlaser.Trace(gen, splitAligned, tu);
            bool both = tr.BeamCount == 2; foreach (BeamTrace l in tr.Leaves()) both &= l.Aligned;
            Check(both, "split after the lens: both halves aligned");
        }
        // what it's like along its way, and the first thing wrong on it
        {
            V3 u = new V3(0, 1, 0);
            BeamPart Chamber(int id, double y, double times) { BeamPart c = P(id, BeamPartKind.Chamber, 0, y, 0, u, 1, 1); c.CrystalMultiplier = times; c.CrystalMaxPower = 1e9; return c; }
            BeamTrace way = Superlaser.Trace(gen, new List<BeamPart> { gen, parts[1], parts[2], Chamber(80, 4.2, 5), Chamber(81, 6.2, 2) }, tu);
            List<BeamPlan.Change> ways = BeamPlan.Changes(way, tu);
            Check(ways.Count == 5 && Near(ways[0].Power, gen.BasePower) && ways[0].At == 0 && ways[0].Crystal < 0, "it comes out of the generator at its base power");
            Check(ways.Count == 5 && Near(ways[1].Power, gen.BasePower * 3) && Near(ways[2].Power, gen.BasePower * 3.5), "stronger after each focusing coil");
            Check(ways.Count == 5 && ways[3].Crystal == 80 && Near(ways[3].Power, gen.BasePower * 17.5) && ways[4].Crystal == 81 && Near(ways[4].Power, way.Power) && ways[4].At > ways[3].At, "and changed by each crystal, where it is");
            BeamFault Fault(bool meets, params BeamPart[] more) { var all = new List<BeamPart> { gen }; all.AddRange(more); return BeamPlan.First(Superlaser.Trace(gen, all, tu), tu, meets, out _, out _); }
            BeamPart lens = P(82, BeamPartKind.AlignLens, 0, 6.2, 0, u, 1, 1), exit = P(83, BeamPartKind.TributaryArray, 0, 8.2, 0, u, 1, 1);
            Check(Fault(true, Chamber(80, 4.2, 5)) == BeamFault.NoFocus, "no focusing coil comes first, whatever else is missing");
            Check(Fault(true, parts[1], parts[2]) == BeamFault.NoCrystal, "then a crystal");
            Check(Fault(true, parts[1], parts[2], Chamber(80, 4.2, 0), lens, exit) == BeamFault.EmptyChamber, "(or an empty chamber)");
            Check(Fault(true, parts[1], parts[2], Chamber(80, 4.2, 5)) == BeamFault.NoLens && Fault(true, parts[1], parts[2], Chamber(80, 4.2, 5), exit) == BeamFault.NoLens, "then a lens, if the beams are to meet");
            Check(Fault(false, parts[1], parts[2], Chamber(80, 4.2, 5)) == BeamFault.NoArray && Fault(true, parts[1], parts[2], Chamber(80, 4.2, 5), lens) == BeamFault.NoArray, "then an array");
            Check(Fault(true, parts[1], parts[2], Chamber(80, 4.2, 5), lens, exit) == BeamFault.None, "and then nothing");
        }
        // the guide in the editor: what it says to stack works, and its parts are called what the part list calls them
        {
            V3 u = new V3(0, 1, 0);
            foreach (BuildGuide g in BuildGuide.All)
            {
                var stack = new List<BeamPart> { gen, parts[1], parts[2] }; double y = 4.2; int num = 90;
                for (int i = g.Stack.Length - 1; i >= 0; i--)
                {
                    BeamPartKind k = g.Stack[i].Kind;
                    if (k != BeamPartKind.Chamber && k != BeamPartKind.AlignLens && k != BeamPartKind.TributaryArray && k != BeamPartKind.Accumulator) continue;
                    BeamPart p = P(num++, k, 0, y, 0, u, 1, 1); if (k == BeamPartKind.Chamber) { p.CrystalMultiplier = 4; p.CrystalMaxPower = 345000; }
                    stack.Add(p); y += 2;
                }
                BeamTrace built = Superlaser.Trace(gen, stack, tu);
                Check(BeamPlan.First(built, tu, g != BuildGuide.Bomb, out _, out _) == BeamFault.None && built.End == (g == BuildGuide.Bomb ? BeamEnd.Stored : BeamEnd.TributaryArray), $"the {g.Name} guide's stack works as it says");
                bool steps = g.Steps.Length == 6; foreach (BuildGuide.Block b in g.Stack) steps &= b.Step >= 1 && b.Step <= g.Steps.Length;
                Check(steps, "in six steps, each part in one of them");
            }
            string root = AppContext.BaseDirectory; while (root != null && !System.IO.Directory.Exists(System.IO.Path.Combine(root, "configs", "Parts"))) root = System.IO.Path.GetDirectoryName(root);
            var titles = new List<string>();
            if (root != null)
                foreach (string f in System.IO.Directory.GetFiles(System.IO.Path.Combine(root, "configs", "Parts"), "part.cfg", System.IO.SearchOption.AllDirectories))
                    foreach (string l in System.IO.File.ReadAllLines(f)) if (l.TrimStart().StartsWith("title = ")) titles.Add(l.Substring(l.IndexOf('=') + 2).Trim());
            string all = string.Join(" ", BuildGuide.Superlaser_.Steps) + " " + string.Join(" ", BuildGuide.Bomb.Steps); bool named = true;
            foreach (string n in new[] { "Primary Focusing Coil", "Tributary Beam Generator", "Amplification Chamber", "Amplification Crystal", "Resonance Alignment Lens", "Tributary Targeting Array", "Beam Capacitor Bank",
                                         "Beam Power Conduit", "Gravitational Flux Dampener", "Focusing Dish", "Beam Accumulator", "Beam Reflector" })
                named &= all.Contains(n) && titles.Exists(t => t == n || t.EndsWith(" " + n));
            Check(named, "and calls the parts what the part list does");
        }
        // where tributaries meet with no dish, and what happens there
        {
            var from = new List<V3> { new V3(-10, 0, 0), new V3(10, 0, 0), new V3(0, 0, -10) };
            var dir = new List<V3> { new V3(1, 1, 0), new V3(-1, 1, 0), new V3(0, 1, 1) };
            Check(Superlaser.Crossing(from, dir, 5000, out V3 m) && Near(m.X, 0, 1e-6) && Near(m.Y, 10, 1e-6) && Near(m.Z, 0, 1e-6), "three arrays tilted in meet at (0, 10, 0): " + m);
            Check(!Superlaser.Crossing(new List<V3> { new V3(-5, 0, 0), new V3(5, 0, 0) }, new List<V3> { new V3(0, 1, 0), new V3(0, 1, 0) }, 5000, out _), "parallel arrays never meet");
            Check(!Superlaser.Crossing(new List<V3> { new V3(-10, 0, 0), new V3(10, 0, 0) }, new List<V3> { new V3(-1, 1, 0), new V3(1, 1, 0) }, 5000, out _), "arrays tilted apart: the crossing is behind them, no meeting");
            Check(Superlaser.Meet(2, false, true) == Superlaser.MeetOutcome.Explode && Superlaser.Meet(3, true, false) == Superlaser.MeetOutcome.Scatter
                  && Superlaser.Meet(2, true, true) == Superlaser.MeetOutcome.Combine && Superlaser.Meet(1, false, false) == Superlaser.MeetOutcome.None,
                  "meeting: any beam unaligned explodes; all aligned scatter with no dish and combine with one; one beam alone doesn't meet");
        }
        // the beam leans up to 15 degrees to go through the middle of the next guide coil
        {
            V3 u = new V3(0, 1, 0);
            // a guide coil 4 m past the last focusing coil, 0.3 m off the line (4.3 degrees): it leans into its middle
            var lean = new List<BeamPart> { gen, parts[1], parts[2], P(70, BeamPartKind.GuideCoil, 0.3, 7, 0, u, 0.5, 1) };
            tr = Superlaser.Trace(gen, lean, tu);
            Check(tr.Through.Contains(70) && tr.End == BeamEnd.Open && tr.Path.Count >= 3, "it leans to go through the middle of a guide coil a little off its line (" + tr.End + ")");
            var wide = new List<BeamPart> { gen, parts[1], parts[2], P(70, BeamPartKind.GuideCoil, 1.0, 7, 0, u, 0.5, 1) };
            Check(Superlaser.Trace(gen, wide, tu).Through.Contains(70), "up to 15 degrees: a coil 1 m off over 4 m (14 degrees)");
            var far = new List<BeamPart> { gen, parts[1], parts[2], P(70, BeamPartKind.GuideCoil, 1.2, 7, 0, u, 0.5, 1) };
            Check(!Superlaser.Trace(gen, far, tu).Through.Contains(70), "not more than 15 degrees (a coil 1.2 m off over 4 m)");
            Check(Superlaser.PowerToDestroy(5.2915158e22) > 0.95e6 && Superlaser.PowerToDestroy(5.2915158e22) < 1e6,
                  "Kerbin takes just under a million power to destroy (" + Superlaser.PowerToDestroy(5.2915158e22).ToString("N0") + ")");
            Check(Superlaser.PowerToDestroy(9.7599066e20) == 500000 && Superlaser.PowerToDestroy(3e15) == 500000,
                  "the Mun and Gilly take the minimum, 500,000 power");
            // a guide coil raised a little above where the tilted one would sit: still reached
            double q = 45 * Math.PI / 180; V3 tilt = new V3(Math.Sin(q), Math.Cos(q), 0);
            var raised = new List<BeamPart> { gen, parts[1], parts[2], P(71, BeamPartKind.GuideCoil, 0, 4, 0, u, 0.5, 1), P(72, BeamPartKind.GuideCoil, 0.15, 5.2, 0, tilt, 0.5, 1) };
            tr = Superlaser.Trace(gen, raised, tu);
            Check(tr.Through.Contains(72) && V3.AngleDeg(tr.ExitDir, tilt) < 0.01, "a tilted guide coil set a little off the line still turns it");
        }
        // Accumulators, reflectors, and guide coils too weak for a beam (3.35.0)
        {
            V3 u = up, n45 = new V3(1, -1, 0).Normalized;      // (a mirror's face looking back down the beam and to +X)
            BeamPart Acc(int id, double x, double y, V3 ax, double power) { var q = P(id, BeamPartKind.Accumulator, x, y, 0, ax, 4, 1.875); q.BasePower = power; return q; }
            var store = Acc(80, 0, 6, u, 2e6);
            var fill = new List<BeamPart> { gen, parts[1], parts[2], store };
            tr = Superlaser.Trace(gen, fill, tu);
            Check(tr.End == BeamEnd.Stored && tr.EndPart == 80 && Near(tr.EndAt, 3) && Near(tr.TotalPower, 70000), $"a beam into an accumulator's base is stored ({tr.End}, {tr.TotalPower:N0})");
            tr = Superlaser.Trace(gen, new List<BeamPart> { gen, parts[1], parts[2], Acc(80, 0, 6, new V3(0, -1, 0), 0) }, tu);
            Check(tr.End == BeamEnd.Struck, "into its top it isn't: it strikes it");
            tr = Superlaser.Trace(store, fill, tu);
            Check(tr.End == BeamEnd.Open && Near(tr.Power, 2e6) && !tr.Unfocused && Near(tr.FocusFactor, 1) && !tr.Aligned, "its own beam: at its output, focused without coils");
            store.Aligned = store.Crystal = true;
            Check(Superlaser.Trace(store, fill, tu).Aligned, "aligned if what it stored was");
            // a mirror turning the beam 90 degrees, which no guide coil can
            var mirror = P(81, BeamPartKind.Reflector, 0, 11, 0, n45, 0.3, 2);
            tr = Superlaser.Trace(store, new List<BeamPart> { store, mirror }, tu);
            Check(tr.End == BeamEnd.Open && V3.AngleDeg(tr.ExitDir, new V3(1, 0, 0)) < 1e-6 && Near(tr.PowerAt[81], 2e6), $"a mirror at 45 degrees turns it 90 ({tr.ExitDir})");
            var second = P(82, BeamPartKind.Reflector, 5, 11, 0, new V3(-1, 1, 0), 0.3, 2);
            tr = Superlaser.Trace(store, new List<BeamPart> { store, mirror, second }, tu);
            Check(V3.AngleDeg(tr.ExitDir, u) < 1e-6 && Near(tr.ExitPoint.X, 5, 1e-6), "two of them step it sideways");
            var square = P(83, BeamPartKind.Reflector, 0, 11, 0, -u, 0.3, 2);
            tr = Superlaser.Trace(store, new List<BeamPart> { store, square }, tu);
            Check(tr.End == BeamEnd.Returned && tr.EndPart == 83 && Near(tr.EndAt, 3), $"square on, it goes back the way it came ({tr.End} at {tr.EndAt})");
            var lastSquare = P(84, BeamPartKind.Reflector, 5, 11, 0, new V3(-1, 0, 0), 0.3, 2);
            Check(Superlaser.Trace(store, new List<BeamPart> { store, mirror, lastSquare }, tu).End == BeamEnd.Returned, "round a corner too");
            {
                // (each point of its path is drawn from the part it's at: the corner on a mirror from that mirror)
                var line = new List<BeamPart> { store, mirror, second };
                BeamTrace corners = Superlaser.Trace(store, line, tu);
                Check(corners.Path.Count >= 3 && line[Superlaser.Nearest(line, corners.Path[1])] == mirror && line[Superlaser.Nearest(line, corners.Path[2])] == second && line[Superlaser.Nearest(line, corners.Path[0])] == store,
                      "a beam's corners go with their mirrors");
                Check(Superlaser.Nearest(new List<BeamPart>(), new V3(0, 0, 0)) == -1, "with no parts, a beam's points go with none");
            }
            Check(Superlaser.Trace(store, new List<BeamPart> { store, P(85, BeamPartKind.Reflector, 0, 11, 0, u, 0.3, 2) }, tu).End == BeamEnd.Struck, "its back isn't a mirror");
            // guide coils: only beams under 5 million
            var coil = P(86, BeamPartKind.GuideCoil, 0, 10, 0, new V3(Math.Sin(0.5), Math.Cos(0.5), 0), 0.5, 1);
            foreach (double power in new[] { 4.9e6, 5e6, 40e6 })
            {
                store.BasePower = power;
                tr = Superlaser.Trace(store, new List<BeamPart> { store, coil }, tu);
                bool turned = V3.AngleDeg(tr.ExitDir, coil.Axis) < 1e-6;
                Check(turned == power < 5e6 && tr.TooStrong.Contains(86) != turned && (turned || V3.AngleDeg(tr.ExitDir, u) < 1e-6), $"a guide coil and {power:N0} power: {(turned ? "turned" : "straight on")}");
            }
            // (the crystal between two coils takes it over what the second can turn, not the first)
            store.BasePower = 1.5e6;
            var ch2 = P(87, BeamPartKind.Chamber, 0, 10, 0, u, 2, 1.875); ch2.CrystalMultiplier = 4; ch2.CrystalMaxPower = 1e9;
            var c1 = P(88, BeamPartKind.GuideCoil, 0, 13, 0, new V3(0.3, 1, 0).Normalized, 0.5, 1);
            tr = Superlaser.Trace(store, new List<BeamPart> { store, ch2, c1 }, tu);
            Check(Near(tr.Power, 6e6) && tr.TooStrong.Contains(88) && Near(tr.PowerAt[87], 1.5e6), "a crystal can take it over what the next coil can turn");
            store.BasePower = 0;
            // what it stores
            Check(Near(BeamStore.Contain(10e6, 100), 1000) && BeamStore.Contain(20e6, 100) == 2 * BeamStore.Contain(10e6, 100) && BeamStore.Contain(-1, 100) == 0, "containing twice as much takes twice the charge");
            double field = 1; for (int i = 0; i < 100; i++) field = BeamStore.Field(field, 0, 0.02, 3);
            Check(field > 0.3 && field < 0.34 && BeamStore.Field(0.5, 0.5, 1, 3) > BeamStore.Field(0.5, 0, 1, 3) && BeamStore.Field(0.5, 1, 1, 3) > 0.99, $"its containment fails over 3 s, slower half fed, and comes back ({field:0.00})");
            // a planet destroyed by an accumulator going off on it (3.36.0)
            Check(BombBurst.Needs(2e6) == 10e6, "a bomb needs 5 s of the beam that would destroy it");
            Check(BombBurst.Placed(false, 1500, 1200) && !BombBurst.Placed(false, 5000, 1200) && BombBurst.Placed(true, 9000, 0) && !BombBurst.Placed(true, 11000, 0), "on the ground, or under 10 km in a gas giant");
            bool more = true; double cr = -1, pl = -1; for (double life = 0; life <= 10; life += 0.1) { more &= BombBurst.Crater(life) > cr && BombBurst.Plume(life) > pl; cr = BombBurst.Crater(life); pl = BombBurst.Plume(life); }
            Check(more && cr > 0.2 && cr < 0.3 && pl > 0.7 && pl < 1.1, $"its crater and the air it throws out only grow ({cr:0.00} rad, {pl:0.00} radii)");
            Check(BombBurst.Flash(0) == 1 && BombBurst.Flash(3) < 0.01 && BombBurst.FrontBright(0) == 0 && BombBurst.FrontBright(8) < 0.02, "the flash and the front are gone well before it blows");
            Check(BeamStore.FromSlider(1) == BeamStore.MaxOutput && BeamStore.FromSlider(0) == 0, "the output slider's ends");
            foreach (double v in new[] { 5e5, 1.96e6, 5e6, 3.3e7 })
                Check(Math.Abs(BeamStore.FromSlider(BeamStore.ToSlider(v)) / v - 1) < 0.005, $"the output slider goes to {v:N0} and back");
            double lo = 99, hi = 0, sum = 0; for (int i = 0; i < 6000; i++) { double w = BeamStore.Wander(10, 20, i * 0.05, 1.7); lo = Math.Min(lo, w); hi = Math.Max(hi, w); sum += w; }
            Check(lo >= 10 && lo < 10.5 && hi <= 20 && hi > 19.5 && Math.Abs(sum / 6000 - 15) < 0.75, $"a cracked crystal wanders between x10 and x20 ({lo:0.0}-{hi:0.0}, {sum / 6000:0.0} on average)");
            Check(Superlaser.Damping(5e6, 2e6) == DampingState.Enough && Superlaser.Damping(1e6, 2e6) == DampingState.Short && Superlaser.Damping(0.0, 2e6) == DampingState.None, "damping by power");
        }
        // Kerbin's fragment
        {
            var f = new ChunkField(600000, 0.3, -0.2, 0.93);
            double n = Math.Sqrt(0.3 * 0.3 + 0.2 * 0.2 + 0.93 * 0.93), kx = 0.3 / n, ky = -0.2 / n, kz = 0.93 / n;
            // (a made-up Kerbin: 120 m at the KSC, hills further out)
            double Hill(double a, double b) => 120 + 900 * Math.Sin(a * 14) * Math.Sin(b * 11) * Math.Min(1, (a * a + b * b) * 40);
            var ground = new GroundMap();
            while (!ground.Ready) if (ground.Next(out double ga, out double gb)) ground.Put(Hill(ga, gb));
            f.Ground = ground;
            var at = f.At(kx, ky, kz);
            Check(at.OnCap && Math.Abs(at.Height - f.Base - 120) < 0.01 && at.Glow == 0, "the KSC's ground is Kerbin's own, untouched");
            // the ground stays where it was: points over the KSC face, seen from the new centre, are Kerbin's surface
            {
                double worst = 0; int seen = 0;
                foreach (double r in new[] { 0.005, 0.02, 0.03 })
                    for (int i = 0; i < 12; i++)
                    {
                        f.FromMap(r * Math.Cos(i), r * Math.Sin(i), out double qx, out double qy, out double qz);
                        double h = 600000 + Hill(r * Math.Cos(i), r * Math.Sin(i));
                        double px = qx * h - kx * f.Shift, py = qy * h - ky * f.Shift, pz = qz * h - kz * f.Shift, pl = Math.Sqrt(px * px + py * py + pz * pz);
                        worst = Math.Max(worst, Math.Abs(f.At(px / pl, py / pl, pz / pl).Height - pl)); seen++;
                    }
                Check(worst < 0.5 && seen == 36, $"round the KSC the ground hasn't moved (at most {worst:0.00} m)");
            }
            Check(f.At(-kx, -ky, -kz).Height < 600000 * 0.68, "the far side is gone, down to where the core was");
            {
                // over the KSC's face none of the sides show; off to the side they do
                Check(f.OverFace(kx * 260000, ky * 260000, kz * 260000) && !f.OverFace(-kx * 400000, -ky * 400000, -kz * 400000), "over the KSC's face, and not");
                f.Extent(out double low, out double high);
                Check(low > 150000 && low < f.Base && high > f.Base && high < 460000, $"the fragment reaches {low / 1000:0} to {high / 1000:0} km from its centre");
            }
            {
                // its centre is its centre of mass
                var r2 = new Random(5); double mx = 0, my = 0, mz = 0, mv = 0;
                for (int i = 0; i < 20000; i++)
                {
                    double z = r2.NextDouble() * 2 - 1, g = r2.NextDouble() * Math.PI * 2, sr = Math.Sqrt(1 - z * z), x = sr * Math.Cos(g), y = sr * Math.Sin(g);
                    double h = f.At(x, y, z).Height / 600000, h3 = h * h * h; mv += h3; mx += x * h3 * h * 0.75; my += y * h3 * h * 0.75; mz += z * h3 * h * 0.75;
                }
                double off = Math.Sqrt(mx * mx + my * my + mz * mz) / mv;
                Check(off < 0.04, $"the fragment's centre is its centre of mass (within {off * 600:0} km)");
            }
            // its volume: about a tenth of Kerbin's (a Monte Carlo over directions: the cube of the height)
            var rng = new Random(3); double sum = 0; int m = 4000, cap = 0;
            for (int i = 0; i < m; i++)
            {
                double z = rng.NextDouble() * 2 - 1, ang = rng.NextDouble() * Math.PI * 2, sr = Math.Sqrt(1 - z * z);
                var smp = f.At(sr * Math.Cos(ang), sr * Math.Sin(ang), z);
                double h = smp.Height / 600000; sum += h * h * h; if (smp.OnCap) cap++;
                if (double.IsNaN(smp.Height) || smp.Height <= 0) { Check(false, "the fragment's height is a number above zero everywhere"); break; }
            }
            double share = sum / m;
            Check(share > 0.08 && share < 0.16, $"the fragment is about a tenth of Kerbin ({share:P1})");
            Check(f.At(0.6, 0.48, 0.64).Height == f.At(0.6, 0.48, 0.64).Height, "the fragment is the same every time");
        }
        // Kerbin's other two pieces
        {
            var ksc = new ChunkField(600000, 0.3, -0.2, 0.93);
            var fields = new List<ChunkField>();
            Check(ChunkPiece.NameOf("Duna", 1) == "Duna-01" && ChunkPiece.Kerbin[0].Name == "Kerbin-02" && ChunkPiece.Kerbin[1].Name == "Kerbin-03", "pieces are named (planet)-0(number)");
            foreach (ChunkPiece p in ChunkPiece.Kerbin)
            {
                ChunkField f = p.Field(ksc); fields.Add(f);
                double sum = 0, mx = 0, my = 0, mz = 0, most = 0; int n = 20000; bool ok = true;
                double Hill(double a, double b) => -300 + 900 * Math.Sin(a * 9) * Math.Sin(b * 7);
                var g = new GroundMap(f);
                while (!g.Ready) if (g.Next(out double ga, out double gb)) g.Put(Hill(ga, gb));
                f.Ground = g;
                for (int i = 0; i < n; i++)
                {
                    double z = 1 - 2 * (i + 0.5) / n, q = i * 2.399963, sr = Math.Sqrt(1 - z * z), x = sr * Math.Cos(q), y = sr * Math.Sin(q);
                    var smp2 = f.At(x, y, z); double h = smp2.Height / 600000, h3 = h * h * h;
                    ok &= h > 0.2 && h < 1.2; sum += h3; mx += x * h3 * h * 0.75; my += y * h3 * h * 0.75; mz += z * h3 * h * 0.75;
                    if (smp2.OnCap) { most = Math.Max(most, Math.Abs(f.FromKerbin(x, y, z, smp2.Height, out double ox, out double oy, out double oz) - 600000)); ok &= f.ToMap(ox, oy, oz, out double pa, out double pb) && Math.Sqrt(pa * pa + pb * pb) < f.MapReach; }
                }
                Check(ok, $"{p.Name}'s surface is sound, its face on its map");
                Check(Math.Abs(sum / n - p.Mass) < 0.03, $"{p.Name} is {p.Mass:P0} of Kerbin ({sum / n:P1})");
                Check(Math.Sqrt(mx * mx + my * my + mz * mz) / sum < 0.04, $"{p.Name}'s centre is its centre of mass");
                Check(most < 9000, $"{p.Name}'s face is Kerbin's surface (within {most:0} m)");
                f.FromMap(1.1, -0.6, out double dx, out double dy, out double dz);
                Check(f.ToMap(dx, dy, dz, out double ma, out double mb) && Math.Abs(ma - 1.1) < 1e-9 && Math.Abs(mb + 0.6) < 1e-9 && Math.Abs(dx * dx + dy * dy + dz * dz - 1) < 1e-9, $"{p.Name}: map to direction and back");
                byte[] px = f.Bake(256, 4); int hot = 0; for (int i = 0; i < 65536; i++) if (px[i * 4 + 1] > 128) hot++;
                Check(hot > 300 && hot < 6500, $"{p.Name}'s map has cracks, not too many ({hot / 655.36:0.0}% molten)");
            }
            // the edges of their faces, for the lines Kerbin splits along just before
            {
                var three = new[] { ksc, fields[0], fields[1] };
                var sw = System.Diagnostics.Stopwatch.StartNew();
                float[] e = ChunkField.Edges(three, 1024, 512, 4); sw.Stop();
                int wrong = 0, open_ = 0, all = 0, onTwo = 0; double deepest = 0, whole = 0, gaps = 0;
                for (int j = 4; j < 512; j += 9)
                    for (int i = 3; i < 1024; i += 11)
                    {
                        double lat = ((j + 0.5) / 512 - 0.5) * Math.PI, lon = ((i + 0.5) / 1024 - 0.5) * 2 * Math.PI, x = Math.Cos(lat) * Math.Cos(lon), y = Math.Sin(lat), z = Math.Cos(lat) * Math.Sin(lon);
                        double most = -1; int on = 0;
                        for (int k = 0; k < 3; k++)
                        {
                            var c = new double[3]; three[k].Axes(new double[3], new double[3], c); double sh = three[k].Shift;
                            double px = x * 600000 - c[0] * sh, py = y * 600000 - c[1] * sh, pz = z * 600000 - c[2] * sh, l = Math.Sqrt(px * px + py * py + pz * pz);
                            float m = e[(j * 1024 + i) * 4 + k]; if (m > 0) on++; most = Math.Max(most, m);
                            if (Math.Abs(m) > 0.005 && (m > 0) != three[k].At(px / l, py / l, pz / l).OnCap) wrong++;
                        }
                        all++; if (on > 1) onTwo++; whole += Math.Cos(lat); if (on == 0) { open_++; gaps += Math.Cos(lat); deepest = Math.Max(deepest, -most); }
                    }
                Console.WriteLine($"  (edges: {sw.ElapsedMilliseconds} ms; {gaps / whole:P0} of Kerbin's surface is between the pieces, up to {deepest:0.00} radii from one)");
                Check(wrong == 0 && onTwo < all * 0.02, $"the lines Kerbin splits along are the edges its pieces have ({wrong} wrong, {onTwo} on onTwo)");
                Check(deepest < 0.64 * 0.75, "the gaps are all light by the time it blows");
            }
            // none where another is
            {
                fields.Add(ksc); var rng = new Random(9); int inside = 0, twice = 0;
                for (int i = 0; i < 60000; i++)
                {
                    double x = rng.NextDouble() * 2 - 1, y = rng.NextDouble() * 2 - 1, z = rng.NextDouble() * 2 - 1;
                    if (x * x + y * y + z * z > 1) continue;
                    int of = 0; var c = new double[3]; var u = new double[3];
                    foreach (ChunkField f in fields)
                    {
                        f.Axes(u, new double[3], c);
                        double px = x * 600000 - c[0] * f.Shift, py = y * 600000 - c[1] * f.Shift, pz = z * 600000 - c[2] * f.Shift, l = Math.Sqrt(px * px + py * py + pz * pz);
                        if (f.At(px / l, py / l, pz / l).Height > l) of++;
                    }
                    if (of > 0) inside++; if (of > 1) twice++;
                }
                Check(twice < inside * 0.03, $"the pieces don't overlap ({100.0 * twice / inside:0.0}% of them)");
            }
            foreach (ChunkPiece p in ChunkPiece.Kerbin)
            {
                double Speed(double t) => p.Kick + (ChunkLaunch.Lead(t + 0.01, p.Leaves, p.Kick) - ChunkLaunch.Lead(t, p.Leaves, p.Kick)) / 0.01;
                Check(Math.Abs(Speed(0) - p.Kick) < 5 && Speed(1.5) > 15000 && Speed(1.5) < 18000 && Math.Abs(Speed(3) - p.Leaves) < 1 && Math.Abs(Speed(99) - p.Leaves) < 1 && Math.Abs(Speed(301) - p.Kick) < 1 && Speed(200) < p.Leaves && Speed(200) > p.Kick, $"{p.Name} moves at {p.Leaves:N0} m/s 3 s after it breaks off, and ends at {p.Kick:N0}");
            }
        }
        ChunkPlans();
        // the three flung out: evenly round where Kerbin was
        {
            var ksc = new ChunkField(600000, 0.3, -0.2, 0.93);
            var u = new double[3]; var v = new double[3]; var k = new double[3]; ksc.Axes(u, v, k);
            double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
            double[] Along(double[] a, double x, double[] b, double y) => new[] { a[0] * x + b[0] * y, a[1] * x + b[1] * y, a[2] * x + b[2] * y };
            foreach (double t in new[] { 60.0, 300, 3600 })
            {
                var at = new List<double[]> { Along(k, ksc.Shift + ChunkLaunch.Lead(t, 30000, 3000) + 3000 * t, k, 0) };
                foreach (ChunkPiece p in ChunkPiece.Kerbin)
                {
                    ChunkField f = p.Field(ksc); var c = new double[3]; f.Axes(u, v, c);
                    double[] aside = Along(c, 1, k, -Dot(c, k)); double l = Math.Sqrt(Dot(aside, aside));
                    double[] way = Along(k, Math.Cos(p.Out), aside, Math.Sin(p.Out) / l);
                    at.Add(Along(c, f.Shift, way, ChunkLaunch.Lead(t, p.Leaves, p.Kick) + p.Kick * t));
                }
                double near = 1e18, far = 0, least = 9, most = 0;
                for (int i = 0; i < 3; i++)
                {
                    double d = Math.Sqrt(Dot(at[i], at[i])); near = Math.Min(near, d); far = Math.Max(far, d);
                    double[] o = at[(i + 1) % 3]; double g = Math.Acos(Dot(at[i], o) / d / Math.Sqrt(Dot(o, o))) * 57.29578; least = Math.Min(least == 9 ? 999 : least, g); most = Math.Max(most, g);
                }
                Check(far / near < 1.15 && least > 112 && most < 128, $"after {t:0} s the pieces are evenly round the explosion ({near / 1000:0}-{far / 1000:0} km out, {least:0}-{most:0} degrees apart)");
            }
        }
        // the explosion's speed
        {
            const double mu = 3.5316e12, R = 600000;
            GasGiant();
        Kraken();
        Ribbon();
            Frames();
            Check(Math.Abs(DebrisSpeed.Of(mu, R) - 30880) < 100 && DebrisSpeed.Time(mu, R) > 19 && DebrisSpeed.Time(mu, R) < 20, "Kerbin's debris flies at 31 km/s: its own radius in 19 s");
            Check(DebrisSpeed.Of(6.5138398e10, 200000) < 8000, "the Mun's slower: it's easier to pull apart");
            double last = 0; bool grows = true;
            for (double t = 0; t < 216000; t += 5) { double h = DebrisSpeed.Haze(mu, R, 84159286, t, 216000); grows &= h > last; last = h; }
            Check(grows && DebrisSpeed.Haze(mu, R, 84159286, 0, 216000) == R && Math.Abs(last - 84159286) < 5000, "its haze starts at its surface and only ever spreads, to where its gravity reached");
            Check(Math.Abs(LooseReach.Share(4, 1, 1e7) + LooseReach.Share(1, 4, 1e7) - 9.8e6) < 1 && LooseReach.Share(4, 1, 1e7) > LooseReach.Share(1, 4, 1e7), "gravity of loose bodies never overlaps, and the heavier's reaches further");
        }
        // asteroids left round a destroyed body, and the power it takes as set
        {
            Check(DebrisAsteroids.Count(13000) == 3 && DebrisAsteroids.Count(200000) == 7 && DebrisAsteroids.Count(600000) == 15 && DebrisAsteroids.Count(6e6) == 50 && DebrisAsteroids.Count(1e12) == 50, "a few asteroids for a small moon, 15 for Kerbin, never over 50");
            Check(Superlaser.PowerToDestroy(5.2915158e22, 5e5, 2e8, 2) > 1.95e6 && Superlaser.PowerToDestroy(5.2915158e22, 5e5, 9e5, 1) == 9e5 && Superlaser.PowerToDestroy(1e15, 3e6, 2e8, 1) == 3e6, "the power to destroy a planet, between the least and most set, at the rate set");
            Check(Superlaser.PowerToDestroy(5e22, 5e6, 1e6, 1) == 5e6, "a most under the least: the least");
            Check(Superlaser.PowerToDestroy(4.2332635e24) > 7.5e7 && Superlaser.PowerToDestroy(4.2332635e24) < 8e7, "Jool takes half what it did");
        }
        // the fragment's map: what the shader draws matches the ground it's drawn on
        {
            var f = new ChunkField(600000, 0.3, -0.2, 0.93);
            const int N = 256; byte[] px = f.Bake(N, 4);
            Check(px.Length == N * N * 4, "the fragment's map has 4 bytes a texel");
            int mid = (N / 2 * N + N / 2) * 4;
            Check(px[mid + 1] == 0 && Math.Abs(px[mid + 2] - 128) <= 2 && Math.Abs(px[mid + 3] - 128) <= 2, "at the KSC the map is flat, with no crack");
            int hot = 0; for (int i = 0; i < N * N; i++) if (px[i * 4 + 1] > 128) hot++;
            Check(hot > 200 && hot < N * N / 5, $"the map has cracks, not too many ({100.0 * hot / N / N:0.0}% molten)");
            f.FromMap(0.21, -0.34, out double x, out double y, out double z);
            Check(f.ToMap(x, y, z, out double ma, out double mb) && Math.Abs(ma - 0.21) < 1e-9 && Math.Abs(mb + 0.34) < 1e-9, "map to direction and back");
        }
        // a strike's cracks: evenly all round, whatever the planet
        {
            double worst = 0; float longest = 0, shortest = 99; int most = 0;
            for (int seed = 0; seed < 300; seed++)
            {
                var lines = new List<List<double[]>>(); var froms = new List<List<float>>();
                CrackLines.Lay(seed, (r, q) => new double[] { r, q }, lines, froms);
                most = Math.Max(most, lines.Count);
                var ends = new List<double>();
                for (int i = 0; i < lines.Count; i++)
                    if (froms[i][0] == 0)
                    {
                        double[] e = lines[i][lines[i].Count - 1]; longest = Math.Max(longest, (float)e[0]); shortest = Math.Min(shortest, (float)e[0]);
                        ends.Add((e[1] % (2 * Math.PI) + 2 * Math.PI) % (2 * Math.PI));
                    }
                ends.Sort();
                Check(ends.Count == CrackLines.Main || seed > 0, "a strike has 12 main cracks");
                for (int i = 0; i < ends.Count; i++) worst = Math.Max(worst, i > 0 ? ends[i] - ends[i - 1] : ends[0] + 2 * Math.PI - ends[ends.Count - 1]);
            }
            Check(worst * 180 / Math.PI < 60, $"no wide gap between a strike's main cracks (worst {worst * 180 / Math.PI:0} degrees over 300 strikes)");
            Check(shortest > 1.2 && longest < 2.2, $"its main cracks reach {shortest * 57.3:0}-{longest * 57.3:0} degrees round, most {most} lines with forks");
        }
        // random guide coils near the line, far from the origin (as in flight): every trace finishes
        {
            var rng = new Random(7);
            bool hung = false; int hungAt = -1;
            for (int run = 0; run < 3000 && !hung; run++)
            {
                double ox = rng.NextDouble() * 2e5 - 1e5, oy = rng.NextDouble() * 2e5 - 1e5, oz = rng.NextDouble() * 2e5 - 1e5;
                BeamPart Q(int id, BeamPartKind k, double x, double y, double z, V3 ax, double len, double rad) => P(id, k, x + ox, y + oy, z + oz, ax, len, rad);
                var g0 = Q(0, BeamPartKind.Generator, 0, 0, 0, up, 2, 1); g0.BasePower = 20000;
                var ps = new List<BeamPart> { g0, Q(1, BeamPartKind.FocusCoil, 0, 1.5, 0, up, 1, 0.8), Q(2, BeamPartKind.FocusCoil, 0, 2.5, 0, up, 1, 0.8) };
                double y = 3;
                for (int i = 0; i < 6; i++)
                {
                    y += 1 + rng.NextDouble() * 6;
                    V3 ax = new V3(rng.NextDouble() * 0.4 - 0.2, 1, rng.NextDouble() * 0.4 - 0.2).Normalized;
                    ps.Add(Q(10 + i, BeamPartKind.GuideCoil, (rng.NextDouble() - 0.5) * 0.6 * (y / 6), y, (rng.NextDouble() - 0.5) * 0.6 * (y / 6), ax, 0.5, 1));
                }
                var job = System.Threading.Tasks.Task.Run(() => Superlaser.Trace(g0, ps, tu));
                if (!job.Wait(2000)) { hung = true; hungAt = run; }
            }
            Check(!hung, "random guide coils far from the origin: every trace finishes (hung on run " + hungAt + ")");
        }
        // more than 8 m of open air between parts: a cone from where it left the last part
        {
            V3 u = new V3(0, 1, 0);
            var gap = new List<BeamPart> { gen, parts[1], parts[2], P(73, BeamPartKind.Shaft, 0, 14, 0, u, 4, 0.8) };
            tr = Superlaser.Trace(gen, gap, tu);
            Check(tr.End == BeamEnd.Cone && tr.Unguided && Near(tr.ExitPoint.Y, 3) && Near(tr.Power, 70000), "9 m of open air before the shaft: a cone at the last coil, at its focused power (" + tr.End + " " + tr.ExitPoint + ")");
            var bridged = new List<BeamPart>(gap) { P(74, BeamPartKind.GuideCoil, 0, 7.5, 0, u, 0.5, 1) };
            tr = Superlaser.Trace(gen, bridged, tu);
            Check(tr.End != BeamEnd.Cone && tr.Through.Contains(73), "a guide coil in the gap carries it across (" + tr.End + ")");
        }
        // a power modulator before the chamber holds what the crystal puts out to its setting; the rest is heat
        {
            V3 u = new V3(0, 1, 0);
            var mod = P(80, BeamPartKind.Modulator, 0, 4, 0, u, 2, 1.875); mod.CapPower = 100000;
            var ch = P(3, BeamPartKind.Chamber, 0, 6, 0, u, 2, 1); ch.CrystalMultiplier = 4; ch.CrystalMaxPower = 120000;
            var m = new List<BeamPart> { gen, parts[1], parts[2], mod, ch };
            tr = Superlaser.Trace(gen, m, tu);
            Check(Near(tr.Power, 100000) && Near(tr.Throttled[80], 180000) && tr.CrystalOver.Count == 0, "set to 100,000: the crystal puts out 100,000, not 280,000 (180,000 held back), and isn't overloaded");
            mod.CapPower = 400000;
            tr = Superlaser.Trace(gen, m, tu);
            Check(Near(tr.Power, 280000) && !tr.Throttled.ContainsKey(80) && tr.CrystalOver.ContainsKey(3), "set above what it makes: no effect");
        }

        var bare = parts.FindAll(p => p.Kind != BeamPartKind.ContainmentCoil);
        tr = Superlaser.Trace(gen, bare, tu);
        Check(tr.Containment(5, tu) == 0 && tr.End == BeamEnd.TargetingArray, "a shaft with no containment coils (it will overheat)");
        var two = parts.FindAll(p => p.Kind != BeamPartKind.ContainmentCoil || p.Id < 8);
        Check(Superlaser.Trace(gen, two, tu).Containment(5, tu) == 0.5, "two coils of four: half contained");

        var noArray = parts.FindAll(p => p.Kind != BeamPartKind.TargetingArray);
        tr = Superlaser.Trace(gen, noArray, tu);
        Check(tr.End == BeamEnd.Open && !tr.Aimable && V3.AngleDeg(tr.ExitDir, bent) < 0.01, "no targeting array: straight out of the shaft, not aimable");

        var backwards = parts.ConvertAll(p => p); backwards[backwards.Count - 1] = P(20, BeamPartKind.TargetingArray, arr.X, arr.Y, arr.Z, -bent, 1, 1);
        Check(Superlaser.Trace(gen, backwards, tu).End == BeamEnd.Struck, "a targeting array facing the wrong way: struck");

        var trib = parts.ConvertAll(p => p); trib[trib.Count - 1] = P(20, BeamPartKind.TributaryArray, arr.X, arr.Y, arr.Z, bent, 1, 1);
        Check(Superlaser.Trace(gen, trib, tu).End == BeamEnd.TributaryArray, "a tributary targeting array in place of it");

        var blocked = new List<BeamPart>(parts) { P(30, BeamPartKind.Generator, 0, 3.6, 0, up, 0.3, 1) };
        Check(Superlaser.Trace(gen, blocked, tu).End == BeamEnd.Struck, "another generator in the way: struck");
        Check(Near(Superlaser.FocusFactor(200, tu), Superlaser.FocusFactor(4, tu), 1e-9) && Near(Superlaser.FocusFactor(1, tu), 3) && Near(Superlaser.FocusFactor(4, tu), 4.28625, 1e-6), "focusing coils: x3 with one, x4.29 with four, and no more after that");
        tr = Superlaser.Trace(gen, parts, tu);
        int ci = tr.Through.IndexOf(3), gi = tr.Through.IndexOf(4);
        Check(Near(tr.ThroughAt[ci], 3.5) && Near(tr.ThroughAt[gi], 6) && Near(tr.EndAt, 6 + 6), "how far along the beam each part is: chamber 3.5 m, guide coil 6 m, out through the array at 12 m (" + tr.EndAt + ")");
        tr = Superlaser.Trace(gen, lone, tu);
        Check(Near(tr.EndAt, 4.5) && Near(tr.ExitPoint.Y, 5.5), "straight out: it leaves the ship past the last part (" + tr.ExitPoint + ")");
    }

    static void Frames()
    {
        var t = new FrameTally();
        Check(t.Report().StartsWith("0 frames") && t.Stutters == 0, "no frames, no stutters");
        for (int i = 0; i < 100; i++) t.Add(i * 0.05, i % 10 == 9 ? 150 : 50, 1);
        Check(t.Median == 50 && t.Stutters == 10, "every tenth frame three times as long: ten stutters");
        t.Add(5.5, 400, 300);
        Check(t.Report().Contains("11 over 100 ms") && t.Report().Contains("400 ms at 5.5 s (FFW 300)"), "the worst is reported, with when and how much was ours");
        var slow = new FrameTally(); for (int i = 0; i < 50; i++) slow.Add(i, 90, 0); slow.Add(50, 120, 0);
        Check(slow.Stutters == 0, "a slow game isn't a stuttering one");
        var many = new FrameTally(); for (int i = 0; i < 100; i++) many.Add(i, i < 40 ? 200 + i : 20, 0);
        string r = many.Report();
        Check(r.Split('(').Length - 1 == 16 && r.IndexOf("225 ms") < r.IndexOf("239 ms") && !r.Contains("224 ms"), "only the fifteen worst, in the order they came");
    }

    // the pieces every other stock planet and moon breaks into
    static void ChunkPlans()
    {
        // (radius, gravity, how far from what it goes round, that one's gravity, radius with air, and reach)
        const double sun = 1.1723328e18, kerbin = 3.5316e12, eve = 8.1717302e12, duna = 3.0136321e11, jool = 2.8252800e14;
        var stock = new Dictionary<string, double[]>
        {
            ["Moho"] = new[] { 250000, 1.6860938e11, 5.263e9, sun, 2.616e8, 0 }, ["Eve"] = new[] { 700000, eve, 9.832e9, sun, 2.616e8, 0 }, ["Gilly"] = new[] { 13000, 8289449.8, 3.15e7, eve, 790000, 8.5109e7 },
            ["Mun"] = new[] { 200000, 6.5138398e10, 1.2e7, kerbin, 670000, 8.4159e7 }, ["Minmus"] = new[] { 60000, 1.7658e9, 4.7e7, kerbin, 670000, 8.4159e7 },
            ["Duna"] = new[] { 320000, duna, 2.0726e10, sun, 2.616e8, 0 }, ["Ike"] = new[] { 130000, 1.8568369e10, 3.2e6, duna, 370000, 4.7922e7 }, ["Dres"] = new[] { 138000, 2.1484489e10, 4.0839e10, sun, 2.616e8, 0 },
            ["Laythe"] = new[] { 500000, 1.962e12, 2.7184e7, jool, 6200000, 2.456e9 }, ["Vall"] = new[] { 300000, 2.0748150e11, 4.3152e7, jool, 6200000, 2.456e9 }, ["Tylo"] = new[] { 600000, 2.82528e12, 6.85e7, jool, 6200000, 2.456e9 },
            ["Bop"] = new[] { 65000, 2.4868349e9, 1.285e8, jool, 6200000, 2.456e9 }, ["Pol"] = new[] { 44000, 7.2170208e8, 1.7989e8, jool, 6200000, 2.456e9 }, ["Eeloo"] = new[] { 210000, 7.4410815e10, 9.0119e10, sun, 2.616e8, 0 },
        };
        // Outer Planets Mod's (radius, surface gravity in g, how far from what, that one's gravity, radius with air and orbit; 0: the Sun)
        double Mu(double r, double g) => g * 9.80665 * r * r;
        void Opm(string name, double r, double g, double a, double round = 0, double air = 0, double far = 0) =>
            stock[name] = new[] { r, Mu(r, g), a, round > 0 ? round : sun, round > 0 ? air : 2.616e8, round > 0 ? far * Math.Pow(round / sun, 0.4) : 0 };
        double sarnus = Mu(5.3e6, 0.298), urlum = Mu(2.177e6, 0.257), neidon = Mu(2.145e6, 0.314), wal = Mu(370000, 0.37), plock = Mu(189000, 0.148);
        Opm("Plock", 189000, 0.148, 5.35833706e11); Opm("Karen", 85050, 0.066, 2457800, plock, 189000, 5.358e11);
        Opm("Hale", 6000, 0.0023, 10488231, sarnus, 5.88e6, 1.258e11); Opm("Ovok", 26000, 0.002, 12169413, sarnus, 5.88e6, 1.258e11);
        Opm("Slate", 540000, 0.692, 42592946, sarnus, 5.88e6, 1.258e11); Opm("Tekto", 280000, 0.2503, 97355304, sarnus, 5.88e6, 1.258e11);
        Opm("Polta", 220000, 0.19, 11727895, urlum, 2.5e6, 2.543e11); Opm("Priax", 74000, 0.063, 11727895, urlum, 2.5e6, 2.543e11);
        Opm("Wal", 370000, 0.37, 67553668, urlum, 2.5e6, 2.543e11); Opm("Tal", 22000, 0.045, 3109163, wal, 370000, 0);
        stock["Tal"][5] = 67553668 * Math.Pow(wal / urlum, 0.4);
        Opm("Thatmo", 286000, 0.232, 32300895, neidon, 2.41e6, 4.094e11); Opm("Nissee", 30000, 0.045, 487743514, neidon, 2.41e6, 4.094e11);
        // Minor Planets Expansion's
        double soden = Mu(61000, 0.1), havous = Mu(116666, 0.143), mracksis = Mu(71500, 0.121), ervo = Mu(192000, 0.162);
        Opm("Vant", 69000, 0.049, 3.5331876e10); Opm("Zore", 34500, 0.049, 4.36921e10); Opm("Edas", 2000, 0.0259, 2.180987e10); Opm("Soden", 61000, 0.1, 1.2096332e12);
        Opm("Lon", 5000, 0.002, 1462950, soden, 61000, 1.2096e12); Opm("Havous", 116666, 0.143, 1.08782986529e11); Opm("Kal", 3000, 0.00085, 406750, havous, 189000 / 1.3, 1.0878e11);
        Opm("KiKi", 5320, 0.0016, 3526750, havous, 189000 / 1.3, 1.0878e11); Opm("Mracksis", 71500, 0.121, 1.14179294679e11); Opm("Flake", 2000, 0.0003, 659162, mracksis, 71500, 1.1418e11);
        Opm("Ervo", 192000, 0.162, 1.70252514114e11); Opm("Archae", 55000, 0.06, 1486000, ervo, 236000, 1.7025e11); Opm("LintMikey", 550, 0.00015, 5.1806e10);
        Opm("Geito", 1000, 0.0003, 1.533964e11); Opm("Crokslev", 32500, 0.025, 6.877356032e10);
        Check(ChunkPlan.All.Length == 41 && Array.FindAll(ChunkPlan.All, p => p.Stock).Length == 14 && ChunkPlan.Of("Sarnus") == null && ChunkPlan.Of("Kerbin") == null && ChunkPlan.Of("Jool") == null, "every stock planet and moon, Outer Planets Mod's and Minor Planets Expansion's has a plan, but Kerbin and the gas giants");
        Check(string.Join(" ", ChunkPlan.Of("Eve").Shares) == "0.3 0.2 0.2 0.15" && string.Join(" ", ChunkPlan.Of("Tylo").Shares) == "0.4 0.2 0.1" && string.Join(" ", ChunkPlan.Of("Mun").Shares) == "0.5 0.3", "large ones break into four, medium into three, small into two");
        Check(ChunkPiece.PlanetOf("Mun-01") == "Mun" && ChunkPiece.PlanetOf("Kerbin") == "Kerbin", "a piece's planet by its name");
        var said = new List<KeyValuePair<bool, string>>();
        System.Threading.Tasks.Parallel.ForEach(ChunkPlan.All, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount / 2) }, plan =>
        {
            void Say(bool ok, string what) { lock (said) said.Add(new KeyValuePair<bool, string>(ok, plan.Planet + ": " + what)); }
            double[] at = stock[plan.Planet]; double own = at[0], R = ChunkPlan.Size(plan.Planet, own); bool lump = plan.Girth > 1;
            Say((own > 650000 ? 4 : own >= 300000 ? 3 : 2) == plan.Shares.Length, "its number of pieces is by its size");
            ChunkField[] fields = plan.Fields(own); double[][] ways = plan.Ways();
            double least = 999, most = 0;
            for (int i = 0; i < ways.Length; i++) for (int j = 0; j < i; j++) { double g = Math.Acos(Math.Max(-1, Math.Min(1, ways[i][0] * ways[j][0] + ways[i][1] * ways[j][1] + ways[i][2] * ways[j][2]))) * 57.29578; least = Math.Min(least, g); most = Math.Max(most, g); }
            Say(most - least < 0.01, "its pieces are flung out evenly spaced");
            for (int k = 0; k < fields.Length; k++)
            {
                ChunkField f = fields[k]; const int n = 6000; double sum = 0, mx = 0, my = 0, mz = 0; bool ok = true; int face = 0;
                // (hills as high for it as a small moon's)
                var g = new GroundMap(f);
                while (!g.Ready) if (g.Next(out double ga, out double gb)) g.Put(R * 0.008 * Math.Sin(ga * 5) * Math.Sin(gb * 4));
                f.Ground = g;
                for (int i = 0; i < n; i++)
                {
                    double z = 1 - 2 * (i + 0.5) / n, q = i * 2.399963, sr = Math.Sqrt(1 - z * z), x = sr * Math.Cos(q), y = sr * Math.Sin(q);
                    ChunkField.Sample p = f.At(x, y, z); double h = p.Height / R, h3 = h * h * h;
                    ok &= h > 0.15 && h < 1.25; sum += h3; mx += x * h3 * h * 0.75; my += y * h3 * h * 0.75; mz += z * h3 * h * 0.75;
                    if (!p.OnCap) continue;
                    face++; double from = f.FromKerbin(x, y, z, p.Height, out double ox, out double oy, out double oz);
                    ok &= Math.Abs(from / R - 1) < 0.03 && f.ToMap(ox, oy, oz, out double a, out double b) && Math.Sqrt(a * a + b * b) < f.MapReach;
                }
                Say(ok && face > n / 20 && face < n * 0.8, $"0{k + 1}'s surface is sound: its old ground on one face, broken sides round the rest");
                Say(Math.Abs(sum / n - plan.Shares[k]) < 0.025, $"0{k + 1} is {plan.Shares[k]:P0} of it ({sum / n:P1})");
                Say(Math.Sqrt(mx * mx + my * my + mz * mz) / sum < 0.04, $"0{k + 1}'s centre is its centre of mass");
            }
            // none where another is
            {
                var rng = new Random(9); int inside = 0, twice = 0; var c = new double[3]; var u = new double[3];
                for (int i = 0; i < 15000; i++)
                {
                    double x = rng.NextDouble() * 2 - 1, y = rng.NextDouble() * 2 - 1, z = rng.NextDouble() * 2 - 1;
                    if (x * x + y * y + z * z > 1) continue;
                    int of = 0;
                    foreach (ChunkField f in fields)
                    {
                        f.Axes(u, u, c);
                        double px = x * R - c[0] * f.Shift, py = y * R - c[1] * f.Shift, pz = z * R - c[2] * f.Shift, l = Math.Sqrt(px * px + py * py + pz * pz);
                        if (f.At(px / l, py / l, pz / l).Height > l) of++;
                    }
                    if (of > 0) inside++; if (of > 1) twice++;
                }
                Say(twice < inside * 0.01, $"its pieces don't overlap ({100.0 * twice / inside:0.00}%)");
            }
            // a lump's own hills, as high as they are: its face is right on them
            if (lump)
                for (int k = 0; k < fields.Length; k++)
                {
                    ChunkField f = fields[k]; double tall = (plan.Tall / plan.Girth - 1) * R * 0.95; GroundMap flat = f.Ground, g = new GroundMap(f);
                    double Hill(double x, double y, double z) => Math.Max(-0.61 * R, tall * Math.Sin(2 * x + 0.5) * Math.Cos(2 * z) * (1 - 0.3 * y));      // (no deeper than Lint-Mikey's, the deepest)
                    while (!g.Ready) if (g.Next(out double ga, out double gb)) { f.FromMap(ga, gb, out double x, out double y, out double z); g.Put(Hill(x, y, z)); }
                    f.Ground = g; double off = 0; int on = 0, wrong = 0, open = 0; bool sound = true;
                    for (int i = 0; i < 3000; i++)
                    {
                        double z = 1 - 2 * (i + 0.5) / 3000, q = i * 2.399963, sr = Math.Sqrt(1 - z * z), x = sr * Math.Cos(q), y = sr * Math.Sin(q);
                        ChunkField.Sample p = f.At(x, y, z); sound &= p.Height >= 0.1 * R && p.Height < 2.5 * R;
                        if (!p.OnCap || p.Height < 0.11 * R) continue;
                        double e = Math.Abs(f.FromKerbin(x, y, z, p.Height, out double ox, out double oy, out double oz) - R - Hill(ox, oy, oz)) / R;
                        // (its middle's in the open air, in a waist: nothing there to follow, that way)
                        f.FromKerbin(x, y, z, 1, out double mx, out double my, out double mz);
                        if (f.Shift > R + Hill(mx, my, mz)) { open++; if (e >= 0.05) continue; }
                        on++; if (e >= 0.05) wrong++; off = Math.Max(off, e);
                    }
                    f.Ground = flat;
                    Say(sound && on > 300 && off < 0.05, $"0{k + 1}'s face follows its hills, up to {plan.Tall - 1:0.0} of its radius high (within {off:P1}{(open > 0 ? "; its middle's out in the open" : "")})");
                }
            // flung: round whatever it went round, on orbits of their own
            {
                bool moon = at[5] > 0; double v = Math.Sqrt(at[3] / at[2]), low = 1e18, high = 0; bool fits = true; var sizes = new List<double>();
                double near = Math.Min(at[4] * 1.3 + R, at[2] * 0.7), far = moon ? at[5] * 0.8 : at[2] * 12;
                for (int turn = 0; turn < 12; turn++)
                    foreach (double[] w in ways)
                    {
                        ChunkOrbits.Speeds(at[1], R, v, moon, out double leaves, out double kick);
                        double sn = Math.Sin(turn * 0.5236), cs = Math.Cos(turn * 0.5236);
                        var way = new V3(w[0] * cs - w[2] * sn, w[0] * sn + w[2] * cs, w[1]); var pos = new V3(at[2], 0, 0); var vel = new V3(0, v, 0);
                        fits &= ChunkOrbits.Fit(pos, vel, way, at[3], near, far, ref leaves, ref kick) && leaves > kick && kick > 0;
                        ChunkOrbits.Ends(pos + way * ChunkLaunch.Lead(1e9, leaves, kick), vel + way * kick, at[3], out double a, out double b);
                        low = Math.Min(low, a); high = Math.Max(high, b); fits &= a >= near && b > 0 && b <= far;
                        double lead = ChunkLaunch.Lead(1e9, leaves, kick); fits &= lead > R * 1.5; 
                    }
                Say(fits, $"flung whichever way, its pieces {(moon ? "stay round its planet" : "stay round the Sun")} ({low / 1000:N0} to {high / 1000:N0} km), well clear of each other");
            }
        });
        said.Sort((x, y) => string.CompareOrdinal(x.Value, y.Value));
        foreach (var kv in said) Check(kv.Key, kv.Value);
        // ground read in a hurry
        {
            ChunkField f = ChunkPlan.Of("Gilly").Fields(13000)[0]; double Hill(double a, double b) => 500 * Math.Sin(a * 3) + 200 * b;
            var whole = new GroundMap(f); while (!whole.Ready) if (whole.Next(out double a, out double b)) whole.Put(Hill(a, b));
            var part = new GroundMap(f); for (int i = 0; i < part.Count / 3; i++) if (part.Next(out double a, out double b)) part.Put(Hill(a, b));
            int asked = 0; part.Hurry((a, b) => { asked++; return Hill(a, b); }, 4);
            double worst = 0; for (int i = 0; i < 400; i++) { double a = Math.Cos(i) * f.Rim * 0.95 * Math.Sqrt(i / 400.0), b = Math.Sin(i) * f.Rim * 0.95 * Math.Sqrt(i / 400.0); worst = Math.Max(worst, Math.Abs(part.Height(a, b) - whole.Height(a, b))); }
            Check(part.Ready && asked < whole.Count / 12 && worst < 3, $"ground read in a hurry is near enough the same (within {worst:0.0} m, {asked} points asked of {whole.Count})");
        }
    }

    static void GasGiant()
    {
        const double mu = 2.82528004209995e14, R = 6e6;
        // the strike
        bool wider = true, deeper = true, spreads = true; double h = 0, d = 0, g = -1;
        for (double k = 0; k <= 1.0001; k += 0.01) { wider &= GasBurst.Hole(k) > h; deeper &= GasBurst.Depth(k) >= d; spreads &= GasBurst.Glow(k) >= g; h = GasBurst.Hole(k); d = GasBurst.Depth(k); g = GasBurst.Glow(k); }
        Check(wider && deeper && spreads, "Jool's hole only ever gets wider and deeper, and its glow only spreads");
        Check(GasBurst.Hole(0) < 0.02 && h < 0.45 && d <= 0.5, "from a pinprick to a hole 5,000 km across, half way down");
        Check(GasBurst.Glow(0.05) == 0 && GasBurst.Glow(0.9) > Math.PI, "the glow starts a second in, and is all round before it bursts");
        Check(GasBurst.Swell(0.7) == 0 && Math.Abs(GasBurst.Swell(1) - 0.10) < 1e-9 && GasBurst.Flare(1) == 1 && GasBurst.Flare(0.7) == 0, "it swells by a tenth, and blazes, only in the last two seconds");
        GasBurst.Wave(0, 0.1, out double at, out double push, out _); Check(at == 0 && push == 0, "no ring at first");
        GasBurst.Wave(0, 3, out at, out push, out double width); Check(at > 1 && push > 0.02 && width > 0.1, "then one running outwards");
        GasBurst.Wave(0, 10, out at, out push, out _); Check(push == 0, "gone once it's right round");
        Check(GasBurst.WaveStart(GasBurst.Waves - 1) < 7, "all of them are off before it swells");
        // the burst
        bool grows = true; double last = 0;
        for (double t = 0; t < GasBurst.NebulaSeconds; t += 200 + t * 0.05) { double c = GasBurst.CloudRadius(R, t); grows &= c > last; last = c; }
        Check(grows && GasBurst.CloudRadius(R, 0) > GasBurst.Swollen * R && GasBurst.CloudRadius(R, 0) < 1.25 * R && Math.Abs(GasBurst.Least(0) * GasBurst.CloudRadius(R, 0) / R - 1.012 * 1.1) < 1e-9 && GasBurst.CloudRadius(R, 22) / R > 2, "its gas starts at its swollen clouds, goes its radius in 20 s or so, and only spreads");
        Check(last < 41 * R && last > 38 * R, "its nebula ends up 40 times its radius");
        Check(GasBurst.Nebula(GasBurst.NebulaSeconds / 2) == 1 && GasBurst.Nebula(GasBurst.NebulaSeconds) == 0, "it's there in full for half a year, and gone after one");
        Check(GasBurst.Burst(60) == 1 && GasBurst.Burst(3600) == 0, "streamers at first, a nebula within the hour");
        Check(GasBurst.Flash(1) < 0.12, "its flash is over in a second");
        // the core
        double pull = GasBurst.CorePull(mu, R);
        Check(pull > 35 && pull < 45, "4 g at the core's surface (" + pull / 9.80665 + ")");
        foreach (double a in new[] { 27184000.0, 43152000, 68500000, 128500000, 179890000 })
            Check(Math.Sqrt(mu / a) > Math.Sqrt(2 * mu * GasBurst.CoreMass / a), "a moon " + a / 1000 + " km out goes too fast for the core to hold");
        // the noise
        byte[] n = GasNoise.Make(32); var lo = new int[4]; var hi = new int[4]; var sum = new double[4]; for (int c = 0; c < 4; c++) lo[c] = 255;
        for (int i = 0; i < n.Length; i++) { int c = i & 3; lo[c] = Math.Min(lo[c], n[i]); hi[c] = Math.Max(hi[c], n[i]); sum[c] += n[i]; }
        for (int c = 0; c < 4; c++) { double mean = sum[c] / (n.Length / 4); Check(lo[c] < 50 && hi[c] > 200 && mean > 75 && mean < 160, "noise " + c + " uses its range (" + lo[c] + "-" + hi[c] + ", mean " + mean + ")"); }
        double seam = 0, step = 0;
        for (int y = 0; y < 32; y++) for (int z = 0; z < 32; z++) { int q = (z * 32 + y) * 32; seam += Math.Abs(n[q * 4] - n[(q + 31) * 4]); step += Math.Abs(n[(q + 15) * 4] - n[(q + 16) * 4]); }
        Check(seam < step * 1.6, "and tiles: no seam (" + seam / step + ")");
    }

    static void Ribbon()
    {
        var at = new V3[BeamRibbon.Most * 2]; double least = 10 * 0.0005;
        // a beam from beside the ship out to Jool, seen from 300 m off, then from a hair to one side
        foreach (double len in new[] { 900.0, 6e10 })
        {
            V3 a = new V3(40, -300, -500), d = new V3(0.3, 0.1, 0.95).Normalized; int n = BeamRibbon.Corners(a, a + d * len, 20, least, 1, 1e12, at); bool good = n > 4 && n <= BeamRibbon.Most, lined = true; double last = -1;
            for (int i = 0; i < n; i++)
            {
                V3 mid = (at[i * 2] + at[i * 2 + 1]) * 0.5, w = at[i * 2 + 1] - at[i * 2]; double t = V3.Dot(mid - a, d), wide = Math.Max(20, least * mid.Length);
                good &= t >= last && Math.Abs(w.Length - wide) < 1e-6 * wide && Math.Abs(V3.Dot(w, d)) < 1e-6 * wide; lined &= (mid - a - d * t).Length < 1e-6 * Math.Max(1, t); last = t;
            }
            Check(good && lined && Math.Abs(last - len) < 1e-6 * len, "a beam's ribbon is straight, as wide as it should be, to its end (" + n + " places)");
        }
        // thinning away: everywhere alike, the far end too
        V3 s = new V3(5, -80, 10), e = new V3(5, 3e9, 10); int full = BeamRibbon.Corners(s, e, 20, least, 1, 1e12, at); double nearW = (at[1] - at[0]).Length, farW = (at[full * 2 - 1] - at[full * 2 - 2]).Length;
        int part = BeamRibbon.Corners(s, e, 20, least, 0.1, 1e12, at); Check(Math.Abs((at[1] - at[0]).Length / nearW - 0.1) < 1e-9 && Math.Abs((at[part * 2 - 1] - at[part * 2 - 2]).Length / farW - 0.1) < 1e-9, "it thins away as much at its far end as near by");
        Check(BeamRibbon.Corners(s, e, 20, least, 0, 1e12, at) == 0, "till there's none of it");
        // a camera moved a little moves it a little (it doesn't shake)
        double worst = 0; V3 was = default; for (int i = 0; i < 400; i++) { V3 eye = new V3(i * 0.05, i * 0.02, 0); BeamRibbon.Corners(s - eye, e - eye, 20, least, 1, 1e12, at); V3 side = (at[1] - at[0]).Normalized; if (i > 0) worst = Math.Max(worst, (side - was).Length); was = side; }
        Check(worst < 0.02, "it turns smoothly as the camera moves (" + worst.ToString("0.0000") + ")");
    }
    static void Kraken()
    {
        string file = null; for (string d = Directory.GetCurrentDirectory(); d != null && file == null; d = Path.GetDirectoryName(d)) if (File.Exists(Path.Combine(d, "assets", "Kraken", "kraken.bin"))) file = Path.Combine(d, "assets", "Kraken", "kraken.bin");
        Check(file != null, "the Kraken's model is there"); if (file == null) return;
        KrakenModel m = KrakenModel.Read(File.ReadAllBytes(file));
        Check(m.Limbs.Length == 74 && Array.FindAll(m.Limbs, l => l.Kind == KrakenModel.Arm).Length == 8 && Array.FindAll(m.Limbs, l => l.Kind == KrakenModel.Tentacle).Length == 2, "eight arms, two long tentacles, 64 tendrils");
        int corners = 0; bool within = true, sound = true; foreach (int[] q in m.Parts) { corners += q.Length; foreach (int i in q) within &= i >= 0 && i < m.Corners; } foreach (float f in m.Data) sound &= !float.IsNaN(f) && !float.IsInfinity(f);
        Check(within && sound && corners / 3 < 260000 && corners / 3 > 100000, "a sound mesh of " + corners / 3 + " triangles");
        bool threw = false; try { KrakenModel.Read(new byte[64]); } catch (InvalidDataException) { threw = true; } Check(threw, "another file isn't taken for it");
        // as in the clip the user approved (models/Kraken/swim.py)
        var k = new KrakenSwim(m, KrakenShow.ClipWay, -6, 0);
        var at = new[] { (0, 27), (5, 20), (8, 27), (9, 14), (30, 27), (60, 10) };
        void Same(string when, double along, double breath, params double[] want)
        {
            KrakenSwim.Shape h = k.Now(); double worst = 0;
            for (int i = 0; i < at.Length; i++) for (int c = 0; c < 3; c++) worst = Math.Max(worst, Math.Abs(h.Points[(at[i].Item1 * m.Nodes + at[i].Item2) * 3 + c] - want[i * 3 + c]));
            Check(worst < 2e-5 && Near(k.Along, along, 1e-6) && Near(h.Breath, breath, 1e-5), "it swims as in the clip, " + when + " (out by " + worst.ToString("0.0e0") + ")");
        }
        k.Step(); Same("at first", 0.0136019, 0.093762, 0.356909, 0.246428, -0.349644, -0.175444, -0.314395, -0.258120, -0.093694, -0.023218, -0.931812, 0.084635, -0.243484, -0.516745, -0.067520, 0.088709, -0.406196, 0.039206, -0.193528, -0.550376);
        for (int i = 0; i < 40; i++) k.Step();
        Same("a stroke later", 1.1095002, -0.051413, -0.008084, 0.213040, -0.519427, -0.101404, -0.076509, -0.431212, -0.093579, 0.002360, -1.037536, -0.008428, -0.053464, -0.565538, -0.106805, 0.054206, -0.429554, -0.049116, 0.016065, -0.575948);
        for (int i = 0; i < 199; i++) k.Step();
        Same("after 8 seconds", 5.5546772, 0.060350, 0.125205, 0.120942, -0.522851, -0.090949, -0.210770, -0.360827, -0.132985, -0.121647, -1.013030, 0.094254, -0.132533, -0.549571, -0.112076, 0.052065, -0.427246, -0.007455, -0.097313, -0.573911);
        // round the core
        double least = 9, most = 0, fastest = 0; V3 was = KrakenShow.Way(6);
        for (double s = 6; s < 400; s += 0.05) { V3 w = KrakenShow.Way(s); double r = w.Length; least = Math.Min(least, r); most = Math.Max(most, r); fastest = Math.Max(fastest, (w - was).Length / 0.05); was = w; }
        Check(least > 1.1 && most < 1.9 && fastest < 1.7, "its loops keep clear of the core and never jump (" + least.ToString("0.00") + "-" + most.ToString("0.00") + ")");
        double turns = KrakenSwim.Drift * 40 / 1.42 / (2 * Math.PI); Check(turns > 2.2 && turns < 3.5, "about three loops in 40 s (" + turns.ToString("0.0") + ")");
        Check(KrakenShow.Way(-2).Length > 0.3, "it starts close round the core, not in it");
        // from the burst: no jump anywhere, and picked up later on it's in the same place
        KrakenSwim g = KrakenShow.Start(m, 0); KrakenSwim.Shape a0 = null; double jump = 0, leap = 0, outMost = 0;
        var watch = System.Diagnostics.Stopwatch.StartNew(); int steps = 0;
        while (g.Time < KrakenShow.Own(20))
        {
            g.Step(); steps++; KrakenSwim.Shape b = g.Now();
            if (a0 != null) { leap = Math.Max(leap, (b.At - a0.At).Length); for (int i = 0; i < b.Points.Length; i++) jump = Math.Max(jump, Math.Abs(b.Points[i] - a0.Points[i])); }
            a0 = b;
            if (g.Time < KrakenShow.Own(4)) for (int i = 0; i < b.Points.Length; i += 3) outMost = Math.Max(outMost, (b.At + b.X * b.Points[i] + b.Y * b.Points[i + 1] + b.Z * b.Points[i + 2]).Length);
        }
        Check(outMost < 1.033 && outMost > 0.6, "at first none of it reaches past where Jool's air ended (" + outMost.ToString("0.00") + " radii)");
        Check(leap < 0.09 && jump < 0.12, "from the burst on it never jumps (" + leap.ToString("0.000") + ", " + jump.ToString("0.000") + ")");
        Check(Math.Abs(g.Opened(KrakenShow.Own(1)) + 1) < 1e-9 && g.Opened(KrakenShow.Own(4.15)) > 0.7, "folded up at first; it opens out just before its first stroke");
        Console.WriteLine($"  (a step takes {watch.Elapsed.TotalMilliseconds / steps:0.00} ms)");
        KrakenSwim late = KrakenShow.Start(m, 20); Check((late.Now().At - g.Now().At).Length < 0.25, "loading a game a while after puts it about where it would be (" + (late.Now().At - g.Now().At).Length.ToString("0.00") + ")");
        // how it leaves, whichever way Kerbol lies
        double about = 0, away = 0, nearestJump = 99;
        double sharpest = 0, nearest = 9, off = 0; var rr = new Random(5);
        for (int i = 0; i < 40; i++)
        {
            double z = rr.NextDouble() * 2 - 1, an = rr.NextDouble() * 2 * Math.PI, q = Math.Sqrt(1 - z * z); var to = new V3(q * Math.Cos(an), q * Math.Sin(an), z); var r = new KrakenRoute(to);
            sharpest = Math.Max(sharpest, r.Sharpest); nearest = Math.Min(nearest, r.Nearest);
            for (double s = r.Turns - 1; s < r.Turns + 35; s += 0.05) off = Math.Max(off, Math.Abs((r.Way(s + 0.05) - r.Way(s)).Length / 0.05 - 1) - (s < r.Turns ? 1 : 0));
            double end = KrakenShow.Gone(r.Jumps, r); V3 h = r.Way(end + 0.1) - r.Way(end); if (V3.Dot(h, to) < 0.09999 || r.Way(end).Length < 3) off = 9;
            about += r.Turns / (1.42 * 2 * Math.PI) / 40; double at_ = r.Way(KrakenShow.Gone(r.Jumps + KrakenShow.Snap, r)).Length; away += at_ / 40; nearestJump = Math.Min(nearestJump, at_);
        }
        Check(Math.Abs(about - 2) < 0.15, "about two loops first (" + about.ToString("0.00") + ")"); Check(away > 5.4 && away < 6.9 && nearestJump > 4, "it jumps about half as far off as in 3.31 (" + away.ToString("0.0") + " of its lengths, 12.3 before)");
        Check(sharpest < 2.2 && nearest > 0.7, $"it turns away smoothly, clear of the core ({sharpest:0.00} a Kraken, {nearest:0.00} off)"); Check(off < 0.03, "and goes off straight away from Kerbol, well out before it jumps (" + off.ToString("0.000") + ")");
        var quick = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 20; i++) new KrakenRoute(new V3(1, i, 2)); double took = quick.Elapsed.TotalMilliseconds / 20; Console.WriteLine($"    (the Kraken's way out: {took:0.0} ms)"); Check(took < 60, "choosing its way out takes no time to speak of");
        var route = new KrakenRoute(new V3(0.3, -0.8, 0.5)); KrakenSwim e = KrakenShow.Start(m, 18, route); KrakenSwim.Shape e0 = e.Now(); double jerk = 0, spin = 0; bool wide = false;
        while (e.Time < route.Jumps + KrakenShow.Snap)
        {
            e.Step(); KrakenSwim.Shape b = e.Now(); jerk = Math.Max(jerk, (b.At - e0.At).Length * 30); spin = Math.Max(spin, Math.Acos(Math.Min(1, V3.Dot(b.X, e0.X))) * 30);
            foreach (float f in b.Points) if (float.IsNaN(f) || Math.Abs(f) > 1.6) jerk = 99;
            if (e.Time > route.Roars && e.Time < route.Roars + 2.7) wide |= e.Opened(e.Time) == 1; e0 = b;
        }
        Check(jerk < 2.8 && spin < 3 && wide, $"it swims off without a jolt, its arms wide as it roars ({jerk:0.00} Krakens a second at most, {spin:0.00} radians)");
        KrakenSwim e2 = KrakenShow.Start(m, KrakenShow.Left(route) - 4, route); while (e2.Time < e.Time - 1e-6) e2.Step(); Check((e2.Now().At - e.Now().At).Length < 0.1, "loading a game as it leaves puts it where it would be");
        Check(KrakenShow.Left(route) > 30 && KrakenShow.Left(route) < 45, "it's gone about 38 s after the burst (" + KrakenShow.Left(route).ToString("0") + " s)");
        Check(KrakenShow.Stretch(0) == 1 && KrakenShow.Stretch(KrakenShow.Snap) > 40 && KrakenShow.Stays(KrakenShow.Snap + 0.1) == 0 && KrakenShow.Bend(0) == 0 && KrakenShow.Bend(2.5) > 0.9 && KrakenShow.Bend(4) < 0.01, "it gathers, space bends, it's drawn out and gone");
        Check(KrakenShow.Trail(300) > 0.2 && KrakenShow.Trail(300) < 0.5 * KrakenShow.Trail(0) && KrakenShow.Trail(600) == 0, "its trail fades over ten minutes");
        double soonest = 99; for (int i = 0; i < 30; i++) { double z = i / 14.5 - 1, an = i * 2.4, q = Math.Sqrt(1 - z * z); soonest = Math.Min(soonest, KrakenShow.Left(new KrakenRoute(new V3(q * Math.Cos(an), q * Math.Sin(an), z))) - KrakenShow.Snap - 3 * KrakenSwim.Burst); }
        bool apart = KrakenShow.Calls[0] > 1; for (int i = 1; i < KrakenShow.Calls.Length; i++) apart &= KrakenShow.Calls[i] >= KrakenShow.Calls[i - 1] + KrakenShow.CallSeconds;
        Check(apart && KrakenShow.Calls[KrakenShow.Calls.Length - 1] + KrakenShow.CallSeconds < soonest + 2.8, "its calls are over before it roars (" + soonest.ToString("0.0") + " s)"); Check(KrakenShow.Hum(0.5, -30) == 0 && KrakenShow.Hum(12, -20) == 1 && KrakenShow.Hum(38, KrakenShow.Snap) == 0 && KrakenShow.Stays(KrakenShow.Snap - KrakenShow.Soon) > 0.5 && KrakenShow.Stays(KrakenShow.Snap + KrakenShow.Soon) < 0.3, "the choir hums till it goes, and the chime comes as it does"); Check(KrakenShow.WindUp + KrakenShow.Snap - 3.8 < 1e-9 && KrakenShow.WindUp < 2 * KrakenSwim.Burst, "its winding up lasts till then"); Check(KrakenShow.Rush(9) == 0.3 && KrakenShow.Rush(0.5) == 1, "its strokes are quiet, but not close to");
        Check(KrakenShow.Felt(1.1) == 0 && KrakenShow.Felt(0) == 1 && KrakenShow.Felt(0.1) > KrakenShow.Felt(0.2), "it's felt only close by");
    }

    static void AirGaps()
    {
        Console.WriteLine("Holes in the air:");
        Check(AirGap.Widest(1, 0, 600000) * 600000 < 110000 && AirGap.Widest(1, 0, 600000) * 600000 > 90000, $"a full-strength hole over Kerbin is {AirGap.Widest(1, 0, 600000) * 600:0} km from its middle to its edge (it was 324)");
        Check(AirGap.Widest(0.5f, 50, 600000) * 600000 < 3001 && AirGap.Widest(1, 9800, 600000) == AirGap.Widest(1, 0, 600000), "a small bomb's is small, a huge blast's as wide as it gets");
        float was = 2, wide = 2; bool on = true;
        for (float s = 0; s <= 1; s += 0.01f) { on &= AirGap.Empty(s) <= was && AirGap.Width(s) <= wide && was - AirGap.Empty(s) < (s == 0 ? 2 : 0.02f); was = AirGap.Empty(s); wide = AirGap.Width(s); }
        Check(on && AirGap.Empty(0) == 1 && AirGap.Width(0) == 1 && AirGap.Empty(1) == 0 && AirGap.Soft(1) > AirGap.Soft(0), "it closes and fills smoothly, all of the air back at the end");
    }

    static void PuttingBack()
    {
        Console.WriteLine("Planets changed by other mods:");
        {
            foreach (ChunkPlan c in ChunkPlan.All) Check(PlanetFacts.Of(c.Planet) is PlanetFacts.Fact f && !f.Gas && f.Stock == c.Stock, $"{c.Planet} is known");
            PlanetFacts.Fact kerbin = PlanetFacts.Of("Kerbin"), munIs = PlanetFacts.Of("Mun"), jool = PlanetFacts.Of("Jool");
            Check(PlanetFacts.All.Length == 46 && PlanetFacts.Of("Sun") == null, "46 of them, and no star");
            Check(PlanetFacts.Wrong(munIs, 200000, false, "The Mun^N", new[] { "BUILTIN/NewMunSurfaceMapDiffuse", "Parallax_StockPlanetTextures/Mun/PluginData/Mun_Color_PQS.png" }) == null, "the Mun, with Parallax's textures, is the Mun");
            Check(PlanetFacts.Wrong(PlanetFacts.Of("Eeloo"), 210000, false, "Eeloo^N", new[] { "OPM/OPM_Textures/PluginData/Eeloo_color.dds" }) == null, "Eeloo with OPM's is Eeloo");
            Check(PlanetFacts.Wrong(PlanetFacts.Of("Eeloo"), 210000, false, "Eeloo^N", new[] { "MPE/Bonus/ReEeloo/PluginData/Eeloo_Color.dds" }) == null, "and with Minor Planets Expansion's");
            foreach (var (n, r, s) in new[] { ("KiKi", 5320.0, "136108 (2) Ki'Ki^N"), ("KiKi", 5320.0, "Ki'Ki^N"), ("LintMikey", 550.0, "68P-Lint/Mikey^N"), ("LintMikey", 550.0, "Lint/Mikey^N"), ("Geito", 1000.0, "1P-Geito^N"), ("Ervo", 192000.0, "136199 Ervo^N"), ("Edas", 2000.0, "433 Edas^N") })
                Check(PlanetFacts.Wrong(PlanetFacts.Of(n), r, false, s, new[] { "MPE/MPE_Textures/PluginData/x.dds" }) == null, $"{s} is {n}");
            Check(PlanetFacts.Wrong(PlanetFacts.Of("Ervo"), 192000, false, "Eris^N", null) == "Different name" && PlanetFacts.Wrong(PlanetFacts.Of("Mun"), 200000, false, "2 Mun^N", null) == "Different name", "but not one renamed, nor a stock one with a number");
            Check(PlanetFacts.Wrong(kerbin, 6371000, false, "Earth^N", null) == "Different size", "RSS's Earth isn't Kerbin");
            Check(PlanetFacts.Wrong(kerbin, 600000, false, "Earth^N", null) == "Different name", "nor is one called Earth");
            Check(PlanetFacts.Wrong(kerbin, 600000, false, null, null) == null, "a name in another language isn't gone by");
            Check(PlanetFacts.Wrong(kerbin, 600000, false, "Kerbin", new[] { "RSS-Textures/PluginData/EarthColor.dds" }) == "Different surface", "nor one with Earth's surface");
            Check(PlanetFacts.Wrong(jool, 6000000, true, "Jool^N", null) == null && PlanetFacts.Wrong(jool, 6000000, false, "Jool^N", null) == "Different surface", "Jool has no ground");
            Check(PlanetFacts.Wrong(munIs, double.NaN, false, "Mun", null) != null, "nor one of no size at all");
            Check(PlanetFacts.Clash(new[] { "Kopernicus", null, "0Harmony" }) == null && PlanetFacts.Clash(new[] { "principia.ksp_plugin_adapter" }) == "Principia" && PlanetFacts.Clash(new[] { "LmpClient" }) == "Luna Multiplayer", "Principia and Luna Multiplayer are told apart from the rest");
            var bad = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("Moho", "Missing"), new KeyValuePair<string, string>("Mun", "Different size"), new KeyValuePair<string, string>("Eve", "Missing") };
            Check(PlanetFacts.Warning(null, new List<KeyValuePair<string, string>>()) == null && PlanetFacts.Warning(null, bad).EndsWith("\nMissing: Moho, Eve\nDifferent size: Mun"), "the warning puts them together");
        }
        Console.WriteLine("Putting planets back:");
        // 17 bodies, then five pieces: the 2nd and 3rd go
        var gone = new[] { false, true, true, false, false };
        int[] to = { 3, 16, 17, 18, 19, 20, 21, 22 }, want = { 3, 16, 17, -1, -1, 18, 19, -1 };
        bool right = true; for (int i = 0; i < to.Length; i++) right &= ResetPlan.Index(to[i], 17, gone) == want[i];
        Check(right, "craft at other planets' pieces stay at them as some go");
        Check(ResetPlan.Clears(800000, 0.05, 600000, 70000, 84e6) && !ResetPlan.Clears(660000, 0, 600000, 70000, 84e6) && !ResetPlan.Clears(9e6, 0.95, 600000, 70000, 84e6) && !ResetPlan.Clears(8e7, 0, 600000, 70000, 84e6) && !ResetPlan.Clears(-9e5, 1.8, 600000, 70000, 84e6), "an orbit is kept only if it misses the whole planet and its air and stays in its reach");
        foreach (var b in new[] { ("Kerbin", 600000.0, 70000.0, 84159286.0), ("the Mun", 200000.0, 0.0, 2429559.0), ("Gilly", 13000.0, 0.0, 126123.0), ("Hale", 6000.0, 0.0, 41000.0) })
        {
            bool ok = true; double last = 0;
            for (int i = 0; i < 20; i++) { double r = ResetPlan.Parking(b.Item2, b.Item3, b.Item4, i); ok &= ResetPlan.Clears(r, 0, b.Item2, b.Item3, b.Item4) && r > last; last = r; }
            Check(ok, $"craft put in orbit round {b.Item1} are clear of it, each higher than the last ({ResetPlan.Parking(b.Item2, b.Item3, b.Item4, 0) / 1000 - b.Item2 / 1000:0.#} km up)");
        }
    }

    static void Craters()
    {
        Console.WriteLine("Craters:");
        // a 50 Mt blast on Kerbin: a 5 km fireball, a 40 km mark
        var c = new CraterShape(40000, 600000, true, 77);
        Check(c.Radius > 5000 && c.Radius < 6500 && c.Depth > 900 && c.Depth < 1500 && c.Rim < 0.3 * c.Depth, $"a 50 Mt crater is {c.Radius / 1000:0.0} km to its rim and {c.Depth:0} m deep");
        double lowest = 9e9, highest = -9e9, step = 0, edge = 0, wet = 9e9, sea = 0, far = 0; double last = c.Up(0, 0, 2000);
        for (int a = 0; a < 24; a++)
            for (double r = 0; r < 3 * c.Radius; r += 20)
            {
                double x = r * Math.Cos(a * 0.2618), y = r * Math.Sin(a * 0.2618), up = c.Up(x, y, 2000);
                lowest = Math.Min(lowest, up); highest = Math.Max(highest, up); if (r > 0) step = Math.Max(step, Math.Abs(up - last) / 20); last = up;
                if (r > 2.99 * c.Radius) edge = Math.Max(edge, Math.Abs(up));
                wet = Math.Min(wet, 50 + c.Up(x, y, 50)); sea = Math.Min(sea, c.Up(x, y, -200)); far = Math.Max(far, c.Up(x, y, -200));
            }
        Check(-lowest <= 1.15 * c.Depth && -lowest > 0.7 * c.Depth && highest > 0.5 * c.Rim && highest <= 1.6 * c.Rim, $"its bowl and rim are within what the terrain's told ({lowest:0} to {highest:0} m)");
        Check(step < 1.2 && edge == 0, $"no cliffs in it, and nothing past its reach (steepest {step:0.00})");
        Check(wet >= CraterShape.Floor - 1e-9, $"on land it's never dug below the sea ({wet:0.0} m over it)"); Check(sea < -100 && sea > -0.6 * c.Depth, $"in 200 m of water the sea floor's dug less ({sea:0} m)");
        Check(new CraterShape(40000, 600000, false, 77).Up(0, 0, -500) < -700, "with no sea it's dug wherever it is");
        // on a piece's ground: flat on top (500 km up), falling away past an edge at 45 degrees
        Func<double, double, double, double> piece = (dx, dy, dz) => { double top = 500000 / Math.Max(1e-6, dy), side_ = 600000 / Math.Max(1e-6, dy + dx); return Math.Min(top, side_); };
        var spot = new CraterSpot(0, 1, 0, piece, 6000); spot.Where(0, 1, 0, 500000, out double sx, out double sy, out double each);
        Check(Math.Abs(spot.High - 500000) < 1e-3 && spot.N[1] > 0.9999 && Math.Abs(sx) + Math.Abs(sy) < 1e-3 && Math.Abs(each - 1) < 1e-3, "a crater on a piece's face lies flat on it");
        double sl = Math.Sqrt(300000.0 * 300000 + 300000.0 * 300000); var slope = new CraterSpot(300000 / sl, 300000 / sl, 0, piece, 6000);
        Check(Math.Abs(slope.N[0] - slope.N[1]) < 0.01 && Math.Abs(slope.N[2]) < 0.01, "one on its broken side faces as that does");
        double wx = 300000 + 5000, wy = 300000 - 5000, wl = Math.Sqrt(wx * wx + wy * wy); slope.Where(wx / wl, wy / wl, 0, wl, out sx, out sy, out each);
        Check(Math.Abs(Math.Sqrt(sx * sx + sy * sy) - 7071) < 5 && each > 0.99 && each < 1.02, $"and is measured along it ({Math.Sqrt(sx * sx + sy * sy):0} m)");
        var steep = new CraterSpot(1, 0, 0, (dx, dy, dz) => 300000 * (1 + 40 * Math.Max(-0.02, Math.Min(0.02, dy))), 6000);
        Check(steep.N[0] >= 0.4499 && Math.Asin(3000 / steep.High) == steep.Angle(3000) && steep.Angle(9e9) == Math.PI, "never dug into a cliff head on");
        var moon = new CraterShape(60000, 13000, false, 3); Check(moon.Radius <= 3900 && moon.Depth <= 1040, "on Gilly it's no bigger than Gilly can take");
        var small = new CraterShape(300, 600000, true, 3); Check(small.Depth == 0 && small.Up(0, 0, 100) == 0, "one too small for the terrain's points only burns");
        double mid = 0, outer = 0, none = 0; int n = 0;
        for (double a = 0; a < 6.28; a += 0.05) { n++; mid += c.Scorch(0.15 * c.Burnt * Math.Cos(a), 0.15 * c.Burnt * Math.Sin(a), out double g); outer += c.Scorch(0.8 * c.Burnt * Math.Cos(a), 0.8 * c.Burnt * Math.Sin(a), out _); none += c.Scorch(1.01 * c.Burnt * Math.Cos(a), 1.01 * c.Burnt * Math.Sin(a), out _); if (g < 0.02 || g > 0.35) mid = -99; }
        Check(mid / n > 0.85 && outer / n < 0.35 && outer > 0 && none == 0, $"burnt black in the middle, breaking up into rays ({mid / n:0.00}, {outer / n:0.00})");
        Check(new CraterShape(40000, 600000, true, 77).Up(3000, 1000, 500) == c.Up(3000, 1000, 500), "the same every time");
        bool ok = true; foreach (ScatterKind k in ScatterKind.All) ok &= k.Models.Length == k.To.Length + 1 && k.To[k.To.Length - 1] < k.Range && k.Models.Length <= 4 && k.Least < k.Most;
        Check(ok, "each kind of rock and tree has a model for every distance"); Check(ScatterKind.Shows(0.5f) == 1 && ScatterKind.Shows(1) == 0 && ScatterKind.Shows(0.9f) > 0.5f, "they shrink away at the end of their range");
        Check(ScatterKind.Woods(0.3) < 0.1 && ScatterKind.Woods(0.7) > 1.4 && ScatterKind.All[0].Count(1e6, 1, 0) == 2200 && ScatterKind.All[0].Count(10, 1, 0.99) == 1, "woods in patches, and as many as asked for");
    }
}
