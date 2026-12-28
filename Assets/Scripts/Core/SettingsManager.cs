using UnityEngine;

namespace AhmedabadRTO
{
    /// <summary>
    /// Persistent PlayerPrefs wrapper for simulator settings and best RTO test results.
    /// </summary>
    public static class SettingsManager
    {
        private const string KeyTx = "RTO_TransmissionMode";
        private const string KeyVol = "RTO_MasterVolume";
        private const string KeySteer = "RTO_SteerSensitivity";
        private const string KeyMirrors = "RTO_MirrorsEnabled";
        private const string KeyRollback = "RTO_StrictRollback";
        private const string KeyLighting = "RTO_LightingPreset";
        private const string KeyBestTime = "RTO_BestPassTime";
        private const string KeyBestPenalty = "RTO_BestPenaltyPts";
        private const string KeyPassCount = "RTO_PassCount";
        private const string KeyGeminiApiKey = "RTO_GeminiApiKey";

        public static TransmissionMode Transmission = TransmissionMode.Automatic;
        public static float MasterVolume = 0.75f;
        public static float SteeringSensitivity = 1.0f;
        public static bool MirrorsEnabled = true;
        public static bool StrictRollback = true;
        public static LightingPreset Lighting = LightingPreset.AfternoonSun;
        public static float BestPassTimeSeconds = -1f;
        public static int BestPenaltyPoints = 999;
        public static int TotalPasses = 0;
        public static string GeminiApiKey = "";

        public static void Load()
        {
            Transmission = (TransmissionMode)Mathf.Clamp(PlayerPrefs.GetInt(KeyTx, (int)TransmissionMode.Automatic), 0, 2);
            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyVol, 0.75f));
            SteeringSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(KeySteer, 1.0f), 0.4f, 2.0f);
            MirrorsEnabled = PlayerPrefs.GetInt(KeyMirrors, 1) == 1;
            StrictRollback = PlayerPrefs.GetInt(KeyRollback, 1) == 1;
            Lighting = (LightingPreset)Mathf.Clamp(PlayerPrefs.GetInt(KeyLighting, 0), 0, 2);
            BestPassTimeSeconds = PlayerPrefs.GetFloat(KeyBestTime, -1f);
            BestPenaltyPoints = PlayerPrefs.GetInt(KeyBestPenalty, 999);
            TotalPasses = PlayerPrefs.GetInt(KeyPassCount, 0);
            GeminiApiKey = PlayerPrefs.GetString(KeyGeminiApiKey, "");
        }

        public static void Save()
        {
            PlayerPrefs.SetInt(KeyTx, (int)Transmission);
            PlayerPrefs.SetFloat(KeyVol, MasterVolume);
            PlayerPrefs.SetFloat(KeySteer, SteeringSensitivity);
            PlayerPrefs.SetInt(KeyMirrors, MirrorsEnabled ? 1 : 0);
            PlayerPrefs.SetInt(KeyRollback, StrictRollback ? 1 : 0);
            PlayerPrefs.SetInt(KeyLighting, (int)Lighting);
            PlayerPrefs.SetString(KeyGeminiApiKey, GeminiApiKey ?? "");
            PlayerPrefs.Save();
        }

        public static void RecordPass(float durationSeconds, int penaltyPoints)
        {
            TotalPasses++;
            PlayerPrefs.SetInt(KeyPassCount, TotalPasses);

            bool betterScore = BestPassTimeSeconds <= 0f ||
                               penaltyPoints < BestPenaltyPoints ||
                               (penaltyPoints == BestPenaltyPoints && durationSeconds < BestPassTimeSeconds);
            if (betterScore)
            {
                BestPassTimeSeconds = durationSeconds;
                BestPenaltyPoints = penaltyPoints;
                PlayerPrefs.SetFloat(KeyBestTime, BestPassTimeSeconds);
                PlayerPrefs.SetInt(KeyBestPenalty, BestPenaltyPoints);
            }
            PlayerPrefs.Save();
        }
    }
}
