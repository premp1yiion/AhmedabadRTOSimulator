using System;
using UnityEngine;

namespace AhmedabadRTO
{
    [RequireComponent(typeof(Collider))]
    public class TrackCheckpoint : MonoBehaviour
    {
        [Header("Checkpoint Identity")]
        public string checkpointName = "Checkpoint";
        public TestStageId stageId;
        public int sequenceIndex;
        public bool isStageEntry;
        public bool isStageExit;
        public bool isFinalFinishLine;

        [Header("Expected Behavior")]
        public bool checkDirection = true;
        public bool expectReverseGear = false;
        public bool requireIndicator = false;
        public IndicatorState requiredIndicator = IndicatorState.Off;
        public bool requireStopHere = false;
        public float requiredStopHoldSeconds = 1.5f;
        public float maxEntrySpeedKmh = 25f;

        // Runtime State
        public bool IsTriggered { get; private set; }
        public bool StopSatisfied { get; private set; }

        [Header("Optional Visual")]
        public Renderer statusBeaconRenderer;
        public GameObject visualRoot;
        public bool hideOnClear = true;

        public event Action<TrackCheckpoint, VehicleController> OnCheckpointEntered;
        public event Action<TrackCheckpoint, VehicleController> OnStopCompleted;

        private float _stopHoldTimer;
        private VehicleController _insideVehicle;
        private MaterialPropertyBlock _mpb;

        private void Awake()
        {
            var col = GetComponent<Collider>();
            col.isTrigger = true;
            _mpb = new MaterialPropertyBlock();
            SetVisualsVisible(true);
            UpdateBeaconVisual(isFinalFinishLine ? new Color(1f, 0.35f, 0.1f) : new Color(0.2f, 0.72f, 1f));
        }

        public void ResetCheckpoint()
        {
            IsTriggered = false;
            StopSatisfied = false;
            _stopHoldTimer = 0f;
            _insideVehicle = null;
            SetVisualsVisible(true);
            UpdateBeaconVisual(isFinalFinishLine ? new Color(1f, 0.35f, 0.1f) : new Color(0.2f, 0.72f, 1f));
        }

        private void OnTriggerEnter(Collider other)
        {
            var vehicle = other.GetComponentInParent<VehicleController>();
            if (vehicle == null) return;

            _insideVehicle = vehicle;
            if (!IsTriggered)
            {
                IsTriggered = true;
                if (requireStopHere)
                {
                    UpdateBeaconVisual(new Color(1f, 0.78f, 0.1f));
                }
                else
                {
                    UpdateBeaconVisual(new Color(0.18f, 0.88f, 0.36f));
                    if (hideOnClear) SetVisualsVisible(false);
                }
                OnCheckpointEntered?.Invoke(this, vehicle);
            }
        }

        private void OnTriggerStay(Collider other)
        {
            if (!requireStopHere || StopSatisfied) return;
            var vehicle = other.GetComponentInParent<VehicleController>();
            if (vehicle == null) return;

            float speed = vehicle.Telemetry.speedKmh;
            if (speed <= 1.4f)
            {
                _stopHoldTimer += Time.deltaTime;
                if (_stopHoldTimer >= requiredStopHoldSeconds)
                {
                    StopSatisfied = true;
                    UpdateBeaconVisual(new Color(0.18f, 0.88f, 0.36f));
                    if (hideOnClear) SetVisualsVisible(false);
                    OnStopCompleted?.Invoke(this, vehicle);
                }
            }
            else
            {
                _stopHoldTimer = 0f;
            }
        }

        private void OnTriggerExit(Collider other)
        {
            var vehicle = other.GetComponentInParent<VehicleController>();
            if (vehicle != null && vehicle == _insideVehicle)
            {
                _insideVehicle = null;
            }
        }

        public bool IsMovingCorrectDirection(VehicleController vehicle)
        {
            if (!checkDirection || vehicle == null) return true;
            Vector3 moveDir = vehicle.Telemetry.velocity.sqrMagnitude > 0.2f
                ? vehicle.Telemetry.velocity.normalized
                : (expectReverseGear ? -vehicle.transform.forward : vehicle.transform.forward);
            float dot = Vector3.Dot(moveDir, transform.forward);
            return dot >= -0.25f;
        }

        public float GetStopProgress() => requireStopHere ? Mathf.Clamp01(_stopHoldTimer / Mathf.Max(0.1f, requiredStopHoldSeconds)) : 1f;

        public void SetVisualsVisible(bool visible)
        {
            if (visualRoot != null)
            {
                visualRoot.SetActive(visible);
                return;
            }
            var renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null) renderers[i].enabled = visible;
            }
        }

        private void UpdateBeaconVisual(Color col)
        {
            if (statusBeaconRenderer == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            statusBeaconRenderer.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor", col);
            _mpb.SetColor("_EmissionColor", col * 1.4f);
            statusBeaconRenderer.SetPropertyBlock(_mpb);
        }
    }
}
