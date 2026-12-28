using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace AhmedabadRTO.Editor
{
    /// <summary>
    /// One-click importer that converts ANY downloaded Creta 3D model (.fbx/.obj/.dae/.glb)
    /// placed inside Assets/Models/Creta/ into a fully rigged, driving-ready prefab at
    /// Assets/Prefabs/Cars/RTO_Car_Creta_Black.prefab — leaving the existing hatchback untouched!
    /// Never builds primitive-shape geometry for the body or interior.
    /// </summary>
    public static class CretaModelImporter
    {
        private const string CretaFolder = "Assets/Models/Creta";
        private const string PrefabDir = "Assets/Prefabs/Cars";
        private const string MatDir = PrefabDir + "/CretaMaterials";
        private const string PrefabPath = PrefabDir + "/RTO_Car_Creta_Black.prefab";

        private const float TargetLength = 4.30f;
        private const float TargetWidth = 1.79f;
        private const float TargetHeight = 1.635f;

        [MenuItem("RTO Simulator/Import Creta Model From Assets/Models/Creta/")]
        public static void ImportCretaModel() => BuildCretaPrefab(false);

        [MenuItem("RTO Simulator/Import Creta Model (Flip 180 deg Forward)")]
        public static void ImportCretaModelFlipped() => BuildCretaPrefab(true);

        private static void BuildCretaPrefab(bool flip180)
        {
            if (!Directory.Exists(CretaFolder))
            {
                Directory.CreateDirectory(CretaFolder);
                AssetDatabase.Refresh();
                EditorUtility.DisplayDialog("Creta Folder Empty",
                    "Assets/Models/Creta/ was empty (just created).\nDrop your unzipped .fbx/.obj/.glb Creta model and textures there, then run this menu item again.", "OK");
                return;
            }

            string modelPath = FindFirstModelAsset(CretaFolder);
            if (string.IsNullOrEmpty(modelPath))
            {
                EditorUtility.DisplayDialog("No Creta 3D Model Found",
                    "No .fbx, .obj, .dae, or .glb file was found in Assets/Models/Creta/.\nUnzip your downloaded model there and run this menu item again.", "OK");
                return;
            }

            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (modelAsset == null)
            {
                EditorUtility.DisplayDialog("Import Failed",
                    $"Unity could not load '{modelPath}' as a GameObject.\n(If it is a .glb file, install Unity glTFast or convert to .fbx in Blender.)", "OK");
                return;
            }

            // Build clean vehicle root matching shared VehicleController contract
            var root = new GameObject("RTO_Car_Creta_Black");
            root.tag = "TestVehicle";

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 1315f;
            rb.linearDamping = 0.08f;
            rb.angularDamping = 1.8f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var input = root.AddComponent<VehicleInputManager>();
            var vc = root.AddComponent<VehicleController>();
            vc.inputManager = input;
            vc.vehicleDisplayName = "Black Creta SX(O) Turbo";
            vc.useProceduralUpgrades = false;
            vc.vehicleMassKg = 1315f;
            vc.centerOfMassOffset = new Vector3(0f, -0.22f, 0.08f);
            vc.maxMotorTorqueNm = 168f;
            vc.drivetrainEfficiency = 0.58f;
            vc.maxWheelTorquePerWheel = 820f;
            vc.antiRollStiffness = 12800f;
            vc.maxBrakeTorqueNm = 2850f;
            vc.handbrakeTorqueNm = 3900f;
            vc.parkingHalfLength = TargetLength * 0.5f;
            vc.parkingHalfWidth = TargetWidth * 0.5f;
            vc.customChaseDistance = 6.8f;
            vc.customChaseLookAtHeight = 1.65f;

            root.AddComponent<VehicleAudioController>();
            root.AddComponent<WheelEffectsController>();

            // Instantiate imported 3D model under Body/ModelRoot
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);

            var modelInst = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            modelInst.name = "Creta_ImportedModel";
            modelInst.transform.SetParent(body, false);
            if (flip180) modelInst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            // Auto-scale to 4.30 m length, center X/Z, sit ground at Y = 0
            Bounds b = ComputeBounds(modelInst);
            if (b.size.sqrMagnitude > 0.001f)
            {
                float longest = Mathf.Max(b.size.x, b.size.z);
                bool facesX = b.size.x > b.size.z;
                if (facesX)
                    modelInst.transform.localRotation *= Quaternion.Euler(0f, 90f, 0f);

                b = ComputeBounds(modelInst);
                float scale = TargetLength / Mathf.Max(0.01f, b.size.z);
                modelInst.transform.localScale *= scale;
                b = ComputeBounds(modelInst);
                modelInst.transform.position += new Vector3(-b.center.x, -b.min.y, -b.center.z);
            }

            // Chassis collider matching Creta dimensions
            var colGo = new GameObject("ChassisCollider");
            colGo.tag = "TestVehicle";
            colGo.transform.SetParent(body, false);
            colGo.transform.localPosition = new Vector3(0f, TargetHeight * 0.44f, 0f);
            var box = colGo.AddComponent<BoxCollider>();
            box.size = new Vector3(TargetWidth, TargetHeight * 0.46f, TargetLength - 0.06f);

            // Upgrade materials (preserve textures & normal maps!)
            Material outerGlass, innerGlass;
            UpgradeImportedMaterials(modelInst, out outerGlass, out innerGlass);

            // Auto-detect 4 wheels & steering wheel by name + quadrant position
            Transform wFL, wFR, wRL, wRR, steering;
            var brakeRends = new List<Renderer>();
            var headRends = new List<Renderer>();
            FindCarParts(modelInst.transform, out wFL, out wFR, out wRL, out wRR, out steering, brakeRends, headRends);

            vc.steeringWheelTransform = steering;
            vc.brakeLightRenderers = brakeRends.ToArray();
            vc.headlightRenderers = headRends.ToArray();

            // Fit WheelColliders directly to detected wheel positions (fallback to exact Creta 2.61m WB)
            var wcRoot = new GameObject("WheelColliders").transform;
            wcRoot.SetParent(root.transform, false);
            vc.wheelFL = FitWheelCollider("WC_FL", wcRoot, wFL, new Vector3(-0.785f, 0.345f,  1.305f), out float rFL);
            vc.wheelFR = FitWheelCollider("WC_FR", wcRoot, wFR, new Vector3( 0.785f, 0.345f,  1.305f), out float _);
            vc.wheelRL = FitWheelCollider("WC_RL", wcRoot, wRL, new Vector3(-0.785f, 0.345f, -1.305f), out float _);
            vc.wheelRR = FitWheelCollider("WC_RR", wcRoot, wRR, new Vector3( 0.785f, 0.345f, -1.305f), out float _);
            vc.meshFL = wFL; vc.meshFR = wFR; vc.meshRL = wRL; vc.meshRR = wRR;
            vc.wheelRadiusMeters = rFL > 0.1f ? rFL : 0.345f;

            // Default RHD SUV driver anchor + 3 mirror cameras
            var fpp = new GameObject("FPP_DriverAnchor").transform;
            fpp.SetParent(root.transform, false);
            fpp.localPosition = new Vector3(0.40f, 1.38f, -0.05f);
            fpp.localRotation = Quaternion.Euler(4.5f, 0f, 0f);

            var meta = root.AddComponent<CarRigMetadata>();
            meta.fppAnchor = fpp;
            meta.outerWindshieldMat = outerGlass;
            meta.innerWindshieldMat = innerGlass;
            meta.mirrorCameras = new Camera[0]; // Assign or auto-wire inside prefab once mirror surfaces are inspected

            // Save prefab cleanly
            if (!Directory.Exists(PrefabDir)) Directory.CreateDirectory(PrefabDir);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string wheelReport = $"FL:{NameOf(wFL)} FR:{NameOf(wFR)} RL:{NameOf(wRL)} RR:{NameOf(wRR)} Steer:{NameOf(steering)}";
            Debug.Log($"[CretaModelImporter] Saved {PrefabPath} from {modelPath}. Scale={b.size.x:F2}x{b.size.y:F2}x{b.size.z:F2}m. Parts: {wheelReport}");
            EditorUtility.DisplayDialog("Creta Prefab Created!",
                $"Saved: {PrefabPath}\nSize: {b.size.z:F2}m L × {b.size.x:F2}m W × {b.size.y:F2}m H\nDetected:\n{wheelReport}\n\nNote: If the car faces backwards, run 'Import Creta Model (Flip 180 deg Forward)'.", "OK");
        }

        private static string FindFirstModelAsset(string folder)
        {
            string[] exts = { ".fbx", ".glb", ".gltf", ".obj", ".dae" };
            string[] files = Directory.GetFiles(folder, "*.*", SearchOption.AllDirectories);
            for (int e = 0; e < exts.Length; e++)
            {
                for (int i = 0; i < files.Length; i++)
                {
                    if (Path.GetExtension(files[i]).ToLowerInvariant() == exts[e])
                        return files[i].Replace('\\', '/');
                }
            }
            return null;
        }

        private static void UpgradeImportedMaterials(GameObject root, out Material outerGlass, out Material innerGlass)
        {
            Shader complexLit = Shader.Find("Universal Render Pipeline/Complex Lit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader ag = Shader.Find("AhmedabadRTO/AutoGlass");

            if (!Directory.Exists(MatDir)) Directory.CreateDirectory(MatDir);

            outerGlass = ag != null ? new Material(ag) { name = "Creta_Imp_OuterGlass" } : new Material(lit);
            if (ag != null)
            {
                outerGlass.SetFloat("_Cull", 2f);
                outerGlass.SetColor("_TintColor", new Color(0.03f, 0.05f, 0.09f, 1f));
                outerGlass.SetFloat("_BaseAlpha", 0.34f); outerGlass.SetFloat("_EdgeAlpha", 0.92f);
                outerGlass.SetFloat("_ReflectionBoost", 1.25f); outerGlass.SetFloat("_Smoothness", 0.985f);
            }
            outerGlass = SaveMatAsset(outerGlass, "Creta_Imp_OuterGlass");

            innerGlass = ag != null ? new Material(ag) { name = "Creta_Imp_InnerGlass" } : new Material(lit);
            if (ag != null)
            {
                innerGlass.SetFloat("_Cull", 1f);
                innerGlass.SetColor("_TintColor", new Color(0.05f, 0.08f, 0.12f, 1f));
                innerGlass.SetFloat("_BaseAlpha", 0.035f); innerGlass.SetFloat("_EdgeAlpha", 0.14f);
                innerGlass.SetFloat("_ReflectionBoost", 0.14f); innerGlass.SetFloat("_SpecStrength", 0.12f);
            }
            innerGlass = SaveMatAsset(innerGlass, "Creta_Imp_InnerGlass");

            var matCache = new Dictionary<Material, Material>();
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var mats = renderers[i].sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] == null) continue;
                    if (matCache.TryGetValue(mats[m], out Material cached)) { mats[m] = cached; continue; }
                    string n = (mats[m].name + " " + renderers[i].name).ToLowerInvariant();
                    var clone = new Material(mats[m]); // preserves original _BaseMap & _BumpMap!

                    if (n.Contains("glass") || n.Contains("windshield") || n.Contains("window") || n.Contains("sunroof"))
                    {
                        mats[m] = outerGlass;
                        renderers[i].shadowCastingMode = ShadowCastingMode.Off;
                        continue;
                    }
                    if (n.Contains("body") || n.Contains("paint") || n.Contains("hood") || n.Contains("door") || n.Contains("fender") || n.Contains("roof"))
                    {
                        clone.shader = complexLit;
                        clone.SetColor("_BaseColor", new Color(0.032f, 0.034f, 0.042f, 1f)); // Phantom Black
                        clone.SetFloat("_Metallic", 0.78f); clone.SetFloat("_Smoothness", 0.94f);
                        if (clone.HasProperty("_ClearCoatMask")) clone.SetFloat("_ClearCoatMask", 1f);
                        if (clone.HasProperty("_ClearCoatSmoothness")) clone.SetFloat("_ClearCoatSmoothness", 0.98f);
                        clone.EnableKeyword("_CLEARCOAT");
                    }
                    else if (n.Contains("interior") || n.Contains("dash") || n.Contains("seat") || n.Contains("carpet") || n.Contains("console") || n.Contains("leather"))
                    {
                        clone.shader = lit;
                        clone.SetFloat("_Smoothness", 0.14f);
                        clone.SetFloat("_Metallic", 0f);
                        if (clone.HasProperty("_EnvironmentReflections")) clone.SetFloat("_EnvironmentReflections", 0f);
                        clone.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                    }
                    else if (n.Contains("chrome") || n.Contains("mirror") || n.Contains("silver"))
                    {
                        clone.shader = lit; clone.SetFloat("_Metallic", 0.96f); clone.SetFloat("_Smoothness", 0.95f);
                    }
                    else if (n.Contains("tire") || n.Contains("tyre") || n.Contains("rubber"))
                    {
                        clone.shader = lit; clone.SetFloat("_Metallic", 0f); clone.SetFloat("_Smoothness", 0.24f);
                    }
                    else if (n.Contains("tail") || n.Contains("brake"))
                    {
                        clone.shader = lit; clone.EnableKeyword("_EMISSION");
                        clone.SetColor("_EmissionColor", new Color(1f, 0.08f, 0.04f) * 2.1f);
                    }
                    else if (n.Contains("head") || n.Contains("drl") || n.Contains("lamp"))
                    {
                        clone.shader = lit; clone.EnableKeyword("_EMISSION");
                        clone.SetColor("_EmissionColor", new Color(1f, 0.96f, 0.86f) * 1.4f);
                    }
                    Material saved = SaveMatAsset(clone, $"Creta_Mat_{i}_{m}_{mats[m].name}");
                    matCache[mats[m]] = saved;
                    mats[m] = saved;
                }
                renderers[i].sharedMaterials = mats;
            }
        }

        private static Material SaveMatAsset(Material mat, string rawName)
        {
            string safe = rawName;
            foreach (char ch in Path.GetInvalidFileNameChars()) safe = safe.Replace(ch, '_');
            safe = safe.Replace(' ', '_');
            string path = $"{MatDir}/{safe}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mat, existing);
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(mat);
                return existing;
            }
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static void FindCarParts(Transform root, out Transform wFL, out Transform wFR, out Transform wRL, out Transform wRR, out Transform steering,
            List<Renderer> brakes, List<Renderer> heads)
        {
            wFL = wFR = wRL = wRR = steering = null;
            var all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                string n = t.name.ToLowerInvariant();
                if (steering == null && (n.Contains("steering") || n.Contains("steer_wheel") || n == "sw"))
                    steering = t;

                var r = t.GetComponent<Renderer>();
                if (r != null)
                {
                    if (n.Contains("tail") || n.Contains("brake_light")) brakes.Add(r);
                    if (n.Contains("headlight") || n.Contains("head_lamp") || n.Contains("drl")) heads.Add(r);
                }

                if (n.Contains("wheel") && !n.Contains("steering") || n.Contains("tyre") || n.Contains("tire"))
                {
                    if (r == null && t.childCount == 0) continue;
                    Vector3 lp = root.InverseTransformPoint(t.position);
                    if (Mathf.Abs(lp.x) < 0.25f) continue;
                    bool isFront = lp.z > 0f;
                    bool isLeft = lp.x < 0f;
                    if (isFront && isLeft && wFL == null) wFL = t;
                    else if (isFront && !isLeft && wFR == null) wFR = t;
                    else if (!isFront && isLeft && wRL == null) wRL = t;
                    else if (!isFront && !isLeft && wRR == null) wRR = t;
                }
            }
        }

        private static WheelCollider FitWheelCollider(string name, Transform parent, Transform mesh, Vector3 fallbackPos, out float radius)
        {
            Vector3 pos = fallbackPos;
            radius = 0.345f;
            if (mesh != null)
            {
                Bounds b = ComputeBounds(mesh.gameObject);
                if (b.size.y > 0.2f)
                {
                    radius = b.extents.y;
                    pos = new Vector3(b.center.x, radius + 0.08f, b.center.z);
                }
            }
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var wc = go.AddComponent<WheelCollider>();
            wc.mass = 22f; wc.radius = radius; wc.suspensionDistance = 0.20f;
            var sp = wc.suspensionSpring; sp.spring = 34000f; sp.damper = 4200f; sp.targetPosition = 0.45f;
            wc.suspensionSpring = sp;
            return wc;
        }

        private static Bounds ComputeBounds(GameObject go)
        {
            var rends = go.GetComponentsInChildren<Renderer>(true);
            if (rends.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            return b;
        }

        private static string NameOf(Transform t) => t != null ? t.name : "(not found)";
    }
}
