using System;

namespace FarFutureWeaponry.Core
{
    /// <summary>The noise the gas giant's shaders use: a small cube of it that tiles every way. Red, green and blue: soft
    /// noise, unlike each other; alpha: ridges.</summary>
    public static class GasNoise
    {
        static readonly int[] G = { 1,1,0, -1,1,0, 1,-1,0, -1,-1,0, 1,0,1, -1,0,1, 1,0,-1, -1,0,-1, 0,1,1, 0,-1,1, 0,1,-1, 0,-1,-1 };

        static byte[] Shuffled(uint seed)
        {
            var p = new byte[256];
            for (int i = 0; i < 256; i++) p[i] = (byte)i;
            for (int i = 255; i > 0; i--)
            {
                unchecked { seed = seed * 1103515245u + 12345u; }
                int j = (int)((seed >> 16) % (uint)(i + 1)); byte t = p[i]; p[i] = p[j]; p[j] = t;
            }
            return p;
        }

        static double At(byte[] p, double x, double y, double z, int L)
        {
            int xi = (int)x, yi = (int)y, zi = (int)z; double fx = x - xi, fy = y - yi, fz = z - zi;
            double u = Ease(fx), v = Ease(fy), w = Ease(fz), r = 0;
            for (int k = 0; k < 8; k++)
            {
                int a = k & 1, b = k >> 1 & 1, c = k >> 2;
                int h = p[(p[(p[(xi + a) % L] + (yi + b) % L) & 255] + (zi + c) % L) & 255] % 12 * 3;
                r += (a == 1 ? u : 1 - u) * (b == 1 ? v : 1 - v) * (c == 1 ? w : 1 - w) * (G[h] * (fx - a) + G[h + 1] * (fy - b) + G[h + 2] * (fz - c));
            }
            return r;
        }
        static double Ease(double t) => t * t * t * (t * (t * 6 - 15) + 10);

        /// <summary>N x N x N, four bytes (red, green, blue, alpha) each.</summary>
        public static byte[] Make(int N)
        {
            var px = new byte[N * N * N * 4]; var perm = new byte[4][];
            for (int c = 0; c < 4; c++) perm[c] = Shuffled((uint)(1234567 + c * 7919));
            System.Threading.Tasks.Parallel.For(0, N, z =>
            {
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                        for (int c = 0; c < 4; c++)
                        {
                            double s = 0, a = 0.5;
                            for (int o = 0; o < 4; o++)
                            {
                                int L = 4 << o; double n = At(perm[c], (double)x / N * L, (double)y / N * L, (double)z / N * L, L);
                                s += a * (c == 3 ? 1 - 2.2 * Math.Abs(n) : n); a *= 0.5;
                            }
                            double v = c == 3 ? (s - 0.62) * 2.6 + 0.42 : s * 1.25 + 0.5;
                            px[((z * N + y) * N + x) * 4 + c] = (byte)Math.Max(0, Math.Min(255, v * 255));
                        }
            });
            return px;
        }
    }
}
