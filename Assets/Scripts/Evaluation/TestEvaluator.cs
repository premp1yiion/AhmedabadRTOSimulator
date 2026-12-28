using System;
using UnityEngine;

namespace AhmedabadRTO
{
    public class TestEvaluator : MonoBehaviour
    {
        [Header("References")]
        public TestConfigSO config;
        public TestManager testManager;
        public ViolationManager violationManager;
        public VehicleController vehicle;
        public VehicleAudioController vehicleAudio;

        [Header("Track Elements")]
        public TrackCheckpoint[] checkpoints;
        public BoundarySensor[] boundarySensors;
        public ParkingEvaluator parkingEvaluator;
        public SlopeEvaluator slopeEvaluator;
        public ManeuverDetector[] maneuverDetectors;

        public event Action<string, Color> OnLiveFeedback;

        private float _wrongWayTimer;
        private float _leftTrackTimer;
        private bool _seatbeltWarningShownForStart;
        private bool _isSubscribed;

        public void Initialize(TestConfigSO cfg, VehicleController car, TestManager manager, ViolationManager vMgr)
        {
            config = cfg;
            vehicle = car;
            testManager = manager;
            violationManager = vMgr;
            if (vehicle != null) vehicleAudio = vehicle.GetComponent<VehicleAudioController>();

            if (parkingEvaluator != null)
            {
                parkingEvaluator.Configure(config);
                parkingEvaluator.BindVehicle(vehicle);
            }
            if (slopeEvaluator != null)
            {
                slopeEvaluator.Configure(config);
                slopeEvaluator.BindVehicle(vehicle);
            }
            if (maneuverDetectors != null)
            {
                foreach (var md in maneuverDetectors)
                    if (md != null) md.BindVehicle(vehicle);
            }

            SubscribeEvents();
        }

        private void OnEnable()
        {
            if (!_isSubscribed && vehicle != null)
                SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void SubscribeEvents()
        {
            if (_isSubscribed) return;
            _isSubscribed = true;

            if (vehicle != null)
            {
                vehicle.OnEngineStalled += HandleEngineStall;
                vehicle.OnVehicleCollision += HandleVehicleCollision;
            }
            if (checkpoints != null)
            {
                foreach (var cp in checkpoints)
                {
                    if (cp == null) continue;
                    cp.OnCheckpointEntered += HandleCheckpointEntered;
                    cp.OnStopCompleted += HandleCheckpointStopCompleted;
                }
            }
            if (boundarySensors != null)
            {
                foreach (var bs in boundarySensors)
                {
                    if (bs == null) continue;
                    bs.OnSensorTriggered += HandleBoundarySensorTriggered;
                }
            }
            if (parkingEvaluator != null)
            {
                parkingEvaluator.OnParkingParkedSuccessfully += HandleParkingSuccess;
                parkingEvaluator.OnParkingExitedSuccessfully += HandleParkingExited;
                parkingEvaluator.OnParkingFeedback += HandleParkingFeedback;
            }
            if (slopeEvaluator != null)
            {
                slopeEvaluator.OnSlopeStopBoxEntered += HandleSlopeBoxEntered;
                slopeEvaluator.OnSlopeHoldCompleted += HandleSlopeHoldCompleted;
                slopeEvaluator.OnSlopeRollbackExceeded += HandleSlopeRollback;
                slopeEvaluator.OnSlopeStopMissed += HandleSlopeStopMissed;
                slopeEvaluator.OnSlopeCompleted += HandleSlopeCompleted;
            }
            if (maneuverDetectors != null)
            {
                foreach (var md in maneuverDetectors)
                {
                    if (md == null) continue;
                    md.OnManeuverCompleted += HandleManeuverCompleted;
                    md.OnManeuverStatus += HandleManeuverStatus;
                }
            }
        }

        private void UnsubscribeEvents()
        {
            if (!_isSubscribed) return;
            _isSubscribed = false;

            if (vehicle != null)
            {
                vehicle.OnEngineStalled -= HandleEngineStall;
                vehicle.OnVehicleCollision -= HandleVehicleCollision;
            }
            if (checkpoints != null)
            {
                foreach (var cp in checkpoints)
                {
                    if (cp == null) continue;
                    cp.OnCheckpointEntered -= HandleCheckpointEntered;
                    cp.OnStopCompleted -= HandleCheckpointStopCompleted;
                }
            }
            if (boundarySensors != null)
            {
                foreach (var bs in boundarySensors)
                {
                    if (bs == null) continue;
                    bs.OnSensorTriggered -= HandleBoundarySensorTriggered;
                }
            }
            if (parkingEvaluator != null)
            {
                parkingEvaluator.OnParkingParkedSuccessfully -= HandleParkingSuccess;
                parkingEvaluator.OnParkingExitedSuccessfully -= HandleParkingExited;
                parkingEvaluator.OnParkingFeedback -= HandleParkingFeedback;
            }
            if (slopeEvaluator != null)
            {
                slopeEvaluator.OnSlopeStopBoxEntered -= HandleSlopeBoxEntered;
                slopeEvaluator.OnSlopeHoldCompleted -= HandleSlopeHoldCompleted;
                slopeEvaluator.OnSlopeRollbackExceeded -= HandleSlopeRollback;
                slopeEvaluator.OnSlopeStopMissed -= HandleSlopeStopMissed;
                slopeEvaluator.OnSlopeCompleted -= HandleSlopeCompleted;
            }
            if (maneuverDetectors != null)
            {
                foreach (var md in maneuverDetectors)
                {
                    if (md == null) continue;
                    md.OnManeuverCompleted -= HandleManeuverCompleted;
                    md.OnManeuverStatus -= HandleManeuverStatus;
                }
            }
        }

        public void ResetAllEvaluators()
        {
            _wrongWayTimer = 0f;
            _leftTrackTimer = 0f;
            _seatbeltWarningShownForStart = false;

            if (checkpoints != null)
                foreach (var cp in checkpoints)
                    if (cp != null) cp.ResetCheckpoint();

            if (parkingEvaluator != null) parkingEvaluator.ResetEvaluator();
            if (slopeEvaluator != null) slopeEvaluator.ResetEvaluator();

            if (maneuverDetectors != null)
                foreach (var md in maneuverDetectors)
                    if (md != null) md.ResetDetector();
        }

        private void Update()
        {
            if (testManager == null || vehicle == null || config == null) return;

            // Update parking sensor audio continuously even in Free Drive!
            if (vehicleAudio != null && parkingEvaluator != null)
            {
                bool active = parkingEvaluator.IsProximityActive();
                vehicleAudio.SetParkingSensorReading(active, parkingEvaluator.ClosestObstacleDistanceMeters);
            }

            if (testManager.CurrentMode != GameMode.RTOTest && testManager.CurrentMode != GameMode.Practice)
                return;

            if (testManager.Outcome != TestOutcome.InProgress || testManager.IsPaused)
                return;

            var t = vehicle.Telemetry;
            bool isPractice = testManager.CurrentMode == GameMode.Practice;
            var stageRule = config.GetStageRule(testManager.CurrentStageId);

            // 1. Seatbelt check before moving
            if (config.requireSeatbeltBeforeMoving && !t.seatbeltFastened)
            {
                if (t.speedKmh > 2.2f)
                {
                    TriggerViolation(ViolationType.SeatbeltNotFastened, "Seatbelt required before starting.", isPractice);
                }
                else if (!_seatbeltWarningShownForStart)
                {
                    _seatbeltWarningShownForStart = true;
                    EmitFeedback("Seatbelt required before starting. Press B to fasten.", new Color(1f, 0.72f, 0.15f));
                }
            }

            // 2. Speed limit per stage
            float maxSpeed = stageRule != null ? stageRule.maxSpeedKmh : config.globalMaxTrackSpeedKmh;
            if (t.speedKmh > maxSpeed + 1.5f)
            {
                TriggerViolation(ViolationType.ExcessiveSpeed,
                    $"Speed too high for this maneuver ({t.speedKmh:F0}/{maxSpeed:F0} km/h).", isPractice);
            }

            // 3. Sudden braking & dangerous acceleration
            if (t.speedKmh > 8f && t.longitudinalAccelMs2 < config.suddenBrakingThresholdMs2)
            {
                TriggerViolation(ViolationType.SuddenBraking, "Sudden harsh braking detected.", isPractice);
            }
            if (t.longitudinalAccelMs2 > config.dangerousAccelThresholdMs2 && t.speedKmh < 35f)
            {
                TriggerViolation(ViolationType.DangerousAcceleration, "Dangerous acceleration detected.", isPractice);
            }

            // 4. Loss of control (excessive yaw spin)
            if (vehicle.Rb != null && Mathf.Abs(vehicle.Rb.angularVelocity.y * Mathf.Rad2Deg) > config.lossOfControlYawRateDegPerSec && t.speedKmh > 14f)
            {
                TriggerViolation(ViolationType.LossOfControl, "Loss of vehicle control detected.", isPractice);
            }

            // 5. Leaving test track compound bounds prematurely
            Vector2 xz = new Vector2(t.position.x, t.position.z);
            if (!config.compoundBoundsXZ.Contains(xz))
            {
                _leftTrackTimer += Time.deltaTime;
                if (_leftTrackTimer > 1.2f)
                {
                    TriggerViolation(ViolationType.LeftTrackPrematurely, "Vehicle left the designated test ground.", isPractice);
                    _leftTrackTimer = 0f;
                }
            }
            else
            {
                _leftTrackTimer = 0f;
            }
        }

        private void HandleCheckpointEntered(TrackCheckpoint cp, VehicleController car)
        {
            if (testManager == null || testManager.Outcome != TestOutcome.InProgress) return;
            bool isPractice = testManager.CurrentMode == GameMode.Practice;
            if (testManager.CurrentMode == GameMode.FreeDrive) return;

            // Direction check
            if (!cp.IsMovingCorrectDirection(car))
            {
                _wrongWayTimer += 1f;
                TriggerViolation(ViolationType.WrongWayDriving, $"Wrong direction detected at {cp.checkpointName}.", isPractice);
            }

            // Indicator check
            if (cp.requireIndicator && cp.requiredIndicator != IndicatorState.Off)
            {
                bool ok = car.indicatorState == cp.requiredIndicator || car.indicatorState == IndicatorState.Hazard;
                if (!ok)
                {
                    string side = cp.requiredIndicator == IndicatorState.Left ? "LEFT (Z)" : "RIGHT (X)";
                    TriggerViolation(ViolationType.MissingIndicator, $"Indicator not used — signal {side} at {cp.checkpointName}.", isPractice);
                }
            }

            // Entry speed check
            if (car.Telemetry.speedKmh > cp.maxEntrySpeedKmh)
            {
                TriggerViolation(ViolationType.ExcessiveSpeed, $"Entered {cp.checkpointName} too fast ({car.Telemetry.speedKmh:F0} km/h).", isPractice);
            }

            // Reverse gear requirement check
            if (cp.expectReverseGear && car.Telemetry.gear != -1)
            {
                TriggerViolation(ViolationType.IncorrectGearForManeuver, $"Shift into Reverse (R) for {cp.checkpointName}.", isPractice);
            }

            // Stage exit completion (fixes Stage 1 InitialCurve never completing!)
            if (cp.isStageExit && !cp.isFinalFinishLine && cp.stageId == TestStageId.InitialCurve)
            {
                testManager.CompleteStage(cp.stageId);
                EmitFeedback("Stage 1 completed! Enter Figure-8 smoothly.", new Color(0.22f, 0.92f, 0.45f));
                vehicleAudio?.PlayNotificationChime(true);
            }
            // Stage entry feedback
            else if (cp.isStageEntry)
            {
                testManager.NotifyStageEntered(cp.stageId);
                EmitFeedback($"Entered: {cp.checkpointName}", new Color(0.28f, 0.85f, 1f));
            }
            else
            {
                EmitFeedback($"Checkpoint completed: {cp.checkpointName}", new Color(0.22f, 0.92f, 0.45f));
                vehicleAudio?.PlayNotificationChime(true);
            }

            // Auto-complete final finish if no stop required
            if (cp.isFinalFinishLine && !cp.requireStopHere)
            {
                testManager.CompleteStage(cp.stageId);
                testManager.FinishTestRun();
            }
        }

        private void HandleCheckpointStopCompleted(TrackCheckpoint cp, VehicleController car)
        {
            if (testManager == null || testManager.Outcome != TestOutcome.InProgress) return;
            EmitFeedback($"Full stop confirmed at {cp.checkpointName}.", new Color(0.22f, 0.92f, 0.45f));
            vehicleAudio?.PlayNotificationChime(true);

            if (cp.isFinalFinishLine)
            {
                testManager.CompleteStage(cp.stageId);
                testManager.FinishTestRun();
            }
        }

        private void HandleBoundarySensorTriggered(BoundarySensor sensor, VehicleController car, Vector3 contactPos)
        {
            if (testManager == null || testManager.CurrentMode == GameMode.FreeDrive) return;
            if (testManager.Outcome != TestOutcome.InProgress) return;
            bool isPractice = testManager.CurrentMode == GameMode.Practice;

            switch (sensor.sensorKind)
            {
                case BoundarySensorKind.Curb:
                    TriggerViolation(ViolationType.CurbHit, $"Track curb touched ({sensor.label}).", isPractice, contactPos);
                    break;
                case BoundarySensorKind.YellowLine:
                    TriggerViolation(ViolationType.BoundaryCrossed, $"Track boundary crossed ({sensor.label}).", isPractice, contactPos);
                    break;
                case BoundarySensorKind.SensorPole:
                    TriggerViolation(ViolationType.SensorPoleHit, $"IR sensor pole hit ({sensor.label}).", isPractice, contactPos);
                    break;
                case BoundarySensorKind.ParkingBoundary:
                    TriggerViolation(ViolationType.ParkingBoundaryTouch, $"Parking boundary touched ({sensor.label}).", isPractice, contactPos);
                    break;
                case BoundarySensorKind.WallObstacle:
                    TriggerViolation(ViolationType.VehicleCollision, $"Obstacle collision ({sensor.label}).", isPractice, contactPos);
                    break;
            }
        }

        private void HandleSlopeRollback(float rollbackMeters)
        {
            if (testManager == null || testManager.CurrentMode == GameMode.FreeDrive) return;
            bool isPractice = testManager.CurrentMode == GameMode.Practice;
            TriggerViolation(ViolationType.SlopeRollback,
                $"Rollback detected: {rollbackMeters * 100f:F0} cm (max {config.slopeMaxRollbackMeters * 100f:F0} cm).", isPractice);
        }

        private void HandleSlopeStopMissed()
        {
            if (testManager == null || testManager.CurrentMode == GameMode.FreeDrive) return;
            bool isPractice = testManager.CurrentMode == GameMode.Practice;
            TriggerViolation(ViolationType.SlopeStopMissed, "Failed to stop inside the gradient yellow box.", isPractice);
        }

        private void HandleParkingFeedback(string msg) => EmitFeedback(msg, new Color(0.25f, 0.9f, 0.45f));
        private void HandleSlopeBoxEntered() => EmitFeedback("Hold still inside yellow box for 1.5 seconds.", new Color(1f, 0.84f, 0.15f));
        private void HandleSlopeHoldCompleted() => EmitFeedback("Stop complete! Pull away smoothly without rolling back (>30 cm fails).", new Color(0.25f, 0.9f, 0.45f));
        private void HandleManeuverStatus(ManeuverDetector _, string msg) => EmitFeedback(msg, new Color(0.28f, 0.82f, 1f));

        private void HandleSlopeCompleted()
        {
            if (testManager == null || testManager.CurrentMode == GameMode.FreeDrive || testManager.Outcome != TestOutcome.InProgress) return;
            EmitFeedback("Gradient / Slope stage completed!", new Color(0.22f, 0.92f, 0.45f));
            vehicleAudio?.PlayNotificationChime(true);
            testManager.CompleteStage(TestStageId.GradientSlope);
        }

        private void HandleParkingSuccess()
        {
            if (testManager == null || testManager.CurrentMode == GameMode.FreeDrive || testManager.Outcome != TestOutcome.InProgress) return;
            vehicleAudio?.PlayNotificationChime(true);
            EmitFeedback("Parallel parking verified! Signal right (X) and exit bay.", new Color(0.22f, 0.92f, 0.45f));
        }

        private void HandleParkingExited()
        {
            if (testManager == null || testManager.CurrentMode == GameMode.FreeDrive || testManager.Outcome != TestOutcome.InProgress) return;
            bool isPractice = testManager.CurrentMode == GameMode.Practice;
            if (vehicle != null && vehicle.indicatorState != IndicatorState.Right && vehicle.indicatorState != IndicatorState.Hazard)
            {
                TriggerViolation(ViolationType.MissingIndicator, "Indicator not used while exiting parking bay.", isPractice);
            }
            EmitFeedback("Parallel Parking stage completed!", new Color(0.22f, 0.92f, 0.45f));
            vehicleAudio?.PlayNotificationChime(true);
            testManager.CompleteStage(TestStageId.ParallelParking);
        }

        private void HandleManeuverCompleted(ManeuverDetector md)
        {
            if (testManager == null || testManager.CurrentMode == GameMode.FreeDrive) return;
            EmitFeedback($"{md.stageId} maneuver completed!", new Color(0.22f, 0.92f, 0.45f));
            vehicleAudio?.PlayNotificationChime(true);
            testManager.CompleteStage(md.stageId);
        }

        private void HandleEngineStall()
        {
            if (testManager == null || testManager.CurrentMode == GameMode.FreeDrive) return;
            bool isPractice = testManager.CurrentMode == GameMode.Practice;
            TriggerViolation(ViolationType.EngineStall, "Engine stalled! Press I to restart ignition.", isPractice);
        }

        private void HandleVehicleCollision(Collision collision)
        {
            if (testManager == null || testManager.CurrentMode == GameMode.FreeDrive) return;
            if (testManager.Outcome != TestOutcome.InProgress) return;
            if (collision.relativeVelocity.magnitude < 1.2f) return;
            // Ignore road surface and kerb handled by BoundarySensor
            if (collision.collider.GetComponent<BoundarySensor>() != null) return;
            if (collision.collider.CompareTag("Road") || collision.collider.CompareTag("Ground")) return;

            bool isPractice = testManager.CurrentMode == GameMode.Practice;
            Vector3 pt = collision.contactCount > 0 ? collision.GetContact(0).point : vehicle.transform.position;
            TriggerViolation(ViolationType.VehicleCollision, "Vehicle collision detected.", isPractice, pt);
        }

        public void TriggerViolation(ViolationType type, string message, bool isPractice, Vector3? pos = null)
        {
            if (violationManager == null || testManager == null) return;
            Vector3 loc = pos ?? (vehicle != null ? vehicle.transform.position : Vector3.zero);
            var rec = violationManager.RecordViolation(type, testManager.CurrentStageId, testManager.TotalElapsedSeconds, loc, message, false, isPractice);
            if (rec == null) return;

            Color c = rec.severity == ViolationSeverity.Disqualification ? new Color(1f, 0.2f, 0.2f)
                    : rec.severity == ViolationSeverity.Major ? new Color(1f, 0.56f, 0.12f)
                    : new Color(1f, 0.85f, 0.2f);
            EmitFeedback(isPractice ? $"[Practice Tip] {rec.message}" : rec.message, c);
            vehicleAudio?.PlayNotificationChime(false);

            if (!isPractice && testManager.CurrentMode == GameMode.RTOTest)
            {
                testManager.CheckDisqualificationLimits();
            }
        }

        public void RegisterBoundarySensor(BoundarySensor bs)
        {
            if (bs == null) return;
            if (boundarySensors == null) boundarySensors = new BoundarySensor[0];
            foreach (var existing in boundarySensors) if (existing == bs) return;
            var list = new System.Collections.Generic.List<BoundarySensor>(boundarySensors) { bs };
            boundarySensors = list.ToArray();
            if (_isSubscribed) bs.OnSensorTriggered += HandleBoundarySensorTriggered;
        }

        private void EmitFeedback(string msg, Color color)
        {
            OnLiveFeedback?.Invoke(msg, color);
        }
    }
}
