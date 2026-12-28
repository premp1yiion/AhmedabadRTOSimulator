using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace AhmedabadRTO
{
    /// <summary>
    /// Layered reflection rig for NFS-style glossy clearcoat car paint, dark reflective glass,
    /// chrome trim, and damp asphalt patches:
    /// - A realtime ReflectionProbe that smoothly follows the player car using IndividualFaces
    ///   time-slicing (60 FPS friendly on mid-range PCs).
    /// - Automatically scales probe resolution & refresh mode by Low / Medium / High quality tier.
    /// - Never blocks FPP, mirrors, physics, or rules.
    /// </summary>
    public class CarReflectionProbeRig : MonoBehaviour
    {
        private static bool _hooked;

        private VehicleController _car;
        private ReflectionProbe _followProbe;
        private float _refreshTimer;
        private int _qualityLevel = 2; // 0=Low, 1=Medium, 2=High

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
            if (FindAnyObjectByType<CarReflectionProbeRig>() != null)
                return;
            new GameObject("CarReflectionProbeRig").AddComponent<CarReflectionProbeRig>();
        }

        private void Start()
        {
            _car = FindAnyObjectByType<VehicleController>();
            CreateFollowProbe();
            _qualityLevel = Mathf.Clamp(PlayerPrefs.GetInt("RTO_GraphicsTier", 2), 0, 3);
            ApplyQuality(_qualityLevel);

            // Force an immediate initial environment capture so paint/glass reflect the sky on Frame 1
            if (_followProbe != null)
                _followProbe.RenderProbe();
        }

        private void CreateFollowProbe()
        {
            var go = new GameObject("PlayerCar_RealtimeProbe");
            go.transform.SetParent(transform, false);
            _followProbe = go.AddComponent<ReflectionProbe>();
            _followProbe.mode = ReflectionProbeMode.Realtime;
            _followProbe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            _followProbe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            _followProbe.size = new Vector3(14f, 8f, 14f);
            _followProbe.boxProjection = false;
            _followProbe.nearClipPlane = 1.65f; // Clears the player car shell so paint reflects sky & street!
            _followProbe.farClipPlane = 240f;
            _followProbe.hdr = true;
            _followProbe.intensity = 1.18f;
            _followProbe.importance = 2; // Outranks ambient street probes on the player car
            _followProbe.clearFlags = ReflectionProbeClearFlags.Skybox;

            if (_car != null)
                go.transform.position = _car.transform.position + Vector3.up * 1.15f;
        }

        public void BindVehicle(VehicleController v) => _car = v;

        public void ApplyQuality(int tier)
        {
            _qualityLevel = Mathf.Clamp(tier, 0, 3);
            if (_followProbe == null) return;

            if (_qualityLevel == 0) // Low: static one-shot sky/surroundings probe
            {
                _followProbe.resolution = 64;
                _followProbe.intensity = 0.95f;
                _followProbe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
                _followProbe.RenderProbe();
            }
            else if (_qualityLevel == 1) // Medium: smooth 128px time-sliced updates
            {
                _followProbe.resolution = 128;
                _followProbe.intensity = 1.15f;
                _followProbe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
                _followProbe.RenderProbe();
            }
            else if (_qualityLevel == 2) // High: crisp 256px time-sliced updates
            {
                _followProbe.resolution = 256;
                _followProbe.intensity = 1.25f;
                _followProbe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
                _followProbe.RenderProbe();
            }
            else // Ultra: razor-sharp 512px time-sliced reflections!
            {
                _followProbe.resolution = 512;
                _followProbe.intensity = 1.32f;
                _followProbe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
                _followProbe.RenderProbe();
            }
        }

        private void LateUpdate()
        {
            if (_followProbe == null) return;
            if (_car == null)
            {
                _car = FindAnyObjectByType<VehicleController>();
                if (_car == null) return;
            }

            _followProbe.transform.position = _car.transform.position + Vector3.up * 1.18f;

            // Refresh periodically so the car picks up changing trees, lamps, buildings & underpass walls
            if (_qualityLevel <= 0) return;
            float interval = _qualityLevel == 1 ? 0.55f : 0.25f;
            _refreshTimer += Time.unscaledDeltaTime;
            if (_refreshTimer >= interval)
            {
                _refreshTimer = 0f;
                _followProbe.RenderProbe();
            }
        }
    }
}
