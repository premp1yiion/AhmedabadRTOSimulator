using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AhmedabadRTO
{
    public enum IRCSignKind
    {
        Stop,               // Red Octagon (Mandatory)
        GiveWay,            // Inverted Red-Bordered Triangle (Mandatory)
        SpeedLimit25,       // Red-Ringed Circle
        SpeedLimit30,       // Red-Ringed Circle
        SpeedLimit50,       // Red-Ringed Circle
        RestrictionEnds,    // White circle + black diagonal slash
        NoHorn,             // Red-Ringed Circle
        NoParking,          // Blue circle + red ring + red slash
        NoOvertaking,       // Red-Ringed Circle
        NoEntry,            // Red circle + white horizontal bar
        OneWay,             // Blue rectangle + white arrow
        KeepLeft,           // Blue circle + white down-left arrow
        SchoolAhead,        // Red-Bordered Warning Triangle
        SchoolZoneStarts,   // Blue rectangle + English/Gujarati
        PedestrianCrossing, // Red-Bordered Warning Triangle
        RoundaboutAhead,    // Red-Bordered Warning Triangle
        SignalAhead,        // Red-Bordered Warning Triangle
        RailwayCrossing,    // Red-Bordered Warning Triangle
        SpeedBreaker,       // Red-Bordered Warning Triangle
        MenAtWork,          // Red-Bordered Warning Triangle
        Hospital,           // Blue Information Rectangle
        Parking             // Blue Information Rectangle
    }

    public class IRCSignMarker : MonoBehaviour
    {
        public IRCSignKind kind;
        public string labelEnglish;
        public string labelGujarati;
    }

    /// <summary>
    /// High-visibility IRC:67-2022 Indian road sign builder designed for crystal-clear reading
    /// from 60–100 m away:
    /// - 512x512 anti-aliased procedural retro-reflective sign faces using Unlit shader
    ///   (never goes muddy/dark when backlit by the sun!)
    /// - Crisp dynamic-font text overlays for STOP, 25, 30, 50, P, H (zero chunky pixel blocks)
    /// - Large highway-grade sign size (~1.85 m) + high-contrast framed English + Gujarati plate
    /// - Real striped Ahmedabad-style pole sleeve (yellow/black reflective bands) + concrete plinth
    /// </summary>
    public static class IRCSignFactory
    {
        private static Shader _lit;
        private static Shader _unlit;
        private static Material _poleMat;
        private static Material _bandYellowMat;
        private static Material _bandBlackMat;
        private static Material _plinthMat;
        private static Material _plateBgMat;
        private static Material _plateBorderMat;
        private static readonly Dictionary<IRCSignKind, Material> _faceCache = new Dictionary<IRCSignKind, Material>();
        private static Font _gujaratiFont;
        private static Font _boldFont;

        private static void EnsureAssets()
        {
            if (_lit == null) _lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (_unlit == null) _unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture") ?? _lit;

            if (_poleMat == null)
            {
                _poleMat = MakeLit(new Color(0.70f, 0.73f, 0.77f), 0.56f, 0.82f);
                _bandYellowMat = MakeLit(new Color(0.98f, 0.80f, 0.08f), 0.36f, 0.05f);
                _bandBlackMat = MakeLit(new Color(0.08f, 0.09f, 0.11f), 0.28f, 0.10f);
                _plinthMat = MakeLit(new Color(0.60f, 0.59f, 0.56f), 0.16f, 0f);
                _plateBgMat = MakeUnlitColor(new Color(0.98f, 0.98f, 0.97f));
                _plateBorderMat = MakeUnlitColor(new Color(0.09f, 0.22f, 0.42f));
            }
            if (_gujaratiFont == null)
            {
                _gujaratiFont = Font.CreateDynamicFontFromOSFont(new[] { "Nirmala UI", "Shruti", "Noto Sans Gujarati", "Arial" }, 48);
                if (_gujaratiFont == null)
                    _gujaratiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
            if (_boldFont == null)
            {
                _boldFont = Font.CreateDynamicFontFromOSFont(new[] { "Arial Black", "Segoe UI Black", "Bahnschrift", "Arial" }, 64);
                if (_boldFont == null) _boldFont = _gujaratiFont;
            }
        }

        private static Material MakeLit(Color c, float smooth, float metal)
        {
            var m = new Material(_lit) { color = c, enableInstancing = true };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            return m;
        }

        private static Material MakeUnlitColor(Color c)
        {
            var m = new Material(_unlit) { color = c, enableInstancing = true };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            return m;
        }

        public static IRCSignMarker SpawnSign(Transform parent, IRCSignKind kind, Vector3 pos, float yawDeg, string eng, string guj, float signScale = 1.55f)
        {
            EnsureAssets();

            var root = new GameObject($"Sign_{kind}");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yawDeg, 0f));

            // Concrete plinth base
            var plinth = CreatePart(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.18f, 0f), new Vector3(0.42f, 0.18f, 0.42f), _plinthMat);
            plinth.name = "Plinth";

            // Thick galvanized steel pole + high-visibility yellow/black reflective stripes near eye level!
            CreatePart(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 1.90f, 0f), new Vector3(0.115f, 1.78f, 0.115f), _poleMat);
            for (int i = 0; i < 4; i++)
            {
                float by = 0.72f + i * 0.24f;
                CreatePart(PrimitiveType.Cylinder, root.transform, new Vector3(0f, by, 0f),
                    new Vector3(0.128f, 0.11f, 0.128f), i % 2 == 0 ? _bandYellowMat : _bandBlackMat);
            }

            float faceY = 3.25f;
            float faceSize = 1.18f * signScale;

            // Dark metallic backing strut (gives solid 3D thickness from side & rear)
            CreatePart(PrimitiveType.Cube, root.transform, new Vector3(0f, faceY, -0.02f),
                new Vector3(faceSize * 0.60f, faceSize * 0.60f, 0.045f), _poleMat);

            // Vivid retro-reflective Unlit IRC:67-2022 sign face (faces local -Z toward driver)
            var face = CreatePart(PrimitiveType.Quad, root.transform, new Vector3(0f, faceY, -0.075f),
                new Vector3(faceSize, faceSize, 1f), GetSignMaterial(kind));
            face.name = "Face";

            // Crisp vector-sharp World-Space text overlay directly on top of sign face for key text signs!
            string faceLabel = GetFaceMainText(kind);
            if (!string.IsNullOrEmpty(faceLabel))
            {
                var fc = new GameObject("FaceTextCanvas", typeof(Canvas));
                fc.transform.SetParent(root.transform, false);
                fc.transform.localPosition = new Vector3(0f, faceY + GetFaceTextOffsetY(kind) * faceSize, -0.095f);
                fc.transform.localRotation = Quaternion.identity;
                var cv = fc.GetComponent<Canvas>();
                cv.renderMode = RenderMode.WorldSpace;
                fc.GetComponent<RectTransform>().sizeDelta = new Vector2(260f, 160f);
                fc.transform.localScale = Vector3.one * (faceSize / 256f);

                Color txtCol = GetFaceTextColor(kind);
                int fSize = kind == IRCSignKind.Stop ? 70
                          : kind == IRCSignKind.GiveWay ? 40
                          : (kind == IRCSignKind.Parking || kind == IRCSignKind.NoParking || kind == IRCSignKind.Hospital) ? 116
                          : 96;
                AddWorldText(fc.transform, faceLabel, Vector2.zero, new Vector2(250f, 150f), fSize, _boldFont, FontStyle.Bold, txtCol);
            }

            // Large high-contrast framed bilingual sub-plate (English + Gujarati)
            float plateY = faceY - faceSize * 0.5f - 0.36f * signScale;
            float plateW = Mathf.Max(1.38f * signScale, 1.80f);
            float plateH = 0.46f * signScale;

            // Blue outer border frame + bright white background
            CreatePart(PrimitiveType.Cube, root.transform, new Vector3(0f, plateY, -0.045f),
                new Vector3(plateW + 0.08f, plateH + 0.08f, 0.045f), _plateBorderMat);
            CreatePart(PrimitiveType.Cube, root.transform, new Vector3(0f, plateY, -0.068f),
                new Vector3(plateW, plateH, 0.025f), _plateBgMat);

            // Razor-sharp English + Gujarati text canvas
            var cGo = new GameObject("SubPlateCanvas", typeof(Canvas));
            cGo.transform.SetParent(root.transform, false);
            cGo.transform.localPosition = new Vector3(0f, plateY, -0.092f);
            cGo.transform.localRotation = Quaternion.identity;
            var cvSub = cGo.GetComponent<Canvas>();
            cvSub.renderMode = RenderMode.WorldSpace;
            cGo.GetComponent<RectTransform>().sizeDelta = new Vector2(360f, 124f);
            cGo.transform.localScale = new Vector3(plateW / 360f, plateH / 124f, 1f);

            AddWorldText(cGo.transform, eng, new Vector2(0f, 24f), new Vector2(344f, 54f), 36, _boldFont, FontStyle.Bold, new Color(0.05f, 0.08f, 0.14f));
            AddWorldText(cGo.transform, guj, new Vector2(0f, -26f), new Vector2(344f, 50f), 34, _gujaratiFont, FontStyle.Bold, new Color(0.08f, 0.24f, 0.52f));

            var marker = root.AddComponent<IRCSignMarker>();
            marker.kind = kind;
            marker.labelEnglish = eng;
            marker.labelGujarati = guj;
            return marker;
        }

        private static GameObject CreatePart(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(t);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Object.Destroy(go.GetComponent<Collider>());
            return go;
        }

        private static string GetFaceMainText(IRCSignKind kind)
        {
            switch (kind)
            {
                case IRCSignKind.Stop: return "STOP";
                case IRCSignKind.GiveWay: return "GIVE\nWAY";
                case IRCSignKind.SpeedLimit25: return "25";
                case IRCSignKind.SpeedLimit30: return "30";
                case IRCSignKind.SpeedLimit50: return "50";
                case IRCSignKind.SchoolZoneStarts: return "25";
                case IRCSignKind.Parking: return "P";
                case IRCSignKind.NoParking: return "P";
                case IRCSignKind.Hospital: return "H";
                default: return null;
            }
        }

        private static float GetFaceTextOffsetY(IRCSignKind kind)
        {
            if (kind == IRCSignKind.GiveWay) return 0.10f;
            if (kind == IRCSignKind.Hospital) return 0.14f;
            return 0f;
        }

        private static Color GetFaceTextColor(IRCSignKind kind)
        {
            switch (kind)
            {
                case IRCSignKind.Stop:
                case IRCSignKind.Parking:
                case IRCSignKind.NoParking:
                case IRCSignKind.Hospital:
                case IRCSignKind.SchoolZoneStarts:
                    return Color.white;
                default:
                    return new Color(0.06f, 0.06f, 0.07f);
            }
        }

        private static void AddWorldText(Transform parent, string text, Vector2 pos, Vector2 box, int size, Font font, FontStyle style, Color col)
        {
            var go = new GameObject("Txt", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = box;
            rt.anchoredPosition = pos;
            var t = go.GetComponent<Text>();
            t.text = text;
            t.font = font;
            t.fontSize = size;
            t.fontStyle = style;
            t.lineSpacing = 0.88f;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = col;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
        }

        private static Material GetSignMaterial(IRCSignKind kind)
        {
            if (_faceCache.TryGetValue(kind, out Material existing)) return existing;
            Texture2D tex = BuildSignTexture(kind);
            var mat = new Material(_unlit) { name = "Mat_IRC_Unlit_" + kind };
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            mat.color = Color.white;
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.45f);
            mat.SetFloat("_Cull", 0f);
            mat.EnableKeyword("_ALPHATEST_ON");
            _faceCache[kind] = mat;
            return mat;
        }

        private static Texture2D BuildSignTexture(IRCSignKind kind)
        {
            const int N = 512;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 16,
                mipMapBias = -0.45f
            };
            Color clear = Color.clear;
            Color red = new Color(0.90f, 0.06f, 0.06f, 1f);
            Color blue = new Color(0.03f, 0.34f, 0.78f, 1f);
            Color white = Color.white;
            Color black = new Color(0.05f, 0.05f, 0.06f, 1f);
            Color yellow = new Color(1.0f, 0.82f, 0.06f, 1f);
            Color green = new Color(0.08f, 0.72f, 0.28f, 1f);
            Color darkGrey = new Color(0.22f, 0.24f, 0.27f, 1f);

            var px = new Color[N * N];
            float c = (N - 1) * 0.5f;

            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    float dx = x - c;
                    float dy = y - c;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    Color col = clear;

                    switch (kind)
                    {
                        case IRCSignKind.Stop:
                        {
                            float oct = Mathf.Max(Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)), (Mathf.Abs(dx) + Mathf.Abs(dy)) * 0.7071f);
                            if (oct < 240f) col = oct > 218f ? white : (oct > 206f ? red : red);
                            if (oct >= 204f && oct <= 220f) col = white;
                            if (oct < 240f && oct > 228f) col = red;
                            break;
                        }
                        case IRCSignKind.GiveWay:
                        {
                            if (y <= 456 && y >= 56)
                            {
                                float ny = (456f - y) / 400f;
                                float half = (1f - ny) * 232f;
                                if (Mathf.Abs(dx) <= half)
                                    col = (y > 410 || Mathf.Abs(dx) > half - 46f) ? red : white;
                            }
                            break;
                        }
                        case IRCSignKind.SpeedLimit25:
                        case IRCSignKind.SpeedLimit30:
                        case IRCSignKind.SpeedLimit50:
                        case IRCSignKind.NoHorn:
                        case IRCSignKind.NoOvertaking:
                        {
                            if (dist < 240f) col = dist > 184f ? red : white;
                            if (dist >= 230f && dist < 240f) col = white; // Crisp outer rim contrast

                            if (kind == IRCSignKind.NoHorn && dist < 182f)
                            {
                                // Clean trumpet horn silhouette + bell + sound wave + bold red slash
                                bool tube = (dy > -18f && dy < 16f && dx > -104f && dx < -10f);
                                bool bell = (dx >= -14f && dx < 86f && Mathf.Abs(dy) < 16f + (dx + 14f) * 0.56f);
                                bool handle = (dx > -76f && dx < -46f && dy < -14f && dy > -52f);
                                if (tube || bell || handle) col = black;
                                if (Mathf.Abs(dx + dy) < 22f && dist < 194f) col = red;
                            }
                            else if (kind == IRCSignKind.NoOvertaking && dist < 182f)
                            {
                                // Two crisp side-by-side car silhouettes
                                bool carL = DrawCarIcon(dx + 64f, dy);
                                bool carR = DrawCarIcon(dx - 64f, dy);
                                if (carL) col = red;
                                if (carR) col = black;
                                if (Mathf.Abs(dx + dy) < 20f && dist < 194f) col = red;
                            }
                            break;
                        }
                        case IRCSignKind.RestrictionEnds:
                        {
                            if (dist < 240f)
                            {
                                col = dist > 218f ? darkGrey : white;
                                // 5 crisp parallel black diagonal lines
                                float band = dx - dy;
                                if (dist < 222f && Mathf.Abs(band) < 38f && (Mathf.Abs(Mathf.Abs(band) - 18f) < 9f || Mathf.Abs(band) < 5f))
                                    col = black;
                            }
                            break;
                        }
                        case IRCSignKind.NoParking:
                        {
                            if (dist < 240f)
                            {
                                col = dist > 186f ? red : blue;
                                if (dist >= 230f && dist < 240f) col = white;
                                // Draw slash ON TOP of blue (text P draws behind/above via crisp canvas)
                                if (Mathf.Abs(dx + dy) < 22f && dist < 198f) col = red;
                            }
                            break;
                        }
                        case IRCSignKind.NoEntry:
                        {
                            if (dist < 240f)
                            {
                                if (dist >= 228f) col = white;
                                else col = (Mathf.Abs(dy) < 36f && Mathf.Abs(dx) < 164f) ? white : red;
                            }
                            break;
                        }
                        case IRCSignKind.KeepLeft:
                        {
                            if (dist < 240f)
                            {
                                col = dist >= 228f ? white : blue;
                                float rotX = (dx + dy) * 0.7071f;
                                float rotY = (-dx + dy) * 0.7071f;
                                if (Mathf.Abs(rotY) < 26f && rotX > -82f && rotX < 118f) col = white;
                                if (rotX <= -28f && rotX > -126f && Mathf.Abs(rotY) < (rotX + 126f) * 0.92f) col = white;
                            }
                            break;
                        }
                        case IRCSignKind.OneWay:
                        case IRCSignKind.Hospital:
                        case IRCSignKind.Parking:
                        case IRCSignKind.SchoolZoneStarts:
                        {
                            if (Mathf.Abs(dx) < 214f && Mathf.Abs(dy) < 236f)
                            {
                                bool border = Mathf.Abs(dx) > 194f || Mathf.Abs(dy) > 216f;
                                col = border ? white : blue;
                                if (!border && kind == IRCSignKind.OneWay)
                                {
                                    if (Mathf.Abs(dx) < 34f && dy > -148f && dy < 72f) col = white;
                                    if (dy >= 40f && dy < 168f && Mathf.Abs(dx) < (168f - dy) * 0.92f) col = white;
                                }
                                else if (!border && kind == IRCSignKind.Hospital)
                                {
                                    // Crisp white square badge + bold Red Cross underneath large "H"
                                    if (Mathf.Abs(dx) < 116f && dy > -176f && dy < -56f) col = white;
                                    if ((Mathf.Abs(dx) < 26f && dy > -162f && dy < -70f) || (Mathf.Abs(dy + 116f) < 26f && Mathf.Abs(dx) < 52f)) col = red;
                                }
                            }
                            break;
                        }
                        default:
                        {
                            // Warning Triangle (IRC:67-2022 bold red border + bright white interior)
                            if (y >= 48 && y <= 464)
                            {
                                float ny = (y - 48f) / 416f;
                                float half = (1f - ny) * 238f;
                                if (Mathf.Abs(dx) <= half)
                                {
                                    col = (y < 96 || Mathf.Abs(dx) > half - 46f) ? red : white;
                                    if (col == white)
                                    {
                                        if (kind == IRCSignKind.SpeedBreaker && y > 116 && y < 224)
                                        {
                                            // Smooth bold arched hump profile
                                            if (dx * dx + (y - 116f) * (y - 116f) < 9200f && Mathf.Abs(dx) < 118f) col = black;
                                            if (y > 116 && y < 130 && Mathf.Abs(dx) < 126f) col = black;
                                        }
                                        else if (kind == IRCSignKind.SignalAhead && Mathf.Abs(dx) < 46f && y > 116 && y < 344)
                                        {
                                            col = black;
                                            if (dx * dx + (y - 294f) * (y - 294f) < 620f) col = red;
                                            else if (dx * dx + (y - 230f) * (y - 230f) < 620f) col = yellow;
                                            else if (dx * dx + (y - 166f) * (y - 166f) < 620f) col = green;
                                        }
                                        else if (kind == IRCSignKind.RailwayCrossing && y > 122 && y < 276)
                                        {
                                            // Bold barrier gate fence icon
                                            bool hBar = Mathf.Abs(dy + 42f) < 14f || Mathf.Abs(dy + 12f) < 14f;
                                            bool posts = Mathf.Abs(dx) < 10f || Mathf.Abs(dx - 52f) < 10f || Mathf.Abs(dx + 52f) < 10f || Mathf.Abs(dx - 92f) < 8f || Mathf.Abs(dx + 92f) < 8f;
                                            if (Mathf.Abs(dx) < 102f && (hBar || posts)) col = black;
                                        }
                                        else if (kind == IRCSignKind.RoundaboutAhead)
                                        {
                                            float rDist = Mathf.Sqrt(dx * dx + (dy + 54f) * (dy + 54f));
                                            if (rDist > 46f && rDist < 78f) col = black;
                                        }
                                        else if (kind == IRCSignKind.PedestrianCrossing && y > 114 && y < 248)
                                        {
                                            if (y < 156 && Mathf.Abs(dx) < 108f && ((x / 28) % 2 == 0)) col = black;
                                            if (DrawPersonIcon(dx, dy + 22f)) col = black;
                                        }
                                        else if (kind == IRCSignKind.SchoolAhead && y > 112 && y < 290)
                                        {
                                            if (DrawPersonIcon(dx + 22f, dy + 44f) || DrawPersonIcon(dx - 30f, dy + 56f)) col = black;
                                        }
                                        else if (kind == IRCSignKind.MenAtWork && y > 112 && y < 286)
                                        {
                                            if (DrawPersonIcon(dx + 18f, dy + 44f)) col = black;
                                            // Dirt mound on right
                                            if ((dx - 44f) * (dx - 44f) + (y - 116f) * (y - 116f) < 2800f && y > 116) col = black;
                                        }
                                    }
                                }
                            }
                            break;
                        }
                    }

                    px[y * N + x] = col;
                }
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        private static bool DrawCarIcon(float x, float y)
        {
            bool body = Mathf.Abs(x) < 42f && y > -48f && y < 12f;
            bool roof = Mathf.Abs(x) < 28f && y >= 10f && y < 44f;
            bool wheel = (Mathf.Abs(x + 22f) < 10f || Mathf.Abs(x - 22f) < 10f) && y > -64f && y < -46f;
            return body || roof || wheel;
        }

        private static bool DrawPersonIcon(float x, float y)
        {
            bool head = x * x + (y - 42f) * (y - 42f) < 260f;
            bool torso = Mathf.Abs(x) < 16f && y > -14f && y < 28f;
            bool legs = (Mathf.Abs(x + 12f - (-y * 0.25f)) < 8f || Mathf.Abs(x - 12f + (-y * 0.25f)) < 8f) && y > -56f && y <= -10f;
            bool arms = Mathf.Abs(y - 12f) < 8f && Mathf.Abs(x) < 34f;
            return head || torso || legs || arms;
        }
    }
}
