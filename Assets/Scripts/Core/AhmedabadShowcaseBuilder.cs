using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace AhmedabadRTO
{
    /// <summary>
    /// Step 2 — 100 m Need-for-Speed-inspired Ahmedabad Gujarat Showcase Stretch!
    /// Builds cleanly along the RulesMap start straight (x = -165, z = -95 .. +5), right where
    /// the player spawns and drives forward immediately on Play.
    /// Zero physics colliders added on driving lanes; zero changes to test rules, scoring,
    /// GJ-01 plates, Gujarati IRC signs, or FPP/parking readability.
    /// </summary>
    public class AhmedabadShowcaseBuilder : MonoBehaviour
    {
        private const float RoadX = -165f;
        private const float StartZ = -96f;
        private const float EndZ = 6f;

        private static bool _hooked;

        private Shader _lit;
        private Shader _unlit;
        private Material _asphaltMat, _concreteMat, _graffitiMat, _puddleMat, _skidMat;
        private Material _fenceMat, _leafMat, _barkMat, _coneMat, _shutterMat;
        private Material _darkGlassMat, _warmWindowMat, _metalMat, _darkMetalMat, _lampGlowMat;
        private Material _autoYellowMat, _autoGreenMat, _rubberMat, _chromeMat;

        private readonly List<Transform> _swayingCanopies = new List<Transform>();
        private readonly List<Quaternion> _baseCanopyRots = new List<Quaternion>();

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
            if (SceneManager.GetActiveScene().name != "RulesMap") return;
            if (FindAnyObjectByType<AhmedabadShowcaseBuilder>() != null) return;
            new GameObject("AhmedabadShowcase_100m").AddComponent<AhmedabadShowcaseBuilder>();
        }

        private void Start()
        {
            _lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");

            BuildMaterials();
            BuildShowcaseRoadSurface();
            BuildKerbsAndDrains();
            BuildUnderpassPortal(); // Dramatic curved-feel 34 m mural portal + open-sky chain-link fence + lamps + probe
            BuildAhmedabadBuildings();
            BuildStreetLampsAndPowerWires();
            BuildNeemTrees();
            BuildParkedGujaratVehicles();
            BuildDistantSkyline();
            BuildStreetReflectionProbes();
        }

        private void Update()
        {
            // Gentle evening breeze sway on neem leaf-card canopies
            float t = Time.time;
            for (int i = 0; i < _swayingCanopies.Count; i++)
            {
                if (_swayingCanopies[i] == null) continue;
                float swayX = Mathf.Sin(t * 1.15f + i * 0.9f) * 2.2f;
                float swayZ = Mathf.Cos(t * 0.85f + i * 1.3f) * 2.8f;
                _swayingCanopies[i].localRotation = _baseCanopyRots[i] * Quaternion.Euler(swayX, 0f, swayZ);
            }
        }

        private void BuildMaterials()
        {
            var asphalt = ShowcaseTextureFactory.CreateShowcaseAsphalt(512);
            _asphaltMat = MakePBR("Show_Asphalt_Mat", asphalt, new Vector2(1.1f, 11f), Color.white, 1.0f, 1.0f);

            var concrete = ShowcaseTextureFactory.CreateStainedConcrete(512);
            _concreteMat = MakePBR("Show_Concrete_Mat", concrete, new Vector2(2f, 1f), Color.white, 1.0f, 1.0f);

            _graffitiMat = new Material(_lit) { name = "Show_Graffiti_Mat" };
            var grafTex = ShowcaseTextureFactory.CreateGraffitiWallTexture(1024, 512);
            _graffitiMat.SetTexture("_BaseMap", grafTex);
            _graffitiMat.SetTexture("_BumpMap", concrete.normal);
            _graffitiMat.SetFloat("_BumpScale", 0.95f);
            _graffitiMat.EnableKeyword("_NORMALMAP");
            _graffitiMat.SetFloat("_Smoothness", 0.24f);
            _graffitiMat.SetTextureScale("_BumpMap", new Vector2(3f, 1.5f));

            _puddleMat = MakeTransparent("Show_WetPuddle_Mat", ShowcaseTextureFactory.CreateWetPuddleDecal(256), new Color(0.10f, 0.12f, 0.16f, 0.86f), 0.97f, 0.35f);
            _skidMat = MakeTransparent("Show_TyreSkid_Mat", ShowcaseTextureFactory.CreateTyreSkidTexture(128, 256), new Color(0.08f, 0.08f, 0.09f, 0.85f), 0.32f, 0f);

            _fenceMat = new Material(_lit) { name = "Show_ChainLink_Mat" };
            _fenceMat.SetTexture("_BaseMap", ShowcaseTextureFactory.CreateChainLinkFenceTexture(256));
            _fenceMat.SetTextureScale("_BaseMap", new Vector2(12f, 1.6f));
            _fenceMat.SetFloat("_AlphaClip", 1f);
            _fenceMat.SetFloat("_Cutoff", 0.45f);
            _fenceMat.SetFloat("_Cull", 0f); // Double-sided
            _fenceMat.SetFloat("_Metallic", 0.72f);
            _fenceMat.SetFloat("_Smoothness", 0.58f);
            _fenceMat.EnableKeyword("_ALPHATEST_ON");
            _fenceMat.renderQueue = 2450;

            _leafMat = new Material(_lit) { name = "Show_NeemLeaf_Mat" };
            _leafMat.SetTexture("_BaseMap", ShowcaseTextureFactory.CreateNeemLeafCardTexture(256));
            _leafMat.SetFloat("_AlphaClip", 1f);
            _leafMat.SetFloat("_Cutoff", 0.40f);
            _leafMat.SetFloat("_Cull", 0f);
            _leafMat.SetFloat("_Smoothness", 0.32f);
            _leafMat.EnableKeyword("_ALPHATEST_ON");
            _leafMat.renderQueue = 2450;

            _barkMat = MakeSolid("Show_Bark_Mat", new Color(0.24f, 0.19f, 0.14f), 0.08f, 0f);
            _metalMat = MakeSolid("Show_Metal_Mat", new Color(0.56f, 0.59f, 0.63f), 0.72f, 0.88f);
            _darkMetalMat = MakeSolid("Show_DarkMetal_Mat", new Color(0.11f, 0.12f, 0.14f), 0.44f, 0.72f);
            _rubberMat = MakeSolid("Show_Rubber_Mat", new Color(0.06f, 0.06f, 0.07f), 0.24f, 0f);
            _chromeMat = MakeSolid("Show_Chrome_Mat", new Color(0.92f, 0.94f, 0.96f), 0.95f, 0.96f);

            _shutterMat = new Material(_lit) { name = "Show_Shutter_Mat" };
            _shutterMat.SetTexture("_BaseMap", ShowcaseTextureFactory.CreateRollingShutterTexture(256));
            _shutterMat.SetFloat("_Metallic", 0.65f);
            _shutterMat.SetFloat("_Smoothness", 0.40f);

            _darkGlassMat = MakeSolid("Show_WindowDark_Mat", new Color(0.04f, 0.06f, 0.10f), 0.94f, 0.35f);

            _warmWindowMat = MakeSolid("Show_WindowWarm_Mat", new Color(1.0f, 0.80f, 0.48f), 0.88f, 0f);
            _warmWindowMat.EnableKeyword("_EMISSION");
            _warmWindowMat.SetColor("_EmissionColor", new Color(1.0f, 0.68f, 0.30f) * 2.1f);

            _lampGlowMat = MakeSolid("Show_LampGlow_Mat", new Color(1.0f, 0.88f, 0.64f), 0.9f, 0f);
            _lampGlowMat.EnableKeyword("_EMISSION");
            _lampGlowMat.SetColor("_EmissionColor", new Color(1.0f, 0.78f, 0.42f) * 4.0f);

            // Soft additive volumetric cone shader fallback
            Shader addShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? _unlit;
            _coneMat = new Material(addShader) { name = "Show_VolCone_Mat" };
            var coneTex = ShowcaseTextureFactory.CreateLightConeTexture(64, 128);
            _coneMat.mainTexture = coneTex;
            if (_coneMat.HasProperty("_BaseMap")) _coneMat.SetTexture("_BaseMap", coneTex);
            if (_coneMat.HasProperty("_BaseColor")) _coneMat.SetColor("_BaseColor", new Color(1.0f, 0.80f, 0.46f, 0.34f));
            _coneMat.SetFloat("_Surface", 1f);
            _coneMat.SetFloat("_Blend", 2f); // Additive
            _coneMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            _coneMat.SetInt("_DstBlend", (int)BlendMode.One);
            _coneMat.SetInt("_ZWrite", 0);
            _coneMat.SetFloat("_Cull", 0f);
            _coneMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _coneMat.renderQueue = 3050;

            _autoYellowMat = MakeSolid("Show_AutoYellow_Mat", new Color(0.96f, 0.76f, 0.08f), 0.78f, 0.15f);
            _autoGreenMat = MakeSolid("Show_AutoGreen_Mat", new Color(0.08f, 0.42f, 0.22f), 0.72f, 0.15f);
        }

        private void BuildShowcaseRoadSurface()
        {
            var root = new GameObject("Road_PBR_And_Decals").transform;
            root.SetParent(transform, false);

            // Ultra-thin PBR asphalt sheen layer (+0.044m: right over road slab 0.040m, cleanly under lane paint top 0.053m!)
            float len = EndZ - StartZ;
            var road = MakeQuad("Asphalt_PBR_Strip", root, new Vector3(RoadX, 0.044f, (StartZ + EndZ) * 0.5f), new Vector3(9.0f, len, 1f), Quaternion.Euler(90f, 0f, 0f), _asphaltMat);
            road.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Glossy wet-road puddles reflecting the sunset sky, mural, lamps & red brake lights!
            Vector3[] puddles =
            {
                new Vector3(RoadX - 1.9f, 0.057f, -68f),
                new Vector3(RoadX + 1.6f, 0.057f, -44f),
                new Vector3(RoadX - 2.3f, 0.057f, -29f),
                new Vector3(RoadX + 0.8f, 0.057f, -8f)
            };
            Vector2[] puddleSizes =
            {
                new Vector2(3.8f, 7.2f),
                new Vector2(4.4f, 8.6f),
                new Vector2(3.2f, 6.4f),
                new Vector2(3.9f, 6.8f)
            };
            for (int i = 0; i < puddles.Length; i++)
            {
                var p = MakeQuad($"WetPuddle_{i}", root, puddles[i], new Vector3(puddleSizes[i].x, puddleSizes[i].y, 1f), Quaternion.Euler(90f, i * 24f - 18f, 0f), _puddleMat);
                p.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            // Rubber tyre skid marks running gracefully through the approach and underpass
            float[] skidZs = { -72f, -54f, -35f, -15f };
            for (int i = 0; i < skidZs.Length; i++)
            {
                float sx = RoadX + (i % 2 == 0 ? -2.2f : -1.5f);
                var s = MakeQuad($"TyreSkid_{i}", root, new Vector3(sx, 0.055f, skidZs[i]), new Vector3(2.1f, 11.5f, 1f), Quaternion.Euler(90f, (i % 2 == 0 ? 4f : -3f), 0f), _skidMat);
                s.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private void BuildKerbsAndDrains()
        {
            var root = new GameObject("Kerbs_And_Drains").transform;
            root.SetParent(transform, false);
            float len = EndZ - StartZ;
            float midZ = (StartZ + EndZ) * 0.5f;

            // Bevelled raised concrete kerbs cleanly flanking the 9m driving surface
            for (int side = -1; side <= 1; side += 2)
            {
                float kx = RoadX + side * 4.82f;
                MakeBox($"KerbBase_{side}", root, new Vector3(kx, 0.10f, midZ), new Vector3(0.46f, 0.20f, len), _concreteMat);
                MakeBox($"KerbLip_{side}", root, new Vector3(kx + side * 0.04f, 0.22f, midZ), new Vector3(0.38f, 0.06f, len), _concreteMat);
                // Sidewalk slab outside kerb
                MakeBox($"Footpath_{side}", root, new Vector3(RoadX + side * 6.55f, 0.12f, midZ), new Vector3(3.0f, 0.24f, len), _concreteMat);
            }

            // Metal stormwater drain grates spaced cleanly along kerb edges
            for (float z = StartZ + 12f; z < EndZ - 6f; z += 18f)
            {
                MakeBox($"DrainGrate_L_{z}", root, new Vector3(RoadX - 4.32f, 0.048f, z), new Vector3(0.45f, 0.02f, 0.95f), _darkMetalMat);
                MakeBox($"DrainGrate_R_{z}", root, new Vector3(RoadX + 4.32f, 0.048f, z), new Vector3(0.45f, 0.02f, 0.95f), _darkMetalMat);
            }
        }

        private void BuildUnderpassPortal()
        {
            // Signature reference-inspired 34 m sunlit mural underpass portal spanning across the showcase straight!
            const float zMin = -56f;
            const float zMax = -22f;
            const float zMid = (zMin + zMax) * 0.5f;
            const float spanLen = zMax - zMin;
            const float deckY = 6.5f;

            var root = new GameObject("Underpass_Portal_Showcase").transform;
            root.SetParent(transform, false);

            // Overhead weathered concrete deck slab + chamfered fascia edge beams
            MakeBox("Portal_Deck", root, new Vector3(RoadX + 0.5f, deckY + 0.45f, zMid), new Vector3(14.8f, 0.9f, spanLen), _concreteMat);
            MakeBox("Portal_Fascia_S", root, new Vector3(RoadX + 0.5f, deckY + 0.35f, zMin - 0.15f), new Vector3(15.2f, 1.15f, 0.4f), _concreteMat);
            MakeBox("Portal_Fascia_N", root, new Vector3(RoadX + 0.5f, deckY + 0.35f, zMax + 0.15f), new Vector3(15.2f, 1.15f, 0.4f), _concreteMat);

            // East-side textured wall with ORIGINAL vibrant Ahmedabad street-art mural catching western sunset!
            MakeBox("MuralWall_Backing", root, new Vector3(RoadX + 6.95f, 3.25f, zMid), new Vector3(0.7f, 6.5f, spanLen), _concreteMat);
            MakeQuad("MuralWall_ArtFace", root, new Vector3(RoadX + 6.56f, 3.15f, zMid), new Vector3(spanLen, 5.8f, 1f), Quaternion.Euler(0f, 90f, 0f), _graffitiMat);

            // Thick concrete support pillars along the sunny West side (leaves golden light slicing into the underpass!)
            for (float z = zMin + 3f; z <= zMax - 2f; z += 10.5f)
            {
                MakeBox($"Pillar_Plinth_{z}", root, new Vector3(RoadX - 6.1f, 0.45f, z), new Vector3(1.15f, 0.9f, 1.15f), _concreteMat);
                MakeCyl($"Pillar_Shaft_{z}", root, new Vector3(RoadX - 6.1f, 3.55f, z), new Vector3(0.76f, 2.95f, 0.76f), _concreteMat);
                MakeBox($"Pillar_Cap_{z}", root, new Vector3(RoadX - 6.1f, 6.22f, z), new Vector3(1.25f, 0.45f, 1.25f), _concreteMat);
            }

            // Open-to-sky Chain-Link Safety Fence along West side parapet
            MakeBox("West_Parapet", root, new Vector3(RoadX - 6.1f, 0.52f, zMid), new Vector3(0.55f, 0.95f, spanLen), _concreteMat);
            MakeQuad("West_ChainLinkFence", root, new Vector3(RoadX - 6.1f, 2.05f, zMid), new Vector3(spanLen, 2.15f, 1f), Quaternion.Euler(0f, -90f, 0f), _fenceMat);
            // Top & mid galvanized fence rails
            MakeBox("FenceRail_Top", root, new Vector3(RoadX - 6.1f, 3.12f, zMid), new Vector3(0.08f, 0.08f, spanLen), _metalMat);
            MakeBox("FenceRail_Mid", root, new Vector3(RoadX - 6.1f, 2.05f, zMid), new Vector3(0.05f, 0.05f, spanLen), _metalMat);

            // Recessed glowing warm LED ceiling strip fixtures + 2 budgeted real point lights
            float[] lampZs = { -50f, -42f, -34f, -26f };
            for (int i = 0; i < lampZs.Length; i++)
            {
                float lz = lampZs[i];
                MakeBox($"CeilingHousing_{i}", root, new Vector3(RoadX + 2.2f, deckY - 0.06f, lz), new Vector3(1.6f, 0.14f, 0.46f), _darkMetalMat);
                MakeBox($"CeilingLED_{i}", root, new Vector3(RoadX + 2.2f, deckY - 0.14f, lz), new Vector3(1.38f, 0.05f, 0.28f), _lampGlowMat);

                if (i == 1 || i == 2) // Strict light budget for crisp 60 FPS
                {
                    var plGo = new GameObject($"Underpass_WarmLight_{i}");
                    plGo.transform.SetParent(root, false);
                    plGo.transform.position = new Vector3(RoadX + 2.0f, deckY - 0.7f, lz);
                    var pl = plGo.AddComponent<Light>();
                    pl.type = LightType.Point;
                    pl.color = new Color(1.0f, 0.76f, 0.42f);
                    pl.intensity = QualitySettings.activeColorSpace == ColorSpace.Linear ? 14f : 3.2f;
                    pl.range = 19f;
                    pl.shadows = LightShadows.None;
                }
            }
        }

        private void BuildAhmedabadBuildings()
        {
            var root = new GameObject("Ahmedabad_Buildings_100m").transform;
            root.SetParent(transform, false);

            Color[] stuccoPalette =
            {
                new Color(0.84f, 0.76f, 0.64f), // warm sandstone
                new Color(0.76f, 0.44f, 0.34f), // terracotta brick plaster
                new Color(0.80f, 0.80f, 0.76f), // pale cream concrete
                new Color(0.68f, 0.74f, 0.76f), // muted blue-grey plaster
                new Color(0.86f, 0.68f, 0.46f)  // ochre Gujarat stucco
            };
            Color[] awningColors =
            {
                new Color(0.78f, 0.18f, 0.14f),
                new Color(0.10f, 0.40f, 0.68f),
                new Color(0.12f, 0.48f, 0.28f),
                new Color(0.86f, 0.56f, 0.12f)
            };

            // Place buildings on BOTH flanks before & after the underpass portal
            float[] zs = { -88f, -72f, -10f, 4f };
            for (int i = 0; i < zs.Length; i++)
            {
                float z = zs[i];
                // East flank (faces west toward golden sunset — gorgeous warm highlights!)
                BuildDetailedBuilding(root, new Vector3(RoadX + 13.8f, 0f, z), -1f, 3 + (i % 2), stuccoPalette[i % stuccoPalette.Length], awningColors[i % awningColors.Length], i * 3 + 1);
                // West flank (faces east — cool shaded contrast!)
                BuildDetailedBuilding(root, new Vector3(RoadX - 13.8f, 0f, z), 1f, 2 + ((i + 1) % 3), stuccoPalette[(i + 2) % stuccoPalette.Length], awningColors[(i + 2) % awningColors.Length], i * 3 + 2);
            }
        }

        private void BuildDetailedBuilding(Transform parent, Vector3 basePos, float faceSignX, int floors, Color wallCol, Color awningCol, int seed)
        {
            var go = new GameObject($"Bldg_{seed}");
            go.transform.SetParent(parent, false);
            go.transform.position = basePos;

            float width = 11.8f;
            float depth = 9.4f;
            float floorH = 3.35f;
            float totalH = floors * floorH;

            Material wallMat = MakeSolid($"BldgWall_{seed}", wallCol, 0.14f, 0f);
            Material trimMat = MakeSolid($"BldgTrim_{seed}", wallCol * 0.82f, 0.16f, 0f);
            Material awningMat = MakeSolid($"BldgAwning_{seed}", awningCol, 0.25f, 0f);

            // Main structure massing + concrete plinth
            MakeBox("Plinth", go.transform, new Vector3(0f, 0.25f, 0f), new Vector3(depth + 0.3f, 0.5f, width + 0.3f), _concreteMat);
            MakeBox("Core", go.transform, new Vector3(0f, totalH * 0.5f + 0.3f, 0f), new Vector3(depth, totalH, width), wallMat);

            float frontX = faceSignX * (depth * 0.5f + 0.06f);

            // Ground-floor recessed corrugated shutters & shop awnings
            for (int b = -1; b <= 1; b++)
            {
                float bz = b * 3.4f;
                MakeBox($"Shutter_{b}", go.transform, new Vector3(frontX, 1.55f, bz), new Vector3(0.14f, 2.55f, 2.55f), _shutterMat);
                var awning = MakeBox($"Awning_{b}", go.transform, new Vector3(frontX + faceSignX * 0.65f, 3.05f, bz), new Vector3(1.35f, 0.12f, 2.75f), awningMat);
                awning.transform.localRotation = Quaternion.Euler(0f, 0f, faceSignX * -14f);
            }

            // Upper floors: chhajja sunshades, recessed windows (mix of dark glass & warm glowing rooms), balcony railings
            var rng = new System.Random(seed * 73);
            for (int f = 1; f < floors; f++)
            {
                float fy = 0.35f + f * floorH;
                // Continuous concrete cornice belt
                MakeBox($"Cornice_{f}", go.transform, new Vector3(frontX + faceSignX * 0.12f, fy, 0f), new Vector3(0.32f, 0.20f, width + 0.3f), trimMat);

                for (int w = -1; w <= 1; w++)
                {
                    float wz = w * 3.4f;
                    bool lit = rng.NextDouble() > 0.58;
                    MakeBox($"WinFrame_{f}_{w}", go.transform, new Vector3(frontX, fy + 1.55f, wz), new Vector3(0.16f, 1.58f, 1.95f), trimMat);
                    MakeBox($"WinGlass_{f}_{w}", go.transform, new Vector3(frontX + faceSignX * 0.06f, fy + 1.55f, wz), new Vector3(0.08f, 1.38f, 1.72f), lit ? _warmWindowMat : _darkGlassMat);
                    // Chhajja sunshade overhang
                    MakeBox($"Chhajja_{f}_{w}", go.transform, new Vector3(frontX + faceSignX * 0.32f, fy + 2.38f, wz), new Vector3(0.62f, 0.10f, 2.25f), trimMat);

                    // Balcony slab + slim rail on middle window bay
                    if (w == 0)
                    {
                        MakeBox($"Balcony_{f}", go.transform, new Vector3(frontX + faceSignX * 0.58f, fy + 0.10f, wz), new Vector3(1.15f, 0.14f, 2.95f), _concreteMat);
                        MakeBox($"RailTop_{f}", go.transform, new Vector3(frontX + faceSignX * 1.10f, fy + 1.05f, wz), new Vector3(0.06f, 0.06f, 2.95f), _darkMetalMat);
                        for (int p = -1; p <= 1; p++)
                            MakeBox($"RailPost_{f}_{p}", go.transform, new Vector3(frontX + faceSignX * 1.10f, fy + 0.58f, wz + p * 1.35f), new Vector3(0.05f, 0.92f, 0.05f), _darkMetalMat);
                    }
                }
            }

            // Roof parapet wall + authentic Sintex-style rooftop water tank + AC compressor unit
            MakeBox("Parapet", go.transform, new Vector3(0f, totalH + 0.72f, 0f), new Vector3(depth + 0.25f, 0.85f, width + 0.25f), trimMat);
            MakeCyl("WaterTank", go.transform, new Vector3(-faceSignX * 1.6f, totalH + 1.85f, 2.1f), new Vector3(1.15f, 0.78f, 1.15f), _darkMetalMat);
            MakeBox("ACUnit", go.transform, new Vector3(frontX + faceSignX * 0.22f, 4.45f, 2.2f), new Vector3(0.38f, 0.56f, 0.78f), _metalMat);
        }

        private void BuildStreetLampsAndPowerWires()
        {
            var root = new GameObject("StreetLamps_And_Wires").transform;
            root.SetParent(transform, false);

            float[] lampZs = { -90f, -72f, -14f, 2f };
            for (int i = 0; i < lampZs.Length; i++)
            {
                float z = lampZs[i];
                float side = (i % 2 == 0) ? -1f : 1f;
                float px = RoadX + side * 5.65f;

                var lamp = new GameObject($"Lamp_{i}").transform;
                lamp.SetParent(root, false);
                lamp.position = new Vector3(px, 0f, z);

                MakeCyl("Pole", lamp, new Vector3(0f, 3.6f, 0f), new Vector3(0.14f, 3.6f, 0.14f), _darkMetalMat);
                var arm = MakeBox("Arm", lamp, new Vector3(-side * 0.95f, 7.15f, 0f), new Vector3(2.0f, 0.10f, 0.12f), _darkMetalMat);
                arm.transform.localRotation = Quaternion.Euler(0f, 0f, side * 8f);
                MakeBox("Head", lamp, new Vector3(-side * 1.90f, 7.22f, 0f), new Vector3(0.55f, 0.14f, 0.30f), _darkMetalMat);
                MakeBox("Bulb", lamp, new Vector3(-side * 1.90f, 7.13f, 0f), new Vector3(0.42f, 0.06f, 0.22f), _lampGlowMat);

                // Soft volumetric additive light cone hanging through the evening haze
                var c1 = MakeQuad("VolConeA", lamp, new Vector3(-side * 1.90f, 3.9f, 0f), new Vector3(4.2f, 6.4f, 1f), Quaternion.identity, _coneMat);
                var c2 = MakeQuad("VolConeB", lamp, new Vector3(-side * 1.90f, 3.9f, 0f), new Vector3(4.2f, 6.4f, 1f), Quaternion.Euler(0f, 90f, 0f), _coneMat);
                c1.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                c2.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

                // Budget only 2 real Point lights on exterior street lamps for smooth 60 FPS
                if (i == 1 || i == 2)
                {
                    var plGo = new GameObject($"LampPoint_{i}");
                    plGo.transform.SetParent(lamp, false);
                    plGo.transform.localPosition = new Vector3(-side * 1.9f, 6.6f, 0f);
                    var pl = plGo.AddComponent<Light>();
                    pl.type = LightType.Point;
                    pl.color = new Color(1.0f, 0.78f, 0.44f);
                    pl.intensity = QualitySettings.activeColorSpace == ColorSpace.Linear ? 16f : 3.4f;
                    pl.range = 20f;
                    pl.shadows = LightShadows.None;
                }
            }

            // Overhead utility poles + sagging catenary power lines crossing along the street
            float[] wireZs = { -84f, -64f, -18f, 4f };
            for (int i = 0; i < wireZs.Length - 1; i++)
            {
                if (i == 1) continue; // Skip across underpass deck
                Vector3 a = new Vector3(RoadX - 6.8f, 7.6f, wireZs[i]);
                Vector3 b = new Vector3(RoadX - 6.8f, 7.6f, wireZs[i + 1]);
                BuildSaggingWire(root, a, b, 0.65f, 8);
                BuildSaggingWire(root, a + new Vector3(0.45f, -0.25f, 0f), b + new Vector3(0.45f, -0.25f, 0f), 0.75f, 8);
            }
        }

        private void BuildSaggingWire(Transform parent, Vector3 a, Vector3 b, float sag, int segs)
        {
            for (int i = 0; i < segs; i++)
            {
                float t0 = (float)i / segs;
                float t1 = (float)(i + 1) / segs;
                Vector3 p0 = Vector3.Lerp(a, b, t0) + Vector3.down * (Mathf.Sin(t0 * Mathf.PI) * sag);
                Vector3 p1 = Vector3.Lerp(a, b, t1) + Vector3.down * (Mathf.Sin(t1 * Mathf.PI) * sag);
                Vector3 mid = (p0 + p1) * 0.5f;
                Vector3 dir = p1 - p0;
                var seg = MakeCyl($"Wire_{i}", parent, mid, new Vector3(0.032f, dir.magnitude * 0.52f, 0.032f), _darkMetalMat);
                seg.transform.up = dir.normalized;
                seg.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private void BuildNeemTrees()
        {
            var root = new GameObject("NeemTrees_LeafCards").transform;
            root.SetParent(transform, false);

            Vector3[] spots =
            {
                new Vector3(RoadX - 7.8f, 0f, -80f),
                new Vector3(RoadX + 7.9f, 0f, -66f),
                new Vector3(RoadX - 7.6f, 0f, -15f),
                new Vector3(RoadX + 8.0f, 0f, -4f)
            };

            for (int i = 0; i < spots.Length; i++)
            {
                var tree = new GameObject($"NeemTree_{i}").transform;
                tree.SetParent(root, false);
                tree.position = spots[i];
                tree.rotation = Quaternion.Euler(0f, i * 67f, 0f);

                // Segmented organic trunk & 2 forked limbs (no straight lollipop stick!)
                var trunk = MakeCyl("Trunk", tree, new Vector3(0f, 1.85f, 0f), new Vector3(0.32f, 1.95f, 0.32f), _barkMat);
                trunk.transform.localRotation = Quaternion.Euler(3f, 0f, 4f);

                var b1 = MakeCyl("Branch1", tree, new Vector3(0.55f, 3.65f, 0.3f), new Vector3(0.18f, 1.25f, 0.18f), _barkMat);
                b1.transform.localRotation = Quaternion.Euler(22f, 0f, -34f);

                var b2 = MakeCyl("Branch2", tree, new Vector3(-0.52f, 3.55f, -0.25f), new Vector3(0.16f, 1.15f, 0.16f), _barkMat);
                b2.transform.localRotation = Quaternion.Euler(-18f, 0f, 36f);

                // Crossed alpha-cutout leaf-card clusters — light filters through organically!
                var canopy = new GameObject("Canopy").transform;
                canopy.SetParent(tree, false);
                canopy.localPosition = new Vector3(0f, 4.75f, 0f);

                Vector3[] offsets =
                {
                    new Vector3(0f, 0.35f, 0f),
                    new Vector3(1.1f, -0.2f, 0.45f),
                    new Vector3(-1.05f, -0.25f, -0.4f),
                    new Vector3(0.3f, -0.1f, -1.05f),
                    new Vector3(-0.35f, 0.05f, 1.05f)
                };
                for (int c = 0; c < offsets.Length; c++)
                {
                    float sz = 2.65f + (c == 0 ? 0.8f : 0f);
                    MakeQuad($"LeafA_{c}", canopy, offsets[c], new Vector3(sz, sz * 0.88f, 1f), Quaternion.Euler(14f, c * 42f, 8f), _leafMat);
                    MakeQuad($"LeafB_{c}", canopy, offsets[c], new Vector3(sz, sz * 0.88f, 1f), Quaternion.Euler(-18f, c * 42f + 78f, -6f), _leafMat);
                }

                _swayingCanopies.Add(canopy);
                _baseCanopyRots.Add(canopy.localRotation);
            }
        }

        private void BuildParkedGujaratVehicles()
        {
            var root = new GameObject("Parked_Gujarat_Vehicles").transform;
            root.SetParent(transform, false);

            // Classic Ahmedabad Yellow-and-Green Auto-Rickshaw parked cleanly on East footpath bay
            BuildAutoRickshaw(root, new Vector3(RoadX + 6.95f, 0.24f, -77f), 180f);
            // Parked commuter scooter on West footpath bay
            BuildScooter(root, new Vector3(RoadX - 6.85f, 0.24f, -69f), 8f);
        }

        private void BuildAutoRickshaw(Transform parent, Vector3 pos, float yaw)
        {
            var go = new GameObject("Parked_AutoRickshaw_GJ01");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            MakeBox("ChassisGreen", go.transform, new Vector3(0f, 0.52f, -0.15f), new Vector3(1.28f, 0.62f, 2.25f), _autoGreenMat);
            MakeBox("UpperYellow", go.transform, new Vector3(0f, 1.05f, -0.25f), new Vector3(1.24f, 0.48f, 1.85f), _autoYellowMat);
            MakeBox("CanopyTop", go.transform, new Vector3(0f, 1.56f, -0.10f), new Vector3(1.30f, 0.22f, 2.15f), _darkMetalMat);
            MakeBox("Windshield", go.transform, new Vector3(0f, 1.18f, 0.88f), new Vector3(1.12f, 0.55f, 0.08f), _darkGlassMat);
            MakeCyl("WheelF", go.transform, new Vector3(0f, 0.23f, 0.92f), new Vector3(0.46f, 0.12f, 0.46f), _rubberMat).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            MakeCyl("WheelRL", go.transform, new Vector3(-0.60f, 0.23f, -0.82f), new Vector3(0.46f, 0.12f, 0.46f), _rubberMat).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            MakeCyl("WheelRR", go.transform, new Vector3(0.60f, 0.23f, -0.82f), new Vector3(0.46f, 0.12f, 0.46f), _rubberMat).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            MakeCyl("Headlight", go.transform, new Vector3(0f, 0.62f, 1.02f), new Vector3(0.20f, 0.06f, 0.20f), _lampGlowMat).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }

        private void BuildScooter(Transform parent, Vector3 pos, float yaw)
        {
            var go = new GameObject("Parked_Scooter");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            Material bodyMat = MakeSolid("Scooter_Mat", new Color(0.76f, 0.14f, 0.16f), 0.82f, 0.35f);
            MakeBox("Body", go.transform, new Vector3(0f, 0.52f, -0.1f), new Vector3(0.48f, 0.44f, 1.48f), bodyMat);
            MakeBox("Apron", go.transform, new Vector3(0f, 0.78f, 0.52f), new Vector3(0.46f, 0.62f, 0.26f), bodyMat);
            MakeBox("Seat", go.transform, new Vector3(0f, 0.78f, -0.22f), new Vector3(0.36f, 0.14f, 0.78f), _rubberMat);
            MakeCyl("Handle", go.transform, new Vector3(0f, 1.08f, 0.46f), new Vector3(0.05f, 0.36f, 0.05f), _chromeMat).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            MakeCyl("WheelF", go.transform, new Vector3(0f, 0.22f, 0.58f), new Vector3(0.42f, 0.09f, 0.42f), _rubberMat).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            MakeCyl("WheelR", go.transform, new Vector3(0f, 0.22f, -0.58f), new Vector3(0.42f, 0.09f, 0.42f), _rubberMat).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }

        private void BuildDistantSkyline()
        {
            var root = new GameObject("Distant_Ahmedabad_Skyline").transform;
            root.SetParent(transform, false);
            Material skyMat = MakeSolid("Skyline_Mat", new Color(0.24f, 0.22f, 0.30f), 0.12f, 0f);
            var rng = new System.Random(42);
            for (int i = 0; i < 18; i++)
            {
                float x = RoadX - 110f + i * 24f + (float)rng.NextDouble() * 8f;
                float z = 240f + (float)rng.NextDouble() * 35f;
                float h = 18f + (float)rng.NextDouble() * 44f;
                float w = 12f + (float)rng.NextDouble() * 14f;
                var b = MakeBox($"SkyBldg_{i}", root, new Vector3(x, h * 0.5f, z), new Vector3(w, h, w), skyMat);
                b.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private void BuildStreetReflectionProbes()
        {
            var root = new GameObject("Showcase_ReflectionProbes").transform;
            root.SetParent(transform, false);

            // Baked-once static probe inside the mural underpass portal + one on the open sunset street
            SpawnStaticProbe(root, "Probe_Underpass", new Vector3(RoadX, 2.2f, -39f), new Vector3(16f, 8f, 38f), 1.35f, true);
            SpawnStaticProbe(root, "Probe_Street_South", new Vector3(RoadX, 2.2f, -76f), new Vector3(24f, 10f, 38f), 1.10f, false);
        }

        private void SpawnStaticProbe(Transform parent, string name, Vector3 pos, Vector3 size, float intensity, bool boxProj)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var p = go.AddComponent<ReflectionProbe>();
            p.mode = ReflectionProbeMode.Realtime;
            p.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            p.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            p.resolution = 128;
            p.size = size;
            p.intensity = intensity;
            p.boxProjection = boxProj;
            p.hdr = true;
            p.importance = 1;
        }

        // --- Material & Geometry Helpers (no colliders!) ---

        private Material MakePBR(string name, ShowcaseTextureFactory.PBRSet pbr, Vector2 tile, Color col, float bumpScale, float occStrength)
        {
            var m = new Material(_lit) { name = name };
            m.SetColor("_BaseColor", col);
            m.SetTexture("_BaseMap", pbr.albedo);
            m.SetTextureScale("_BaseMap", tile);
            m.SetTexture("_BumpMap", pbr.normal);
            m.SetTextureScale("_BumpMap", tile);
            m.SetFloat("_BumpScale", bumpScale);
            m.EnableKeyword("_NORMALMAP");
            m.SetTexture("_MetallicGlossMap", pbr.metallicGloss);
            m.SetTextureScale("_MetallicGlossMap", tile);
            m.SetFloat("_Smoothness", 1.0f); // Driven by MetallicGlossMap alpha channel!
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.SetTexture("_OcclusionMap", pbr.occlusion);
            m.SetTextureScale("_OcclusionMap", tile);
            m.SetFloat("_OcclusionStrength", occStrength);
            m.EnableKeyword("_OCCLUSIONMAP");
            return m;
        }

        private Material MakeSolid(string name, Color col, float smooth, float metal)
        {
            var m = new Material(_lit) { name = name };
            m.color = col;
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            return m;
        }

        private Material MakeTransparent(string name, Texture2D tex, Color col, float smooth, float metal)
        {
            var m = new Material(_lit) { name = name };
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Surface", 1f);
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 2995;
            return m;
        }

        private static GameObject MakeBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Destroy(go.GetComponent<Collider>());
            return go;
        }

        private static GameObject MakeCyl(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Destroy(go.GetComponent<Collider>());
            return go;
        }

        private static GameObject MakeQuad(string name, Transform parent, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Destroy(go.GetComponent<Collider>());
            return go;
        }
    }
}
