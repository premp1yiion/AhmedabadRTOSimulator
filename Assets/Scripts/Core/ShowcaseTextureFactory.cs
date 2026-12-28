using UnityEngine;

namespace AhmedabadRTO
{
    /// <summary>
    /// Generates multi-channel PBR texture sets (Albedo + Normal + MetallicGloss + AO) and
    /// crisp decals/cutouts for the 100 m Ahmedabad Showcase Stretch.
    /// 100% original procedural artwork — zero copyrighted assets.
    /// </summary>
    public static class ShowcaseTextureFactory
    {
        public struct PBRSet
        {
            public Texture2D albedo;
            public Texture2D normal;
            public Texture2D metallicGloss; // R = metallic, A = smoothness (URP standard)
            public Texture2D occlusion;
        }

        public static PBRSet CreateShowcaseAsphalt(int size = 512)
        {
            var set = new PBRSet
            {
                albedo = NewTex(size, size, "Show_Asphalt_A", true),
                metallicGloss = NewTex(size, size, "Show_Asphalt_MG", false, true),
                occlusion = NewTex(size, size, "Show_Asphalt_AO", false, true)
            };
            var heights = new float[size * size];
            var colPx = new Color[size * size];
            var mgPx = new Color[size * size];
            var aoPx = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float macro = Mathf.PerlinNoise(u * 4f + 1.7f, v * 4f + 3.2f);
                    float med = Mathf.PerlinNoise(u * 14f + 7.1f, v * 14f + 5.8f);
                    float agg = Mathf.PerlinNoise(u * 58f + 2.3f, v * 58f + 8.9f);
                    float micro = Mathf.PerlinNoise(u * 140f + 9.4f, v * 140f + 1.1f);

                    // Subtle longitudinal wheel-track polishing (two tracks per lane)
                    float trackL = Mathf.Exp(-Mathf.Pow((u - 0.24f) / 0.08f, 2f)) + Mathf.Exp(-Mathf.Pow((u - 0.38f) / 0.08f, 2f));
                    float trackR = Mathf.Exp(-Mathf.Pow((u - 0.62f) / 0.08f, 2f)) + Mathf.Exp(-Mathf.Pow((u - 0.76f) / 0.08f, 2f));
                    float wear = Mathf.Clamp01((trackL + trackR) * (0.65f + macro * 0.35f));

                    // Hairline asphalt cracks
                    float crackField = Mathf.Abs(Mathf.PerlinNoise(u * 3.8f + macro * 0.55f, v * 3.8f + med * 0.4f) - 0.5f);
                    float crack = crackField < 0.006f && macro > 0.42f ? 1f : 0f;

                    float h = 0.5f + (agg - 0.5f) * 0.34f + (micro - 0.5f) * 0.26f + (med - 0.5f) * 0.14f - crack * 0.45f;
                    heights[y * size + x] = h;

                    float baseV = 0.14f + (macro - 0.5f) * 0.055f + (agg - 0.5f) * 0.07f + (micro - 0.5f) * 0.045f;
                    baseV -= wear * 0.025f; // polished rubber tracks are slightly darker
                    baseV -= crack * 0.07f;
                    // Roadside warm Gujarat dust accumulation near edges
                    float edgeDust = Mathf.Pow(Mathf.Abs(u - 0.5f) * 2f, 3.2f) * (0.4f + macro * 0.6f) * 0.12f;
                    colPx[y * size + x] = new Color(
                        Mathf.Clamp01(baseV + edgeDust * 1.0f),
                        Mathf.Clamp01(baseV + edgeDust * 0.72f),
                        Mathf.Clamp01(baseV + edgeDust * 0.42f + 0.006f), 1f);

                    // Crucial NFS polish: variable roughness! Aggregate is matte (0.14), worn tracks & damp oil glisten (0.58-0.78)
                    float dampPatch = Mathf.Clamp01((macro - 0.58f) * 3.4f);
                    float smooth = Mathf.Clamp01(0.14f + wear * 0.34f + dampPatch * 0.32f + (agg > 0.78f ? 0.14f : 0f) - crack * 0.12f);
                    mgPx[y * size + x] = new Color(0.02f, 0f, 0f, smooth);

                    float ao = Mathf.Clamp01(0.84f + (agg - 0.5f) * 0.22f - crack * 0.45f);
                    aoPx[y * size + x] = new Color(ao, ao, ao, 1f);
                }
            }
            set.albedo.SetPixels(colPx); set.albedo.Apply(true);
            set.metallicGloss.SetPixels(mgPx); set.metallicGloss.Apply(true);
            set.occlusion.SetPixels(aoPx); set.occlusion.Apply(true);
            set.normal = BuildNormal(heights, size, 3.4f, "Show_Asphalt_N");
            return set;
        }

        public static PBRSet CreateStainedConcrete(int size = 512)
        {
            var set = new PBRSet
            {
                albedo = NewTex(size, size, "Show_Concrete_A", true),
                metallicGloss = NewTex(size, size, "Show_Concrete_MG", false, true),
                occlusion = NewTex(size, size, "Show_Concrete_AO", false, true)
            };
            var heights = new float[size * size];
            var colPx = new Color[size * size];
            var mgPx = new Color[size * size];
            var aoPx = new Color[size * size];

            int panelW = size / 4;
            int panelH = size / 2;

            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float n1 = Mathf.PerlinNoise(u * 6f + 2.1f, v * 6f + 5.3f);
                    float n2 = Mathf.PerlinNoise(u * 24f + 8.4f, v * 24f + 1.9f);
                    float n3 = Mathf.PerlinNoise(u * 78f + 3.5f, v * 78f + 6.7f);

                    // Vertical water-runoff grime streaks & basal dampness
                    float streak = Mathf.PerlinNoise(u * 26f + 4.2f, v * 2.5f + 1.1f);
                    float runoff = Mathf.Clamp01((streak - 0.52f) * 2.5f) * Mathf.Clamp01(v * 1.4f);
                    float baseGrime = Mathf.Pow(1f - v, 2.6f) * (0.45f + n1 * 0.55f);

                    // Formwork panel seams
                    int lx = x % panelW;
                    int ly = y % panelH;
                    bool seam = lx < 3 || ly < 3;
                    float panelTint = (((x / panelW) * 19 + (y / panelH) * 37) % 5 - 2) * 0.018f;

                    float h = 0.52f + (n1 - 0.5f) * 0.16f + (n2 - 0.5f) * 0.14f + (n3 - 0.5f) * 0.10f - (seam ? 0.35f : 0f);
                    heights[y * size + x] = h;

                    float lum = 0.52f + panelTint + (n1 - 0.5f) * 0.10f + (n2 - 0.5f) * 0.07f - runoff * 0.14f - baseGrime * 0.22f;
                    if (seam) lum *= 0.60f;
                    // Subtle green-brown damp moss near the base
                    float moss = baseGrime * Mathf.Clamp01(n2 - 0.3f) * 0.45f;
                    colPx[y * size + x] = new Color(
                        Mathf.Clamp01(lum + 0.03f - moss * 0.15f),
                        Mathf.Clamp01(lum + 0.01f + moss * 0.06f),
                        Mathf.Clamp01(lum - 0.03f - moss * 0.18f), 1f);

                    float smooth = Mathf.Clamp01(0.12f + runoff * 0.22f + baseGrime * 0.18f + (seam ? -0.06f : 0f));
                    mgPx[y * size + x] = new Color(0f, 0f, 0f, smooth);

                    float ao = Mathf.Clamp01(0.92f - baseGrime * 0.25f - (seam ? 0.42f : 0f) + (n2 - 0.5f) * 0.12f);
                    aoPx[y * size + x] = new Color(ao, ao, ao, 1f);
                }
            }
            set.albedo.SetPixels(colPx); set.albedo.Apply(true);
            set.metallicGloss.SetPixels(mgPx); set.metallicGloss.Apply(true);
            set.occlusion.SetPixels(aoPx); set.occlusion.Apply(true);
            set.normal = BuildNormal(heights, size, 3.0f, "Show_Concrete_N");
            return set;
        }

        public static Texture2D CreateGraffitiWallTexture(int w = 1024, int h = 512)
        {
            var tex = NewTex(w, h, "Show_GraffitiMural", false);
            var px = new Color[w * h];

            // Stained warm concrete background first
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / h;
                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / w;
                    float n1 = Mathf.PerlinNoise(u * 8f + 1.2f, v * 4f + 3.4f);
                    float streak = Mathf.PerlinNoise(u * 38f, v * 2.2f);
                    float baseGrime = Mathf.Pow(1f - v, 2.2f) * 0.28f;
                    float lum = 0.50f + (n1 - 0.5f) * 0.14f - Mathf.Clamp01(streak - 0.55f) * 0.22f - baseGrime;
                    px[y * w + x] = new Color(
                        Mathf.Clamp01(lum + 0.045f),
                        Mathf.Clamp01(lum + 0.015f),
                        Mathf.Clamp01(lum - 0.035f), 1f);
                }
            }

            // Original vibrant street-art mural bands (inspired by Ahmedabad street-art walls — zero copied logos!)
            Color[] palette =
            {
                new Color(0.95f, 0.32f, 0.14f), // saffron-vermilion
                new Color(0.10f, 0.68f, 0.86f), // cyan-sky
                new Color(0.98f, 0.78f, 0.12f), // marigold yellow
                new Color(0.86f, 0.16f, 0.44f), // magenta-rose
                new Color(0.24f, 0.78f, 0.36f), // emerald green
                new Color(0.12f, 0.14f, 0.22f)  // deep charcoal outline
            };

            // Organic spray-paint waves & bold geometric shapes
            var rng = new System.Random(2026);
            for (int s = 0; s < 22; s++)
            {
                float cx = 0.05f + (float)rng.NextDouble() * 0.90f;
                float cy = 0.22f + (float)rng.NextDouble() * 0.60f;
                float rx = 0.04f + (float)rng.NextDouble() * 0.085f;
                float ry = 0.08f + (float)rng.NextDouble() * 0.18f;
                Color col = palette[s % 5];
                Color outCol = palette[5];

                int x0 = Mathf.Max(0, (int)((cx - rx - 0.02f) * w));
                int x1 = Mathf.Min(w - 1, (int)((cx + rx + 0.02f) * w));
                int y0 = Mathf.Max(0, (int)((cy - ry - 0.02f) * h));
                int y1 = Mathf.Min(h - 1, (int)((cy + ry + 0.02f) * h));
                float tilt = (float)(rng.NextDouble() - 0.5) * 0.9f;

                for (int y = y0; y <= y1; y++)
                {
                    float v = (float)y / h;
                    for (int x = x0; x <= x1; x++)
                    {
                        float u = (float)x / w;
                        float dx = (u - cx) / rx;
                        float dy = ((v - cy) + (u - cx) * tilt) / ry;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float rough = Mathf.PerlinNoise(u * 40f + s * 3f, v * 40f) * 0.18f;
                        if (d + rough < 1.0f)
                        {
                            float blend = Mathf.Clamp01((1.0f - (d + rough)) * 6f) * 0.82f;
                            // Dark outline ring for crisp street-art pop
                            Color drawCol = (d + rough > 0.82f) ? outCol : col;
                            // Drip spray highlights inside
                            px[y * w + x] = Color.Lerp(px[y * w + x], drawCol, blend);
                        }
                    }
                }
            }

            // Bold diagonal stylized strokes across the middle wall
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / h;
                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / w;
                    float wave = 0.52f + Mathf.Sin(u * 22f) * 0.12f + Mathf.Cos(u * 9f) * 0.07f;
                    float band = Mathf.Abs(v - wave);
                    if (band < 0.028f)
                    {
                        float a = Mathf.Clamp01((0.028f - band) * 55f) * 0.75f;
                        Color c = (band < 0.012f) ? palette[2] : palette[5];
                        px[y * w + x] = Color.Lerp(px[y * w + x], c, a);
                    }
                    // Subtle lower-wall dust weathering over paint so it looks lived-in!
                    float weather = Mathf.Pow(1f - v, 3.0f) * 0.45f;
                    px[y * w + x] = Color.Lerp(px[y * w + x], new Color(0.28f, 0.25f, 0.22f, 1f), weather);
                }
            }

            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        public static Texture2D CreateWetPuddleDecal(int size = 256)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "Show_WetPuddle",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float dx = (u - 0.5f) * 2f;
                    float dy = (v - 0.5f) * 2f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float n = Mathf.PerlinNoise(u * 5.5f + 2.3f, v * 5.5f + 7.1f) * 0.42f;
                    float alpha = Mathf.Clamp01((0.88f - (r + n * 0.65f)) * 4.5f) * 0.78f;
                    // Deep damp dark asphalt color — high smoothness reflects golden sunset & tail lights!
                    px[y * size + x] = new Color(0.06f, 0.07f, 0.09f, alpha);
                }
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        public static Texture2D CreateTyreSkidTexture(int w = 128, int h = 256)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                name = "Show_TyreSkid",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / h;
                float fadeEnd = Mathf.Clamp01(Mathf.Sin(v * Mathf.PI) * 2.2f);
                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / w;
                    float bandL = Mathf.Exp(-Mathf.Pow((u - 0.24f) / 0.11f, 2f));
                    float bandR = Mathf.Exp(-Mathf.Pow((u - 0.76f) / 0.11f, 2f));
                    float tread = 0.72f + Mathf.PerlinNoise(u * 32f, v * 12f) * 0.28f;
                    float a = Mathf.Clamp01((bandL + bandR) * tread * fadeEnd * 0.56f);
                    px[y * w + x] = new Color(0.04f, 0.04f, 0.045f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        public static Texture2D CreateChainLinkFenceTexture(int size = 256)
        {
            var tex = NewTex(size, size, "Show_ChainLink", true);
            var px = new Color[size * size];
            const float freq = 8f;
            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float a = Mathf.Abs(Mathf.Repeat((u + v) * freq, 1f) - 0.5f);
                    float b = Mathf.Abs(Mathf.Repeat((u - v + 4f) * freq, 1f) - 0.5f);
                    float wire = (a > 0.43f || b > 0.43f) ? 1f : 0f;
                    float glint = 0.46f + Mathf.PerlinNoise(u * 18f, v * 18f) * 0.28f;
                    px[y * size + x] = new Color(glint, glint + 0.02f, glint + 0.04f, wire);
                }
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        public static Texture2D CreateNeemLeafCardTexture(int size = 256)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "Show_NeemLeafCard",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8
            };
            var px = new Color[size * size];
            var rng = new System.Random(101);
            // Draw ~32 overlapping compound neem leaflet silhouettes on transparent background
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0.14f, 0.28f, 0.10f, 0f);

            for (int i = 0; i < 34; i++)
            {
                float cx = 0.18f + (float)rng.NextDouble() * 0.64f;
                float cy = 0.18f + (float)rng.NextDouble() * 0.64f;
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float len = 0.13f + (float)rng.NextDouble() * 0.11f;
                float wid = len * 0.36f;
                float ca = Mathf.Cos(angle), sa = Mathf.Sin(angle);
                float shade = 0.65f + (float)rng.NextDouble() * 0.55f;
                Color leafCol = new Color(
                    Mathf.Clamp01(0.17f * shade),
                    Mathf.Clamp01(0.36f * shade),
                    Mathf.Clamp01(0.11f * shade), 1f);

                int x0 = Mathf.Max(0, (int)((cx - len) * size));
                int x1 = Mathf.Min(size - 1, (int)((cx + len) * size));
                int y0 = Mathf.Max(0, (int)((cy - len) * size));
                int y1 = Mathf.Min(size - 1, (int)((cy + len) * size));
                for (int y = y0; y <= y1; y++)
                {
                    float dy = (float)y / size - cy;
                    for (int x = x0; x <= x1; x++)
                    {
                        float dx = (float)x / size - cx;
                        float lx = (dx * ca + dy * sa) / len;
                        float ly = (-dx * sa + dy * ca) / wid;
                        if (lx * lx + ly * ly < 1.0f)
                        {
                            float tip = 1f - Mathf.Abs(lx) * 0.18f;
                            if (Mathf.Abs(ly) < tip)
                            {
                                float vein = Mathf.Abs(ly) < 0.10f ? 1.15f : 1.0f;
                                px[y * size + x] = new Color(
                                    Mathf.Clamp01(leafCol.r * vein),
                                    Mathf.Clamp01(leafCol.g * vein),
                                    Mathf.Clamp01(leafCol.b * vein), 1f);
                            }
                        }
                    }
                }
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        public static Texture2D CreateLightConeTexture(int w = 64, int h = 128)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Show_VolLightCone",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1); // 0=bottom, 1=top near bulb
                float verticalFade = Mathf.Pow(v, 1.85f) * Mathf.Clamp01((1f - v) * 14f);
                for (int x = 0; x < w; x++)
                {
                    float u = Mathf.Abs((float)x / (w - 1) - 0.5f) * 2f;
                    float radial = Mathf.Pow(Mathf.Clamp01(1f - u), 2.2f);
                    float a = Mathf.Clamp01(verticalFade * radial * 0.34f);
                    px[y * w + x] = new Color(1.0f, 0.78f, 0.44f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        public static Texture2D CreateRollingShutterTexture(int size = 256)
        {
            var tex = NewTex(size, size, "Show_Shutter", true);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                float slat = Mathf.Sin(v * Mathf.PI * 36f) * 0.5f + 0.5f;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float grime = Mathf.PerlinNoise(u * 10f, v * 8f) * 0.14f;
                    float baseV = 0.30f + slat * 0.22f - grime;
                    px[y * size + x] = new Color(
                        Mathf.Clamp01(baseV + 0.02f),
                        Mathf.Clamp01(baseV + 0.03f),
                        Mathf.Clamp01(baseV + 0.05f), 1f);
                }
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        private static Texture2D NewTex(int w, int h, string name, bool repeat, bool linear = false)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, true, linear)
            {
                name = name,
                wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8
            };
        }

        private static Texture2D BuildNormal(float[] heights, int size, float strength, string name)
        {
            var nrm = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int ym = (y - 1 + size) % size;
                int yp = (y + 1) % size;
                for (int x = 0; x < size; x++)
                {
                    int xm = (x - 1 + size) % size;
                    int xp = (x + 1) % size;
                    float dx = (heights[y * size + xp] - heights[y * size + xm]) * strength;
                    float dy = (heights[yp * size + x] - heights[ym * size + x]) * strength;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    px[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            nrm.SetPixels(px);
            nrm.Apply(true);
            return nrm;
        }
    }
}
