using System;
using UnityEngine;

namespace AhmedabadRTO
{
    public class CameraSwitcher : MonoBehaviour
    {
        [Header("Target Vehicle")]
        public VehicleController vehicle;
        public VehicleInputManager inputManager;

        [Header("Cameras")]
        public Camera mainCamera;
        public Camera[] mirrorCameras; // Left wing, right wing, rear-view mirror RenderTexture cameras

        [Header("First Person (RHD Driver Seat)")]
        public Transform fppAnchor; // Positioned at right-hand driver eye level inside cabin
        public float fppFov = 64f;
        public float headMotionStrength = 1.0f;
        public bool mirrorsEnabled = true;

        [Header("Hood & Top-Down Parking Cameras")]
        public Vector3 hoodLocalOffset = new Vector3(0f, 1.08f, 0.86f);
        public float topDownHeight = 15.5f;

        [Header("Third Person Follow Camera")]
        public float tppFov = 58f;
        public float defaultDistance = 6f;
        public float minDistance = 2.8f;
        public float maxDistance = 9.5f;
        public float defaultHeight = 1.50f;
        public float lookAtHeight = 1.4f;
        public float followSmoothTime = 7.4f;
        public float orbitSensitivity = 3.2f;

        [Header("Current State")]
        public CameraViewMode currentMode = CameraViewMode.ThirdPerson;

        public event Action<CameraViewMode> OnCameraModeChanged;

        private float _distance;
        private float _orbitYawOffset;
        private float _orbitPitchOffset = 18f;
        private float _currentYaw;
        private float _lastSpeed;
        private Vector3 _fppLocalOffset;
        private bool _fppBaseCaptured;

        private void Awake()
        {
            _distance = defaultDistance;
            if (mainCamera == null) mainCamera = Camera.main;
            if (vehicle != null && inputManager == null)
                inputManager = vehicle.inputManager;
            if (fppAnchor != null)
            {
                _fppLocalOffset = fppAnchor.localPosition;
                _fppBaseCaptured = true;
            }
        }

        private void OnEnable()
        {
            if (inputManager != null)
                inputManager.OnCameraSwitchRequested += ToggleCameraMode;
        }

        private void OnDisable()
        {
            if (inputManager != null)
                inputManager.OnCameraSwitchRequested -= ToggleCameraMode;
        }

        private void Start()
        {
            if (vehicle != null)
                _currentYaw = vehicle.transform.eulerAngles.y;
            ApplyMode(currentMode, true);
        }

        public void ToggleCameraMode()
        {
            CameraViewMode next = currentMode switch
            {
                CameraViewMode.ThirdPerson => CameraViewMode.FirstPerson,
                CameraViewMode.FirstPerson => CameraViewMode.Hood,
                CameraViewMode.Hood => CameraViewMode.TopDown,
                _ => CameraViewMode.ThirdPerson
            };
            ApplyMode(next, false);
        }

        public void SetMirrorsEnabled(bool enabled)
        {
            mirrorsEnabled = enabled;
            if (mirrorCameras != null)
            {
                bool active = enabled && currentMode == CameraViewMode.FirstPerson;
                for (int i = 0; i < mirrorCameras.Length; i++)
                    if (mirrorCameras[i] != null) mirrorCameras[i].enabled = active;
            }
        }

        private Renderer _windshieldRenderer;
        private Material _outerWindshieldMat;
        private Material _innerWindshieldMat;
        private Renderer[] _aPillarRenderers;
        private Material[] _outerAPillarMats;
        private Material _matteAPillarMat;

        public void ConfigureFPPOptics(Material outerGlass, Material innerGlass, Renderer[] aPillars, Material matteAPillar)
        {
            _outerWindshieldMat = outerGlass;
            _innerWindshieldMat = innerGlass;
            _aPillarRenderers = aPillars;
            _matteAPillarMat = matteAPillar;
            if (aPillars != null)
            {
                _outerAPillarMats = new Material[aPillars.Length];
                for (int i = 0; i < aPillars.Length; i++)
                    if (aPillars[i] != null) _outerAPillarMats[i] = aPillars[i].sharedMaterial;
            }
            ApplyFPPOptics(currentMode == CameraViewMode.FirstPerson);
        }

        private void ApplyFPPOptics(bool isFpp)
        {
            if (_windshieldRenderer == null && vehicle != null)
            {
                var ws = vehicle.transform.Find("Body/WindshieldFront");
                if (ws != null) _windshieldRenderer = ws.GetComponent<Renderer>();
            }
            if (_windshieldRenderer != null)
            {
                if (_innerWindshieldMat != null && _outerWindshieldMat != null)
                {
                    _windshieldRenderer.enabled = true;
                    _windshieldRenderer.sharedMaterial = isFpp ? _innerWindshieldMat : _outerWindshieldMat;
                }
                else
                {
                    _windshieldRenderer.enabled = !isFpp;
                }
            }

            if (_aPillarRenderers != null && _outerAPillarMats != null && _matteAPillarMat != null)
            {
                for (int i = 0; i < _aPillarRenderers.Length; i++)
                {
                    if (_aPillarRenderers[i] == null) continue;
                    _aPillarRenderers[i].sharedMaterial = isFpp ? _matteAPillarMat : _outerAPillarMats[i];
                }
            }
        }

        public void ApplyMode(CameraViewMode mode, bool silent = false)
        {
            currentMode = mode;
            if (mainCamera != null)
            {
                mainCamera.fieldOfView = mode == CameraViewMode.FirstPerson ? fppFov
                                       : mode == CameraViewMode.Hood ? 66f
                                       : mode == CameraViewMode.TopDown ? 56f : tppFov;
                mainCamera.nearClipPlane = mode == CameraViewMode.FirstPerson ? 0.08f : 0.2f;
            }

            // Switch between glossy exterior windshield/pillars and matte clear FPP versions!
            ApplyFPPOptics(mode == CameraViewMode.FirstPerson);

            // Mirror cameras only need to render during FPP when enabled
            if (mirrorCameras != null)
            {
                bool enableMirrors = mirrorsEnabled && mode == CameraViewMode.FirstPerson;
                for (int i = 0; i < mirrorCameras.Length; i++)
                {
                    if (mirrorCameras[i] != null)
                        mirrorCameras[i].enabled = enableMirrors;
                }
            }

            if (!silent)
                OnCameraModeChanged?.Invoke(currentMode);
        }

        private void LateUpdate()
        {
            if (vehicle == null || mainCamera == null) return;

            // Smooth hero showcase orbit in Main Menu so the sculpted car & track are clearly visible!
            if (Time.timeScale > 0f && _isShowcaseActive())
            {
                float a = Time.unscaledTime * 0.28f;
                Vector3 center = vehicle.transform.position + Vector3.up * 0.85f;
                Vector3 camPos = center + new Vector3(Mathf.Sin(a) * 6.8f, 2.4f, Mathf.Cos(a) * 6.8f);
                mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, camPos, Time.unscaledDeltaTime * 4f);
                mainCamera.transform.LookAt(center);
                return;
            }

            if (currentMode == CameraViewMode.FirstPerson)
                UpdateFirstPerson(Time.deltaTime);
            else if (currentMode == CameraViewMode.Hood)
                UpdateHoodCamera(Time.deltaTime);
            else if (currentMode == CameraViewMode.TopDown)
                UpdateTopDownCamera(Time.deltaTime);
            else
                UpdateThirdPerson(Time.deltaTime);
        }

        private TestManager _cachedTestManager;
        private bool _isShowcaseActive()
        {
            if (_cachedTestManager == null) _cachedTestManager = FindAnyObjectByType<TestManager>();
            return _cachedTestManager != null && _cachedTestManager.CurrentMode == GameMode.MainMenu;
        }

        private void UpdateHoodCamera(float dt)
        {
            Vector3 desiredPos = vehicle.transform.TransformPoint(hoodLocalOffset);
            Quaternion desiredRot = vehicle.transform.rotation * Quaternion.Euler(4f, 0f, 0f);
            mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, desiredPos, dt * 22f);
            mainCamera.transform.rotation = Quaternion.Slerp(mainCamera.transform.rotation, desiredRot, dt * 22f);
        }

        private void UpdateTopDownCamera(float dt)
        {
            Vector3 desiredPos = vehicle.transform.position + Vector3.up * topDownHeight;
            mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, desiredPos, dt * 10f);
            Quaternion desiredRot = Quaternion.Euler(90f, vehicle.transform.eulerAngles.y, 0f);
            mainCamera.transform.rotation = Quaternion.Slerp(mainCamera.transform.rotation, desiredRot, dt * 10f);
        }

        private void UpdateFirstPerson(float dt)
        {
            if (fppAnchor == null) return;
            if (!_fppBaseCaptured)
            {
                _fppLocalOffset = fppAnchor.localPosition;
                _fppBaseCaptured = true;
            }

            var t = vehicle.Telemetry;
            float speedDelta = t.signedSpeedKmh - _lastSpeed;
            _lastSpeed = t.signedSpeedKmh;

            // Subtle realistic driver head inertia under accel/brake/turn
            float pitchRecoil = Mathf.Clamp(-t.longitudinalAccelMs2 * 0.42f * headMotionStrength, -3.5f, 3.5f);
            float rollLean = Mathf.Clamp(-t.steeringNormalized * Mathf.Clamp01(t.speedKmh / 25f) * 2.2f * headMotionStrength, -2.5f, 2.5f);
            float bobZ = Mathf.Clamp(-speedDelta * 0.008f * headMotionStrength, -0.04f, 0.04f);

            // Allow quick shoulder-check / mirror glance with right mouse drag in FPP
            float glanceYaw = 0f;
            float glancePitch = 0f;
            if (Input.GetMouseButton(1))
            {
                _orbitYawOffset = Mathf.Clamp(_orbitYawOffset + Input.GetAxis("Mouse X") * orbitSensitivity * 1.4f, -85f, 85f);
                _orbitPitchOffset = Mathf.Clamp(_orbitPitchOffset - Input.GetAxis("Mouse Y") * orbitSensitivity, -25f, 25f);
            }
            else
            {
                _orbitYawOffset = Mathf.Lerp(_orbitYawOffset, 0f, dt * 6f);
                _orbitPitchOffset = Mathf.Lerp(_orbitPitchOffset, 0f, dt * 6f);
            }
            glanceYaw = _orbitYawOffset;
            glancePitch = _orbitPitchOffset;

            Vector3 desiredPos = fppAnchor.TransformPoint(new Vector3(0f, 0f, bobZ));
            Quaternion desiredRot = fppAnchor.rotation * Quaternion.Euler(pitchRecoil + glancePitch, glanceYaw, rollLean);

            mainCamera.transform.position = desiredPos;
            mainCamera.transform.rotation = Quaternion.Slerp(mainCamera.transform.rotation, desiredRot, dt * 16f);
        }

        private void UpdateThirdPerson(float dt)
        {
            // Adjustable zoom with scroll wheel
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.001f)
            {
                _distance = Mathf.Clamp(_distance - scroll * 2.8f, minDistance, maxDistance);
            }

            // Optional orbit around car with right mouse drag
            if (Input.GetMouseButton(1))
            {
                _orbitYawOffset += Input.GetAxis("Mouse X") * orbitSensitivity;
                _orbitPitchOffset = Mathf.Clamp(_orbitPitchOffset - Input.GetAxis("Mouse Y") * orbitSensitivity, 2f, 42f);
            }
            else if (vehicle.Telemetry.speedKmh > 4f)
            {
                _orbitYawOffset = Mathf.Lerp(_orbitYawOffset, 0f, dt * 1.4f);
            }

            float targetYaw = vehicle.transform.eulerAngles.y + _orbitYawOffset + vehicle.Telemetry.steeringNormalized * 4.5f;
            _currentYaw = Mathf.LerpAngle(_currentYaw, targetYaw, dt * followSmoothTime);

            // Dynamic NFS-style speed FOV kick for exhilarating sense of speed
            float speedFov = tppFov + Mathf.Clamp01(vehicle.Telemetry.speedKmh / 65f) * 12f;
            mainCamera.fieldOfView = Mathf.Lerp(mainCamera.fieldOfView, speedFov, dt * 4f);

            Quaternion rot = Quaternion.Euler(_orbitPitchOffset, _currentYaw, 0f);
            Vector3 pivot = vehicle.transform.position + Vector3.up * lookAtHeight;
            Vector3 desiredOffset = rot * new Vector3(0f, 0f, -_distance);
            Vector3 desiredPos = pivot + desiredOffset;
            desiredPos.y = Mathf.Max(desiredPos.y, vehicle.transform.position.y + 0.85f);

            // Prevent camera clipping behind compound walls
            if (Physics.Linecast(pivot, desiredPos, out RaycastHit hit, ~(1 << LayerMask.NameToLayer("Ignore Raycast")), QueryTriggerInteraction.Ignore))
            {
                if (!hit.transform.IsChildOf(vehicle.transform))
                    desiredPos = hit.point + hit.normal * 0.35f;
            }

            mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, desiredPos, dt * followSmoothTime * 1.4f);
            mainCamera.transform.LookAt(pivot + vehicle.transform.forward * 5f);
        }

        public void SetCameraDistance(float dist)
        {
            _distance = Mathf.Clamp(dist, minDistance, maxDistance);
        }
    }
}
