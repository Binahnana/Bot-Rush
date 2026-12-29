using UnityEngine;

namespace Phosphor94
{
    /// <summary>
    /// Strictly pooled ParticleSystem emitters (zero runtime Instantiate/Destroy).
    /// All particles use ASCII pixel sprites and RetroPalette colors.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class RetroVfxManager : MonoBehaviour
    {
        public static RetroVfxManager Instance { get; private set; }

        [Header("Pixel Particle Sprites")]
        [SerializeField] private Sprite _pixelSprite;
        [SerializeField] private Sprite _zeroSprite;
        [SerializeField] private Sprite _oneSprite;
        [SerializeField] private Sprite _semiSprite;
        [SerializeField] private Sprite _sparkSprite;
        [SerializeField] private Material _particleMaterial;

        private const float LightGravity = 0.2f;
        private const float HeavyGravity = 1.15f;

        private Material _fallbackParticleMat;

        private ParticleSystem _pixelPs;
        private ParticleSystem _zeroPs;
        private ParticleSystem _onePs;
        private ParticleSystem _sparkPs;
        private ParticleSystem _pixelHeavyPs;
        private ParticleSystem _zeroHeavyPs;
        private ParticleSystem _oneHeavyPs;
        private ParticleSystem _sparkHeavyPs;
        private ParticleSystem _ambientPs;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            Sprite zeroSp = _zeroSprite != null ? _zeroSprite : _pixelSprite;
            Sprite oneSp = _oneSprite != null ? _oneSprite : _pixelSprite;
            Sprite sparkSp = _sparkSprite != null ? _sparkSprite : _pixelSprite;

            _pixelPs = CreatePooledEmitter("VFX_Pixel", _pixelSprite, 128, 30, LightGravity);
            _zeroPs = CreatePooledEmitter("VFX_Zero", zeroSp, 64, 31, LightGravity);
            _onePs = CreatePooledEmitter("VFX_One", oneSp, 64, 31, LightGravity);
            _sparkPs = CreatePooledEmitter("VFX_Spark", sparkSp, 96, 32, LightGravity);

            _pixelHeavyPs = CreatePooledEmitter("VFX_Pixel_Heavy", _pixelSprite, 128, 30, HeavyGravity);
            _zeroHeavyPs = CreatePooledEmitter("VFX_Zero_Heavy", zeroSp, 64, 31, HeavyGravity);
            _oneHeavyPs = CreatePooledEmitter("VFX_One_Heavy", oneSp, 64, 31, HeavyGravity);
            _sparkHeavyPs = CreatePooledEmitter("VFX_Spark_Heavy", sparkSp, 96, 32, HeavyGravity);

            BuildAmbientMotes();
        }

        private void OnDisable()
        {
            ClearAll();
        }

        private void OnDestroy()
        {
            if (_fallbackParticleMat != null)
            {
                Destroy(_fallbackParticleMat);
                _fallbackParticleMat = null;
            }
            if (Instance == this)
                Instance = null;
        }

        public void ClearAll()
        {
            StopAndClear(_pixelPs);
            StopAndClear(_zeroPs);
            StopAndClear(_onePs);
            StopAndClear(_sparkPs);
            StopAndClear(_pixelHeavyPs);
            StopAndClear(_zeroHeavyPs);
            StopAndClear(_oneHeavyPs);
            StopAndClear(_sparkHeavyPs);
        }

        private static void StopAndClear(ParticleSystem ps)
        {
            if (ps != null)
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private Material GetSharedParticleMaterial()
        {
            if (_particleMaterial != null)
                return _particleMaterial;
            if (_fallbackParticleMat == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader != null)
                    _fallbackParticleMat = new Material(shader) { name = "VFX_FallbackSharedMat" };
            }
            return _fallbackParticleMat;
        }

        private ParticleSystem CreatePooledEmitter(string name, Sprite sprite, int maxParticles, int sortingOrder, float gravityModifier)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = maxParticles;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.gravityModifier = gravityModifier;

            var emission = ps.emission;
            emission.enabled = false;

            var shape = ps.shape;
            shape.enabled = false;

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.55f), new GradientAlphaKey(0f, 1f) }
            );
            colOverLife.color = grad;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sortingOrder = sortingOrder;
            renderer.sharedMaterial = GetSharedParticleMaterial();

            if (sprite != null)
            {
                var texSheet = ps.textureSheetAnimation;
                texSheet.enabled = true;
                texSheet.mode = ParticleSystemAnimationMode.Sprites;
                texSheet.AddSprite(sprite);
                texSheet.timeMode = ParticleSystemAnimationTimeMode.Lifetime;
                texSheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            }

            return ps;
        }

        private void BuildAmbientMotes()
        {
            GameObject go = new GameObject("VFX_AmbientMotes");
            go.transform.SetParent(transform, false);
            _ambientPs = go.AddComponent<ParticleSystem>();
            _ambientPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _ambientPs.main;
            main.playOnAwake = true;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 9.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.28f);
            main.startColor = RetroPalette.WithAlpha(RetroPalette.BgCodeMid, 0.45f);
            main.maxParticles = 24;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.gravityModifier = -0.02f;

            var emission = _ambientPs.emission;
            emission.enabled = true;
            emission.rateOverTime = 3.2f;

            var shape = _ambientPs.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, 15f, 1f);

            var col = _ambientPs.colorOverLifetime;
            col.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(RetroPalette.PhosphorDark, 0f), new GradientColorKey(RetroPalette.BgCodeMid, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.45f, 0.25f), new GradientAlphaKey(0.45f, 0.75f), new GradientAlphaKey(0f, 1f) }
            );
            col.color = grad;

            var renderer = _ambientPs.GetComponent<ParticleSystemRenderer>();
            renderer.sortingOrder = -5;
            renderer.sharedMaterial = GetSharedParticleMaterial();

            if (_pixelSprite != null)
            {
                var tex = _ambientPs.textureSheetAnimation;
                tex.enabled = true;
                tex.mode = ParticleSystemAnimationMode.Sprites;
                tex.AddSprite(_pixelSprite);
            }

            _ambientPs.Play();
        }

        public void FollowAmbientCenter(Vector3 pos)
        {
            if (_ambientPs != null)
            {
                _ambientPs.transform.position = new Vector3(pos.x, pos.y, 0f);
            }
        }

        public void PlayJumpPuff(Vector3 pos)
        {
            EmitBurst(_pixelPs, pos + Vector3.down * 0.36f, 6, RetroPalette.PhosphorBright, 0.16f, 0.28f, 1.2f, 2.8f, 0.18f, 0.32f, 20f, 160f, 0.2f);
        }

        public void PlayLandPuff(Vector3 pos)
        {
            EmitBurst(_pixelPs, pos + Vector3.down * 0.38f, 8, RetroPalette.PhosphorMain, 0.15f, 0.26f, 1.4f, 3.4f, 0.16f, 0.30f, 10f, 170f, 0.45f);
        }

        public void PlayWallSlideSpark(Vector3 pos, int wallDir)
        {
            Vector3 spawn = pos + new Vector3(wallDir * 0.32f, Random.Range(-0.22f, 0.28f), 0f);
            float baseAngle = wallDir > 0 ? 125f : 55f;
            EmitBurst(_sparkPs, spawn, 1, RetroPalette.PhosphorMain, 0.14f, 0.24f, 1.0f, 2.2f, 0.15f, 0.28f, baseAngle - 35f, baseAngle + 35f, 0.6f);
        }

        public void PlayDashBurst(Vector3 pos, Vector2 dir)
        {
            float baseAngle = Mathf.Atan2(-dir.y, -dir.x) * Mathf.Rad2Deg;
            EmitBurst(_zeroPs, pos, 5, RetroPalette.PhosphorBright, 0.28f, 0.40f, 1.8f, 5.2f, 0.22f, 0.42f, baseAngle - 40f, baseAngle + 40f, 0.1f);
            EmitBurst(_onePs, pos, 5, RetroPalette.PhosphorMain, 0.28f, 0.40f, 2.0f, 5.6f, 0.22f, 0.42f, baseAngle - 45f, baseAngle + 45f, 0.1f);
            EmitBurst(_sparkPs, pos, 6, RetroPalette.AmberBright, 0.22f, 0.34f, 2.5f, 6.2f, 0.18f, 0.32f, 0f, 360f, 0f);
        }

        public void PlayCrumbleBreak(Vector3 pos)
        {
            EmitBurst(_pixelPs, pos, 10, RetroPalette.AmberAccent, 0.20f, 0.36f, 1.6f, 4.8f, 0.30f, 0.58f, 0f, 360f, 1.4f);
            EmitBurst(_zeroPs, pos, 4, RetroPalette.PhosphorDark, 0.30f, 0.42f, 1.2f, 3.6f, 0.28f, 0.52f, 20f, 160f, 1.1f);
        }

        public void PlayBounceBurst(Vector3 pos)
        {
            EmitBurst(_sparkPs, pos + Vector3.up * 0.2f, 12, RetroPalette.AmberBright, 0.22f, 0.36f, 2.8f, 7.2f, 0.22f, 0.42f, 45f, 135f, 0.45f);
            EmitBurst(_pixelPs, pos + Vector3.up * 0.1f, 6, RetroPalette.AmberAccent, 0.18f, 0.28f, 1.8f, 4.6f, 0.20f, 0.34f, 55f, 125f, 0.35f);
        }

        public void PlayDashRefreshBurst(Vector3 pos)
        {
            EmitBurst(_sparkPs, pos, 10, RetroPalette.AmberBright, 0.24f, 0.38f, 2.2f, 5.4f, 0.22f, 0.42f, 0f, 360f, 0f);
            EmitBurst(_onePs, pos, 4, RetroPalette.PhosphorMain, 0.28f, 0.38f, 1.8f, 4.0f, 0.26f, 0.44f, 0f, 360f, 0f);
        }

        public void PlayCheckpointBurst(Vector3 pos)
        {
            EmitBurst(_zeroPs, pos + Vector3.up * 0.5f, 6, RetroPalette.PhosphorBright, 0.28f, 0.42f, 1.5f, 4.5f, 0.45f, 0.72f, 40f, 140f, -0.35f);
            EmitBurst(_onePs, pos + Vector3.up * 0.5f, 6, RetroPalette.AmberAccent, 0.28f, 0.42f, 1.5f, 4.5f, 0.45f, 0.72f, 40f, 140f, -0.35f);
        }

        public void PlayDeathExplosion(Vector3 pos)
        {
            EmitBurst(_pixelPs, pos, 18, RetroPalette.CrimsonHazard, 0.20f, 0.40f, 3.2f, 9.2f, 0.32f, 0.65f, 0f, 360f, 1.1f);
            EmitBurst(_zeroPs, pos, 10, RetroPalette.AmberAccent, 0.30f, 0.46f, 2.6f, 7.6f, 0.35f, 0.68f, 0f, 360f, 0.8f);
            EmitBurst(_onePs, pos, 10, RetroPalette.CrimsonHazard, 0.30f, 0.46f, 2.6f, 7.6f, 0.35f, 0.68f, 0f, 360f, 0.8f);
        }

        public void PlaySectorClearBurst(Vector3 pos)
        {
            EmitBurst(_zeroPs, pos, 12, RetroPalette.PhosphorBright, 0.32f, 0.48f, 3.0f, 8.2f, 0.65f, 1.15f, 25f, 155f, 0.5f);
            EmitBurst(_onePs, pos, 12, RetroPalette.PhosphorMain, 0.32f, 0.48f, 3.0f, 8.2f, 0.65f, 1.15f, 25f, 155f, 0.5f);
            EmitBurst(_sparkPs, pos, 18, RetroPalette.AmberBright, 0.24f, 0.40f, 4.0f, 10.5f, 0.50f, 0.95f, 0f, 360f, 0.4f);
        }

        public void PlayTurretMuzzle(Vector3 pos, Vector2 dir)
        {
            float baseAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            EmitBurst(_sparkPs, pos, 5, RetroPalette.AmberBright, 0.16f, 0.28f, 2.2f, 5.4f, 0.12f, 0.24f, baseAngle - 35f, baseAngle + 35f, 0f);
            EmitBurst(_pixelPs, pos, 4, RetroPalette.CrimsonHazard, 0.14f, 0.22f, 1.6f, 3.8f, 0.14f, 0.26f, baseAngle - 45f, baseAngle + 45f, 0.2f);
        }

        public void PlayProjectileHit(Vector3 pos)
        {
            EmitBurst(_sparkPs, pos, 6, RetroPalette.AmberBright, 0.14f, 0.26f, 1.8f, 4.6f, 0.14f, 0.26f, 0f, 360f, 0.3f);
            EmitBurst(_pixelPs, pos, 5, RetroPalette.CrimsonHazard, 0.16f, 0.26f, 1.2f, 3.6f, 0.18f, 0.32f, 0f, 360f, 0.7f);
        }

        public void PlayDoorOpenBurst(Vector3 pos)
        {
            EmitBurst(_zeroPs, pos, 6, RetroPalette.PhosphorBright, 0.28f, 0.40f, 2.0f, 5.2f, 0.30f, 0.56f, 0f, 360f, 0.2f);
            EmitBurst(_onePs, pos, 6, RetroPalette.PhosphorMain, 0.28f, 0.40f, 2.0f, 5.2f, 0.30f, 0.56f, 0f, 360f, 0.2f);
            EmitBurst(_sparkPs, pos, 10, RetroPalette.AmberBright, 0.20f, 0.32f, 2.4f, 6.0f, 0.22f, 0.44f, 0f, 360f, 0.1f);
        }

        public void PlayStarCollectBurst(Vector3 pos)
        {
            EmitBurst(_sparkPs, pos, 14, RetroPalette.AmberBright, 0.22f, 0.38f, 2.6f, 6.8f, 0.26f, 0.54f, 0f, 360f, 0.15f);
            EmitBurst(_pixelPs, pos, 8, RetroPalette.AmberAccent, 0.18f, 0.30f, 1.8f, 4.8f, 0.28f, 0.50f, 25f, 155f, 0.4f);
            EmitBurst(_onePs, pos, 5, RetroPalette.PhosphorBright, 0.26f, 0.38f, 1.8f, 4.2f, 0.30f, 0.52f, 40f, 140f, -0.25f);
        }

        public void PlayBossChaseSpark(Vector3 pos)
        {
            EmitBurst(_sparkPs, pos, 4, RetroPalette.AmberAccent, 0.16f, 0.28f, 2.2f, 5.4f, 0.16f, 0.30f, 120f, 240f, 0.35f);
            EmitBurst(_pixelPs, pos, 3, RetroPalette.CrimsonHazard, 0.16f, 0.26f, 1.8f, 4.2f, 0.18f, 0.34f, 140f, 220f, 0.55f);
        }

        public void PlayBossPowerDownBurst(Vector3 pos)
        {
            EmitBurst(_sparkPs, pos, 16, RetroPalette.AmberBright, 0.22f, 0.40f, 3.0f, 8.8f, 0.28f, 0.58f, 0f, 360f, 0.65f);
            EmitBurst(_pixelPs, pos, 10, RetroPalette.CrimsonHazard, 0.20f, 0.36f, 2.4f, 7.2f, 0.30f, 0.62f, 0f, 360f, 0.9f);
            EmitBurst(_zeroPs, pos, 8, RetroPalette.AmberAccent, 0.28f, 0.44f, 2.0f, 6.2f, 0.35f, 0.68f, 0f, 360f, 0.45f);
            EmitBurst(_onePs, pos, 8, RetroPalette.CrimsonHazard, 0.28f, 0.44f, 2.0f, 6.2f, 0.35f, 0.68f, 0f, 360f, 0.45f);
        }

        public void PlayBossCollapseImpact(Vector3 pos)
        {
            EmitBurst(_pixelPs, pos, 16, RetroPalette.PhosphorDark, 0.20f, 0.36f, 2.2f, 7.4f, 0.32f, 0.65f, 12f, 168f, 1.3f);
            EmitBurst(_pixelPs, pos, 10, RetroPalette.AmberAccent, 0.18f, 0.32f, 2.6f, 6.8f, 0.28f, 0.52f, 15f, 165f, 1.0f);
            EmitBurst(_sparkPs, pos, 14, RetroPalette.AmberBright, 0.18f, 0.34f, 3.2f, 8.4f, 0.22f, 0.45f, 10f, 170f, 0.8f);
        }

        public void PlayMapCrushBurst(Vector3 pos, Color debrisColor)
        {
            EmitBurst(_pixelPs, pos, 9, debrisColor, 0.20f, 0.38f, 2.4f, 6.8f, 0.32f, 0.64f, 15f, 165f, 1.45f);
            EmitBurst(_sparkPs, pos, 4, RetroPalette.AmberAccent, 0.16f, 0.28f, 2.8f, 6.4f, 0.20f, 0.38f, 10f, 170f, 0.9f);
            EmitBurst(_zeroPs, pos, 2, debrisColor, 0.26f, 0.38f, 1.8f, 4.4f, 0.28f, 0.52f, 25f, 155f, 1.1f);
            EmitBurst(_onePs, pos, 2, RetroPalette.AmberAccent, 0.26f, 0.38f, 1.8f, 4.4f, 0.28f, 0.52f, 25f, 155f, 1.1f);
        }

        public void PlayBossLaserMuzzle(Vector3 pos)
        {
            EmitBurst(_sparkPs, pos, 12, RetroPalette.AmberBright, 0.20f, 0.38f, 2.6f, 7.2f, 0.16f, 0.34f, -75f, 75f, 0f);
            EmitBurst(_pixelPs, pos, 8, RetroPalette.CrimsonHazard, 0.18f, 0.32f, 2.0f, 5.6f, 0.18f, 0.34f, -90f, 90f, 0.15f);
        }

        public void PlayBossLaserBeamSparks(Vector3 pos)
        {
            EmitBurst(_sparkPs, pos, 3, RetroPalette.AmberBright, 0.14f, 0.26f, 2.2f, 5.8f, 0.12f, 0.26f, 0f, 360f, 0.25f);
            EmitBurst(_pixelPs, pos, 2, RetroPalette.CrimsonHazard, 0.12f, 0.24f, 1.6f, 4.2f, 0.14f, 0.28f, 0f, 360f, 0.45f);
        }

        private ParticleSystem SelectEmitterByGravity(ParticleSystem basePs, float gravityScale)
        {
            if (gravityScale <= 0.45f) return basePs;
            if (basePs == _pixelPs) return _pixelHeavyPs;
            if (basePs == _zeroPs) return _zeroHeavyPs;
            if (basePs == _onePs) return _oneHeavyPs;
            if (basePs == _sparkPs) return _sparkHeavyPs;
            return basePs;
        }

        private void EmitBurst(
            ParticleSystem ps,
            Vector3 origin,
            int count,
            Color color,
            float sizeMin,
            float sizeMax,
            float speedMin,
            float speedMax,
            float lifeMin,
            float lifeMax,
            float angleMinDeg,
            float angleMaxDeg,
            float gravityScale)
        {
            ParticleSystem targetPs = SelectEmitterByGravity(ps, gravityScale);
            if (targetPs == null || count <= 0) return;

            float upwardBoost = gravityScale < 0f ? -gravityScale * 3.2f : 0f;

            for (int i = 0; i < count; i++)
            {
                float angle = Random.Range(angleMinDeg, angleMaxDeg) * Mathf.Deg2Rad;
                float speed = Random.Range(speedMin, speedMax);
                Vector3 vel = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * speed;
                if (upwardBoost > 0f) vel.y += upwardBoost;

                var ep = new ParticleSystem.EmitParams
                {
                    position = origin + new Vector3(Random.Range(-0.12f, 0.12f), Random.Range(-0.12f, 0.12f), 0f),
                    velocity = vel,
                    startSize = Random.Range(sizeMin, sizeMax),
                    startLifetime = Random.Range(lifeMin, lifeMax),
                    startColor = color,
                    applyShapeToPosition = false
                };
                targetPs.Emit(ep, 1);
            }
        }
    }
}
