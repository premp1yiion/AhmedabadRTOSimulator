using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AhmedabadRTO
{
    public enum SignalAspect { Green, Amber, Red }

    public class RuleViolationEntry
    {
        public string zone;
        public string rule;
        public string reason;
        public int penalty;
        public float time;
        public Vector3 worldPos;
    }

    /// <summary>
    /// Complete runtime director for Assets/Scenes/RulesMap.unity:
    /// - Spawns authentic IRC:67-2022 sign boards (English + Gujarati plates) on the left side
    /// - Paints road "25" markings in the School Zone
    /// - Populates vibrant Ahmedabad-style town scenery (houses, school, hospital, market stalls,
    ///   trees, streetlamps, road-work barricades, cones, overhead Start/Finish gantries)
    /// - Runs live 3-aspect Traffic Signal (Zone 3) & animated Railway Crossing gates + train (Zone 8)
    /// - Checks all traffic rules from RulesMapConfigSO with clear violation reasons & cooldowns
    /// - Draws crisp HUD (speed limit circle, next sign + distance, score, minimap, finish scorecard)
    /// </summary>
    public class RulesMapDirector : MonoBehaviour
    {
        public RulesMapConfigSO config;

        private const float WestX = -165f;
        private const float EastX = 165f;
        private const float SouthZ = -115f;
        private const float NorthZ = 115f;
        private const float MidZ = 52f;
        private const float MidX = -90f;

        private static bool _hooked;
        private VehicleController _car;
        private TestManager _testMgr;
        private UIManager _uiMgr;
        private VehicleAudioController _audio;

        private readonly List<IRCSignMarker> _signs = new List<IRCSignMarker>();
        private readonly List<RuleViolationEntry> _violations = new List<RuleViolationEntry>();
        private readonly Dictionary<string, float> _cooldowns = new Dictionary<string, float>();

        // Live Traffic Signal (Zone 3 at -90, 115)
        private SignalAspect _signalState = SignalAspect.Green;
        private float _signalTimer;
        private readonly List<Renderer> _sigRed = new List<Renderer>();
        private readonly List<Renderer> _sigAmber = new List<Renderer>();
        private readonly List<Renderer> _sigGreen = new List<Renderer>();

        // Live Railway Crossing (Zone 8 at 100, -115)
        private Transform _gateSE;
        private Transform _gateNW;
        private Transform _train;
        private Renderer[] _railWarnLamps;
        private float _railCycleTimer;
        private bool _gatesClosed;
        private float _gateAngle;

        // Live Rules State
        private int _score = 100;
        private float _elapsed;
        private bool _finished;
        private bool _stoppedAtStopLine;
        private bool _yieldedAtGiveWay;
        private bool _signalCrossedOnRed;
        private bool _crossedRailwayClosed;
        private float _parkedNearSignTimer;
        private bool _leftStartZone;
        private RuleViolationEntry _lastViolation;
        private float _lastViolationTimer;

        private string _currentZone = "1. Residential Street";
        private float _currentLimit = 30f;

        // Shared Materials
        private Shader _lit;
        private Material _leafMat, _leafAltMat, _trunkMat, _metalMat, _darkMetalMat, _orangeMat, _whiteMat, _redMat, _yellowMat, _blueMat, _glassMat;
        private Texture2D _whiteTex, _minimapTex;
        private GUIStyle _titleStyle, _headStyle, _bodyStyle, _badgeStyle, _bigNumStyle, _smallStyle;
        private bool _stylesReady;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoHook()
        {
            if (!_hooked)
            {
                _hooked = true;
                SceneManager.sceneLoaded += (_, __) => TryBoot();
            }
            TryBoot();
        }

        private static void TryBoot()
        {
            if (SceneManager.GetActiveScene().name != "RulesMap") return;
            if (FindAnyObjectByType<RulesMapDirector>() != null) return;
            new GameObject("RulesMapDirector").AddComponent<RulesMapDirector>();
        }

        public void BindVehicle(VehicleController v)
        {
            _car = v;
            _audio = v != null ? v.GetComponent<VehicleAudioController>() : null;
        }

        private void Awake()
        {
            if (config == null) config = RulesMapConfigSO.CreateDefault();
            _score = config.startingScore;
            _car = FindAnyObjectByType<VehicleController>();
            _testMgr = FindAnyObjectByType<TestManager>();
            _uiMgr = FindAnyObjectByType<UIManager>();
            _audio = _car != null ? _car.GetComponent<VehicleAudioController>() : null;
            _whiteTex = Texture2D.whiteTexture;

            BuildSharedMaterials();
            BuildAllSignsAndRoadPaint();
            BuildTrafficSignalAssembly();
            BuildRailwayGatesAndTrain();
            BuildAhmedabadTownScenery();
            _minimapTex = GenerateTownMinimapTexture(320, 240);
        }

        private void BuildSharedMaterials()
        {
            _lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _leafMat = MkMatNamed("Mat_Foliage_RulesA", new Color(0.20f, 0.48f, 0.17f), 0.10f, 0f);
            _leafAltMat = MkMatNamed("Mat_Foliage_RulesB", new Color(0.28f, 0.56f, 0.21f), 0.10f, 0f);
            _trunkMat = MkMatNamed("Mat_Trunk_Rules", new Color(0.38f, 0.27f, 0.17f), 0.06f, 0f);
            _metalMat = MkMat(new Color(0.60f, 0.63f, 0.67f), 0.58f, 0.80f);
            _darkMetalMat = MkMat(new Color(0.16f, 0.18f, 0.21f), 0.42f, 0.65f);
            _orangeMat = MkMatNamed("Mat_ConeOrange_Rules", new Color(0.95f, 0.40f, 0.06f), 0.30f, 0f);
            _whiteMat = MkMatNamed("Mat_CityBldg_RulesW", new Color(0.94f, 0.94f, 0.92f), 0.18f, 0f);
            _redMat = MkMat(new Color(0.84f, 0.14f, 0.12f), 0.26f, 0f);
            _yellowMat = MkMat(new Color(0.96f, 0.78f, 0.10f), 0.24f, 0f);
            _blueMat = MkMat(new Color(0.11f, 0.38f, 0.72f), 0.28f, 0.05f);
            _glassMat = MkMatNamed("Mat_CityWindow_Rules", new Color(0.22f, 0.42f, 0.62f), 0.82f, 0.50f);
        }

        private Material MkMatNamed(string matName, Color c, float smooth, float metal)
        {
            var m = MkMat(c, smooth, metal);
            m.name = matName;
            return m;
        }

        private Material MkMat(Color c, float smooth, float metal)
        {
            var m = new Material(_lit) { color = c, enableInstancing = true };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            return m;
        }

        private Material MkEmissive(Color c, float intensity = 0.2f)
        {
            var m = MkMat(c, 0.45f, 0.1f);
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * intensity);
            return m;
        }

        // --- IRC:67-2022 SIGN BOARDS (LEFT side, facing approaching driver!) ---
        private void BuildAllSignsAndRoadPaint()
        {
            var root = new GameObject("IRC_Signs_And_Markings").transform;
            root.SetParent(transform, false);

            // Yaw note: sign face points along local -Z!
            // Driver heading North (+Z) sees yaw = 0°
            // Driver heading East  (+X) sees yaw = 90°
            // Driver heading South (-Z) sees yaw = 180°
            // Driver heading West  (-X) sees yaw = -90°

            // Zone 1: Residential Street (30 km/h, heading North on WestX)
            AddSign(root, IRCSignKind.SpeedLimit30, new Vector3(WestX - 6.0f, 0f, -68f), 0f, "SPEED LIMIT 30", "ગતિ મર્યાદા 30");
            AddSign(root, IRCSignKind.KeepLeft, new Vector3(WestX - 6.0f, 0f, -56f), 0f, "KEEP LEFT", "ડાબી બાજુ રહો");

            // Zone 2: STOP Junction (-165, -10) & Give Way Junction (-165, +52)
            AddSign(root, IRCSignKind.Stop, new Vector3(WestX - 6.0f, 0f, -18f), 0f, "STOP", "થોભો");
            AddSign(root, IRCSignKind.PedestrianCrossing, new Vector3(WestX - 6.0f, 0f, -29f), 0f, "CROSSING AHEAD", "આગળ ક્રોસિંગ");
            AddSign(root, IRCSignKind.GiveWay, new Vector3(WestX - 6.0f, 0f, 44f), 0f, "GIVE WAY", "રસ્તો આપો");
            AddSign(root, IRCSignKind.SignalAhead, new Vector3(WestX - 6.0f, 0f, 82f), 0f, "SIGNAL AHEAD", "આગળ સિગ્નલ");

            // Zone 3: Traffic Signal Junction (-90, +115, heading East on NorthZ)
            AddSign(root, IRCSignKind.SignalAhead, new Vector3(-124f, 0f, NorthZ + 6.0f), 90f, "TRAFFIC SIGNAL", "ટ્રાફિક સિગ્નલ");
            AddSign(root, IRCSignKind.NoParking, new Vector3(-103f, 0f, NorthZ + 6.0f), 90f, "NO PARKING", "પાર્કિંગ નથી");
            AddSign(root, IRCSignKind.Stop, new Vector3(-98f, 0f, NorthZ + 6.0f), 90f, "STOP ON RED", "લાલ લાઇટે થોભો");

            // Zone 4: School Zone (-62 -> +12, heading East on NorthZ, 25 km/h, no horn, no overtaking, no parking)
            AddSign(root, IRCSignKind.SchoolAhead, new Vector3(-72f, 0f, NorthZ + 6.0f), 90f, "SCHOOL AHEAD", "આગળ શાળા");
            AddSign(root, IRCSignKind.SchoolZoneStarts, new Vector3(-58f, 0f, NorthZ + 6.0f), 90f, "SCHOOL ZONE", "શાળા વિસ્તાર");
            AddSign(root, IRCSignKind.SpeedLimit25, new Vector3(-51f, 0f, NorthZ + 6.0f), 90f, "MAX 25 KM/H", "મહત્તમ 25");
            AddSign(root, IRCSignKind.NoHorn, new Vector3(-43f, 0f, NorthZ + 6.0f), 90f, "NO HORN", "હોર્ન વગાડશો નહીં");
            AddSign(root, IRCSignKind.NoOvertaking, new Vector3(-35f, 0f, NorthZ + 6.0f), 90f, "NO OVERTAKING", "ઓવરટેક નથી");
            AddSign(root, IRCSignKind.PedestrianCrossing, new Vector3(-29f, 0f, NorthZ + 6.0f), 90f, "CHILDREN XING", "બાળકોનું ક્રોસિંગ");
            AddSign(root, IRCSignKind.RestrictionEnds, new Vector3(10f, 0f, NorthZ + 6.0f), 90f, "ZONE ENDS", "વિસ્તાર પૂર્ણ");

            // Road-painted "25" in School Zone!
            PaintRoadNumber(root, new Vector3(-46f, 0.056f, NorthZ + 2.25f), 90f, "25");
            PaintRoadNumber(root, new Vector3(-15f, 0.056f, NorthZ + 2.25f), 90f, "25");

            // Zone 5: Hospital Zone (+32 -> +112, heading East, 25 km/h, no horn)
            AddSign(root, IRCSignKind.Hospital, new Vector3(30f, 0f, NorthZ + 6.0f), 90f, "HOSPITAL", "હોસ્પિટલ");
            AddSign(root, IRCSignKind.NoHorn, new Vector3(40f, 0f, NorthZ + 6.0f), 90f, "NO HORN ZONE", "હોર્ન બંધ");
            AddSign(root, IRCSignKind.SpeedLimit25, new Vector3(48f, 0f, NorthZ + 6.0f), 90f, "MAX 25 KM/H", "મહત્તમ 25");

            // Zone 6: Roundabout Ahead (+165, +52, heading South on EastX)
            AddSign(root, IRCSignKind.RoundaboutAhead, new Vector3(EastX + 6.2f, 0f, 88f), 180f, "ROUNDABOUT", "ગોળાકાર ચાર રસ્તા");
            AddSign(root, IRCSignKind.GiveWay, new Vector3(EastX + 6.2f, 0f, 76f), 180f, "GIVE WAY", "રસ્તો આપો");
            AddSign(root, IRCSignKind.KeepLeft, new Vector3(EastX + 6.2f, 0f, 68f), 180f, "KEEP LEFT", "ડાબે રહો");

            // Zone 7: Market Street (heading South on EastX, One-Way, No Parking, Parking Bay)
            AddSign(root, IRCSignKind.OneWay, new Vector3(EastX + 6.2f, 0f, 22f), 180f, "ONE WAY", "એક માર્ગીય");
            AddSign(root, IRCSignKind.NoEntry, new Vector3(EastX - 6.2f, 0f, -68f), 0f, "NO ENTRY", "પ્રવેશ બંધ");
            AddSign(root, IRCSignKind.SpeedLimit30, new Vector3(EastX + 6.2f, 0f, 12f), 180f, "MARKET 30", "બજાર 30");
            AddSign(root, IRCSignKind.NoParking, new Vector3(EastX + 6.2f, 0f, -16f), 180f, "NO PARKING", "પાર્કિંગ નથી");
            AddSign(root, IRCSignKind.Parking, new Vector3(EastX + 9.2f, 0f, -35f), 180f, "PARKING BAY", "પાર્કિંગ");

            // Zone 8: Railway Crossing (+100, -115, heading West on SouthZ)
            AddSign(root, IRCSignKind.RailwayCrossing, new Vector3(132f, 0f, SouthZ - 6.2f), -90f, "RAILWAY XING", "રેલવે ક્રોસિંગ");
            AddSign(root, IRCSignKind.NoOvertaking, new Vector3(120f, 0f, SouthZ - 6.2f), -90f, "NO OVERTAKING", "ઓવરટેક નથી");

            // Zone 9: Road Work Zone (+55 -> -15, heading West on SouthZ, 25 km/h)
            AddSign(root, IRCSignKind.MenAtWork, new Vector3(58f, 0f, SouthZ - 6.2f), -90f, "MEN AT WORK", "રસ્તાનું કામ ચાલુ");
            AddSign(root, IRCSignKind.SpeedLimit25, new Vector3(48f, 0f, SouthZ - 6.2f), -90f, "MAX 25 KM/H", "મહત્તમ 25");

            // Zone 10: Main Road (50 km/h) & Speed Breakers & Finish
            AddSign(root, IRCSignKind.RestrictionEnds, new Vector3(-8f, 0f, SouthZ - 6.2f), -90f, "WORK ENDS", "કામ પૂર્ણ");
            AddSign(root, IRCSignKind.SpeedLimit50, new Vector3(-18f, 0f, SouthZ - 6.2f), -90f, "SPEED LIMIT 50", "ગતિ મર્યાદા 50");
            AddSign(root, IRCSignKind.SpeedBreaker, new Vector3(-33f, 0f, SouthZ - 6.2f), -90f, "SPEED BREAKER", "બમ્પ આગળ");
            AddSign(root, IRCSignKind.SpeedBreaker, new Vector3(-106f, 0f, SouthZ - 6.2f), -90f, "SPEED BREAKER", "બમ્પ આગળ");
        }

        private void AddSign(Transform parent, IRCSignKind kind, Vector3 pos, float yaw, string eng, string guj)
        {
            _signs.Add(IRCSignFactory.SpawnSign(parent, kind, pos, yaw, eng, guj, 1.55f));
        }

        private void PaintRoadNumber(Transform parent, Vector3 pos, float yaw, string text)
        {
            var tex = new Texture2D(128, 128, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[128 * 128];
            for (int i = 0; i < px.Length; i++) px[i] = Color.clear;
            tex.SetPixels(px);
            ProceduralTextureFactory.DrawSimpleText(tex, text, 64, 64, Color.white, 11);
            tex.Apply(true);

            var mat = new Material(_lit) { mainTexture = tex, color = Color.white };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.45f);
            mat.EnableKeyword("_ALPHATEST_ON");

            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "RoadStencil_" + text;
            q.transform.SetParent(parent, false);
            q.transform.position = pos;
            q.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
            q.transform.localScale = new Vector3(3.4f, 3.4f, 1f);
            q.GetComponent<Renderer>().sharedMaterial = mat;
            Destroy(q.GetComponent<Collider>());
        }

        // --- LIVE 3-ASPECT TRAFFIC SIGNAL (Zone 3 at -90, 115) ---
        private void BuildTrafficSignalAssembly()
        {
            var root = new GameObject("TrafficSignalSystem").transform;
            root.SetParent(transform, false);
            Vector3 c = new Vector3(MidX, 0f, NorthZ);

            // 4 mast poles with glowing Red/Amber/Green lamps facing each approach
            (Vector3 off, float yaw)[] masts =
            {
                (new Vector3(-6.2f, 0f,  6.2f),  90f), // Faces West (Eastbound drivers!)
                (new Vector3( 6.2f, 0f, -6.2f), -90f), // Faces East (Westbound drivers!)
                (new Vector3(-6.2f, 0f, -6.2f),   0f), // Faces South (Northbound)
                (new Vector3( 6.2f, 0f,  6.2f), 180f)  // Faces North (Southbound)
            };

            foreach (var m in masts)
            {
                var p = new GameObject("SignalMast").transform;
                p.SetParent(root, false);
                p.SetPositionAndRotation(c + m.off, Quaternion.Euler(0f, m.yaw, 0f));

                Part(PrimitiveType.Cylinder, p, new Vector3(0f, 2.7f, 0f), new Vector3(0.14f, 2.7f, 0.14f), _darkMetalMat);
                Part(PrimitiveType.Cube, p, new Vector3(0f, 4.95f, -0.18f), new Vector3(0.46f, 1.24f, 0.32f), _darkMetalMat);

                var rLamp = Part(PrimitiveType.Sphere, p, new Vector3(0f, 5.32f, -0.34f), Vector3.one * 0.28f, MkEmissive(new Color(0.95f, 0.12f, 0.10f), 0.1f)).GetComponent<Renderer>();
                var aLamp = Part(PrimitiveType.Sphere, p, new Vector3(0f, 4.95f, -0.34f), Vector3.one * 0.28f, MkEmissive(new Color(0.98f, 0.72f, 0.08f), 0.1f)).GetComponent<Renderer>();
                var gLamp = Part(PrimitiveType.Sphere, p, new Vector3(0f, 4.58f, -0.34f), Vector3.one * 0.28f, MkEmissive(new Color(0.12f, 0.92f, 0.36f), 0.1f)).GetComponent<Renderer>();

                _sigRed.Add(rLamp);
                _sigAmber.Add(aLamp);
                _sigGreen.Add(gLamp);
            }
            ApplySignalVisuals();
        }

        private void ApplySignalVisuals()
        {
            SetEmissiveList(_sigRed, _signalState == SignalAspect.Red ? new Color(1f, 0.12f, 0.10f) * 3.8f : new Color(0.18f, 0.02f, 0.02f));
            SetEmissiveList(_sigAmber, _signalState == SignalAspect.Amber ? new Color(1f, 0.72f, 0.08f) * 3.8f : new Color(0.18f, 0.12f, 0.01f));
            SetEmissiveList(_sigGreen, _signalState == SignalAspect.Green ? new Color(0.12f, 1f, 0.38f) * 3.6f : new Color(0.02f, 0.16f, 0.05f));
        }

        private static void SetEmissiveList(List<Renderer> list, Color em)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && list[i].material.HasProperty("_EmissionColor"))
                    list[i].material.SetColor("_EmissionColor", em);
        }

        // --- LIVE RAILWAY CROSSING GATES & PASSING TRAIN (Zone 8 at 100, -115) ---
        private void BuildRailwayGatesAndTrain()
        {
            var root = new GameObject("RailwayLiveSystem").transform;
            root.SetParent(transform, false);
            Vector3 c = new Vector3(100f, 0f, SouthZ);

            // Animated boom gates pivoted on SE & NW posts
            _gateSE = new GameObject("BoomGate_SE").transform;
            _gateSE.SetParent(root, false);
            _gateSE.position = c + new Vector3(5.4f, 1.15f, -5.6f);
            for (int i = 0; i < 6; i++)
                Part(PrimitiveType.Cube, _gateSE, new Vector3(0f, 0f, 0.9f + i * 1.65f), new Vector3(0.12f, 0.12f, 1.65f), i % 2 == 0 ? _redMat : _whiteMat);

            _gateNW = new GameObject("BoomGate_NW").transform;
            _gateNW.SetParent(root, false);
            _gateNW.position = c + new Vector3(-5.4f, 1.15f, 5.6f);
            for (int i = 0; i < 6; i++)
                Part(PrimitiveType.Cube, _gateNW, new Vector3(0f, 0f, -0.9f - i * 1.65f), new Vector3(0.12f, 0.12f, 1.65f), i % 2 == 0 ? _redMat : _whiteMat);

            // Flashing warning lamps
            var l1 = Part(PrimitiveType.Sphere, root, c + new Vector3(5.4f, 2.5f, -5.6f), Vector3.one * 0.36f, MkEmissive(Color.red, 0.1f)).GetComponent<Renderer>();
            var l2 = Part(PrimitiveType.Sphere, root, c + new Vector3(-5.4f, 2.5f, 5.6f), Vector3.one * 0.36f, MkEmissive(Color.red, 0.1f)).GetComponent<Renderer>();
            _railWarnLamps = new[] { l1, l2 };

            // Simple Indian Railways blue/yellow locomotive + 2 passenger coaches
            _train = new GameObject("IndianRailwaysTrain").transform;
            _train.SetParent(root, false);
            _train.position = new Vector3(100f, 0f, SouthZ + 95f);

            var locoMat = MkMat(new Color(0.08f, 0.28f, 0.62f), 0.38f, 0.2f);
            var coachMat = MkMat(new Color(0.86f, 0.68f, 0.12f), 0.34f, 0.15f);
            // Loco
            Part(PrimitiveType.Cube, _train, new Vector3(0f, 1.9f, 0f), new Vector3(2.8f, 3.0f, 11f), locoMat);
            Part(PrimitiveType.Cube, _train, new Vector3(0f, 1.2f, 0f), new Vector3(3.0f, 0.4f, 11.2f), _redMat);
            // 2 coaches
            for (int k = 1; k <= 2; k++)
            {
                float cz = k * 13.5f;
                Part(PrimitiveType.Cube, _train, new Vector3(0f, 1.9f, cz), new Vector3(2.75f, 2.9f, 12.2f), coachMat);
                Part(PrimitiveType.Cube, _train, new Vector3(0f, 2.2f, cz), new Vector3(2.82f, 0.72f, 10.6f), _glassMat);
                Part(PrimitiveType.Cube, _train, new Vector3(0f, 3.42f, cz), new Vector3(2.85f, 0.22f, 12.3f), _metalMat);
            }
        }

        // --- VIBRANT AHMEDABAD-STYLE TOWN SCENERY ---
        private void BuildAhmedabadTownScenery()
        {
            var root = new GameObject("AhmedabadTownScenery").transform;
            root.SetParent(transform, false);

            // Start & Finish overhead gantries on West residential street
            SpawnGantry(root, new Vector3(WestX, 0f, -72f), 0f, new Color(0.08f, 0.42f, 0.74f), "START — RULES MAP", "ડાબી બાજુ ચલાવો");
            SpawnGantry(root, new Vector3(WestX, 0f, -88f), 0f, new Color(0.10f, 0.54f, 0.28f), "FINISH / પરિણામ", "TEST COMPLETE");

            // Colorful pastel Ahmedabad buildings (textured via EnvironmentVisualUpgrader!)
            Color[] houseColors = {
                new Color(0.95f, 0.89f, 0.78f), new Color(0.82f, 0.89f, 0.96f),
                new Color(0.95f, 0.82f, 0.72f), new Color(0.84f, 0.92f, 0.84f),
                new Color(0.93f, 0.86f, 0.88f)
            };
            var houseMats = new Material[houseColors.Length];
            for (int i = 0; i < houseColors.Length; i++)
                houseMats[i] = MkMatNamed("Mat_CityBldg_Rules" + i, houseColors[i], 0.22f, 0.04f);

            // Residential blocks along West avenue (Zone 1 & 2)
            int hi = 0;
            for (float z = -82f; z <= 82f; z += 28f)
            {
                if (Mathf.Abs(z + 10f) < 16f || Mathf.Abs(z - MidZ) < 16f) continue;
                SpawnBuilding(root, new Vector3(WestX - 18f, 0f, z), new Vector3(14f, 7.5f + (hi % 3) * 3.2f, 16f), houseMats[hi % houseMats.Length], false);
                hi++;
            }
            // Inner SW residential row
            for (float z = -76f; z <= 22f; z += 26f)
            {
                SpawnBuilding(root, new Vector3(-130f, 0f, z), new Vector3(18f, 8.5f + (hi % 2) * 3.6f, 16f), houseMats[hi % houseMats.Length], false);
                hi++;
            }

            // School Building (Zone 4 North side — bright mustard yellow with roof trim!)
            var schoolMat = MkMatNamed("Mat_CityBldg_School", new Color(0.95f, 0.82f, 0.42f), 0.22f, 0f);
            SpawnBuilding(root, new Vector3(-25f, 0f, NorthZ + 21f), new Vector3(44f, 9.5f, 14f), schoolMat, false);
            // School yellow front boundary wall
            Part(PrimitiveType.Cube, root, new Vector3(-25f, 0.8f, NorthZ + 12f), new Vector3(46f, 1.6f, 0.35f), _yellowMat);

            // Hospital Building (Zone 5 North side — crisp white/blue + bold Red Cross!)
            SpawnBuilding(root, new Vector3(72f, 0f, NorthZ + 22f), new Vector3(42f, 13.5f, 16f), _whiteMat, true);

            // Roundabout centerpiece monument + lush planting (Zone 6)
            Part(PrimitiveType.Cylinder, root, new Vector3(EastX, 1.1f, MidZ), new Vector3(2.2f, 1.1f, 2.2f), _whiteMat);
            Part(PrimitiveType.Sphere, root, new Vector3(EastX, 2.8f, MidZ), Vector3.one * 2.1f, _blueMat);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f * Mathf.Deg2Rad;
                SpawnTree(root, new Vector3(EastX + Mathf.Cos(a) * 6.8f, 0f, MidZ + Mathf.Sin(a) * 6.8f), 0.9f);
            }

            // Market Street shops with colorful striped awnings (Zone 7 East side)
            Color[] awningCols = { _redMat.color, _blueMat.color, _orangeMat.color, new Color(0.14f, 0.58f, 0.34f) };
            for (int i = 0; i < 5; i++)
            {
                float mz = 6f - i * 19f;
                SpawnBuilding(root, new Vector3(EastX + 20f, 0f, mz), new Vector3(13f, 6.8f + (i % 2) * 2.6f, 14f), houseMats[(i + 2) % houseMats.Length], false);
                var awning = Part(PrimitiveType.Cube, root, new Vector3(EastX + 12.2f, 3.2f, mz), new Vector3(2.6f, 0.16f, 12.5f), MkMat(awningCols[i % awningCols.Length], 0.25f, 0f));
                awning.transform.localRotation = Quaternion.Euler(0f, 0f, -14f);
            }

            // Railway crossing cabin (Zone 8)
            SpawnBuilding(root, new Vector3(110f, 0f, SouthZ - 14f), new Vector3(6.5f, 4.2f, 5.5f), _yellowMat, false);

            // Road work zone cones + orange/white barricades (Zone 9 South shoulder)
            for (float x = 8f; x <= 32f; x += 6f)
            {
                Part(PrimitiveType.Cylinder, root, new Vector3(x, 0.36f, SouthZ - 2.9f), new Vector3(0.32f, 0.36f, 0.32f), _orangeMat);
                Part(PrimitiveType.Cube, root, new Vector3(x + 2.5f, 0.55f, SouthZ - 3.6f), new Vector3(2.4f, 0.22f, 0.14f), (Mathf.RoundToInt(x) % 12 == 0) ? _orangeMat : _whiteMat);
            }

            // Inner town park buildings / trees lining cross-town avenues
            for (float x = -52f; x <= 112f; x += 32f)
            {
                SpawnBuilding(root, new Vector3(x, 0f, 80f), new Vector3(18f, 9f + (Mathf.Abs(Mathf.RoundToInt(x)) % 3) * 3.5f, 16f), houseMats[hi % houseMats.Length], false);
                hi++;
                SpawnBuilding(root, new Vector3(x, 0f, -20f), new Vector3(20f, 10f + (hi % 4) * 2.8f, 18f), houseMats[hi % houseMats.Length], false);
                hi++;
            }

            // Lush Neem / Ashoka trees around the entire town loop
            for (float x = -140f; x <= 130f; x += 28f)
            {
                if (Mathf.Abs(x - MidX) > 12f)
                {
                    SpawnTree(root, new Vector3(x, 0f, NorthZ - 8.5f), 0.95f + (hi % 3) * 0.14f);
                    SpawnTree(root, new Vector3(x, 0f, SouthZ + 8.5f), 0.92f + (hi % 2) * 0.18f);
                }
                hi++;
            }
            for (float z = -80f; z <= 80f; z += 30f)
            {
                if (Mathf.Abs(z - MidZ) > 18f && Mathf.Abs(z + 10f) > 14f)
                {
                    SpawnTree(root, new Vector3(WestX + 8.8f, 0f, z), 0.96f);
                    SpawnTree(root, new Vector3(EastX - 8.8f, 0f, z), 0.96f);
                }
            }

            // Streetlamp masts along outer edges
            for (float x = -135f; x <= 135f; x += 45f)
            {
                SpawnLamp(root, new Vector3(x, 0f, NorthZ + 7.2f), 0f);
                SpawnLamp(root, new Vector3(x, 0f, SouthZ - 7.2f), 180f);
            }
            for (float z = -70f; z <= 70f; z += 45f)
            {
                if (Mathf.Abs(z - MidZ) > 18f)
                {
                    SpawnLamp(root, new Vector3(WestX - 7.2f, 0f, z), 90f);
                    SpawnLamp(root, new Vector3(EastX + 7.2f, 0f, z), -90f);
                }
            }
        }

        private void SpawnBuilding(Transform parent, Vector3 basePos, Vector3 size, Material wallMat, bool hospitalCross)
        {
            var b = new GameObject("TownBuilding").transform;
            b.SetParent(parent, false);
            b.position = basePos;

            Part(PrimitiveType.Cube, b, new Vector3(0f, size.y * 0.5f, 0f), size, wallMat);
            // Parapet roof cornice
            Part(PrimitiveType.Cube, b, new Vector3(0f, size.y + 0.35f, 0f), new Vector3(size.x + 0.7f, 0.7f, size.z + 0.7f), _blueMat);
            // Glass window bands
            for (float wy = 3.0f; wy < size.y - 1.5f; wy += 3.1f)
                Part(PrimitiveType.Cube, b, new Vector3(0f, wy, 0f), new Vector3(size.x + 0.16f, 1.2f, size.z + 0.16f), _glassMat);

            if (hospitalCross)
            {
                Part(PrimitiveType.Cube, b, new Vector3(0f, size.y * 0.65f, -size.z * 0.5f - 0.18f), new Vector3(1.2f, 4.4f, 0.2f), _redMat);
                Part(PrimitiveType.Cube, b, new Vector3(0f, size.y * 0.65f, -size.z * 0.5f - 0.18f), new Vector3(4.4f, 1.2f, 0.2f), _redMat);
            }
        }

        private void SpawnTree(Transform parent, Vector3 pos, float scale)
        {
            var t = new GameObject("Tree").transform;
            t.SetParent(parent, false);
            t.position = pos;
            t.localScale = Vector3.one * scale;
            Part(PrimitiveType.Cylinder, t, new Vector3(0f, 1.7f, 0f), new Vector3(0.36f, 1.7f, 0.36f), _trunkMat);
            Part(PrimitiveType.Sphere, t, new Vector3(0f, 4.2f, 0f), new Vector3(3.4f, 2.5f, 3.4f), _leafMat);
            Part(PrimitiveType.Sphere, t, new Vector3(1.1f, 3.7f, 0.4f), new Vector3(2.2f, 1.8f, 2.2f), _leafAltMat);
            Part(PrimitiveType.Sphere, t, new Vector3(-0.9f, 3.9f, -0.5f), new Vector3(2.3f, 1.9f, 2.3f), _leafAltMat);
        }

        private void SpawnLamp(Transform parent, Vector3 pos, float yaw)
        {
            var l = new GameObject("Lamp").transform;
            l.SetParent(parent, false);
            l.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            Part(PrimitiveType.Cylinder, l, new Vector3(0f, 3.2f, 0f), new Vector3(0.14f, 3.2f, 0.14f), _metalMat);
            Part(PrimitiveType.Cube, l, new Vector3(0f, 6.2f, 0.65f), new Vector3(0.12f, 0.12f, 1.5f), _metalMat);
            Part(PrimitiveType.Cube, l, new Vector3(0f, 6.08f, 1.25f), new Vector3(0.36f, 0.12f, 0.55f), _whiteMat);
        }

        private void SpawnGantry(Transform parent, Vector3 pos, float yaw, Color bg, string line1, string line2)
        {
            var g = new GameObject("Gantry_" + line1).transform;
            g.SetParent(parent, false);
            g.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            Part(PrimitiveType.Cylinder, g, new Vector3(-5.8f, 2.8f, 0f), new Vector3(0.24f, 2.8f, 0.24f), _darkMetalMat);
            Part(PrimitiveType.Cylinder, g, new Vector3( 5.8f, 2.8f, 0f), new Vector3(0.24f, 2.8f, 0.24f), _darkMetalMat);
            Part(PrimitiveType.Cube, g, new Vector3(0f, 5.2f, 0f), new Vector3(11.8f, 0.28f, 0.28f), _darkMetalMat);
            var board = Part(PrimitiveType.Cube, g, new Vector3(0f, 5.15f, -0.18f), new Vector3(6.8f, 1.25f, 0.12f), MkMat(bg, 0.25f, 0f));
            var cGo = new GameObject("Canvas", typeof(Canvas));
            cGo.transform.SetParent(board.transform, false);
            cGo.transform.localPosition = new Vector3(0f, 0f, -0.58f);
            var cv = cGo.GetComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace;
            cGo.GetComponent<RectTransform>().sizeDelta = new Vector2(400f, 70f);
            cGo.transform.localScale = new Vector3(1f / 400f, 1f / 70f, 1f);
            var t = new GameObject("T", typeof(RectTransform), typeof(UnityEngine.UI.Text)).GetComponent<UnityEngine.UI.Text>();
            t.transform.SetParent(cGo.transform, false);
            t.rectTransform.sizeDelta = new Vector2(390f, 66f);
            t.font = Font.CreateDynamicFontFromOSFont(new[] { "Nirmala UI", "Arial" }, 28) ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = 26; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleCenter; t.color = Color.white;
            t.text = line1 + "\n" + line2;
        }

        private static GameObject Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var o = GameObject.CreatePrimitive(type);
            o.transform.SetParent(parent, false);
            o.transform.localPosition = pos;
            o.transform.localScale = scale;
            o.GetComponent<Renderer>().sharedMaterial = mat;
            Destroy(o.GetComponent<Collider>());
            return o;
        }

        // --- LIVE UPDATE: Signal, Railway, Rules Engine ---
        private void Update()
        {
            if (_car == null) return;
            UpdateTrafficSignal(Time.deltaTime);
            UpdateRailwayCrossing(Time.deltaTime);

            if (_lastViolationTimer > 0f) _lastViolationTimer -= Time.unscaledDeltaTime;

            bool driving = _testMgr == null || (_testMgr.CurrentMode != GameMode.MainMenu && !_testMgr.IsPaused && !_finished);
            if (!driving) return;

            _elapsed += Time.deltaTime;
            EvaluateZoneAndRules();
        }

        private void UpdateTrafficSignal(float dt)
        {
            _signalTimer += dt;
            float dur = _signalState == SignalAspect.Green ? config.signalGreenSeconds
                      : _signalState == SignalAspect.Amber ? config.signalAmberSeconds
                      : config.signalRedSeconds;
            if (_signalTimer >= dur)
            {
                _signalTimer = 0f;
                _signalState = _signalState == SignalAspect.Green ? SignalAspect.Amber
                             : _signalState == SignalAspect.Amber ? SignalAspect.Red
                             : SignalAspect.Green;
                ApplySignalVisuals();
            }
        }

        private void UpdateRailwayCrossing(float dt)
        {
            // 32 s cycle: 20 s open -> 12 s closing/closed with train passing!
            _railCycleTimer = (_railCycleTimer + dt) % 32f;
            _gatesClosed = _railCycleTimer >= 20f;
            float targetAng = _gatesClosed ? 0f : -82f; // 0° = horizontal blocking road, -82° = raised!
            _gateAngle = Mathf.MoveTowards(_gateAngle, targetAng, dt * 42f);
            if (_gateSE != null) _gateSE.localRotation = Quaternion.Euler(_gateAngle, 0f, 0f);
            if (_gateNW != null) _gateNW.localRotation = Quaternion.Euler(-_gateAngle, 0f, 0f);

            bool blink = _gatesClosed && ((Mathf.FloorToInt(Time.time * 4f) % 2) == 0);
            if (_railWarnLamps != null)
            {
                Color c = blink ? Color.red * 4f : Color.black;
                for (int i = 0; i < _railWarnLamps.Length; i++)
                    if (_railWarnLamps[i] != null && _railWarnLamps[i].material.HasProperty("_EmissionColor"))
                        _railWarnLamps[i].material.SetColor("_EmissionColor", c);
            }

            if (_train != null)
            {
                float tPos = _gatesClosed ? Mathf.InverseLerp(21.5f, 31.2f, _railCycleTimer) : 0f;
                float tz = Mathf.Lerp(SouthZ + 95f, SouthZ - 95f, tPos);
                _train.position = new Vector3(100f, 0f, tz);
            }
        }

        private void EvaluateZoneAndRules()
        {
            Vector3 p = _car.transform.position;
            float spd = _car.Telemetry.speedKmh;

            // Determine current zone & speed limit
            bool inSchool = p.z > NorthZ - 14f && p.x >= -62f && p.x <= 12f;
            bool inHospital = p.z > NorthZ - 14f && p.x > 12f && p.x <= 118f;
            bool inRoundabout = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(EastX, MidZ)) < 26f;
            bool inMarket = p.x > EastX - 16f && p.z < 26f && p.z > -90f;
            bool inRailway = p.z < SouthZ + 14f && p.x >= 88f && p.x <= 112f;
            bool inRoadWork = p.z < SouthZ + 14f && p.x >= -12f && p.x <= 55f;
            bool inMainRoad = p.z < SouthZ + 14f && p.x < -12f;

            if (p.z > -60f) _leftStartZone = true;

            if (inSchool) { _currentZone = "4. School Zone"; _currentLimit = config.schoolZoneSpeedLimitKmh; }
            else if (inHospital) { _currentZone = "5. Hospital Zone"; _currentLimit = config.hospitalZoneSpeedLimitKmh; }
            else if (inRoundabout) { _currentZone = "6. Roundabout"; _currentLimit = config.roundaboutSpeedLimitKmh; }
            else if (inMarket) { _currentZone = "7. Market Street (One-Way)"; _currentLimit = config.marketSpeedLimitKmh; }
            else if (inRailway) { _currentZone = "8. Railway Crossing"; _currentLimit = config.roadWorkSpeedLimitKmh; }
            else if (inRoadWork) { _currentZone = "9. Road Work Zone"; _currentLimit = config.roadWorkSpeedLimitKmh; }
            else if (inMainRoad) { _currentZone = "10. Main Road"; _currentLimit = config.mainRoadSpeedLimitKmh; }
            else if (p.x < WestX + 16f && p.z >= -10f && p.z < 70f) { _currentZone = "2. STOP & Give Way"; _currentLimit = config.residentialSpeedLimitKmh; }
            else if (p.z > NorthZ - 14f && p.x < -62f) { _currentZone = "3. Traffic Signal Junction"; _currentLimit = config.residentialSpeedLimitKmh; }
            else { _currentZone = "1. Residential Street"; _currentLimit = config.residentialSpeedLimitKmh; }

            // 1. Speed limit check
            if (spd > _currentLimit + config.speedToleranceKmh)
                RecordViolation("Speed_" + _currentZone, "Speed Limit Exceeded",
                    $"Driving {spd:0} km/h in a {_currentLimit:0} km/h zone ({_currentZone}).", config.penaltySpeeding);

            // 2. STOP junction full stop check (WestX, -10)
            if (Mathf.Abs(p.x - WestX) < 6f && p.z >= -20f && p.z <= -13f && spd <= config.fullStopSpeedKmh)
                _stoppedAtStopLine = true;
            if (Mathf.Abs(p.x - WestX) < 6f && p.z > -9f && p.z < -4f && !_stoppedAtStopLine)
            {
                _stoppedAtStopLine = true;
                RecordViolation("StopLine", "Failed to STOP", "Must come to a complete stop before the STOP line.", config.penaltyStopLine);
            }

            // 3. Give Way check (WestX, MidZ = 52)
            if (Mathf.Abs(p.x - WestX) < 6f && p.z >= 40f && p.z <= 48f && spd <= config.giveWaySafeSpeedKmh)
                _yieldedAtGiveWay = true;
            if (Mathf.Abs(p.x - WestX) < 6f && p.z > 52f && p.z < 58f && !_yieldedAtGiveWay)
            {
                _yieldedAtGiveWay = true;
                RecordViolation("GiveWay", "Give Way Violation", "Slow down and yield to traffic before entering a Give Way junction.", config.penaltyGiveWay);
            }

            // 4. Traffic Signal check (Zone 3 at -90, 115, Eastbound approach)
            if (Mathf.Abs(p.z - NorthZ) < 6f && p.x > -97f && p.x < -91f && !_signalCrossedOnRed)
            {
                if (_signalState == SignalAspect.Red)
                {
                    _signalCrossedOnRed = true;
                    RecordViolation("RedLight", "Red Signal Jumped", "Stop before the stop line when the traffic signal is RED.", config.penaltyRedLight);
                }
                else if (_signalState == SignalAspect.Amber && spd > 18f)
                {
                    _signalCrossedOnRed = true;
                    RecordViolation("AmberLight", "Amber Signal Warning", "Amber means stop unless already too close to stop safely.", config.penaltyAmberLight);
                }
            }
            if (p.x > -80f) _signalCrossedOnRed = false;

            // 5. No Horn in School & Hospital zones
            bool horn = _car.inputManager != null && _car.inputManager.HornHeld;
            if (horn && (inSchool || inHospital))
                RecordViolation("NoHorn", "No Horn Zone", "Honking is prohibited in School and Hospital silence zones.", config.penaltyNoHorn);

            // 6. No Parking within 5 m before STOP / Give Way / Signal
            bool nearProhibited =
                (Mathf.Abs(p.x - WestX) < 6f && p.z >= -21f && p.z <= -16f) ||
                (Mathf.Abs(p.x - WestX) < 6f && p.z >= 41f && p.z <= 46f) ||
                (Mathf.Abs(p.z - NorthZ) < 6f && p.x >= -104f && p.x <= -97f && _signalState != SignalAspect.Red);
            if (nearProhibited && spd < 1.0f)
            {
                _parkedNearSignTimer += Time.deltaTime;
                if (_parkedNearSignTimer >= config.noParkingStopSeconds)
                {
                    _parkedNearSignTimer = 0f;
                    RecordViolation("NoParking5m", "No Parking Zone (5 m)", "Do not park within 5 m before a STOP, Give Way, or signal sign.", config.penaltyNoParking);
                }
            }
            else _parkedNearSignTimer = 0f;

            // 7. Railway Crossing closed gate check
            if (inRailway && _gatesClosed && Mathf.Abs(p.x - 100f) < 5.5f && !_crossedRailwayClosed)
            {
                _crossedRailwayClosed = true;
                RecordViolation("RailClosed", "Railway Crossing Violation", "Never enter a railway crossing while gates are closing or closed.", config.penaltyRailwayClosed);
            }
            if (!inRailway) _crossedRailwayClosed = false;

            // 8. Finish Line detection
            if (_leftStartZone && Mathf.Abs(p.x - WestX) < 6f && p.z <= -86f && p.z >= -94f)
            {
                _finished = true;
                if (_car.inputManager != null) _car.inputManager.SetInputEnabled(false);
            }
        }

        private void RecordViolation(string key, string rule, string reason, int penalty)
        {
            if (_cooldowns.TryGetValue(key, out float prev) && Time.time - prev < config.violationCooldownSeconds)
                return;
            _cooldowns[key] = Time.time;

            _score = Mathf.Max(0, _score - penalty);
            var entry = new RuleViolationEntry
            {
                zone = _currentZone,
                rule = rule,
                reason = reason,
                penalty = penalty,
                time = _elapsed,
                worldPos = _car != null ? _car.transform.position : Vector3.zero
            };
            _violations.Add(entry);
            _lastViolation = entry;
            _lastViolationTimer = 5.5f;
            _audio?.PlayNotificationChime(false);
        }

        // --- HUD, MINIMAP & FINISH SCORECARD ---
        private void EnsureStyles()
        {
            if (_stylesReady) return;
            _stylesReady = true;
            _titleStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            _headStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.35f, 0.88f, 1f) } };
            _bodyStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, normal = { textColor = new Color(0.90f, 0.94f, 0.98f) } };
            _smallStyle = new GUIStyle(GUI.skin.label) { normal = { textColor = new Color(0.76f, 0.84f, 0.92f) } };
            _badgeStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
            _bigNumStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.black } };
        }

        private void OnGUI()
        {
            if (_car == null) return;
            if (_testMgr != null && (_testMgr.CurrentMode == GameMode.MainMenu || _testMgr.IsPaused)) return;

            float s = Mathf.Clamp(Screen.height / 720f, 0.78f, 1.4f);
            EnsureStyles();
            _titleStyle.fontSize = Mathf.RoundToInt(14f * s);
            _headStyle.fontSize = Mathf.RoundToInt(12f * s);
            _bodyStyle.fontSize = Mathf.RoundToInt(11f * s);
            _smallStyle.fontSize = Mathf.RoundToInt(10f * s);
            _badgeStyle.fontSize = Mathf.RoundToInt(11f * s);
            _bigNumStyle.fontSize = Mathf.RoundToInt(22f * s);

            if (_finished)
            {
                DrawFinishScorecard(s);
                return;
            }

            // Top-Left: Zone + Speed Limit Circle + Next Sign + Distance
            Rect tl = new Rect(14f * s, 14f * s, 290f * s, 108f * s);
            Fill(tl, new Color(0.05f, 0.09f, 0.15f, 0.90f));
            Border(tl, new Color(0.20f, 0.72f, 0.98f, 0.85f), 1.5f);

            // Speed limit sign circle
            float d = 60f * s;
            Rect ring = new Rect(tl.x + 12f * s, tl.y + 24f * s, d, d);
            Fill(ring, new Color(0.86f, 0.10f, 0.10f));
            Fill(new Rect(ring.x + 6f * s, ring.y + 6f * s, d - 12f * s, d - 12f * s), Color.white);
            GUI.Label(ring, $"{_currentLimit:0}", _bigNumStyle);

            GUI.Label(new Rect(tl.x + 84f * s, tl.y + 10f * s, 198f * s, 20f * s), _currentZone, _headStyle);
            var (nextSign, nextDist) = FindNextSignAhead();
            GUI.Label(new Rect(tl.x + 84f * s, tl.y + 34f * s, 198f * s, 22f * s),
                nextSign != null ? $"NEXT: {nextSign.labelEnglish}" : "NEXT: FINISH LINE", _titleStyle);
            GUI.Label(new Rect(tl.x + 84f * s, tl.y + 56f * s, 198f * s, 18f * s),
                nextSign != null ? $"{nextDist:0} m ahead  •  {nextSign.labelGujarati}" : "Keep left & obey speed", _smallStyle);

            // Traffic signal status chip when within 95 m
            float sigDist = Vector3.Distance(_car.transform.position, new Vector3(MidX, 0f, NorthZ));
            if (sigDist < 95f)
            {
                Color sc = _signalState == SignalAspect.Red ? new Color(0.92f, 0.16f, 0.14f)
                         : _signalState == SignalAspect.Amber ? new Color(0.96f, 0.72f, 0.08f)
                         : new Color(0.14f, 0.78f, 0.34f);
                Rect chip = new Rect(tl.x + 84f * s, tl.y + 78f * s, 142f * s, 20f * s);
                Fill(chip, sc);
                GUI.Label(chip, $"SIGNAL: {_signalState.ToString().ToUpper()}", _badgeStyle);
            }

            // Score badge (below TopRight bar)
            Rect scBox = new Rect(Screen.width - 216f * s, 60f * s, 202f * s, 46f * s);
            Fill(scBox, new Color(0.05f, 0.09f, 0.15f, 0.90f));
            GUI.Label(new Rect(scBox.x + 10f * s, scBox.y + 4f * s, 182f * s, 20f * s),
                $"SCORE: {_score} / {config.startingScore}", _titleStyle);
            GUI.Label(new Rect(scBox.x + 10f * s, scBox.y + 24f * s, 182f * s, 18f * s),
                $"Faults: {_violations.Count}   •   {(int)_elapsed / 60:00}:{(int)_elapsed % 60:00}", _smallStyle);

            // Top-Center Violation Popup
            if (_lastViolation != null && _lastViolationTimer > 0f)
            {
                float w = 390f * s;
                Rect pop = new Rect((Screen.width - w) * 0.5f, 18f * s, w, 66f * s);
                Fill(pop, new Color(0.38f, 0.06f, 0.06f, 0.94f));
                Border(pop, new Color(1f, 0.28f, 0.22f), 2f);
                GUI.Label(new Rect(pop.x + 10f * s, pop.y + 6f * s, w - 20f * s, 20f * s),
                    $"VIOLATION: {_lastViolation.rule.ToUpper()}  (-{_lastViolation.penalty} pts)", _titleStyle);
                GUI.Label(new Rect(pop.x + 10f * s, pop.y + 28f * s, w - 20f * s, 32f * s),
                    _lastViolation.reason, _bodyStyle);
            }

            // Bottom-Left Live Minimap
            DrawMinimap(s);
        }

        private void DrawMinimap(float s)
        {
            if (_minimapTex == null) return;
            float mw = 236f * s;
            float mh = 176f * s;
            Rect r = new Rect(14f * s, Screen.height - mh - 14f * s, mw, mh);
            Fill(r, new Color(0.05f, 0.09f, 0.14f, 0.92f));
            Border(r, new Color(0.24f, 0.56f, 0.85f, 0.9f), 1.5f);
            GUI.DrawTexture(new Rect(r.x + 4f, r.y + 4f, r.width - 8f, r.height - 8f), _minimapTex);

            // Fault pins
            for (int i = 0; i < _violations.Count; i++)
            {
                Vector2 pt = WorldToMini(_violations[i].worldPos, r);
                Fill(new Rect(pt.x - 3.5f, pt.y - 3.5f, 7f, 7f), Color.red);
            }

            // Player dot
            Vector2 cp = WorldToMini(_car.transform.position, r);
            Fill(new Rect(cp.x - 5f, cp.y - 5f, 10f, 10f), new Color(0.22f, 0.92f, 1f));
        }

        private static Vector2 WorldToMini(Vector3 w, Rect r)
        {
            float nx = Mathf.InverseLerp(-195f, 195f, w.x);
            float ny = Mathf.InverseLerp(-145f, 145f, w.z);
            return new Vector2(r.x + 4f + nx * (r.width - 8f), r.yMax - 4f - ny * (r.height - 8f));
        }

        private Texture2D GenerateTownMinimapTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            Color bg = new Color(0.09f, 0.15f, 0.12f, 1f);
            for (int i = 0; i < px.Length; i++) px[i] = bg;
            tex.SetPixels(px);

            void DrawLine(float x0, float z0, float x1, float z1, int th, Color col)
            {
                int steps = Mathf.Max(2, Mathf.CeilToInt(Mathf.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0))));
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    int cx = Mathf.RoundToInt(Mathf.InverseLerp(-195f, 195f, Mathf.Lerp(x0, x1, t)) * (w - 1));
                    int cy = Mathf.RoundToInt(Mathf.InverseLerp(-145f, 145f, Mathf.Lerp(z0, z1, t)) * (h - 1));
                    for (int oy = -th; oy <= th; oy++)
                        for (int ox = -th; ox <= th; ox++)
                        {
                            int xx = cx + ox, yy = cy + oy;
                            if (xx >= 0 && xx < w && yy >= 0 && yy < h) tex.SetPixel(xx, yy, col);
                        }
                }
            }

            Color road = new Color(0.45f, 0.50f, 0.56f, 1f);
            DrawLine(WestX, SouthZ, WestX, NorthZ, 4, road);
            DrawLine(WestX, NorthZ, EastX, NorthZ, 4, road);
            DrawLine(EastX, NorthZ, EastX, SouthZ, 4, road);
            DrawLine(EastX, SouthZ, WestX, SouthZ, 4, road);
            DrawLine(WestX, MidZ, EastX, MidZ, 3, road);
            DrawLine(MidX, NorthZ, MidX, SouthZ, 3, road);
            DrawLine(100f, SouthZ - 26f, 100f, SouthZ + 26f, 2, new Color(0.95f, 0.52f, 0.14f, 1f)); // Rail!
            DrawLine(WestX - 4f, -88f, WestX + 4f, -88f, 3, Color.green); // Finish!
            tex.Apply(false);
            return tex;
        }

        private void DrawFinishScorecard(float s)
        {
            bool pass = _score >= config.passingScore;
            float w = 520f * s;
            float h = 380f * s;
            Rect card = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            Fill(card, new Color(0.05f, 0.08f, 0.14f, 0.96f));
            Border(card, pass ? new Color(0.20f, 0.88f, 0.42f) : new Color(0.92f, 0.24f, 0.20f), 2.5f);

            Rect hdr = new Rect(card.x, card.y, w, 54f * s);
            Fill(hdr, pass ? new Color(0.10f, 0.52f, 0.26f) : new Color(0.68f, 0.14f, 0.14f));
            GUI.Label(hdr, (pass ? "RULES MAP: PASS  " : "RULES MAP: FAIL  ") + $"({_score}/{config.startingScore})", _badgeStyle);

            float y = card.y + 66f * s;
            GUI.Label(new Rect(card.x + 18f * s, y, w - 36f * s, 22f * s),
                $"Mistakes: {_violations.Count}   •   Time: {(int)_elapsed / 60:00}:{(int)_elapsed % 60:00}   •   Pass mark: {config.passingScore}", _headStyle);
            y += 28f * s;

            int show = Mathf.Min(_violations.Count, 7);
            if (show == 0)
            {
                GUI.Label(new Rect(card.x + 18f * s, y, w - 36f * s, 34f * s),
                    "Perfect drive! You followed every IRC traffic rule, sign, and limit.", _bodyStyle);
            }
            for (int i = 0; i < show; i++)
            {
                var v = _violations[i];
                GUI.Label(new Rect(card.x + 18f * s, y, w - 36f * s, 32f * s),
                    $"• [{v.zone}] {v.rule} (-{v.penalty}) — {v.reason}", _bodyStyle);
                y += 30f * s;
            }

            if (GUI.Button(new Rect(card.x + 28f * s, card.yMax - 48f * s, 210f * s, 34f * s), "RESTART RULES MAP"))
                SceneManager.LoadScene("RulesMap");
            if (GUI.Button(new Rect(card.xMax - 238f * s, card.yMax - 48f * s, 210f * s, 34f * s), "BACK TO RTO TRACK"))
                SceneManager.LoadScene("AhmedabadRTO_TestTrack");
        }

        private (IRCSignMarker, float) FindNextSignAhead()
        {
            IRCSignMarker best = null;
            float bestDist = 140f;
            Vector3 p = _car.transform.position;
            Vector3 fwd = _car.transform.forward;
            for (int i = 0; i < _signs.Count; i++)
            {
                if (_signs[i] == null) continue;
                Vector3 d = _signs[i].transform.position - p;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist < 4f || dist > bestDist) continue;
                if (Vector3.Dot(d.normalized, fwd) > 0.35f)
                {
                    bestDist = dist;
                    best = _signs[i];
                }
            }
            return (best, bestDist);
        }

        private void Fill(Rect r, Color c)
        {
            var prev = GUI.color; GUI.color = c; GUI.DrawTexture(r, _whiteTex); GUI.color = prev;
        }

        private void Border(Rect r, Color c, float t)
        {
            Fill(new Rect(r.x, r.y, r.width, t), c);
            Fill(new Rect(r.x, r.yMax - t, r.width, t), c);
            Fill(new Rect(r.x, r.y, t, r.height), c);
            Fill(new Rect(r.xMax - t, r.y, t, r.height), c);
        }
    }
}
