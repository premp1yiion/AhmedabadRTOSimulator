using UnityEngine;

namespace AhmedabadRTO
{
    /// <summary>
    /// Generates a crisp procedural GJ-01 Ahmedabad RTO ADTT track map texture for the HUD minimap.
    /// World coordinates match compoundBoundsXZ: X in [-74, +74], Z in [-56, +56].
    /// </summary>
    public static class MinimapTextureGenerator
    {
        public static Texture2D CreateTrackMinimap(Rect worldBounds, int width = 880, int height = 664)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.name = "Proc_MinimapTrack";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 4;

            Color bg = new Color(0.08f, 0.12f, 0.17f, 0.96f);
            Color apron = new Color(0.13f, 0.17f, 0.23f, 1f);
            Color road = new Color(0.32f, 0.39f, 0.48f, 1f);
            Color connector = new Color(0.24f, 0.30f, 0.38f, 1f);
            Color rampCol = new Color(0.95f, 0.78f, 0.16f, 1f);
            Color parkCol = new Color(0.14f, 0.68f, 0.38f, 1f);
            Color revCol = new Color(0.95f, 0.52f, 0.16f, 1f);
            Color exitCol = new Color(0.92f, 0.25f, 0.22f, 1f);
            Color wallCol = new Color(0.42f, 0.48f, 0.56f, 1f);

            var px = new Color[width * height];
            for (int i = 0; i < px.Length; i++) px[i] = bg;
            tex.SetPixels(px);

            Vector2 ToPx(float wx, float wz)
            {
                float u = Mathf.InverseLerp(worldBounds.xMin, worldBounds.xMax, wx);
                float v = Mathf.InverseLerp(worldBounds.yMin, worldBounds.yMax, wz);
                return new Vector2(u * (width - 1), v * (height - 1));
            }

            // Paved apron fill
            DrawWorldRect(tex, worldBounds, -69f, -48f, 69f, 48f, apron, ToPx);
            // Outer wall border
            DrawWorldLine(tex, -74, -52, 74, -52, 2, wallCol, ToPx);
            DrawWorldLine(tex, -74, 52, 74, 52, 2, wallCol, ToPx);
            DrawWorldLine(tex, -74, -52, -74, 52, 2, wallCol, ToPx);
            DrawWorldLine(tex, 74, -52, 74, 52, 2, wallCol, ToPx);

            // Subtle connector roads matching new RTO sequence:
            // 1.Slope -> 2.Parallel Park -> 3.Figure-8 -> 4.Reverse-S -> 5.Exit
            DrawWorldLine(tex, -3f, -30f, 48f, -30f, 6, connector, ToPx);
            DrawWorldLine(tex, 48f, -30f, 48f, -20f, 6, connector, ToPx);
            DrawWorldLine(tex, 48f, 18f, 20f, 24f, 6, connector, ToPx);
            DrawWorldLine(tex, 20f, 24f, 16f, 20f, 6, connector, ToPx);
            DrawWorldLine(tex, -12f, 8f, -20f, -2f, 6, connector, ToPx);
            DrawWorldLine(tex, -58f, -2f, -58f, 22f, 6, connector, ToPx);

            // Stage 1: Gradient / Slope (South-West heading East)
            DrawWorldLine(tex, -56f, -30f, -40f, -30f, 6, road, ToPx);
            DrawWorldLine(tex, -40f, -30f, -3f, -30f, 8, rampCol, ToPx);
            DrawWorldRect(tex, worldBounds, -57f, -32f, -53f, -28f, new Color(0.22f, 0.72f, 0.98f, 1f), ToPx);

            // Stage 2: Parallel Parking (East side heading North, bay on LEFT!)
            DrawWorldLine(tex, 48f, -20f, 48f, 18f, 6, road, ToPx);
            DrawWorldRect(tex, worldBounds, 42.9f, -1.2f, 45.5f, 5.2f, parkCol, ToPx);

            // Stage 3: Figure-8 rings (North-Center)
            DrawWorldRing(tex, 10.0f, 14.0f, 7.2f, 5, road, ToPx);
            DrawWorldRing(tex, -4.4f, 14.0f, 7.2f, 5, road, ToPx);

            // Stage 4: Reverse-S curve (West-Center heading West)
            Vector2 prev = new Vector2(-20f, -2f);
            for (int i = 1; i <= 24; i++)
            {
                float t = i / 24f;
                float x = Mathf.Lerp(-20f, -58f, t);
                float z = -2f + Mathf.Sin(t * Mathf.PI * 2f) * 5.0f;
                DrawWorldLine(tex, prev.x, prev.y, x, z, 6, revCol, ToPx);
                prev = new Vector2(x, z);
            }

            // Stage 5: Exit finish box (West-North)
            DrawWorldRect(tex, worldBounds, -60.5f, 19.4f, -55.5f, 24.6f, exitCol, ToPx);

            // RTO Control Building footprint (North Center)
            DrawWorldRect(tex, worldBounds, -13f, 36f, 13f, 46f, new Color(0.22f, 0.34f, 0.50f, 1f), ToPx);

            // Crisp baked-in map labels so every stage is crystal clear at a glance!
            void Label(float wx, float wz, string txt, Color col)
            {
                Vector2 p = ToPx(wx, wz);
                ProceduralTextureFactory.DrawSimpleText(tex, txt, Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), col, 3);
            }
            Label(-22f, -40f, "1:SLOPE", new Color(1f, 0.88f, 0.28f));
            Label( 48f, -12f, "2:PARK",  new Color(0.32f, 0.95f, 0.56f));
            Label(  3f,  29f, "3:FIG-8", new Color(0.75f, 0.90f, 1f));
            Label(-39f, -14f, "4:REV-S", new Color(1f, 0.65f, 0.30f));
            Label(-56f,  31f, "5:EXIT",  new Color(1f, 0.42f, 0.42f));
            Label(  0f,  41f, "RTO",     Color.white);

            tex.Apply(false);
            return tex;
        }

        private static void DrawWorldRect(Texture2D tex, Rect bounds, float x0, float z0, float x1, float z1, Color c, System.Func<float, float, Vector2> toPx)
        {
            Vector2 p0 = toPx(x0, z0);
            Vector2 p1 = toPx(x1, z1);
            int ix0 = Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(p0.x, p1.x)), 0, tex.width - 1);
            int ix1 = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(p0.x, p1.x)), 0, tex.width - 1);
            int iy0 = Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(p0.y, p1.y)), 0, tex.height - 1);
            int iy1 = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(p0.y, p1.y)), 0, tex.height - 1);
            for (int y = iy0; y <= iy1; y++)
                for (int x = ix0; x <= ix1; x++)
                    tex.SetPixel(x, y, c);
        }

        private static void DrawWorldLine(Texture2D tex, float x0, float z0, float x1, float z1, int thickness, Color c, System.Func<float, float, Vector2> toPx)
        {
            Vector2 a = toPx(x0, z0);
            Vector2 b = toPx(x1, z1);
            float dist = Vector2.Distance(a, b);
            int steps = Mathf.Max(1, Mathf.CeilToInt(dist));
            int half = thickness / 2;
            for (int i = 0; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(a, b, (float)i / steps);
                int cx = Mathf.RoundToInt(p.x);
                int cy = Mathf.RoundToInt(p.y);
                for (int oy = -half; oy <= half; oy++)
                    for (int ox = -half; ox <= half; ox++)
                    {
                        int px = cx + ox, py = cy + oy;
                        if (px >= 0 && px < tex.width && py >= 0 && py < tex.height)
                            tex.SetPixel(px, py, c);
                    }
            }
        }

        private static void DrawWorldRing(Texture2D tex, float cx, float cz, float r, int thickness, Color c, System.Func<float, float, Vector2> toPx)
        {
            int segs = 40;
            for (int i = 0; i < segs; i++)
            {
                float a0 = (i / (float)segs) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
                DrawWorldLine(tex,
                    cx + Mathf.Cos(a0) * r, cz + Mathf.Sin(a0) * r,
                    cx + Mathf.Cos(a1) * r, cz + Mathf.Sin(a1) * r,
                    thickness, c, toPx);
            }
        }
    }
}
