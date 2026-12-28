using System.Collections.Generic;
using UnityEngine;

namespace AhmedabadRTO
{
    /// <summary>
    /// Upgrades flat/boxy environment textures at Play time with crisp procedural PBR albedo +
    /// normal maps (foliage leaves, architectural city facades, curtain-wall glass windows,
    /// weathered thermoplastic road paint, wood grain, boosted tarmac/concrete/paver relief,
    /// and a feathered radial contact shadow under the car), AND moves the Parallel Parking
    /// signboard cleanly away from the parking bay so it never touches the car.
    /// Zero scene rebuild required — works immediately on Play!
    /// </summary>
    public class EnvironmentVisualUpgrader : MonoBehaviour
    {
        private static bool _sceneHooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoRun()
        {
            if (!_sceneHooked)
            {
                _sceneHooked = true;
                UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, __) => TrySpawn();
            }
            TrySpawn();
        }

        private static void TrySpawn()
        {
            if (FindAnyObjectByType<VehicleController>() == null) return;
            if (FindAnyObjectByType<EnvironmentVisualUpgrader>() != null) return;
            new GameObject("EnvironmentVisualUpgrader").AddComponent<EnvironmentVisualUpgrader>();
        }

        private void Start()
        {
            // Only adjust hardcoded RTO track sign positions when on the RTO Test Track scene
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "AhmedabadRTO_TestTrack")
                MoveNearbySignboardsClear();
            UpgradeMaterials();
            UpgradeCarContactShadow();
            UpgradeLightingPolish();
        }

        private void MoveNearbySignboardsClear()
        {
            // Push Stage 2 Parallel Parking signboard outward so its right post sits 2.5m clear of the bay curb
            var parkBay = GameObject.Find("Stage2_ParallelParking/ParallelParkingBay");
            if (parkBay != null)
            {
                for (int i = 0; i < parkBay.transform.childCount; i++)
                {
                    Transform child = parkBay.transform.GetChild(i);
                    if (child.name.StartsWith("Sign_STAGE 2"))
                    {
                        child.localPosition = new Vector3(-5.6f, 2.0f, 0f);
                    }
                }
            }

            // Give Stage 1 Slope signboard extra side breathing room too
            var slopeStage = GameObject.Find("Stage1_GradientRamp");
            if (slopeStage != null)
            {
                for (int i = 0; i < slopeStage.transform.childCount; i++)
                {
                    Transform child = slopeStage.transform.GetChild(i);
                    if (child.name.StartsWith("Sign_GRADIENT"))
                    {
                        Vector3 p = child.localPosition;
                        if (p.z > -5.1f) p.z = -5.2f;
                        child.localPosition = p;
                    }
                }
            }
        }

        private void UpgradeMaterials()
        {
            // Build rich reusable procedural PBR texture sets (once!)
            Texture2D leafTex = CreateFoliageLeafTexture(256, out Texture2D leafNrm);
            Texture2D cityWallTex = CreateCityFacadeTexture(256, out Texture2D cityWallNrm);
            Texture2D cityWinTex = CreateCurtainWallWindowTexture(256, out Texture2D cityWinNrm);
            Texture2D paintGritTex = CreateRoadPaintGritTexture(256, out Texture2D paintGritNrm);
            Texture2D woodTex = CreateWoodGrainTexture(256, out Texture2D woodNrm);
            Texture2D microPlasticTex = CreateMicroGrainTexture(128, 0.04f);

            var upgraded = new Dictionary<Material, Material>();
            var renderers = FindObjectsByType<Renderer>(FindObjectsSortMode.None);

            for (int i = 0; i < renderers.Length; i++)
            {
                Material src = renderers[i].sharedMaterial;
                if (src == null) continue;
                string n = src.name;
                bool relevant =
                    n.StartsWith("Mat_Asphalt") || n.StartsWith("Mat_DarkTarmac") ||
                    n.StartsWith("Mat_Concrete") || n.StartsWith("Mat_BarrierConcrete") ||
                    n.StartsWith("Mat_PaverBlocks") || n.StartsWith("Mat_LawnGrass") ||
                    n.StartsWith("Mat_Ground") || n.StartsWith("Mat_Trunk") ||
                    n.StartsWith("Mat_RTOWall") || n.StartsWith("Mat_Kerb") ||
                    n.StartsWith("Mat_Foliage") || n.StartsWith("Mat_CityBldg_") ||
                    n.StartsWith("Mat_CityWindow") || n.StartsWith("Mat_YellowLine") ||
                    n.StartsWith("Mat_WhiteLine") || n.StartsWith("Mat_RedStop") ||
                    n.StartsWith("Mat_Wood") || n.StartsWith("Mat_RTOTrim") ||
                    n.StartsWith("Mat_ConeOrange") || n.StartsWith("Mat_RubberBase") ||
                    n.StartsWith("Mat_Car_MetallicPaint") || n.StartsWith("Mat_Car_TireRubber");
                if (!relevant) continue;

                // Clone material at runtime so Project .mat assets on disk are NEVER dirtied with transient textures
                if (!upgraded.TryGetValue(src, out Material mat))
                {
                    mat = new Material(src) { name = src.name + "_HD" };
                    upgraded[src] = mat;
                }
                else
                {
                    renderers[i].sharedMaterial = mat;
                    continue;
                }
                renderers[i].sharedMaterial = mat;

                // Boost anisotropic sharpness & PBR normal relief on existing baked textures
                if (mat.mainTexture != null) mat.mainTexture.anisoLevel = 16;

                if (n.StartsWith("Mat_Asphalt") || n.StartsWith("Mat_DarkTarmac"))
                {
                    SetFloatSafe(mat, "_BumpScale", n.StartsWith("Mat_Dark") ? 1.50f : 1.38f);
                    SetFloatSafe(mat, "_Smoothness", n.StartsWith("Mat_Dark") ? 0.30f : 0.22f);
                    SetFloatSafe(mat, "_Metallic", 0.03f);
                }
                else if (n.StartsWith("Mat_Concrete") || n.StartsWith("Mat_BarrierConcrete"))
                {
                    SetFloatSafe(mat, "_BumpScale", 1.38f);
                    SetFloatSafe(mat, "_Smoothness", 0.19f);
                }
                else if (n.StartsWith("Mat_PaverBlocks"))
                {
                    SetFloatSafe(mat, "_BumpScale", 1.60f);
                    SetFloatSafe(mat, "_Smoothness", 0.25f);
                }
                else if (n.StartsWith("Mat_LawnGrass") || n.StartsWith("Mat_Ground"))
                {
                    SetFloatSafe(mat, "_BumpScale", 1.30f);
                    SetFloatSafe(mat, "_Smoothness", 0.06f);
                }
                else if (n.StartsWith("Mat_Trunk"))
                {
                    SetFloatSafe(mat, "_BumpScale", 1.45f);
                    SetFloatSafe(mat, "_Smoothness", 0.05f);
                }
                else if (n.StartsWith("Mat_RTOWall"))
                {
                    SetFloatSafe(mat, "_BumpScale", 1.20f);
                    SetFloatSafe(mat, "_Smoothness", 0.14f);
                }
                else if (n.StartsWith("Mat_Kerb"))
                {
                    SetFloatSafe(mat, "_BumpScale", 1.25f);
                    SetFloatSafe(mat, "_Smoothness", 0.20f);
                }
                else if (n.StartsWith("Mat_Foliage"))
                {
                    ApplyTextureSet(mat, leafTex, leafNrm, new Vector2(3.0f, 3.0f), 1.35f, 0.12f, 0f);
                }
                else if (n.StartsWith("Mat_CityBldg_"))
                {
                    ApplyTextureSet(mat, cityWallTex, cityWallNrm, new Vector2(2.0f, 3.0f), 1.10f, 0.24f, 0.08f);
                }
                else if (n.StartsWith("Mat_CityWindow"))
                {
                    ApplyTextureSet(mat, cityWinTex, cityWinNrm, new Vector2(4.0f, 1.0f), 0.70f, 0.88f, 0.62f);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                    mat.color = Color.white;
                }
                else if (n.StartsWith("Mat_YellowLine") || n.StartsWith("Mat_WhiteLine") || n.StartsWith("Mat_RedStop"))
                {
                    // Replace flat sticker paint with weathered thermoplastic grit texture
                    ApplyTextureSet(mat, paintGritTex, paintGritNrm, new Vector2(4.0f, 4.0f), 0.90f, 0.16f, 0f);
                    // Tone down harsh emission on yellow line so it reads like real road paint
                    if (n.StartsWith("Mat_YellowLine") && mat.HasProperty("_EmissionColor"))
                        mat.SetColor("_EmissionColor", new Color(0.18f, 0.14f, 0.02f));
                }
                else if (n.StartsWith("Mat_Wood"))
                {
                    ApplyTextureSet(mat, woodTex, woodNrm, new Vector2(2.0f, 2.0f), 1.15f, 0.18f, 0f);
                }
                else if (n.StartsWith("Mat_RTOTrim"))
                {
                    ApplyTextureSet(mat, cityWallTex, cityWallNrm, new Vector2(2.0f, 1.0f), 0.85f, 0.28f, 0.12f);
                }
                else if (n.StartsWith("Mat_ConeOrange") || n.StartsWith("Mat_RubberBase"))
                {
                    if (mat.mainTexture == null)
                    {
                        mat.mainTexture = microPlasticTex;
                        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", microPlasticTex);
                    }
                    SetFloatSafe(mat, "_Smoothness", n.StartsWith("Mat_Cone") ? 0.34f : 0.18f);
                }
                else if (n.StartsWith("Mat_Car_MetallicPaint"))
                {
                    SetFloatSafe(mat, "_Smoothness", 0.90f);
                    SetFloatSafe(mat, "_Metallic", 0.72f);
                    SetFloatSafe(mat, "_ClearCoatMask", 1.0f);
                    SetFloatSafe(mat, "_ClearCoatSmoothness", 0.96f);
                }
                else if (n.StartsWith("Mat_Car_TireRubber"))
                {
                    if (mat.mainTexture == null)
                    {
                        mat.mainTexture = microPlasticTex;
                        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", microPlasticTex);
                    }
                    SetFloatSafe(mat, "_Smoothness", 0.20f);
                }
            }
        }

        private void UpgradeCarContactShadow()
        {
            var car = FindAnyObjectByType<VehicleController>();
            if (car == null) return;
            Transform cs = car.transform.Find("Body/ContactShadow");
            if (cs == null) return;
            var r = cs.GetComponent<Renderer>();
            if (r == null || r.sharedMaterial == null) return;

            const int N = 128;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false)
            {
                name = "Proc_SoftContactShadow",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[N * N];
            float half = (N - 1) * 0.5f;
            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    float dx = (x - half) / (half * 0.84f);
                    float dy = (y - half) / (half * 0.90f);
                    // Tighter, deeper grounded car-footprint AO shadow (zero hard square edges!)
                    float d = Mathf.Pow(Mathf.Abs(dx), 2.9f) + Mathf.Pow(Mathf.Abs(dy), 3.6f);
                    float alpha = Mathf.Clamp01(1f - Mathf.Pow(Mathf.Clamp01(d), 0.78f));
                    alpha = alpha * alpha * 0.88f;
                    px[y * N + x] = new Color(0.01f, 0.02f, 0.04f, alpha);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);

            Material m = new Material(r.sharedMaterial) { name = "Mat_Car_ContactShadow_HD" };
            m.mainTexture = tex;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            m.color = Color.white;
            r.sharedMaterial = m;
        }

        private void UpgradeLightingPolish()
        {
            // Slightly crisper atmospheric depth & warm sunlit separation
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            RenderSettings.reflectionIntensity = 1.15f;
        }

        // --- Procedural PBR Texture Generators ---

        private static Texture2D CreateFoliageLeafTexture(int size, out Texture2D normalMap)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8
            };
            var heights = new float[size * size];
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float v = (float)y / size;
                    float cluster = Mathf.PerlinNoise(u * 10f + 1.7f, v * 10f + 3.4f);
                    float leaf = Mathf.PerlinNoise(u * 28f + 5.2f, v * 28f + 8.1f);
                    float detail = Mathf.PerlinNoise(u * 62f + 9.4f, v * 62f + 2.2f);
                    float h = cluster * 0.48f + leaf * 0.34f + detail * 0.18f;
                    heights[y * size + x] = h;
                    float shade = Mathf.Lerp(0.58f, 1.18f, h);
                    float warm = (leaf - 0.5f) * 0.12f;
                    px[y * size + x] = new Color(
                        Mathf.Clamp01(shade + warm * 0.9f),
                        Mathf.Clamp01(shade + 0.03f),
                        Mathf.Clamp01(shade - 0.06f), 1f);
                }
            }
            tex.SetPixels(px);
            tex.Apply(true);
            normalMap = BuildNormalMap(heights, size, 2.8f);
            return tex;
        }

        private static Texture2D CreateCityFacadeTexture(int size, out Texture2D normalMap)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8
            };
            var heights = new float[size * size];
            var px = new Color[size * size];
            int cellX = size / 4;
            int cellY = size / 4;
            for (int y = 0; y < size; y++)
            {
                int ly = y % cellY;
                for (int x = 0; x < size; x++)
                {
                    int lx = x % cellX;
                    float u = (float)x / size;
                    float v = (float)y / size;
                    float plaster = Mathf.PerlinNoise(u * 18f + 2.1f, v * 18f + 6.3f);
                    float grain = Mathf.PerlinNoise(u * 72f + 4.4f, v * 72f + 1.9f);
                    bool seam = lx < 2 || ly < 2;
                    bool bevel = (lx == 2 || ly == 2);
                    float h = seam ? 0.18f : (0.55f + (plaster - 0.5f) * 0.28f + (grain - 0.5f) * 0.16f + (bevel ? 0.08f : 0f));
                    heights[y * size + x] = h;
                    float shade = seam ? 0.78f : Mathf.Lerp(0.88f, 1.04f, plaster * 0.7f + grain * 0.3f);
                    if (bevel) shade += 0.04f;
                    px[y * size + x] = new Color(shade, shade, shade, 1f);
                }
            }
            tex.SetPixels(px);
            tex.Apply(true);
            normalMap = BuildNormalMap(heights, size, 2.0f);
            return tex;
        }

        private static Texture2D CreateCurtainWallWindowTexture(int size, out Texture2D normalMap)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8
            };
            var heights = new float[size * size];
            var px = new Color[size * size];
            int cols = 4;
            int pw = size / cols;
            for (int y = 0; y < size; y++)
            {
                float ny = (float)y / size;
                Color glass = Color.Lerp(new Color(0.14f, 0.24f, 0.38f), new Color(0.46f, 0.68f, 0.88f), ny);
                for (int x = 0; x < size; x++)
                {
                    int lx = x % pw;
                    int pane = x / pw;
                    bool mullion = lx < 6 || lx >= pw - 4 || y < 8 || y >= size - 8;
                    if (mullion)
                    {
                        px[y * size + x] = new Color(0.15f, 0.18f, 0.22f, 1f);
                        heights[y * size + x] = 0.85f;
                    }
                    else
                    {
                        float diag = Mathf.Clamp01(1f - Mathf.Abs(((float)lx / pw) - (1f - ny)) * 2.2f) * 0.18f;
                        float tint = (pane % 2 == 0) ? 0.04f : -0.04f;
                        px[y * size + x] = new Color(
                            Mathf.Clamp01(glass.r + diag + tint),
                            Mathf.Clamp01(glass.g + diag + tint),
                            Mathf.Clamp01(glass.b + diag + tint), 1f);
                        heights[y * size + x] = 0.35f;
                    }
                }
            }
            tex.SetPixels(px);
            tex.Apply(true);
            normalMap = BuildNormalMap(heights, size, 2.2f);
            return tex;
        }

        private static Texture2D CreateRoadPaintGritTexture(int size, out Texture2D normalMap)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8
            };
            var heights = new float[size * size];
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float v = (float)y / size;
                    float wear = Mathf.PerlinNoise(u * 9f + 3.1f, v * 9f + 1.4f);
                    float grit = Mathf.PerlinNoise(u * 80f + 5.7f, v * 80f + 8.3f);
                    float h = 0.45f + (grit - 0.5f) * 0.42f + (wear - 0.5f) * 0.18f;
                    heights[y * size + x] = h;
                    float shade = Mathf.Lerp(0.80f, 1.03f, wear * 0.55f + grit * 0.45f);
                    px[y * size + x] = new Color(shade, shade, shade, 1f);
                }
            }
            tex.SetPixels(px);
            tex.Apply(true);
            normalMap = BuildNormalMap(heights, size, 1.9f);
            return tex;
        }

        private static Texture2D CreateWoodGrainTexture(int size, out Texture2D normalMap)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8
            };
            var heights = new float[size * size];
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float v = (float)y / size;
                    float warp = Mathf.PerlinNoise(u * 4f, v * 12f) * 0.4f;
                    float ring = Mathf.Sin((u * 26f + warp * 8f) * Mathf.PI) * 0.5f + 0.5f;
                    float fine = Mathf.PerlinNoise(u * 60f, v * 10f);
                    float h = ring * 0.65f + fine * 0.35f;
                    heights[y * size + x] = h;
                    float shade = Mathf.Lerp(0.76f, 1.12f, h);
                    px[y * size + x] = new Color(shade, shade * 0.96f, shade * 0.90f, 1f);
                }
            }
            tex.SetPixels(px);
            tex.Apply(true);
            normalMap = BuildNormalMap(heights, size, 1.8f);
            return tex;
        }

        private static Texture2D CreateMicroGrainTexture(int size, float amplitude)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[size * size];
            for (int i = 0; i < px.Length; i++)
            {
                float x = (float)(i % size) / size;
                float y = (float)(i / size) / size;
                float n = Mathf.PerlinNoise(x * 36f + 2f, y * 36f + 7f);
                float v = 1f - amplitude + n * amplitude * 2f;
                px[i] = new Color(v, v, v, 1f);
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        private static Texture2D BuildNormalMap(float[] heights, int size, float strength)
        {
            var nrm = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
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

        private static void ApplyTextureSet(Material m, Texture2D albedo, Texture2D normal, Vector2 tiling, float bumpScale, float smoothness, float metallic)
        {
            m.mainTexture = albedo;
            m.mainTextureScale = tiling;
            if (m.HasProperty("_BaseMap"))
            {
                m.SetTexture("_BaseMap", albedo);
                m.SetTextureScale("_BaseMap", tiling);
            }
            if (normal != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", normal);
                m.SetTextureScale("_BumpMap", tiling);
                m.SetFloat("_BumpScale", bumpScale);
                m.EnableKeyword("_NORMALMAP");
            }
            SetFloatSafe(m, "_Smoothness", smoothness);
            SetFloatSafe(m, "_Metallic", metallic);
        }

        private static void SetFloatSafe(Material m, string prop, float val)
        {
            if (m.HasProperty(prop)) m.SetFloat(prop, val);
        }
    }
}
