using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AhmedabadRTO
{
    /// <summary>
    /// Upgrades the existing RHD cockpit controls, textures, gauges, mirrors & lighting at runtime
    /// on both AhmedabadRTO_TestTrack and RulesMap — zero scene rebuild required, zero plain cube walls,
    /// zero changes to physics, test rules, scoring, or non-FPP camera modes.
    /// Ready to swap out cleanly once a free-licensed .fbx/.glb interior is placed in Assets/Imports/Interior/.
    /// </summary>
    public class FPPInteriorUpgrader : MonoBehaviour
    {
        private static bool _hooked;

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
            if (FindAnyObjectByType<VehicleController>() == null)
                return;
            if (FindAnyObjectByType<FPPInteriorUpgrader>() != null)
                return;
            new GameObject("FPPInteriorUpgrader").AddComponent<FPPInteriorUpgrader>();
        }

        private void Start()
        {
            var car = FindAnyObjectByType<VehicleController>();
            if (car == null || !car.useProceduralUpgrades) return;
            Transform interior = car.transform.Find("Body/Interior_RHD");
            if (interior == null) return;

            var dash = car.GetComponent<DashboardController>();
            var camSwitcher = FindAnyObjectByType<CameraSwitcher>();

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            // Strictly matte, environment-reflection-OFF interior materials (NEVER share with exterior or catch the bright car probe!)
            Material softPlastic = CreateGrainedMaterial("FPP_SoftPlastic", lit, new Color(0.078f, 0.082f, 0.090f), 0.12f, 0.0f, 22f, 2.2f);
            Material leatherMat = CreateGrainedMaterial("FPP_Leather", lit, new Color(0.095f, 0.090f, 0.094f), 0.18f, 0.0f, 44f, 2.8f);
            Material satinMetal = CreateSatinInteriorMetal("FPP_SatinInteriorMetal", lit);
            Material fabricMat = CreateGrainedMaterial("FPP_SeatFabric", lit, new Color(0.135f, 0.142f, 0.158f), 0.06f, 0.0f, 68f, 2.5f);
            Material redAccent = MakeSolidMatte("FPP_StitchRed", lit, new Color(0.76f, 0.13f, 0.11f), 0.18f, 0f);
            Material matteTrim = MakeSolidMatte("FPP_MatteTrim", lit, new Color(0.065f, 0.068f, 0.076f), 0.10f, 0f);

            // 1. Isolate ALL interior surfaces to dedicated matte, zero-reflection materials (breaks shared exterior material links!)
            AssignMat(interior, "DashboardMain", softPlastic);
            AssignMat(interior, "DashHoodCowl", leatherMat);
            AssignMat(interior, "CenterConsole", softPlastic);
            AssignMat(interior, "DriverSeat", fabricMat);
            AssignMat(interior, "DriverBack", fabricMat);
            AssignMat(interior, "DriverHeadrest", leatherMat);
            AssignMat(interior, "PassengerSeat", fabricMat);
            AssignMat(interior, "PassengerBack", fabricMat);
            AssignMat(interior, "PassengerHeadrest", leatherMat);
            AssignMat(interior, "RearBenchSeat", fabricMat);
            AssignMat(interior, "RearBenchBack", fabricMat);
            AssignMat(interior, "RearHeadrest_L", leatherMat);
            AssignMat(interior, "RearHeadrest_R", leatherMat);
            AssignMat(interior, "RearParcelShelf", softPlastic);
            AssignMat(interior, "Pedal_Clutch", matteTrim);
            AssignMat(interior, "Pedal_Brake", matteTrim);
            AssignMat(interior, "Pedal_Accel", satinMetal);
            AssignMat(interior, "RearViewMirror_Housing", matteTrim);
            Transform gearPivot = interior.Find("GearStickPivot");
            if (gearPivot != null)
            {
                AssignMat(gearPivot, "GearShaft", satinMetal);
                AssignMat(gearPivot, "GearKnob", leatherMat);
            }
            Transform swPivot = interior.Find("SteeringWheelPivot");
            if (swPivot != null)
                AssignMat(swPivot, "SteeringHub", matteTrim);

            // 2. Replace choppy 16-cube steering wheel rim with a smooth sculpted leather torus + red top stitch + horn pad!
            UpgradeSteeringWheel(interior, leatherMat, satinMetal, redAccent);

            // 3. Add sculpted leather shift boot around gear lever base + working handbrake lever with satin button!
            AddGearShiftBoot(interior, leatherMat);
            Transform hbLever = AddHandbrakeLever(interior, leatherMat, satinMetal);

            // 4. Add crisp World-Space digital cluster strip (Gear + Speed + Fuel bar) & gentle backlit dials + fix lamp emission!
            UpgradeInstrumentCluster(interior, dash, lit);

            // 5. Add soft ambient cabin dome light matching Day / Sunset / Night
            Light dome = AddCabinDomeLight(interior);

            // 6. Wire new controls & wipers cleanly to DashboardController
            if (dash != null)
            {
                dash.handbrakeLever = hbLever;
                dash.cabinDomeLight = dome;
                dash.wiperLeft = car.transform.Find("Body/Wiper_L");
                dash.wiperRight = car.transform.Find("Body/Wiper_R");
                dash.EnsureLampKeywords();
                dash.CaptureControlBases();
            }

            // 7. Wire separate Outer Glass (glossy) vs Inner Glass (96.5% clear, faint reflection) & matte FPP A-pillars!
            if (camSwitcher != null)
            {
                camSwitcher.fppFov = 68f;
                if (camSwitcher.fppAnchor != null)
                {
                    camSwitcher.fppAnchor.localPosition = new Vector3(0.34f, 1.25f, -0.09f);
                    camSwitcher.fppAnchor.localRotation = Quaternion.Euler(4.5f, 0f, 0f);
                }

                Transform ws = car.transform.Find("Body/WindshieldFront");
                Material outerWs = ws != null && ws.GetComponent<Renderer>() != null ? ws.GetComponent<Renderer>().sharedMaterial : null;
                Material innerWs = CreateInnerWindshieldMaterial();

                Transform pFL = car.transform.Find("Body/Pillar_FL");
                Transform pFR = car.transform.Find("Body/Pillar_FR");
                Renderer[] aPillars =
                {
                    pFL != null ? pFL.GetComponent<Renderer>() : null,
                    pFR != null ? pFR.GetComponent<Renderer>() : null
                };
                camSwitcher.ConfigureFPPOptics(outerWs, innerWs, aPillars, matteTrim);
            }
        }

        private void UpgradeSteeringWheel(Transform interior, Material leatherMat, Material brushedMetal, Material redAccent)
        {
            Transform sw = interior.Find("SteeringWheelPivot");
            if (sw == null || sw.Find("SmoothWheelRim") != null) return;

            // Hide old choppy 16-cube rim segments
            for (int i = 0; i < sw.childCount; i++)
            {
                Transform c = sw.GetChild(i);
                if (c.name.StartsWith("Rim_")) c.gameObject.SetActive(false);
            }

            // Smooth 48x16 torus leather steering wheel rim
            Mesh rimMesh = BuildTorusMesh(0.175f, 0.017f, 48, 16, "Proc_SteeringTorus");
            var rimGo = new GameObject("SmoothWheelRim", typeof(MeshFilter), typeof(MeshRenderer));
            rimGo.transform.SetParent(sw, false);
            rimGo.GetComponent<MeshFilter>().sharedMesh = rimMesh;
            rimGo.GetComponent<MeshRenderer>().sharedMaterial = leatherMat;

            // Subtle sporty red top-center steering marker band (helps learner see straight wheels!)
            Mesh bandMesh = BuildTorusArcMesh(0.175f, 0.0185f, 84f, 96f, 8, 12, "Proc_TopCenterMarker");
            var bandGo = new GameObject("TopCenterMarker", typeof(MeshFilter), typeof(MeshRenderer));
            bandGo.transform.SetParent(sw, false);
            bandGo.GetComponent<MeshFilter>().sharedMesh = bandMesh;
            bandGo.GetComponent<MeshRenderer>().sharedMaterial = redAccent;

            // Sculpted brushed metal spoke trim
            AssignMat(sw, "SteeringSpokeL", brushedMetal);
            AssignMat(sw, "SteeringSpokeR", brushedMetal);
            AssignMat(sw, "SteeringSpokeB", brushedMetal);

            // Clean rounded horn pad cap
            var pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pad.name = "HornPadCap";
            pad.transform.SetParent(sw, false);
            pad.transform.localPosition = new Vector3(0f, 0f, -0.014f);
            pad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            pad.transform.localScale = new Vector3(0.118f, 0.012f, 0.118f);
            pad.GetComponent<Renderer>().sharedMaterial = leatherMat;
            Destroy(pad.GetComponent<Collider>());
        }

        private void AddGearShiftBoot(Transform interior, Material leatherMat)
        {
            if (interior.Find("GearShiftBoot") != null) return;
            Mesh cone = BuildTruncatedConeMesh(0.068f, 0.022f, 0.095f, 20, "Proc_GearBoot");
            var go = new GameObject("GearShiftBoot", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(interior, false);
            go.transform.localPosition = new Vector3(0.02f, 0.80f, 0.16f);
            go.GetComponent<MeshFilter>().sharedMesh = cone;
            go.GetComponent<MeshRenderer>().sharedMaterial = leatherMat;
        }

        private Transform AddHandbrakeLever(Transform interior, Material leatherMat, Material chromeMat)
        {
            Transform existing = interior.Find("HandbrakePivot");
            if (existing != null) return existing;

            var pivot = new GameObject("HandbrakePivot").transform;
            pivot.SetParent(interior, false);
            pivot.localPosition = new Vector3(0.04f, 0.78f, -0.10f);

            var handle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            handle.name = "HandbrakeGrip";
            handle.transform.SetParent(pivot, false);
            handle.transform.localPosition = new Vector3(0f, 0.03f, 0.11f);
            handle.transform.localRotation = Quaternion.Euler(78f, 0f, 0f);
            handle.transform.localScale = new Vector3(0.032f, 0.12f, 0.032f);
            handle.GetComponent<Renderer>().sharedMaterial = leatherMat;
            Destroy(handle.GetComponent<Collider>());

            var btn = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            btn.name = "HandbrakeButton";
            btn.transform.SetParent(pivot, false);
            btn.transform.localPosition = new Vector3(0f, 0.056f, 0.228f);
            btn.transform.localRotation = Quaternion.Euler(78f, 0f, 0f);
            btn.transform.localScale = new Vector3(0.018f, 0.014f, 0.018f);
            btn.GetComponent<Renderer>().sharedMaterial = chromeMat;
            Destroy(btn.GetComponent<Collider>());

            return pivot;
        }

        private void UpgradeInstrumentCluster(Transform interior, DashboardController dash, Shader lit)
        {
            Transform cluster = interior.Find("InstrumentCluster");
            if (cluster == null || dash == null) return;

            // Backlight existing analog dials gently with _EMISSION so they stay crystal clear at sunset/night
            BacklightDial(cluster.Find("SpeedDial"), ProceduralTextureFactory.CreateDashboardDialTexture(512, false), lit);
            BacklightDial(cluster.Find("RpmDial"), ProceduralTextureFactory.CreateDashboardDialTexture(512, true), lit);

            if (cluster.Find("DigitalMID_Canvas") != null) return;

            // Crisp World-Space digital Multi-Information Display (Gear + Digital km/h + Fuel bar)
            var canvasGo = new GameObject("DigitalMID_Canvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(cluster, false);
            canvasGo.transform.localPosition = new Vector3(0f, -0.004f, -0.008f);
            canvasGo.transform.localRotation = Quaternion.identity;
            canvasGo.transform.localScale = Vector3.one * 0.00042f;

            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var crt = canvasGo.GetComponent<RectTransform>();
            crt.sizeDelta = new Vector2(110f, 130f);

            var bg = new GameObject("MID_Bg", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(canvasGo.transform, false);
            var bgRt = bg.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
            bg.GetComponent<Image>().color = new Color(0.02f, 0.04f, 0.07f, 0.94f);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

            dash.clusterGearText = MakeMIDText("GearText", bg.transform, font, "N", 46, new Color(0.32f, 0.88f, 1.0f), new Vector2(0f, 34f), new Vector2(100f, 54f));
            dash.clusterSpeedText = MakeMIDText("SpeedText", bg.transform, font, "0", 28, Color.white, new Vector2(0f, -8f), new Vector2(100f, 34f));
            MakeMIDText("UnitLabel", bg.transform, font, "KM/H", 13, new Color(0.7f, 0.8f, 0.9f), new Vector2(0f, -28f), new Vector2(90f, 18f));

            // Fuel bar (E -> F)
            MakeMIDText("FuelE", bg.transform, font, "E", 12, new Color(1f, 0.45f, 0.3f), new Vector2(-38f, -49f), new Vector2(18f, 16f));
            MakeMIDText("FuelF", bg.transform, font, "F", 12, new Color(0.55f, 0.95f, 0.72f), new Vector2(38f, -49f), new Vector2(18f, 16f));

            var barBg = new GameObject("FuelBarBg", typeof(RectTransform), typeof(Image));
            barBg.transform.SetParent(bg.transform, false);
            var barBgRt = barBg.GetComponent<RectTransform>();
            barBgRt.anchoredPosition = new Vector2(0f, -49f);
            barBgRt.sizeDelta = new Vector2(58f, 9f);
            barBg.GetComponent<Image>().color = new Color(0.14f, 0.16f, 0.20f, 1f);

            var fillGo = new GameObject("FuelBarFill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(barBg.transform, false);
            var fRt = fillGo.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero; fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero; fRt.offsetMax = Vector2.zero;
            var fillImg = fillGo.GetComponent<Image>();
            fillImg.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillAmount = dash.fuelLevel01;
            fillImg.color = new Color(0.28f, 0.86f, 0.96f);
            dash.fuelBarFill = fillImg;
        }

        private Text MakeMIDText(string name, Transform parent, Font font, string text, int size, Color col, Vector2 pos, Vector2 sz)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = sz;
            var t = go.GetComponent<Text>();
            t.text = text; t.font = font; t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = col;
            return t;
        }

        private void BacklightDial(Transform dial, Texture2D tex, Shader lit)
        {
            if (dial == null) return;
            var r = dial.GetComponent<Renderer>();
            if (r == null) return;
            var m = new Material(lit) { name = "Mat_DialBacklit_" + dial.name };
            m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            m.SetTexture("_EmissionMap", tex);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(0.75f, 0.88f, 1.0f) * 0.72f); // Crisp & glare-free in FPP
            m.SetFloat("_Smoothness", 0.14f);
            DisableEnvReflections(m);
            r.sharedMaterial = m;
        }

        private Light AddCabinDomeLight(Transform interior)
        {
            Transform existing = interior.Find("CabinDomeLight");
            if (existing != null) return existing.GetComponent<Light>();
            var go = new GameObject("CabinDomeLight");
            go.transform.SetParent(interior, false);
            go.transform.localPosition = new Vector3(0.06f, 1.38f, 0.14f);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 2.6f;
            l.intensity = 0.62f;
            l.color = new Color(1.0f, 0.78f, 0.52f);
            l.shadows = LightShadows.None;
            return l;
        }

        // --- Procedural Smooth Interior Geometry Helpers (no boxy cubes!) ---

        private static Mesh BuildTorusMesh(float majorR, float minorR, int majSegs, int minSegs, string name)
        {
            return BuildTorusArcMesh(majorR, minorR, 0f, 360f, majSegs, minSegs, name);
        }

        private static Mesh BuildTorusArcMesh(float majorR, float minorR, float startDeg, float endDeg, int majSegs, int minSegs, string name)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            float sRad = startDeg * Mathf.Deg2Rad;
            float eRad = endDeg * Mathf.Deg2Rad;

            for (int i = 0; i <= majSegs; i++)
            {
                float u = (float)i / majSegs;
                float a = Mathf.Lerp(sRad, eRad, u);
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                for (int j = 0; j <= minSegs; j++)
                {
                    float v = (float)j / minSegs;
                    float b = v * Mathf.PI * 2f;
                    float cb = Mathf.Cos(b), sb = Mathf.Sin(b);
                    float r = majorR + minorR * cb;
                    verts.Add(new Vector3(ca * r, sa * r, sb * minorR));
                    uvs.Add(new Vector2(u * 6f, v * 2f));
                }
            }

            int stride = minSegs + 1;
            for (int i = 0; i < majSegs; i++)
            {
                for (int j = 0; j < minSegs; j++)
                {
                    int p00 = i * stride + j;
                    int p01 = p00 + 1;
                    int p10 = (i + 1) * stride + j;
                    int p11 = p10 + 1;
                    tris.Add(p00); tris.Add(p10); tris.Add(p11);
                    tris.Add(p00); tris.Add(p11); tris.Add(p01);
                }
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildTruncatedConeMesh(float rBot, float rTop, float h, int segs, string name)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int y = 0; y <= 2; y++)
            {
                float t = y * 0.5f;
                float r = Mathf.Lerp(rBot, rTop, t) * (y == 1 ? 1.08f : 1f);
                for (int i = 0; i <= segs; i++)
                {
                    float u = (float)i / segs;
                    float a = u * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(a) * r, t * h, Mathf.Sin(a) * r));
                    uvs.Add(new Vector2(u * 2f, t));
                }
            }
            int stride = segs + 1;
            for (int y = 0; y < 2; y++)
            {
                for (int i = 0; i < segs; i++)
                {
                    int a = y * stride + i;
                    int b = a + 1;
                    int c = a + stride;
                    int d = c + 1;
                    tris.Add(a); tris.Add(c); tris.Add(d);
                    tris.Add(a); tris.Add(d); tris.Add(b);
                }
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // --- Procedural Fine-Grain Interior PBR Material Helpers ---

        private static Material CreateGrainedMaterial(string name, Shader shader, Color baseCol, float smooth, float metal, float freq, float bumpStrength)
        {
            const int N = 128;
            var colTex = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            var nrmTex = new Texture2D(N, N, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            var h = new float[N * N];
            var cpx = new Color[N * N];
            var npx = new Color[N * N];
            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    float u = (float)x / N; float v = (float)y / N;
                    float g = Mathf.PerlinNoise(u * freq + 1.3f, v * freq + 4.1f);
                    h[y * N + x] = g;
                    float s = 0.88f + g * 0.24f;
                    cpx[y * N + x] = new Color(baseCol.r * s, baseCol.g * s, baseCol.b * s, 1f);
                }
            }
            for (int y = 0; y < N; y++)
            {
                int ym = (y - 1 + N) % N; int yp = (y + 1) % N;
                for (int x = 0; x < N; x++)
                {
                    int xm = (x - 1 + N) % N; int xp = (x + 1) % N;
                    float dx = (h[y * N + xp] - h[y * N + xm]) * bumpStrength;
                    float dy = (h[yp * N + x] - h[ym * N + x]) * bumpStrength;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    npx[y * N + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            colTex.SetPixels(cpx); colTex.Apply(true);
            nrmTex.SetPixels(npx); nrmTex.Apply(true);

            var m = new Material(shader) { name = name };
            m.SetTexture("_BaseMap", colTex); m.SetTextureScale("_BaseMap", new Vector2(4f, 4f));
            m.SetTexture("_BumpMap", nrmTex); m.SetTextureScale("_BumpMap", new Vector2(4f, 4f));
            m.SetFloat("_BumpScale", 0.55f);
            m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            DisableEnvReflections(m);
            return m;
        }

        private static Material CreateSatinInteriorMetal(string name, Shader shader)
        {
            const int N = 128;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
            {
                float streak = Mathf.PerlinNoise(0.5f, (float)y / N * 48f);
                for (int x = 0; x < N; x++)
                {
                    float fine = Mathf.PerlinNoise((float)x / N * 6f, (float)y / N * 60f);
                    float v = 0.42f + streak * 0.10f + fine * 0.06f;
                    px[y * N + x] = new Color(v, v + 0.01f, v + 0.02f, 1f);
                }
            }
            tex.SetPixels(px); tex.Apply(true);
            var m = new Material(shader) { name = name };
            m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Metallic", 0.35f);
            m.SetFloat("_Smoothness", 0.22f);
            DisableEnvReflections(m);
            return m;
        }

        private static Material MakeSolidMatte(string name, Shader shader, Color col, float smooth, float metal)
        {
            var m = new Material(shader) { name = name };
            m.color = col;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            DisableEnvReflections(m);
            return m;
        }

        private static void DisableEnvReflections(Material m)
        {
            if (m == null) return;
            if (m.HasProperty("_EnvironmentReflections")) m.SetFloat("_EnvironmentReflections", 0f);
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        }

        private static Material CreateInnerWindshieldMaterial()
        {
            Shader ag = Shader.Find("AhmedabadRTO/AutoGlass");
            if (ag == null) return null;
            var m = new Material(ag) { name = "Mat_AutoGlass_InnerFPP" };
            m.SetFloat("_Cull", 1f); // CullMode.Front -> renders clean inner glass face only!
            m.SetColor("_TintColor", new Color(0.05f, 0.08f, 0.12f, 1f));
            m.SetFloat("_BaseAlpha", 0.035f);   // 96.5% clear looking straight ahead!
            m.SetFloat("_EdgeAlpha", 0.14f);    // Very faint side/top sheen only
            m.SetFloat("_FresnelPower", 4.5f);
            m.SetFloat("_F0", 0.02f);
            m.SetFloat("_Smoothness", 0.90f);
            m.SetFloat("_ReflectionBoost", 0.14f);
            m.SetColor("_FritColor", new Color(0.02f, 0.022f, 0.026f, 1f));
            m.SetFloat("_FritWidth", 0.024f);
            m.SetFloat("_SpecStrength", 0.12f);
            return m;
        }

        private static void AssignMat(Transform parent, string childName, Material mat)
        {
            Transform t = parent.Find(childName);
            if (t == null) return;
            var r = t.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
        }
    }
}
