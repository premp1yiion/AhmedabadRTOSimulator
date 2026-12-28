using UnityEngine;

namespace AhmedabadRTO
{
    [RequireComponent(typeof(VehicleController))]
    public class VehicleAudioController : MonoBehaviour
    {
        [Range(0f, 1f)]
        public float masterVolume = 0.75f;
        public bool isMuted = false;

        private VehicleController _vehicle;
        private AudioSource _engineSource;
        private AudioSource _tireSource;
        private AudioSource _ambienceSource;
        private AudioSource _hornSource;
        private AudioSource _sfxSource;
        private AudioSource _parkingBeepSource;

        private AudioClip _tickClip;
        private AudioClip _tockClip;
        private AudioClip _gearClip;
        private AudioClip _brakeClip;
        private AudioClip _collisionClip;
        private AudioClip _chimePassClip;
        private AudioClip _chimeWarnClip;
        private AudioClip _parkingBeepClip;
        private AudioClip _seatbeltClip;
        private AudioClip _handbrakeClip;

        private float _lastBrakeAudioTime;
        private float _parkingBeepTimer;
        private float _parkingProximityMeters = 99f;
        private bool _parkingSensorActive;
        private float EffectiveVolume => isMuted ? 0f : masterVolume;

        private void Awake()
        {
            _vehicle = GetComponent<VehicleController>();

            _engineSource = CreateSource("EngineAudio", true, 0.25f);
            _engineSource.clip = ProceduralAudioFactory.CreateEngineLoopClip();
            _engineSource.Play();

            _tireSource = CreateSource("TireAudio", true, 0.0f);
            _tireSource.clip = ProceduralAudioFactory.CreateTireSlipLoopClip();
            _tireSource.Play();

            _ambienceSource = CreateSource("AmbienceAudio", true, 0.14f);
            _ambienceSource.clip = ProceduralAudioFactory.CreateAmbienceLoopClip();
            _ambienceSource.Play();

            _hornSource = CreateSource("HornAudio", true, 0.0f);
            _hornSource.clip = ProceduralAudioFactory.CreateHornLoopClip();
            _hornSource.Play();

            _sfxSource = CreateSource("SfxAudio", false, 0.65f);
            _parkingBeepSource = CreateSource("ParkingSensorAudio", false, 0.45f);

            _tickClip = ProceduralAudioFactory.CreateIndicatorTickClip(true);
            _tockClip = ProceduralAudioFactory.CreateIndicatorTickClip(false);
            _gearClip = ProceduralAudioFactory.CreateGearShiftClip();
            _brakeClip = ProceduralAudioFactory.CreateBrakeSoundClip();
            _collisionClip = ProceduralAudioFactory.CreateCollisionClip();
            _chimePassClip = ProceduralAudioFactory.CreateChimeClip(true);
            _chimeWarnClip = ProceduralAudioFactory.CreateChimeClip(false);
            _parkingBeepClip = ProceduralAudioFactory.CreateParkingBeepClip();
            _seatbeltClip = ProceduralAudioFactory.CreateSeatbeltClickClip();
            _handbrakeClip = ProceduralAudioFactory.CreateHandbrakeRatchetClip();
        }

        private void OnEnable()
        {
            if (_vehicle != null)
            {
                _vehicle.OnGearShifted += HandleGearShift;
                _vehicle.OnIndicatorTick += HandleIndicatorTick;
                _vehicle.OnVehicleCollision += HandleCollision;
                _vehicle.OnSeatbeltToggled += HandleSeatbelt;
                _vehicle.OnEngineStalled += HandleStall;
                _vehicle.OnHandbrakeToggled += HandleHandbrake;
                if (_vehicle.inputManager != null)
                    _vehicle.inputManager.OnMuteToggleRequested += ToggleMute;
            }
        }

        private void OnDisable()
        {
            if (_vehicle != null)
            {
                _vehicle.OnGearShifted -= HandleGearShift;
                _vehicle.OnIndicatorTick -= HandleIndicatorTick;
                _vehicle.OnVehicleCollision -= HandleCollision;
                _vehicle.OnSeatbeltToggled -= HandleSeatbelt;
                _vehicle.OnEngineStalled -= HandleStall;
                _vehicle.OnHandbrakeToggled -= HandleHandbrake;
                if (_vehicle.inputManager != null)
                    _vehicle.inputManager.OnMuteToggleRequested -= ToggleMute;
            }
        }

        private AudioSource CreateSource(string childName, bool loop, float vol)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.loop = loop;
            src.volume = vol * masterVolume;
            src.spatialBlend = 0.25f;
            src.playOnAwake = false;
            return src;
        }

        private void Update()
        {
            if (_vehicle == null) return;
            var t = _vehicle.Telemetry;

            float vol = EffectiveVolume;

            // Engine pitch and load volume
            if (t.engineRunning && !t.engineStalled)
            {
                float rpmNorm = Mathf.InverseLerp(700f, 6000f, t.rpm);
                _engineSource.pitch = Mathf.Lerp(0.75f, 2.35f, rpmNorm);
                float targetVol = Mathf.Lerp(0.16f, 0.42f, rpmNorm * 0.7f + t.throttleInput * 0.3f) * vol;
                _engineSource.volume = Mathf.Lerp(_engineSource.volume, targetVol, Time.deltaTime * 8f);
            }
            else
            {
                _engineSource.volume = Mathf.Lerp(_engineSource.volume, 0f, Time.deltaTime * 10f);
            }

            // Horn loop
            if (_hornSource != null)
            {
                bool horn = _vehicle.inputManager != null && _vehicle.inputManager.HornHeld;
                _hornSource.volume = Mathf.Lerp(_hornSource.volume, horn ? 0.55f * vol : 0f, Time.deltaTime * 28f);
            }

            // Tire slip scrub audio
            float maxSlip = GetMaxWheelSlip();
            float tireVol = Mathf.Clamp01((maxSlip - 0.28f) * 1.8f) * Mathf.Clamp01(t.speedKmh / 12f) * 0.35f * vol;
            _tireSource.volume = Mathf.Lerp(_tireSource.volume, tireVol, Time.deltaTime * 10f);
            _tireSource.pitch = Mathf.Lerp(0.85f, 1.35f, Mathf.Clamp01(t.speedKmh / 45f));

            // Brake hiss when hard braking at speed
            if (t.brakeInput > 0.65f && t.speedKmh > 10f && Time.time - _lastBrakeAudioTime > 0.6f)
            {
                _lastBrakeAudioTime = Time.time;
                _sfxSource.PlayOneShot(_brakeClip, 0.28f * vol);
            }

            // Ambience volume
            _ambienceSource.volume = 0.14f * vol;

            // Parking sensor ultrasonic beep cadence
            UpdateParkingSensorBeep(Time.deltaTime);
        }

        private float GetMaxWheelSlip()
        {
            float max = 0f;
            max = Mathf.Max(max, WheelSlipMagnitude(_vehicle.wheelFL));
            max = Mathf.Max(max, WheelSlipMagnitude(_vehicle.wheelFR));
            max = Mathf.Max(max, WheelSlipMagnitude(_vehicle.wheelRL));
            max = Mathf.Max(max, WheelSlipMagnitude(_vehicle.wheelRR));
            return max;
        }

        private float WheelSlipMagnitude(WheelCollider wc)
        {
            if (wc == null || !wc.GetGroundHit(out WheelHit hit)) return 0f;
            return Mathf.Max(Mathf.Abs(hit.forwardSlip), Mathf.Abs(hit.sidewaysSlip));
        }

        private void UpdateParkingSensorBeep(float dt)
        {
            if (!_parkingSensorActive || _parkingProximityMeters > 1.8f) return;

            float interval = _parkingProximityMeters < 0.35f ? 0.11f :
                             _parkingProximityMeters < 0.70f ? 0.24f :
                             _parkingProximityMeters < 1.20f ? 0.45f : 0.72f;

            _parkingBeepTimer += dt;
            if (_parkingBeepTimer >= interval)
            {
                _parkingBeepTimer = 0f;
                _parkingBeepSource.PlayOneShot(_parkingBeepClip, 0.50f * EffectiveVolume);
            }
        }

        public void SetParkingSensorReading(bool active, float distanceMeters)
        {
            _parkingSensorActive = active;
            _parkingProximityMeters = distanceMeters;
        }

        public void PlayNotificationChime(bool positive)
        {
            if (_sfxSource == null) return;
            _sfxSource.PlayOneShot(positive ? _chimePassClip : _chimeWarnClip, 0.55f * EffectiveVolume);
        }

        public void SetMasterVolume(float volume)
        {
            masterVolume = Mathf.Clamp01(volume);
        }

        public void ToggleMute()
        {
            isMuted = !isMuted;
        }

        private void HandleGearShift() => _sfxSource.PlayOneShot(_gearClip, 0.65f * EffectiveVolume);
        private void HandleIndicatorTick(bool on) => _sfxSource.PlayOneShot(on ? _tickClip : _tockClip, 0.42f * EffectiveVolume);
        private void HandleSeatbelt(bool fastened) => _sfxSource.PlayOneShot(_seatbeltClip != null ? _seatbeltClip : (fastened ? _chimePassClip : _chimeWarnClip), 0.55f * EffectiveVolume);
        private void HandleHandbrake(bool engaged) => _sfxSource.PlayOneShot(_handbrakeClip != null ? _handbrakeClip : _gearClip, engaged ? 0.55f * EffectiveVolume : 0.35f * EffectiveVolume);
        private void HandleStall() => _sfxSource.PlayOneShot(_chimeWarnClip, 0.60f * EffectiveVolume);

        private void HandleCollision(Collision collision)
        {
            float strength = Mathf.Clamp01(collision.relativeVelocity.magnitude / 6f);
            if (strength > 0.08f)
                _sfxSource.PlayOneShot(_collisionClip, Mathf.Lerp(0.25f, 0.9f, strength) * EffectiveVolume);
        }
    }
}
