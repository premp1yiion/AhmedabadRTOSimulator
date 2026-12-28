using System;
using UnityEngine;

namespace AhmedabadRTO
{
    public class ParkingEvaluator : MonoBehaviour
    {
        [Header("Bay Geometry (Local Space centered on bay)")]
        public TestStageId stageId = TestStageId.ParallelParking;
        public float bayLengthMeters = 6.2f;
        public float bayWidthMeters = 2.45f;
        public float vehicleHalfLength = 1.92f;
        public float vehicleHalfWidth = 0.86f;
        public float requiredHoldSeconds = 2.0f;
        public float maxHeadingErrorDeg = 12f;

        [Header("Visual Feedback")]
        public Renderer bayOutlineRenderer;
        public Transform[] ultrasonicBollards;

        // Live State
        public bool IsVehicleInsideBay { get; private set; }
        public bool IsAlignedCorrectly { get; private set; }
        public bool ParkingCompleted { get; private set; }
        public bool WaitingForSafeExit { get; private set; }
        public bool ExitCompleted { get; private set; }
        public float HoldProgress { get; private set; }
        public float ClosestObstacleDistanceMeters { get; private set; } = 99f;
        public float HeadingErrorDeg { get; private set; }
        public int CornersInsideBay { get; private set; }
        public bool EnteredInReverse => _enteredInReverse;

        public event Action OnParkingParkedSuccessfully;
        public event Action OnParkingExitedSuccessfully;
        public event Action<string> OnParkingFeedback;

        private float _holdTimer;
        private bool _enteredInReverse;
        private VehicleController _trackedVehicle;
        private MaterialPropertyBlock _mpb;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            SetOutlineColor(new Color(1f, 0.82f, 0.12f));
        }

        public void ResetEvaluator()
        {
            IsVehicleInsideBay = false;
            IsAlignedCorrectly = false;
            ParkingCompleted = false;
            WaitingForSafeExit = false;
            ExitCompleted = false;
            HoldProgress = 0f;
            _holdTimer = 0f;
            _enteredInReverse = false;
            ClosestObstacleDistanceMeters = 99f;
            CornersInsideBay = 0;
            SetOutlineColor(new Color(1f, 0.82f, 0.12f));
        }

        public void Configure(TestConfigSO config)
        {
            if (config == null) return;
            requiredHoldSeconds = config.parkingHoldSeconds;
            maxHeadingErrorDeg = config.parkingMaxHeadingErrorDeg;
        }

        public void BindVehicle(VehicleController vehicle)
        {
            _trackedVehicle = vehicle;
        }

        private void Update()
        {
            if (_trackedVehicle == null) return;

            UpdateUltrasonicDistance();
            EvaluateParkingState(Time.deltaTime);
        }

        private void UpdateUltrasonicDistance()
        {
            if (ultrasonicBollards == null || ultrasonicBollards.Length == 0)
            {
                ClosestObstacleDistanceMeters = 99f;
                return;
            }

            Vector3 rearBumper = _trackedVehicle.transform.TransformPoint(new Vector3(0f, 0.45f, -vehicleHalfLength));
            Vector3 frontBumper = _trackedVehicle.transform.TransformPoint(new Vector3(0f, 0.45f, vehicleHalfLength));
            float minDist = 99f;

            for (int i = 0; i < ultrasonicBollards.Length; i++)
            {
                if (ultrasonicBollards[i] == null) continue;
                Vector3 bp = ultrasonicBollards[i].position;
                bp.y = 0.45f;
                minDist = Mathf.Min(minDist, Vector3.Distance(rearBumper, bp));
                minDist = Mathf.Min(minDist, Vector3.Distance(frontBumper, bp));
            }
            ClosestObstacleDistanceMeters = minDist;
        }

        private void EvaluateParkingState(float dt)
        {
            Vector3 carLocal = transform.InverseTransformPoint(_trackedVehicle.transform.position);
            bool nearBay = Mathf.Abs(carLocal.z) <= bayLengthMeters * 1.4f && Mathf.Abs(carLocal.x) <= bayWidthMeters * 2.5f;

            if (!nearBay && !WaitingForSafeExit)
            {
                IsVehicleInsideBay = false;
                CornersInsideBay = 0;
                HoldProgress = 0f;
                _holdTimer = 0f;
                return;
            }

            // Check all 4 car corners against parking bay bounds
            Vector3[] corners =
            {
                new Vector3(-vehicleHalfWidth, 0f, vehicleHalfLength),
                new Vector3(vehicleHalfWidth, 0f, vehicleHalfLength),
                new Vector3(-vehicleHalfWidth, 0f, -vehicleHalfLength),
                new Vector3(vehicleHalfWidth, 0f, -vehicleHalfLength)
            };

            int insideCount = 0;
            for (int i = 0; i < corners.Length; i++)
            {
                Vector3 worldCorner = _trackedVehicle.transform.TransformPoint(corners[i]);
                Vector3 localCorner = transform.InverseTransformPoint(worldCorner);
                if (Mathf.Abs(localCorner.x) <= bayWidthMeters * 0.52f && Mathf.Abs(localCorner.z) <= bayLengthMeters * 0.52f)
                {
                    insideCount++;
                }
            }

            CornersInsideBay = insideCount;
            bool allInside = insideCount == corners.Length;
            IsVehicleInsideBay = allInside;

            // Heading alignment (parallel to bay forward axis, either direction allowed within tolerance)
            Vector3 bayFwd = transform.forward;
            bayFwd.y = 0f;
            Vector3 carFwd = _trackedVehicle.transform.forward;
            carFwd.y = 0f;
            float angleFwd = Vector3.Angle(carFwd, bayFwd);
            HeadingErrorDeg = Mathf.Min(angleFwd, 180f - angleFwd);
            IsAlignedCorrectly = HeadingErrorDeg <= maxHeadingErrorDeg;

            if (allInside && _trackedVehicle.Telemetry.gear == -1)
                _enteredInReverse = true;

            if (!ParkingCompleted)
            {
                if (allInside && IsAlignedCorrectly && _trackedVehicle.Telemetry.speedKmh <= 1.2f)
                {
                    _holdTimer += dt;
                    HoldProgress = Mathf.Clamp01(_holdTimer / Mathf.Max(0.2f, requiredHoldSeconds));
                    SetOutlineColor(new Color(0.2f, 0.92f, 0.4f));

                    if (_holdTimer >= requiredHoldSeconds)
                    {
                        ParkingCompleted = true;
                        WaitingForSafeExit = true;
                        OnParkingParkedSuccessfully?.Invoke();
                        OnParkingFeedback?.Invoke(_enteredInReverse
                            ? "Parallel parking complete! Signal right (X) and exit bay safely."
                            : "Parked inside bay. Note: Reverse entry is recommended for RTO test.");
                    }
                }
                else
                {
                    _holdTimer = Mathf.Max(0f, _holdTimer - dt * 0.8f);
                    HoldProgress = Mathf.Clamp01(_holdTimer / Mathf.Max(0.2f, requiredHoldSeconds));
                    if (allInside && !IsAlignedCorrectly)
                        SetOutlineColor(new Color(1f, 0.55f, 0.12f));
                    else
                        SetOutlineColor(new Color(1f, 0.82f, 0.12f));
                }
            }
            else if (WaitingForSafeExit && !ExitCompleted)
            {
                if (Mathf.Abs(carLocal.x) > bayWidthMeters * 0.95f || Mathf.Abs(carLocal.z) > bayLengthMeters * 0.95f)
                {
                    WaitingForSafeExit = false;
                    ExitCompleted = true;
                    SetOutlineColor(new Color(0.18f, 0.72f, 1f));
                    OnParkingExitedSuccessfully?.Invoke();
                }
            }
        }

        public bool IsProximityActive()
        {
            if (_trackedVehicle == null) return false;
            Vector3 local = transform.InverseTransformPoint(_trackedVehicle.transform.position);
            return Mathf.Abs(local.z) <= bayLengthMeters * 2.2f && Mathf.Abs(local.x) <= bayWidthMeters * 3.0f;
        }

        private void SetOutlineColor(Color color)
        {
            if (bayOutlineRenderer == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            bayOutlineRenderer.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor", color);
            _mpb.SetColor("_EmissionColor", color * 0.75f);
            bayOutlineRenderer.SetPropertyBlock(_mpb);
        }
    }
}
