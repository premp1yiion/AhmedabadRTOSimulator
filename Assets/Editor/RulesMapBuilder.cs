using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace AhmedabadRTO.Editor
{
    /// <summary>
    /// Phase 1 Builder for the Ahmedabad Rules Map (compact ~400 x 300 m left-hand-traffic town loop).
    /// Creates Assets/Scenes/RulesMap.unity with roads, footpaths, lane markings, stop lines,
    /// zebra crossings, roundabout, parking bay, railway crossing deck/rails, and all 10 zone folders.
    /// Reuses the existing VehicleBuilderHelper car, CameraSwitcher, VehicleInputManager, and UIManager.
    /// Registers RulesMap.unity alongside AhmedabadRTO_TestTrack.unity in Build Settings.
    /// </summary>
    [InitializeOnLoad]
    public static class RulesMapBuilder
    {
        public const string ScenePath = "Assets/Scenes/RulesMap.unity";
        public const string RTOTrackScenePath = "Assets/Scenes/AhmedabadRTO_TestTrack.unity";
        private const string AutoBuiltSessionKey = "AhmedabadRTO_RulesMapAutoBuilt_v1";

        static RulesMapBuilder()
        {
            UIManager.OnRequestBuildRulesMap = BuildFromGameButton;
            EditorApplication.delayCall += EnsureRulesMapExistsOnce;
        }

        private static void BuildFromGameButton()
        {
            // Exit Play mode cleanly first, then build RulesMap.unity and open it!
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                void WaitForEditMode(PlayModeStateChange state)
                {
                    if (state != PlayModeStateChange.EnteredEditMode) return;
                    EditorApplication.playModeStateChanged -= WaitForEditMode;
                    EditorApplication.delayCall += () => BuildInternal(true);
                }
                EditorApplication.playModeStateChanged += WaitForEditMode;
                return;
            }
            BuildInternal(true);
        }

        private static void EnsureRulesMapExistsOnce()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                return;

            if (System.IO.File.Exists(ScenePath))
            {
                // Still make sure Build Settings includes both scenes
                bool hasRules = false;
                foreach (var s in EditorBuildSettings.scenes)
                    if (s.path == ScenePath && s.enabled) { hasRules = true; break; }
                if (!hasRules) RegisterBothScenesInBuildSettings();
                return;
            }

            if (SessionState.GetBool(AutoBuiltSessionKey, false))
                return;
            if (EditorSceneManager.GetActiveScene().isDirty)
            {
                Debug.LogWarning("[Ahmedabad RTO] Unsaved changes in active scene — save (Ctrl+S) or click RTO Simulator -> Build Rules Map Scene (Phase 1) to generate RulesMap.unity.");
                return;
            }
            SessionState.SetBool(AutoBuiltSessionKey, true);

            string previousScenePath = EditorSceneManager.GetActiveScene().path;
            Debug.Log("[Ahmedabad RTO] Auto-building missing Assets/Scenes/RulesMap.unity (Phase 1) and registering Build Settings...");
            BuildInternal(false);

            if (!string.IsNullOrEmpty(previousScenePath) && System.IO.File.Exists(previousScenePath))
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
        }

        private const float RoadW = 9.0f;       // 2 lanes x 4.5 m (left-hand traffic)
        private const float RoadH = 0.04f;      // Top surface sits at y = +0.04
        private const float FootW = 2.6f;       // Raised sidewalk width on each side
        private const float FootTopY = 0.16f;
        private const float MarkY = 0.048f;

        private const float WestX = -165f;
        private const float EastX = 165f;
        private const float SouthZ = -115f;
        private const float NorthZ = 115f;
        private const float MidZ = 52f;         // Cross-town spine connecting Give Way <-> Roundabout
        private const float MidX = -90f;        // North-South spine through Traffic Signal Junction

        [MenuItem("RTO Simulator/Build Rules Map Scene (Phase 1)", false, 20)]
        public static void BuildRulesMapScene()
        {
            BuildInternal(true);
        }

        public static void BuildRulesMapSceneSilent()
        {
            BuildInternal(false);
        }

        private struct Mats
        {
            public Material asphalt, darkLane, concrete, paver, ground, lawn, kerbYB, kerbRW;
            public Material whiteLine, yellowLine, redLine, ironDark, wood, speedBreaker;
            public Material railSteel, ballast, workOrange;
        }

        private static void BuildInternal(bool showDialog)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Mats m = LoadOrMakeMaterials(lit);

            // Lighting & Sky (reuse existing daytime Gujarat skybox if present)
            Light sun = BuildLighting();

            // World roots
            var envRoot = new GameObject("Environment_RulesMap").transform;
            var roadRoot = new GameObject("Roads_And_Markings").transform;
            var zonesRoot = new GameObject("Zones_10").transform;
            var mgrRoot = new GameObject("Managers").transform;

            // Ground plane (480 x 380 m covering entire ~400 x 300 m town loop with margin)
            var ground = MakeSlab("TownGround", envRoot, new Vector3(0f, -0.10f, 0f), new Vector3(480f, 0.20f, 380f), m.ground, true);
            ground.tag = "Ground";
            ground.isStatic = true;

            // Inner lush lawn quads between roads for clean visual contrast
            MakeStaticDecorativeLawn(envRoot, m.lawn);

            // --- OUTER LOOP STRAIGHT ROADS (Left-Hand Traffic, Clockwise: West↑ -> North→ -> East↓ -> South←) ---
            float cornerR = 22f;
            // West avenue (Zones 1, 2, NW approach)
            BuildStraightRoad(roadRoot, new Vector3(WestX, 0f, SouthZ + cornerR), new Vector3(WestX, 0f, NorthZ - cornerR), true, true, m);
            // North avenue (Zones 3, 4, 5)
            BuildStraightRoad(roadRoot, new Vector3(WestX + cornerR, 0f, NorthZ), new Vector3(EastX - cornerR, 0f, NorthZ), true, true, m);
            // East avenue North of roundabout
            BuildStraightRoad(roadRoot, new Vector3(EastX, 0f, NorthZ - cornerR), new Vector3(EastX, 0f, MidZ + 20.5f), true, true, m);
            // East avenue South of roundabout (Zone 7 Market)
            BuildStraightRoad(roadRoot, new Vector3(EastX, 0f, MidZ - 20.5f), new Vector3(EastX, 0f, SouthZ + cornerR), true, true, m);
            // South avenue (Zones 8, 9, 10)
            BuildStraightRoad(roadRoot, new Vector3(EastX - cornerR, 0f, SouthZ), new Vector3(WestX + cornerR, 0f, SouthZ), true, true, m);

            // --- ROUNDED 90° CORNER ARCS (smooth driving at 30–50 km/h) ---
            BuildCornerArc(roadRoot, new Vector3(WestX + cornerR, 0f, NorthZ - cornerR), cornerR, 180f, 90f, 12, m);  // NW
            BuildCornerArc(roadRoot, new Vector3(EastX - cornerR, 0f, NorthZ - cornerR), cornerR, 90f, 0f, 12, m);    // NE
            BuildCornerArc(roadRoot, new Vector3(EastX - cornerR, 0f, SouthZ + cornerR), cornerR, 0f, -90f, 12, m);   // SE
            BuildCornerArc(roadRoot, new Vector3(WestX + cornerR, 0f, SouthZ + cornerR), cornerR, -90f, -180f, 12, m);// SW

            // --- INTERIOR CONNECTING TOWN GRID (gives AI real loops & eliminates dead-ends!) ---
            // Cross-town East-West spine (Give Way junction @ WestX -> Signal South arm @ MidX -> Roundabout West arm @ EastX-20.5)
            BuildStraightRoad(roadRoot, new Vector3(WestX, 0f, MidZ), new Vector3(EastX - 20.5f, 0f, MidZ), true, true, m);
            // Short East stub from roundabout for balanced 4-arm look
            BuildStraightRoad(roadRoot, new Vector3(EastX + 20.5f, 0f, MidZ), new Vector3(EastX + 36f, 0f, MidZ), true, true, m);
            // North-South spine connecting Signal Junction (MidX, NorthZ) straight down to Main Road (MidX, SouthZ)
            BuildStraightRoad(roadRoot, new Vector3(MidX, 0f, NorthZ + 22f), new Vector3(MidX, 0f, SouthZ - 14f), true, true, m);
            // Short East residential STOP stub at z = -10 connecting WestX to MidX
            BuildStraightRoad(roadRoot, new Vector3(WestX, 0f, -10f), new Vector3(MidX, 0f, -10f), true, true, m);

            // Clean asphalt patches over interior intersections so center dashes don't cross through boxes
            MakeIntersectionPad(roadRoot, new Vector3(WestX, 0f, -10f), RoadW + 1f, RoadW + 1f, m.asphalt);
            MakeIntersectionPad(roadRoot, new Vector3(WestX, 0f, MidZ), RoadW + 1f, RoadW + 1f, m.asphalt);
            MakeIntersectionPad(roadRoot, new Vector3(MidX, 0f, NorthZ), RoadW + 1.5f, RoadW + 1.5f, m.asphalt);
            MakeIntersectionPad(roadRoot, new Vector3(MidX, 0f, MidZ), RoadW + 1f, RoadW + 1f, m.asphalt);
            MakeIntersectionPad(roadRoot, new Vector3(MidX, 0f, -10f), RoadW + 1f, RoadW + 1f, m.asphalt);
            MakeIntersectionPad(roadRoot, new Vector3(MidX, 0f, SouthZ), RoadW + 1.5f, RoadW + 1.5f, m.asphalt);

            // --- BUILD ALL 10 NAMED ZONES (in exact driving order) ---
            BuildZone01Residential(zonesRoot, m);
            BuildZone02StopAndGiveWay(zonesRoot, m);
            BuildZone03SignalJunction(zonesRoot, m);
            BuildZone04SchoolZone(zonesRoot, m);
            BuildZone05HospitalZone(zonesRoot, m);
            BuildZone06Roundabout(zonesRoot, new Vector3(EastX, 0f, MidZ), m);
            BuildZone07MarketStreet(zonesRoot, m);
            BuildZone08RailwayCrossing(zonesRoot, new Vector3(100f, 0f, SouthZ), m);
            BuildZone09RoadWorkZone(zonesRoot, m);
            BuildZone10MainRoadFinish(zonesRoot, m);

            // --- PLAYER START SPAWN (Left lane of West Residential street facing North +Z) ---
            var spawnsRoot = new GameObject("SpawnPoints").transform;
            var startSpawn = new GameObject("StartSpawn_Residential").transform;
            startSpawn.SetParent(spawnsRoot, false);
            startSpawn.position = new Vector3(WestX - 2.25f, 0.45f, -78f);
            startSpawn.rotation = Quaternion.Euler(0f, 0f, 0f); // Facing North (+Z)

            // Reuse existing sculpted hatchback car, wheels, interior, mirrors, lights, exhaust & audio
            var car = VehicleBuilderHelper.BuildIndianHatchback(
                startSpawn.position, startSpawn.rotation, lit,
                out Camera[] mirrorCams, out Transform fppAnchor, out DashboardController _);

            // Camera + CameraSwitcher
            var camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            var mainCam = camObj.AddComponent<Camera>();
            mainCam.nearClipPlane = 0.2f;
            mainCam.farClipPlane = 480f;
            camObj.AddComponent<AudioListener>();

            var camSwitcher = camObj.AddComponent<CameraSwitcher>();
            camSwitcher.vehicle = car;
            camSwitcher.inputManager = car.inputManager;
            camSwitcher.mainCamera = mainCam;
            camSwitcher.mirrorCameras = mirrorCams;
            camSwitcher.fppAnchor = fppAnchor;
            camSwitcher.currentMode = CameraViewMode.ThirdPerson;
            camObj.transform.position = startSpawn.position + new Vector3(-4.5f, 2.5f, -6.5f);
            camObj.transform.LookAt(startSpawn.position + Vector3.up * 0.9f);

            // EnvironmentLifeController (for live Dusk/Night presets in Settings!)
            var envLife = envRoot.gameObject.AddComponent<EnvironmentLifeController>();
            envLife.sunLight = sun;

            // Core managers (reused cleanly so UI, Settings, Pause, Audio, FreeDrive all work out of the box)
            var vMgr = mgrRoot.gameObject.AddComponent<ViolationManager>();
            var rMgr = mgrRoot.gameObject.AddComponent<ResultsManager>();
            var testMgr = mgrRoot.gameObject.AddComponent<TestManager>();
            var testEval = mgrRoot.gameObject.AddComponent<TestEvaluator>();

            testMgr.vehicle = car;
            testMgr.inputManager = car.inputManager;
            testMgr.violationManager = vMgr;
            testMgr.resultsManager = rMgr;
            testMgr.testEvaluator = testEval;
            testMgr.startSpawnPoint = startSpawn;
            testMgr.stageSpawnPoints = new[] { startSpawn };

            testEval.testManager = testMgr;
            testEval.violationManager = vMgr;
            testEval.vehicle = car;

            // Build clean Rules Map UI reusing UIManager
            BuildRulesMapUI(testMgr, testEval, vMgr, rMgr, car, camSwitcher, envLife);

            // EventSystem
            var es = new GameObject("EventSystem");
            es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterBothScenesInBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[Ahmedabad RTO] Phase 1 Rules Map built successfully at " + ScenePath);
            if (showDialog && !Application.isBatchMode)
            {
                EditorUtility.DisplayDialog("Rules Map Ready (Phase 1)",
                    "Built Assets/Scenes/RulesMap.unity (~400 x 300 m left-hand-traffic town loop) and added it to Build Settings.\n\n" +
                    "Press PLAY to test:\n" +
                    "• Drive all 10 zones clockwise in the LEFT lane\n" +
                    "• Switch between RTO Test Track & Rules Map from the Main Menu pill bar\n" +
                    "• Signs, Rule Checking, AI Traffic & Polish follow in Phases 2–5!", "Let's Drive");
            }
        }

        // --- Zones ---

        private static void BuildZone01Residential(Transform root, Mats m)
        {
            var g = new GameObject("Zone_01_Residential").transform;
            g.SetParent(root, false);
            // Clean start line across West residential street
            MakeMark(g, new Vector3(WestX, MarkY, -73f), new Vector3(RoadW - 0.6f, 0.01f, 0.40f), m.whiteLine);
            MakeMark(g, new Vector3(WestX - 2.25f, MarkY, -76f), new Vector3(2.2f, 0.01f, 0.16f), m.yellowLine);
        }

        private static void BuildZone02StopAndGiveWay(Transform root, Mats m)
        {
            var g = new GameObject("Zone_02_StopAndGiveWay").transform;
            g.SetParent(root, false);

            // STOP Junction at (WestX, -10): stop line + zebra crossing on all legs
            MakeStopLine(g, new Vector3(WestX - 2.25f, MarkY, -16.0f), 4.2f, false, m.whiteLine);
            MakeStopLine(g, new Vector3(WestX + 6.5f, MarkY, -7.75f), 4.2f, true, m.whiteLine);
            MakeZebraCrossing(g, new Vector3(WestX, MarkY, -18.4f), RoadW - 0.6f, false, m.whiteLine);
            MakeZebraCrossing(g, new Vector3(WestX + 8.6f, MarkY, -10f), RoadW - 0.6f, true, m.whiteLine);

            // Give Way Junction at (WestX, MidZ = +52): dashed Give Way line + zebra crossing
            MakeDashedGiveWayLine(g, new Vector3(WestX - 2.25f, MarkY, MidZ - 6.0f), 4.2f, false, m.whiteLine);
            MakeDashedGiveWayLine(g, new Vector3(WestX + 6.5f, MarkY, MidZ + 2.25f), 4.2f, true, m.whiteLine);
            MakeZebraCrossing(g, new Vector3(WestX, MarkY, MidZ - 8.4f), RoadW - 0.6f, false, m.whiteLine);
            MakeZebraCrossing(g, new Vector3(WestX + 8.6f, MarkY, MidZ), RoadW - 0.6f, true, m.whiteLine);
        }

        private static void BuildZone03SignalJunction(Transform root, Mats m)
        {
            var g = new GameObject("Zone_03_SignalJunction").transform;
            g.SetParent(root, false);
            Vector3 c = new Vector3(MidX, 0f, NorthZ);

            // 4-way stop lines (left-hand side of each approach!) + 4 zebra crossings
            MakeStopLine(g, c + new Vector3(-6.8f, MarkY, 2.25f), 4.2f, true, m.whiteLine);   // West approach heading East
            MakeStopLine(g, c + new Vector3( 6.8f, MarkY, -2.25f), 4.2f, true, m.whiteLine);  // East approach heading West
            MakeStopLine(g, c + new Vector3(-2.25f, MarkY, -6.8f), 4.2f, false, m.whiteLine); // South approach heading North
            MakeStopLine(g, c + new Vector3( 2.25f, MarkY, 6.8f), 4.2f, false, m.whiteLine);  // North approach heading South

            MakeZebraCrossing(g, c + new Vector3(-9.2f, MarkY, 0f), RoadW - 0.6f, true, m.whiteLine);
            MakeZebraCrossing(g, c + new Vector3( 9.2f, MarkY, 0f), RoadW - 0.6f, true, m.whiteLine);
            MakeZebraCrossing(g, c + new Vector3(0f, MarkY, -9.2f), RoadW - 0.6f, false, m.whiteLine);
            MakeZebraCrossing(g, c + new Vector3(0f, MarkY,  9.2f), RoadW - 0.6f, false, m.whiteLine);

            // 4 signal corner concrete plinths (Phase 3 attaches live Red/Amber/Green signal heads here)
            Vector3[] corners = { new Vector3(-6.2f, 0.16f, -6.2f), new Vector3(6.2f, 0.16f, -6.2f), new Vector3(-6.2f, 0.16f, 6.2f), new Vector3(6.2f, 0.16f, 6.2f) };
            for (int i = 0; i < corners.Length; i++)
                MakeSlab($"SignalPlinth_{i}", g, c + corners[i] + Vector3.up * 0.15f, new Vector3(0.65f, 0.30f, 0.65f), m.concrete, false).isStatic = true;
        }

        private static void BuildZone04SchoolZone(Transform root, Mats m)
        {
            var g = new GameObject("Zone_04_SchoolZone").transform;
            g.SetParent(root, false);
            // Wide school gate footpath apron on North (LEFT) side
            var apron = MakeSlab("SchoolGateApron", g, new Vector3(-25f, 0.08f, NorthZ + 9.2f), new Vector3(58f, 0.16f, 4.4f), m.paver, true);
            apron.isStatic = true;
            // Raised painted school-zone warning strips & prominent pedestrian crossing
            MakeMark(g, new Vector3(-56f, MarkY, NorthZ), new Vector3(0.65f, 0.01f, RoadW - 0.4f), m.yellowLine);
            MakeMark(g, new Vector3(  6f, MarkY, NorthZ), new Vector3(0.65f, 0.01f, RoadW - 0.4f), m.yellowLine);
            MakeZebraCrossing(g, new Vector3(-25f, MarkY, NorthZ), RoadW - 0.4f, true, m.whiteLine);
            MakeSlab("SchoolRumblePad_W", g, new Vector3(-42f, 0.055f, NorthZ), new Vector3(0.9f, 0.03f, RoadW - 0.6f), m.yellowLine, false);
            MakeSlab("SchoolRumblePad_E", g, new Vector3( -8f, 0.055f, NorthZ), new Vector3(0.9f, 0.03f, RoadW - 0.6f), m.yellowLine, false);
        }

        private static void BuildZone05HospitalZone(Transform root, Mats m)
        {
            var g = new GameObject("Zone_05_HospitalZone").transform;
            g.SetParent(root, false);
            // Recessed ambulance bay on North (LEFT) side
            var bay = MakeSlab("HospitalAmbulanceApron", g, new Vector3(72f, 0.02f, NorthZ + 6.6f), new Vector3(24f, RoadH, 4.4f), m.darkLane, true);
            bay.tag = "Road"; bay.isStatic = true;
            MakeMark(g, new Vector3(72f, MarkY, NorthZ + 8.7f), new Vector3(23.5f, 0.01f, 0.22f), m.redLine);
            MakeZebraCrossing(g, new Vector3(54f, MarkY, NorthZ), RoadW - 0.4f, true, m.whiteLine);
            MakeMark(g, new Vector3(38f, MarkY, NorthZ), new Vector3(0.55f, 0.01f, RoadW - 0.4f), m.whiteLine);
        }

        private static void BuildZone06Roundabout(Transform root, Vector3 center, Mats m)
        {
            var g = new GameObject("Zone_06_Roundabout").transform;
            g.SetParent(root, false);
            g.position = center;

            float innerR = 11.0f;
            float outerR = 20.5f;

            // Circulatory asphalt ring disc (top exact y = 0.04)
            var deck = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            deck.name = "Roundabout_RoadDeck";
            deck.tag = "Road";
            deck.isStatic = true;
            deck.transform.SetParent(g, false);
            deck.transform.localPosition = new Vector3(0f, RoadH * 0.5f, 0f);
            deck.transform.localScale = new Vector3(outerR * 2f, RoadH * 0.5f, outerR * 2f);
            deck.GetComponent<Renderer>().sharedMaterial = m.asphalt;

            // Dashed circulatory lane guide ring
            int segs = 32;
            float midR = (innerR + outerR) * 0.5f;
            for (int i = 0; i < segs; i += 2)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                Vector3 p = new Vector3(Mathf.Cos(a) * midR, MarkY, Mathf.Sin(a) * midR);
                var dash = MakeMark(g, p, new Vector3(0.18f, 0.01f, 1.9f), m.whiteLine);
                dash.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
            }

            // Central raised kerb ring & lush landscaped island
            var kerbRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            kerbRing.name = "Roundabout_KerbIsland";
            kerbRing.isStatic = true;
            kerbRing.transform.SetParent(g, false);
            kerbRing.transform.localPosition = new Vector3(0f, 0.14f, 0f);
            kerbRing.transform.localScale = new Vector3(innerR * 2f, 0.14f, innerR * 2f);
            kerbRing.GetComponent<Renderer>().sharedMaterial = m.kerbYB;

            var islandGrass = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            islandGrass.name = "Roundabout_Grass";
            islandGrass.isStatic = true;
            islandGrass.transform.SetParent(g, false);
            islandGrass.transform.localPosition = new Vector3(0f, 0.18f, 0f);
            islandGrass.transform.localScale = new Vector3((innerR - 0.55f) * 2f, 0.12f, (innerR - 0.55f) * 2f);
            islandGrass.GetComponent<Renderer>().sharedMaterial = m.lawn;
            Object.DestroyImmediate(islandGrass.GetComponent<Collider>());

            // Approach zebra crossings on all 4 arms
            MakeZebraCrossing(g, new Vector3(0f, MarkY,  outerR + 2.5f), RoadW - 0.6f, false, m.whiteLine);
            MakeZebraCrossing(g, new Vector3(0f, MarkY, -outerR - 2.5f), RoadW - 0.6f, false, m.whiteLine);
            MakeZebraCrossing(g, new Vector3(-outerR - 2.5f, MarkY, 0f), RoadW - 0.6f, true, m.whiteLine);
            MakeZebraCrossing(g, new Vector3( outerR + 2.5f, MarkY, 0f), RoadW - 0.6f, true, m.whiteLine);
        }

        private static void BuildZone07MarketStreet(Transform root, Mats m)
        {
            var g = new GameObject("Zone_07_MarketStreet").transform;
            g.SetParent(root, false);
            // Wide market plaza apron on East (LEFT) side
            MakeSlab("MarketSidewalkPlaza", g, new Vector3(EastX + 8.6f, 0.08f, -35f), new Vector3(5.4f, 0.16f, 66f), m.paver, true).isStatic = true;

            // Recessed Parallel Parking bay on East (LEFT) side (7.4 m x 3.0 m)
            var bay = MakeSlab("MarketParkingBay", g, new Vector3(EastX + 6.0f, 0.02f, -35f), new Vector3(3.0f, RoadH, 7.6f), m.darkLane, true);
            bay.tag = "Road"; bay.isStatic = true;
            MakeMark(g, new Vector3(EastX + 7.42f, MarkY, -35f), new Vector3(0.18f, 0.01f, 7.6f), m.yellowLine);
            MakeMark(g, new Vector3(EastX + 6.0f, MarkY, -31.2f), new Vector3(3.0f, 0.01f, 0.18f), m.yellowLine);
            MakeMark(g, new Vector3(EastX + 6.0f, MarkY, -38.8f), new Vector3(3.0f, 0.01f, 0.18f), m.yellowLine);

            // One-Way section zebra crossings
            MakeZebraCrossing(g, new Vector3(EastX, MarkY, -10f), RoadW - 0.6f, false, m.whiteLine);
            MakeZebraCrossing(g, new Vector3(EastX, MarkY, -58f), RoadW - 0.6f, false, m.whiteLine);
        }

        private static void BuildZone08RailwayCrossing(Transform root, Vector3 center, Mats m)
        {
            var g = new GameObject("Zone_08_RailwayCrossing").transform;
            g.SetParent(root, false);
            g.position = center;

            // Gravel ballast corridor running North-South across South avenue
            MakeSlab("BallastBed", g, new Vector3(0f, 0.008f, 0f), new Vector3(7.2f, 0.016f, 64f), m.ballast, false).isStatic = true;

            // Wooden sleepers (Indian Broad Gauge 1.676 m rails)
            for (float z = -30f; z <= 30f; z += 1.4f)
            {
                if (Mathf.Abs(z) < 4.4f) continue; // Flush concrete crossing deck covers road zone
                MakeSlab($"Sleeper_{z:F0}", g, new Vector3(0f, 0.03f, z), new Vector3(2.8f, 0.06f, 0.28f), m.wood, false).isStatic = true;
            }
            // Twin steel rails (Indian Broad Gauge: ±0.838 m)
            MakeSlab("Rail_W", g, new Vector3(-0.838f, 0.075f, 0f), new Vector3(0.11f, 0.09f, 64f), m.railSteel, false).isStatic = true;
            MakeSlab("Rail_E", g, new Vector3( 0.838f, 0.075f, 0f), new Vector3(0.11f, 0.09f, 64f), m.railSteel, false).isStatic = true;

            // Smooth flush level concrete crossing deck so wheels never snag
            var deck = MakeSlab("CrossingDeck", g, new Vector3(0f, 0.022f, 0f), new Vector3(6.6f, 0.044f, RoadW + 0.8f), m.concrete, true);
            deck.tag = "Road"; deck.isStatic = true;

            // Yellow hazard hatched stop zones + white stop lines on both sides
            MakeStopLine(g, new Vector3( 6.8f, MarkY, -2.25f), 4.2f, true, m.whiteLine);
            MakeStopLine(g, new Vector3(-6.8f, MarkY,  2.25f), 4.2f, true, m.whiteLine);
            MakeMark(g, new Vector3( 4.6f, MarkY, 0f), new Vector3(0.26f, 0.01f, RoadW - 0.5f), m.yellowLine);
            MakeMark(g, new Vector3(-4.6f, MarkY, 0f), new Vector3(0.26f, 0.01f, RoadW - 0.5f), m.yellowLine);

            // Red/white gate pivot posts (Phase 4 attaches animated boom gates, lights & train!)
            MakeSlab("GatePost_SE", g, new Vector3( 5.4f, 0.65f, -5.6f), new Vector3(0.45f, 1.3f, 0.45f), m.kerbRW, true).isStatic = true;
            MakeSlab("GatePost_NW", g, new Vector3(-5.4f, 0.65f,  5.6f), new Vector3(0.45f, 1.3f, 0.45f), m.kerbRW, true).isStatic = true;
        }

        private static void BuildZone09RoadWorkZone(Transform root, Mats m)
        {
            var g = new GameObject("Zone_09_RoadWorkZone").transform;
            g.SetParent(root, false);
            // Work trench pad on South (LEFT) lane shoulder; Phase 2 adds cones, barricades & Men at Work signs
            var pad = MakeSlab("RoadWorkApron", g, new Vector3(20f, 0.052f, SouthZ - 3.6f), new Vector3(28f, 0.024f, 2.4f), m.workOrange, false);
            pad.isStatic = true;
            MakeMark(g, new Vector3(44f, MarkY, SouthZ), new Vector3(0.45f, 0.01f, RoadW - 0.5f), m.yellowLine);
            MakeMark(g, new Vector3(-4f, MarkY, SouthZ), new Vector3(0.45f, 0.01f, RoadW - 0.5f), m.yellowLine);
        }

        private static void BuildZone10MainRoadFinish(Transform root, Mats m)
        {
            var g = new GameObject("Zone_10_MainRoadFinish").transform;
            g.SetParent(root, false);
            // Two speed breakers along the 50 km/h main road approach
            MakeSlab("SpeedBreaker_1", g, new Vector3(-45f, 0.058f, SouthZ), new Vector3(0.95f, 0.04f, RoadW - 0.4f), m.speedBreaker, false).isStatic = true;
            MakeSlab("SpeedBreaker_2", g, new Vector3(-120f, 0.058f, SouthZ), new Vector3(0.95f, 0.04f, RoadW - 0.4f), m.speedBreaker, false).isStatic = true;
            // Checkered finish line just South of Start on West street
            MakeMark(g, new Vector3(WestX, MarkY, -88f), new Vector3(RoadW - 0.4f, 0.01f, 0.85f), m.redLine);
            MakeMark(g, new Vector3(WestX, MarkY + 0.002f, -88f), new Vector3(RoadW - 0.8f, 0.01f, 0.35f), m.whiteLine);
        }

        // --- Road Geometry Helpers ---

        private static void BuildStraightRoad(Transform root, Vector3 a, Vector3 b, bool addFootpaths, bool addCenterDashes, Mats m)
        {
            Vector3 diff = b - a;
            float len = diff.magnitude;
            if (len < 0.5f) return;
            Vector3 mid = (a + b) * 0.5f;
            Quaternion rot = Quaternion.LookRotation(diff.normalized, Vector3.up);

            var seg = new GameObject($"Road_{len:F0}m").transform;
            seg.SetParent(root, false);
            seg.SetPositionAndRotation(mid, rot);

            var road = MakeSlab("Asphalt", seg, new Vector3(0f, RoadH * 0.5f, 0f), new Vector3(RoadW, RoadH, len + 0.6f), m.asphalt, true);
            road.tag = "Road"; road.isStatic = true;

            // Solid white edge lines
            MakeSlab("Edge_L", seg, new Vector3(-RoadW * 0.5f + 0.25f, MarkY, 0f), new Vector3(0.16f, 0.01f, len), m.whiteLine, false).isStatic = true;
            MakeSlab("Edge_R", seg, new Vector3( RoadW * 0.5f - 0.25f, MarkY, 0f), new Vector3(0.16f, 0.01f, len), m.whiteLine, false).isStatic = true;

            if (addCenterDashes)
            {
                for (float z = -len * 0.5f + 2f; z < len * 0.5f - 2f; z += 5.5f)
                    MakeSlab("Dash", seg, new Vector3(0f, MarkY, z), new Vector3(0.16f, 0.01f, 2.8f), m.whiteLine, false).isStatic = true;
            }

            if (addFootpaths)
            {
                float fx = RoadW * 0.5f + FootW * 0.5f + 0.16f;
                for (int side = -1; side <= 1; side += 2)
                {
                    var kerb = MakeSlab($"Kerb_{side}", seg, new Vector3(side * (RoadW * 0.5f + 0.12f), 0.08f, 0f), new Vector3(0.24f, 0.16f, len), m.kerbYB, true);
                    kerb.isStatic = true;
                    var walk = MakeSlab($"Footpath_{side}", seg, new Vector3(side * fx, FootTopY * 0.5f, 0f), new Vector3(FootW, FootTopY, len), m.concrete, true);
                    walk.isStatic = true;
                }
            }
        }

        private static void BuildCornerArc(Transform root, Vector3 center, float r, float startDeg, float endDeg, int segs, Mats m)
        {
            var g = new GameObject($"CornerArc_{startDeg:F0}_{endDeg:F0}").transform;
            g.SetParent(root, false);
            g.position = center;

            for (int i = 0; i < segs; i++)
            {
                float a0 = Mathf.Lerp(startDeg, endDeg, i / (float)segs) * Mathf.Deg2Rad;
                float a1 = Mathf.Lerp(startDeg, endDeg, (i + 1) / (float)segs) * Mathf.Deg2Rad;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * r, 0f, Mathf.Sin(a0) * r);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * r, 0f, Mathf.Sin(a1) * r);
                Vector3 dir = (p1 - p0);
                float segLen = dir.magnitude;
                var piece = MakeSlab($"Arc_{i}", g, (p0 + p1) * 0.5f + Vector3.up * (RoadH * 0.5f), new Vector3(RoadW, RoadH, segLen + 1.6f), m.asphalt, true);
                piece.transform.localRotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                piece.tag = "Road"; piece.isStatic = true;

                // Inner/outer kerb lip
                float rIn = r - RoadW * 0.5f - 0.14f;
                float rOut = r + RoadW * 0.5f + 0.14f;
                Vector3 kIn = new Vector3(Mathf.Cos((a0 + a1) * 0.5f) * rIn, 0.08f, Mathf.Sin((a0 + a1) * 0.5f) * rIn);
                Vector3 kOut = new Vector3(Mathf.Cos((a0 + a1) * 0.5f) * rOut, 0.08f, Mathf.Sin((a0 + a1) * 0.5f) * rOut);
                var ki = MakeSlab($"KIn_{i}", g, kIn, new Vector3(0.28f, 0.16f, segLen + 0.8f), m.kerbYB, true);
                ki.transform.localRotation = piece.transform.localRotation; ki.isStatic = true;
                var ko = MakeSlab($"KOut_{i}", g, kOut, new Vector3(0.28f, 0.16f, segLen + 0.8f), m.kerbYB, true);
                ko.transform.localRotation = piece.transform.localRotation; ko.isStatic = true;
            }
        }

        private static void MakeStaticDecorativeLawn(Transform env, Material lawn)
        {
            MakeSlab("Lawn_NW", env, new Vector3(-127.5f, 0.005f, 83.5f), new Vector3(60f, 0.01f, 48f), lawn, false).isStatic = true;
            MakeSlab("Lawn_SW", env, new Vector3(-127.5f, 0.005f, -62.5f), new Vector3(60f, 0.01f, 88f), lawn, false).isStatic = true;
            MakeSlab("Lawn_CenterN", env, new Vector3(26f, 0.005f, 83.5f), new Vector3(212f, 0.01f, 48f), lawn, false).isStatic = true;
            MakeSlab("Lawn_CenterS", env, new Vector3(36f, 0.005f, -31.5f), new Vector3(230f, 0.01f, 150f), lawn, false).isStatic = true;
        }

        private static void MakeIntersectionPad(Transform root, Vector3 pos, float w, float d, Material mat)
        {
            var pad = MakeSlab("IntersectionPad", root, new Vector3(pos.x, RoadH * 0.5f + 0.002f, pos.z), new Vector3(w, RoadH, d), mat, true);
            pad.tag = "Road"; pad.isStatic = true;
        }

        private static void MakeStopLine(Transform p, Vector3 pos, float width, bool alongZ, Material mat)
        {
            Vector3 sz = alongZ ? new Vector3(0.45f, 0.01f, width) : new Vector3(width, 0.01f, 0.45f);
            MakeMark(p, pos, sz, mat);
        }

        private static void MakeDashedGiveWayLine(Transform p, Vector3 pos, float width, bool alongZ, Material mat)
        {
            for (int i = -1; i <= 1; i++)
            {
                Vector3 off = alongZ ? new Vector3(0f, 0f, i * 1.25f) : new Vector3(i * 1.25f, 0f, 0f);
                Vector3 sz = alongZ ? new Vector3(0.32f, 0.01f, 0.85f) : new Vector3(0.85f, 0.01f, 0.32f);
                MakeMark(p, pos + off, sz, mat);
            }
        }

        private static void MakeZebraCrossing(Transform p, Vector3 pos, float span, bool acrossX, Material mat)
        {
            int stripes = 7;
            float step = span / stripes;
            for (int i = 0; i < stripes; i++)
            {
                float offset = -span * 0.5f + step * (i + 0.5f);
                Vector3 lp = pos + (acrossX ? new Vector3(0f, 0f, offset) : new Vector3(offset, 0f, 0f));
                Vector3 sz = acrossX ? new Vector3(3.0f, 0.01f, step * 0.55f) : new Vector3(step * 0.55f, 0.01f, 3.0f);
                MakeMark(p, lp, sz, mat);
            }
        }

        private static GameObject MakeMark(Transform parent, Vector3 localPos, Vector3 size, Material mat)
        {
            var go = MakeSlab("Mark", parent, localPos, size, mat, false);
            go.isStatic = true;
            return go;
        }

        private static GameObject MakeSlab(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat, bool withCollider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!withCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static Light BuildLighting()
        {
            var sky = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Sky_DrDriving.mat");
            if (sky != null) RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.68f, 0.80f, 0.96f);
            RenderSettings.ambientEquatorColor = new Color(0.72f, 0.69f, 0.62f);
            RenderSettings.ambientGroundColor = new Color(0.38f, 0.34f, 0.28f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.84f, 0.87f, 0.90f);
            RenderSettings.fogDensity = 0.0014f;

            var sunGo = new GameObject("SunLight");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.95f, 0.86f);
            sun.intensity = 1.4f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(46f, -38f, 0f);
            RenderSettings.sun = sun;
            return sun;
        }

        private static Mats LoadOrMakeMaterials(Shader lit)
        {
            Material Load(string file, Color fallback, float smooth = 0.2f, float metal = 0f)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/" + file);
                if (mat != null) return mat;
                var m = new Material(lit) { color = fallback };
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", fallback);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
                return m;
            }

            return new Mats
            {
                asphalt = Load("Mat_Mat_Asphalt.mat", new Color(0.24f, 0.25f, 0.27f), 0.20f),
                darkLane = Load("Mat_Mat_DarkTarmacLane.mat", new Color(0.18f, 0.19f, 0.22f), 0.26f),
                concrete = Load("Mat_Mat_Concrete.mat", new Color(0.68f, 0.66f, 0.62f), 0.18f),
                paver = Load("Mat_Mat_PaverBlocks.mat", new Color(0.66f, 0.50f, 0.40f), 0.22f),
                ground = Load("Mat_Mat_Ground.mat", new Color(0.42f, 0.44f, 0.34f), 0.08f),
                lawn = Load("Mat_Mat_LawnGrass.mat", new Color(0.28f, 0.52f, 0.22f), 0.08f),
                kerbYB = Load("Mat_Mat_KerbYB.mat", new Color(0.92f, 0.76f, 0.14f), 0.20f),
                kerbRW = Load("Mat_Mat_KerbRW.mat", new Color(0.84f, 0.18f, 0.14f), 0.20f),
                whiteLine = Load("Mat_Mat_WhiteLine.mat", new Color(0.95f, 0.95f, 0.93f), 0.16f),
                yellowLine = Load("Mat_Mat_YellowLine.mat", new Color(0.96f, 0.78f, 0.14f), 0.18f),
                redLine = Load("Mat_Mat_RedStop.mat", new Color(0.86f, 0.18f, 0.14f), 0.18f),
                ironDark = Load("Mat_Mat_IronBorder.mat", new Color(0.22f, 0.24f, 0.28f), 0.45f, 0.7f),
                wood = Load("Mat_Mat_Wood.mat", new Color(0.42f, 0.29f, 0.18f), 0.12f),
                speedBreaker = Load("Mat_Mat_SpeedBreaker.mat", new Color(0.95f, 0.78f, 0.10f), 0.22f),
                railSteel = VehicleBuilderHelper.MakeMat("Rules_RailSteel", lit, new Color(0.54f, 0.55f, 0.58f), 0.72f, 0.92f),
                ballast = VehicleBuilderHelper.MakeMat("Rules_Ballast", lit, new Color(0.42f, 0.39f, 0.35f), 0.06f, 0f),
                workOrange = VehicleBuilderHelper.MakeMat("Rules_WorkOrange", lit, new Color(0.92f, 0.44f, 0.12f), 0.18f, 0f)
            };
        }

        private static void BuildRulesMapUI(
            TestManager testMgr, TestEvaluator testEval, ViolationManager vMgr, ResultsManager rMgr,
            VehicleController car, CameraSwitcher camSwitcher, EnvironmentLifeController envLife)
        {
            var canvasObj = new GameObject("SimulatorCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObj.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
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
            ui.environmentLife = envLife;

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            Color cardDark = new Color(0.06f, 0.09f, 0.13f, 0.90f);

            // Main Menu Panel
            var mainMenu = MakePanel("MainMenuPanel", canvasObj.transform, new Color(0.05f, 0.08f, 0.12f, 0.36f));
            var card = MakeCard("MenuCard", mainMenu.transform, Vector2.zero, new Vector2(680f, 440f), cardDark);
            MakeText("Title", card.transform, "AHMEDABAD RULES MAP\nTOWN DRIVING & TRAFFIC RULES", new Vector2(0f, 128f), new Vector2(620f, 92f), 32, font, Color.white, FontStyle.Bold);
            MakeText("Sub", card.transform, "~400 × 300 m Left-Hand Traffic  •  IRC:67-2022 Signs  •  Signal  •  School  •  Railway", new Vector2(0f, 64f), new Vector2(620f, 34f), 16, font, new Color(0.76f, 0.85f, 0.94f), FontStyle.Normal);

            var btnDrive = MakeButton("Btn_DriveRules", card.transform, "START RULES TEST", new Vector2(0f, -12f), new Vector2(360f, 54f), new Color(0.12f, 0.52f, 0.88f, 1f), font, 19);
            var btnBack = MakeButton("Btn_BackToRTO", card.transform, "BACK TO RTO TEST TRACK", new Vector2(0f, -80f), new Vector2(360f, 48f), new Color(0.12f, 0.58f, 0.32f, 1f), font, 18);
            MakeText("ControlsHint", card.transform, "Keep LEFT lane!  WASD Drive | Space Handbrake | B Belt | Z/X Signals | V Camera | Q/E/R Gears", new Vector2(0f, -162f), new Vector2(650f, 26f), 12, font, new Color(0.68f, 0.76f, 0.84f), FontStyle.Normal);

            UnityEditor.Events.UnityEventTools.AddPersistentListener(btnDrive.onClick, ui.OnClickStartFreeDrive);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(btnBack.onClick, ui.OnClickOpenRTOTrack);
            ui.mainMenuPanel = mainMenu;

            // Minimal clean HUD (speed, gear, camera, pause, back to menu) — Phase 3 adds Rules HUD + Minimap
            var hud = MakePanel("HudPanel", canvasObj.transform, Color.clear);
            var cluster = MakeAnchored("HudCluster", hud.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 20f), new Vector2(246f, 128f), cardDark);
            ui.speedText = MakeText("Speed", cluster.transform, "0", new Vector2(-52f, 18f), new Vector2(110f, 64f), 50, font, Color.white, FontStyle.Bold);
            MakeText("KmhUnit", cluster.transform, "KM/H", new Vector2(-52f, -24f), new Vector2(96f, 20f), 12, font, new Color(0.72f, 0.80f, 0.88f), FontStyle.Bold);
            ui.gearText = MakeText("Gear", cluster.transform, "N", new Vector2(62f, 20f), new Vector2(72f, 58f), 42, font, new Color(0.32f, 0.88f, 1f), FontStyle.Bold);
            ui.rpmText = MakeText("RPM", cluster.transform, "800 RPM", new Vector2(62f, -22f), new Vector2(96f, 20f), 12, font, new Color(0.8f, 0.84f, 0.9f), FontStyle.Normal);
            ui.handbrakeStatusText = MakeText("Handbrake", cluster.transform, "HANDBRAKE ON", new Vector2(0f, -48f), new Vector2(220f, 18f), 11, font, new Color(1f, 0.35f, 0.25f), FontStyle.Bold);

            var topBar = MakeAnchored("TopRightCard", hud.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -20f), new Vector2(280f, 56f), cardDark);
            var camBtn = MakeButton("Btn_Cam", topBar.transform, "CAM (V)", new Vector2(-78f, 0f), new Vector2(104f, 34f), new Color(0.11f, 0.45f, 0.82f, 1f), font, 12);
            ui.cameraButtonText = camBtn.GetComponentInChildren<Text>();
            UnityEditor.Events.UnityEventTools.AddPersistentListener(camBtn.onClick, ui.OnClickCameraSwitch);
            var pauseBtn = MakeButton("Btn_Pause", topBar.transform, "PAUSE (P)", new Vector2(56f, 0f), new Vector2(118f, 34f), new Color(0.22f, 0.28f, 0.36f, 1f), font, 12);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(pauseBtn.onClick, ui.OnClickTogglePause);
            hud.SetActive(false);
            ui.hudPanel = hud;

            // Pause Panel
            var pause = MakePanel("PausePanel", canvasObj.transform, new Color(0.03f, 0.05f, 0.08f, 0.72f));
            var pCard = MakeCard("PauseCard", pause.transform, Vector2.zero, new Vector2(400f, 290f), cardDark);
            MakeText("PauseTitle", pCard.transform, "PAUSED — RULES MAP", new Vector2(0f, 96f), new Vector2(360f, 40f), 24, font, Color.white, FontStyle.Bold);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(MakeButton("Btn_Resume", pCard.transform, "RESUME", new Vector2(0f, 34f), new Vector2(260f, 42f), new Color(0.12f, 0.58f, 0.32f, 1f), font, 16).onClick, ui.OnClickResume);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(MakeButton("Btn_MainMenu", pCard.transform, "MAP MENU", new Vector2(0f, -22f), new Vector2(260f, 42f), new Color(0.11f, 0.45f, 0.82f, 1f), font, 16).onClick, ui.OnClickMainMenu);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(MakeButton("Btn_SwitchRTO", pCard.transform, "RTO TEST TRACK", new Vector2(0f, -78f), new Vector2(260f, 42f), new Color(0.22f, 0.28f, 0.36f, 1f), font, 16).onClick, ui.OnClickOpenRTOTrack);
            pause.SetActive(false);
            ui.pausePanel = pause;

            // Empty placeholder panels so UIManager refs are clean
            var res = MakePanel("ResultsPanel", canvasObj.transform, new Color(0.03f, 0.05f, 0.08f, 0.8f));
            res.SetActive(false);
            ui.resultsPanel = res;
        }

        private static void RegisterBothScenesInBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>();
            if (System.IO.File.Exists(RTOTrackScenePath))
                scenes.Add(new EditorBuildSettingsScene(RTOTrackScenePath, true));
            if (System.IO.File.Exists(ScenePath))
                scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // --- Simple UI Helpers ---

        private static GameObject MakePanel(string name, Transform parent, Color bg)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = bg;
            return go;
        }

        private static GameObject MakeCard(string name, Transform parent, Vector2 pos, Vector2 size, Color bg)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            go.GetComponent<Image>().color = bg;
            return go;
        }

        private static GameObject MakeAnchored(string name, Transform parent, Vector2 min, Vector2 max, Vector2 pos, Vector2 size, Color bg)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = min; rt.anchorMax = max; rt.pivot = min;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            go.GetComponent<Image>().color = bg;
            return go;
        }

        private static Text MakeText(string name, Transform parent, string content, Vector2 pos, Vector2 size, int fontSize, Font font, Color col, FontStyle style)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var t = go.GetComponent<Text>();
            t.text = content; t.font = font; t.fontSize = fontSize; t.fontStyle = style;
            t.alignment = TextAnchor.MiddleCenter; t.color = col;
            return t;
        }

        private static Button MakeButton(string name, Transform parent, string label, Vector2 pos, Vector2 size, Color bg, Font font, int fontSize)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.color = bg;
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            MakeText("Label", go.transform, label, Vector2.zero, size, fontSize, font, Color.white, FontStyle.Bold);
            return btn;
        }
    }
}
