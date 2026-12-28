using System.IO;
using UnityEditor;
using UnityEngine;

namespace AhmedabadRTO.Editor
{
    /// <summary>
    /// 1-click helper to capture the exact starting chase camera view directly to Assets/Art/
    /// so before/after visual comparisons are super fast and repeatable.
    /// </summary>
    public static class StartingViewScreenshotTool
    {
        [MenuItem("RTO Simulator/Capture Starting Chase Screenshot -> Assets/Art/")]
        public static void CaptureStartingView()
        {
            string dir = "Assets/Art";
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

            string stamp = EditorApplication.isPlaying ? "play_view" : "edit_view";
            string path = $"{dir}/starting_chase_{stamp}.png";
            ScreenCapture.CaptureScreenshot(path, 1);
            AssetDatabase.Refresh();
            Debug.Log("[StartingViewScreenshotTool] Saved screenshot to " + path);
            EditorUtility.DisplayDialog("Screenshot Saved",
                $"Captured starting view to:\n{path}\n\nNote: In Edit mode, Unity refreshes Game View on next frame; in Play Mode it captures live rendered output directly.", "OK");
        }
    }
}
