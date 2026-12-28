using System;
using UnityEngine;

namespace AhmedabadRTO
{
    /// <summary>
    /// Abstraction layer allowing keyboard, gamepad, steering wheel + pedals,
    /// or Unity's New Input System to drive VehicleController cleanly.
    /// </summary>
    public interface IVehicleInputProvider
    {
        float Steering { get; }          // -1 (left) .. +1 (right)
        float Throttle { get; }          // 0 .. 1
        float Brake { get; }             // 0 .. 1
        float Clutch { get; }            // 0 (engaged) .. 1 (pressed/disengaged)
        bool HandbrakeHeld { get; }
        bool ShiftUpPressed { get; }
        bool ShiftDownPressed { get; }
        bool ReverseTogglePressed { get; }
        bool IndicatorLeftPressed { get; }
        bool IndicatorRightPressed { get; }
        bool HazardPressed { get; }
        bool SeatbeltPressed { get; }
        bool IgnitionPressed { get; }
        bool CameraSwitchPressed { get; }
        bool HandbrakeTogglePressed { get; }
        bool HornHeld { get; }
        bool HeadlightTogglePressed { get; }
        bool MuteTogglePressed { get; }
        void Poll(float dt);
    }

    public class KeyboardVehicleInputProvider : IVehicleInputProvider
    {
        public float Steering { get; private set; }
        public float Throttle { get; private set; }
        public float Brake { get; private set; }
        public float Clutch { get; private set; }
        public bool HandbrakeHeld { get; private set; }
        public bool ShiftUpPressed { get; private set; }
        public bool ShiftDownPressed { get; private set; }
        public bool ReverseTogglePressed { get; private set; }
        public bool IndicatorLeftPressed { get; private set; }
        public bool IndicatorRightPressed { get; private set; }
        public bool HazardPressed { get; private set; }
        public bool SeatbeltPressed { get; private set; }
        public bool IgnitionPressed { get; private set; }
        public bool CameraSwitchPressed { get; private set; }
        public bool HandbrakeTogglePressed { get; private set; }
        public bool HornHeld { get; private set; }
        public bool HeadlightTogglePressed { get; private set; }
        public bool MuteTogglePressed { get; private set; }

        public float steerSensitivity = 1.0f;
        public float steerReturnRate = 3.2f;
        public float steerTurnRate = 2.6f;

        public void Poll(float dt)
        {
            float rawSteer = 0f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) rawSteer -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) rawSteer += 1f;

            float rate = Mathf.Abs(rawSteer) > 0.01f ? steerTurnRate * steerSensitivity : steerReturnRate;
            Steering = Mathf.MoveTowards(Steering, rawSteer, rate * dt);

            float rawThrottle = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) ? 1f : 0f;
            float rawBrake = (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) ? 1f : 0f;
            float rawClutch = (Input.GetKey(KeyCode.C) || Input.GetKey(KeyCode.LeftShift)) ? 1f : 0f;

            Throttle = Mathf.MoveTowards(Throttle, rawThrottle, 5.2f * dt);
            Brake = Mathf.MoveTowards(Brake, rawBrake, 6.8f * dt);
            Clutch = Mathf.MoveTowards(Clutch, rawClutch, 6.5f * dt);

            HandbrakeHeld = false;
            HandbrakeTogglePressed = Input.GetKeyDown(KeyCode.Space);
            ShiftUpPressed = Input.GetKeyDown(KeyCode.E);
            ShiftDownPressed = Input.GetKeyDown(KeyCode.Q);
            ReverseTogglePressed = Input.GetKeyDown(KeyCode.R);
            IndicatorLeftPressed = Input.GetKeyDown(KeyCode.Z);
            IndicatorRightPressed = Input.GetKeyDown(KeyCode.X);
            HazardPressed = Input.GetKeyDown(KeyCode.H);
            SeatbeltPressed = Input.GetKeyDown(KeyCode.B);
            IgnitionPressed = Input.GetKeyDown(KeyCode.I);
            CameraSwitchPressed = Input.GetKeyDown(KeyCode.V);
            HornHeld = Input.GetKey(KeyCode.F);
            HeadlightTogglePressed = Input.GetKeyDown(KeyCode.L);
            MuteTogglePressed = Input.GetKeyDown(KeyCode.M);
        }

        public void ResetState()
        {
            Steering = 0f;
            Throttle = 0f;
            Brake = 0f;
            Clutch = 0f;
            HandbrakeHeld = false;
        }
    }

    public class VehicleInputManager : MonoBehaviour
    {
        [Header("Input Settings")]
        [Range(0.4f, 2.0f)]
        public float steeringSensitivity = 1.0f;
        public bool inputEnabled = true;
        public bool useExternalProvider = false;

        private KeyboardVehicleInputProvider _keyboard;
        private IVehicleInputProvider _activeProvider;
        private KeyboardVehicleInputProvider Keyboard => _keyboard ?? (_keyboard = new KeyboardVehicleInputProvider());
        private IVehicleInputProvider ActiveProvider => _activeProvider ?? (_activeProvider = Keyboard);

        public float Steering => inputEnabled ? ActiveProvider.Steering : 0f;
        public float Throttle => inputEnabled ? ActiveProvider.Throttle : 0f;
        public float Brake => inputEnabled ? ActiveProvider.Brake : 0f;
        public float Clutch => inputEnabled ? ActiveProvider.Clutch : 0f;
        public bool HandbrakeHeld => inputEnabled && ActiveProvider.HandbrakeHeld;
        public bool HandbrakeTogglePressed => inputEnabled && ActiveProvider.HandbrakeTogglePressed;
        public bool ShiftUpPressed => inputEnabled && ActiveProvider.ShiftUpPressed;
        public bool ShiftDownPressed => inputEnabled && ActiveProvider.ShiftDownPressed;
        public bool ReverseTogglePressed => inputEnabled && ActiveProvider.ReverseTogglePressed;
        public bool IndicatorLeftPressed => inputEnabled && ActiveProvider.IndicatorLeftPressed;
        public bool IndicatorRightPressed => inputEnabled && ActiveProvider.IndicatorRightPressed;
        public bool HazardPressed => inputEnabled && ActiveProvider.HazardPressed;
        public bool SeatbeltPressed => inputEnabled && ActiveProvider.SeatbeltPressed;
        public bool IgnitionPressed => inputEnabled && ActiveProvider.IgnitionPressed;
        public bool CameraSwitchPressed => ActiveProvider.CameraSwitchPressed;
        public bool HornHeld => inputEnabled && ActiveProvider.HornHeld;
        public bool HeadlightTogglePressed => inputEnabled && ActiveProvider.HeadlightTogglePressed;
        public bool MuteTogglePressed => ActiveProvider.MuteTogglePressed;

        public event Action OnCameraSwitchRequested;
        public event Action OnMuteToggleRequested;

        private void Awake()
        {
            _activeProvider = Keyboard;
        }

        public void ResetInputs()
        {
            if (_keyboard != null)
                _keyboard.ResetState();
        }

        public void SetExternalInputProvider(IVehicleInputProvider provider)
        {
            if (provider != null)
            {
                _activeProvider = provider;
                useExternalProvider = true;
            }
            else
            {
                _activeProvider = Keyboard;
                useExternalProvider = false;
            }
        }

        private void Update()
        {
            if (RTOChatbotController.IsInputFocused)
            {
                Keyboard.ResetState();
                return;
            }

            if (!useExternalProvider)
            {
                Keyboard.steerSensitivity = steeringSensitivity;
            }

            ActiveProvider.Poll(Time.unscaledDeltaTime);

            if (CameraSwitchPressed)
            {
                OnCameraSwitchRequested?.Invoke();
            }
            if (MuteTogglePressed)
            {
                OnMuteToggleRequested?.Invoke();
            }
        }

        public void SetInputEnabled(bool enabled)
        {
            inputEnabled = enabled;
        }
    }
}
