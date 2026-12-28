using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AhmedabadRTO
{
    public class UIManager : MonoBehaviour
    {
        [Header("Core Managers")]
        public TestManager testManager;
        public TestEvaluator testEvaluator;
        public ViolationManager violationManager;
        public ResultsManager resultsManager;
        public VehicleController vehicle;
        public VehicleAudioController vehicleAudio;
        public VehicleInputManager inputManager;
        public CameraSwitcher cameraSwitcher;

        [Header("Top-Level Panels")]
        public GameObject mainMenuPanel;
        public GameObject hudPanel;
        public GameObject pausePanel;
        public GameObject settingsPanel;
        public GameObject resultsPanel;

        [Header("HUD Elements")]
        public Text speedText;
        public Text gearText;
        public Text rpmText;
        public Text modeBadgeText;
        public Text timerText;
        public Text stageTitleText;
        public Text stageInstructionText;
        public Text violationCountText;
        public Text seatbeltStatusText;
        public Image seatbeltBadge;
        public Text handbrakeStatusText;
        public Text leftIndicatorText;
        public Text rightIndicatorText;
        public Text cameraButtonText;
        public Text feedbackToastText;
        public Image feedbackToastBg;
        public GameObject practiceControlsBar;
        public Image clutchBarFill;
        public Image brakeBarFill;
        public Image accelBarFill;
        public Image[] stageProgressPills;
        public Text muteButtonText;
        public Text bestScoreText;
        public Text slopeGradeText;
        public Text nextActionText;
        public Image nextActionBg;
        public SlopeEvaluator activeSlopeEvaluator;
        public ParkingEvaluator activeParkingEvaluator;

        [Header("Settings Controls")]
        public Dropdown transmissionDropdown;
        public Dropdown lightingDropdown;
        public Slider volumeSlider;
        public Slider steerSensSlider;
        public Toggle mirrorToggle;
        public Toggle strictRollbackToggle;
        public SlopeEvaluator slopeEvaluator;
        public EnvironmentLifeController environmentLife;

        [Header("Results Elements")]
        public Text resultOutcomeTitle;
        public Image resultBannerImage;
        public Text resultSummaryText;
        public Text resultDetailsText;
        public Text resultSuggestionsText;

        [Header("Minimap (Optional)")]
        public RectTransform minimapArea;
        public RectTransform minimapCarDot;
        public RectTransform minimapTargetDot;
        public Rect mapWorldBounds = new Rect(-74f, -56f, 148f, 112f);

        private float _toastTimer;
        private readonly List<GameObject> _violationPins = new List<GameObject>();
        private Font _uiFont;
        private bool _previousMenuBeforeSettings;

        private void Awake()
        {
            _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_uiFont == null)
                _uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        private void OnEnable()
        {
            if (testManager != null)
            {
                testManager.OnModeChanged += HandleModeChanged;
                testManager.OnStageChanged += HandleStageChanged;
                testManager.OnTestEnded += HandleTestEnded;
                testManager.OnPauseChanged += HandlePauseChanged;
            }
            if (testEvaluator != null)
                testEvaluator.OnLiveFeedback += ShowToast;
            if (violationManager != null)
                violationManager.OnViolationRecorded += HandleViolationPin;
            if (cameraSwitcher != null)
                cameraSwitcher.OnCameraModeChanged += HandleCameraChanged;
        }

        private void OnDisable()
        {
            if (testManager != null)
            {
                testManager.OnModeChanged -= HandleModeChanged;
                testManager.OnStageChanged -= HandleStageChanged;
                testManager.OnTestEnded -= HandleTestEnded;
                testManager.OnPauseChanged -= HandlePauseChanged;
            }
            if (testEvaluator != null)
                testEvaluator.OnLiveFeedback -= ShowToast;
            if (violationManager != null)
                violationManager.OnViolationRecorded -= HandleViolationPin;
            if (cameraSwitcher != null)
                cameraSwitcher.OnCameraModeChanged -= HandleCameraChanged;
        }

        private void Start()
        {
            ApplySavedSettings();
            WireSettingsListeners();
            EnsureAIChatbot();
            SyncPanelsForMode(testManager != null ? testManager.CurrentMode : GameMode.MainMenu);
            if (cameraSwitcher != null) HandleCameraChanged(cameraSwitcher.currentMode);
            RefreshBestScoreText();
        }

        private void EnsureAIChatbot()
        {
            var bot = GetComponent<RTOChatbotController>();
            if (bot == null) bot = gameObject.AddComponent<RTOChatbotController>();
            bot.testManager = testManager;
            bot.vehicle = vehicle;
            bot.violationManager = violationManager;
            bot.testConfig = testManager != null ? testManager.testConfig : null;
        }

        private void ApplySavedSettings()
        {
            SettingsManager.Load();
            if (vehicle != null) vehicle.SetTransmissionMode(SettingsManager.Transmission);
            if (vehicleAudio != null) vehicleAudio.SetMasterVolume(SettingsManager.MasterVolume);
            if (inputManager != null) inputManager.steeringSensitivity = SettingsManager.SteeringSensitivity;
            if (cameraSwitcher != null) cameraSwitcher.SetMirrorsEnabled(SettingsManager.MirrorsEnabled);
            if (slopeEvaluator != null) slopeEvaluator.strictRollbackEnabled = SettingsManager.StrictRollback;
            if (environmentLife != null) environmentLife.ApplyLightingPreset(SettingsManager.Lighting);
        }

        private void RefreshBestScoreText()
        {
            if (bestScoreText == null) return;
            if (SettingsManager.BestPassTimeSeconds > 0f)
                bestScoreText.text = $"BEST PASS: {ResultsManager.FormatTime(SettingsManager.BestPassTimeSeconds)}  ({SettingsManager.BestPenaltyPoints} pts)";
            else
                bestScoreText.text = "BEST PASS: --:--";
        }

        private void WireSettingsListeners()
        {
            if (transmissionDropdown != null)
            {
                transmissionDropdown.onValueChanged.RemoveAllListeners();
                transmissionDropdown.value = vehicle != null ? (int)vehicle.transmissionMode : (int)SettingsManager.Transmission;
                transmissionDropdown.onValueChanged.AddListener(idx =>
                {
                    var mode = (TransmissionMode)idx;
                    SettingsManager.Transmission = mode;
                    SettingsManager.Save();
                    if (vehicle != null) vehicle.SetTransmissionMode(mode);
                });
            }
            if (lightingDropdown != null)
            {
                lightingDropdown.onValueChanged.RemoveAllListeners();
                lightingDropdown.value = (int)SettingsManager.Lighting;
                lightingDropdown.onValueChanged.AddListener(idx =>
                {
                    var preset = (LightingPreset)idx;
                    SettingsManager.Lighting = preset;
                    SettingsManager.Save();
                    if (environmentLife != null) environmentLife.ApplyLightingPreset(preset);
                    if (vehicle != null && preset == LightingPreset.NightTest) vehicle.SetHeadlights(true);
                });
            }
            if (volumeSlider != null)
            {
                volumeSlider.onValueChanged.RemoveAllListeners();
                volumeSlider.value = vehicleAudio != null ? vehicleAudio.masterVolume : SettingsManager.MasterVolume;
                volumeSlider.onValueChanged.AddListener(val =>
                {
                    SettingsManager.MasterVolume = val;
                    SettingsManager.Save();
                    if (vehicleAudio != null) vehicleAudio.SetMasterVolume(val);
                });
            }
            if (steerSensSlider != null)
            {
                steerSensSlider.onValueChanged.RemoveAllListeners();
                steerSensSlider.value = inputManager != null ? inputManager.steeringSensitivity : SettingsManager.SteeringSensitivity;
                steerSensSlider.onValueChanged.AddListener(val =>
                {
                    SettingsManager.SteeringSensitivity = val;
                    SettingsManager.Save();
                    if (inputManager != null) inputManager.steeringSensitivity = val;
                });
            }
            if (mirrorToggle != null)
            {
                mirrorToggle.onValueChanged.RemoveAllListeners();
                mirrorToggle.isOn = SettingsManager.MirrorsEnabled;
                mirrorToggle.onValueChanged.AddListener(isOn =>
                {
                    SettingsManager.MirrorsEnabled = isOn;
                    SettingsManager.Save();
                    if (cameraSwitcher != null) cameraSwitcher.SetMirrorsEnabled(isOn);
                });
            }
            if (strictRollbackToggle != null)
            {
                strictRollbackToggle.onValueChanged.RemoveAllListeners();
                strictRollbackToggle.isOn = SettingsManager.StrictRollback;
                strictRollbackToggle.onValueChanged.AddListener(isOn =>
                {
                    SettingsManager.StrictRollback = isOn;
                    SettingsManager.Save();
                    if (slopeEvaluator != null) slopeEvaluator.strictRollbackEnabled = isOn;
                });
            }
        }

        private void Update()
        {
            UpdateHudTelemetry();
            UpdateToastTimer(Time.unscaledDeltaTime);
            UpdateMinimapCar();
        }

        private void UpdateHudTelemetry()
        {
            if (hudPanel == null || !hudPanel.activeSelf || vehicle == null) return;
            var t = vehicle.Telemetry;

            if (speedText != null) speedText.text = $"{Mathf.RoundToInt(t.speedKmh)}";
            if (gearText != null)
                gearText.text = t.gear == -1 ? "R" : (t.gear == 0 ? "N" : $"{t.gear}");
            if (rpmText != null)
                rpmText.text = t.engineStalled ? "STALLED (I)" : $"{Mathf.RoundToInt(t.rpm)} RPM";

            if (timerText != null && testManager != null)
                timerText.text = ResultsManager.FormatTime(testManager.TotalElapsedSeconds);

            if (violationCountText != null && violationManager != null)
            {
                int cnt = violationManager.Records.Count;
                int pts = violationManager.TotalPenaltyPoints;
                violationCountText.text = testManager != null && testManager.CurrentMode == GameMode.Practice
                    ? $"Tips: {cnt}"
                    : $"Faults: {cnt} ({pts} pts)";
            }

            if (seatbeltStatusText != null)
                seatbeltStatusText.text = t.seatbeltFastened ? "BELT ON" : "BELT OFF (B)";
            if (seatbeltBadge != null)
                seatbeltBadge.color = t.seatbeltFastened ? new Color(0.14f, 0.56f, 0.28f, 0.9f) : new Color(0.75f, 0.16f, 0.14f, 0.92f);

            if (handbrakeStatusText != null)
            {
                handbrakeStatusText.text = t.handbrakeEngaged ? "HANDBRAKE ON" : "HANDBRAKE OFF";
                handbrakeStatusText.color = t.handbrakeEngaged ? new Color(1f, 0.35f, 0.25f) : new Color(0.65f, 0.72f, 0.80f);
            }

            bool blink = (Mathf.FloorToInt(Time.unscaledTime * 2.4f) % 2) == 0;
            if (leftIndicatorText != null)
                leftIndicatorText.color = blink && (t.indicator == IndicatorState.Left || t.indicator == IndicatorState.Hazard)
                    ? new Color(0.25f, 1f, 0.35f) : new Color(0.32f, 0.38f, 0.42f);
            if (rightIndicatorText != null)
                rightIndicatorText.color = blink && (t.indicator == IndicatorState.Right || t.indicator == IndicatorState.Hazard)
                    ? new Color(0.25f, 1f, 0.35f) : new Color(0.32f, 0.38f, 0.42f);

            if (clutchBarFill != null) clutchBarFill.fillAmount = Mathf.Clamp01(t.clutchInput);
            if (brakeBarFill != null) brakeBarFill.fillAmount = Mathf.Clamp01(t.brakeInput);
            if (accelBarFill != null) accelBarFill.fillAmount = Mathf.Clamp01(t.throttleInput);

            if (muteButtonText != null && vehicleAudio != null)
                muteButtonText.text = vehicleAudio.isMuted ? "MUTED" : "SFX ON";

            if (slopeGradeText != null)
                slopeGradeText.text = $"GRADE: {Mathf.Tan(t.slopeAngleDeg * Mathf.Deg2Rad) * 100f:0.0}%";

            UpdateLiveActionBanner(t);

            if (stageProgressPills != null && testManager != null)
            {
                TestStageId[] pillOrder =
                {
                    TestStageId.GradientSlope,
                    TestStageId.ParallelParking,
                    TestStageId.Figure8,
                    TestStageId.ReverseS,
                    TestStageId.FinalExit
                };
                for (int i = 0; i < stageProgressPills.Length && i < pillOrder.Length; i++)
                {
                    if (stageProgressPills[i] == null) continue;
                    var sr = testManager.GetStageResult(pillOrder[i]);
                    if (sr != null && sr.completed)
                        stageProgressPills[i].color = new Color(0.16f, 0.72f, 0.38f, 0.96f);
                    else if (sr != null && sr.failed)
                        stageProgressPills[i].color = new Color(0.86f, 0.22f, 0.20f, 0.96f);
                    else if (testManager.CurrentStageId == pillOrder[i])
                        stageProgressPills[i].color = new Color(0.16f, 0.62f, 0.95f, 0.96f);
                    else
                        stageProgressPills[i].color = new Color(0.20f, 0.26f, 0.34f, 0.75f);
                }
            }
        }

        private void UpdateMinimapCar()
        {
            if (minimapArea == null || minimapCarDot == null || vehicle == null) return;
            Vector2 norm = WorldToMinimapNormalized(vehicle.transform.position);
            Rect r = minimapArea.rect;
            minimapCarDot.anchoredPosition = new Vector2(
                Mathf.Lerp(-r.width * 0.5f, r.width * 0.5f, norm.x),
                Mathf.Lerp(-r.height * 0.5f, r.height * 0.5f, norm.y));
            minimapCarDot.localRotation = Quaternion.Euler(0f, 0f, -vehicle.transform.eulerAngles.y);

            if (minimapTargetDot != null && testManager != null)
            {
                Vector3 tgt = GetStageTargetWorld(testManager.CurrentStageId);
                Vector2 tNorm = WorldToMinimapNormalized(tgt);
                minimapTargetDot.anchoredPosition = new Vector2(
                    Mathf.Lerp(-r.width * 0.5f, r.width * 0.5f, tNorm.x),
                    Mathf.Lerp(-r.height * 0.5f, r.height * 0.5f, tNorm.y));
                float pulse = 1f + Mathf.Sin(Time.unscaledTime * 5f) * 0.25f;
                minimapTargetDot.localScale = Vector3.one * pulse;
            }
        }

        private static Vector3 GetStageTargetWorld(TestStageId id)
        {
            switch (id)
            {
                case TestStageId.GradientSlope:   return new Vector3(-32.3f, 1.5f, -30f);
                case TestStageId.ParallelParking: return new Vector3(44.2f, 0f, 2f);
                case TestStageId.Figure8:         return new Vector3(2.8f, 0f, 14f);
                case TestStageId.ReverseS:        return new Vector3(-39f, 0f, -2f);
                case TestStageId.FinalExit:       return new Vector3(-58f, 0f, 22f);
                default:                          return new Vector3(-32.3f, 1.5f, -30f);
            }
        }

        private void UpdateLiveActionBanner(VehicleTelemetry t)
        {
            if (nextActionText == null || testManager == null) return;
            string msg = "";
            Color col = new Color(0.08f, 0.34f, 0.58f, 0.90f);

            if (t.engineStalled || !t.engineRunning)
            {
                msg = "ENGINE STALLED — Press [I] to Restart";
                col = new Color(0.75f, 0.16f, 0.14f, 0.94f);
            }
            else if (!t.seatbeltFastened && testManager.CurrentMode != GameMode.FreeDrive)
            {
                msg = "STEP 1: Press [B] to Fasten Seatbelt";
                col = new Color(0.78f, 0.42f, 0.06f, 0.94f);
            }
            else if (t.handbrakeEngaged && !(activeSlopeEvaluator != null && activeSlopeEvaluator.StoppedInBox && !activeSlopeEvaluator.HoldCompleted))
            {
                msg = "STEP 2: Press [Space] to Release Handbrake → Hold [W]";
                col = new Color(0.08f, 0.40f, 0.72f, 0.92f);
            }
            else
            {
                switch (testManager.CurrentStageId)
                {
                    case TestStageId.GradientSlope:
                        if (activeSlopeEvaluator != null && activeSlopeEvaluator.StoppedInBox && !activeSlopeEvaluator.HoldCompleted)
                        {
                            msg = $"HOLD STILL in Yellow Box ({activeSlopeEvaluator.StopHoldProgress * 100f:F0}%)";
                            col = new Color(0.68f, 0.52f, 0.05f, 0.94f);
                        }
                        else if (activeSlopeEvaluator != null && activeSlopeEvaluator.HoldCompleted)
                        {
                            msg = "HOLD DONE! Hold [W] to Climb Over Top";
                            col = new Color(0.10f, 0.52f, 0.28f, 0.94f);
                        }
                        else
                        {
                            msg = "1: SLOPE — Drive Up & STOP in YELLOW BOX (use [Space])";
                        }
                        break;
                    case TestStageId.ParallelParking:
                        if (activeParkingEvaluator != null && activeParkingEvaluator.ParkingCompleted)
                            msg = "PARKED! Signal RIGHT [X] & Pull Out of Bay";
                        else if (activeParkingEvaluator != null && activeParkingEvaluator.IsVehicleInsideBay)
                            msg = $"INSIDE BAY — Straighten & Hold ({activeParkingEvaluator.HoldProgress * 100f:F0}%)";
                        else
                            msg = "2: PARK — Signal LEFT [Z], Pass Bay & Reverse [R] In";
                        break;
                    case TestStageId.Figure8:
                        msg = "3: FIGURE-8 — Drive Both Loops Slowly (8–12 km/h)";
                        break;
                    case TestStageId.ReverseS:
                        msg = t.gear == -1
                            ? "4: REV-S — Watch Mirrors & Stay Between Kerbs"
                            : "4: REV-S — Press [R] to Shift Into Reverse!";
                        break;
                    case TestStageId.FinalExit:
                        msg = "5: EXIT — Stop Inside RED/YELLOW Finish Box";
                        col = new Color(0.10f, 0.52f, 0.28f, 0.94f);
                        break;
                }
            }

            nextActionText.text = msg;
            if (nextActionBg != null) nextActionBg.color = col;
        }

        private Vector2 WorldToMinimapNormalized(Vector3 worldPos)
        {
            float nx = Mathf.InverseLerp(mapWorldBounds.xMin, mapWorldBounds.xMax, worldPos.x);
            float ny = Mathf.InverseLerp(mapWorldBounds.yMin, mapWorldBounds.yMax, worldPos.z);
            return new Vector2(Mathf.Clamp01(nx), Mathf.Clamp01(ny));
        }

        private void HandleViolationPin(ViolationRecord rec)
        {
            if (minimapArea == null) return;
            var pin = new GameObject("FaultPin", typeof(RectTransform), typeof(Image));
            pin.transform.SetParent(minimapArea, false);
            var rt = pin.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(8f, 8f);
            Vector2 norm = WorldToMinimapNormalized(rec.worldPosition);
            Rect r = minimapArea.rect;
            rt.anchoredPosition = new Vector2(
                Mathf.Lerp(-r.width * 0.5f, r.width * 0.5f, norm.x),
                Mathf.Lerp(-r.height * 0.5f, r.height * 0.5f, norm.y));
            var img = pin.GetComponent<Image>();
            img.color = rec.severity == ViolationSeverity.Disqualification ? Color.red
                      : rec.severity == ViolationSeverity.Major ? new Color(1f, 0.55f, 0.1f)
                      : Color.yellow;
            _violationPins.Add(pin);
        }

        private void ClearViolationPins()
        {
            for (int i = 0; i < _violationPins.Count; i++)
                if (_violationPins[i] != null) Destroy(_violationPins[i]);
            _violationPins.Clear();
        }

        private void UpdateToastTimer(float dt)
        {
            if (_toastTimer <= 0f) return;
            _toastTimer -= dt;
            if (_toastTimer <= 0f && feedbackToastBg != null)
                feedbackToastBg.gameObject.SetActive(false);
        }

        public void ShowToast(string message, Color accentColor)
        {
            if (feedbackToastText == null || feedbackToastBg == null) return;
            feedbackToastBg.gameObject.SetActive(true);
            feedbackToastText.text = message;
            feedbackToastText.color = Color.white;
            feedbackToastBg.color = new Color(accentColor.r * 0.35f, accentColor.g * 0.35f, accentColor.b * 0.35f, 0.92f);
            _toastTimer = 3.8f;
        }

        private void HandleModeChanged(GameMode mode)
        {
            ClearViolationPins();
            SyncPanelsForMode(mode);
            if (modeBadgeText != null)
            {
                modeBadgeText.text = mode == GameMode.RTOTest ? "RTO TEST MODE"
                                   : mode == GameMode.Practice ? "PRACTICE MODE"
                                   : mode == GameMode.FreeDrive ? "FREE DRIVE" : "";
            }
            if (practiceControlsBar != null)
                practiceControlsBar.SetActive(mode == GameMode.Practice || mode == GameMode.FreeDrive);
        }

        private void SyncPanelsForMode(GameMode mode)
        {
            if (mainMenuPanel != null) mainMenuPanel.SetActive(mode == GameMode.MainMenu);
            if (hudPanel != null) hudPanel.SetActive(mode != GameMode.MainMenu);
            if (pausePanel != null) pausePanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (resultsPanel != null) resultsPanel.SetActive(false);
        }

        private void HandleStageChanged(StageRuleConfig stage)
        {
            if (stage == null) return;
            if (stageTitleText != null) stageTitleText.text = stage.stageTitle;
            if (stageInstructionText != null)
            {
                bool showTip = testManager != null && testManager.CurrentMode == GameMode.Practice;
                stageInstructionText.text = showTip ? $"{stage.instructions}\n<i>Tip: {stage.practiceTip}</i>" : stage.instructions;
            }
        }

        private void HandleCameraChanged(CameraViewMode mode)
        {
            if (cameraButtonText == null) return;
            cameraButtonText.text = mode switch
            {
                CameraViewMode.FirstPerson => "CAM: FPP (V)",
                CameraViewMode.Hood => "CAM: HOOD (V)",
                CameraViewMode.TopDown => "CAM: TOP (V)",
                _ => "CAM: TPP (V)"
            };
        }

        private void HandlePauseChanged(bool paused)
        {
            if (pausePanel != null) pausePanel.SetActive(paused);
            if (!paused && settingsPanel != null) settingsPanel.SetActive(false);
        }

        private void HandleTestEnded(TestOutcome outcome)
        {
            if (resultsPanel == null || resultsManager == null || resultsManager.LatestReport == null) return;
            var rep = resultsManager.LatestReport;
            resultsPanel.SetActive(true);
            if (hudPanel != null) hudPanel.SetActive(false);

            if (rep.passed && rep.mode == GameMode.RTOTest)
            {
                SettingsManager.RecordPass(rep.totalDurationSeconds, rep.penaltyPoints);
                RefreshBestScoreText();
            }

            if (resultOutcomeTitle != null)
                resultOutcomeTitle.text = rep.passed ? $"TEST RESULT: PASS  ({rep.grade})" : "TEST RESULT: FAIL";
            if (resultBannerImage != null)
                resultBannerImage.color = rep.passed ? new Color(0.10f, 0.56f, 0.28f, 0.96f) : new Color(0.72f, 0.14f, 0.14f, 0.96f);
            if (resultSummaryText != null) resultSummaryText.text = rep.summaryText;
            if (resultDetailsText != null) resultDetailsText.text = rep.detailedReportText;
            if (resultSuggestionsText != null) resultSuggestionsText.text = rep.suggestionsText;
        }

        // Button callbacks
        public void OnClickStartRTOTest() => testManager?.StartMode(GameMode.RTOTest);
        public void OnClickStartPractice() => testManager?.StartMode(GameMode.Practice);
        public void OnClickStartFreeDrive() => testManager?.StartMode(GameMode.FreeDrive);
        public void OnClickCameraSwitch() => cameraSwitcher?.ToggleCameraMode();
        public void OnClickResume() => testManager?.SetPaused(false);
        public void OnClickRestart() => testManager?.StartMode(testManager.CurrentMode == GameMode.MainMenu ? GameMode.RTOTest : testManager.CurrentMode);
        public void OnClickRestartStage() => testManager?.RestartCurrentStagePractice();
        public void OnClickMainMenu() => testManager?.EnterMainMenu();

        public void OnClickOpenSettings()
        {
            _previousMenuBeforeSettings = mainMenuPanel != null && mainMenuPanel.activeSelf;
            if (settingsPanel != null) settingsPanel.SetActive(true);
            if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(false);
        }

        public void OnClickCloseSettings()
        {
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (_previousMenuBeforeSettings && mainMenuPanel != null) mainMenuPanel.SetActive(true);
            else if (testManager != null && testManager.IsPaused && pausePanel != null) pausePanel.SetActive(true);
        }

        public void OnClickToggleSeatbelt()
        {
            if (vehicle != null) vehicle.seatbeltFastened = !vehicle.seatbeltFastened;
        }

        public void OnClickToggleMute()
        {
            if (vehicleAudio != null) vehicleAudio.ToggleMute();
        }

        public void OnClickTogglePause()
        {
            testManager?.TogglePause();
        }

        public void OnClickToggleHeadlights()
        {
            if (vehicle != null) vehicle.SetHeadlights(!vehicle.headlightsOn);
        }

        public static System.Action OnRequestBuildRulesMap;

        public void OnClickOpenRTOTrack()
        {
            Time.timeScale = 1f;
            UnityEngine.SceneManagement.SceneManager.LoadScene("AhmedabadRTO_TestTrack");
        }

        public void OnClickJumpStage(int stageIndex)
        {
            if (testManager != null && stageIndex >= 0 && stageIndex <= 5)
                testManager.JumpToStagePractice((TestStageId)stageIndex);
        }
    }
}
