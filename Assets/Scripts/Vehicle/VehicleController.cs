using System;
using UnityEngine;

namespace AhmedabadRTO
{
    [RequireComponent(typeof(Rigidbody))]
    public class VehicleController : MonoBehaviour
    {
        [Header("References")]
        public VehicleInputManager inputManager;
        public WheelCollider wheelFL;
        public WheelCollider wheelFR;
        public WheelCollider wheelRL;
        public WheelCollider wheelRR;

        public Transform meshFL;
        public Transform meshFR;
        public Transform meshRL;
        public Transform meshRR;

        [Header("Interior Visuals (FPP)")]
        public Transform steeringWheelTransform;
        public Transform clutchPedalTransform;
        public Transform brakePedalTransform;
        public Transform accelPedalTransform;
        public Transform gearStickTransform;

        [Header("Lights & Indicators")]
        public Renderer[] leftIndicatorRenderers;
        public Renderer[] rightIndicatorRenderers;
        public Renderer[] brakeLightRenderers;
        public Renderer[] reverseLightRenderers;
        public Renderer[] headlightRenderers;
        public Light headlightLeft;
        public Light headlightRight;

        [Header("Indian Compact Hatchback Specs (Swift/i20 Class — Balanced Real Physics)")]
        public float vehicleMassKg = 960f;
        public Vector3 centerOfMassOffset = new Vector3(0f, -0.34f, 0.10f);
        public float maxMotorTorqueNm = 118f; // Real 1.2L NA petrol torque (0-60 km/h ~5.5s, calm & realistic)
        public float drivetrainEfficiency = 0.56f; // Balanced real-world feel (climbs 1:5 slope cleanly without rocket surge)
        public float maxWheelTorquePerWheel = 620f; // Smooth traction cap (4065 N max vs 1733 N slope gravity)
        public float antiRollStiffness = 9500f; // Front/rear anti-roll bar for flat cornering
        public float maxBrakeTorqueNm = 2200f;
        public float handbrakeTorqueNm = 3200f;
        public float maxSteerAngleLowSpeed = 35f;
        public float maxSteerAngleHighSpeed = 16f;
        public float steerSpeedFadeKmh = 48f;
        public float steeringWheelLockToLockDeg = 900f;
        public float engineIdleRpm = 800f;
        public float engineRedlineRpm = 6200f;
        public float finalDriveRatio = 4.10f;
        public float wheelRadiusMeters = 0.305f;
        public float engineBrakeStrength = 52f;
        public float stallRpmThreshold = 420f;

        [Header("Vehicle Variant Metadata (Multi-Car Support)")]
        public string vehicleDisplayName = "Compact Hatchback";
        public bool useProceduralUpgrades = true; // Set false on external/Creta prefabs so hatchback upgraders never overwrite them
        public float parkingHalfLength = 1.92f;
        public float parkingHalfWidth = 0.86f;
        public float customChaseDistance = 0f;     // 0 = use CameraSwitcher default
        public float customChaseLookAtHeight = 0f; // 0 = use CameraSwitcher default

        [Header("Transmission Settings")]
        public TransmissionMode transmissionMode = TransmissionMode.ManualAutoClutch;
        // Gear indices: -1 = R, 0 = N, 1..5 = forward gears
        private readonly float[] _forwardGearRatios = { 0f, 3.55f, 1.91f, 1.28f, 0.96f, 0.77f };
        private const float ReverseGearRatio = 3.25f;

        [Header("Runtime State")]
        public int currentGear = 0; // Start in Neutral
        public float currentRpm = 800f;
        public bool handbrakeEngaged = true;
        public bool seatbeltFastened = false;
        public bool engineRunning = true;
        public bool engineStalled = false;
        public bool headlightsOn = false;
        public IndicatorState indicatorState = IndicatorState.Off;

        // Audio Events
        public event Action OnGearShifted;
        public event Action OnEngineStalled;
        public event Action<bool> OnSeatbeltToggled;
        public event Action<bool> OnHandbrakeToggled;
        public event Action<bool> OnIndicatorTick;
        public event Action<Collision> OnVehicleCollision;

        public Rigidbody Rb { get; private set; }
        public VehicleTelemetry Telemetry { get; private set; }
        public float TotalDistanceDrivenMeters { get; private set; }
        public float MaxSpeedRecordedKmh { get; private set; }
        public float ClutchEngagement01 { get; private set; } = 1f;
        public bool IsInClutchBiteZone => transmissionMode == TransmissionMode.ManualWithClutch && ClutchEngagement01 >= 0.30f && ClutchEngagement01 <= 0.72f;

        private Vector3 _lastPosition;
        private float _lastForwardSpeedMs;
        private float _longitudinalAccelMs2;
        private float _indicatorBlinkTimer;
        private bool _indicatorBlinkOn;
        private bool _indicatorArmedForCancel;
        private float _autoReverseHoldTimer;
        private float _stallDebounceTimer;
        private Quaternion _steeringBaseRot;
        private Quaternion _clutchBaseRot;
        private Quaternion _brakeBaseRot;
        private Quaternion _accelBaseRot;
        private bool _visualBasesCaptured;
        private MaterialPropertyBlock _mpb;

        private void Awake()
        {
            Rb = GetComponent<Rigidbody>();
            Rb.mass = vehicleMassKg;
            Rb.centerOfMass = centerOfMassOffset;
            Rb.interpolation = RigidbodyInterpolation.Interpolate;
            Rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Rb.angularDamping = 1.8f;

            if (inputManager == null)
                inputManager = GetComponent<VehicleInputManager>();

            _mpb = new MaterialPropertyBlock();
            _lastPosition = transform.position;
            CaptureVisualBases();
            ConfigureWheelFriction();
        }

        private void CaptureVisualBases()
        {
            if (steeringWheelTransform != null) _steeringBaseRot = steeringWheelTransform.localRotation;
            if (clutchPedalTransform != null) _clutchBaseRot = clutchPedalTransform.localRotation;
            if (brakePedalTransform != null) _brakeBaseRot = brakePedalTransform.localRotation;
            if (accelPedalTransform != null) _accelBaseRot = accelPedalTransform.localRotation;
            _visualBasesCaptured = true;
        }

        private void ConfigureWheelFriction()
        {
            ApplyRealisticTire(wheelFL, true);
            ApplyRealisticTire(wheelFR, true);
            ApplyRealisticTire(wheelRL, false);
            ApplyRealisticTire(wheelRR, false);
        }

        private void ApplyRealisticTire(WheelCollider wc, bool isFront)
        {
            if (wc == null) return;
            var f = wc.forwardFriction;
            f.extremumSlip = 0.25f;
            f.extremumValue = 1.15f;
            f.asymptoteSlip = 0.65f;
            f.asymptoteValue = 0.85f;
            f.stiffness = isFront ? 1.55f : 1.45f;
            wc.forwardFriction = f;

            var s = wc.sidewaysFriction;
            s.extremumSlip = 0.22f;
            s.extremumValue = 1.15f;
            s.asymptoteSlip = 0.55f;
            s.asymptoteValue = 0.88f;
            s.stiffness = isFront ? 1.55f : 1.48f;
            wc.sidewaysFriction = s;

            var spring = wc.suspensionSpring;
            spring.spring = 26000f;
            spring.damper = 3200f;
            spring.targetPosition = 0.45f;
            wc.suspensionSpring = spring;
            wc.suspensionDistance = 0.16f;
            wc.radius = wheelRadiusMeters;
            wc.wheelDampingRate = 0.35f;
        }

        private void Update()
        {
            if (inputManager == null) return;

            HandleDriverSwitches();
            UpdateIndicators(Time.deltaTime);
            UpdateInteriorVisuals();
            UpdateLights();
            UpdateWheelMeshes();
        }

        private void HandleDriverSwitches()
        {
            if (inputManager.SeatbeltPressed)
            {
                seatbeltFastened = !seatbeltFastened;
                OnSeatbeltToggled?.Invoke(seatbeltFastened);
            }

            if (inputManager.HandbrakeTogglePressed)
            {
                handbrakeEngaged = !handbrakeEngaged;
                OnHandbrakeToggled?.Invoke(handbrakeEngaged);
            }

            if (inputManager.HeadlightTogglePressed)
            {
                SetHeadlights(!headlightsOn);
            }

            if (inputManager.IgnitionPressed)
            {
                if (!engineRunning || engineStalled)
                {
                    engineRunning = true;
                    engineStalled = false;
                    currentRpm = engineIdleRpm;
                    _stallDebounceTimer = 0f;
                }
                else
                {
                    engineRunning = false;
                    currentRpm = 0f;
                }
            }

            if (inputManager.IndicatorLeftPressed)
            {
                indicatorState = indicatorState == IndicatorState.Left ? IndicatorState.Off : IndicatorState.Left;
                _indicatorBlinkTimer = 0f;
                _indicatorBlinkOn = indicatorState != IndicatorState.Off;
                _indicatorArmedForCancel = false;
                if (_indicatorBlinkOn) OnIndicatorTick?.Invoke(true);
            }
            if (inputManager.IndicatorRightPressed)
            {
                indicatorState = indicatorState == IndicatorState.Right ? IndicatorState.Off : IndicatorState.Right;
                _indicatorBlinkTimer = 0f;
                _indicatorBlinkOn = indicatorState != IndicatorState.Off;
                _indicatorArmedForCancel = false;
                if (_indicatorBlinkOn) OnIndicatorTick?.Invoke(true);
            }
            if (inputManager.HazardPressed)
            {
                indicatorState = indicatorState == IndicatorState.Hazard ? IndicatorState.Off : IndicatorState.Hazard;
                _indicatorBlinkTimer = 0f;
                _indicatorBlinkOn = indicatorState != IndicatorState.Off;
                _indicatorArmedForCancel = false;
            }

            HandleGearInputs();
        }

        private void HandleGearInputs()
        {
            float speedKmh = Rb.linearVelocity.magnitude * 3.6f;
            bool clutchReady = transmissionMode != TransmissionMode.ManualWithClutch || inputManager.Clutch > 0.55f || speedKmh < 1.5f;

            if (inputManager.ReverseTogglePressed && speedKmh < 6f)
            {
                if (clutchReady)
                {
                    currentGear = currentGear == -1 ? 1 : -1;
                    OnGearShifted?.Invoke();
                }
                return;
            }

            if (transmissionMode == TransmissionMode.Automatic)
            {
                if (inputManager.ShiftUpPressed && currentGear < 1)
                {
                    currentGear++;
                    OnGearShifted?.Invoke();
                }
                else if (inputManager.ShiftDownPressed && currentGear > -1)
                {
                    currentGear--;
                    OnGearShifted?.Invoke();
                }
                return;
            }

            if (inputManager.ShiftUpPressed && currentGear < 5 && clutchReady)
            {
                currentGear++;
                OnGearShifted?.Invoke();
            }
            else if (inputManager.ShiftDownPressed && currentGear > -1 && clutchReady)
            {
                if (currentGear == 0 && speedKmh > 6f) return;
                currentGear--;
                OnGearShifted?.Invoke();
            }
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            float steerIn = inputManager != null ? inputManager.Steering : 0f;
            float throttleIn = inputManager != null ? inputManager.Throttle : 0f;
            float brakeIn = inputManager != null ? inputManager.Brake : 0f;
            float clutchIn = (inputManager != null && transmissionMode == TransmissionMode.ManualWithClutch) ? inputManager.Clutch : 0f;

            float forwardSpeedMs = Vector3.Dot(Rb.linearVelocity, transform.forward);
            float absSpeedKmh = Mathf.Abs(forwardSpeedMs) * 3.6f;

            // Automatic transmission smart D/R switching and upshift/downshift
            if (transmissionMode == TransmissionMode.Automatic)
            {
                UpdateAutomaticTransmission(forwardSpeedMs, ref throttleIn, ref brakeIn, dt);
            }

            // Speed-sensitive steering (authentic hatchback turning radius)
            float steerT = Mathf.Clamp01(absSpeedKmh / steerSpeedFadeKmh);
            float maxSteer = Mathf.Lerp(maxSteerAngleLowSpeed, maxSteerAngleHighSpeed, steerT);
            float targetSteerAngle = steerIn * maxSteer;
            if (wheelFL != null) wheelFL.steerAngle = targetSteerAngle;
            if (wheelFR != null) wheelFR.steerAngle = targetSteerAngle;

            // Active gear ratio
            float gearRatio = GetActiveGearRatio();
            float wheelRpmAvg = GetDrivenWheelAverageRpm();
            float clutchEngagement = 1f - Mathf.Clamp01(clutchIn);

            // Responsive auto-clutch launch bite (instant hill-start grip on throttle!)
            if (transmissionMode != TransmissionMode.ManualWithClutch && currentGear != 0)
            {
                float creepFactor = Mathf.Clamp01(absSpeedKmh / 5.5f);
                clutchEngagement = Mathf.Lerp(0.68f, 1f, Mathf.Max(creepFactor, throttleIn));
            }
            ClutchEngagement01 = clutchEngagement;

            // Engine RPM calculation
            float targetRpm = engineIdleRpm;
            if (engineRunning && !engineStalled)
            {
                float roadRpm = Mathf.Abs(wheelRpmAvg) * Mathf.Abs(gearRatio) * finalDriveRatio;
                float freeRevRpm = engineIdleRpm + throttleIn * (engineRedlineRpm - engineIdleRpm);
                if (currentGear == 0)
                {
                    targetRpm = freeRevRpm;
                }
                else
                {
                    targetRpm = Mathf.Lerp(freeRevRpm, Mathf.Max(engineIdleRpm * 0.65f, roadRpm), clutchEngagement * 0.85f);
                    // Gentle idle creep torque assist in Automatic / AutoClutch modes
                    if (throttleIn < 0.05f && brakeIn < 0.05f && !handbrakeEngaged && transmissionMode == TransmissionMode.Automatic)
                        targetRpm = Mathf.Max(targetRpm, 980f);
                }
                currentRpm = Mathf.Lerp(currentRpm, Mathf.Clamp(targetRpm, 0f, engineRedlineRpm + 200f), dt * 12f);
            }
            else
            {
                currentRpm = Mathf.MoveTowards(currentRpm, 0f, dt * 1800f);
            }

            // Realistic manual stall check when clutch is released at very low speed/throttle
            if (transmissionMode == TransmissionMode.ManualWithClutch && engineRunning && !engineStalled && currentGear != 0)
            {
                bool overloaded = clutchEngagement > 0.78f && absSpeedKmh < 3.5f && throttleIn < 0.12f && brakeIn > 0.28f;
                bool lowBite = clutchEngagement > 0.88f && absSpeedKmh < 2.2f && throttleIn < 0.08f && !handbrakeEngaged;
                if (overloaded || lowBite || currentRpm < stallRpmThreshold)
                {
                    _stallDebounceTimer += dt;
                    if (_stallDebounceTimer > 0.65f)
                    {
                        engineStalled = true;
                        engineRunning = false;
                        currentRpm = 0f;
                        OnEngineStalled?.Invoke();
                    }
                }
                else
                {
                    _stallDebounceTimer = Mathf.Max(0f, _stallDebounceTimer - dt * 1.5f);
                }
            }
            else
            {
                _stallDebounceTimer = 0f;
            }

            // Motor torque (FWD — Real transaxle efficiency + traction-limited punchy launch!)
            float motorTorquePerWheel = 0f;
            if (engineRunning && !engineStalled && currentGear != 0 && !handbrakeEngaged)
            {
                float engineTorque = EvaluateEngineTorque(currentRpm);
                // Progressive throttle curve: buttery precision at low RTO speeds, confident pull uphill
                float smoothThrottle = Mathf.Pow(Mathf.Clamp01(throttleIn), 1.35f);
                float effectiveThrottle = smoothThrottle;

                // Gentle idle creep on flat ground when Auto/AutoClutch and off brake
                if (transmissionMode != TransmissionMode.ManualWithClutch && throttleIn < 0.05f && brakeIn < 0.05f && absSpeedKmh < 6.5f)
                {
                    effectiveThrottle = 0.20f;
                }

                float directionSign = currentGear < 0 ? -1f : 1f;
                float driveTorque = engineTorque * Mathf.Abs(gearRatio) * finalDriveRatio * drivetrainEfficiency * clutchEngagement * effectiveThrottle;
                motorTorquePerWheel = Mathf.Clamp(driveTorque * 0.5f, 0f, maxWheelTorquePerWheel) * directionSign;

                // Realistic engine braking when off throttle in gear
                if (throttleIn < 0.05f && absSpeedKmh > 2.5f && clutchEngagement > 0.4f)
                {
                    float eb = engineBrakeStrength * Mathf.Abs(gearRatio) * clutchEngagement;
                    if (wheelFL != null) wheelFL.brakeTorque = Mathf.Max(brakeIn * maxBrakeTorqueNm * 0.68f, eb);
                    if (wheelFR != null) wheelFR.brakeTorque = Mathf.Max(brakeIn * maxBrakeTorqueNm * 0.68f, eb);
                }
                else
                {
                    if (wheelFL != null) wheelFL.brakeTorque = brakeIn * maxBrakeTorqueNm * 0.68f;
                    if (wheelFR != null) wheelFR.brakeTorque = brakeIn * maxBrakeTorqueNm * 0.68f;
                }
            }
            else
            {
                float frontBrake = brakeIn * maxBrakeTorqueNm * 0.68f;
                if (wheelFL != null) wheelFL.brakeTorque = frontBrake;
                if (wheelFR != null) wheelFR.brakeTorque = frontBrake;
            }

            if (wheelFL != null) wheelFL.motorTorque = motorTorquePerWheel;
            if (wheelFR != null) wheelFR.motorTorque = motorTorquePerWheel;

            // Rear wheels: service brake + handbrake
            float rearBrake = brakeIn * maxBrakeTorqueNm * 0.32f;
            if (handbrakeEngaged) rearBrake = Mathf.Max(rearBrake, handbrakeTorqueNm);
            if (wheelRL != null) wheelRL.brakeTorque = rearBrake;
            if (wheelRR != null) wheelRR.brakeTorque = rearBrake;

            // Real front & rear anti-roll bars for flat, planted cornering
            ApplyAntiRollBar(wheelFL, wheelFR);
            ApplyAntiRollBar(wheelRL, wheelRR);

            // Real aerodynamic drag (0.5 * rho * Cd * A * v^2) + rolling resistance (Crr * m * g)
            float speedMs = Rb.linearVelocity.magnitude;
            if (speedMs > 0.05f)
            {
                float aeroDrag = 0.5f * 1.225f * 0.31f * 2.18f * speedMs * speedMs;
                float rollingRes = 0.015f * vehicleMassKg * 9.81f;
                Rb.AddForce(-Rb.linearVelocity.normalized * (aeroDrag + rollingRes));
            }

            // Keep distance & telemetry updated
            float deltaDist = Vector3.Distance(transform.position, _lastPosition);
            if (deltaDist < 5f) TotalDistanceDrivenMeters += deltaDist;
            _lastPosition = transform.position;

            float rawAccel = (forwardSpeedMs - _lastForwardSpeedMs) / dt;
            _longitudinalAccelMs2 = Mathf.Lerp(_longitudinalAccelMs2, rawAccel, dt * 8f);
            _lastForwardSpeedMs = forwardSpeedMs;

            float speedKmhNow = Rb.linearVelocity.magnitude * 3.6f;
            if (speedKmhNow > MaxSpeedRecordedKmh) MaxSpeedRecordedKmh = speedKmhNow;

            bool grounded = (wheelFL != null && wheelFL.isGrounded) || (wheelFR != null && wheelFR.isGrounded) ||
                            (wheelRL != null && wheelRL.isGrounded) || (wheelRR != null && wheelRR.isGrounded);
            float slopeDeg = Vector3.Angle(transform.up, Vector3.up) * Mathf.Sign(transform.forward.y);

            Telemetry = new VehicleTelemetry
            {
                speedKmh = speedKmhNow,
                signedSpeedKmh = forwardSpeedMs * 3.6f,
                rpm = currentRpm,
                gear = currentGear,
                steeringAngleDeg = targetSteerAngle,
                steeringNormalized = steerIn,
                throttleInput = throttleIn,
                brakeInput = brakeIn,
                clutchInput = clutchIn,
                handbrakeEngaged = handbrakeEngaged,
                seatbeltFastened = seatbeltFastened,
                engineRunning = engineRunning,
                engineStalled = engineStalled,
                isGrounded = grounded,
                slopeAngleDeg = slopeDeg,
                longitudinalAccelMs2 = _longitudinalAccelMs2,
                indicator = indicatorState,
                position = transform.position,
                velocity = Rb.linearVelocity
            };
        }

        private void UpdateAutomaticTransmission(float forwardSpeedMs, ref float throttleIn, ref float brakeIn, float dt)
        {
            float absSpeedKmh = Mathf.Abs(forwardSpeedMs) * 3.6f;

            // Swap pedals naturally while in Reverse so W reverses OR S reverses smoothly after stopping
            if (currentGear == 0)
            {
                if (throttleIn > 0.1f && !handbrakeEngaged)
                {
                    currentGear = 1;
                    OnGearShifted?.Invoke();
                }
            }
            else if (currentGear > 0)
            {
                if (absSpeedKmh < 0.8f && brakeIn > 0.2f && throttleIn < 0.05f && !handbrakeEngaged)
                {
                    _autoReverseHoldTimer += dt;
                    if (_autoReverseHoldTimer > 0.55f)
                    {
                        currentGear = -1;
                        _autoReverseHoldTimer = 0f;
                        OnGearShifted?.Invoke();
                    }
                }
                else
                {
                    _autoReverseHoldTimer = 0f;
                }

                // Smooth upshift / downshift for 1..5
                if (currentGear >= 1)
                {
                    if (currentRpm > 3400f && currentGear < 5 && absSpeedKmh > currentGear * 14f)
                    {
                        currentGear++;
                        OnGearShifted?.Invoke();
                    }
                    else if (currentRpm < 1350f && currentGear > 1 && absSpeedKmh < (currentGear - 1) * 12f)
                    {
                        currentGear--;
                        OnGearShifted?.Invoke();
                    }
                }
            }
            else if (currentGear == -1)
            {
                // In Automatic mode, W applies brake / shifts back to D; S reverses
                float userW = throttleIn;
                float userS = brakeIn;
                if (userS > 0.05f && userW < 0.05f)
                {
                    throttleIn = userS;
                    brakeIn = 0f;
                }
                else if (userW > 0.05f && absSpeedKmh < 1.0f)
                {
                    currentGear = 1;
                    throttleIn = userW;
                    brakeIn = 0f;
                    OnGearShifted?.Invoke();
                }
                else if (userW > 0.05f)
                {
                    throttleIn = 0f;
                    brakeIn = userW;
                }
            }
        }

        private float GetActiveGearRatio()
        {
            if (currentGear == -1) return ReverseGearRatio;
            if (currentGear >= 1 && currentGear < _forwardGearRatios.Length)
                return _forwardGearRatios[currentGear];
            return 0f;
        }

        private float GetDrivenWheelAverageRpm()
        {
            float sum = 0f;
            int count = 0;
            if (wheelFL != null) { sum += wheelFL.rpm; count++; }
            if (wheelFR != null) { sum += wheelFR.rpm; count++; }
            return count > 0 ? sum / count : 0f;
        }

        private float EvaluateEngineTorque(float rpm)
        {
            // Realistic modern 1.2T / 1.5L hatchback curve: strong low-end launch torque from 1000 RPM!
            float t = Mathf.Clamp01((rpm - 750f) / 5650f);
            float curve = 0.80f + 0.25f * Mathf.Sin(t * Mathf.PI * 0.90f);
            return maxMotorTorqueNm * curve;
        }

        private void ApplyAntiRollBar(WheelCollider left, WheelCollider right)
        {
            if (left == null || right == null) return;
            float travelL = 1f;
            float travelR = 1f;
            bool groundedL = left.GetGroundHit(out WheelHit hitL);
            if (groundedL)
                travelL = (-left.transform.InverseTransformPoint(hitL.point).y - left.radius) / left.suspensionDistance;
            bool groundedR = right.GetGroundHit(out WheelHit hitR);
            if (groundedR)
                travelR = (-right.transform.InverseTransformPoint(hitR.point).y - right.radius) / right.suspensionDistance;

            float antiRollForce = (travelL - travelR) * antiRollStiffness;
            if (groundedL) Rb.AddForceAtPosition(left.transform.up * -antiRollForce, left.transform.position);
            if (groundedR) Rb.AddForceAtPosition(right.transform.up * antiRollForce, right.transform.position);
        }

        private void UpdateIndicators(float dt)
        {
            if (indicatorState == IndicatorState.Off)
            {
                _indicatorBlinkOn = false;
                _indicatorBlinkTimer = 0f;
                return;
            }

            _indicatorBlinkTimer += dt;
            if (_indicatorBlinkTimer >= 0.42f)
            {
                _indicatorBlinkTimer = 0f;
                _indicatorBlinkOn = !_indicatorBlinkOn;
                OnIndicatorTick?.Invoke(_indicatorBlinkOn);
            }

            // Realistic auto-cancel when steering returns past center after turning (skip during slow parking corrections)
            if (inputManager != null && indicatorState != IndicatorState.Hazard && Telemetry.speedKmh > 6f)
            {
                float steer = inputManager.Steering;
                if (indicatorState == IndicatorState.Left && steer < -0.35f) _indicatorArmedForCancel = true;
                if (indicatorState == IndicatorState.Right && steer > 0.35f) _indicatorArmedForCancel = true;
                if (_indicatorArmedForCancel && Mathf.Abs(steer) < 0.08f)
                {
                    indicatorState = IndicatorState.Off;
                    _indicatorArmedForCancel = false;
                    _indicatorBlinkOn = false;
                }
            }
        }

        private void UpdateInteriorVisuals()
        {
            if (!_visualBasesCaptured) CaptureVisualBases();
            if (inputManager == null) return;

            if (steeringWheelTransform != null)
            {
                float visualSteerDeg = inputManager.Steering * (steeringWheelLockToLockDeg * 0.5f);
                steeringWheelTransform.localRotation = _steeringBaseRot * Quaternion.Euler(0f, 0f, -visualSteerDeg);
            }
            if (clutchPedalTransform != null)
            {
                clutchPedalTransform.localRotation = _clutchBaseRot * Quaternion.Euler(inputManager.Clutch * 24f, 0f, 0f);
            }
            if (brakePedalTransform != null)
            {
                brakePedalTransform.localRotation = _brakeBaseRot * Quaternion.Euler(inputManager.Brake * 22f, 0f, 0f);
            }
            if (accelPedalTransform != null)
            {
                accelPedalTransform.localRotation = _accelBaseRot * Quaternion.Euler(inputManager.Throttle * 24f, 0f, 0f);
            }
            if (gearStickTransform != null)
            {
                float pitch = currentGear == -1 ? 14f : (currentGear == 1 || currentGear == 3 || currentGear == 5 ? -14f : (currentGear == 0 ? 0f : 14f));
                float roll = currentGear == -1 || currentGear == 5 ? -12f : (currentGear == 1 || currentGear == 2 ? 12f : 0f);
                gearStickTransform.localRotation = Quaternion.Slerp(gearStickTransform.localRotation, Quaternion.Euler(pitch, 0f, roll), Time.deltaTime * 10f);
            }
        }

        private void UpdateLights()
        {
            bool leftOn = _indicatorBlinkOn && (indicatorState == IndicatorState.Left || indicatorState == IndicatorState.Hazard);
            bool rightOn = _indicatorBlinkOn && (indicatorState == IndicatorState.Right || indicatorState == IndicatorState.Hazard);
            bool brakeOn = inputManager != null && (inputManager.Brake > 0.08f || handbrakeEngaged);
            bool revOn = currentGear == -1;

            SetEmissive(leftIndicatorRenderers, leftOn ? new Color(1f, 0.54f, 0.04f) * 4.2f : Color.black);
            SetEmissive(rightIndicatorRenderers, rightOn ? new Color(1f, 0.54f, 0.04f) * 4.2f : Color.black);
            SetEmissive(brakeLightRenderers, brakeOn ? new Color(1f, 0.08f, 0.04f) * 4.5f : new Color(1f, 0.09f, 0.05f) * 1.95f);
            SetEmissive(reverseLightRenderers, revOn ? new Color(0.95f, 0.97f, 1f) * 3.4f : Color.black);
            SetEmissive(headlightRenderers, headlightsOn ? new Color(1f, 0.95f, 0.80f) * 4.2f : new Color(0.90f, 0.94f, 1f) * 0.85f);
            if (headlightLeft != null) headlightLeft.enabled = headlightsOn;
            if (headlightRight != null) headlightRight.enabled = headlightsOn;
        }

        public void SetHeadlights(bool on)
        {
            headlightsOn = on;
            if (headlightLeft != null) headlightLeft.enabled = on;
            if (headlightRight != null) headlightRight.enabled = on;
        }

        private void SetEmissive(Renderer[] renderers, Color emission)
        {
            if (renderers == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                renderers[i].GetPropertyBlock(_mpb);
                _mpb.SetColor("_EmissionColor", emission);
                renderers[i].SetPropertyBlock(_mpb);
            }
        }

        private void UpdateWheelMeshes()
        {
            SyncWheel(wheelFL, meshFL);
            SyncWheel(wheelFR, meshFR);
            SyncWheel(wheelRL, meshRL);
            SyncWheel(wheelRR, meshRR);
        }

        private void SyncWheel(WheelCollider col, Transform mesh)
        {
            if (col == null || mesh == null) return;
            col.GetWorldPose(out Vector3 pos, out Quaternion rot);
            mesh.position = pos;
            mesh.rotation = rot;
        }

        private void OnCollisionEnter(Collision collision)
        {
            OnVehicleCollision?.Invoke(collision);
        }

        public void SetTransmissionMode(TransmissionMode mode)
        {
            transmissionMode = mode;
            if (mode == TransmissionMode.Automatic && currentGear == 0)
                currentGear = 1;
            if (engineStalled)
            {
                engineStalled = false;
                engineRunning = true;
            }
        }

        public void ResetVehiclePose(Vector3 position, Quaternion rotation, bool resetStats = false, bool resetDriverSwitches = false)
        {
            if (Rb == null) Rb = GetComponent<Rigidbody>();
            Rb.linearVelocity = Vector3.zero;
            Rb.angularVelocity = Vector3.zero;
            transform.SetPositionAndRotation(position, rotation);
            _lastPosition = position;
            currentGear = transmissionMode == TransmissionMode.Automatic ? 1 : 0;
            handbrakeEngaged = true;
            if (resetDriverSwitches)
            {
                seatbeltFastened = false;
                SetHeadlights(false);
            }
            if (inputManager != null) inputManager.ResetInputs();
            RealismPack.ClearSkidMarks();
            engineRunning = true;
            engineStalled = false;
            currentRpm = engineIdleRpm;
            indicatorState = IndicatorState.Off;
            _indicatorArmedForCancel = false;
            _indicatorBlinkTimer = 0f;
            _indicatorBlinkOn = false;
            _autoReverseHoldTimer = 0f;
            _lastForwardSpeedMs = 0f;
            _longitudinalAccelMs2 = 0f;
            _stallDebounceTimer = 0f;
            if (resetStats)
            {
                TotalDistanceDrivenMeters = 0f;
                MaxSpeedRecordedKmh = 0f;
            }
            if (wheelFL != null) { wheelFL.motorTorque = 0f; wheelFL.brakeTorque = 0f; wheelFL.steerAngle = 0f; }
            if (wheelFR != null) { wheelFR.motorTorque = 0f; wheelFR.brakeTorque = 0f; wheelFR.steerAngle = 0f; }
            if (wheelRL != null) { wheelRL.brakeTorque = handbrakeTorqueNm; }
            if (wheelRR != null) { wheelRR.brakeTorque = handbrakeTorqueNm; }
            Telemetry = new VehicleTelemetry
            {
                rpm = currentRpm,
                gear = currentGear,
                handbrakeEngaged = handbrakeEngaged,
                seatbeltFastened = seatbeltFastened,
                engineRunning = engineRunning,
                indicator = indicatorState,
                position = position
            };
            Physics.SyncTransforms();
        }
    }
}
