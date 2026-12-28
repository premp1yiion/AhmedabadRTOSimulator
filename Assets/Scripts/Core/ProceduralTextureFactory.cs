using UnityEngine;

namespace AhmedabadRTO
{
    public static class ProceduralTextureFactory
    {
        public static Texture2D CreateAsphaltTexture(int size = 512)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.name = "Proc_Asphalt";
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float v = (float)y / size;
                    float macro = Mathf.PerlinNoise(u * 5f + 1.3f, v * 5f + 4.7f);
                    float med = Mathf.PerlinNoise(u * 16f + 7.2f, v * 16f + 3.1f);
                    float grain = Mathf.PerlinNoise(u * 56f + 9.1f, v * 56f + 2.4f);
                    float speckle = Mathf.PerlinNoise(u * 145f + 3.2f, v * 145f + 8.9f);
                    float pit = Mathf.PerlinNoise(u * 96f + 12.7f, v * 96f + 5.5f);

                    // Subtle tar cracks (periodic warp)
                    float crackField = Mathf.Abs(Mathf.PerlinNoise(u * 4.5f + macro * 0.4f, v * 4.5f + med * 0.35f) - 0.5f);
                    float crack = (crackField < 0.0045f && macro > 0.45f) ? -0.09f : 0f;

                    // Subtle warm Gujarat roadside dust mottling
                    float dust = Mathf.Clamp01((macro - 0.50f) * 1.55f) * 0.095f;
                    // Aggregate speckles (both light quartz & dark bitumen pits)
                    float agg = (speckle > 0.76f ? 0.075f : (speckle < 0.16f ? -0.045f : 0f))
                              + (pit > 0.80f ? 0.04f : (pit < 0.14f ? -0.035f : 0f));
                    float val = 0.165f + (macro - 0.5f) * 0.06f + (med - 0.5f) * 0.045f + (grain - 0.5f) * 0.065f + agg + crack;
                    val = Mathf.Clamp(val, 0.07f, 0.44f);
                    pixels[y * size + x] = new Color(
                        Mathf.Clamp01(val + dust * 0.95f),
                        Mathf.Clamp01(val + dust * 0.68f),
                        Mathf.Clamp01(val + dust * 0.38f + 0.008f), 1f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(true);
            return tex;
        }

        public static Texture2D CreateConcreteTexture(int size = 512, float warmth = 0.045f)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.name = "Proc_Concrete";
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;

            int slabSize = Mathf.Max(64, size / 4);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float v = (float)y / size;
                    int sx = x / slabSize;
                    int sy = y / slabSize;
                    float slabTint = ((sx * 17 + sy * 31) % 7 - 3) * 0.012f;

                    float n1 = Mathf.PerlinNoise(u * 8f + 5f, v * 8f + 2f);
                    float n2 = Mathf.PerlinNoise(u * 30f + 1f, v * 30f + 7f);
                    float n3 = Mathf.PerlinNoise(u * 90f + 4f, v * 90f + 11f);
                    float stain = Mathf.Clamp01((n1 - 0.54f) * 1.8f) * 0.06f;

                    int lx = x % slabSize;
                    int ly = y % slabSize;
                    bool joint = lx < 3 || ly < 3;
                    bool bevelHi = (lx >= 3 && lx < 5) || (ly >= 3 && ly < 5);

                    float val = 0.56f + slabTint + (n1 - 0.5f) * 0.11f + (n2 - 0.5f) * 0.07f + (n3 - 0.5f) * 0.045f - stain;
                    if (joint) val *= 0.62f;
                    else if (bevelHi) val += 0.035f;

                    pixels[y * size + x] = new Color(
                        Mathf.Clamp01(val + warmth),
                        Mathf.Clamp01(val + warmth * 0.55f),
                        Mathf.Clamp01(val - warmth * 0.35f), 1f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(true);
            return tex;
        }

        public static Texture2D CreatePaverBlockTexture(int size = 512)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.name = "Proc_PaverBlocks";
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;

            var pixels = new Color[size * size];
            int bw = size / 8;
            int bh = size / 16;
            Color brickA = new Color(0.62f, 0.38f, 0.30f, 1f); // warm terracotta Indian paver
            Color brickB = new Color(0.58f, 0.55f, 0.50f, 1f); // grey concrete paver
            Color brickC = new Color(0.68f, 0.60f, 0.48f, 1f); // sandstone buff paver
            Color grout = new Color(0.28f, 0.26f, 0.23f, 1f);

            for (int y = 0; y < size; y++)
            {
                int row = y / bh;
                int xShift = (row % 2) * (bw / 2);
                int ly = y % bh;
                for (int x = 0; x < size; x++)
                {
                    int xs = (x + xShift) % size;
                    int col = xs / bw;
                    int lx = xs % bw;
                    if (lx < 3 || ly < 3)
                    {
                        pixels[y * size + x] = grout;
                        continue;
                    }
                    int pat = (row * 3 + col * 5) % 4;
                    Color baseCol = pat == 0 ? brickA : (pat == 2 ? brickC : brickB);
                    float u = (float)x / size;
                    float v = (float)y / size;
                    float grain = (Mathf.PerlinNoise(u * 64f + 2f, v * 64f + 5f) - 0.5f) * 0.08f;
                    float vary = (((row * 13 + col * 29) % 5) - 2) * 0.02f;
                    float bevel = (lx < 5 || ly < 5) ? 0.04f : ((lx > bw - 4 || ly > bh - 4) ? -0.045f : 0f);
                    pixels[y * size + x] = new Color(
                        Mathf.Clamp01(baseCol.r + grain + vary + bevel),
                        Mathf.Clamp01(baseCol.g + grain + vary + bevel),
                        Mathf.Clamp01(baseCol.b + grain + vary + bevel), 1f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(true);
            return tex;
        }

        public static Texture2D CreateGrassLawnTexture(int size = 512)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.name = "Proc_LawnGrass";
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;

            var pixels = new Color[size * size];
            Color lush = new Color(0.24f, 0.56f, 0.20f, 1f);
            Color sunlit = new Color(0.36f, 0.68f, 0.24f, 1f);
            Color dry = new Color(0.42f, 0.62f, 0.24f, 1f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float v = (float)y / size;
                    float patch = Mathf.PerlinNoise(u * 7f + 1.2f, v * 7f + 6.4f);
                    float blade = Mathf.PerlinNoise(u * 110f + 3.5f, v * 110f + 9.2f);
                    float fine = Mathf.PerlinNoise(u * 210f + 8.1f, v * 210f + 2.3f);
                    Color c = Color.Lerp(lush, sunlit, Mathf.Clamp01(patch * 1.25f - 0.1f));
                    c = Color.Lerp(c, dry, Mathf.Clamp01((patch - 0.62f) * 2.2f) * 0.45f);
                    float d = (blade - 0.5f) * 0.10f + (fine - 0.5f) * 0.06f;
                    pixels[y * size + x] = new Color(
                        Mathf.Clamp01(c.r + d * 0.8f),
                        Mathf.Clamp01(c.g + d),
                        Mathf.Clamp01(c.b + d * 0.5f), 1f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(true);
            return tex;
        }

        public static Texture2D CreateStuccoWallTexture(int size = 512, bool withPlinth = true)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.name = "Proc_StuccoWall";
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;

            var pixels = new Color[size * size];
            Color cream = new Color(0.90f, 0.85f, 0.75f, 1f);
            Color plinth = new Color(0.58f, 0.34f, 0.25f, 1f);
            for (int y = 0; y < size; y++)
            {
                float ny = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float n1 = Mathf.PerlinNoise(u * 10f + 2f, ny * 10f + 7f);
                    float n2 = Mathf.PerlinNoise(u * 60f + 5f, ny * 60f + 3f);
                    float streak = Mathf.PerlinNoise(u * 26f, ny * 2.5f);
                    Color baseCol = (withPlinth && ny < 0.22f) ? plinth : cream;
                    float dust = Mathf.Clamp01(1f - ny * 3.0f) * 0.07f;
                    float v = (n1 - 0.5f) * 0.07f + (n2 - 0.5f) * 0.045f - Mathf.Clamp01(streak - 0.62f) * 0.08f;
                    pixels[y * size + x] = new Color(
                        Mathf.Clamp01(baseCol.r + v - dust * 0.25f),
                        Mathf.Clamp01(baseCol.g + v - dust * 0.45f),
                        Mathf.Clamp01(baseCol.b + v - dust * 0.75f), 1f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(true);
            return tex;
        }

        public static Texture2D CreateRTOFacadeTexture(int width = 1024, int height = 512)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, true);
            tex.name = "Proc_RTOFacade";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;

            Color wall = new Color(0.91f, 0.87f, 0.78f, 1f);
            Color plinth = new Color(0.58f, 0.34f, 0.24f, 1f);
            Color band = new Color(0.14f, 0.32f, 0.56f, 1f);
            Color chhajja = new Color(0.76f, 0.72f, 0.64f, 1f);
            Color frame = new Color(0.18f, 0.24f, 0.30f, 1f);
            Color mullion = new Color(0.80f, 0.84f, 0.88f, 1f);

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float ny = (float)y / height;
                for (int x = 0; x < width; x++)
                {
                    float u = (float)x / width;
                    float noise = (Mathf.PerlinNoise(u * 28f, ny * 18f) - 0.5f) * 0.04f;
                    Color c = wall;
                    if (ny < 0.16f) c = plinth;
                    else if (ny > 0.90f) c = band;
                    else if (ny > 0.48f && ny < 0.525f) c = chhajja;
                    pixels[y * width + x] = new Color(
                        Mathf.Clamp01(c.r + noise),
                        Mathf.Clamp01(c.g + noise),
                        Mathf.Clamp01(c.b + noise), 1f);
                }
            }
            tex.SetPixels(pixels);

            // Paint 2 rows of 6 architectural windows with reflective sky gradient + sunshades
            for (int row = 0; row < 2; row++)
            {
                int wy = row == 0 ? (int)(height * 0.22f) : (int)(height * 0.58f);
                int wh = (int)(height * 0.20f);
                int ww = (int)(width * 0.095f);
                for (int i = 0; i < 6; i++)
                {
                    int wx = (int)(width * (0.055f + i * 0.155f));
                    for (int py = wy - 6; py < wy + wh + 6; py++)
                    {
                        for (int px = wx - 6; px < wx + ww + 6; px++)
                        {
                            if (px < 0 || px >= width || py < 0 || py >= height) continue;
                            bool isFrame = px < wx || px >= wx + ww || py < wy || py >= wy + wh;
                            bool isMullion = Mathf.Abs(px - (wx + ww / 2)) < 3 || Mathf.Abs(py - (wy + wh / 2)) < 3;
                            if (isFrame) tex.SetPixel(px, py, frame);
                            else if (isMullion) tex.SetPixel(px, py, mullion);
                            else
                            {
                                float gt = (float)(py - wy) / wh;
                                Color gCol = Color.Lerp(new Color(0.12f, 0.22f, 0.36f, 1f), new Color(0.48f, 0.72f, 0.88f, 1f), gt);
                                tex.SetPixel(px, py, gCol);
                            }
                        }
                    }
                    // Chhajja sunshade ledge
                    for (int py = wy + wh + 6; py < wy + wh + 18; py++)
                        for (int px = wx - 12; px < wx + ww + 12; px++)
                            if (px >= 0 && px < width && py >= 0 && py < height)
                                tex.SetPixel(px, py, chhajja);
                }
            }
            tex.Apply(true);
            return tex;
        }

        public static Texture2D CreateChevronTexture(Color colorA, Color colorB, int stripes = 6, int width = 512, int height = 128)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, true);
            tex.name = "Proc_Chevron";
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;
            var pixels = new Color[width * height];
            float period = (float)width / stripes;
            for (int y = 0; y < height; y++)
            {
                float ny = (float)y / height;
                float arrowShift = Mathf.Abs(ny - 0.5f) * 2.0f * (period * 0.42f);
                for (int x = 0; x < width; x++)
                {
                    float phase = ((x + arrowShift) % period) / period;
                    Color baseCol = phase < 0.5f ? colorA : colorB;
                    float noise = (Mathf.PerlinNoise(x * 0.08f, y * 0.08f) - 0.5f) * 0.06f;
                    pixels[y * width + x] = new Color(
                        Mathf.Clamp01(baseCol.r + noise),
                        Mathf.Clamp01(baseCol.g + noise),
                        Mathf.Clamp01(baseCol.b + noise), 1f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(true);
            return tex;
        }

        public static Texture2D CreateDiagonalHazardTexture(Color colorA, Color colorB, int stripes = 6, int width = 512, int height = 128)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, true);
            tex.name = "Proc_HazardStripe";
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;
            var pixels = new Color[width * height];
            float period = (float)width / stripes;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float phase = ((x + y * 0.9f) % period) / period;
                    Color baseCol = phase < 0.5f ? colorA : colorB;
                    float grit = (Mathf.PerlinNoise(x * 0.1f, y * 0.1f) - 0.5f) * 0.07f;
                    pixels[y * width + x] = new Color(
                        Mathf.Clamp01(baseCol.r + grit),
                        Mathf.Clamp01(baseCol.g + grit),
                        Mathf.Clamp01(baseCol.b + grit), 1f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(true);
            return tex;
        }

        public static Texture2D CreateTrackLaneTexture(int size = 512)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.name = "Proc_TrackLane";
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float macro = Mathf.PerlinNoise(u * 4.5f + 2.1f, v * 4.5f + 6.3f);
                    float med = Mathf.PerlinNoise(u * 18f + 5.2f, v * 18f + 1.4f);
                    float fine = Mathf.PerlinNoise(u * 78f + 8.1f, v * 78f + 3.9f);
                    float chip = Mathf.PerlinNoise(u * 185f + 1.9f, v * 185f + 7.2f);

                    // Subtle longitudinal wheel-path polish tracks (makes road look genuinely driven-on!)
                    float tireL = Mathf.Exp(-Mathf.Pow((u - 0.28f) * 8.5f, 2f));
                    float tireR = Mathf.Exp(-Mathf.Pow((u - 0.72f) * 8.5f, 2f));
                    float tireWear = (tireL + tireR) * 0.042f;

                    // Subtle tar seam cracks
                    float crackField = Mathf.Abs(Mathf.PerlinNoise(u * 5f + macro * 0.35f, v * 5f + med * 0.35f) - 0.5f);
                    float crack = (crackField < 0.004f && med > 0.48f) ? -0.08f : 0f;

                    // Aggregate mineral flecks (quartz + dark bitumen)
                    float agg = (chip > 0.77f ? 0.068f : (chip < 0.16f ? -0.04f : 0f))
                              + (fine - 0.5f) * 0.055f;
                    float dust = Mathf.Clamp01((macro - 0.54f) * 1.45f) * 0.055f;
                    float baseVal = 0.125f - tireWear + (macro - 0.5f) * 0.045f + (med - 0.5f) * 0.04f + agg + crack;
                    baseVal = Mathf.Clamp(baseVal, 0.055f, 0.34f);

                    pixels[y * size + x] = new Color(
                        Mathf.Clamp01(baseVal + dust * 0.85f),
                        Mathf.Clamp01(baseVal + dust * 0.62f + 0.004f),
                        Mathf.Clamp01(baseVal + dust * 0.35f + 0.012f), 1f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(true);
            return tex;
        }

        public static Texture2D CreateIronMetalTexture(int size = 512, bool darkCast = false)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.name = darkCast ? "Proc_IronDark" : "Proc_IronGalvanized";
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;

            var pixels = new Color[size * size];
            float baseTone = darkCast ? 0.22f : 0.62f;
            float brushContrast = darkCast ? 0.055f : 0.09f;

            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    // Horizontal brushed steel / rolling mill grain + galvanized zinc spangle
                    float brush = Mathf.PerlinNoise(u * 4f + 1.1f, v * 92f + 3.7f);
                    float spangle = Mathf.PerlinNoise(u * 26f + 7.2f, v * 26f + 4.9f);
                    float rustMask = Mathf.Clamp01((Mathf.PerlinNoise(u * 11f + 5.3f, v * 11f + 2.8f) - 0.67f) * 3.8f);
                    float seam = (x % 128 < 3 || y % 128 < 2) ? -0.09f : 0f;

                    // Subtle rivet bump dots near horizontal seams
                    int rx = x % 64;
                    int ry = y % 128;
                    float rivetDist = Vector2.Distance(new Vector2(rx, ry), new Vector2(32f, 12f));
                    float rivet = rivetDist < 4.5f ? (1f - rivetDist / 4.5f) * 0.14f : 0f;

                    float lum = baseTone + (brush - 0.5f) * brushContrast + (spangle - 0.5f) * 0.065f + seam + rivet;
                    Color ironCol = new Color(lum * 0.96f, lum * 0.99f, lum * 1.04f, 1f);
                    // Subtle warm oxide / outdoor Gujarat weathering specks
                    Color rustCol = darkCast ? new Color(0.36f, 0.20f, 0.12f, 1f) : new Color(0.50f, 0.34f, 0.22f, 1f);
                    Color c = Color.Lerp(ironCol, rustCol, rustMask * (darkCast ? 0.35f : 0.22f));
                    pixels[y * size + x] = new Color(
                        Mathf.Clamp01(c.r),
                        Mathf.Clamp01(c.g),
                        Mathf.Clamp01(c.b), 1f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(true);
            return tex;
        }

        public static Texture2D CreateBarkTexture(int size = 256)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.name = "Proc_Bark";
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 4;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float v = (float)y / size;
                    float ridge = Mathf.PerlinNoise(u * 28f + 1.4f, v * 5f + 2.1f);
                    float fine = Mathf.PerlinNoise(u * 80f, v * 16f);
                    float shade = 0.24f + ridge * 0.18f + (fine - 0.5f) * 0.08f;
                    pixels[y * size + x] = new Color(
                        Mathf.Clamp01(shade * 1.18f),
                        Mathf.Clamp01(shade * 0.88f),
                        Mathf.Clamp01(shade * 0.62f), 1f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(true);
            return tex;
        }

        public static Texture2D CreateNormalMapFromHeight(Texture2D heightTex, float strength = 2.2f)
        {
            int w = heightTex.width;
            int h = heightTex.height;
            Color[] src = heightTex.GetPixels();
            var dst = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                int ym = (y - 1 + h) % h;
                int yp = (y + 1) % h;
                for (int x = 0; x < w; x++)
                {
                    int xm = (x - 1 + w) % w;
                    int xp = (x + 1) % w;

                    float hL = src[y * w + xm].grayscale;
                    float hR = src[y * w + xp].grayscale;
                    float hD = src[ym * w + x].grayscale;
                    float hU = src[yp * w + x].grayscale;

                    Vector3 n = new Vector3((hL - hR) * strength, (hD - hU) * strength, 1f).normalized;
                    dst[y * w + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }

            var norm = new Texture2D(w, h, TextureFormat.RGBA32, true, true);
            norm.name = heightTex.name + "_Normal";
            norm.wrapMode = TextureWrapMode.Repeat;
            norm.filterMode = FilterMode.Trilinear;
            norm.anisoLevel = 8;
            norm.SetPixels(dst);
            norm.Apply(true);
            return norm;
        }

        public static Texture2D CreateGroundDirtGrassTexture(int size = 512)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.name = "Proc_GroundGujarat";
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;

            var pixels = new Color[size * size];
            Color dryGrass = new Color(0.35f, 0.42f, 0.21f, 1f);
            Color warmSoil = new Color(0.55f, 0.45f, 0.31f, 1f);
            Color dustPatch = new Color(0.67f, 0.57f, 0.42f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float v = (float)y / size;
                    float n1 = Mathf.PerlinNoise(u * 5f + 2.1f, v * 5f + 8.3f);
                    float n2 = Mathf.PerlinNoise(u * 22f + 4.4f, v * 22f + 6.7f);
                    float pebble = Mathf.PerlinNoise(u * 120f + 7.2f, v * 120f + 1.9f);
                    Color c = Color.Lerp(warmSoil, dryGrass, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.34f, 0.70f, n1)));
                    c = Color.Lerp(c, dustPatch, Mathf.Clamp01((n2 - 0.58f) * 1.65f) * 0.48f);
                    float p = pebble > 0.80f ? 0.06f : (pebble < 0.16f ? -0.045f : 0f);
                    pixels[y * size + x] = new Color(
                        Mathf.Clamp01(c.r + p),
                        Mathf.Clamp01(c.g + p),
                        Mathf.Clamp01(c.b + p * 0.85f), 1f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(true);
            return tex;
        }

        public static Texture2D CreateKerbStripeTexture(Color colorA, Color colorB, int stripes = 4, int width = 256, int height = 64)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, true);
            tex.name = "Proc_Kerb";
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;

            int stripeW = Mathf.Max(1, width / stripes);
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float ny = (float)y / height;
                float bottomDirt = Mathf.Clamp01(1f - ny * 3.8f) * 0.14f;
                float topFade = Mathf.Clamp01((ny - 0.82f) * 5f) * 0.05f;
                for (int x = 0; x < width; x++)
                {
                    int localX = x % stripeW;
                    bool seam = localX < 2 || localX >= stripeW - 1;
                    bool first = ((x / stripeW) % 2) == 0;
                    Color baseCol = first ? colorA : colorB;
                    float noise = (Mathf.PerlinNoise(x * 0.11f, y * 0.11f) - 0.5f) * 0.10f;
                    float chip = Mathf.PerlinNoise(x * 0.35f + 5f, y * 0.35f + 2f) > 0.82f ? 0.08f : 0f;
                    float mult = seam ? 0.55f : 1f;
                    pixels[y * width + x] = new Color(
                        Mathf.Clamp01((baseCol.r + noise + chip + topFade - bottomDirt * 0.4f) * mult),
                        Mathf.Clamp01((baseCol.g + noise + chip + topFade - bottomDirt * 0.6f) * mult),
                        Mathf.Clamp01((baseCol.b + noise + chip + topFade - bottomDirt * 0.8f) * mult), 1f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(true);
            return tex;
        }

        public static Texture2D CreateSignTexture(Color bgColor, Color borderColor, Color textColor, string headline, string subline = "")
        {
            int w = 1024;
            int h = 512;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.name = "Proc_Sign_" + headline;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 8;

            var pixels = new Color[w * h];
            int border = 22;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool isBorder = x < border || x >= w - border || y < border || y >= h - border;
                    pixels[y * w + x] = isBorder ? borderColor : bgColor;
                }
            }
            tex.SetPixels(pixels);
            DrawSimpleText(tex, headline, w / 2, string.IsNullOrEmpty(subline) ? h / 2 : (int)(h * 0.63f), textColor, 8);
            if (!string.IsNullOrEmpty(subline))
            {
                DrawSimpleText(tex, subline, w / 2, (int)(h * 0.29f), textColor, 6);
            }
            tex.Apply(false);
            return tex;
        }

        public static Texture2D CreateRoadStencilTexture(string label, Color textColor)
        {
            int w = 512;
            int h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.name = "Proc_Stencil_" + label;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 8;
            var px = new Color[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = Color.clear;
            tex.SetPixels(px);
            DrawSimpleText(tex, label, w / 2, h / 2, textColor, 9);
            tex.Apply(false);
            return tex;
        }

        public static Texture2D CreateArrowTexture(Color bgColor, Color arrowColor, int size = 256)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "Proc_RoadArrow";
            tex.wrapMode = TextureWrapMode.Clamp;

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float nx = ((float)x / size) - 0.5f;
                    bool inShaft = ny >= 0.10f && ny <= 0.60f && Mathf.Abs(nx) <= 0.10f;
                    bool inHead = ny >= 0.52f && ny <= 0.90f && Mathf.Abs(nx) <= (0.90f - ny) * 0.78f;
                    pixels[y * size + x] = (inShaft || inHead) ? arrowColor : bgColor;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false);
            return tex;
        }

        public static Texture2D CreateLicensePlateTexture(string plateText = "GJ 01 RT 2026")
        {
            int w = 256;
            int h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.name = "Proc_Plate_GJ01";
            var pixels = new Color[w * h];
            Color white = new Color(0.95f, 0.95f, 0.92f, 1f);
            Color indBlue = new Color(0.08f, 0.25f, 0.65f, 1f);
            Color border = new Color(0.10f, 0.10f, 0.12f, 1f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool isBorder = x < 3 || x >= w - 3 || y < 3 || y >= h - 3;
                    if (isBorder) pixels[y * w + x] = border;
                    else if (x < 28) pixels[y * w + x] = indBlue;
                    else pixels[y * w + x] = white;
                }
            }
            tex.SetPixels(pixels);
            DrawSimpleText(tex, plateText, 140, h / 2, border, 2);
            tex.Apply(false);
            return tex;
        }

        public static Texture2D CreateDashboardDialTexture(int size = 256, bool isRpm = false)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = isRpm ? "Proc_RPMDial" : "Proc_SpeedDial";
            var pixels = new Color[size * size];
            Vector2 c = new Vector2(size * 0.5f, size * 0.5f);
            float outer = size * 0.46f;
            float tickOuter = size * 0.42f;
            float tickInner = size * 0.34f;
            Color bg = new Color(0.07f, 0.08f, 0.10f, 1f);
            Color ring = new Color(0.32f, 0.34f, 0.38f, 1f);
            Color tickCol = new Color(0.92f, 0.94f, 0.98f, 1f);
            Color redCol = new Color(0.92f, 0.22f, 0.18f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), c);
                    if (d > outer) pixels[y * size + x] = Color.clear;
                    else if (d > outer - 5f) pixels[y * size + x] = ring;
                    else pixels[y * size + x] = bg;
                }
            }
            tex.SetPixels(pixels);

            int ticks = isRpm ? 8 : 9;
            float startDeg = 220f;
            float endDeg = -40f;
            for (int i = 0; i <= ticks; i++)
            {
                float t = (float)i / ticks;
                float ang = Mathf.Lerp(startDeg, endDeg, t) * Mathf.Deg2Rad;
                bool red = isRpm && i >= 6;
                Color col = red ? redCol : tickCol;
                for (float r = tickInner; r <= tickOuter; r += 1f)
                {
                    int px = Mathf.RoundToInt(c.x + Mathf.Cos(ang) * r);
                    int py = Mathf.RoundToInt(c.y + Mathf.Sin(ang) * r);
                    for (int oy = -2; oy <= 2; oy++)
                        for (int ox = -2; ox <= 2; ox++)
                            if (px + ox >= 0 && px + ox < size && py + oy >= 0 && py + oy < size)
                                tex.SetPixel(px + ox, py + oy, col);
                }
            }
            DrawSimpleText(tex, isRpm ? "RPM" : "KM/H", size / 2, (int)(size * 0.30f), tickCol, 2);
            tex.Apply(false);
            return tex;
        }

        // Minimal 5x7 bitmap font renderer so signage textures work with zero external fonts
        public static void DrawSimpleText(Texture2D tex, string text, int centerX, int centerY, Color col, int scale)
        {
            if (string.IsNullOrEmpty(text)) return;
            text = text.ToUpperInvariant();
            int charW = 5 * scale;
            int spacing = 1 * scale;
            int totalW = text.Length * (charW + spacing) - spacing;
            int startX = centerX - totalW / 2;
            int startY = centerY - (7 * scale) / 2;

            for (int i = 0; i < text.Length; i++)
            {
                byte[] glyph = GetGlyph5x7(text[i]);
                int gx = startX + i * (charW + spacing);
                for (int row = 0; row < 7; row++)
                {
                    byte bits = glyph[row];
                    for (int bit = 0; bit < 5; bit++)
                    {
                        if ((bits & (1 << (4 - bit))) == 0) continue;
                        for (int sy = 0; sy < scale; sy++)
                        {
                            for (int sx = 0; sx < scale; sx++)
                            {
                                int px = gx + bit * scale + sx;
                                int py = startY + (6 - row) * scale + sy;
                                if (px >= 0 && px < tex.width && py >= 0 && py < tex.height)
                                    tex.SetPixel(px, py, col);
                            }
                        }
                    }
                }
            }
        }

        private static byte[] GetGlyph5x7(char c)
        {
            switch (c)
            {
                case 'A': return new byte[] { 0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 };
                case 'B': return new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x11, 0x11, 0x1E };
                case 'C': return new byte[] { 0x0E, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0E };
                case 'D': return new byte[] { 0x1C, 0x12, 0x11, 0x11, 0x11, 0x12, 0x1C };
                case 'E': return new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F };
                case 'F': return new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x10 };
                case 'G': return new byte[] { 0x0E, 0x11, 0x10, 0x17, 0x11, 0x11, 0x0E };
                case 'H': return new byte[] { 0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 };
                case 'I': return new byte[] { 0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E };
                case 'J': return new byte[] { 0x07, 0x02, 0x02, 0x02, 0x12, 0x12, 0x0C };
                case 'K': return new byte[] { 0x11, 0x12, 0x14, 0x18, 0x14, 0x12, 0x11 };
                case 'L': return new byte[] { 0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x1F };
                case 'M': return new byte[] { 0x11, 0x1B, 0x15, 0x15, 0x11, 0x11, 0x11 };
                case 'N': return new byte[] { 0x11, 0x19, 0x15, 0x13, 0x11, 0x11, 0x11 };
                case 'O': return new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E };
                case 'P': return new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x10, 0x10, 0x10 };
                case 'Q': return new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x15, 0x12, 0x0D };
                case 'R': return new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11 };
                case 'S': return new byte[] { 0x0E, 0x11, 0x10, 0x0E, 0x01, 0x11, 0x0E };
                case 'T': return new byte[] { 0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 };
                case 'U': return new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E };
                case 'V': return new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x0A, 0x04 };
                case 'W': return new byte[] { 0x11, 0x11, 0x11, 0x15, 0x15, 0x1B, 0x11 };
                case 'X': return new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x0A, 0x11, 0x11 };
                case 'Y': return new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x04, 0x04, 0x04 };
                case 'Z': return new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x10, 0x1F };
                case '0': return new byte[] { 0x0E, 0x11, 0x13, 0x15, 0x19, 0x11, 0x0E };
                case '1': return new byte[] { 0x04, 0x0C, 0x04, 0x04, 0x04, 0x04, 0x0E };
                case '2': return new byte[] { 0x0E, 0x11, 0x01, 0x06, 0x08, 0x10, 0x1F };
                case '3': return new byte[] { 0x1E, 0x01, 0x01, 0x0E, 0x01, 0x01, 0x1E };
                case '4': return new byte[] { 0x02, 0x06, 0x0A, 0x12, 0x1F, 0x02, 0x02 };
                case '5': return new byte[] { 0x1F, 0x10, 0x1E, 0x01, 0x01, 0x11, 0x0E };
                case '6': return new byte[] { 0x06, 0x08, 0x10, 0x1E, 0x11, 0x11, 0x0E };
                case '7': return new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x08, 0x08 };
                case '8': return new byte[] { 0x0E, 0x11, 0x11, 0x0E, 0x11, 0x11, 0x0E };
                case '9': return new byte[] { 0x0E, 0x11, 0x11, 0x0F, 0x01, 0x02, 0x0C };
                case '-': return new byte[] { 0x00, 0x00, 0x00, 0x1F, 0x00, 0x00, 0x00 };
                case ':': return new byte[] { 0x00, 0x04, 0x04, 0x00, 0x04, 0x04, 0x00 };
                case '/': return new byte[] { 0x01, 0x02, 0x02, 0x04, 0x08, 0x08, 0x10 };
                case '.': return new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x0C, 0x0C };
                default:  return new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 };
            }
        }
    }
}
