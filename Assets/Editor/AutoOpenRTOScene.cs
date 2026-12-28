using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AhmedabadRTO.Editor
{
    /// <summary>
    /// Ensures Unity never opens to a blank Untitled scene with no map/car.
    /// Automatically builds the upgraded sculpted-car scene once if Assets/Models/HatchbackBody.asset
    /// is missing, and opens Assets/Scenes/AhmedabadRTO_TestTrack.unity whenever the active scene is empty.
    /// </summary>
    [InitializeOnLoad]
    public static class AutoOpenRTOScene
    {
        private const string ScenePath = "Assets/Scenes/AhmedabadRTO_TestTrack.unity";
        private const string BodyMeshPath = "Assets/Models/HatchbackBody.asset";
        private const string SideGlassPath = "Assets/Models/DrDrivingGraphics_v8";
        private const string SessionKey = "AhmedabadRTO_AutoInitDone_v8";

        static AutoOpenRTOScene()
        {
            EditorApplication.delayCall += EnsureSceneReady;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.delayCall += EnsureSceneReady;
            }
        }

        private static void EnsureSceneReady()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                return;

            bool hasNewCarMesh = AssetDatabase.LoadAssetAtPath<Mesh>(BodyMeshPath) != null;
            bool hasNewLayout = EditorPrefs.GetBool(SideGlassPath, false)
                && System.IO.File.Exists("Assets/Materials/Tex_TrackLane.png")
                && System.IO.File.Exists("Assets/Materials/Sky_DrDriving.mat");
            Scene active = SceneManager.GetActiveScene();
            bool sceneIsBlank = string.IsNullOrEmpty(active.path) || active.rootCount <= 2;

            if (!hasNewCarMesh || !hasNewLayout)
            {
                if (SessionState.GetBool(SessionKey, false))
                    return;
                SessionState.SetBool(SessionKey, true);
                Debug.Log("[Ahmedabad RTO] Rebuilding complete scene with crisp Dr. Driving daylight graphics, track textures & iron borders (v8)...");
                AhmedabadRTOProjectBuilder.BuildCompleteSceneSilent();
                EditorPrefs.SetBool(SideGlassPath, true);
                return;
            }

            if (sceneIsBlank && System.IO.File.Exists(ScenePath))
            {
                Debug.Log("[Ahmedabad RTO] Opening AhmedabadRTO_TestTrack.unity...");
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
        }
    }
}
