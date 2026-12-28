using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace AhmedabadRTO
{
    /// <summary>
    /// Next-gen URP atmospheric lighting, procedural sunset skybox, ACES post-processing,
    /// TAA (SMAA on Low), high-speed-only motion blur (off in FPP & Top-Down parking),
    /// subtle sun flare, live FPS readout, and persisted Low/Medium/High quality toggle [F2].
    /// Self-bootstraps on both AhmedabadRTO_TestTrack and RulesMap without overwriting scenes.
    /// </summary>
    public class ShaderPackLighting : MonoBehaviour
    {
        private const string SkyboxShaderName = "AhmedabadRTO/BSLSunsetSkybox";
        private const string QualityPrefKey = "RTO_GraphicsTier";

        private static bool _sceneHooked;

        private Light _sunLight;
        private EnvironmentLifeController _envLife;
        private CameraSwitcher _camSwitcher;
        private VehicleController _vehicle;
        private CarReflectionProbeRig _probeRig;
        private Camera _mainCam;
        private UniversalAdditionalCameraData _mainCamData;

        private Material _skyboxMat;
        private Volume _volume;
        private VolumeProfile _profile;
        private Tonemapping _tonemapping;
        private Bloom _bloom;
        private ColorAdjustments _colorAdjust;
        private SplitToning _splitToning;
        private Vignette _vignette;
        private MotionBlur _motionBlur;

        private Texture2D _flareTex;
        private Texture2D _ghostTex;
        private LightingPreset _appliedPreset;
        private bool _presetApplied;
        private float _appliedBloomIntensity = 0.28f;
        private float _appliedBloomThreshold = 1.12f;
        private float _flareAlpha;
        private Vector2 _sunScreenPos;

        // Quality (0=Low, 1=Med, 2=High, 3=Ultra) & live FPS readout
        private int _qualityTier = 2; // 0=Low, 1=Medium, 2=High, 3=Ultra
        private PlanarWetReflection _planarRefl;
        private RainAndWeatherController _rainCtrl;
        private Light _giBounceLight;
        private float _fpsSmooth = 60f;
        private GUIStyle _pillStyle;
        private GUIStyle _fpsStyle;
        private Texture2D _pillBg;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoRun()
        {
            if (!_sceneHooked)
            {
                _sceneHooked = true;
                SceneManager.sceneLoaded += (_, __) => TrySpawn();
            }
            TrySpawn();
        }

        private static void TrySpawn()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            if (sceneName != "AhmedabadRTO_TestTrack" && sceneName != "RulesMap")
                return;
            if (FindAnyObjectByType<ShaderPackLighting>() != null)
                return;
            new GameObject("ShaderPackLighting").AddComponent<ShaderPackLighting>();
        }

        private void Start()
        {
            SettingsManager.Load();
            _qualityTier = Mathf.Clamp(PlayerPrefs.GetInt(QualityPrefKey, 2), 0, 3);

            CacheReferences();
            SetupSkybox();
            SetupVolume();
            SetupGroundBounceLight();
            ConfigureCameras();
            BuildFlareTextures();
            ApplyPreset(SettingsManager.Lighting);
            ApplyQualityTier(_qualityTier, false);
        }

        private void OnDestroy()
        {
            if (_skyboxMat != null) Destroy(_skyboxMat);
            if (_profile != null) Destroy(_profile);
            if (_flareTex != null) Destroy(_flareTex);
            if (_ghostTex != null) Destroy(_ghostTex);
            if (_pillBg != null) Destroy(_pillBg);
        }

        private void CacheReferences()
        {
            _envLife = FindAnyObjectByType<EnvironmentLifeController>();
            _camSwitcher = FindAnyObjectByType<CameraSwitcher>();
            _vehicle = FindAnyObjectByType<VehicleController>();
            _probeRig = FindAnyObjectByType<CarReflectionProbeRig>();
            _mainCam = _camSwitcher != null && _camSwitcher.mainCamera != null
                ? _camSwitcher.mainCamera
                : Camera.main;

            if (_envLife != null && _envLife.sunLight != null)
                _sunLight = _envLife.sunLight;
            else if (RenderSettings.sun != null)
                _sunLight = RenderSettings.sun;
            else
            {
                var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
                for (int i = 0; i < lights.Length; i++)
                {
                    if (lights[i].type == LightType.Directional)
                    {
                        _sunLight = lights[i];
                        break;
                    }
                }
            }
        }

        private void SetupSkybox()
        {
            Shader skyShader = Shader.Find(SkyboxShaderName);
            if (skyShader == null)
            {
                Debug.LogWarning("[ShaderPackLighting] Shader '" + SkyboxShaderName + "' not found; keeping existing skybox.");
                return;
            }

            _skyboxMat = new Material(skyShader) { name = "Mat_BSLSunsetSkybox_Runtime" };
            RenderSettings.skybox = _skyboxMat;
            if (_sunLight != null) RenderSettings.sun = _sunLight;
        }

        private void SetupVolume()
        {
            var volGo = new GameObject("ShaderPackGlobalVolume");
            volGo.transform.SetParent(transform, false);
            _volume = volGo.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 10f;
            _volume.weight = 1f;

            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _profile.name = "ShaderPack_RuntimeProfile";

            _tonemapping = _profile.Add<Tonemapping>(true);
            _tonemapping.mode.Override(TonemappingMode.ACES);

            _bloom = _profile.Add<Bloom>(true);
            _bloom.threshold.Override(1.08f);
            _bloom.intensity.Override(0.26f);
            _bloom.scatter.Override(0.60f);
            _bloom.highQualityFiltering.Override(true);
            _bloom.clamp.Override(6f);

            _colorAdjust = _profile.Add<ColorAdjustments>(true);
            _colorAdjust.postExposure.Override(0.08f);
            _colorAdjust.contrast.Override(14f);
            _colorAdjust.saturation.Override(14f);
            _colorAdjust.colorFilter.Override(new Color(1.0f, 0.96f, 0.92f));

            _splitToning = _profile.Add<SplitToning>(true);
            _splitToning.shadows.Override(new Color(0.32f, 0.44f, 0.72f)); // cool slate-blue shadows
            _splitToning.highlights.Override(new Color(1.0f, 0.78f, 0.52f)); // warm golden sun highlights
            _splitToning.balance.Override(-12f);

            _vignette = _profile.Add<Vignette>(true);
            _vignette.color.Override(new Color(0.04f, 0.04f, 0.08f));
            _vignette.intensity.Override(0.15f);
            _vignette.smoothness.Override(0.58f);

            // Speed-gated motion blur (keeps car sharp relative to camera; OFF in FPP & TopDown parking)
            _motionBlur = _profile.Add<MotionBlur>(true);
            _motionBlur.quality.Override(MotionBlurQuality.Medium);
            _motionBlur.intensity.Override(0f);
            _motionBlur.clamp.Override(0.04f);

            _volume.profile = _profile;
        }

        private void ConfigureCameras()
        {
            if (_mainCam != null)
            {
                _mainCam.allowHDR = true;
                _mainCamData = _mainCam.GetComponent<UniversalAdditionalCameraData>();
                if (_mainCamData == null) _mainCamData = _mainCam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                _mainCamData.renderPostProcessing = true;
                _mainCamData.antialiasing = _qualityTier == 0
                    ? AntialiasingMode.SubpixelMorphologicalAntiAliasing
                    : AntialiasingMode.TemporalAntiAliasing;
                _mainCamData.antialiasingQuality = AntialiasingQuality.Medium;
            }

            // Keep wing and rear-view mirrors crystal clear with zero bloom/glare/blur
            if (_camSwitcher != null && _camSwitcher.mirrorCameras != null)
            {
                for (int i = 0; i < _camSwitcher.mirrorCameras.Length; i++)
                {
                    Camera mc = _camSwitcher.mirrorCameras[i];
                    if (mc == null) continue;
                    var data = mc.GetComponent<UniversalAdditionalCameraData>();
                    if (data == null) data = mc.gameObject.AddComponent<UniversalAdditionalCameraData>();
                    data.renderPostProcessing = false;
                    data.antialiasing = AntialiasingMode.None;
                }
            }
        }

        public void BindVehicle(VehicleController v) => _vehicle = v;

        private void SetupGroundBounceLight()
        {
            // Cheap, shadowless upward ground-bounce directional fill simulating warm indirect GI bounce!
            var go = new GameObject("GI_GroundBounceFill");
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(-52f, -110f, 0f);
            _giBounceLight = go.AddComponent<Light>();
            _giBounceLight.type = LightType.Directional;
            _giBounceLight.shadows = LightShadows.None;
            _giBounceLight.color = new Color(0.95f, 0.72f, 0.50f);
            _giBounceLight.intensity = 0.22f;
        }

        public void ApplyQualityTier(int tier, bool save = true)
        {
            _qualityTier = Mathf.Clamp(tier, 0, 3);
            if (save)
            {
                PlayerPrefs.SetInt(QualityPrefKey, _qualityTier);
                PlayerPrefs.Save();
            }

            var urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset
                      ?? GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;

            if (_qualityTier == 0) // Low
            {
                if (urp != null) { urp.renderScale = 0.85f; urp.shadowDistance = 75f; urp.shadowCascadeCount = 2; }
                QualitySettings.lodBias = 0.8f;
                if (_bloom != null) _bloom.highQualityFiltering.Override(false);
                if (_mainCamData != null) _mainCamData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            }
            else if (_qualityTier == 1) // Medium (60 FPS balanced)
            {
                if (urp != null) { urp.renderScale = 1.0f; urp.shadowDistance = 120f; urp.shadowCascadeCount = 3; }
                QualitySettings.lodBias = 1.2f;
                if (_bloom != null) _bloom.highQualityFiltering.Override(true);
                if (_mainCamData != null) _mainCamData.antialiasing = AntialiasingMode.TemporalAntiAliasing;
            }
            else if (_qualityTier == 2) // High (planar wet reflections!)
            {
                if (urp != null) { urp.renderScale = 1.0f; urp.shadowDistance = 160f; urp.shadowCascadeCount = 3; }
                QualitySettings.lodBias = 1.8f;
                if (_bloom != null) _bloom.highQualityFiltering.Override(true);
                if (_mainCamData != null) _mainCamData.antialiasing = AntialiasingMode.TemporalAntiAliasing;
            }
            else // Ultra (GT7 / FH6 showcase tier!)
            {
                if (urp != null) { urp.renderScale = 1.0f; urp.shadowDistance = 190f; urp.shadowCascadeCount = 3; }
                QualitySettings.lodBias = 2.2f;
                if (_bloom != null) _bloom.highQualityFiltering.Override(true);
                if (_mainCamData != null)
                {
                    _mainCamData.antialiasing = AntialiasingMode.TemporalAntiAliasing;
                    _mainCamData.antialiasingQuality = AntialiasingQuality.High;
                }
            }

            if (_probeRig == null) _probeRig = FindAnyObjectByType<CarReflectionProbeRig>();
            if (_probeRig != null) _probeRig.ApplyQuality(_qualityTier);
            if (_planarRefl == null) _planarRefl = FindAnyObjectByType<PlanarWetReflection>();
            if (_planarRefl != null) _planarRefl.ApplyQuality(_qualityTier);
            if (_rainCtrl == null) _rainCtrl = FindAnyObjectByType<RainAndWeatherController>();
            if (_rainCtrl != null) _rainCtrl.ApplyQuality(_qualityTier);
        }

        public void ApplyPreset(LightingPreset preset)
        {
            _appliedPreset = preset;
            _presetApplied = true;

            if (_envLife != null) _envLife.ApplyLightingPreset(preset);
            else ApplyFallbackLighting(preset);

            // Dramatic warm low side-sun slicing across the road & buildings in Sunset mode
            if (_sunLight != null)
            {
                _sunLight.shadows = LightShadows.Soft;
                if (preset == LightingPreset.GoldenDusk)
                {
                    _sunLight.color = new Color(1.0f, 0.56f, 0.24f);
                    _sunLight.intensity = QualitySettings.activeColorSpace == ColorSpace.Linear ? 2.65f : 1.75f;
                    _sunLight.shadowStrength = 0.90f;
                    _sunLight.transform.rotation = Quaternion.Euler(11.5f, 68f, 0f); // Strong grazing cross-light!
                }
                else if (preset == LightingPreset.AfternoonSun)
                {
                    _sunLight.shadowStrength = 0.84f;
                }
                else
                {
                    _sunLight.shadowStrength = 0.65f;
                }
            }

            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.reflectionIntensity = QualitySettings.activeColorSpace == ColorSpace.Linear ? 1.25f : 1.15f;
            UpdateSkyboxPalette(preset);
            UpdatePostProcessPalette(preset);
            SyncSunDirection();
        }

        private void ApplyFallbackLighting(LightingPreset preset)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;

            if (preset == LightingPreset.GoldenDusk)
            {
                RenderSettings.ambientSkyColor = new Color(0.24f, 0.35f, 0.66f);
                RenderSettings.ambientEquatorColor = new Color(0.46f, 0.34f, 0.42f);
                RenderSettings.ambientGroundColor = new Color(0.14f, 0.13f, 0.19f);
                RenderSettings.fogColor = new Color(0.76f, 0.50f, 0.44f);
                RenderSettings.fogDensity = 0.0026f;
            }
            else if (preset == LightingPreset.AfternoonSun)
            {
                RenderSettings.ambientSkyColor = new Color(0.68f, 0.80f, 0.96f);
                RenderSettings.ambientEquatorColor = new Color(0.72f, 0.69f, 0.62f);
                RenderSettings.ambientGroundColor = new Color(0.38f, 0.34f, 0.28f);
                RenderSettings.fogColor = new Color(0.84f, 0.86f, 0.88f);
                RenderSettings.fogDensity = 0.0022f;
            }
            else
            {
                RenderSettings.ambientSkyColor = new Color(0.08f, 0.12f, 0.24f);
                RenderSettings.ambientEquatorColor = new Color(0.07f, 0.09f, 0.16f);
                RenderSettings.ambientGroundColor = new Color(0.04f, 0.04f, 0.07f);
                RenderSettings.fogColor = new Color(0.06f, 0.08f, 0.14f);
                RenderSettings.fogDensity = 0.0042f;
            }
        }

        private void UpdateSkyboxPalette(LightingPreset preset)
        {
            if (_skyboxMat == null) return;

            if (preset == LightingPreset.GoldenDusk)
            {
                _skyboxMat.SetColor("_ZenithColor", new Color(0.08f, 0.14f, 0.36f));
                _skyboxMat.SetColor("_UpperMidColor", new Color(0.30f, 0.21f, 0.46f));
                _skyboxMat.SetColor("_LowerMidColor", new Color(0.80f, 0.36f, 0.34f));
                _skyboxMat.SetColor("_HorizonColor", new Color(1.00f, 0.58f, 0.24f));
                _skyboxMat.SetColor("_GroundColor", new Color(0.12f, 0.12f, 0.18f));
                _skyboxMat.SetColor("_SunColor", new Color(1.0f, 0.90f, 0.66f));
                _skyboxMat.SetColor("_SunGlowColor", new Color(1.0f, 0.50f, 0.18f));
                _skyboxMat.SetColor("_CloudLitColor", new Color(1.0f, 0.74f, 0.44f));
                _skyboxMat.SetColor("_CloudShadowColor", new Color(0.28f, 0.24f, 0.42f));
                _skyboxMat.SetFloat("_CloudCoverage", 0.46f);
                _skyboxMat.SetFloat("_CloudSpeed", 0.012f);
                _skyboxMat.SetFloat("_Exposure", QualitySettings.activeColorSpace == ColorSpace.Linear ? 1.12f : 1.15f);
            }
            else if (preset == LightingPreset.AfternoonSun)
            {
                _skyboxMat.SetColor("_ZenithColor", new Color(0.18f, 0.44f, 0.84f));
                _skyboxMat.SetColor("_UpperMidColor", new Color(0.38f, 0.62f, 0.92f));
                _skyboxMat.SetColor("_LowerMidColor", new Color(0.66f, 0.80f, 0.95f));
                _skyboxMat.SetColor("_HorizonColor", new Color(0.86f, 0.89f, 0.92f));
                _skyboxMat.SetColor("_GroundColor", new Color(0.36f, 0.34f, 0.30f));
                _skyboxMat.SetColor("_SunColor", new Color(1.0f, 0.97f, 0.88f));
                _skyboxMat.SetColor("_SunGlowColor", new Color(1.0f, 0.90f, 0.68f));
                _skyboxMat.SetColor("_CloudLitColor", new Color(1.0f, 0.98f, 0.95f));
                _skyboxMat.SetColor("_CloudShadowColor", new Color(0.68f, 0.76f, 0.88f));
                _skyboxMat.SetFloat("_CloudCoverage", 0.40f);
                _skyboxMat.SetFloat("_CloudSpeed", 0.010f);
                _skyboxMat.SetFloat("_Exposure", 1.05f);
            }
            else
            {
                _skyboxMat.SetColor("_ZenithColor", new Color(0.02f, 0.03f, 0.09f));
                _skyboxMat.SetColor("_UpperMidColor", new Color(0.04f, 0.06f, 0.14f));
                _skyboxMat.SetColor("_LowerMidColor", new Color(0.07f, 0.09f, 0.18f));
                _skyboxMat.SetColor("_HorizonColor", new Color(0.10f, 0.12f, 0.22f));
                _skyboxMat.SetColor("_GroundColor", new Color(0.03f, 0.03f, 0.05f));
                _skyboxMat.SetColor("_SunColor", new Color(0.76f, 0.84f, 1.0f));
                _skyboxMat.SetColor("_SunGlowColor", new Color(0.28f, 0.38f, 0.66f));
                _skyboxMat.SetColor("_CloudLitColor", new Color(0.16f, 0.20f, 0.32f));
                _skyboxMat.SetColor("_CloudShadowColor", new Color(0.04f, 0.05f, 0.10f));
                _skyboxMat.SetFloat("_CloudCoverage", 0.32f);
                _skyboxMat.SetFloat("_CloudSpeed", 0.006f);
                _skyboxMat.SetFloat("_Exposure", 0.95f);
            }
        }

        private void UpdatePostProcessPalette(LightingPreset preset)
        {
            if (_profile == null) return;
            bool lin = QualitySettings.activeColorSpace == ColorSpace.Linear;

            if (preset == LightingPreset.GoldenDusk)
            {
                if (_giBounceLight != null) { _giBounceLight.color = new Color(1.0f, 0.70f, 0.44f); _giBounceLight.intensity = 0.24f; }
                _appliedBloomThreshold = lin ? 1.12f : 1.05f;
                _appliedBloomIntensity = lin ? 0.28f : 0.26f;
                _colorAdjust.postExposure.Override(lin ? 0.18f : 0.08f);
                _colorAdjust.contrast.Override(lin ? 15f : 13f);
                _colorAdjust.saturation.Override(14f);
                _colorAdjust.colorFilter.Override(new Color(1.0f, 0.96f, 0.91f));
                _splitToning.shadows.Override(new Color(0.32f, 0.44f, 0.72f));
                _splitToning.highlights.Override(new Color(1.0f, 0.78f, 0.52f));
                _vignette.intensity.Override(0.15f);
            }
            else if (preset == LightingPreset.AfternoonSun)
            {
                if (_giBounceLight != null) { _giBounceLight.color = new Color(0.92f, 0.88f, 0.80f); _giBounceLight.intensity = 0.22f; }
                _appliedBloomThreshold = 1.18f;
                _appliedBloomIntensity = 0.18f;
                _colorAdjust.postExposure.Override(lin ? 0.05f : 0.0f);
                _colorAdjust.contrast.Override(10f);
                _colorAdjust.saturation.Override(8f);
                _colorAdjust.colorFilter.Override(new Color(1.0f, 0.99f, 0.97f));
                _splitToning.shadows.Override(new Color(0.46f, 0.52f, 0.62f));
                _splitToning.highlights.Override(new Color(1.0f, 0.96f, 0.88f));
                _vignette.intensity.Override(0.12f);
            }
            else
            {
                if (_giBounceLight != null) { _giBounceLight.color = new Color(0.24f, 0.34f, 0.56f); _giBounceLight.intensity = 0.14f; }
                _appliedBloomThreshold = 0.95f;
                _appliedBloomIntensity = 0.34f;
                _colorAdjust.postExposure.Override(0.24f);
                _colorAdjust.contrast.Override(10f);
                _colorAdjust.saturation.Override(6f);
                _colorAdjust.colorFilter.Override(new Color(0.90f, 0.94f, 1.0f));
                _splitToning.shadows.Override(new Color(0.30f, 0.40f, 0.68f));
                _splitToning.highlights.Override(new Color(0.86f, 0.90f, 1.0f));
                _vignette.intensity.Override(0.18f);
            }
            ApplyBloomForCameraMode();
        }

        private void SyncSunDirection()
        {
            if (_skyboxMat == null || _sunLight == null) return;
            Vector3 sunDir = -_sunLight.transform.forward;
            if (sunDir.sqrMagnitude > 0.0001f)
            {
                sunDir.Normalize();
                _skyboxMat.SetVector("_SunDir", new Vector4(sunDir.x, sunDir.y, sunDir.z, 0f));
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt > 0.0001f)
                _fpsSmooth = Mathf.Lerp(_fpsSmooth, 1f / dt, Mathf.Clamp01(dt * 4f));

            // F2 cycles Low / Medium / High / Ultra; F3 cycles Sunset / Daylight / Night
            if (Input.GetKeyDown(KeyCode.F2))
                ApplyQualityTier((_qualityTier + 1) % 4, true);
            if (Input.GetKeyDown(KeyCode.F3))
            {
                LightingPreset next = _appliedPreset == LightingPreset.GoldenDusk ? LightingPreset.AfternoonSun
                                    : _appliedPreset == LightingPreset.AfternoonSun ? LightingPreset.NightTest
                                    : LightingPreset.GoldenDusk;
                SettingsManager.Lighting = next;
                SettingsManager.Save();
                ApplyPreset(next);
            }

            if (_envLife != null && _presetApplied && _envLife.currentPreset != _appliedPreset)
            {
                _appliedPreset = _envLife.currentPreset;
                UpdateSkyboxPalette(_appliedPreset);
                UpdatePostProcessPalette(_appliedPreset);
            }

            SyncSunDirection();
            ApplyBloomForCameraMode();
            UpdateMotionBlurState();
            UpdateSunFlareState();
        }

        private void ApplyBloomForCameraMode()
        {
            if (_bloom == null) return;
            bool isFpp = _camSwitcher != null && _camSwitcher.currentMode == CameraViewMode.FirstPerson;
            if (isFpp)
            {
                // Keep driver view razor-sharp with minimal bloom & zero white glare
                _bloom.threshold.Override(_appliedBloomThreshold + 0.40f);
                _bloom.intensity.Override(_appliedBloomIntensity * 0.18f);
            }
            else
            {
                _bloom.threshold.Override(_appliedBloomThreshold);
                _bloom.intensity.Override(_appliedBloomIntensity);
            }
        }

        private void UpdateMotionBlurState()
        {
            if (_motionBlur == null) return;

            bool allowBlur = _qualityTier >= 1;
            if (_camSwitcher != null &&
                (_camSwitcher.currentMode == CameraViewMode.FirstPerson ||
                 _camSwitcher.currentMode == CameraViewMode.TopDown))
            {
                allowBlur = false;
            }

            float target = 0f;
            if (allowBlur && _vehicle != null)
            {
                float spd = _vehicle.Telemetry.speedKmh;
                float t = Mathf.InverseLerp(32f, 105f, spd);
                target = t * (_qualityTier == 2 ? 0.34f : 0.22f);
            }
            _motionBlur.intensity.Override(Mathf.Lerp(_motionBlur.intensity.value, target, Time.unscaledDeltaTime * 6f));
        }

        private void UpdateSunFlareState()
        {
            float targetAlpha = 0f;
            bool isFpp = _camSwitcher != null && _camSwitcher.currentMode == CameraViewMode.FirstPerson;
            if (!isFpp && _mainCam != null && _sunLight != null && _appliedPreset != LightingPreset.NightTest)
            {
                Vector3 sunDir = -_sunLight.transform.forward;
                Vector3 farSunWorld = _mainCam.transform.position + sunDir * 500f;
                Vector3 vp = _mainCam.WorldToViewportPoint(farSunWorld);

                if (vp.z > 0f && vp.x > -0.15f && vp.x < 1.15f && vp.y > -0.15f && vp.y < 1.15f)
                {
                    float edgeX = Mathf.Clamp01(1f - Mathf.Max(0f, Mathf.Abs(vp.x - 0.5f) - 0.35f) / 0.30f);
                    float edgeY = Mathf.Clamp01(1f - Mathf.Max(0f, Mathf.Abs(vp.y - 0.5f) - 0.35f) / 0.30f);
                    float viewDot = Mathf.Clamp01(Vector3.Dot(_mainCam.transform.forward, sunDir));
                    float horizonBoost = _appliedPreset == LightingPreset.GoldenDusk ? 1.0f : 0.65f;

                    bool occluded = false;
                    Ray ray = new Ray(_mainCam.transform.position + sunDir * 0.6f, sunDir);
                    if (Physics.Raycast(ray, out RaycastHit hit, 220f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (_vehicle == null || !hit.transform.IsChildOf(_vehicle.transform))
                            occluded = true;
                    }

                    if (!occluded)
                    {
                        targetAlpha = edgeX * edgeY * Mathf.Pow(viewDot, 4f) * 0.25f * horizonBoost;
                        _sunScreenPos = new Vector2(vp.x * Screen.width, (1f - vp.y) * Screen.height);
                    }
                }
            }

            _flareAlpha = Mathf.Lerp(_flareAlpha, targetAlpha, Time.unscaledDeltaTime * 7f);
        }

        private void OnGUI()
        {
            if (Event.current.type == EventType.Repaint && _flareAlpha >= 0.005f && _flareTex != null)
            {
                Color prev = GUI.color;
                Color tint = _appliedPreset == LightingPreset.GoldenDusk
                    ? new Color(1.0f, 0.72f, 0.36f, _flareAlpha)
                    : new Color(1.0f, 0.94f, 0.78f, _flareAlpha * 0.8f);

                float size = Mathf.Min(Screen.width, Screen.height) * 0.55f;
                GUI.color = tint;
                GUI.DrawTexture(new Rect(_sunScreenPos.x - size * 0.5f, _sunScreenPos.y - size * 0.5f, size, size), _flareTex);

                if (_ghostTex != null)
                {
                    Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                    Vector2 axis = center - _sunScreenPos;

                    Vector2 g1 = center + axis * 0.38f;
                    float s1 = size * 0.12f;
                    GUI.color = new Color(1.0f, 0.62f, 0.34f, _flareAlpha * 0.38f);
                    GUI.DrawTexture(new Rect(g1.x - s1 * 0.5f, g1.y - s1 * 0.5f, s1, s1), _ghostTex);

                    Vector2 g2 = center + axis * 0.78f;
                    float s2 = size * 0.18f;
                    GUI.color = new Color(0.68f, 0.78f, 1.0f, _flareAlpha * 0.24f);
                    GUI.DrawTexture(new Rect(g2.x - s2 * 0.5f, g2.y - s2 * 0.5f, s2, s2), _ghostTex);
                }
                GUI.color = prev;
            }

            // Compact unobtrusive Graphics Quality + live FPS pill (bottom-left corner)
            DrawQualityFpsPill();
        }

        private void DrawQualityFpsPill()
        {
            if (_pillStyle == null)
            {
                _pillBg = new Texture2D(1, 1);
                _pillBg.SetPixel(0, 0, new Color(0.05f, 0.07f, 0.11f, 0.62f));
                _pillBg.Apply();

                _pillStyle = new GUIStyle(GUI.skin.box)
                {
                    normal = { background = _pillBg, textColor = Color.white },
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 11,
                    fontStyle = FontStyle.Bold,
                    padding = new RectOffset(6, 6, 2, 2)
                };
                _fpsStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 11,
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = new Color(0.75f, 1f, 0.78f) }
                };
            }

            string tierName = _qualityTier == 0 ? "LOW" : (_qualityTier == 1 ? "MED" : (_qualityTier == 2 ? "HIGH" : "ULTRA"));
            string todName = _appliedPreset == LightingPreset.GoldenDusk ? "SUNSET" : (_appliedPreset == LightingPreset.AfternoonSun ? "DAY" : "NIGHT");
            string wx = (_rainCtrl != null && _rainCtrl.IsRaining) ? "RAIN" : "DRY";
            string cs = QualitySettings.activeColorSpace == ColorSpace.Linear ? "LIN" : "GAM";
            float y = Screen.height - 30f;
            if (GUI.Button(new Rect(10f, y, 300f, 22f), $"{Mathf.RoundToInt(_fpsSmooth)} FPS | {tierName} [F2] | {todName} [F3] | {wx} [F4] | {cs}", _pillStyle))
            {
                ApplyQualityTier((_qualityTier + 1) % 4, true);
            }
        }

        private void BuildFlareTextures()
        {
            const int N = 128;
            _flareTex = new Texture2D(N, N, TextureFormat.RGBA32, false)
            {
                name = "Proc_SunFlare",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[N * N];
            float c = (N - 1) * 0.5f;
            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float core = Mathf.Exp(-r * r * 14f);
                    float halo = Mathf.Pow(Mathf.Clamp01(1f - r), 2.8f) * 0.55f;
                    float streak = Mathf.Exp(-dy * dy * 90f) * Mathf.Clamp01(1f - Mathf.Abs(dx)) * 0.45f;
                    px[y * N + x] = new Color(1f, 0.96f, 0.88f, Mathf.Clamp01(core + halo + streak));
                }
            }
            _flareTex.SetPixels(px);
            _flareTex.Apply(false, true);

            const int G = 64;
            _ghostTex = new Texture2D(G, G, TextureFormat.RGBA32, false)
            {
                name = "Proc_SunGhost",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var gpx = new Color[G * G];
            float gc = (G - 1) * 0.5f;
            for (int y = 0; y < G; y++)
            {
                for (int x = 0; x < G; x++)
                {
                    float dx = (x - gc) / gc;
                    float dy = (y - gc) / gc;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float disc = Mathf.Clamp01(1f - r * r);
                    float ring = Mathf.Exp(-Mathf.Pow((r - 0.72f) * 6.5f, 2f)) * 0.6f;
                    gpx[y * G + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(disc * 0.35f + ring) * (r < 1f ? 1f : 0f));
                }
            }
            _ghostTex.SetPixels(gpx);
            _ghostTex.Apply(false, true);
        }
    }
}
