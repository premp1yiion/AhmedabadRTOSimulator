using System;
using UnityEngine;

namespace AhmedabadRTO
{
    public enum GameMode
    {
        MainMenu,
        Practice,
        RTOTest,
        FreeDrive
    }

    public enum TransmissionMode
    {
        ManualWithClutch,
        ManualAutoClutch,
        Automatic
    }

    public enum CameraViewMode
    {
        FirstPerson,
        ThirdPerson,
        Hood,
        TopDown
    }

    public enum LightingPreset
    {
        AfternoonSun,
        GoldenDusk,
        NightTest
    }

    public enum IndicatorState
    {
        Off,
        Left,
        Right,
        Hazard
    }

    public enum TestStageId
    {
        InitialCurve,
        Figure8,
        GradientSlope,
        ParallelParking,
        ReverseS,
        FinalExit
    }

    public enum ViolationSeverity
    {
        Minor,
        Major,
        Disqualification
    }

    public enum ViolationType
    {
        SeatbeltNotFastened,
        MissingIndicator,
        CurbHit,
        BoundaryCrossed,
        SensorPoleHit,
        WrongWayDriving,
        ExcessiveSpeed,
        SlopeRollback,
        SlopeStopMissed,
        SlopeNotStopped,
        ParkingIncomplete,
        ParkingMisaligned,
        ParkingBoundaryTouch,
        StopPointMissed,
        SuddenBraking,
        DangerousAcceleration,
        EngineStall,
        StageTimeout,
        TotalTimeout,
        LossOfControl,
        VehicleCollision,
        LeftTrackPrematurely,
        IncorrectGearForManeuver
    }

    public enum TestOutcome
    {
        InProgress,
        Passed,
        Failed
    }

    [Serializable]
    public class ViolationRule
    {
        public ViolationType type;
        public string displayName;
        public ViolationSeverity severity = ViolationSeverity.Major;
        public int penaltyPoints = 10;
        public bool enabled = true;
        public float cooldownSeconds = 2.0f;
        [TextArea(1, 3)]
        public string suggestion;

        public ViolationRule() { }

        public ViolationRule(ViolationType type, string displayName, ViolationSeverity severity, int penaltyPoints, string suggestion, float cooldownSeconds = 2.0f)
        {
            this.type = type;
            this.displayName = displayName;
            this.severity = severity;
            this.penaltyPoints = penaltyPoints;
            this.suggestion = suggestion;
            this.cooldownSeconds = cooldownSeconds;
            this.enabled = true;
        }
    }

    [Serializable]
    public class StageRuleConfig
    {
        public TestStageId stageId;
        public string stageTitle;
        [TextArea(2, 4)]
        public string instructions;
        [TextArea(1, 3)]
        public string practiceTip;
        public bool enabled = true;
        public float timeLimitSeconds = 120f;
        public float maxSpeedKmh = 20f;
        public bool requireIndicatorAtEntry = false;
        public IndicatorState requiredEntryIndicator = IndicatorState.Off;
        public bool requireIndicatorAtExit = false;
        public IndicatorState requiredExitIndicator = IndicatorState.Off;
        public bool requireFullStop = false;
        public float requiredStopHoldSeconds = 1.5f;
        public bool requireReverseGear = false;
        public int maxAllowedMajorViolations = 1;
        public bool failOnCurbTouch = true;
        public bool failOnBoundaryCross = true;
        public float minSpeedWarnKmh = 0f;
    }

    [Serializable]
    public class ViolationRecord
    {
        public ViolationType type;
        public ViolationSeverity severity;
        public TestStageId stageId;
        public float testTimestamp;
        public Vector3 worldPosition;
        public string message;
        public string explanation;
        public int penaltyPoints;
    }

    [Serializable]
    public class StageResult
    {
        public TestStageId stageId;
        public string stageTitle;
        public bool attempted;
        public bool completed;
        public bool failed;
        public float durationSeconds;
        public int violationCount;
        public float maxSpeedKmh;
        public string notes;
    }

    [Serializable]
    public struct VehicleTelemetry
    {
        public float speedKmh;
        public float signedSpeedKmh;
        public float rpm;
        public int gear; // -1 = R, 0 = N, 1..5 = forward
        public float steeringAngleDeg;
        public float steeringNormalized;
        public float throttleInput;
        public float brakeInput;
        public float clutchInput;
        public bool handbrakeEngaged;
        public bool seatbeltFastened;
        public bool engineRunning;
        public bool engineStalled;
        public bool isGrounded;
        public float slopeAngleDeg;
        public float longitudinalAccelMs2;
        public IndicatorState indicator;
        public Vector3 position;
        public Vector3 velocity;
    }
}
