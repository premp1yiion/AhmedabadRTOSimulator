using System;
using UnityEngine;

namespace AhmedabadRTO
{
    public enum ManeuverKind
    {
        Figure8,
        ReverseS,
        CurvedLane
    }

    public class ManeuverDetector : MonoBehaviour
    {
        [Header("Maneuver Setup")]
        public ManeuverKind maneuverKind = ManeuverKind.Figure8;
        public TestStageId stageId = TestStageId.Figure8;
        public BoxCollider zoneBounds;

        [Header("Figure-8 Loop Centers (Local XZ)")]
        public Transform loopACenter;
        public Transform loopBCenter;
        public float requiredLoopAngleDeg = 285f;

        [Header("Reverse-S Staging Checkpoints")]
        public TrackCheckpoint[] sequentialWaypoints;
        public bool requireReverseGearInside = false;

        // Runtime Progress
        public bool IsActive { get; private set; }
        public bool LoopACompleted { get; private set; }
        public bool LoopBCompleted { get; private set; }
        public bool IsCompleted { get; private set; }
        public float LoopAProgress01 => Mathf.Clamp01(LoopACompleted ? 1f : _accumLoopA / Mathf.Max(1f, requiredLoopAngleDeg));
        public float LoopBProgress01 => Mathf.Clamp01(LoopBCompleted ? 1f : _accumLoopB / Mathf.Max(1f, requiredLoopAngleDeg));
        [Range(0f, 1f)]
        public float Progress01 { get; private set; }

        public event Action<ManeuverDetector> OnManeuverCompleted;
        public event Action<ManeuverDetector, string> OnManeuverStatus;

        private VehicleController _vehicle;
        private float _accumLoopA;
        private float _accumLoopB;
        private float _prevAngleA;
        private float _prevAngleB;
        private bool _hasPrevA;
        private bool _hasPrevB;
        private int _nextWaypointIdx;

        public void BindVehicle(VehicleController vehicle)
        {
            _vehicle = vehicle;
        }

        public void ResetDetector()
        {
            IsActive = false;
            LoopACompleted = false;
            LoopBCompleted = false;
            IsCompleted = false;
            Progress01 = 0f;
            _accumLoopA = 0f;
            _accumLoopB = 0f;
            _hasPrevA = false;
            _hasPrevB = false;
            _nextWaypointIdx = 0;

            if (sequentialWaypoints != null)
            {
                foreach (var cp in sequentialWaypoints)
                    if (cp != null) cp.ResetCheckpoint();
            }
        }

        private void OnEnable()
        {
            if (sequentialWaypoints != null)
            {
                foreach (var cp in sequentialWaypoints)
                    if (cp != null) cp.OnCheckpointEntered += HandleWaypoint;
            }
        }

        private void OnDisable()
        {
            if (sequentialWaypoints != null)
            {
                foreach (var cp in sequentialWaypoints)
                    if (cp != null) cp.OnCheckpointEntered -= HandleWaypoint;
            }
        }

        private void Update()
        {
            if (_vehicle == null || IsCompleted) return;

            bool insideZone = zoneBounds == null || ContainsPoint(zoneBounds, _vehicle.transform.position);
            IsActive = insideZone;
            if (!insideZone) return;

            if (maneuverKind == ManeuverKind.Figure8)
            {
                UpdateFigure8Progress();
            }
        }

        private void UpdateFigure8Progress()
        {
            // Allow completing EITHER loop first so natural entry from the East or West works cleanly!
            if (loopACenter != null && !LoopACompleted)
            {
                float distA = Vector2.Distance(XZ(_vehicle.transform.position), XZ(loopACenter.position));
                if (distA < 11.5f)
                {
                    float ang = Mathf.Atan2(_vehicle.transform.position.z - loopACenter.position.z,
                                            _vehicle.transform.position.x - loopACenter.position.x) * Mathf.Rad2Deg;
                    if (_hasPrevA) _accumLoopA += Mathf.Abs(Mathf.DeltaAngle(_prevAngleA, ang));
                    _prevAngleA = ang;
                    _hasPrevA = true;
                    if (_accumLoopA >= requiredLoopAngleDeg)
                    {
                        LoopACompleted = true;
                        OnManeuverStatus?.Invoke(this, LoopBCompleted
                            ? "Figure-8 complete! Exit smoothly toward Reverse-S."
                            : "Figure-8 Loop 1 complete! Continue into the second loop.");
                    }
                }
            }

            if (loopBCenter != null && !LoopBCompleted)
            {
                float distB = Vector2.Distance(XZ(_vehicle.transform.position), XZ(loopBCenter.position));
                if (distB < 11.5f)
                {
                    float ang = Mathf.Atan2(_vehicle.transform.position.z - loopBCenter.position.z,
                                            _vehicle.transform.position.x - loopBCenter.position.x) * Mathf.Rad2Deg;
                    if (_hasPrevB) _accumLoopB += Mathf.Abs(Mathf.DeltaAngle(_prevAngleB, ang));
                    _prevAngleB = ang;
                    _hasPrevB = true;
                    if (_accumLoopB >= requiredLoopAngleDeg)
                    {
                        LoopBCompleted = true;
                        OnManeuverStatus?.Invoke(this, LoopACompleted
                            ? "Figure-8 complete! Exit smoothly toward Reverse-S."
                            : "Figure-8 Loop 1 complete! Continue into the second loop.");
                    }
                }
            }

            float pA = Mathf.Clamp01(_accumLoopA / requiredLoopAngleDeg);
            float pB = Mathf.Clamp01(_accumLoopB / requiredLoopAngleDeg);
            Progress01 = (pA + pB) * 0.5f;

            if (LoopACompleted && LoopBCompleted && !IsCompleted)
            {
                IsCompleted = true;
                Progress01 = 1f;
                OnManeuverCompleted?.Invoke(this);
            }
        }

        private void HandleWaypoint(TrackCheckpoint cp, VehicleController v)
        {
            if (IsCompleted || sequentialWaypoints == null || sequentialWaypoints.Length == 0) return;

            int idx = Array.IndexOf(sequentialWaypoints, cp);
            if (idx >= _nextWaypointIdx)
            {
                _nextWaypointIdx = idx + 1;
                Progress01 = Mathf.Clamp01((float)_nextWaypointIdx / sequentialWaypoints.Length);
                if (_nextWaypointIdx >= sequentialWaypoints.Length)
                {
                    IsCompleted = true;
                    OnManeuverCompleted?.Invoke(this);
                }
            }
        }

        private static Vector2 XZ(Vector3 p) => new Vector2(p.x, p.z);

        private bool ContainsPoint(BoxCollider box, Vector3 worldPos)
        {
            Vector3 local = box.transform.InverseTransformPoint(worldPos) - box.center;
            Vector3 half = box.size * 0.5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.z) <= half.z && Mathf.Abs(local.y) <= half.y + 3f;
        }
    }
}
