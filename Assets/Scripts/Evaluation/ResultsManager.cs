using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace AhmedabadRTO
{
    public class TestReportData
    {
        public bool passed;
        public string grade = "FAIL";
        public GameMode mode;
        public float totalDurationSeconds;
        public float totalDistanceMeters;
        public float maxSpeedKmh;
        public int totalViolations;
        public int penaltyPoints;
        public int stagesCompleted;
        public int stagesFailed;
        public string summaryText;
        public string detailedReportText;
        public string suggestionsText;
        public List<ViolationRecord> violations = new List<ViolationRecord>();
        public List<StageResult> stageResults = new List<StageResult>();
    }

    public class ResultsManager : MonoBehaviour
    {
        public TestReportData LatestReport { get; private set; }

        public TestReportData BuildReport(TestManager testManager, ViolationManager violationManager, VehicleController vehicle)
        {
            var report = new TestReportData
            {
                passed = testManager.Outcome == TestOutcome.Passed,
                mode = testManager.CurrentMode,
                totalDurationSeconds = testManager.TotalElapsedSeconds,
                totalDistanceMeters = vehicle != null ? vehicle.TotalDistanceDrivenMeters : 0f,
                maxSpeedKmh = vehicle != null ? vehicle.MaxSpeedRecordedKmh : 0f,
                totalViolations = violationManager != null ? violationManager.Records.Count : 0,
                penaltyPoints = violationManager != null ? violationManager.TotalPenaltyPoints : 0
            };

            if (violationManager != null)
                report.violations = new List<ViolationRecord>(violationManager.Records);

            if (testManager.StageResults != null)
            {
                report.stageResults = new List<StageResult>(testManager.StageResults);
                foreach (var sr in report.stageResults)
                {
                    if (sr.completed) report.stagesCompleted++;
                    if (sr.failed || !sr.completed) report.stagesFailed++;
                }
            }

            report.grade = !report.passed ? "FAIL"
                         : report.penaltyPoints == 0 ? "A+"
                         : report.penaltyPoints <= 6 ? "A"
                         : report.penaltyPoints <= 12 ? "B" : "C";

            report.summaryText =
                $"Grade: {report.grade}   |   " +
                $"Duration: {FormatTime(report.totalDurationSeconds)}   |   " +
                $"Distance: {report.totalDistanceMeters:F0} m   |   " +
                $"Max Speed: {report.maxSpeedKmh:F1} km/h\n" +
                $"Violations: {report.totalViolations} (Penalty: {report.penaltyPoints} pts)   |   " +
                $"Completed: {report.stagesCompleted} / {report.stageResults.Count}";

            var sb = new StringBuilder();
            sb.AppendLine("<b>STAGE BREAKDOWN</b>");
            foreach (var sr in report.stageResults)
            {
                string status = sr.completed ? "<color=#4ade80>PASS</color>" : (sr.failed ? "<color=#f87171>FAIL</color>" : "<color=#facc15>INCOMPLETE</color>");
                sb.AppendLine($"• {sr.stageTitle}: {status}  ({FormatTime(sr.durationSeconds)}, {sr.violationCount} faults, max {sr.maxSpeedKmh:F0} km/h)");
            }

            if (report.violations.Count > 0)
            {
                sb.AppendLine("\n<b>RECORDED VIOLATIONS</b>");
                int maxShow = Mathf.Min(report.violations.Count, 18);
                for (int i = 0; i < maxShow; i++)
                {
                    var v = report.violations[i];
                    string sevColor = v.severity == ViolationSeverity.Disqualification ? "#f87171"
                                    : v.severity == ViolationSeverity.Major ? "#fb923c" : "#facc15";
                    sb.AppendLine($"[{FormatTime(v.testTimestamp)}] <color={sevColor}>{v.severity.ToString().ToUpper()}</color> — {v.message} @ ({v.worldPosition.x:F0}, {v.worldPosition.z:F0})");
                }
            }
            else
            {
                sb.AppendLine("\n<color=#4ade80>Zero rule violations recorded.</color>");
            }

            report.detailedReportText = sb.ToString();

            var tips = violationManager != null ? violationManager.GetImprovementSuggestions() : new List<string>();
            report.suggestionsText = string.Join("\n", tips);

            LatestReport = report;
            return report;
        }

        public static string FormatTime(float seconds)
        {
            int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return $"{total / 60:00}:{total % 60:00}";
        }
    }
}
