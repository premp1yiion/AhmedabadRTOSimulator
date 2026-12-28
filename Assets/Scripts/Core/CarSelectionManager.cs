using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AhmedabadRTO
{
    /// <summary>
    /// Persistent "Select Car" Main Menu screen & runtime car-swapper supporting:
    ///   0 = Current Car (Compact Hatchback — completely untouched!)
    ///   1 = Black 2020 Hyundai Creta SX(O) Turbo (4.30 x 1.79 x 1.635 m, WB 2.61 m)
    /// Provides a live rotating 3D showcase preview, saves choice in PlayerPrefs,
    /// and cleanly rebinds all scene managers, cameras, mirrors & ParkingEvaluator bounds
    /// on both AhmedabadRTO_TestTrack and RulesMap without modifying physics or test rules.
    /// </summary>
    public class CarSelectionManager : MonoBehaviour
    {
        public const string PrefKey = "RTO_SelectedCarId";

        private static bool _hooked;

        public VehicleController HatchbackCar { get; private set; }
        public VehicleController CretaCar { get; private set; }
        public int SelectedCarId { get; private set; }

        private Vector3 _spawnPos;
        private Quaternion _spawnRot;
        private bool _pickerOpen;
        private int _previewId;
        private float _orbitAngle;

        private GameObject _pickerCanvas;
        private Text _carTitleText;
        private Text _carSpecsText;
        private Image _btnHatchImg;
        private Image _btnCretaImg;
        private GameObject _mainMenuCard;
        private Camera _mainCam;

        private float _origChaseDist = 6f;
        private float _origChaseLookAt = 1.4f;
        private Font _font;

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
            if (FindAnyObjectByType<CarSelectionManager>() != null)
                return;
            new GameObject("CarSelectionManager").AddComponent<CarSelectionManager>();
        }

        private void Start()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            HatchbackCar = FindAnyObjectByType<VehicleController>();
            if (HatchbackCar == null) return;

            _spawnPos = HatchbackCar.transform.position;
            _spawnRot = HatchbackCar.transform.rotation;

            var camSw = FindAnyObjectByType<CameraSwitcher>();
            if (camSw != null)
            {
                _mainCam = camSw.mainCamera != null ? camSw.mainCamera : Camera.main;
                _origChaseDist = camSw.defaultDistance;
                _origChaseLookAt = camSw.lookAtHeight;
            }
            else
            {
                _mainCam = Camera.main;
            }

            SelectedCarId = Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, 0), 0, 1);
            _previewId = SelectedCarId;

            if (SelectedCarId == 1)
            {
                EnsureCretaBuilt();
                ActivateCar(1, false);
            }

            InjectMainMenuButton();
        }

        private void EnsureCretaBuilt()
        {
            if (CretaCar != null) return;
#if UNITY_EDITOR
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Cars/RTO_Car_Creta_Black.prefab");
            if (prefab != null)
            {
                var inst = Instantiate(prefab, _spawnPos, _spawnRot);
                CretaCar = inst.GetComponent<VehicleController>();
                if (CretaCar != null)
                {
                    CretaCar.gameObject.SetActive(false);
                    return;
                }
            }
#endif
            CretaCar = CretaBuilder.BuildBlackCreta(_spawnPos, _spawnRot);
            CretaCar.gameObject.SetActive(false);
        }

        public void OpenPicker()
        {
            EnsureCretaBuilt();
            _previewId = SelectedCarId;
            _pickerOpen = true;
            _orbitAngle = 35f;

            var ui = FindAnyObjectByType<UIManager>();
            if (ui != null && ui.mainMenuPanel != null)
            {
                Transform mc = ui.mainMenuPanel.transform.Find("MenuCard");
                if (mc != null) { _mainMenuCard = mc.gameObject; _mainMenuCard.SetActive(false); }
            }

            BuildPickerUI();
            ShowPreviewCar(_previewId);
        }

        public void ClosePicker(bool confirm)
        {
            if (confirm)
            {
                SelectedCarId = _previewId;
                PlayerPrefs.SetInt(PrefKey, SelectedCarId);
                PlayerPrefs.Save();
            }

            _pickerOpen = false;
            if (_pickerCanvas != null) _pickerCanvas.SetActive(false);
            if (_mainMenuCard != null) _mainMenuCard.SetActive(true);

            ActivateCar(SelectedCarId, true);
        }

        private void ShowPreviewCar(int id)
        {
            _previewId = Mathf.Clamp(id, 0, 1);
            Vector3 curPos = _spawnPos;
            Quaternion curRot = _spawnRot;

            if (HatchbackCar != null) HatchbackCar.gameObject.SetActive(_previewId == 0);
            if (CretaCar != null)
            {
                CretaCar.transform.SetPositionAndRotation(curPos, curRot);
                CretaCar.gameObject.SetActive(_previewId == 1);
            }
            if (HatchbackCar != null)
                HatchbackCar.transform.SetPositionAndRotation(curPos, curRot);

            if (_carTitleText != null)
                _carTitleText.text = _previewId == 0 ? "CURRENT CAR  —  Compact Hatchback" : "BLACK CRETA  —  2020 SX(O) Turbo";
            if (_carSpecsText != null)
            {
                bool hasImported = CretaCar != null && CretaCar.transform.Find("Body/Creta_ImportedModel") != null;
                _carSpecsText.text = _previewId == 0
                    ? "Size: 3.82 m × 1.68 m  •  Wheelbase: 2.45 m  •  Plate: GJ 01 RT 2026\nGlossy Sky-Blue Clearcoat  •  RHD Cabin  •  Balanced Test Car"
                    : hasImported
                        ? "Imported 3D Creta  •  4.30 × 1.79 × 1.635 m  •  WB: 2.61 m\nPhantom Black Clearcoat  •  Real Fresnel Glass  •  Matte Cabin"
                        : "Stand-in Creta (drop .fbx into Assets/Models/Creta/ & run Import menu)\n4.30 × 1.79 × 1.635 m  •  WB: 2.61 m  •  GJ 01 CR 2020";
            }

            if (_btnHatchImg != null)
                _btnHatchImg.color = _previewId == 0 ? new Color(0.12f, 0.56f, 0.90f, 1f) : new Color(0.16f, 0.20f, 0.26f, 0.94f);
            if (_btnCretaImg != null)
                _btnCretaImg.color = _previewId == 1 ? new Color(0.86f, 0.18f, 0.16f, 1f) : new Color(0.16f, 0.20f, 0.26f, 0.94f);
        }

        private void ActivateCar(int id, bool resetPose)
        {
            VehicleController active = (id == 1 && CretaCar != null) ? CretaCar : HatchbackCar;
            if (active == null) return;

            if (HatchbackCar != null) HatchbackCar.gameObject.SetActive(active == HatchbackCar);
            if (CretaCar != null) CretaCar.gameObject.SetActive(active == CretaCar);

            if (resetPose)
                active.ResetVehiclePose(_spawnPos, _spawnRot, false);

            RebindAllManagers(active);
        }

        private void RebindAllManagers(VehicleController car)
        {
            var input = car.inputManager != null ? car.inputManager : car.GetComponent<VehicleInputManager>();
            var audio = car.GetComponent<VehicleAudioController>();

            var testMgr = FindAnyObjectByType<TestManager>();
            if (testMgr != null)
            {
                testMgr.vehicle = car;
                testMgr.inputManager = input;
            }

            var testEval = FindAnyObjectByType<TestEvaluator>();
            if (testEval != null && testMgr != null)
                testEval.Initialize(testMgr.testConfig, car, testMgr, testMgr.violationManager);
            else if (testEval != null)
                testEval.vehicle = car;

            var ui = FindAnyObjectByType<UIManager>();
            if (ui != null)
            {
                ui.vehicle = car;
                ui.inputManager = input;
                ui.vehicleAudio = audio;
            }

            var camSw = FindAnyObjectByType<CameraSwitcher>();
            if (camSw != null)
            {
                camSw.enabled = false;
                camSw.vehicle = car;
                camSw.inputManager = input;
                camSw.defaultDistance = car.customChaseDistance > 0f ? car.customChaseDistance : _origChaseDist;
                camSw.lookAtHeight = car.customChaseLookAtHeight > 0f ? car.customChaseLookAtHeight : _origChaseLookAt;
                camSw.SetCameraDistance(camSw.defaultDistance);

                var meta = car.GetComponent<CarRigMetadata>();
                if (meta != null)
                {
                    camSw.fppAnchor = meta.fppAnchor;
                    camSw.mirrorCameras = meta.mirrorCameras;
                    camSw.ConfigureFPPOptics(meta.outerWindshieldMat, meta.innerWindshieldMat, meta.aPillars, meta.matteAPillarMat);
                }
                else
                {
                    Transform fpp = car.transform.Find("FPP_DriverAnchor");
                    if (fpp != null) camSw.fppAnchor = fpp;
                }
                camSw.enabled = true;
                camSw.ApplyMode(camSw.currentMode, true);
            }

            var parkEvals = FindObjectsByType<ParkingEvaluator>(FindObjectsSortMode.None);
            for (int i = 0; i < parkEvals.Length; i++)
            {
                parkEvals[i].vehicleHalfLength = car.parkingHalfLength;
                parkEvals[i].vehicleHalfWidth = car.parkingHalfWidth;
                parkEvals[i].BindVehicle(car);
            }

            var slopes = FindObjectsByType<SlopeEvaluator>(FindObjectsSortMode.None);
            for (int i = 0; i < slopes.Length; i++)
                slopes[i].SendMessage("BindVehicle", car, SendMessageOptions.DontRequireReceiver);

            var maneuvers = FindObjectsByType<ManeuverDetector>(FindObjectsSortMode.None);
            for (int i = 0; i < maneuvers.Length; i++)
                maneuvers[i].BindVehicle(car);

            var rulesDir = FindAnyObjectByType<RulesMapDirector>();
            if (rulesDir != null)
                rulesDir.SendMessage("BindVehicle", car, SendMessageOptions.DontRequireReceiver);

            var probeRig = FindAnyObjectByType<CarReflectionProbeRig>();
            if (probeRig != null)
                probeRig.SendMessage("BindVehicle", car, SendMessageOptions.DontRequireReceiver);

            var shaderPack = FindAnyObjectByType<ShaderPackLighting>();
            if (shaderPack != null)
                shaderPack.SendMessage("BindVehicle", car, SendMessageOptions.DontRequireReceiver);
        }

        private void LateUpdate()
        {
            if (!_pickerOpen || _mainCam == null) return;

            // Smooth rotating 3D showroom orbit around the selected preview car
            _orbitAngle += Time.unscaledDeltaTime * 22f;
            VehicleController target = _previewId == 1 ? CretaCar : HatchbackCar;
            if (target == null) return;

            float rad = _orbitAngle * Mathf.Deg2Rad;
            float dist = _previewId == 1 ? 6.4f : 5.6f;
            Vector3 center = target.transform.position + Vector3.up * (_previewId == 1 ? 0.92f : 0.78f);
            Vector3 camPos = center + new Vector3(Mathf.Sin(rad) * dist, 1.55f, Mathf.Cos(rad) * dist);
            _mainCam.transform.position = Vector3.Lerp(_mainCam.transform.position, camPos, Time.unscaledDeltaTime * 6f);
            _mainCam.transform.LookAt(center);
        }

        private void InjectMainMenuButton()
        {
            var ui = FindAnyObjectByType<UIManager>();
            if (ui == null || ui.mainMenuPanel == null) return;
            Transform card = ui.mainMenuPanel.transform.Find("MenuCard");
            if (card == null || card.Find("Btn_SelectCarMenu") != null) return;

            var cardRt = card.GetComponent<RectTransform>();
            float btnY = -(cardRt != null ? cardRt.sizeDelta.y * 0.5f : 260f) - 28f;

            var go = new GameObject("Btn_SelectCarMenu", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(card, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, btnY);
            rt.sizeDelta = new Vector2(320f, 40f);
            var img = go.GetComponent<Image>();
            img.color = new Color(0.84f, 0.16f, 0.16f, 0.96f);
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(OpenPicker);

            MakeLabel("Label", go.transform, "SELECT CAR  (Hatchback / Black Creta)", 13, Color.white);
        }

        private void BuildPickerUI()
        {
            if (_pickerCanvas != null) { _pickerCanvas.SetActive(true); return; }

            _pickerCanvas = new GameObject("SelectCar_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var c = _pickerCanvas.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 50;
            var cs = _pickerCanvas.GetComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1280f, 720f);

            // Top banner
            var top = MakePanel("TopBar", _pickerCanvas.transform, new Vector2(0.5f, 1f), new Vector2(0f, -42f), new Vector2(540f, 54f), new Color(0.05f, 0.07f, 0.11f, 0.88f));
            _carTitleText = MakeLabel("Title", top.transform, "SELECT CAR", 20, Color.white);

            // Bottom floating selector card leaving center 100% open for the rotating 3D car preview!
            var bot = MakePanel("BottomBar", _pickerCanvas.transform, new Vector2(0.5f, 0f), new Vector2(0f, 84f), new Vector2(680f, 134f), new Color(0.05f, 0.07f, 0.11f, 0.90f));

            _carSpecsText = MakeLabel("Specs", bot.transform, "", 13, new Color(0.86f, 0.90f, 0.96f));
            var spRt = _carSpecsText.GetComponent<RectTransform>();
            spRt.anchoredPosition = new Vector2(0f, 34f); spRt.sizeDelta = new Vector2(640f, 44f);

            _btnHatchImg = MakeButton("Btn_Hatch", bot.transform, "CURRENT CAR  (Hatchback)", new Vector2(-170f, -14f), new Vector2(290f, 38f),
                new Color(0.12f, 0.56f, 0.90f, 1f), () => ShowPreviewCar(0));
            _btnCretaImg = MakeButton("Btn_Creta", bot.transform, "BLACK CRETA SX(O) Turbo", new Vector2(170f, -14f), new Vector2(290f, 38f),
                new Color(0.86f, 0.18f, 0.16f, 1f), () => ShowPreviewCar(1));

            MakeButton("Btn_Cancel", bot.transform, "BACK", new Vector2(-170f, -54f), new Vector2(160f, 30f),
                new Color(0.24f, 0.27f, 0.34f, 0.96f), () => ClosePicker(false));
            MakeButton("Btn_Confirm", bot.transform, "SELECT & SAVE", new Vector2(120f, -54f), new Vector2(240f, 30f),
                new Color(0.12f, 0.62f, 0.34f, 1f), () => ClosePicker(true));
        }

        private GameObject MakePanel(string name, Transform p, Vector2 anchor, Vector2 pos, Vector2 sz, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(p, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor; rt.anchorMax = anchor;
            rt.anchoredPosition = pos; rt.sizeDelta = sz;
            go.GetComponent<Image>().color = col;
            return go;
        }

        private Image MakeButton(string name, Transform p, string txt, Vector2 pos, Vector2 sz, Color col, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(p, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos; rt.sizeDelta = sz;
            var img = go.GetComponent<Image>(); img.color = col;
            var btn = go.GetComponent<Button>(); btn.targetGraphic = img; btn.onClick.AddListener(onClick);
            MakeLabel("Label", go.transform, txt, 13, Color.white);
            return img;
        }

        private Text MakeLabel(string name, Transform p, string txt, int sz, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(p, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var t = go.GetComponent<Text>();
            t.text = txt; t.font = _font; t.fontSize = sz;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = col;
            return t;
        }
    }
}
