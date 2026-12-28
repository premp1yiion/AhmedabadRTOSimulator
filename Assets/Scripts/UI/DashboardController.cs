using UnityEngine;
using UnityEngine.UI;

namespace AhmedabadRTO
{
    public class DashboardController : MonoBehaviour
    {
        public VehicleController vehicle;

        [Header("3D FPP Instrument Needles")]
        public Transform speedNeedle; // Rotates around local Z from +130 deg (0 km/h) to -130 deg (160 km/h)
        public Transform rpmNeedle;   // Rotates around local Z from +130 deg (0 RPM) to -130 deg (7000 RPM)
        public Transform fuelNeedle;  // Optional fuel gauge needle (0 = empty, 1 = full)
        public Image fuelBarFill;     // Optional digital fuel bar fill (0..1)
        public Text clusterGearText;
        public Text clusterSpeedText;

        [Header("3D Interior Controls")]
        public Transform handbrakeLever;
        public Transform wiperLeft;
        public Transform wiperRight;
        public Light cabinDomeLight;

        [Header("3D Warning Lamp Renderers")]
        public Renderer seatbeltLamp;
        public Renderer handbrakeLamp;
        public Renderer leftBlinkLamp;
        public Renderer rightBlinkLamp;
        public Renderer stallLamp;

        [Header("Simulated Fuel Level (Visual Only)")]
        [Range(0f, 1f)] public float fuelLevel01 = 0.78f;

        private MaterialPropertyBlock _mpb;
        private float _blinkTimer;
        private bool _blinkOn;
        private float _handbrakeAngle;
        private float _wiperPhase;
        private bool _wipersActive;
        private Quaternion _hbBaseRot = Quaternion.identity;
        private Quaternion _wiperLBaseRot = Quaternion.identity;
        private Quaternion _wiperRBaseRot = Quaternion.identity;
        private bool _basesCaptured;
        private float _lastDist;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            EnsureLampKeywords();
        }

        private void Start()
        {
            CaptureControlBases();
            if (vehicle != null) _lastDist = vehicle.TotalDistanceDrivenMeters;
        }

        public void EnsureLampKeywords()
        {
            Renderer[] lamps = { seatbeltLamp, handbrakeLamp, leftBlinkLamp, rightBlinkLamp, stallLamp };
            for (int i = 0; i < lamps.Length; i++)
            {
                if (lamps[i] == null || lamps[i].sharedMaterial == null) continue;
                lamps[i].sharedMaterial.EnableKeyword("_EMISSION");
            }
        }

        public void CaptureControlBases()
        {
            if (handbrakeLever != null) _hbBaseRot = handbrakeLever.localRotation;
            if (wiperLeft != null) _wiperLBaseRot = wiperLeft.localRotation;
            if (wiperRight != null) _wiperRBaseRot = wiperRight.localRotation;
            _basesCaptured = true;
        }

        private void Update()
        {
            if (vehicle == null) return;
            if (!_basesCaptured) CaptureControlBases();

            var t = vehicle.Telemetry;

            // Gentle visual-only fuel consumption over driven distance (never affects physics/rules)
            float dDist = Mathf.Max(0f, vehicle.TotalDistanceDrivenMeters - _lastDist);
            _lastDist = vehicle.TotalDistanceDrivenMeters;
            if (dDist > 0f && dDist < 5f)
                fuelLevel01 = Mathf.Max(0.12f, fuelLevel01 - dDist * 0.000018f);

            if (speedNeedle != null)
            {
                float speedFrac = Mathf.Clamp01(t.speedKmh / 160f);
                float angle = Mathf.Lerp(130f, -130f, speedFrac);
                speedNeedle.localRotation = Quaternion.Slerp(speedNeedle.localRotation, Quaternion.Euler(0f, 0f, angle), Time.deltaTime * 14f);
            }

            if (rpmNeedle != null)
            {
                float rpmFrac = Mathf.Clamp01(t.rpm / 7000f);
                float angle = Mathf.Lerp(130f, -130f, rpmFrac);
                rpmNeedle.localRotation = Quaternion.Slerp(rpmNeedle.localRotation, Quaternion.Euler(0f, 0f, angle), Time.deltaTime * 16f);
            }

            if (fuelNeedle != null)
            {
                float angle = Mathf.Lerp(55f, -55f, fuelLevel01);
                fuelNeedle.localRotation = Quaternion.Euler(0f, 0f, angle);
            }

            if (fuelBarFill != null)
            {
                fuelBarFill.fillAmount = fuelLevel01;
                fuelBarFill.color = fuelLevel01 < 0.2f
                    ? new Color(1f, 0.28f, 0.16f)
                    : new Color(0.28f, 0.86f, 0.96f);
            }

            if (clusterGearText != null)
                clusterGearText.text = t.gear == -1 ? "R" : (t.gear == 0 ? "N" : t.gear.ToString());

            if (clusterSpeedText != null)
                clusterSpeedText.text = $"{Mathf.RoundToInt(t.speedKmh)}";

            // Smooth animated handbrake lever linked to real handbrakeEngaged state
            if (handbrakeLever != null)
            {
                float target = t.handbrakeEngaged ? -28f : 0f;
                _handbrakeAngle = Mathf.Lerp(_handbrakeAngle, target, Time.deltaTime * 12f);
                handbrakeLever.localRotation = _hbBaseRot * Quaternion.Euler(_handbrakeAngle, 0f, 0f);
            }

            // Optional windshield wiper toggle [K]
            if (Input.GetKeyDown(KeyCode.K))
                _wipersActive = !_wipersActive;

            if (wiperLeft != null || wiperRight != null)
            {
                float targetSweep = 0f;
                if (_wipersActive)
                {
                    _wiperPhase += Time.deltaTime * 3.1f;
                    targetSweep = (Mathf.Sin(_wiperPhase) * 0.5f + 0.5f) * 62f;
                }
                else
                {
                    _wiperPhase = 0f;
                }
                if (wiperLeft != null)
                    wiperLeft.localRotation = Quaternion.Slerp(wiperLeft.localRotation, _wiperLBaseRot * Quaternion.Euler(0f, 0f, targetSweep), Time.deltaTime * 10f);
                if (wiperRight != null)
                    wiperRight.localRotation = Quaternion.Slerp(wiperRight.localRotation, _wiperRBaseRot * Quaternion.Euler(0f, 0f, targetSweep), Time.deltaTime * 10f);
            }

            // Soft interior lighting automatically matching Day / Sunset / Night
            if (cabinDomeLight != null)
            {
                LightingPreset preset = SettingsManager.Lighting;
                if (preset == LightingPreset.AfternoonSun)
                {
                    cabinDomeLight.color = new Color(0.86f, 0.92f, 1.0f);
                    cabinDomeLight.intensity = 0.25f;
                }
                else if (preset == LightingPreset.GoldenDusk)
                {
                    cabinDomeLight.color = new Color(1.0f, 0.78f, 0.52f);
                    cabinDomeLight.intensity = 0.62f;
                }
                else
                {
                    cabinDomeLight.color = new Color(1.0f, 0.84f, 0.62f);
                    cabinDomeLight.intensity = 0.95f;
                }
            }

            _blinkTimer += Time.deltaTime;
            if (_blinkTimer >= 0.42f)
            {
                _blinkTimer = 0f;
                _blinkOn = !_blinkOn;
            }

            SetLamp(seatbeltLamp, !t.seatbeltFastened, new Color(1f, 0.16f, 0.12f));
            SetLamp(handbrakeLamp, t.handbrakeEngaged, new Color(1f, 0.20f, 0.10f));
            SetLamp(stallLamp, t.engineStalled || !t.engineRunning, new Color(1f, 0.58f, 0.08f));

            bool leftOn = _blinkOn && (t.indicator == IndicatorState.Left || t.indicator == IndicatorState.Hazard);
            bool rightOn = _blinkOn && (t.indicator == IndicatorState.Right || t.indicator == IndicatorState.Hazard);
            SetLamp(leftBlinkLamp, leftOn, new Color(0.16f, 0.96f, 0.34f));
            SetLamp(rightBlinkLamp, rightOn, new Color(0.16f, 0.96f, 0.34f));
        }

        private void SetLamp(Renderer r, bool active, Color col)
        {
            if (r == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor", active ? col : new Color(0.10f, 0.11f, 0.13f));
            _mpb.SetColor("_EmissionColor", active ? col * 2.8f : Color.black);
            r.SetPropertyBlock(_mpb);
        }
    }
}
