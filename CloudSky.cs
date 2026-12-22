using System;
using System.Threading.Tasks;

namespace ROBRUNRedux
{
    public class CloudSky
    {
        private const int TexSize = 1024;
        private const int TexMask = TexSize - 1;
        private const int NebSize = 512;
        private const int NebMask = NebSize - 1;

        private static readonly int[] Bayer4 =
        {
             0,  8,  2, 10,
            12,  4, 14,  6,
             3, 11,  1,  9,
            15,  7, 13,  5
        };

        private byte[] _dens = Array.Empty<byte>();
        private byte[] _shade = Array.Empty<byte>();
        private byte[] _nebula = Array.Empty<byte>();
        private byte[] _stars = Array.Empty<byte>();
        private volatile bool _ready;

        public bool IsReady => _ready;

        public CloudSky()
        {
            Task.Run(Generate);
        }

        private void Generate()
        {
            int n = TexSize * TexSize;
            float[] dens = new float[n];

            Parallel.For(0, TexSize, y =>
            {
                float v = y / (float)TexSize;
                for (int x = 0; x < TexSize; x++)
                {
                    float u = x / (float)TexSize;

                    float wx = FbmPeriodic(u, v, 4, 4, 101) - 0.5f;
                    float wy = FbmPeriodic(u + 0.37f, v + 0.19f, 4, 4, 211) - 0.5f;

                    float uu = u + wx * 0.24f;
                    float vv = v + wy * 0.20f;

                    float perlin = FbmPeriodic(uu, vv, 3, 6, 307);
                    float worley = 1.0f - WorleyFbm(uu, vv, 4, 3, 509);

                    float d = perlin * 0.62f + worley * 0.38f;

                    float detail = FbmPeriodic(uu, vv, 16, 4, 701);
                    d += (detail - 0.5f) * 0.14f;

                    dens[y * TexSize + x] = Sat(d);
                }
            });

            byte[] shade = new byte[n];
            Parallel.For(0, TexSize, y =>
            {
                for (int x = 0; x < TexSize; x++)
                {
                    int idx = y * TexSize + x;
                    float d = dens[idx];

                    int xm = (x - 3) & TexMask;
                    int xp = (x + 3) & TexMask;
                    int ym = (y - 3) & TexMask;
                    int yp = (y + 3) & TexMask;

                    float dx = dens[y * TexSize + xp] - dens[y * TexSize + xm];
                    float dy = dens[yp * TexSize + x] - dens[ym * TexSize + x];

                    float light = 0.56f + (dx * 0.60f + dy * 0.80f) * 6.5f;

                    int sx = (x - 14) & TexMask;
                    int sy = (y - 18) & TexMask;
                    float occ = dens[sy * TexSize + sx] - d;
                    if (occ > 0f) light -= occ * 1.7f;

                    shade[idx] = ClampByte(Sat(light) * 255f);
                }
            });

            byte[] db = new byte[n];
            for (int i = 0; i < n; i++)
                db[i] = ClampByte(dens[i] * 255f);

            byte[] neb = new byte[NebSize * NebSize];
            byte[] stars = new byte[NebSize * NebSize];

            Parallel.For(0, NebSize, y =>
            {
                float v = y / (float)NebSize;
                for (int x = 0; x < NebSize; x++)
                {
                    float u = x / (float)NebSize;
                    float a = FbmPeriodic(u, v, 3, 5, 601);
                    float b = FbmPeriodic(u + 0.31f, v + 0.17f, 6, 4, 709);
                    neb[y * NebSize + x] = ClampByte(Sat(a * 0.62f + b * 0.38f) * 255f);

                    float s = StarLayer(u * 110f, v * 110f, 0.982f, 0.60f, 0f, 11)
                            + StarLayer(u * 210f, v * 210f, 0.986f, 0.42f, 0f, 37)
                            + StarLayer(u * 380f, v * 380f, 0.990f, 0.26f, 0f, 73);
                    stars[y * NebSize + x] = ClampByte(Sat(s) * 255f);
                }
            });

            _dens = db;
            _shade = shade;
            _nebula = neb;
            _stars = stars;
            _ready = true;
        }

        public void Render(
            byte[] outBuffer,
            byte[] mask,
            int w,
            int h,
            float time,
            AppSettings settings,
            (byte R, byte G, byte B) avgSky)
        {
            if (!settings.EnableNightSky)
            {
                Array.Clear(outBuffer, 0, outBuffer.Length);
                return;
            }

            int preset = Math.Clamp(settings.SkyPreset, 0, 2);
            float cloudDensity = (float)Math.Clamp(settings.CloudDensity / 100.0, 0.0, 1.0);
            float parallax = (float)Math.Clamp(settings.ParallaxSpeed / 100.0, 0.0, 1.0);
            float starIntensity = (float)Math.Clamp(settings.StarIntensity / 100.0, 0.0, 1.0);
            float skyOpacity = (float)Math.Clamp(settings.SkyOpacity / 100.0, 0.0, 1.0);

            bool texturesReady = _ready;
            bool starsEnabled = settings.EnableStars && starIntensity > 0.01f;
            bool cloudsEnabled = texturesReady && settings.EnableClouds && cloudDensity > 0.01f;

            float ratio = (float)Math.Clamp(settings.SkyMaxScreenRatio, 0.30, 0.62);
            float horizon = ratio * 0.88f;
            float aspect = w / (float)h;

            float zenR, zenG, zenB;
            float midR, midG, midB;
            float horR, horG, horB;
            float cDarkR, cDarkG, cDarkB;
            float cLightR, cLightG, cLightB;
            float moonX, moonY, moonSize;

            if (preset == 0)
            {
                zenR = 4; zenG = 10; zenB = 28;
                midR = 10; midG = 26; midB = 68;
                horR = 28; horG = 64; horB = 124;
                cDarkR = 44; cDarkG = 64; cDarkB = 108;
                cLightR = 118; cLightG = 152; cLightB = 214;
                moonX = 0.26f; moonY = 0.22f; moonSize = 0.025f;
            }
            else if (preset == 1)
            {
                zenR = 10; zenG = 4; zenB = 6;
                midR = 56; midG = 12; midB = 10;
                horR = 210; horG = 72; horB = 22;
                cDarkR = 48; cDarkG = 16; cDarkB = 14;
                cLightR = 252; cLightG = 128; cLightB = 50;
                moonX = 0.50f; moonY = 0.42f; moonSize = 0.048f;
            }
            else
            {
                zenR = 8; zenG = 4; zenB = 28;
                midR = 40; midG = 14; midB = 88;
                horR = 140; horG = 52; horB = 190;
                cDarkR = 62; cDarkG = 32; cDarkB = 112;
                cLightR = 210; cLightG = 136; cLightB = 242;
                moonX = 0.30f; moonY = 0.26f; moonSize = 0.028f;
            }

            float sceneLuma = (avgSky.R * 0.30f + avgSky.G * 0.59f + avgSky.B * 0.11f) / 255f;
            float sceneBright = Math.Clamp(0.88f + sceneLuma * 0.28f, 0.84f, 1.12f);
            float wind = time * 0.006f * (0.2f + parallax);

            Parallel.For(0, h, y =>
            {
                float vRow = y / (float)h;
                float ty = Math.Clamp(y / (h * horizon), 0f, 1f);

                float rowR, rowG, rowB;
                if (ty < 0.55f)
                {
                    float t = ty / 0.55f;
                    rowR = Lerp(zenR, midR, t);
                    rowG = Lerp(zenG, midG, t);
                    rowB = Lerp(zenB, midB, t);
                }
                else
                {
                    float t = (ty - 0.55f) / 0.45f;
                    rowR = Lerp(midR, horR, t);
                    rowG = Lerp(midG, horG, t);
                    rowB = Lerp(midB, horB, t);
                }

                float glow = MathF.Pow(1f - ty, 3.2f) * 0.24f;
                rowR += (horR * 0.25f) * glow;
                rowG += (horG * 0.25f) * glow;
                rowB += (horB * 0.25f) * glow;

                float dy = horizon - vRow;
                if (dy < 0.05f) dy = 0.05f;
                float dist = 0.58f / dy;

                float cloudFade = 1f - SmoothStep(0.82f, 1.0f, ty) * 0.75f;

                for (int x = 0; x < w; x++)
                {
                    int idx = y * w + x;
                    byte a = mask[idx];
                    int o = idx * 4;

                    int ia = (int)(a * skyOpacity);
                    if (a < 8 || ia <= 0)
                    {
                        outBuffer[o] = 0;
                        outBuffer[o + 1] = 0;
                        outBuffer[o + 2] = 0;
                        outBuffer[o + 3] = 0;
                        continue;
                    }

                    float u = x / (float)w;
                    float r = rowR;
                    float g = rowG;
                    float b = rowB;

                    if (texturesReady && preset != 1 && ty < 0.92f)
                    {
                        float bandCoord = u * 0.80f + vRow * 0.60f;
                        float band = MathF.Abs(bandCoord - 0.46f);
                        if (band < 0.25f)
                        {
                            float bandMask = MathF.Exp(-band * band * 15f);

                            float neb = SampleByte(_nebula, NebSize, NebMask,
                                (u * 1.1f + 0.12f) * NebSize,
                                (vRow * 1.4f + 0.07f) * NebSize);

                            if (preset == 2)
                            {
                                float ns = bandMask * 0.85f + neb * 0.35f * bandMask;
                                r += ns * 46f;
                                g += ns * 15f;
                                b += ns * 82f;
                            }
                            else
                            {
                                float ns = bandMask * neb * 0.55f;
                                r += ns * 28f;
                                g += ns * 40f;
                                b += ns * 72f;
                            }
                        }
                    }

                    if (starsEnabled && ty < 0.78f)
                    {
                        float su = (u * 1.1f + time * 0.0015f) * NebSize;
                        float sv = (vRow * 1.1f) * NebSize;
                        float star = SampleByte(_stars, NebSize, NebMask, su, sv) / 255f;
                        if (star > 0.01f)
                        {
                            star *= starIntensity;
                            if (preset == 1)
                            {
                                r += star * 255f;
                                g += star * 110f;
                                b += star * 28f;
                            }
                            else if (preset == 2)
                            {
                                r += star * 230f;
                                g += star * 200f;
                                b += star * 255f;
                            }
                            else
                            {
                                r += star * 210f;
                                g += star * 228f;
                                b += star * 255f;
                            }
                        }
                    }

                    float mdx = (u - moonX) * aspect;
                    float mdy = vRow - moonY;
                    float mDist = MathF.Sqrt(mdx * mdx + mdy * mdy);

                    if (mDist < 0.35f)
                    {
                        float halo = MathF.Exp(-mDist * 8.5f) * 0.28f;
                        r += 220f * halo * 0.45f;
                        g += 230f * halo * 0.45f;
                        b += 255f * halo * 0.45f;

                        if (mDist < moonSize * 1.35f)
                        {
                            float f = Sat(1f - mDist / (moonSize * 1.35f));
                            float disc = SmoothStep(0f, 0.25f, f) * (0.82f + 0.18f * Sat(1f - mDist / moonSize));
                            r += 225f * disc;
                            g += 235f * disc;
                            b += 255f * disc;
                        }
                    }

                    if (cloudsEnabled && ty < 0.98f)
                    {
                        float ux = (u - 0.5f) * aspect;

                        float u1 = ux * dist * 0.72f + wind;
                        float v1 = dist * 0.55f + wind * 0.25f;

                        float tx1 = u1 * 0.45f * TexSize;
                        float ty1 = v1 * 0.45f * TexSize;

                        float d1 = SampleByte01(_dens, TexSize, TexMask, tx1, ty1);
                        float sh1 = SampleByte01(_shade, TexSize, TexMask, tx1, ty1);

                        float thr = 0.62f - cloudDensity * 0.30f;
                        float cov1 = SmoothStep(thr, thr + 0.085f, d1);
                        float cov = cov1;

                        if (cov1 < 0.95f)
                        {
                            float u2 = ux * dist * 1.55f - wind * 1.6f + 0.37f;
                            float v2 = dist * 1.15f + 0.71f;
                            float d2 = SampleByte01(_dens, TexSize, TexMask,
                                u2 * 0.45f * TexSize, v2 * 0.45f * TexSize);
                            float cov2 = SmoothStep(thr + 0.09f, thr + 0.18f, d2) * 0.50f;
                            cov = cov1 + cov2 * (1f - cov1);
                        }

                        cov *= cloudFade;

                        if (cov > 0.002f)
                        {
                            float cr = Lerp(cDarkR, cLightR, sh1);
                            float cg = Lerp(cDarkG, cLightG, sh1);
                            float cb = Lerp(cDarkB, cLightB, sh1);

                            r = Lerp(r, cr, cov * 0.92f);
                            g = Lerp(g, cg, cov * 0.92f);
                            b = Lerp(b, cb, cov * 0.92f);
                        }
                    }

                    r *= sceneBright;
                    g *= sceneBright;
                    b *= sceneBright;

                    float dth = (Bayer4[(y & 3) * 4 + (x & 3)] / 16f - 0.5f) * 1.5f;
                    byte br = ClampByte(r + dth);
                    byte bg = ClampByte(g + dth);
                    byte bb = ClampByte(b + dth);

                    outBuffer[o] = (byte)(bb * ia / 255);
                    outBuffer[o + 1] = (byte)(bg * ia / 255);
                    outBuffer[o + 2] = (byte)(br * ia / 255);
                    outBuffer[o + 3] = (byte)ia;
                }
            });
        }

        private static float StarLayer(float gx, float gy, float threshold, float scale, float time, int seed)
        {
            int ix = (int)MathF.Floor(gx);
            int iy = (int)MathF.Floor(gy);
            float fx = gx - ix;
            float fy = gy - iy;

            float h = Hash01(ix, iy, seed);
            if (h < threshold) return 0f;

            float ox = Hash01(ix + 17, iy + 31, seed);
            float oy = Hash01(ix + 47, iy + 11, seed);

            float dx = fx - ox;
            float dy = fy - oy;
            float dist2 = dx * dx + dy * dy;

            float radius = 0.17f;
            if (dist2 > radius * radius) return 0f;

            float falloff = 1f - dist2 / (radius * radius);
            falloff *= falloff;

            float bright = Hash01(ix + 5, iy + 9, seed + 13);
            bright = 0.30f + 0.70f * bright * bright;

            float twinkle = 0.70f + 0.30f * MathF.Sin(time * (1.6f + bright * 2.8f) + h * 45f);
            return falloff * scale * bright * twinkle * 1.35f;
        }

        private static float SampleByte(byte[] tile, int size, int mask, float x, float y)
        {
            int x0f = (int)MathF.Floor(x);
            int y0f = (int)MathF.Floor(y);
            float fx = x - x0f;
            float fy = y - y0f;

            int x0 = x0f & mask;
            int y0 = y0f & mask;
            int x1 = (x0f + 1) & mask;
            int y1 = (y0f + 1) & mask;

            float v00 = tile[y0 * size + x0];
            float v10 = tile[y0 * size + x1];
            float v01 = tile[y1 * size + x0];
            float v11 = tile[y1 * size + x1];

            float a = v00 + (v10 - v00) * fx;
            float b = v01 + (v11 - v01) * fx;
            return a + (b - a) * fy;
        }

        private static float SampleByte01(byte[] tile, int size, int mask, float x, float y)
        {
            return SampleByte(tile, size, mask, x, y) / 255f;
        }

        private static float FbmPeriodic(float u, float v, int basePeriod, int octaves, int seed)
        {
            float sum = 0f, amp = 1f, norm = 0f;
            int period = basePeriod;
            for (int i = 0; i < octaves; i++)
            {
                sum += PerlinPeriodic(u * period, v * period, period, seed + i * 131) * amp;
                norm += amp;
                amp *= 0.5f;
                period *= 2;
            }
            return Sat(0.5f + 0.5f * (sum / norm));
        }

        private static float WorleyFbm(float u, float v, int baseCells, int octaves, int seed)
        {
            float sum = 0f, amp = 0.625f, norm = 0f;
            int cells = baseCells;
            for (int i = 0; i < octaves; i++)
            {
                float w = 1.0f - WorleyPeriodic(u, v, cells, seed + i * 173);
                sum += w * amp;
                norm += amp;
                amp *= 0.5f;
                cells *= 2;
            }
            return Sat(sum / norm);
        }

        private static float PerlinPeriodic(float x, float y, int period, int seed)
        {
            int xi = (int)MathF.Floor(x);
            int yi = (int)MathF.Floor(y);
            float xf = x - xi;
            float yf = y - yi;

            float u = Fade(xf);
            float v = Fade(yf);

            float n00 = GradDot(xi, yi, xf, yf, period, seed);
            float n10 = GradDot(xi + 1, yi, xf - 1f, yf, period, seed);
            float n01 = GradDot(xi, yi + 1, xf, yf - 1f, period, seed);
            float n11 = GradDot(xi + 1, yi + 1, xf - 1f, yf - 1f, period, seed);

            float a = n00 + (n10 - n00) * u;
            float b = n01 + (n11 - n01) * u;
            return a + (b - a) * v;
        }

        private static float GradDot(int ix, int iy, float dx, float dy, int period, int seed)
        {
            ix = Mod(ix, period);
            iy = Mod(iy, period);
            uint h = HashU(ix, iy, seed);
            float angle = (h & 1023u) * (MathF.PI * 2f / 1024f);
            return MathF.Cos(angle) * dx + MathF.Sin(angle) * dy;
        }

        private static float WorleyPeriodic(float u, float v, int cells, int seed)
        {
            float fx = u * cells;
            float fy = v * cells;
            int cx = (int)MathF.Floor(fx);
            int cy = (int)MathF.Floor(fy);

            float best = 10f;
            for (int oy = -1; oy <= 1; oy++)
            {
                for (int ox = -1; ox <= 1; ox++)
                {
                    int gx = Mod(cx + ox, cells);
                    int gy = Mod(cy + oy, cells);
                    float px = (cx + ox) + Hash01(gx, gy, seed);
                    float py = (cy + oy) + Hash01(gx + 131, gy + 71, seed + 19);
                    float ddx = px - fx;
                    float ddy = py - fy;
                    float d = ddx * ddx + ddy * ddy;
                    if (d < best) best = d;
                }
            }
            return MathF.Sqrt(best);
        }

        private static float Hash01(int x, int y, int seed)
        {
            return (HashU(x, y, seed) & 65535u) / 65535f;
        }

        private static uint HashU(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393) + (uint)(y * 668265263) + (uint)(seed * 1442695041);
                h ^= h >> 13;
                h *= 1274126177u;
                h ^= h >> 16;
                return h;
            }
        }

        private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

        private static int Mod(int a, int m)
        {
            int r = a % m;
            return r < 0 ? r + m : r;
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        private static float Sat(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        private static byte ClampByte(float v) => (byte)Math.Clamp((int)v, 0, 255);

        private static float SmoothStep(float e0, float e1, float x)
        {
            float t = Sat((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }
    }
}
