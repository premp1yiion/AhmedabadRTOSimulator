using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace AhmedabadRTO
{
    /// <summary>
    /// Dimension-accurate, sculpted Phantom Black 2020 Hyundai Creta SX(O) Turbo SUV option
    /// (4.30 m L x 1.79 m W x 1.635 m H, wheelbase 2.61 m, 17-inch alloys).
    /// Key fixes in v2:
    /// - root.SetActive(false) during construction so VehicleController.Awake() runs AFTER
    ///   WheelColliders, steering/pedals, and inputManager are fully wired (fixes car not moving
    ///   and ensures ConfigureWheelFriction() configures real tire grip!).
    /// - DestroyImmediate() on ALL primitive colliders (fixes all 4 Concave MeshCollider PhysX errors!).
    /// - Upgraded SUV body from chunky 11x12 linear mesh to smooth 44x28 Catmull-Rom loft with
    ///   carved wheel arches, muscular fender flares, rounded bumpers, curved aero mirrors,
    ///   sculpted shark-fin, and hollow dual chrome turbo exhaust tips!
    /// Zero changes to existing hatchback, physics rules, or test evaluation.
    /// </summary>
    public static class CretaBuilder
    {
        public const float LengthM = 4.30f;
        public const float WidthM = 1.79f;
        public const float HeightM = 1.635f;
        public const float WheelbaseM = 2.61f;
        public const float AxleZ = WheelbaseM * 0.5f; // +/- 1.305 m
        public const float TrackX = 0.785f;
        public const float WheelRadius = 0.345f; // 215/60 R17 outer radius

        private struct Station
        {
            public float z, yb, ys, ysh, ybt, yd, wb, ws, wsh, wbt, wd, crown;
        }

        public static VehicleController BuildBlackCreta(Vector3 pos, Quaternion rot)
        {
            var root = new GameObject("RTO_Car_Creta_Black");
            root.SetActive(false); // CRITICAL: prevents Awake() running before WheelColliders exist!
            root.tag = "TestVehicle";
            root.transform.SetPositionAndRotation(pos, rot);

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 1315f;
            rb.linearDamping = 0.08f;
            rb.angularDamping = 1.8f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var input = root.AddComponent<VehicleInputManager>();
            var vc = root.AddComponent<VehicleController>();
            vc.inputManager = input;
            vc.transmissionMode = SettingsManager.Transmission;
            vc.vehicleDisplayName = "Black Creta SX(O) Turbo";
            vc.useProceduralUpgrades = false; // NEVER let hatchback upgraders overwrite Creta!
            vc.vehicleMassKg = 1315f;
            vc.centerOfMassOffset = new Vector3(0f, -0.22f, 0.08f);
            vc.maxMotorTorqueNm = 168f;
            vc.drivetrainEfficiency = 0.58f;
            vc.maxWheelTorquePerWheel = 820f;
            vc.antiRollStiffness = 12800f;
            vc.maxBrakeTorqueNm = 2850f;
            vc.handbrakeTorqueNm = 3900f;
            vc.wheelRadiusMeters = WheelRadius;
            vc.parkingHalfLength = LengthM * 0.5f;  // 2.15 m
            vc.parkingHalfWidth = WidthM * 0.5f;    // 0.895 m
            vc.customChaseDistance = 6.8f;
            vc.customChaseLookAtHeight = 1.65f;

            root.AddComponent<VehicleAudioController>();
            root.AddComponent<WheelEffectsController>();

            Shader complexLit = Shader.Find("Universal Render Pipeline/Complex Lit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader autoGlass = Shader.Find("AhmedabadRTO/AutoGlass");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");

            // Exterior materials — glossy Phantom Black clearcoat!
            Material blackPaint = MakeClearcoat("Creta_PhantomBlack", complexLit, new Color(0.032f, 0.035f, 0.044f), 0.78f, 0.94f, 1.0f, 0.98f);
            Material cladding = MakeSolid("Creta_Cladding", lit, new Color(0.06f, 0.064f, 0.072f), 0.20f, 0.04f);
            Material silverSkid = MakeSolid("Creta_SilverSkid", lit, new Color(0.74f, 0.76f, 0.80f), 0.68f, 0.84f);
            Material darkChrome = MakeSolid("Creta_DarkChrome", lit, new Color(0.24f, 0.26f, 0.30f), 0.90f, 0.92f);
            Material chrome = MakeSolid("Creta_Chrome", lit, new Color(0.92f, 0.94f, 0.96f), 0.96f, 0.98f);
            Material soot = MakeSolid("Creta_Soot", lit, new Color(0.03f, 0.03f, 0.035f), 0.08f, 0.1f);
            Material rubber = MakeSolid("Creta_Rubber", lit, new Color(0.055f, 0.058f, 0.064f), 0.30f, 0.0f);
            Material alloy = MakeSolid("Creta_Alloy17", lit, new Color(0.84f, 0.86f, 0.90f), 0.90f, 0.94f);
            Material caliperRed = MakeClearcoat("Creta_CaliperRed", complexLit, new Color(0.82f, 0.10f, 0.08f), 0.4f, 0.85f, 1f, 0.92f);

            Material outerGlass = MakeGlass("Creta_OuterGlass", autoGlass, lit, 2f, 0.34f, 0.92f, 1.25f, 0.045f, 1.15f);
            Material innerGlass = MakeGlass("Creta_InnerGlass", autoGlass, lit, 1f, 0.035f, 0.14f, 0.14f, 0.024f, 0.12f);
            Material sunroofGlass = MakeGlass("Creta_Sunroof", autoGlass, lit, 2f, 0.76f, 0.95f, 1.35f, 0.032f, 1.25f);

            Material drlMat = MakeEmissive("Creta_DRL", lit, new Color(0.95f, 0.98f, 1.0f), new Color(0.95f, 0.98f, 1.0f) * 2.4f);
            Material headMat = MakeEmissive("Creta_Headlamp", lit, new Color(1.0f, 0.97f, 0.90f), new Color(1.0f, 0.96f, 0.86f) * 1.5f);
            Material tailMat = MakeEmissive("Creta_TailLED", lit, new Color(0.75f, 0.04f, 0.03f), new Color(1.0f, 0.08f, 0.04f) * 2.2f);
            Material amberMat = MakeEmissive("Creta_Amber", lit, new Color(0.95f, 0.50f, 0.05f), Color.black);
            Material revMat = MakeEmissive("Creta_Reverse", lit, new Color(0.92f, 0.96f, 1.0f), Color.black);

            // Strictly matte all-black + red accents RHD interior (_ENVIRONMENTREFLECTIONS_OFF!)
            Material intPlastic = MakeMatteInt("Creta_IntPlastic", lit, new Color(0.068f, 0.070f, 0.076f), 0.12f, 0f);
            Material intLeather = MakeMatteInt("Creta_IntLeather", lit, new Color(0.080f, 0.080f, 0.086f), 0.18f, 0f);
            Material intRed = MakeMatteInt("Creta_IntRedAccent", lit, new Color(0.84f, 0.13f, 0.11f), 0.22f, 0f);
            Material intSatin = MakeMatteInt("Creta_IntSatin", lit, new Color(0.56f, 0.58f, 0.62f), 0.26f, 0.42f);
            Material headliner = MakeMatteInt("Creta_Headliner", lit, new Color(0.62f, 0.60f, 0.56f), 0.06f, 0f);
            Material screenMat = MakeScreenMat("Creta_Screen1025", lit, CreateInfotainment1025Texture(), 0.72f);
            Material climateMat = MakeScreenMat("Creta_ClimateLCD", lit, CreateClimatePanelTexture(), 0.55f);

            Texture2D plateTex = ProceduralTextureFactory.CreateLicensePlateTexture("GJ 01 CR 2020");
            Material plateMat = MakeSolid("Creta_PlateGJ01", lit, Color.white, 0.38f, 0.10f);
            plateMat.SetTexture("_BaseMap", plateTex);
            plateMat.mainTexture = plateTex;

            // Body hierarchy
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);

            var colGo = new GameObject("ChassisCollider");
            colGo.tag = "TestVehicle";
            colGo.transform.SetParent(body, false);
            colGo.transform.localPosition = new Vector3(0f, 0.72f, 0f);
            var boxCol = colGo.AddComponent<BoxCollider>();
            boxCol.size = new Vector3(WidthM - 0.04f, 0.74f, LengthM - 0.10f);

            BuildContactShadow(body, lit);

            // --- SMOOTH SCULPTED 44x28 SUV BODY SHELL (4.30 x 1.79 m) ---
            var bodyShell = CreateMeshChild("Creta_BodyShell", body, Vector3.zero, BuildSculptedCretaBodyMesh(), blackPaint);
            bodyShell.tag = "TestVehicle";

            // Sculpted wheel-arch fender flares hugging all 4 17-inch alloys
            Mesh flareL = ProceduralCarMeshFactory.CreateWheelArchFlareMesh(-1f, 0.375f, 0.455f, 0.08f, 24);
            Mesh flareR = ProceduralCarMeshFactory.CreateWheelArchFlareMesh( 1f, 0.375f, 0.455f, 0.08f, 24);
            CreateMeshChild("Flare_FL", body, new Vector3(-0.855f, WheelRadius,  AxleZ), flareL, cladding);
            CreateMeshChild("Flare_FR", body, new Vector3( 0.855f, WheelRadius,  AxleZ), flareR, cladding);
            CreateMeshChild("Flare_RL", body, new Vector3(-0.865f, WheelRadius, -AxleZ), flareL, cladding);
            CreateMeshChild("Flare_RR", body, new Vector3( 0.865f, WheelRadius, -AxleZ), flareR, cladding);

            // Side rocker cladding + front/rear sculpted skid plates + hollow dual chrome turbo exhausts!
            AddBox("Cladding_L", body, new Vector3(-0.875f, 0.31f, 0f), new Vector3(0.06f, 0.13f, 1.98f), cladding);
            AddBox("Cladding_R", body, new Vector3( 0.875f, 0.31f, 0f), new Vector3(0.06f, 0.13f, 1.98f), cladding);
            AddBox("FrontSkid", body, new Vector3(0f, 0.32f, 2.09f), new Vector3(1.10f, 0.095f, 0.14f), silverSkid);
            AddBox("RearSkid", body, new Vector3(0f, 0.34f, -2.08f), new Vector3(1.18f, 0.11f, 0.14f), silverSkid);
            Mesh tipMesh = ProceduralCarMeshFactory.CreateExhaustTipMesh(0.044f, 0.036f, 0.20f, 0.024f, 24);
            var exL = CreateMeshChild("TurboTip_L", body, new Vector3(0.42f, 0.30f, -2.09f), tipMesh, chrome);
            var exR = CreateMeshChild("TurboTip_R", body, new Vector3(0.54f, 0.30f, -2.09f), tipMesh, chrome);
            AddCyl("TurboSoot_L", exL.transform, new Vector3(0f, 0f, -0.02f), new Vector3(0.068f, 0.06f, 0.068f), soot).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            AddCyl("TurboSoot_R", exR.transform, new Vector3(0f, 0f, -0.02f), new Vector3(0.068f, 0.06f, 0.068f), soot).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            // Smooth curved SUV floating roof canopy + dual-panel panoramic sunroof + silver roof rails + shark-fin!
            CreateMeshChild("RoofCanopy_Curved", body, Vector3.zero, BuildCurvedSuvRoofMesh(), blackPaint);
            AddBox("SunroofCrossBar", body, new Vector3(0f, 1.568f, -0.32f), new Vector3(1.14f, 0.048f, 0.10f), cladding);
            var sun = AddBox("PanoramicSunroof", body, new Vector3(0f, 1.592f, -0.32f), new Vector3(1.08f, 0.016f, 1.44f), sunroofGlass);
            sun.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            AddBox("RoofRail_L", body, new Vector3(-0.60f, 1.615f, -0.36f), new Vector3(0.052f, 0.045f, 1.88f), silverSkid);
            AddBox("RoofRail_R", body, new Vector3( 0.60f, 1.615f, -0.36f), new Vector3(0.052f, 0.045f, 1.88f), silverSkid);
            var shark = CreateMeshChild("SharkFin", body, new Vector3(0f, 1.605f, -1.18f), ProceduralCarMeshFactory.CreateSharkFinMesh(), blackPaint);
            shark.transform.localScale = Vector3.one * 1.15f;

            // Silver lightning-arch C-pillar trim signature of 2020 Creta
            AddBox("ArchTrim_L", body, new Vector3(-0.71f, 1.30f, -1.32f), new Vector3(0.045f, 0.54f, 0.22f), silverSkid).transform.localRotation = Quaternion.Euler(22f, 0f, -15f);
            AddBox("ArchTrim_R", body, new Vector3( 0.71f, 1.30f, -1.32f), new Vector3(0.045f, 0.54f, 0.22f), silverSkid).transform.localRotation = Quaternion.Euler(22f, 0f,  15f);

            // Flush matte-inside A & B pillars
            var pFL = AddBox("Pillar_FL", body, new Vector3(-0.70f, 1.29f,  0.76f), new Vector3(0.072f, 0.58f, 0.095f), intPlastic);
            pFL.transform.localRotation = Quaternion.Euler(-42f, 0f, -15f);
            var pFR = AddBox("Pillar_FR", body, new Vector3( 0.70f, 1.29f,  0.76f), new Vector3(0.072f, 0.58f, 0.095f), intPlastic);
            pFR.transform.localRotation = Quaternion.Euler(-42f, 0f,  15f);
            AddBox("Pillar_BL", body, new Vector3(-0.72f, 1.29f, -0.22f), new Vector3(0.055f, 0.54f, 0.12f), intPlastic).transform.localRotation = Quaternion.Euler(0f, 0f, -15f);
            AddBox("Pillar_BR", body, new Vector3( 0.72f, 1.29f, -0.22f), new Vector3(0.055f, 0.54f, 0.12f), intPlastic).transform.localRotation = Quaternion.Euler(0f, 0f,  15f);

            // Clean analytic-normal curved windshields + flush side windows
            var wsF = CreateMeshChild("WindshieldFront", body, Vector3.zero, CreateSuvWindshield(true), outerGlass);
            wsF.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var wsR = CreateMeshChild("WindshieldRear", body, Vector3.zero, CreateSuvWindshield(false), outerGlass);
            wsR.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            CreateMeshChild("SideGlass_L", body, Vector3.zero, CreateSuvSideWindow(false), outerGlass).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            CreateMeshChild("SideGlass_R", body, Vector3.zero, CreateSuvSideWindow(true), outerGlass).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Signature 2020 Creta wide cascading front grille
            AddBox("FrontGrilleFrame", body, new Vector3(0f, 0.74f, 2.10f), new Vector3(1.12f, 0.34f, 0.055f), cladding);
            AddBox("GrilleRimTop", body, new Vector3(0f, 0.91f, 2.13f), new Vector3(1.14f, 0.026f, 0.032f), chrome);
            AddBox("GrilleRimBot", body, new Vector3(0f, 0.57f, 2.13f), new Vector3(1.00f, 0.026f, 0.032f), chrome);
            AddBox("GrilleBar1", body, new Vector3(0f, 0.82f, 2.138f), new Vector3(1.06f, 0.024f, 0.028f), darkChrome);
            AddBox("GrilleBar2", body, new Vector3(0f, 0.74f, 2.138f), new Vector3(1.02f, 0.024f, 0.028f), darkChrome);
            AddBox("GrilleBar3", body, new Vector3(0f, 0.66f, 2.138f), new Vector3(0.95f, 0.024f, 0.028f), darkChrome);
            AddBox("LowerAirDam", body, new Vector3(0f, 0.44f, 2.09f), new Vector3(1.06f, 0.11f, 0.07f), cladding);

            // Split boomerang C-shaped LED DRLs + stacked projector headlamps + fog lamps
            AddBox("DRL_Top_L",  body, new Vector3(-0.66f, 0.93f, 2.02f), new Vector3(0.27f, 0.026f, 0.08f), drlMat).transform.localRotation = Quaternion.Euler(0f, -22f, 0f);
            AddBox("DRL_Side_L", body, new Vector3(-0.78f, 0.79f, 1.96f), new Vector3(0.026f, 0.24f, 0.075f), drlMat).transform.localRotation = Quaternion.Euler(0f, -28f, -12f);
            AddBox("DRL_Bot_L",  body, new Vector3(-0.69f, 0.66f, 2.01f), new Vector3(0.17f, 0.024f, 0.075f), drlMat).transform.localRotation = Quaternion.Euler(0f, -22f, 6f);
            AddBox("DRL_Top_R",  body, new Vector3( 0.66f, 0.93f, 2.02f), new Vector3(0.27f, 0.026f, 0.08f), drlMat).transform.localRotation = Quaternion.Euler(0f,  22f, 0f);
            AddBox("DRL_Side_R", body, new Vector3( 0.78f, 0.79f, 1.96f), new Vector3(0.026f, 0.24f, 0.075f), drlMat).transform.localRotation = Quaternion.Euler(0f,  28f, 12f);
            AddBox("DRL_Bot_R",  body, new Vector3( 0.69f, 0.66f, 2.01f), new Vector3(0.17f, 0.024f, 0.075f), drlMat).transform.localRotation = Quaternion.Euler(0f,  22f, -6f);

            AddBox("HeadPod_L", body, new Vector3(-0.67f, 0.78f, 2.02f), new Vector3(0.21f, 0.17f, 0.10f), cladding).transform.localRotation = Quaternion.Euler(0f, -22f, 0f);
            AddBox("HeadPod_R", body, new Vector3( 0.67f, 0.78f, 2.02f), new Vector3(0.21f, 0.17f, 0.10f), cladding).transform.localRotation = Quaternion.Euler(0f,  22f, 0f);
            var hlL = AddBox("Headlight_L", body, new Vector3(-0.67f, 0.78f, 2.07f), new Vector3(0.15f, 0.12f, 0.035f), headMat).GetComponent<Renderer>();
            var hlR = AddBox("Headlight_R", body, new Vector3( 0.67f, 0.78f, 2.07f), new Vector3(0.15f, 0.12f, 0.035f), headMat).GetComponent<Renderer>();
            AddBox("FogLamp_L", body, new Vector3(-0.68f, 0.45f, 2.04f), new Vector3(0.13f, 0.048f, 0.05f), headMat);
            AddBox("FogLamp_R", body, new Vector3( 0.68f, 0.45f, 2.04f), new Vector3(0.13f, 0.048f, 0.05f), headMat);
            vc.headlightRenderers = new[] { hlL, hlR };

            // Boomerang LED tail lamps + HMSL + amber indicators + reverse (proud outside curved tailgate!)
            var tlL = AddBox("Brake_L", body, new Vector3(-0.62f, 0.98f, -2.08f), new Vector3(0.32f, 0.14f, 0.07f), tailMat).GetComponent<Renderer>();
            var tlR = AddBox("Brake_R", body, new Vector3( 0.62f, 0.98f, -2.08f), new Vector3(0.32f, 0.14f, 0.07f), tailMat).GetComponent<Renderer>();
            var chmsl = AddBox("Brake_HighMount", body, new Vector3(0f, 1.56f, -1.78f), new Vector3(0.42f, 0.032f, 0.04f), tailMat).GetComponent<Renderer>();
            var indFL = AddBox("Indicator_FL", body, new Vector3(-0.80f, 0.74f, 1.96f), new Vector3(0.08f, 0.055f, 0.11f), amberMat).GetComponent<Renderer>();
            var indFR = AddBox("Indicator_FR", body, new Vector3( 0.80f, 0.74f, 1.96f), new Vector3(0.08f, 0.055f, 0.11f), amberMat).GetComponent<Renderer>();
            var indRL = AddBox("Indicator_RL", body, new Vector3(-0.76f, 0.86f, -2.04f), new Vector3(0.14f, 0.075f, 0.07f), amberMat).GetComponent<Renderer>();
            var indRR = AddBox("Indicator_RR", body, new Vector3( 0.76f, 0.86f, -2.04f), new Vector3(0.14f, 0.075f, 0.07f), amberMat).GetComponent<Renderer>();
            var revL = AddBox("Reverse_L", body, new Vector3(-0.54f, 0.82f, -2.09f), new Vector3(0.16f, 0.052f, 0.06f), revMat).GetComponent<Renderer>();
            var revR = AddBox("Reverse_R", body, new Vector3( 0.54f, 0.82f, -2.09f), new Vector3(0.16f, 0.052f, 0.06f), revMat).GetComponent<Renderer>();
            vc.leftIndicatorRenderers = new[] { indFL, indRL };
            vc.rightIndicatorRenderers = new[] { indFR, indRR };
            vc.brakeLightRenderers = new[] { tlL, tlR, chmsl };
            vc.reverseLightRenderers = new[] { revL, revR };

            // GJ-01 Plates cleanly outside curved nose & tailgate
            AddBox("PlateFront", body, new Vector3(0f, 0.48f, 2.15f), new Vector3(0.54f, 0.12f, 0.025f), plateMat);
            AddBox("PlateRear", body, new Vector3(0f, 0.68f, -2.14f), new Vector3(0.54f, 0.12f, 0.025f), plateMat);

            vc.headlightLeft = MakeSpotLight("SpotHeadlight_L", body, new Vector3(-0.66f, 0.76f, 2.15f));
            vc.headlightRight = MakeSpotLight("SpotHeadlight_R", body, new Vector3( 0.66f, 0.76f, 2.15f));

            // --- ALL-BLACK + RED ACCENTS RHD INTERIOR (MATTE, ZERO OUTSIDE REFLECTIONS!) ---
            var interior = new GameObject("Interior_RHD").transform;
            interior.SetParent(body, false);

            AddBox("HeadlinerConsole", interior, new Vector3(0f, 1.50f, 0.34f), new Vector3(0.24f, 0.042f, 0.22f), headliner);
            AddBox("HeadlinerTrimL",   interior, new Vector3(-0.56f, 1.51f, -0.30f), new Vector3(0.11f, 0.036f, 1.50f), headliner);
            AddBox("HeadlinerTrimR",   interior, new Vector3( 0.56f, 1.51f, -0.30f), new Vector3(0.11f, 0.036f, 1.50f), headliner);

            AddBox("DashboardMain", interior, new Vector3(0f, 1.04f, 0.60f), new Vector3(1.50f, 0.30f, 0.48f), intPlastic);
            AddBox("GloveboxRecess", interior, new Vector3(-0.36f, 0.96f, 0.355f), new Vector3(0.44f, 0.17f, 0.02f), intLeather);
            AddBox("DashHoodCowl", interior, new Vector3(0.40f, 1.22f, 0.54f), new Vector3(0.40f, 0.16f, 0.28f), intLeather);

            AddBox("CenterStackBezel", interior, new Vector3(0f, 1.13f, 0.45f), new Vector3(0.39f, 0.33f, 0.04f), intPlastic);
            AddBox("CenterVentRed_L",  interior, new Vector3(-0.088f, 1.258f, 0.425f), new Vector3(0.15f, 0.044f, 0.022f), intRed);
            AddBox("CenterVentCore_L", interior, new Vector3(-0.088f, 1.258f, 0.418f), new Vector3(0.132f, 0.026f, 0.022f), intPlastic);
            AddBox("CenterVentRed_R",  interior, new Vector3( 0.088f, 1.258f, 0.425f), new Vector3(0.15f, 0.044f, 0.022f), intRed);
            AddBox("CenterVentCore_R", interior, new Vector3( 0.088f, 1.258f, 0.418f), new Vector3(0.132f, 0.026f, 0.022f), intPlastic);
            AddBox("Infotainment1025", interior, new Vector3(0f, 1.135f, 0.426f), new Vector3(0.34f, 0.145f, 0.022f), screenMat);
            AddBox("ClimatePanel",     interior, new Vector3(0f, 1.005f, 0.426f), new Vector3(0.33f, 0.072f, 0.024f), climateMat);
            AddCyl("ClimateDial_L",    interior, new Vector3(-0.115f, 1.005f, 0.410f), new Vector3(0.036f, 0.012f, 0.036f), intSatin).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            AddCyl("ClimateDial_R",    interior, new Vector3( 0.115f, 1.005f, 0.410f), new Vector3(0.036f, 0.012f, 0.036f), intSatin).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            AddBox("ACVentBezel_L", interior, new Vector3(-0.66f, 1.13f, 0.365f), new Vector3(0.10f, 0.14f, 0.022f), intSatin);
            AddBox("ACVent_RedL",   interior, new Vector3(-0.66f, 1.13f, 0.358f), new Vector3(0.074f, 0.112f, 0.022f), intRed);
            AddBox("ACVent_CoreL",  interior, new Vector3(-0.66f, 1.13f, 0.351f), new Vector3(0.052f, 0.088f, 0.022f), intPlastic);
            AddBox("ACVentBezel_R", interior, new Vector3( 0.67f, 1.13f, 0.365f), new Vector3(0.10f, 0.14f, 0.022f), intSatin);
            AddBox("ACVent_RedR",   interior, new Vector3( 0.67f, 1.13f, 0.358f), new Vector3(0.074f, 0.112f, 0.022f), intRed);
            AddBox("ACVent_CoreR",  interior, new Vector3( 0.67f, 1.13f, 0.351f), new Vector3(0.052f, 0.088f, 0.022f), intPlastic);
            AddBox("CenterConsole", interior, new Vector3(0f, 0.78f, 0.16f), new Vector3(0.28f, 0.38f, 0.84f), intPlastic);

            AddBox("DriverSeat", interior, new Vector3(0.40f, 0.80f, -0.22f), new Vector3(0.50f, 0.18f, 0.52f), intLeather);
            AddBox("DriverBack", interior, new Vector3(0.40f, 1.12f, -0.46f), new Vector3(0.46f, 0.56f, 0.12f), intLeather);
            AddBox("DriverStitch", interior, new Vector3(0.40f, 1.12f, -0.395f), new Vector3(0.32f, 0.44f, 0.01f), intRed);
            AddBox("DriverHeadrest", interior, new Vector3(0.40f, 1.46f, -0.48f), new Vector3(0.24f, 0.17f, 0.09f), intLeather);
            AddBox("PassengerSeat", interior, new Vector3(-0.40f, 0.80f, -0.22f), new Vector3(0.50f, 0.18f, 0.52f), intLeather);
            AddBox("PassengerBack", interior, new Vector3(-0.40f, 1.12f, -0.46f), new Vector3(0.46f, 0.56f, 0.12f), intLeather);
            AddBox("PassengerHeadrest", interior, new Vector3(-0.40f, 1.46f, -0.48f), new Vector3(0.24f, 0.17f, 0.09f), intLeather);

            var swPivot = new GameObject("SteeringWheelPivot").transform;
            swPivot.SetParent(interior, false);
            swPivot.localPosition = new Vector3(0.40f, 1.12f, 0.29f);
            swPivot.localRotation = Quaternion.Euler(22f, 0f, 0f);
            CreateMeshChild("WheelRim", swPivot, Vector3.zero, BuildSimpleTorus(0.178f, 0.019f, 44, 14), intLeather).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            CreateMeshChild("WheelRedStitch", swPivot, new Vector3(0f, 0f, -0.015f), BuildSimpleTorus(0.164f, 0.0032f, 36, 8), intRed).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            AddCyl("HornPad", swPivot, new Vector3(0f, -0.005f, -0.016f), new Vector3(0.138f, 0.014f, 0.118f), intLeather).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            AddBox("RedTopMarker", swPivot, new Vector3(0f, 0.178f, -0.002f), new Vector3(0.024f, 0.038f, 0.040f), intRed);
            AddBox("SpokeCtrl_L", swPivot, new Vector3(-0.105f, 0.016f, -0.004f), new Vector3(0.13f, 0.042f, 0.026f), intPlastic);
            AddBox("SpokeCtrl_R", swPivot, new Vector3( 0.105f, 0.016f, -0.004f), new Vector3(0.13f, 0.042f, 0.026f), intPlastic);
            AddBox("SpokeTrim_L", swPivot, new Vector3(-0.105f, -0.008f, -0.012f), new Vector3(0.12f, 0.010f, 0.016f), intSatin);
            AddBox("SpokeTrim_R", swPivot, new Vector3( 0.105f, -0.008f, -0.012f), new Vector3(0.12f, 0.010f, 0.016f), intSatin);
            AddBox("SpokeLow_L", swPivot, new Vector3(-0.056f, -0.102f, -0.006f), new Vector3(0.028f, 0.145f, 0.024f), intSatin).transform.localRotation = Quaternion.Euler(0f, 0f, -24f);
            AddBox("SpokeLow_R", swPivot, new Vector3( 0.056f, -0.102f, -0.006f), new Vector3(0.028f, 0.145f, 0.024f), intSatin).transform.localRotation = Quaternion.Euler(0f, 0f,  24f);
            vc.steeringWheelTransform = swPivot;

            vc.clutchPedalTransform = AddBox("Pedal_Clutch", interior, new Vector3(0.28f, 0.62f, 0.64f), new Vector3(0.06f, 0.14f, 0.02f), intPlastic).transform;
            vc.brakePedalTransform = AddBox("Pedal_Brake", interior, new Vector3(0.40f, 0.62f, 0.64f), new Vector3(0.07f, 0.14f, 0.02f), intPlastic).transform;
            vc.accelPedalTransform = AddBox("Pedal_Accel", interior, new Vector3(0.51f, 0.61f, 0.64f), new Vector3(0.05f, 0.16f, 0.02f), intSatin).transform;

            var gearPivot = new GameObject("GearStickPivot").transform;
            gearPivot.SetParent(interior, false);
            gearPivot.localPosition = new Vector3(0.02f, 0.94f, 0.18f);
            AddCyl("GearShaft", gearPivot, new Vector3(0f, 0.10f, 0f), new Vector3(0.020f, 0.10f, 0.020f), intSatin);
            AddBox("GearKnob", gearPivot, new Vector3(0f, 0.21f, 0f), new Vector3(0.06f, 0.06f, 0.08f), intLeather);
            AddBox("GearRedRing", gearPivot, new Vector3(0f, 0.18f, 0f), new Vector3(0.064f, 0.012f, 0.084f), intRed);
            vc.gearStickTransform = gearPivot;

            var hbPivot = new GameObject("HandbrakePivot").transform;
            hbPivot.SetParent(interior, false);
            hbPivot.localPosition = new Vector3(0.06f, 0.92f, -0.10f);
            AddCyl("HandbrakeGrip", hbPivot, new Vector3(0f, 0.03f, 0.11f), new Vector3(0.032f, 0.12f, 0.032f), intLeather).transform.localRotation = Quaternion.Euler(78f, 0f, 0f);

            var dash = root.AddComponent<DashboardController>();
            dash.vehicle = vc;
            dash.handbrakeLever = hbPivot;
            dash.cabinDomeLight = MakeCabinLight(interior, new Vector3(0f, 1.48f, 0.12f));
            BuildCretaDigitalCluster(interior, dash);

            // Smooth teardrop aero wing mirrors (reuses sculpted car mirror mesh!) + interior rear-view mirror
            Mesh mirL = ProceduralCarMeshFactory.CreateAeroMirrorMesh(false);
            Mesh mirR = ProceduralCarMeshFactory.CreateAeroMirrorMesh(true);
            var mL = BuildAeroMirrorCam(body, "LeftWingMirror", mirL, new Vector3(-0.98f, 1.09f, 0.62f), Quaternion.Euler(0f, -14f, 0f), new Vector3(-1.08f, 1.11f, 0.42f), Quaternion.Euler(0f, 192f, 0f), blackPaint, unlit);
            var mR = BuildAeroMirrorCam(body, "RightWingMirror", mirR, new Vector3(0.98f, 1.09f, 0.62f), Quaternion.Euler(0f, 14f, 0f), new Vector3(1.08f, 1.11f, 0.42f), Quaternion.Euler(0f, 168f, 0f), blackPaint, unlit);
            var mRear = BuildRearMirrorCam(interior, "RearViewMirror", new Vector3(0f, 1.47f, 0.48f), new Vector3(0f, 1.44f, -2.18f), intPlastic, unlit);

            var fpp = new GameObject("FPP_DriverAnchor").transform;
            fpp.SetParent(root.transform, false);
            fpp.localPosition = new Vector3(0.40f, 1.40f, -0.06f);
            fpp.localRotation = Quaternion.Euler(5f, 0f, 0f);

            var meta = root.AddComponent<CarRigMetadata>();
            meta.fppAnchor = fpp;
            meta.mirrorCameras = new[] { mL, mR, mRear };
            meta.outerWindshieldMat = outerGlass;
            meta.innerWindshieldMat = innerGlass;
            meta.aPillars = new[] { pFL.GetComponent<Renderer>(), pFR.GetComponent<Renderer>() };
            meta.matteAPillarMat = intPlastic;

            // --- 4 WHEEL COLLIDERS (2.61 m wheelbase, 17-inch alloys!) ---
            var wcRoot = new GameObject("WheelColliders").transform;
            wcRoot.SetParent(root.transform, false);
            var wmRoot = new GameObject("WheelMeshes").transform;
            wmRoot.SetParent(root.transform, false);

            vc.wheelFL = MakeWC("WC_FL", wcRoot, new Vector3(-TrackX, 0.43f,  AxleZ));
            vc.wheelFR = MakeWC("WC_FR", wcRoot, new Vector3( TrackX, 0.43f,  AxleZ));
            vc.wheelRL = MakeWC("WC_RL", wcRoot, new Vector3(-TrackX, 0.43f, -AxleZ));
            vc.wheelRR = MakeWC("WC_RR", wcRoot, new Vector3( TrackX, 0.43f, -AxleZ));

            Mesh tireMesh = ProceduralCarMeshFactory.CreateContouredTireMesh(WheelRadius, 0.225f, 0.235f, 36);
            Mesh barrelMesh = ProceduralCarMeshFactory.CreateAlloyRimBarrelMesh(0.228f, 0.21f, 32);
            vc.meshFL = MakeWheel17("Wheel_FL", wmRoot, new Vector3(-TrackX, WheelRadius,  AxleZ), -1f, tireMesh, barrelMesh, rubber, alloy, caliperRed, cladding);
            vc.meshFR = MakeWheel17("Wheel_FR", wmRoot, new Vector3( TrackX, WheelRadius,  AxleZ),  1f, tireMesh, barrelMesh, rubber, alloy, caliperRed, cladding);
            vc.meshRL = MakeWheel17("Wheel_RL", wmRoot, new Vector3(-TrackX, WheelRadius, -AxleZ), -1f, tireMesh, barrelMesh, rubber, alloy, caliperRed, cladding);
            vc.meshRR = MakeWheel17("Wheel_RR", wmRoot, new Vector3( TrackX, WheelRadius, -AxleZ),  1f, tireMesh, barrelMesh, rubber, alloy, caliperRed, cladding);

            // Re-enable cleanly so Awake() runs ONCE with ALL WheelColliders, steering & colliders 100% ready!
            root.SetActive(true);
            return vc;
        }

        // --- Smooth Catmull-Rom SUV Loft Generator (44 stations x 28 ring points) ---

        private static Mesh BuildSculptedCretaBodyMesh()
        {
            Station[] ctrl =
            {
                new Station { z = -2.10f, yb = 0.42f, ys = 0.52f, ysh = 0.72f, ybt = 0.88f, yd = 0.94f, wb = 0.52f, ws = 0.62f, wsh = 0.66f, wbt = 0.62f, wd = 0.50f, crown = 0.025f },
                new Station { z = -1.98f, yb = 0.34f, ys = 0.48f, ysh = 0.78f, ybt = 1.00f, yd = 1.06f, wb = 0.74f, ws = 0.84f, wsh = 0.88f, wbt = 0.82f, wd = 0.70f, crown = 0.035f },
                new Station { z = -1.68f, yb = 0.30f, ys = 0.46f, ysh = 0.80f, ybt = 1.04f, yd = 1.09f, wb = 0.82f, ws = 0.88f, wsh = 0.91f, wbt = 0.84f, wd = 0.74f, crown = 0.030f },
                new Station { z = -1.30f, yb = 0.28f, ys = 0.50f, ysh = 0.82f, ybt = 1.06f, yd = 1.10f, wb = 0.84f, ws = 0.90f, wsh = 0.94f, wbt = 0.86f, wd = 0.76f, crown = 0.022f },
                new Station { z = -0.58f, yb = 0.26f, ys = 0.46f, ysh = 0.78f, ybt = 1.04f, yd = 1.08f, wb = 0.83f, ws = 0.88f, wsh = 0.90f, wbt = 0.84f, wd = 0.75f, crown = 0.018f },
                new Station { z =  0.12f, yb = 0.26f, ys = 0.46f, ysh = 0.78f, ybt = 1.03f, yd = 1.07f, wb = 0.83f, ws = 0.88f, wsh = 0.90f, wbt = 0.84f, wd = 0.75f, crown = 0.020f },
                new Station { z =  0.76f, yb = 0.27f, ys = 0.46f, ysh = 0.78f, ybt = 1.03f, yd = 1.07f, wb = 0.84f, ws = 0.89f, wsh = 0.91f, wbt = 0.84f, wd = 0.75f, crown = 0.030f },
                new Station { z =  1.30f, yb = 0.29f, ys = 0.49f, ysh = 0.80f, ybt = 1.00f, yd = 1.04f, wb = 0.84f, ws = 0.90f, wsh = 0.93f, wbt = 0.85f, wd = 0.75f, crown = 0.048f },
                new Station { z =  1.76f, yb = 0.30f, ys = 0.47f, ysh = 0.74f, ybt = 0.95f, yd = 0.99f, wb = 0.78f, ws = 0.84f, wsh = 0.86f, wbt = 0.79f, wd = 0.68f, crown = 0.052f },
                new Station { z =  2.00f, yb = 0.34f, ys = 0.46f, ysh = 0.68f, ybt = 0.87f, yd = 0.92f, wb = 0.66f, ws = 0.74f, wsh = 0.75f, wbt = 0.68f, wd = 0.56f, crown = 0.042f },
                new Station { z =  2.12f, yb = 0.40f, ys = 0.50f, ysh = 0.64f, ybt = 0.78f, yd = 0.82f, wb = 0.48f, ws = 0.56f, wsh = 0.58f, wbt = 0.52f, wd = 0.42f, crown = 0.025f }
            };
            return LoftStations(Subdivide(ctrl, 4), "Proc_CretaBody_v2", true);
        }

        private static Mesh BuildCurvedSuvRoofMesh()
        {
            Station[] ctrl =
            {
                new Station { z = -1.70f, yb = 1.50f, ys = 1.51f, ysh = 1.53f, ybt = 1.55f, yd = 1.56f, wb = 0.58f, ws = 0.60f, wsh = 0.61f, wbt = 0.59f, wd = 0.52f, crown = 0.024f },
                new Station { z = -1.36f, yb = 1.51f, ys = 1.52f, ysh = 1.54f, ybt = 1.57f, yd = 1.58f, wb = 0.64f, ws = 0.66f, wsh = 0.67f, wbt = 0.65f, wd = 0.58f, crown = 0.032f },
                new Station { z = -0.60f, yb = 1.51f, ys = 1.52f, ysh = 1.54f, ybt = 1.57f, yd = 1.58f, wb = 0.66f, ws = 0.68f, wsh = 0.68f, wbt = 0.66f, wd = 0.60f, crown = 0.036f },
                new Station { z =  0.22f, yb = 1.50f, ys = 1.51f, ysh = 1.53f, ybt = 1.56f, yd = 1.57f, wb = 0.65f, ws = 0.67f, wsh = 0.67f, wbt = 0.65f, wd = 0.59f, crown = 0.032f },
                new Station { z =  0.54f, yb = 1.47f, ys = 1.48f, ysh = 1.50f, ybt = 1.52f, yd = 1.53f, wb = 0.61f, ws = 0.63f, wsh = 0.63f, wbt = 0.61f, wd = 0.54f, crown = 0.022f }
            };
            return LoftStations(Subdivide(ctrl, 4), "Proc_CretaRoof_v2", false);
        }

        private static Station[] Subdivide(Station[] pts, int steps)
        {
            var res = new List<Station>();
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Station a = pts[Mathf.Max(0, i - 1)], b = pts[i], c = pts[i + 1], d = pts[Mathf.Min(pts.Length - 1, i + 2)];
                for (int j = 0; j < steps; j++) res.Add(CR(a, b, c, d, (float)j / steps));
            }
            res.Add(pts[pts.Length - 1]);
            return res.ToArray();
        }

        private static Station CR(Station a, Station b, Station c, Station d, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            float E(float p0, float p1, float p2, float p3) =>
                0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
            return new Station
            {
                z = E(a.z, b.z, c.z, d.z), yb = E(a.yb, b.yb, c.yb, d.yb), ys = E(a.ys, b.ys, c.ys, d.ys),
                ysh = E(a.ysh, b.ysh, c.ysh, d.ysh), ybt = E(a.ybt, b.ybt, c.ybt, d.ybt), yd = E(a.yd, b.yd, c.yd, d.yd),
                wb = Mathf.Max(0.01f, E(a.wb, b.wb, c.wb, d.wb)), ws = Mathf.Max(0.01f, E(a.ws, b.ws, c.ws, d.ws)),
                wsh = Mathf.Max(0.01f, E(a.wsh, b.wsh, c.wsh, d.wsh)), wbt = Mathf.Max(0.01f, E(a.wbt, b.wbt, c.wbt, d.wbt)),
                wd = Mathf.Max(0.01f, E(a.wd, b.wd, c.wd, d.wd)), crown = E(a.crown, b.crown, c.crown, d.crown)
            };
        }

        private static Mesh LoftStations(Station[] st, string name, bool arches)
        {
            const int half = 10, ringN = half * 2;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            float z0 = st[0].z, z1 = st[st.Length - 1].z;

            for (int s = 0; s < st.Length; s++)
            {
                Station c = st[s];
                float lift = 0f, flare = 0f;
                if (arches)
                {
                    float df = Mathf.Abs(c.z - AxleZ), dr = Mathf.Abs(c.z + AxleZ);
                    const float archR = 0.405f;
                    if (df < archR) lift = Mathf.Max(lift, WheelRadius + Mathf.Sqrt(archR * archR - df * df) * 0.88f - c.yb);
                    if (dr < archR) lift = Mathf.Max(lift, WheelRadius + Mathf.Sqrt(archR * archR - dr * dr) * 0.88f - c.yb);
                    flare = Mathf.Max(Mathf.Exp(-df * df / (2f * 0.28f * 0.28f)), Mathf.Exp(-dr * dr / (2f * 0.28f * 0.28f))) * 0.055f;
                }
                Vector2[] rh =
                {
                    new Vector2(0f, c.yb),
                    new Vector2(c.wb * 0.65f, c.yb),
                    new Vector2(c.wb, c.yb + lift * 0.72f),
                    new Vector2(c.ws + flare * 0.85f, Mathf.Max(c.ys, c.yb + lift * 0.86f)),
                    new Vector2(c.wsh + flare, Mathf.Lerp(c.ys, c.ysh, 0.56f) + lift * 0.25f),
                    new Vector2(c.wsh + flare * 0.65f, c.ysh),
                    new Vector2(Mathf.Lerp(c.wsh, c.wbt, 0.58f), Mathf.Lerp(c.ysh, c.ybt, 0.56f)),
                    new Vector2(c.wbt, c.ybt),
                    new Vector2(Mathf.Lerp(c.wbt, c.wd, 0.52f), Mathf.Lerp(c.ybt, c.yd, 0.62f)),
                    new Vector2(c.wd * 0.72f, c.yd + c.crown * 0.55f)
                };
                verts.Add(new Vector3(0f, rh[0].y, c.z)); uvs.Add(new Vector2(0f, Mathf.InverseLerp(z0, z1, c.z)));
                for (int i = 1; i < half; i++) { verts.Add(new Vector3(rh[i].x, rh[i].y, c.z)); uvs.Add(new Vector2((float)i / ringN, Mathf.InverseLerp(z0, z1, c.z))); }
                verts.Add(new Vector3(0f, c.yd + c.crown, c.z)); uvs.Add(new Vector2(0.5f, Mathf.InverseLerp(z0, z1, c.z)));
                for (int i = 1; i < half; i++) { Vector2 p = rh[half - i]; verts.Add(new Vector3(-p.x, p.y, c.z)); uvs.Add(new Vector2((float)(half + i) / ringN, Mathf.InverseLerp(z0, z1, c.z))); }
            }
            for (int s = 0; s < st.Length - 1; s++)
            {
                int r0 = s * ringN, r1 = (s + 1) * ringN;
                for (int u = 0; u < ringN; u++)
                {
                    int un = (u + 1) % ringN;
                    tris.Add(r0 + u); tris.Add(r0 + un); tris.Add(r1 + un);
                    tris.Add(r0 + u); tris.Add(r1 + un); tris.Add(r1 + u);
                }
            }
            // Subtle dome end caps
            AddCap(verts, uvs, tris, 0, ringN, st[0], -1f);
            AddCap(verts, uvs, tris, (st.Length - 1) * ringN, ringN, st[st.Length - 1], 1f);

            var m = new Mesh { name = name };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        private static void AddCap(List<Vector3> v, List<Vector2> uv, List<int> t, int rowStart, int ringN, Station st, float sign)
        {
            float midY = (st.yb + st.yd) * 0.5f;
            int cIdx = v.Count;
            v.Add(new Vector3(0f, midY, st.z + sign * 0.022f));
            uv.Add(new Vector2(0.5f, sign > 0 ? 1f : 0f));
            for (int u = 0; u < ringN; u++)
            {
                int un = (u + 1) % ringN;
                if (sign > 0) { t.Add(cIdx); t.Add(rowStart + u); t.Add(rowStart + un); }
                else { t.Add(cIdx); t.Add(rowStart + un); t.Add(rowStart + u); }
            }
        }

        private static void BuildCretaDigitalCluster(Transform interior, DashboardController dash)
        {
            var cluster = new GameObject("CretaDigitalCluster", typeof(Canvas), typeof(CanvasScaler));
            cluster.transform.SetParent(interior, false);
            cluster.transform.localPosition = new Vector3(0.40f, 1.21f, 0.50f);
            cluster.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            cluster.transform.localScale = Vector3.one * 0.00058f;
            cluster.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            cluster.GetComponent<RectTransform>().sizeDelta = new Vector2(460f, 150f);

            var bg = new GameObject("BG", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(cluster.transform, false);
            var rt = bg.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            bg.GetComponent<Image>().color = new Color(0.02f, 0.03f, 0.05f, 0.96f);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            dash.clusterSpeedText = MakeTxt("Spd", bg.transform, font, "0", 62, Color.white, new Vector2(-115f, 8f), new Vector2(180f, 76f));
            MakeTxt("Unit", bg.transform, font, "KM/H", 18, new Color(0.95f, 0.30f, 0.24f), new Vector2(-115f, -38f), new Vector2(120f, 24f));
            dash.clusterGearText = MakeTxt("Gear", bg.transform, font, "N", 64, new Color(0.96f, 0.26f, 0.20f), new Vector2(105f, 8f), new Vector2(130f, 76f));
            MakeTxt("Mode", bg.transform, font, "SPORT", 16, new Color(0.8f, 0.84f, 0.9f), new Vector2(105f, -38f), new Vector2(120f, 24f));

            var fBg = new GameObject("FuelBg", typeof(RectTransform), typeof(Image));
            fBg.transform.SetParent(bg.transform, false);
            var fBgRt = fBg.GetComponent<RectTransform>();
            fBgRt.anchoredPosition = new Vector2(0f, -54f);
            fBgRt.sizeDelta = new Vector2(140f, 10f);
            fBg.GetComponent<Image>().color = new Color(0.16f, 0.16f, 0.18f, 1f);
            var fFill = new GameObject("FuelFill", typeof(RectTransform), typeof(Image));
            fFill.transform.SetParent(fBg.transform, false);
            var fRt = fFill.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero; fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero; fRt.offsetMax = Vector2.zero;
            var img = fFill.GetComponent<Image>();
            img.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillAmount = 0.82f;
            img.color = new Color(0.95f, 0.28f, 0.22f);
            dash.fuelBarFill = img;
        }

        private static Mesh CreateSuvWindshield(bool isFront)
        {
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            float yB = isFront ? 1.05f : 1.08f, yT = isFront ? 1.52f : 1.53f;
            float zB = isFront ? 0.96f : -1.86f, zT = isFront ? 0.50f : -1.50f;
            float wB = isFront ? 0.74f : 0.68f, wT = isFront ? 0.62f : 0.58f;
            float bow = isFront ? 0.105f : -0.09f;
            Vector3 targetOut = isFront ? new Vector3(0f, 0.70f, 0.72f) : new Vector3(0f, 0.70f, -0.72f);

            const int sx = 20, sy = 6;
            Vector3 Eval(float u, float t)
            {
                float nx = u * 2f - 1f;
                return new Vector3(nx * Mathf.Lerp(wB, wT, t), Mathf.Lerp(yB, yT, t), Mathf.Lerp(zB, zT, t) + (1f - nx * nx) * bow);
            }
            for (int r = 0; r <= sy; r++)
            {
                float t = (float)r / sy;
                for (int i = 0; i <= sx; i++)
                {
                    float u = (float)i / sx;
                    Vector3 p = Eval(u, t);
                    Vector3 n = Vector3.Cross(Eval(Mathf.Clamp01(u + 0.01f), t) - Eval(Mathf.Clamp01(u - 0.01f), t),
                                              Eval(u, Mathf.Clamp01(t + 0.01f)) - Eval(u, Mathf.Clamp01(t - 0.01f))).normalized;
                    if (Vector3.Dot(n, targetOut) < 0f) n = -n;
                    verts.Add(p); norms.Add(n); uvs.Add(new Vector2(u, t));
                }
            }
            int st = sx + 1;
            for (int r = 0; r < sy; r++)
                for (int i = 0; i < sx; i++)
                {
                    int a = r * st + i, b = a + 1, c = a + st, d = c + 1;
                    if (isFront) { tris.Add(a); tris.Add(d); tris.Add(c); tris.Add(a); tris.Add(b); tris.Add(d); }
                    else { tris.Add(a); tris.Add(c); tris.Add(d); tris.Add(a); tris.Add(d); tris.Add(b); }
                }
            if (tris.Count >= 3 && Vector3.Dot(Vector3.Cross(verts[tris[1]] - verts[tris[0]], verts[tris[2]] - verts[tris[0]]), norms[tris[0]]) < 0f)
                for (int k = 0; k < tris.Count; k += 3) { int tmp = tris[k + 1]; tris[k + 1] = tris[k + 2]; tris[k + 2] = tmp; }
            var m = new Mesh { name = isFront ? "Creta_WS_F" : "Creta_WS_R" };
            m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs); m.SetTriangles(tris, 0); m.RecalculateBounds();
            return m;
        }

        private static Mesh CreateSuvSideWindow(bool right)
        {
            float sx = right ? 1f : -1f;
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            float[] zs = { -1.36f, -0.78f, -0.22f, 0.30f, 0.68f };
            float[] xB = { 0.76f, 0.77f, 0.77f, 0.76f, 0.74f };
            float[] xT = { 0.61f, 0.63f, 0.63f, 0.62f, 0.60f };
            for (int r = 0; r <= 3; r++)
            {
                float t = r / 3f;
                for (int i = 0; i < zs.Length; i++)
                {
                    verts.Add(new Vector3(sx * Mathf.Lerp(xB[i], xT[i], t), Mathf.Lerp(1.06f, 1.50f, t), zs[i]));
                    norms.Add(new Vector3(sx * 0.92f, 0.38f, 0f).normalized);
                    uvs.Add(new Vector2((float)i / (zs.Length - 1), t));
                }
            }
            int st = zs.Length;
            for (int r = 0; r < 3; r++)
                for (int i = 0; i < zs.Length - 1; i++)
                {
                    int a = r * st + i, b = a + 1, c = a + st, d = c + 1;
                    if (right) { tris.Add(a); tris.Add(c); tris.Add(d); tris.Add(a); tris.Add(d); tris.Add(b); }
                    else { tris.Add(a); tris.Add(d); tris.Add(c); tris.Add(a); tris.Add(b); tris.Add(d); }
                }
            var m = new Mesh { name = right ? "Creta_SG_R" : "Creta_SG_L" };
            m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs); m.SetTriangles(tris, 0); m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildSimpleTorus(float majorR, float minorR, int maj, int min)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= maj; i++)
            {
                float a = (float)i / maj * Mathf.PI * 2f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                for (int j = 0; j <= min; j++)
                {
                    float b = (float)j / min * Mathf.PI * 2f;
                    float r = majorR + minorR * Mathf.Cos(b);
                    v.Add(new Vector3(ca * r, sa * r, Mathf.Sin(b) * minorR));
                }
            }
            int st = min + 1;
            for (int i = 0; i < maj; i++)
                for (int j = 0; j < min; j++)
                {
                    int a = i * st + j, b = a + 1, c = a + st, d = c + 1;
                    t.Add(a); t.Add(c); t.Add(d); t.Add(a); t.Add(d); t.Add(b);
                }
            var m = new Mesh { name = "Creta_WheelTorus" };
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        private static WheelCollider MakeWC(string name, Transform parent, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var wc = go.AddComponent<WheelCollider>();
            wc.mass = 22f; wc.radius = WheelRadius; wc.suspensionDistance = 0.20f;
            var sp = wc.suspensionSpring; sp.spring = 34000f; sp.damper = 4200f; sp.targetPosition = 0.45f;
            wc.suspensionSpring = sp;
            return wc;
        }

        private static Transform MakeWheel17(string name, Transform parent, Vector3 pos, float side, Mesh tire, Mesh barrel, Material rubber, Material alloy, Material caliper, Material dark)
        {
            var r = new GameObject(name).transform;
            r.SetParent(parent, false); r.localPosition = pos;
            CreateMeshChild("Tire", r, Vector3.zero, tire, rubber);
            CreateMeshChild("Alloy17", r, Vector3.zero, barrel, alloy);
            AddCyl("Hub", r, new Vector3(side * 0.055f, 0f, 0f), new Vector3(0.12f, 0.032f, 0.12f), dark).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            AddBox("Caliper", r, new Vector3(side * 0.03f, 0.09f, -0.09f), new Vector3(0.05f, 0.09f, 0.06f), caliper);
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f * Mathf.Deg2Rad;
                var sp = AddBox($"Spoke_{i}", r, new Vector3(side * 0.072f, Mathf.Cos(a) * 0.115f, Mathf.Sin(a) * 0.115f), new Vector3(0.022f, 0.19f, 0.028f), alloy);
                sp.transform.localRotation = Quaternion.Euler(i * 72f, 0f, 0f);
            }
            return r;
        }

        private static Camera BuildAeroMirrorCam(Transform parent, string name, Mesh shellMesh, Vector3 pos, Quaternion rot, Vector3 camPos, Quaternion camRot, Material shellMat, Shader unlit)
        {
            var rt = new RenderTexture(256, 128, 16) { name = "Creta_" + name + "_RT" };
            var h = CreateMeshChild(name + "_Housing", parent, pos, shellMesh, shellMat);
            h.transform.localRotation = rot;
            var m = new Material(unlit) { name = "Creta_" + name + "_Mat", mainTexture = rt };
            m.SetTexture("_BaseMap", rt); m.SetTextureScale("_BaseMap", new Vector2(-1f, 1f)); m.SetTextureOffset("_BaseMap", new Vector2(1f, 0f));
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name + "_Glass";
            q.transform.SetParent(h.transform, false); q.transform.localPosition = new Vector3(0f, 0.004f, -0.068f);
            q.transform.localScale = new Vector3(0.155f, 0.090f, 1f); q.GetComponent<Renderer>().sharedMaterial = m;
            q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Object.DestroyImmediate(q.GetComponent<Collider>()); // CRITICAL: DestroyImmediate!
            var cg = new GameObject(name + "_Cam"); cg.transform.SetParent(parent, false); cg.transform.localPosition = camPos; cg.transform.localRotation = camRot;
            var c = cg.AddComponent<Camera>(); c.targetTexture = rt; c.fieldOfView = 56f; c.nearClipPlane = 0.2f; c.farClipPlane = 180f; c.enabled = false;
            return c;
        }

        private static Camera BuildRearMirrorCam(Transform parent, string name, Vector3 pos, Vector3 camPos, Material shellMat, Shader unlit)
        {
            var rt = new RenderTexture(256, 128, 16) { name = "Creta_" + name + "_RT" };
            var h = AddBox(name + "_Housing", parent, pos, new Vector3(0.26f, 0.075f, 0.028f), shellMat);
            var m = new Material(unlit) { name = "Creta_" + name + "_Mat", mainTexture = rt };
            m.SetTexture("_BaseMap", rt); m.SetTextureScale("_BaseMap", new Vector2(-1f, 1f)); m.SetTextureOffset("_BaseMap", new Vector2(1f, 0f));
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name + "_Glass";
            q.transform.SetParent(h.transform, false); q.transform.localPosition = new Vector3(0f, 0f, -0.54f);
            q.transform.localScale = new Vector3(0.92f, 0.86f, 1f); q.GetComponent<Renderer>().sharedMaterial = m;
            q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Object.DestroyImmediate(q.GetComponent<Collider>()); // CRITICAL: DestroyImmediate!
            var cg = new GameObject(name + "_Cam"); cg.transform.SetParent(parent, false); cg.transform.localPosition = camPos; cg.transform.localRotation = Quaternion.Euler(2f, 180f, 0f);
            var c = cg.AddComponent<Camera>(); c.targetTexture = rt; c.fieldOfView = 58f; c.nearClipPlane = 0.2f; c.farClipPlane = 180f; c.enabled = false;
            return c;
        }

        private static void BuildContactShadow(Transform body, Shader lit)
        {
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[N * N];
            float h = (N - 1) * 0.5f;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x - h) / (h * 0.85f), dy = (y - h) / (h * 0.90f);
                    float d = Mathf.Pow(Mathf.Abs(dx), 2.8f) + Mathf.Pow(Mathf.Abs(dy), 3.4f);
                    float a = Mathf.Clamp01(1f - Mathf.Pow(Mathf.Clamp01(d), 0.78f));
                    px[y * N + x] = new Color(0.01f, 0.02f, 0.04f, a * a * 0.88f);
                }
            tex.SetPixels(px); tex.Apply(false, true);
            var m = new Material(lit) { name = "Creta_ContactShadow" };
            m.SetTexture("_BaseMap", tex); m.SetFloat("_Surface", 1f);
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 2990;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "ContactShadow"; q.transform.SetParent(body, false);
            q.transform.localPosition = new Vector3(0f, 0.035f, 0f); q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            q.transform.localScale = new Vector3(2.08f, 4.55f, 1f);
            q.GetComponent<Renderer>().sharedMaterial = m; q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Object.DestroyImmediate(q.GetComponent<Collider>()); // CRITICAL: DestroyImmediate!
        }

        private static Light MakeSpotLight(string name, Transform parent, Vector3 pos)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = pos;
            var l = go.AddComponent<Light>(); l.type = LightType.Spot; l.intensity = 4.2f; l.range = 44f; l.spotAngle = 54f; l.enabled = false;
            return l;
        }

        private static Light MakeCabinLight(Transform parent, Vector3 pos)
        {
            var go = new GameObject("CabinDomeLight"); go.transform.SetParent(parent, false); go.transform.localPosition = pos;
            var l = go.AddComponent<Light>(); l.type = LightType.Point; l.range = 2.8f; l.intensity = 0.55f; l.color = new Color(1f, 0.78f, 0.54f); l.shadows = LightShadows.None;
            return l;
        }

        private static Text MakeTxt(string n, Transform p, Font f, string s, int sz, Color c, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(n, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(p, false);
            var rt = go.GetComponent<RectTransform>(); rt.anchoredPosition = pos; rt.sizeDelta = size;
            var t = go.GetComponent<Text>(); t.text = s; t.font = f; t.fontSize = sz; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleCenter; t.color = c;
            return t;
        }

        private static GameObject CreateMeshChild(string name, Transform p, Vector3 pos, Mesh mesh, Material mat)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(p, false); go.transform.localPosition = pos;
            go.GetComponent<MeshFilter>().sharedMesh = mesh; go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject AddBox(string name, Transform p, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name; go.transform.SetParent(p, false); go.transform.localPosition = pos; go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>()); // CRITICAL: DestroyImmediate!
            return go;
        }

        private static GameObject AddCyl(string name, Transform p, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name; go.transform.SetParent(p, false); go.transform.localPosition = pos; go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>()); // CRITICAL: DestroyImmediate!
            return go;
        }

        private static Material MakeClearcoat(string name, Shader sh, Color c, float met, float sm, float cm, float cs)
        {
            var m = new Material(sh) { name = name };
            m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", met); m.SetFloat("_Smoothness", sm);
            if (m.HasProperty("_ClearCoatMask")) m.SetFloat("_ClearCoatMask", cm);
            if (m.HasProperty("_ClearCoatSmoothness")) m.SetFloat("_ClearCoatSmoothness", cs);
            m.EnableKeyword("_CLEARCOAT");
            return m;
        }

        private static Material MakeSolid(string name, Shader sh, Color c, float sm, float met)
        {
            var m = new Material(sh) { name = name };
            m.color = c; m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", sm); m.SetFloat("_Metallic", met);
            return m;
        }

        private static Material MakeMatteInt(string name, Shader sh, Color c, float sm, float met)
        {
            var m = MakeSolid(name, sh, c, sm, met); DisableEnv(m); return m;
        }

        private static void DisableEnv(Material m)
        {
            if (m.HasProperty("_EnvironmentReflections")) m.SetFloat("_EnvironmentReflections", 0f);
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        }

        private static Material MakeEmissive(string name, Shader sh, Color b, Color em)
        {
            var m = MakeSolid(name, sh, b, 0.85f, 0f);
            m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", em);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return m;
        }

        private static Material MakeScreenMat(string name, Shader sh, Texture2D tex, float emitStrength)
        {
            var m = new Material(sh) { name = name };
            m.SetTexture("_BaseMap", tex); m.mainTexture = tex;
            m.SetTexture("_EmissionMap", tex); m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.white * emitStrength);
            m.SetFloat("_Smoothness", 0.15f);
            DisableEnv(m);
            return m;
        }

        private static Texture2D CreateInfotainment1025Texture()
        {
            const int W = 256, H = 128;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (float)x / W; float v = (float)y / H;
                    Color c = new Color(0.04f, 0.06f, 0.10f, 1f);
                    if (u < 0.34f && v > 0.12f && v < 0.88f)
                    {
                        c = new Color(0.76f, 0.80f, 0.66f, 1f);
                        if (Mathf.Abs(u - 0.17f - Mathf.Sin(v * 8f) * 0.04f) < 0.015f) c = new Color(0.95f, 0.72f, 0.24f, 1f);
                        if (Mathf.Abs(v - 0.50f) < 0.014f) c = new Color(0.94f, 0.94f, 0.96f, 1f);
                    }
                    else if (u >= 0.36f && u < 0.66f && v > 0.12f && v < 0.88f)
                    {
                        c = new Color(0.07f, 0.10f, 0.16f, 1f);
                        if (v > 0.48f && v < 0.52f && u > 0.42f && u < 0.60f) c = new Color(0.28f, 0.72f, 0.96f, 1f);
                    }
                    else if (u >= 0.68f && v > 0.12f && v < 0.88f)
                    {
                        c = new Color(0.05f, 0.08f, 0.13f, 1f);
                        float dx = (u - 0.83f) / 0.11f; float dy = (v - 0.50f) / 0.22f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        if (r > 0.85f && r < 0.98f) c = new Color(0.72f, 0.80f, 0.92f, 1f);
                    }
                    if (v < 0.12f || v > 0.88f) c = new Color(0.02f, 0.03f, 0.05f, 1f);
                    px[y * W + x] = c;
                }
            t.SetPixels(px); t.Apply(false, true); return t;
        }

        private static Texture2D CreateClimatePanelTexture()
        {
            const int W = 192, H = 48;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (float)x / W; float v = (float)y / H;
                    Color c = new Color(0.05f, 0.055f, 0.065f, 1f);
                    if (u > 0.28f && u < 0.72f && v > 0.34f && v < 0.66f)
                        c = new Color(0.06f, 0.11f, 0.18f, 1f);
                    if (u > 0.30f && u < 0.70f && v > 0.16f && v < 0.24f)
                        c = new Color(0.42f, 0.45f, 0.50f, 1f);
                    px[y * W + x] = c;
                }
            t.SetPixels(px); t.Apply(false, true); return t;
        }

        private static Material MakeGlass(string name, Shader ag, Shader fb, float cull, float ba, float ea, float rb, float fw, float sp)
        {
            if (ag == null) return MakeSolid(name, fb, new Color(0.03f, 0.05f, 0.08f, 0.72f), 0.95f, 0.25f);
            var m = new Material(ag) { name = name };
            m.SetFloat("_Cull", cull); m.SetColor("_TintColor", new Color(0.03f, 0.05f, 0.09f, 1f));
            m.SetFloat("_BaseAlpha", ba); m.SetFloat("_EdgeAlpha", ea); m.SetFloat("_FresnelPower", 4.2f);
            m.SetFloat("_F0", 0.075f); m.SetFloat("_Smoothness", 0.985f); m.SetFloat("_ReflectionBoost", rb);
            m.SetColor("_FritColor", new Color(0.02f, 0.022f, 0.026f, 1f)); m.SetFloat("_FritWidth", fw); m.SetFloat("_SpecStrength", sp);
            return m;
        }
    }

    /// <summary>Holds camera/mirror/glass references on runtime-built vehicle rigs.</summary>
    public class CarRigMetadata : MonoBehaviour
    {
        public Transform fppAnchor;
        public Camera[] mirrorCameras;
        public Material outerWindshieldMat;
        public Material innerWindshieldMat;
        public Renderer[] aPillars;
        public Material matteAPillarMat;
    }
}
