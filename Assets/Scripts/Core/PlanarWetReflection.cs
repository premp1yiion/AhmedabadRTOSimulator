using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace AhmedabadRTO
{
    /// <summary>
    /// GT7 / Forza-style real planar reflection pass for the wet-road puddles on RulesMap!
    /// Projects pixel-accurate reflections of the player car, glowing red tail lights, mural wall,
    /// buildings, street lamps, and sunset sky into WetRoadPuddle.shader.
    /// Automatically active on HIGH (512px) and ULTRA (768px); off on LOW/MED for rock-solid 60 FPS!
    /// </summary>
    public class PlanarWetReflection : MonoBehaviour
    {
        private const float RoadPlaneY = 0.057f;
        private static bool _hooked;

        private Camera _mainCam;
        private Camera _reflCam;
        private RenderTexture _reflRT;
        private readonly List<Renderer> _puddleRenderers = new List<Renderer>();
        private readonly List<Material> _puddleMats = new List<Material>();
        private int _tier = 2;
        private float _rainAmount;
        private bool _initialized;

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
            if (SceneManager.GetActiveScene().name != "RulesMap") return;
            if (FindAnyObjectByType<PlanarWetReflection>() != null) return;
            new GameObject("PlanarWetReflection").AddComponent<PlanarWetReflection>();
        }

        private void Start()
        {
            _tier = Mathf.Clamp(PlayerPrefs.GetInt("RTO_GraphicsTier", 2), 0, 3);
            Invoke(nameof(BindShowcasePuddles), 0.15f); // Runs cleanly after AhmedabadShowcaseBuilder.Start()
        }

        private void OnDestroy()
        {
            if (_reflRT != null) _reflRT.Release();
        }

        private void BindShowcasePuddles()
        {
            Shader puddleShader = Shader.Find("AhmedabadRTO/WetRoadPuddle");
            if (puddleShader == null) return;

            GameObject roadGroup = GameObject.Find("AhmedabadShowcase_100m/Road_PBR_And_Decals");
            if (roadGroup == null) return;

            _puddleRenderers.Clear();
            _puddleMats.Clear();

            for (int i = 0; i < roadGroup.transform.childCount; i++)
            {
                Transform c = roadGroup.transform.GetChild(i);
                if (!c.name.StartsWith("WetPuddle_")) continue;
                var r = c.GetComponent<Renderer>();
                if (r == null || r.sharedMaterial == null) continue;

                Texture mask = r.sharedMaterial.GetTexture("_BaseMap");
                var pm = new Material(puddleShader) { name = "Mat_PlanarPuddle_" + i };
                if (mask != null) pm.SetTexture("_MaskTex", mask);
                pm.SetColor("_BaseColor", new Color(0.035f, 0.042f, 0.058f, 1f));
                pm.SetFloat("_ReflectionStrength", 0.96f);
                pm.SetFloat("_FresnelF0", 0.10f);
                pm.SetFloat("_HasPlanar", 0f);
                pm.SetFloat("_RainAmount", _rainAmount);
                r.sharedMaterial = pm;

                _puddleRenderers.Add(r);
                _puddleMats.Add(pm);
            }

            CreateReflectionCamera();
            _initialized = true;
            ApplyQuality(_tier);
        }

        private void CreateReflectionCamera()
        {
            var go = new GameObject("PlanarRefl_Cam");
            go.transform.SetParent(transform, false);
            _reflCam = go.AddComponent<Camera>();
            _reflCam.enabled = false;
            _reflCam.clearFlags = CameraClearFlags.Skybox;
            _reflCam.allowHDR = true;
            _reflCam.allowMSAA = false;
            _reflCam.farClipPlane = 240f;
            var data = _reflCam.GetComponent<UniversalAdditionalCameraData>();
            if (data == null) data = _reflCam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
        }

        public void ApplyQuality(int tier)
        {
            _tier = Mathf.Clamp(tier, 0, 3);
            if (!_initialized || _reflCam == null) return;

            bool usePlanar = _tier >= 2; // HIGH (512) & ULTRA (768)
            int res = _tier >= 3 ? 768 : 512;

            if (usePlanar)
            {
                if (_reflRT == null || _reflRT.width != res)
                {
                    if (_reflRT != null) _reflRT.Release();
                    _reflRT = new RenderTexture(res, res, 16, RenderTextureFormat.DefaultHDR)
                    {
                        name = "PlanarWetPuddle_RT",
                        filterMode = FilterMode.Bilinear
                    };
                    _reflCam.targetTexture = _reflRT;
                }
            }

            for (int i = 0; i < _puddleMats.Count; i++)
            {
                _puddleMats[i].SetFloat("_HasPlanar", usePlanar ? 1f : 0f);
                if (usePlanar && _reflRT != null)
                    _puddleMats[i].SetTexture("_ReflectionTex", _reflRT);
            }
        }

        public void SetRainAmount(float rain01)
        {
            _rainAmount = Mathf.Clamp01(rain01);
            for (int i = 0; i < _puddleMats.Count; i++)
                _puddleMats[i].SetFloat("_RainAmount", _rainAmount);
        }

        private void LateUpdate()
        {
            if (!_initialized || _tier < 2 || _reflCam == null || _reflRT == null || _puddleRenderers.Count == 0)
                return;

            if (_mainCam == null) _mainCam = Camera.main;
            if (_mainCam == null) return;

            // Only render planar reflection when player is near the showcase stretch (huge FPS savings!)
            float dx = _mainCam.transform.position.x - (-165f);
            float dz = _mainCam.transform.position.z - (-38f);
            if (dx * dx + dz * dz > 140f * 140f) return;

            // Mirror camera pose cleanly across horizontal puddle plane y = RoadPlaneY
            Vector3 cp = _mainCam.transform.position;
            Vector3 fwd = _mainCam.transform.forward;
            Vector3 up = _mainCam.transform.up;
            _reflCam.transform.position = new Vector3(cp.x, 2f * RoadPlaneY - cp.y, cp.z);
            _reflCam.transform.rotation = Quaternion.LookRotation(new Vector3(fwd.x, -fwd.y, fwd.z), new Vector3(up.x, -up.y, up.z));
            _reflCam.fieldOfView = _mainCam.fieldOfView;
            _reflCam.aspect = _mainCam.aspect;
            _reflCam.nearClipPlane = _mainCam.nearClipPlane;

            // Hide puddles during capture so they never self-occlude
            for (int i = 0; i < _puddleRenderers.Count; i++)
                if (_puddleRenderers[i] != null) _puddleRenderers[i].enabled = false;

            _reflCam.Render();

            for (int i = 0; i < _puddleRenderers.Count; i++)
                if (_puddleRenderers[i] != null) _puddleRenderers[i].enabled = true;

            Matrix4x4 proj = GL.GetGPUProjectionMatrix(_reflCam.projectionMatrix, false);
            Matrix4x4 vp = proj * _reflCam.worldToCameraMatrix;
            Shader.SetGlobalMatrix("_PlanarReflVP", vp);
        }
    }
}
