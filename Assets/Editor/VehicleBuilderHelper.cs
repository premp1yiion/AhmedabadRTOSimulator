using UnityEditor;
using UnityEngine;

namespace AhmedabadRTO.Editor
{
    public static class VehicleBuilderHelper
    {
        public static VehicleController BuildIndianHatchback(
            Vector3 spawnPos,
            Quaternion spawnRot,
            Shader litShader,
            out Camera[] mirrorCameras,
            out Transform fppAnchor,
            out DashboardController dashboardController)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Models"))
                AssetDatabase.CreateFolder("Assets", "Models");

            var carRoot = new GameObject("RTO_TestCar_Hatchback");
            carRoot.tag = "TestVehicle";
            carRoot.transform.SetPositionAndRotation(spawnPos, spawnRot);

            var rb = carRoot.AddComponent<Rigidbody>();
            rb.mass = 960f;
            rb.linearDamping = 0.08f;
            rb.angularDamping = 1.8f;

            var inputMgr = carRoot.AddComponent<VehicleInputManager>();
            var controller = carRoot.AddComponent<VehicleController>();
            controller.inputManager = inputMgr;
            carRoot.AddComponent<VehicleAudioController>();
            carRoot.AddComponent<WheelEffectsController>();

            // Vibrant Dr. Driving-style clearcoat automotive metallic materials
            Material paintMat = MakeClearcoatPaintMat("Car_MetallicPaint", litShader, new Color(0.08f, 0.42f, 0.90f)); // Vivid Sport Cobalt Blue
            Material roofBlackMat = MakeClearcoatPaintMat("Car_GlossBlack", litShader, new Color(0.05f, 0.06f, 0.08f));
            Material darkTrim = MakeMat("Car_DarkTrim", litShader, new Color(0.10f, 0.11f, 0.13f), 0.30f, 0.08f);
            Material chromeMat = MakeMat("Car_Chrome", litShader, new Color(0.92f, 0.94f, 0.96f), 0.95f, 0.96f);
            Material rubberMat = MakeMat("Car_TireRubber", litShader, new Color(0.07f, 0.07f, 0.08f), 0.22f, 0.0f);
            Material alloyMat = MakeMat("Car_Alloy", litShader, new Color(0.82f, 0.84f, 0.88f), 0.88f, 0.92f);
            Material brakeDiscMat = MakeMat("Car_BrakeDisc", litShader, new Color(0.58f, 0.60f, 0.64f), 0.72f, 0.88f);
            Material caliperMat = MakeClearcoatPaintMat("Car_CaliperRed", litShader, new Color(0.82f, 0.10f, 0.08f));
            Material glassMat = MakeGlassMat("Car_Glass", litShader);
            Material interiorMat = MakeMat("Car_Interior", litShader, new Color(0.11f, 0.12f, 0.14f), 0.18f, 0.0f);
            Material seatMat = MakeMat("Car_SeatFabric", litShader, new Color(0.18f, 0.19f, 0.21f), 0.12f, 0.0f);
            Material dashMat = MakeMat("Car_DashPlastic", litShader, new Color(0.08f, 0.09f, 0.10f), 0.18f, 0.0f);
            Material amberMat = MakeEmissiveMat("Car_IndicatorAmber", litShader, new Color(0.95f, 0.50f, 0.06f));
            Material brakeMat = MakeEmissiveMat("Car_BrakeRed", litShader, new Color(0.68f, 0.05f, 0.05f));
            Material reverseMat = MakeEmissiveMat("Car_ReverseWhite", litShader, new Color(0.85f, 0.90f, 0.95f));
            Material headlightMat = MakeEmissiveMat("Car_Headlight", litShader, new Color(1f, 0.97f, 0.88f));
            headlightMat.SetColor("_EmissionColor", new Color(1f, 0.96f, 0.86f) * 1.4f);
            Material drlMat = MakeEmissiveMat("Car_DRL", litShader, new Color(0.92f, 0.97f, 1.0f));
            drlMat.SetColor("_EmissionColor", new Color(0.92f, 0.97f, 1.0f) * 2.2f);
            Material screenMat = MakeEmissiveMat("Car_Infotainment", litShader, new Color(0.08f, 0.16f, 0.26f));
            screenMat.SetColor("_EmissionColor", new Color(0.12f, 0.42f, 0.72f) * 0.6f);

            var plateTex = SaveTexAsset(ProceduralTextureFactory.CreateLicensePlateTexture("GJ 01 RT 2026"), "Assets/Materials/Tex_PlateGJ01.png");
            Material plateMat = MakeMat("Car_PlateGJ01", litShader, Color.white, 0.42f, 0.12f);
            plateMat.SetTexture("_BaseMap", plateTex);
            plateMat.mainTexture = plateTex;
            EditorUtility.SetDirty(plateMat);

            // Body hierarchy
            var body = new GameObject("Body");
            body.transform.SetParent(carRoot.transform, false);

            // Solid invisible physics box collider matching sculpted body footprint cleanly
            var colObj = new GameObject("ChassisCollider");
            colObj.tag = "TestVehicle";
            colObj.transform.SetParent(body.transform, false);
            colObj.transform.localPosition = new Vector3(0f, 0.56f, 0f);
            var mainCol = colObj.AddComponent<BoxCollider>();
            mainCol.size = new Vector3(1.68f, 0.58f, 3.82f);

            // Soft grounded dark contact shadow under chassis so car feels firmly planted on tarmac
            var csMat = MakeMat("Car_ContactShadow", litShader, new Color(0.03f, 0.04f, 0.06f, 0.52f), 0.0f, 0.0f);
            ConfigureUrpTransparent(csMat, 2990);
            var csQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            csQuad.name = "ContactShadow";
            csQuad.transform.SetParent(body.transform, false);
            csQuad.transform.localPosition = new Vector3(0f, 0.035f, 0f);
            csQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            csQuad.transform.localScale = new Vector3(1.92f, 4.10f, 1f);
            var csRend = csQuad.GetComponent<Renderer>();
            csRend.sharedMaterial = csMat;
            csRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Object.DestroyImmediate(csQuad.GetComponent<Collider>());

            // --- SCULPTED AUTOMOTIVE BODY SHELL ---
            var bodyMesh = SaveMeshAsset(ProceduralCarMeshFactory.CreateHatchbackBodyMesh(), "Assets/Models/HatchbackBody.asset");
            var bodyShell = CreateMeshObject("SculptedBodyShell", body.transform, bodyMesh, paintMat);
            bodyShell.tag = "TestVehicle";

            // Gloss-black floating roof + integrated rear spoiler lip
            var roofMesh = SaveMeshAsset(ProceduralCarMeshFactory.CreateRoofShellMesh(), "Assets/Models/HatchbackRoof.asset");
            CreateMeshObject("SculptedRoofCanopy", body.transform, roofMesh, roofBlackMat);

            // Sporty side skirts & sculpted rear diffuser + REAL hollow dual-wall chrome exhaust assembly!
            CreateBox("SideSkirt_L", body.transform, new Vector3(-0.82f, 0.22f, 0f), new Vector3(0.065f, 0.065f, 1.72f), darkTrim, false);
            CreateBox("SideSkirt_R", body.transform, new Vector3( 0.82f, 0.22f, 0f), new Vector3(0.065f, 0.065f, 1.72f), darkTrim, false);
            CreateBox("FrontSplitter", body.transform, new Vector3(0f, 0.23f, 1.90f), new Vector3(1.12f, 0.045f, 0.14f), darkTrim, false);

            Material sootMat = MakeMat("Car_ExhaustSoot", litShader, new Color(0.03f, 0.03f, 0.035f), 0.08f, 0.2f);
            Material exhaustSteelMat = MakeMat("Car_ExhaustSteel", litShader, new Color(0.36f, 0.37f, 0.40f), 0.46f, 0.82f);
            SaveMeshAsset(ProceduralCarMeshFactory.CreateExhaustTipMesh(0.044f, 0.035f, 0.24f, 0.028f, 30), "Assets/Models/ExhaustTipHollow.asset");
            SaveMeshAsset(ProceduralCarMeshFactory.CreateMufflerDrumMesh(0.28f, 0.135f, 0.38f, 24), "Assets/Models/MufflerDrum.asset");
            CarVisualUpgrader.BuildExhaustAssembly(body.transform, chromeMat, sootMat, exhaustSteelMat, darkTrim, roofBlackMat);

            // Sculpted wheel-arch fender flares hugging all 4 wheels
            var flaresRoot = new GameObject("ArchFlares_v2").transform;
            flaresRoot.SetParent(body.transform, false);
            var flareMeshL = SaveMeshAsset(ProceduralCarMeshFactory.CreateWheelArchFlareMesh(-1f, 0.34f, 0.415f, 0.065f, 24), "Assets/Models/ArchFlareL.asset");
            var flareMeshR = SaveMeshAsset(ProceduralCarMeshFactory.CreateWheelArchFlareMesh( 1f, 0.34f, 0.415f, 0.065f, 24), "Assets/Models/ArchFlareR.asset");
            CreateMeshObject("ArchFlare_FL", flaresRoot, flareMeshL, darkTrim).transform.localPosition = new Vector3(-0.81f, 0.325f,  1.225f);
            CreateMeshObject("ArchFlare_FR", flaresRoot, flareMeshR, darkTrim).transform.localPosition = new Vector3( 0.81f, 0.325f,  1.225f);
            CreateMeshObject("ArchFlare_RL", flaresRoot, flareMeshL, darkTrim).transform.localPosition = new Vector3(-0.82f, 0.325f, -1.225f);
            CreateMeshObject("ArchFlare_RR", flaresRoot, flareMeshR, darkTrim).transform.localPosition = new Vector3( 0.82f, 0.325f, -1.225f);

            // Dark recessed wheel-well liners
            Vector3[] wellPos =
            {
                new Vector3(-0.68f, 0.38f,  1.225f), new Vector3(0.68f, 0.38f,  1.225f),
                new Vector3(-0.68f, 0.38f, -1.225f), new Vector3(0.68f, 0.38f, -1.225f)
            };
            for (int i = 0; i < wellPos.Length; i++)
            {
                var liner = CreateCylinder($"WheelWell_{i}", body.transform, wellPos[i], new Vector3(0.69f, 0.13f, 0.69f), darkTrim, false);
                liner.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }

            // Front honeycomb grille + chrome accent wing + fog light pods
            CreateBox("FrontGrille", body.transform, new Vector3(0f, 0.50f, 1.92f), new Vector3(0.92f, 0.19f, 0.07f), darkTrim, false);
            CreateBox("GrilleChromeBar", body.transform, new Vector3(0f, 0.57f, 1.95f), new Vector3(0.88f, 0.025f, 0.04f), chromeMat, false);
            CreateBox("LowerAirDam", body.transform, new Vector3(0f, 0.32f, 1.93f), new Vector3(0.96f, 0.10f, 0.06f), darkTrim, false);
            CreateBox("FogPod_L", body.transform, new Vector3(-0.60f, 0.35f, 1.88f), new Vector3(0.18f, 0.11f, 0.08f), darkTrim, false);
            CreateBox("FogPod_R", body.transform, new Vector3( 0.60f, 0.35f, 1.88f), new Vector3(0.18f, 0.11f, 0.08f), darkTrim, false);
            CreateCylinder("FogLens_L", body.transform, new Vector3(-0.60f, 0.35f, 1.92f), new Vector3(0.065f, 0.02f, 0.065f), drlMat, false).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            CreateCylinder("FogLens_R", body.transform, new Vector3( 0.60f, 0.35f, 1.92f), new Vector3(0.065f, 0.02f, 0.065f), drlMat, false).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            // Pillars (gloss-black modern floating-roof pillars)
            CreateBox("Pillar_FL", body.transform, new Vector3(-0.66f, 1.16f, 0.66f), new Vector3(0.07f, 0.56f, 0.09f), roofBlackMat, false).transform.localRotation = Quaternion.Euler(-40f, 0f, 11f);
            CreateBox("Pillar_FR", body.transform, new Vector3( 0.66f, 1.16f, 0.66f), new Vector3(0.07f, 0.56f, 0.09f), roofBlackMat, false).transform.localRotation = Quaternion.Euler(-40f, 0f, -11f);
            CreateBox("Pillar_BL", body.transform, new Vector3(-0.69f, 1.18f, -0.26f), new Vector3(0.06f, 0.56f, 0.12f), roofBlackMat, false).transform.localRotation = Quaternion.Euler(0f, 0f, 11f);
            CreateBox("Pillar_BR", body.transform, new Vector3( 0.69f, 1.18f, -0.26f), new Vector3(0.06f, 0.56f, 0.12f), roofBlackMat, false).transform.localRotation = Quaternion.Euler(0f, 0f, -11f);
            CreateBox("Pillar_RL", body.transform, new Vector3(-0.65f, 1.19f, -1.28f), new Vector3(0.11f, 0.54f, 0.24f), roofBlackMat, false).transform.localRotation = Quaternion.Euler(22f, 0f, 10f);
            CreateBox("Pillar_RR", body.transform, new Vector3( 0.65f, 1.19f, -1.28f), new Vector3(0.11f, 0.54f, 0.24f), roofBlackMat, false).transform.localRotation = Quaternion.Euler(22f, 0f, -10f);

            // Curved tinted front & rear windshields + enclosed side window glass + chrome beltline trim!
            var fwMesh = SaveMeshAsset(ProceduralCarMeshFactory.CreateCurvedWindshieldMesh(true), "Assets/Models/WindshieldFront.asset");
            var rwMesh = SaveMeshAsset(ProceduralCarMeshFactory.CreateCurvedWindshieldMesh(false), "Assets/Models/WindshieldRear.asset");
            var frontGlass = CreateMeshObject("WindshieldFront", body.transform, fwMesh, glassMat);
            frontGlass.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var rearGlass = CreateMeshObject("WindshieldRear", body.transform, rwMesh, glassMat);
            rearGlass.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var sgL = CreateBox("SideGlass_L", body.transform, new Vector3(-0.69f, 1.18f, -0.34f), new Vector3(0.025f, 0.48f, 1.62f), glassMat, false);
            sgL.transform.localRotation = Quaternion.Euler(0f, 0f, 11f);
            sgL.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var sgR = CreateBox("SideGlass_R", body.transform, new Vector3( 0.69f, 1.18f, -0.34f), new Vector3(0.025f, 0.48f, 1.62f), glassMat, false);
            sgR.transform.localRotation = Quaternion.Euler(0f, 0f, -11f);
            sgR.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // Chrome window beltline, subtle door seam lines, and sculpted character crease
            CreateBox("ChromeBelt_L", body.transform, new Vector3(-0.785f, 0.95f, -0.34f), new Vector3(0.025f, 0.022f, 1.80f), chromeMat, false);
            CreateBox("ChromeBelt_R", body.transform, new Vector3( 0.785f, 0.95f, -0.34f), new Vector3(0.025f, 0.022f, 1.80f), chromeMat, false);
            CreateBox("DoorSeam_FL", body.transform, new Vector3(-0.858f, 0.63f,  0.52f), new Vector3(0.012f, 0.62f, 0.016f), darkTrim, false);
            CreateBox("DoorSeam_FR", body.transform, new Vector3( 0.858f, 0.63f,  0.52f), new Vector3(0.012f, 0.62f, 0.016f), darkTrim, false);
            CreateBox("DoorSeam_RL", body.transform, new Vector3(-0.858f, 0.63f, -0.26f), new Vector3(0.012f, 0.62f, 0.016f), darkTrim, false);
            CreateBox("DoorSeam_RR", body.transform, new Vector3( 0.858f, 0.63f, -0.26f), new Vector3(0.012f, 0.62f, 0.016f), darkTrim, false);
            // Rear spoiler vertical sporty side end-plates
            CreateBox("SpoilerPlate_L", body.transform, new Vector3(-0.61f, 1.44f, -1.46f), new Vector3(0.025f, 0.09f, 0.22f), roofBlackMat, false);
            CreateBox("SpoilerPlate_R", body.transform, new Vector3( 0.61f, 1.44f, -1.46f), new Vector3(0.025f, 0.09f, 0.22f), roofBlackMat, false);

            // Twin windshield wipers
            CreateBox("Wiper_L", body.transform, new Vector3(-0.26f, 0.94f, 0.89f), new Vector3(0.46f, 0.018f, 0.022f), darkTrim, false).transform.localRotation = Quaternion.Euler(0f, -6f, -5f);
            CreateBox("Wiper_R", body.transform, new Vector3( 0.24f, 0.94f, 0.89f), new Vector3(0.46f, 0.018f, 0.022f), darkTrim, false).transform.localRotation = Quaternion.Euler(0f, -8f, -5f);

            // Flush body door handles (chrome accent)
            CreateBox("Handle_FL", body.transform, new Vector3(-0.855f, 0.82f, -0.02f), new Vector3(0.03f, 0.04f, 0.16f), chromeMat, false);
            CreateBox("Handle_FR", body.transform, new Vector3( 0.855f, 0.82f, -0.02f), new Vector3(0.03f, 0.04f, 0.16f), chromeMat, false);
            CreateBox("Handle_RL", body.transform, new Vector3(-0.850f, 0.84f, -0.94f), new Vector3(0.03f, 0.04f, 0.15f), chromeMat, false);
            CreateBox("Handle_RR", body.transform, new Vector3( 0.850f, 0.84f, -0.94f), new Vector3(0.03f, 0.04f, 0.15f), chromeMat, false);

            // Sleek shark-fin roof antenna
            var sharkMesh = SaveMeshAsset(ProceduralCarMeshFactory.CreateSharkFinMesh(), "Assets/Models/SharkFin.asset");
            var shark = CreateMeshObject("SharkFinAntenna", body.transform, sharkMesh, roofBlackMat);
            shark.transform.localPosition = new Vector3(0f, 1.48f, -1.08f);

            // High-security GJ-01 plates
            CreateBox("PlateFront", body.transform, new Vector3(0f, 0.42f, 1.96f), new Vector3(0.52f, 0.12f, 0.02f), plateMat, false);
            CreateBox("PlateRear", body.transform, new Vector3(0f, 0.57f, -1.94f), new Vector3(0.52f, 0.12f, 0.02f), plateMat, false);

            // Smoked projector headlight housings + crisp round optic lenses + LED DRL eyebrows!
            CreateBox("HeadlightHousing_L", body.transform, new Vector3(-0.59f, 0.64f, 1.81f), new Vector3(0.36f, 0.13f, 0.22f), darkTrim, false).transform.localRotation = Quaternion.Euler(8f, -16f, 0f);
            CreateBox("HeadlightHousing_R", body.transform, new Vector3( 0.59f, 0.64f, 1.81f), new Vector3(0.36f, 0.13f, 0.22f), darkTrim, false).transform.localRotation = Quaternion.Euler(8f,  16f, 0f);
            var hlMeshL = CreateSphere("Headlight_L", body.transform, new Vector3(-0.56f, 0.64f, 1.88f), 0.095f, headlightMat, false).GetComponent<Renderer>();
            var hlMeshR = CreateSphere("Headlight_R", body.transform, new Vector3( 0.56f, 0.64f, 1.88f), 0.095f, headlightMat, false).GetComponent<Renderer>();
            CreateBox("DRL_L", body.transform, new Vector3(-0.60f, 0.585f, 1.86f), new Vector3(0.34f, 0.022f, 0.14f), drlMat, false).transform.localRotation = Quaternion.Euler(0f, -16f, 0f);
            CreateBox("DRL_R", body.transform, new Vector3( 0.60f, 0.585f, 1.86f), new Vector3(0.34f, 0.022f, 0.14f), drlMat, false).transform.localRotation = Quaternion.Euler(0f,  16f, 0f);
            // Chrome emblem badge on front grille & rear hatch
            var badgeF = CreateCylinder("FrontBadge", body.transform, new Vector3(0f, 0.57f, 1.97f), new Vector3(0.095f, 0.015f, 0.095f), chromeMat, false);
            badgeF.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var badgeR = CreateCylinder("RearBadge", body.transform, new Vector3(0f, 0.72f, -1.91f), new Vector3(0.085f, 0.015f, 0.085f), chromeMat, false);
            badgeR.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            controller.headlightRenderers = new[] { hlMeshL, hlMeshR };

            var indFL = CreateBox("Indicator_FL", body.transform, new Vector3(-0.77f, 0.65f, 1.73f), new Vector3(0.09f, 0.06f, 0.14f), amberMat, false).GetComponent<Renderer>();
            var indFR = CreateBox("Indicator_FR", body.transform, new Vector3( 0.77f, 0.65f, 1.73f), new Vector3(0.09f, 0.06f, 0.14f), amberMat, false).GetComponent<Renderer>();
            var indRL = CreateBox("Indicator_RL", body.transform, new Vector3(-0.73f, 0.80f, -1.81f), new Vector3(0.16f, 0.09f, 0.10f), amberMat, false).GetComponent<Renderer>();
            var indRR = CreateBox("Indicator_RR", body.transform, new Vector3( 0.73f, 0.80f, -1.81f), new Vector3(0.16f, 0.09f, 0.10f), amberMat, false).GetComponent<Renderer>();
            var brakeL = CreateBox("Brake_L", body.transform, new Vector3(-0.60f, 0.80f, -1.85f), new Vector3(0.28f, 0.11f, 0.09f), brakeMat, false).GetComponent<Renderer>();
            var brakeR = CreateBox("Brake_R", body.transform, new Vector3( 0.60f, 0.80f, -1.85f), new Vector3(0.28f, 0.11f, 0.09f), brakeMat, false).GetComponent<Renderer>();
            // High-mount stop lamp on spoiler lip
            var chmsl = CreateBox("Brake_HighMount", body.transform, new Vector3(0f, 1.44f, -1.50f), new Vector3(0.32f, 0.032f, 0.04f), brakeMat, false).GetComponent<Renderer>();
            var revL = CreateBox("Reverse_L", body.transform, new Vector3(-0.56f, 0.71f, -1.85f), new Vector3(0.19f, 0.06f, 0.06f), reverseMat, false).GetComponent<Renderer>();
            var revR = CreateBox("Reverse_R", body.transform, new Vector3( 0.56f, 0.71f, -1.85f), new Vector3(0.19f, 0.06f, 0.06f), reverseMat, false).GetComponent<Renderer>();

            // Modern full-width connected LED tail-light bar!
            var tailBar = CreateBox("TailLightBar", body.transform, new Vector3(0f, 0.81f, -1.86f), new Vector3(1.16f, 0.042f, 0.06f), brakeMat, false).GetComponent<Renderer>();

            controller.leftIndicatorRenderers = new[] { indFL, indRL };
            controller.rightIndicatorRenderers = new[] { indFR, indRR };
            controller.brakeLightRenderers = new[] { brakeL, brakeR, chmsl, tailBar };
            controller.reverseLightRenderers = new[] { revL, revR };

            // Headlight spot beams (toggled with L key)
            var hlObjL = new GameObject("SpotHeadlight_L");
            hlObjL.transform.SetParent(body.transform, false);
            hlObjL.transform.localPosition = new Vector3(-0.58f, 0.66f, 1.98f);
            var hlL = hlObjL.AddComponent<Light>();
            hlL.type = LightType.Spot; hlL.intensity = 3.2f; hlL.range = 40f; hlL.spotAngle = 52f; hlL.enabled = false;
            var hlObjR = new GameObject("SpotHeadlight_R");
            hlObjR.transform.SetParent(body.transform, false);
            hlObjR.transform.localPosition = new Vector3(0.58f, 0.66f, 1.98f);
            var hlR = hlObjR.AddComponent<Light>();
            hlR.type = LightType.Spot; hlR.intensity = 3.2f; hlR.range = 40f; hlR.spotAngle = 52f; hlR.enabled = false;
            controller.headlightLeft = hlL;
            controller.headlightRight = hlR;

            // --- REFINED RHD COCKPIT INTERIOR ---
            var interior = new GameObject("Interior_RHD");
            interior.transform.SetParent(body.transform, false);

            CreateBox("DashboardMain", interior.transform, new Vector3(0f, 0.89f, 0.52f), new Vector3(1.36f, 0.28f, 0.42f), dashMat, false);
            CreateBox("DashHoodCowl", interior.transform, new Vector3(0.36f, 1.07f, 0.46f), new Vector3(0.34f, 0.14f, 0.26f), dashMat, false);
            CreateBox("InfotainmentScreen", interior.transform, new Vector3(0f, 1.01f, 0.46f), new Vector3(0.24f, 0.14f, 0.025f), screenMat, false);
            CreateBox("CenterConsole", interior.transform, new Vector3(0f, 0.66f, 0.16f), new Vector3(0.24f, 0.34f, 0.72f), interiorMat, false);
            // Bolstered seats + headrests
            CreateBox("DriverSeat", interior.transform, new Vector3(0.36f, 0.70f, -0.22f), new Vector3(0.46f, 0.18f, 0.50f), seatMat, false);
            CreateBox("DriverBack", interior.transform, new Vector3(0.36f, 1.00f, -0.44f), new Vector3(0.42f, 0.52f, 0.11f), seatMat, false);
            CreateBox("DriverHeadrest", interior.transform, new Vector3(0.36f, 1.32f, -0.46f), new Vector3(0.22f, 0.16f, 0.09f), seatMat, false);
            CreateBox("PassengerSeat", interior.transform, new Vector3(-0.36f, 0.70f, -0.22f), new Vector3(0.46f, 0.18f, 0.50f), seatMat, false);
            CreateBox("PassengerBack", interior.transform, new Vector3(-0.36f, 1.00f, -0.44f), new Vector3(0.42f, 0.52f, 0.11f), seatMat, false);
            CreateBox("PassengerHeadrest", interior.transform, new Vector3(-0.36f, 1.32f, -0.46f), new Vector3(0.22f, 0.16f, 0.09f), seatMat, false);

            // Flat-bottom 3-spoke leather steering wheel (RHD: X = +0.36)
            var swPivot = new GameObject("SteeringWheelPivot");
            swPivot.transform.SetParent(interior.transform, false);
            swPivot.transform.localPosition = new Vector3(0.36f, 0.96f, 0.25f);
            swPivot.transform.localRotation = Quaternion.Euler(22f, 0f, 0f);
            CreateCylinder("SteeringHub", swPivot.transform, Vector3.zero, new Vector3(0.11f, 0.03f, 0.11f), darkTrim, false).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            CreateBox("SteeringSpokeL", swPivot.transform, new Vector3(-0.09f, 0f, 0f), new Vector3(0.16f, 0.03f, 0.028f), alloyMat, false);
            CreateBox("SteeringSpokeR", swPivot.transform, new Vector3( 0.09f, 0f, 0f), new Vector3(0.16f, 0.03f, 0.028f), alloyMat, false);
            CreateBox("SteeringSpokeB", swPivot.transform, new Vector3(0f, -0.09f, 0f), new Vector3(0.036f, 0.16f, 0.028f), alloyMat, false);
            for (int s = 0; s < 16; s++)
            {
                float a = s * (360f / 16f) * Mathf.Deg2Rad;
                var seg = CreateBox($"Rim_{s}", swPivot.transform, new Vector3(Mathf.Cos(a) * 0.175f, Mathf.Sin(a) * 0.175f, 0f), new Vector3(0.075f, 0.030f, 0.030f), darkTrim, false);
                seg.transform.localRotation = Quaternion.Euler(0f, 0f, s * 22.5f + 90f);
            }
            controller.steeringWheelTransform = swPivot.transform;

            // Pedals & gear stick with boot
            var clutch = CreateBox("Pedal_Clutch", interior.transform, new Vector3(0.24f, 0.50f, 0.56f), new Vector3(0.06f, 0.14f, 0.02f), darkTrim, false);
            var brake = CreateBox("Pedal_Brake", interior.transform, new Vector3(0.36f, 0.50f, 0.56f), new Vector3(0.07f, 0.14f, 0.02f), darkTrim, false);
            var accel = CreateBox("Pedal_Accel", interior.transform, new Vector3(0.47f, 0.49f, 0.56f), new Vector3(0.05f, 0.16f, 0.02f), alloyMat, false);
            controller.clutchPedalTransform = clutch.transform;
            controller.brakePedalTransform = brake.transform;
            controller.accelPedalTransform = accel.transform;

            var gearPivot = new GameObject("GearStickPivot");
            gearPivot.transform.SetParent(interior.transform, false);
            gearPivot.transform.localPosition = new Vector3(0.02f, 0.78f, 0.16f);
            CreateCylinder("GearShaft", gearPivot.transform, new Vector3(0f, 0.10f, 0f), new Vector3(0.018f, 0.10f, 0.018f), chromeMat, false);
            CreateSphere("GearKnob", gearPivot.transform, new Vector3(0f, 0.21f, 0f), 0.055f, darkTrim, false);
            controller.gearStickTransform = gearPivot.transform;

            // 3D Dashboard Instrument Cluster
            dashboardController = carRoot.AddComponent<DashboardController>();
            dashboardController.vehicle = controller;
            var speedDialTex = SaveTexAsset(ProceduralTextureFactory.CreateDashboardDialTexture(256, false), "Assets/Materials/Tex_SpeedDial.png");
            var rpmDialTex = SaveTexAsset(ProceduralTextureFactory.CreateDashboardDialTexture(256, true), "Assets/Materials/Tex_RpmDial.png");
            Material speedDialMat = MakeMat("Dash_SpeedDial", litShader, Color.white, 0.2f, 0f);
            speedDialMat.mainTexture = speedDialTex; speedDialMat.SetTexture("_BaseMap", speedDialTex);
            EditorUtility.SetDirty(speedDialMat);
            Material rpmDialMat = MakeMat("Dash_RpmDial", litShader, Color.white, 0.2f, 0f);
            rpmDialMat.mainTexture = rpmDialTex; rpmDialMat.SetTexture("_BaseMap", rpmDialTex);
            EditorUtility.SetDirty(rpmDialMat);
            Material needleMat = MakeEmissiveMat("Dash_Needle", litShader, new Color(1f, 0.25f, 0.1f));
            needleMat.SetColor("_EmissionColor", new Color(1f, 0.25f, 0.1f) * 2.2f);

            var clusterRoot = new GameObject("InstrumentCluster");
            clusterRoot.transform.SetParent(interior.transform, false);
            clusterRoot.transform.localPosition = new Vector3(0.36f, 1.06f, 0.45f);
            clusterRoot.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);

            var speedQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            speedQuad.name = "SpeedDial"; speedQuad.transform.SetParent(clusterRoot.transform, false);
            speedQuad.transform.localPosition = new Vector3(0.065f, 0f, 0f);
            speedQuad.transform.localScale = new Vector3(0.115f, 0.115f, 1f);
            speedQuad.GetComponent<Renderer>().sharedMaterial = speedDialMat;
            Object.DestroyImmediate(speedQuad.GetComponent<Collider>());

            var rpmQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            rpmQuad.name = "RpmDial"; rpmQuad.transform.SetParent(clusterRoot.transform, false);
            rpmQuad.transform.localPosition = new Vector3(-0.065f, 0f, 0f);
            rpmQuad.transform.localScale = new Vector3(0.115f, 0.115f, 1f);
            rpmQuad.GetComponent<Renderer>().sharedMaterial = rpmDialMat;
            Object.DestroyImmediate(rpmQuad.GetComponent<Collider>());

            var speedNeedlePivot = new GameObject("SpeedNeedlePivot");
            speedNeedlePivot.transform.SetParent(speedQuad.transform, false);
            speedNeedlePivot.transform.localPosition = new Vector3(0f, 0f, -0.02f);
            CreateBox("Needle", speedNeedlePivot.transform, new Vector3(0f, 0.20f, 0f), new Vector3(0.04f, 0.40f, 0.02f), needleMat, false);
            dashboardController.speedNeedle = speedNeedlePivot.transform;

            var rpmNeedlePivot = new GameObject("RpmNeedlePivot");
            rpmNeedlePivot.transform.SetParent(rpmQuad.transform, false);
            rpmNeedlePivot.transform.localPosition = new Vector3(0f, 0f, -0.02f);
            CreateBox("Needle", rpmNeedlePivot.transform, new Vector3(0f, 0.20f, 0f), new Vector3(0.04f, 0.40f, 0.02f), needleMat, false);
            dashboardController.rpmNeedle = rpmNeedlePivot.transform;

            Material lampOffMat = MakeEmissiveMat("Dash_Lamp", litShader, new Color(0.12f, 0.12f, 0.12f));
            dashboardController.seatbeltLamp = CreateBox("Lamp_Belt", clusterRoot.transform, new Vector3(0.0f, -0.045f, -0.004f), new Vector3(0.018f, 0.018f, 0.006f), lampOffMat, false).GetComponent<Renderer>();
            dashboardController.handbrakeLamp = CreateBox("Lamp_Handbrake", clusterRoot.transform, new Vector3(0.022f, -0.045f, -0.004f), new Vector3(0.018f, 0.018f, 0.006f), lampOffMat, false).GetComponent<Renderer>();
            dashboardController.stallLamp = CreateBox("Lamp_Stall", clusterRoot.transform, new Vector3(-0.022f, -0.045f, -0.004f), new Vector3(0.018f, 0.018f, 0.006f), lampOffMat, false).GetComponent<Renderer>();
            dashboardController.leftBlinkLamp = CreateBox("Lamp_LeftBlink", clusterRoot.transform, new Vector3(-0.05f, 0.068f, -0.004f), new Vector3(0.020f, 0.014f, 0.006f), lampOffMat, false).GetComponent<Renderer>();
            dashboardController.rightBlinkLamp = CreateBox("Lamp_RightBlink", clusterRoot.transform, new Vector3(0.05f, 0.068f, -0.004f), new Vector3(0.020f, 0.014f, 0.006f), lampOffMat, false).GetComponent<Renderer>();

            // Sculpted aero painted wing mirrors + unobstructed Rear-View mirror camera
            CreateBox("MirrorStalk_L", body.transform, new Vector3(-0.83f, 0.93f, 0.56f), new Vector3(0.12f, 0.04f, 0.06f), darkTrim, false);
            CreateBox("MirrorStalk_R", body.transform, new Vector3( 0.83f, 0.93f, 0.56f), new Vector3(0.12f, 0.04f, 0.06f), darkTrim, false);
            var mMeshL = SaveMeshAsset(ProceduralCarMeshFactory.CreateAeroMirrorMesh(false), "Assets/Models/MirrorL.asset");
            var mMeshR = SaveMeshAsset(ProceduralCarMeshFactory.CreateAeroMirrorMesh(true), "Assets/Models/MirrorR.asset");
            mirrorCameras = new Camera[3];
            mirrorCameras[0] = CreateAeroMirror(body.transform, "LeftWingMirror", mMeshL, new Vector3(-0.95f, 0.96f, 0.56f), Quaternion.Euler(0f, -14f, 0f), new Vector3(-1.02f, 0.98f, 0.35f), Quaternion.Euler(0f, 192f, 0f), paintMat, litShader);
            mirrorCameras[1] = CreateAeroMirror(body.transform, "RightWingMirror", mMeshR, new Vector3(0.95f, 0.96f, 0.56f), Quaternion.Euler(0f, 14f, 0f), new Vector3(1.02f, 0.98f, 0.35f), Quaternion.Euler(0f, 168f, 0f), paintMat, litShader);
            mirrorCameras[2] = CreateRearViewMirror(interior.transform, "RearViewMirror", new Vector3(0f, 1.37f, 0.44f), new Vector3(0.24f, 0.07f, 0.025f), Quaternion.Euler(4f, 0f, 0f), new Vector3(0f, 1.32f, -2.02f), Quaternion.Euler(2f, 180f, 0f), darkTrim, litShader);

            // FPP Driver Eye Anchor (Right-Hand Drive)
            var anchorObj = new GameObject("FPP_DriverAnchor");
            anchorObj.transform.SetParent(carRoot.transform, false);
            anchorObj.transform.localPosition = new Vector3(0.36f, 1.24f, -0.06f);
            anchorObj.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);
            fppAnchor = anchorObj.transform;

            // --- SCULPTED MULTI-SPOKE ALLOY WHEELS WITH BRAKE DISCS & CALIPERS ---
            var tireMesh = SaveMeshAsset(ProceduralCarMeshFactory.CreateContouredTireMesh(0.305f, 0.195f, 0.215f, 36), "Assets/Models/TireContoured.asset");
            var rimBarrelMesh = SaveMeshAsset(ProceduralCarMeshFactory.CreateAlloyRimBarrelMesh(0.20f, 0.19f, 32), "Assets/Models/AlloyBarrel.asset");

            var wcRoot = new GameObject("WheelColliders");
            wcRoot.transform.SetParent(carRoot.transform, false);
            var wmRoot = new GameObject("WheelMeshes");
            wmRoot.transform.SetParent(carRoot.transform, false);

            controller.wheelFL = CreateWheelCollider("WC_FL", wcRoot.transform, new Vector3(-0.77f, 0.38f,  1.225f));
            controller.wheelFR = CreateWheelCollider("WC_FR", wcRoot.transform, new Vector3( 0.77f, 0.38f,  1.225f));
            controller.wheelRL = CreateWheelCollider("WC_RL", wcRoot.transform, new Vector3(-0.77f, 0.38f, -1.225f));
            controller.wheelRR = CreateWheelCollider("WC_RR", wcRoot.transform, new Vector3( 0.77f, 0.38f, -1.225f));

            controller.meshFL = CreateRealWheelVisual("Wheel_FL", wmRoot.transform, new Vector3(-0.77f, 0.305f,  1.225f), -1f, tireMesh, rimBarrelMesh, rubberMat, alloyMat, brakeDiscMat, caliperMat, darkTrim);
            controller.meshFR = CreateRealWheelVisual("Wheel_FR", wmRoot.transform, new Vector3( 0.77f, 0.305f,  1.225f),  1f, tireMesh, rimBarrelMesh, rubberMat, alloyMat, brakeDiscMat, caliperMat, darkTrim);
            controller.meshRL = CreateRealWheelVisual("Wheel_RL", wmRoot.transform, new Vector3(-0.77f, 0.305f, -1.225f), -1f, tireMesh, rimBarrelMesh, rubberMat, alloyMat, brakeDiscMat, caliperMat, darkTrim);
            controller.meshRR = CreateRealWheelVisual("Wheel_RR", wmRoot.transform, new Vector3( 0.77f, 0.305f, -1.225f),  1f, tireMesh, rimBarrelMesh, rubberMat, alloyMat, brakeDiscMat, caliperMat, darkTrim);

            return controller;
        }

        private static Camera CreateAeroMirror(
            Transform parent, string name, Mesh shellMesh,
            Vector3 housingPos, Quaternion housingRot,
            Vector3 camLocalPos, Quaternion camLocalRot, Material housingMat, Shader litShader)
        {
            string rtPath = $"Assets/Materials/{name}_RT.renderTexture";
            var rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(rtPath);
            if (rt == null)
            {
                rt = new RenderTexture(512, 256, 16) { name = name + "_RT" };
                AssetDatabase.CreateAsset(rt, rtPath);
            }

            var housing = CreateMeshObject(name + "_Housing", parent, shellMesh, housingMat);
            housing.transform.localPosition = housingPos;
            housing.transform.localRotation = housingRot;

            // CRITICAL FIX: Use Unlit shader (bright always, never dark in cabin shadow) +
            // POSITIVE scale (NO backface culling!) + UV X-flip for authentic mirror reflection!
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture") ?? litShader;
            Material glassMat = MakeMirrorUnlitMat(name + "_Screen", unlitShader, rt);

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name + "_Surface";
            quad.transform.SetParent(housing.transform, false);
            quad.transform.localPosition = new Vector3(0f, 0.004f, -0.068f);
            quad.transform.localRotation = Quaternion.identity; // Quad front normal faces -Z (toward driver!)
            quad.transform.localScale = new Vector3(0.158f, 0.092f, 1f);
            quad.GetComponent<Renderer>().sharedMaterial = glassMat;
            quad.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Object.DestroyImmediate(quad.GetComponent<Collider>());

            var camObj = new GameObject(name + "_Camera");
            camObj.transform.SetParent(parent, false);
            camObj.transform.localPosition = camLocalPos;
            camObj.transform.localRotation = camLocalRot;
            var cam = camObj.AddComponent<Camera>();
            cam.targetTexture = rt; cam.fieldOfView = 56f; cam.nearClipPlane = 0.2f; cam.farClipPlane = 180f; cam.enabled = false;
            return cam;
        }

        private static Camera CreateRearViewMirror(
            Transform parent, string name,
            Vector3 housingPos, Vector3 housingScale, Quaternion housingRot,
            Vector3 camLocalPos, Quaternion camLocalRot, Material housingMat, Shader litShader)
        {
            string rtPath = $"Assets/Materials/{name}_RT.renderTexture";
            var rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(rtPath);
            if (rt == null)
            {
                rt = new RenderTexture(512, 256, 16) { name = name + "_RT" };
                AssetDatabase.CreateAsset(rt, rtPath);
            }

            var housing = CreateBox(name + "_Housing", parent, housingPos, housingScale, housingMat, false);
            housing.transform.localRotation = housingRot;

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture") ?? litShader;
            Material glassMat = MakeMirrorUnlitMat(name + "_Screen", unlitShader, rt);

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name + "_Surface";
            quad.transform.SetParent(housing.transform, false);
            quad.transform.localPosition = new Vector3(0f, 0f, -0.54f);
            quad.transform.localRotation = Quaternion.identity;
            quad.transform.localScale = new Vector3(0.92f, 0.86f, 1f);
            quad.GetComponent<Renderer>().sharedMaterial = glassMat;
            quad.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Object.DestroyImmediate(quad.GetComponent<Collider>());

            var camObj = new GameObject(name + "_Camera");
            camObj.transform.SetParent(parent, false);
            camObj.transform.localPosition = camLocalPos;
            camObj.transform.localRotation = camLocalRot;
            var cam = camObj.AddComponent<Camera>();
            cam.targetTexture = rt; cam.fieldOfView = 58f; cam.nearClipPlane = 0.2f; cam.farClipPlane = 180f; cam.enabled = false;
            return cam;
        }

        private static Material MakeMirrorUnlitMat(string name, Shader unlitShader, RenderTexture rt)
        {
            string safe = name.Replace(" ", "_").Replace(":", "").Replace("/", "_");
            string path = $"Assets/Materials/Mat_{safe}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(unlitShader) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = unlitShader;
            m.mainTexture = rt;
            m.mainTextureScale = new Vector2(-1f, 1f); // mirror horizontal flip via UV, NOT negative scale!
            m.mainTextureOffset = new Vector2(1f, 0f);
            if (m.HasProperty("_BaseMap"))
            {
                m.SetTexture("_BaseMap", rt);
                m.SetTextureScale("_BaseMap", new Vector2(-1f, 1f));
                m.SetTextureOffset("_BaseMap", new Vector2(1f, 0f));
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static WheelCollider CreateWheelCollider(string name, Transform parent, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var wc = go.AddComponent<WheelCollider>();
            wc.mass = 18f; wc.radius = 0.305f; wc.suspensionDistance = 0.16f;
            var sp = wc.suspensionSpring;
            sp.spring = 26000f; sp.damper = 3200f; sp.targetPosition = 0.45f;
            wc.suspensionSpring = sp;
            return wc;
        }

        private static Transform CreateRealWheelVisual(
            string name, Transform parent, Vector3 localPos, float sideSign,
            Mesh tireMesh, Mesh rimBarrelMesh,
            Material tireMat, Material alloyMat, Material discMat, Material caliperMat, Material darkMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;

            CreateMeshObject("Tire", root.transform, tireMesh, tireMat);
            CreateMeshObject("AlloyBarrel", root.transform, rimBarrelMesh, alloyMat);

            // Recessed center hub + 5 chrome lug nuts + 5 twin machined alloy spokes
            var hub = CreateCylinder("CenterHub", root.transform, new Vector3(sideSign * 0.05f, 0f, 0f), new Vector3(0.11f, 0.032f, 0.11f), darkMat, false);
            hub.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f;
                float ar = a * Mathf.Deg2Rad;
                var lug = CreateCylinder($"Lug_{i}", root.transform, new Vector3(sideSign * 0.080f, Mathf.Cos(ar) * 0.036f, Mathf.Sin(ar) * 0.036f), new Vector3(0.016f, 0.012f, 0.016f), alloyMat, false);
                lug.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                for (int pair = -1; pair <= 1; pair += 2)
                {
                    var spk = CreateBox($"Spoke_{i}_{pair}", root.transform, Vector3.zero, new Vector3(0.022f, 0.175f, 0.020f), alloyMat, false);
                    float ang = (a + pair * 9f) * Mathf.Deg2Rad;
                    spk.transform.localPosition = new Vector3(sideSign * 0.068f, Mathf.Cos(ang) * 0.105f, Mathf.Sin(ang) * 0.105f);
                    spk.transform.localRotation = Quaternion.Euler(a + pair * 9f, 0f, 0f);
                }
            }

            // Ventilated brake disc rotor + sporty red caliper
            var disc = CreateCylinder("BrakeDisc", root.transform, new Vector3(sideSign * -0.015f, 0f, 0f), new Vector3(0.27f, 0.014f, 0.27f), discMat, false);
            disc.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            CreateBox("BrakeCaliper", root.transform, new Vector3(sideSign * -0.008f, 0.085f, -0.095f), new Vector3(0.055f, 0.085f, 0.065f), caliperMat, false);

            return root.transform;
        }

        private static GameObject CreateMeshObject(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static Mesh SaveMeshAsset(Mesh mesh, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat, bool withCollider)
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

        private static GameObject CreateCylinder(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool withCollider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!withCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static GameObject CreateSphere(string name, Transform parent, Vector3 localPos, float diam, Material mat, bool withCollider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = Vector3.one * diam;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!withCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static Texture2D SaveTexAsset(Texture2D tex, string path)
        {
            byte[] png = tex.EncodeToPNG();
            System.IO.File.WriteAllBytes(path, png);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        public static Material MakeClearcoatPaintMat(string name, Shader shader, Color color)
        {
            var m = MakeMat(name, shader, color, 0.86f, 0.68f);
            if (m.HasProperty("_ClearCoatMask")) m.SetFloat("_ClearCoatMask", 1.0f);
            if (m.HasProperty("_ClearCoatSmoothness")) m.SetFloat("_ClearCoatSmoothness", 0.94f);
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material MakeMat(string name, Shader shader, Color color, float smoothness, float metallic)
        {
            string safe = name.Replace(" ", "_").Replace(":", "").Replace("/", "_");
            string path = $"Assets/Materials/Mat_{safe}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            var m = new Material(shader) { name = name };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            m.color = color;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        public static Material MakeEmissiveMat(string name, Shader shader, Color color)
        {
            string safe = name.Replace(" ", "_").Replace(":", "").Replace("/", "_");
            string path = $"Assets/Materials/Mat_{safe}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            var m = MakeMat(name, shader, color, 0.5f, 0.0f);
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material MakeGlassMat(string name, Shader shader)
        {
            string safe = name.Replace(" ", "_").Replace(":", "").Replace("/", "_");
            string path = $"Assets/Materials/Mat_{safe}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            // Realistic laminated glass: subtle tint, LOW glare so FPP cockpit view is crystal clear!
            Color col = new Color(0.16f, 0.26f, 0.36f, 0.14f);
            m.color = col;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.52f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.0f);
            ConfigureUrpTransparent(m, 3000);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void ConfigureUrpTransparent(Material m, int queue)
        {
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.SetShaderPassEnabled("DepthOnly", false);
            m.renderQueue = queue;
        }
    }
}
