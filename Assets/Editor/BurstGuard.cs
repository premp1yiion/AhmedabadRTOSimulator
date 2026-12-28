using Unity.Burst;
using UnityEditor;
using UnityEngine;

namespace AhmedabadRTO.Editor
{
    /// <summary>
    /// Automatically disables Burst JIT compilation in the Unity Editor once on Windows
    /// to avoid "blocked by a Windows code integrity policy (Smart App Control / WDAC)"
    /// errors on machines with Smart App Control enabled. None of the Ahmedabad RTO scripts
    /// require Burst compilation. You can re-enable it anytime via Jobs -> Burst -> Enable Compilation.
    /// </summary>
    [InitializeOnLoad]
    public static class BurstGuard
    {
        private const string AppliedKey = "AhmedabadRTO_BurstDisabledForSAC_v1";

        static BurstGuard()
        {
#if UNITY_EDITOR_WIN
            if (EditorPrefs.GetBool(AppliedKey, false))
                return;

            EditorPrefs.SetBool(AppliedKey, true);
            EditorPrefs.SetBool("BurstCompilation", false);
            BurstCompiler.Options.EnableBurstCompilation = false;
            Debug.Log("[Ahmedabad RTO] Disabled Burst JIT compilation in Editor to prevent Windows Smart App Control DLL block errors. Restart Unity once to clear any remaining cached DLL warnings.");
#endif
        }
    }
}
