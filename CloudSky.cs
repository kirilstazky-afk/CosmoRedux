using System;
using System.Threading.Tasks;

namespace ROBRUNRedux
{
    public class CloudSky
    {
        private const int TexSize = 512;
        private const int TexMask = TexSize - 1;
        private const int WeatherSize = 256;
        private const int WeatherMask = WeatherSize - 1;

        private static readonly int[] Bayer4 =
        {
             0,  8,  2, 10,
            12,  4, 14,  6,
             3, 11,  1,  9,
            15,  7, 13,  5
        };

        private readonly float[] _baseNoise = new float[TexSize * TexSize];
        private readonly float[] _detailNoise = new float[TexSize * TexSize];
        private readonly float[] _weather = new float[WeatherSize * WeatherSize];
        private readonly float[] _nebula = new float[TexSize * TexSize];
        private readonly float[] _curlX = new float[TexSize * TexSize];
        private readonly float[] _curlY = new float[TexSize * TexSize];

        private volatile bool _ready;

        public bool IsReady => _ready;

        public CloudSky()
        {
            Task.Run(Generate);
        }

        private void Generate()
        {
            Parallel.For(0, TexSize, y =>
            {
                float v = y / (float)TexSize;
                for (int x = 0; x < TexSize; x++)
                {
                    float u = x / (float)TexSize;
                    int idx = y * TexSize + x;

                    float perlin = FbmPeriodic(u, v, 4, 5, 101);
                    float wf = WorleyFbmPeriodic(u, v, 4, 3, 211);
                    float pw = Remap(perlin, 0f, 1f, wf, 1f);
                    _baseNoise[idx] = Sat(pw * 1.12f - 0.04f);

                    float wh = 1f - WorleyPeriodic(u, v, 16, 307);
                    float wm = 1f - WorleyPeriodic(u, v, 8, 401);
                    float wl = 1f - WorleyPeriodic(u, v, 4, 503);
                    _detailNoise[idx] = Sat(wh * 0.45f + wm * 0.30f + wl * 0.25f);

                    float n1 = FbmPeriodic(u + 0.13f, v + 0.27f, 3, 5, 601);
                    float n2 = FbmPeriodic(u, v, 6, 4, 709);
                    _nebula[idx] = Sat(n1 * 0.62f + n2 * 0.38f);

                    float c1 = FbmPeriodic(u, v, 3, 4, 1201);
                    float c2 = FbmPeriodic(u + 0.37f, v + 0.19f, 3, 4, 1303);
                    _curlX[idx] = c1 * 2f - 1f;
                    _curlY[idx] = c2 * 2f - 1f;
                }
            });

            Parallel.For(0, WeatherSize, y =>
            {
                float v = y / (float)WeatherSize;
                for (int x = 0; x < WeatherSize; x++)
                {
                    float u = x / (float)WeatherSize;
                    float wx = FbmPeriodic(u, v, 2, 4, 811) - 0.5f;
                    float wy = FbmPeriodic(u + 0.37f, v + 0.19f, 2, 4, 907) - 0.5f;
                    float w = FbmPeriodic(u + wx * 0.24f, v + wy * 0.24f, 3, 5, 1009);
                    _weather[y * WeatherSize + x] = Sat(w * 1.16f - 0.06f);
                }
            });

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

            float ratio = (float)Math.Clamp(settings.SkyMaxScreenRatio, 0.35, 0.85);
            float horizonY = ratio * 0.85f;
            float aspect = w / (float)h;

            float zenR, zenG, zenB;
            float midR, midG, midB;
            float horR, horG, horB;
            float lightDirX, lightDirY, lightDirZ;
            float lightR, lightG, lightB;
            float ambTopR, ambTopG, ambTopB;
            float ambBotR, ambBotG, ambBotB;
            float cloudTintR, cloudTintG, cloudTintB;
            float moonX, moonY, moonSize;

            if (preset == 0) // Cosmo Night
            {
                zenR = 3f; zenG = 7f; zenB = 23f;
                midR = 10f; midG = 26f; midB = 66f;
                horR = 30f; horG = 66f; horB = 126f;

                lightDirX = -0.34f; lightDirY = 0.52f; lightDirZ = -0.42f;
                lightR = 0.80f; lightG = 0.90f; lightB = 1.00f;

                ambTopR = 0.14f; ambTopG = 0.24f; ambTopB = 0.46f;
                ambBotR = 0.03f; ambBotG = 0.06f; ambBotB = 0.13f;
                cloudTintR = 1.00f; cloudTintG = 1.02f; cloudTintB = 1.08f;

                moonX = 0.26f; moonY = 0.20f; moonSize = 0.024f;
            }
            else if (preset == 1) // Lava
            {
                zenR = 10f; zenG = 3f; zenB = 4f;
                midR = 54f; midG = 12f; midB = 10f;
                horR = 226f; horG = 76f; horB = 18f;

                lightDirX = 0.18f; lightDirY = 0.16f; lightDirZ = -0.96f;
                lightR = 1.00f; lightG = 0.42f; lightB = 0.08f;

                ambTopR = 0.13f; ambTopG = 0.04f; ambTopB = 0.04f;
                ambBotR = 0.85f; ambBotG = 0.20f; ambBotB = 0.03f;
                cloudTintR = 1.10f; cloudTintG = 0.92f; cloudTintB = 0.82f;

                moonX = 0.50f; moonY = 0.40f; moonSize = 0.050f;
            }
            else // Purple
            {
                zenR = 8f; zenG = 3f; zenB = 28f;
                midR = 40f; midG = 14f; midB = 88f;
                horR = 142f; horG = 52f; horB = 192f;

                lightDirX = 0.28f; lightDirY = 0.44f; lightDirZ = -0.50f;
                lightR = 0.95f; lightG = 0.62f; lightB = 1.00f;

                ambTopR = 0.20f; ambTopG = 0.10f; ambTopB = 0.42f;
                ambBotR = 0.06f; ambBotG = 0.03f; ambBotB = 0.18f;
                cloudTintR = 1.04f; cloudTintG = 0.96f; cloudTintB = 1.10f;

                moonX = 0.32f; moonY = 0.24f; moonSize = 0.028f;
            }

            float lLen = MathF.Sqrt(lightDirX * lightDirX + lightDirY * lightDirY + lightDirZ * lightDirZ);
            if (lLen > 0.0001f)
            {
                lightDirX /= lLen; lightDirY /= lLen; lightDirZ /= lLen;
            }

            float sceneLuma = (avgSky.R * 0.30f + avgSky.G * 0.59f + avgSky.B * 0.11f) / 255f;
            float sceneBright = Clamp(0.88f + sceneLuma * 0.26f, 0.84f, 1.12f);

            float windTime = time * 0.045f * (0.25f + parallax);
            float cloudScale = 0.62f;
            float slabBottom = 0.34f;
            float slabTop = 1.08f;

            const int RaySteps = 14;
            const int LightSteps = 3;

            Parallel.For(0, h, y =>
            {
                float vRow = y / (float)h;
                float ty = Math.Clamp(y / (h * horizonY), 0f, 1f);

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

                float glowBase = MathF.Pow(1f - ty, 3.2f) * 0.26f;
                rowR += (horR * 0.25f + lightR * 120f) * glowBase;
                rowG += (horG * 0.25f + lightG * 120f) * glowBase;
                rowB += (horB * 0.25f + lightB * 130f) * glowBase;

                float dyRayRow = horizonY - vRow;
                if (dyRayRow < 0.03f) dyRayRow = 0.03f;

                float cloudFadeRow = 1f - SmoothStep(0.80f, 1.0f, ty) * 0.72f;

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

                    // --- Млечный путь / небула ---
                    if (texturesReady && preset != 1 && ty < 0.92f)
                    {
                        float bandCoord = u * 0.80f + vRow * 0.60f;
                        float band = MathF.Abs(bandCoord - 0.46f);
                        float bandMask = MathF.Exp(-band * band * 16f);

                        float neb = SampleTile(_nebula, TexSize, TexMask,
                            (u * 1.1f + 0.12f) * TexSize,
                            (vRow * 1.5f + 0.07f) * TexSize);

                        if (preset == 2)
                        {
                            float nStr = bandMask * 0.85f + neb * 0.35f * bandMask;
                            r += nStr * 48f;
                            g += nStr * 15f;
                            b += nStr * 86f;
                        }
                        else
                        {
                            float nStr = bandMask * neb * 0.55f;
                            r += nStr * 30f;
                            g += nStr * 42f;
                            b += nStr * 76f;
                        }
                    }

                    // --- Звёзды / искры ---
                    if (starsEnabled && ty < 0.82f)
                    {
                        float star = SampleStars(u, vRow, time, starIntensity, preset == 1);
                        if (preset == 1)
                        {
                            r += star * 255f;
                            g += star * (105f + 60f * star);
                            b += star * 25f;
                        }
                        else if (preset == 2)
                        {
                            r += star * 235f;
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

                    // --- Луна / солнце + гало ---
                    float mdx = (u - moonX) * aspect;
                    float mdy = vRow - moonY;
                    float mDist = MathF.Sqrt(mdx * mdx + mdy * mdy);

                    float halo = MathF.Exp(-mDist * 8.5f) * 0.30f;
                    r += lightR * 255f * halo * 0.42f;
                    g += lightG * 255f * halo * 0.42f;
                    b += lightB * 255f * halo * 0.42f;

                    float ring = MathF.Exp(-mDist * 22f) * 0.25f;
                    r += lightR * 255f * ring;
                    g += lightG * 255f * ring;
                    b += lightB * 255f * ring;

                    if (mDist < moonSize * 1.30f)
                    {
                        float f = Sat(1f - mDist / (moonSize * 1.30f));
                        float disc = SmoothStep(0.0f, 0.25f, f) * (0.80f + 0.20f * Sat(1f - mDist / moonSize));
                        r += lightR * 255f * disc;
                        g += lightG * 255f * disc;
                        b += lightB * 255f * disc;
                    }

                    // --- Перистые облака (высокий тонкий слой) ---
                    if (cloudsEnabled && ty < 0.90f)
                    {
                        float cU = u * 1.40f + windTime * 0.40f;
                        float cV = vRow * 5.4f - windTime * 0.07f;

                        float c1 = SampleTile(_baseNoise, TexSize, TexMask,
                            cU * TexSize * 0.70f, cV * TexSize * 0.40f);
                        float c2 = SampleTile(_detailNoise, TexSize, TexMask,
                            cU * TexSize * 1.50f + 93f, cV * TexSize * 0.80f + 31f);

                        float cirrus = SmoothStep(0.60f - cloudDensity * 0.12f, 0.90f, c1 * 0.70f + c2 * 0.30f);
                        cirrus *= (1f - SmoothStep(0.62f, 0.95f, ty)) * cloudDensity * 0.34f;

                        if (cirrus > 0.002f)
                        {
                            float cr = Lerp(midR, horR, 0.55f) + lightR * 70f;
                            float cg = Lerp(midG, horG, 0.55f) + lightG * 70f;
                            float cb = Lerp(midB, horB, 0.55f) + lightB * 80f;

                            r = Lerp(r, cr, cirrus);
                            g = Lerp(g, cg, cirrus);
                            b = Lerp(b, cb, cirrus);
                        }
                    }

                    // --- Объёмные облака (ray marching) ---
                    if (cloudsEnabled && ty < 0.985f)
                    {
                        float dxRay = (u - 0.5f) * aspect;
                        float dyRay = dyRayRow;

                        float tStart = slabBottom / dyRay;
                        float tEnd = slabTop / dyRay;
                        if (tStart < 0.6f) tStart = 0.6f;
                        if (tEnd > 26f) tEnd = 26f;

                        if (tEnd > tStart)
                        {
                            float stepLen = (tEnd - tStart) / RaySteps;
                            float jitter = (Bayer4[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;

                            float trans = 1f;
                            float accR = 0f, accG = 0f, accB = 0f;

                            float cloudFade = cloudFadeRow;

                            for (int s = 0; s < RaySteps; s++)
                            {
                                float tRay = tStart + (s + jitter) * stepLen;
                                float posY = dyRay * tRay;
                                float hf = (posY - slabBottom) / (slabTop - slabBottom);
                                if (hf < 0f || hf > 1f) continue;

                                float shear = hf * 0.18f;
                                float baseX = (dxRay * tRay + windTime + shear) * cloudScale;
                                float baseZ = (tRay * 0.85f - windTime * 0.35f) * cloudScale;

                                float wU = (baseX * 0.38f + 0.15f) * WeatherSize;
                                float wV = (baseZ * 0.38f + 0.22f) * WeatherSize;
                                float wx = SampleTile(_weather, WeatherSize, WeatherMask, wU, wV);

                                float covThr = 1.05f - cloudDensity * 0.80f;
                                float coverage = SmoothStep(covThr, covThr + 0.30f, wx);
                                coverage *= cloudFade;
                                if (coverage < 0.01f) continue;

                                float cU = (baseX * 0.42f + windTime * 0.6f) * TexSize;
                                float cV = (baseZ * 0.42f - windTime * 0.3f) * TexSize;
                                float cx = SampleTile(_curlX, TexSize, TexMask, cU, cV);
                                float cy = SampleTile(_curlY, TexSize, TexMask, cU + 137f, cV + 73f);
                                float warpAmt = 0.16f * (0.35f + hf * 0.65f);

                                float px = baseX + cx * warpAmt;
                                float pz = baseZ + cy * warpAmt;

                                float density = SampleCloudDensity(px, hf, pz, coverage);
                                if (density < 0.004f) continue;

                                float lightDepth = 0f;
                                float lStep = 0.055f;
                                for (int ls = 1; ls <= LightSteps; ls++)
                                {
                                    float dS = ls * lStep;
                                    float lx = px + lightDirX * dS;
                                    float lh = hf + lightDirY * dS * 0.45f;
                                    float lz = pz + lightDirZ * dS;
                                    if (lh > 1.0f) continue;

                                    float ld = SampleCloudDensity(lx, Clamp(lh, 0f, 1f), lz, coverage);
                                    lightDepth += ld * (1f / ls);
                                }

                                float beer = MathF.Exp(-lightDepth * 4.4f);
                                float powder = 1f - MathF.Exp(-lightDepth * 3.0f);
                                float powderMix = Lerp(1f, powder, 0.55f);

                                float invT = 1f / MathF.Sqrt(dxRay * dxRay + dyRay * dyRay + 0.7225f);
                                float viewX = dxRay * invT;
                                float viewY = dyRay * invT;
                                float viewZ = 0.85f * invT;
                                float cosTheta = viewX * lightDirX + viewY * lightDirY + viewZ * lightDirZ;

                                float phase = HgPhase(cosTheta, 0.62f) * 0.70f + HgPhase(cosTheta, -0.25f) * 0.30f;

                                float ms = 0f;
                                float att = 1f;
                                float bScale = 1f;
                                float pScale = 1f;
                                for (int oct = 0; oct < 3; oct++)
                                {
                                    float bOct = MathF.Exp(-lightDepth * 4.4f * bScale);
                                    float pOct = HgPhase(cosTheta, 0.62f * pScale);
                                    ms += bOct * pOct * att;
                                    att *= 0.50f;
                                    bScale *= 0.5f;
                                    pScale *= 0.55f;
                                }

                                float lightEnergy = beer * powderMix * phase * 0.75f + ms * 0.45f;

                                float ambMix = SmoothStep(0.05f, 0.95f, hf);
                                float ambR = Lerp(ambBotR, ambTopR, ambMix);
                                float ambG = Lerp(ambBotG, ambTopG, ambMix);
                                float ambB = Lerp(ambBotB, ambTopB, ambMix);

                                if (preset == 1)
                                {
                                    float lavaGlow = MathF.Pow(1f - hf, 2.0f) * 1.35f;
                                    ambR += lavaGlow * 0.92f;
                                    ambG += lavaGlow * 0.22f;
                                    ambB += lavaGlow * 0.03f;
                                }

                                float cr = (ambR * 190f + lightR * lightEnergy * 250f) * cloudTintR;
                                float cg = (ambG * 190f + lightG * lightEnergy * 250f) * cloudTintG;
                                float cb = (ambB * 190f + lightB * lightEnergy * 250f) * cloudTintB;

                                float sigma = density * 4.0f;
                                float stepTrans = MathF.Exp(-sigma * (stepLen * 0.55f + 0.08f));
                                float wgt = trans * (1f - stepTrans);

                                accR += wgt * cr;
                                accG += wgt * cg;
                                accB += wgt * cb;

                                trans *= stepTrans;
                                if (trans < 0.025f) break;
                            }

                            r = r * trans + accR;
                            g = g * trans + accG;
                            b = b * trans + accB;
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

        private float SampleCloudDensity(float px, float hf, float pz, float coverage)
        {
            float bx = px * 0.52f + hf * 0.10f;
            float bz = pz * 0.52f;

            float baseShape = SampleTile(_baseNoise, TexSize, TexMask, bx * TexSize, bz * TexSize);
            float d = Sat(baseShape * coverage * 1.22f - (1f - coverage) * 0.10f);

            float heightProfile = SmoothStep(0.0f, 0.12f, hf) * (1f - SmoothStep(0.64f, 1.0f, hf) * 0.90f);
            d *= heightProfile;
            if (d < 0.008f) return 0f;

            float detailFreq = Lerp(1.9f, 6.5f, hf);
            float dx = px * detailFreq + hf * 0.31f;
            float dz = pz * detailFreq + hf * 0.17f;

            float detail = SampleTile(_detailNoise, TexSize, TexMask, dx * TexSize, dz * TexSize);
            float erosion = Lerp(0.60f, 0.15f, hf);

            d = Sat(d - detail * (1f - d) * erosion * 1.35f);
            d = SmoothStep(0.0f, 0.20f, d);
            return d;
        }

        private static float SampleStars(float u, float v, float time, float intensity, bool embers)
        {
            float total = 0f;
            total += StarLayer(u * 110f, v * 110f, 0.982f, 0.60f, time, 11);
            total += StarLayer(u * 210f, v * 210f, 0.986f, 0.42f, time, 37);
            total += StarLayer(u * 380f, v * 380f, 0.990f, 0.26f, time, 73);

            if (embers)
            {
                float e1 = StarLayer(u * 90f, v * 90f + time * 5.5f, 0.980f, 0.70f, time * 1.6f, 131);
                float e2 = StarLayer(u * 150f - time * 2.1f, v * 150f + time * 7.5f, 0.985f, 0.45f, time * 2.1f, 197);
                total = total * 0.35f + (e1 + e2) * 1.05f;
            }

            return total * intensity;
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
            return falloff * scale * bright * twinkle * 1.45f;
        }

        private static float HgPhase(float cosTheta, float g)
        {
            float g2 = g * g;
            float denom = 1f + g2 - 2f * g * cosTheta;
            if (denom < 0.0001f) denom = 0.0001f;
            return (1f - g2) / (4f * MathF.PI * denom * MathF.Sqrt(denom));
        }

        private static float SampleTile(float[] tile, int size, int mask, float x, float y)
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

        private static float FbmPeriodic(float u, float v, int basePeriod, int octaves, int seed)
        {
            float sum = 0f;
            float amp = 1f;
            float norm = 0f;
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

        private static float WorleyFbmPeriodic(float u, float v, int baseCells, int octaves, int seed)
        {
            float sum = 0f;
            float amp = 0.625f;
            float norm = 0f;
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

        private static float Remap(float v, float fromMin, float fromMax, float toMin, float toMax)
        {
            float t = Sat((v - fromMin) / (fromMax - fromMin));
            return toMin + (toMax - toMin) * t;
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        private static float Sat(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        private static float Clamp(float v, float min, float max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        private static byte ClampByte(float v) => (byte)Math.Clamp((int)v, 0, 255);

        private static float SmoothStep(float e0, float e1, float x)
        {
            float t = Sat((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }
    }
}
