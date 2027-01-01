using UnityEngine;

namespace HeroineOutfits
{
    // BC7, mode 6 only: one line of 16 colours per 4x4 block, 7 bits + 1 shared bit per channel, alpha included.
    internal static class Bc7
    {
        private static readonly int[] Weight = { 0, 4, 9, 13, 17, 21, 26, 30, 34, 38, 43, 47, 51, 55, 60, 64 };

        // Rows go in the order in which Unity keeps pixels, so the blocks need no flipping.
        internal static byte[] Encode(Color32[] pixels, int width, int height)
        {
            var result = new byte[width * height];
            var p = new float[64];
            var index = new int[16];
            int at = 0;
            for (int y = 0; y < height; y += 4)
            {
                for (int x = 0; x < width; x += 4, at += 16)
                {
                    bool flat = true;
                    Color32 first = pixels[y * width + x];
                    for (int j = 0; j < 4; j++)
                    {
                        for (int i = 0; i < 4; i++)
                        {
                            Color32 c = pixels[(y + j) * width + x + i];
                            int k = (j * 4 + i) * 4;
                            p[k] = c.r; p[k + 1] = c.g; p[k + 2] = c.b; p[k + 3] = c.a;
                            if (c.r != first.r || c.g != first.g || c.b != first.b || c.a != first.a) { flat = false; }
                        }
                    }
                    Block(p, flat, index, result, at);
                }
            }
            return result;
        }

        private static void Block(float[] p, bool flat, int[] index, byte[] o, int at)
        {
            float m0 = 0, m1 = 0, m2 = 0, m3 = 0;
            for (int k = 0; k < 64; k += 4) { m0 += p[k]; m1 += p[k + 1]; m2 += p[k + 2]; m3 += p[k + 3]; }
            m0 /= 16; m1 /= 16; m2 /= 16; m3 /= 16;
            float a0 = m0, a1 = m1, a2 = m2, a3 = m3, b0 = m0, b1 = m1, b2 = m2, b3 = m3;
            if (!flat)
            {
                // the main direction of the colours in the block
                float c00 = 0, c01 = 0, c02 = 0, c03 = 0, c11 = 0, c12 = 0, c13 = 0, c22 = 0, c23 = 0, c33 = 0;
                for (int k = 0; k < 64; k += 4)
                {
                    float r = p[k] - m0, g = p[k + 1] - m1, b = p[k + 2] - m2, a = p[k + 3] - m3;
                    c00 += r * r; c01 += r * g; c02 += r * b; c03 += r * a; c11 += g * g; c12 += g * b; c13 += g * a; c22 += b * b; c23 += b * a; c33 += a * a;
                }
                float v0, v1, v2, v3;
                if (c00 >= c11 && c00 >= c22 && c00 >= c33) { v0 = c00; v1 = c01; v2 = c02; v3 = c03; }
                else if (c11 >= c22 && c11 >= c33) { v0 = c01; v1 = c11; v2 = c12; v3 = c13; }
                else if (c22 >= c33) { v0 = c02; v1 = c12; v2 = c22; v3 = c23; }
                else { v0 = c03; v1 = c13; v2 = c23; v3 = c33; }
                for (int n = 0; n < 5; n++)
                {
                    float w0 = c00 * v0 + c01 * v1 + c02 * v2 + c03 * v3, w1 = c01 * v0 + c11 * v1 + c12 * v2 + c13 * v3, w2 = c02 * v0 + c12 * v1 + c22 * v2 + c23 * v3, w3 = c03 * v0 + c13 * v1 + c23 * v2 + c33 * v3;
                    float s = Mathf.Max(Mathf.Max(Mathf.Abs(w0), Mathf.Abs(w1)), Mathf.Max(Mathf.Abs(w2), Mathf.Abs(w3)));
                    if (s < 1e-6f) { break; }
                    v0 = w0 / s; v1 = w1 / s; v2 = w2 / s; v3 = w3 / s;
                }
                float length = v0 * v0 + v1 * v1 + v2 * v2 + v3 * v3, low = float.MaxValue, high = float.MinValue;
                for (int k = 0; k < 64; k += 4)
                {
                    float t = ((p[k] - m0) * v0 + (p[k + 1] - m1) * v1 + (p[k + 2] - m2) * v2 + (p[k + 3] - m3) * v3) / length;
                    if (t < low) { low = t; }
                    if (t > high) { high = t; }
                }
                a0 += v0 * low; a1 += v1 * low; a2 += v2 * low; a3 += v3 * low;
                b0 += v0 * high; b1 += v1 * high; b2 += v2 * high; b3 += v3 * high;
            }
            int pa = Shared(a0, a1, a2, a3), pb = Shared(b0, b1, b2, b3);
            int e0 = Seven(a0, pa), e1 = Seven(a1, pa), e2 = Seven(a2, pa), e3 = Seven(a3, pa), f0 = Seven(b0, pb), f1 = Seven(b1, pb), f2 = Seven(b2, pb), f3 = Seven(b3, pb);
            float s0 = e0 * 2 + pa, s1 = e1 * 2 + pa, s2 = e2 * 2 + pa, s3 = e3 * 2 + pa;
            float d0 = f0 * 2 + pb - s0, d1 = f1 * 2 + pb - s1, d2 = f2 * 2 + pb - s2, d3 = f3 * 2 + pb - s3, size = d0 * d0 + d1 * d1 + d2 * d2 + d3 * d3;
            for (int i = 0; i < 16; i++)
            {
                int k = i * 4, q = 0;
                if (size > 0)
                {
                    float t = ((p[k] - s0) * d0 + (p[k + 1] - s1) * d1 + (p[k + 2] - s2) * d2 + (p[k + 3] - s3) * d3) / size * 64f;
                    q = (int)(t * 15f / 64f + 0.5f);
                    q = q < 0 ? 0 : q > 15 ? 15 : q;
                    while (q < 15 && Abs(Weight[q + 1] - t) < Abs(Weight[q] - t)) { q++; }
                    while (q > 0 && Abs(Weight[q - 1] - t) < Abs(Weight[q] - t)) { q--; }
                }
                index[i] = q;
            }
            if (index[0] > 7) // the first index is stored without its top bit
            {
                int t;
                t = e0; e0 = f0; f0 = t; t = e1; e1 = f1; f1 = t; t = e2; e2 = f2; f2 = t; t = e3; e3 = f3; f3 = t; t = pa; pa = pb; pb = t;
                for (int i = 0; i < 16; i++) { index[i] = 15 - index[i]; }
            }
            ulong lo = 1UL << 6, hi = 0;
            lo |= (ulong)e0 << 7 | (ulong)f0 << 14 | (ulong)e1 << 21 | (ulong)f1 << 28 | (ulong)e2 << 35 | (ulong)f2 << 42 | (ulong)e3 << 49 | (ulong)f3 << 56 | (ulong)pa << 63;
            hi |= (ulong)pb | (ulong)index[0] << 1;
            for (int i = 1; i < 16; i++) { hi |= (ulong)index[i] << (i * 4); }
            for (int i = 0; i < 8; i++) { o[at + i] = (byte)(lo >> (i * 8)); o[at + 8 + i] = (byte)(hi >> (i * 8)); }
        }

        private static float Abs(float v) { return v < 0 ? -v : v; }

        private static int Seven(float v, int shared)
        {
            int q = (int)((v - shared) / 2f + 0.5f);
            return q < 0 ? 0 : q > 127 ? 127 : q;
        }

        // Empty pixels must stay exactly empty, and solid ones exactly solid; otherwise the closer of the two.
        private static int Shared(float a, float b, float c, float d)
        {
            if (d < 0.5f) { return 0; }
            if (d > 254.5f) { return 1; }
            return Miss(a, 1) + Miss(b, 1) + Miss(c, 1) + Miss(d, 1) < Miss(a, 0) + Miss(b, 0) + Miss(c, 0) + Miss(d, 0) ? 1 : 0;
        }

        private static float Miss(float v, int shared) { float e = Seven(v, shared) * 2 + shared - v; return e * e; }
    }
}
