using System.Collections.Generic;
using UnityEngine;

namespace AhmedabadRTO
{
    [CreateAssetMenu(fileName = "AhmedabadGJ01TestConfig", menuName = "Ahmedabad RTO/Test Config", order = 1)]
    public class TestConfigSO : ScriptableObject
    {
        [Header("Profile Metadata")]
        public string configName = "Ahmedabad RTO (GJ-01) — Subhash Bridge / Vastral LMV";
        [TextArea(2, 4)]
        public string notes = "Configurable rule preset modeled after Gujarat Parivahan Automated Driving Test Tracks (ADTT). Local RTO rules and tolerances vary; edit values here to match your center.";

        [Header("General Test Settings")]
        public float totalTestTimeLimitSeconds = 600f;
        public int maxPenaltyPointsToPass = 20;
        public int maxMajorViolationsBeforeFail = 1;
        public int maxMinorViolationsBeforeFail = 4;
        public int maxEngineStallsBeforeFail = 3;
        public bool requireSeatbeltBeforeMoving = true;
        public bool disqualifyOnImmediateViolation = true;
        public bool autoAdvanceStages = true;

        [Header("Physics & Evaluator Thresholds")]
        public float slopeMaxRollbackMeters = 0.30f; // Standard ADTT tolerance: 30 cm
        public float slopeStopHoldSeconds = 1.5f;
        public float parkingHoldSeconds = 2.0f;
        public float parkingMaxHeadingErrorDeg = 12f;
        public float parkingMaxCurbDistanceMeters = 0.65f;
        public float parkingMinCurbDistanceMeters = 0.05f;
        public float suddenBrakingThresholdMs2 = -6.8f;
        public float dangerousAccelThresholdMs2 = 5.2f;
        public float wrongWayDotThreshold = -0.35f;
        public float wrongWayGraceSeconds = 1.6f;
        public float stopSpeedThresholdKmh = 1.2f;
        public float lossOfControlYawRateDegPerSec = 95f;
        public float globalMaxTrackSpeedKmh = 30f;
        public Rect compoundBoundsXZ = new Rect(-74f, -56f, 148f, 112f);

        [Header("Configurable Stage Sequence")]
        public List<StageRuleConfig> stages = new List<StageRuleConfig>();

        [Header("Configurable Violation Rules")]
        public List<ViolationRule> violationRules = new List<ViolationRule>();

        public static TestConfigSO CreateAhmedabadDefault()
        {
            var cfg = CreateInstance<TestConfigSO>();
            cfg.PopulateAhmedabadDefaults();
            return cfg;
        }

        [ContextMenu("Reset to Ahmedabad GJ-01 Defaults")]
        public void PopulateAhmedabadDefaults()
        {
            configName = "Ahmedabad RTO (GJ-01) — Subhash Bridge / Vastral LMV";
            totalTestTimeLimitSeconds = 600f;
            maxPenaltyPointsToPass = 20;
            maxMajorViolationsBeforeFail = 1;
            maxMinorViolationsBeforeFail = 4;
            maxEngineStallsBeforeFail = 3;
            requireSeatbeltBeforeMoving = true;
            disqualifyOnImmediateViolation = true;
            autoAdvanceStages = true;

            slopeMaxRollbackMeters = 0.30f;
            slopeStopHoldSeconds = 1.5f;
            parkingHoldSeconds = 2.0f;
            parkingMaxHeadingErrorDeg = 12f;
            parkingMaxCurbDistanceMeters = 0.65f;
            parkingMinCurbDistanceMeters = 0.05f;

            stages = new List<StageRuleConfig>
            {
                new StageRuleConfig
                {
                    stageId = TestStageId.GradientSlope,
                    stageTitle = "Stage 1: Gradient / Hill-Start Test",
                    instructions = "Fasten seatbelt (B), release handbrake (Space), drive up the incline, stop inside the yellow box for 1.5s, then pull away with less than 30 cm rollback.",
                    practiceTip = "Pull handbrake (Space) at stop. In Manual mode, raise throttle to ~2000 RPM, ease clutch to bite point, then drop handbrake.",
                    timeLimitSeconds = 90f,
                    maxSpeedKmh = 30f,
                    requireFullStop = true,
                    requiredStopHoldSeconds = 1.5f,
                    failOnCurbTouch = true,
                    failOnBoundaryCross = true
                },
                new StageRuleConfig
                {
                    stageId = TestStageId.ParallelParking,
                    stageTitle = "Stage 2: Parallel Parking",
                    instructions = "Drive past the bay on your left, signal left (Z), shift into Reverse (R), park inside the box for 2s, then signal right (X) and exit safely.",
                    practiceTip = "Align rear bumper with the bay's front bollard, turn full left in reverse until ~45°, straighten, then swing right inside the box.",
                    timeLimitSeconds = 120f,
                    maxSpeedKmh = 30f,
                    requireIndicatorAtEntry = true,
                    requiredEntryIndicator = IndicatorState.Left,
                    requireIndicatorAtExit = true,
                    requiredExitIndicator = IndicatorState.Right,
                    requireReverseGear = true,
                    failOnCurbTouch = true,
                    failOnBoundaryCross = true
                },
                new StageRuleConfig
                {
                    stageId = TestStageId.Figure8,
                    stageTitle = "Stage 3: Figure-8 Maneuver",
                    instructions = "Enter the Figure-8 track smoothly and drive continuously through both intersecting loops within the kerbs.",
                    practiceTip = "Hold steady 8–12 km/h in 1st gear. Look well ahead toward the next apex to place your front wheels cleanly.",
                    timeLimitSeconds = 120f,
                    maxSpeedKmh = 30f,
                    requireIndicatorAtEntry = false,
                    failOnCurbTouch = true,
                    failOnBoundaryCross = true
                },
                new StageRuleConfig
                {
                    stageId = TestStageId.ReverseS,
                    stageTitle = "Stage 4: S-Shaped Reverse Track",
                    instructions = "Align in the staging box, shift to Reverse (R), and reverse smoothly through the entire S-curve using side mirrors.",
                    practiceTip = "Go slowly (4–7 km/h) and monitor both wing mirrors continuously. Correct steering early before rear wheels near a kerb.",
                    timeLimitSeconds = 180f,
                    maxSpeedKmh = 30f,
                    requireReverseGear = true,
                    failOnCurbTouch = true,
                    failOnBoundaryCross = true
                },
                new StageRuleConfig
                {
                    stageId = TestStageId.FinalExit,
                    stageTitle = "Stage 5: Final Exit & Stop",
                    instructions = "Drive forward to the Exit gantry and come to a complete stop inside the Finish box to receive your RTO result.",
                    practiceTip = "Slow down smoothly before the red STOP line and engage the handbrake once stopped.",
                    timeLimitSeconds = 90f,
                    maxSpeedKmh = 30f,
                    requireFullStop = true,
                    requiredStopHoldSeconds = 1.5f,
                    failOnCurbTouch = false,
                    failOnBoundaryCross = true
                }
            };

            violationRules = new List<ViolationRule>
            {
                new ViolationRule(ViolationType.SeatbeltNotFastened, "Seatbelt not fastened", ViolationSeverity.Major, 10,
                    "Always fasten your seatbelt (B) before shifting or moving the vehicle.", 4.0f),
                new ViolationRule(ViolationType.MissingIndicator, "Indicator not used", ViolationSeverity.Minor, 5,
                    "Use Left (Z) or Right (X) indicators before entering turns, parking bays, or lane exits.", 3.5f),
                new ViolationRule(ViolationType.CurbHit, "Curb touched", ViolationSeverity.Major, 15,
                    "Wide turn entry and lower speed help keep wheels well clear of boundary kerbs.", 1.5f),
                new ViolationRule(ViolationType.BoundaryCrossed, "Track boundary crossed", ViolationSeverity.Disqualification, 30,
                    "Automated RTO sensors treat crossing the outer yellow boundary line as an immediate fault.", 2.0f),
                new ViolationRule(ViolationType.SensorPoleHit, "Sensor pole hit", ViolationSeverity.Disqualification, 35,
                    "Check wing mirrors and front hood corners to maintain clearance from IR sensor bollards.", 1.5f),
                new ViolationRule(ViolationType.WrongWayDriving, "Wrong direction detected", ViolationSeverity.Major, 15,
                    "Follow painted directional arrows on the asphalt and enter each stage from its marked start.", 3.0f),
                new ViolationRule(ViolationType.ExcessiveSpeed, "Speed too high for maneuver", ViolationSeverity.Minor, 6,
                    "Keep speed at or below 30 km/h across the entire track for precise steering and timely braking.", 3.0f),
                new ViolationRule(ViolationType.SlopeRollback, "Excessive rollback on slope", ViolationSeverity.Disqualification, 35,
                    "On Ahmedabad RTO gradients, rollback over 30 cm fails the test. Use handbrake + clutch bite.", 2.5f),
                new ViolationRule(ViolationType.SlopeStopMissed, "Missed gradient stop box", ViolationSeverity.Major, 15,
                    "Stop completely with front wheels inside the yellow sensor stop box on the incline.", 3.0f),
                new ViolationRule(ViolationType.SlopeNotStopped, "Did not hold full stop", ViolationSeverity.Major, 10,
                    "Bring speed to 0 km/h and hold for 1.5 seconds before restarting up the slope.", 3.0f),
                new ViolationRule(ViolationType.ParkingIncomplete, "Parking maneuver incomplete", ViolationSeverity.Major, 15,
                    "Reverse cleanly inside the parallel parking bay and hold still for 2 seconds.", 4.0f),
                new ViolationRule(ViolationType.ParkingMisaligned, "Vehicle misaligned in bay", ViolationSeverity.Minor, 8,
                    "Straighten your wheels earlier while backing in so the car finishes parallel to the kerb.", 4.0f),
                new ViolationRule(ViolationType.ParkingBoundaryTouch, "Parking boundary touched", ViolationSeverity.Disqualification, 30,
                    "Ensure bumpers and wheels remain inside the marked parallel parking box.", 2.0f),
                new ViolationRule(ViolationType.StopPointMissed, "Failed to stop at stop line", ViolationSeverity.Major, 12,
                    "Always stop completely before marked white/red stop lines.", 3.0f),
                new ViolationRule(ViolationType.SuddenBraking, "Sudden harsh braking", ViolationSeverity.Minor, 4,
                    "Modulate the brake pedal progressively instead of slamming it.", 2.5f),
                new ViolationRule(ViolationType.DangerousAcceleration, "Aggressive acceleration", ViolationSeverity.Minor, 4,
                    "Apply throttle smoothly for controlled low-speed maneuvers.", 2.5f),
                new ViolationRule(ViolationType.EngineStall, "Engine stalled", ViolationSeverity.Minor, 5,
                    "Ease the clutch out gradually around the bite point while adding slight throttle.", 3.0f),
                new ViolationRule(ViolationType.StageTimeout, "Maneuver time limit exceeded", ViolationSeverity.Disqualification, 30,
                    "Practice smooth transitions in Practice Mode to finish each stage calmly within time.", 10.0f),
                new ViolationRule(ViolationType.TotalTimeout, "Total test time exceeded", ViolationSeverity.Disqualification, 30,
                    "Maintain steady pacing across stages without unnecessary delays.", 10.0f),
                new ViolationRule(ViolationType.LossOfControl, "Loss of vehicle control", ViolationSeverity.Disqualification, 35,
                    "Reduce steering speed and stay below 20 km/h inside tight maneuvering lanes.", 2.5f),
                new ViolationRule(ViolationType.VehicleCollision, "Obstacle/wall collision", ViolationSeverity.Disqualification, 40,
                    "Maintain spatial awareness using both FPP mirrors and proper speed.", 1.5f),
                new ViolationRule(ViolationType.LeftTrackPrematurely, "Left test track area", ViolationSeverity.Disqualification, 40,
                    "Remain within the designated RTO test ground until reaching the final Exit checkpoint.", 3.0f),
                new ViolationRule(ViolationType.IncorrectGearForManeuver, "Incorrect gear used", ViolationSeverity.Minor, 5,
                    "Use Reverse (R) for parallel parking entry and the S-shaped reverse track.", 4.0f)
            };
        }

        public ViolationRule GetRule(ViolationType type)
        {
            for (int i = 0; i < violationRules.Count; i++)
            {
                if (violationRules[i].type == type)
                    return violationRules[i];
            }
            return new ViolationRule(type, type.ToString(), ViolationSeverity.Minor, 5, "Follow RTO test guidance.");
        }

        public StageRuleConfig GetStageRule(TestStageId stageId)
        {
            for (int i = 0; i < stages.Count; i++)
            {
                if (stages[i].stageId == stageId)
                    return stages[i];
            }
            return null;
        }
    }
}
