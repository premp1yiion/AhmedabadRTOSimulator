using System.Collections.Generic;
using UnityEngine;

namespace AhmedabadRTO
{
    /// <summary>
    /// High-detail procedural automotive mesh generator for a sleek, sculpted modern Indian
    /// compact 5-door hatchback (Swift / i20 / Polo GT class). Uses Catmull-Rom longitudinal
    /// splines, smooth 32-point curved cross-sections, sculpted Gaussian fender flares,
    /// rounded nose/tail dome caps, carved wheel-arch clearance, and a dual-wall hollow
    /// slash-cut chrome exhaust assembly with underbody muffler & bent pipe.
    /// Coordinate convention: +Z forward, +Y up, +X right.
    /// </summary>
    public static class ProceduralCarMeshFactory
    {
        private struct CarStation
        {
            public float z;
            public float yBottom;
            public float ySill;
            public float yShoulder;
            public float yBelt;
            public float yDeck;
            public float wBottom;
            public float wSill;
            public float wShoulder;
            public float wBelt;
            public float wDeck;
            public float crownY;   // smooth vertical dome across center hood/roof/tailgate
            public float bellyDrop; // slight rounded underbody curve
        }

        // Authentic wheel axle positions (matching VehicleBuilderHelper WheelColliders)
        private const float FrontAxleZ = 1.225f;
        private const float RearAxleZ = -1.225f;
        private const float WheelArchRadius = 0.365f;
        private const float WheelArchCenterY = 0.325f;

        /// <summary>
        /// Smooth, curvy sculpted hatchback main body shell (~42 spline stations x 32 ring points)
        /// with real rounded bumpers, arched fenders, sculpted door character crease, and dome caps.
        /// </summary>
        public static Mesh CreateHatchbackBodyMesh()
        {
            CarStation[] control =
            {
                // Rounded rear bumper lower lip / fascia (-1.96)
                new CarStation { z = -1.96f, yBottom = 0.34f, ySill = 0.42f, yShoulder = 0.56f, yBelt = 0.68f, yDeck = 0.72f, wBottom = 0.46f, wSill = 0.56f, wShoulder = 0.61f, wBelt = 0.57f, wDeck = 0.44f, crownY = 0.03f, bellyDrop = 0.02f },
                // Curved rear bumper wrap
                new CarStation { z = -1.87f, yBottom = 0.27f, ySill = 0.40f, yShoulder = 0.63f, yBelt = 0.84f, yDeck = 0.90f, wBottom = 0.68f, wSill = 0.78f, wShoulder = 0.82f, wBelt = 0.78f, wDeck = 0.66f, crownY = 0.04f, bellyDrop = 0.02f },
                // Sculpted tailgate & rear haunch
                new CarStation { z = -1.66f, yBottom = 0.23f, ySill = 0.39f, yShoulder = 0.66f, yBelt = 0.93f, yDeck = 0.98f, wBottom = 0.78f, wSill = 0.87f, wShoulder = 0.90f, wBelt = 0.84f, wDeck = 0.72f, crownY = 0.035f, bellyDrop = 0.02f },
                // Rear wheel arch peak (-1.225) — muscular wider stance
                new CarStation { z = -1.22f, yBottom = 0.21f, ySill = 0.42f, yShoulder = 0.68f, yBelt = 0.95f, yDeck = 0.98f, wBottom = 0.79f, wSill = 0.90f, wShoulder = 0.93f, wBelt = 0.86f, wDeck = 0.74f, crownY = 0.02f, bellyDrop = 0.02f },
                // Rear door sculpted curve (subtle waist tuck for premium clearcoat reflections)
                new CarStation { z = -0.62f, yBottom = 0.19f, ySill = 0.38f, yShoulder = 0.63f, yBelt = 0.93f, yDeck = 0.95f, wBottom = 0.78f, wSill = 0.86f, wShoulder = 0.88f, wBelt = 0.83f, wDeck = 0.73f, crownY = 0.015f, bellyDrop = 0.015f },
                // B-pillar center
                new CarStation { z =  0.00f, yBottom = 0.19f, ySill = 0.37f, yShoulder = 0.61f, yBelt = 0.91f, yDeck = 0.93f, wBottom = 0.78f, wSill = 0.85f, wShoulder = 0.87f, wBelt = 0.82f, wDeck = 0.72f, crownY = 0.015f, bellyDrop = 0.015f },
                // Front door / A-pillar cowl base
                new CarStation { z =  0.68f, yBottom = 0.19f, ySill = 0.37f, yShoulder = 0.61f, yBelt = 0.91f, yDeck = 0.93f, wBottom = 0.79f, wSill = 0.86f, wShoulder = 0.88f, wBelt = 0.82f, wDeck = 0.73f, crownY = 0.025f, bellyDrop = 0.015f },
                // Front wheel arch peak (+1.225) — athletic flared fender
                new CarStation { z =  1.22f, yBottom = 0.21f, ySill = 0.40f, yShoulder = 0.63f, yBelt = 0.88f, yDeck = 0.90f, wBottom = 0.79f, wSill = 0.89f, wShoulder = 0.92f, wBelt = 0.84f, wDeck = 0.73f, crownY = 0.045f, bellyDrop = 0.02f },
                // Swept clamshell hood slope
                new CarStation { z =  1.60f, yBottom = 0.22f, ySill = 0.37f, yShoulder = 0.58f, yBelt = 0.79f, yDeck = 0.82f, wBottom = 0.75f, wSill = 0.83f, wShoulder = 0.85f, wBelt = 0.78f, wDeck = 0.67f, crownY = 0.055f, bellyDrop = 0.02f },
                // Curved nose taper
                new CarStation { z =  1.84f, yBottom = 0.24f, ySill = 0.36f, yShoulder = 0.53f, yBelt = 0.69f, yDeck = 0.73f, wBottom = 0.64f, wSill = 0.72f, wShoulder = 0.73f, wBelt = 0.66f, wDeck = 0.54f, crownY = 0.048f, bellyDrop = 0.02f },
                // Smooth rounded bumper apex (+1.98)
                new CarStation { z =  1.98f, yBottom = 0.29f, ySill = 0.38f, yShoulder = 0.49f, yBelt = 0.59f, yDeck = 0.62f, wBottom = 0.42f, wSill = 0.50f, wShoulder = 0.52f, wBelt = 0.46f, wDeck = 0.36f, crownY = 0.032f, bellyDrop = 0.015f }
            };

            CarStation[] smooth = SubdivideStations(control, 4);
            return BuildSculptedLoftMesh(smooth, "Proc_HatchbackBody_v2", true);
        }

        /// <summary>
        /// Sleek aerodynamic floating-roof canopy with curved dome crown and integrated GT spoiler lip.
        /// </summary>
        public static Mesh CreateRoofShellMesh()
        {
            CarStation[] control =
            {
                new CarStation { z = -1.56f, yBottom = 1.42f, ySill = 1.43f, yShoulder = 1.45f, yBelt = 1.47f, yDeck = 1.48f, wBottom = 0.56f, wSill = 0.58f, wShoulder = 0.59f, wBelt = 0.57f, wDeck = 0.50f, crownY = 0.022f, bellyDrop = 0f },
                new CarStation { z = -1.32f, yBottom = 1.38f, ySill = 1.40f, yShoulder = 1.43f, yBelt = 1.46f, yDeck = 1.48f, wBottom = 0.62f, wSill = 0.64f, wShoulder = 0.65f, wBelt = 0.63f, wDeck = 0.56f, crownY = 0.032f, bellyDrop = 0f },
                new CarStation { z = -0.82f, yBottom = 1.40f, ySill = 1.42f, yShoulder = 1.45f, yBelt = 1.48f, yDeck = 1.50f, wBottom = 0.65f, wSill = 0.67f, wShoulder = 0.68f, wBelt = 0.66f, wDeck = 0.59f, crownY = 0.042f, bellyDrop = 0f },
                new CarStation { z = -0.18f, yBottom = 1.40f, ySill = 1.42f, yShoulder = 1.45f, yBelt = 1.48f, yDeck = 1.50f, wBottom = 0.66f, wSill = 0.67f, wShoulder = 0.68f, wBelt = 0.66f, wDeck = 0.59f, crownY = 0.045f, bellyDrop = 0f },
                new CarStation { z =  0.34f, yBottom = 1.36f, ySill = 1.38f, yShoulder = 1.41f, yBelt = 1.43f, yDeck = 1.45f, wBottom = 0.63f, wSill = 0.65f, wShoulder = 0.65f, wBelt = 0.63f, wDeck = 0.56f, crownY = 0.035f, bellyDrop = 0f },
                new CarStation { z =  0.56f, yBottom = 1.31f, ySill = 1.33f, yShoulder = 1.35f, yBelt = 1.37f, yDeck = 1.39f, wBottom = 0.57f, wSill = 0.59f, wShoulder = 0.59f, wBelt = 0.57f, wDeck = 0.50f, crownY = 0.024f, bellyDrop = 0f }
            };

            CarStation[] smooth = SubdivideStations(control, 4);
            return BuildSculptedLoftMesh(smooth, "Proc_HatchbackRoof_v2", false);
        }

        /// <summary>
        /// Sculpted wheel-arch fender flare lip hugging each tire cleanly for an authentic modern stance.
        /// Oriented in local space centered on wheel axle; sideSign = -1 (left) or +1 (right).
        /// </summary>
        public static Mesh CreateWheelArchFlareMesh(float sideSign, float innerR = 0.335f, float outerR = 0.405f, float depth = 0.07f, int segs = 22)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float startAng = -0.10f * Mathf.PI;
            float endAng = 1.10f * Mathf.PI;
            // Cross-section profile (outX, r) around arc
            Vector2[] sec =
            {
                new Vector2(0f, innerR),
                new Vector2(depth * 0.85f, innerR + 0.012f),
                new Vector2(depth * 1.00f, innerR + (outerR - innerR) * 0.42f),
                new Vector2(depth * 0.72f, outerR - 0.01f),
                new Vector2(0f, outerR)
            };

            int pCount = sec.Length;
            for (int i = 0; i <= segs; i++)
            {
                float t = (float)i / segs;
                float ang = Mathf.Lerp(startAng, endAng, t);
                float cy = Mathf.Sin(ang);
                float cz = Mathf.Cos(ang);
                // Taper ends slightly into body skirt (clamp >= 0 to avoid Pow(negative) -> NaN at t=1)
                float endTaper = Mathf.Max(0f, Mathf.Sin(t * Mathf.PI));
                float taper = Mathf.Lerp(0.45f, 1f, Mathf.Pow(endTaper, 0.35f));

                for (int p = 0; p < pCount; p++)
                {
                    float x = sideSign * sec[p].x * taper;
                    float r = sec[p].y;
                    verts.Add(new Vector3(x, r * cy, r * cz));
                    uvs.Add(new Vector2(t, (float)p / (pCount - 1)));
                }
            }

            for (int i = 0; i < segs; i++)
            {
                int a0 = i * pCount;
                int a1 = (i + 1) * pCount;
                for (int p = 0; p < pCount - 1; p++)
                {
                    int i00 = a0 + p;
                    int i01 = a0 + p + 1;
                    int i10 = a1 + p;
                    int i11 = a1 + p + 1;
                    if (sideSign > 0f)
                    {
                        tris.Add(i00); tris.Add(i11); tris.Add(i01);
                        tris.Add(i00); tris.Add(i10); tris.Add(i11);
                    }
                    else
                    {
                        tris.Add(i00); tris.Add(i01); tris.Add(i11);
                        tris.Add(i00); tris.Add(i11); tris.Add(i10);
                    }
                }
            }

            var mesh = new Mesh { name = sideSign > 0f ? "Proc_ArchFlareR" : "Proc_ArchFlareL" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// High-resolution dual-wall hollow chrome exhaust tip with rolled lip & sporty slash-cut rear edge.
        /// Pipe runs along local Z (-Z = rear outlet pointing backward away from car).
        /// </summary>
        public static Mesh CreateExhaustTipMesh(float outerR = 0.045f, float innerR = 0.036f, float length = 0.22f, float slashAngle = 0.024f, int segs = 28)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            // Longitudinal cross-section: inside back -> inner lip -> rolled outer lip -> outer barrel -> inner weld taper
            float[] zBase = { length * 0.35f, -length * 0.42f, -length * 0.48f, -length * 0.50f, -length * 0.47f, -length * 0.40f, length * 0.50f };
            float[] rads  = { innerR * 0.94f, innerR,         innerR + 0.002f, (innerR + outerR) * 0.5f, outerR, outerR, outerR * 0.92f };
            float[] slashWeight = { 0f, 1f, 1f, 1f, 1f, 0.85f, 0f };
            int pCount = zBase.Length;

            for (int r = 0; r <= segs; r++)
            {
                float t = (float)r / segs;
                float ang = t * Mathf.PI * 2f;
                float cx = Mathf.Sin(ang);
                float cy = Mathf.Cos(ang); // +1 top, -1 bottom
                // Slash-cut: top edge projects farther rearward (-Z) than bottom edge
                float zSlash = -cy * slashAngle * 0.5f;

                for (int p = 0; p < pCount; p++)
                {
                    float rad = rads[p];
                    float z = zBase[p] + zSlash * slashWeight[p];
                    verts.Add(new Vector3(cx * rad, cy * rad, z));
                    uvs.Add(new Vector2(t, (float)p / (pCount - 1)));
                }
            }

            for (int r = 0; r < segs; r++)
            {
                int a0 = r * pCount;
                int a1 = (r + 1) * pCount;
                for (int p = 0; p < pCount - 1; p++)
                {
                    int i00 = a0 + p;
                    int i01 = a0 + p + 1;
                    int i10 = a1 + p;
                    int i11 = a1 + p + 1;
                    tris.Add(i00); tris.Add(i01); tris.Add(i11);
                    tris.Add(i00); tris.Add(i11); tris.Add(i10);
                }
            }

            var mesh = new Mesh { name = "Proc_ExhaustTipHollow" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Underbody oval stainless steel muffler / resonator drum tucked cleanly beneath rear bumper.
        /// </summary>
        public static Mesh CreateMufflerDrumMesh(float width = 0.28f, float height = 0.14f, float length = 0.38f, int segs = 24)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float[] zStations = { -length * 0.5f, -length * 0.44f, 0f, length * 0.44f, length * 0.5f };
            float[] scaleStations = { 0.55f, 1.0f, 1.0f, 1.0f, 0.55f };

            for (int s = 0; s < zStations.Length; s++)
            {
                for (int r = 0; r <= segs; r++)
                {
                    float t = (float)r / segs;
                    float ang = t * Mathf.PI * 2f;
                    float x = Mathf.Sin(ang) * width * 0.5f * scaleStations[s];
                    float y = Mathf.Cos(ang) * height * 0.5f * scaleStations[s];
                    verts.Add(new Vector3(x, y, zStations[s]));
                    uvs.Add(new Vector2(t, (float)s / (zStations.Length - 1)));
                }
            }

            int stride = segs + 1;
            for (int s = 0; s < zStations.Length - 1; s++)
            {
                for (int r = 0; r < segs; r++)
                {
                    int i00 = s * stride + r;
                    int i01 = i00 + 1;
                    int i10 = (s + 1) * stride + r;
                    int i11 = i10 + 1;
                    tris.Add(i00); tris.Add(i11); tris.Add(i01);
                    tris.Add(i00); tris.Add(i10); tris.Add(i11);
                }
            }

            // Cap front and rear ends (outward normals)
            int rearC = verts.Count;
            verts.Add(new Vector3(0f, 0f, -length * 0.52f));
            uvs.Add(new Vector2(0.5f, 0f));
            for (int r = 0; r < segs; r++) { tris.Add(rearC); tris.Add(r); tris.Add(r + 1); }

            int frontC = verts.Count;
            int lastRow = (zStations.Length - 1) * stride;
            verts.Add(new Vector3(0f, 0f, length * 0.52f));
            uvs.Add(new Vector2(0.5f, 1f));
            for (int r = 0; r < segs; r++) { tris.Add(frontC); tris.Add(lastRow + r + 1); tris.Add(lastRow + r); }

            var mesh = new Mesh { name = "Proc_MufflerDrum" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// High-resolution contoured automotive tire with curved sidewalls and beveled tread shoulder.
        /// </summary>
        public static Mesh CreateContouredTireMesh(float outerRadius = 0.305f, float innerRadius = 0.195f, float width = 0.215f, int radialSegs = 36)
        {
            float hw = width * 0.5f;
            Vector2[] profile =
            {
                new Vector2(-hw * 0.84f, innerRadius),
                new Vector2(-hw * 0.99f, innerRadius + (outerRadius - innerRadius) * 0.36f),
                new Vector2(-hw * 1.01f, innerRadius + (outerRadius - innerRadius) * 0.62f),
                new Vector2(-hw * 0.95f, outerRadius - 0.024f),
                new Vector2(-hw * 0.78f, outerRadius),
                new Vector2( hw * 0.78f, outerRadius),
                new Vector2( hw * 0.95f, outerRadius - 0.024f),
                new Vector2( hw * 1.01f, innerRadius + (outerRadius - innerRadius) * 0.62f),
                new Vector2( hw * 0.99f, innerRadius + (outerRadius - innerRadius) * 0.36f),
                new Vector2( hw * 0.84f, innerRadius),
                new Vector2(-hw * 0.84f, innerRadius)
            };

            return BuildRevolvedMeshX(profile, radialSegs, "Proc_ContouredTire_v2");
        }

        /// <summary>
        /// High-resolution machined alloy rim barrel.
        /// </summary>
        public static Mesh CreateAlloyRimBarrelMesh(float radius = 0.20f, float width = 0.19f, int radialSegs = 32)
        {
            float hw = width * 0.5f;
            Vector2[] profile =
            {
                new Vector2(-hw, radius * 0.88f),
                new Vector2(-hw, radius),
                new Vector2( hw, radius),
                new Vector2( hw, radius * 0.86f),
                new Vector2( hw * 0.55f, radius * 0.78f),
                new Vector2(-hw * 0.65f, radius * 0.80f),
                new Vector2(-hw, radius * 0.88f)
            };
            return BuildRevolvedMeshX(profile, radialSegs, "Proc_AlloyBarrel_v2");
        }

        /// <summary>
        /// Smooth teardrop aerodynamic wing-mirror shell.
        /// </summary>
        public static Mesh CreateAeroMirrorMesh(bool rightSide)
        {
            CarStation[] control =
            {
                new CarStation { z = -0.058f, yBottom = -0.048f, ySill = -0.028f, yShoulder = 0.004f, yBelt = 0.036f, yDeck = 0.052f, wBottom = 0.072f, wSill = 0.094f, wShoulder = 0.098f, wBelt = 0.090f, wDeck = 0.068f, crownY = 0.008f, bellyDrop = 0.004f },
                new CarStation { z =  0.002f, yBottom = -0.044f, ySill = -0.024f, yShoulder = 0.006f, yBelt = 0.036f, yDeck = 0.052f, wBottom = 0.068f, wSill = 0.090f, wShoulder = 0.095f, wBelt = 0.086f, wDeck = 0.062f, crownY = 0.010f, bellyDrop = 0.004f },
                new CarStation { z =  0.058f, yBottom = -0.024f, ySill = -0.012f, yShoulder = 0.008f, yBelt = 0.024f, yDeck = 0.034f, wBottom = 0.036f, wSill = 0.050f, wShoulder = 0.052f, wBelt = 0.044f, wDeck = 0.030f, crownY = 0.006f, bellyDrop = 0.002f }
            };
            CarStation[] smooth = SubdivideStations(control, 3);
            return BuildSculptedLoftMesh(smooth, rightSide ? "Proc_MirrorR_v2" : "Proc_MirrorL_v2", false);
        }

        /// <summary>
        /// Swept sporty shark-fin roof antenna.
        /// </summary>
        public static Mesh CreateSharkFinMesh()
        {
            CarStation[] control =
            {
                new CarStation { z = -0.105f, yBottom = 0f, ySill = 0.012f, yShoulder = 0.036f, yBelt = 0.058f, yDeck = 0.072f, wBottom = 0.032f, wSill = 0.028f, wShoulder = 0.018f, wBelt = 0.010f, wDeck = 0.005f, crownY = 0.002f, bellyDrop = 0f },
                new CarStation { z = -0.015f, yBottom = 0f, ySill = 0.010f, yShoulder = 0.026f, yBelt = 0.040f, yDeck = 0.050f, wBottom = 0.038f, wSill = 0.032f, wShoulder = 0.022f, wBelt = 0.012f, wDeck = 0.005f, crownY = 0.002f, bellyDrop = 0f },
                new CarStation { z =  0.100f, yBottom = 0f, ySill = 0.004f, yShoulder = 0.008f, yBelt = 0.011f, yDeck = 0.013f, wBottom = 0.014f, wSill = 0.012f, wShoulder = 0.008f, wBelt = 0.005f, wDeck = 0.003f, crownY = 0.001f, bellyDrop = 0f }
            };
            CarStation[] smooth = SubdivideStations(control, 3);
            return BuildSculptedLoftMesh(smooth, "Proc_SharkFin_v2", false);
        }

        /// <summary>
        /// Smooth curved single-sided windshield glass shell with ANALYTIC outward normals
        /// (fixes the old reversed-duplicate triangle bug that cancelled normals to zig-zag noise!).
        /// </summary>
        public static Mesh CreateCurvedWindshieldMesh(bool isFront)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            int segX = 24;
            int segY = 8;
            float yBot = isFront ? 0.91f : 0.98f;
            float yTop = isFront ? 1.38f : 1.43f;
            float zBot = isFront ? 0.89f : -1.70f;
            float zTop = isFront ? 0.44f : -1.33f;
            float wBot = isFront ? 0.71f : 0.65f;
            float wTop = isFront ? 0.58f : 0.54f;
            float bow = isFront ? 0.115f : -0.095f;

            Vector3 Eval(float u, float t)
            {
                float nx = u * 2f - 1f;
                float y = Mathf.Lerp(yBot, yTop, t) + Mathf.Sin(t * Mathf.PI) * 0.012f;
                float zBase = Mathf.Lerp(zBot, zTop, t) + Mathf.Sin(t * Mathf.PI) * (isFront ? 0.014f : -0.012f);
                float hw = Mathf.Lerp(wBot, wTop, t);
                float x = nx * hw;
                float z = zBase + (1f - nx * nx) * bow;
                return new Vector3(x, y, z);
            }

            Vector3 targetOut = isFront ? new Vector3(0f, 0.72f, 0.70f) : new Vector3(0f, 0.72f, -0.70f);
            for (int row = 0; row <= segY; row++)
            {
                float t = (float)row / segY;
                for (int i = 0; i <= segX; i++)
                {
                    float u = (float)i / segX;
                    Vector3 p = Eval(u, t);
                    Vector3 du = Eval(Mathf.Clamp01(u + 0.01f), t) - Eval(Mathf.Clamp01(u - 0.01f), t);
                    Vector3 dt = Eval(u, Mathf.Clamp01(t + 0.01f)) - Eval(u, Mathf.Clamp01(t - 0.01f));
                    Vector3 n = Vector3.Cross(du, dt).normalized;
                    if (Vector3.Dot(n, targetOut) < 0f) n = -n;
                    verts.Add(p);
                    norms.Add(n);
                    uvs.Add(new Vector2(u, t));
                }
            }

            int stride = segX + 1;
            for (int row = 0; row < segY; row++)
            {
                for (int i = 0; i < segX; i++)
                {
                    int a = row * stride + i;
                    int b = a + 1;
                    int c = a + stride;
                    int d = c + 1;
                    if (isFront)
                    {
                        tris.Add(a); tris.Add(d); tris.Add(c);
                        tris.Add(a); tris.Add(b); tris.Add(d);
                    }
                    else
                    {
                        tris.Add(a); tris.Add(c); tris.Add(d);
                        tris.Add(a); tris.Add(d); tris.Add(b);
                    }
                }
            }

            // Guarantee triangle winding faces strictly along analytic outward normal
            if (tris.Count >= 3)
            {
                Vector3 triN = Vector3.Cross(verts[tris[1]] - verts[tris[0]], verts[tris[2]] - verts[tris[0]]);
                if (Vector3.Dot(triN, norms[tris[0]]) < 0f)
                {
                    for (int k = 0; k < tris.Count; k += 3)
                    {
                        int tmp = tris[k + 1];
                        tris[k + 1] = tris[k + 2];
                        tris[k + 2] = tmp;
                    }
                }
            }

            var mesh = new Mesh { name = isFront ? "Proc_WindshieldFront_v3" : "Proc_WindshieldRear_v3" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Black rubber weatherseal perimeter molding matching the curved windshield (adds visible glass thickness).
        /// </summary>
        public static Mesh CreateWindshieldSealFrameMesh(bool isFront, float thickness = 0.028f, float depth = 0.022f)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();

            float yBot = isFront ? 0.91f : 0.98f;
            float yTop = isFront ? 1.38f : 1.43f;
            float zBot = isFront ? 0.89f : -1.70f;
            float zTop = isFront ? 0.44f : -1.33f;
            float wBot = isFront ? 0.71f : 0.65f;
            float wTop = isFront ? 0.58f : 0.54f;
            float bow = isFront ? 0.115f : -0.095f;
            float dirZ = isFront ? -1f : 1f;

            Vector3 Eval(float u, float t)
            {
                float nx = u * 2f - 1f;
                float y = Mathf.Lerp(yBot, yTop, t) + Mathf.Sin(t * Mathf.PI) * 0.012f;
                float zBase = Mathf.Lerp(zBot, zTop, t) + Mathf.Sin(t * Mathf.PI) * (isFront ? 0.014f : -0.012f);
                float hw = Mathf.Lerp(wBot, wTop, t);
                return new Vector3(nx * hw, y, zBase + (1f - nx * nx) * bow);
            }

            void AddStrip(Vector3[] outer, Vector3[] inner)
            {
                int start = verts.Count;
                for (int i = 0; i < outer.Length; i++)
                {
                    verts.Add(outer[i] + new Vector3(0f, 0f, dirZ * -0.004f));
                    verts.Add(inner[i] + new Vector3(0f, 0f, dirZ * -0.004f));
                    verts.Add(outer[i] + new Vector3(0f, 0f, dirZ * depth));
                }
                for (int i = 0; i < outer.Length - 1; i++)
                {
                    int a = start + i * 3;
                    int b = start + (i + 1) * 3;
                    // Front rim
                    tris.Add(a); tris.Add(a + 1); tris.Add(b + 1);
                    tris.Add(a); tris.Add(b + 1); tris.Add(b);
                    tris.Add(a); tris.Add(b + 1); tris.Add(a + 1);
                    tris.Add(a); tris.Add(b); tris.Add(b + 1);
                    // Side depth wall
                    tris.Add(a); tris.Add(b); tris.Add(b + 2);
                    tris.Add(a); tris.Add(b + 2); tris.Add(a + 2);
                }
            }

            const int N = 14;
            var botO = new Vector3[N + 1]; var botI = new Vector3[N + 1];
            var topO = new Vector3[N + 1]; var topI = new Vector3[N + 1];
            for (int i = 0; i <= N; i++)
            {
                float u = (float)i / N;
                botO[i] = Eval(u, 0f); botI[i] = Eval(u, 0.06f);
                topO[i] = Eval(u, 1f); topI[i] = Eval(u, 0.94f);
            }
            AddStrip(botO, botI);
            AddStrip(topO, topI);

            var lO = new Vector3[6]; var lI = new Vector3[6];
            var rO = new Vector3[6]; var rI = new Vector3[6];
            for (int i = 0; i <= 5; i++)
            {
                float t = (float)i / 5f;
                lO[i] = Eval(0f, t); lI[i] = Eval(0.045f, t);
                rO[i] = Eval(1f, t); rI[i] = Eval(0.955f, t);
            }
            AddStrip(lO, lI);
            AddStrip(rO, rI);

            var mesh = new Mesh { name = isFront ? "Proc_WindshieldSeal_F" : "Proc_WindshieldSeal_R" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Clean curved side-window glass mesh tucked flush between beltline & floating roof edge
        /// (replaces the old tilted SideGlass box that poked out above the roof!).
        /// </summary>
        public static Mesh CreateSideWindowMesh(bool rightSide)
        {
            float sx = rightSide ? 1f : -1f;
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float[] zs = { -1.24f, -0.78f, -0.26f, 0.22f, 0.60f };
            float[] yBots = { 0.97f, 0.96f, 0.94f, 0.93f, 0.93f };
            float[] yTops = { 1.37f, 1.39f, 1.39f, 1.36f, 1.29f };
            float[] xBots = { 0.72f, 0.73f, 0.73f, 0.72f, 0.70f };
            float[] xTops = { 0.56f, 0.58f, 0.58f, 0.57f, 0.56f };

            const int segV = 4;
            for (int r = 0; r <= segV; r++)
            {
                float t = (float)r / segV;
                float bulge = Mathf.Sin(t * Mathf.PI) * 0.018f;
                for (int i = 0; i < zs.Length; i++)
                {
                    float u = (float)i / (zs.Length - 1);
                    float x = sx * (Mathf.Lerp(xBots[i], xTops[i], t) + bulge);
                    float y = Mathf.Lerp(yBots[i], yTops[i], t);
                    verts.Add(new Vector3(x, y, zs[i]));
                    Vector3 n = new Vector3(sx * 0.92f, 0.38f, 0f).normalized;
                    norms.Add(n);
                    uvs.Add(new Vector2(u, t));
                }
            }

            int stride = zs.Length;
            for (int r = 0; r < segV; r++)
            {
                for (int i = 0; i < zs.Length - 1; i++)
                {
                    int a = r * stride + i;
                    int b = a + 1;
                    int c = a + stride;
                    int d = c + 1;
                    if (rightSide)
                    {
                        tris.Add(a); tris.Add(c); tris.Add(d);
                        tris.Add(a); tris.Add(d); tris.Add(b);
                    }
                    else
                    {
                        tris.Add(a); tris.Add(d); tris.Add(c);
                        tris.Add(a); tris.Add(b); tris.Add(d);
                    }
                }
            }

            var mesh = new Mesh { name = rightSide ? "Proc_SideGlass_R_v3" : "Proc_SideGlass_L_v3" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // --- Spline & Sculpting Internals ---

        private static CarStation[] SubdivideStations(CarStation[] pts, int stepsPerSeg)
        {
            if (pts.Length < 2) return pts;
            var result = new List<CarStation>((pts.Length - 1) * stepsPerSeg + 1);
            for (int i = 0; i < pts.Length - 1; i++)
            {
                CarStation p0 = pts[Mathf.Max(0, i - 1)];
                CarStation p1 = pts[i];
                CarStation p2 = pts[i + 1];
                CarStation p3 = pts[Mathf.Min(pts.Length - 1, i + 2)];
                int count = i == pts.Length - 2 ? stepsPerSeg : stepsPerSeg;
                for (int j = 0; j < count; j++)
                {
                    float t = (float)j / stepsPerSeg;
                    result.Add(CatmullRom(p0, p1, p2, p3, t));
                }
            }
            result.Add(pts[pts.Length - 1]);
            return result.ToArray();
        }

        private static CarStation CatmullRom(CarStation a, CarStation b, CarStation c, CarStation d, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            float CR(float v0, float v1, float v2, float v3) =>
                0.5f * ((2f * v1) + (-v0 + v2) * t + (2f * v0 - 5f * v1 + 4f * v2 - v3) * t2 + (-v0 + 3f * v1 - 3f * v2 + v3) * t3);

            return new CarStation
            {
                z = CR(a.z, b.z, c.z, d.z),
                yBottom = CR(a.yBottom, b.yBottom, c.yBottom, d.yBottom),
                ySill = CR(a.ySill, b.ySill, c.ySill, d.ySill),
                yShoulder = CR(a.yShoulder, b.yShoulder, c.yShoulder, d.yShoulder),
                yBelt = CR(a.yBelt, b.yBelt, c.yBelt, d.yBelt),
                yDeck = CR(a.yDeck, b.yDeck, c.yDeck, d.yDeck),
                wBottom = Mathf.Max(0.002f, CR(a.wBottom, b.wBottom, c.wBottom, d.wBottom)),
                wSill = Mathf.Max(0.002f, CR(a.wSill, b.wSill, c.wSill, d.wSill)),
                wShoulder = Mathf.Max(0.002f, CR(a.wShoulder, b.wShoulder, c.wShoulder, d.wShoulder)),
                wBelt = Mathf.Max(0.002f, CR(a.wBelt, b.wBelt, c.wBelt, d.wBelt)),
                wDeck = Mathf.Max(0.002f, CR(a.wDeck, b.wDeck, c.wDeck, d.wDeck)),
                crownY = CR(a.crownY, b.crownY, c.crownY, d.crownY),
                bellyDrop = CR(a.bellyDrop, b.bellyDrop, c.bellyDrop, d.bellyDrop)
            };
        }

        private static Mesh BuildSculptedLoftMesh(CarStation[] stations, string meshName, bool carveWheelArches)
        {
            // 20-point smooth sculpted closed ring (bottom-center -> right side curve -> top-center -> left side curve)
            const int halfPts = 10;
            const int ringPts = halfPts * 2;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float zMin = stations[0].z;
            float zMax = stations[stations.Length - 1].z;

            for (int s = 0; s < stations.Length; s++)
            {
                CarStation c = stations[s];
                float vCoord = Mathf.InverseLerp(zMin, zMax, c.z);

                // Smooth curved wheel arch lift & fender flare bulge on lower body near axles
                float archLift = 0f;
                float flareOut = 0f;
                if (carveWheelArches)
                {
                    float df = Mathf.Abs(c.z - FrontAxleZ);
                    float dr = Mathf.Abs(c.z - RearAxleZ);
                    if (df < WheelArchRadius)
                    {
                        float archH = WheelArchCenterY + Mathf.Sqrt(Mathf.Max(0f, WheelArchRadius * WheelArchRadius - df * df)) * 0.90f;
                        archLift = Mathf.Max(archLift, archH - c.yBottom);
                    }
                    if (dr < WheelArchRadius)
                    {
                        float archH = WheelArchCenterY + Mathf.Sqrt(Mathf.Max(0f, WheelArchRadius * WheelArchRadius - dr * dr)) * 0.90f;
                        archLift = Mathf.Max(archLift, archH - c.yBottom);
                    }
                    float gF = Mathf.Exp(-(df * df) / (2f * 0.24f * 0.24f));
                    float gR = Mathf.Exp(-(dr * dr) / (2f * 0.26f * 0.26f));
                    flareOut = Mathf.Max(gF, gR) * 0.045f;
                }

                // Right-side half profile (x >= 0, from bottom center up over deck center)
                Vector2[] rightHalf =
                {
                    new Vector2(0f,                                         c.yBottom - c.bellyDrop),
                    new Vector2(c.wBottom * 0.62f,                          c.yBottom - c.bellyDrop * 0.4f),
                    new Vector2(c.wBottom,                                  c.yBottom + archLift * 0.72f),
                    new Vector2(c.wSill + flareOut * 0.85f,                 Mathf.Max(c.ySill, c.yBottom + archLift * 0.88f)),
                    new Vector2(c.wShoulder + flareOut,                     Mathf.Lerp(c.ySill, c.yShoulder, 0.58f) + archLift * 0.30f),
                    new Vector2(c.wShoulder + flareOut * 0.65f,             c.yShoulder),
                    new Vector2(Mathf.Lerp(c.wShoulder, c.wBelt, 0.6f),     Mathf.Lerp(c.yShoulder, c.yBelt, 0.56f)),
                    new Vector2(c.wBelt,                                    c.yBelt),
                    new Vector2(Mathf.Lerp(c.wBelt, c.wDeck, 0.52f),        Mathf.Lerp(c.yBelt, c.yDeck, 0.62f)),
                    new Vector2(c.wDeck * 0.72f,                            c.yDeck + c.crownY * 0.55f)
                };

                // Top center vertex + left mirror + bottom center gives ringPts = 20
                Vector3[] ring = new Vector3[ringPts];
                ring[0] = new Vector3(0f, rightHalf[0].y, c.z);
                for (int i = 1; i < halfPts; i++)
                    ring[i] = new Vector3(rightHalf[i].x, rightHalf[i].y, c.z);
                ring[halfPts] = new Vector3(0f, c.yDeck + c.crownY, c.z);
                for (int i = 1; i < halfPts; i++)
                {
                    Vector2 src = rightHalf[halfPts - i];
                    ring[halfPts + i] = new Vector3(-src.x, src.y, c.z);
                }

                for (int u = 0; u < ringPts; u++)
                {
                    verts.Add(ring[u]);
                    uvs.Add(new Vector2((float)u / ringPts, vCoord));
                }
            }

            // Connect adjacent stations (outward winding)
            for (int s = 0; s < stations.Length - 1; s++)
            {
                int r0 = s * ringPts;
                int r1 = (s + 1) * ringPts;
                for (int u = 0; u < ringPts; u++)
                {
                    int un = (u + 1) % ringPts;
                    int p00 = r0 + u;
                    int p01 = r0 + un;
                    int p10 = r1 + u;
                    int p11 = r1 + un;
                    tris.Add(p00); tris.Add(p01); tris.Add(p11);
                    tris.Add(p00); tris.Add(p11); tris.Add(p10);
                }
            }

            // Smooth rounded rear dome cap (-Z)
            AddRoundedEndCap(verts, uvs, tris, 0, ringPts, stations[0], -1f);
            // Smooth rounded front dome cap (+Z)
            int lastS = stations.Length - 1;
            AddRoundedEndCap(verts, uvs, tris, lastS * ringPts, ringPts, stations[lastS], 1f);

            var mesh = new Mesh { name = meshName };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddRoundedEndCap(List<Vector3> verts, List<Vector2> uvs, List<int> tris, int rowStart, int ringPts, CarStation st, float zSign)
        {
            float midY = (st.yBottom + st.yDeck) * 0.5f;
            float baseZ = st.z;
            float bulge = 0.022f * zSign; // Subtle clean wrap so rear lights & GJ-01 plate sit flush & proud!

            // Add an intermediate shrunk dome ring for curved bumper wrap (never flat!)
            int midRingStart = verts.Count;
            for (int u = 0; u < ringPts; u++)
            {
                Vector3 p = verts[rowStart + u];
                Vector3 shrunk = new Vector3(p.x * 0.55f, Mathf.Lerp(midY, p.y, 0.58f), baseZ + bulge * 0.65f);
                verts.Add(shrunk);
                uvs.Add(new Vector2((float)u / ringPts, zSign > 0f ? 0.99f : 0.01f));
            }
            for (int u = 0; u < ringPts; u++)
            {
                int un = (u + 1) % ringPts;
                int a0 = rowStart + u;
                int a1 = rowStart + un;
                int b0 = midRingStart + u;
                int b1 = midRingStart + un;
                if (zSign > 0f)
                {
                    tris.Add(a0); tris.Add(a1); tris.Add(b1);
                    tris.Add(a0); tris.Add(b1); tris.Add(b0);
                }
                else
                {
                    tris.Add(a0); tris.Add(b1); tris.Add(a1);
                    tris.Add(a0); tris.Add(b0); tris.Add(b1);
                }
            }

            int centerIdx = verts.Count;
            verts.Add(new Vector3(0f, midY, baseZ + bulge));
            uvs.Add(new Vector2(0.5f, zSign > 0f ? 1f : 0f));
            for (int u = 0; u < ringPts; u++)
            {
                int un = (u + 1) % ringPts;
                if (zSign > 0f)
                {
                    tris.Add(centerIdx); tris.Add(midRingStart + u); tris.Add(midRingStart + un);
                }
                else
                {
                    tris.Add(centerIdx); tris.Add(midRingStart + un); tris.Add(midRingStart + u);
                }
            }
        }

        private static Mesh BuildRevolvedMeshX(Vector2[] profile, int radialSegs, string meshName)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            int pCount = profile.Length;

            for (int r = 0; r <= radialSegs; r++)
            {
                float t = (float)r / radialSegs;
                float ang = t * Mathf.PI * 2f;
                float c = Mathf.Cos(ang);
                float s = Mathf.Sin(ang);
                for (int p = 0; p < pCount; p++)
                {
                    Vector2 pt = profile[p];
                    verts.Add(new Vector3(pt.x, pt.y * c, pt.y * s));
                    uvs.Add(new Vector2(t, (float)p / (pCount - 1)));
                }
            }

            for (int r = 0; r < radialSegs; r++)
            {
                int a0 = r * pCount;
                int a1 = (r + 1) * pCount;
                for (int p = 0; p < pCount - 1; p++)
                {
                    int i00 = a0 + p;
                    int i01 = a0 + p + 1;
                    int i10 = a1 + p;
                    int i11 = a1 + p + 1;
                    tris.Add(i00); tris.Add(i01); tris.Add(i11);
                    tris.Add(i00); tris.Add(i11); tris.Add(i10);
                }
            }

            var mesh = new Mesh { name = meshName };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
