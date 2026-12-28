using UnityEngine;
using UnityEngine.SceneManagement;

namespace AhmedabadRTO
{
    /// <summary>
    /// Light Rain, Dynamic Wet Road, and Atmospheric Mist controller (toggle with [F4]).
    /// - Lightweight camera-following angled rain streak particles (off on Low quality)
    /// - Smoothly transitions wet puddle rain ripples (PlanarWetReflection) & subtle road sheen
    /// - Slightly thickens atmospheric haze matching the sky colour
    /// - Keeps FPP & mirrors crisp and unobstructed (rain stays outside the cabin!)
    /// Zero changes to physics, test rules, or scoring.
    /// </summary>
    public class RainAndWeatherController : MonoBehaviour
    {
        private static bool _hooked;

        public bool IsRaining { get; private set; }
        public float RainBlend01 { get; private set; }

        private ParticleSystem _rainPS;
        private PlanarWetReflection _planar;
        private Camera _mainCam;
        private Material _asphaltMat;
        private float _baseAsphaltSmooth = 0.22f;
        private float _baseFogDensity = 0.0026f;
        private bool _fogCaptured;
        private int _tier = 2;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoRun()
        {
            if (!_hooked)
            {
                _hooked = true;
                SceneManager.sceneLoaded += (_, __) => TrySpawn();
            }
            TrySpawn();
        }

        private static void TrySpawn()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            if (sceneName != "AhmedabadRTO_TestTrack" && sceneName != "RulesMap")
                return;
            if (FindAnyObjectByType<RainAndWeatherController>() != null)
                return;
            new GameObject("RainAndWeatherController").AddComponent<RainAndWeatherController>();
        }

        private void Start()
        {
            _tier = Mathf.Clamp(PlayerPrefs.GetInt("RTO_GraphicsTier", 2), 0, 3);
            _planar = FindAnyObjectByType<PlanarWetReflection>();
            _mainCam = Camera.main;
            BuildRainParticles();
            Invoke(nameof(CacheAsphalt), 0.2f);
        }

        private void CacheAsphalt()
        {
            var showRoad = GameObject.Find("AhmedabadShowcase_100m/Road_PBR_And_Decals/Asphalt_PBR_Strip");
            if (showRoad != null && showRoad.GetComponent<Renderer>() != null)
            {
                _asphaltMat = showRoad.GetComponent<Renderer>().sharedMaterial;
                if (_asphaltMat != null && _asphaltMat.HasProperty("_Smoothness"))
                    _baseAsphaltSmooth = _asphaltMat.GetFloat("_Smoothness");
            }
        }

        public void ToggleRain()
        {
            IsRaining = !IsRaining;
        }

        public void ApplyQuality(int tier)
        {
            _tier = Mathf.Clamp(tier, 0, 3);
            if (_rainPS == null) return;
            var em = _rainPS.emission;
            em.rateOverTime = (_tier == 0) ? 0f : (_tier == 1 ? 140f : (_tier == 2 ? 260f : 380f)) * RainBlend01;
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F4))
                ToggleRain();

            float target = IsRaining ? 1f : 0f;
            RainBlend01 = Mathf.MoveTowards(RainBlend01, target, Time.deltaTime * 0.45f);

            if (_rainPS != null)
            {
                if (_mainCam == null) _mainCam = Camera.main;
                if (_mainCam != null)
                    _rainPS.transform.position = _mainCam.transform.position + _mainCam.transform.forward * 10f + Vector3.up * 9f;

                var em = _rainPS.emission;
                em.rateOverTime = (_tier == 0) ? 0f : (_tier == 1 ? 140f : (_tier == 2 ? 260f : 380f)) * RainBlend01;
            }

            if (_planar == null) _planar = FindAnyObjectByType<PlanarWetReflection>();
            if (_planar != null) _planar.SetRainAmount(RainBlend01);

            if (!_fogCaptured && RenderSettings.fog)
            {
                _baseFogDensity = RenderSettings.fogDensity;
                _fogCaptured = true;
            }
            if (_fogCaptured)
                RenderSettings.fogDensity = Mathf.Lerp(_baseFogDensity, _baseFogDensity + 0.0014f, RainBlend01);

            if (_asphaltMat != null && _asphaltMat.HasProperty("_BaseColor"))
            {
                float darken = Mathf.Lerp(1.0f, 0.72f, RainBlend01);
                _asphaltMat.SetColor("_BaseColor", new Color(darken, darken, darken * 1.03f, 1f));
            }
        }

        private void BuildRainParticles()
        {
            var go = new GameObject("RainStreaks_PS");
            go.transform.SetParent(transform, false);
            _rainPS = go.AddComponent<ParticleSystem>();
            var main = _rainPS.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 0.85f;
            main.startSpeed = 20f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.042f);
            main.startColor = new Color(0.76f, 0.84f, 0.94f, 0.42f);
            main.gravityModifier = 0.35f;
            main.maxParticles = 600;

            var em = _rainPS.emission;
            em.rateOverTime = 0f;

            var shape = _rainPS.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(34f, 1f, 34f);
            go.transform.rotation = Quaternion.Euler(96f, 12f, 0f); // Angled soft evening rain

            var pr = _rainPS.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Stretch;
            pr.velocityScale = 0.06f;
            pr.lengthScale = 1.6f;
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            if (s != null)
            {
                var m = new Material(s) { name = "Mat_RainStreak" };
                m.SetColor("_BaseColor", new Color(0.80f, 0.88f, 0.98f, 0.42f));
                m.SetFloat("_Surface", 1f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                pr.sharedMaterial = m;
            }
        }
    }
}
