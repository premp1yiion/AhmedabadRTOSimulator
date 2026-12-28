using UnityEngine;
using UnityEngine.UI;

namespace AhmedabadRTO
{
    public class ParkingSensorUI : MonoBehaviour
    {
        public ParkingEvaluator parkingEvaluator;
        public SlopeEvaluator slopeEvaluator;
        public GameObject container;
        public Image[] distanceBars;
        public Text distanceLabel;
        public Text statusLabel;

        private void Update()
        {
            if (container == null) return;

            bool showParking = parkingEvaluator != null && parkingEvaluator.IsProximityActive();
            bool showSlope = slopeEvaluator != null && slopeEvaluator.IsOnSlope;

            container.SetActive(showParking || showSlope);
            if (!showParking && !showSlope) return;

            if (showSlope && !showParking)
            {
                float rbCm = slopeEvaluator.CurrentRollbackMeters * 100f;
                float maxCm = slopeEvaluator.maxRollbackMeters * 100f;
                if (distanceLabel != null)
                    distanceLabel.text = $"ROLLBACK: {rbCm:F0} / {maxCm:F0} cm";
                if (statusLabel != null)
                {
                    if (!slopeEvaluator.StoppedInBox)
                        statusLabel.text = "STOP INSIDE YELLOW BOX";
                    else if (!slopeEvaluator.HoldCompleted)
                        statusLabel.text = $"HOLD STOP: {slopeEvaluator.StopHoldProgress * 100f:F0}%";
                    else
                        statusLabel.text = "PULL FORWARD SMOOTHLY";
                }
                UpdateBars(1f - Mathf.Clamp01(rbCm / Mathf.Max(1f, maxCm)));
                return;
            }

            float dist = parkingEvaluator.ClosestObstacleDistanceMeters;
            if (distanceLabel != null)
                distanceLabel.text = dist < 5f ? $"SENSOR: {dist:F2} m" : "SENSOR: CLEAR";

            if (statusLabel != null)
            {
                if (parkingEvaluator.ParkingCompleted)
                    statusLabel.text = "PARKED — EXIT WITH RIGHT SIGNAL";
                else if (parkingEvaluator.IsVehicleInsideBay && parkingEvaluator.IsAlignedCorrectly)
                    statusLabel.text = $"HOLD BAY: {parkingEvaluator.HoldProgress * 100f:F0}%";
                else if (parkingEvaluator.IsVehicleInsideBay)
                    statusLabel.text = $"ALIGN CAR ({parkingEvaluator.HeadingErrorDeg:F0}°)";
                else
                    statusLabel.text = "REVERSE INTO PARALLEL BAY";
            }

            UpdateBars(Mathf.Clamp01(dist / 2.0f));
        }

        private void UpdateBars(float clearanceNorm)
        {
            if (distanceBars == null) return;
            for (int i = 0; i < distanceBars.Length; i++)
            {
                if (distanceBars[i] == null) continue;
                float threshold = (float)(i + 1) / distanceBars.Length;
                bool danger = clearanceNorm <= threshold * 0.65f;
                distanceBars[i].color = danger
                    ? new Color(0.95f, 0.22f, 0.18f, 0.92f)
                    : (clearanceNorm < 0.7f ? new Color(1f, 0.78f, 0.12f, 0.85f) : new Color(0.22f, 0.85f, 0.42f, 0.75f));
            }
        }
    }
}
