using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace AhmedabadRTO.Editor
{
    /// <summary>
    /// One-click & safe one-time Editor setup that upgrades the project to a modern PC URP pipeline:
    /// - Linear Color Space (dramatic PBR clearcoat, shadow contrast, and ACES bloom fix)
    /// - Forward+ cluster lighting + Reflection Probe Blending & Box Projection
    /// - Real Screen Space Ambient Occlusion (SSAO) & URP Decal Projector Renderer Features
    /// - Depth & Opaque textures for reflections and decals
    /// - Repairs any stale NaN vertices in baked ArchFlareL/R mesh assets
    /// Zero changes to physics, test rules, scoring, or scene layouts.
    /// </summary>
    [InitializeOnLoad]
    public static class GraphicsPolishSetup
    {
        private const string DonePrefKey = "AhmedabadRTO_GraphicsPolishSetup_v2";
        private const string PipelinePath = "Assets/Config/RTO_URPPipeline.asset";
        private const string RendererPath = "Assets/Config/RTO_URPRenderer.asset";

        static GraphicsPolishSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (EditorPrefs.GetBool(DonePrefKey, false)) return;
                ApplySetup(false);
            };
        }

        [MenuItem("RTO Simulator/Apply Next-Gen URP Graphics Setup (Linear + Forward+ + SSAO)")]
        public static void ApplyFromMenu()
        {
            ApplySetup(true);
        }

        private static void ApplySetup(bool interactive)
        {
            bool changed = false;

            // 1. Switch Gamma -> Linear color space (biggest single PBR/reflection/ACES jump)
            if (PlayerSettings.colorSpace != ColorSpace.Linear)
            {
                PlayerSettings.colorSpace = ColorSpace.Linear;
                changed = true;
            }

            // 2. Configure URP Pipeline asset (Forward+ probes, depth/opaque, soft shadows)
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline != null)
            {
                var so = new SerializedObject(pipeline);
                SetBool(so, "m_SupportsHDR", true);
                SetBool(so, "m_RequireDepthTexture", true);
                SetBool(so, "m_RequireOpaqueTexture", true);
                SetBool(so, "m_ReflectionProbeBlending", true);
                SetBool(so, "m_ReflectionProbeBoxProjection", true);
                SetBool(so, "m_SoftShadowsSupported", true);
                SetInt(so, "m_ShadowCascadeCount", 3);
                SetFloat(so, "m_ShadowDistance", 160f);
                SetInt(so, "m_MainLightShadowmapResolution", 4096);
                SetInt(so, "m_ColorGradingMode", 1); // HDR
                SetInt(so, "m_AdditionalLightsRenderingMode", 1); // PerPixel
                SetInt(so, "m_AdditionalLightsPerObjectLimit", 8);
                if (so.ApplyModifiedProperties())
                {
                    EditorUtility.SetDirty(pipeline);
                    changed = true;
                }
            }

            // 3. Configure URP Renderer asset (Forward+, SSAO, Decals)
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (rendererData != null)
            {
                var rso = new SerializedObject(rendererData);
                SetInt(rso, "m_RenderingMode", (int)RenderingMode.ForwardPlus);
                SetInt(rso, "m_CopyDepthMode", 1); // AfterOpaques
                rso.ApplyModifiedProperties();

                bool hasSsao = false;
                bool hasDecal = false;
                if (rendererData.rendererFeatures != null)
                {
                    for (int i = 0; i < rendererData.rendererFeatures.Count; i++)
                    {
                        var f = rendererData.rendererFeatures[i];
                        if (f == null) continue;
                        if (f is ScreenSpaceAmbientOcclusion) hasSsao = true;
                        if (f is DecalRendererFeature) hasDecal = true;
                    }
                }

                if (!hasSsao)
                {
                    var ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                    ssao.name = "SSAO_Showcase";
                    var sso = new SerializedObject(ssao);
                    var settingsProp = sso.FindProperty("m_Settings");
                    if (settingsProp != null)
                    {
                        SetNestedFloat(settingsProp, "Intensity", 1.55f);
                        SetNestedFloat(settingsProp, "DirectLightingStrength", 0.25f);
                        SetNestedFloat(settingsProp, "Radius", 0.42f);
                        SetNestedBool(settingsProp, "Downsample", true); // fast on mid-range PC
                        SetNestedBool(settingsProp, "AfterOpaque", false);
                    }
                    sso.ApplyModifiedPropertiesWithoutUndo();
                    AssetDatabase.AddObjectToAsset(ssao, rendererData);
                    AddFeatureToList(rso, ssao);
                    changed = true;
                }

                if (!hasDecal)
                {
                    var decal = ScriptableObject.CreateInstance<DecalRendererFeature>();
                    decal.name = "Decals_Showcase";
                    var dso = new SerializedObject(decal);
                    var dsProp = dso.FindProperty("m_Settings");
                    if (dsProp != null)
                    {
                        var techProp = dsProp.FindPropertyRelative("technique");
                        if (techProp != null) techProp.enumValueIndex = 2; // ScreenSpace (Forward+ & transparent-safe)
                    }
                    dso.ApplyModifiedPropertiesWithoutUndo();
                    AssetDatabase.AddObjectToAsset(decal, rendererData);
                    AddFeatureToList(rso, decal);
                    changed = true;
                }

                rendererData.SetDirty();
                EditorUtility.SetDirty(rendererData);
            }

            // 4. Clean any stale NaN bounds in baked ArchFlare meshes
            SanitizeMesh("Assets/Models/ArchFlareL.asset");
            SanitizeMesh("Assets/Models/ArchFlareR.asset");

            if (changed)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            EditorPrefs.SetBool(DonePrefKey, true);
            Debug.Log("[Ahmedabad RTO] Next-Gen URP Graphics Setup applied (Linear Color Space, Forward+, SSAO, Decals, Reflection Probe Blending).");

            if (interactive)
            {
                EditorUtility.DisplayDialog(
                    "Next-Gen URP Graphics Setup",
                    "Applied:\n• Linear Color Space\n• Forward+ Lighting\n• Screen Space Ambient Occlusion (SSAO)\n• URP Decal Projector Feature\n• Reflection Probe Blending & Box Projection\n• Baked ArchFlare NaN check\n\nPress Play on Rules Map to view the 100 m Ahmedabad Showcase Stretch!",
                    "OK");
            }
        }

        private static void AddFeatureToList(SerializedObject rso, ScriptableRendererFeature feature)
        {
            var featuresProp = rso.FindProperty("m_RendererFeatures");
            var mapProp = rso.FindProperty("m_RendererFeatureMap");
            if (featuresProp == null) return;

            int idx = featuresProp.arraySize;
            featuresProp.InsertArrayElementAtIndex(idx);
            featuresProp.GetArrayElementAtIndex(idx).objectReferenceValue = feature;

            if (mapProp != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId))
            {
                int mIdx = mapProp.arraySize;
                mapProp.InsertArrayElementAtIndex(mIdx);
                mapProp.GetArrayElementAtIndex(mIdx).longValue = localId;
            }
            rso.ApplyModifiedProperties();
        }

        private static void SanitizeMesh(string path)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null) return;
            var verts = mesh.vertices;
            bool fixedAny = false;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 v = verts[i];
                if (float.IsNaN(v.x) || float.IsInfinity(v.x) ||
                    float.IsNaN(v.y) || float.IsInfinity(v.y) ||
                    float.IsNaN(v.z) || float.IsInfinity(v.z))
                {
                    verts[i] = new Vector3(
                        float.IsFinite(v.x) ? v.x : 0f,
                        float.IsFinite(v.y) ? v.y : 0f,
                        float.IsFinite(v.z) ? v.z : 0f);
                    fixedAny = true;
                }
            }
            if (fixedAny)
            {
                mesh.vertices = verts;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);
                Debug.Log("[Ahmedabad RTO] Repaired NaN vertices in " + path);
            }
        }

        private static void SetBool(SerializedObject so, string name, bool value)
        {
            var p = so.FindProperty(name);
            if (p != null && p.boolValue != value) p.boolValue = value;
        }

        private static void SetInt(SerializedObject so, string name, int value)
        {
            var p = so.FindProperty(name);
            if (p != null && p.intValue != value) p.intValue = value;
        }

        private static void SetFloat(SerializedObject so, string name, float value)
        {
            var p = so.FindProperty(name);
            if (p != null && !Mathf.Approximately(p.floatValue, value)) p.floatValue = value;
        }

        private static void SetNestedFloat(SerializedProperty parent, string relName, float value)
        {
            var p = parent.FindPropertyRelative(relName);
            if (p != null) p.floatValue = value;
        }

        private static void SetNestedBool(SerializedProperty parent, string relName, bool value)
        {
            var p = parent.FindPropertyRelative(relName);
            if (p != null) p.boolValue = value;
        }
    }
}
