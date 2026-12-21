using System;
using System.Collections.Generic;

namespace FarFutureWeaponry.Core
{
    /// <summary>
    /// The big cracks round a superlaser strike: jagged lines outwards from it, spread evenly all round. Each keeps to its
    /// own bearing, zigzagging about it by a set width at most, so they can't wander together; forks part from it and stay
    /// between it and its neighbours. In polar coordinates round the strike: how far (rad), which way (rad).
    /// </summary>
    public static class CrackLines
    {
        public const int Main = 12;
        public const float Least = 0.40f * 3.14159f, Most = 0.68f * 3.14159f;    // how far they reach (rad)
        const float Apart = 2 * 3.14159265f / Main;

        /// <summary>The lines, as points <paramref name="at"/> gives (distance, bearing), and each point's distance.</summary>
        public static void Lay<T>(int seed, Func<float, float, T> at, List<List<T>> lines, List<List<float>> froms)
        {
            var rnd = new Random(seed);
            float turn = R(rnd, 0, Apart);
            for (int i = 0; i < Main; i++)
            {
                // (long and short ones in turn, so no side is left bare)
                float reach = Least + (Most - Least) * (i % 2 == 0 ? R(rnd, 0.55f, 1) : R(rnd, 0, 0.55f));
                Line(rnd, at, lines, froms, turn + i * Apart + R(rnd, -0.12f, 0.12f) * Apart, 0, 0, reach, 0, 0);
            }
        }

        // One line about a bearing: off to one side by off (rad of arc at the start), leaning over to lean by its end.
        static void Line<T>(Random rnd, Func<float, float, T> at, List<List<T>> lines, List<List<float>> froms, float bearing, float from, float off, float to, float lean, int depth)
        {
            var pts = new List<T>(); var fr = new List<float>();
            lines.Add(pts); froms.Add(fr);
            float r = from, o = off, drift = 0;
            pts.Add(at(r, Bearing(bearing, r, o))); fr.Add(r);
            while (r < to - 0.004f)
            {
                // (stretches of all lengths, short ones most, each its own way; a slow drift under them, pulled back to the line)
                float step = 0.012f + 0.075f * (float)Math.Pow(rnd.NextDouble(), 1.8);
                r = Math.Min(to, r + step);
                float k = (r - from) / Math.Max(to - from, 1e-3f), mid = off + (lean - off) * k;
                float room = 0.30f * Apart * (float)Math.Sin(r);
                drift = Math.Max(-room, Math.Min(room, drift * 0.93f + R(rnd, -0.6f, 0.6f) * step));
                o = mid + drift + Math.Min(room, step) * R(rnd, -0.42f, 0.42f);
                pts.Add(at(r, Bearing(bearing, r, o))); fr.Add(r);
                if (depth < 2 && r > 0.15f && to - r > 0.15f && rnd.NextDouble() < (depth == 0 ? 0.13 : 0.06))
                {
                    float end = r + (to - r) * R(rnd, 0.3f, 0.7f), away = rnd.NextDouble() < 0.5 ? -1 : 1;
                    // (its end: up to the middle between this line and the next)
                    float most = 0.5f * Apart * (float)Math.Sin(end), aim = o + away * (end - r) * R(rnd, 0.5f, 1.1f);
                    Line(rnd, at, lines, froms, bearing, r, o, end, Math.Max(-most, Math.Min(most, aim)), depth + 1);
                }
            }
        }

        static float Bearing(float bearing, float r, float off) => r < 1e-4f ? bearing : bearing + off / (float)Math.Max(Math.Sin(r), 0.02);
        static float R(Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);
    }
}
