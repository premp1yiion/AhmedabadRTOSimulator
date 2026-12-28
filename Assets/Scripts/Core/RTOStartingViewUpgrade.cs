using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace AhmedabadRTO
{
    /// <summary>
    /// Transforms AhmedabadRTO_TestTrack's actual starting chase view (zero physics/rules changes):
    /// 1. Replaces every ugly green sphere lollipop canopy inside Tree_Neem with organic swaying
    ///    alpha-cutout neem leaf-card sprays!
    /// 2. Upgrades the flat blue-striped CityWindow bands into dark glossy sky-reflective
    ///    architectural windows with subtle mullions & warm glowing evening office/home rooms!
    /// 3. Upgrades the asphalt & dark lane materials with true multi-channel PBR
    ///    (Albedo + Normal + MetallicGloss variable roughness + AO) so the sunset glides across the road!
    /// 4. Adds a local HDR ReflectionProbe right on the starting straight so the car & windows
    ///    reflect the real sky, buildings, and trees!
    /// Runs ONLY on AhmedabadRTO_TestTrack and leaves RealismPack / RulesMap / test rules untouched.
    /// </summary>
    public class RTOStartingViewUpgrade : MonoBehaviour
    {
        private static bool _hooked;

        private readonly List<Transform> _canopies = new List<Transform>();
        private readonly List<Quaternion> _baseRots = new List<Quaternion>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoRun()
        {
            if (!_hooked)
            {
                _hooked = true;
                SceneManager.sceneLoaded += (_, __) => TrySpawn();
            }
            TrySpawn();
        }

        private static void TrySpawn()
        {
            if (SceneManager.GetActiveScene().name != "AhmedabadRTO_TestTrack") return;
            if (FindAnyObjectByType<RTOStartingViewUpgrade>() != null) return;
            new GameObject("RTOStartingViewUpgrade").AddComponent<RTOStartingViewUpgrade>();
        }

        private void Start()
        {
            // Run slightly after RealismPack / EnvironmentVisualUpgrader so nothing overwrites our upgrades!
            Invoke(nameof(ApplyUpgrades), 0.12f);
        }

        private void ApplyUpgrades()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            UpgradeCityWindowsAndFacades(lit);
            UpgradeNeemTreesToLeafCards(lit);
            UpgradeRoadPBR(lit);
            AddStartStraightReflectionProbe();
        }

        private void Update()
        {
            float t = Time.time;
            for (int i = 0; i < _canopies.Count; i++)
            {
                if (_canopies[i] == null) continue;
                float sx = Mathf.Sin(t * 1.1f + i * 0.8f) * 2.0f;
                float sz = Mathf.Cos(t * 0.8f + i * 1.3f) * 2.4f;
                _canopies[i].localRotation = _baseRots[i] * Quaternion.Euler(sx, 0f, sz);
            }
        }

        private void UpgradeCityWindowsAndFacades(Shader lit)
        {
            // Turn those flat bright-blue horizontal stripe bands into realistic architectural glass windows!
            Texture2D winAlbedo, winEmit;
            BuildRealisticWindowTextures(256, out winAlbedo, out winEmit);

            var winMat = new Material(lit) { name = "Mat_ArchCurtainGlass" };
            winMat.SetTexture("_BaseMap", winAlbedo);
            winMat.SetTextureScale("_BaseMap", new Vector2(5f, 1f));
            winMat.SetColor("_BaseColor", Color.white);
            winMat.SetFloat("_Metallic", 0.35f);
            winMat.SetFloat("_Smoothness", 0.94f);
            winMat.SetTexture("_EmissionMap", winEmit);
            winMat.SetTextureScale("_EmissionMap", new Vector2(5f, 1f));
            winMat.EnableKeyword("_EMISSION");
            winMat.SetColor("_EmissionColor", new Color(1.0f, 0.78f, 0.44f) * 1.35f);

            var allRends = FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            for (int i = 0; i < allRends.Length; i++)
            {
                Renderer r = allRends[i];
                if (r == null || r.sharedMaterial == null) continue;
                string mn = r.sharedMaterial.name;
                if (mn.Contains("CityWindow"))
                {
                    r.sharedMaterial = winMat;
                }
            }
        }

        private void UpgradeNeemTreesToLeafCards(Shader lit)
        {
            Texture2D leafTex = ShowcaseTextureFactory.CreateNeemLeafCardTexture(256);
            var leafMat = new Material(lit) { name = "Mat_NeemLeafCard_RTO" };
            leafMat.SetTexture("_BaseMap", leafTex);
            leafMat.SetFloat("_AlphaClip", 1f);
            leafMat.SetFloat("_Cutoff", 0.38f);
            leafMat.SetFloat("_Cull", 0f);
            leafMat.SetFloat("_Smoothness", 0.28f);
            leafMat.EnableKeyword("_ALPHATEST_ON");
            leafMat.renderQueue = 2450;

            var all = FindObjectsByType<Transform>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == null || t.name != "Tree_Neem") continue;
                if (t.Find("LeafCardCanopy") != null) continue;

                float crownY = 3.6f;
                int hiddenSpheres = 0;
                for (int c = 0; c < t.childCount; c++)
                {
                    Transform ch = t.GetChild(c);
                    var mf = ch.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null && mf.sharedMesh.name.Contains("Sphere"))
                    {
                        crownY = Mathf.Max(crownY, ch.localPosition.y);
                        ch.gameObject.SetActive(false); // Hide ugly lollipop green sphere!
                        hiddenSpheres++;
                    }
                }
                if (hiddenSpheres == 0) continue;

                var canopy = new GameObject("LeafCardCanopy").transform;
                canopy.SetParent(t, false);
                canopy.localPosition = new Vector3(0f, crownY - 0.1f, 0f);

                Vector3[] offsets =
                {
                    new Vector3(0f, 0.35f, 0f),
                    new Vector3(1.1f, -0.2f, 0.45f),
                    new Vector3(-1.05f, -0.25f, -0.4f),
                    new Vector3(0.35f, -0.1f, -1.0f),
                    new Vector3(-0.35f, 0.05f, 1.0f)
                };
                for (int k = 0; k < offsets.Length; k++)
                {
                    float sz = 2.8f + (k == 0 ? 0.7f : 0f);
                    MakeLeafQuad(canopy, offsets[k], sz, Quaternion.Euler(14f, k * 42f, 8f), leafMat);
                    MakeLeafQuad(canopy, offsets[k], sz, Quaternion.Euler(-16f, k * 42f + 80f, -6f), leafMat);
                }

                _canopies.Add(canopy);
                _baseRots.Add(canopy.localRotation);
            }
        }

        private void UpgradeRoadPBR(Shader lit)
        {
            var pbr = ShowcaseTextureFactory.CreateShowcaseAsphalt(512);
            var roadMat = new Material(lit) { name = "Mat_RTO_PBR_Road" };
            roadMat.SetColor("_BaseColor", Color.white);
            roadMat.SetTexture("_BaseMap", pbr.albedo);
            roadMat.SetTextureScale("_BaseMap", new Vector2(10f, 10f));
            roadMat.SetTexture("_BumpMap", pbr.normal);
            roadMat.SetTextureScale("_BumpMap", new Vector2(10f, 10f));
            roadMat.SetFloat("_BumpScale", 1.1f);
            roadMat.EnableKeyword("_NORMALMAP");
            roadMat.SetTexture("_MetallicGlossMap", pbr.metallicGloss);
            roadMat.SetTextureScale("_MetallicGlossMap", new Vector2(10f, 10f));
            roadMat.SetFloat("_Smoothness", 1.0f);
            roadMat.EnableKeyword("_METALLICSPECGLOSSMAP");
            roadMat.SetTexture("_OcclusionMap", pbr.occlusion);
            roadMat.SetTextureScale("_OcclusionMap", new Vector2(10f, 10f));
            roadMat.SetFloat("_OcclusionStrength", 1.0f);
            roadMat.EnableKeyword("_OCCLUSIONMAP");

            var allRends = FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            for (int i = 0; i < allRends.Length; i++)
            {
                Renderer r = allRends[i];
                if (r == null || r.sharedMaterial == null) continue;
                string mn = r.sharedMaterial.name;
                if (mn.Contains("Mat_TrackLane") || mn.Contains("Mat_Asphalt"))
                {
                    if (!r.gameObject.name.Contains("Bay") && !r.gameObject.name.Contains("Finish"))
                        r.sharedMaterial = roadMat;
                }
            }
        }

        private void AddStartStraightReflectionProbe()
        {
            if (GameObject.Find("StartStraight_ReflProbe") != null) return;
            var go = new GameObject("StartStraight_ReflProbe");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(-42f, 2.5f, -30f);
            var p = go.AddComponent<ReflectionProbe>();
            p.mode = ReflectionProbeMode.Realtime;
            p.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            p.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            p.resolution = 256;
            p.size = new Vector3(48f, 14f, 26f);
            p.intensity = 1.2f;
            p.hdr = true;
            p.importance = 1;
        }

        private static void MakeLeafQuad(Transform parent, Vector3 pos, float sz, Quaternion rot, Material mat)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.transform.SetParent(parent, false);
            q.transform.localPosition = pos;
            q.transform.localRotation = rot;
            q.transform.localScale = new Vector3(sz, sz * 0.88f, 1f);
            q.GetComponent<Renderer>().sharedMaterial = mat;
            DestroyImmediate(q.GetComponent<Collider>());
        }

        private static void BuildRealisticWindowTextures(int size, out Texture2D albedo, out Texture2D emit)
        {
            albedo = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            emit = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            var apx = new Color[size * size];
            var epx = new Color[size * size];

            const int cols = 8;
            int paneW = size / cols;
            var rng = new System.Random(77);
            bool[] lit = new bool[cols];
            for (int c = 0; c < cols; c++) lit[c] = rng.NextDouble() > 0.62;

            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                bool frameY = y < 14 || y > size - 14;
                for (int x = 0; x < size; x++)
                {
                    int col = x / paneW;
                    int lx = x % paneW;
                    bool mullion = lx < 3 || lx > paneW - 3 || frameY;
                    if (mullion)
                    {
                        apx[y * size + x] = new Color(0.10f, 0.11f, 0.13f, 1f);
                        epx[y * size + x] = Color.black;
                    }
                    else
                    {
                        float grad = Mathf.Lerp(0.05f, 0.14f, v);
                        apx[y * size + x] = new Color(grad * 0.65f, grad * 0.88f, grad * 1.18f, 1f);
                        if (lit[col])
                        {
                            float glow = Mathf.Clamp01(1f - Mathf.Abs(v - 0.45f) * 1.4f);
                            epx[y * size + x] = new Color(1.0f, 0.80f, 0.46f, 1f) * (0.45f + glow * 0.55f);
                        }
                        else
                        {
                            epx[y * size + x] = Color.black;
                        }
                    }
                }
            }
            albedo.SetPixels(apx); albedo.Apply(true);
            emit.SetPixels(epx); emit.Apply(true);
        }
    }
}
