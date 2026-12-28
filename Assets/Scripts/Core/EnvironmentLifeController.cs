using UnityEngine;
using UnityEngine.Rendering;

namespace AhmedabadRTO
{
    /// <summary>
    /// Adds subtle living motion to the Ahmedabad RTO compound: fluttering flag,
    /// panning CCTV camera housings, and live time-of-day lighting presets.
    /// </summary>
    public class EnvironmentLifeController : MonoBehaviour
    {
        public Light sunLight;
        public Transform[] cctvHeads;
        public Transform[] flagStrips;
        public Light[] lampLights;

        public LightingPreset currentPreset = LightingPreset.AfternoonSun;

        private Quaternion[] _cctvBaseRots;
        private Vector3[] _flagBasePos;

        private void Awake()
        {
            if (cctvHeads != null && cctvHeads.Length > 0)
            {
                _cctvBaseRots = new Quaternion[cctvHeads.Length];
                for (int i = 0; i < cctvHeads.Length; i++)
                    if (cctvHeads[i] != null) _cctvBaseRots[i] = cctvHeads[i].localRotation;
            }
            if (flagStrips != null && flagStrips.Length > 0)
            {
                _flagBasePos = new Vector3[flagStrips.Length];
                for (int i = 0; i < flagStrips.Length; i++)
                    if (flagStrips[i] != null) _flagBasePos[i] = flagStrips[i].localPosition;
            }
        }

        private void Update()
        {
            float t = Time.time;
            if (cctvHeads != null && _cctvBaseRots != null)
            {
                for (int i = 0; i < cctvHeads.Length; i++)
                {
                    if (cctvHeads[i] == null) continue;
                    float sway = Mathf.Sin(t * 0.45f + i * 1.4f) * 28f;
                    cctvHeads[i].localRotation = _cctvBaseRots[i] * Quaternion.Euler(0f, sway, 0f);
                }
            }

            if (flagStrips != null && _flagBasePos != null)
            {
                for (int i = 0; i < flagStrips.Length; i++)
                {
                    if (flagStrips[i] == null) continue;
                    float wave = Mathf.Sin(t * 3.8f + i * 0.9f) * 0.08f;
                    flagStrips[i].localPosition = _flagBasePos[i] + new Vector3(0f, 0f, wave);
                }
            }
        }

        public void ApplyLightingPreset(LightingPreset preset)
        {
            currentPreset = preset;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;

            if (preset == LightingPreset.AfternoonSun)
            {
                if (sunLight != null)
                {
                    sunLight.color = new Color(1.0f, 0.95f, 0.86f);
                    sunLight.intensity = 1.45f;
                    sunLight.transform.rotation = Quaternion.Euler(46f, -38f, 0f);
                }
                RenderSettings.ambientSkyColor = new Color(0.68f, 0.80f, 0.96f);
                RenderSettings.ambientEquatorColor = new Color(0.72f, 0.69f, 0.62f);
                RenderSettings.ambientGroundColor = new Color(0.38f, 0.34f, 0.28f);
                RenderSettings.fogColor = new Color(0.84f, 0.86f, 0.88f);
                RenderSettings.fogDensity = 0.0022f;
                SetLamps(false);
            }
            else if (preset == LightingPreset.GoldenDusk)
            {
                if (sunLight != null)
                {
                    sunLight.color = new Color(1.0f, 0.68f, 0.38f);
                    sunLight.intensity = 1.05f;
                    sunLight.transform.rotation = Quaternion.Euler(14f, -68f, 0f);
                }
                RenderSettings.ambientSkyColor = new Color(0.78f, 0.56f, 0.44f);
                RenderSettings.ambientEquatorColor = new Color(0.55f, 0.42f, 0.36f);
                RenderSettings.ambientGroundColor = new Color(0.24f, 0.19f, 0.16f);
                RenderSettings.fogColor = new Color(0.76f, 0.58f, 0.46f);
                RenderSettings.fogDensity = 0.0038f;
                SetLamps(true);
            }
            else // NightTest
            {
                if (sunLight != null)
                {
                    sunLight.color = new Color(0.55f, 0.66f, 0.92f);
                    sunLight.intensity = 0.32f;
                    sunLight.transform.rotation = Quaternion.Euler(34f, 120f, 0f);
                }
                RenderSettings.ambientSkyColor = new Color(0.10f, 0.14f, 0.24f);
                RenderSettings.ambientEquatorColor = new Color(0.08f, 0.10f, 0.15f);
                RenderSettings.ambientGroundColor = new Color(0.05f, 0.05f, 0.07f);
                RenderSettings.fogColor = new Color(0.06f, 0.08f, 0.14f);
                RenderSettings.fogDensity = 0.0045f;
                SetLamps(true);
            }
        }

        private void SetLamps(bool on)
        {
            if (lampLights == null) return;
            for (int i = 0; i < lampLights.Length; i++)
                if (lampLights[i] != null) lampLights[i].enabled = on;
        }
    }
}
