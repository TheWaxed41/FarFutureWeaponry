using System;
using System.Collections.Generic;

namespace FarFutureWeaponry.Core
{
    /// <summary>A plain double vector for the superlaser's beam model (no Unity, so it can be tested).</summary>
    public readonly struct V3
    {
        public readonly double X, Y, Z;
        public V3(double x, double y, double z) { X = x; Y = y; Z = z; }
        public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);
        public V3 Normalized { get { double l = Length; return l > 1e-12 ? new V3(X / l, Y / l, Z / l) : new V3(0, 0, 0); } }
        public static V3 operator +(V3 a, V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static V3 operator -(V3 a, V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static V3 operator -(V3 a) => new V3(-a.X, -a.Y, -a.Z);
        public static V3 operator *(V3 a, double s) => new V3(a.X * s, a.Y * s, a.Z * s);
        public static double Dot(V3 a, V3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public static V3 Cross(V3 a, V3 b) => new V3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        /// <summary>The angle between two directions (degrees).</summary>
        public static double AngleDeg(V3 a, V3 b)
        {
            double d = Dot(a.Normalized, b.Normalized);
            return Math.Acos(Math.Max(-1, Math.Min(1, d))) * 180 / Math.PI;
        }
        public override string ToString() => $"({X:0.###}, {Y:0.###}, {Z:0.###})";
    }

    /// <summary>
    /// The superlaser's parts, as the beam model sees them. Only the first eight lie on the beam's path; the rest are
    /// counted or linked (capacitors, conduits, dampeners) or come in stage 2 (the lens).
    /// </summary>
    public enum BeamPartKind
    {
        Generator, FocusCoil, Chamber, GuideCoil, Shaft, ContainmentCoil, TargetingArray, TributaryArray,
        Capacitor, Conduit, Dampener, Lens, Other,
        Splitter,         // forks the beam into two of half its power, at +-SplitDeg in its own X-Y plane (Side)
        Merger,           // a splitter turned round: beams coming into its arms (+-SplitDeg off its axis) leave along its axis as one
        AlignLens,        // Resonance Alignment Lens: passed straight through; after a crystal it aligns the beam (it can meet others)
        Modulator,        // power modulator: passed straight through; caps what the next crystal puts out (CapPower), the rest is heat
        Accumulator,      // beam accumulator: takes in a beam coming squarely into its base, and is a source of its own (out of its top)
        Reflector,        // beam reflector: a mirror; its Axis is the way its face looks, Pos the middle of the face
    }

    /// <summary>
    /// One part, in the vessel's frame: a cylinder (centre, axis, length, radius) the beam may pass through. The axis
    /// is the way the beam goes through it (a generator fires along its axis).
    /// </summary>
    public sealed class BeamPart
    {
        public int Id;
        public BeamPartKind Kind;
        public V3 Pos, Axis;
        public V3 Side = new V3(1, 0, 0);     // a splitter's: the way its fork opens (across the axis)
        public double Length = 1, Radius = 1;
        public double BasePower;              // a generator's
        public double CrystalMultiplier;      // a chamber's crystal (0: empty)
        public double CrystalMaxPower;        // the most power the crystal can put out without taking damage
        public double CapPower;               // a modulator's: the most power it lets the next crystal put out (0: no limit)
        public bool Aligned, Crystal;         // an accumulator's, as a source: what it holds was aligned, and had been through a crystal
    }

    /// <summary>The numbers the beam model runs on.</summary>
    public sealed class BeamTuning
    {
        public double FocusFirst = 2;         // the first focusing coil adds this much (x3) ...
        public double FocusMore = 0.5;        // ... the second this (x3.5) ...
        public int FocusMost = 4;             // ... up to this many; any more add nothing (x4.29)
        public double FocusRatio = 0.85;      // ... and each one after that this share of the one before ...
        public double FocusGap = 1;           // focusing coils count in an unbroken run from the muzzle: each within this
                                              // many metres of the one before (or of the muzzle)
        public double AlignDeg = 2;           // a part the beam goes straight through must face within this of it
        public double MaxBendDeg = 45;        // a guide coil turns the beam by its tilt, up to this (anything under 46)
        public double SplitDeg = 45;          // a splitter's two beams leave this far either side of the one coming in
        public double SplitShare = 0.5;       // ... each with this share of its power
        public int MaxSplits = 4;             // splitters one after another down a branch (at most 2^this beams)
        public double GuideMaxPower = 5e6;    // a guide coil can only turn a beam with less power than this (a stronger one goes straight on)
        public double ReturnDeg = 3;          // a beam meeting a reflector within this of square on goes back the way it came
        public double GrazeDeg = 80;          // ... and one further off square than this can't be reflected (it strikes the mirror's edge)
        public double LeanDeg = 15;           // the beam leans up to this to go through the middle of the next guide coil ahead
        public double OpenAir = 8;            // more than this many metres of open air between parts and it sprays out in a cone
        public double Opening = 0.3;          // the beam must pass within this share of a part's radius of its middle
        public double PowerPerDampener = 50000;
        public int CoilsPerRing = 4;          // containment coils round a shaft: a ring of this many ...
        public double RingSpacing = 4;        // ... per this many metres of shaft
        public double CoilReach = 2;          // a containment coil counts within this many shaft radii of its axis
        public double MaxRange = 2000;        // how far through the ship the beam is followed (m)
        public double BeamSpeed = 10;         // how fast the beam's front moves through the ship (m/s)
        public double MaxFireSeconds = 10;    // the longest it can be held before it overheats ...
        public double CooldownSeconds = 100;  // ... and then how long it takes to cool (with no radiators)
        public double RadiatorKW = 500;       // each this many kW of working radiators on the ship cools it that much faster again
        public double HeatKWPerPower = 0.25;  // with SystemHeat: kW of heat into its loop per unit of beam power ...
        public double CombineHeatExponent = 1.5;    // ... and n tributaries combined make n^this times one's heat (stage 2)
        public double GravioliumPerSecond = 0.05;   // each dampener's, while the beam is on
    }

    public enum BeamEnd
    {
        TargetingArray,   // leaves through a targeting coil array: aimable
        TributaryArray,   // leaves through a tributary targeting array: aimed at the array's meeting point
        Cone,             // no focusing coils by the generator, or too much open air with no guide coil: a wide, destructive cone
        Struck,           // runs into a part it can't pass through
        Open,             // leaves the ship without an array: straight out, not aimable
        Split,            // goes into a splitter: it goes on as its Branches
        Merge,            // goes into a merger's arm: the first beam there goes on as its one Branch (with the others' power
                          // added); any other beam of the same generator into it ends there
        Stored,           // goes into an accumulator, which stores it
        Returned,         // meets a reflector square on: back along its whole path to what it came from, which it destroys
    }

    public enum DampingState { Enough, Short, None }

    /// <summary>One tributary beam traced through the ship.</summary>
    public sealed class BeamTrace
    {
        public BeamEnd End;
        public int EndPart = -1;              // the array it left through, or the part it struck
        public bool Aimable;
        public int FocusCoils;                // focusing coils by the generator that it passed through
        public double FocusFactor = 1;
        public double Power;
        public V3 ExitPoint, ExitDir;         // where and which way it leaves the ship (or the cone's mouth and axis)
        public BeamTrace Parent;              // the beam it was split from, or the first beam into the merger it leaves (null: the generator's own)
        public int FromMerger = -1;           // it leaves this merger (with the power of every beam into it)
        public readonly List<BeamTrace> Joined = new List<BeamTrace>();   // leaving a merger: the generator's other beams into it
        public bool Aligned;                  // it has been through a Resonance Alignment Lens since its last crystal (Superlaser.Align)
        public bool Unfocused;                // the generator's cone: no focusing coils
        public bool Unguided;                 // a cone where it crossed too much open air (OpenAir) without a guide coil
        public readonly Dictionary<int, int> CappedBy = new Dictionary<int, int>();          // chamber -> the modulator capping its crystal
        public readonly Dictionary<int, double> Throttled = new Dictionary<int, double>();   // modulator -> the power it holds back (heat)
        public bool Crystal;                  // it, or a beam before it, has been through a crystal
        internal bool AlignedIn, CrystalIn;
        internal bool SourceAligned, SourceCrystal;      // (an accumulator's beam: as what it stored was)
        public readonly Dictionary<int, double> PowerAt = new Dictionary<int, double>();     // the power it comes into each part it passes with
        public readonly List<int> Turned = new List<int>();       // guide coils that turned it (or that it leaned to go through)
        public readonly List<int> TooStrong = new List<int>();    // guide coils it was too strong for (GuideMaxPower): it goes straight on
        public double StartAt;                // how far along the beam (m from the muzzle) it starts
        public readonly List<BeamTrace> Branches = new List<BeamTrace>();   // split: the two beams it goes on as
        internal readonly List<BeamPart> Crystals = new List<BeamPart>();

        /// <summary>This beam and every beam split from it, parents first.</summary>
        public IEnumerable<BeamTrace> All()
        {
            yield return this;
            foreach (BeamTrace b in Branches) foreach (BeamTrace c in b.All()) yield return c;
        }

        /// <summary>The beams that leave the ship or strike something (not split again, nor merged into another).</summary>
        public IEnumerable<BeamTrace> Leaves()
        {
            foreach (BeamTrace t in All()) if (t.Branches.Count == 0 && t.End != BeamEnd.Merge) yield return t;
        }

        /// <summary>All its beams' power together (its own power, if it isn't split).</summary>
        public double TotalPower { get { double s = 0; foreach (BeamTrace t in Leaves()) s += t.Power; return s; } }

        /// <summary>How many beams it ends as.</summary>
        public int BeamCount { get { int n = 0; foreach (BeamTrace _ in Leaves()) n++; return n; } }

        /// <summary>A crystal on any of its beams is overloaded (it takes damage).</summary>
        public bool AnyCrystalOver { get { foreach (BeamTrace t in All()) if (t.CrystalOver.Count > 0) return true; return false; } }
        public readonly List<int> Through = new List<int>();          // the parts it passed through, in order
        public readonly List<double> ThroughAt = new List<double>();  // how far along the beam (m from the muzzle) each one is
        public double EndAt;                                          // how far along the beam it leaves the ship or strikes
        public readonly List<int> Shafts = new List<int>();
        public readonly Dictionary<int, double> CrystalOver = new Dictionary<int, double>(); // chambers whose crystal puts out more than its
                                                                                       // limit: by how much (it takes damage)
        public readonly List<V3> Path = new List<V3>();               // its line: the muzzle, each turn, where it ends
        internal List<BeamPart> Parts;

        /// <summary>How well a shaft on the path is contained (0..1): its containment coils over the number it needs.</summary>
        public double Containment(int shaftId, BeamTuning tu)
        {
            BeamPart shaft = Parts?.Find(p => p.Id == shaftId);
            if (shaft == null) return 0;
            int need = Superlaser.CoilsNeeded(shaft, tu), have = 0;
            V3 a = shaft.Axis.Normalized;
            foreach (BeamPart c in Parts)
            {
                if (c.Kind != BeamPartKind.ContainmentCoil) continue;
                V3 w = c.Pos - shaft.Pos;
                double along = V3.Dot(w, a), across = (w - a * along).Length;
                if (Math.Abs(along) <= 0.5 * shaft.Length + c.Radius && across >= shaft.Radius * 0.9 && across <= shaft.Radius * tu.CoilReach + c.Radius) have++;
            }
            return need <= 0 ? 1 : Math.Min(1, (double)have / need);
        }
    }

    /// <summary>
    /// The superlaser's beam model (stage 1): one tributary beam followed through the ship from its generator, part by
    /// part, by where each part lies and which way it faces (not by what it's attached to).
    ///  - focusing coils by the generator narrow it and raise its power, each less than the last; with none, it sprays
    ///    out in a wide cone;
    ///  - a chamber's crystal multiplies its power; putting out more than its limit, it takes damage (CrystalOver);
    ///  - a guide coil it passes near the middle of turns it by the coil's tilt (up to 45 degrees), onto the coil's axis;
    ///  - a splitter it goes squarely into forks it into two beams of half its power, 45 degrees either side (each
    ///    then followed on its own: a tree of beams);
    ///  - focusing coils, chambers, shafts and the arrays must face along it; anything else in its way is struck;
    ///  - it leaves through a targeting array (aimable) or a tributary targeting array, or straight out of the ship.
    /// </summary>
    public static class Superlaser
    {
        public static double FocusFactor(int coils, BeamTuning tu)
        {
            if (coils <= 0) return 1;
            return 1 + tu.FocusFirst + tu.FocusMore * (1 - Math.Pow(tu.FocusRatio, Math.Min(coils, tu.FocusMost) - 1)) / (1 - tu.FocusRatio);
        }

        /// <summary>How much faster than with none it cools, with this many kW of working radiators on the ship.</summary>
        public static double CoolingFactor(double radiatorKW, BeamTuning tu) => 1 + Math.Max(0, radiatorKW) / Math.Max(1, tu.RadiatorKW);

        /// <summary>SystemHeat: the kW of heat a beam of this power puts into its loop, as one of n tributaries combined.</summary>
        public static double HeatKW(double power, int tributaries, BeamTuning tu) =>
            power * tu.HeatKWPerPower * Math.Pow(Math.Max(1, tributaries), tu.CombineHeatExponent - 1);

        /// <summary>Kilograms of a planet or moon per unit of power it takes to destroy it: Kerbin (5.29e22 kg) takes
        /// just under 2 million, the most 8 green crystals at their limit can carry.</summary>
        public const double KgPerDestroyPower = 2.7e16;
        /// <summary>The combined beam's reach (m) when it hasn't the power to destroy the body it's aimed at.</summary>
        public const double MainRange = 500000;

        /// <summary>The power a superlaser's combined beam needs to destroy a body of this mass (kg).</summary>
        public static double PowerToDestroy(double massKg) => PowerToDestroy(massKg, DestroyMin, DestroyMax, DestroyRate);
        public static double PowerToDestroy(double massKg, double least, double most, double rate) =>
            Math.Min(Math.Max(least, most), Math.Max(least, massKg / KgPerDestroyPower * rate));

        /// <summary>The least power that destroys any body, however small, and the most any takes, however big (unless set
        /// otherwise: FFW's settings).</summary>
        public const double MinDestroyPower = 500000, MaxDestroyPower = 200e6;
        /// <summary>As set: those, and how fast it grows with the body's mass (1: as <see cref="KgPerDestroyPower"/>).</summary>
        public static double DestroyMin = MinDestroyPower, DestroyMax = MaxDestroyPower, DestroyRate = 1;

        public static int DampenersNeeded(double power, BeamTuning tu) => power <= 0 ? 0 : (int)Math.Ceiling(power / tu.PowerPerDampener - 1e-9);

        public static DampingState Damping(int have, int need) => need <= 0 || have >= need ? DampingState.Enough : have <= 0 ? DampingState.None : DampingState.Short;

        /// <summary>The same by power: what the working dampeners handle between them, of what the beam needs.</summary>
        public static DampingState Damping(double have, double need) => need <= 0 || have >= need * (1 - 1e-9) ? DampingState.Enough : have <= 0 ? DampingState.None : DampingState.Short;

        public static int CoilsNeeded(BeamPart shaft, BeamTuning tu) => tu.CoilsPerRing * Math.Max(1, (int)Math.Ceiling(shaft.Length / tu.RingSpacing - 1e-9));

        static bool PassesStraight(BeamPartKind k) =>
            k == BeamPartKind.FocusCoil || k == BeamPartKind.Chamber || k == BeamPartKind.Shaft
            || k == BeamPartKind.TargetingArray || k == BeamPartKind.TributaryArray || k == BeamPartKind.AlignLens || k == BeamPartKind.Modulator;

        sealed class Ctx
        {
            public List<BeamPart> Parts; public BeamTuning Tu;
            public HashSet<int> Weak = new HashSet<int>();      // guide coils that can't turn it: it's too strong for them
            public readonly Dictionary<int, BeamTrace> Merged = new Dictionary<int, BeamTrace>();   // merger -> the beam leaving it
        }

        /// <summary>The part whose middle is nearest a point: the one it moves with. -1 with no parts.</summary>
        public static int Nearest(List<BeamPart> parts, V3 at)
        {
            int best = -1; double least = double.MaxValue;
            for (int i = 0; i < parts.Count; i++)
            {
                double d = (parts[i].Pos - at).Length;
                if (d < least) { least = d; best = i; }
            }
            return best;
        }

        /// <summary>
        /// Follows a generator's beam through the ship. extra: power other generators' beams bring into a merger (by its
        /// id) that this beam goes through (null: none).
        /// </summary>
        public static BeamTrace Trace(BeamPart generator, List<BeamPart> parts, BeamTuning tu, Func<int, double> extra = null)
        {
            // (a guide coil too weak for the beam at that point can't turn it; how strong it is there is only known once it has
            // been followed: so follow it again, going straight on through the first such coil, till there are no more)
            var weak = new HashSet<int>();
            for (int again = 0; ; again++)
            {
                BeamTrace tr = TraceOnce(generator, parts, tu, extra, weak);
                int coil = again <= parts.Count ? Overpowered(tr, tu) : -1;
                if (coil < 0) return tr;
                weak.Add(coil);
            }
        }

        /// <summary>The first guide coil that turns this beam although it is too strong for it (-1: none).</summary>
        public static int Overpowered(BeamTrace tr, BeamTuning tu)
        {
            foreach (BeamTrace t in tr.All())
                foreach (int id in t.Turned)
                    if (t.PowerAt.TryGetValue(id, out double p) && p >= tu.GuideMaxPower) return id;
            return -1;
        }

        static BeamTrace TraceOnce(BeamPart generator, List<BeamPart> parts, BeamTuning tu, Func<int, double> extra, HashSet<int> weak)
        {
            bool stored = generator.Kind == BeamPartKind.Accumulator;      // (its beam comes out focused already)
            var tr = new BeamTrace { Parts = parts, SourceAligned = stored && generator.Aligned, SourceCrystal = stored && generator.Crystal };
            V3 dir = generator.Axis.Normalized;
            V3 muzzle = generator.Pos + dir * (0.5 * generator.Length);
            tr.Path.Add(muzzle);
            Follow(new Ctx { Parts = parts, Tu = tu, Weak = weak }, tr, muzzle, dir, 0, new HashSet<int> { generator.Id }, stored, !stored, 0, 0, -1);
            if (stored) tr.FocusCoils = 0;
            tr.FocusFactor = FocusFactor(tr.FocusCoils, tu);
            if (tr.FocusCoils == 0 && !stored)
            {
                // unfocused: a wide cone straight out of the generator, at its base power (nothing further along counts)
                tr.Branches.Clear();
                tr.End = BeamEnd.Cone; tr.EndPart = -1; tr.Aimable = false; tr.Unfocused = true; tr.Unguided = false;
                tr.ExitPoint = muzzle; tr.ExitDir = generator.Axis.Normalized;
                tr.Power = generator.BasePower;
                return tr;
            }
            Repower(tr, generator.BasePower, tu, extra);
            Align(tr);
            return tr;
        }

        /// <summary>
        /// Which of its beams are aligned: a Resonance Alignment Lens after a crystal aligns a beam, a crystal after it
        /// undoes that; a beam split off goes on as its parent was; a merged beam is aligned if every beam into the merger
        /// was (othersAligned: whether other generators' beams into that merger are), or a lens after the merger aligns it.
        /// </summary>
        public static void Align(BeamTrace tr, Func<int, bool> othersAligned = null)
        {
            var kind = new Dictionary<int, BeamPart>();
            if (tr.Parts != null) foreach (BeamPart p in tr.Parts) kind[p.Id] = p;
            // (a merged beam depends on beams into the merger that may come later: twice round settles it)
            for (int pass = 0; pass < 3; pass++)
                foreach (BeamTrace t in tr.All())
                {
                    if (t.Parent == null) { t.AlignedIn = t.SourceAligned; t.CrystalIn = t.SourceCrystal; }
                    else if (t.FromMerger >= 0)
                    {
                        bool all = t.Parent.Aligned, any = t.Parent.Crystal;
                        foreach (BeamTrace j in t.Joined) { all &= j.Aligned; any |= j.Crystal; }
                        if (othersAligned != null && !othersAligned(t.FromMerger)) all = false;
                        t.AlignedIn = all; t.CrystalIn = any;
                    }
                    else { t.AlignedIn = t.Parent.Aligned; t.CrystalIn = t.Parent.Crystal; }
                    bool aligned = t.AlignedIn, crystal = t.CrystalIn;
                    foreach (int id in t.Through)
                    {
                        if (!kind.TryGetValue(id, out BeamPart p)) continue;
                        if (p.Kind == BeamPartKind.Chamber && p.CrystalMultiplier > 0) { crystal = true; aligned = false; }
                        else if (p.Kind == BeamPartKind.AlignLens && crystal) aligned = true;
                    }
                    t.Aligned = aligned; t.Crystal = crystal;
                }
        }

        /// <summary>
        /// Where tributary arrays' beams meet with no dish: the point nearest all their lines (from each array's mouth
        /// along its axis), if it is in front of every one of them within maxRange.
        /// </summary>
        public static bool Crossing(IList<V3> from, IList<V3> dir, double maxRange, out V3 point)
        {
            point = default;
            if (from.Count < 2) return false;
            // sum over the lines of (I - d d^T): the point minimising the squared distances solves A x = b
            double a00 = 0, a01 = 0, a02 = 0, a11 = 0, a12 = 0, a22 = 0, b0 = 0, b1 = 0, b2 = 0;
            for (int i = 0; i < from.Count; i++)
            {
                V3 d = dir[i].Normalized, p = from[i];
                double m00 = 1 - d.X * d.X, m01 = -d.X * d.Y, m02 = -d.X * d.Z, m11 = 1 - d.Y * d.Y, m12 = -d.Y * d.Z, m22 = 1 - d.Z * d.Z;
                a00 += m00; a01 += m01; a02 += m02; a11 += m11; a12 += m12; a22 += m22;
                b0 += m00 * p.X + m01 * p.Y + m02 * p.Z; b1 += m01 * p.X + m11 * p.Y + m12 * p.Z; b2 += m02 * p.X + m12 * p.Y + m22 * p.Z;
            }
            double det = a00 * (a11 * a22 - a12 * a12) - a01 * (a01 * a22 - a12 * a02) + a02 * (a01 * a12 - a11 * a02);
            if (Math.Abs(det) < 1e-6 * from.Count * from.Count * from.Count) return false;   // (parallel lines never meet)
            double x = (b0 * (a11 * a22 - a12 * a12) - a01 * (b1 * a22 - a12 * b2) + a02 * (b1 * a12 - a11 * b2)) / det;
            double y = (a00 * (b1 * a22 - a12 * b2) - b0 * (a01 * a22 - a12 * a02) + a02 * (a01 * b2 - b1 * a02)) / det;
            double z = (a00 * (a11 * b2 - b1 * a12) - a01 * (a01 * b2 - b1 * a02) + b0 * (a01 * a12 - a11 * a02)) / det;
            point = new V3(x, y, z);
            for (int i = 0; i < from.Count; i++)
            {
                double along = V3.Dot(point - from[i], dir[i].Normalized);
                if (along <= 0 || along > maxRange) return false;
            }
            return true;
        }

        public enum MeetOutcome { None, Explode, Scatter, Combine }

        /// <summary>What happens where tributary beams meet: any not aligned, they explode; all aligned, they combine at a
        /// dish's focus, and with no dish they scatter.</summary>
        public static MeetOutcome Meet(int beams, bool allAligned, bool dish) =>
            beams < 2 ? MeetOutcome.None : !allAligned ? MeetOutcome.Explode : dish ? MeetOutcome.Combine : MeetOutcome.Scatter;

        /// <summary>
        /// Works out the power of each of a traced beam's beams again (a generator of this base power), with this extra
        /// power from other generators coming into its mergers.
        /// </summary>
        public static void Repower(BeamTrace tr, double basePower, BeamTuning tu, Func<int, double> extra = null)
        {
            if (tr.Unfocused) return;
            // (a beam leaving a merger has the power of the generator's other beams into it too: their power depends on
            // the beams before them, so go round until it settles)
            var joined = new Dictionary<int, double>();
            for (int pass = 0; pass < 6; pass++)
            {
                foreach (BeamTrace t in tr.All()) { t.CrystalOver.Clear(); t.Throttled.Clear(); t.PowerAt.Clear(); }
                SetPower(tr, basePower * tr.FocusFactor, tu, joined, extra);
                bool same = true;
                var now = new Dictionary<int, double>();
                foreach (BeamTrace t in tr.All())
                    if (t.End == BeamEnd.Merge && t.Branches.Count == 0) { now.TryGetValue(t.EndPart, out double v); now[t.EndPart] = v + t.Power; }
                foreach (var kv in now) if (!joined.TryGetValue(kv.Key, out double o) || Math.Abs(o - kv.Value) > 1e-6) same = false;
                joined = now;
                if (same) break;
            }
        }

        // Its crystals in turn (one that puts out more than its limit still multiplies it, and takes damage), then its
        // branches with their share, or the beam leaving a merger with every beam's power into it.
        static void SetPower(BeamTrace t, double power, BeamTuning tu, Dictionary<int, double> joined, Func<int, double> extra)
        {
            foreach (int id in t.Through)
            {
                t.PowerAt[id] = power;
                BeamPart c = t.Crystals.Find(q => q.Id == id);
                if (c == null) continue;
                double next = power * c.CrystalMultiplier;
                // (a modulator before it holds it to its setting; what it holds back becomes heat there)
                if (t.CappedBy.TryGetValue(c.Id, out int mod))
                {
                    BeamPart m = t.Parts?.Find(q => q.Id == mod);
                    if (m != null && m.CapPower > 0 && next > m.CapPower)
                    {
                        t.Throttled.TryGetValue(mod, out double held);
                        t.Throttled[mod] = held + next - m.CapPower;
                        next = m.CapPower;
                    }
                }
                if (next > c.CrystalMaxPower) t.CrystalOver[c.Id] = next - c.CrystalMaxPower;
                power = next;
            }
            t.Power = power;
            foreach (BeamTrace b in t.Branches)
            {
                double p = power * tu.SplitShare;
                if (t.End == BeamEnd.Merge)
                {
                    joined.TryGetValue(t.EndPart, out double j);
                    p = power + j + Math.Max(0, extra?.Invoke(t.EndPart) ?? 0);
                }
                SetPower(b, p, tu, joined, extra);
            }
        }

        // Follows one beam from origin along dir, part by part, until it leaves, strikes something, or splits.
        static void Follow(Ctx cx, BeamTrace tr, V3 origin, V3 dir, double travelled, HashSet<int> passed, bool focused, bool focusRun,
                           double runEnd, int splits, int capBy)
        {
            List<BeamPart> parts = cx.Parts; BeamTuning tu = cx.Tu;
            double lineAt = 0;                    // how far along this line from origin the last part it went through ends
            var leaned = new HashSet<int>();       // guide coils it has leaned towards (once each: rounding never ends it otherwise)
            for (int steps = 0; ; steps++)
            {
                if (steps > 4 * parts.Count + 16)
                {
                    // (a safeguard: it can't go through more parts than there are)
                    tr.End = BeamEnd.Open; tr.ExitPoint = origin; tr.ExitDir = dir; tr.EndAt = travelled;
                    tr.Path.Add(origin);
                    return;
                }
                // the nearest part along the line from here
                BeamPart hit = null; double tHit = double.MaxValue;
                foreach (BeamPart p in parts)
                {
                    if (passed.Contains(p.Id)) continue;
                    if (Enter(origin, dir, p, out double t) && t < tHit) { tHit = t; hit = p; }
                }
                // the next guide coil ahead, within LeanDeg of the line from where it is now: it leans to go through its middle
                if (focused)
                {
                    V3 here = origin + dir * lineAt;
                    BeamPart guide = null; double gAlong = double.MaxValue, gAngle = 0;
                    foreach (BeamPart p in parts)
                    {
                        if (p.Kind != BeamPartKind.GuideCoil || passed.Contains(p.Id) || leaned.Contains(p.Id) || cx.Weak.Contains(p.Id)) continue;
                        V3 to = p.Pos - here;
                        double al = V3.Dot(to, dir);
                        if (al <= 0) continue;
                        double ang = V3.AngleDeg(dir, to);
                        if (ang <= tu.LeanDeg + 1e-9 && al < gAlong) { gAlong = al; guide = p; gAngle = ang; }
                    }
                    if (guide != null && gAngle > 1e-6 && (hit == null || hit == guide || tHit - lineAt >= gAlong - 0.5 * guide.Length - 1e-6))
                    {
                        leaned.Add(guide.Id); tr.Turned.Add(guide.Id);
                        if (lineAt > 1e-9) { tr.Path.Add(here); travelled += lineAt; }
                        origin = here; dir = (guide.Pos - here).Normalized; lineAt = 0;
                        continue;
                    }
                }
                // too much open air before the next part: it sprays out in a cone from where it left the last one
                if (hit != null && tHit - lineAt > tu.OpenAir + 1e-9 && travelled + tHit <= tu.MaxRange)
                {
                    tr.End = BeamEnd.Cone; tr.Unguided = true; tr.EndPart = -1;
                    tr.ExitPoint = origin + dir * lineAt; tr.ExitDir = dir; tr.EndAt = travelled + lineAt;
                    tr.Path.Add(tr.ExitPoint);
                    return;
                }
                if (hit == null || travelled + tHit > tu.MaxRange)
                {
                    tr.End = BeamEnd.Open; tr.ExitPoint = origin; tr.ExitDir = dir; tr.EndAt = travelled;
                    // (out past the last part it went through, along this line)
                    for (int i = tr.Through.Count - 1; i >= 0; i--)
                    {
                        BeamPart last = parts.Find(q => q.Id == tr.Through[i]);
                        if (last == null) continue;
                        double past = V3.Dot(last.Pos - origin, dir) + 0.5 * last.Length;
                        if (past > 0) { tr.ExitPoint = origin + dir * past; tr.EndAt = travelled + past; }
                        break;
                    }
                    tr.Path.Add(tr.ExitPoint);
                    return;
                }
                // where the line passes the part's middle: how far off its axis, and how far it faces from the line
                V3 a = hit.Axis.Normalized;
                V3 w = hit.Pos - origin;
                double along = V3.Dot(w, dir);
                double offset = (w - dir * along).Length;
                double angle = V3.AngleDeg(dir, a);
                bool centred = offset <= tu.Opening * hit.Radius + 1e-9;
                if (hit.Kind == BeamPartKind.GuideCoil && focused && centred && angle < tu.MaxBendDeg + 1 && cx.Weak.Contains(hit.Id))
                {
                    // too strong for it to turn: straight on through it
                    passed.Add(hit.Id); tr.Through.Add(hit.Id); tr.ThroughAt.Add(travelled + Math.Max(along, 0));
                    tr.TooStrong.Add(hit.Id);
                    lineAt = Math.Max(lineAt, along + 0.5 * hit.Length);
                    focusRun = false;
                    continue;
                }
                if (hit.Kind == BeamPartKind.Reflector && focused && centred && V3.Dot(dir, a) < 0)
                {
                    // onto the mirror's face: back the way it came (square on), or off at the same angle the other side
                    double square = V3.AngleDeg(-dir, a), at = travelled + Math.Max(along, 0);
                    if (square <= tu.GrazeDeg)
                    {
                        passed.Add(hit.Id); tr.Through.Add(hit.Id); tr.ThroughAt.Add(at);
                        V3 on = origin + dir * (V3.Dot(w, a) / V3.Dot(dir, a));      // (where it meets the face)
                        tr.Path.Add(on);
                        if (square <= tu.ReturnDeg + 1e-9)
                        {
                            tr.End = BeamEnd.Returned; tr.EndPart = hit.Id; tr.EndAt = at; tr.ExitPoint = on; tr.ExitDir = -dir;
                            return;
                        }
                        travelled = at; origin = on; dir = (dir - a * (2 * V3.Dot(dir, a))).Normalized; lineAt = 0;
                        focusRun = false;
                        continue;
                    }
                }
                if (hit.Kind == BeamPartKind.Accumulator && focused && centred && angle <= tu.AlignDeg + 1e-9)
                {
                    double at = travelled + tHit;
                    passed.Add(hit.Id); tr.Through.Add(hit.Id); tr.ThroughAt.Add(at);
                    tr.End = BeamEnd.Stored; tr.EndPart = hit.Id; tr.EndAt = at;
                    tr.ExitPoint = origin + dir * tHit; tr.ExitDir = dir;
                    tr.Path.Add(tr.ExitPoint);
                    return;
                }
                if (hit.Kind == BeamPartKind.GuideCoil && focused && centred && angle < tu.MaxBendDeg + 1)
                {
                    if (angle > 1e-3 && !tr.Turned.Contains(hit.Id)) tr.Turned.Add(hit.Id);
                    // turned onto the coil's axis, from its middle
                    passed.Add(hit.Id); tr.Through.Add(hit.Id); tr.ThroughAt.Add(travelled + Math.Max(along, 0));
                    travelled += Math.Max(along, 0);
                    origin = hit.Pos; dir = a; lineAt = 0;
                    focusRun = false;
                    tr.Path.Add(origin);
                    continue;
                }
                if (hit.Kind == BeamPartKind.Splitter && focused && centred && angle <= tu.AlignDeg + 1e-9 && splits < tu.MaxSplits)
                {
                    // forked at its middle: two beams, either side of its axis in the plane of its Side
                    double at = travelled + Math.Max(along, 0);
                    passed.Add(hit.Id); tr.Through.Add(hit.Id); tr.ThroughAt.Add(at);
                    tr.End = BeamEnd.Split; tr.EndPart = hit.Id; tr.EndAt = at;
                    tr.ExitPoint = hit.Pos; tr.ExitDir = dir;
                    tr.Path.Add(hit.Pos);
                    V3 side = hit.Side - a * V3.Dot(hit.Side, a);
                    if (side.Length < 1e-6) side = V3.Cross(a, Math.Abs(a.X) < 0.9 ? new V3(1, 0, 0) : new V3(0, 1, 0));
                    side = side.Normalized;
                    double r = tu.SplitDeg * Math.PI / 180;
                    foreach (int sgn in new[] { -1, 1 })
                    {
                        var b = new BeamTrace { Parts = parts, Parent = tr, StartAt = at };
                        V3 d = (a * Math.Cos(r) + side * (sgn * Math.Sin(r))).Normalized;
                        b.Path.Add(hit.Pos);
                        tr.Branches.Add(b);
                        Follow(cx, b, hit.Pos, d, at, new HashSet<int>(passed), true, false, runEnd, splits + 1, capBy);
                    }
                    return;
                }
                if (hit.Kind == BeamPartKind.Merger && focused && centred && IntoArm(dir, hit, tu))
                {
                    // into one of its arms: on out along its axis, as one beam with every other beam into it
                    double at = travelled + Math.Max(along, 0);
                    passed.Add(hit.Id); tr.Through.Add(hit.Id); tr.ThroughAt.Add(at);
                    tr.End = BeamEnd.Merge; tr.EndPart = hit.Id; tr.EndAt = at;
                    tr.ExitPoint = hit.Pos; tr.ExitDir = dir;
                    tr.Path.Add(hit.Pos);
                    if (cx.Merged.TryGetValue(hit.Id, out BeamTrace leaving)) { leaving.Joined.Add(tr); return; }
                    var b = new BeamTrace { Parts = parts, Parent = tr, StartAt = at, FromMerger = hit.Id };
                    b.Path.Add(hit.Pos);
                    tr.Branches.Add(b);
                    cx.Merged[hit.Id] = b;
                    if (splits < tu.MaxSplits * 2) Follow(cx, b, hit.Pos, a, at, new HashSet<int>(passed), true, false, runEnd, splits + 1, capBy);
                    else { b.End = BeamEnd.Open; b.ExitPoint = hit.Pos; b.ExitDir = a; b.EndAt = at; b.Path.Add(hit.Pos); }
                    return;
                }
                if ((PassesStraight(hit.Kind) || hit.Kind == BeamPartKind.GuideCoil) && centred && angle <= tu.AlignDeg + 1e-9)
                {
                    passed.Add(hit.Id); tr.Through.Add(hit.Id); tr.ThroughAt.Add(travelled + Math.Max(along, 0));
                    double at = travelled + Math.Max(along, 0);
                    lineAt = Math.Max(lineAt, along + 0.5 * hit.Length);
                    if (hit.Kind != BeamPartKind.FocusCoil && hit.Kind != BeamPartKind.GuideCoil) focusRun = false;   // (a straight guide coil doesn't break it)
                    switch (hit.Kind)
                    {
                        case BeamPartKind.FocusCoil:
                            focused = true;
                            if (focusRun && at - 0.5 * hit.Length - runEnd <= tu.FocusGap + 1e-9) { tr.FocusCoils++; runEnd = at + 0.5 * hit.Length; }
                            else focusRun = false;
                            break;
                        case BeamPartKind.Chamber:
                            if (hit.CrystalMultiplier > 0)
                            {
                                tr.Crystals.Add(hit);
                                if (capBy >= 0) { tr.CappedBy[hit.Id] = capBy; capBy = -1; }
                            }
                            break;
                        case BeamPartKind.Modulator:
                            capBy = hit.Id;
                            break;
                        case BeamPartKind.Shaft:
                            tr.Shafts.Add(hit.Id);
                            break;
                        case BeamPartKind.TargetingArray:
                        case BeamPartKind.TributaryArray:
                            tr.End = hit.Kind == BeamPartKind.TargetingArray ? BeamEnd.TargetingArray : BeamEnd.TributaryArray;
                            tr.EndPart = hit.Id;
                            tr.Aimable = hit.Kind == BeamPartKind.TargetingArray;
                            tr.ExitPoint = hit.Pos + a * (0.5 * hit.Length);
                            tr.ExitDir = dir;
                            tr.EndAt = travelled + Math.Max(along, 0) + 0.5 * hit.Length;
                            tr.Path.Add(tr.ExitPoint);
                            return;
                    }
                    continue;
                }
                // struck
                tr.End = BeamEnd.Struck; tr.EndPart = hit.Id;
                tr.ExitPoint = origin + dir * tHit; tr.ExitDir = dir; tr.EndAt = travelled + tHit;
                tr.Path.Add(tr.ExitPoint);
                return;
            }
        }

        /// <summary>A beam going this way comes squarely into one of a merger's arms (45 degrees off its axis, in its fork's plane).</summary>
        static bool IntoArm(V3 dir, BeamPart m, BeamTuning tu)
        {
            V3 a = m.Axis.Normalized;
            V3 side = m.Side - a * V3.Dot(m.Side, a);
            if (side.Length < 1e-6) side = V3.Cross(a, Math.Abs(a.X) < 0.9 ? new V3(1, 0, 0) : new V3(0, 1, 0));
            side = side.Normalized;
            double r = tu.SplitDeg * Math.PI / 180;
            foreach (int sgn in new[] { -1, 1 })
                if (V3.AngleDeg(dir, a * Math.Cos(r) + side * (sgn * Math.Sin(r))) <= tu.AlignDeg + 1e-9) return true;
            return false;
        }

        /// <summary>
        /// Where a ray (from o along d, unit) first meets a part's cylinder, if it does ahead of o: t >= 0 (0 if o is
        /// already in it).
        /// </summary>
        public static bool Enter(V3 o, V3 d, BeamPart p, out double t)
        {
            t = 0;
            V3 a = p.Axis.Normalized;
            double h = 0.5 * p.Length, r = p.Radius;
            V3 w = o - p.Pos;
            double oa = V3.Dot(w, a), da = V3.Dot(d, a);
            double lo = double.NegativeInfinity, hi = double.PositiveInfinity;
            // between its two end caps
            if (Math.Abs(da) < 1e-12) { if (Math.Abs(oa) > h) return false; }
            else
            {
                double t1 = (-h - oa) / da, t2 = (h - oa) / da;
                lo = Math.Min(t1, t2); hi = Math.Max(t1, t2);
            }
            // inside its round side
            V3 wp = w - a * oa, dp = d - a * da;
            double A = V3.Dot(dp, dp), B = 2 * V3.Dot(wp, dp), C = V3.Dot(wp, wp) - r * r;
            if (A < 1e-12) { if (C > 0) return false; }
            else
            {
                double disc = B * B - 4 * A * C;
                if (disc < 0) return false;
                double sq = Math.Sqrt(disc), c1 = (-B - sq) / (2 * A), c2 = (-B + sq) / (2 * A);
                lo = Math.Max(lo, c1); hi = Math.Min(hi, c2);
            }
            if (lo > hi || hi < 1e-9) return false;
            t = Math.Max(lo, 0);
            return true;
        }
    }
}
