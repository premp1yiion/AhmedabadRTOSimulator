using System;
using System.Collections.Generic;
using UnityEngine;

namespace AhmedabadRTO
{
    public class ViolationManager : MonoBehaviour
    {
        public TestConfigSO config;

        public List<ViolationRecord> Records { get; private set; } = new List<ViolationRecord>();
        public int TotalPenaltyPoints { get; private set; }
        public int MinorCount { get; private set; }
        public int MajorCount { get; private set; }
        public int DisqualificationCount { get; private set; }
        public int EngineStallCount { get; private set; }
        public bool HasImmediateDisqualification => DisqualificationCount > 0;

        public event Action<ViolationRecord> OnViolationRecorded;

        private readonly Dictionary<ViolationType, float> _lastFiredAt = new Dictionary<ViolationType, float>();

        public void ResetViolations()
        {
            Records.Clear();
            _lastFiredAt.Clear();
            TotalPenaltyPoints = 0;
            MinorCount = 0;
            MajorCount = 0;
            DisqualificationCount = 0;
            EngineStallCount = 0;
        }

        public ViolationRecord RecordViolation(
            ViolationType type,
            TestStageId stageId,
            float testElapsedSeconds,
            Vector3 worldPos,
            string customMessage = null,
            bool forceIgnoreCooldown = false,
            bool isPracticeMode = false)
        {
            ViolationRule rule = config != null
                ? config.GetRule(type)
                : new ViolationRule(type, type.ToString(), ViolationSeverity.Major, 10, "Review RTO maneuver requirements.");

            if (!rule.enabled) return null;

            float now = Time.time;
            if (!forceIgnoreCooldown && _lastFiredAt.TryGetValue(type, out float prevTime))
            {
                if (now - prevTime < rule.cooldownSeconds) return null;
            }
            _lastFiredAt[type] = now;

            var record = new ViolationRecord
            {
                type = type,
                severity = rule.severity,
                stageId = stageId,
                testTimestamp = testElapsedSeconds,
                worldPosition = worldPos,
                message = string.IsNullOrEmpty(customMessage) ? rule.displayName : customMessage,
                explanation = rule.suggestion,
                penaltyPoints = isPracticeMode ? 0 : rule.penaltyPoints
            };

            Records.Add(record);

            if (!isPracticeMode)
            {
                TotalPenaltyPoints += record.penaltyPoints;
                if (record.severity == ViolationSeverity.Minor) MinorCount++;
                else if (record.severity == ViolationSeverity.Major) MajorCount++;
                else if (record.severity == ViolationSeverity.Disqualification) DisqualificationCount++;
            }

            if (type == ViolationType.EngineStall)
                EngineStallCount++;

            OnViolationRecorded?.Invoke(record);
            return record;
        }

        public List<string> GetImprovementSuggestions()
        {
            var seen = new HashSet<ViolationType>();
            var tips = new List<string>();
            for (int i = 0; i < Records.Count; i++)
            {
                var r = Records[i];
                if (seen.Add(r.type) && !string.IsNullOrEmpty(r.explanation))
                {
                    tips.Add($"• [{r.stageId}] {r.explanation}");
                }
            }
            if (tips.Count == 0)
            {
                tips.Add("• Excellent driving discipline! Smooth speed modulation, clean lane positioning, and zero sensor faults.");
            }
            return tips;
        }
    }
}
