using UnityEngine;

namespace AhmedabadRTO
{
    /// <summary>
    /// Configurable speed limits, thresholds, and violation penalties for the Rules Map mode.
    /// Edit via ScriptableObject asset (Create -> Ahmedabad RTO -> Rules Map Config) or defaults.
    /// </summary>
    [CreateAssetMenu(fileName = "RulesMapConfig", menuName = "Ahmedabad RTO/Rules Map Config", order = 2)]
    public class RulesMapConfigSO : ScriptableObject
    {
        [Header("Score & Pass Settings")]
        public int startingScore = 100;
        public int passingScore = 70;

        [Header("Configurable Speed Limits (km/h)")]
        public float residentialSpeedLimitKmh = 30f;
        public float schoolZoneSpeedLimitKmh = 25f;
        public float hospitalZoneSpeedLimitKmh = 25f;
        public float roundaboutSpeedLimitKmh = 25f;
        public float marketSpeedLimitKmh = 30f;
        public float roadWorkSpeedLimitKmh = 25f;
        public float mainRoadSpeedLimitKmh = 50f;
        public float speedToleranceKmh = 3f;

        [Header("Junction & Rule Thresholds")]
        public float fullStopSpeedKmh = 1.8f;
        public float giveWaySafeSpeedKmh = 14f;
        public float noParkingBeforeSignMeters = 5.0f;
        public float noParkingStopSeconds = 4.0f;
        public float amberSafeStopDistanceMeters = 11.0f;
        public float violationCooldownSeconds = 4.0f;

        [Header("Traffic Signal Timing (seconds)")]
        public float signalGreenSeconds = 12f;
        public float signalAmberSeconds = 3.5f;
        public float signalRedSeconds = 10f;

        [Header("Violation Penalty Points")]
        public int penaltySpeeding = 8;
        public int penaltyStopLine = 15;
        public int penaltyGiveWay = 10;
        public int penaltyRedLight = 20;
        public int penaltyAmberLight = 8;
        public int penaltyNoHorn = 10;
        public int penaltyNoParking = 10;
        public int penaltyRailwayClosed = 25;
        public int penaltyMissingIndicator = 5;
        public int penaltySchoolOvertake = 12;

        public static RulesMapConfigSO CreateDefault()
        {
            return CreateInstance<RulesMapConfigSO>();
        }
    }
}
