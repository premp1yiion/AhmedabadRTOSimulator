using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AhmedabadRTO
{
    /// <summary>
    /// Interactive real-life driving exam coach & learning overlay for the Ahmedabad RTO (GJ-01)
    /// simulator. Auto-attaches at Play time so it works immediately without rebuilding the scene.
    /// Features:
    /// - Pre-drive examiner checklist (seatbelt, mirror/cockpit check, gear, handbrake, lights)
    /// - Live step-by-step coaching & gauges for all 5 ADTT stages (Rollback cm, Clutch bite,
    ///   Parallel park alignment/corners/signals, Figure-8 loop %, Reverse-S gates, Exit STOP)
    /// - Optimal speed-band & manual gear-shift coaching
    /// - "Why You Lost Marks" instant learning card with real GJ-01 rules & quick retry [T]
    /// - Per-stage mastery stars (PlayerPrefs) & Exam Readiness breakdown on the results screen
    /// - Also patches existing scene C/B/A pedal fill bars at runtime if their Sprite is missing
    /// Toggle visibility anytime with [G].
    /// </summary>
    public class DrivingCoachOverlay : MonoBehaviour
    {
        private TestManager _testManager;
        private TestEvaluator _testEvaluator;
        private ViolationManager _violationManager;
        private VehicleController _vehicle;
        private CameraSwitcher _cameraSwitcher;
        private EnvironmentLifeController _envLife;
        private UIManager _uiManager;
        private SlopeEvaluator _slopeEval;
        private ParkingEvaluator _parkingEval;
        private ManeuverDetector _fig8Detector;
        private ManeuverDetector _reverseSDetector;

        private bool _coachVisible = true;
        private bool _mirrorChecked;
        private bool _gearChecked;
        private bool _handbrakeChecked;
        private bool _checklistDismissed;
        private bool _isSubscribed;

        private ViolationRecord _lastMistake;
        private float _mistakeTimer;

        private Texture2D _whiteTex;
        private GUIStyle _titleStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _smallStyle;
        private GUIStyle _badgeStyle;
        private GUIStyle _signBigStyle;
        private GUIStyle _signSubStyle;
        private GUIStyle _btnStyle;
        private bool _stylesReady;

        private static readonly TestStageId[] ExamStageOrder =
        {
            TestStageId.GradientSlope,
            TestStageId.ParallelParking,
            TestStageId.Figure8,
            TestStageId.ReverseS,
            TestStageId.FinalExit
        };

        private static bool _sceneHooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBoot()
        {
            if (!_sceneHooked)
            {
                _sceneHooked = true;
                UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, __) => TrySpawn();
            }
            TrySpawn();
        }

        private static void TrySpawn()
        {
            // RTO-specific 5-stage coach runs only on the RTO Test Track scene
            var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (active.name != "AhmedabadRTO_TestTrack") return;
            if (FindAnyObjectByType<TestManager>() != null && FindAnyObjectByType<DrivingCoachOverlay>() == null)
            {
                new GameObject("DrivingCoachOverlay").AddComponent<DrivingCoachOverlay>();
            }
        }

        private void Awake()
        {
            _whiteTex = Texture2D.whiteTexture;
            CacheReferences();
            FixScenePedalBarsIfNeeded();
            Subscribe();
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void CacheReferences()
        {
            _testManager = FindAnyObjectByType<TestManager>();
            _testEvaluator = FindAnyObjectByType<TestEvaluator>();
            _violationManager = FindAnyObjectByType<ViolationManager>();
            _vehicle = FindAnyObjectByType<VehicleController>();
            _cameraSwitcher = FindAnyObjectByType<CameraSwitcher>();
            _envLife = FindAnyObjectByType<EnvironmentLifeController>();
            _uiManager = FindAnyObjectByType<UIManager>();
            _slopeEval = FindAnyObjectByType<SlopeEvaluator>();
            _parkingEval = FindAnyObjectByType<ParkingEvaluator>();

            var detectors = FindObjectsByType<ManeuverDetector>(FindObjectsSortMode.None);
            for (int i = 0; i < detectors.Length; i++)
            {
                if (detectors[i].maneuverKind == ManeuverKind.Figure8) _fig8Detector = detectors[i];
                else if (detectors[i].maneuverKind == ManeuverKind.ReverseS) _reverseSDetector = detectors[i];
            }
        }

        private void FixScenePedalBarsIfNeeded()
        {
            if (_uiManager == null) return;
            var fallback = Sprite.Create(_whiteTex, new Rect(0f, 0f, _whiteTex.width, _whiteTex.height), new Vector2(0.5f, 0.5f));
            FixBar(_uiManager.clutchBarFill, fallback);
            FixBar(_uiManager.brakeBarFill, fallback);
            FixBar(_uiManager.accelBarFill, fallback);
        }

        private static void FixBar(Image img, Sprite fallback)
        {
            if (img == null) return;
            if (img.sprite == null)
            {
                img.sprite = fallback;
                img.type = Image.Type.Filled;
                img.fillMethod = Image.FillMethod.Horizontal;
                img.fillOrigin = (int)Image.OriginHorizontal.Left;
            }
        }

        private void Subscribe()
        {
            if (_isSubscribed) return;
            _isSubscribed = true;
            if (_violationManager != null) _violationManager.OnViolationRecorded += HandleViolation;
            if (_testManager != null) _testManager.OnModeChanged += HandleModeChanged;
            if (_cameraSwitcher != null) _cameraSwitcher.OnCameraModeChanged += HandleCameraChanged;
        }

        private void Unsubscribe()
        {
            if (!_isSubscribed) return;
            _isSubscribed = false;
            if (_violationManager != null) _violationManager.OnViolationRecorded -= HandleViolation;
            if (_testManager != null) _testManager.OnModeChanged -= HandleModeChanged;
            if (_cameraSwitcher != null) _cameraSwitcher.OnCameraModeChanged -= HandleCameraChanged;
        }

        private void HandleModeChanged(GameMode mode)
        {
            _mirrorChecked = false;
            _gearChecked = false;
            _handbrakeChecked = false;
            _checklistDismissed = false;
            _lastMistake = null;
            _mistakeTimer = 0f;
            // Default ON in Practice & FreeDrive so learners get guided help immediately; compact toggle in RTO Test
            _coachVisible = mode != GameMode.MainMenu;
        }

        private void HandleCameraChanged(CameraViewMode mode)
        {
            if (mode == CameraViewMode.FirstPerson || mode == CameraViewMode.Hood)
                _mirrorChecked = true;
        }

        private void HandleViolation(ViolationRecord rec)
        {
            _lastMistake = rec;
            _mistakeTimer = 7.5f;
        }

        private void Update()
        {
            if (_testManager == null) return;

            if (Input.GetKeyDown(KeyCode.G))
                _coachVisible = !_coachVisible;

            if (Input.GetKeyDown(KeyCode.T) &&
                (_testManager.CurrentMode == GameMode.Practice || _testManager.CurrentMode == GameMode.FreeDrive) &&
                !_testManager.IsPaused && _testManager.Outcome == TestOutcome.InProgress)
            {
                _testManager.RestartCurrentStagePractice();
                _lastMistake = null;
                _mistakeTimer = 0f;
            }

            if (_mistakeTimer > 0f)
                _mistakeTimer -= Time.unscaledDeltaTime;

            if (_vehicle != null)
            {
                var t = _vehicle.Telemetry;
                if (t.gear != 0) _gearChecked = true;
                if (!t.handbrakeEngaged) _handbrakeChecked = true;
                if (_cameraSwitcher != null && _cameraSwitcher.currentMode == CameraViewMode.FirstPerson)
                    _mirrorChecked = true;
                if (t.speedKmh > 6f)
                    _checklistDismissed = true;
            }
        }

        private void EnsureStyles(float s)
        {
            if (_stylesReady) return;
            _stylesReady = true;
            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.95f, 0.98f, 1f) },
                wordWrap = true
            };
            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.32f, 0.86f, 1f) },
                wordWrap = true
            };
            _bodyStyle = new GUIStyle(GUI.skin.label)
            {
                normal = { textColor = new Color(0.88f, 0.92f, 0.96f) },
                wordWrap = true
            };
            _smallStyle = new GUIStyle(GUI.skin.label)
            {
                normal = { textColor = new Color(0.72f, 0.80f, 0.88f) },
                wordWrap = true
            };
            _badgeStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };
            _signBigStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.black }
            };
            _signSubStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };
            _btnStyle = new GUIStyle(GUI.skin.button)
            {
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };
        }

        private void OnGUI()
        {
            if (_testManager == null || _vehicle == null) return;
            if (_testManager.CurrentMode == GameMode.MainMenu || _testManager.IsPaused) return;
            if (_uiManager != null && _uiManager.settingsPanel != null && _uiManager.settingsPanel.activeSelf) return;

            float s = Mathf.Clamp(Screen.height / 720f, 0.78f, 1.45f);
            EnsureStyles(s);
            UpdateScaledFontSizes(s);

            if (_testManager.Outcome != TestOutcome.InProgress)
            {
                DrawExamReadinessCard(s);
                return;
            }

            if (!_coachVisible)
            {
                DrawCollapsedToggle(s);
                if (_lastMistake != null && _mistakeTimer > 0f)
                    DrawMistakeLearningCard(s);
                return;
            }

            DrawRoadSignBadge(s);
            DrawCoachPanel(s);
            if (_lastMistake != null && _mistakeTimer > 0f)
                DrawMistakeLearningCard(s);
        }

        private void UpdateScaledFontSizes(float s)
        {
            _titleStyle.fontSize = Mathf.RoundToInt(13f * s);
            _headerStyle.fontSize = Mathf.RoundToInt(12f * s);
            _bodyStyle.fontSize = Mathf.RoundToInt(11f * s);
            _smallStyle.fontSize = Mathf.RoundToInt(10f * s);
            _badgeStyle.fontSize = Mathf.RoundToInt(10f * s);
            _signBigStyle.fontSize = Mathf.RoundToInt(18f * s);
            _signSubStyle.fontSize = Mathf.RoundToInt(8.5f * s);
            _btnStyle.fontSize = Mathf.RoundToInt(10f * s);
        }

        private void DrawCollapsedToggle(float s)
        {
            Rect r = new Rect(14f * s, 182f * s, 146f * s, 26f * s);
            DrawSolid(r, new Color(0.06f, 0.11f, 0.18f, 0.88f));
            DrawBorder(r, new Color(0.22f, 0.65f, 0.95f, 0.85f), 1.5f);
            if (GUI.Button(r, "COACH [G]  ▸", _badgeStyle))
                _coachVisible = true;
        }

        private void DrawRoadSignBadge(float s)
        {
            GetStageSpeedRule(_testManager.CurrentStageId, out int limitKmh, out string signSub, out Color ringColor);
            float sz = 52f * s;
            float x = Screen.width - 280f * s - sz;
            float y = 16f * s;
            Rect outer = new Rect(x, y, sz, sz);
            DrawSolid(outer, ringColor);
            Rect inner = new Rect(x + 5f * s, y + 5f * s, sz - 10f * s, sz - 10f * s);
            DrawSolid(inner, Color.white);
            GUI.Label(new Rect(x, y + 7f * s, sz, 26f * s), limitKmh.ToString(), _signBigStyle);
            Rect cap = new Rect(x - 4f * s, y + sz + 2f * s, sz + 8f * s, 15f * s);
            DrawSolid(cap, new Color(0.07f, 0.12f, 0.19f, 0.92f));
            GUI.Label(cap, signSub, _signSubStyle);
        }

        private void DrawCoachPanel(float s)
        {
            var t = _vehicle.Telemetry;
            bool isPractice = _testManager.CurrentMode == GameMode.Practice;
            bool isTest = _testManager.CurrentMode == GameMode.RTOTest;
            bool showChecklist = !_checklistDismissed && _testManager.CurrentMode != GameMode.FreeDrive &&
                                 (!t.seatbeltFastened || !_handbrakeChecked || (NeedsHeadlights() && !_vehicle.headlightsOn));

            float x = 14f * s;
            float y = 180f * s;
            float w = 252f * s;
            float h = (showChecklist ? 216f : 230f) * s;

            // Clamp above minimap so cards never collide on smaller screens
            float maxBottom = Screen.height - 196f * s;
            if (y + h > maxBottom) h = Mathf.Max(148f * s, maxBottom - y);

            Rect card = new Rect(x, y, w, h);
            DrawSolid(card, new Color(0.05f, 0.09f, 0.15f, 0.88f));
            DrawBorder(card, isTest ? new Color(0.95f, 0.65f, 0.14f, 0.85f) : new Color(0.18f, 0.72f, 0.98f, 0.85f), 1.5f);

            // Header bar
            Rect hdr = new Rect(x, y, w, 24f * s);
            DrawSolid(hdr, isTest ? new Color(0.45f, 0.28f, 0.06f, 0.95f) : new Color(0.08f, 0.28f, 0.46f, 0.95f));
            int mastered = CountMasteredStages();
            GUI.Label(new Rect(x + 8f * s, y + 3f * s, w - 58f * s, 18f * s),
                (isTest ? "EXAM RULES" : "DRIVING COACH") + $"  ★ {mastered}/5", _titleStyle);
            if (GUI.Button(new Rect(x + w - 46f * s, y + 3f * s, 40f * s, 18f * s), "[G]", _badgeStyle))
                _coachVisible = false;

            float cy = y + 30f * s;
            float cw = w - 16f * s;

            if (showChecklist)
            {
                GUI.Label(new Rect(x + 8f * s, cy, cw, 18f * s), "PRE-DRIVE EXAMINER CHECKLIST", _headerStyle);
                cy += 20f * s;
                DrawCheckItem(x + 8f * s, ref cy, cw, s, t.seatbeltFastened, "Fasten Seatbelt  [B]");
                DrawCheckItem(x + 8f * s, ref cy, cw, s, _mirrorChecked, "Check Mirrors / FPP  [V]");
                DrawCheckItem(x + 8f * s, ref cy, cw, s, _gearChecked, "Select Gear  [E / Q / R]");
                DrawCheckItem(x + 8f * s, ref cy, cw, s, _handbrakeChecked, "Release Handbrake  [Space]");
                if (NeedsHeadlights())
                    DrawCheckItem(x + 8f * s, ref cy, cw, s, _vehicle.headlightsOn, "Turn Headlights ON  [L]");
                cy += 4f * s;
                GUI.Label(new Rect(x + 8f * s, cy, cw, 30f * s),
                    "Tip: Real GJ-01 examiners watch seatbelt & mirrors before you roll an inch.", _smallStyle);
            }
            else
            {
                DrawStageCoaching(x + 8f * s, ref cy, cw, s, t, isPractice, isTest);
            }

            // Bottom shift & clutch coaching strip (always visible in Manual mode)
            float stripY = card.yMax - 40f * s;
            DrawSolid(new Rect(x + 4f * s, stripY - 2f * s, w - 8f * s, 38f * s), new Color(0.08f, 0.13f, 0.21f, 0.90f));
            string shiftHint = GetShiftHint(t);
            Color shiftCol = t.engineStalled ? new Color(1f, 0.35f, 0.30f)
                           : _vehicle.IsInClutchBiteZone ? new Color(0.28f, 0.96f, 0.52f)
                           : new Color(0.82f, 0.90f, 0.98f);
            var oldCol = _smallStyle.normal.textColor;
            _smallStyle.normal.textColor = shiftCol;
            GUI.Label(new Rect(x + 8f * s, stripY, cw, 16f * s), shiftHint, _smallStyle);
            _smallStyle.normal.textColor = oldCol;

            // Speed-band micro bar
            GetRecommendedSpeedBand(_testManager.CurrentStageId, out float minRec, out float maxRec, out float hardMax);
            float spdPct = Mathf.Clamp01(t.speedKmh / Mathf.Max(1f, hardMax + 6f));
            Color spdCol = t.speedKmh > hardMax ? new Color(0.95f, 0.26f, 0.22f)
                         : t.speedKmh > maxRec ? new Color(0.98f, 0.78f, 0.16f)
                         : t.speedKmh >= minRec ? new Color(0.22f, 0.88f, 0.44f)
                         : new Color(0.28f, 0.72f, 0.98f);
            DrawMeter(new Rect(x + 8f * s, stripY + 18f * s, cw, 12f * s), spdPct, spdCol,
                $"SPEED {t.speedKmh:0} km/h  (ideal {minRec:0}-{maxRec:0})", s);
        }

        private void DrawStageCoaching(float x, ref float y, float w, float s, VehicleTelemetry t, bool isPractice, bool isTest)
        {
            switch (_testManager.CurrentStageId)
            {
                case TestStageId.GradientSlope:
                    GUI.Label(new Rect(x, y, w, 18f * s), "1. HILL-START / GRADIENT (1:5)", _headerStyle);
                    y += 19f * s;
                    if (_slopeEval != null)
                    {
                        float rbCm = _slopeEval.CurrentRollbackMeters * 100f;
                        float maxCm = _slopeEval.maxRollbackMeters * 100f;
                        float rbPct = Mathf.Clamp01(rbCm / Mathf.Max(1f, maxCm));
                        Color rbCol = rbPct > 0.80f ? new Color(0.95f, 0.24f, 0.22f)
                                    : rbPct > 0.45f ? new Color(0.98f, 0.74f, 0.14f)
                                    : new Color(0.20f, 0.86f, 0.42f);
                        DrawMeter(new Rect(x, y, w, 15f * s), rbPct, rbCol, $"ROLLBACK: {rbCm:0} / {maxCm:0} cm MAX", s);
                        y += 19f * s;

                        DrawMeter(new Rect(x, y, w, 14f * s), _slopeEval.StopHoldProgress,
                            _slopeEval.HoldCompleted ? new Color(0.20f, 0.86f, 0.42f) : new Color(0.98f, 0.80f, 0.16f),
                            _slopeEval.HoldCompleted ? "STOP HOLD: DONE ✓" : $"STOP HOLD: {_slopeEval.StopHoldProgress * 100f:0}%", s);
                        y += 18f * s;
                    }
                    if (_vehicle.transmissionMode == TransmissionMode.ManualWithClutch)
                    {
                        Color biteCol = _vehicle.IsInClutchBiteZone ? new Color(0.22f, 0.92f, 0.44f) : new Color(0.26f, 0.68f, 0.96f);
                        DrawMeter(new Rect(x, y, w, 13f * s), _vehicle.ClutchEngagement01, biteCol,
                            _vehicle.IsInClutchBiteZone ? "CLUTCH: BITE POINT ✓" : "CLUTCH ENGAGEMENT", s);
                        y += 17f * s;
                    }
                    GUI.Label(new Rect(x, y, w, 58f * s), isTest
                        ? "• Stop inside yellow box for 1.5s\n• Pull away with < 30 cm rollback"
                        : "1. Stop inside yellow box, pull [Space]\n2. Rev ~2000 RPM (Manual: ease [C])\n3. Drop [Space] & climb smoothly", _bodyStyle);
                    break;

                case TestStageId.ParallelParking:
                    GUI.Label(new Rect(x, y, w, 18f * s), "2. PARALLEL PARKING (RHD LEFT)", _headerStyle);
                    y += 19f * s;
                    if (_parkingEval != null)
                    {
                        DrawMeter(new Rect(x, y, w, 14f * s), _parkingEval.CornersInsideBay / 4f,
                            _parkingEval.IsVehicleInsideBay ? new Color(0.20f, 0.86f, 0.42f) : new Color(0.28f, 0.72f, 0.98f),
                            $"BAY FIT: {_parkingEval.CornersInsideBay} / 4 corners inside", s);
                        y += 18f * s;
                        float alignPct = 1f - Mathf.Clamp01(_parkingEval.HeadingErrorDeg / 30f);
                        DrawMeter(new Rect(x, y, w, 14f * s), alignPct,
                            _parkingEval.IsAlignedCorrectly ? new Color(0.20f, 0.86f, 0.42f) : new Color(0.98f, 0.68f, 0.14f),
                            $"ALIGNMENT: {_parkingEval.HeadingErrorDeg:0.0}° (max 12°)", s);
                        y += 18f * s;
                        DrawMeter(new Rect(x, y, w, 13f * s), _parkingEval.HoldProgress,
                            _parkingEval.ParkingCompleted ? new Color(0.20f, 0.86f, 0.42f) : new Color(0.98f, 0.80f, 0.16f),
                            _parkingEval.ParkingCompleted ? "PARKED! EXIT WITH [X]" : $"HOLD BAY: {_parkingEval.HoldProgress * 100f:0}%", s);
                        y += 17f * s;
                    }
                    GUI.Label(new Rect(x, y, w, 62f * s), isTest
                        ? "• Signal LEFT [Z], Reverse [R] in\n• Hold 2s straight, Signal RIGHT [X]"
                        : "1. Signal [Z], pass bay on your LEFT\n2. Shift [R], back in full-left ~45°\n3. Straighten, swing right, hold 2s\n4. Signal [X] & exit safely", _bodyStyle);
                    break;

                case TestStageId.Figure8:
                    GUI.Label(new Rect(x, y, w, 18f * s), "3. FIGURE-8 MANEUVER", _headerStyle);
                    y += 19f * s;
                    if (_fig8Detector != null)
                    {
                        DrawMeter(new Rect(x, y, w, 15f * s), _fig8Detector.LoopAProgress01,
                            _fig8Detector.LoopACompleted ? new Color(0.20f, 0.86f, 0.42f) : new Color(0.28f, 0.72f, 0.98f),
                            _fig8Detector.LoopACompleted ? "LOOP A: COMPLETE ✓" : $"LOOP A: {_fig8Detector.LoopAProgress01 * 100f:0}%", s);
                        y += 19f * s;
                        DrawMeter(new Rect(x, y, w, 15f * s), _fig8Detector.LoopBProgress01,
                            _fig8Detector.LoopBCompleted ? new Color(0.20f, 0.86f, 0.42f) : new Color(0.28f, 0.72f, 0.98f),
                            _fig8Detector.LoopBCompleted ? "LOOP B: COMPLETE ✓" : $"LOOP B: {_fig8Detector.LoopBProgress01 * 100f:0}%", s);
                        y += 19f * s;
                        DrawMeter(new Rect(x, y, w, 13f * s), _fig8Detector.Progress01,
                            new Color(0.98f, 0.80f, 0.16f), $"TOTAL: {_fig8Detector.Progress01 * 100f:0}%", s);
                        y += 18f * s;
                    }
                    GUI.Label(new Rect(x, y, w, 54f * s),
                        "• Hold calm 8–12 km/h in 1st gear\n• Look ahead to the next apex\n• Zero kerb touches allowed!", _bodyStyle);
                    break;

                case TestStageId.ReverseS:
                    GUI.Label(new Rect(x, y, w, 18f * s), "4. S-SHAPED REVERSE TRACK", _headerStyle);
                    y += 19f * s;
                    if (_reverseSDetector != null)
                    {
                        int total = _reverseSDetector.sequentialWaypoints != null ? _reverseSDetector.sequentialWaypoints.Length : 4;
                        int done = Mathf.RoundToInt(_reverseSDetector.Progress01 * total);
                        DrawMeter(new Rect(x, y, w, 15f * s), _reverseSDetector.Progress01,
                            _reverseSDetector.IsCompleted ? new Color(0.20f, 0.86f, 0.42f) : new Color(0.98f, 0.56f, 0.16f),
                            $"REVERSE GATES: {done} / {total}", s);
                        y += 19f * s;
                    }
                    DrawCheckItem(x, ref y, w, s, t.gear == -1, "Reverse Gear Engaged  [R]");
                    DrawCheckItem(x, ref y, w, s, _cameraSwitcher != null && _cameraSwitcher.currentMode == CameraViewMode.FirstPerson, "Use FPP Wing Mirrors  [V]");
                    GUI.Label(new Rect(x, y, w, 46f * s),
                        "• Stay 4–7 km/h — steer early!\n• Rear moves toward the wheel turn", _bodyStyle);
                    break;

                default:
                    GUI.Label(new Rect(x, y, w, 18f * s), "5. FINAL EXIT & STOP LINE", _headerStyle);
                    y += 19f * s;
                    GUI.Label(new Rect(x, y, w, 72f * s),
                        "• Slow down smoothly before speed bump\n• Stop cleanly inside red/yellow box\n• Hold still 1.5s & pull handbrake [Space]\n• Wait for automated PASS / FAIL result", _bodyStyle);
                    break;
            }
        }

        private void DrawMistakeLearningCard(float s)
        {
            var v = _lastMistake;
            float w = 278f * s;
            float h = (_testManager.CurrentMode == GameMode.Practice ? 128f : 108f) * s;
            float x = Screen.width - w - 14f * s;
            float y = 148f * s;

            Color accent = v.severity == ViolationSeverity.Disqualification ? new Color(0.92f, 0.22f, 0.20f)
                         : v.severity == ViolationSeverity.Major ? new Color(0.98f, 0.56f, 0.12f)
                         : new Color(0.98f, 0.82f, 0.18f);

            Rect card = new Rect(x, y, w, h);
            DrawSolid(card, new Color(0.08f, 0.06f, 0.08f, 0.94f));
            DrawBorder(card, accent, 2f);

            Rect bar = new Rect(x, y, w, 24f * s);
            DrawSolid(bar, new Color(accent.r * 0.45f, accent.g * 0.45f, accent.b * 0.45f, 0.98f));
            string tag = _testManager.CurrentMode == GameMode.Practice ? "COACH TIP (0 PTS)" : $"{v.severity.ToString().ToUpper()} (-{v.penaltyPoints} PTS)";
            GUI.Label(new Rect(x + 8f * s, y + 3f * s, w - 34f * s, 18f * s), "WHY YOU LOST MARKS: " + tag, _badgeStyle);
            if (GUI.Button(new Rect(x + w - 24f * s, y + 3f * s, 20f * s, 18f * s), "×", _badgeStyle))
                _mistakeTimer = 0f;

            GUI.Label(new Rect(x + 8f * s, y + 29f * s, w - 16f * s, 30f * s), v.message, _titleStyle);
            GUI.Label(new Rect(x + 8f * s, y + 58f * s, w - 16f * s, 44f * s), "How to fix: " + v.explanation, _bodyStyle);

            if (_testManager.CurrentMode == GameMode.Practice)
            {
                if (GUI.Button(new Rect(x + 8f * s, y + h - 26f * s, w - 16f * s, 20f * s), "RETRY THIS STAGE  [T]", _btnStyle))
                {
                    _testManager.RestartCurrentStagePractice();
                    _mistakeTimer = 0f;
                }
            }
        }

        private void DrawExamReadinessCard(float s)
        {
            if (_violationManager == null) return;
            int harshBrake = 0, aggAccel = 0, kerbHits = 0, beltMiss = 0, sigMiss = 0;
            for (int i = 0; i < _violationManager.Records.Count; i++)
            {
                var tp = _violationManager.Records[i].type;
                if (tp == ViolationType.SuddenBraking) harshBrake++;
                else if (tp == ViolationType.DangerousAcceleration) aggAccel++;
                else if (tp == ViolationType.CurbHit || tp == ViolationType.BoundaryCrossed || tp == ViolationType.ParkingBoundaryTouch) kerbHits++;
                else if (tp == ViolationType.SeatbeltNotFastened) beltMiss++;
                else if (tp == ViolationType.MissingIndicator) sigMiss++;
            }

            int smoothScore = Mathf.Clamp(100 - (harshBrake + aggAccel) * 18, 0, 100);
            int discScore = Mathf.Clamp(100 - beltMiss * 40 - sigMiss * 20, 0, 100);
            int precScore = Mathf.Clamp(100 - kerbHits * 30, 0, 100);
            bool ready = _testManager.Outcome == TestOutcome.Passed && smoothScore >= 70 && discScore >= 80 && precScore >= 70;

            float w = 274f * s;
            float h = 152f * s;
            Rect card = new Rect(16f * s, Screen.height - h - 16f * s, w, h);
            DrawSolid(card, new Color(0.05f, 0.10f, 0.16f, 0.94f));
            DrawBorder(card, ready ? new Color(0.22f, 0.90f, 0.45f) : new Color(0.98f, 0.72f, 0.16f), 2f);

            GUI.Label(new Rect(card.x + 10f * s, card.y + 8f * s, w - 20f * s, 20f * s),
                "EXAM READINESS  ★ " + CountMasteredStages() + "/5 MASTERED", _headerStyle);

            float my = card.y + 32f * s;
            DrawMeter(new Rect(card.x + 10f * s, my, w - 20f * s, 16f * s), smoothScore / 100f, ScoreCol(smoothScore), $"Smoothness: {smoothScore}%", s);
            my += 21f * s;
            DrawMeter(new Rect(card.x + 10f * s, my, w - 20f * s, 16f * s), discScore / 100f, ScoreCol(discScore), $"Discipline (Belt/Signals): {discScore}%", s);
            my += 21f * s;
            DrawMeter(new Rect(card.x + 10f * s, my, w - 20f * s, 16f * s), precScore / 100f, ScoreCol(precScore), $"Track Precision: {precScore}%", s);
            my += 26f * s;
            GUI.Label(new Rect(card.x + 10f * s, my, w - 20f * s, 32f * s),
                ready ? "READY FOR REAL GJ-01 RTO TEST!" : "Keep practicing weak bars above in Practice Mode.",
                _titleStyle);
        }

        private string GetShiftHint(VehicleTelemetry t)
        {
            if (t.engineStalled || !t.engineRunning) return "STALLED — Press [I] to Restart Engine";
            if (_vehicle.transmissionMode == TransmissionMode.Automatic)
                return t.gear == -1 ? "AUTO: Reverse [R]  |  [W] Forward" : "AUTO: Drive [D]  |  [S] Brake / Hold→R";
            if (t.gear == 0) return "MANUAL: Press [E] for 1st  |  [R] Reverse";
            if (t.gear > 0 && t.gear < 5 && t.rpm > 3100f) return $"▲ SHIFT UP [E] ({t.rpm:0} RPM)";
            if (t.gear > 1 && t.rpm < 1200f && t.speedKmh > 6f) return $"▼ SHIFT DOWN [Q] ({t.rpm:0} RPM)";
            return _vehicle.transmissionMode == TransmissionMode.ManualWithClutch
                ? "CLUTCH [C]  |  [Q/E] Gear  |  [Space] HB"
                : "AUTO-CLUTCH  |  [Q/E] Gear  |  [Space] HB";
        }

        private bool NeedsHeadlights()
        {
            return _envLife != null && (_envLife.currentPreset == LightingPreset.GoldenDusk || _envLife.currentPreset == LightingPreset.NightTest);
        }

        private int CountMasteredStages()
        {
            int c = 0;
            for (int i = 0; i < ExamStageOrder.Length; i++)
                if (PlayerPrefs.GetInt("RTO_Mastered_" + ExamStageOrder[i], 0) == 1) c++;
            return c;
        }

        private static Color ScoreCol(int pct)
        {
            return pct >= 80 ? new Color(0.20f, 0.86f, 0.42f)
                 : pct >= 55 ? new Color(0.98f, 0.76f, 0.14f)
                 : new Color(0.94f, 0.25f, 0.22f);
        }

        private static void GetStageSpeedRule(TestStageId id, out int limit, out string sub, out Color ring)
        {
            switch (id)
            {
                case TestStageId.GradientSlope:   limit = 18; sub = "SLOPE 1:5"; ring = new Color(0.86f, 0.14f, 0.12f); break;
                case TestStageId.ParallelParking: limit = 15; sub = "PARK BAY";  ring = new Color(0.08f, 0.44f, 0.82f); break;
                case TestStageId.Figure8:         limit = 18; sub = "FIG-8";     ring = new Color(0.86f, 0.14f, 0.12f); break;
                case TestStageId.ReverseS:        limit = 12; sub = "REV-S";     ring = new Color(0.90f, 0.42f, 0.10f); break;
                default:                          limit = 22; sub = "STOP BOX";  ring = new Color(0.86f, 0.14f, 0.12f); break;
            }
        }

        private static void GetRecommendedSpeedBand(TestStageId id, out float minRec, out float maxRec, out float hardMax)
        {
            switch (id)
            {
                case TestStageId.GradientSlope:   minRec = 6f; maxRec = 14f; hardMax = 18f; break;
                case TestStageId.ParallelParking: minRec = 3f; maxRec = 8f;  hardMax = 15f; break;
                case TestStageId.Figure8:         minRec = 7f; maxRec = 13f; hardMax = 18f; break;
                case TestStageId.ReverseS:        minRec = 3f; maxRec = 8f;  hardMax = 12f; break;
                default:                          minRec = 5f; maxRec = 16f; hardMax = 22f; break;
            }
        }

        private void DrawCheckItem(float x, ref float y, float w, float s, bool done, string label)
        {
            var prev = _bodyStyle.normal.textColor;
            _bodyStyle.normal.textColor = done ? new Color(0.32f, 0.94f, 0.50f) : new Color(0.96f, 0.84f, 0.45f);
            GUI.Label(new Rect(x, y, w, 17f * s), (done ? "✓  " : "○  ") + label, _bodyStyle);
            _bodyStyle.normal.textColor = prev;
            y += 18f * s;
        }

        private void DrawMeter(Rect r, float pct, Color fill, string label, float s)
        {
            DrawSolid(r, new Color(0.14f, 0.19f, 0.27f, 0.96f));
            pct = Mathf.Clamp01(pct);
            if (pct > 0.005f)
                DrawSolid(new Rect(r.x + 1f, r.y + 1f, (r.width - 2f) * pct, r.height - 2f), fill);
            GUI.Label(r, label, _badgeStyle);
        }

        private void DrawSolid(Rect r, Color c)
        {
            var prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _whiteTex);
            GUI.color = prev;
        }

        private void DrawBorder(Rect r, Color c, float t)
        {
            DrawSolid(new Rect(r.x, r.y, r.width, t), c);
            DrawSolid(new Rect(r.x, r.yMax - t, r.width, t), c);
            DrawSolid(new Rect(r.x, r.y, t, r.height), c);
            DrawSolid(new Rect(r.xMax - t, r.y, t, r.height), c);
        }
    }
}
