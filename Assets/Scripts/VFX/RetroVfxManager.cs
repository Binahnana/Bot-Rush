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

        private ParticleSystem _pixelPs;
        private ParticleSystem _zeroPs;
        private ParticleSystem _onePs;
        private ParticleSystem _sparkPs;
        private ParticleSystem _ambientPs;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _pixelPs = CreatePooledEmitter("VFX_Pixel", _pixelSprite, 128, 30);
            _zeroPs = CreatePooledEmitter("VFX_Zero", _zeroSprite != null ? _zeroSprite : _pixelSprite, 64, 31);
            _onePs = CreatePooledEmitter("VFX_One", _oneSprite != null ? _oneSprite : _pixelSprite, 64, 31);
            _sparkPs = CreatePooledEmitter("VFX_Spark", _sparkSprite != null ? _sparkSprite : _pixelSprite, 96, 32);

            BuildAmbientMotes();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private ParticleSystem CreatePooledEmitter(string name, Sprite sprite, int maxParticles, int sortingOrder)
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
            renderer.material = _particleMaterial != null ? _particleMaterial : new Material(Shader.Find("Sprites/Default"));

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
            main.simulationSpace = ParticleSystemSimulationSpace.World;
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
            renderer.material = _particleMaterial != null ? _particleMaterial : new Material(Shader.Find("Sprites/Default"));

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
            if (ps == null || count <= 0) return;

            var main = ps.main;
            main.gravityModifier = gravityScale;

            for (int i = 0; i < count; i++)
            {
                float angle = Random.Range(angleMinDeg, angleMaxDeg) * Mathf.Deg2Rad;
                float speed = Random.Range(speedMin, speedMax);
                Vector3 vel = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * speed;

                var ep = new ParticleSystem.EmitParams
                {
                    position = origin + new Vector3(Random.Range(-0.12f, 0.12f), Random.Range(-0.12f, 0.12f), 0f),
                    velocity = vel,
                    startSize = Random.Range(sizeMin, sizeMax),
                    startLifetime = Random.Range(lifeMin, lifeMax),
                    startColor = color,
                    applyShapeToPosition = false
                };
                ps.Emit(ep, 1);
            }
        }
    }
}
