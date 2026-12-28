using System;
using UnityEngine;

namespace AhmedabadRTO
{
    public class SlopeEvaluator : MonoBehaviour
    {
        [Header("Slope Stop Box Configuration")]
        public TestStageId stageId = TestStageId.GradientSlope;
        public BoxCollider rampZone;       // Entire incline up to crest
        public BoxCollider stopBoxZone;    // Yellow stop sensor box midway up slope
        public BoxCollider crestExitZone;  // Flat crest / exit top trigger

        [Header("Thresholds")]
        public float maxRollbackMeters = 0.30f; // Ahmedabad ADTT standard: 30 cm
        public float requiredStopHoldSeconds = 1.5f;
        public bool strictRollbackEnabled = true;

        // Runtime State
        public bool IsOnSlope { get; private set; }
        public bool StoppedInBox { get; private set; }
        public bool HoldCompleted { get; private set; }
        public bool SlopeStageCompleted { get; private set; }
        public bool RollbackViolationFired { get; private set; }
        public float CurrentRollbackMeters { get; private set; }
        public float StopHoldProgress { get; private set; }

        public event Action OnSlopeStopBoxEntered;
        public event Action OnSlopeHoldCompleted;
        public event Action<float> OnSlopeRollbackExceeded;
        public event Action OnSlopeStopMissed;
        public event Action OnSlopeCompleted;

        private VehicleController _vehicle;
        private Vector3 _stopAnchorPos;
        private bool _hasStopAnchor;
        private float _stopHoldTimer;
        private bool _stopMissedFired;
        private float _maxForwardProgressAfterStop;

        public void Configure(TestConfigSO config)
        {
            if (config == null) return;
            maxRollbackMeters = config.slopeMaxRollbackMeters;
            requiredStopHoldSeconds = config.slopeStopHoldSeconds;
        }

        public void BindVehicle(VehicleController vehicle)
        {
            _vehicle = vehicle;
        }

        public void ResetEvaluator()
        {
            IsOnSlope = false;
            StoppedInBox = false;
            HoldCompleted = false;
            SlopeStageCompleted = false;
            RollbackViolationFired = false;
            CurrentRollbackMeters = 0f;
            StopHoldProgress = 0f;
            _hasStopAnchor = false;
            _stopHoldTimer = 0f;
            _stopMissedFired = false;
            _maxForwardProgressAfterStop = 0f;
        }

        private void Update()
        {
            if (_vehicle == null || SlopeStageCompleted) return;

            Vector3 pos = _vehicle.transform.position;
            bool inRamp = rampZone != null && ContainsPoint(rampZone, pos);
            bool inStopBox = stopBoxZone != null && ContainsPoint(stopBoxZone, pos);
            bool inCrest = crestExitZone != null && ContainsPoint(crestExitZone, pos);

            IsOnSlope = inRamp || inStopBox;

            if (inStopBox && !StoppedInBox)
            {
                if (_vehicle.Telemetry.speedKmh <= 1.2f)
                {
                    StoppedInBox = true;
                    _stopAnchorPos = pos;
                    _hasStopAnchor = true;
                    _maxForwardProgressAfterStop = 0f;
                    OnSlopeStopBoxEntered?.Invoke();
                }
            }

            if (StoppedInBox && !HoldCompleted)
            {
                if (_vehicle.Telemetry.speedKmh <= 1.3f)
                {
                    _stopHoldTimer += Time.deltaTime;
                    StopHoldProgress = Mathf.Clamp01(_stopHoldTimer / Mathf.Max(0.2f, requiredStopHoldSeconds));
                    if (_stopHoldTimer >= requiredStopHoldSeconds)
                    {
                        HoldCompleted = true;
                        _stopAnchorPos = pos; // capture fresh anchor for hill-start release
                        OnSlopeHoldCompleted?.Invoke();
                    }
                }
                else
                {
                    // Moved prematurely while waiting in box -> check rollback immediately
                    MeasureRollback(pos);
                    _stopHoldTimer = 0f;
                    StopHoldProgress = 0f;
                }
            }

            if (_hasStopAnchor && !inCrest)
            {
                MeasureRollback(pos);
            }

            if (inCrest)
            {
                if (!StoppedInBox && !_stopMissedFired)
                {
                    _stopMissedFired = true;
                    OnSlopeStopMissed?.Invoke();
                }
                SlopeStageCompleted = true;
                OnSlopeCompleted?.Invoke();
            }
        }

        private void MeasureRollback(Vector3 pos)
        {
            Vector3 slopeUpDir = transform.forward;
            slopeUpDir.y = 0f;
            slopeUpDir.Normalize();

            float progress = Vector3.Dot(pos - _stopAnchorPos, slopeUpDir);
            if (progress > _maxForwardProgressAfterStop)
                _maxForwardProgressAfterStop = progress;

            // Only measure rollback before car has cleared more than 2.2m forward past stop point
            if (_maxForwardProgressAfterStop < 2.2f)
            {
                float rollback = Mathf.Max(0f, -progress);
                CurrentRollbackMeters = Mathf.Max(CurrentRollbackMeters, rollback);

                if (strictRollbackEnabled && rollback > maxRollbackMeters && !RollbackViolationFired)
                {
                    RollbackViolationFired = true;
                    OnSlopeRollbackExceeded?.Invoke(rollback);
                }
            }
        }

        private bool ContainsPoint(BoxCollider box, Vector3 worldPos)
        {
            Vector3 local = box.transform.InverseTransformPoint(worldPos) - box.center;
            Vector3 half = box.size * 0.5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.z) <= half.z && Mathf.Abs(local.y) <= half.y + 1.5f;
        }
    }
}
