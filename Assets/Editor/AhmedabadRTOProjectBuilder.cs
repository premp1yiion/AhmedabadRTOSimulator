using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace AhmedabadRTO.Editor
{
    public static class AhmedabadRTOProjectBuilder
    {
        private const string ScenePath = "Assets/Scenes/AhmedabadRTO_TestTrack.unity";
        private const string ConfigPath = "Assets/Config/AhmedabadGJ01TestConfig.asset";

        [MenuItem("RTO Simulator/Build Complete Ahmedabad RTO Scene", false, 1)]
        public static void BuildCompleteScene()
        {
            BuildCompleteSceneInternal(true);
        }

        public static void BuildCompleteSceneSilent()
        {
            BuildCompleteSceneInternal(false);
        }

        private static void BuildCompleteSceneInternal(bool showDialog)
        {
            EnsureFolders();
            SetupUrpAsset();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            // Save & refresh configurable Ahmedabad GJ-01 TestConfigSO asset (new RTO order!)
            var config = AssetDatabase.LoadAssetAtPath<TestConfigSO>(ConfigPath);
            if (config == null)
            {
                config = TestConfigSO.CreateAhmedabadDefault();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }
            else
            {
                config.PopulateAhmedabadDefaults();
                EditorUtility.SetDirty(config);
            }

            // Generate reusable procedural materials & textures
            var mats = CreateEnvironmentMaterials(litShader);

            // Lighting & Gujarat sunlit afternoon atmosphere
            var sunLight = BuildLightingAndSky();

            // Root folders
            var envRoot = new GameObject("Environment_AhmedabadRTO");
            var trackRoot = new GameObject("Track_Geometry");
            var evalRoot = new GameObject("Evaluators_And_Sensors");

            var checkpoints = new List<TrackCheckpoint>();
            var boundarySensors = new List<BoundarySensor>();
            var maneuverDetectors = new List<ManeuverDetector>();

            // Build compound ground, perimeter walls, RTO office building, canopy, trees, CCTV masts, flag
            var envLife = BuildCompoundEnvironment(envRoot.transform, mats, litShader, sunLight);

            // --- EXACT AHMEDABAD RTO ADTT STAGE SEQUENCE ---
            // Stage 1: Gradient / Slope Test (South-West heading East)
            var slopeEval = BuildStage1GradientRamp(trackRoot.transform, mats, litShader, checkpoints, boundarySensors);

            // Stage 2: Parallel Parking Bay (East side heading North, bay on LEFT for authentic RHD India rule!)
            var parkingEval = BuildStage2ParallelParking(trackRoot.transform, mats, litShader, checkpoints, boundarySensors);

            // Stage 3: Figure-8 Track (North-Center, smooth entry & exit outer kerb openings!)
            var fig8Detector = BuildStage3Figure8(trackRoot.transform, mats, litShader, checkpoints, boundarySensors);
            maneuverDetectors.Add(fig8Detector);

            // Stage 4: S-Shaped Reverse Track (West-Center heading West)
            var reverseSDetector = BuildStage4ReverseS(trackRoot.transform, mats, litShader, checkpoints, boundarySensors);
            maneuverDetectors.Add(reverseSDetector);

            // Stage 5: Final Exit Gate + STOP finish box (North-West)
            BuildStage5FinalExit(trackRoot.transform, mats, litShader, checkpoints, boundarySensors);

            // Connecting road lane guide strips & arrows between all 5 stages
            BuildConnectorGuides(trackRoot.transform, mats, litShader);

            // Stage spawn points (indexed by TestStageId enum order: InitialCurve, Figure8, GradientSlope, ParallelParking, ReverseS, FinalExit)
            var spawnsRoot = new GameObject("StageSpawnPoints");
            Transform startSpawn = MakeSpawn(spawnsRoot.transform, "Spawn_Stage1_Slope", new Vector3(-56f, 0.45f, -30f), Quaternion.Euler(0f, 90f, 0f));
            Transform[] stageSpawns =
            {
                startSpawn, // InitialCurve fallback -> Stage 1 Slope
                MakeSpawn(spawnsRoot.transform, "Spawn_Stage3_Figure8", new Vector3(19.5f, 0.45f, 19.5f), Quaternion.Euler(0f, -125f, 0f)),
                startSpawn, // GradientSlope (Stage 1)
                MakeSpawn(spawnsRoot.transform, "Spawn_Stage2_ParallelParking", new Vector3(48f, 0.45f, -12f), Quaternion.Euler(0f, 0f, 0f)),
                MakeSpawn(spawnsRoot.transform, "Spawn_Stage4_ReverseS", new Vector3(-19.5f, 0.45f, -2f), Quaternion.Euler(0f, 90f, 0f)),
                MakeSpawn(spawnsRoot.transform, "Spawn_Stage5_Exit", new Vector3(-58f, 0.45f, 6f), Quaternion.Euler(0f, 0f, 0f))
            };

            // Build RHD Indian Hatchback
            var car = VehicleBuilderHelper.BuildIndianHatchback(
                stageSpawns[0].position, stageSpawns[0].rotation, litShader,
                out Camera[] mirrorCams, out Transform fppAnchor, out DashboardController _);

            // Main Camera & CameraSwitcher
            var camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            var mainCam = camObj.AddComponent<Camera>();
            mainCam.nearClipPlane = 0.2f;
            mainCam.farClipPlane = 260f;
            camObj.AddComponent<AudioListener>();

            var camSwitcher = camObj.AddComponent<CameraSwitcher>();
            camSwitcher.vehicle = car;
            camSwitcher.inputManager = car.inputManager;
            camSwitcher.mainCamera = mainCam;
            camSwitcher.mirrorCameras = mirrorCams;
            camSwitcher.fppAnchor = fppAnchor;
            camSwitcher.currentMode = CameraViewMode.ThirdPerson;
            camObj.transform.position = stageSpawns[0].position + new Vector3(-5.5f, 2.8f, -4.5f);
            camObj.transform.LookAt(stageSpawns[0].position + new Vector3(0f, 0.9f, 0f));

            // Core Managers
            var violationMgr = evalRoot.AddComponent<ViolationManager>();
            violationMgr.config = config;
            var resultsMgr = evalRoot.AddComponent<ResultsManager>();
            var testMgr = evalRoot.AddComponent<TestManager>();
            var testEval = evalRoot.AddComponent<TestEvaluator>();

            testMgr.testConfig = config;
            testMgr.vehicle = car;
            testMgr.inputManager = car.inputManager;
            testMgr.violationManager = violationMgr;
            testMgr.testEvaluator = testEval;
            testMgr.resultsManager = resultsMgr;
            testMgr.startSpawnPoint = stageSpawns[0];
            testMgr.stageSpawnPoints = stageSpawns;

            testEval.config = config;
            testEval.testManager = testMgr;
            testEval.violationManager = violationMgr;
            testEval.vehicle = car;
            testEval.checkpoints = checkpoints.ToArray();
            testEval.boundarySensors = boundarySensors.ToArray();
            testEval.parkingEvaluator = parkingEval;
            testEval.slopeEvaluator = slopeEval;
            testEval.maneuverDetectors = maneuverDetectors.ToArray();

            // Animated 3D objective guide ring + floating diamond marker
            var guideObj = new GameObject("ObjectiveGuideVisuals");
            guideObj.transform.SetParent(evalRoot.transform, false);
            var guide = guideObj.AddComponent<TrackGuideVisuals>();
            guide.testManager = testMgr;
            var guideMat = VehicleBuilderHelper.MakeEmissiveMat("Mat_GuideCyan", litShader, new Color(0.18f, 0.85f, 1f));
            guideMat.SetColor("_EmissionColor", new Color(0.18f, 0.85f, 1f) * 2.2f);
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "GuideRing"; ring.transform.SetParent(guideObj.transform, false);
            ring.GetComponent<Renderer>().sharedMaterial = guideMat;
            Object.DestroyImmediate(ring.GetComponent<Collider>());
            var diamond = GameObject.CreatePrimitive(PrimitiveType.Cube);
            diamond.name = "GuideDiamond"; diamond.transform.SetParent(guideObj.transform, false);
            diamond.transform.localScale = new Vector3(0.65f, 0.65f, 0.65f);
            diamond.GetComponent<Renderer>().sharedMaterial = guideMat;
            Object.DestroyImmediate(diamond.GetComponent<Collider>());
            guide.ringVisual = ring.transform;
            guide.floatingMarker = diamond.transform;

            // Build Complete Professional UI Canvas
            BuildSimulatorUI(testMgr, testEval, violationMgr, resultsMgr, car, camSwitcher, parkingEval, slopeEval, envLife);

            // EventSystem
            var es = new GameObject("EventSystem");
            es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterSceneInBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[Ahmedabad RTO Simulator] Scene built successfully at " + ScenePath);
            if (showDialog && !Application.isBatchMode)
            {
                EditorUtility.DisplayDialog("Ahmedabad RTO Simulator Ready",
                    "Complete 3D Ahmedabad RTO driving test scene built successfully!\n\n" +
                    "Press PLAY to test:\n" +
                    "• W/A/S/D or Arrows: Drive\n" +
                    "• Space: Handbrake toggle\n" +
                    "• B: Seatbelt   |   Z / X: Left / Right Indicator\n" +
                    "• V: Cycle Camera (TPP / FPP / Hood / Top-Down)\n" +
                    "• Q / E / R: Gear Down / Up / Reverse\n" +
                    "• C / Shift: Clutch (Manual mode)   |   I: Ignition", "Let's Drive");
            }
        }

        private static void EnsureFolders()
        {
            string[] dirs = { "Assets/Scenes", "Assets/Config", "Assets/Materials", "Assets/Models" };
            foreach (var d in dirs)
            {
                if (!AssetDatabase.IsValidFolder(d))
                {
                    string[] parts = d.Split('/');
                    AssetDatabase.CreateFolder(parts[0], parts[1]);
                }
            }
        }

        private static void SetupUrpAsset()
        {
            const string rendererPath = "Assets/Config/RTO_URPRenderer.asset";
            const string pipelinePath = "Assets/Config/RTO_URPPipeline.asset";

            var existingPipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            if (existingPipeline != null)
            {
                existingPipeline.renderScale = 1.0f;
                existingPipeline.msaaSampleCount = 4;
                existingPipeline.shadowDistance = 120f;
                existingPipeline.mainLightShadowmapResolution = 4096;
                EditorUtility.SetDirty(existingPipeline);
                GraphicsSettings.defaultRenderPipeline = existingPipeline;
                QualitySettings.renderPipeline = existingPipeline;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                QualitySettings.globalTextureMipmapLimit = 0;
                QualitySettings.antiAliasing = 4;
                return;
            }

            var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(rendererData, rendererPath);
            var urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
            urpAsset.renderScale = 1.0f;
            urpAsset.shadowDistance = 120f;
            urpAsset.msaaSampleCount = 4;
            urpAsset.mainLightShadowmapResolution = 4096;
            AssetDatabase.CreateAsset(urpAsset, pipelinePath);
            GraphicsSettings.defaultRenderPipeline = urpAsset;
            QualitySettings.renderPipeline = urpAsset;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            QualitySettings.globalTextureMipmapLimit = 0;
            QualitySettings.antiAliasing = 4;
        }

        private struct EnvMats
        {
            public Material asphalt, darkLane, concrete, paver, ground, lawn, kerbYB, kerbRW;
            public Material yellowLine, whiteLine, redLine;
            public Material buildingWall, buildingTrim, rtoFacade, metal, ironBorder, poleRed, poleSensor;
            public Material foliage, foliageAlt, trunk, wood, guardRail;
            public Material barrierConcrete, chevronYB, chevronRW, speedBreaker, rubber, coneOrange, studAmber, studWhite;
        }

        private static EnvMats CreateEnvironmentMaterials(Shader litShader)
        {
            var m = new EnvMats();
            var asphaltRaw = ProceduralTextureFactory.CreateAsphaltTexture(1024);
            var laneRaw = ProceduralTextureFactory.CreateTrackLaneTexture(1024);
            var ironGalvRaw = ProceduralTextureFactory.CreateIronMetalTexture(512, false);
            var ironDarkRaw = ProceduralTextureFactory.CreateIronMetalTexture(512, true);
            var concreteRaw = ProceduralTextureFactory.CreateConcreteTexture(1024);
            var paverRaw = ProceduralTextureFactory.CreatePaverBlockTexture(512);
            var groundRaw = ProceduralTextureFactory.CreateGroundDirtGrassTexture(1024);
            var lawnRaw = ProceduralTextureFactory.CreateGrassLawnTexture(512);
            var stuccoRaw = ProceduralTextureFactory.CreateStuccoWallTexture(512, true);
            var kerbYBRaw = ProceduralTextureFactory.CreateKerbStripeTexture(new Color(0.95f, 0.78f, 0.12f), new Color(0.11f, 0.11f, 0.12f), 4, 256, 64);
            var kerbRWRaw = ProceduralTextureFactory.CreateKerbStripeTexture(new Color(0.84f, 0.16f, 0.14f), new Color(0.94f, 0.94f, 0.92f), 4, 256, 64);
            var barkRaw = ProceduralTextureFactory.CreateBarkTexture(256);

            var asphaltTex = SaveTex(asphaltRaw, "Assets/Materials/Tex_Asphalt.png");
            var asphaltNrm = SaveNormalTex(ProceduralTextureFactory.CreateNormalMapFromHeight(asphaltRaw, 2.8f), "Assets/Materials/Tex_Asphalt_N.png");
            var laneTex = SaveTex(laneRaw, "Assets/Materials/Tex_TrackLane.png");
            var laneNrm = SaveNormalTex(ProceduralTextureFactory.CreateNormalMapFromHeight(laneRaw, 3.0f), "Assets/Materials/Tex_TrackLane_N.png");
            var ironGalvTex = SaveTex(ironGalvRaw, "Assets/Materials/Tex_IronGalv.png");
            var ironGalvNrm = SaveNormalTex(ProceduralTextureFactory.CreateNormalMapFromHeight(ironGalvRaw, 2.4f), "Assets/Materials/Tex_IronGalv_N.png");
            var ironDarkTex = SaveTex(ironDarkRaw, "Assets/Materials/Tex_IronDark.png");
            var ironDarkNrm = SaveNormalTex(ProceduralTextureFactory.CreateNormalMapFromHeight(ironDarkRaw, 2.8f), "Assets/Materials/Tex_IronDark_N.png");
            var concreteTex = SaveTex(concreteRaw, "Assets/Materials/Tex_Concrete.png");
            var concreteNrm = SaveNormalTex(ProceduralTextureFactory.CreateNormalMapFromHeight(concreteRaw, 2.2f), "Assets/Materials/Tex_Concrete_N.png");
            var paverTex = SaveTex(paverRaw, "Assets/Materials/Tex_Pavers.png");
            var paverNrm = SaveNormalTex(ProceduralTextureFactory.CreateNormalMapFromHeight(paverRaw, 3.2f), "Assets/Materials/Tex_Pavers_N.png");
            var groundTex = SaveTex(groundRaw, "Assets/Materials/Tex_Ground.png");
            var groundNrm = SaveNormalTex(ProceduralTextureFactory.CreateNormalMapFromHeight(groundRaw, 1.9f), "Assets/Materials/Tex_Ground_N.png");
            var lawnTex = SaveTex(lawnRaw, "Assets/Materials/Tex_Lawn.png");
            var lawnNrm = SaveNormalTex(ProceduralTextureFactory.CreateNormalMapFromHeight(lawnRaw, 1.5f), "Assets/Materials/Tex_Lawn_N.png");
            var stuccoTex = SaveTex(stuccoRaw, "Assets/Materials/Tex_StuccoWall.png");
            var stuccoNrm = SaveNormalTex(ProceduralTextureFactory.CreateNormalMapFromHeight(stuccoRaw, 1.8f), "Assets/Materials/Tex_StuccoWall_N.png");
            var kerbYBTex = SaveTex(kerbYBRaw, "Assets/Materials/Tex_KerbYB.png");
            var kerbYBNrm = SaveNormalTex(ProceduralTextureFactory.CreateNormalMapFromHeight(kerbYBRaw, 2.0f), "Assets/Materials/Tex_KerbYB_N.png");
            var kerbRWTex = SaveTex(kerbRWRaw, "Assets/Materials/Tex_KerbRW.png");
            var kerbRWNrm = SaveNormalTex(ProceduralTextureFactory.CreateNormalMapFromHeight(kerbRWRaw, 2.0f), "Assets/Materials/Tex_KerbRW_N.png");
            var barkTex = SaveTex(barkRaw, "Assets/Materials/Tex_Bark.png");
            var barkNrm = SaveNormalTex(ProceduralTextureFactory.CreateNormalMapFromHeight(barkRaw, 2.8f), "Assets/Materials/Tex_Bark_N.png");
            var facadeTex = SaveTex(ProceduralTextureFactory.CreateRTOFacadeTexture(1024, 512), "Assets/Materials/Tex_RTOFacade.png");
            var chevYBTex = SaveTex(ProceduralTextureFactory.CreateChevronTexture(new Color(0.96f, 0.78f, 0.10f), new Color(0.10f, 0.10f, 0.11f), 4, 512, 128), "Assets/Materials/Tex_ChevronYB.png");
            var chevRWTex = SaveTex(ProceduralTextureFactory.CreateDiagonalHazardTexture(new Color(0.86f, 0.16f, 0.14f), new Color(0.95f, 0.95f, 0.93f), 6, 512, 128), "Assets/Materials/Tex_ChevronRW.png");
            var speedBreakerTex = SaveTex(ProceduralTextureFactory.CreateDiagonalHazardTexture(new Color(0.96f, 0.78f, 0.10f), new Color(0.12f, 0.12f, 0.13f), 8, 512, 128), "Assets/Materials/Tex_SpeedBreaker.png");

            m.asphalt = MakeTiledMat("Mat_Asphalt", litShader, asphaltTex, new Vector2(14f, 10f), 0.18f, asphaltNrm, 0.95f);
            m.asphalt.color = new Color(0.95f, 0.93f, 0.90f, 1f);
            if (m.asphalt.HasProperty("_BaseColor")) m.asphalt.SetColor("_BaseColor", m.asphalt.color);
            m.darkLane = MakeTiledMat("Mat_DarkTarmacLane", litShader, laneTex, new Vector2(3f, 5f), 0.28f, laneNrm, 1.05f);
            m.darkLane.color = Color.white;
            if (m.darkLane.HasProperty("_BaseColor")) m.darkLane.SetColor("_BaseColor", Color.white);
            m.concrete = MakeTiledMat("Mat_Concrete", litShader, concreteTex, new Vector2(4f, 4f), 0.20f, concreteNrm, 0.90f);
            m.paver = MakeTiledMat("Mat_PaverBlocks", litShader, paverTex, new Vector2(4f, 2f), 0.22f, paverNrm, 1.1f);
            m.ground = MakeTiledMat("Mat_Ground", litShader, groundTex, new Vector2(16f, 12f), 0.08f, groundNrm, 0.80f);
            m.lawn = MakeTiledMat("Mat_LawnGrass", litShader, lawnTex, new Vector2(5f, 3f), 0.08f, lawnNrm, 0.65f);
            m.kerbYB = MakeTiledMat("Mat_KerbYB", litShader, kerbYBTex, new Vector2(2f, 1f), 0.18f, kerbYBNrm, 0.75f);
            m.kerbRW = MakeTiledMat("Mat_KerbRW", litShader, kerbRWTex, new Vector2(2f, 1f), 0.18f, kerbRWNrm, 0.75f);
            m.buildingWall = MakeTiledMat("Mat_RTOWall", litShader, stuccoTex, new Vector2(6f, 1f), 0.12f, stuccoNrm, 0.65f);
            m.rtoFacade = MakeTiledMat("Mat_RTOFacade", litShader, facadeTex, Vector2.one, 0.24f);
            m.barrierConcrete = MakeTiledMat("Mat_BarrierConcrete", litShader, concreteTex, new Vector2(2f, 1f), 0.16f, concreteNrm, 0.85f);
            m.barrierConcrete.color = new Color(0.84f, 0.82f, 0.78f, 1f);
            if (m.barrierConcrete.HasProperty("_BaseColor")) m.barrierConcrete.SetColor("_BaseColor", m.barrierConcrete.color);
            m.chevronYB = MakeTiledMat("Mat_ChevronYB", litShader, chevYBTex, new Vector2(1f, 1f), 0.28f);
            m.chevronRW = MakeTiledMat("Mat_ChevronRW", litShader, chevRWTex, new Vector2(1f, 1f), 0.28f);
            m.speedBreaker = MakeTiledMat("Mat_SpeedBreaker", litShader, speedBreakerTex, new Vector2(1f, 1f), 0.22f);
            m.trunk = MakeTiledMat("Mat_Trunk", litShader, barkTex, new Vector2(2f, 2f), 0.06f, barkNrm, 1.0f);

            m.yellowLine = VehicleBuilderHelper.MakeEmissiveMat("Mat_YellowLine", litShader, new Color(0.96f, 0.80f, 0.14f));
            m.whiteLine = VehicleBuilderHelper.MakeMat("Mat_WhiteLine", litShader, new Color(0.94f, 0.94f, 0.92f), 0.16f, 0f);
            m.redLine = VehicleBuilderHelper.MakeMat("Mat_RedStop", litShader, new Color(0.84f, 0.18f, 0.14f), 0.18f, 0f);
            m.buildingTrim = VehicleBuilderHelper.MakeMat("Mat_RTOTrim", litShader, new Color(0.14f, 0.32f, 0.56f), 0.28f, 0.1f);
            m.metal = MakeTiledMat("Mat_Metal", litShader, ironGalvTex, new Vector2(1f, 3f), 0.56f, ironGalvNrm, 0.85f);
            if (m.metal.HasProperty("_Metallic")) m.metal.SetFloat("_Metallic", 0.78f);
            m.ironBorder = MakeTiledMat("Mat_IronBorder", litShader, ironDarkTex, new Vector2(4f, 1f), 0.44f, ironDarkNrm, 1.05f);
            if (m.ironBorder.HasProperty("_Metallic")) m.ironBorder.SetFloat("_Metallic", 0.72f);
            m.poleRed = VehicleBuilderHelper.MakeMat("Mat_PoleRed", litShader, new Color(0.88f, 0.24f, 0.12f), 0.3f, 0.1f);
            m.poleSensor = VehicleBuilderHelper.MakeEmissiveMat("Mat_SensorPole", litShader, new Color(0.98f, 0.52f, 0.08f));
            m.foliage = VehicleBuilderHelper.MakeMat("Mat_Foliage", litShader, new Color(0.22f, 0.44f, 0.18f), 0.08f, 0f);
            m.foliageAlt = VehicleBuilderHelper.MakeMat("Mat_FoliageAlt", litShader, new Color(0.29f, 0.52f, 0.22f), 0.10f, 0f);
            m.wood = VehicleBuilderHelper.MakeMat("Mat_Wood", litShader, new Color(0.55f, 0.40f, 0.25f), 0.15f, 0f);
            m.guardRail = MakeTiledMat("Mat_GuardRail", litShader, ironGalvTex, new Vector2(4f, 1f), 0.58f, ironGalvNrm, 0.95f);
            if (m.guardRail.HasProperty("_Metallic")) m.guardRail.SetFloat("_Metallic", 0.82f);
            m.rubber = VehicleBuilderHelper.MakeMat("Mat_RubberBase", litShader, new Color(0.10f, 0.10f, 0.11f), 0.16f, 0f);
            m.coneOrange = VehicleBuilderHelper.MakeMat("Mat_ConeOrange", litShader, new Color(0.95f, 0.36f, 0.06f), 0.36f, 0f);
            m.studAmber = VehicleBuilderHelper.MakeEmissiveMat("Mat_RoadStudAmber", litShader, new Color(1f, 0.72f, 0.12f));
            m.studAmber.SetColor("_EmissionColor", new Color(1f, 0.68f, 0.08f) * 1.6f);
            m.studWhite = VehicleBuilderHelper.MakeEmissiveMat("Mat_RoadStudWhite", litShader, new Color(0.92f, 0.96f, 1f));
            m.studWhite.SetColor("_EmissionColor", new Color(0.85f, 0.92f, 1f) * 1.4f);
            return m;
        }

        private static Texture2D SaveNormalTex(Texture2D tex, string path)
        {
            byte[] png = tex.EncodeToPNG();
            System.IO.File.WriteAllBytes(path, png);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.maxTextureSize = 2048;
                importer.anisoLevel = 8;
                importer.filterMode = FilterMode.Trilinear;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D SaveTex(Texture2D tex, string path)
        {
            byte[] png = tex.EncodeToPNG();
            System.IO.File.WriteAllBytes(path, png);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.maxTextureSize = 2048;
                importer.anisoLevel = 8;
                importer.filterMode = FilterMode.Trilinear;
                bool isCrispUI = path.Contains("Sign") || path.Contains("Minimap") || path.Contains("Plate") || path.Contains("Dial") || path.Contains("Stencil");
                importer.textureCompression = isCrispUI ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
                if (isCrispUI) importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material MakeTiledMat(string name, Shader shader, Texture2D tex, Vector2 tiling, float smooth, Texture2D normalMap = null, float bumpScale = 0.85f)
        {
            var m = VehicleBuilderHelper.MakeMat(name, shader, Color.white, smooth, 0f);
            if (tex != null)
            {
                m.mainTexture = tex;
                m.mainTextureScale = tiling;
                if (m.HasProperty("_BaseMap"))
                {
                    m.SetTexture("_BaseMap", tex);
                    m.SetTextureScale("_BaseMap", tiling);
                }
            }
            if (normalMap != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", normalMap);
                m.SetTextureScale("_BumpMap", tiling);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", bumpScale);
                m.EnableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Light BuildLightingAndSky()
        {
            // Custom crisp azure Dr. Driving daylight skybox (replaces dull grey default horizon!)
            const string skyPath = "Assets/Materials/Sky_DrDriving.mat";
            var skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                var skyMat = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
                if (skyMat == null)
                {
                    skyMat = new Material(skyShader) { name = "Sky_DrDriving" };
                    AssetDatabase.CreateAsset(skyMat, skyPath);
                }
                if (skyMat.HasProperty("_SunDisk")) skyMat.SetFloat("_SunDisk", 2f);
                if (skyMat.HasProperty("_SunSize")) skyMat.SetFloat("_SunSize", 0.042f);
                if (skyMat.HasProperty("_SunSizeConvergence")) skyMat.SetFloat("_SunSizeConvergence", 6.5f);
                if (skyMat.HasProperty("_AtmosphereThickness")) skyMat.SetFloat("_AtmosphereThickness", 0.68f);
                if (skyMat.HasProperty("_SkyTint")) skyMat.SetColor("_SkyTint", new Color(0.32f, 0.64f, 0.98f, 1f));
                if (skyMat.HasProperty("_GroundColor")) skyMat.SetColor("_GroundColor", new Color(0.46f, 0.62f, 0.38f, 1f));
                if (skyMat.HasProperty("_Exposure")) skyMat.SetFloat("_Exposure", 1.28f);
                EditorUtility.SetDirty(skyMat);
                RenderSettings.skybox = skyMat;
            }

            var sunObj = new GameObject("Directional Light_GujaratSun");
            var sun = sunObj.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.96f, 0.88f);
            sun.intensity = 1.75f;
            sun.shadows = LightShadows.Soft;
            sunObj.transform.rotation = Quaternion.Euler(50f, -36f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.80f, 1.0f);
            RenderSettings.ambientEquatorColor = new Color(0.76f, 0.84f, 0.90f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.44f, 0.26f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.70f, 0.85f, 0.98f);
            RenderSettings.fogDensity = 0.0012f;
            DynamicGI.UpdateEnvironment();

            // Global Post-Processing Volume (ACES + vibrant ColorAdjustments + subtle Bloom + light Vignette)
            var volObj = new GameObject("GlobalVolume_Graphics");
            var vol = volObj.AddComponent<Volume>();
            vol.isGlobal = true;
            const string volPath = "Assets/Config/RTO_VolumeProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(volPath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, volPath);
            }
            if (!profile.TryGet<Tonemapping>(out var tm)) tm = profile.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.ACES);
            if (!profile.TryGet<ColorAdjustments>(out var ca)) ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.20f);
            ca.contrast.Override(16f);
            ca.saturation.Override(24f);
            if (!profile.TryGet<Bloom>(out var bloom)) bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.15f);
            bloom.intensity.Override(0.22f);
            if (!profile.TryGet<Vignette>(out var vig)) vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.11f);
            vig.smoothness.Override(0.45f);
            EditorUtility.SetDirty(profile);
            vol.sharedProfile = profile;
            return sun;
        }

        private static EnvironmentLifeController BuildCompoundEnvironment(Transform root, EnvMats mats, Shader litShader, Light sunLight)
        {
            // Wide manicured sunlit emerald park ground (Dr. Driving green-vs-slate road contrast!)
            var ground = CreateSlab("Compound_Ground", root, new Vector3(0f, -0.05f, 0f), new Vector3(280f, 0.1f, 240f), mats.lawn, true);
            ground.tag = "Ground";

            // Clean lush compound grass base (actual dark tarmac lanes sit crisply on top!)
            var apron = CreateSlab("Compound_LawnBase", root, new Vector3(0f, -0.002f, 0f), new Vector3(146f, 0.02f, 102f), mats.lawn, true);
            apron.tag = "Ground";

            // Surrounding colorful Ahmedabad city skyline & bright white sky clouds (frames the whole world!)
            BuildCitySkyline(root, mats, litShader);
            BuildSkyClouds(root, litShader);

            // Perimeter walls (textured Gujarat compound wall with coping cap & concrete pilasters)
            BuildPerimeterWall(root, new Vector3(0f, 0f, 52f), 148f, 0f, mats);
            BuildPerimeterWall(root, new Vector3(0f, 0f, -52f), 148f, 0f, mats);
            BuildPerimeterWall(root, new Vector3(74f, 0f, 0f), 104f, 90f, mats);
            BuildPerimeterWall(root, new Vector3(-74f, 0f, 0f), 104f, 90f, mats);

            // Ahmedabad RTO Inspection Building & Control Office (North-Center overlooking whole ADTT track)
            var bldg = new GameObject("RTO_OfficeBuilding");
            bldg.transform.SetParent(root, false);
            bldg.transform.position = new Vector3(0f, 0f, 41f);
            CreateSlab("OfficeMain", bldg.transform, new Vector3(0f, 2.8f, 0f), new Vector3(26f, 5.6f, 9.5f), mats.buildingWall, true);
            // Architectural glass window facade quad on South (track-facing) and North sides
            var facFront = GameObject.CreatePrimitive(PrimitiveType.Quad);
            facFront.name = "OfficeFacade_Front"; facFront.transform.SetParent(bldg.transform, false);
            facFront.transform.localPosition = new Vector3(0f, 2.8f, -4.78f);
            facFront.transform.localScale = new Vector3(25.8f, 5.5f, 1f);
            facFront.GetComponent<Renderer>().sharedMaterial = mats.rtoFacade;
            Object.DestroyImmediate(facFront.GetComponent<Collider>());
            var facRear = GameObject.CreatePrimitive(PrimitiveType.Quad);
            facRear.name = "OfficeFacade_Rear"; facRear.transform.SetParent(bldg.transform, false);
            facRear.transform.localPosition = new Vector3(0f, 2.8f, 4.78f);
            facRear.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            facRear.transform.localScale = new Vector3(25.8f, 5.5f, 1f);
            facRear.GetComponent<Renderer>().sharedMaterial = mats.rtoFacade;
            Object.DestroyImmediate(facRear.GetComponent<Collider>());

            CreateSlab("OfficeParapet", bldg.transform, new Vector3(0f, 5.85f, 0f), new Vector3(26.8f, 0.55f, 10.3f), mats.buildingTrim, false);
            CreateSlab("WaitingCanopy", bldg.transform, new Vector3(0f, 3.2f, -6.2f), new Vector3(18.5f, 0.28f, 4.6f), mats.buildingTrim, false);
            for (int i = -2; i <= 2; i += 2)
                CreateSlab($"CanopyPillar_{i}", bldg.transform, new Vector3(i * 4f, 1.6f, -8.1f), new Vector3(0.28f, 3.2f, 0.28f), mats.metal, true);
            // Entrance steps
            CreateSlab("OfficeStep_1", bldg.transform, new Vector3(0f, 0.12f, -5.3f), new Vector3(8.5f, 0.24f, 1.1f), mats.concrete, false);
            CreateSlab("OfficeStep_2", bldg.transform, new Vector3(0f, 0.26f, -4.95f), new Vector3(8.0f, 0.28f, 0.65f), mats.concrete, false);

            CreateSignBoard(bldg.transform, new Vector3(0f, 4.75f, -4.98f), Quaternion.identity, new Vector2(9.2f, 2.1f),
                new Color(0.08f, 0.24f, 0.52f), Color.white, Color.white, "AHMEDABAD RTO", "GJ-01 ADTT TRACK", litShader, false);

            // Interlocking paver-block walkway, safety bollards & manicured green lawns in front of RTO Office
            CreateSlab("OfficeWalkway", bldg.transform, new Vector3(0f, 0.03f, -7.2f), new Vector3(28f, 0.06f, 5.4f), mats.paver, false);
            CreateSlab("OfficeWalkwayCurb", bldg.transform, new Vector3(0f, 0.08f, -9.95f), new Vector3(28.2f, 0.16f, 0.24f), mats.kerbYB, false);
            for (int bx = -12; bx <= 12; bx += 4)
                CreateConcreteBollard(bldg.transform, new Vector3(bx, 0f, -9.5f), mats);
            CreateSlab("OfficeLawn_L", bldg.transform, new Vector3(-20f, 0.05f, -6.5f), new Vector3(11.4f, 0.10f, 6.4f), mats.lawn, false);
            CreateSlab("OfficeLawn_R", bldg.transform, new Vector3( 20f, 0.05f, -6.5f), new Vector3(11.4f, 0.10f, 6.4f), mats.lawn, false);
            CreateSlab("OfficeLawnBorder_L", bldg.transform, new Vector3(-20f, 0.08f, -9.75f), new Vector3(11.8f, 0.16f, 0.24f), mats.concrete, false);
            CreateSlab("OfficeLawnBorder_R", bldg.transform, new Vector3( 20f, 0.08f, -9.75f), new Vector3(11.8f, 0.16f, 0.24f), mats.concrete, false);

            // Security guard booth near South-West start approach
            var booth = new GameObject("RTO_SecurityBooth");
            booth.transform.SetParent(root, false);
            booth.transform.position = new Vector3(-63f, 0f, -38f);
            CreateSlab("BoothBody", booth.transform, new Vector3(0f, 1.35f, 0f), new Vector3(3.2f, 2.7f, 2.8f), mats.buildingWall, true);
            CreateSlab("BoothRoof", booth.transform, new Vector3(0f, 2.82f, 0f), new Vector3(3.8f, 0.28f, 3.4f), mats.buildingTrim, false);
            CreateSlab("BoothWindow", booth.transform, new Vector3(0f, 1.55f, 1.42f), new Vector3(2.2f, 0.95f, 0.08f), mats.buildingTrim, false);
            CreateSlab("BoothBase", booth.transform, new Vector3(0f, 0.06f, 0f), new Vector3(4.0f, 0.12f, 3.6f), mats.paver, false);

            // Trees (neem/ashoka style around compound perimeter)
            Vector3[] treeSpots =
            {
                new Vector3(-66f, 0f, 40f), new Vector3(-66f, 0f, 18f), new Vector3(-66f, 0f, -12f), new Vector3(-66f, 0f, -42f),
                new Vector3(66f, 0f, 42f), new Vector3(68f, 0f, 24f), new Vector3(68f, 0f, -24f), new Vector3(66f, 0f, -44f),
                new Vector3(-22f, 0f, 44f), new Vector3(4f, 0f, 44f), new Vector3(32f, 0f, 44f), new Vector3(54f, 0f, 44f),
                new Vector3(-36f, 0f, -46f), new Vector3(-10f, 0f, -46f), new Vector3(18f, 0f, -46f), new Vector3(44f, 0f, -46f)
            };
            for (int i = 0; i < treeSpots.Length; i++)
            {
                BuildTree(root, treeSpots[i], 0.85f + (i % 3) * 0.22f, mats);
            }

            // CCTV Monitoring Masts (signature feature of Subhash Bridge / Vastral ADTT)
            Vector3[] cctvSpots =
            {
                new Vector3(-26f, 0f, -24f), new Vector3(-4.8f, 0f, 16f), new Vector3(26f, 0f, 27f),
                new Vector3(62f, 0f, -10f), new Vector3(18f, 0f, -20f), new Vector3(-48f, 0f, 18f)
            };
            var cctvHeads = new List<Transform>();
            for (int i = 0; i < cctvSpots.Length; i++)
            {
                var pole = new GameObject($"CCTV_Mast_{i}");
                pole.transform.SetParent(root, false);
                pole.transform.position = cctvSpots[i];
                CreateSlab("Post", pole.transform, new Vector3(0f, 3.8f, 0f), new Vector3(0.18f, 7.6f, 0.18f), mats.metal, true);
                CreateSlab("Arm", pole.transform, new Vector3(0f, 7.4f, 0.6f), new Vector3(0.12f, 0.12f, 1.3f), mats.metal, false);
                var head = CreateSlab("CamHousing", pole.transform, new Vector3(0f, 7.18f, 1.15f), new Vector3(0.24f, 0.22f, 0.42f), mats.buildingTrim, false);
                cctvHeads.Add(head.transform);
            }

            // Indian Tricolor flagpole near RTO office entrance
            var flagRoot = new GameObject("RTO_FlagPole");
            flagRoot.transform.SetParent(root, false);
            flagRoot.transform.position = new Vector3(18f, 0f, 32f);
            CreateSlab("FlagMast", flagRoot.transform, new Vector3(0f, 4.6f, 0f), new Vector3(0.14f, 9.2f, 0.14f), mats.guardRail, true);
            var matSaffron = VehicleBuilderHelper.MakeMat("Flag_Saffron", litShader, new Color(1f, 0.56f, 0.12f), 0.1f, 0f);
            var matWhite = mats.whiteLine;
            var matGreen = VehicleBuilderHelper.MakeMat("Flag_Green", litShader, new Color(0.08f, 0.53f, 0.22f), 0.1f, 0f);
            var flagStrips = new List<Transform>();
            for (int seg = 0; seg < 3; seg++)
            {
                float x = 0.52f + seg * 0.68f;
                flagStrips.Add(CreateSlab($"FlagS_{seg}", flagRoot.transform, new Vector3(x, 8.92f, 0f), new Vector3(0.68f, 0.34f, 0.04f), matSaffron, false).transform);
                flagStrips.Add(CreateSlab($"FlagW_{seg}", flagRoot.transform, new Vector3(x, 8.58f, 0f), new Vector3(0.68f, 0.34f, 0.04f), matWhite, false).transform);
                flagStrips.Add(CreateSlab($"FlagG_{seg}", flagRoot.transform, new Vector3(x, 8.24f, 0f), new Vector3(0.68f, 0.34f, 0.04f), matGreen, false).transform);
            }

            // Lighting masts (with warm night lights toggled automatically by LightingPreset)
            var lampLights = new List<Light>();
            for (int x = -50; x <= 50; x += 50)
            {
                lampLights.Add(BuildLampPost(root, new Vector3(x, 0f, 33f), mats));
                lampLights.Add(BuildLampPost(root, new Vector3(x, 0f, -43f), mats));
            }

            var envLife = root.gameObject.AddComponent<EnvironmentLifeController>();
            envLife.sunLight = sunLight;
            envLife.cctvHeads = cctvHeads.ToArray();
            envLife.flagStrips = flagStrips.ToArray();
            envLife.lampLights = lampLights.ToArray();
            return envLife;
        }

        // --- STAGE 1: GRADIENT / SLOPE TEST (South-West heading East +X) ---
        private static SlopeEvaluator BuildStage1GradientRamp(
            Transform root, EnvMats mats, Shader litShader,
            List<TrackCheckpoint> checkpoints, List<BoundarySensor> sensors)
        {
            var g = new GameObject("Stage1_GradientRamp");
            g.transform.SetParent(root, false);
            g.transform.position = new Vector3(-40f, 0f, -30f);

            // Start launch straight & overhead gantry
            BuildOverheadGantry(g.transform, new Vector3(-48f, 0f, -30f), Quaternion.Euler(0f, 90f, 0f), 6.2f,
                "STAGE 1: SLOPE", "FASTEN SEATBELT", new Color(0.08f, 0.34f, 0.62f), mats, litShader);
            CreateLine(g.transform, new Vector3(-52f - (-40f), 0.028f, 0f), new Vector3(0.28f, 0.01f, 4.9f), mats.whiteLine);
            CreateRoadArrow(g.transform, new Vector3(-44f, 0.03f, -30f), Quaternion.Euler(90f, 90f, 0f), 2.6f, litShader);

            float rampLen = 16f;
            float crestLen = 5f;
            float height = 3.0f; // 10.6° realistic slope (1:5.3 grade)
            float width = 4.9f;
            float slopeRad = Mathf.Atan2(height, rampLen);
            float slopeDeg = slopeRad * Mathf.Rad2Deg;
            float hypLen = Mathf.Sqrt(rampLen * rampLen + height * height);

            var rampUp = CreateSlab("Ramp_Up", g.transform, new Vector3(rampLen * 0.5f, height * 0.5f - 0.12f, 0f), new Vector3(hypLen, 0.24f, width), mats.concrete, true);
            rampUp.transform.localRotation = Quaternion.Euler(0f, 0f, slopeDeg);
            rampUp.tag = "Road";

            CreateSlab("Ramp_SupportWall", g.transform, new Vector3(rampLen + crestLen * 0.5f, height * 0.5f - 0.12f, 0f), new Vector3(crestLen, height, width), mats.concrete, true);

            var crest = CreateSlab("Ramp_Crest", g.transform, new Vector3(rampLen + crestLen * 0.5f, height - 0.12f, 0f), new Vector3(crestLen, 0.24f, width), mats.concrete, true);
            crest.tag = "Road";

            var rampDown = CreateSlab("Ramp_Down", g.transform, new Vector3(rampLen + crestLen + rampLen * 0.5f, height * 0.5f - 0.12f, 0f), new Vector3(hypLen, 0.24f, width), mats.concrete, true);
            rampDown.transform.localRotation = Quaternion.Euler(0f, 0f, -slopeDeg);
            rampDown.tag = "Road";

            for (int side = -1; side <= 1; side += 2)
            {
                float zOff = side * (width * 0.5f + 0.14f);
                // Double tubular steel safety railing (top + mid rail + vertical posts along ramp!)
                var railUpTop = CreateSlab($"RailUpTop_{side}", g.transform, new Vector3(rampLen * 0.5f, height * 0.5f + 0.84f, zOff), new Vector3(hypLen, 0.08f, 0.08f), mats.guardRail, true);
                railUpTop.transform.localRotation = Quaternion.Euler(0f, 0f, slopeDeg);
                AddBoundarySensor(railUpTop, BoundarySensorKind.Curb, TestStageId.GradientSlope, "Gradient Rail", false, sensors);
                var railUpMid = CreateSlab($"RailUpMid_{side}", g.transform, new Vector3(rampLen * 0.5f, height * 0.5f + 0.44f, zOff), new Vector3(hypLen, 0.07f, 0.07f), mats.guardRail, false);
                railUpMid.transform.localRotation = Quaternion.Euler(0f, 0f, slopeDeg);
                for (float d = 0.6f; d <= rampLen; d += 2.6f)
                {
                    float py = (d / rampLen) * height;
                    CreateSlab($"RailPostUp_{side}_{d:F0}", g.transform, new Vector3(d, py + 0.42f, zOff), new Vector3(0.10f, 0.96f, 0.10f), mats.metal, false);
                }

                var railTop = CreateSlab($"RailCrestTop_{side}", g.transform, new Vector3(rampLen + crestLen * 0.5f, height + 0.84f, zOff), new Vector3(crestLen, 0.08f, 0.08f), mats.guardRail, true);
                AddBoundarySensor(railTop, BoundarySensorKind.Curb, TestStageId.GradientSlope, "Gradient Crest Rail", false, sensors);
                CreateSlab($"RailCrestMid_{side}", g.transform, new Vector3(rampLen + crestLen * 0.5f, height + 0.44f, zOff), new Vector3(crestLen, 0.07f, 0.07f), mats.guardRail, false);
                CreateSlab($"RailPostTopA_{side}", g.transform, new Vector3(rampLen + 1.0f, height + 0.42f, zOff), new Vector3(0.10f, 0.96f, 0.10f), mats.metal, false);
                CreateSlab($"RailPostTopB_{side}", g.transform, new Vector3(rampLen + crestLen - 1.0f, height + 0.42f, zOff), new Vector3(0.10f, 0.96f, 0.10f), mats.metal, false);

                var railDownTop = CreateSlab($"RailDownTop_{side}", g.transform, new Vector3(rampLen + crestLen + rampLen * 0.5f, height * 0.5f + 0.84f, zOff), new Vector3(hypLen, 0.08f, 0.08f), mats.guardRail, true);
                railDownTop.transform.localRotation = Quaternion.Euler(0f, 0f, -slopeDeg);
                AddBoundarySensor(railDownTop, BoundarySensorKind.Curb, TestStageId.GradientSlope, "Gradient Down Rail", false, sensors);
                var railDownMid = CreateSlab($"RailDownMid_{side}", g.transform, new Vector3(rampLen + crestLen + rampLen * 0.5f, height * 0.5f + 0.44f, zOff), new Vector3(hypLen, 0.07f, 0.07f), mats.guardRail, false);
                railDownMid.transform.localRotation = Quaternion.Euler(0f, 0f, -slopeDeg);
                for (float d = 0.6f; d <= rampLen; d += 2.6f)
                {
                    float py = (1f - d / rampLen) * height;
                    CreateSlab($"RailPostDn_{side}_{d:F0}", g.transform, new Vector3(rampLen + crestLen + d, py + 0.42f, zOff), new Vector3(0.10f, 0.96f, 0.10f), mats.metal, false);
                }
            }

            // Launch approach Jersey barriers, speed breaker & traffic cones (world coords)
            BuildJerseyBarrierRow(g.transform, new Vector3(-60f, 0f, -33.2f), new Vector3(-42f, 0f, -33.2f), mats, true);
            BuildJerseyBarrierRow(g.transform, new Vector3(-60f, 0f, -26.8f), new Vector3(-42f, 0f, -26.8f), mats, true);
            // Dark bolted iron edge curbing along Stage 1 concrete ramp edges
            for (int side = -1; side <= 1; side += 2)
            {
                float zEdge = side * (width * 0.5f + 0.06f);
                var edgeUp = CreateSlab($"IronEdgeUp_{side}", g.transform, new Vector3(rampLen * 0.5f, height * 0.5f + 0.02f, zEdge), new Vector3(hypLen, 0.14f, 0.12f), mats.ironBorder, false);
                edgeUp.transform.localRotation = Quaternion.Euler(0f, 0f, slopeDeg);
                CreateSlab($"IronEdgeCrest_{side}", g.transform, new Vector3(rampLen + crestLen * 0.5f, height + 0.02f, zEdge), new Vector3(crestLen, 0.14f, 0.12f), mats.ironBorder, false);
                var edgeDn = CreateSlab($"IronEdgeDn_{side}", g.transform, new Vector3(rampLen + crestLen + rampLen * 0.5f, height * 0.5f + 0.02f, zEdge), new Vector3(hypLen, 0.14f, 0.12f), mats.ironBorder, false);
                edgeDn.transform.localRotation = Quaternion.Euler(0f, 0f, -slopeDeg);
            }
            CreateSpeedBreaker(g.transform, new Vector3(-46.8f, 0.03f, -30f), Quaternion.Euler(0f, 90f, 0f), 4.9f, mats);
            CreateTrafficCone(g.transform, new Vector3(-50f, 0f, -26.2f), mats);
            CreateTrafficCone(g.transform, new Vector3(-50f, 0f, -33.8f), mats);
            CreateTrafficCone(g.transform, new Vector3(-44f, 0f, -26.2f), mats);
            CreateTrafficCone(g.transform, new Vector3(-44f, 0f, -33.8f), mats);

            float stopX = rampLen * 0.48f;
            float stopY = height * 0.48f + 0.02f;
            var stopBoxVisual = CreateSlab("Gradient_StopBoxVisual", g.transform, new Vector3(stopX, stopY, 0f), new Vector3(4.6f, 0.03f, width - 0.5f), mats.yellowLine, false);
            stopBoxVisual.transform.localRotation = Quaternion.Euler(0f, 0f, slopeDeg);
            var stopLine = CreateSlab("Gradient_StopLine", g.transform, new Vector3(stopX + 2.15f, stopY + 0.42f, 0f), new Vector3(0.28f, 0.04f, width - 0.3f), mats.redLine, false);
            stopLine.transform.localRotation = Quaternion.Euler(0f, 0f, slopeDeg);

            CreateSignBoard(g.transform, new Vector3(-2.5f, 1.9f, -4.5f), Quaternion.Euler(0f, 90f, 0f), new Vector2(4.2f, 1.6f),
                new Color(0.95f, 0.78f, 0.10f), Color.black, Color.black, "GRADIENT 1:5", "MAX 30CM BACK", litShader, true);

            var evalObj = new GameObject("SlopeEvaluator");
            evalObj.transform.SetParent(g.transform, false);
            evalObj.transform.localPosition = Vector3.zero;
            evalObj.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            var slopeEval = evalObj.AddComponent<SlopeEvaluator>();

            var rampZoneObj = new GameObject("RampZone");
            rampZoneObj.transform.SetParent(g.transform, false);
            rampZoneObj.transform.localPosition = new Vector3(rampLen * 0.5f, height * 0.5f + 1.0f, 0f);
            var rampZone = rampZoneObj.AddComponent<BoxCollider>();
            rampZone.isTrigger = true; rampZone.size = new Vector3(rampLen, 4.5f, width);

            var stopZoneObj = new GameObject("StopBoxZone");
            stopZoneObj.transform.SetParent(g.transform, false);
            stopZoneObj.transform.localPosition = new Vector3(stopX, stopY + 1.2f, 0f);
            var stopZone = stopZoneObj.AddComponent<BoxCollider>();
            stopZone.isTrigger = true; stopZone.size = new Vector3(5.6f, 3.8f, width);

            var crestZoneObj = new GameObject("CrestExitZone");
            crestZoneObj.transform.SetParent(g.transform, false);
            crestZoneObj.transform.localPosition = new Vector3(rampLen + crestLen * 0.5f, height + 1.2f, 0f);
            var crestZone = crestZoneObj.AddComponent<BoxCollider>();
            crestZone.isTrigger = true; crestZone.size = new Vector3(crestLen, 3.5f, width);

            slopeEval.rampZone = rampZone;
            slopeEval.stopBoxZone = stopZone;
            slopeEval.crestExitZone = crestZone;

            checkpoints.Add(CreateCheckpoint(g.transform, "Stage 1 Slope Entry", new Vector3(-45f, 1.0f, -30f), Quaternion.Euler(0f, 90f, 0f), new Vector3(5f, 2.2f, 2f), TestStageId.GradientSlope, 0, true, false, false, IndicatorState.Off, false, 30f, false, mats));
            return slopeEval;
        }

        // --- STAGE 2: PARALLEL PARKING (East side heading North +Z, bay on LEFT!) ---
        private static ParkingEvaluator BuildStage2ParallelParking(
            Transform root, EnvMats mats, Shader litShader,
            List<TrackCheckpoint> checkpoints, List<BoundarySensor> sensors)
        {
            var g = new GameObject("Stage2_ParallelParking");
            g.transform.SetParent(root, false);

            CreateLine(g.transform, new Vector3(50.4f, 0.025f, -1f), new Vector3(0.18f, 0.01f, 38f), mats.whiteLine);
            CreateRoadArrow(g.transform, new Vector3(48f, 0.03f, -10f), Quaternion.Euler(90f, 0f, 0f), 2.5f, litShader);

            // Parallel Parking bay on LEFT (West) side of road at (44.2, 0, 2.0) — authentic Indian RHD!
            Vector3 bayCenter = new Vector3(44.2f, 0f, 2.0f);
            float bayL = 6.4f;
            float bayW = 2.55f;

            var bayObj = new GameObject("ParallelParkingBay");
            bayObj.transform.SetParent(g.transform, false);
            bayObj.transform.position = bayCenter;
            bayObj.transform.rotation = Quaternion.identity;

            var bayFloor = CreateSlab("BayMarkingFloor", bayObj.transform, new Vector3(0f, 0.02f, 0f), new Vector3(bayW, 0.02f, bayL), mats.yellowLine, false);
            var bayInner = CreateSlab("BayInnerAsphalt", bayObj.transform, new Vector3(0f, 0.03f, 0f), new Vector3(bayW - 0.30f, 0.02f, bayL - 0.30f), mats.darkLane, false);
            bayInner.tag = "Road";

            // West curb wall + front/rear IR sensor bollards
            CreateKerbBar(bayObj.transform, new Vector3(-bayW * 0.5f - 0.14f, 0f, -bayL * 0.5f - 0.4f), new Vector3(-bayW * 0.5f - 0.14f, 0f, bayL * 0.5f + 0.4f),
                0.28f, 0.18f, mats.kerbYB, TestStageId.ParallelParking, BoundarySensorKind.ParkingBoundary, "Parking Back Curb", sensors);

            var b1 = CreateSensorPole(bayObj.transform, new Vector3(-bayW * 0.5f, 0f, bayL * 0.5f + 0.25f), TestStageId.ParallelParking, mats, sensors).transform;
            var b2 = CreateSensorPole(bayObj.transform, new Vector3( bayW * 0.5f, 0f, bayL * 0.5f + 0.25f), TestStageId.ParallelParking, mats, sensors).transform;
            var b3 = CreateSensorPole(bayObj.transform, new Vector3(-bayW * 0.5f, 0f, -bayL * 0.5f - 0.25f), TestStageId.ParallelParking, mats, sensors).transform;
            var b4 = CreateSensorPole(bayObj.transform, new Vector3( bayW * 0.5f, 0f, -bayL * 0.5f - 0.25f), TestStageId.ParallelParking, mats, sensors).transform;

            // Concrete wheel stoppers inside bay & traffic cones framing approach
            CreateSlab("WheelStop_Front", bayObj.transform, new Vector3(-0.35f, 0.06f, bayL * 0.5f - 0.72f), new Vector3(1.5f, 0.10f, 0.18f), mats.kerbYB, false);
            CreateSlab("WheelStop_Rear", bayObj.transform, new Vector3(-0.35f, 0.06f, -bayL * 0.5f + 0.72f), new Vector3(1.5f, 0.10f, 0.18f), mats.kerbYB, false);
            CreateTrafficCone(g.transform, new Vector3(45.2f, 0f, -8.5f), mats);
            CreateTrafficCone(g.transform, new Vector3(45.2f, 0f, 12.5f), mats);

            // Outer East shoulder Jersey barriers along Stage 2 corridor & curve chevron at SE turn
            BuildJerseyBarrierRow(g.transform, new Vector3(51.4f, 0f, -25f), new Vector3(51.4f, 0f, 17f), mats, true);
            CreateCurveChevron(g.transform, new Vector3(52.2f, 0f, -31.8f), Quaternion.Euler(0f, 45f, 0f), mats);
            CreateCurveChevron(g.transform, new Vector3(53.4f, 0f, -28.0f), Quaternion.Euler(0f, 65f, 0f), mats);

            CreateSignBoard(bayObj.transform, new Vector3(-2.6f, 2.0f, 0f), Quaternion.identity, new Vector2(4.5f, 1.6f),
                new Color(0.10f, 0.44f, 0.28f), Color.white, Color.white, "STAGE 2: PARK", "SIGNAL L & REV", litShader, true);

            var eval = bayObj.AddComponent<ParkingEvaluator>();
            eval.bayLengthMeters = bayL;
            eval.bayWidthMeters = bayW;
            eval.bayOutlineRenderer = bayFloor.GetComponent<Renderer>();
            eval.ultrasonicBollards = new[] { b1, b2, b3, b4 };

            checkpoints.Add(CreateCheckpoint(g.transform, "Stage 2 Parking Approach", new Vector3(48f, 1.0f, -8f), Quaternion.identity, new Vector3(4.8f, 2.2f, 2f), TestStageId.ParallelParking, 1, true, false, true, IndicatorState.Left, false, 30f, false, mats));
            return eval;
        }

        // --- STAGE 3: FIGURE-8 MANEUVER (North-Center, smooth NE entry + SW exit openings!) ---
        private static ManeuverDetector BuildStage3Figure8(
            Transform root, EnvMats mats, Shader litShader,
            List<TrackCheckpoint> checkpoints, List<BoundarySensor> sensors)
        {
            var g = new GameObject("Stage3_Figure8");
            g.transform.SetParent(root, false);

            Vector3 cA = new Vector3(-4.4f, 0f, 14f);
            Vector3 cB = new Vector3(10.0f, 0f, 14f);
            float rMid = 7.2f;
            float laneW = 4.2f;
            float rIn = rMid - laneW * 0.5f;
            float rOut = rMid + laneW * 0.5f;

            // Crisp dark tarmac circular beds underneath BOTH Figure-8 loops (sharp contrast vs green lawn!)
            Vector3[] loopCenters = { cA, cB };
            for (int li = 0; li < loopCenters.Length; li++)
            {
                var bed = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                bed.name = $"Fig8_TarmacBed_{li}";
                bed.tag = "Road";
                bed.transform.SetParent(g.transform, false);
                bed.transform.localPosition = new Vector3(loopCenters[li].x, 0.01f, loopCenters[li].z);
                bed.transform.localScale = new Vector3((rOut + 0.35f) * 2f, 0.012f, (rOut + 0.35f) * 2f);
                bed.GetComponent<Renderer>().sharedMaterial = mats.darkLane;
                Object.DestroyImmediate(bed.GetComponent<Collider>());
            }

            int segs = 32;
            // Loop A (West): crossing open at 0 deg, SW EXIT open at 210 deg toward Stage 4 Reverse-S!
            BuildFigure8Ring(g.transform, cA, rIn, rOut, segs, 0f, 210f, TestStageId.Figure8, mats, sensors);
            // Loop B (East): crossing open at 180 deg, NE ENTRY open at 25 deg from Stage 2 Parallel Parking!
            BuildFigure8Ring(g.transform, cB, rIn, rOut, segs, 180f, 25f, TestStageId.Figure8, mats, sensors);

            // Paver-block raised circular islands with central manicured shrub planters inside Figure-8 loops!
            var discA = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            discA.name = "LoopA_Island"; discA.transform.SetParent(g.transform, false);
            discA.transform.localPosition = new Vector3(cA.x, 0.06f, cA.z);
            discA.transform.localScale = new Vector3(rIn * 1.92f, 0.06f, rIn * 1.92f);
            discA.GetComponent<Renderer>().sharedMaterial = mats.paver;
            Object.DestroyImmediate(discA.GetComponent<Collider>());
            BuildShrubCluster(g.transform, cA + new Vector3(0f, 0.12f, 0f), 1.45f, mats);

            var discB = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            discB.name = "LoopB_Island"; discB.transform.SetParent(g.transform, false);
            discB.transform.localPosition = new Vector3(cB.x, 0.06f, cB.z);
            discB.transform.localScale = new Vector3(rIn * 1.92f, 0.06f, rIn * 1.92f);
            discB.GetComponent<Renderer>().sharedMaterial = mats.paver;
            Object.DestroyImmediate(discB.GetComponent<Collider>());
            BuildShrubCluster(g.transform, cB + new Vector3(0f, 0.12f, 0f), 1.45f, mats);

            // Curve chevron warning markers at NE entry turn from Stage 2
            CreateCurveChevron(g.transform, new Vector3(50.8f, 0f, 25.0f), Quaternion.Euler(0f, -45f, 0f), mats);
            CreateCurveChevron(g.transform, new Vector3(46.2f, 0f, 26.2f), Quaternion.Euler(0f, -15f, 0f), mats);

            CreateSignBoard(g.transform, new Vector3(2.8f, 1.9f, 26.5f), Quaternion.identity, new Vector2(4.4f, 1.6f),
                new Color(0.95f, 0.78f, 0.10f), Color.black, Color.black, "STAGE 3: FIG-8", "STAY IN LANE", litShader, true);

            CreateRoadArrow(g.transform, new Vector3(10.0f, 0.03f, 21.2f), Quaternion.Euler(90f, -90f, 0f), 2.4f, litShader);
            CreateRoadArrow(g.transform, new Vector3(-4.4f, 0.03f, 6.8f), Quaternion.Euler(90f, -90f, 0f), 2.4f, litShader);

            var mdObj = new GameObject("Figure8_Detector");
            mdObj.transform.SetParent(g.transform, false);
            mdObj.transform.position = new Vector3(2.8f, 1f, 14f);
            var bounds = mdObj.AddComponent<BoxCollider>();
            bounds.isTrigger = true;
            bounds.size = new Vector3(38f, 4f, 22f);

            var loopAPt = new GameObject("LoopA_Center").transform;
            loopAPt.SetParent(g.transform, false); loopAPt.position = cA;
            var loopBPt = new GameObject("LoopB_Center").transform;
            loopBPt.SetParent(g.transform, false); loopBPt.position = cB;

            var md = mdObj.AddComponent<ManeuverDetector>();
            md.maneuverKind = ManeuverKind.Figure8;
            md.stageId = TestStageId.Figure8;
            md.zoneBounds = bounds;
            md.loopACenter = loopAPt;
            md.loopBCenter = loopBPt;
            md.requiredLoopAngleDeg = 270f;

            checkpoints.Add(CreateCheckpoint(g.transform, "Stage 3 Figure-8 Entry", new Vector3(16.5f, 1.0f, 17f), Quaternion.Euler(0f, -120f, 0f), new Vector3(4.2f, 2.2f, 2.0f), TestStageId.Figure8, 2, true, false, false, IndicatorState.Off, false, 30f, false, mats));
            return md;
        }

        // --- STAGE 4: S-SHAPED REVERSE TRACK (West-Center heading West -X) ---
        private static ManeuverDetector BuildStage4ReverseS(
            Transform root, EnvMats mats, Shader litShader,
            List<TrackCheckpoint> checkpoints, List<BoundarySensor> sensors)
        {
            var g = new GameObject("Stage4_ReverseS");
            g.transform.SetParent(root, false);

            int steps = 22;
            float xStart = -20f;
            float xEnd = -58f;
            float zCenter = -2f;
            float amp = 5.0f;
            float laneW = 4.25f;

            var sWaypoints = new List<TrackCheckpoint>();
            Vector3 prevPt = SampleS(0f, xStart, xEnd, zCenter, amp);
            for (int i = 1; i <= steps; i++)
            {
                float t = (float)i / steps;
                Vector3 pt = SampleS(t, xStart, xEnd, zCenter, amp);
                // Clean dark tarmac slab right under each Reverse-S segment (sharp contrast against green lawn!)
                Vector3 sDir = pt - prevPt;
                var segRoad = CreateSlab($"ReverseS_Tarmac_{i}", g.transform, (prevPt + pt) * 0.5f + new Vector3(0f, 0.012f, 0f),
                    new Vector3(laneW + 0.25f, 0.02f, sDir.magnitude + 0.55f), mats.darkLane, false);
                segRoad.transform.rotation = Quaternion.LookRotation(sDir.normalized);
                segRoad.tag = "Road";
                CreateKerbedSegment(g.transform, prevPt, pt, laneW, TestStageId.ReverseS, mats, sensors, i % 3 == 0);

                if (i == 4 || i == 11 || i == 18 || i == steps)
                {
                    Vector3 dir = (pt - prevPt).normalized;
                    var cp = CreateCheckpoint(g.transform, $"Reverse-S Gate {i}", pt + Vector3.up, Quaternion.LookRotation(dir),
                        new Vector3(laneW, 2.2f, 2.0f), TestStageId.ReverseS, 3 + i, i == 4, i == steps, false, IndicatorState.Off, false, 30f, false, mats);
                    cp.expectReverseGear = true;
                    checkpoints.Add(cp);
                    sWaypoints.Add(cp);
                }
                prevPt = pt;
            }

            CreateSignBoard(g.transform, new Vector3(-16.5f, 2.0f, 1.8f), Quaternion.Euler(0f, -90f, 0f), new Vector2(4.4f, 1.6f),
                new Color(0.84f, 0.24f, 0.12f), Color.white, Color.white, "STAGE 4: REV-S", "USE MIRRORS", litShader, true);

            CreateRoadArrow(g.transform, new Vector3(-28f, 0.03f, 2.5f), Quaternion.Euler(90f, -90f, 0f), 2.3f, litShader);
            CreateRoadArrow(g.transform, new Vector3(-48f, 0.03f, -6.5f), Quaternion.Euler(90f, -90f, 0f), 2.3f, litShader);

            var mdObj = new GameObject("ReverseS_Detector");
            mdObj.transform.SetParent(g.transform, false);
            mdObj.transform.position = new Vector3(-39f, 1f, zCenter);
            var bounds = mdObj.AddComponent<BoxCollider>();
            bounds.isTrigger = true;
            bounds.size = new Vector3(44f, 4f, 18f);

            var md = mdObj.AddComponent<ManeuverDetector>();
            md.maneuverKind = ManeuverKind.ReverseS;
            md.stageId = TestStageId.ReverseS;
            md.zoneBounds = bounds;
            md.sequentialWaypoints = sWaypoints.ToArray();
            md.requireReverseGearInside = true;
            return md;
        }

        // --- STAGE 5: FINAL EXIT & FINISH STOP BOX (North-West heading North +Z) ---
        private static void BuildStage5FinalExit(
            Transform root, EnvMats mats, Shader litShader,
            List<TrackCheckpoint> checkpoints, List<BoundarySensor> sensors)
        {
            var g = new GameObject("Stage5_FinalExit");
            g.transform.SetParent(root, false);

            CreateLine(g.transform, new Vector3(-58f, 0.03f, 24.5f), new Vector3(5.0f, 0.02f, 0.35f), mats.redLine);
            CreateSlab("FinishStopBox", g.transform, new Vector3(-58f, 0.02f, 22f), new Vector3(4.8f, 0.02f, 5.2f), mats.yellowLine, false);
            CreateSlab("FinishStopInner", g.transform, new Vector3(-58f, 0.025f, 22f), new Vector3(4.3f, 0.02f, 4.7f), mats.darkLane, false).tag = "Road";

            BuildOverheadGantry(g.transform, new Vector3(-58f, 0f, 25.2f), Quaternion.identity, 6.2f,
                "EXIT / FINISH", "STOP FOR RESULT", new Color(0.10f, 0.50f, 0.26f), mats, litShader);

            // Exit lane dividers, speed breaker & funnel cones
            BuildJerseyBarrierRow(g.transform, new Vector3(-61.4f, 0f, 4f), new Vector3(-61.4f, 0f, 23f), mats, true);
            BuildJerseyBarrierRow(g.transform, new Vector3(-54.6f, 0f, 4f), new Vector3(-54.6f, 0f, 23f), mats, true);
            CreateSpeedBreaker(g.transform, new Vector3(-58f, 0.03f, 16.5f), Quaternion.identity, 4.9f, mats);
            CreateTrafficCone(g.transform, new Vector3(-60.8f, 0f, 26.8f), mats);
            CreateTrafficCone(g.transform, new Vector3(-55.2f, 0f, 26.8f), mats);

            CreateRoadArrow(g.transform, new Vector3(-58f, 0.03f, 12f), Quaternion.Euler(90f, 0f, 0f), 2.8f, litShader);

            checkpoints.Add(CreateCheckpoint(g.transform, "Final Exit Finish", new Vector3(-58f, 1.0f, 22f), Quaternion.identity, new Vector3(5.0f, 2.2f, 5.2f), TestStageId.FinalExit, 99, true, true, false, IndicatorState.Off, true, 30f, true, mats));
        }

        private static void BuildFigure8Ring(Transform parent, Vector3 center, float rIn, float rOut, int segs, float crossAngleDeg, float outerGateAngleDeg, TestStageId stage, EnvMats mats, List<BoundarySensor> sensors)
        {
            for (int i = 0; i < segs; i++)
            {
                float a0 = (i / (float)segs) * 360f;
                float a1 = ((i + 1) / (float)segs) * 360f;
                float aMid = (a0 + a1) * 0.5f;
                if (Mathf.Abs(Mathf.DeltaAngle(aMid, crossAngleDeg)) < 36f) continue;

                bool inOuterGate = Mathf.Abs(Mathf.DeltaAngle(aMid, outerGateAngleDeg)) < 30f;

                Vector3 i0 = center + new Vector3(Mathf.Cos(a0 * Mathf.Deg2Rad) * rIn, 0f, Mathf.Sin(a0 * Mathf.Deg2Rad) * rIn);
                Vector3 i1 = center + new Vector3(Mathf.Cos(a1 * Mathf.Deg2Rad) * rIn, 0f, Mathf.Sin(a1 * Mathf.Deg2Rad) * rIn);
                Vector3 o0 = center + new Vector3(Mathf.Cos(a0 * Mathf.Deg2Rad) * rOut, 0f, Mathf.Sin(a0 * Mathf.Deg2Rad) * rOut);
                Vector3 o1 = center + new Vector3(Mathf.Cos(a1 * Mathf.Deg2Rad) * rOut, 0f, Mathf.Sin(a1 * Mathf.Deg2Rad) * rOut);

                CreateKerbBar(parent, i0, i1, 0.28f, 0.16f, mats.kerbYB, stage, BoundarySensorKind.Curb, "Fig8 Inner Curb", sensors);
                if (!inOuterGate)
                {
                    CreateKerbBar(parent, o0, o1, 0.28f, 0.16f, mats.kerbRW, stage, BoundarySensorKind.Curb, "Fig8 Outer Curb", sensors);
                    if (i % 4 == 0)
                        CreateSensorPole(parent, o0 + (o0 - center).normalized * 0.35f, stage, mats, sensors);
                }
            }
        }

        private static void BuildConnectorGuides(Transform root, EnvMats mats, Shader litShader)
        {
            var g = new GameObject("ConnectorGuides");
            g.transform.SetParent(root, false);
            // Dedicated normal-mapped dark-asphalt lane ribbons connecting ALL 5 stages + crisp zebra crossings!
            var laneMat = mats.darkLane;
            // Stage 1 launch straight & Slope -> Park connector
            CreateSlab("Lane_Start", g.transform, new Vector3(-49f, 0.015f, -30f), new Vector3(18f, 0.02f, 5.2f), laneMat, false).tag = "Road";
            CreateSlab("Lane_SlopeToPark", g.transform, new Vector3(22.5f, 0.015f, -30f), new Vector3(53f, 0.02f, 5.2f), laneMat, false).tag = "Road";
            CreateSlab("Lane_ParkStraight", g.transform, new Vector3(48f, 0.015f, -4f), new Vector3(5.2f, 0.02f, 56f), laneMat, false).tag = "Road";
            // Stage 2 -> Stage 3 connector & Stage 4 -> Stage 5 exit straight
            CreateSlab("Lane_ParkToFig8", g.transform, new Vector3(32f, 0.015f, 22f), new Vector3(34f, 0.02f, 4.8f), laneMat, false).tag = "Road";
            CreateSlab("Lane_ExitStraight", g.transform, new Vector3(-58f, 0.015f, 12f), new Vector3(5.2f, 0.02f, 30f), laneMat, false).tag = "Road";

            // Smooth dark-tarmac turn pads at SE corner (Slope->Park), NE corner (Park->Fig8) & SW transition (Fig8->RevS)
            CreateSlab("TurnPad_SE", g.transform, new Vector3(48f, 0.014f, -30f), new Vector3(7.2f, 0.02f, 7.2f), laneMat, false).tag = "Road";
            CreateSlab("TurnPad_NE", g.transform, new Vector3(48f, 0.014f, 22f), new Vector3(7.2f, 0.02f, 7.2f), laneMat, false).tag = "Road";
            var linkSW = CreateSlab("TurnPad_Fig8ToRevS", g.transform, new Vector3(-15.5f, 0.014f, 3.2f), new Vector3(5.6f, 0.02f, 15.5f), laneMat, false);
            linkSW.transform.rotation = Quaternion.Euler(0f, 38f, 0f);
            linkSW.tag = "Road";
            // Clean white lane-edge border stripes along straight roads for razor-sharp Dr. Driving look!
            CreateLine(g.transform, new Vector3(22.5f, 0.026f, -32.45f), new Vector3(53f, 0.01f, 0.16f), mats.whiteLine);
            CreateLine(g.transform, new Vector3(22.5f, 0.026f, -27.55f), new Vector3(53f, 0.01f, 0.16f), mats.whiteLine);
            CreateLine(g.transform, new Vector3(45.55f, 0.026f, -15f), new Vector3(0.16f, 0.01f, 24f), mats.whiteLine);
            CreateLine(g.transform, new Vector3(50.45f, 0.026f, -4f), new Vector3(0.16f, 0.01f, 52f), mats.whiteLine);
            CreateLine(g.transform, new Vector3(-60.45f, 0.026f, 12f), new Vector3(0.16f, 0.01f, 28f), mats.whiteLine);
            CreateLine(g.transform, new Vector3(-55.55f, 0.026f, 12f), new Vector3(0.16f, 0.01f, 28f), mats.whiteLine);

            // Concrete Jersey barriers flanking Stage 1 -> Stage 2 connector straightaway
            BuildJerseyBarrierRow(g.transform, new Vector3(0f, 0f, -33.3f), new Vector3(44f, 0f, -33.3f), mats, true);
            BuildJerseyBarrierRow(g.transform, new Vector3(2f, 0f, -26.7f), new Vector3(42f, 0f, -26.7f), mats, true);
            // Concrete Jersey barrier framing Stage 2 -> Stage 3 north corridor edge
            BuildJerseyBarrierRow(g.transform, new Vector3(20f, 0f, 25.3f), new Vector3(44f, 0f, 25.3f), mats, true);

            // Reflective road studs ("cat's eyes") along lane edges for realism in afternoon & night modes
            for (float x = 2f; x <= 44f; x += 4.5f)
            {
                CreateRoadStud(g.transform, new Vector3(x, 0.032f, -32.35f), mats.studAmber);
                CreateRoadStud(g.transform, new Vector3(x, 0.032f, -27.65f), mats.studWhite);
            }
            for (float z = -22f; z <= 18f; z += 4.5f)
            {
                CreateRoadStud(g.transform, new Vector3(50.35f, 0.032f, z), mats.studAmber);
            }
            for (float z = 4f; z <= 18f; z += 4.0f)
            {
                CreateRoadStud(g.transform, new Vector3(-60.35f, 0.032f, z), mats.studWhite);
                CreateRoadStud(g.transform, new Vector3(-55.65f, 0.032f, z), mats.studWhite);
            }
            // Drainage manhole covers along concrete shoulders
            CreateManhole(g.transform, new Vector3(14f, 0.028f, -28.0f), mats);
            CreateManhole(g.transform, new Vector3(36f, 0.028f, -28.0f), mats);
            CreateManhole(g.transform, new Vector3(49.6f, 0.028f, 12f), mats);
            CreateManhole(g.transform, new Vector3(-59.6f, 0.028f, 10f), mats);
            // Crisp white zebra crossings at Start & Exit stop boxes
            for (int z = -2; z <= 2; z++)
            {
                CreateLine(g.transform, new Vector3(-50.6f, 0.029f, -30f + z * 0.9f), new Vector3(1.5f, 0.01f, 0.42f), mats.whiteLine);
                CreateLine(g.transform, new Vector3(-58f + z * 0.9f, 0.029f, 23.6f), new Vector3(0.42f, 0.01f, 1.5f), mats.whiteLine);
            }

            // Stage 1 Slope -> Stage 2 Parallel Parking (East along Z=-30, then North at X=48)
            for (float x = 2f; x <= 44f; x += 6f)
                CreateLine(g.transform, new Vector3(x, 0.026f, -30f), new Vector3(2.8f, 0.01f, 0.18f), mats.whiteLine);
            CreateRoadArrow(g.transform, new Vector3(20f, 0.03f, -30f), Quaternion.Euler(90f, 90f, 0f), 2.5f, litShader);
            CreateRoadArrow(g.transform, new Vector3(48f, 0.03f, -22f), Quaternion.Euler(90f, 0f, 0f), 2.5f, litShader);
            // Stage 2 Parallel Parking -> Stage 3 Figure-8
            CreateRoadArrow(g.transform, new Vector3(36f, 0.03f, 22f), Quaternion.Euler(90f, -105f, 0f), 2.5f, litShader);
            // Stage 3 Figure-8 -> Stage 4 Reverse-S
            CreateRoadArrow(g.transform, new Vector3(-15f, 0.03f, 2f), Quaternion.Euler(90f, -135f, 0f), 2.5f, litShader);
            // Stage 4 Reverse-S -> Stage 5 Exit dashed line
            for (float z = 4f; z <= 18f; z += 5f)
                CreateLine(g.transform, new Vector3(-58f, 0.026f, z), new Vector3(0.18f, 0.01f, 2.6f), mats.whiteLine);

            // Painted road stencil labels right on the tarmac for crystal-clear guidance
            CreateRoadStencil(g.transform, "START", new Vector3(-54f, 0.032f, -30f), Quaternion.Euler(90f, 90f, 0f), new Vector2(4.2f, 2.0f), Color.white, litShader);
            CreateRoadStencil(g.transform, "PARK", new Vector3(44.2f, 0.042f, 2.0f), Quaternion.Euler(90f, 0f, 0f), new Vector2(2.4f, 1.4f), new Color(1f, 0.88f, 0.2f), litShader);
            CreateRoadStencil(g.transform, "FIG-8", new Vector3(2.8f, 0.042f, 14.0f), Quaternion.Euler(90f, 0f, 0f), new Vector2(3.8f, 1.9f), new Color(1f, 0.88f, 0.2f), litShader);
            CreateRoadStencil(g.transform, "REV-S", new Vector3(-24f, 0.034f, -0.5f), Quaternion.Euler(90f, -90f, 0f), new Vector2(3.6f, 1.8f), new Color(1f, 0.65f, 0.25f), litShader);
            CreateRoadStencil(g.transform, "STOP", new Vector3(-58f, 0.040f, 20.6f), Quaternion.Euler(90f, 0f, 0f), new Vector2(3.6f, 1.7f), new Color(1f, 0.35f, 0.35f), litShader);
        }

        private static void CreateRoadStencil(Transform parent, string label, Vector3 pos, Quaternion rot, Vector2 size, Color color, Shader litShader)
        {
            string safe = label.Replace("-", "_").Replace(" ", "_");
            var tex = SaveTex(ProceduralTextureFactory.CreateRoadStencilTexture(label, color), $"Assets/Materials/Tex_Stencil_{safe}.png");
            string matPath = $"Assets/Materials/Mat_Stencil_{safe}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(litShader) { name = "Mat_Stencil_" + safe };
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.renderQueue = 3000;
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            EditorUtility.SetDirty(mat);

            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Stencil_" + safe;
            q.transform.SetParent(parent, false);
            q.transform.SetPositionAndRotation(pos, rot);
            q.transform.localScale = new Vector3(size.x, size.y, 1f);
            q.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(q.GetComponent<Collider>());
        }

        private static Vector3 SampleS(float t, float xStart, float xEnd, float zCenter, float amp)
        {
            float x = Mathf.Lerp(xStart, xEnd, t);
            float z = zCenter + Mathf.Sin(t * Mathf.PI * 2f) * amp;
            return new Vector3(x, 0f, z);
        }

        // --- Geometry Helpers ---

        private static void CreateKerbedSegment(Transform parent, Vector3 a, Vector3 b, float width, TestStageId stage, EnvMats mats, List<BoundarySensor> sensors, bool addPoles)
        {
            Vector3 dir = b - a;
            Vector3 right = Vector3.Cross(Vector3.up, dir.normalized).normalized;
            float halfW = width * 0.5f;

            CreateKerbBar(parent, a - right * halfW, b - right * halfW, 0.26f, 0.16f, mats.kerbYB, stage, BoundarySensorKind.Curb, $"{stage} Left Curb", sensors);
            CreateKerbBar(parent, a + right * halfW, b + right * halfW, 0.26f, 0.16f, mats.kerbYB, stage, BoundarySensorKind.Curb, $"{stage} Right Curb", sensors);

            if (addPoles)
            {
                CreateSensorPole(parent, b - right * (halfW + 0.35f), stage, mats, sensors);
                CreateSensorPole(parent, b + right * (halfW + 0.35f), stage, mats, sensors);
            }
        }

        private static GameObject CreateKerbBar(Transform parent, Vector3 a, Vector3 b, float width, float height, Material mat, TestStageId stage, BoundarySensorKind kind, string label, List<BoundarySensor> sensors)
        {
            Vector3 mid = (a + b) * 0.5f;
            mid.y += height * 0.5f;
            float len = Vector3.Distance(a, b) + 0.08f;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = label;
            go.tag = "Curb";
            go.transform.SetParent(parent, false);
            go.transform.position = mid;
            go.transform.rotation = Quaternion.LookRotation((b - a).normalized);
            go.transform.localScale = new Vector3(width, height, len);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            AddBoundarySensor(go, kind, stage, label, false, sensors);
            return go;
        }

        private static GameObject CreateSensorPole(Transform parent, Vector3 pos, TestStageId stage, EnvMats mats, List<BoundarySensor> sensors)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "IR_SensorPole";
            go.tag = "SensorPole";
            go.transform.SetParent(parent, false);
            go.transform.position = pos + Vector3.up * 0.55f;
            go.transform.localScale = new Vector3(0.09f, 0.55f, 0.09f);
            go.GetComponent<Renderer>().sharedMaterial = mats.poleSensor;
            AddBoundarySensor(go, BoundarySensorKind.SensorPole, stage, "IR Bollard", false, sensors);
            return go;
        }

        private static void AddBoundarySensor(GameObject go, BoundarySensorKind kind, TestStageId stage, string label, bool isTrigger, List<BoundarySensor> list)
        {
            var bs = go.AddComponent<BoundarySensor>();
            bs.sensorKind = kind;
            bs.stageId = stage;
            bs.label = label;
            bs.isTriggerLine = isTrigger;
            list.Add(bs);
        }

        private static TrackCheckpoint CreateCheckpoint(
            Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 size,
            TestStageId stage, int seq, bool isEntry, bool isExit, bool reqInd, IndicatorState ind, bool reqStop, float maxSpeed, bool isFinish, EnvMats mats)
        {
            var go = new GameObject("CP_" + name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            var col = go.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = size;

            var cp = go.AddComponent<TrackCheckpoint>();
            cp.checkpointName = name;
            cp.stageId = stage;
            cp.sequenceIndex = seq;
            cp.isStageEntry = isEntry;
            cp.isStageExit = isExit;
            cp.isFinalFinishLine = isFinish;
            cp.requireIndicator = reqInd;
            cp.requiredIndicator = ind;
            cp.requireStopHere = reqStop;
            cp.maxEntrySpeedKmh = maxSpeed;
            cp.hideOnClear = true;

            // Visual root disappears cleanly when checkpoint is hit/cleared (and returns on retry!)
            var visRoot = new GameObject("Visuals");
            visRoot.transform.SetParent(go.transform, false);
            cp.visualRoot = visRoot;

            float sideX = size.x * 0.55f;
            // Ground-flush bolted iron base plate + textured iron beacon post
            var basePlate = CreateSlab("BeaconBasePlate", visRoot.transform, new Vector3(sideX, -0.96f, 0f), new Vector3(0.32f, 0.08f, 0.32f), mats.ironBorder, false);
            basePlate.transform.localRotation = Quaternion.identity;

            var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            post.name = "BeaconPost";
            post.transform.SetParent(visRoot.transform, false);
            post.transform.localPosition = new Vector3(sideX, -0.05f, 0f);
            post.transform.localScale = new Vector3(0.09f, 0.90f, 0.09f);
            post.GetComponent<Renderer>().sharedMaterial = mats.metal;
            Object.DestroyImmediate(post.GetComponent<Collider>());

            var collar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            collar.name = "BeaconCollar";
            collar.transform.SetParent(visRoot.transform, false);
            collar.transform.localPosition = new Vector3(sideX, 0.85f, 0f);
            collar.transform.localScale = new Vector3(0.18f, 0.05f, 0.18f);
            collar.GetComponent<Renderer>().sharedMaterial = mats.ironBorder;
            Object.DestroyImmediate(collar.GetComponent<Collider>());

            // Glowing orb beacon atop post + thin translucent ground gate line
            var beacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            beacon.name = "Beacon";
            beacon.transform.SetParent(visRoot.transform, false);
            beacon.transform.localPosition = new Vector3(sideX, 1.04f, 0f);
            beacon.transform.localScale = Vector3.one * 0.32f;
            Object.DestroyImmediate(beacon.GetComponent<Collider>());
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            beacon.GetComponent<Renderer>().sharedMaterial = VehicleBuilderHelper.MakeEmissiveMat("Mat_CheckpointBeacon", s, new Color(0.2f, 0.72f, 1f));
            cp.statusBeaconRenderer = beacon.GetComponent<Renderer>();

            if (!isFinish)
            {
                var gateLine = CreateSlab("GateMarkerStrip", visRoot.transform, new Vector3(0f, -0.962f, 0f), new Vector3(size.x - 0.15f, 0.015f, 0.16f), mats.studWhite, false);
                gateLine.GetComponent<Renderer>().sharedMaterial = VehicleBuilderHelper.MakeEmissiveMat("Mat_CheckpointGateLine", s, new Color(0.22f, 0.78f, 1f));
            }
            return cp;
        }

        private static void BuildOverheadGantry(Transform parent, Vector3 pos, Quaternion rot, float span, string title, string sub, Color bg, EnvMats mats, Shader litShader)
        {
            var g = new GameObject("Gantry_" + title);
            g.transform.SetParent(parent, false);
            g.transform.SetPositionAndRotation(pos, rot);
            CreateSlab("Base_L", g.transform, new Vector3(-span * 0.5f, 0.14f, 0f), new Vector3(0.56f, 0.28f, 0.56f), mats.concrete, false);
            CreateSlab("Base_R", g.transform, new Vector3( span * 0.5f, 0.14f, 0f), new Vector3(0.56f, 0.28f, 0.56f), mats.concrete, false);
            CreateSlab("Flange_L", g.transform, new Vector3(-span * 0.5f, 0.30f, 0f), new Vector3(0.38f, 0.08f, 0.38f), mats.ironBorder, false);
            CreateSlab("Flange_R", g.transform, new Vector3( span * 0.5f, 0.30f, 0f), new Vector3(0.38f, 0.08f, 0.38f), mats.ironBorder, false);
            CreateSlab("Post_L", g.transform, new Vector3(-span * 0.5f, 2.2f, 0f), new Vector3(0.22f, 4.4f, 0.22f), mats.metal, true);
            CreateSlab("Post_R", g.transform, new Vector3( span * 0.5f, 2.2f, 0f), new Vector3(0.22f, 4.4f, 0.22f), mats.metal, true);
            CreateSlab("CrossBeam", g.transform, new Vector3(0f, 4.3f, 0f), new Vector3(span + 0.44f, 0.24f, 0.24f), mats.ironBorder, false);
            CreateSignBoard(g.transform, new Vector3(0f, 4.3f, -0.18f), Quaternion.identity, new Vector2(4.4f, 1.25f), bg, Color.white, Color.white, title, sub, litShader, false);
        }

        private static void CreateSignBoard(Transform parent, Vector3 localPos, Quaternion localRot, Vector2 size, Color bg, Color border, Color text, string line1, string line2, Shader litShader, bool withPost)
        {
            string safe = (line1 + "_" + line2).Replace(" ", "_").Replace(":", "").Replace("/", "_");
            var tex = SaveTex(ProceduralTextureFactory.CreateSignTexture(bg, border, text, line1, line2), $"Assets/Materials/Tex_Sign_{safe}.png");
            // Unlit or Crisp Matte ensures signboards are NEVER dark/muddy and read 100% right-side-up!
            Material faceMat = VehicleBuilderHelper.MakeMat("Sign_" + safe, litShader, Color.white, 0.25f, 0f);
            faceMat.mainTexture = tex;
            faceMat.mainTextureScale = Vector2.one;
            faceMat.mainTextureOffset = Vector2.zero;
            if (faceMat.HasProperty("_BaseMap"))
            {
                faceMat.SetTexture("_BaseMap", tex);
                faceMat.SetTextureScale("_BaseMap", Vector2.one);
                faceMat.SetTextureOffset("_BaseMap", Vector2.zero);
            }
            EditorUtility.SetDirty(faceMat);

            Material frameMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_IronBorder.mat")
                ?? VehicleBuilderHelper.MakeMat("SignFrameMetal", litShader, new Color(0.24f, 0.27f, 0.31f), 0.50f, 0.78f);
            Material plinthMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_Concrete.mat")
                ?? VehicleBuilderHelper.MakeMat("SignPlinth", litShader, new Color(0.56f, 0.56f, 0.54f), 0.15f, 0f);

            var root = new GameObject("Sign_" + line1);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = localRot;

            // Real aluminum framed backplate
            var frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            frame.name = "FrameBackplate";
            frame.transform.SetParent(root.transform, false);
            frame.transform.localScale = new Vector3(size.x + 0.16f, size.y + 0.16f, 0.08f);
            frame.GetComponent<Renderer>().sharedMaterial = frameMat;
            Object.DestroyImmediate(frame.GetComponent<Collider>());

            // Front face Quad (facing local -Z -> 100% RIGHT-SIDE-UP, LEFT-TO-RIGHT!)
            var front = GameObject.CreatePrimitive(PrimitiveType.Quad);
            front.name = "SignFace_Front";
            front.transform.SetParent(root.transform, false);
            front.transform.localPosition = new Vector3(0f, 0f, -0.046f);
            front.transform.localRotation = Quaternion.identity;
            front.transform.localScale = new Vector3(size.x, size.y, 1f);
            front.GetComponent<Renderer>().sharedMaterial = faceMat;
            Object.DestroyImmediate(front.GetComponent<Collider>());

            // Rear face Quad (facing local +Z -> readable from behind too!)
            var rear = GameObject.CreatePrimitive(PrimitiveType.Quad);
            rear.name = "SignFace_Rear";
            rear.transform.SetParent(root.transform, false);
            rear.transform.localPosition = new Vector3(0f, 0f, 0.046f);
            rear.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            rear.transform.localScale = new Vector3(size.x, size.y, 1f);
            rear.GetComponent<Renderer>().sharedMaterial = faceMat;
            Object.DestroyImmediate(rear.GetComponent<Collider>());

            if (withPost)
            {
                float postX = Mathf.Max(0.4f, size.x * 0.36f);
                float postH = localPos.y + size.y * 0.25f;
                for (int s = -1; s <= 1; s += 2)
                {
                    CreateSlab($"Post_{s}", root.transform, new Vector3(s * postX, -localPos.y * 0.5f, 0f), new Vector3(0.11f, postH, 0.11f), frameMat, true);
                    CreateSlab($"Plinth_{s}", root.transform, new Vector3(s * postX, -localPos.y + 0.12f, 0f), new Vector3(0.32f, 0.24f, 0.32f), plinthMat, false);
                }
            }
        }

        private static void CreateRoadArrow(Transform parent, Vector3 pos, Quaternion rot, float size, Shader litShader)
        {
            string matPath = "Assets/Materials/Mat_RoadArrow.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                var tex = SaveTex(ProceduralTextureFactory.CreateArrowTexture(new Color(0f, 0f, 0f, 0f), new Color(0.95f, 0.95f, 0.92f, 1f), 128), "Assets/Materials/Tex_RoadArrow.png");
                mat = new Material(litShader) { name = "Mat_RoadArrow" };
                mat.mainTexture = tex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.renderQueue = 3000;
                AssetDatabase.CreateAsset(mat, matPath);
            }

            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "RoadArrow";
            q.transform.SetParent(parent, false);
            q.transform.SetPositionAndRotation(pos, rot);
            q.transform.localScale = Vector3.one * size;
            q.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(q.GetComponent<Collider>());
        }

        private static GameObject CreateSlab(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool withCollider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!withCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static void CreateLine(Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            CreateSlab("PaintedLine", parent, localPos, scale, mat, false);
        }

        private static void BuildTree(Transform parent, Vector3 pos, float scale, EnvMats mats)
        {
            var t = new GameObject("Tree_Neem");
            t.transform.SetParent(parent, false);
            t.transform.position = pos;
            t.transform.localScale = Vector3.one * scale;
            // Raised concrete tree-guard ring painted with kerb stripes
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "TreeGuard"; ring.transform.SetParent(t.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.14f, 0f);
            ring.transform.localScale = new Vector3(1.45f, 0.14f, 1.45f);
            ring.GetComponent<Renderer>().sharedMaterial = mats.paver;
            Object.DestroyImmediate(ring.GetComponent<Collider>());

            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.transform.SetParent(t.transform, false);
            trunk.transform.localPosition = new Vector3(0f, 1.85f, 0f);
            trunk.transform.localScale = new Vector3(0.42f, 1.85f, 0.42f);
            trunk.GetComponent<Renderer>().sharedMaterial = mats.trunk;
            Vector3[] lobes = {
                new Vector3(0f, 4.4f, 0f), new Vector3(1.15f, 3.85f, 0.5f),
                new Vector3(-0.95f, 3.95f, -0.6f), new Vector3(0.35f, 5.1f, -0.35f)
            };
            Vector3[] scales = {
                new Vector3(3.6f, 2.6f, 3.6f), new Vector3(2.4f, 1.95f, 2.4f),
                new Vector3(2.6f, 2.05f, 2.6f), new Vector3(2.3f, 1.75f, 2.3f)
            };
            for (int i = 0; i < lobes.Length; i++)
            {
                var crown = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                crown.transform.SetParent(t.transform, false);
                crown.transform.localPosition = lobes[i];
                crown.transform.localScale = scales[i];
                crown.GetComponent<Renderer>().sharedMaterial = (i % 2 == 0) ? mats.foliage : mats.foliageAlt;
                Object.DestroyImmediate(crown.GetComponent<Collider>());
            }
        }

        private static void BuildCitySkyline(Transform parent, EnvMats mats, Shader litShader)
        {
            var city = new GameObject("CitySkyline_Ahmedabad");
            city.transform.SetParent(parent, false);
            Color[] palette =
            {
                new Color(0.95f, 0.90f, 0.80f), // warm cream
                new Color(0.76f, 0.86f, 0.96f), // soft sky blue
                new Color(0.95f, 0.82f, 0.72f), // sunlit peach
                new Color(0.84f, 0.92f, 0.86f), // pastel mint
                new Color(0.88f, 0.88f, 0.92f)  // clean light slate
            };
            var matList = new Material[palette.Length];
            for (int i = 0; i < palette.Length; i++)
                matList[i] = VehicleBuilderHelper.MakeMat($"Mat_CityBldg_{i}", litShader, palette[i], 0.22f, 0.05f);
            var winMat = VehicleBuilderHelper.MakeMat("Mat_CityWindow", litShader, new Color(0.24f, 0.44f, 0.66f), 0.78f, 0.45f);

            int idx = 0;
            // North skyline row behind RTO office
            for (float x = -84f; x <= 84f; x += 22f)
            {
                float h = 11f + (idx % 4) * 5.2f;
                float w = 13f + (idx % 3) * 2.5f;
                float z = 72f + (idx % 2) * 8f;
                SpawnSkylineBlock(city.transform, new Vector3(x, 0f, z), new Vector3(w, h, 11f), matList[idx % matList.Length], winMat, mats.buildingTrim);
                idx++;
            }
            // East & West skyline blocks
            for (float z = -48f; z <= 48f; z += 24f)
            {
                float hE = 9f + (idx % 3) * 5.5f;
                SpawnSkylineBlock(city.transform, new Vector3(95f + (idx % 2) * 7f, 0f, z), new Vector3(12f, hE, 14f), matList[idx % matList.Length], winMat, mats.buildingTrim);
                idx++;
                float hW = 10f + (idx % 4) * 4.5f;
                SpawnSkylineBlock(city.transform, new Vector3(-95f - (idx % 2) * 7f, 0f, z), new Vector3(12f, hW, 14f), matList[idx % matList.Length], winMat, mats.buildingTrim);
                idx++;
            }
            // South distant skyline blocks
            for (float x = -72f; x <= 72f; x += 26f)
            {
                float h = 10f + (idx % 3) * 4.8f;
                SpawnSkylineBlock(city.transform, new Vector3(x, 0f, -76f - (idx % 2) * 6f), new Vector3(15f, h, 11f), matList[idx % matList.Length], winMat, mats.buildingTrim);
                idx++;
            }
        }

        private static void SpawnSkylineBlock(Transform parent, Vector3 basePos, Vector3 size, Material wallMat, Material winMat, Material roofMat)
        {
            var b = new GameObject("CityBlock");
            b.transform.SetParent(parent, false);
            b.transform.position = basePos;
            CreateSlab("Tower", b.transform, new Vector3(0f, size.y * 0.5f, 0f), size, wallMat, false);
            CreateSlab("RoofTrim", b.transform, new Vector3(0f, size.y + 0.35f, 0f), new Vector3(size.x + 0.6f, 0.7f, size.z + 0.6f), roofMat, false);
            // Crisp horizontal glass window bands (classic clean mobile driving game skyline!)
            for (float wy = 3.2f; wy < size.y - 1.5f; wy += 3.2f)
            {
                CreateSlab("WinBand", b.transform, new Vector3(0f, wy, 0f), new Vector3(size.x + 0.14f, 1.35f, size.z + 0.14f), winMat, false);
            }
        }

        private static void BuildSkyClouds(Transform parent, Shader litShader)
        {
            var clouds = new GameObject("SkyClouds");
            clouds.transform.SetParent(parent, false);
            var cloudShader = Shader.Find("Universal Render Pipeline/Unlit") ?? litShader;
            var cloudMat = VehicleBuilderHelper.MakeMat("Mat_SkyCloud", cloudShader, new Color(0.98f, 0.99f, 1.0f), 0f, 0f);
            Vector3[] spots =
            {
                new Vector3(-70f, 62f, 88f), new Vector3(15f, 66f, 96f), new Vector3(84f, 60f, 68f),
                new Vector3(-92f, 64f, -15f), new Vector3(92f, 65f, -45f), new Vector3(-28f, 68f, -92f),
                new Vector3(48f, 63f, -86f)
            };
            for (int i = 0; i < spots.Length; i++)
            {
                var c = new GameObject($"Cloud_{i}");
                c.transform.SetParent(clouds.transform, false);
                c.transform.position = spots[i];
                for (int p = -1; p <= 1; p++)
                {
                    var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    puff.transform.SetParent(c.transform, false);
                    puff.transform.localPosition = new Vector3(p * 6.2f, p == 0 ? 1.8f : 0f, (p % 2) * 1.6f);
                    float r = p == 0 ? 10.5f : 7.8f;
                    puff.transform.localScale = new Vector3(r * 1.4f, r * 0.62f, r);
                    var rend = puff.GetComponent<Renderer>();
                    rend.sharedMaterial = cloudMat;
                    rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    Object.DestroyImmediate(puff.GetComponent<Collider>());
                }
            }
        }

        private static void BuildPerimeterWall(Transform parent, Vector3 center, float length, float rotY, EnvMats mats)
        {
            var g = new GameObject($"PerimeterWall_{center.x:F0}_{center.z:F0}");
            g.transform.SetParent(parent, false);
            g.transform.SetPositionAndRotation(center, Quaternion.Euler(0f, rotY, 0f));
            CreateSlab("WallPanel", g.transform, new Vector3(0f, 1.4f, 0f), new Vector3(length, 2.8f, 0.65f), mats.buildingWall, true);
            CreateSlab("WallCoping", g.transform, new Vector3(0f, 2.9f, 0f), new Vector3(length + 0.3f, 0.22f, 0.88f), mats.buildingTrim, false);
            for (float x = -length * 0.5f; x <= length * 0.5f; x += 12f)
            {
                CreateSlab($"Pilaster_{x:F0}", g.transform, new Vector3(x, 1.55f, 0f), new Vector3(0.75f, 3.1f, 0.96f), mats.concrete, false);
                CreateSlab($"PilasterCap_{x:F0}", g.transform, new Vector3(x, 3.16f, 0f), new Vector3(0.92f, 0.14f, 1.12f), mats.buildingTrim, false);
            }
        }

        private static void BuildJerseyBarrierRow(Transform parent, Vector3 startWorld, Vector3 endWorld, EnvMats mats, bool withReflectors)
        {
            float dist = Vector3.Distance(startWorld, endWorld);
            int count = Mathf.Max(1, Mathf.RoundToInt(dist / 3.4f));
            Vector3 dir = (endWorld - startWorld).normalized;
            Quaternion rot = Quaternion.LookRotation(dir);
            float segLen = (dist / count) - 0.14f;

            var row = new GameObject("JerseyBarrierRow");
            row.transform.SetParent(parent, false);
            for (int i = 0; i < count; i++)
            {
                float t = (i + 0.5f) / count;
                Vector3 pos = Vector3.Lerp(startWorld, endWorld, t);
                var seg = new GameObject($"Barrier_{i}");
                seg.transform.SetParent(row.transform, false);
                seg.transform.SetPositionAndRotation(pos, rot);
                // Stepped concrete Jersey barrier: heavy flared base + tapered upper wall + painted stripe band!
                CreateSlab("Base", seg.transform, new Vector3(0f, 0.14f, 0f), new Vector3(0.62f, 0.28f, segLen), mats.barrierConcrete, true);
                CreateSlab("Mid", seg.transform, new Vector3(0f, 0.44f, 0f), new Vector3(0.42f, 0.34f, segLen), mats.barrierConcrete, false);
                CreateSlab("Top", seg.transform, new Vector3(0f, 0.72f, 0f), new Vector3(0.28f, 0.26f, segLen), (i % 2 == 0) ? mats.kerbYB : mats.kerbRW, false);
                if (withReflectors && i % 2 == 0)
                {
                    CreateSlab("ReflectorPost", seg.transform, new Vector3(0f, 1.02f, 0f), new Vector3(0.06f, 0.38f, 0.14f), mats.coneOrange, false);
                    CreateSlab("ReflectorStrip", seg.transform, new Vector3(0f, 1.12f, 0f), new Vector3(0.07f, 0.10f, 0.15f), mats.studWhite, false);
                }
            }
        }

        private static void CreateCurveChevron(Transform parent, Vector3 worldPos, Quaternion worldRot, EnvMats mats)
        {
            var g = new GameObject("CurveChevronSign");
            g.transform.SetParent(parent, false);
            g.transform.SetPositionAndRotation(worldPos, worldRot);
            CreateSlab("Post", g.transform, new Vector3(0f, 0.75f, 0f), new Vector3(0.09f, 1.5f, 0.09f), mats.metal, true);
            CreateSlab("Backplate", g.transform, new Vector3(0f, 1.38f, 0f), new Vector3(1.18f, 0.62f, 0.06f), mats.metal, false);
            var qF = GameObject.CreatePrimitive(PrimitiveType.Quad);
            qF.name = "ChevronFront"; qF.transform.SetParent(g.transform, false);
            qF.transform.localPosition = new Vector3(0f, 1.38f, -0.036f);
            qF.transform.localScale = new Vector3(1.12f, 0.56f, 1f);
            qF.GetComponent<Renderer>().sharedMaterial = mats.chevronYB;
            Object.DestroyImmediate(qF.GetComponent<Collider>());
            var qR = GameObject.CreatePrimitive(PrimitiveType.Quad);
            qR.name = "ChevronRear"; qR.transform.SetParent(g.transform, false);
            qR.transform.localPosition = new Vector3(0f, 1.38f, 0.036f);
            qR.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            qR.transform.localScale = new Vector3(1.12f, 0.56f, 1f);
            qR.GetComponent<Renderer>().sharedMaterial = mats.chevronYB;
            Object.DestroyImmediate(qR.GetComponent<Collider>());
        }

        private static void CreateSpeedBreaker(Transform parent, Vector3 worldPos, Quaternion worldRot, float width, EnvMats mats)
        {
            var sb = CreateSlab("SpeedBreaker", parent, Vector3.zero, new Vector3(width, 0.045f, 0.85f), mats.speedBreaker, false);
            sb.transform.SetPositionAndRotation(worldPos, worldRot);
        }

        private static void CreateTrafficCone(Transform parent, Vector3 worldPos, EnvMats mats)
        {
            var g = new GameObject("TrafficCone");
            g.transform.SetParent(parent, false);
            g.transform.position = worldPos;
            CreateSlab("RubberBase", g.transform, new Vector3(0f, 0.025f, 0f), new Vector3(0.42f, 0.05f, 0.42f), mats.rubber, false);
            var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = "ConeBody"; body.transform.SetParent(g.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.24f, 0f);
            body.transform.localScale = new Vector3(0.24f, 0.20f, 0.24f);
            body.GetComponent<Renderer>().sharedMaterial = mats.coneOrange;
            Object.DestroyImmediate(body.GetComponent<Collider>());
            var collar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            collar.name = "ReflectiveCollar"; collar.transform.SetParent(g.transform, false);
            collar.transform.localPosition = new Vector3(0f, 0.34f, 0f);
            collar.transform.localScale = new Vector3(0.19f, 0.055f, 0.19f);
            collar.GetComponent<Renderer>().sharedMaterial = mats.whiteLine;
            Object.DestroyImmediate(collar.GetComponent<Collider>());
            var tip = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tip.name = "ConeTip"; tip.transform.SetParent(g.transform, false);
            tip.transform.localPosition = new Vector3(0f, 0.47f, 0f);
            tip.transform.localScale = new Vector3(0.10f, 0.11f, 0.10f);
            tip.GetComponent<Renderer>().sharedMaterial = mats.coneOrange;
            Object.DestroyImmediate(tip.GetComponent<Collider>());
        }

        private static void CreateConcreteBollard(Transform parent, Vector3 localPos, EnvMats mats)
        {
            var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            post.name = "ConcreteBollard"; post.transform.SetParent(parent, false);
            post.transform.localPosition = localPos + new Vector3(0f, 0.42f, 0f);
            post.transform.localScale = new Vector3(0.20f, 0.42f, 0.20f);
            post.GetComponent<Renderer>().sharedMaterial = mats.kerbYB;
            Object.DestroyImmediate(post.GetComponent<Collider>());
        }

        private static void CreateRoadStud(Transform parent, Vector3 worldPos, Material mat)
        {
            var stud = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stud.name = "RoadStud"; stud.transform.SetParent(parent, false);
            stud.transform.position = worldPos;
            stud.transform.localScale = new Vector3(0.16f, 0.03f, 0.16f);
            stud.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(stud.GetComponent<Collider>());
        }

        private static void CreateManhole(Transform parent, Vector3 worldPos, EnvMats mats)
        {
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "ManholeRing"; ring.transform.SetParent(parent, false);
            ring.transform.position = worldPos;
            ring.transform.localScale = new Vector3(0.86f, 0.015f, 0.86f);
            ring.GetComponent<Renderer>().sharedMaterial = mats.concrete;
            Object.DestroyImmediate(ring.GetComponent<Collider>());
            var lid = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            lid.name = "ManholeCover"; lid.transform.SetParent(parent, false);
            lid.transform.position = worldPos + new Vector3(0f, 0.008f, 0f);
            lid.transform.localScale = new Vector3(0.68f, 0.015f, 0.68f);
            lid.GetComponent<Renderer>().sharedMaterial = mats.metal;
            Object.DestroyImmediate(lid.GetComponent<Collider>());
        }

        private static void BuildShrubCluster(Transform parent, Vector3 worldPos, float scale, EnvMats mats)
        {
            var g = new GameObject("IslandPlanter");
            g.transform.SetParent(parent, false);
            g.transform.position = worldPos;
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "PlanterBed"; ring.transform.SetParent(g.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.10f, 0f);
            ring.transform.localScale = new Vector3(2.8f * scale, 0.10f, 2.8f * scale);
            ring.GetComponent<Renderer>().sharedMaterial = mats.concrete;
            Object.DestroyImmediate(ring.GetComponent<Collider>());
            var turf = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            turf.name = "PlanterTurf"; turf.transform.SetParent(g.transform, false);
            turf.transform.localPosition = new Vector3(0f, 0.21f, 0f);
            turf.transform.localScale = new Vector3(2.4f * scale, 0.04f, 2.4f * scale);
            turf.GetComponent<Renderer>().sharedMaterial = mats.lawn;
            Object.DestroyImmediate(turf.GetComponent<Collider>());
            Vector3[] offsets = { Vector3.zero, new Vector3(0.75f, 0f, 0.45f), new Vector3(-0.72f, 0f, -0.35f), new Vector3(0.15f, 0f, -0.82f) };
            for (int i = 0; i < offsets.Length; i++)
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                s.name = $"Shrub_{i}"; s.transform.SetParent(g.transform, false);
                float r = (i == 0 ? 1.15f : 0.72f) * scale;
                s.transform.localPosition = offsets[i] * scale + new Vector3(0f, r * 0.45f + 0.18f, 0f);
                s.transform.localScale = new Vector3(r, r * 0.78f, r);
                s.GetComponent<Renderer>().sharedMaterial = (i % 2 == 0) ? mats.foliage : mats.foliageAlt;
                Object.DestroyImmediate(s.GetComponent<Collider>());
            }
        }

        private static Light BuildLampPost(Transform parent, Vector3 pos, EnvMats mats)
        {
            var p = new GameObject("LightMast");
            p.transform.SetParent(parent, false);
            p.transform.position = pos;
            CreateSlab("Pole", p.transform, new Vector3(0f, 4.2f, 0f), new Vector3(0.16f, 8.4f, 0.16f), mats.metal, true);
            CreateSlab("LampHead", p.transform, new Vector3(0f, 8.4f, 0.6f), new Vector3(0.55f, 0.16f, 1.2f), mats.guardRail, false);
            var lObj = new GameObject("LampLight");
            lObj.transform.SetParent(p.transform, false);
            lObj.transform.localPosition = new Vector3(0f, 8.1f, 0.8f);
            var lt = lObj.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(1.0f, 0.88f, 0.65f);
            lt.range = 32f;
            lt.intensity = 2.6f;
            lt.enabled = false;
            return lt;
        }

        private static Transform MakeSpawn(Transform parent, string name, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            return go.transform;
        }

        private static void RegisterSceneInBuildSettings(string path)
        {
            var scenes = new[] { new EditorBuildSettingsScene(path, true) };
            EditorBuildSettings.scenes = scenes;
        }

        // --- Professional UI Builder ---

        private static void BuildSimulatorUI(
            TestManager testMgr, TestEvaluator testEval, ViolationManager vMgr, ResultsManager rMgr,
            VehicleController car, CameraSwitcher camSwitcher, ParkingEvaluator parkingEval, SlopeEvaluator slopeEval, EnvironmentLifeController envLife)
        {
            var canvasObj = new GameObject("SimulatorCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var ui = canvasObj.AddComponent<UIManager>();
            ui.testManager = testMgr;
            ui.testEvaluator = testEval;
            ui.violationManager = vMgr;
            ui.resultsManager = rMgr;
            ui.vehicle = car;
            ui.vehicleAudio = car.GetComponent<VehicleAudioController>();
            ui.inputManager = car.inputManager;
            ui.cameraSwitcher = camSwitcher;
            ui.slopeEvaluator = slopeEval;
            ui.environmentLife = envLife;
            ui.activeSlopeEvaluator = slopeEval;
            ui.activeParkingEvaluator = parkingEval;

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            Color cardDark = new Color(0.06f, 0.09f, 0.13f, 0.88f);
            Color accentBlue = new Color(0.11f, 0.45f, 0.82f, 1f);
            Color accentGreen = new Color(0.12f, 0.58f, 0.32f, 1f);
            Color accentSlate = new Color(0.22f, 0.28f, 0.36f, 1f);

            // 1. Main Menu Panel (translucent so the live 3D RTO track & sculpted car shine behind it!)
            var mainMenu = CreatePanel("MainMenuPanel", canvasObj.transform, Vector2.zero, Vector2.one, new Color(0.05f, 0.08f, 0.12f, 0.36f));
            var card = CreateBoxPanel("MenuCard", mainMenu.transform, new Vector2(0.5f, 0.5f), new Vector2(680f, 520f), cardDark);
            CreateText("Title", card.transform, "AHMEDABAD RTO\n3D DRIVING TEST SIMULATOR", new Vector2(0f, 175f), new Vector2(620f, 95f), 34, TextAnchor.MiddleCenter, font, Color.white, FontStyle.Bold);
            CreateText("Sub", card.transform, "GJ-01 Automated Track Layout  •  Figure-8  •  Gradient  •  Parallel Parking  •  Reverse-S", new Vector2(0f, 108f), new Vector2(620f, 36f), 16, TextAnchor.MiddleCenter, font, new Color(0.76f, 0.85f, 0.94f), FontStyle.Normal);

            var btnTest = CreateButton("Btn_StartTest", card.transform, "START RTO TEST", new Vector2(0f, 36f), new Vector2(360f, 56f), accentGreen, font, 20);
            var btnPractice = CreateButton("Btn_Practice", card.transform, "PRACTICE MODE (GUIDED)", new Vector2(0f, -34f), new Vector2(360f, 52f), accentBlue, font, 18);
            var btnFree = CreateButton("Btn_FreeDrive", card.transform, "FREE DRIVE", new Vector2(0f, -100f), new Vector2(360f, 48f), accentSlate, font, 18);
            var btnSettings = CreateButton("Btn_Settings", card.transform, "SETTINGS", new Vector2(0f, -162f), new Vector2(360f, 46f), new Color(0.18f, 0.22f, 0.28f, 1f), font, 17);
            ui.bestScoreText = CreateText("BestScore", card.transform, "BEST PASS: --:--", new Vector2(0f, -202f), new Vector2(620f, 24f), 14, TextAnchor.MiddleCenter, font, new Color(0.38f, 0.90f, 0.56f), FontStyle.Bold);
            CreateText("ControlsHint", card.transform, "WASD Drive | Space Handbrake | B Belt | Z/X Signals | F Horn | L Lights | M Mute | V Camera | Q/E/R Gears", new Vector2(0f, -230f), new Vector2(650f, 26f), 12, TextAnchor.MiddleCenter, font, new Color(0.68f, 0.76f, 0.84f), FontStyle.Normal);

            UnityEditor.Events.UnityEventTools.AddPersistentListener(btnTest.onClick, ui.OnClickStartRTOTest);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(btnPractice.onClick, ui.OnClickStartPractice);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(btnFree.onClick, ui.OnClickStartFreeDrive);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(btnSettings.onClick, ui.OnClickOpenSettings);

            ui.mainMenuPanel = mainMenu;

            // 2. HUD Panel
            var hud = CreatePanel("HudPanel", canvasObj.transform, Vector2.zero, Vector2.one, Color.clear);
            ui.hudPanel = hud;

            // Top-left stage info card
            var stageBox = CreateAnchoredCard("StageCard", hud.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -20f), new Vector2(460f, 128f), cardDark);
            ui.modeBadgeText = CreateText("ModeBadge", stageBox.transform, "RTO TEST MODE", new Vector2(0f, 44f), new Vector2(430f, 24f), 14, TextAnchor.MiddleLeft, font, new Color(0.45f, 0.82f, 1f), FontStyle.Bold);
            ui.stageTitleText = CreateText("StageTitle", stageBox.transform, "Stage 1: Entry & Curved Track", new Vector2(0f, 18f), new Vector2(430f, 28f), 20, TextAnchor.MiddleLeft, font, Color.white, FontStyle.Bold);
            ui.stageInstructionText = CreateText("StageDesc", stageBox.transform, "Fasten seatbelt (B) and follow the marked lane.", new Vector2(0f, -20f), new Vector2(430f, 46f), 13, TextAnchor.UpperLeft, font, new Color(0.84f, 0.88f, 0.92f), FontStyle.Normal);
            ui.stageProgressPills = new Image[5];
            string[] pillLabels = { "SLOPE", "PARK", "8", "REV-S", "EXIT" };
            for (int i = 0; i < 5; i++)
            {
                var pill = CreateBoxPanel($"StagePill_{i}", stageBox.transform, new Vector2(0.5f, 0.5f), new Vector2(78f, 18f), new Color(0.20f, 0.26f, 0.34f, 0.75f));
                pill.GetComponent<RectTransform>().anchoredPosition = new Vector2(-170f + i * 85f, -52f);
                CreateText("L", pill.transform, pillLabels[i], Vector2.zero, new Vector2(74f, 16f), 10, TextAnchor.MiddleCenter, font, Color.white, FontStyle.Bold);
                ui.stageProgressPills[i] = pill.GetComponent<Image>();
            }

            // Top-right status card (Timer, Faults, Camera switch, Mute, Pause)
            var topRight = CreateAnchoredCard("TopRightCard", hud.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -20f), new Vector2(316f, 124f), cardDark);
            ui.timerText = CreateText("Timer", topRight.transform, "00:00", new Vector2(-82f, 36f), new Vector2(125f, 34f), 26, TextAnchor.MiddleLeft, font, Color.white, FontStyle.Bold);
            ui.slopeGradeText = CreateText("SlopeGrade", topRight.transform, "GRADE: 0.0%", new Vector2(72f, 36f), new Vector2(130f, 24f), 13, TextAnchor.MiddleRight, font, new Color(0.68f, 0.84f, 0.96f), FontStyle.Bold);
            ui.violationCountText = CreateText("Faults", topRight.transform, "Faults: 0 (0 pts)", new Vector2(0f, 4f), new Vector2(280f, 24f), 15, TextAnchor.MiddleLeft, font, new Color(1f, 0.82f, 0.35f), FontStyle.Bold);
            var camBtn = CreateButton("Btn_CamSwitch", topRight.transform, "CAM: TPP (V)", new Vector2(-86f, -34f), new Vector2(114f, 32f), accentBlue, font, 12);
            ui.cameraButtonText = camBtn.GetComponentInChildren<Text>();
            UnityEditor.Events.UnityEventTools.AddPersistentListener(camBtn.onClick, ui.OnClickCameraSwitch);
            var beltBtn = CreateButton("Btn_Seatbelt", topRight.transform, "BELT (B)", new Vector2(14f, -34f), new Vector2(76f, 32f), new Color(0.75f, 0.16f, 0.14f, 0.92f), font, 11);
            ui.seatbeltBadge = beltBtn.GetComponent<Image>();
            ui.seatbeltStatusText = beltBtn.GetComponentInChildren<Text>();
            UnityEditor.Events.UnityEventTools.AddPersistentListener(beltBtn.onClick, ui.OnClickToggleSeatbelt);
            var muteBtn = CreateButton("Btn_Mute", topRight.transform, "SFX ON", new Vector2(86f, -34f), new Vector2(58f, 32f), accentSlate, font, 11);
            ui.muteButtonText = muteBtn.GetComponentInChildren<Text>();
            UnityEditor.Events.UnityEventTools.AddPersistentListener(muteBtn.onClick, ui.OnClickToggleMute);
            var pauseBtn = CreateButton("Btn_HudPause", topRight.transform, "II", new Vector2(134f, -34f), new Vector2(30f, 32f), accentSlate, font, 12);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(pauseBtn.onClick, ui.OnClickTogglePause);

            // Bottom-right cluster (Speed, Gear, RPM, Indicators, Handbrake, Pedal bars)
            var cluster = CreateAnchoredCard("HudCluster", hud.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 20f), new Vector2(262f, 152f), cardDark);
            ui.speedText = CreateText("Speed", cluster.transform, "0", new Vector2(-54f, 28f), new Vector2(115f, 68f), 54, TextAnchor.MiddleCenter, font, Color.white, FontStyle.Bold);
            CreateText("KmhUnit", cluster.transform, "KM/H", new Vector2(-54f, -12f), new Vector2(100f, 20f), 13, TextAnchor.MiddleCenter, font, new Color(0.72f, 0.80f, 0.88f), FontStyle.Bold);
            ui.gearText = CreateText("Gear", cluster.transform, "N", new Vector2(68f, 30f), new Vector2(78f, 64f), 46, TextAnchor.MiddleCenter, font, new Color(0.32f, 0.88f, 1f), FontStyle.Bold);
            ui.rpmText = CreateText("RPM", cluster.transform, "800 RPM", new Vector2(68f, -12f), new Vector2(105f, 22f), 13, TextAnchor.MiddleCenter, font, new Color(0.8f, 0.84f, 0.9f), FontStyle.Normal);
            ui.leftIndicatorText = CreateText("IndL", cluster.transform, "◀", new Vector2(-90f, -38f), new Vector2(36f, 26f), 20, TextAnchor.MiddleCenter, font, Color.gray, FontStyle.Bold);
            ui.rightIndicatorText = CreateText("IndR", cluster.transform, "▶", new Vector2(-48f, -38f), new Vector2(36f, 26f), 20, TextAnchor.MiddleCenter, font, Color.gray, FontStyle.Bold);
            ui.handbrakeStatusText = CreateText("Handbrake", cluster.transform, "HANDBRAKE ON", new Vector2(46f, -38f), new Vector2(142f, 22f), 12, TextAnchor.MiddleRight, font, new Color(1f, 0.35f, 0.25f), FontStyle.Bold);
            ui.clutchBarFill = CreatePedalBar(cluster.transform, "C", new Vector2(-78f, -60f), new Color(0.22f, 0.74f, 0.98f), font);
            ui.brakeBarFill = CreatePedalBar(cluster.transform, "B", new Vector2(0f, -60f), new Color(0.94f, 0.26f, 0.26f), font);
            ui.accelBarFill = CreatePedalBar(cluster.transform, "A", new Vector2(78f, -60f), new Color(0.18f, 0.82f, 0.42f), font);

            // Crisp HD Minimap bottom-left with baked stage labels + pulsing target dot!
            var miniCard = CreateAnchoredCard("MinimapCard", hud.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(20f, 20f), new Vector2(280f, 212f), cardDark);
            var miniRawObj = new GameObject("MinimapTrackImg", typeof(RectTransform), typeof(RawImage));
            miniRawObj.transform.SetParent(miniCard.transform, false);
            var miniRawRt = miniRawObj.GetComponent<RectTransform>();
            miniRawRt.anchorMin = Vector2.zero; miniRawRt.anchorMax = Vector2.one;
            miniRawRt.offsetMin = new Vector2(5f, 5f); miniRawRt.offsetMax = new Vector2(-5f, -5f);
            var miniTex = SaveTex(MinimapTextureGenerator.CreateTrackMinimap(ui.mapWorldBounds, 880, 664), "Assets/Materials/Tex_MinimapGJ01.png");
            miniRawObj.GetComponent<RawImage>().texture = miniTex;
            ui.minimapArea = miniRawRt;
            var tgtDot = CreateBoxPanel("TargetDot", miniRawObj.transform, new Vector2(0.5f, 0.5f), new Vector2(12f, 12f), new Color(1f, 0.85f, 0.16f, 0.92f));
            ui.minimapTargetDot = tgtDot.GetComponent<RectTransform>();
            var carDot = CreateBoxPanel("CarDot", miniRawObj.transform, new Vector2(0.5f, 0.5f), new Vector2(11f, 15f), new Color(0.22f, 0.90f, 1f));
            ui.minimapCarDot = carDot.GetComponent<RectTransform>();

            // Always-visible Live Action Guidance Banner (top-center!)
            var actionBanner = CreateAnchoredCard("NextActionBanner", hud.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(580f, 44f), new Color(0.08f, 0.40f, 0.72f, 0.92f));
            ui.nextActionBg = actionBanner.GetComponent<Image>();
            ui.nextActionText = CreateText("NextActionText", actionBanner.transform, "STEP 1: Press [B] to Fasten Seatbelt", Vector2.zero, new Vector2(556f, 38f), 17, TextAnchor.MiddleCenter, font, Color.white, FontStyle.Bold);

            // Practice restart & stage jump bar (new RTO order: Slope -> Park -> 8 -> Rev-S -> Exit)
            var practiceBar = CreateAnchoredCard("PracticeBar", hud.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(520f, 44f), cardDark);
            var btnRetryStage = CreateButton("Btn_RetryStage", practiceBar.transform, "RETRY STAGE", new Vector2(-186f, 0f), new Vector2(124f, 32f), accentSlate, font, 12);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(btnRetryStage.onClick, ui.OnClickRestartStage);
            string[] jumpLabels = { "Slope", "Park", "8", "Rev-S", "Exit" };
            int[] jumpIds = { (int)TestStageId.GradientSlope, (int)TestStageId.ParallelParking, (int)TestStageId.Figure8, (int)TestStageId.ReverseS, (int)TestStageId.FinalExit };
            for (int i = 0; i < 5; i++)
            {
                var jb = CreateButton($"Btn_Jump_{i}", practiceBar.transform, jumpLabels[i], new Vector2(-78f + i * 68f, 0f), new Vector2(62f, 32f), accentSlate, font, 12);
                UnityEditor.Events.UnityEventTools.AddIntPersistentListener(jb.onClick, ui.OnClickJumpStage, jumpIds[i]);
            }
            ui.practiceControlsBar = practiceBar;

            // Toast notification banner (below NextActionBanner so they never overlap!)
            var toast = CreateAnchoredCard("FeedbackToast", hud.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(560f, 48f), new Color(0.15f, 0.2f, 0.28f, 0.92f));
            ui.feedbackToastBg = toast.GetComponent<Image>();
            ui.feedbackToastText = CreateText("ToastText", toast.transform, "", Vector2.zero, new Vector2(536f, 44f), 17, TextAnchor.MiddleCenter, font, Color.white, FontStyle.Bold);
            toast.SetActive(false);

            // Parking / Slope ultrasonic proximity widget
            var sensorCard = CreateAnchoredCard("SensorWidget", hud.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 82f), new Vector2(310f, 76f), cardDark);
            var sensorUI = hud.AddComponent<ParkingSensorUI>();
            sensorUI.parkingEvaluator = parkingEval;
            sensorUI.slopeEvaluator = slopeEval;
            sensorUI.container = sensorCard;
            sensorUI.statusLabel = CreateText("SensorStatus", sensorCard.transform, "REVERSE INTO BAY", new Vector2(0f, 20f), new Vector2(288f, 22f), 13, TextAnchor.MiddleCenter, font, new Color(1f, 0.85f, 0.35f), FontStyle.Bold);
            sensorUI.distanceLabel = CreateText("SensorDist", sensorCard.transform, "SENSOR: CLEAR", new Vector2(0f, -20f), new Vector2(288f, 20f), 13, TextAnchor.MiddleCenter, font, Color.white, FontStyle.Normal);
            sensorUI.distanceBars = new Image[5];
            for (int i = 0; i < 5; i++)
            {
                var bar = CreateBoxPanel($"Bar_{i}", sensorCard.transform, new Vector2(0.5f, 0.5f), new Vector2(46f, 10f), Color.green);
                bar.GetComponent<RectTransform>().anchoredPosition = new Vector2((i - 2) * 52f, 0f);
                sensorUI.distanceBars[i] = bar.GetComponent<Image>();
            }
            sensorCard.SetActive(false);

            // 3. Pause Panel
            var pause = CreatePanel("PausePanel", canvasObj.transform, Vector2.zero, Vector2.one, new Color(0.03f, 0.05f, 0.08f, 0.72f));
            var pCard = CreateBoxPanel("PauseCard", pause.transform, new Vector2(0.5f, 0.5f), new Vector2(400f, 340f), cardDark);
            CreateText("PauseTitle", pCard.transform, "SIMULATION PAUSED", new Vector2(0f, 118f), new Vector2(350f, 44f), 26, TextAnchor.MiddleCenter, font, Color.white, FontStyle.Bold);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(CreateButton("Btn_Resume", pCard.transform, "RESUME", new Vector2(0f, 52f), new Vector2(280f, 44f), accentGreen, font, 17).onClick, ui.OnClickResume);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(CreateButton("Btn_Restart", pCard.transform, "RESTART TEST", new Vector2(0f, -4f), new Vector2(280f, 44f), accentBlue, font, 17).onClick, ui.OnClickRestart);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(CreateButton("Btn_PauseSettings", pCard.transform, "SETTINGS", new Vector2(0f, -60f), new Vector2(280f, 44f), accentSlate, font, 17).onClick, ui.OnClickOpenSettings);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(CreateButton("Btn_Menu", pCard.transform, "MAIN MENU", new Vector2(0f, -116f), new Vector2(280f, 44f), new Color(0.48f, 0.16f, 0.16f, 1f), font, 17).onClick, ui.OnClickMainMenu);
            pause.SetActive(false);
            ui.pausePanel = pause;

            // 4. Settings Panel
            var settings = CreatePanel("SettingsPanel", canvasObj.transform, Vector2.zero, Vector2.one, new Color(0.03f, 0.05f, 0.08f, 0.80f));
            var sCard = CreateBoxPanel("SettingsCard", settings.transform, new Vector2(0.5f, 0.5f), new Vector2(540f, 510f), cardDark);
            CreateText("SettingsTitle", sCard.transform, "SIMULATOR SETTINGS", new Vector2(0f, 212f), new Vector2(460f, 42f), 26, TextAnchor.MiddleCenter, font, Color.white, FontStyle.Bold);
            CreateText("TxLabel", sCard.transform, "Transmission:  (Switchable anytime)", new Vector2(0f, 160f), new Vector2(430f, 24f), 15, TextAnchor.MiddleLeft, font, new Color(0.84f, 0.9f, 0.96f), FontStyle.Normal);
            ui.transmissionDropdown = CreateDropdown(sCard.transform, new Vector2(0f, 126f), new Vector2(430f, 36f), font, new[] { "Manual (With Clutch)", "Manual (Auto-Clutch)", "Automatic (D/R)" });
            CreateText("LightLabel", sCard.transform, "Lighting / Time of Day", new Vector2(0f, 78f), new Vector2(430f, 24f), 15, TextAnchor.MiddleLeft, font, new Color(0.84f, 0.9f, 0.96f), FontStyle.Normal);
            ui.lightingDropdown = CreateDropdown(sCard.transform, new Vector2(0f, 44f), new Vector2(430f, 36f), font, new[] { "Afternoon Sun", "Golden Dusk", "Night Test (Headlights)" });
            CreateText("VolLabel", sCard.transform, "Audio Volume", new Vector2(0f, -2f), new Vector2(430f, 24f), 15, TextAnchor.MiddleLeft, font, new Color(0.84f, 0.9f, 0.96f), FontStyle.Normal);
            ui.volumeSlider = CreateSlider(sCard.transform, new Vector2(0f, -30f), new Vector2(430f, 24f), 0f, 1f, 0.75f);
            CreateText("SteerLabel", sCard.transform, "Steering Sensitivity", new Vector2(0f, -68f), new Vector2(430f, 24f), 15, TextAnchor.MiddleLeft, font, new Color(0.84f, 0.9f, 0.96f), FontStyle.Normal);
            ui.steerSensSlider = CreateSlider(sCard.transform, new Vector2(0f, -96f), new Vector2(430f, 24f), 0.4f, 2.0f, 1.0f);
            ui.mirrorToggle = CreateToggle(sCard.transform, "Enable Live FPP Mirrors", new Vector2(0f, -138f), new Vector2(430f, 26f), font, true);
            ui.strictRollbackToggle = CreateToggle(sCard.transform, "Strict 30 cm Slope Rollback Limit", new Vector2(0f, -172f), new Vector2(430f, 26f), font, true);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(CreateButton("Btn_CloseSettings", sCard.transform, "DONE", new Vector2(0f, -218f), new Vector2(220f, 42f), accentBlue, font, 17).onClick, ui.OnClickCloseSettings);
            settings.SetActive(false);
            ui.settingsPanel = settings;

            // 5. Results Panel
            var results = CreatePanel("ResultsPanel", canvasObj.transform, Vector2.zero, Vector2.one, new Color(0.03f, 0.05f, 0.08f, 0.88f));
            var rCard = CreateBoxPanel("ResultsCard", results.transform, new Vector2(0.5f, 0.5f), new Vector2(860f, 620f), cardDark);
            var banner = CreateBoxPanel("OutcomeBanner", rCard.transform, new Vector2(0.5f, 1f), new Vector2(860f, 76f), accentGreen);
            banner.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -38f);
            ui.resultBannerImage = banner.GetComponent<Image>();
            ui.resultOutcomeTitle = CreateText("OutcomeText", banner.transform, "TEST RESULT: PASS", Vector2.zero, new Vector2(820f, 60f), 32, TextAnchor.MiddleCenter, font, Color.white, FontStyle.Bold);
            ui.resultSummaryText = CreateText("SummaryText", rCard.transform, "", new Vector2(0f, 198f), new Vector2(800f, 64f), 16, TextAnchor.MiddleCenter, font, new Color(0.9f, 0.94f, 0.98f), FontStyle.Bold);
            ui.resultDetailsText = CreateText("DetailsText", rCard.transform, "", new Vector2(0f, 28f), new Vector2(800f, 250f), 14, TextAnchor.UpperLeft, font, new Color(0.86f, 0.90f, 0.94f), FontStyle.Normal);
            ui.resultDetailsText.supportRichText = true;
            ui.resultSuggestionsText = CreateText("SuggestionsText", rCard.transform, "", new Vector2(0f, -155f), new Vector2(800f, 110f), 14, TextAnchor.UpperLeft, font, new Color(0.76f, 0.92f, 0.78f), FontStyle.Normal);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(CreateButton("Btn_RetryResult", rCard.transform, "TRY AGAIN", new Vector2(-130f, -262f), new Vector2(220f, 44f), accentBlue, font, 17).onClick, ui.OnClickRestart);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(CreateButton("Btn_MenuResult", rCard.transform, "MAIN MENU", new Vector2(130f, -262f), new Vector2(220f, 44f), accentSlate, font, 17).onClick, ui.OnClickMainMenu);
            results.SetActive(false);
            ui.resultsPanel = results;
        }

        // --- UI Factory Helpers ---

        private static GameObject CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = color;
            return go;
        }

        private static GameObject CreateBoxPanel(string name, Transform parent, Vector2 anchor, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor; rt.anchorMax = anchor;
            rt.sizeDelta = size; rt.anchoredPosition = Vector2.zero;
            go.GetComponent<Image>().color = color;
            return go;
        }

        private static GameObject CreateAnchoredCard(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor; rt.anchorMax = anchor;
            rt.pivot = pivot; rt.anchoredPosition = pos; rt.sizeDelta = size;
            go.GetComponent<Image>().color = color;
            return go;
        }

        private static Text CreateText(string name, Transform parent, string content, Vector2 pos, Vector2 size, int fontSize, TextAnchor align, Font font, Color color, FontStyle style)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var t = go.GetComponent<Text>();
            t.text = content; t.font = font; t.fontSize = fontSize;
            t.alignment = align; t.color = color; t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private static Button CreateButton(string name, Transform parent, string label, Vector2 pos, Vector2 size, Color bgColor, Font font, int fontSize)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            go.GetComponent<Image>().color = bgColor;
            CreateText("Label", go.transform, label, Vector2.zero, size - new Vector2(10f, 4f), fontSize, TextAnchor.MiddleCenter, font, Color.white, FontStyle.Bold);
            return go.GetComponent<Button>();
        }

        private static Slider CreateSlider(Transform parent, Vector2 pos, Vector2 size, float min, float max, float val)
        {
            var go = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var bg = CreatePanel("Bg", go.transform, new Vector2(0f, 0.3f), new Vector2(1f, 0.7f), new Color(0.22f, 0.25f, 0.3f));
            var fillArea = CreatePanel("FillArea", go.transform, new Vector2(0f, 0.3f), new Vector2(1f, 0.7f), Color.clear);
            var fill = CreatePanel("Fill", fillArea.transform, Vector2.zero, Vector2.one, new Color(0.2f, 0.65f, 1f));
            var handle = CreateBoxPanel("Handle", go.transform, new Vector2(0.5f, 0.5f), new Vector2(18f, 24f), Color.white);
            var sl = go.GetComponent<Slider>();
            sl.minValue = min; sl.maxValue = max; sl.value = val;
            sl.fillRect = fill.GetComponent<RectTransform>();
            sl.handleRect = handle.GetComponent<RectTransform>();
            sl.targetGraphic = handle.GetComponent<Image>();
            return sl;
        }

        private static Dropdown CreateDropdown(Transform parent, Vector2 pos, Vector2 size, Font font, string[] options)
        {
            var go = new GameObject("Dropdown", typeof(RectTransform), typeof(Image), typeof(Dropdown));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            go.GetComponent<Image>().color = new Color(0.16f, 0.20f, 0.26f, 1f);

            var caption = CreateText("Label", go.transform, options[1], new Vector2(-12f, 0f), size - new Vector2(36f, 4f), 15, TextAnchor.MiddleLeft, font, Color.white, FontStyle.Normal);
            CreateText("Arrow", go.transform, "▼", new Vector2(size.x * 0.5f - 18f, 0f), new Vector2(24f, size.y), 12, TextAnchor.MiddleCenter, font, Color.white, FontStyle.Normal);

            // Functional ScrollRect Template (required by UnityEngine.UI.Dropdown)
            var templateGo = new GameObject("Template", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            templateGo.transform.SetParent(go.transform, false);
            var tRt = templateGo.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0f, 0f); tRt.anchorMax = new Vector2(1f, 0f);
            tRt.pivot = new Vector2(0.5f, 1f); tRt.anchoredPosition = Vector2.zero;
            tRt.sizeDelta = new Vector2(0f, 120f);
            templateGo.GetComponent<Image>().color = new Color(0.11f, 0.14f, 0.19f, 0.98f);

            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
            viewport.transform.SetParent(templateGo.transform, false);
            var vRt = viewport.GetComponent<RectTransform>();
            vRt.anchorMin = Vector2.zero; vRt.anchorMax = Vector2.one;
            vRt.offsetMin = Vector2.zero; vRt.offsetMax = Vector2.zero;
            viewport.GetComponent<Mask>().showMaskGraphic = false;
            viewport.GetComponent<Image>().color = Color.white;

            var content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(viewport.transform, false);
            var cRt = content.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f); cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f); cRt.sizeDelta = new Vector2(0f, 34f);

            var item = new GameObject("Item", typeof(RectTransform), typeof(Toggle));
            item.transform.SetParent(content.transform, false);
            var iRt = item.GetComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0f, 0.5f); iRt.anchorMax = new Vector2(1f, 0.5f);
            iRt.sizeDelta = new Vector2(0f, 34f);

            var itemBg = CreatePanel("Item Background", item.transform, Vector2.zero, Vector2.one, new Color(0.18f, 0.25f, 0.34f, 1f));
            var itemCheck = CreateBoxPanel("Item Checkmark", item.transform, new Vector2(0f, 0.5f), new Vector2(12f, 12f), new Color(0.25f, 0.85f, 0.45f));
            itemCheck.GetComponent<RectTransform>().anchoredPosition = new Vector2(16f, 0f);
            var itemLabel = CreateText("Item Label", item.transform, "Option", new Vector2(12f, 0f), new Vector2(size.x - 42f, 30f), 14, TextAnchor.MiddleLeft, font, Color.white, FontStyle.Normal);

            var toggle = item.GetComponent<Toggle>();
            toggle.targetGraphic = itemBg.GetComponent<Image>();
            toggle.graphic = itemCheck.GetComponent<Image>();

            var scroll = templateGo.GetComponent<ScrollRect>();
            scroll.content = cRt;
            scroll.viewport = vRt;
            scroll.horizontal = false;
            scroll.vertical = true;
            templateGo.SetActive(false);

            var dd = go.GetComponent<Dropdown>();
            dd.targetGraphic = go.GetComponent<Image>();
            dd.template = tRt;
            dd.captionText = caption;
            dd.itemText = itemLabel;
            dd.options.Clear();
            foreach (var o in options) dd.options.Add(new Dropdown.OptionData(o));
            dd.value = 1;
            dd.RefreshShownValue();
            return dd;
        }

        private static Image CreatePedalBar(Transform parent, string lbl, Vector2 pos, Color fillColor, Font font)
        {
            CreateText("PLbl_" + lbl, parent, lbl, pos + new Vector2(-30f, 0f), new Vector2(14f, 14f), 10, TextAnchor.MiddleCenter, font, new Color(0.75f, 0.82f, 0.90f), FontStyle.Bold);
            var track = CreateBoxPanel("PTrack_" + lbl, parent, new Vector2(0.5f, 0.5f), new Vector2(48f, 7f), new Color(0.14f, 0.19f, 0.25f, 1f));
            track.GetComponent<RectTransform>().anchoredPosition = pos + new Vector2(4f, 0f);
            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(track.transform, false);
            var fRt = fillGo.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero; fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero; fRt.offsetMax = Vector2.zero;
            var img = fillGo.GetComponent<Image>();
            img.color = fillColor;
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillAmount = 0f;
            return img;
        }

        private static Toggle CreateToggle(Transform parent, string label, Vector2 pos, Vector2 size, Font font, bool defaultOn)
        {
            var go = new GameObject("Toggle_" + label, typeof(RectTransform), typeof(Toggle));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;

            var bg = CreateBoxPanel("Bg", go.transform, new Vector2(0f, 0.5f), new Vector2(22f, 22f), new Color(0.16f, 0.20f, 0.26f, 1f));
            bg.GetComponent<RectTransform>().anchoredPosition = new Vector2(12f, 0f);
            var check = CreateBoxPanel("Check", bg.transform, new Vector2(0.5f, 0.5f), new Vector2(12f, 12f), new Color(0.22f, 0.85f, 0.45f, 1f));
            CreateText("Label", go.transform, label, new Vector2(18f, 0f), new Vector2(size.x - 36f, size.y), 14, TextAnchor.MiddleLeft, font, new Color(0.88f, 0.92f, 0.96f), FontStyle.Normal);

            var tg = go.GetComponent<Toggle>();
            tg.targetGraphic = bg.GetComponent<Image>();
            tg.graphic = check.GetComponent<Image>();
            tg.isOn = defaultOn;
            return tg;
        }
    }
}
