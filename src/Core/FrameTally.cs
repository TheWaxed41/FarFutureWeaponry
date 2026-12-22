using System;
using System.Collections.Generic;
using System.Globalization;

namespace FarFutureWeaponry.Core
{
    /// <summary>Frame times over a while, and which were stutters: at least twice the usual, and 100 ms.</summary>
    public sealed class FrameTally
    {
        struct Frame { public double At, Ms, Own; }
        readonly List<Frame> frames = new List<Frame>();
        public int Count => frames.Count;

        /// <summary>One frame: when (s), how long it took (ms), and how much of that was ours.</summary>
        public void Add(double at, double ms, double own) => frames.Add(new Frame { At = at, Ms = ms, Own = own });

        public double Median { get { return Mid(f => f.Ms); } }
        double Mid(Func<Frame, double> of)
        {
            if (frames.Count == 0) return 0;
            var v = new List<double>(); foreach (Frame f in frames) v.Add(of(f));
            v.Sort(); return v[v.Count / 2];
        }

        public double From => Math.Max(100, 2 * Median);
        public int Stutters { get { double from = From; int n = 0; foreach (Frame f in frames) if (f.Ms >= from) n++; return n; } }

        /// <summary>In a line: the usual frame, and the worst stutters (up to 15) in the order they came.</summary>
        public string Report()
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            double from = From;
            var bad = frames.FindAll(f => f.Ms >= from);
            int all = bad.Count;
            bad.Sort((a, b) => b.Ms.CompareTo(a.Ms));
            if (bad.Count > 15) bad.RemoveRange(15, bad.Count - 15);
            bad.Sort((a, b) => a.At.CompareTo(b.At));
            string s = string.Format(c, "{0} frames, median {1:0} ms (FFW {2:0.0}), {3} over {4:0} ms", frames.Count, Median, Mid(f => f.Own), all, from);
            for (int i = 0; i < bad.Count; i++) s += string.Format(c, "{0}{1:0} ms at {2:0.0} s (FFW {3:0})", i == 0 ? ": " : ", ", bad[i].Ms, bad[i].At, bad[i].Own);
            return s;
        }
    }
}
