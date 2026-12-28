using UnityEngine;

namespace AhmedabadRTO
{
    /// <summary>
    /// Upgrades the RTO hatchback visually at Play time so the sleek curved spline body,
    /// sculpted wheel-arch flares, rounded spoiler/diffuser, and hollow dual-wall slash-cut
    /// chrome exhaust + underbody muffler appear immediately — even without rebuilding the scene.
    /// Zero changes to colliders, wheel physics, cameras, or test evaluation references.
    /// </summary>
    public class CarVisualUpgrader : MonoBehaviour
    {
        public const string MarkerName = "ExhaustAssembly_v2";

        private static bool _sceneHooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoUpgradeOnPlay()
        {
            if (!_sceneHooked)
            {
                _sceneHooked = true;
                UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, __) => TryUpgrade();
            }
            TryUpgrade();
        }

        private static void TryUpgrade()
        {
            var car = FindAnyObjectByType<VehicleController>();
            if (car == null || !car.useProceduralUpgrades) return;
            if (car.transform.Find("Body/" + MarkerName) == null)
                ApplyUpgrade(car);
            UpgradeCarGlassGeometryAndRear(car);
            UpgradeCarMaterialsAndLights(car);
        }

        public static void ApplyUpgrade(VehicleController car)
        {
            if (car == null) return;
            Transform body = car.transform.Find("Body");
            if (body == null) return;

            // 1. Replace boxy low-poly body/roof/glass/mirror/antenna meshes with smooth spline-lofted v2 meshes
            ReplaceMesh(body, "SculptedBodyShell", ProceduralCarMeshFactory.CreateHatchbackBodyMesh());
            ReplaceMesh(body, "SculptedRoofCanopy", ProceduralCarMeshFactory.CreateRoofShellMesh());
            ReplaceMesh(body, "WindshieldFront", ProceduralCarMeshFactory.CreateCurvedWindshieldMesh(true));
            ReplaceMesh(body, "WindshieldRear", ProceduralCarMeshFactory.CreateCurvedWindshieldMesh(false));
            ReplaceMesh(body, "SharkFinAntenna", ProceduralCarMeshFactory.CreateSharkFinMesh());
            ReplaceMesh(body, "LeftWingMirror_Housing", ProceduralCarMeshFactory.CreateAeroMirrorMesh(false));
            ReplaceMesh(body, "RightWingMirror_Housing", ProceduralCarMeshFactory.CreateAeroMirrorMesh(true));

            // 2. Smooth 36-seg tires & 32-seg alloy rims
            Mesh newTire = ProceduralCarMeshFactory.CreateContouredTireMesh(0.305f, 0.195f, 0.215f, 36);
            Mesh newBarrel = ProceduralCarMeshFactory.CreateAlloyRimBarrelMesh(0.20f, 0.19f, 32);
            string[] wheelNames = { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" };
            Transform wmRoot = car.transform.Find("WheelMeshes");
            if (wmRoot != null)
            {
                for (int i = 0; i < wheelNames.Length; i++)
                {
                    Transform w = wmRoot.Find(wheelNames[i]);
                    if (w == null) continue;
                    ReplaceMesh(w, "Tire", newTire);
                    ReplaceMesh(w, "AlloyBarrel", newBarrel);
                }
            }

            // Grab existing car materials so PBR clearcoat/chrome/dark-trim match perfectly
            Material paintMat = GetMat(body, "SculptedBodyShell");
            Material darkTrim = GetMat(body, "SideSkirt_L") ?? GetMat(body, "FrontGrille");
            Material chromeMat = GetMat(body, "ExhaustTip") ?? GetMat(body, "GrilleChromeBar");
            Material glossBlack = GetMat(body, "SculptedRoofCanopy");
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            Material sootMat = new Material(litShader) { name = "Mat_ExhaustSoot" };
            sootMat.color = new Color(0.03f, 0.03f, 0.035f);
            if (sootMat.HasProperty("_BaseColor")) sootMat.SetColor("_BaseColor", sootMat.color);
            if (sootMat.HasProperty("_Smoothness")) sootMat.SetFloat("_Smoothness", 0.08f);
            if (sootMat.HasProperty("_Metallic")) sootMat.SetFloat("_Metallic", 0.2f);

            Material mufflerMat = new Material(litShader) { name = "Mat_ExhaustSteel" };
            mufflerMat.color = new Color(0.36f, 0.37f, 0.40f);
            if (mufflerMat.HasProperty("_BaseColor")) mufflerMat.SetColor("_BaseColor", mufflerMat.color);
            if (mufflerMat.HasProperty("_Smoothness")) mufflerMat.SetFloat("_Smoothness", 0.46f);
            if (mufflerMat.HasProperty("_Metallic")) mufflerMat.SetFloat("_Metallic", 0.82f);

            // 3. Soften boxy exterior trim cubes so the silhouette reads rounded & cohesive
            SoftenOrHide(body, "ExhaustTip", false); // Replaced with real hollow dual exhaust below
            SoftenOrHide(body, "RearDiffuser", false);
            SoftenOrHide(body, "RearSkidPlate", false);
            AdjustBox(body, "FrontSplitter", new Vector3(0f, 0.23f, 1.90f), new Vector3(1.12f, 0.045f, 0.14f));
            AdjustBox(body, "SideSkirt_L", new Vector3(-0.82f, 0.22f, 0f), new Vector3(0.065f, 0.065f, 1.72f));
            AdjustBox(body, "SideSkirt_R", new Vector3( 0.82f, 0.22f, 0f), new Vector3(0.065f, 0.065f, 1.72f));

            // 4. Sculpted wheel-arch fender flares hugging all 4 wheels
            if (body.Find("ArchFlares_v2") == null)
            {
                var flaresRoot = new GameObject("ArchFlares_v2").transform;
                flaresRoot.SetParent(body, false);
                Mesh flareL = ProceduralCarMeshFactory.CreateWheelArchFlareMesh(-1f, 0.34f, 0.415f, 0.065f, 24);
                Mesh flareR = ProceduralCarMeshFactory.CreateWheelArchFlareMesh( 1f, 0.34f, 0.415f, 0.065f, 24);
                Material flareMat = darkTrim ?? paintMat;
                CreateMeshChild("ArchFlare_FL", flaresRoot, new Vector3(-0.81f, 0.325f,  1.225f), flareL, flareMat);
                CreateMeshChild("ArchFlare_FR", flaresRoot, new Vector3( 0.81f, 0.325f,  1.225f), flareR, flareMat);
                CreateMeshChild("ArchFlare_RL", flaresRoot, new Vector3(-0.82f, 0.325f, -1.225f), flareL, flareMat);
                CreateMeshChild("ArchFlare_RR", flaresRoot, new Vector3( 0.82f, 0.325f, -1.225f), flareR, flareMat);
            }

            // 5. Real sculpted rear diffuser + dual hollow slash-cut chrome exhaust + oval underbody muffler!
            var oldEx = body.Find(MarkerName);
            if (oldEx != null) Destroy(oldEx.gameObject);

            Transform exRoot = BuildExhaustAssembly(body, chromeMat ?? mufflerMat, sootMat, mufflerMat, darkTrim ?? glossBlack, glossBlack ?? darkTrim);

            // 6. Anchor dual soft Gaussian exhaust smoke plumes directly at the hollow tip mouths
            var fx = car.GetComponent<WheelEffectsController>();
            if (fx != null)
            {
                fx.RebuildExhaustAnchors(new Vector3(-0.49f, 0.275f, -2.06f), new Vector3(-0.37f, 0.275f, -2.06f));
            }
        }

        public static Transform BuildExhaustAssembly(
            Transform bodyParent,
            Material chromeMat,
            Material sootMat,
            Material steelMat,
            Material diffuserMat,
            Material finMat)
        {
            var root = new GameObject(MarkerName).transform;
            root.SetParent(bodyParent, false);

            // Curved sporty rear bumper diffuser valence with 4 vertical aero fins
            var val = GameObject.CreatePrimitive(PrimitiveType.Cube);
            val.name = "DiffuserValence";
            val.transform.SetParent(root, false);
            val.transform.localPosition = new Vector3(0f, 0.295f, -1.915f);
            val.transform.localScale = new Vector3(1.12f, 0.125f, 0.11f);
            val.GetComponent<Renderer>().sharedMaterial = diffuserMat;
            Object.DestroyImmediate(val.GetComponent<Collider>());

            float[] finXs = { -0.22f, -0.04f, 0.14f, 0.32f };
            for (int i = 0; i < finXs.Length; i++)
            {
                var fin = GameObject.CreatePrimitive(PrimitiveType.Cube);
                fin.name = $"DiffuserFin_{i}";
                fin.transform.SetParent(root, false);
                fin.transform.localPosition = new Vector3(finXs[i], 0.258f, -1.95f);
                fin.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
                fin.transform.localScale = new Vector3(0.022f, 0.088f, 0.095f);
                fin.GetComponent<Renderer>().sharedMaterial = finMat;
                Object.DestroyImmediate(fin.GetComponent<Collider>());
            }

            // Recessed matte-black exhaust pocket bezel framing the twin tips
            var pocket = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pocket.name = "ExhaustCutoutPocket";
            pocket.transform.SetParent(root, false);
            pocket.transform.localPosition = new Vector3(-0.43f, 0.275f, -1.935f);
            pocket.transform.localScale = new Vector3(0.28f, 0.115f, 0.10f);
            pocket.GetComponent<Renderer>().sharedMaterial = sootMat;
            Object.DestroyImmediate(pocket.GetComponent<Collider>());

            // Chrome bumper lip accent strip above diffuser
            var lip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lip.name = "DiffuserChromeTrim";
            lip.transform.SetParent(root, false);
            lip.transform.localPosition = new Vector3(0f, 0.362f, -1.96f);
            lip.transform.localScale = new Vector3(1.06f, 0.018f, 0.032f);
            lip.GetComponent<Renderer>().sharedMaterial = chromeMat;
            Object.DestroyImmediate(lip.GetComponent<Collider>());

            // Underbody oval stainless muffler drum + mid-pipe tucked cleanly underneath
            Mesh mufflerMesh = ProceduralCarMeshFactory.CreateMufflerDrumMesh(0.28f, 0.135f, 0.38f, 24);
            var drum = CreateMeshChild("MufflerDrum", root, new Vector3(-0.43f, 0.275f, -1.66f), mufflerMesh, steelMat);
            drum.transform.localRotation = Quaternion.identity;

            var midPipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            midPipe.name = "UnderbodyMidPipe";
            midPipe.transform.SetParent(root, false);
            midPipe.transform.localPosition = new Vector3(-0.28f, 0.245f, -1.10f);
            midPipe.transform.localRotation = Quaternion.Euler(90f, 11f, 0f);
            midPipe.transform.localScale = new Vector3(0.052f, 0.42f, 0.052f);
            midPipe.GetComponent<Renderer>().sharedMaterial = steelMat;
            Object.DestroyImmediate(midPipe.GetComponent<Collider>());

            // Dual-wall hollow rolled slash-cut chrome tailpipes with pitch-black carbon inner bores!
            Mesh tipMesh = ProceduralCarMeshFactory.CreateExhaustTipMesh(0.044f, 0.035f, 0.24f, 0.028f, 30);
            float[] tipXs = { -0.49f, -0.37f };
            for (int i = 0; i < tipXs.Length; i++)
            {
                var tip = CreateMeshChild($"HollowChromeTip_{i}", root, new Vector3(tipXs[i], 0.275f, -1.93f), tipMesh, chromeMat);
                tip.transform.localRotation = Quaternion.identity;

                // Dark soot-coated inner throat cylinder tucked inside barrel so bore reads deep & hollow
                var bore = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                bore.name = $"ExhaustInnerSoot_{i}";
                bore.transform.SetParent(tip.transform, false);
                bore.transform.localPosition = new Vector3(0f, 0f, -0.025f);
                bore.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                bore.transform.localScale = new Vector3(0.068f, 0.07f, 0.068f);
                bore.GetComponent<Renderer>().sharedMaterial = sootMat;
                Object.DestroyImmediate(bore.GetComponent<Collider>());
            }

            return root;
        }

        /// <summary>
        /// Phase 1 reference-matched automotive material & lighting upgrade (zero mesh/physics changes):
        /// - True URP/Complex Lit clearcoat sky-cobalt blue paint & gloss black roof
        /// - Deep dark glossy reflective exterior glass (hidden in FPP automatically by CameraSwitcher)
        /// - Forces _EMISSION keyword on tail/brake/indicator/reverse/headlight renderers so HDR bloom works
        /// - Sharper machined alloy, chrome exhaust, and deeper rubber contrast
        /// </summary>
        public static void UpgradeCarMaterialsAndLights(VehicleController car)
        {
            if (car == null) return;
            Transform body = car.transform.Find("Body");
            if (body == null) return;

            Shader complexLit = Shader.Find("Universal Render Pipeline/Complex Lit")
                                ?? Shader.Find("Universal Render Pipeline/Lit")
                                ?? Shader.Find("Standard");

            // Glossy clearcoat vivid sky-cobalt blue body paint (reflects cool sky above, warm sun on sides)
            ApplyClearcoat(body, "SculptedBodyShell", complexLit, new Color(0.14f, 0.50f, 0.88f, 1f), 0.72f, 0.90f, 1.0f, 0.97f);
            // Deep gloss black clearcoat floating roof & aero mirrors
            ApplyClearcoat(body, "SculptedRoofCanopy", complexLit, new Color(0.04f, 0.05f, 0.08f, 1f), 0.55f, 0.94f, 1.0f, 0.97f);
            ApplyClearcoat(body, "LeftWingMirror_Housing", complexLit, new Color(0.12f, 0.46f, 0.84f, 1f), 0.70f, 0.90f, 1.0f, 0.96f);
            ApplyClearcoat(body, "RightWingMirror_Housing", complexLit, new Color(0.12f, 0.46f, 0.84f, 1f), 0.70f, 0.90f, 1.0f, 0.96f);

            // Dark glossy sky-reflective exterior glass (FPP already disables WindshieldFront for clear view)
            UpgradeGlass(body, "WindshieldFront", 0.045f, 0.30f);
            UpgradeGlass(body, "WindshieldRear", 0.045f, 0.34f);
            UpgradeGlass(body, "SideGlass_L", 0.032f, 0.36f);
            UpgradeGlass(body, "SideGlass_R", 0.032f, 0.36f);

            // Enrich wheels, chrome & rubber response to sunset grazing light
            Transform wmRoot = car.transform.Find("WheelMeshes");
            if (wmRoot != null)
            {
                string[] wheels = { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" };
                for (int i = 0; i < wheels.Length; i++)
                {
                    Transform w = wmRoot.Find(wheels[i]);
                    if (w == null) continue;
                    TuneSurface(w, "Tire", new Color(0.055f, 0.058f, 0.066f, 1f), 0.0f, 0.34f);
                    TuneSurface(w, "AlloyBarrel", new Color(0.84f, 0.86f, 0.90f, 1f), 0.94f, 0.90f);
                }
            }

            // Guarantee _EMISSION keyword is enabled on all vehicle lamp renderers so URP bloom catches them
            EnableEmissionOnGroup(car.brakeLightRenderers, new Color(0.72f, 0.04f, 0.03f, 1f), new Color(1.0f, 0.09f, 0.05f) * 1.95f);
            EnableEmissionOnGroup(car.leftIndicatorRenderers, new Color(0.95f, 0.50f, 0.05f, 1f), Color.black);
            EnableEmissionOnGroup(car.rightIndicatorRenderers, new Color(0.95f, 0.50f, 0.05f, 1f), Color.black);
            EnableEmissionOnGroup(car.reverseLightRenderers, new Color(0.90f, 0.94f, 0.98f, 1f), Color.black);
            EnableEmissionOnGroup(car.headlightRenderers, new Color(1.0f, 0.96f, 0.86f, 1f), new Color(0.90f, 0.94f, 1f) * 0.85f);
        }

        private static void ApplyClearcoat(Transform parent, string childName, Shader shader, Color baseColor, float metallic, float smoothness, float coatMask, float coatSmooth)
        {
            Transform t = parent.Find(childName);
            if (t == null) return;
            var r = t.GetComponent<Renderer>();
            if (r == null || r.sharedMaterial == null) return;

            var m = new Material(r.sharedMaterial) { name = r.sharedMaterial.name + "_CC" };
            if (shader != null) m.shader = shader;
            m.color = baseColor;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseColor);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_ClearCoatMask")) m.SetFloat("_ClearCoatMask", coatMask);
            if (m.HasProperty("_ClearCoatSmoothness")) m.SetFloat("_ClearCoatSmoothness", coatSmooth);
            if (m.HasProperty("_EnvironmentReflections")) m.SetFloat("_EnvironmentReflections", 1f);
            m.EnableKeyword("_CLEARCOAT");
            r.sharedMaterial = m;
        }

        /// <summary>
        /// Fixes the exact visual bugs spotted in the player's rear screenshot:
        /// 1. Replaces shattered/zig-zag windshields with v3 analytic smooth-normal meshes
        /// 2. Adds black rubber weatherseal frames around windshields for real glass thickness
        /// 3. Replaces protruding SideGlass cubes with flush curved window meshes
        /// 4. Fixes inverted Z-tilt sign on roof pillars so no black "ears" poke past the roof
        /// 5. Seats tail lights, LED light bar, indicators, reverse lights & GJ-01 plate cleanly
        ///    OUTSIDE the rear bumper dome so nothing is swallowed by the blue paint
        /// 6. Adds rear bench seat + headrests + parcel shelf visible through the clear Fresnel glass
        /// </summary>
        public static void UpgradeCarGlassGeometryAndRear(VehicleController car)
        {
            if (car == null) return;
            Transform body = car.transform.Find("Body");
            if (body == null) return;

            // Update main body mesh to reduce rear bumper pinch & keep lamps proud
            ReplaceMesh(body, "SculptedBodyShell", ProceduralCarMeshFactory.CreateHatchbackBodyMesh());

            // 1. Clean analytic-normal single-sided curved windshields (fixes zig-zag reflections!)
            ReplaceMesh(body, "WindshieldFront", ProceduralCarMeshFactory.CreateCurvedWindshieldMesh(true));
            ReplaceMesh(body, "WindshieldRear", ProceduralCarMeshFactory.CreateCurvedWindshieldMesh(false));

            // 2. Replace protruding SideGlass box cubes with flush curved side window meshes
            ReplaceChildWithMesh(body, "SideGlass_L", ProceduralCarMeshFactory.CreateSideWindowMesh(false));
            ReplaceChildWithMesh(body, "SideGlass_R", ProceduralCarMeshFactory.CreateSideWindowMesh(true));

            // 3. Fix inverted pillar Z-rotation signs so every pillar hugs inward to the floating roof!
            SetLocalPose(body, "Pillar_FL", new Vector3(-0.62f, 1.15f,  0.65f), Quaternion.Euler(-40f, 0f, -15f), new Vector3(0.065f, 0.54f, 0.085f));
            SetLocalPose(body, "Pillar_FR", new Vector3( 0.62f, 1.15f,  0.65f), Quaternion.Euler(-40f, 0f,  15f), new Vector3(0.065f, 0.54f, 0.085f));
            SetLocalPose(body, "Pillar_BL", new Vector3(-0.64f, 1.16f, -0.26f), Quaternion.Euler(  0f, 0f, -15f), new Vector3(0.055f, 0.50f, 0.11f));
            SetLocalPose(body, "Pillar_BR", new Vector3( 0.64f, 1.16f, -0.26f), Quaternion.Euler(  0f, 0f,  15f), new Vector3(0.055f, 0.50f, 0.11f));
            SetLocalPose(body, "Pillar_RL", new Vector3(-0.61f, 1.18f, -1.30f), Quaternion.Euler( 24f, 0f, -14f), new Vector3(0.095f, 0.48f, 0.22f));
            SetLocalPose(body, "Pillar_RR", new Vector3( 0.61f, 1.18f, -1.30f), Quaternion.Euler( 24f, 0f,  14f), new Vector3(0.095f, 0.48f, 0.22f));
            SetLocalPose(body, "SpoilerPlate_L", new Vector3(-0.58f, 1.43f, -1.46f), Quaternion.identity, new Vector3(0.024f, 0.07f, 0.18f));
            SetLocalPose(body, "SpoilerPlate_R", new Vector3( 0.58f, 1.43f, -1.46f), Quaternion.identity, new Vector3(0.024f, 0.07f, 0.18f));

            // 4. Black rubber weatherseal frames for real visible windshield thickness
            if (body.Find("WindshieldSeals_v3") == null)
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                var sealMat = new Material(lit) { name = "Mat_GlassRubberSeal" };
                sealMat.color = new Color(0.03f, 0.032f, 0.038f);
                if (sealMat.HasProperty("_BaseColor")) sealMat.SetColor("_BaseColor", sealMat.color);
                if (sealMat.HasProperty("_Smoothness")) sealMat.SetFloat("_Smoothness", 0.25f);

                var seals = new GameObject("WindshieldSeals_v3").transform;
                seals.SetParent(body, false);
                var sf = CreateMeshChild("Seal_Front", seals, Vector3.zero, ProceduralCarMeshFactory.CreateWindshieldSealFrameMesh(true), sealMat);
                var sr = CreateMeshChild("Seal_Rear", seals, Vector3.zero, ProceduralCarMeshFactory.CreateWindshieldSealFrameMesh(false), sealMat);
                sf.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                sr.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // 5. Simple rear interior behind the clear Fresnel glass (parcel shelf + rear bench + headrests)
            Transform interior = body.Find("Interior_RHD");
            if (interior != null && interior.Find("RearBenchSeat") == null)
            {
                Material seatMat = GetMat(interior, "DriverSeat") ?? GetMat(body, "SideSkirt_L");
                Material dashMat = GetMat(interior, "DashboardMain") ?? seatMat;
                AddInteriorBox("RearBenchSeat", interior, new Vector3(0f, 0.72f, -1.04f), new Vector3(1.18f, 0.16f, 0.44f), seatMat);
                AddInteriorBox("RearBenchBack", interior, new Vector3(0f, 1.00f, -1.24f), new Vector3(1.16f, 0.44f, 0.11f), seatMat);
                AddInteriorBox("RearHeadrest_L", interior, new Vector3(-0.36f, 1.24f, -1.26f), new Vector3(0.20f, 0.13f, 0.08f), seatMat);
                AddInteriorBox("RearHeadrest_R", interior, new Vector3( 0.36f, 1.24f, -1.26f), new Vector3(0.20f, 0.13f, 0.08f), seatMat);
                AddInteriorBox("RearParcelShelf", interior, new Vector3(0f, 0.96f, -1.46f), new Vector3(1.16f, 0.05f, 0.34f), dashMat);
            }

            // 6. Push rear lamps, full-width LED bar, badge & GJ-01 plate cleanly OUTSIDE the curved rear bumper!
            SetLocalPose(body, "Brake_L",        new Vector3(-0.52f, 0.80f, -1.94f), Quaternion.Euler(0f, -10f, 0f), new Vector3(0.28f, 0.11f, 0.06f));
            SetLocalPose(body, "Brake_R",        new Vector3( 0.52f, 0.80f, -1.94f), Quaternion.Euler(0f,  10f, 0f), new Vector3(0.28f, 0.11f, 0.06f));
            SetLocalPose(body, "TailLightBar",   new Vector3( 0.00f, 0.80f, -1.96f), Quaternion.identity,           new Vector3(1.02f, 0.036f, 0.045f));
            SetLocalPose(body, "Indicator_RL",   new Vector3(-0.68f, 0.80f, -1.92f), Quaternion.Euler(0f, -22f, 0f), new Vector3(0.14f, 0.095f, 0.06f));
            SetLocalPose(body, "Indicator_RR",   new Vector3( 0.68f, 0.80f, -1.92f), Quaternion.Euler(0f,  22f, 0f), new Vector3(0.14f, 0.095f, 0.06f));
            SetLocalPose(body, "Reverse_L",      new Vector3(-0.50f, 0.715f, -1.945f), Quaternion.Euler(0f, -10f, 0f), new Vector3(0.17f, 0.052f, 0.045f));
            SetLocalPose(body, "Reverse_R",      new Vector3( 0.50f, 0.715f, -1.945f), Quaternion.Euler(0f,  10f, 0f), new Vector3(0.17f, 0.052f, 0.045f));
            SetLocalPose(body, "RearBadge",      new Vector3( 0.00f, 0.71f, -1.985f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.08f, 0.014f, 0.08f));
            SetLocalPose(body, "PlateRear",      new Vector3( 0.00f, 0.56f, -1.995f), Quaternion.identity,           new Vector3(0.52f, 0.12f, 0.022f));
            SetLocalPose(body, "Brake_HighMount",new Vector3( 0.00f, 1.445f, -1.52f), Quaternion.identity,           new Vector3(0.32f, 0.030f, 0.035f));

            // 7. Glossy clear Fresnel headlamp cover lenses over front projector optics
            if (body.Find("HeadlightCover_L") == null)
            {
                Shader ag = Shader.Find("AhmedabadRTO/AutoGlass");
                if (ag != null)
                {
                    var lensMat = new Material(ag) { name = "Mat_LampCoverGlass" };
                    lensMat.SetColor("_TintColor", new Color(0.86f, 0.92f, 1.0f, 1f));
                    lensMat.SetFloat("_BaseAlpha", 0.14f);
                    lensMat.SetFloat("_EdgeAlpha", 0.68f);
                    lensMat.SetFloat("_F0", 0.08f);
                    lensMat.SetFloat("_Smoothness", 0.99f);
                    lensMat.SetFloat("_FritWidth", 0.0f);
                    lensMat.SetFloat("_SpecStrength", 1.35f);

                    var cL = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    cL.name = "HeadlightCover_L"; cL.transform.SetParent(body, false);
                    cL.transform.localPosition = new Vector3(-0.56f, 0.64f, 1.89f);
                    cL.transform.localScale = new Vector3(0.24f, 0.135f, 0.14f);
                    cL.GetComponent<Renderer>().sharedMaterial = lensMat;
                    cL.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    Object.DestroyImmediate(cL.GetComponent<Collider>());

                    var cR = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    cR.name = "HeadlightCover_R"; cR.transform.SetParent(body, false);
                    cR.transform.localPosition = new Vector3(0.56f, 0.64f, 1.89f);
                    cR.transform.localScale = new Vector3(0.24f, 0.135f, 0.14f);
                    cR.GetComponent<Renderer>().sharedMaterial = lensMat;
                    cR.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    Object.DestroyImmediate(cR.GetComponent<Collider>());
                }
            }
        }

        private static void ReplaceChildWithMesh(Transform parent, string childName, Mesh mesh)
        {
            Transform t = parent.Find(childName);
            if (t == null) return;
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one;
            var mf = t.GetComponent<MeshFilter>();
            if (mf != null) mf.sharedMesh = mesh;
            var r = t.GetComponent<Renderer>();
            if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static void SetLocalPose(Transform parent, string childName, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            Transform t = parent.Find(childName);
            if (t == null) return;
            t.localPosition = pos;
            t.localRotation = rot;
            t.localScale = scale;
        }

        private static void AddInteriorBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
        }

        private static void UpgradeGlass(Transform parent, string childName, float fritWidth, float baseAlpha)
        {
            Transform t = parent.Find(childName);
            if (t == null) return;
            var r = t.GetComponent<Renderer>();
            if (r == null) return;

            Shader autoGlass = Shader.Find("AhmedabadRTO/AutoGlass");
            if (autoGlass != null)
            {
                var m = new Material(autoGlass) { name = "Mat_AutoGlass_" + childName };
                m.SetColor("_TintColor", new Color(0.03f, 0.06f, 0.10f, 1f));
                m.SetFloat("_BaseAlpha", baseAlpha);
                m.SetFloat("_EdgeAlpha", 0.92f);
                m.SetFloat("_FresnelPower", 4.0f);
                m.SetFloat("_F0", 0.075f);
                m.SetFloat("_Smoothness", 0.985f);
                m.SetFloat("_ReflectionBoost", 1.25f);
                m.SetColor("_FritColor", new Color(0.02f, 0.022f, 0.028f, 1f));
                m.SetFloat("_FritWidth", fritWidth);
                m.SetFloat("_SpecStrength", 1.15f);
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return;
            }

            if (r.sharedMaterial == null) return;
            var fb = new Material(r.sharedMaterial) { name = r.sharedMaterial.name + "_HD" };
            Color glassCol = new Color(0.03f, 0.05f, 0.09f, 0.72f);
            fb.color = glassCol;
            if (fb.HasProperty("_BaseColor")) fb.SetColor("_BaseColor", glassCol);
            if (fb.HasProperty("_Smoothness")) fb.SetFloat("_Smoothness", 0.97f);
            if (fb.HasProperty("_Metallic")) fb.SetFloat("_Metallic", 0.30f);
            if (fb.HasProperty("_EnvironmentReflections")) fb.SetFloat("_EnvironmentReflections", 1f);
            r.sharedMaterial = fb;
        }

        private static void TuneSurface(Transform parent, string childName, Color baseColor, float metallic, float smoothness)
        {
            Transform t = parent.Find(childName);
            if (t == null) return;
            var r = t.GetComponent<Renderer>();
            if (r == null || r.sharedMaterial == null) return;

            var m = new Material(r.sharedMaterial) { name = r.sharedMaterial.name + "_HD" };
            m.color = baseColor;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseColor);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            r.sharedMaterial = m;
        }

        private static void EnableEmissionOnGroup(Renderer[] renderers, Color baseCol, Color initialEmission)
        {
            if (renderers == null) return;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || r.sharedMaterial == null) continue;
                var m = new Material(r.sharedMaterial) { name = r.sharedMaterial.name + "_Em" };
                m.color = baseCol;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.90f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", initialEmission);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                r.sharedMaterial = m;
            }
        }

        private static GameObject CreateMeshChild(string name, Transform parent, Vector3 localPos, Mesh mesh, Material mat)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static void ReplaceMesh(Transform parent, string childName, Mesh newMesh)
        {
            Transform t = parent.Find(childName);
            if (t == null) return;
            var mf = t.GetComponent<MeshFilter>();
            if (mf != null) mf.sharedMesh = newMesh;
        }

        private static Material GetMat(Transform parent, string childName)
        {
            Transform t = parent.Find(childName);
            if (t == null) return null;
            var r = t.GetComponent<Renderer>();
            return r != null ? r.sharedMaterial : null;
        }

        private static void SoftenOrHide(Transform parent, string childName, bool active)
        {
            Transform t = parent.Find(childName);
            if (t != null) t.gameObject.SetActive(active);
        }

        private static void AdjustBox(Transform parent, string childName, Vector3 pos, Vector3 scale)
        {
            Transform t = parent.Find(childName);
            if (t == null) return;
            t.localPosition = pos;
            t.localScale = scale;
        }
    }
}
