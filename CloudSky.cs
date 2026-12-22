using System;

namespace ROBRUNRedux
{
    public class CloudSky
    {
        private static readonly int[] Bayer4 =
        {
             0,  8,  2, 10,
            12,  4, 14,  6,
             3, 11,  1,  9,
            15,  7, 13,  5
        };

        public void Render(
            byte[] outBuffer,
            byte[] mask,
            int w,
            int h,
            float time,
            AppSettings settings,
            (byte R, byte G, byte B) avgSky)
        {
            float cloudDensity = (float)(settings.CloudDensity / 100.0);
            float parallax = (float)(settings.ParallaxSpeed / 100.0);
            float horizonY = (float)(settings.SkyMaxScreenRatio * 0.75);

            float zenR = 6, zenG = 16, zenB = 31;
            float midR = 23, midG = 51, midB = 94;
            float horR = 59, horG = 95, horB = 138;

            for (int y = 0; y < h; y++)
            {
                float ty = Math.Clamp(y / (h * horizonY), 0f, 1f);

                for (int x = 0; x < w; x++)
                {
                    int idx = y * w + x;
                    byte a = mask[idx];
                    int o = idx * 4;

                    if (a == 0)
                    {
                        outBuffer[o] = 0;
                        outBuffer[o + 1] = 0;
                        outBuffer[o + 2] = 0;
                        outBuffer[o + 3] = 0;
                        continue;
                    }

                    float r, g, b;
                    if (ty < 0.5f)
                    {
                        float t = ty * 2f;
                        r = Lerp(zenR, midR, t);
                        g = Lerp(zenG, midG, t);
                        b = Lerp(zenB, midB, t);
                    }
                    else
                    {
                        float t = (ty - 0.5f) * 2f;
                        r = Lerp(midR, horR, t);
                        g = Lerp(midG, horG, t);
                        b = Lerp(midB, horB, t);
                    }

                    float aspect = (float)w / h;
                    float nx = (x / (float)w) * aspect;
                    float ny = y / (float)h;

                    float n1 = Fbm(nx * 2.2f + time * 0.002f * parallax, ny * 2.2f);
                    float n2 = Fbm(nx * 4.5f - time * 0.0035f * parallax, ny * 4.5f + 3.7f);

                    float cloud = n1 * 0.65f + n2 * 0.35f;
                    float threshold = 0.68f - cloudDensity * 0.28f;
                    float cAlpha = SmoothStep(threshold, threshold + 0.25f, cloud);
                    cAlpha *= SmoothStep(1.0f, 0.55f, ty);

                    float cr = Lerp(115, 150, n2);
                    float cg = Lerp(135, 175, n2);
                    float cb = Lerp(185, 220, n2);

                    r = Lerp(r, cr, cAlpha * 0.75f);
                    g = Lerp(g, cg, cAlpha * 0.75f);
                    b = Lerp(b, cb, cAlpha * 0.75f);

                    float sceneLuma = (avgSky.R * 0.3f + avgSky.G * 0.59f + avgSky.B * 0.11f) / 255f;
                    float bright = Math.Clamp(0.75f + sceneLuma * 0.5f, 0.7f, 1.15f);
                    r *= bright;
                    g *= bright;
                    b *= bright;

                    float d = (Bayer4[(y & 3) * 4 + (x & 3)] / 16f - 0.5f) * 2.0f;
                    byte br = ClampByte(r + d);
                    byte bg = ClampByte(g + d);
                    byte bb = ClampByte(b + d);

                    int ia = a;
                    outBuffer[o] = (byte)(bb * ia / 255);
                    outBuffer[o + 1] = (byte)(bg * ia / 255);
                    outBuffer[o + 2] = (byte)(br * ia / 255);
                    outBuffer[o + 3] = a;
                }
            }
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
        private static byte ClampByte(float v) => (byte)Math.Clamp((int)v, 0, 255);

        private static float SmoothStep(float e0, float e1, float x)
        {
            float t = Math.Clamp((x - e0) / (e1 - e0), 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        private static float Fbm(float x, float y)
        {
            float v = 0f, amp = 0.5f;
            for (int i = 0; i < 4; i++)
            {
                v += ValueNoise(x, y) * amp;
                x *= 2.03f;
                y *= 2.03f;
                amp *= 0.5f;
            }
            return v;
        }

        private static float ValueNoise(float x, float y)
        {
            int xi = (int)MathF.Floor(x);
            int yi = (int)MathF.Floor(y);
            float xf = x - xi;
            float yf = y - yi;

            float u = xf * xf * (3f - 2f * xf);
            float v = yf * yf * (3f - 2f * yf);

            float a = Hash(xi, yi);
            float b = Hash(xi + 1, yi);
            float c = Hash(xi, yi + 1);
            float d = Hash(xi + 1, yi + 1);

            return Lerp(Lerp(a, b, u), Lerp(c, d, u), v);
        }

        private static float Hash(int x, int y)
        {
            unchecked
            {
                int n = x * 374761393 + y * 668265263;
                n = (n ^ (n >> 13)) * 1274126177;
                return ((n ^ (n >> 16)) & 0x7fffffff) / (float)0x7fffffff;
            }
        }
    }
}
