using UnityEngine;
using UnityEngine.SceneManagement;

namespace AhmedabadRTO
{
    /// <summary>
    /// Applies the enlarged Parallel Parking bay (7.4 x 2.85 m, +1.0 m longer & +0.3 m wider)
    /// and all missing road borders (with solid BoxColliders + registered BoundarySensors)
    /// live on AhmedabadRTO_TestTrack immediately on Play — matching AhmedabadRTOProjectBuilder.cs!
    /// Skips automatically if the scene was already rebuilt with the updated builder.
    /// Zero changes to other tracks, car physics, or scoring.
    /// </summary>
    public class ParkingAndBordersUpgrader : MonoBehaviour
    {
        private const float NewBayL = 7.4f;
        private const float NewBayW = 2.85f;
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
            if (SceneManager.GetActiveScene().name != "AhmedabadRTO_TestTrack") return;
            if (FindAnyObjectByType<ParkingAndBordersUpgrader>() != null) return;
            new GameObject("ParkingAndBordersUpgrader").AddComponent<ParkingAndBordersUpgrader>();
        }

        private void Start()
        {
            UpgradeParkingBay();
            AddMissingRoadBorders();
        }

        private void UpgradeParkingBay()
        {
            var bayGo = GameObject.Find("Stage2_ParallelParking/ParallelParkingBay");
            if (bayGo == null) return;
            var eval = bayGo.GetComponent<ParkingEvaluator>();
            if (eval == null || eval.bayLengthMeters >= NewBayL - 0.05f) return; // Already upgraded by rebuild!

            Transform bay = bayGo.transform;
            bay.position = new Vector3(44.05f, 0f, 2.0f);

            SetLocalScale(bay, "BayMarkingFloor", new Vector3(NewBayW, 0.02f, NewBayL));
            SetLocalScale(bay, "BayInnerAsphalt", new Vector3(NewBayW - 0.30f, 0.02f, NewBayL - 0.30f));

            // Back curb (West edge)
            Transform backCurb = bay.Find("Parking Back Curb");
            if (backCurb != null)
            {
                backCurb.localPosition = new Vector3(-NewBayW * 0.5f - 0.14f, 0.09f, 0f);
                backCurb.localScale = new Vector3(0.28f, 0.18f, NewBayL + 0.88f);
            }

            // 4 IR sensor bollards matching new bay corners
            if (eval.ultrasonicBollards != null && eval.ultrasonicBollards.Length >= 4)
            {
                Vector3[] corners =
                {
                    new Vector3(-NewBayW * 0.5f, 0.55f,  NewBayL * 0.5f + 0.25f),
                    new Vector3( NewBayW * 0.5f, 0.55f,  NewBayL * 0.5f + 0.25f),
                    new Vector3(-NewBayW * 0.5f, 0.55f, -NewBayL * 0.5f - 0.25f),
                    new Vector3( NewBayW * 0.5f, 0.55f, -NewBayL * 0.5f - 0.25f)
                };
                for (int i = 0; i < 4; i++)
                    if (eval.ultrasonicBollards[i] != null)
                        eval.ultrasonicBollards[i].localPosition = corners[i];
            }

            SetLocalPos(bay, "WheelStop_Front", new Vector3(-0.35f, 0.06f,  NewBayL * 0.5f - 0.72f));
            SetLocalPos(bay, "WheelStop_Rear",  new Vector3(-0.35f, 0.06f, -NewBayL * 0.5f + 0.72f));

            // Keep approach traffic cones clear of longer bay ends
            Transform stage2 = bay.parent;
            if (stage2 != null)
            {
                for (int i = 0; i < stage2.childCount; i++)
                {
                    Transform c = stage2.GetChild(i);
                    if (!c.name.Contains("Cone")) continue;
                    Vector3 p = c.position;
                    if (Mathf.Abs(p.x - 45.2f) < 0.8f)
                    {
                        if (p.z < 0f && p.z > -9.2f) p.z = -9.5f;
                        if (p.z > 0f && p.z < 13.2f) p.z = 13.5f;
                        c.position = p;
                    }
                }
            }

            eval.bayLengthMeters = NewBayL;
            eval.bayWidthMeters = NewBayW;
        }

        private void AddMissingRoadBorders()
        {
            if (GameObject.Find("MissingRoadBorders") != null) return; // Already built by scene rebuild!

            var root = new GameObject("MissingRoadBorders").transform;
            Material kerbMat = FindExistingKerbMaterial();
            var testEval = FindAnyObjectByType<TestEvaluator>();

            const float kw = 0.28f;
            const float kh = 0.18f;

            // Stage 2 Park Straight — West edge flanking the 7.4 m parking bay (leaves -2.1 .. +6.1 bay opening clear!)
            SpawnKerb(root, new Vector3(45.4f, 0f, -26.7f), new Vector3(45.4f, 0f, -2.1f), kw, kh, kerbMat, TestStageId.ParallelParking, "Stage2 West Curb S", testEval);
            SpawnKerb(root, new Vector3(45.4f, 0f,   6.1f), new Vector3(45.4f, 0f, 19.3f), kw, kh, kerbMat, TestStageId.ParallelParking, "Stage2 West Curb N", testEval);
            // Stage 2 East outer corner gaps
            SpawnKerb(root, new Vector3(51.4f, 0f, -33.3f), new Vector3(51.4f, 0f, -25.0f), kw, kh, kerbMat, TestStageId.ParallelParking, "SE Corner East Curb", testEval);
            SpawnKerb(root, new Vector3(51.4f, 0f,  17.0f), new Vector3(51.4f, 0f,  25.3f), kw, kh, kerbMat, TestStageId.ParallelParking, "NE Corner East Curb", testEval);
            // SE Turn Pad South cap & inner corner
            SpawnKerb(root, new Vector3(44.0f, 0f, -33.3f), new Vector3(51.4f, 0f, -33.3f), kw, kh, kerbMat, TestStageId.ParallelParking, "SE Corner South Curb", testEval);
            SpawnKerb(root, new Vector3(42.0f, 0f, -26.7f), new Vector3(45.4f, 0f, -26.7f), kw, kh, kerbMat, TestStageId.ParallelParking, "SE Inner Corner Curb", testEval);
            // Stage 2 -> Stage 3 connector South edge & NE North corner gap
            SpawnKerb(root, new Vector3(20.0f, 0f,  19.3f), new Vector3(45.4f, 0f,  19.3f), kw, kh, kerbMat, TestStageId.Figure8, "ParkToFig8 South Curb", testEval);
            SpawnKerb(root, new Vector3(44.0f, 0f,  25.3f), new Vector3(51.4f, 0f,  25.3f), kw, kh, kerbMat, TestStageId.Figure8, "NE Corner North Curb", testEval);
            // Stage 1 small launch transition gaps
            SpawnKerb(root, new Vector3(-42.0f, 0f, -33.3f), new Vector3(-40.0f, 0f, -33.3f), kw, kh, kerbMat, TestStageId.GradientSlope, "Stage1 Gap S", testEval);
            SpawnKerb(root, new Vector3(-42.0f, 0f, -26.7f), new Vector3(-40.0f, 0f, -26.7f), kw, kh, kerbMat, TestStageId.GradientSlope, "Stage1 Gap N", testEval);
            // Stage 3 -> Stage 4 diagonal link borders
            SpawnKerb(root, new Vector3(-12.2f, 0f, 10.6f), new Vector3(-20.4f, 0f,  1.4f), kw, kh, kerbMat, TestStageId.ReverseS, "Fig8ToRevS NW Curb", testEval);
            SpawnKerb(root, new Vector3( -8.8f, 0f,  5.8f), new Vector3(-18.4f, 0f, -4.6f), kw, kh, kerbMat, TestStageId.ReverseS, "Fig8ToRevS SE Curb", testEval);
            // Stage 4 -> Stage 5 exit corner funnel kerbs (North finish remains wide open!)
            SpawnKerb(root, new Vector3(-61.4f, 0f, -4.0f), new Vector3(-61.4f, 0f,  4.0f), kw, kh, kerbMat, TestStageId.FinalExit, "Exit Corner West Curb", testEval);
            SpawnKerb(root, new Vector3(-54.6f, 0f,  1.6f), new Vector3(-54.6f, 0f,  4.0f), kw, kh, kerbMat, TestStageId.FinalExit, "Exit Corner East Curb", testEval);
        }

        private static void SpawnKerb(Transform parent, Vector3 a, Vector3 b, float width, float height, Material mat, TestStageId stage, string label, TestEvaluator eval)
        {
            Vector3 mid = (a + b) * 0.5f;
            mid.y += height * 0.5f;
            float len = Vector3.Distance(a, b) + 0.08f;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = label;
            go.tag = "Curb";
            go.transform.SetParent(parent, false);
            go.transform.position = mid;
            go.transform.rotation = Quaternion.LookRotation((b - a).normalized);
            go.transform.localScale = new Vector3(width, height, len);
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;

            var bs = go.AddComponent<BoundarySensor>();
            bs.sensorKind = BoundarySensorKind.Curb;
            bs.stageId = stage;
            bs.label = label;
            bs.isTriggerLine = false;
            if (eval != null) eval.RegisterBoundarySensor(bs);
        }

        private static Material FindExistingKerbMaterial()
        {
            var cur = GameObject.Find("Stage2_ParallelParking/ParallelParkingBay/Parking Back Curb");
            if (cur != null && cur.GetComponent<Renderer>() != null)
                return cur.GetComponent<Renderer>().sharedMaterial;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(lit) { color = new Color(0.95f, 0.78f, 0.12f) };
            return m;
        }

        private static void SetLocalScale(Transform parent, string childName, Vector3 s)
        {
            Transform t = parent.Find(childName);
            if (t != null) t.localScale = s;
        }

        private static void SetLocalPos(Transform parent, string childName, Vector3 p)
        {
            Transform t = parent.Find(childName);
            if (t != null) t.localPosition = p;
        }
    }
}
