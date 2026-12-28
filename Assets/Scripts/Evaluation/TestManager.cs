using System;
using System.Collections.Generic;
using UnityEngine;

namespace AhmedabadRTO
{
    public class TestManager : MonoBehaviour
    {
        [Header("Configuration & References")]
        public TestConfigSO testConfig;
        public VehicleController vehicle;
        public VehicleInputManager inputManager;
        public ViolationManager violationManager;
        public TestEvaluator testEvaluator;
        public ResultsManager resultsManager;

        [Header("Stage Spawn Points (Optional for Practice Restart)")]
        public Transform startSpawnPoint;
        public Transform[] stageSpawnPoints; // Indexed in same order as TestStageId enum

        // Runtime State
        public GameMode CurrentMode { get; private set; } = GameMode.MainMenu;
        public TestOutcome Outcome { get; private set; } = TestOutcome.InProgress;
        public bool IsPaused { get; private set; }
        public int CurrentStageIndex { get; private set; }
        public TestStageId CurrentStageId { get; private set; } = TestStageId.InitialCurve;
        public float TotalElapsedSeconds { get; private set; }
        public float StageElapsedSeconds { get; private set; }

        public List<StageResult> StageResults { get; private set; } = new List<StageResult>();

        public event Action<GameMode> OnModeChanged;
        public event Action<StageRuleConfig> OnStageChanged;
        public event Action<TestOutcome> OnTestEnded;
        public event Action<bool> OnPauseChanged;

        private void Awake()
        {
            if (testConfig == null)
                testConfig = TestConfigSO.CreateAhmedabadDefault();

            if (violationManager != null) violationManager.config = testConfig;
        }

        private void Start()
        {
            if (testEvaluator != null)
                testEvaluator.Initialize(testConfig, vehicle, this, violationManager);

            EnterMainMenu();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P))
            {
                if (CurrentMode != GameMode.MainMenu && Outcome == TestOutcome.InProgress)
                    TogglePause();
            }

            if (CurrentMode == GameMode.MainMenu || IsPaused || Outcome != TestOutcome.InProgress)
                return;

            if (CurrentMode == GameMode.RTOTest || CurrentMode == GameMode.Practice)
            {
                TotalElapsedSeconds += Time.deltaTime;
                StageElapsedSeconds += Time.deltaTime;

                var activeResult = GetStageResult(CurrentStageId);
                if (activeResult != null)
                {
                    activeResult.attempted = true;
                    activeResult.durationSeconds += Time.deltaTime;
                    if (vehicle != null)
                        activeResult.maxSpeedKmh = Mathf.Max(activeResult.maxSpeedKmh, vehicle.Telemetry.speedKmh);
                }

                if (CurrentMode == GameMode.RTOTest)
                {
                    CheckTimers();
                }
            }
        }

        public void EnterMainMenu()
        {
            CurrentMode = GameMode.MainMenu;
            Outcome = TestOutcome.InProgress;
            IsPaused = false;
            Time.timeScale = 1f;
            if (inputManager != null) inputManager.SetInputEnabled(false);
            ResetVehicleToStart();
            OnModeChanged?.Invoke(CurrentMode);
        }

        public void StartMode(GameMode mode)
        {
            CurrentMode = mode;
            Outcome = TestOutcome.InProgress;
            IsPaused = false;
            Time.timeScale = 1f;
            TotalElapsedSeconds = 0f;
            StageElapsedSeconds = 0f;
            CurrentStageIndex = 0;

            if (violationManager != null) violationManager.ResetViolations();
            if (testEvaluator != null) testEvaluator.ResetAllEvaluators();

            BuildStageResultList();
            ResetVehicleToStart();

            if (inputManager != null)
                inputManager.SetInputEnabled(true);

            // Auto-fasten seatbelt only in Free Drive convenience? Keep realistic: user presses B in Test/Practice
            if (vehicle != null && mode == GameMode.FreeDrive)
            {
                vehicle.seatbeltFastened = true;
                vehicle.handbrakeEngaged = false;
            }

            if (testConfig.stages.Count > 0)
            {
                CurrentStageId = testConfig.stages[0].stageId;
                var res = GetStageResult(CurrentStageId);
                if (res != null) res.attempted = true;
                OnStageChanged?.Invoke(testConfig.stages[0]);
            }

            OnModeChanged?.Invoke(CurrentMode);
        }

        private void BuildStageResultList()
        {
            StageResults.Clear();
            foreach (var s in testConfig.stages)
            {
                if (!s.enabled) continue;
                StageResults.Add(new StageResult
                {
                    stageId = s.stageId,
                    stageTitle = s.stageTitle,
                    attempted = false,
                    completed = false,
                    failed = false,
                    durationSeconds = 0f,
                    violationCount = 0,
                    maxSpeedKmh = 0f,
                    notes = ""
                });
            }
        }

        public void ResetVehicleToStart()
        {
            if (vehicle == null) return;
            Vector3 pos = startSpawnPoint != null ? startSpawnPoint.position : new Vector3(-56f, 0.45f, -30f);
            Quaternion rot = startSpawnPoint != null ? startSpawnPoint.rotation : Quaternion.Euler(0f, 90f, 0f);
            vehicle.ResetVehiclePose(pos, rot, true);
        }

        public void RestartCurrentStagePractice()
        {
            if (CurrentMode != GameMode.Practice && CurrentMode != GameMode.FreeDrive) return;
            int idx = (int)CurrentStageId;
            if (stageSpawnPoints != null && idx >= 0 && idx < stageSpawnPoints.Length && stageSpawnPoints[idx] != null)
            {
                vehicle.ResetVehiclePose(stageSpawnPoints[idx].position, stageSpawnPoints[idx].rotation, false);
            }
            else
            {
                ResetVehicleToStart();
            }
            StageElapsedSeconds = 0f;
            if (testEvaluator != null) testEvaluator.ResetAllEvaluators();
        }

        public void JumpToStagePractice(TestStageId stageId)
        {
            if (CurrentMode != GameMode.Practice && CurrentMode != GameMode.FreeDrive) return;
            CurrentStageId = stageId;
            StageElapsedSeconds = 0f;
            if (testEvaluator != null) testEvaluator.ResetAllEvaluators();
            int idx = (int)stageId;
            if (stageSpawnPoints != null && idx >= 0 && idx < stageSpawnPoints.Length && stageSpawnPoints[idx] != null)
            {
                vehicle.ResetVehiclePose(stageSpawnPoints[idx].position, stageSpawnPoints[idx].rotation, false);
            }
            var rule = testConfig.GetStageRule(stageId);
            if (rule != null) OnStageChanged?.Invoke(rule);
        }

        public void NotifyStageEntered(TestStageId stageId)
        {
            if (CurrentStageId == stageId) return;
            CurrentStageId = stageId;
            StageElapsedSeconds = 0f;
            var sr = GetStageResult(stageId);
            if (sr != null) sr.attempted = true;
            var rule = testConfig.GetStageRule(stageId);
            if (rule != null) OnStageChanged?.Invoke(rule);
        }

        public void CompleteStage(TestStageId stageId)
        {
            var sr = GetStageResult(stageId);
            if (sr != null && !sr.completed)
            {
                sr.completed = true;
                sr.attempted = true;
            }

            if (testConfig.autoAdvanceStages)
            {
                int curIdx = GetEnabledStageIndex(stageId);
                for (int nextIdx = curIdx + 1; nextIdx >= 0 && nextIdx < testConfig.stages.Count; nextIdx++)
                {
                    var next = testConfig.stages[nextIdx];
                    if (!next.enabled) continue;
                    CurrentStageIndex = nextIdx;
                    CurrentStageId = next.stageId;
                    StageElapsedSeconds = 0f;
                    var nextRes = GetStageResult(next.stageId);
                    if (nextRes != null) nextRes.attempted = true;
                    OnStageChanged?.Invoke(next);
                    break;
                }
            }
        }

        private void CheckTimers()
        {
            if (TotalElapsedSeconds > testConfig.totalTestTimeLimitSeconds)
            {
                testEvaluator?.TriggerViolation(ViolationType.TotalTimeout, "Total test time limit exceeded.", false);
                FinishTestRun(true);
                return;
            }

            var stageRule = testConfig.GetStageRule(CurrentStageId);
            if (stageRule != null && StageElapsedSeconds > stageRule.timeLimitSeconds)
            {
                var sr = GetStageResult(CurrentStageId);
                if (sr != null) sr.failed = true;
                testEvaluator?.TriggerViolation(ViolationType.StageTimeout, $"{stageRule.stageTitle} timed out.", false);
                FinishTestRun(true);
            }
        }

        public void CheckDisqualificationLimits()
        {
            if (CurrentMode != GameMode.RTOTest || violationManager == null || Outcome != TestOutcome.InProgress)
                return;

            bool failed =
                (testConfig.disqualifyOnImmediateViolation && violationManager.HasImmediateDisqualification) ||
                violationManager.MajorCount > testConfig.maxMajorViolationsBeforeFail ||
                violationManager.MinorCount > testConfig.maxMinorViolationsBeforeFail ||
                violationManager.TotalPenaltyPoints > testConfig.maxPenaltyPointsToPass ||
                violationManager.EngineStallCount >= testConfig.maxEngineStallsBeforeFail;

            if (failed)
            {
                var sr = GetStageResult(CurrentStageId);
                if (sr != null) sr.failed = true;
                FinishTestRun(true);
            }
        }

        public void FinishTestRun(bool forcedFail = false)
        {
            if (Outcome != TestOutcome.InProgress) return;

            if (inputManager != null) inputManager.SetInputEnabled(false);

            // Tally violation counts per stage
            if (violationManager != null)
            {
                foreach (var sr in StageResults)
                {
                    sr.violationCount = 0;
                    foreach (var v in violationManager.Records)
                        if (v.stageId == sr.stageId) sr.violationCount++;
                }
            }

            bool allRequiredCompleted = true;
            foreach (var sr in StageResults)
                if (!sr.completed) { allRequiredCompleted = false; break; }

            bool pass = !forcedFail && CurrentMode != GameMode.RTOTest
                ? allRequiredCompleted
                : (!forcedFail &&
                   allRequiredCompleted &&
                   violationManager != null &&
                   !violationManager.HasImmediateDisqualification &&
                   violationManager.MajorCount <= testConfig.maxMajorViolationsBeforeFail &&
                   violationManager.MinorCount <= testConfig.maxMinorViolationsBeforeFail &&
                   violationManager.TotalPenaltyPoints <= testConfig.maxPenaltyPointsToPass);

            Outcome = pass ? TestOutcome.Passed : TestOutcome.Failed;

            if (resultsManager != null)
                resultsManager.BuildReport(this, violationManager, vehicle);

            OnTestEnded?.Invoke(Outcome);
        }

        public void TogglePause()
        {
            SetPaused(!IsPaused);
        }

        public void SetPaused(bool paused)
        {
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            if (inputManager != null) inputManager.SetInputEnabled(!paused && Outcome == TestOutcome.InProgress);
            OnPauseChanged?.Invoke(IsPaused);
        }

        public StageRuleConfig GetActiveStageRule() => testConfig != null ? testConfig.GetStageRule(CurrentStageId) : null;

        public StageResult GetStageResult(TestStageId id)
        {
            for (int i = 0; i < StageResults.Count; i++)
                if (StageResults[i].stageId == id) return StageResults[i];
            return null;
        }

        private int GetEnabledStageIndex(TestStageId id)
        {
            for (int i = 0; i < testConfig.stages.Count; i++)
                if (testConfig.stages[i].stageId == id) return i;
            return -1;
        }
    }
}
