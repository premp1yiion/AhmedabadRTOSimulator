using UnityEngine;

namespace AhmedabadRTO
{
    /// <summary>
    /// Realistic multi-layer procedural vehicle exhaust & tire dust FX:
    /// - Soft Gaussian wisp particle sprite (zero hard square quads!)
    /// - Twin directed exhaust plume cones anchored cleanly at the hollow dual tailpipes
    /// - RPM/throttle-responsive flow speed, soft air drag, curl turbulence & upward heat buoyancy
    /// - Subtle puff burst on sharp throttle tip-in and gear shifts
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public class WheelEffectsController : MonoBehaviour
    {
        public ParticleSystem exhaustParticles;
        public ParticleSystem exhaustParticlesSecondary;
        public ParticleSystem dustLeftParticles;
        public ParticleSystem dustRightParticles;

        private VehicleController _vehicle;
        private Material _smokeMat;
        private float _prevThrottle;
        private float _revBurstCooldown;

        private void Awake()
        {
            _vehicle = GetComponent<VehicleController>();
            _smokeMat = CreateSoftSmokeMaterial();
            EnsureParticleSystems();
        }

        private void OnEnable()
        {
            if (_vehicle == null) _vehicle = GetComponent<VehicleController>();
            if (_vehicle != null) _vehicle.OnGearShifted += HandleGearShiftBurst;
        }

        private void OnDisable()
        {
            if (_vehicle != null) _vehicle.OnGearShifted -= HandleGearShiftBurst;
        }

        public void RebuildExhaustAnchors(Vector3 tipLeftLocal, Vector3 tipRightLocal)
        {
            if (exhaustParticles != null)
            {
                exhaustParticles.transform.localPosition = tipLeftLocal;
                exhaustParticles.transform.localRotation = Quaternion.Euler(-6f, 180f, 0f);
                ApplySmokeMaterial(exhaustParticles);
            }
            if (exhaustParticlesSecondary != null)
            {
                exhaustParticlesSecondary.transform.localPosition = tipRightLocal;
                exhaustParticlesSecondary.transform.localRotation = Quaternion.Euler(-6f, 180f, 0f);
                ApplySmokeMaterial(exhaustParticlesSecondary);
            }
        }

        private void EnsureParticleSystems()
        {
            Vector3 tipL = new Vector3(-0.49f, 0.275f, -2.04f);
            Vector3 tipR = new Vector3(-0.37f, 0.275f, -2.04f);

            // Replace old flat-square FX_Exhaust if present from older scene builds
            if (exhaustParticles == null)
            {
                var existing = transform.Find("FX_Exhaust");
                exhaustParticles = existing != null ? existing.GetComponent<ParticleSystem>() : null;
            }
            if (exhaustParticles == null)
                exhaustParticles = CreateExhaustSystem("FX_Exhaust", tipL);
            else
                ConfigureExhaustSystem(exhaustParticles, tipL);

            if (exhaustParticlesSecondary == null)
            {
                var existingR = transform.Find("FX_Exhaust_R");
                exhaustParticlesSecondary = existingR != null ? existingR.GetComponent<ParticleSystem>() : null;
            }
            if (exhaustParticlesSecondary == null)
                exhaustParticlesSecondary = CreateExhaustSystem("FX_Exhaust_R", tipR);
            else
                ConfigureExhaustSystem(exhaustParticlesSecondary, tipR);

            if (dustLeftParticles == null)
                dustLeftParticles = CreateDustSystem("FX_TireDust_L", new Vector3(-0.77f, 0.08f, -1.225f));
            else
                ApplySmokeMaterial(dustLeftParticles);

            if (dustRightParticles == null)
                dustRightParticles = CreateDustSystem("FX_TireDust_R", new Vector3(0.77f, 0.08f, -1.225f));
            else
                ApplySmokeMaterial(dustRightParticles);
        }

        private ParticleSystem CreateExhaustSystem(string objName, Vector3 localPos)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ConfigureExhaustSystem(ps, localPos);
            return ps;
        }

        private void ConfigureExhaustSystem(ParticleSystem ps, Vector3 localPos)
        {
            ps.transform.localPosition = localPos;
            ps.transform.localRotation = Quaternion.Euler(-6f, 180f, 0f); // Straight back out of tailpipe with slight upward kick

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.9f, 1.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.065f, 0.11f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.84f, 0.86f, 0.90f, 0.24f);
            main.gravityModifier = -0.09f; // warm exhaust rises gently
            main.maxParticles = 90;

            var em = ps.emission;
            em.rateOverTime = 8f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 9f;
            shape.radius = 0.028f;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            var sizeCurve = new AnimationCurve(
                new Keyframe(0f, 0.55f),
                new Keyframe(0.35f, 1.65f),
                new Keyframe(1f, 3.85f)
            );
            sol.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.68f, 0.70f, 0.74f), 0f),
                    new GradientColorKey(new Color(0.88f, 0.89f, 0.92f), 0.35f),
                    new GradientColorKey(new Color(0.92f, 0.93f, 0.95f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.85f, 0.12f),
                    new GradientAlphaKey(0.38f, 0.52f),
                    new GradientAlphaKey(0f, 1f)
                }
            );
            col.color = grad;

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.9f, 0.9f);

            var limitVel = ps.limitVelocityOverLifetime;
            limitVel.enabled = true;
            limitVel.dampen = 0.22f;
            limitVel.limit = 3.2f;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.22f;
            noise.frequency = 0.8f;
            noise.scrollSpeed = 0.45f;
            noise.quality = ParticleSystemNoiseQuality.Low;

            ApplySmokeMaterial(ps);
            if (!ps.isPlaying) ps.Play();
        }

        private ParticleSystem CreateDustSystem(string objName, Vector3 localPos)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.85f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.38f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.76f, 0.69f, 0.58f, 0.26f);
            main.gravityModifier = -0.04f;
            main.maxParticles = 60;

            var em = ps.emission;
            em.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.12f;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.65f, 1f, 2.3f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.76f, 0.69f, 0.58f), 0f), new GradientColorKey(new Color(0.84f, 0.80f, 0.72f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.8f, 0.18f), new GradientAlphaKey(0f, 1f) }
            );
            col.color = grad;

            ApplySmokeMaterial(ps);
            return ps;
        }

        private void ApplySmokeMaterial(ParticleSystem ps)
        {
            if (ps == null) return;
            var psr = ps.GetComponent<ParticleSystemRenderer>();
            if (psr == null) return;
            if (_smokeMat == null) _smokeMat = CreateSoftSmokeMaterial();
            psr.sharedMaterial = _smokeMat;
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
        }

        private static Material CreateSoftSmokeMaterial()
        {
            const int N = 128;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false)
            {
                name = "Proc_SoftExhaustSmoke",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var px = new Color[N * N];
            float half = (N - 1) * 0.5f;
            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    // Layered Perlin puffs for organic billowy smoke silhouette
                    float n1 = Mathf.PerlinNoise(x * 0.055f + 1.3f, y * 0.055f + 2.7f);
                    float n2 = Mathf.PerlinNoise(x * 0.12f + 5.1f, y * 0.12f + 0.9f);
                    float wisp = Mathf.Lerp(0.68f, 1.15f, n1 * 0.7f + n2 * 0.3f);
                    float radial = Mathf.Clamp01(1f - dist * wisp);
                    float alpha = radial * radial * (3f - 2f * radial); // smoothstep falloff
                    px[y * N + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);

            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                      ?? Shader.Find("Particles/Standard Unlit")
                      ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = "Mat_SoftExhaustSmoke" };
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            return mat;
        }

        private void HandleGearShiftBurst()
        {
            if (_vehicle == null || !_vehicle.Telemetry.engineRunning || _vehicle.Telemetry.engineStalled) return;
            EmitExhaustBurst(4, 0.34f);
        }

        private void EmitExhaustBurst(int count, float alphaBoost)
        {
            var ep = new ParticleSystem.EmitParams
            {
                startColor = new Color(0.55f, 0.56f, 0.60f, alphaBoost),
                startSize = Random.Range(0.085f, 0.13f)
            };
            if (exhaustParticles != null) exhaustParticles.Emit(ep, count);
            if (exhaustParticlesSecondary != null) exhaustParticlesSecondary.Emit(ep, count);
        }

        private void Update()
        {
            if (_vehicle == null) return;
            var t = _vehicle.Telemetry;
            bool running = t.engineRunning && !t.engineStalled;
            float rpmNorm = Mathf.InverseLerp(700f, 5800f, t.rpm);
            float load = Mathf.Clamp01(t.throttleInput * 0.75f + rpmNorm * 0.45f);

            // Detect sudden throttle blip for authentic rich puff
            if (_revBurstCooldown > 0f) _revBurstCooldown -= Time.deltaTime;
            if (running && t.throttleInput - _prevThrottle > 0.25f && _revBurstCooldown <= 0f)
            {
                EmitExhaustBurst(3, 0.30f);
                _revBurstCooldown = 0.55f;
            }
            _prevThrottle = t.throttleInput;

            // Update both dual-tip exhaust plumes smoothly
            UpdatePlume(exhaustParticles, running, load, t.throttleInput, rpmNorm);
            UpdatePlume(exhaustParticlesSecondary, running, load, t.throttleInput, rpmNorm);

            // Soft tire dust on hard braking / sharp turning
            bool hardSlip = t.speedKmh > 10f && (t.brakeInput > 0.65f || Mathf.Abs(t.steeringNormalized) > 0.85f);
            float dustRate = hardSlip ? 18f : (t.speedKmh > 15f ? 3.5f : 0f);
            if (dustLeftParticles != null)
            {
                var em = dustLeftParticles.emission;
                em.rateOverTime = dustRate;
            }
            if (dustRightParticles != null)
            {
                var em = dustRightParticles.emission;
                em.rateOverTime = dustRate;
            }
        }

        private static void UpdatePlume(ParticleSystem ps, bool running, float load, float throttle, float rpmNorm)
        {
            if (ps == null) return;
            var em = ps.emission;
            em.rateOverTime = running ? Mathf.Lerp(7f, 28f, load) : 0f;

            var main = ps.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(
                Mathf.Lerp(0.85f, 3.8f, rpmNorm),
                Mathf.Lerp(1.45f, 5.4f, load));
            main.startSize = new ParticleSystem.MinMaxCurve(
                Mathf.Lerp(0.055f, 0.085f, throttle),
                Mathf.Lerp(0.095f, 0.145f, load));
            // Light condensation vapor at idle -> warmer slightly darker exhaust haze under heavy throttle
            Color c = Color.Lerp(new Color(0.88f, 0.90f, 0.94f, 0.22f), new Color(0.56f, 0.58f, 0.62f, 0.34f), throttle);
            main.startColor = c;
        }
    }
}
