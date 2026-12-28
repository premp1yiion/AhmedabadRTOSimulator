using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace AhmedabadRTO.Editor
{
    public static class RTOTestValidator
    {
        [MenuItem("RTO Simulator/Validate Scene Integrity", false, 2)]
        public static void ValidateScene()
        {
            var issues = new List<string>();

            var car = Object.FindAnyObjectByType<VehicleController>();
            if (car == null) issues.Add("Missing VehicleController in active scene.");
            else
            {
                if (car.inputManager == null) issues.Add("VehicleController.inputManager is unassigned.");
                if (car.wheelFL == null || car.wheelFR == null || car.wheelRL == null || car.wheelRR == null)
                    issues.Add("One or more WheelColliders are unassigned on VehicleController.");
                if (car.steeringWheelTransform == null) issues.Add("SteeringWheelTransform is unassigned.");
                if (car.headlightLeft == null || car.headlightRight == null) issues.Add("Headlights are unassigned.");
            }

            var testMgr = Object.FindAnyObjectByType<TestManager>();
            if (testMgr == null) issues.Add("Missing TestManager in active scene.");
            else
            {
                if (testMgr.testConfig == null) issues.Add("TestManager.testConfig is unassigned.");
                if (testMgr.stageSpawnPoints == null || testMgr.stageSpawnPoints.Length < 5)
                    issues.Add("TestManager should have stageSpawnPoints populated.");
            }

            var eval = Object.FindAnyObjectByType<TestEvaluator>();
            if (eval == null) issues.Add("Missing TestEvaluator in active scene.");
            else
            {
                if (eval.parkingEvaluator == null) issues.Add("TestEvaluator.parkingEvaluator is unassigned.");
                if (eval.slopeEvaluator == null) issues.Add("TestEvaluator.slopeEvaluator is unassigned.");
                if (eval.checkpoints == null || eval.checkpoints.Length == 0)
                    issues.Add("TestEvaluator.checkpoints array is empty.");
                else
                {
                    bool hasSlope = false, hasFinish = false;
                    foreach (var cp in eval.checkpoints)
                    {
                        if (cp == null) continue;
                        if (cp.stageId == TestStageId.GradientSlope) hasSlope = true;
                        if (cp.isFinalFinishLine) hasFinish = true;
                    }
                    if (!hasSlope) issues.Add("No Stage 1 Slope checkpoint found.");
                    if (!hasFinish) issues.Add("No Final Finish checkpoint found.");
                }
            }

            var cam = Object.FindAnyObjectByType<CameraSwitcher>();
            if (cam == null) issues.Add("Missing CameraSwitcher in active scene.");
            else if (cam.fppAnchor == null) issues.Add("CameraSwitcher.fppAnchor is unassigned.");

            var ui = Object.FindAnyObjectByType<UIManager>();
            if (ui == null) issues.Add("Missing UIManager in active scene.");
            else
            {
                if (ui.mainMenuPanel == null || ui.hudPanel == null || ui.resultsPanel == null)
                    issues.Add("One or more UI panels (MainMenu/HUD/Results) are unassigned.");
            }

            if (issues.Count == 0)
            {
                Debug.Log("[Ahmedabad RTO Validator] PASS — Zero scene integrity issues found!");
                EditorUtility.DisplayDialog("Scene Validation Passed",
                    "All Ahmedabad RTO managers, vehicle refs, checkpoints, evaluators, cameras, and UI panels are valid!", "Awesome");
            }
            else
            {
                string report = string.Join("\n• ", issues);
                Debug.LogWarning("[Ahmedabad RTO Validator] Issues found:\n• " + report);
                EditorUtility.DisplayDialog("Scene Validation Issues", "Found " + issues.Count + " issue(s):\n\n• " + report, "OK");
            }
        }
    }
}
