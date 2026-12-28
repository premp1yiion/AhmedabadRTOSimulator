using UnityEngine;

namespace AhmedabadRTO
{
    /// <summary>
    /// Displays an animated pulsing 3D objective ring and floating marker above the active
    /// Ahmedabad RTO test stage target so players always have crisp spatial guidance.
    /// </summary>
    public class TrackGuideVisuals : MonoBehaviour
    {
        public TestManager testManager;
        public Transform ringVisual;
        public Transform floatingMarker;

        [Header("Stage Objective Positions (Indexed by TestStageId)")]
        public Vector3[] stageTargets =
        {
            new Vector3(-32.3f, 1.56f, -30.0f), // InitialCurve (unused) -> Slope fallback
            new Vector3( 2.8f,  0.12f,  14.0f), // Figure8 crossing
            new Vector3(-32.3f, 1.56f, -30.0f), // GradientSlope stop box (Stage 1!)
            new Vector3( 44.2f, 0.12f,   2.0f), // ParallelParking bay (Stage 2!)
            new Vector3(-39.0f, 0.12f,  -2.0f), // ReverseS midpoint (Stage 4!)
            new Vector3(-58.0f, 0.12f,  22.0f)  // FinalExit stop box (Stage 5!)
        };

        private void Update()
        {
            if (testManager == null) return;
            bool visible = testManager.CurrentMode != GameMode.MainMenu && testManager.Outcome == TestOutcome.InProgress;

            if (ringVisual != null) ringVisual.gameObject.SetActive(visible);
            if (floatingMarker != null) floatingMarker.gameObject.SetActive(visible);
            if (!visible) return;

            int idx = Mathf.Clamp((int)testManager.CurrentStageId, 0, stageTargets.Length - 1);
            Vector3 target = stageTargets[idx];
            float t = Time.time;

            if (ringVisual != null)
            {
                ringVisual.position = target;
                float pulse = 1f + Mathf.Sin(t * 3.4f) * 0.14f;
                ringVisual.localScale = new Vector3(pulse * 2.8f, 0.06f, pulse * 2.8f);
            }

            if (floatingMarker != null)
            {
                floatingMarker.position = target + Vector3.up * (3.2f + Mathf.Sin(t * 2.8f) * 0.35f);
                floatingMarker.rotation = Quaternion.Euler(0f, t * 90f, 45f);
            }
        }
    }
}
